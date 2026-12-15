using Airerage.Net;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// リプレイの共有の画面（docs/23 T10-12。NETWORK の下の REPLAY SHARE）を作る: ネットワーク対戦の接続の画面と同じ全面の白い背景と見出し
    /// 「REPLAY SHARE」。左の列に SEND（送るリプレイを選ぶ）、RECEIVE（共有コードの欄・受け取る・見る）、OPEN FOLDER・BACK。右の列に
    /// 共有コードを大きく、送っているリプレイ、受け取りの進み具合の棒、今の様子の文。
    /// </summary>
    internal static class ReplayShareUiBuilder
    {
        // ネットワーク対戦の接続の画面と同じ（白い背景の帯の位置）。
        private const float FullBandLeft = 0.88f;
        private const float FullStripLeft = 0.83f;

        // 右の列の左端と幅（基準の 1920×1080 で）。
        private const float RightColumn = 880f;
        private const float RightWidth = 580f;

        public static ReplayShareScreen Create(Transform canvas)
        {
            var top = new Vector2(0f, 1f);
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "ReplayShare");
            AccentTint.Mark(MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, Vector2.one, FullBandLeft, FullStripLeft, MenuAccents.Network));
            MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "REPLAY SHARE", 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                top, new Vector2(90f, -60f), new Vector2(900f, 90f), MenuUiBuilder.Ink, false), MenuAccents.Network);

            var small = new Vector2(560f, 66f);
            Color headerColor = AccentTint.OnWhite(MenuAccents.Network);
            // 左の列: 送る・受け取る・フォルダ・戻る。
            MenuUiBuilder.MarkHeader(MenuUiBuilder.CreateText(panel, "SendTitle", "SEND", 30, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                top, new Vector2(110f, -190f), new Vector2(700f, 44f), headerColor, false), MenuAccents.Network);
            MenuOption send = MenuUiBuilder.CreateMenuItem(panel, "Send", "SEND A REPLAY", top, new Vector2(110f, -240f), small);
            MenuUiBuilder.MarkHeader(MenuUiBuilder.CreateText(panel, "ReceiveTitle", "RECEIVE", 30, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                top, new Vector2(110f, -350f), new Vector2(700f, 44f), headerColor, false), MenuAccents.Network);
            InputField code = MenuUiBuilder.CreateInputField(panel, "Code", "CODE", top, new Vector2(110f, -400f), new Vector2(700f, 60f));
            code.characterLimit = JoinCodes.MaxLength;
            code.contentType = InputField.ContentType.Alphanumeric;
            MenuOption receive = MenuUiBuilder.CreateMenuItem(panel, "Receive", "RECEIVE", top, new Vector2(110f, -482f), small);
            MenuOption watch = MenuUiBuilder.CreateMenuItem(panel, "Watch", "WATCH", top, new Vector2(110f, -560f), small);
            MenuOption folder = MenuUiBuilder.CreateMenuItem(panel, "OpenFolder", "OPEN FOLDER", top, new Vector2(110f, -658f), small);
            MenuOption back = MenuUiBuilder.CreateMenuItem(panel, "Back", "BACK", top, new Vector2(110f, -736f), small);
            string[] subsEnglish = { "GET A CODE", "WITH A CODE", "RECEIVED REPLAY", "FILES", string.Empty };
            string[] subsJapanese = { "コードを作る", "コードで受け取る", "受け取ったリプレイ", "ファイルで渡す", string.Empty };
            MenuOption[] options = { send, receive, watch, folder, back };
            for (int i = 0; i < options.Length; i++)
            {
                options[i].SetRecede(true, 0.82f);
                options[i].SetAccent(MenuAccents.Network, true);
                MenuUiBuilder.AddTextMotion(options[i], true, subsEnglish[i], subsJapanese[i]);
            }

            // 右の列: 共有コード（大きく）・送っているリプレイ・進み具合の棒・今の様子。16:10 の画面でも右の帯（上ほど右へ寄る）にかからない
            // ように、x 880〜1440 に収める。
            MenuUiBuilder.MarkHeader(MenuUiBuilder.CreateText(panel, "CodeTitle", "SHARE CODE", 30, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                top, new Vector2(RightColumn, -190f), new Vector2(560f, 44f), headerColor, false), MenuAccents.Network);
            Text codeText = MenuUiBuilder.CreateText(panel, "CodeText", "------", 104, FontStyle.Bold, TextAnchor.UpperLeft,
                top, new Vector2(RightColumn, -240f), new Vector2(RightWidth, 130f), MenuUiBuilder.Ink, false);
            codeText.font = GameFonts.LatinBlack;
            Text replay = MenuUiBuilder.CreateText(panel, "Replay", string.Empty, 26, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                top, new Vector2(RightColumn + 4f, -386f), new Vector2(RightWidth, 40f), headerColor, false);
            replay.font = GameFonts.JapaneseBold;
            Image frame = MenuUiBuilder.CreateFill(panel, "ProgressFrame", new Color(0.11f, 0.12f, 0.15f, 0.18f), top, top);
            frame.rectTransform.pivot = top;
            frame.rectTransform.anchoredPosition = new Vector2(RightColumn + 4f, -436f);
            frame.rectTransform.sizeDelta = new Vector2(RightWidth - 20f, 16f);
            Image fill = MenuUiBuilder.CreateFill(frame.transform, "Fill", MenuAccents.Network, Vector2.zero, new Vector2(0f, 1f));
            AccentTint.Mark(fill);
            frame.gameObject.SetActive(false);
            Text status = MenuUiBuilder.CreateText(panel, "Status", string.Empty, 24, FontStyle.Bold, TextAnchor.UpperLeft,
                top, new Vector2(RightColumn + 4f, -470f), new Vector2(RightWidth - 20f, 320f), MenuUiBuilder.Ink, false);
            status.font = GameFonts.JapaneseBold;
            status.horizontalOverflow = HorizontalWrapMode.Wrap;
            status.lineSpacing = 1.15f;
            MenuUiBuilder.CreateHint(panel,
                "SEND: choose a replay and tell the code to your friends.   RECEIVE: enter a friend's code.   Esc / B: back",
                "SEND: リプレイを選んで、出たコードを友だちに伝える　　RECEIVE: 友だちのコードを入れる　　Esc ／ B: 戻る");

            var screen = panel.gameObject.AddComponent<ReplayShareScreen>();
            SandboxWireSceneBuilder.SetReference(screen, "_send", send);
            SandboxWireSceneBuilder.SetReference(screen, "_codeField", code);
            SandboxWireSceneBuilder.SetReference(screen, "_receive", receive);
            SandboxWireSceneBuilder.SetReference(screen, "_watch", watch);
            SandboxWireSceneBuilder.SetReference(screen, "_openFolder", folder);
            SandboxWireSceneBuilder.SetReference(screen, "_back", back);
            SandboxWireSceneBuilder.SetReference(screen, "_code", codeText);
            SandboxWireSceneBuilder.SetReference(screen, "_replay", replay);
            SandboxWireSceneBuilder.SetReference(screen, "_status", status);
            SandboxWireSceneBuilder.SetReference(screen, "_progressFill", fill.rectTransform);
            SandboxWireSceneBuilder.SetReference(screen, "_progressFrame", frame.gameObject);
            panel.gameObject.SetActive(false);
            return screen;
        }
    }
}
