using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// オプションの画面（OptionsScreen。docs/15 T6-9）を作る。左に縦に並んだ斜めの札（メインメニューと同じ形）。いちばん上で
    /// ページ（GENERAL ／ CONTROLS ／ ITEMS ／ ACCESSIBILITY）を切り替え、いちばん下に BACK。CONTROLS は操作ごとに、キーボードとゲームパッドの 2 つの札
    /// （アイテムの 4 つを足して 11 の操作。行を詰めた。2026-11-05）。ITEMS はアイテムのモードの項目（docs/20_item_plan.md）。
    /// </summary>
    internal static class OptionsUiBuilder
    {
        private static readonly string[] GeneralLabels =
        {
            "MASTER VOLUME", "BGM VOLUME", "SE VOLUME", "DISPLAY", "RESOLUTION", "VSYNC", "LANGUAGE",
        };
        private const float Left = 110f;
        private const float Width = 980f;
        private const float RowHeight = 60f;

        // GENERAL の項目の間隔（LANGUAGE を足して 7 つ。BACK に重ならないように詰めた。2026-10-27）。
        private const float GeneralStep = 64f;

        // CONTROLS の行の間隔と札の高さ（11 の操作が BACK に重ならないように）。
        private const float ControlStep = 44f;
        private const float ControlHeight = 40f;

        // CONTROLS の行を入れるスクロールの高さ（見出しの下から BACK の上まで）。
        private const float ControlsViewHeight = 548f;
        // 紙の面の右の端（画面の幅に対する割合）。
        private const float PanelRight = 0.71f;

        private static readonly string[] ItemLabels = { "ITEM MODE", "START ITEM COUNT", "DROP RATE" };

        // RULES の行の間隔と札の高さ（PRESET・10 の値・RESET PRESET の 12 行が BACK に重ならないように。docs/23 6.5・6.6）。
        private const float RuleStep = 46f;
        private const float RuleHeight = 42f;

        /// <summary>RULES のスクロールの見える高さ（PRESET の下から BACK の上まで）。</summary>
        private const float RulesViewHeight = 512f;

        // ACCESSIBILITY の項目（OptionsScreen.AccessRow の順。docs/23 T10-4）。
        private static readonly string[] AccessLabels = { "COLOR VISION", "SCREEN SHAKE", "FLASH", "HUD SIZE", "BUTTON PROMPTS", "MINIMAP" };

        public static OptionsScreen Create(Transform canvas, InputActionAsset inputActions)
        {
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "Options");
            // 左はメインメニューと同じ白い背景（帯は OPTIONS の色）、ボタンの外の文字は黒（2026-11-08）。
            AccentTint.Mark(MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, new Vector2(PanelRight, 1f), "OPTIONS", MenuUiBuilder.OptionsAccent));
            MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "OPTIONS", 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -60f), new Vector2(900f, 90f), MenuUiBuilder.Ink, false), MenuUiBuilder.OptionsAccent);
            var anchor = new Vector2(0f, 1f);

            MenuOption page = MenuUiBuilder.CreateMenuItem(panel, "Page", "PAGE", anchor, new Vector2(Left, -150f), new Vector2(Width, RowHeight));
            page.gameObject.AddComponent<OptionStepper>();
            Text pageValue = Value(page, "GENERAL");

            // GENERAL: 音量・画面の項目（左に名前、右に値）と、初めの値に戻す項目。
            RectTransform general = MenuUiBuilder.CreateFull(panel, "General");
            var generalRows = new Object[GeneralLabels.Length];
            var generalValues = new Object[GeneralLabels.Length];
            for (int i = 0; i < GeneralLabels.Length; i++)
            {
                MenuOption row = MenuUiBuilder.CreateMenuItem(general, GeneralLabels[i].Replace(" ", string.Empty), GeneralLabels[i], anchor,
                    new Vector2(Left, -235f - i * GeneralStep), new Vector2(Width, RowHeight));
                row.gameObject.AddComponent<OptionStepper>();
                generalRows[i] = row;
                generalValues[i] = Value(row, string.Empty);
            }
            // RANDOM で選ぶステージ（ステージ選択と同じ画面でチェックを付け外しする。ユーザーの要望、2026-10-26）と、その右に
            // サウンドテスト（L-5。docs/23 6.29。同じ行を左右に分ける。行を足すと BACK と重なるため）。
            const float halfWidth = (Width - 20f) * 0.5f;
            MenuOption randomStages = MenuUiBuilder.CreateMenuItem(general, "RandomStages", "RANDOM STAGES", anchor,
                new Vector2(Left, -235f - GeneralLabels.Length * GeneralStep), new Vector2(halfWidth, RowHeight));
            randomStages.SetShrinkToFit(true);
            MenuOption soundTest = MenuUiBuilder.CreateMenuItem(general, "SoundTest", "SOUND TEST", anchor,
                new Vector2(Left + halfWidth + 20f, -235f - GeneralLabels.Length * GeneralStep), new Vector2(halfWidth, RowHeight));
            soundTest.SetShrinkToFit(true);
            MenuOption resetGeneral = MenuUiBuilder.CreateMenuItem(general, "ResetGeneral", "RESET TO DEFAULT", anchor,
                new Vector2(Left, -235f - (GeneralLabels.Length + 1) * GeneralStep - 8f), new Vector2(Width, RowHeight));

            // CONTROLS: 見出し（キーボード・ゲームパッド）、操作ごとの名前と 2 つの札、元に戻す項目。行と元に戻す項目はスクロールの中
            // （画面に収まらない分はスクロールで見る。選んだ行が見える所まで動く。BACK と重ならないように。2026-11-06）。
            RectTransform controls = MenuUiBuilder.CreateFull(panel, "Controls");
            var scrollOrigin = new Vector2(Left - 30f, -244f);
            RectTransform controlRows = OnlineMenuUiBuilder.CreateScrollArea(controls, scrollOrigin, new Vector2(Width + 70f, ControlsViewHeight),
                out ScrollRect controlScroll, -1f, PanelRight);
            controlScroll.name = "ControlScroll";
            controlScroll.gameObject.AddComponent<ScrollToSelection>();
            const float keyX = Left + 330f;
            const float padX = Left + 700f;
            // 列の小見出しの左に「//」の印（D-92 の T7。2026-11-09）。
            MenuUiBuilder.MarkHeader(MenuUiBuilder.CreateText(controls, "KeyboardHeader", "KEYBOARD", 24, FontStyle.Bold, TextAnchor.MiddleLeft, anchor,
                new Vector2(keyX + 30f, -222f), new Vector2(320f, 36f), AccentTint.OnWhite(MenuUiBuilder.OptionsAccent), false), MenuUiBuilder.OptionsAccent);
            MenuUiBuilder.MarkHeader(MenuUiBuilder.CreateText(controls, "GamepadHeader", "GAMEPAD", 24, FontStyle.Bold, TextAnchor.MiddleLeft, anchor,
                new Vector2(padX + 30f, -222f), new Vector2(280f, 36f), AccentTint.OnWhite(MenuUiBuilder.OptionsAccent), false), MenuUiBuilder.OptionsAccent);
            int actions = BindingSettings.Actions.Length;
            var keyCells = new Object[actions];
            var padCells = new Object[actions];
            for (int i = 0; i < actions; i++)
            {
                // スクロールの中身の座標（左上から）。
                float y = -14f - i * ControlStep;
                MenuUiBuilder.CreateText(controlRows, $"{BindingSettings.Actions[i]}Label", BindingSettings.Labels[i], 26, FontStyle.BoldAndItalic,
                    TextAnchor.MiddleLeft, anchor, new Vector2(Left + 20f - scrollOrigin.x, y), new Vector2(300f, ControlHeight), MenuUiBuilder.Ink, false);
                MenuOption key = MenuUiBuilder.CreateMenuItem(controlRows, $"{BindingSettings.Actions[i]}Key", "-", anchor,
                    new Vector2(keyX - scrollOrigin.x, y), new Vector2(340f, ControlHeight));
                MenuOption pad = MenuUiBuilder.CreateMenuItem(controlRows, $"{BindingSettings.Actions[i]}Pad", "-", anchor,
                    new Vector2(padX - scrollOrigin.x, y), new Vector2(280f, ControlHeight));
                key.LabelText.fontSize = 26;
                pad.LabelText.fontSize = 26;
                key.SetSelectedShift(new Vector2(0f, 3f));
                pad.SetSelectedShift(new Vector2(0f, 3f));
                keyCells[i] = key;
                padCells[i] = pad;
            }
            MenuOption resetControls = MenuUiBuilder.CreateMenuItem(controlRows, "ResetControls", "RESET CONTROLS", anchor,
                new Vector2(Left - scrollOrigin.x, -14f - actions * ControlStep - 6f), new Vector2(Width, 52f));
            controlRows.sizeDelta = new Vector2(controlRows.sizeDelta.x, 14f + actions * ControlStep + 6f + 52f + 16f);
            controls.gameObject.SetActive(false);

            // ITEMS: アイテムのモード・初期アイテム数・ドロップ頻度と、初期アイテム・ドロップするアイテムを選ぶ画面へ（ユーザーの要望、2026-11-05）。
            RectTransform itemsPage = MenuUiBuilder.CreateFull(panel, "Items");
            var itemRows = new Object[ItemLabels.Length];
            var itemValues = new Object[ItemLabels.Length];
            for (int i = 0; i < ItemLabels.Length; i++)
            {
                MenuOption row = MenuUiBuilder.CreateMenuItem(itemsPage, ItemLabels[i].Replace(" ", string.Empty), ItemLabels[i], anchor,
                    new Vector2(Left, -235f - i * GeneralStep), new Vector2(Width, RowHeight));
                row.gameObject.AddComponent<OptionStepper>();
                itemRows[i] = row;
                itemValues[i] = Value(row, string.Empty);
            }
            MenuOption startItems = MenuUiBuilder.CreateMenuItem(itemsPage, "StartItems", "START ITEMS", anchor,
                new Vector2(Left, -235f - ItemLabels.Length * GeneralStep - 8f), new Vector2(Width, RowHeight));
            MenuOption dropItems = MenuUiBuilder.CreateMenuItem(itemsPage, "DropItems", "DROP ITEMS", anchor,
                new Vector2(Left, -235f - (ItemLabels.Length + 1) * GeneralStep - 8f), new Vector2(Width, RowHeight));
            itemsPage.gameObject.SetActive(false);

            // RULES: 試合のルールのプリセットと CUSTOM の値（docs/23 6.5。M-1・M-2）。
            RectTransform rulesPage = MenuUiBuilder.CreateFull(panel, "Rules");
            MenuOption rulePreset = MenuUiBuilder.CreateMenuItem(rulesPage, "Preset", "PRESET", anchor, new Vector2(Left, -235f),
                new Vector2(Width, RuleHeight));
            rulePreset.gameObject.AddComponent<OptionStepper>();
            Text rulePresetValue = Value(rulePreset, "STANDARD");
            // 値の項目と CUSTOM を戻す項目はスクロールの中（ミッションサバイバルの項目で画面に収まらなくなった。CONTROLS と同じ形。docs/23 6.7）。
            var ruleOrigin = new Vector2(Left - 30f, -270f);
            RectTransform ruleList = OnlineMenuUiBuilder.CreateScrollArea(rulesPage, ruleOrigin, new Vector2(Width + 70f, RulesViewHeight),
                out ScrollRect ruleScroll, -1f, PanelRight);
            ruleScroll.name = "RuleScroll";
            ruleScroll.gameObject.AddComponent<ScrollToSelection>();
            int ruleCount = OptionsScreen.RuleLabels.Length;
            var ruleRows = new Object[ruleCount];
            var ruleValues = new Object[ruleCount];
            for (int i = 0; i < ruleCount; i++)
            {
                string label = OptionsScreen.RuleLabels[i];
                MenuOption row = MenuUiBuilder.CreateMenuItem(ruleList, label.Replace(" ", string.Empty).Replace("-", string.Empty), label, anchor,
                    new Vector2(Left - ruleOrigin.x, -14f - i * RuleStep), new Vector2(Width, RuleHeight));
                row.gameObject.AddComponent<OptionStepper>();
                ruleRows[i] = row;
                ruleValues[i] = Value(row, string.Empty);
            }
            MenuOption resetRules = MenuUiBuilder.CreateMenuItem(ruleList, "ResetPreset", "RESET PRESET", anchor,
                new Vector2(Left - ruleOrigin.x, -14f - ruleCount * RuleStep - 6f), new Vector2(Width, RuleHeight));
            ruleList.sizeDelta = new Vector2(ruleList.sizeDelta.x, 14f + ruleCount * RuleStep + 6f + RuleHeight + 16f);
            rulesPage.gameObject.SetActive(false);

            // ACCESSIBILITY: 色覚の補正・画面の揺れ・光の点滅・試合の表示の大きさ・操作の説明の機器（docs/23 T10-4）・ミニマップ（T10-17）。
            RectTransform accessPage = MenuUiBuilder.CreateFull(panel, "Accessibility");
            var accessRows = new Object[AccessLabels.Length];
            var accessValues = new Object[AccessLabels.Length];
            for (int i = 0; i < AccessLabels.Length; i++)
            {
                MenuOption row = MenuUiBuilder.CreateMenuItem(accessPage, AccessLabels[i].Replace(" ", string.Empty), AccessLabels[i], anchor,
                    new Vector2(Left, -235f - i * GeneralStep), new Vector2(Width, RowHeight));
                row.gameObject.AddComponent<OptionStepper>();
                accessRows[i] = row;
                accessValues[i] = Value(row, string.Empty);
            }
            MenuOption resetAccess = MenuUiBuilder.CreateMenuItem(accessPage, "ResetAccessibility", "RESET ACCESSIBILITY", anchor,
                new Vector2(Left, -235f - AccessLabels.Length * GeneralStep - 8f), new Vector2(Width, RowHeight));
            // 項目の意味（白い背景の上の小さな説明。墨色）。
            Text accessNote = MenuUiBuilder.CreateText(accessPage, "AccessNote",
                "COLOR VISION: high-contrast player and team colors. SCREEN SHAKE / FLASH: strength of the effects. "
                + "HUD SIZE: size of the match display. BUTTON PROMPTS: AUTO follows the device in use. MINIMAP: map at the top left.",
                20, FontStyle.Normal, TextAnchor.UpperLeft, anchor, new Vector2(Left + 10f, -235f - (AccessLabels.Length + 1) * GeneralStep - 4f),
                new Vector2(Width - 20f, 96f), MenuUiBuilder.InkSoft, false);
            accessNote.horizontalOverflow = HorizontalWrapMode.Wrap;
            // 句読点を行の頭に置かずに折り返す（LineBreakText。日本語の文）。
            accessNote.gameObject.AddComponent<LineBreakText>();
            MenuUiBuilder.Localize(accessNote,
                "COLOR VISION: プレイヤーとチームを見分けやすい配色にする。SCREEN SHAKE ／ FLASH: 画面の揺れと光の強さ。"
                + "HUD SIZE: 試合中の表示の大きさ。BUTTON PROMPTS: AUTO は使用中の機器に合わせる。"
                + "MINIMAP: 画面左上の地図の表示。");
            accessPage.gameObject.SetActive(false);

            MenuOption back = MenuUiBuilder.CreateMenuItem(panel, "Back", "BACK", anchor, new Vector2(Left, -820f), new Vector2(Width, RowHeight));
            Text prompt = MenuUiBuilder.CreateText(panel, "Prompt", string.Empty, 28, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(90f, 125f), new Vector2(1100f, 44f), AccentTint.OnWhite(MenuUiBuilder.OptionsAccent), false);
            MenuUiBuilder.CreateHint(panel, "↑↓: select     ←→: change     Enter / A: OK     Esc / B: back", "↑↓:選択　←→:変更　　Enter ／ A: 決定　　Esc ／ B: 戻る");

            var screen = panel.gameObject.AddComponent<OptionsScreen>();
            SandboxWireSceneBuilder.SetReference(screen, "_inputActions", inputActions);
            SandboxWireSceneBuilder.SetReference(screen, "_page", page);
            SandboxWireSceneBuilder.SetReference(screen, "_pageValue", pageValue);
            SandboxWireSceneBuilder.SetReference(screen, "_generalPage", general.gameObject);
            SandboxWireSceneBuilder.SetReference(screen, "_controlsPage", controls.gameObject);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_generalRows", generalRows);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_generalValues", generalValues);
            SandboxWireSceneBuilder.SetReference(screen, "_resetGeneral", resetGeneral);
            SandboxWireSceneBuilder.SetReference(screen, "_randomStages", randomStages);
            SandboxWireSceneBuilder.SetReference(screen, "_soundTest", soundTest);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_keyCells", keyCells);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_padCells", padCells);
            SandboxWireSceneBuilder.SetReference(screen, "_resetControls", resetControls);
            SandboxWireSceneBuilder.SetReference(screen, "_itemsPage", itemsPage.gameObject);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_itemRows", itemRows);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_itemValues", itemValues);
            SandboxWireSceneBuilder.SetReference(screen, "_startItems", startItems);
            SandboxWireSceneBuilder.SetReference(screen, "_dropItems", dropItems);
            SandboxWireSceneBuilder.SetReference(screen, "_rulesPage", rulesPage.gameObject);
            SandboxWireSceneBuilder.SetReference(screen, "_rulePreset", rulePreset);
            SandboxWireSceneBuilder.SetReference(screen, "_rulePresetValue", rulePresetValue);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_ruleRows", ruleRows);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_ruleValues", ruleValues);
            SandboxWireSceneBuilder.SetReference(screen, "_resetRules", resetRules);
            SandboxWireSceneBuilder.SetReference(screen, "_accessPage", accessPage.gameObject);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_accessRows", accessRows);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_accessValues", accessValues);
            SandboxWireSceneBuilder.SetReference(screen, "_resetAccess", resetAccess);
            SandboxWireSceneBuilder.SetReference(screen, "_back", back);
            SandboxWireSceneBuilder.SetReference(screen, "_prompt", prompt);
            panel.gameObject.SetActive(false);
            // 設定の画面の札（タブ・行・ボタン）の縁と裏の札は OPTIONS のイメージカラー（2026-11-07）。
            foreach (MenuOption option in panel.GetComponentsInChildren<MenuOption>(true))
            {
                option.SetAccent(MenuUiBuilder.OptionsAccent, true);
            }
            // スクロールの印なども OPTIONS のイメージカラー（2026-11-08）。
            AccentTint.Apply(panel, MenuUiBuilder.OptionsAccent);
            return screen;
        }

        // 項目の右に寄せた値（「<」、真ん中に値、「>」）。値の左半分・右半分をクリックすると左右を入れたことになる（OptionArrow。
        // ユーザーの要望、2026-10-20）。項目に OptionStepper を付けてから呼ぶ。
        private static Text Value(MenuOption row, string text)
        {
            const float boxWidth = 400f;
            var box = new GameObject("ValueBox", typeof(RectTransform));
            box.transform.SetParent(row.transform, false);
            var rect = (RectTransform)box.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-40f, 0f);
            rect.sizeDelta = new Vector2(boxWidth, RowHeight);
            MenuUiBuilder.CreateText(box.transform, "Left", "<", 30, FontStyle.Bold, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f),
                new Vector2(10f, 0f), new Vector2(40f, RowHeight), MenuUiBuilder.OptionsAccent);
            MenuUiBuilder.CreateText(box.transform, "Right", ">", 30, FontStyle.Bold, TextAnchor.MiddleRight, new Vector2(1f, 0.5f),
                new Vector2(-10f, 0f), new Vector2(40f, RowHeight), MenuUiBuilder.OptionsAccent);
            Text value = MenuUiBuilder.CreateText(box.transform, "Value", text, 30, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(boxWidth - 100f, RowHeight), MenuUiBuilder.OptionsAccent);
            var stepper = row.GetComponent<OptionStepper>();
            for (int side = 0; side < 2; side++)
            {
                var zone = new GameObject(side == 0 ? "LeftArrow" : "RightArrow", typeof(RectTransform));
                zone.transform.SetParent(box.transform, false);
                var zoneRect = (RectTransform)zone.transform;
                zoneRect.anchorMin = new Vector2(side * 0.5f, 0f);
                zoneRect.anchorMax = new Vector2(side * 0.5f + 0.5f, 1f);
                zoneRect.offsetMin = Vector2.zero;
                zoneRect.offsetMax = Vector2.zero;
                // 透明なクリックの的。
                var image = zone.AddComponent<Image>();
                image.color = new Color(1f, 1f, 1f, 0f);
                zone.AddComponent<OptionArrow>().Configure(stepper, side == 0 ? -1 : 1);
            }
            return value;
        }
    }
}
