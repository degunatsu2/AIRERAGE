using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Match;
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
    /// 自分の戦績（U-4。docs/23_quality_up_plan.md T10-15。NETWORK の下の PROFILE）と、実績（L-1）・プレイヤーの札（L-2）・熟練度（L-3。T10-27）。
    /// - 上のタブ: OVERVIEW（全体と試合の種類ごと）・CHARACTERS（キャラクターごと。試合の多い順。熟練度のレベル）・HISTORY（最近の 20 試合）・
    ///   ACHIEVEMENTS（実績。見ていない物が上。進み具合の横棒と報酬）・CARD（称号と模様を選ぶ。右に札の見本）。← → ／ LB RB とクリックで切り替える。
    /// - 開いたときに、まだ渡していない実績と熟練度の報酬を渡す（前の版で遊んだ分も数え直す。ProfileRewards.Refresh）。
    /// - 左の行を選ぶと、右に見出しの札と、数字の説明の札、下に横棒のグラフ（OVERVIEW はよく使うキャラクター、CHARACTERS はよく使う技）。
    /// 手本: Overwatch の経歴（全体と遊び方ごとの勝率、よく使うヒーローを遊んだ時間の順に棒で）、スマブラの記録（ファイターごとの使った回数と
    /// 撃破、自己最高）、Brawlhalla の統計（レジェンドごとの試合・勝ち・ダメージ・撃破・落ちた数）。
    /// 読むだけで、戦績は書き換えない（数えるのは CareerRecorder）。
    /// </summary>
    public sealed class ProfileScreen : MonoBehaviour
    {
        /// <summary>行の左の端（見出しの 1 文字目の線。リプレイの一覧と同じ）。</summary>
        public const float RowLeft = 66f;

        /// <summary>行の間隔。</summary>
        public const float RowStep = 78f;

        /// <summary>横棒のグラフの本数。</summary>
        public const int BarCount = 3;

        /// <summary>タブの名前。</summary>
        public static readonly string[] TabNames = { "OVERVIEW", "CHARACTERS", "HISTORY", "ACHIEVEMENTS", "CARD" };

        /// <summary>実績のタブ（L-1。docs/23 6.27）。</summary>
        public const int AchievementsTab = 3;

        /// <summary>プレイヤーの札のタブ（L-2。称号と模様を選ぶ）。</summary>
        public const int CardTab = 4;

        public const string HintEnglish = "↑↓: select     Enter / A: equip (CARD)     ← → / LB RB: tab     Esc / B: back";
        public const string HintJapanese = "↑↓:選択　　Enter ／ A: 装備（CARD）　　← → ／ LB RB: タブ　　Esc ／ B: 戻る";

        // 札の見本に出す名前（OnlineConnection.PlayerNameKey と同じ。Runtime から Net を参照しないので文字で）。
        private const string PlayerNameKey = "Airerage.PlayerName";

        // 持っていない物・達成していない実績の色。
        private static readonly Color LockedAccent = new Color(0.55f, 0.58f, 0.66f);

        // OVERVIEW の行（全体と試合の種類）。
        private static readonly string[] OverviewRows = { "ALL MATCHES", "VS CPU", "LOCAL", "NETWORK" };

        [Tooltip("行の札の元（隠しておき、実行中に行の数だけ複製する）")]
        [SerializeField] private MenuOption _template;
        [Tooltip("行を並べるスクロールの中身")]
        [SerializeField] private RectTransform _content;
        [Tooltip("タブの名前（OVERVIEW・CHARACTERS・HISTORY の順。押すと切り替える）")]
        [SerializeField] private Text[] _tabs = new Text[0];
        [Tooltip("今のタブの下の線")]
        [SerializeField] private RectTransform _tabLine;
        [Tooltip("右の見出しの札")]
        [SerializeField] private HeadingPlate _heading;
        [Tooltip("右の説明の札（数字）")]
        [SerializeField] private DescriptionPlate _description;
        [Tooltip("左の白い背景（帯を行の色に）")]
        [SerializeField] private MainMenuPanel _panel;
        [Tooltip("キャラクターの一覧（名前・色・技の名前）")]
        [SerializeField] private CharacterRoster _roster;
        [Tooltip("横棒のグラフ（出さないタブでは隠す）")]
        [SerializeField] private GameObject _barsRoot;
        [Tooltip("横棒のグラフの見出し（MOST USED MOVES など）")]
        [SerializeField] private Text _barsTitle;
        [Tooltip("横棒の名前（BarCount 本）")]
        [SerializeField] private Text[] _barLabels = new Text[0];
        [Tooltip("横棒の塗り（左を軸に幅を変える。BarCount 本）")]
        [SerializeField] private Image[] _barFills = new Image[0];
        [Tooltip("横棒の右の数（BarCount 本）")]
        [SerializeField] private Text[] _barValues = new Text[0];
        [Tooltip("横棒のいちばん長い幅（下地の幅が分からないときだけ。ふつうは下地の幅）")]
        [SerializeField] private float _barWidth = 380f;
        [Tooltip("札の見本（CARD のタブだけ出す。L-2）")]
        [SerializeField] private GameObject _cardPreview;
        [Tooltip("札の見本の面")]
        [SerializeField] private SlantedPlate _cardPreviewPlate;
        [Tooltip("札の見本の模様")]
        [SerializeField] private CardPatternGraphic _cardPreviewPattern;
        [Tooltip("札の見本の名前")]
        [SerializeField] private Text _cardPreviewName;
        [Tooltip("札の見本の称号")]
        [SerializeField] private Text _cardPreviewTitle;

        private readonly List<MenuOption> _rows = new List<MenuOption>();
        // CHARACTERS のタブの行のキャラクター（ロスターの順を試合の多い順に並べ替えた物）。
        private readonly List<CharacterConfigAsset> _characters = new List<CharacterConfigAsset>();
        // ACHIEVEMENTS のタブの行の実績（見ていない物が上）と、CARD のタブの行（称号と模様）。
        private readonly List<AchievementDef> _achievements = new List<AchievementDef>();
        private readonly List<CardItem> _cardItems = new List<CardItem>();
        private ProfileStore _store;
        private PlayerProfile _profile = new PlayerProfile();
        private bool _tutorialDone;
        private CareerRecord _career = new CareerRecord();
        private GameFlow _flow;
        private int _tab;
        private int _selected = -1;
        private int _shownAtFrame = -1;
        private Color _tabColor = Color.black;

        /// <summary>戻る操作をした。</summary>
        public event Action Cancelled;

        public bool IsShowing => gameObject.activeSelf;

        /// <summary>プロフィールの置き場所（初めは ProfileStore.Default。テストで一時的なフォルダにする）。</summary>
        public ProfileStore Store
        {
            get => _store ?? (_store = ProfileStore.Default);
            set => _store = value;
        }

        /// <summary>今のタブ（0 OVERVIEW・1 CHARACTERS・2 HISTORY）。</summary>
        public int Tab => _tab;

        /// <summary>今のタブの行の数（テスト用）。</summary>
        public int RowCount { get; private set; }

        /// <summary>カーソルの行（なければ -1）。</summary>
        public int SelectedIndex => _selected;

        /// <summary>行の札（テスト用。表示しているのは RowCount 個）。</summary>
        public IReadOnlyList<MenuOption> Rows => _rows;

        public string HeadingText { get; private set; } = string.Empty;

        public string DescriptionText => _description != null && _description.Text != null ? _description.Text.text : string.Empty;

        /// <summary>横棒を出しているか。</summary>
        public bool BarsShown => _barsRoot != null && _barsRoot.activeSelf;

        /// <summary>横棒の名前（出している分。テスト用）。</summary>
        public string BarLabel(int index) => index >= 0 && index < _barLabels.Length && _barLabels[index] != null ? _barLabels[index].text : string.Empty;

        /// <summary>開いているプロフィール（テスト用）。</summary>
        public PlayerProfile Profile => _profile;

        /// <summary>札の見本を出しているか。</summary>
        public bool CardPreviewShown => _cardPreview != null && _cardPreview.activeSelf;

        /// <summary>札の見本の称号の文字（テスト用）。</summary>
        public string CardPreviewTitle => _cardPreviewTitle != null ? _cardPreviewTitle.text : string.Empty;

        /// <summary>札の見本の模様（無地は null。テスト用）。</summary>
        public PatternDef CardPreviewPattern => _cardPreviewPattern != null ? _cardPreviewPattern.Pattern : null;

        /// <summary>CARD のタブの行（称号か模様と、その鍵）。</summary>
        public readonly struct CardItem
        {
            public readonly bool IsTitle;
            public readonly string Key;

            public CardItem(bool isTitle, string key)
            {
                IsTitle = isTitle;
                Key = key ?? string.Empty;
            }
        }

        /// <summary>CARD のタブの行 index（テスト用）。</summary>
        public CardItem CardItemAt(int index) => _cardItems[index];

        /// <summary>ACHIEVEMENTS のタブの行 index の実績（テスト用）。</summary>
        public AchievementDef AchievementAt(int index) => _achievements[index];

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

        /// <summary>出す（プロフィールを読み直す。いつも OVERVIEW の ALL MATCHES から）。</summary>
        public void Show()
        {
            gameObject.SetActive(true);
            _flow = _flow != null ? _flow : FindFirstObjectByType<GameFlow>();
            _profile = Store.Load();
            _tutorialDone = Airerage.Runtime.Tutorial.TutorialRecord.Completed;
            // まだ渡していない実績と熟練度の報酬を渡す（前の版で遊んだ分・後から足した実績も、通算から数え直して達成にする。L-1・L-3）。
            List<RewardNotice> notices = ProfileRewards.Refresh(_profile, _tutorialDone, DateTime.UtcNow);
            if (notices.Count > 0)
            {
                Store.Save(_profile);
                RewardToastHud.Find().Show(notices);
            }
            _career = _profile.Career ?? new CareerRecord();
            _tab = 0;
            _selected = -1;
            _shownAtFrame = Time.frameCount;
            Refresh();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>タブ tab（0〜4）に切り替える。</summary>
        public void SwitchTab(int tab)
        {
            tab = Mathf.Clamp(tab, 0, TabNames.Length - 1);
            if (tab == _tab)
            {
                return;
            }
            _tab = tab;
            _selected = -1;
            UiSounds.Find()?.Play(SoundId.UiMove);
            Refresh();
        }

        // 今のタブの行を作り直して、最初の行を選ぶ。
        private void Refresh()
        {
            _template.gameObject.SetActive(false);
            _characters.Clear();
            _achievements.Clear();
            _cardItems.Clear();
            int count;
            switch (_tab)
            {
                case 1:
                    SortCharacters();
                    count = _characters.Count;
                    break;
                case AchievementsTab:
                    SortAchievements();
                    count = _achievements.Count;
                    break;
                case CardTab:
                    BuildCardItems();
                    count = _cardItems.Count;
                    break;
                case 2:
                    count = _career.Recent.Count;
                    break;
                default:
                    count = OverviewRows.Length;
                    break;
            }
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

        // ロスターのキャラクターを、試合の多い順に（同じならロスターの順）。遊んでいないキャラクターも出す（下に）。
        private void SortCharacters()
        {
            if (_roster == null)
            {
                return;
            }
            foreach (CharacterConfigAsset character in _roster.Characters)
            {
                if (character != null)
                {
                    _characters.Add(character);
                }
            }
            var order = new Dictionary<CharacterConfigAsset, int>();
            for (int i = 0; i < _characters.Count; i++)
            {
                order[_characters[i]] = i;
            }
            _characters.Sort((a, b) =>
            {
                int matchesA = MatchesOf(a);
                int matchesB = MatchesOf(b);
                return matchesA != matchesB ? matchesB.CompareTo(matchesA) : order[a].CompareTo(order[b]);
            });
        }

        private int MatchesOf(CharacterConfigAsset character)
        {
            CharacterCareer career = _career.CharacterOf(character.name);
            return career != null ? career.Totals.Matches : 0;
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

        // 実績: 見ていない（NEW の）物を上に、ほかは一覧の順（分類ごと）。
        private void SortAchievements()
        {
            foreach (AchievementDef def in Achievements.All)
            {
                if (IsNew(def.Key))
                {
                    _achievements.Add(def);
                }
            }
            foreach (AchievementDef def in Achievements.All)
            {
                if (!IsNew(def.Key))
                {
                    _achievements.Add(def);
                }
            }
        }

        private bool IsNew(string key)
        {
            AchievementUnlock unlock = _profile.Achievements.Find(a => string.Equals(a.Key, key, StringComparison.Ordinal));
            return unlock != null && !unlock.Seen;
        }

        // 札: 称号（なし → 持っている物 → 持っていない物）と模様（無地 → 持っている物 → 持っていない物）。持っていない熟練度の称号は、
        // キャラクターごとに次の段だけ（32 個並ぶと探しにくいので）。
        private void BuildCardItems()
        {
            _cardItems.Add(new CardItem(true, CardCatalog.NoTitle));
            AddCardItems(true, true);
            AddCardItems(true, false);
            _cardItems.Add(new CardItem(false, CardCatalog.PlainPattern));
            AddCardItems(false, true);
            AddCardItems(false, false);
        }

        private void AddCardItems(bool titles, bool owned)
        {
            int count = titles ? CardCatalog.Titles.Count : CardCatalog.Patterns.Count;
            for (int i = 1; i < count; i++)
            {
                string key = titles ? CardCatalog.Titles[i].Key : CardCatalog.Patterns[i].Key;
                if (_profile.Owns(key) != owned)
                {
                    continue;
                }
                if (!owned && titles && ProfileRewards.TryParseMasteryTitle(key, out string character, out int tier) && tier > 1
                    && !_profile.Owns(Mastery.TitleKey(character, tier - 1)))
                {
                    continue;
                }
                _cardItems.Add(new CardItem(titles, key));
            }
        }

        private bool Owned(CardItem item)
        {
            return item.IsTitle
                ? item.Key.Length == 0 || _profile.Owns(item.Key)
                : item.Key == CardCatalog.PlainPattern || _profile.Owns(item.Key);
        }

        private bool Equipped(CardItem item)
        {
            PlayerCard card = PlayerCard.Of(_profile);
            return item.IsTitle ? CardCatalog.TitleIndex(item.Key) == card.Title : CardCatalog.PatternIndex(item.Key) == card.Pattern;
        }

        private static string CardItemName(CardItem item, bool japanese)
        {
            if (item.IsTitle)
            {
                return item.Key.Length == 0 ? Loc.T("NO TITLE", "称号なし") : CardCatalog.TitleText(CardCatalog.Title(item.Key), japanese);
            }
            return CardCatalog.PatternText(CardCatalog.Pattern(item.Key), japanese);
        }

        // 行を決定した: CARD のタブなら、持っている称号・模様を装備する（ほかのタブは何もしない）。
        private void Activate(int index)
        {
            if (_tab != CardTab || index < 0 || index >= _cardItems.Count)
            {
                return;
            }
            CardItem item = _cardItems[index];
            if (!Owned(item) || Equipped(item))
            {
                return;
            }
            bool changed = item.IsTitle ? _profile.ChooseTitle(item.Key) : _profile.ChoosePattern(item.Key);
            if (!changed)
            {
                return;
            }
            Store.Save(_profile);
            for (int i = 0; i < RowCount && i < _rows.Count; i++)
            {
                FillRow(_rows[i], i);
            }
            Describe(index);
        }

        /// <summary>CARD のタブの行 index を決定する（テスト用。クリック・Enter と同じ）。</summary>
        public void ActivateRow(int index)
        {
            Activate(index);
        }

        // 行の名前と、札の右の小さな説明（勝ち ／ 試合、順位など）。
        private void FillRow(MenuOption row, int index)
        {
            switch (_tab)
            {
                case 1:
                {
                    CharacterConfigAsset character = _characters[index];
                    CharacterCareer career = _career.CharacterOf(character.name);
                    row.SetLabel(character.DisplayName);
                    bool played = career != null && career.Totals.Matches > 0;
                    // 熟練度のレベル（L-3）も。
                    int level = ProfileRewards.LevelOf(_career, character.name);
                    string sub = played ? $"LV{level}  {career.Totals.Matches} / {Percent(career.Totals.WinRate)}" : "-";
                    row.SetSub(sub, played ? $"Lv{level}  {career.Totals.Matches}戦 {Percent(career.Totals.WinRate)}" : "未使用");
                    row.SetAccent(Opaque(character.ThemeColor), true);
                    break;
                }
                case 2:
                {
                    MatchSummary match = _career.Recent[index];
                    DateTime? date = match.LocalDate;
                    string when = date.HasValue ? date.Value.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture) : "--/-- --:--";
                    StageDefinition stage = _flow != null ? _flow.FindStage(match.Stage) : null;
                    row.SetLabel($"{when}  {(stage != null ? stage.DisplayName : match.Stage)}");
                    row.SetSub(PlaceShort(match), PlaceShort(match));
                    row.SetAccent(stage != null ? Opaque(stage.Color) : MenuAccents.Network, true);
                    break;
                }
                case AchievementsTab:
                {
                    AchievementDef def = _achievements[index];
                    bool unlocked = _profile.HasAchievement(def.Key);
                    row.SetLabel(Loc.Japanese ? def.NameJa : def.NameEn);
                    if (IsNew(def.Key))
                    {
                        row.SetSub("NEW!", "NEW!");
                    }
                    else if (unlocked)
                    {
                        row.SetSub("DONE", "達成");
                    }
                    else
                    {
                        string progress = Achievements.ProgressText(def, Achievements.Progress(def, _profile, _tutorialDone));
                        row.SetSub(progress, progress);
                    }
                    row.SetAccent(unlocked ? GroupAccent(def.Group) : LockedAccent, true);
                    break;
                }
                case CardTab:
                {
                    CardItem item = _cardItems[index];
                    bool owned = Owned(item);
                    row.SetLabel(CardItemName(item, Loc.Japanese));
                    if (Equipped(item))
                    {
                        row.SetSub("EQUIPPED", "装備中");
                    }
                    else if (owned)
                    {
                        row.SetSub(item.IsTitle ? "TITLE" : "PATTERN", item.IsTitle ? "称号" : "模様");
                    }
                    else
                    {
                        row.SetSub("LOCKED", "未入手");
                    }
                    row.SetAccent(owned ? CardAccent(item) : LockedAccent, true);
                    break;
                }
                default:
                {
                    CareerTotals totals = OverviewTotals(index);
                    row.SetLabel(OverviewRows[index]);
                    string sub = totals.Matches > 0 ? $"{totals.Wins}W / {totals.Matches}" : "-";
                    row.SetSub(sub, totals.Matches > 0 ? $"{totals.Matches}戦{totals.Wins}勝" : "-");
                    row.SetAccent(OverviewAccent(index), true);
                    break;
                }
            }
        }

        private CareerTotals OverviewTotals(int index)
        {
            switch (index)
            {
                case 1:
                    return _career.VsCpu;
                case 2:
                    return _career.Local;
                case 3:
                    return _career.Network;
                default:
                    return _career.All;
            }
        }

        /// <summary>実績の分類の色。</summary>
        public static Color GroupAccent(AchievementGroup group)
        {
            switch (group)
            {
                case AchievementGroup.Victory:
                    return new Color(1f, 0.8f, 0.25f);
                case AchievementGroup.Combat:
                    return new Color(1f, 0.42f, 0.42f);
                case AchievementGroup.Movement:
                    return new Color(0.35f, 0.9f, 1f);
                case AchievementGroup.Coins:
                    return new Color(1f, 0.9f, 0.3f);
                case AchievementGroup.Explore:
                    return new Color(0.7f, 0.56f, 1f);
                default:
                    return MenuAccents.Network;
            }
        }

        // 札の行の色（称号は金、模様は模様の色）。
        private static Color CardAccent(CardItem item)
        {
            if (item.IsTitle)
            {
                return new Color(1f, 0.82f, 0.36f);
            }
            PatternDef pattern = CardCatalog.Pattern(item.Key);
            return pattern.Shape == CardPatternShape.Plain ? MenuAccents.Network : CardPatterns.ToColor(pattern.Ink);
        }

        private static Color OverviewAccent(int index)
        {
            switch (index)
            {
                case 1:
                    return MenuAccents.Single;
                case 2:
                    return MenuAccents.Local;
                default:
                    return MenuAccents.Network;
            }
        }

        // 上下の移動（明示的に。いちばん上と下ではそれ以上動かない）。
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

        // 右の見出し・説明・横棒、左の白い背景の帯。
        private void Describe(int index)
        {
            _selected = index;
            ShowCardPreview(_tab == CardTab && index >= 0 ? _cardItems[index] : (CardItem?)null);
            if (index < 0)
            {
                ShowHeading("PROFILE", MenuAccents.Network);
                _description?.Show(Loc.T("No matches yet. Matches that reach the results screen are counted here (training and time attack are not).",
                    "まだ試合がありません。結果の画面まで進んだ試合が、ここに数えられます（トレーニングとタイムアタックは数えません）。"), MenuAccents.Network);
                HideBars();
                return;
            }
            Color accent;
            switch (_tab)
            {
                case 1:
                {
                    CharacterConfigAsset character = _characters[index];
                    accent = Opaque(character.ThemeColor);
                    ShowHeading(character.DisplayName, accent);
                    CharacterCareer career = _career.CharacterOf(character.name);
                    _description?.Show(CharacterText(character, career), accent);
                    ShowMoveBars(character, career, accent);
                    break;
                }
                case AchievementsTab:
                {
                    AchievementDef def = _achievements[index];
                    bool unlocked = _profile.HasAchievement(def.Key);
                    accent = GroupAccent(def.Group);
                    ShowHeading(def.NameEn, accent);
                    _description?.Show(AchievementText(def, unlocked), accent);
                    float ratio = unlocked ? 1f : Achievements.Ratio(def, _profile, _tutorialDone);
                    string value = unlocked ? Loc.T("DONE", "達成") : Achievements.ProgressText(def, Achievements.Progress(def, _profile, _tutorialDone));
                    ShowBars(Loc.T("PROGRESS", "進み具合"), new[] { Loc.Japanese ? def.NameJa : def.NameEn }, new[] { accent }, new[] { ratio },
                        new[] { value });
                    // 見た実績は NEW を外す（並びは次に開くまで変えない）。
                    if (_profile.MarkSeen(def.Key))
                    {
                        Store.Save(_profile);
                        FillRow(_rows[index], index);
                    }
                    break;
                }
                case CardTab:
                {
                    CardItem item = _cardItems[index];
                    accent = Owned(item) ? CardAccent(item) : LockedAccent;
                    ShowHeading(item.IsTitle ? "TITLE" : "PATTERN", accent);
                    _description?.Show(CardItemText(item), accent);
                    HideBars();
                    break;
                }
                case 2:
                {
                    MatchSummary match = _career.Recent[index];
                    StageDefinition stage = _flow != null ? _flow.FindStage(match.Stage) : null;
                    accent = stage != null ? Opaque(stage.Color) : MenuAccents.Network;
                    ShowHeading(PlaceLong(match), accent);
                    _description?.Show(MatchText(match, stage), accent);
                    HideBars();
                    if (stage != null && _flow != null)
                    {
                        _flow.PreviewStage(stage);
                    }
                    break;
                }
                default:
                {
                    accent = OverviewAccent(index);
                    ShowHeading(OverviewRows[index], accent);
                    _description?.Show(TotalsText(OverviewTotals(index), index == 0), accent);
                    if (index == 0)
                    {
                        ShowCharacterBars(accent);
                    }
                    else
                    {
                        HideBars();
                    }
                    break;
                }
            }
            _panel?.SetAccent(accent);
        }

        private void ShowHeading(string word, Color accent)
        {
            HeadingText = word;
            _heading?.Show(word, accent);
        }

        // 合計の説明（全体は称号と自己最高も）。
        private string TotalsText(CareerTotals totals, bool all)
        {
            if (totals.Matches == 0)
            {
                return Loc.T("No matches yet.", "まだ試合がありません。");
            }
            var text = new StringBuilder();
            AppendTotals(text, totals);
            if (all)
            {
                text.Append('\n').Append(Loc.T($"ACHIEVEMENTS {_profile.Achievements.Count} / {Achievements.All.Count}",
                    $"実績 {_profile.Achievements.Count} / {Achievements.All.Count}"));
                string awards = AwardsText();
                if (awards.Length > 0)
                {
                    text.Append('\n').Append(Loc.T("AWARDS  ", "称号  ")).Append(awards);
                }
            }
            return text.ToString();
        }

        private static void AppendTotals(StringBuilder text, CareerTotals totals)
        {
            text.Append(Loc.T($"MATCHES {totals.Matches}   WINS {totals.Wins}   WIN RATE {Percent(totals.WinRate)}",
                $"試合 {totals.Matches}   勝ち {totals.Wins}   勝率 {Percent(totals.WinRate)}"));
            text.Append('\n').Append(Loc.T($"KO {totals.Knockouts}   FALLS {totals.Falls}   KO/FALL {Ratio(totals.Knockouts, totals.Falls)}",
                $"撃破 {totals.Knockouts}   撃破された {totals.Falls}   撃破/撃破された {Ratio(totals.Knockouts, totals.Falls)}"));
            text.Append('\n').Append(Loc.T($"DAMAGE {totals.Damage} ({PerMatch(totals.Damage, totals.Matches)}/match)   HITS {totals.Hits}",
                $"与えた威力 {totals.Damage}（1試合 {PerMatch(totals.Damage, totals.Matches)}）   当てた数 {totals.Hits}"));
            text.Append('\n').Append(Loc.T($"COINS EARNED {totals.CoinsEarned}   BANKED {totals.CoinsBanked}",
                $"得たコイン {totals.CoinsEarned}   確定 {totals.CoinsBanked}"));
            text.Append('\n').Append(Loc.T($"WIRES {totals.Wires}   GUARDS {totals.Guards}   PLAY TIME {PlayTime(totals.PlayTicks)}",
                $"ワイヤー {totals.Wires}   ガード {totals.Guards}   遊んだ時間 {PlayTime(totals.PlayTicks)}"));
            text.Append('\n').Append(Loc.T(
                $"BEST  COMBO {totals.BestCombo}   SPEED {Speed(totals.TopSpeedCm)}   KO {totals.MostKnockouts}   DAMAGE {totals.MostDamage}   BANK {totals.MostBanked}",
                $"自己最高  コンボ {totals.BestCombo}   速さ {Speed(totals.TopSpeedCm)}   撃破 {totals.MostKnockouts}   威力 {totals.MostDamage}   確定 {totals.MostBanked}"));
        }

        // 称号を得た回数（多い順。0 回は出さない）。
        private string AwardsText()
        {
            var awards = new List<MatchAward>();
            foreach (MatchAward award in Enum.GetValues(typeof(MatchAward)))
            {
                if (award != MatchAward.None && _career.AwardCount((int)award) > 0)
                {
                    awards.Add(award);
                }
            }
            awards.Sort((a, b) =>
            {
                int countA = _career.AwardCount((int)a);
                int countB = _career.AwardCount((int)b);
                return countA != countB ? countB.CompareTo(countA) : ((int)a).CompareTo((int)b);
            });
            var text = new StringBuilder();
            foreach (MatchAward award in awards)
            {
                if (text.Length > 0)
                {
                    text.Append("   ");
                }
                text.Append(AwardText.Title(award)).Append(" ×").Append(_career.AwardCount((int)award));
            }
            return text.ToString();
        }

        private string CharacterText(CharacterConfigAsset character, CharacterCareer career)
        {
            if (career == null || career.Totals.Matches == 0)
            {
                return Loc.T("Not played yet.", "まだ使っていません。");
            }
            var text = new StringBuilder();
            AppendMastery(text, character, career);
            text.Append('\n');
            AppendTotals(text, career.Totals);
            return text.ToString();
        }

        // 熟練度（L-3）: レベルと経験値、次の報酬。
        private static void AppendMastery(StringBuilder text, CharacterConfigAsset character, CharacterCareer career)
        {
            long xp = Mastery.Xp(career.Totals);
            Mastery.Progress(xp, out int level, out long into, out long span);
            bool max = level >= Mastery.MaxLevel;
            string progress = max ? "MAX" : $"{into} / {span} XP";
            text.Append(Loc.T($"MASTERY LV {level}   {progress}", $"熟練度 Lv{level}   {(max ? "最大" : $"{into} / {span} XP")}"));
            int next = NextRewardLevel(level);
            if (next > 0 && Mastery.TryEpithet(character.name, out Mastery.Epithet epithet))
            {
                string reward = next == Mastery.PatternLevel
                    ? Mastery.PatternKey(epithet.Character)
                    : Mastery.TitleKey(epithet.Character, Array.IndexOf(Mastery.TitleLevels, next) + 1);
                text.Append(Loc.T($"   NEXT LV {next}: {ProfileRewards.RewardText(reward, false)}",
                    $"   次の Lv{next}: {ProfileRewards.RewardText(reward, true)}"));
            }
        }

        // level より上で、報酬のあるいちばん近いレベル（なければ 0）。
        private static int NextRewardLevel(int level)
        {
            if (level < Mastery.PatternLevel)
            {
                return Mastery.PatternLevel;
            }
            foreach (int needed in Mastery.TitleLevels)
            {
                if (needed > level)
                {
                    return needed;
                }
            }
            return 0;
        }

        // 実績の説明: 名前（日本語の設定は日本語）・条件・進み具合・報酬・達成した日。
        private string AchievementText(AchievementDef def, bool unlocked)
        {
            bool japanese = Loc.Japanese;
            var text = new StringBuilder();
            text.Append(japanese ? def.NameJa : def.NameEn).Append('\n');
            text.Append(japanese ? def.DescJa : def.DescEn);
            if (!string.IsNullOrEmpty(def.Reward))
            {
                text.Append('\n').Append(Loc.T("REWARD  ", "報酬  ")).Append(ProfileRewards.RewardText(def.Reward, japanese));
            }
            AchievementUnlock unlock = _profile.Achievements.Find(a => string.Equals(a.Key, def.Key, StringComparison.Ordinal));
            if (unlocked && unlock != null && DateTime.TryParse(unlock.Date, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime date))
            {
                text.Append('\n').Append(Loc.T("UNLOCKED  ", "達成  ")).Append(date.ToLocalTime().ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture));
            }
            int done = _profile.Achievements.Count;
            text.Append('\n').Append(Loc.T($"ACHIEVEMENTS {done} / {Achievements.All.Count}", $"実績 {done} / {Achievements.All.Count}"));
            return text.ToString();
        }

        // 札の行の説明: 名前・装備しているか・手に入れ方。
        private string CardItemText(CardItem item)
        {
            bool japanese = Loc.Japanese;
            var text = new StringBuilder();
            text.Append(CardItemName(item, japanese)).Append('\n');
            if (Equipped(item))
            {
                text.Append(Loc.T("Equipped. Shown on your card in network matches and on the 1P card in local matches.",
                    "装備しています。ネットワーク対戦の札と、ローカルの試合の 1P の札に出ます。"));
            }
            else if (Owned(item))
            {
                text.Append(Loc.T("Press Enter / A to equip.", "Enter ／ A で装備します。"));
            }
            else
            {
                text.Append(Loc.T("LOCKED  ", "未入手  ")).Append(ProfileRewards.SourceText(item.Key, japanese, CharacterName));
            }
            return text.ToString();
        }

        // 札の見本（CARD のタブ）: 今の札に、選んでいる行の称号か模様を試しに当てた姿（持っていない物も見られる）。
        private void ShowCardPreview(CardItem? hovered)
        {
            if (_cardPreview == null)
            {
                return;
            }
            bool shown = hovered.HasValue;
            if (_cardPreview.activeSelf != shown)
            {
                _cardPreview.SetActive(shown);
            }
            if (!shown)
            {
                return;
            }
            PlayerCard card = PlayerCard.Of(_profile);
            CardItem item = hovered.Value;
            TitleDef title = item.IsTitle ? CardCatalog.Title(item.Key) : card.TitleDef;
            PatternDef pattern = item.IsTitle ? card.PatternDef : CardCatalog.Pattern(item.Key);
            bool japanese = Loc.Japanese;
            if (_cardPreviewPattern != null)
            {
                _cardPreviewPattern.SetPattern(pattern, 0.34f);
            }
            if (_cardPreviewPlate != null)
            {
                _cardPreviewPlate.color = pattern.Shape == CardPatternShape.Plain
                    ? new Color(0.09f, 0.1f, 0.16f, 1f)
                    : CardPatterns.ToColor(pattern.Base);
            }
            if (_cardPreviewName != null)
            {
                string name = PlayerPrefs.GetString(PlayerNameKey, string.Empty).Trim();
                _cardPreviewName.text = name.Length > 0 ? name : "PLAYER";
            }
            if (_cardPreviewTitle != null)
            {
                string text = CardCatalog.TitleText(title, japanese);
                _cardPreviewTitle.text = text;
                _cardPreviewTitle.font = GameFonts.Switch(_cardPreviewTitle.font, japanese);
            }
        }

        private string MatchText(MatchSummary match, StageDefinition stage)
        {
            var text = new StringBuilder();
            DateTime? date = match.LocalDate;
            text.Append(ModeName(match.Mode));
            if (match.Missions)
            {
                text.Append("  MISSION SURVIVAL");
            }
            text.Append("   ").Append(PlayTime(match.Ticks));
            if (date.HasValue)
            {
                text.Append("   ").Append(date.Value.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture));
            }
            if (stage != null)
            {
                text.Append('\n').Append(Loc.Japanese && !string.IsNullOrEmpty(stage.NameJa) ? stage.NameJa : stage.DisplayName);
            }
            text.Append('\n').Append(CharacterName(match.Character));
            text.Append('\n').Append(Loc.T($"KO {match.Knockouts}   FALLS {match.Falls}   DAMAGE {match.Damage}   COMBO {match.MaxCombo}",
                $"撃破 {match.Knockouts}   撃破された {match.Falls}   威力 {match.Damage}   コンボ {match.MaxCombo}"));
            text.Append('\n').Append(Loc.T($"COINS EARNED {match.CoinsEarned}   BANKED {match.CoinsBanked}   SPEED {Speed(match.TopSpeedCm)}",
                $"得たコイン {match.CoinsEarned}   確定 {match.CoinsBanked}   速さ {Speed(match.TopSpeedCm)}"));
            if (match.Awards != null && match.Awards.Length > 0)
            {
                text.Append('\n');
                for (int i = 0; i < match.Awards.Length; i++)
                {
                    text.Append(i > 0 ? "   " : string.Empty).Append(AwardText.Title((MatchAward)match.Awards[i]));
                }
            }
            return text.ToString();
        }

        // OVERVIEW の ALL: よく使うキャラクター（試合の多い順に 3 体。棒は試合の数、右は勝率）。
        private void ShowCharacterBars(Color accent)
        {
            var played = new List<CharacterCareer>(_career.Characters);
            played.RemoveAll(c => c.Totals.Matches <= 0);
            played.Sort((a, b) => b.Totals.Matches.CompareTo(a.Totals.Matches));
            if (played.Count == 0)
            {
                HideBars();
                return;
            }
            int most = played[0].Totals.Matches;
            var labels = new string[BarCount];
            var colors = new Color[BarCount];
            var ratios = new float[BarCount];
            var values = new string[BarCount];
            for (int i = 0; i < BarCount && i < played.Count; i++)
            {
                CharacterConfigAsset asset = FindCharacter(played[i].Character);
                labels[i] = asset != null ? asset.DisplayName : played[i].Character;
                colors[i] = asset != null ? Opaque(asset.ThemeColor) : accent;
                ratios[i] = (float)played[i].Totals.Matches / most;
                values[i] = Loc.T($"{played[i].Totals.Matches}  {Percent(played[i].Totals.WinRate)}",
                    $"{played[i].Totals.Matches}戦  {Percent(played[i].Totals.WinRate)}");
            }
            ShowBars(Loc.T("MOST PLAYED", "よく使うキャラクター"), labels, colors, ratios, values);
        }

        // CHARACTERS: よく使う技（出した回数の多い順に 3 つ。右は割合）。
        private void ShowMoveBars(CharacterConfigAsset character, CharacterCareer career, Color accent)
        {
            int[] top = career != null ? career.TopMoves(BarCount) : new int[0];
            if (top.Length == 0)
            {
                HideBars();
                return;
            }
            long total = Math.Max(1L, career.TotalUses);
            int most = career.Uses[top[0]];
            var labels = new string[BarCount];
            var colors = new Color[BarCount];
            var ratios = new float[BarCount];
            var values = new string[BarCount];
            for (int i = 0; i < top.Length; i++)
            {
                int uses = career.Uses[top[i]];
                labels[i] = MoveName(character, top[i]);
                colors[i] = accent;
                ratios[i] = (float)uses / most;
                values[i] = $"{uses}  {Percent((float)uses / total)}";
            }
            ShowBars(Loc.T("MOST USED MOVES", "よく使う技"), labels, colors, ratios, values);
        }

        private void ShowBars(string title, string[] labels, Color[] colors, float[] ratios, string[] values)
        {
            if (_barsRoot == null)
            {
                return;
            }
            _barsRoot.SetActive(true);
            if (_barsTitle != null)
            {
                _barsTitle.text = title;
            }
            for (int i = 0; i < BarCount; i++)
            {
                bool shown = i < labels.Length && labels[i] != null;
                if (i < _barLabels.Length && _barLabels[i] != null)
                {
                    _barLabels[i].text = shown ? labels[i] : string.Empty;
                }
                if (i < _barValues.Length && _barValues[i] != null)
                {
                    _barValues[i].text = shown ? values[i] : string.Empty;
                }
                if (i < _barFills.Length && _barFills[i] != null)
                {
                    _barFills[i].gameObject.SetActive(shown);
                    if (shown)
                    {
                        _barFills[i].color = colors[i];
                        RectTransform rect = _barFills[i].rectTransform;
                        // 1 回でも出した物は見えるように、いちばん短くても 2%。
                        // 棒の長さの全体は下地（親）の幅（ビルダーが決める。2026-12-15 の画像で、決め打ちの幅が下地より長くはみ出していた）。
                        float full = rect.parent is RectTransform track && track.sizeDelta.x > 0f ? track.sizeDelta.x : _barWidth;
                        rect.sizeDelta = new Vector2(full * Mathf.Clamp(ratios[i], 0.02f, 1f), rect.sizeDelta.y);
                    }
                }
            }
        }

        private void HideBars()
        {
            if (_barsRoot != null)
            {
                _barsRoot.SetActive(false);
            }
        }

        /// <summary>技の枠 slot（AttackSlot の数）の表示の名前（特殊攻撃と必殺技はキーとキャラクターの技の名前）。</summary>
        public static string MoveName(CharacterConfigAsset character, int slot)
        {
            var attack = (AttackSlot)slot;
            switch (attack)
            {
                case AttackSlot.Ground:
                    return Loc.T("GROUND ATTACK", "地上技");
                case AttackSlot.AirNeutral:
                    return Loc.T("AIR NEUTRAL", "空中N");
                case AttackSlot.AirSide:
                    return Loc.T("AIR SIDE", "空中横");
                case AttackSlot.AirUp:
                    return Loc.T("AIR UP", "空中上");
                case AttackSlot.AirDown:
                    return Loc.T("AIR DOWN", "空中下");
            }
            string key = attack == AttackSlot.Special1 ? "Q" : attack == AttackSlot.Special2 ? "E" : "R";
            SkillText text = character != null ? character.TextOf(attack) : null;
            string name = text == null ? string.Empty : Loc.Japanese ? text.Name : !string.IsNullOrEmpty(text.NameEn) ? text.NameEn : text.Name;
            return string.IsNullOrEmpty(name) ? key : $"{key} {name}";
        }

        private CharacterConfigAsset FindCharacter(string key)
        {
            if (_roster == null)
            {
                return null;
            }
            foreach (CharacterConfigAsset character in _roster.Characters)
            {
                if (character != null && character.name == key)
                {
                    return character;
                }
            }
            return null;
        }

        private string CharacterName(string key)
        {
            CharacterConfigAsset character = FindCharacter(key);
            return character != null ? character.DisplayName : string.IsNullOrEmpty(key) ? "?" : key;
        }

        /// <summary>試合の種類の名前。</summary>
        public static string ModeName(int mode)
        {
            switch ((CareerMode)mode)
            {
                case CareerMode.VsCpu:
                    return "VS CPU";
                case CareerMode.Local:
                    return "LOCAL";
                default:
                    return "NETWORK";
            }
        }

        /// <summary>順位の短い文（"1st/4 WIN"。チーム対戦は "1st/2 TEAMS"）。</summary>
        public static string PlaceShort(MatchSummary match)
        {
            string of = match.Teams > 0 ? $"{match.Teams}T" : match.Players.ToString(CultureInfo.InvariantCulture);
            return $"{Ordinal(match.Place)}/{of}{(match.Won ? " WIN" : string.Empty)}";
        }

        // 見出しの順位（"WIN" か "2ND" など）。
        private static string PlaceLong(MatchSummary match)
        {
            return match.Won ? "WIN" : Ordinal(match.Place).ToUpperInvariant() + " PLACE";
        }

        /// <summary>1st・2nd・3rd・4th…</summary>
        public static string Ordinal(int place)
        {
            int tens = place % 100;
            string suffix = tens >= 11 && tens <= 13 ? "th" : (place % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
            return place.ToString(CultureInfo.InvariantCulture) + suffix;
        }

        /// <summary>割合を "58%" の文字に（切り捨て。0〜100）。</summary>
        public static string Percent(float ratio)
        {
            int percent = Mathf.Clamp(Mathf.FloorToInt(ratio * 100f + 1e-4f), 0, 100);
            return percent.ToString(CultureInfo.InvariantCulture) + "%";
        }

        // 撃破 ÷ 撃破された（撃破されていなければ撃破の数そのまま）。
        private static string Ratio(int knockouts, int falls)
        {
            float ratio = falls > 0 ? (float)knockouts / falls : knockouts;
            return ratio.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static string PerMatch(long total, int matches)
        {
            return matches > 0 ? ((double)total / matches).ToString("0.0", CultureInfo.InvariantCulture) : "0";
        }

        private static string Speed(int cm)
        {
            return (cm * 0.01f).ToString("0.0", CultureInfo.InvariantCulture) + " m/s";
        }

        /// <summary>遊んだ時間（ティック）を "1:02:03" か "12:34" の文字に。</summary>
        public static string PlayTime(long ticks)
        {
            long seconds = Math.Max(0L, ticks) / SimTime.TicksPerSecond;
            long hours = seconds / 3600;
            return hours > 0
                ? $"{hours}:{seconds / 60 % 60:00}:{seconds % 60:00}"
                : $"{seconds / 60}:{seconds % 60:00}";
        }

        private static Color Opaque(Color color)
        {
            color.a = 1f;
            return color;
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
                // 行がないとき（戻る操作を受ける札がない）。
                Cancelled?.Invoke();
            }
        }
    }
}
