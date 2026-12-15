using Airerage.Runtime.Data;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// リプレイの一覧（docs/23 T10-10。SINGLE の下の REPLAYS）の画面を作る: 左にメインメニューと同じ白い背景と見出し「REPLAYS」、
    /// その下にタブ（RECENT・SAVED・TIME ATTACK）、リプレイの行のスクロール（行は実行中に札の元から複製する）。右にステージの名前の
    /// 見出しの札と、人・キャラクター・ルールの説明の札（ステージ選択と同じ並び）。
    /// </summary>
    internal static class ReplayUiBuilder
    {
        // 行の札の大きさ（ステージ選択の札より横長: 日時とステージの名前を 1 行に、札の右にモードと長さ）。
        private static readonly Vector2 RowSize = new Vector2(760f, 64f);

        public static ReplayListScreen Create(Transform canvas, CharacterRoster roster)
        {
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "Replays");
            MainMenuPanel side = MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, new Vector2(0.49f, 1f), 0.5f, 0.43f, MenuAccents.Single);
            MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "REPLAYS", 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -60f), new Vector2(1200f, 90f), MenuUiBuilder.Ink, false), MenuAccents.Single);

            // タブ（押すと切り替える。← → ／ LB RB でも）。今のタブの下に線。
            // いちばん右のタブが白い背景の帯（上ほど右へ寄る斜めの帯。タブの高さで x 約 586）にかからないように、字を小さめにして左へ詰める。
            // 受け取ったリプレイ（docs/23 T10-12）は短い INBOX（Orbitron 21px で幅 73。RECEIVED では 126 で帯にかかる）。
            string[] tabNames = { "RECENT", "SAVED", "TIME ATTACK", "INBOX" };
            float[] tabX = { 96f, 212f, 318f, 497f };
            float[] tabWidth = { 106f, 96f, 170f, 80f };
            var tabs = new Object[tabNames.Length];
            for (int i = 0; i < tabNames.Length; i++)
            {
                Text tab = MenuUiBuilder.CreateText(panel, $"Tab{tabNames[i].Replace(" ", string.Empty)}", tabNames[i], 21, FontStyle.BoldAndItalic,
                    TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(tabX[i], -160f), new Vector2(tabWidth[i], 44f), MenuUiBuilder.Ink, false);
                tab.raycastTarget = true;
                Button button = tab.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                // ナビゲーションで止まらない（行の上下の移動だけ）。
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                tabs[i] = tab;
            }
            Image line = MenuUiBuilder.CreateFill(panel, "TabLine", MenuAccents.Single, new Vector2(0f, 1f), new Vector2(0f, 1f));
            line.rectTransform.pivot = new Vector2(0f, 0.5f);
            line.rectTransform.anchoredPosition = new Vector2(tabX[0], -200f);
            line.rectTransform.sizeDelta = new Vector2(tabWidth[0], 4f);
            line.raycastTarget = false;

            // 行のスクロール（札の左の縁を見出しの 1 文字目の線にそろえる。ステージ選択と同じ）。
            var scrollPosition = new Vector2(44f, -214f);
            // スクロールバーは札の左（白い背景の上）。右の端だと 16:10 の画面で右の説明の札に重なった（2026-12-15）。
            var scrollSize = new Vector2(900f, 640f);
            RectTransform content = OnlineMenuUiBuilder.CreateScrollArea(panel, scrollPosition, scrollSize, out ScrollRect scroll, 24f);
            scroll.name = "ReplayScroll";
            scroll.gameObject.AddComponent<ScrollToSelection>();
            MenuOption template = MenuUiBuilder.CreateMenuItem(content, "RowTemplate", "--/-- --:--  STAGE", new Vector2(0f, 1f), Vector2.zero, RowSize);
            template.LabelText.fontSize = 26;
            template.SetShrinkToFit(true);
            template.SetRecede(true, 0.82f);
            template.SetAccent(MenuAccents.Single, true);
            MenuUiBuilder.AddTextMotion(template, true, "MODE 0:00", "MODE 0:00");

            // 右: ステージの名前と説明（ステージ選択と同じ見出しの札。説明の札は高さを文に合わせる）。
            HeadingPlate heading = MenuUiBuilder.CreateHeadingPlate(panel, "Heading", new Vector2(1f, 0.78f), new Vector2(1f, 0.5f),
                new Vector2(-80f, 0f), 112f, 64, 840f, 44f);
            DescriptionPlate description = MenuUiBuilder.CreateDescriptionPlate(panel, "DescriptionPlate", new Vector2(1f, 0.68f), new Vector2(-80f, 0f),
                840f, 24, false);
            // 案内（空・消す確認・残した、など）は、スクロールの下。
            Text note = AccentTint.MarkOnWhite(MenuUiBuilder.CreateText(panel, "Note", string.Empty, 24, FontStyle.BoldAndItalic,
                TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(110f, scrollPosition.y - scrollSize.y - 30f), new Vector2(900f, 40f),
                MenuUiBuilder.Accent));
            note.font = GameFonts.JapaneseBold;
            // 操作の説明（送るリプレイを選ぶとき〈REPLAY SHARE から〉は、画面が文を差し替える）。
            Text hint = MenuUiBuilder.CreateHint(panel, ReplayListScreen.HintEnglish, ReplayListScreen.HintJapanese);

            var screen = panel.gameObject.AddComponent<ReplayListScreen>();
            SandboxWireSceneBuilder.SetReference(screen, "_template", template);
            SandboxWireSceneBuilder.SetReference(screen, "_content", content);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_tabs", tabs);
            SandboxWireSceneBuilder.SetReference(screen, "_tabLine", line.rectTransform);
            SandboxWireSceneBuilder.SetReference(screen, "_heading", heading);
            SandboxWireSceneBuilder.SetReference(screen, "_description", description);
            SandboxWireSceneBuilder.SetReference(screen, "_panel", side);
            SandboxWireSceneBuilder.SetReference(screen, "_note", note);
            SandboxWireSceneBuilder.SetReference(screen, "_hint", hint);
            SandboxWireSceneBuilder.SetReference(screen, "_roster", roster);
            panel.gameObject.SetActive(false);
            return screen;
        }
    }
}
