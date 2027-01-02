using Airerage.Runtime.Data;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// 日替わりのミッションとショップ（docs/23 T10-28。NETWORK の下の MISSIONS &amp; SHOP）の画面を作る。PROFILE と同じ並び:
    /// 左にメインメニューと同じ白い背景と見出し、タブ（MISSIONS・PATTERNS・TITLES・MUSIC・COLORS）と行のスクロール。右に見出しの札と説明の札、
    /// 右下に札の見本（PATTERNS・TITLES のタブ。PROFILE と同じ部品）。COLORS のタブは、右に色を着たキャラクターの 3D モデル、その左下に説明と色違いの見本
    /// （docs/15 6.85）。右上に持っているポイントの札（ショップの画面の決まりの場所）。
    /// </summary>
    internal static class MissionShopUiBuilder
    {
        // 行の札の大きさ（PROFILE と同じ）。
        private static readonly Vector2 RowSize = new Vector2(760f, 64f);

        // タブの字の大きさ（PROFILE と同じ）。

        // 右上のポイントの札。
        private static readonly Vector2 PointsSize = new Vector2(400f, 86f);

        // COLORS のタブの 3D モデルの絵: 真ん中（画面の右の端から）・大きさ・下の端（操作の説明の帯の上）。
        private const float ModelCenter = 276f;
        private static readonly Vector2 ModelSize = new Vector2(660f, 872f);

        // その左下にまとめる札（説明と色違いの見本）の右の端（画面の右の端から）と幅、いちばん下の高さ。
        private const float ColorsRight = 474f;
        private const float ColorsWidth = 476f;
        private const float ColorsBottom = 96f;
        private const float SwatchHeight = 146f;

        public static MissionShopScreen Create(Transform canvas, CharacterRoster roster)
        {
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "MissionShop");
            MainMenuPanel side = MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, new Vector2(0.56f, 1f), "MISSIONS", MenuAccents.Network);
            MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "MISSIONS & SHOP", 56, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -64f), new Vector2(1200f, 90f), MenuUiBuilder.Ink, false), MenuAccents.Network);

            // タブ（押すと切り替える。← → ／ LB RB でも）。
            string[] tabNames = MissionShopScreen.TabNames;
            TabBlade line = MenuUiBuilder.CreateTabs(panel, tabNames, 20, MenuAccents.Network, out Object[] tabs);

            // 行のスクロール（PROFILE と同じ位置。札の左の縁を見出しの 1 文字目の線にそろえる）。
            RectTransform content = OnlineMenuUiBuilder.CreateScrollArea(panel, new Vector2(44f, -214f), new Vector2(900f, 700f), out ScrollRect scroll, 24f);
            scroll.name = "ShopScroll";
            scroll.gameObject.AddComponent<ScrollToSelection>();
            MenuOption template = MenuUiBuilder.CreateMenuItem(content, "RowTemplate", "MISSION", new Vector2(0f, 1f), Vector2.zero, RowSize);
            template.LabelText.fontSize = 24;
            template.SetShrinkToFit(true);
            template.SetRecede(true, 0.82f);
            template.SetAccent(MenuAccents.Network, true);
            MenuUiBuilder.AddTextMotion(template, true, "0 / 3", "0 / 3");
            template.SetSubAlways(true);
            template.Sub.fontSize = 22;

            // 右: COLORS のタブの 3D モデル（見出しの札の後ろに立つ）。
            RectTransform modelRect = MenuUiBuilder.CreateFull(panel, "ColorModel");
            modelRect.anchorMin = modelRect.anchorMax = new Vector2(1f, 0f);
            modelRect.pivot = new Vector2(0.5f, 0f);
            modelRect.anchoredPosition = new Vector2(-ModelCenter, MenuUiBuilder.HintStripHeight);
            modelRect.sizeDelta = ModelSize;
            var picture = modelRect.gameObject.AddComponent<RawImage>();
            picture.enabled = false;
            SelectModelStage model = SelectModelStageBuilder.CreateShop(picture);
            modelRect.gameObject.AddComponent<ModelSpin>().Configure(model);

            // 右: 見出しの札と説明の札（PROFILE と同じ位置）。
            HeadingPlate heading = MenuUiBuilder.CreateHeadingPlate(panel, "Heading", 0.8f, 0f, 116f, 64, 900f, 46f);
            DescriptionPlate description = MenuUiBuilder.CreateDescriptionPlate(panel, "DescriptionPlate", new Vector2(1f, 0.7f), new Vector2(-80f, 0f),
                840f, 22, false);

            // 右上: 持っているポイント（暗い斜めの札に、小さな「POINTS」と大きな数）。
            RectTransform points = MenuUiBuilder.CreateFull(panel, "Points");
            points.anchorMin = points.anchorMax = new Vector2(1f, 1f);
            points.pivot = new Vector2(1f, 1f);
            points.anchoredPosition = new Vector2(-80f, -36f);
            points.sizeDelta = PointsSize;
            var plate = points.gameObject.AddComponent<SlantedPlate>();
            plate.Configure(0.3f, 4f, Skin.Ink, MenuAccents.Network);
            plate.ConfigureBack(1f, new Vector2(-10f, -8f));
            plate.raycastTarget = false;
            Text caption = MenuUiBuilder.CreateText(points, "Caption", "POINTS", 18, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(56f, -10f), new Vector2(200f, 26f), MenuAccents.Network, false);
            MenuUiBuilder.Localize(caption, "ポイント");
            Text value = MenuUiBuilder.CreateText(points, "Value", "0 P", 44, FontStyle.BoldAndItalic, TextAnchor.LowerRight,
                new Vector2(1f, 0f), new Vector2(-40f, 8f), new Vector2(PointsSize.x - 90f, 56f), Color.white, false);
            value.resizeTextForBestFit = true;
            value.resizeTextMinSize = 24;
            value.resizeTextMaxSize = 44;
            value.horizontalOverflow = HorizontalWrapMode.Wrap;

            // 右下: 札の見本（PATTERNS・TITLES のタブ。PROFILE の CARD と同じ部品）。
            ProfileUiBuilder.CardPreviewParts card = ProfileUiBuilder.CreateCardPreview(panel);

            // COLORS のタブ: 色違いの見本（上がいつもの色、下がこの品の色）と、その上の説明の札（下の端をそろえて上へ伸びる）。
            RectTransform colors = MenuUiBuilder.CreateFull(panel, "ColorPreview");
            colors.anchorMin = colors.anchorMax = new Vector2(1f, 0f);
            colors.pivot = new Vector2(1f, 0f);
            colors.anchoredPosition = new Vector2(-ColorsRight, ColorsBottom);
            colors.sizeDelta = new Vector2(ColorsWidth, SwatchHeight);
            var colorsPlate = colors.gameObject.AddComponent<SlantedPlate>();
            colorsPlate.Configure(Skin.Lean, 0f, Skin.Ink, MenuAccents.Network);
            colorsPlate.ConfigureBack(1f, new Vector2(-10f, -9f));
            colorsPlate.raycastTarget = false;
            const float swatchScale = 0.76f;
            const float swatchTop = 24f;
            const float swatchStep = 56f;
            // 左の余白。右には、いちばん長い色の名前（ULTRAVIOLET の日本語）が札の縁に触れない余白を残す。
            const float swatchLeft = 50f;
            PaletteSwatch before = CreatePaletteSwatch(colors, "Before", new Vector2(0f, 1f), new Vector2(swatchLeft, -swatchTop), 19, scale: swatchScale);
            PaletteSwatch after = CreatePaletteSwatch(colors, "After", new Vector2(0f, 1f), new Vector2(swatchLeft - swatchStep * Skin.Lean, -swatchTop - swatchStep), 19,
                scale: swatchScale);
            colors.gameObject.SetActive(false);
            DescriptionPlate colorDescription = MenuUiBuilder.CreateDescriptionPlate(panel, "ColorDescription", new Vector2(1f, 0f),
                new Vector2(-ColorsRight + (SwatchHeight + 26f) * Skin.Lean, ColorsBottom + SwatchHeight + 26f), ColorsWidth, 20, false);
            colorDescription.Plate.rectTransform.pivot = new Vector2(1f, 0f);
            colorDescription.gameObject.SetActive(false);

            Text hint = MenuUiBuilder.CreateHint(panel, MissionShopScreen.HintEnglish, MissionShopScreen.HintJapanese);

            var screen = panel.gameObject.AddComponent<MissionShopScreen>();
            SandboxWireSceneBuilder.SetReference(screen, "_template", template);
            SandboxWireSceneBuilder.SetReference(screen, "_content", content);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_tabs", tabs);
            SandboxWireSceneBuilder.SetReference(screen, "_tabLine", line.rectTransform);
            SandboxWireSceneBuilder.SetReference(screen, "_heading", heading);
            SandboxWireSceneBuilder.SetReference(screen, "_description", description);
            SandboxWireSceneBuilder.SetReference(screen, "_panel", side);
            SandboxWireSceneBuilder.SetReference(screen, "_roster", roster);
            SandboxWireSceneBuilder.SetReference(screen, "_points", value);
            card.Assign(screen);
            SandboxWireSceneBuilder.SetReference(screen, "_colorPreview", colors.gameObject);
            SandboxWireSceneBuilder.SetReference(screen, "_colorBefore", before);
            SandboxWireSceneBuilder.SetReference(screen, "_colorAfter", after);
            SandboxWireSceneBuilder.SetReference(screen, "_colorDescription", colorDescription);
            SandboxWireSceneBuilder.SetReference(screen, "_model", model);
            SandboxWireSceneBuilder.SetReference(screen, "_hint", hint.GetComponent<LocalizedText>());
            // 購入の前の確認（ゲームの終了の確認と同じ作り。この画面のいちばん手前）。
            SandboxWireSceneBuilder.SetReference(screen, "_dialog", MenuUiBuilder.CreateConfirmDialog(panel, "BuyConfirm", MenuAccents.Network));
            panel.gameObject.SetActive(false);
            return screen;
        }

        // 色の札の数（人型の 3D モデルは 6 色、ほかは 4 色まで）と、並びの幅・高さ・札の間。札の幅は、出す色の数に合わせて PaletteSwatch が決める。
        private const int ChipCount = 6;
        internal const float ChipsWidth = 266f;
        private const float ChipHeight = 56f;
        private const float ChipGap = 6f;
        private const float ChipSlant = Skin.Lean;

        // 名前を札の下に出すときの名前の高さ。
        private const float StackedLabelHeight = 40f;

        // 名前を札の下に出すときの、後ろの暗い札の余白。
        private const float StackedPadding = 16f;

        /// <summary>
        /// 色違いの見本（斜めの小さな札と名前）を parent に作る（ショップの COLORS とキャラクター選択の右の表示）。
        /// position は左上の位置。scale は札と名前の場所の大きさ。stacked なら名前を札の下に右寄せで出し（キャラクター選択。技の札の左の狭い所に収める）、そうでなければ右に出す。
        /// </summary>
        internal static PaletteSwatch CreatePaletteSwatch(Transform parent, string name, Vector2 anchor, Vector2 position, int labelSize,
            bool stacked = false, float scale = 1f)
        {
            float chipsWidth = ChipsWidth * scale;
            float chipHeight = ChipHeight * scale;
            float chipGap = ChipGap * scale;
            RectTransform root = MenuUiBuilder.CreateFull(parent, name);
            root.anchorMin = root.anchorMax = anchor;
            root.pivot = new Vector2(0f, 1f);
            root.anchoredPosition = position;
            root.sizeDelta = stacked ? new Vector2(chipsWidth, chipHeight + StackedLabelHeight) : new Vector2(chipsWidth + 266f * scale, chipHeight);
            if (stacked)
            {
                // キャラクター選択では、後ろに 3D モデルと色の帯と空が来るので、技の札と同じ暗い札に載せる（白い名前が読めるように）。
                // 札の左右の縁は、色の札の斜めの縁と平行に StackedPadding ずつ離す。
                RectTransform back = MenuUiBuilder.CreateFull(root, "Plate");
                back.anchorMin = back.anchorMax = back.pivot = new Vector2(0f, 1f);
                float below = StackedLabelHeight + StackedPadding;
                back.anchoredPosition = new Vector2(-StackedPadding - ChipSlant * below, StackedPadding);
                back.sizeDelta = new Vector2(chipsWidth + StackedPadding * 2f + ChipSlant * (below + StackedPadding),
                    chipHeight + StackedLabelHeight + StackedPadding * 2f);
                var dark = back.gameObject.AddComponent<SlantedPlate>();
                dark.Configure(ChipSlant, 0f, Skin.Ink, Color.clear);
                dark.raycastTarget = false;
            }
            var chips = new SlantedPlate[ChipCount];
            float chipWidth = (chipsWidth - chipGap * (ChipCount - 1)) / ChipCount;
            for (int i = 0; i < chips.Length; i++)
            {
                RectTransform chip = MenuUiBuilder.CreateFull(root, $"Chip{i + 1}");
                chip.anchorMin = chip.anchorMax = new Vector2(0f, 1f);
                chip.pivot = new Vector2(0f, 1f);
                chip.anchoredPosition = new Vector2(i * (chipWidth + chipGap), 0f);
                chip.sizeDelta = new Vector2(chipWidth, chipHeight);
                var plate = chip.gameObject.AddComponent<SlantedPlate>();
                plate.Configure(ChipSlant, 0f, Color.white, Color.clear);
                plate.raycastTarget = false;
                chips[i] = plate;
            }
            Text label = stacked
                ? MenuUiBuilder.CreateText(root, "Label", "DEFAULT", labelSize, FontStyle.BoldAndItalic, TextAnchor.MiddleRight,
                    new Vector2(0f, 1f), new Vector2(-ChipSlant * StackedLabelHeight * 0.5f, -chipHeight - 6f),
                    new Vector2(chipsWidth - ChipSlant * chipHeight, StackedLabelHeight), Color.white, false)
                : MenuUiBuilder.CreateText(root, "Label", "DEFAULT", labelSize, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(chipsWidth + 20f * scale, 0f), new Vector2(250f * scale, chipHeight), Color.white);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = labelSize;
            var swatch = root.gameObject.AddComponent<PaletteSwatch>();
            swatch.Configure(chips, label, chipsWidth, chipGap);
            return swatch;
        }
    }
}
