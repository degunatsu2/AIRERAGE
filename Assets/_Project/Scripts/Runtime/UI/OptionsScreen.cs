using System;
using System.Collections.Generic;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// オプションの画面（docs/15 T6-9。D-68）。いちばん上の PAGE の項目で、左右（か決定）でページを切り替える:
    /// - GENERAL: 全体・BGM・効果音の音量（0〜100%、10% ずつ）、表示（FULLSCREEN ／ WINDOWED）、解像度（この画面で使える大きさ）、
    ///   垂直同期（ON ／ OFF）、言語（LANGUAGE: 日本語 ／ ENGLISH。今はステージ選択の説明だけを切り替える。初めは日本語。
    ///   ユーザーの要望、2026-10-27）、RESET TO DEFAULT。項目を選んで左右で変える（値の左半分・右半分のクリックでも左右。OptionArrow。
    ///   決定でも次の値へ）。変えたらすぐに当てて保存する。RANDOM STAGES で、ステージ選択の RANDOM で選ぶステージのチェックを付け外し
    ///   する画面へ（RandomStagesRequested。ステージ選択と同じ画面。ユーザーの要望、2026-10-26）。その右の SOUND TEST で、ゲームの曲と効果音を
    ///   聞く画面へ（SoundTestRequested。L-5。docs/23 6.29）。
    /// 変えた結果の案内（左下）は 3 秒で消え、ページを切り替えても消える。
    /// - CONTROLS: 変えられる操作（BindingSettings）ごとに、キーボードのキー（マウスの左・右・サイドのボタンも）とゲームパッドのボタン。項目を決定すると、次に押した
    ///   キー（ボタン）に変わる（キーボードは Esc、ゲームパッドは Start でやめる）。ほかの操作と同じキーなら入れ替える。RESET CONTROLS で
    ///   元に戻す。
    /// - ITEMS（ユーザーの要望、2026-11-05。docs/20_item_plan.md）: ローカル対戦・シングルモード・トレーニングのアイテムのモード
    ///   （DEFAULT ／ ITEM DROP ／ PRE-ITEM）、初期アイテム数（1〜3）、ドロップ頻度（少・中・多）と、START ITEMS（初期アイテムを選ぶ画面へ。
    ///   StartItemsRequested）・DROP ITEMS（ドロップするアイテムを選ぶ画面へ。DropItemsRequested）。初期アイテムとドロップするアイテムは
    ///   ネットワーク対戦の待機所の初めの値にもなる。保存は ItemSettings。
    /// - RULES（docs/23 6.5。M-1・M-2）: 試合のルールのプリセット（PRESET: STANDARD ／ CUSTOM 1〜3）と、CUSTOM の値（制限時間・復帰までの
    ///   時間・コインの出直し・撃破報酬・被弾ドロップ・逆転の恩恵・WANTED・ステージの危険）、RESET PRESET（選んでいる CUSTOM を STANDARD の
    ///   値に戻す）。STANDARD は今の遊び方で変えられない。ローカル対戦・シングルモードと、ネットワーク対戦のホストの部屋の初めの値になる
    ///   （トレーニングは今のまま）。保存は RuleSettings。
    /// - ACCESSIBILITY（docs/23 T10-4）: 色覚の補正（COLOR VISION: OFF ／ RED-GREEN ／ BLUE-YELLOW。A-5）、画面の揺れと光の点滅の強さ
    ///   （SCREEN SHAKE・FLASH: 0〜100%。A-6）、試合の表示の大きさ（HUD SIZE: 100〜150%。A-7）、操作の説明の機器（BUTTON PROMPTS: AUTO ／
    ///   KEYBOARD ／ GAMEPAD。U-8）、RESET ACCESSIBILITY。保存は AccessibilitySettings（GENERAL の RESET では戻らない）。
    /// BACK か戻る操作（Esc・B）で閉じる（Closed）。設定は GameSettings で PlayerPrefs に保存し、キーの割り当ては試合の入力を
    /// 作るときに当たる（InputSystemAdapter）。
    /// </summary>
    public sealed class OptionsScreen : MonoBehaviour
    {
        /// <summary>GENERAL のページの項目（_generalRows と同じ順）。</summary>
        public enum Row
        {
            Master,
            Bgm,
            Se,
            Display,
            Resolution,
            VSync,
            Language,
        }

        /// <summary>ITEMS のページの値を変える項目（_itemRows と同じ順）。</summary>
        public enum ItemRow
        {
            Mode,
            StartCount,
            DropRate,
        }

        /// <summary>ACCESSIBILITY のページの項目（_accessRows と同じ順。docs/23 T10-4）。</summary>
        public enum AccessRow
        {
            ColorVision,
            Shake,
            Flash,
            HudSize,
            Prompts,
            Minimap,
        }

        /// <summary>ページ（PAGE の項目で切り替える順）。</summary>
        public enum PageKind
        {
            General,
            Controls,
            Items,
            Rules,
            Access,
        }

        /// <summary>RULES のページの値の項目の名前（CustomRules の項目の順。docs/23 6.5〜6.7）。</summary>
        public static readonly string[] RuleLabels =
        {
            "TIME LIMIT", "RESPAWN TIME", "COIN RESPAWN", "KO REWARD", "HIT DROP", "CATCH-UP", "WANTED", "STAGE HAZARDS", "COIN CHAIN",
            "KO CHARGE", "GAME", "MISSION POINTS", "MISSION TIME", "SHORTEN EVERY", "MISSION MIN TIME",
        };

        /// <summary>LANGUAGE の値の文字。</summary>
        public const string JapaneseLabel = "日本語";
        public const string EnglishLabel = "ENGLISH";

        private const float NavigationRestoreDelay = 0.2f;

        /// <summary>変えた結果の案内を出しておく長さ（秒。ユーザーの要望、2026-10-20）。</summary>
        private const float PromptSeconds = 3f;

        [Tooltip("キーの割り当てを変える入力のアセット（試合で使うものと同じ）")]
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private MenuOption _page;
        [SerializeField] private Text _pageValue;
        [SerializeField] private GameObject _generalPage;
        [SerializeField] private GameObject _controlsPage;
        [Tooltip("GENERAL の項目（Row の順）と、その値の文字")]
        [SerializeField] private MenuOption[] _generalRows = new MenuOption[0];
        [SerializeField] private Text[] _generalValues = new Text[0];
        [SerializeField] private MenuOption _resetGeneral;
        [Tooltip("RANDOM で選ぶステージを決める画面へ（なくてもよい）")]
        [SerializeField] private MenuOption _randomStages;
        [Tooltip("サウンドテストの画面へ（RANDOM STAGES の右。なくてもよい）")]
        [SerializeField] private MenuOption _soundTest;
        [Tooltip("CONTROLS の項目（BindingSettings.Actions の順）。キーボードとゲームパッド")]
        [SerializeField] private MenuOption[] _keyCells = new MenuOption[0];
        [SerializeField] private MenuOption[] _padCells = new MenuOption[0];
        [SerializeField] private MenuOption _resetControls;
        [Tooltip("ITEMS のページ、値を変える項目（ItemRow の順）とその値の文字、初期アイテム・ドロップするアイテムを選ぶ画面への項目")]
        [SerializeField] private GameObject _itemsPage;
        [SerializeField] private MenuOption[] _itemRows = new MenuOption[0];
        [SerializeField] private Text[] _itemValues = new Text[0];
        [SerializeField] private MenuOption _startItems;
        [SerializeField] private MenuOption _dropItems;
        [Tooltip("RULES のページ、プリセットの項目とその値の文字、値を変える項目（RuleLabels の順）とその値の文字、CUSTOM を戻す項目（docs/23 6.5）")]
        [SerializeField] private GameObject _rulesPage;
        [SerializeField] private MenuOption _rulePreset;
        [SerializeField] private Text _rulePresetValue;
        [SerializeField] private MenuOption[] _ruleRows = new MenuOption[0];
        [SerializeField] private Text[] _ruleValues = new Text[0];
        [SerializeField] private MenuOption _resetRules;
        [Tooltip("ACCESSIBILITY のページ、値を変える項目（AccessRow の順）とその値の文字、初めの値に戻す項目（docs/23 T10-4）")]
        [SerializeField] private GameObject _accessPage;
        [SerializeField] private MenuOption[] _accessRows = new MenuOption[0];
        [SerializeField] private Text[] _accessValues = new Text[0];
        [SerializeField] private MenuOption _resetAccess;
        [SerializeField] private MenuOption _back;
        [Tooltip("キーの割り当てを変えている間の案内と、変えた結果")]
        [SerializeField] private Text _prompt;

        private readonly List<Vector2Int> _resolutions = new List<Vector2Int>();
        private GameSettings _settings;
        private ItemSettings _items;
        private AccessibilitySettings _access;
        private RuleSettings _rules;
        private int _resolutionIndex;
        private PageKind _pageKind;
        private InputActionMap _map;
        private InputActionRebindingExtensions.RebindingOperation _rebind;
        private float _navigationRestoreAt = -1f;
        private float _promptHideAt = -1f;
        private bool _wired;

        /// <summary>閉じた（設定は保存してある）。</summary>
        public event Action Closed;

        /// <summary>RANDOM STAGES を決定した（設定を保存して隠してある。呼んだ側がステージ選択を RANDOM STAGES として出す）。</summary>
        public event Action RandomStagesRequested;

        /// <summary>SOUND TEST を決定した（設定を保存して隠してある。呼んだ側がサウンドテストの画面を出す）。</summary>
        public event Action SoundTestRequested;

        /// <summary>START ITEMS ／ DROP ITEMS を決定した（設定を保存して隠してある。呼んだ側がアイテムを選ぶ画面を出す）。</summary>
        public event Action StartItemsRequested;
        public event Action DropItemsRequested;

        /// <summary>出しているか（テスト用）。</summary>
        public bool IsShowing => gameObject.activeSelf;

        /// <summary>CONTROLS のページを出しているか（テスト用）。</summary>
        public bool ShowingControls => _pageKind == PageKind.Controls;

        /// <summary>出しているページ（テスト用）。</summary>
        public PageKind CurrentPage => _pageKind;

        /// <summary>今のアイテムの設定（テスト用）。</summary>
        public ItemSettings Items => _items;

        /// <summary>キーの割り当てを変えている途中か（テスト用）。</summary>
        public bool IsRebinding => _rebind != null;

        /// <summary>今の設定（テスト用）。</summary>
        public GameSettings Settings => _settings;

        /// <summary>今の試合のルールの設定（テスト用）。</summary>
        public RuleSettings Rules => _rules;

        /// <summary>今の遊びやすさの設定（テスト用）。</summary>
        public AccessibilitySettings Access => _access;

        /// <summary>キーの割り当てを変える入力のアセット（テスト用）。</summary>
        public InputActionAsset InputActions => _inputActions;

        public MenuOption Page => _page;
        public MenuOption Back => _back;
        public MenuOption ResetGeneral => _resetGeneral;
        public MenuOption RandomStages => _randomStages;
        public MenuOption SoundTest => _soundTest;
        public MenuOption ResetControls => _resetControls;
        public MenuOption GeneralRow(Row row) => _generalRows[(int)row];
        public string GeneralValue(Row row) => _generalValues[(int)row].text;
        public MenuOption KeyCell(int action) => _keyCells[action];
        public MenuOption PadCell(int action) => _padCells[action];
        public MenuOption ItemRowOption(ItemRow row) => _itemRows[(int)row];
        public string ItemValue(ItemRow row) => _itemValues[(int)row].text;
        public MenuOption AccessRowOption(AccessRow row) => _accessRows[(int)row];
        public string AccessValue(AccessRow row) => _accessValues[(int)row].text;
        public MenuOption ResetAccess => _resetAccess;
        public MenuOption RulePreset => _rulePreset;
        public string RulePresetValue => _rulePresetValue.text;
        public MenuOption RuleRow(int row) => _ruleRows[row];
        public string RuleValue(int row) => _ruleValues[row].text;
        public MenuOption ResetRules => _resetRules;
        public MenuOption StartItems => _startItems;
        public MenuOption DropItems => _dropItems;
        public string PromptText => _prompt != null ? _prompt.text : string.Empty;

        private void Awake()
        {
            Initialize();
        }

        // 項目がそろっているかを調べ、操作をつなぐ（Show からも呼ぶ。エディタで画像を撮るときは Awake が呼ばれない）。
        private bool Initialize()
        {
            if (_map != null)
            {
                return true;
            }
            int rows = Enum.GetValues(typeof(Row)).Length;
            int actions = BindingSettings.Actions.Length;
            if (_inputActions == null || _page == null || _pageValue == null || _generalPage == null || _controlsPage == null
                || _generalRows.Length != rows || _generalValues.Length != rows || _resetGeneral == null || _keyCells.Length != actions
                || _padCells.Length != actions || _resetControls == null || _back == null || _itemsPage == null
                || _itemRows.Length != Enum.GetValues(typeof(ItemRow)).Length || _itemValues.Length != _itemRows.Length
                || _startItems == null || _dropItems == null || _accessPage == null
                || _accessRows.Length != Enum.GetValues(typeof(AccessRow)).Length || _accessValues.Length != _accessRows.Length || _resetAccess == null
                || _rulesPage == null || _rulePreset == null || _rulePresetValue == null || _ruleRows.Length != Airerage.Core.Match.CustomRules.RowCount
                || _ruleValues.Length != _ruleRows.Length || _resetRules == null)
            {
                Debug.LogError($"{name}: オプションの画面の項目が設定されていません", this);
                enabled = false;
                return false;
            }
            _map = _inputActions.FindActionMap(BindingSettings.MapName, throwIfNotFound: true);
            Wire();
            return true;
        }

        // 項目の操作をつなぐ（1 回だけ）。
        private void Wire()
        {
            if (_wired)
            {
                return;
            }
            _wired = true;
            Stepper(_page).Stepped += delta =>
            {
                UiSounds.Find().Play(SoundId.UiMove);
                SetPage(NextPage(delta));
            };
            _page.Clicked.AddListener(() => SetPage(NextPage(1)));
            for (int i = 0; i < _itemRows.Length; i++)
            {
                var row = (ItemRow)i;
                Stepper(_itemRows[i]).Stepped += delta => StepItem(row, delta);
                _itemRows[i].Clicked.AddListener(() => StepItem(row, 1, quiet: true));
            }
            _startItems.Clicked.AddListener(() =>
            {
                CancelRebind();
                _settings?.Save();
                _items?.Save();
                gameObject.SetActive(false);
                StartItemsRequested?.Invoke();
            });
            _dropItems.Clicked.AddListener(() =>
            {
                CancelRebind();
                _settings?.Save();
                _items?.Save();
                gameObject.SetActive(false);
                DropItemsRequested?.Invoke();
            });
            for (int i = 0; i < _generalRows.Length; i++)
            {
                var row = (Row)i;
                Stepper(_generalRows[i]).Stepped += delta => Step(row, delta);
                // 決定でも次の値へ（決定の音は項目が鳴らす）。
                _generalRows[i].Clicked.AddListener(() => Step(row, 1, wrap: true, quiet: true));
            }
            _resetGeneral.Clicked.AddListener(ResetGeneralSettings);
            for (int i = 0; i < _accessRows.Length; i++)
            {
                var row = (AccessRow)i;
                Stepper(_accessRows[i]).Stepped += delta => StepAccess(row, delta);
                _accessRows[i].Clicked.AddListener(() => StepAccess(row, 1, wrap: true, quiet: true));
            }
            _resetAccess.Clicked.AddListener(ResetAccessSettings);
            Stepper(_rulePreset).Stepped += delta => StepRulePreset(delta);
            _rulePreset.Clicked.AddListener(() => StepRulePreset(1, quiet: true));
            for (int i = 0; i < _ruleRows.Length; i++)
            {
                int row = i;
                Stepper(_ruleRows[i]).Stepped += delta => StepRule(row, delta);
                _ruleRows[i].Clicked.AddListener(() => StepRule(row, 1, quiet: true));
            }
            _resetRules.Clicked.AddListener(ResetRulePreset);
            if (_randomStages != null)
            {
                _randomStages.Clicked.AddListener(() =>
                {
                    CancelRebind();
                    _settings?.Save();
                    gameObject.SetActive(false);
                    RandomStagesRequested?.Invoke();
                });
            }
            if (_soundTest != null)
            {
                _soundTest.Clicked.AddListener(() =>
                {
                    CancelRebind();
                    _settings?.Save();
                    gameObject.SetActive(false);
                    SoundTestRequested?.Invoke();
                });
            }
            for (int i = 0; i < _keyCells.Length; i++)
            {
                int action = i;
                _keyCells[i].Clicked.AddListener(() => BeginRebind(action, BindingSettings.Column.Keyboard));
                _padCells[i].Clicked.AddListener(() => BeginRebind(action, BindingSettings.Column.Gamepad));
            }
            _resetControls.Clicked.AddListener(ResetBindings);
            _back.Clicked.AddListener(Close);
            foreach (MenuOption item in AllItems())
            {
                item.Cancelled += () =>
                {
                    if (_rebind == null)
                    {
                        Close();
                    }
                };
            }
        }

        private static OptionStepper Stepper(MenuOption option)
        {
            return option.TryGetComponent(out OptionStepper stepper) ? stepper : option.gameObject.AddComponent<OptionStepper>();
        }

        private IEnumerable<MenuOption> AllItems()
        {
            yield return _page;
            foreach (MenuOption row in _generalRows)
            {
                yield return row;
            }
            yield return _resetGeneral;
            if (_randomStages != null)
            {
                yield return _randomStages;
            }
            if (_soundTest != null)
            {
                yield return _soundTest;
            }
            foreach (MenuOption cell in _keyCells)
            {
                yield return cell;
            }
            foreach (MenuOption cell in _padCells)
            {
                yield return cell;
            }
            yield return _resetControls;
            foreach (MenuOption row in _itemRows)
            {
                yield return row;
            }
            yield return _startItems;
            yield return _dropItems;
            yield return _rulePreset;
            foreach (MenuOption row in _ruleRows)
            {
                yield return row;
            }
            yield return _resetRules;
            foreach (MenuOption row in _accessRows)
            {
                yield return row;
            }
            yield return _resetAccess;
            yield return _back;
        }

        private PageKind NextPage(int delta)
        {
            int count = Enum.GetValues(typeof(PageKind)).Length;
            return (PageKind)((((int)_pageKind + delta) % count + count) % count);
        }

        /// <summary>出して、ITEMS のページの START ITEMS（start）か DROP ITEMS の項目を選ぶ（アイテムを選ぶ画面から戻ったとき）。</summary>
        public void ShowAtItems(bool start)
        {
            Show();
            if (!IsShowing)
            {
                return;
            }
            SetPage(PageKind.Items);
            (start ? _startItems : _dropItems).SelectQuietly();
        }

        /// <summary>出して、RANDOM STAGES の項目を選ぶ（RANDOM STAGES の画面から戻ったとき）。</summary>
        public void ShowAtRandomStages()
        {
            Show();
            if (_randomStages != null && IsShowing)
            {
                _randomStages.SelectQuietly();
            }
        }

        /// <summary>出して、SOUND TEST の項目を選ぶ（サウンドテストの画面から戻ったとき）。</summary>
        public void ShowAtSoundTest()
        {
            Show();
            if (_soundTest != null && IsShowing)
            {
                _soundTest.SelectQuietly();
            }
        }

        /// <summary>出す（GENERAL のページから。保存した設定を読む）。</summary>
        public void Show()
        {
            if (!Initialize())
            {
                return;
            }
            gameObject.SetActive(true);
            _settings = GameSettings.Load();
            _items = ItemSettings.Load();
            _access = AccessibilitySettings.Load();
            _rules = RuleSettings.Load();
            BindingSettings.Apply(_inputActions, _settings.BindingOverrides);
            BuildResolutions();
            SetPrompt(string.Empty);
            SetPage(PageKind.General);
        }

        /// <summary>隠す（保存はしない。閉じるときは Close）。</summary>
        public void Hide()
        {
            CancelRebind();
            gameObject.SetActive(false);
        }

        /// <summary>保存して閉じる。</summary>
        public void Close()
        {
            if (!gameObject.activeSelf)
            {
                return;
            }
            CancelRebind();
            _settings?.Save();
            _items?.Save();
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void OnDisable()
        {
            CancelRebind();
            RestoreNavigation();
        }

        private void Update()
        {
            if (_navigationRestoreAt >= 0f && Time.unscaledTime >= _navigationRestoreAt)
            {
                RestoreNavigation();
            }
            if (_promptHideAt >= 0f && Time.unscaledTime >= _promptHideAt && _rebind == null)
            {
                SetPrompt(string.Empty);
            }
        }

        // ページを切り替える（ページの項目を選んだまま）。
        private void SetPage(PageKind page)
        {
            _pageKind = page;
            _generalPage.SetActive(page == PageKind.General);
            _controlsPage.SetActive(page == PageKind.Controls);
            _itemsPage.SetActive(page == PageKind.Items);
            _rulesPage.SetActive(page == PageKind.Rules);
            _accessPage.SetActive(page == PageKind.Access);
            _pageValue.text = PageLabel(page);
            SetPrompt(string.Empty);
            BuildNavigation();
            RefreshGeneral();
            RefreshBindings();
            RefreshItems();
            RefreshRules();
            RefreshAccess();
            _page.SelectQuietly();
        }

        /// <summary>ページの名前（PAGE の値）。</summary>
        public static string PageLabel(PageKind page)
        {
            switch (page)
            {
                case PageKind.Controls:
                    return "CONTROLS";
                case PageKind.Items:
                    return "ITEMS";
                case PageKind.Rules:
                    return "RULES";
                case PageKind.Access:
                    return "ACCESSIBILITY";
                default:
                    return "GENERAL";
            }
        }

        // 上下・左右の移動先（ページごと。値を変える項目の左右は OptionStepper が受け持つので、移動先を決めない）。
        private void BuildNavigation()
        {
            var column = new List<Selectable> { _page.Button };
            if (_pageKind == PageKind.Rules)
            {
                column.Add(_rulePreset.Button);
                foreach (MenuOption row in _ruleRows)
                {
                    column.Add(row.Button);
                }
                column.Add(_resetRules.Button);
                column.Add(_back.Button);
                for (int i = 0; i < column.Count; i++)
                {
                    Link(column[i], column[(i + column.Count - 1) % column.Count], column[(i + 1) % column.Count], null, null);
                }
                return;
            }
            if (_pageKind == PageKind.Access)
            {
                foreach (MenuOption row in _accessRows)
                {
                    column.Add(row.Button);
                }
                column.Add(_resetAccess.Button);
                column.Add(_back.Button);
                for (int i = 0; i < column.Count; i++)
                {
                    Link(column[i], column[(i + column.Count - 1) % column.Count], column[(i + 1) % column.Count], null, null);
                }
                return;
            }
            if (_pageKind == PageKind.Items)
            {
                foreach (MenuOption row in _itemRows)
                {
                    column.Add(row.Button);
                }
                column.Add(_startItems.Button);
                column.Add(_dropItems.Button);
                column.Add(_back.Button);
                for (int i = 0; i < column.Count; i++)
                {
                    Link(column[i], column[(i + column.Count - 1) % column.Count], column[(i + 1) % column.Count], null, null);
                }
                return;
            }
            if (_pageKind == PageKind.Controls)
            {
                for (int i = 0; i < _keyCells.Length; i++)
                {
                    Link(_keyCells[i].Button, i == 0 ? _page.Button : _keyCells[i - 1].Button,
                        i + 1 < _keyCells.Length ? _keyCells[i + 1].Button : _resetControls.Button, null, _padCells[i].Button);
                    Link(_padCells[i].Button, i == 0 ? _page.Button : _padCells[i - 1].Button,
                        i + 1 < _padCells.Length ? _padCells[i + 1].Button : _resetControls.Button, _keyCells[i].Button, null);
                }
                Link(_page.Button, _back.Button, _keyCells[0].Button, null, null);
                Link(_resetControls.Button, _keyCells[_keyCells.Length - 1].Button, _back.Button, null, null);
                Link(_back.Button, _resetControls.Button, _page.Button, null, null);
                return;
            }
            foreach (MenuOption row in _generalRows)
            {
                column.Add(row.Button);
            }
            if (_randomStages != null)
            {
                column.Add(_randomStages.Button);
            }
            else if (_soundTest != null)
            {
                column.Add(_soundTest.Button);
            }
            column.Add(_resetGeneral.Button);
            column.Add(_back.Button);
            for (int i = 0; i < column.Count; i++)
            {
                Link(column[i], column[(i + column.Count - 1) % column.Count], column[(i + 1) % column.Count], null, null);
            }
            if (_randomStages != null && _soundTest != null)
            {
                // SOUND TEST は RANDOM STAGES の右（同じ行の右半分）。上下は RANDOM STAGES と同じ所へ。
                Navigation random = _randomStages.Button.navigation;
                Link(_randomStages.Button, random.selectOnUp, random.selectOnDown, null, _soundTest.Button);
                Link(_soundTest.Button, random.selectOnUp, random.selectOnDown, _randomStages.Button, null);
            }
        }

        private static void Link(Selectable item, Selectable up, Selectable down, Selectable left, Selectable right)
        {
            item.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnDown = down,
                selectOnLeft = left,
                selectOnRight = right,
            };
        }

        /// <summary>GENERAL の項目 row の値を delta だけ変える（wrap なら端から反対の端へ回る）。すぐに当てて保存する。</summary>
        public void Step(Row row, int delta, bool wrap = false, bool quiet = false)
        {
            if (_settings == null || delta == 0)
            {
                return;
            }
            switch (row)
            {
                case Row.Master:
                    _settings.MasterVolume = StepVolume(_settings.MasterVolume, delta, wrap);
                    break;
                case Row.Bgm:
                    _settings.BgmVolume = StepVolume(_settings.BgmVolume, delta, wrap);
                    break;
                case Row.Se:
                    _settings.SeVolume = StepVolume(_settings.SeVolume, delta, wrap);
                    break;
                case Row.Display:
                    _settings.Fullscreen = !_settings.Fullscreen;
                    break;
                case Row.Resolution:
                    if (_resolutions.Count == 0)
                    {
                        return;
                    }
                    _resolutionIndex = wrap
                        ? (_resolutionIndex + delta + _resolutions.Count) % _resolutions.Count
                        : Mathf.Clamp(_resolutionIndex + delta, 0, _resolutions.Count - 1);
                    _settings.Width = _resolutions[_resolutionIndex].x;
                    _settings.Height = _resolutions[_resolutionIndex].y;
                    break;
                case Row.VSync:
                    _settings.VSync = !_settings.VSync;
                    break;
                case Row.Language:
                    _settings.Language = _settings.Language == GameLanguage.Japanese ? GameLanguage.English : GameLanguage.Japanese;
                    break;
            }
            if (!quiet)
            {
                UiSounds.Find().Play(SoundId.UiMove);
            }
            ApplyAndSave(row == Row.Display || row == Row.Resolution || row == Row.VSync);
        }

        /// <summary>ITEMS の項目 row の値を delta だけ変える（端から反対の端へ回る）。すぐに保存する。</summary>
        public void StepItem(ItemRow row, int delta, bool quiet = false)
        {
            if (_items == null || delta == 0)
            {
                return;
            }
            switch (row)
            {
                case ItemRow.Mode:
                    _items.Mode = (Airerage.Core.Items.ItemMode)(((int)_items.Mode + delta + 3) % 3);
                    break;
                case ItemRow.StartCount:
                    _items.StartCount = (_items.StartCount - 1 + delta + 3) % 3 + 1;
                    break;
                case ItemRow.DropRate:
                    _items.DropRate = (_items.DropRate + delta + 3) % 3;
                    break;
            }
            if (!quiet)
            {
                UiSounds.Find().Play(SoundId.UiMove);
            }
            _items.Save();
            RefreshItems();
        }

        private void RefreshItems()
        {
            if (_items == null)
            {
                return;
            }
            _itemValues[(int)ItemRow.Mode].text = ItemSettings.ModeLabel(_items.Mode);
            _itemValues[(int)ItemRow.StartCount].text = _items.StartCount.ToString();
            _itemValues[(int)ItemRow.DropRate].text = ItemSettings.RateLabel(_items.DropRate);
            bool ja = GameSettings.LoadLanguage() == GameLanguage.Japanese;
            foreach (Text value in _itemValues)
            {
                value.font = GameFonts.Switch(value.font, ja);
            }
        }

        /// <summary>
        /// ACCESSIBILITY の項目 row の値を delta だけ変える（wrap なら端から反対の端へ回る。選ぶ値は回る）。すぐに保存する（描く処理は
        /// AccessibilitySettings.Current を読むので、試合の表示とメニューにすぐ効く）。
        /// </summary>
        public void StepAccess(AccessRow row, int delta, bool wrap = false, bool quiet = false)
        {
            if (_access == null || delta == 0)
            {
                return;
            }
            switch (row)
            {
                case AccessRow.ColorVision:
                    _access.ColorVision = (ColorVisionMode)Cycle((int)_access.ColorVision, delta, 3);
                    break;
                case AccessRow.Shake:
                    _access.Shake = StepLevel(_access.Shake, delta, wrap);
                    break;
                case AccessRow.Flash:
                    _access.Flash = StepLevel(_access.Flash, delta, wrap);
                    break;
                case AccessRow.HudSize:
                    _access.HudSize = wrap
                        ? Cycle(_access.HudSize, delta, AccessibilitySettings.HudSizes.Length)
                        : Mathf.Clamp(_access.HudSize + delta, 0, AccessibilitySettings.HudSizes.Length - 1);
                    break;
                case AccessRow.Prompts:
                    _access.Prompts = (PromptDevice)Cycle((int)_access.Prompts, delta, 3);
                    break;
                case AccessRow.Minimap:
                    _access.Minimap = !_access.Minimap;
                    break;
            }
            if (!quiet)
            {
                UiSounds.Find().Play(SoundId.UiMove);
            }
            _access.Save();
            RefreshAccess();
        }

        private static int Cycle(int value, int delta, int count)
        {
            return ((value + delta) % count + count) % count;
        }

        private static int StepLevel(int level, int delta, bool wrap)
        {
            int count = AccessibilitySettings.MaxLevel + 1;
            return wrap ? Cycle(level, delta, count) : Mathf.Clamp(level + delta, 0, AccessibilitySettings.MaxLevel);
        }

        private void ResetAccessSettings()
        {
            _access = new AccessibilitySettings();
            _access.Save();
            RefreshAccess();
            SetPrompt(Loc.T("ACCESSIBILITY SETTINGS RESET", "ACCESSIBILITY の設定を元に戻しました"));
        }

        private void RefreshAccess()
        {
            if (_access == null)
            {
                return;
            }
            _accessValues[(int)AccessRow.ColorVision].text = ColorVisionLabel(_access.ColorVision);
            _accessValues[(int)AccessRow.Shake].text = $"{_access.Shake * 100 / AccessibilitySettings.MaxLevel}%";
            _accessValues[(int)AccessRow.Flash].text = $"{_access.Flash * 100 / AccessibilitySettings.MaxLevel}%";
            _accessValues[(int)AccessRow.HudSize].text = $"{Mathf.RoundToInt(_access.HudScale * 100f)}%";
            _accessValues[(int)AccessRow.Prompts].text = PromptLabel(_access.Prompts);
            _accessValues[(int)AccessRow.Minimap].text = _access.Minimap ? "ON" : "OFF";
        }

        /// <summary>RULES の PRESET を delta だけ変える（端から反対の端へ回る）。すぐに保存する。</summary>
        public void StepRulePreset(int delta, bool quiet = false)
        {
            if (_rules == null || delta == 0)
            {
                return;
            }
            _rules.StepPreset(delta);
            if (!quiet)
            {
                UiSounds.Find().Play(SoundId.UiMove);
            }
            SetPrompt(string.Empty);
            RefreshRules();
        }

        /// <summary>
        /// RULES の値の項目 row（CustomRules の項目の番号）を delta だけ変える（端から反対の端へ回る）。STANDARD は変えられないので、
        /// CUSTOM を選ぶように案内する。すぐに保存する。
        /// </summary>
        public void StepRule(int row, int delta, bool quiet = false)
        {
            if (_rules == null || delta == 0)
            {
                return;
            }
            if (!_rules.StepRow(row, delta))
            {
                SetPrompt(Loc.T($"{RuleSettings.NameOf(_rules.Preset)} CAN'T BE CHANGED. PICK CUSTOM 1-3 IN PRESET",
                    $"{RuleSettings.NameOf(_rules.Preset)} は変えられません。PRESET で CUSTOM 1〜3 を選んでください"));
                return;
            }
            if (!quiet)
            {
                UiSounds.Find().Play(SoundId.UiMove);
            }
            RefreshRules();
        }

        private void ResetRulePreset()
        {
            if (_rules == null)
            {
                return;
            }
            if (_rules.IsFixed)
            {
                SetPrompt(Loc.T($"{RuleSettings.NameOf(_rules.Preset)} ALWAYS USES ITS OWN RULES", $"{RuleSettings.NameOf(_rules.Preset)} は決まった値のままです"));
                return;
            }
            _rules.ResetPreset();
            RefreshRules();
            SetPrompt(Loc.T($"{RuleSettings.NameOf(_rules.Preset)} RESET TO THE STANDARD RULES",
                $"{RuleSettings.NameOf(_rules.Preset)} を STANDARD の値に戻しました"));
        }

        private void RefreshRules()
        {
            if (_rules == null)
            {
                return;
            }
            Airerage.Core.Match.CustomRules values = _rules.Active;
            Airerage.Core.Match.CustomRules standard = Airerage.Core.Match.CustomRules.Standard;
            int changed = values.ChangedCount();
            _rulePresetValue.text = changed > 0 ? $"{RuleSettings.NameOf(_rules.Preset)} ({changed})" : RuleSettings.NameOf(_rules.Preset);
            for (int row = 0; row < _ruleRows.Length; row++)
            {
                string label = values.Label(row);
                // STANDARD と違う値には印（*）を付ける（どこを変えたかが一目で分かるように）。
                _ruleValues[row].text = label == standard.Label(row) ? label : $"* {label}";
            }
        }

        /// <summary>COLOR VISION の値の文字。</summary>
        public static string ColorVisionLabel(ColorVisionMode mode)
        {
            return mode == ColorVisionMode.RedGreen ? "RED-GREEN" : mode == ColorVisionMode.BlueYellow ? "BLUE-YELLOW" : "OFF";
        }

        /// <summary>BUTTON PROMPTS の値の文字。</summary>
        public static string PromptLabel(PromptDevice device)
        {
            return device == PromptDevice.Keyboard ? "KEYBOARD" : device == PromptDevice.Gamepad ? "GAMEPAD" : "AUTO";
        }

        private static int StepVolume(int volume, int delta, bool wrap)
        {
            int next = volume + delta;
            if (wrap)
            {
                return (next % (GameSettings.MaxVolume + 1) + GameSettings.MaxVolume + 1) % (GameSettings.MaxVolume + 1);
            }
            return Mathf.Clamp(next, 0, GameSettings.MaxVolume);
        }

        private void ResetGeneralSettings()
        {
            string bindings = _settings.BindingOverrides;
            _settings = new GameSettings { BindingOverrides = bindings };
            BuildResolutions();
            ApplyAndSave(true);
            SetPrompt(Loc.T("GENERAL SETTINGS RESET", "GENERAL の設定を元に戻しました"));
        }

        // 今の設定を当てて保存する（音量は鳴っている BGM と効果音にもすぐ当てる）。
        private void ApplyAndSave(bool screen)
        {
            _settings.ApplyAudio();
            foreach (GameAudio audio in FindObjectsByType<GameAudio>(FindObjectsSortMode.None))
            {
                audio.ApplySettings(_settings);
            }
            foreach (UiSounds sounds in FindObjectsByType<UiSounds>(FindObjectsSortMode.None))
            {
                sounds.ApplySettings(_settings);
            }
            foreach (MusicPlayer music in FindObjectsByType<MusicPlayer>(FindObjectsSortMode.None))
            {
                music.ApplySettings(_settings);
            }
            if (screen)
            {
                _settings.ApplyScreen();
            }
            _settings.Save();
            RefreshGeneral();
        }

        // 解像度の候補（この画面で使える大きさ。今の大きさも入れる）。
        private void BuildResolutions()
        {
            _resolutions.Clear();
            foreach (Resolution resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (!_resolutions.Contains(size))
                {
                    _resolutions.Add(size);
                }
            }
            var current = _settings.HasScreen ? new Vector2Int(_settings.Width, _settings.Height) : new Vector2Int(Screen.width, Screen.height);
            if (!_resolutions.Contains(current))
            {
                _resolutions.Add(current);
            }
            _resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            _resolutionIndex = _resolutions.IndexOf(current);
        }

        private void RefreshGeneral()
        {
            if (_settings == null)
            {
                return;
            }
            _generalValues[(int)Row.Master].text = VolumeText(_settings.MasterVolume);
            _generalValues[(int)Row.Bgm].text = VolumeText(_settings.BgmVolume);
            _generalValues[(int)Row.Se].text = VolumeText(_settings.SeVolume);
            _generalValues[(int)Row.Display].text = _settings.Fullscreen ? "FULLSCREEN" : "WINDOWED";
            Vector2Int size = _resolutionIndex >= 0 && _resolutionIndex < _resolutions.Count ? _resolutions[_resolutionIndex] : Vector2Int.zero;
            _generalValues[(int)Row.Resolution].text = $"{size.x} x {size.y}";
            _generalValues[(int)Row.VSync].text = _settings.VSync ? "ON" : "OFF";
            ShowLanguage(_settings.Language);
        }

        // 言語の値（「日本語」は日本語の字体で書く）。
        private void ShowLanguage(GameLanguage language)
        {
            Text value = _generalValues[(int)Row.Language];
            bool ja = language == GameLanguage.Japanese;
            value.font = GameFonts.Switch(value.font, ja);
            value.text = ja ? JapaneseLabel : EnglishLabel;
        }

        private static string VolumeText(int volume)
        {
            return $"{volume * 100 / GameSettings.MaxVolume}%";
        }

        private void RefreshBindings()
        {
            for (int i = 0; i < BindingSettings.Actions.Length; i++)
            {
                InputAction action = _map.FindAction(BindingSettings.Actions[i], throwIfNotFound: true);
                _keyCells[i].SetLabel(BindingSettings.DisplayName(action, BindingSettings.BindingIndex(action, BindingSettings.Column.Keyboard)));
                _padCells[i].SetLabel(BindingSettings.DisplayName(action, BindingSettings.BindingIndex(action, BindingSettings.Column.Gamepad)));
            }
        }

        // 操作 actionIndex の、列 column の割り当てを変え始める（次に押したキー・ボタンで決まる）。
        private void BeginRebind(int actionIndex, BindingSettings.Column column)
        {
            if (_rebind != null || _navigationRestoreAt >= 0f)
            {
                return;
            }
            InputAction action = _map.FindAction(BindingSettings.Actions[actionIndex], throwIfNotFound: true);
            int binding = BindingSettings.BindingIndex(action, column);
            if (binding < 0)
            {
                SetPrompt(Loc.T($"{BindingSettings.Labels[actionIndex]} HAS NO {column.ToString().ToUpperInvariant()} BINDING",
                    $"{BindingSettings.Labels[actionIndex]} には {column.ToString().ToUpperInvariant()} の割り当てがありません"));
                return;
            }
            string previous = action.bindings[binding].effectivePath;
            MenuOption cell = column == BindingSettings.Column.Keyboard ? _keyCells[actionIndex] : _padCells[actionIndex];
            cell.SetLabel("...");
            SetPrompt(column == BindingSettings.Column.Keyboard
                ? Loc.T($"PRESS A KEY OR MOUSE BUTTON FOR {BindingSettings.Labels[actionIndex]}   (ESC: CANCEL)",
                    $"{BindingSettings.Labels[actionIndex]} に割り当てるキーかマウスのボタンを押してください（Esc: やめる）")
                : Loc.T($"PRESS A BUTTON FOR {BindingSettings.Labels[actionIndex]}   (START: CANCEL)",
                    $"{BindingSettings.Labels[actionIndex]} に割り当てるボタンを押してください（START: やめる）"), false);
            // 変えている間は、メニューの移動・決定・戻るを止める（押したキーで項目が動かないように）。操作の組も止める。
            if (EventSystem.current != null)
            {
                EventSystem.current.sendNavigationEvents = false;
            }
            bool wasEnabled = _map.enabled;
            _map.Disable();
            _rebind = BindingSettings.StartRebind(action, binding, column, changed =>
            {
                _rebind = null;
                if (wasEnabled)
                {
                    _map.Enable();
                }
                string message;
                if (changed)
                {
                    string swapped = BindingSettings.SwapDuplicate(_map, action, column, previous);
                    message = $"{BindingSettings.Labels[actionIndex]}: {BindingSettings.Readable(action.bindings[binding].effectivePath)}";
                    if (swapped != null)
                    {
                        int other = Array.IndexOf(BindingSettings.Actions, swapped);
                        message += $"   ({BindingSettings.Labels[other]} -> {BindingSettings.Readable(previous)})";
                    }
                    SaveBindings();
                }
                else
                {
                    message = Loc.T("CANCELLED", "やめました");
                }
                RefreshBindings();
                SetPrompt(message);
                // 押したキーが離れるまで、少し待ってからメニューの操作を戻す。
                _navigationRestoreAt = Time.unscaledTime + NavigationRestoreDelay;
            });
        }

        private void CancelRebind()
        {
            if (_rebind != null)
            {
                InputActionRebindingExtensions.RebindingOperation operation = _rebind;
                _rebind = null;
                operation.Cancel();
            }
        }

        private void RestoreNavigation()
        {
            _navigationRestoreAt = -1f;
            if (EventSystem.current != null)
            {
                EventSystem.current.sendNavigationEvents = true;
            }
        }

        private void ResetBindings()
        {
            _inputActions.RemoveAllBindingOverrides();
            SaveBindings();
            RefreshBindings();
            SetPrompt(Loc.T("CONTROLS RESET", "CONTROLS の割り当てを元に戻しました"));
        }

        private void SaveBindings()
        {
            _settings.BindingOverrides = _inputActions.SaveBindingOverridesAsJson();
            _settings.Save();
        }

        // 案内を出す（timed なら PromptSeconds で消す。変えている間の案内は消さない）。
        private void SetPrompt(string text, bool timed = true)
        {
            _promptHideAt = timed && !string.IsNullOrEmpty(text) ? Time.unscaledTime + PromptSeconds : -1f;
            if (_prompt != null)
            {
                _prompt.text = text;
            }
        }
    }
}
