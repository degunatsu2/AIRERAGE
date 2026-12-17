using Airerage.Net;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// 公開の部屋の一覧と QUICK MATCH の画面（docs/23 T10-24。NETWORK の下の QUICK MATCH・ROOM LIST）を作る: ネットワーク対戦の接続の画面と
    /// 同じ全面の白い背景と見出し。左の列に「PUBLIC ROOMS」と部屋の札 6 枚（札の右に人数・形式・段階）、QUICK MATCH のときは大きな
    /// 「さがしています」。右の列に名前の欄・QUICK MATCH（RETRY）・HOST PUBLIC ROOM・REFRESH・BACK と、選んでいる部屋のくわしいこと。
    /// 下に今の様子の文。
    /// </summary>
    internal static class RoomListUiBuilder
    {
        // ネットワーク対戦の接続の画面と同じ（白い背景の帯の位置）。
        private const float FullBandLeft = 0.88f;
        private const float FullStripLeft = 0.83f;

        /// <summary>部屋の札の数（一覧に出す部屋の数の上限）。</summary>
        public const int RowCount = 6;

        // 右の列の左端と幅（基準の 1920×1080 で。16:10 の画面でも右の帯にかからない）。
        private const float RightColumn = 920f;
        private const float RightWidth = 480f;

        public static RoomListScreen Create(Transform canvas)
        {
            var top = new Vector2(0f, 1f);
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "RoomList");
            AccentTint.Mark(MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, Vector2.one, FullBandLeft, FullStripLeft, MenuAccents.Network));
            Text title = MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "ROOM LIST", 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                top, new Vector2(90f, -60f), new Vector2(900f, 90f), MenuUiBuilder.Ink, false), MenuAccents.Network);

            Color headerColor = AccentTint.OnWhite(MenuAccents.Network);
            // 左の列: 部屋の札。
            Text listHeader = MenuUiBuilder.MarkHeader(MenuUiBuilder.CreateText(panel, "ListTitle", "PUBLIC ROOMS", 30, FontStyle.BoldAndItalic,
                TextAnchor.UpperLeft, top, new Vector2(110f, -190f), new Vector2(760f, 44f), headerColor, false), MenuAccents.Network);
            var rows = new MenuOption[RowCount];
            for (int i = 0; i < RowCount; i++)
            {
                rows[i] = MenuUiBuilder.CreateMenuItem(panel, $"Room{i + 1}", "PLAYER", top, new Vector2(110f, -240f - i * 84f), new Vector2(760f, 72f));
                rows[i].SetRecede(true, 0.82f);
                rows[i].SetAccent(MenuAccents.Network, true);
                MenuUiBuilder.AddTextMotion(rows[i], true, "1/8 SOLO WAITING", "1/8 個人戦 待機中");
                rows[i].gameObject.SetActive(false);
            }
            // QUICK MATCH のときの大きな文字（部屋の札の代わりに出す）。
            Text searching = MenuUiBuilder.CreateText(panel, "Searching", "SEARCHING...", 72, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                top, new Vector2(110f, -250f), new Vector2(760f, 110f), MenuUiBuilder.Ink, false);
            searching.gameObject.SetActive(false);

            // 右の列: 名前・QUICK MATCH・部屋を立てる・読み直す・戻る。
            InputField nameField = MenuUiBuilder.CreateInputField(panel, "Name", "NAME", top, new Vector2(RightColumn, -190f),
                new Vector2(RightWidth, 60f));
            var small = new Vector2(RightWidth, 66f);
            MenuOption quick = MenuUiBuilder.CreateMenuItem(panel, "Quick", "QUICK MATCH", top, new Vector2(RightColumn, -272f), small);
            MenuOption host = MenuUiBuilder.CreateMenuItem(panel, "HostPublic", "HOST PUBLIC ROOM", top, new Vector2(RightColumn, -350f), small);
            MenuOption refresh = MenuUiBuilder.CreateMenuItem(panel, "Refresh", "REFRESH", top, new Vector2(RightColumn, -428f), small);
            MenuOption back = MenuUiBuilder.CreateMenuItem(panel, "Back", "BACK", top, new Vector2(RightColumn, -526f), small);
            string[] subsEnglish = { "JOIN NOW", "OPEN A ROOM", "RELOAD", string.Empty };
            string[] subsJapanese = { "すぐ対戦", "公開の部屋", "読み直す", string.Empty };
            MenuOption[] options = { quick, host, refresh, back };
            for (int i = 0; i < options.Length; i++)
            {
                options[i].SetRecede(true, 0.82f);
                options[i].SetAccent(MenuAccents.Network, true);
                MenuUiBuilder.AddTextMotion(options[i], true, subsEnglish[i], subsJapanese[i]);
            }
            Text detail = MenuUiBuilder.CreateText(panel, "Detail", string.Empty, 24, FontStyle.Bold, TextAnchor.UpperLeft,
                top, new Vector2(RightColumn + 4f, -620f), new Vector2(RightWidth - 10f, 220f), MenuUiBuilder.Ink, false);
            detail.font = GameFonts.JapaneseBold;
            detail.horizontalOverflow = HorizontalWrapMode.Wrap;
            detail.lineSpacing = 1.15f;

            // 下: 今の様子。
            Text status = MenuUiBuilder.CreateText(panel, "Status", string.Empty, 24, FontStyle.Bold, TextAnchor.UpperLeft,
                top, new Vector2(114f, -760f), new Vector2(760f, 110f), MenuUiBuilder.Ink, false);
            status.font = GameFonts.JapaneseBold;
            status.horizontalOverflow = HorizontalWrapMode.Wrap;
            status.lineSpacing = 1.15f;
            MenuUiBuilder.CreateHint(panel,
                "Enter / A: join the room   QUICK MATCH: join or open a public room automatically   Esc / B: back",
                "Enter ／ A: 部屋に入る　　QUICK MATCH: 公開の部屋に自動で入る・なければ立てる　　Esc ／ B: 戻る");

            var screen = panel.gameObject.AddComponent<RoomListScreen>();
            SandboxWireSceneBuilder.SetReference(screen, "_title", title);
            SandboxWireSceneBuilder.SetReference(screen, "_nameField", nameField);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_rows", rows);
            SandboxWireSceneBuilder.SetReference(screen, "_listHeader", listHeader.gameObject);
            SandboxWireSceneBuilder.SetReference(screen, "_quick", quick);
            SandboxWireSceneBuilder.SetReference(screen, "_hostPublic", host);
            SandboxWireSceneBuilder.SetReference(screen, "_refresh", refresh);
            SandboxWireSceneBuilder.SetReference(screen, "_back", back);
            SandboxWireSceneBuilder.SetReference(screen, "_detail", detail);
            SandboxWireSceneBuilder.SetReference(screen, "_status", status);
            SandboxWireSceneBuilder.SetReference(screen, "_searching", searching);
            panel.gameObject.SetActive(false);
            return screen;
        }
    }
}
