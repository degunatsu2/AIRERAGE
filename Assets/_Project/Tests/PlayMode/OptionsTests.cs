using System;
using System.Collections;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Input;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// オプション（docs/15 T6-9。D-68）: メインメニューの OPTIONS から開き、左右で音量を変えるとすぐに当たって保存され、閉じると
    /// メインメニューの OPTIONS へ戻る。試合の BGM の音量に効く。キーの割り当ては、決定してから仮想のキーボード・ゲームパッドで
    /// 押したキーに変わり、同じキーの操作とは入れ替わり、試合の入力（InputSystemAdapter）に当たり、元に戻せる。
    /// </summary>
    public sealed class OptionsTests
    {
        private InputSettings.EditorInputBehaviorInPlayMode _savedBehavior;
        private InputSettings.BackgroundBehavior _savedBackground;

        [SetUp]
        public void SetUp()
        {
            GameSettings.DeleteSaved();
            ItemSettings.DeleteSaved();
            AccessibilitySettings.DeleteSaved();
            RuleSettings.DeleteSaved();
            _savedBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            _savedBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.DeleteSaved();
            ItemSettings.DeleteSaved();
            AccessibilitySettings.DeleteSaved();
            RuleSettings.DeleteSaved();
            InputPrompts.LastUsed = PromptDevice.Keyboard;
            AudioListener.volume = 1f;
            InputSystem.settings.editorInputBehaviorInPlayMode = _savedBehavior;
            InputSystem.settings.backgroundBehavior = _savedBackground;
        }

        [UnityTest]
        public IEnumerator Volumes_ChangeWithLeftRight_AreSaved_AndReachTheMatch()
        {
            MenuScreens menu = null;
            yield return OpenOptions(m => menu = m);
            OptionsScreen options = menu.OptionsScreen;
            Assert.That(options.ShowingControls, Is.False, "最初は GENERAL のページでない");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(options.Page.gameObject), "PAGE の項目を選んでいない");
            Assert.That(options.GeneralValue(OptionsScreen.Row.Master), Does.Contain("100%"));

            // 全体の音量を左で 3 回（70%）、BGM を 5 回（50%）。
            for (int i = 0; i < 3; i++)
            {
                Move(options.GeneralRow(OptionsScreen.Row.Master).gameObject, MoveDirection.Left);
            }
            for (int i = 0; i < 5; i++)
            {
                Move(options.GeneralRow(OptionsScreen.Row.Bgm).gameObject, MoveDirection.Left);
            }
            Assert.That(options.GeneralValue(OptionsScreen.Row.Master), Does.Contain("70%"));
            // 値の左半分のクリックで左、右半分のクリックで右（ユーザーの要望、2026-10-20）。
            OptionArrow[] arrows = options.GeneralRow(OptionsScreen.Row.Master).GetComponentsInChildren<OptionArrow>();
            Assert.That(arrows.Length, Is.EqualTo(2), "値の左右のクリックの的がない");
            Click(Array.Find(arrows, a => a.Direction < 0).gameObject);
            Assert.That(options.GeneralValue(OptionsScreen.Row.Master), Is.EqualTo("60%"), "左半分のクリックで下がらない");
            Click(Array.Find(arrows, a => a.Direction > 0).gameObject);
            Click(Array.Find(arrows, a => a.Direction > 0).gameObject);
            Assert.That(options.GeneralValue(OptionsScreen.Row.Master), Is.EqualTo("80%"), "右半分のクリックで上がらない");
            Click(Array.Find(arrows, a => a.Direction < 0).gameObject);
            Assert.That(AudioListener.volume, Is.EqualTo(0.7f).Within(1e-4f), "全体の音量がすぐに当たらない");
            Assert.That(GameSettings.Load().BgmVolume, Is.EqualTo(5), "変えた音量が保存されない");
            // 決定でも次の値へ（端から回る）。垂直同期は ON ↔ OFF。
            options.GeneralRow(OptionsScreen.Row.VSync).Button.onClick.Invoke();
            Assert.That(options.GeneralValue(OptionsScreen.Row.VSync), Does.Contain("OFF"));
            Assert.That(QualitySettings.vSyncCount, Is.EqualTo(0));
            options.GeneralRow(OptionsScreen.Row.VSync).Button.onClick.Invoke();

            // 戻る操作で閉じて、メインメニューの OPTIONS へ。
            options.Back.Button.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(menu.ShowingOptions, Is.False);
            Assert.That(menu.ShowingMain, Is.True, "閉じてもメインメニューに戻らない");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(menu.Options.gameObject), "OPTIONS の項目に戻らない");

            // 試合の BGM の音量に効く（BGM の元の音量 × 50%）。
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            flow.StartTraining(flow.Stages.Get(0));
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Training && !flow.IsLoading, 10f, "トレーニングにならない");
            var audio = UnityEngine.Object.FindFirstObjectByType<GameAudio>();
            Assert.That(audio.SeScale, Is.EqualTo(1f));
            Assert.That(audio.BgmVolume, Is.EqualTo(0.3f * 0.5f).Within(1e-3f), "試合の BGM に音量が効かない");
        }

        // 遊びやすさ（docs/23 6.4。A-5・A-6・A-7・U-8）: GENERAL の左の ACCESSIBILITY のページで、色覚・揺れ・光・表示の大きさ・操作の説明の
        // 機器が左右で変わってすぐ保存され、描く処理が読む AccessibilitySettings.Current にも当たる。操作の説明（右下）は選んだ機器のキーだけになる。
        // RESET ACCESSIBILITY で初めの値に戻る。
        [UnityTest]
        public IEnumerator Accessibility_RowsAreSaved_AndPromptsFollowTheDevice()
        {
            MenuScreens menu = null;
            yield return OpenOptions(m => menu = m);
            OptionsScreen options = menu.OptionsScreen;
            Move(options.Page.gameObject, MoveDirection.Left);
            Assert.That(options.CurrentPage, Is.EqualTo(OptionsScreen.PageKind.Access), "左で ACCESSIBILITY のページにならない");
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.ColorVision), Is.EqualTo("OFF"));
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.Shake), Is.EqualTo("100%"));
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.HudSize), Is.EqualTo("100%"));
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.Prompts), Is.EqualTo("AUTO"));
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.Minimap), Is.EqualTo("ON"), "ミニマップ（U-7）は初めは出す");

            Move(options.AccessRowOption(OptionsScreen.AccessRow.ColorVision).gameObject, MoveDirection.Right);
            for (int i = 0; i < 4; i++)
            {
                Move(options.AccessRowOption(OptionsScreen.AccessRow.Shake).gameObject, MoveDirection.Left);
            }
            Move(options.AccessRowOption(OptionsScreen.AccessRow.Flash).gameObject, MoveDirection.Left);
            Move(options.AccessRowOption(OptionsScreen.AccessRow.HudSize).gameObject, MoveDirection.Right);
            Move(options.AccessRowOption(OptionsScreen.AccessRow.HudSize).gameObject, MoveDirection.Right);
            Move(options.AccessRowOption(OptionsScreen.AccessRow.Prompts).gameObject, MoveDirection.Right);
            Move(options.AccessRowOption(OptionsScreen.AccessRow.Prompts).gameObject, MoveDirection.Right);
            Move(options.AccessRowOption(OptionsScreen.AccessRow.Minimap).gameObject, MoveDirection.Right);
            yield return null;
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.ColorVision), Is.EqualTo("RED-GREEN"));
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.Shake), Is.EqualTo("60%"));
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.Flash), Is.EqualTo("90%"));
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.HudSize), Is.EqualTo("130%"));
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.Prompts), Is.EqualTo("GAMEPAD"));
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.Minimap), Is.EqualTo("OFF"));

            AccessibilitySettings saved = AccessibilitySettings.Load();
            Assert.That(saved.ColorVision, Is.EqualTo(ColorVisionMode.RedGreen), "色覚が保存されない");
            Assert.That(saved.Shake, Is.EqualTo(6), "揺れが保存されない");
            Assert.That(saved.Flash, Is.EqualTo(9), "光が保存されない");
            Assert.That(saved.HudScale, Is.EqualTo(1.3f).Within(1e-4f), "表示の大きさが保存されない");
            Assert.That(saved.Prompts, Is.EqualTo(PromptDevice.Gamepad), "操作の説明の機器が保存されない");
            Assert.That(saved.Minimap, Is.False, "ミニマップの ON/OFF が保存されない");
            Assert.That(AccessibilitySettings.Current.Minimap, Is.False, "ミニマップの ON/OFF が描く処理の値に当たらない");
            Assert.That(AccessibilitySettings.Current.HudScale, Is.EqualTo(1.3f).Within(1e-4f), "描く処理が読む値に当たらない");
            Assert.That(InputPrompts.Active, Is.EqualTo(PromptDevice.Gamepad));

            // 右下の操作の説明は、ゲームパッドのボタンだけ（LocalizedText が次のフレームで入れ直す）。
            yield return null;
            Text hint = null;
            foreach (LocalizedText localized in options.GetComponentsInChildren<LocalizedText>(true))
            {
                if (localized.DevicePrompts && localized.gameObject.activeInHierarchy)
                {
                    hint = localized.GetComponent<Text>();
                }
            }
            Assert.That(hint, Is.Not.Null, "オプションの操作の説明が機器に合わせる文になっていない");
            Assert.That(hint.text, Does.Not.Contain("Enter"), $"ゲームパッドなのにキーボードのキーが出ている: {hint.text}");

            options.ResetAccess.Button.onClick.Invoke();
            yield return null;
            Assert.That(options.AccessValue(OptionsScreen.AccessRow.ColorVision), Is.EqualTo("OFF"), "RESET で戻らない");
            Assert.That(AccessibilitySettings.Current.HudScale, Is.EqualTo(1f), "RESET が描く処理の値に当たらない");
            Assert.That(AccessibilitySettings.Load().Prompts, Is.EqualTo(PromptDevice.Auto));
            Assert.That(AccessibilitySettings.Load().Minimap, Is.True, "RESET でミニマップが戻らない");
        }

        // 試合のルール（docs/23 6.5。M-1・M-2）: RULES のページで STANDARD は変えられず（案内が出る）、CUSTOM 1 を選ぶと値が左右で変わって
        // すぐ保存され、ローカル対戦（シングルモード）の試合のルールに入る。ステージの危険を切ると、危険は試合のワールドに入らず、
        // 見た目（StageZoneView）も止まる。RESET PRESET で STANDARD の値に戻る。
        [UnityTest]
        public IEnumerator Rules_CustomPreset_IsSaved_AndReachesTheLocalMatch()
        {
            MenuScreens menu = null;
            yield return OpenOptions(m => menu = m);
            OptionsScreen options = menu.OptionsScreen;
            Move(options.Page.gameObject, MoveDirection.Left);
            Move(options.Page.gameObject, MoveDirection.Left);
            Assert.That(options.CurrentPage, Is.EqualTo(OptionsScreen.PageKind.Rules), "ACCESSIBILITY の左が RULES でない");
            Assert.That(options.RulePresetValue, Is.EqualTo("STANDARD"));
            Assert.That(options.RuleValue(0), Is.EqualTo("3:00"));

            Move(options.RuleRow(0).gameObject, MoveDirection.Right);
            Assert.That(options.RuleValue(0), Is.EqualTo("3:00"), "STANDARD の値が変わった");
            Assert.That(options.PromptText, Does.Contain("STANDARD"), "STANDARD を変えようとしたときの案内が出ない");

            // STANDARD の次は MISSION（ミッションサバイバルの決まった値。変えられない。docs/23 6.7）。
            Move(options.RulePreset.gameObject, MoveDirection.Right);
            Assert.That(options.RulePresetValue, Is.EqualTo("MISSION (1)"), "MISSION は STANDARD と勝ち方だけ違う");
            Assert.That(options.RuleValue(10), Is.EqualTo("* MISSION"));
            Move(options.RuleRow(11).gameObject, MoveDirection.Right);
            Assert.That(options.RuleValue(11), Is.EqualTo("3 PTS"), "MISSION の値が変わった");
            Assert.That(options.PromptText, Does.Contain("MISSION"), "MISSION を変えようとしたときの案内が出ない");

            Move(options.RulePreset.gameObject, MoveDirection.Right);
            Assert.That(options.RulePresetValue, Is.EqualTo("CUSTOM 1"));
            Move(options.RuleRow(0).gameObject, MoveDirection.Right);
            Move(options.RuleRow(0).gameObject, MoveDirection.Right);
            Move(options.RuleRow(7).gameObject, MoveDirection.Right);
            Assert.That(options.RuleValue(0), Is.EqualTo("* 5:00"), "変えた値に印が付かない");
            Assert.That(options.RuleValue(7), Is.EqualTo("* OFF"));
            Assert.That(options.RulePresetValue, Is.EqualTo("CUSTOM 1 (2)"), "変えた項目の数が出ない");
            RuleSettings saved = RuleSettings.Load();
            Assert.That(saved.Preset, Is.EqualTo(RuleSettings.FirstCustom), "プリセットが保存されない");
            Assert.That(saved.Active.Time, Is.EqualTo(3), "制限時間が保存されない");
            Assert.That(saved.Active.Hazards, Is.False, "ステージの危険が保存されない");

            options.Back.Button.onClick.Invoke();
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            StageDefinition volcano = null;
            foreach (StageDefinition stage in flow.Stages.Stages)
            {
                volcano = stage.SceneName == "Stage_Volcano" ? stage : volcano;
            }
            Assert.That(volcano, Is.Not.Null, "火口のステージがない");
            var players = new[]
            {
                LocalPlayerSetup.Cpu(0, Airerage.Core.Ai.CpuLevel.Easy), LocalPlayerSetup.Cpu(1, Airerage.Core.Ai.CpuLevel.Easy),
            };
            flow.StartLocal(volcano, players, timed: true, single: true);
            LocalMatchRunner runner = null;
            yield return WaitFor(() =>
            {
                runner = UnityEngine.Object.FindFirstObjectByType<LocalMatchRunner>();
                return flow.Current == GameFlow.FlowScreen.Local && !flow.IsLoading && runner != null && runner.World != null;
            }, 20f, "ローカル対戦にならない");
            Airerage.Core.Match.MatchRules rules = runner.World.Rules;
            Assert.That(rules.DurationTicks, Is.EqualTo(5 * 60 * 60), "CUSTOM 1 の制限時間が試合に入らない");
            Assert.That(rules.StageHazards, Is.False, "ステージの危険の OFF が試合に入らない");
            foreach (Airerage.Core.Simulation.StageZone zone in runner.World.Zones)
            {
                Assert.That(Airerage.Core.Simulation.StageHazardRules.IsHazard(zone), Is.False, $"危険（{zone.Kind}）が試合のワールドに残っている");
            }
            int hiddenViews = 0;
            foreach (Airerage.Runtime.Presentation.StageZoneView view in UnityEngine.Object.FindObjectsByType<Airerage.Runtime.Presentation.StageZoneView>(
                         FindObjectsSortMode.None))
            {
                if (!view.IsCopy && Airerage.Core.Simulation.StageHazardRules.IsHazard(view.GetComponent<StageZoneAuthoring>().ToZone()))
                {
                    Assert.That(view.enabled, Is.False, $"危険の見た目（{view.name}）が止まっていない");
                    hiddenViews++;
                }
            }
            Assert.That(hiddenViews, Is.GreaterThan(0), "火口に危険の見た目が見つからない");

            RuleSettings settings = RuleSettings.Load();
            settings.ResetPreset();
            Assert.That(RuleSettings.Load().Active, Is.EqualTo(Airerage.Core.Match.CustomRules.Standard), "RESET PRESET で戻らない");
        }

        // アイテムのモード（docs/20_item_plan.md）: ITEMS のページで値が変わって保存され、START ITEMS で選んだアイテムの左に Z・X・C、
        // 上限まで、もう一度で外れ、カーソルで効果のポップアップ。DROP ITEMS でチェックを外せ、すべて外すと閉じられない。閉じると ITEMS へ戻る。
        [UnityTest]
        public IEnumerator Items_ModeAndStartItemsAndDropPool_AreSaved()
        {
            MenuScreens menu = null;
            yield return OpenOptions(m => menu = m);
            OptionsScreen options = menu.OptionsScreen;
            // GENERAL の左は ACCESSIBILITY（いちばん後ろのページ）、その左が RULES、その左が ITEMS。
            Move(options.Page.gameObject, MoveDirection.Left);
            Assert.That(options.CurrentPage, Is.EqualTo(OptionsScreen.PageKind.Access), "左で ACCESSIBILITY のページにならない");
            Move(options.Page.gameObject, MoveDirection.Left);
            Assert.That(options.CurrentPage, Is.EqualTo(OptionsScreen.PageKind.Rules), "もう一度の左で RULES のページにならない");
            Move(options.Page.gameObject, MoveDirection.Left);
            Assert.That(options.CurrentPage, Is.EqualTo(OptionsScreen.PageKind.Items), "3 回目の左で ITEMS のページにならない");
            Move(options.ItemRowOption(OptionsScreen.ItemRow.Mode).gameObject, MoveDirection.Right);
            Move(options.ItemRowOption(OptionsScreen.ItemRow.Mode).gameObject, MoveDirection.Right);
            Move(options.ItemRowOption(OptionsScreen.ItemRow.StartCount).gameObject, MoveDirection.Left);
            Assert.That(ItemSettings.Load().Mode, Is.EqualTo(Airerage.Core.Items.ItemMode.PreItem), "モードが保存されない");
            Assert.That(ItemSettings.Load().StartCount, Is.EqualTo(2), "初期アイテム数が保存されない");

            options.StartItems.Button.onClick.Invoke();
            yield return null;
            yield return null;
            ItemSelectScreen items = menu.ItemSelect;
            Assert.That(menu.ShowingItemSelect, Is.True, "START ITEMS で選ぶ画面が出ない");
            Assert.That(items.PopupName, Is.Not.Empty, "カーソルのアイテムの効果が出ない");
            items.Option(10).Button.onClick.Invoke();
            items.Option(0).Button.onClick.Invoke();
            items.Option(14).Button.onClick.Invoke();
            Assert.That(items.Picks.Count, Is.EqualTo(2), "上限（2）を超えて選べる");
            Assert.That(items.KeyShown(10), Is.EqualTo("Z"));
            Assert.That(items.KeyShown(0), Is.EqualTo("X"));
            Assert.That(items.KeyShown(14), Is.Empty);
            items.Option(10).Button.onClick.Invoke();
            Assert.That(items.KeyShown(0), Is.EqualTo("Z"), "外したら後ろのアイテムが詰まらない");
            Assert.That(ItemSettings.Load().StartItems[0], Is.EqualTo(Airerage.Core.Items.ItemId.QuickBooster), "選んだアイテムが保存されない");

            // ランダムセレクト（2026-11-05）: 選ぶとほかの選択が外れて保存され、アイテムを選ぶとランダムが外れる。
            Assert.That(items.RandomOption.gameObject.activeSelf, Is.True, "初期アイテムの画面に RANDOM がない");
            items.RandomOption.Button.onClick.Invoke();
            Assert.That(items.RandomPicked, Is.True, "RANDOM を選べない");
            Assert.That(items.RandomShown, Is.True, "RANDOM のチェックが付かない");
            Assert.That(items.KeyShown(0), Is.Empty, "RANDOM を選んでもほかの選択が外れない");
            Assert.That(ItemSettings.Load().RandomStart, Is.True, "RANDOM が保存されない");
            Assert.That(ItemSettings.Load().StartItemsUpTo(2), Is.EqualTo(new[] { Airerage.Core.Items.ItemId.Random }));
            items.Option(1).Button.onClick.Invoke();
            Assert.That(items.RandomPicked, Is.False, "アイテムを選んでも RANDOM が外れない");
            Assert.That(items.KeyShown(1), Is.EqualTo("Z"));
            Assert.That(ItemSettings.Load().RandomStart, Is.False);

            // 下の方の札（最後のアクティブアイテム）にカーソルを動かすと、見える所までスクロールする。
            Assert.That(items.ScrollOffset, Is.EqualTo(0f).Within(0.5f), "初めはいちばん上");
            items.Option(Airerage.Core.Items.ItemCatalog.Count - 1).Button.Select();
            yield return null;
            Assert.That(items.ScrollOffset, Is.GreaterThan(100f), "下の札を選んでもスクロールしない");
            Assert.That(items.PopupName, Is.EqualTo(Airerage.Runtime.Presentation.ItemTexts.Name(Airerage.Core.Items.ItemCatalog.At(Airerage.Core.Items.ItemCatalog.Count - 1))));
            items.Done.Button.onClick.Invoke();
            yield return null;
            Assert.That(menu.ShowingOptions, Is.True, "閉じてもオプションへ戻らない");
            Assert.That(options.CurrentPage, Is.EqualTo(OptionsScreen.PageKind.Items));

            options.DropItems.Button.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(items.RandomOption.gameObject.activeSelf, Is.False, "ドロップするアイテムの画面に RANDOM が出ている");
            Assert.That(items.CheckShown(3), Is.True, "初めはすべてにチェックが付いていない");
            items.Option(3).Button.onClick.Invoke();
            Assert.That(items.CheckShown(3), Is.False);
            Assert.That(ItemSettings.Load().DropPool & Airerage.Core.Items.ItemCatalog.Bit(Airerage.Core.Items.ItemId.QuickBoosterEx), Is.EqualTo(0UL),
                "外したアイテムが保存されない");
            // すべて外す ／ すべてチェック（2026-11-06）。0 個の間は閉じられない。チェックの箱は札が選ばれて動いても動かない。
            Assert.That(items.CheckAllOption.gameObject.activeSelf, Is.True, "ドロップするアイテムの画面にすべてチェックの札がない");
            items.UncheckAllOption.Button.onClick.Invoke();
            Assert.That(items.CheckShown(0), Is.False, "すべて外すで外れない");
            items.Close();
            yield return null;
            Assert.That(menu.ShowingItemSelect, Is.True, "チェックが 0 個なのに閉じた");
            items.CheckAllOption.Button.onClick.Invoke();
            Assert.That(items.CheckShown(3), Is.True, "すべてチェックで付かない");
            Assert.That(ItemSettings.Load().DropPool, Is.EqualTo(Airerage.Core.Items.ItemCatalog.AllMask), "すべてチェックが保存されない");
            Transform box = items.Option(5).transform.Find("Check");
            Vector3 before = box.position;
            items.Option(5).Button.Select();
            yield return null;
            Assert.That(box.position.x, Is.EqualTo(before.x).Within(0.5f), "札を選ぶとチェックの箱まで動く");
            items.Close();
            yield return null;
            Assert.That(menu.ShowingOptions, Is.True);
        }

        [UnityTest]
        public IEnumerator Language_SwitchesTheStageDescriptions_BetweenJapaneseAndEnglish()
        {
            MenuScreens menu = null;
            yield return OpenOptions(m => menu = m);
            OptionsScreen options = menu.OptionsScreen;
            // 初めは日本語（ユーザーの要望、2026-10-27）。ステージ選択と同じ画面（RANDOM STAGES）の説明は日本語。
            Assert.That(options.GeneralValue(OptionsScreen.Row.Language), Is.EqualTo(OptionsScreen.JapaneseLabel), "初めが日本語でない");
            StageSelectScreen stages = menu.StageSelect;
            yield return OpenRandomStages(options);
            Assert.That(stages.Highlighted, Is.Not.Null, "前提: ステージにカーソルがある");
            // ステージの説明は出さない（2026-11-26 の要望: 右はステージの名前だけ）。
            Assert.That(stages.ShownDescription, Is.Empty, "ステージの説明が出ている");
            Assert.That(stages.DescriptionPlate, Is.Null, "ステージの説明の札が残っている");
            // 札の左の縁（斜めなので、縦の真ん中）は見出しの 1 文字目の線（画面の左から 122。docs/15 6.84）。チェックの箱も画面の中。
            var firstPlate = (RectTransform)stages.Option(0).transform;
            Vector3[] corners = new Vector3[4];
            firstPlate.GetWorldCorners(corners);
            var panelRect = (RectTransform)stages.transform;
            Vector2 local = panelRect.InverseTransformPoint(corners[0]);
            Assert.That(local.x - panelRect.rect.xMin + firstPlate.rect.height * Airerage.Runtime.UI.Shapes.Skin.Lean * 0.5f, Is.EqualTo(122f).Within(2f), "ステージの札の左の縁が見出しの 1 文字目にそろっていない");
            stages.Option(0).OnCancel(null);
            yield return null;

            // 決定（左右でも）で ENGLISH に切り替わって保存され、説明が英語になる。ほかの表示は英語のまま。
            options.GeneralRow(OptionsScreen.Row.Language).Button.onClick.Invoke();
            Assert.That(options.GeneralValue(OptionsScreen.Row.Language), Is.EqualTo(OptionsScreen.EnglishLabel));
            Assert.That(GameSettings.LoadLanguage(), Is.EqualTo(GameLanguage.English), "言語が保存されない");
            yield return OpenRandomStages(options);
            Assert.That(stages.ShownDescription, Is.Empty, "ステージの説明が出ている");
            stages.Option(0).OnCancel(null);
            yield return null;

            // キャラクター選択のハッシュタグと技の説明も英語（2026-10-27）。
            options.Close();
            yield return null;
            menu.Training.Button.onClick.Invoke();
            yield return null;
            yield return null;
            CharacterSelectScreen characters = menu.CharacterSelect;
            Assert.That(menu.ShowingCharacterSelect, Is.True, "前提: キャラクター選択");
            Assert.That(characters.ShownTags(0), Does.StartWith("#"));
            Assert.That(characters.ShownTags(0), Does.Not.Match("[ぁ-ヿ一-龯]"), "ハッシュタグが英語にならない");

            // 日本語に戻す。
            GameSettings settings = GameSettings.Load();
            settings.Language = GameLanguage.Japanese;
            settings.Save();
            Assert.That(GameSettings.LoadLanguage(), Is.EqualTo(GameLanguage.Japanese));
        }

        // オプションから RANDOM STAGES（ステージ選択と同じ画面）を開き、ステージにカーソルが来るのを待つ。
        private static IEnumerator OpenRandomStages(OptionsScreen options)
        {
            options.RandomStages.Button.onClick.Invoke();
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Bindings_ChangeWithAKeyPress_Swap_ReachTheMatchInput_AndReset()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var mouse = InputSystem.AddDevice<Mouse>();
            InputActionAsset asset = null;
            try
            {
                MenuScreens menu = null;
                yield return OpenOptions(m => menu = m);
                OptionsScreen options = menu.OptionsScreen;
                Move(options.Page.gameObject, MoveDirection.Right);
                Assert.That(options.ShowingControls, Is.True, "左右で CONTROLS のページにならない");
                int jump = Array.IndexOf(BindingSettings.Actions, "Jump");
                int attack = Array.IndexOf(BindingSettings.Actions, "Attack");
                int wire = Array.IndexOf(BindingSettings.Actions, "Wire");
                Assert.That(options.KeyCell(jump).Label, Is.EqualTo("SPACE"));
                // ゲームパッドの初めの割り当て（ユーザーの指定、2026-11-05）: ジャンプ L1（LB）、攻撃 B、アイテムは X と十字キー。
                Assert.That(options.PadCell(jump).Label, Is.EqualTo("LB"));
                Assert.That(options.PadCell(attack).Label, Is.EqualTo("B"));
                Assert.That(options.PadCell(Array.IndexOf(BindingSettings.Actions, "Item1")).Label, Is.EqualTo("X+LEFT"));
                Assert.That(options.PadCell(Array.IndexOf(BindingSettings.Actions, "ItemDrop")).Label, Is.EqualTo("X+A+D-PAD"));
                // 攻撃とワイヤーのキーボードの列は、マウスのボタン（ユーザーの要望、2026-10-20）。
                Assert.That(options.KeyCell(attack).Label, Is.EqualTo("RIGHT CLICK"));
                Assert.That(options.KeyCell(wire).Label, Is.EqualTo("LEFT CLICK"));

                // ジャンプのキーを L に。
                options.KeyCell(jump).Button.onClick.Invoke();
                Assert.That(options.IsRebinding, Is.True, "決定してもキーの変更が始まらない");
                Assert.That(options.PromptText, Does.Contain(Loc.T("PRESS A KEY OR MOUSE BUTTON", "キーかマウスのボタンを押してください")));
                yield return Press(keyboard, Key.L);
                yield return WaitFor(() => !options.IsRebinding, 2f, "キーを押しても変更が終わらない");
                Assert.That(options.KeyCell(jump).Label, Is.EqualTo("L"));

                // 攻撃のキーを L に: ジャンプと入れ替わる（ジャンプは攻撃の前の右クリック）。
                yield return WaitSeconds(0.3f);
                options.KeyCell(attack).Button.onClick.Invoke();
                yield return Press(keyboard, Key.L);
                yield return WaitFor(() => !options.IsRebinding, 2f, "攻撃のキーの変更が終わらない");
                Assert.That(options.KeyCell(attack).Label, Is.EqualTo("L"));
                Assert.That(options.KeyCell(jump).Label, Is.EqualTo("RIGHT CLICK"), "同じキーの操作と入れ替わらない");

                // ワイヤーをマウスのサイドのボタンに。
                yield return WaitSeconds(0.3f);
                options.KeyCell(wire).Button.onClick.Invoke();
                yield return Press(mouse, MouseButton.Back);
                yield return WaitFor(() => !options.IsRebinding, 2f, "マウスのボタンで変更が終わらない");
                Assert.That(options.KeyCell(wire).Label, Is.EqualTo("MOUSE 4"), "マウスのサイドのボタンにできない");

                // ゲームパッドのジャンプを Y に（必殺技の Y と入れ替わる）。Esc ／ Start でやめると変わらない。
                yield return WaitSeconds(0.3f);
                options.PadCell(jump).Button.onClick.Invoke();
                Assert.That(options.PromptText, Does.Contain(Loc.T("PRESS A BUTTON", "ボタンを押してください")));
                yield return Press(gamepad, GamepadButton.North);
                yield return WaitFor(() => !options.IsRebinding, 2f, "ゲームパッドのボタンの変更が終わらない");
                Assert.That(options.PadCell(jump).Label, Is.EqualTo("Y"));
                Assert.That(options.PadCell(Array.IndexOf(BindingSettings.Actions, "Super")).Label, Is.EqualTo("LB"), "同じボタンの必殺技と入れ替わらない");
                yield return WaitSeconds(0.3f);
                options.PadCell(attack).Button.onClick.Invoke();
                yield return Press(gamepad, GamepadButton.Start);
                yield return WaitFor(() => !options.IsRebinding, 2f, "Start でやめられない");
                Assert.That(options.PadCell(attack).Label, Is.EqualTo("B"), "やめたのに変わった");
                Assert.That(options.PromptText, Does.Contain(Loc.T("CANCELLED", "キャンセルしました")));
                // 案内は 3 秒で消える。
                yield return WaitSeconds(3.3f);
                Assert.That(options.PromptText, Is.Empty, "変えた結果の案内が消えない");

                // 試合の入力（アセットの複製から作る）に、保存した割り当てが当たる。
                Assert.That(GameSettings.LoadBindingOverrides(), Is.Not.Empty, "割り当てが保存されない");
                asset = UnityEngine.Object.Instantiate(options.InputActions);
                using (new InputSystemAdapter(asset))
                {
                    InputAction jumpAction = asset.FindAction("Player/Jump", throwIfNotFound: true);
                    InputAction attackAction = asset.FindAction("Player/Attack", throwIfNotFound: true);
                    Assert.That(Effective(jumpAction, BindingSettings.Column.Keyboard), Is.EqualTo("<Mouse>/rightButton"));
                    Assert.That(Effective(asset.FindAction("Player/Wire", throwIfNotFound: true), BindingSettings.Column.Keyboard),
                        Is.EqualTo("<Mouse>/backButton"));
                    Assert.That(Effective(attackAction, BindingSettings.Column.Keyboard), Is.EqualTo("<Keyboard>/l"));
                    Assert.That(Effective(jumpAction, BindingSettings.Column.Gamepad), Is.EqualTo("<Gamepad>/buttonNorth"));
                }

                // RESET CONTROLS で元に戻り、保存も消える。
                yield return WaitSeconds(0.3f);
                options.ResetControls.Button.onClick.Invoke();
                Assert.That(options.KeyCell(jump).Label, Is.EqualTo("SPACE"));
                Assert.That(options.KeyCell(attack).Label, Is.EqualTo("RIGHT CLICK"));
                Assert.That(options.KeyCell(wire).Label, Is.EqualTo("LEFT CLICK"));
                Assert.That(options.PadCell(jump).Label, Is.EqualTo("LB"));
                Assert.That(GameSettings.LoadBindingOverrides(), Is.EqualTo("{\"bindings\":[]}").Or.Empty, "元に戻しても保存が残る");
            }
            finally
            {
                var screen = UnityEngine.Object.FindFirstObjectByType<OptionsScreen>(FindObjectsInactive.Include);
                if (screen != null)
                {
                    screen.InputActions.RemoveAllBindingOverrides();
                }
                if (asset != null)
                {
                    UnityEngine.Object.Destroy(asset);
                }
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(gamepad);
                InputSystem.RemoveDevice(mouse);
            }
        }

        private static string Effective(InputAction action, BindingSettings.Column column)
        {
            return action.bindings[BindingSettings.BindingIndex(action, column)].effectivePath;
        }

        // App から始めて、タイトルを抜け、メインメニューの OPTIONS を決定する。
        private static IEnumerator OpenOptions(Action<MenuScreens> found)
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");
            var menu = UnityEngine.Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            yield return null;
            yield return null;
            Assert.That(menu.Options.Button.interactable, Is.True, "OPTIONS を選べない");
            menu.Options.Button.onClick.Invoke();
            yield return null;
            Assert.That(menu.ShowingOptions, Is.True, "OPTIONS を決定してもオプションの画面が出ない");
            Assert.That(menu.ShowingMain, Is.False);
            found(menu);
        }

        // マウスの左クリックを送る。
        private static void Click(GameObject target)
        {
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
        }

        // 選んでいる項目に、左右・上下の移動を送る（キーボード・ゲームパッドの移動と同じ）。
        private static void Move(GameObject target, MoveDirection direction)
        {
            var data = new AxisEventData(EventSystem.current) { moveDir = direction };
            ExecuteEvents.Execute(target, data, ExecuteEvents.moveHandler);
        }

        private static IEnumerator Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private static IEnumerator Press(Mouse mouse, MouseButton button)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
        }

        private static IEnumerator Press(Gamepad gamepad, GamepadButton button)
        {
            InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(button));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(gamepad, new GamepadState());
            yield return null;
        }

        private static IEnumerator WaitFor(Func<bool> condition, float seconds, string message)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > seconds)
                {
                    Assert.Fail(message);
                }
                yield return null;
            }
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null;
            }
        }
    }
}
