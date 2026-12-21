using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// ネットワークのランキング（docs/23 6.25。NETWORK の下の RANKING）の画面を作る: 左は PROFILE と同じ（白い背景・見出し・タブ・札のスクロール）と、
    /// RANKED のタブの自分の段位の札。右に見出しの札、表の台（上の帯・11 行）、下に自分の記録と差の札。
    /// </summary>
    internal static class RankingUiBuilder
    {
        private static readonly Vector2 RowSize = new Vector2(760f, 64f);
        private static readonly Color Dark = new Color(0.07f, 0.08f, 0.14f, 1f);
        private static readonly Color Soft = new Color(0.78f, 0.83f, 0.92f);

        // 右の表: 幅・右の余白・上の帯の高さ・1 行の高さ。
        private const float BoardWidth = 790f;
        private const float BoardRight = -76f;
        private const float BoardTop = -186f;
        private const float BoardHeader = 46f;
        private const float BoardRowHeight = 51f;
        private const float BoardPadding = 14f;

        public static RankingScreen Create(Transform canvas, CharacterRoster roster, StageCatalog stages)
        {
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "Ranking");
            MainMenuPanel side = MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, new Vector2(0.49f, 1f), 0.5f, 0.43f, MenuAccents.Network);
            MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "RANKING", 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -60f), new Vector2(1200f, 90f), MenuUiBuilder.Ink, false), MenuAccents.Network);

            // タブ（PROFILE と同じ作り）。
            var tabs = new Object[RankingScreen.TabNames.Length];
            float tabX = 96f;
            float firstWidth = 0f;
            for (int i = 0; i < tabs.Length; i++)
            {
                string label = RankingScreen.TabNames[i];
                Text tab = MenuUiBuilder.CreateText(panel, $"Tab{label.Replace(" ", string.Empty)}", label, 22, FontStyle.BoldAndItalic,
                    TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(tabX, -160f), new Vector2(400f, 44f), MenuUiBuilder.Ink, false);
                float width = Mathf.Ceil(tab.preferredWidth > 1f ? tab.preferredWidth : label.Length * 18f) + 6f;
                tab.rectTransform.sizeDelta = new Vector2(width, 44f);
                firstWidth = i == 0 ? width : firstWidth;
                tabX += width + 34f;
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

            // 左の札のスクロール。
            RectTransform content = OnlineMenuUiBuilder.CreateScrollArea(panel, new Vector2(44f, -214f), new Vector2(900f, 700f), out ScrollRect scroll, 24f);
            scroll.name = "RankingScroll";
            scroll.gameObject.AddComponent<ScrollToSelection>();
            MenuOption template = MenuUiBuilder.CreateMenuItem(content, "RowTemplate", "ATHLETIC", new Vector2(0f, 1f), Vector2.zero, RowSize);
            template.LabelText.fontSize = 26;
            template.SetShrinkToFit(true);
            template.SetRecede(true, 0.82f);
            template.SetAccent(MenuAccents.Network, true);
            MenuUiBuilder.AddTextMotion(template, true, "0:00.00", "0:00.00");

            // 自分の段位の札（RANKED のタブ。左の札 2 枚の下）。
            RectTransform own = CreateBox(panel, "OwnRank", new Vector2(0f, 1f), new Vector2(112f, -404f), new Vector2(700f, 330f));
            SlantedPlate ownPlate = CreatePlate(own, "Plate", 0.1f, 4f, Dark, MenuAccents.Network);
            ownPlate.ConfigureBack(1f, new Vector2(-12f, -10f));
            RawImage ownEmblem = CreateRaw(own, "Emblem", new Vector2(0f, 1f), new Vector2(40f, -20f), new Vector2(230f, 230f));
            Text ownStep = Label(own, "Step", "GOLD III", 38, TextAnchor.MiddleLeft, new Vector2(286f, -34f), new Vector2(390f, 50f), Color.white, true);
            Text ownRating = Label(own, "Rating", "1000 RP", 46, TextAnchor.MiddleLeft, new Vector2(286f, -88f), new Vector2(390f, 56f), Color.white, false);
            Image track = MenuUiBuilder.CreateFill(own, "GaugeTrack", new Color(1f, 1f, 1f, 0.14f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            track.rectTransform.pivot = new Vector2(0f, 1f);
            track.rectTransform.anchoredPosition = new Vector2(286f, -156f);
            track.rectTransform.sizeDelta = new Vector2(370f, 16f);
            Image gauge = MenuUiBuilder.CreateFill(track.rectTransform, "Gauge", MenuAccents.Network, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            gauge.rectTransform.pivot = new Vector2(0f, 0.5f);
            gauge.rectTransform.anchoredPosition = Vector2.zero;
            gauge.rectTransform.sizeDelta = new Vector2(370f, 16f);
            Text ownNext = Label(own, "Next", "50 RP TO GOLD II", 21, TextAnchor.MiddleLeft, new Vector2(286f, -180f), new Vector2(390f, 32f), Soft, true);
            Text ownStats = Label(own, "Stats", "0 / 0", 20, TextAnchor.UpperLeft, new Vector2(286f, -224f), new Vector2(390f, 92f), Soft, true);
            ownStats.lineSpacing = 1.15f;
            own.gameObject.SetActive(false);

            // 右: 見出しの札。
            HeadingPlate heading = MenuUiBuilder.CreateHeadingPlate(panel, "Heading", new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(BoardRight, -106f), 88f, 50, BoardWidth, 38f);

            // 右: 表の台。
            float rows = RankingScreen.BoardRows * RankingScreen.BoardRowStep + RankingScreen.OwnGap;
            var boardSize = new Vector2(BoardWidth, BoardHeader + rows + BoardPadding);
            RectTransform board = CreateBox(panel, "Board", new Vector2(1f, 1f), new Vector2(BoardRight, BoardTop), boardSize);
            SlantedPlate plate = CreatePlate(board, "Plate", 0f, 4f, Dark, MenuAccents.Network);
            Text mode = Label(board, "Mode", "TOP 10", 21, TextAnchor.MiddleLeft, new Vector2(24f, -4f), new Vector2(420f, BoardHeader - 6f), Color.white, true);
            mode.fontStyle = FontStyle.BoldAndItalic;
            Text total = Label(board, "Total", "0 PLAYERS", 19, TextAnchor.MiddleRight, new Vector2(BoardWidth - 324f, -4f), new Vector2(300f, BoardHeader - 6f),
                Soft, true);
            var boardRows = new Object[RankingScreen.BoardRows];
            for (int i = 0; i < boardRows.Length; i++)
            {
                boardRows[i] = CreateBoardRow(board, i);
            }
            Text message = MenuUiBuilder.CreateText(board, "Message", "LOADING...", 26, FontStyle.Bold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(BoardWidth - 80f, 120f), Soft);
            message.font = GameFonts.JapaneseBold;
            message.horizontalOverflow = HorizontalWrapMode.Wrap;

            // 右の下: 自分の記録と、すぐ上の人までの差。
            RectTransform footerRoot = CreateBox(panel, "Footer", new Vector2(1f, 1f), new Vector2(BoardRight, BoardTop - boardSize.y - 12f),
                new Vector2(BoardWidth, 58f));
            CreatePlate(footerRoot, "Plate", 0f, 3f, Dark, new Color(1f, 0.85f, 0.35f));
            Text footer = Label(footerRoot, "Text", "YOU: #1", 22, TextAnchor.MiddleCenter, new Vector2(18f, -4f), new Vector2(BoardWidth - 36f, 50f), Color.white, true);
            footer.resizeTextForBestFit = true;
            footer.resizeTextMinSize = 13;
            footer.resizeTextMaxSize = 22;
            footer.horizontalOverflow = HorizontalWrapMode.Wrap;
            footer.verticalOverflow = VerticalWrapMode.Truncate;

            MenuUiBuilder.CreateHint(panel, RankingScreen.HintEnglish, RankingScreen.HintJapanese);

            var screen = panel.gameObject.AddComponent<RankingScreen>();
            SandboxWireSceneBuilder.SetReference(screen, "_template", template);
            SandboxWireSceneBuilder.SetReference(screen, "_content", content);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_tabs", tabs);
            SandboxWireSceneBuilder.SetReference(screen, "_tabLine", line.rectTransform);
            SandboxWireSceneBuilder.SetReference(screen, "_panel", side);
            SandboxWireSceneBuilder.SetReference(screen, "_heading", heading);
            SandboxWireSceneBuilder.SetReference(screen, "_boardPlate", plate);
            SandboxWireSceneBuilder.SetReference(screen, "_boardMode", mode);
            SandboxWireSceneBuilder.SetReference(screen, "_boardTotal", total);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_boardRows", boardRows);
            SandboxWireSceneBuilder.SetReference(screen, "_message", message);
            SandboxWireSceneBuilder.SetReference(screen, "_footerRoot", footerRoot.gameObject);
            SandboxWireSceneBuilder.SetReference(screen, "_footer", footer);
            SandboxWireSceneBuilder.SetReference(screen, "_ownCard", own.gameObject);
            SandboxWireSceneBuilder.SetReference(screen, "_ownEmblem", ownEmblem);
            SandboxWireSceneBuilder.SetReference(screen, "_ownStep", ownStep);
            SandboxWireSceneBuilder.SetReference(screen, "_ownRating", ownRating);
            SandboxWireSceneBuilder.SetReference(screen, "_ownGauge", gauge);
            SandboxWireSceneBuilder.SetReference(screen, "_ownNext", ownNext);
            SandboxWireSceneBuilder.SetReference(screen, "_ownStats", ownStats);
            SandboxWireSceneBuilder.SetReference(screen, "_roster", roster);
            SandboxWireSceneBuilder.SetReference(screen, "_stages", stages);
            panel.gameObject.SetActive(false);
            return screen;
        }

        // 表の 1 行: 順位の札・絵・名前と小さな行・値・右端の小さな値。
        private static RankingRowView CreateBoardRow(RectTransform board, int index)
        {
            // 行の中の位置は、行の親（スクロールの代わりの箱）の上から数える。
            RectTransform area = index == 0 ? CreateBox(board, "Rows", new Vector2(0f, 1f), new Vector2(BoardPadding, -BoardHeader),
                new Vector2(BoardWidth - BoardPadding * 2f, RankingScreen.BoardRows * RankingScreen.BoardRowStep + RankingScreen.OwnGap))
                : (RectTransform)board.Find("Rows");
            float width = BoardWidth - BoardPadding * 2f;
            RectTransform row = CreateBox(area, $"Row{index + 1}", new Vector2(0f, 1f), new Vector2(0f, -index * RankingScreen.BoardRowStep),
                new Vector2(width, BoardRowHeight));
            Image back = MenuUiBuilder.CreateFill(row, "Back", new Color(1f, 1f, 1f, 0.05f), Vector2.zero, Vector2.one);
            back.raycastTarget = false;
            Image edge = MenuUiBuilder.CreateFill(row, "Edge", MenuAccents.Network, new Vector2(0f, 0f), new Vector2(0f, 1f));
            edge.rectTransform.pivot = new Vector2(0f, 0.5f);
            edge.rectTransform.sizeDelta = new Vector2(5f, 0f);
            edge.raycastTarget = false;
            RectTransform tileBox = CreateBox(row, "RankBox", new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(62f, 38f));
            tileBox.pivot = new Vector2(0f, 0.5f);
            SlantedPlate tile = CreatePlate(tileBox, "Tile", 0.2f, 2f, Dark, Color.white);
            Text rank = MenuUiBuilder.CreateText(tile.rectTransform, "Rank", "1", 23, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(60f, 36f), Color.white);
            rank.resizeTextForBestFit = true;
            rank.resizeTextMinSize = 12;
            rank.resizeTextMaxSize = 23;
            rank.horizontalOverflow = HorizontalWrapMode.Wrap;
            rank.verticalOverflow = VerticalWrapMode.Truncate;
            RawImage icon = CreateRaw(row, "Icon", new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(50f, 50f));
            // 名前はほかの人が付けた文字なので、飾りの記号を読まない。
            Text title = MenuUiBuilder.CreateText(row, "Name", "PLAYER", 22, FontStyle.Bold, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(150f, 8f),
                new Vector2(262f, 30f), Color.white);
            title.font = GameFonts.JapaneseBold;
            title.supportRichText = false;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 12;
            title.resizeTextMaxSize = 22;
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            Text detail = MenuUiBuilder.CreateText(row, "Detail", "STANDARD", 13, FontStyle.Bold, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f),
                new Vector2(150f, -15f), new Vector2(280f, 18f), Soft);
            detail.font = GameFonts.JapaneseBold;
            Text value = MenuUiBuilder.CreateText(row, "Value", "1:23.45", 26, FontStyle.Bold, TextAnchor.MiddleRight, new Vector2(0f, 0.5f),
                new Vector2(420f, 0f), new Vector2(200f, 40f), Color.white);
            Text extra = MenuUiBuilder.CreateText(row, "Side", "+0.00", 18, FontStyle.Bold, TextAnchor.MiddleRight, new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(120f, 30f), Soft);
            extra.font = GameFonts.JapaneseBold;
            row.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var view = row.gameObject.AddComponent<RankingRowView>();
            SandboxWireSceneBuilder.SetReference(view, "_back", back);
            SandboxWireSceneBuilder.SetReference(view, "_edge", edge);
            SandboxWireSceneBuilder.SetReference(view, "_tile", tile);
            SandboxWireSceneBuilder.SetReference(view, "_rank", rank);
            SandboxWireSceneBuilder.SetReference(view, "_icon", icon);
            SandboxWireSceneBuilder.SetReference(view, "_name", title);
            SandboxWireSceneBuilder.SetReference(view, "_detail", detail);
            SandboxWireSceneBuilder.SetReference(view, "_value", value);
            SandboxWireSceneBuilder.SetReference(view, "_side", extra);
            row.gameObject.SetActive(false);
            return view;
        }

        private static RectTransform CreateBox(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform box = MenuUiBuilder.CreateFull(parent, name);
            box.anchorMin = box.anchorMax = box.pivot = anchor;
            box.anchoredPosition = position;
            box.sizeDelta = size;
            return box;
        }

        private static SlantedPlate CreatePlate(RectTransform parent, string name, float slant, float border, Color fill, Color edge)
        {
            RectTransform rect = MenuUiBuilder.CreateFull(parent, name);
            var plate = rect.gameObject.AddComponent<SlantedPlate>();
            plate.Configure(slant, border, fill, edge);
            plate.raycastTarget = false;
            return plate;
        }

        private static RawImage CreateRaw(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = CreateBox(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }

        // 左上を基準に置く文字（japanese なら日本語の字体）。
        private static Text Label(RectTransform parent, string name, string text, int size, TextAnchor alignment, Vector2 position, Vector2 box, Color color,
            bool japanese)
        {
            Text label = MenuUiBuilder.CreateText(parent, name, text, size, FontStyle.Bold, alignment, new Vector2(0f, 1f), position, box, color);
            if (japanese)
            {
                label.font = GameFonts.JapaneseBold;
            }
            return label;
        }
    }
}
