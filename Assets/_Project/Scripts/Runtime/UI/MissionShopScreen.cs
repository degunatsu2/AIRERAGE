using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 日替わりのミッションとショップ（L-4。docs/23_quality_up_plan.md T10-28。NETWORK の下の MISSIONS &amp; SHOP）。
    /// - MISSIONS: 今日の 3 つ（易・中・難）と進み具合。達成していない物を決定 2 回で引き直す（1 日 1 回）。次の日まで の時間。
    /// - PATTERNS・TITLES・MUSIC・COLORS: ショップ（品ぞろえはいつも同じ）。持っていない物は決定 2 回で交換し、そのまま付ける。持っている物は決定で付ける
    ///   （模様・称号は札に、曲はタイトルとメニューの曲に、色違い〈V-14〉はそのキャラクターの次の試合の色に）。右下に札の見本（模様・称号）か色の見本（色違い）。
    /// 手本: Apex Legends の日替わり（易・中・難が 1 つずつ・1 日 1 回の無料の引き直し）、Marvel Snap（やり残しをためておける）、
    /// スマブラ SP のショップ（遊んで得たお金で、曲や見た目と交換）。プロフィールを書くのはこの画面と DailyMissions・ShopCatalog だけ。
    /// </summary>
    public sealed class MissionShopScreen : MonoBehaviour
    {
        public const float RowLeft = 66f;
        public const float RowStep = 78f;

        /// <summary>タブの名前。</summary>
        public static readonly string[] TabNames = { "MISSIONS", "PATTERNS", "TITLES", "MUSIC", "COLORS" };

        public const int MissionsTab = 0;
        public const int PatternsTab = 1;
        public const int TitlesTab = 2;
        public const int MusicTab = 3;
        public const int ColorsTab = 4;

        public const string HintEnglish = "↑↓: select     Enter / A: buy · equip · reroll (press twice)     ← → / LB RB: tab     Esc / B: back";
        public const string HintJapanese = "↑↓:選択　　Enter ／ A: 交換・装備・引き直し（2回押す）　　← → ／ LB RB: タブ　　Esc ／ B: 戻る";

        // 札の見本に出す名前（OnlineConnection.PlayerNameKey と同じ）。
        private const string PlayerNameKey = "Airerage.PlayerName";

        private static readonly Color LockedAccent = new Color(0.55f, 0.58f, 0.66f);
        private static readonly Color[] TierAccents =
        {
            new Color(0.3f, 0.82f, 0.45f),
            new Color(0.25f, 0.6f, 1f),
            new Color(0.86f, 0.32f, 0.9f),
        };

        [SerializeField] private MenuOption _template;
        [SerializeField] private RectTransform _content;
        [SerializeField] private Text[] _tabs = new Text[0];
        [SerializeField] private RectTransform _tabLine;
        [SerializeField] private HeadingPlate _heading;
        [SerializeField] private DescriptionPlate _description;
        [SerializeField] private MainMenuPanel _panel;
        [SerializeField] private CharacterRoster _roster;
        [Tooltip("持っているポイント（右上）")]
        [SerializeField] private Text _points;
        [SerializeField] private GameObject _cardPreview;
        [SerializeField] private SlantedPlate _cardPreviewPlate;
        [SerializeField] private CardPatternGraphic _cardPreviewPattern;
        [SerializeField] private Text _cardPreviewName;
        [SerializeField] private Text _cardPreviewTitle;
        [Tooltip("色違いの見本（COLORS のタブ。上がいつもの色、下が選んでいる色）")]
        [SerializeField] private GameObject _colorPreview;
        [SerializeField] private PaletteSwatch _colorBefore;
        [SerializeField] private PaletteSwatch _colorAfter;

        private readonly List<MenuOption> _rows = new List<MenuOption>();
        private readonly List<string> _items = new List<string>();
        private ProfileStore _store;
        private PlayerProfile _profile = new PlayerProfile();
        private GameFlow _flow;
        private MusicPlayer _music;
        private int _tab;
        private int _selected = -1;
        private int _armed = -1;
        private int _shownAtFrame = -1;
        private Color _tabColor = Color.black;
        private string _message = string.Empty;

        public event Action Cancelled;

        public bool IsShowing => gameObject.activeSelf;

        public ProfileStore Store
        {
            get => _store ?? (_store = ProfileStore.Default);
            set => _store = value;
        }

        /// <summary>今の時刻（テストで変える）。</summary>
        public Func<DateTime> Clock { get; set; } = () => DateTime.Now;

        public int Tab => _tab;
        public int RowCount { get; private set; }
        public int SelectedIndex => _selected;
        public IReadOnlyList<MenuOption> Rows => _rows;
        public PlayerProfile Profile => _profile;

        /// <summary>ショップのタブの行の品の鍵（テスト用）。</summary>
        public string ItemAt(int index) => _items[index];

        /// <summary>右の見出しと説明（テスト用）。</summary>
        public string HeadingText { get; private set; } = string.Empty;
        public string DescriptionText { get; private set; } = string.Empty;

        /// <summary>決定をもう 1 回待っている行（なければ -1）。</summary>
        public int ArmedIndex => _armed;

        private void Awake()
        {
            if (_template == null || _content == null)
            {
                Debug.LogError($"{name}: 行の札の元かスクロールの中身が設定されていません", this);
                enabled = false;
                return;
            }
            _template.gameObject.SetActive(false);
            if (_tabs.Length > 0 && _tabs[0] != null)
            {
                _tabColor = _tabs[0].color;
            }
            for (int i = 0; i < _tabs.Length; i++)
            {
                int tab = i;
                if (_tabs[i] != null && _tabs[i].TryGetComponent(out Button button))
                {
                    button.onClick.AddListener(() => SwitchTab(tab));
                }
            }
        }

        /// <summary>出す（プロフィールを読み直し、今日のミッションにする。いつも MISSIONS から）。</summary>
        public void Show()
        {
            gameObject.SetActive(true);
            _flow = _flow != null ? _flow : FindFirstObjectByType<GameFlow>();
            _music = _music != null ? _music : FindFirstObjectByType<MusicPlayer>();
            _profile = Store.Load();
            if (DailyMissions.Refresh(_profile, Clock()))
            {
                Store.Save(_profile);
            }
            _tab = MissionsTab;
            _selected = -1;
            _armed = -1;
            _message = string.Empty;
            _shownAtFrame = Time.frameCount;
            Refresh();
        }

        public void Hide()
        {
            StopPreview();
            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            StopPreview();
        }

        /// <summary>試しに流している曲（MUSIC のタブ。いつものタイトルの曲を試している・試していないときは空。テスト用）。</summary>
        public string PreviewStage => _music != null ? _music.PreviewStage : string.Empty;

        /// <summary>試しに流しているか（テスト用）。</summary>
        public bool Previewing => _music != null && _music.Previewing;

        // MUSIC のタブでカーソルを合わせた曲を試しに流す（持っていない曲も。交換する前に聞ける。TITLE THEME の行はいつもの曲）。
        private void PreviewMusic(string key)
        {
            if (_music == null)
            {
                return;
            }
            _music.Preview(string.IsNullOrEmpty(key) || !key.StartsWith(ShopCatalog.MusicPrefix, StringComparison.Ordinal)
                ? string.Empty
                : key.Substring(ShopCatalog.MusicPrefix.Length));
        }

        private void StopPreview()
        {
            if (_music != null)
            {
                _music.StopPreview();
            }
        }

        public void SwitchTab(int tab)
        {
            tab = Mathf.Clamp(tab, 0, TabNames.Length - 1);
            if (tab == _tab)
            {
                return;
            }
            _tab = tab;
            _selected = -1;
            _armed = -1;
            _message = string.Empty;
            StopPreview();
            UiSounds.Find()?.Play(SoundId.UiMove);
            Refresh();
        }

        /// <summary>行 index を決定する（テスト用。クリック・Enter と同じ）。</summary>
        public void ActivateRow(int index)
        {
            Activate(index);
        }

        private void Refresh()
        {
            _template.gameObject.SetActive(false);
            BuildItems();
            int count = _tab == MissionsTab ? (_profile.Missions?.Count ?? 0) : _items.Count;
            RowCount = count;
            while (_rows.Count < count)
            {
                _rows.Add(CreateRow(_rows.Count));
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                bool shown = i < count;
                _rows[i].gameObject.SetActive(shown);
                if (shown)
                {
                    FillRow(_rows[i], i);
                    _rows[i].SetHome(new Vector2(RowLeft, -i * RowStep));
                }
            }
            _content.sizeDelta = new Vector2(_content.sizeDelta.x, count * RowStep + 12f);
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, 0f);
            LinkRows(count);
            RefreshTabs();
            RefreshPoints();
            if (count > 0)
            {
                _rows[0].SelectQuietly();
                Describe(0);
            }
            else
            {
                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
                Describe(-1);
            }
        }

        // ショップのタブの品（MUSIC はいつも鳴らせるタイトルの曲〈空の鍵〉と、曲のあるステージ）。
        private void BuildItems()
        {
            _items.Clear();
            switch (_tab)
            {
                case PatternsTab:
                    foreach (PatternDef pattern in ShopCatalog.Patterns())
                    {
                        _items.Add(pattern.Key);
                    }
                    break;
                case TitlesTab:
                    foreach (TitleDef title in ShopCatalog.Titles())
                    {
                        _items.Add(title.Key);
                    }
                    break;
                case MusicTab:
                    _items.Add(string.Empty);
                    if (_flow != null && _flow.Stages != null)
                    {
                        foreach (StageDefinition stage in _flow.Stages.Stages)
                        {
                            if (stage != null && stage.Music != null)
                            {
                                _items.Add(ShopCatalog.MusicKey(stage.SceneName));
                            }
                        }
                    }
                    break;
                case ColorsTab:
                    // キャラクターの並び × 交換する色（2〜5 番。0・1 番は初めから使えるので品ではない）。
                    if (_roster != null)
                    {
                        foreach (CharacterConfigAsset character in _roster.Characters)
                        {
                            if (!CharacterPalettes.HasColors(character))
                            {
                                continue;
                            }
                            for (int palette = CharacterPalettes.FreeCount; palette < CharacterPalettes.Count; palette++)
                            {
                                _items.Add(CharacterPalettes.Key(character.name, palette));
                            }
                        }
                    }
                    break;
            }
        }

        private MenuOption CreateRow(int index)
        {
            MenuOption row = Instantiate(_template, _content);
            row.name = $"Row{index + 1}";
            row.gameObject.SetActive(true);
            row.Selected += () => Describe(index);
            row.Cancelled += () => Cancelled?.Invoke();
            row.Clicked.AddListener(() => Activate(index));
            return row;
        }

        private void FillRow(MenuOption row, int index)
        {
            if (_tab == MissionsTab)
            {
                MissionSlot slot = _profile.Missions[index];
                MissionDef def = DailyMissions.Find(slot?.Key);
                bool japanese = Loc.Japanese;
                row.SetLabel(DailyMissions.TextOf(def, slot, japanese, CharacterName));
                string progress = slot != null && slot.Done ? "DONE" : DailyMissions.ProgressText(def, slot);
                row.SetSub(progress, slot != null && slot.Done ? "達成" : progress);
                row.SetAccent(slot != null && slot.Done ? LockedAccent : TierAccents[index % TierAccents.Length], true);
                return;
            }
            string key = _items[index];
            row.SetLabel(ItemName(key, Loc.Japanese));
            string sub;
            string subJa;
            if (Equipped(key))
            {
                sub = "EQUIPPED";
                subJa = _tab == MusicTab ? "再生中" : "装備中";
            }
            else if (Owned(key))
            {
                sub = "OWNED";
                subJa = "所持";
            }
            else
            {
                ShopCatalog.TryPrice(key, out _, out int price);
                sub = $"{price:N0} P";
                subJa = sub;
            }
            row.SetSub(sub, subJa);
            row.SetAccent(Owned(key) ? ItemAccent(key) : LockedAccent, true);
        }

        private void RefreshRows()
        {
            for (int i = 0; i < RowCount && i < _rows.Count; i++)
            {
                FillRow(_rows[i], i);
            }
            RefreshPoints();
        }

        private void RefreshPoints()
        {
            if (_points != null)
            {
                _points.text = $"{_profile.Points:N0} P";
            }
        }

        private bool Owned(string key)
        {
            return string.IsNullOrEmpty(key) || _profile.Owns(key);
        }

        private bool Equipped(string key)
        {
            switch (_tab)
            {
                case PatternsTab:
                    return string.Equals(_profile.Pattern, key, StringComparison.Ordinal);
                case TitlesTab:
                    return string.Equals(_profile.Title, key, StringComparison.Ordinal);
                case MusicTab:
                    return string.Equals(ShopCatalog.MusicKey(_profile.MenuMusic), key, StringComparison.Ordinal)
                        || (string.IsNullOrEmpty(key) && string.IsNullOrEmpty(_profile.MenuMusic));
                case ColorsTab:
                    return CharacterPalettes.TryParseKey(key, out string character, out int palette) && _profile.ColorOf(character) == palette;
                default:
                    return false;
            }
        }

        private string ItemName(string key, bool japanese)
        {
            switch (_tab)
            {
                case PatternsTab:
                    return CardCatalog.PatternText(CardCatalog.Pattern(key), japanese);
                case TitlesTab:
                    return CardCatalog.TitleText(CardCatalog.Title(key), japanese);
                case MusicTab:
                {
                    if (string.IsNullOrEmpty(key))
                    {
                        return japanese ? "タイトルの曲" : "TITLE THEME";
                    }
                    StageDefinition stage = StageOf(key);
                    return stage == null ? key : japanese && !string.IsNullOrEmpty(stage.NameJa) ? stage.NameJa : stage.DisplayName;
                }
                case ColorsTab:
                    return ColorName(key, japanese);
                default:
                    return key;
            }
        }

        private StageDefinition StageOf(string musicKey)
        {
            if (_flow == null || string.IsNullOrEmpty(musicKey) || !musicKey.StartsWith(ShopCatalog.MusicPrefix, StringComparison.Ordinal))
            {
                return null;
            }
            return _flow.FindStage(musicKey.Substring(ShopCatalog.MusicPrefix.Length));
        }

        private Color ItemAccent(string key)
        {
            if (_tab == PatternsTab)
            {
                return CardPatterns.ToColor(CardCatalog.Pattern(key).Ink);
            }
            if (_tab == MusicTab)
            {
                StageDefinition stage = StageOf(key);
                if (stage != null)
                {
                    Color color = stage.Color;
                    color.a = 1f;
                    return color;
                }
            }
            if (_tab == ColorsTab && CharacterPalettes.TryParseKey(key, out string character, out int palette))
            {
                // 衣装のいちばん目立つ色に色違いを当てた色（暗すぎる色は縁が見えないので明るくする）。
                CharacterConfigAsset asset = CharacterAsset(character);
                Color[] swatch = asset != null ? CharacterPalettes.SwatchOf(asset.Costume) : new Color[0];
                if (swatch.Length > 0)
                {
                    Color color = CharacterPalettes.Apply(MostVivid(swatch), palette);
                    Color.RGBToHSV(color, out float h, out float sat, out float v);
                    return Color.HSVToRGB(h, sat, Mathf.Max(v, 0.55f));
                }
            }
            return MenuAccents.Network;
        }

        // 決定: MISSIONS は引き直し、ショップは交換（持っていなければ）か装備。どちらも 1 回目は「もう 1 回」を待つ（間違えて使わない）。
        private void Activate(int index)
        {
            if (index < 0 || index >= RowCount)
            {
                return;
            }
            if (_tab == MissionsTab)
            {
                ActivateMission(index);
                return;
            }
            string key = _items[index];
            if (Owned(key))
            {
                _armed = -1;
                if (!Equipped(key))
                {
                    Equip(key);
                    Store.Save(_profile);
                }
                _message = string.Empty;
                RefreshRows();
                Describe(index);
                return;
            }
            ShopCatalog.TryPrice(key, out _, out int price);
            if (_profile.Points < price)
            {
                _armed = -1;
                _message = Loc.T($"Not enough points ({price - _profile.Points:N0} P more). Complete missions to earn points.",
                    $"ポイントが足りません（あと {price - _profile.Points:N0} P）。ミッションを達成するともらえます。");
                Describe(index);
                return;
            }
            if (_armed != index)
            {
                _armed = index;
                _message = Loc.T($"Press again to buy for {price:N0} P.", $"もう一度押すと {price:N0} P で交換します。");
                Describe(index);
                return;
            }
            _armed = -1;
            if (ShopCatalog.TryBuy(_profile, key))
            {
                Equip(key);
                Store.Save(_profile);
                UiSounds.Find()?.Play(SoundId.AchievementUnlock);
                _message = Loc.T("Bought and equipped.", "交換して装備しました。");
            }
            RefreshRows();
            Describe(index);
        }

        private void ActivateMission(int index)
        {
            DateTime now = Clock();
            if (!DailyMissions.CanReroll(_profile, index, now))
            {
                _armed = -1;
                MissionSlot slot = _profile.Missions[index];
                _message = slot != null && slot.Done
                    ? Loc.T("Done. A new mission comes tomorrow.", "達成しました。明日、新しいミッションに替わります。")
                    : Loc.T("You have already rerolled today.", "今日はもう引き直しました。");
                Describe(index);
                return;
            }
            if (_armed != index)
            {
                _armed = index;
                _message = Loc.T("Press again to reroll this mission (once a day).", "もう一度押すと、このミッションを引き直します（1 日 1 回）。");
                Describe(index);
                return;
            }
            _armed = -1;
            if (DailyMissions.TryReroll(_profile, index, now))
            {
                Store.Save(_profile);
                _message = Loc.T("Rerolled.", "引き直しました。");
            }
            RefreshRows();
            Describe(index);
        }

        private void Equip(string key)
        {
            switch (_tab)
            {
                case PatternsTab:
                    _profile.ChoosePattern(key);
                    break;
                case TitlesTab:
                    _profile.ChooseTitle(key);
                    break;
                case MusicTab:
                {
                    string stage = string.IsNullOrEmpty(key) ? string.Empty : key.Substring(ShopCatalog.MusicPrefix.Length);
                    _profile.ChooseMenuMusic(stage);
                    if (_music != null)
                    {
                        _music.MenuStage = _profile.MenuMusic;
                    }
                    break;
                }
                case ColorsTab:
                    if (CharacterPalettes.TryParseKey(key, out string character, out int palette))
                    {
                        _profile.ChooseColor(character, palette);
                    }
                    break;
            }
        }

        private void LinkRows(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _rows[i].Button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? _rows[i - 1].Button : null,
                    selectOnDown = i + 1 < count ? _rows[i + 1].Button : null,
                };
            }
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i] != null)
                {
                    _tabs[i].color = i == _tab ? _tabColor : new Color(_tabColor.r, _tabColor.g, _tabColor.b, _tabColor.a * 0.42f);
                }
            }
            if (_tabLine != null && _tab < _tabs.Length && _tabs[_tab] != null)
            {
                var tabRect = (RectTransform)_tabs[_tab].transform;
                _tabLine.anchoredPosition = new Vector2(tabRect.anchoredPosition.x, _tabLine.anchoredPosition.y);
                _tabLine.sizeDelta = new Vector2(Mathf.Min(tabRect.sizeDelta.x, _tabs[_tab].preferredWidth), _tabLine.sizeDelta.y);
            }
        }

        private void Describe(int index)
        {
            if (index != _selected)
            {
                // 別の行へ動いたら、「もう 1 回」の待ちとお知らせを消す。
                if (_selected >= 0)
                {
                    _armed = -1;
                    _message = string.Empty;
                }
                _selected = index;
            }
            bool japanese = Loc.Japanese;
            bool cardTab = _tab == PatternsTab || _tab == TitlesTab;
            ShowCardPreview(cardTab && index >= 0 ? _items[index] : null);
            ShowColorPreview(_tab == ColorsTab && index >= 0 ? _items[index] : null);
            if (_tab == MusicTab)
            {
                PreviewMusic(index >= 0 ? _items[index] : string.Empty);
            }
            if (index < 0)
            {
                ShowHeading(TabNames[_tab], MenuAccents.Network);
                SetDescription(Loc.T("Nothing here yet.", "まだありません。"), MenuAccents.Network);
                return;
            }
            var text = new StringBuilder();
            Color accent;
            if (_tab == MissionsTab)
            {
                MissionSlot slot = _profile.Missions[index];
                MissionDef def = DailyMissions.Find(slot?.Key);
                accent = slot != null && slot.Done ? LockedAccent : TierAccents[index % TierAccents.Length];
                string[] tiers = { "EASY", "MEDIUM", "HARD" };
                string[] tiersJa = { "易", "中", "難" };
                ShowHeading(tiers[index % 3], accent);
                text.Append(DailyMissions.TextOf(def, slot, japanese, CharacterName));
                text.Append('\n').Append(Loc.T("PROGRESS  ", "進み具合  ")).Append(slot != null && slot.Done ? Loc.T("DONE", "達成") : DailyMissions.ProgressText(def, slot));
                if (def != null)
                {
                    text.Append('\n').Append(Loc.T($"REWARD  {DailyMissions.PointsOf(def.Tier)} P", $"報酬  {DailyMissions.PointsOf(def.Tier)} P（{tiersJa[index % 3]}）"));
                }
                TimeSpan left = DailyMissions.UntilNextDay(Clock());
                text.Append('\n').Append(Loc.T($"NEW MISSIONS IN {(int)left.TotalHours}:{left.Minutes:00}", $"次のミッションまで {(int)left.TotalHours}:{left.Minutes:00}"));
                text.Append('\n').Append(DailyMissions.CanReroll(_profile, index, Clock())
                    ? Loc.T("Reroll: available (once a day)", "引き直し: できます（1 日 1 回）")
                    : Loc.T("Reroll: used today", "引き直し: 今日は使いました"));
            }
            else
            {
                string key = _items[index];
                accent = Owned(key) ? ItemAccent(key) : LockedAccent;
                ShowHeading(ItemName(key, false), accent);
                text.Append(ItemDescription(key, japanese));
                if (Equipped(key))
                {
                    text.Append('\n').Append(Loc.T("EQUIPPED", "装備中"));
                }
                else if (Owned(key))
                {
                    text.Append('\n').Append(Loc.T("OWNED — press to equip", "所持 — 決定で装備"));
                }
                else
                {
                    ShopCatalog.TryPrice(key, out _, out int price);
                    text.Append('\n').Append(Loc.T($"PRICE  {price:N0} P   (you have {_profile.Points:N0} P)", $"交換  {price:N0} P（所持 {_profile.Points:N0} P）"));
                }
            }
            if (_message.Length > 0)
            {
                text.Append('\n').Append(_message);
            }
            SetDescription(text.ToString(), accent);
            _panel?.SetAccent(accent);
        }

        private string ItemDescription(string key, bool japanese)
        {
            switch (_tab)
            {
                case PatternsTab:
                    return Loc.T("A pattern for your player card (waiting room, match intro, scoreboard, results).",
                        "プレイヤーの札の模様（待機所・試合の始まりの紹介・右上の札・結果に出る）。");
                case TitlesTab:
                    return Loc.T("A title for your player card (waiting room, match intro).", "プレイヤーの札の称号（待機所・試合の始まりの紹介に出る）。");
                case MusicTab:
                    return string.IsNullOrEmpty(key)
                        ? Loc.T("The usual title theme in the title screen and menus.", "タイトルとメニューで、いつものタイトルの曲を流す。")
                        : Loc.T("Play this stage's music in the title screen and menus. Playing now as a preview.",
                            "このステージの曲を、タイトルとメニューで流す（今、試しに流しています）。");
                case ColorsTab:
                    return Loc.T("A color for this character's outfit. Choose it in character select with Z / X (LT / RT). "
                        + "Your player color (the body) stays the same.",
                        "このキャラクターの衣装の色。キャラクター選択で Z ／ X（LT ／ RT）で選ぶ。体のプレイヤーの色は変わらない。");
                default:
                    return string.Empty;
            }
        }

        private void ShowHeading(string word, Color accent)
        {
            HeadingText = word;
            _heading?.Show(word, accent);
        }

        private void SetDescription(string text, Color accent)
        {
            DescriptionText = text;
            _description?.Show(text, accent);
        }

        private void ShowCardPreview(string key)
        {
            if (_cardPreview == null)
            {
                return;
            }
            bool shown = key != null;
            if (_cardPreview.activeSelf != shown)
            {
                _cardPreview.SetActive(shown);
            }
            if (!shown)
            {
                return;
            }
            PlayerCard card = PlayerCard.Of(_profile);
            TitleDef title = _tab == TitlesTab ? CardCatalog.Title(key) : card.TitleDef;
            PatternDef pattern = _tab == PatternsTab ? CardCatalog.Pattern(key) : card.PatternDef;
            bool japanese = Loc.Japanese;
            if (_cardPreviewPattern != null)
            {
                _cardPreviewPattern.SetPattern(pattern, 0.34f);
            }
            if (_cardPreviewPlate != null)
            {
                _cardPreviewPlate.color = pattern.Shape == CardPatternShape.Plain ? new Color(0.09f, 0.1f, 0.16f, 1f) : CardPatterns.ToColor(pattern.Base);
            }
            if (_cardPreviewName != null)
            {
                string name = PlayerPrefs.GetString(PlayerNameKey, string.Empty).Trim();
                _cardPreviewName.text = name.Length > 0 ? name : "PLAYER";
            }
            if (_cardPreviewTitle != null)
            {
                _cardPreviewTitle.text = CardCatalog.TitleText(title, japanese);
                _cardPreviewTitle.font = GameFonts.Switch(_cardPreviewTitle.font, japanese);
            }
        }

        // 色違いの見本（いつもの色と、この品の色）。
        private void ShowColorPreview(string key)
        {
            if (_colorPreview == null)
            {
                return;
            }
            bool shown = CharacterPalettes.TryParseKey(key, out string character, out int palette);
            CharacterConfigAsset asset = shown ? CharacterAsset(character) : null;
            shown = asset != null;
            if (_colorPreview.activeSelf != shown)
            {
                _colorPreview.SetActive(shown);
            }
            if (!shown)
            {
                return;
            }
            bool japanese = Loc.Japanese;
            _colorBefore?.Show(asset.Costume, 0, CharacterPalettes.All[0].NameIn(japanese));
            _colorAfter?.Show(asset.Costume, palette, CharacterPalettes.All[palette].NameIn(japanese));
        }

        // 「キャラクター — 色の名前」。
        private string ColorName(string key, bool japanese)
        {
            if (!CharacterPalettes.TryParseKey(key, out string character, out int palette))
            {
                return key;
            }
            return $"{CharacterName(character)} — {CharacterPalettes.All[palette].NameIn(japanese)}";
        }

        private static Color MostVivid(Color[] colors)
        {
            Color best = colors[0];
            float score = -1f;
            foreach (Color color in colors)
            {
                Color.RGBToHSV(color, out _, out float s, out float v);
                if (s * v > score)
                {
                    score = s * v;
                    best = color;
                }
            }
            return best;
        }

        private CharacterConfigAsset CharacterAsset(string key)
        {
            if (_roster != null)
            {
                foreach (CharacterConfigAsset character in _roster.Characters)
                {
                    if (character != null && character.name == key)
                    {
                        return character;
                    }
                }
            }
            return null;
        }

        private string CharacterName(string key)
        {
            if (_roster != null)
            {
                foreach (CharacterConfigAsset character in _roster.Characters)
                {
                    if (character != null && character.name == key)
                    {
                        return character.DisplayName;
                    }
                }
            }
            return string.IsNullOrEmpty(key) ? "?" : key;
        }

        private void Update()
        {
            if (Time.frameCount == _shownAtFrame)
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool Pressed(Key key) => keyboard != null && keyboard[key].wasPressedThisFrame;
            if (Pressed(Key.LeftArrow) || Pressed(Key.Q) || (pad != null && pad.leftShoulder.wasPressedThisFrame))
            {
                SwitchTab(_tab - 1);
            }
            if (Pressed(Key.RightArrow) || Pressed(Key.E) || (pad != null && pad.rightShoulder.wasPressedThisFrame))
            {
                SwitchTab(_tab + 1);
            }
            if (RowCount == 0 && (Pressed(Key.Escape) || (pad != null && pad.buttonEast.wasPressedThisFrame)))
            {
                Cancelled?.Invoke();
            }
        }
    }
}
