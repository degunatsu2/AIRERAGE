using Airerage.Runtime.Data;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// 自分の戦績（docs/23 T10-15。NETWORK の下の PROFILE）の画面を作る: 左にメインメニューと同じ白い背景と見出し「PROFILE」、その下に
    /// タブ（OVERVIEW・CHARACTERS・HISTORY・ACHIEVEMENTS・CARD）と行のスクロール（行は実行中に札の元から複製する。リプレイの一覧と同じ並び）。
    /// 右に見出しの札と数字の説明の札、右下に横棒のグラフ（よく使うキャラクター・よく使う技・実績の進み具合）と、CARD のタブの札の見本（T10-27）。
    /// </summary>
    internal static class ProfileUiBuilder
    {
        // 行の札の大きさ（リプレイの一覧と同じ）。
        private static readonly Vector2 RowSize = new Vector2(760f, 64f);

        // 横棒のグラフ: 名前の幅・棒の幅・数の幅、行の高さ。
        private const float BarLabelWidth = 270f;
        private const float BarTrackWidth = 360f;
        private const float BarValueWidth = 150f;
        private const float BarRowHeight = 50f;

        // タブの字の大きさ。
        private const int TabFontSize = 19;

        // 札の見本の大きさと斜め。
        private static readonly Vector2 CardPreviewSize = new Vector2(600f, 150f);
        private const float CardPreviewSlant = 0.26f;

        public static ProfileScreen Create(Transform canvas, CharacterRoster roster)
        {
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "Profile");
            MainMenuPanel side = MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, new Vector2(0.49f, 1f), 0.5f, 0.43f, MenuAccents.Network);
            MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "PROFILE", 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -60f), new Vector2(1200f, 90f), MenuUiBuilder.Ink, false), MenuAccents.Network);

            // タブ（押すと切り替える。← → ／ LB RB でも）。今のタブの下に線。いちばん右のタブが白い背景の外へ出ない幅。
            // 字の幅に 22 の間をあける（2026-12-15 の画像で詰まっていた）。タブが 5 つになったので字を 21 → 19 に（T10-27）。
            string[] tabNames = ProfileScreen.TabNames;
            var tabs = new Object[tabNames.Length];
            float tabX = 96f;
            float firstWidth = 0f;
            for (int i = 0; i < tabNames.Length; i++)
            {
                Text tab = MenuUiBuilder.CreateText(panel, $"Tab{tabNames[i]}", tabNames[i], TabFontSize, FontStyle.BoldAndItalic,
                    TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(tabX, -160f), new Vector2(400f, 44f), MenuUiBuilder.Ink, false);
                // 字の幅（字体が読めないときは 1 文字 16 の見当）。
                float width = Mathf.Ceil(tab.preferredWidth > 1f ? tab.preferredWidth : tabNames[i].Length * 16f) + 6f;
                tab.rectTransform.sizeDelta = new Vector2(width, 44f);
                firstWidth = i == 0 ? width : firstWidth;
                tabX += width + 22f;
                tab.raycastTarget = true;
                Button button = tab.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                tabs[i] = tab;
            }
            Image line = MenuUiBuilder.CreateFill(panel, "TabLine", MenuAccents.Network, new Vector2(0f, 1f), new Vector2(0f, 1f));
            line.rectTransform.pivot = new Vector2(0f, 0.5f);
            line.rectTransform.anchoredPosition = new Vector2(96f, -200f);
            line.rectTransform.sizeDelta = new Vector2(firstWidth, 4f);
            line.raycastTarget = false;

            // 行のスクロール（札の左の縁を見出しの 1 文字目の線にそろえる）。
            var scrollPosition = new Vector2(44f, -214f);
            // スクロールバーは札の左（白い背景の上）。右の端だと 16:10 の画面で右の説明の札に重なった（2026-12-15）。
            var scrollSize = new Vector2(900f, 700f);
            RectTransform content = OnlineMenuUiBuilder.CreateScrollArea(panel, scrollPosition, scrollSize, out ScrollRect scroll, 24f);
            scroll.name = "ProfileScroll";
            scroll.gameObject.AddComponent<ScrollToSelection>();
            MenuOption template = MenuUiBuilder.CreateMenuItem(content, "RowTemplate", "ALL MATCHES", new Vector2(0f, 1f), Vector2.zero, RowSize);
            template.LabelText.fontSize = 26;
            template.SetShrinkToFit(true);
            template.SetRecede(true, 0.82f);
            template.SetAccent(MenuAccents.Network, true);
            MenuUiBuilder.AddTextMotion(template, true, "0W / 0", "0戦0勝");

            // 右: 見出しの札と数字の説明の札（リプレイの一覧と同じ位置）。
            HeadingPlate heading = MenuUiBuilder.CreateHeadingPlate(panel, "Heading", new Vector2(1f, 0.8f), new Vector2(1f, 0.5f),
                new Vector2(-80f, 0f), 112f, 64, 840f, 44f);
            DescriptionPlate description = MenuUiBuilder.CreateDescriptionPlate(panel, "DescriptionPlate", new Vector2(1f, 0.7f), new Vector2(-80f, 0f),
                840f, 22, false);

            // 右下: 横棒のグラフ（見出しと 3 本。名前・棒・数）。
            RectTransform bars = MenuUiBuilder.CreateFull(panel, "Bars");
            bars.anchorMin = bars.anchorMax = new Vector2(1f, 0f);
            bars.pivot = new Vector2(1f, 0f);
            bars.anchoredPosition = new Vector2(-80f, 150f);
            float barsWidth = BarLabelWidth + BarTrackWidth + BarValueWidth + 20f;
            bars.sizeDelta = new Vector2(barsWidth, 48f + ProfileScreen.BarCount * BarRowHeight);
            // 下地の暗い斜めの札（背景のステージの上でも白い字と色の棒が読めるように。2026-12-15 の画像で縞に重なっていた）。
            var backGo = new GameObject("BarsPlate", typeof(RectTransform));
            backGo.transform.SetParent(bars, false);
            var back = (RectTransform)backGo.transform;
            back.anchorMin = Vector2.zero;
            back.anchorMax = Vector2.one;
            back.offsetMin = new Vector2(-48f, -22f);
            back.offsetMax = new Vector2(28f, 14f);
            var plate = backGo.AddComponent<SlantedPlate>();
            plate.Configure(0.12f, 4f, new Color(0.09f, 0.1f, 0.16f, 1f), MenuAccents.Network);
            plate.ConfigureBack(1f, new Vector2(-12f, -10f));
            plate.raycastTarget = false;
            Text barsTitle = MenuUiBuilder.CreateText(bars, "BarsTitle", "MOST USED MOVES", 24, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), Vector2.zero, new Vector2(barsWidth, 40f), Color.white);
            barsTitle.font = GameFonts.JapaneseBold;
            var labels = new Object[ProfileScreen.BarCount];
            var fills = new Object[ProfileScreen.BarCount];
            var values = new Object[ProfileScreen.BarCount];
            for (int i = 0; i < ProfileScreen.BarCount; i++)
            {
                float y = -48f - i * BarRowHeight;
                Text label = MenuUiBuilder.CreateText(bars, $"BarLabel{i + 1}", "MOVE", 22, FontStyle.Bold, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(0f, y), new Vector2(BarLabelWidth, BarRowHeight - 8f), Color.white);
                label.font = GameFonts.JapaneseBold;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = 22;
                labels[i] = label;
                // 棒の下地（暗い札の上の薄い白）と塗り（左を軸に幅を変える）。
                Image track = MenuUiBuilder.CreateFill(bars, $"BarTrack{i + 1}", new Color(1f, 1f, 1f, 0.12f), new Vector2(0f, 1f), new Vector2(0f, 1f));
                track.rectTransform.pivot = new Vector2(0f, 0.5f);
                track.rectTransform.anchoredPosition = new Vector2(BarLabelWidth + 10f, y - (BarRowHeight - 8f) * 0.5f);
                track.rectTransform.sizeDelta = new Vector2(BarTrackWidth, 22f);
                Image fill = MenuUiBuilder.CreateFill(track.rectTransform, "Fill", MenuAccents.Network, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
                fill.rectTransform.pivot = new Vector2(0f, 0.5f);
                fill.rectTransform.anchoredPosition = Vector2.zero;
                fill.rectTransform.sizeDelta = new Vector2(BarTrackWidth, 22f);
                fills[i] = fill;
                Text value = MenuUiBuilder.CreateText(bars, $"BarValue{i + 1}", "0", 22, FontStyle.Bold, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(BarLabelWidth + BarTrackWidth + 20f, y), new Vector2(BarValueWidth, BarRowHeight - 8f), Color.white);
                value.font = GameFonts.JapaneseBold;
                values[i] = value;
            }
            bars.gameObject.SetActive(false);

            // 右下: 札の見本（CARD のタブ。今の札に、選んでいる称号か模様を当てた姿。L-2）。
            CardPreviewParts card = CreateCardPreview(panel);

            MenuUiBuilder.CreateHint(panel, ProfileScreen.HintEnglish, ProfileScreen.HintJapanese);

            var screen = panel.gameObject.AddComponent<ProfileScreen>();
            SandboxWireSceneBuilder.SetReference(screen, "_template", template);
            SandboxWireSceneBuilder.SetReference(screen, "_content", content);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_tabs", tabs);
            SandboxWireSceneBuilder.SetReference(screen, "_tabLine", line.rectTransform);
            SandboxWireSceneBuilder.SetReference(screen, "_heading", heading);
            SandboxWireSceneBuilder.SetReference(screen, "_description", description);
            SandboxWireSceneBuilder.SetReference(screen, "_panel", side);
            SandboxWireSceneBuilder.SetReference(screen, "_roster", roster);
            SandboxWireSceneBuilder.SetReference(screen, "_barsRoot", bars.gameObject);
            SandboxWireSceneBuilder.SetReference(screen, "_barsTitle", barsTitle);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_barLabels", labels);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_barFills", fills);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_barValues", values);
            card.Assign(screen);
            panel.gameObject.SetActive(false);
            return screen;
        }

        /// <summary>札の見本の部品（PROFILE の CARD のタブと、ショップの PATTERNS・TITLES のタブ）。</summary>
        internal struct CardPreviewParts
        {
            public GameObject Root;
            public SlantedPlate Plate;
            public CardPatternGraphic Pattern;
            public Text Name;
            public Text Title;

            /// <summary>画面 screen の _cardPreview〜 に設定する。</summary>
            public void Assign(Object screen)
            {
                SandboxWireSceneBuilder.SetReference(screen, "_cardPreview", Root);
                SandboxWireSceneBuilder.SetReference(screen, "_cardPreviewPlate", Plate);
                SandboxWireSceneBuilder.SetReference(screen, "_cardPreviewPattern", Pattern);
                SandboxWireSceneBuilder.SetReference(screen, "_cardPreviewName", Name);
                SandboxWireSceneBuilder.SetReference(screen, "_cardPreviewTitle", Title);
            }
        }

        /// <summary>右下の札の見本（暗い斜めの札・模様・名前・称号）を panel に作る（隠しておく）。</summary>
        internal static CardPreviewParts CreateCardPreview(RectTransform panel)
        {
            RectTransform preview = MenuUiBuilder.CreateFull(panel, "CardPreview");
            preview.anchorMin = preview.anchorMax = new Vector2(1f, 0f);
            preview.pivot = new Vector2(1f, 0f);
            preview.anchoredPosition = new Vector2(-120f, 170f);
            preview.sizeDelta = CardPreviewSize;
            Text caption = MenuUiBuilder.CreateText(preview, "Caption", "YOUR CARD", 20, FontStyle.BoldAndItalic, TextAnchor.LowerLeft,
                new Vector2(0f, 1f), new Vector2(24f, 34f), new Vector2(400f, 30f), Color.white);
            MenuUiBuilder.Localize(caption, "カードのプレビュー");
            var cardGo = new GameObject("CardPlate", typeof(RectTransform));
            cardGo.transform.SetParent(preview, false);
            var cardRect = (RectTransform)cardGo.transform;
            cardRect.anchorMin = Vector2.zero;
            cardRect.anchorMax = Vector2.one;
            cardRect.offsetMin = Vector2.zero;
            cardRect.offsetMax = Vector2.zero;
            var cardPlate = cardGo.AddComponent<SlantedPlate>();
            cardPlate.Configure(CardPreviewSlant, 4f, new Color(0.09f, 0.1f, 0.16f, 1f), MenuAccents.Network);
            cardPlate.ConfigureBack(1f, new Vector2(-12f, -10f));
            cardPlate.raycastTarget = false;
            var patternGo = new GameObject("Pattern", typeof(RectTransform));
            patternGo.transform.SetParent(cardRect, false);
            var patternRect = (RectTransform)patternGo.transform;
            patternRect.anchorMin = Vector2.zero;
            patternRect.anchorMax = Vector2.one;
            patternRect.offsetMin = Vector2.zero;
            patternRect.offsetMax = Vector2.zero;
            // 描く部品（CanvasRenderer）は CardPatternGraphic の RequireComponent で付く。
            var pattern = patternGo.AddComponent<CardPatternGraphic>();
            pattern.Configure(CardPreviewSlant, 4f, 14f);
            pattern.raycastTarget = false;
            Text cardName = MenuUiBuilder.CreateText(cardRect, "Name", "PLAYER", 44, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(70f, 18f), new Vector2(CardPreviewSize.x - 110f, 60f), Color.white);
            cardName.resizeTextForBestFit = true;
            cardName.resizeTextMinSize = 20;
            cardName.resizeTextMaxSize = 44;
            cardName.horizontalOverflow = HorizontalWrapMode.Wrap;
            Text cardTitle = MenuUiBuilder.CreateText(cardRect, "Title", "TITLE", 24, FontStyle.Bold, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(54f, -32f), new Vector2(CardPreviewSize.x - 110f, 34f), new Color(1f, 0.86f, 0.45f));
            preview.gameObject.SetActive(false);
            return new CardPreviewParts
            {
                Root = preview.gameObject,
                Plate = cardPlate,
                Pattern = pattern,
                Name = cardName,
                Title = cardTitle,
            };

        }
    }
}
