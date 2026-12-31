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
    /// - MISSIONS: 今日の 3 つ（易・中・難）と進み具合。達成していない物は、決定 → 確認で引き直す（1 日 1 回）。次の日まで の時間。
    /// - PATTERNS・TITLES・MUSIC・COLORS: ショップ（品ぞろえはいつも同じ）。値段は札の右にいつも出し、買った物は同じ所に「購入済」（ユーザーの要望、
    ///   2026-12-25）。買っていない物は決定で「購入しますか？」の確認（ConfirmDialog）を出し、はいで買ってそのまま付ける。ポイントが足りなければ
    ///   失敗演出（MenuOption.Refuses）。持っている物は決定で付ける
    ///   （模様・称号は札に、曲はタイトルとメニューの曲に、色違い〈V-14〉はそのキャラクターの次の試合の色に）。右下に札の見本（模様・称号）。
    /// - COLORS のタブは、右に選んでいる色のキャラクターの 3D モデル（SelectModelStage。ドラッグ ／ 右スティックで回せる。2026-12-31 のユーザーの要望）。
    ///   説明と色の見本は、その左下にまとめる。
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

        public const string HintEnglish = "↑↓: select     Enter / A: buy · equip · reroll     ← → / LB RB: tab     Esc / B: back";
        public const string HintJapanese = "↑↓:選択　　Enter ／ A: 購入・設定・変更　　← → ／ LB RB: タブ　　Esc ／ B: 戻る";
        private const string TurnHintEnglish = "Drag / RS: turn     ";
        private const string TurnHintJapanese = "ドラッグ ／ RS: 回転　　";

        // 札の見本に出す名前（OnlineConnection.PlayerNameKey と同じ）。
        private const string PlayerNameKey = "Airerage.PlayerName";

        // 達成したミッション。
        private static readonly Color DoneAccent = new Color(0.55f, 0.58f, 0.66f);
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
        [Tooltip("COLORS のタブの説明の札（3D モデルの左下）と、色を着たキャラクターの 3D モデル")]
        [SerializeField] private DescriptionPlate _colorDescription;
        [SerializeField] private SelectModelStage _model;
        [Tooltip("操作の説明（COLORS のタブだけ、モデルの回し方を足す）")]
        [SerializeField] private LocalizedText _hint;
        [Tooltip("購入とミッションの変更の前の確認")]
        [SerializeField] private ConfirmDialog _dialog;

        private readonly List<MenuOption> _rows = new List<MenuOption>();
        private readonly List<string> _items = new List<string>();
        private ProfileStore _store;
        private PlayerProfile _profile = new PlayerProfile();
        private GameFlow _flow;
        private MusicPlayer _music;
        private int _tab;
        private int _selected = -1;
        private int _shownAtFrame = -1;
        private Color _tabColor = Color.black;
        private string _message = string.Empty;

        // COLORS のタブは 2 段: キャラクターの一覧（空）→ そのキャラクターの色。一覧の行の鍵は「@キャラクター」。
        private const string CharacterRow = "@";
        private string _colorsOf = string.Empty;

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

        /// <summary>COLORS のタブで色の一覧を開いているキャラクター（空ならキャラクターの一覧）。</summary>
        public string ColorsOf => _colorsOf;

        /// <summary>ショップのタブの行の品の鍵（テスト用）。</summary>
        public string ItemAt(int index) => _items[index];

        /// <summary>右の見出しと説明（テスト用）。</summary>
        public string HeadingText { get; private set; } = string.Empty;
        public string DescriptionText { get; private set; } = string.Empty;

        /// <summary>購入とミッションの変更の前の確認（テスト用）。</summary>
        public ConfirmDialog Dialog => _dialog;

        /// <summary>COLORS のタブの 3D モデルの舞台（テストと撮影用）。</summary>
        public SelectModelStage Model => _model;

        private void Awake()
        {
            if (_template == null || _content == null || _dialog == null)
            {
                Debug.LogError($"{name}: 行の札の元・スクロールの中身・確認の札のどれかが設定されていません", this);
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
            _message = string.Empty;
            _shownAtFrame = Time.frameCount;
            Refresh();
        }

        public void Hide()
        {
            if (_dialog != null)
            {
                _dialog.Hide();
            }
            StopPreview();
            ShowModel(null);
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
            _colorsOf = string.Empty;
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

        // 戻る: 色の一覧からはキャラクターの一覧へ、ほかは画面を閉じる。
        private void Back()
        {
            if (_tab == ColorsTab && _colorsOf.Length > 0)
            {
                string from = _colorsOf;
                UiSounds.Find()?.Play(SoundId.UiWhooshBack);
                OpenColors(string.Empty, Mathf.Max(0, CharacterRows().IndexOf(CharacterRow + from)));
                return;
            }
            Cancelled?.Invoke();
        }

        private void OpenColors(string character, int row)
        {
            _colorsOf = character;
            _selected = -1;
            _message = string.Empty;
            Refresh(row);
        }

        // COLORS のタブの、キャラクターの一覧の行。
        private List<string> CharacterRows()
        {
            var rows = new List<string>();
            foreach (CharacterConfigAsset character in _roster != null ? _roster.Characters : Array.Empty<CharacterConfigAsset>())
            {
                if (CharacterPalettes.HasColors(character))
                {
                    rows.Add(CharacterRow + character.name);
                }
            }
            return rows;
        }

        private static bool IsCharacterRow(string key)
        {
            return key != null && key.StartsWith(CharacterRow, StringComparison.Ordinal);
        }

        // キャラクター character の、購入した色の数。
        private int OwnedColors(string character)
        {
            int count = 0;
            for (int palette = CharacterPalettes.FreeCount; palette < CharacterPalettes.Count; palette++)
            {
                count += CharacterPalettes.Owns(_profile, character, palette) ? 1 : 0;
            }
            return count;
        }

        private void Refresh(int row = 0)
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
            RefreshColorLayout();
            RefreshPoints();
            if (count > 0)
            {
                row = Mathf.Min(row, count - 1);
                _rows[row].SelectQuietly();
                Describe(row);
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
                    // キャラクターの一覧か、そのキャラクターの交換する色（0・1 番は初めから使えるので品ではない）。
                    if (_colorsOf.Length == 0)
                    {
                        _items.AddRange(CharacterRows());
                        break;
                    }
                    for (int palette = CharacterPalettes.FreeCount; palette < CharacterPalettes.Count; palette++)
                    {
                        _items.Add(CharacterPalettes.Key(_colorsOf, palette));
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
            row.Cancelled += Back;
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
                row.SetAccent(slot != null && slot.Done ? DoneAccent : TierAccents[index % TierAccents.Length], true);
                row.Refuses = !DailyMissions.CanReroll(_profile, index, Clock());
                return;
            }
            string key = _items[index];
            row.SetLabel(ItemName(key, Loc.Japanese));
            if (IsCharacterRow(key))
            {
                string owned = $"{OwnedColors(key.Substring(CharacterRow.Length))} / {CharacterPalettes.Count - CharacterPalettes.FreeCount}";
                row.SetSub(owned, owned);
                row.SetAccent(ItemAccent(key), true);
                row.Refuses = false;
                return;
            }
            bool sold = ShopCatalog.TryPrice(key, out _, out int price);
            bool bought = Owned(key);
            if (!bought)
            {
                row.SetSub($"{price:N0} P", $"{price:N0} P");
            }
            else if (Equipped(key))
            {
                row.SetSub("EQUIPPED", sold ? "購入済・設定中" : "設定中");
            }
            else
            {
                row.SetSub(sold ? "PURCHASED" : string.Empty, sold ? "購入済" : string.Empty);
            }
            row.SetAccent(bought ? ItemAccent(key) : MenuAccents.Network, true);
            row.Refuses = !bought && _profile.Points < price;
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
            if (IsCharacterRow(key))
            {
                CharacterConfigAsset listed = CharacterAsset(key.Substring(CharacterRow.Length));
                return listed != null ? new Color(listed.ThemeColor.r, listed.ThemeColor.g, listed.ThemeColor.b, 1f) : MenuAccents.Network;
            }
            if (_tab == ColorsTab && CharacterPalettes.TryParseKey(key, out string character, out int palette))
            {
                // 色違いを当てた衣装の、いちばん目立つ色（暗すぎる色は縁が見えないので明るくする）。
                CharacterConfigAsset asset = CharacterAsset(character);
                Color[] swatch = asset != null ? CharacterPalettes.SwatchOf(asset.Costume, palette) : new Color[0];
                if (swatch.Length > 0)
                {
                    Color color = MostVivid(swatch);
                    Color.RGBToHSV(color, out float h, out float sat, out float v);
                    return Color.HSVToRGB(h, sat, Mathf.Max(v, 0.55f));
                }
            }
            return MenuAccents.Network;
        }

        // 決定: MISSIONS は引き直し、ショップは購入（持っていなければ）か装備。引き直しと購入の前には確認を出す。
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
            if (IsCharacterRow(key))
            {
                OpenColors(key.Substring(CharacterRow.Length), 0);
                return;
            }
            if (Owned(key))
            {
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
                _message = Loc.T($"Not enough points ({price - _profile.Points:N0} P more). Complete missions to earn points.",
                    $"ポイントが足りません（あと{price - _profile.Points:N0} P）。");
                Describe(index);
                return;
            }
            string of = _tab == ColorsTab ? CharacterName(_colorsOf) + "  " : string.Empty;
            Ask($"BUY THIS?\n<size=28>{of}{ItemName(key, false)}   {price:N0} P</size>", $"購入しますか？\n<size=28>{of}{ItemName(key, true)}　{price:N0} P</size>",
                index, () => Buy(index, key));
        }

        // 確認を出す。はいなら onYes、どちらでも、終わったら元の行を選び直す。
        private void Ask(string english, string japanese, int index, Action onYes)
        {
            void Reselect()
            {
                if (index < RowCount)
                {
                    _rows[index].SelectQuietly();
                }
            }
            _dialog.Show(english, japanese, () =>
            {
                onYes();
                Reselect();
            }, Reselect);
        }

        private void Buy(int index, string key)
        {
            if (ShopCatalog.TryBuy(_profile, key))
            {
                Equip(key);
                Store.Save(_profile);
                UiSounds.Find()?.Play(SoundId.AchievementUnlock);
                _message = Loc.T("Purchased and equipped.", "購入して設定しました。");
            }
            RefreshRows();
            Describe(index);
        }

        private void ActivateMission(int index)
        {
            DateTime now = Clock();
            if (!DailyMissions.CanReroll(_profile, index, now))
            {
                MissionSlot slot = _profile.Missions[index];
                _message = slot != null && slot.Done
                    ? Loc.T("Completed. A new mission arrives tomorrow.", "達成済みです。次のミッションは明日追加されます。")
                    : Loc.T("Already rerolled today.", "本日の変更は使用済みです。");
                Describe(index);
                return;
            }
            Ask("REROLL THIS MISSION?\n<size=28>Once a day</size>", "別のミッションに変更しますか？\n<size=28>1日1回</size>", index, () => Reroll(index));
        }

        private void Reroll(int index)
        {
            if (DailyMissions.TryReroll(_profile, index, Clock()))
            {
                Store.Save(_profile);
                _message = Loc.T("Rerolled.", "変更しました。");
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
                // 別の行へ動いたら、お知らせを消す。
                if (_selected >= 0)
                {
                    _message = string.Empty;
                }
                _selected = index;
            }
            bool japanese = Loc.Japanese;
            bool cardTab = _tab == PatternsTab || _tab == TitlesTab;
            ShowCardPreview(cardTab && index >= 0 ? _items[index] : null);
            ShowColorPreview(_tab == ColorsTab && index >= 0 ? _items[index] : null);
            ShowModel(_tab == ColorsTab && index >= 0 ? _items[index] : null);
            if (_tab == MusicTab)
            {
                PreviewMusic(index >= 0 ? _items[index] : string.Empty);
            }
            if (index < 0)
            {
                ShowHeading(TabNames[_tab], MenuAccents.Network);
                SetDescription(Loc.T("Nothing here.", "項目がありません。"), MenuAccents.Network);
                return;
            }
            var text = new StringBuilder();
            Color accent;
            if (_tab == MissionsTab)
            {
                MissionSlot slot = _profile.Missions[index];
                MissionDef def = DailyMissions.Find(slot?.Key);
                accent = slot != null && slot.Done ? DoneAccent : TierAccents[index % TierAccents.Length];
                string[] tiers = { "EASY", "MEDIUM", "HARD" };
                string[] tiersJa = { "初級", "中級", "上級" };
                ShowHeading(tiers[index % 3], accent);
                text.Append(DailyMissions.TextOf(def, slot, japanese, CharacterName));
                text.Append('\n').Append(Loc.T("PROGRESS  ", "進行度  ")).Append(slot != null && slot.Done ? Loc.T("DONE", "達成") : DailyMissions.ProgressText(def, slot));
                if (def != null)
                {
                    text.Append('\n').Append(Loc.T($"REWARD  {DailyMissions.PointsOf(def.Tier)} P", $"報酬  {DailyMissions.PointsOf(def.Tier)} P（{tiersJa[index % 3]}）"));
                }
                TimeSpan left = DailyMissions.UntilNextDay(Clock());
                text.Append('\n').Append(Loc.T($"NEW MISSIONS IN {(int)left.TotalHours}:{left.Minutes:00}", $"次のミッションまで {(int)left.TotalHours}:{left.Minutes:00}"));
                text.Append('\n').Append(DailyMissions.CanReroll(_profile, index, Clock())
                    ? Loc.T("Reroll: available (once a day)", "変更: 可能（1日1回）")
                    : Loc.T("Reroll: used today", "変更: 使用済み"));
            }
            else
            {
                string key = _items[index];
                bool listed = IsCharacterRow(key);
                accent = listed || Owned(key) ? ItemAccent(key) : MenuAccents.Network;
                ShowHeading(ItemName(key, false), accent);
                text.Append(ItemDescription(key, japanese));
                if (listed)
                {
                    int owned = OwnedColors(key.Substring(CharacterRow.Length));
                    int all = CharacterPalettes.Count - CharacterPalettes.FreeCount;
                    text.Append('\n').Append(Loc.T($"PURCHASED  {owned} / {all}", $"購入済  {owned} / {all}"));
                }
                else if (Equipped(key))
                {
                    text.Append('\n').Append(Loc.T("EQUIPPED", "設定中"));
                }
                else if (Owned(key))
                {
                    text.Append('\n').Append(ShopCatalog.TryPrice(key, out _, out int _) ? Loc.T("PURCHASED", "購入済") : Loc.T("OWNED", "所持"));
                }
                else
                {
                    ShopCatalog.TryPrice(key, out _, out int price);
                    text.Append('\n').Append(Loc.T($"PRICE  {price:N0} P   (you have {_profile.Points:N0} P)", $"価格  {price:N0} P（所持 {_profile.Points:N0} P）"));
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
                    return Loc.T("Background for your player card.",
                        "プレイヤーカードの背景");
                case TitlesTab:
                    return Loc.T("Title for your player card.", "プレイヤーカードの称号");
                case MusicTab:
                    return string.IsNullOrEmpty(key)
                        ? Loc.T("The default menu music.", "初期設定のメニュー曲")
                        : Loc.T("Plays on the title screen and in menus. Previewing now.",
                            "タイトルとメニューで流れる曲。試聴中");
                case ColorsTab when IsCharacterRow(key):
                    return Loc.T("Choose a character to see the colors.", "決定するとカラーの一覧を表示");
                case ColorsTab:
                    string keys = InputPrompts.Pick("Z / X", "LT / RT");
                    return Loc.T($"Switch colors with {keys} in character select.", $"キャラクター選択の {keys} で切り替える。");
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
            (_tab == ColorsTab && _colorDescription != null ? _colorDescription : _description)?.Show(text, accent);
        }

        // COLORS のタブは、右に 3D モデルを立たせるので、説明の札を左下の細い札に替え、操作の説明に回し方を足す。
        private void RefreshColorLayout()
        {
            bool colors = _tab == ColorsTab;
            if (_colorDescription == null || _colorDescription.gameObject.activeSelf == colors)
            {
                return;
            }
            _colorDescription.gameObject.SetActive(colors);
            _description.gameObject.SetActive(!colors);
            _hint?.Set(colors ? TurnHintEnglish + HintEnglish : HintEnglish, colors ? TurnHintJapanese + HintJapanese : HintJapanese);
        }

        // 選んでいる行の色（キャラクターの一覧の行では、今設定している色）を着たキャラクターを立たせる。
        private void ShowModel(string key)
        {
            if (_model == null)
            {
                return;
            }
            string name = string.Empty;
            int palette = 0;
            if (IsCharacterRow(key))
            {
                name = key.Substring(CharacterRow.Length);
                palette = _profile.ColorOf(name);
            }
            else if (key != null)
            {
                CharacterPalettes.TryParseKey(key, out name, out palette);
            }
            CharacterConfigAsset character = CharacterAsset(name);
            if (character == null)
            {
                _model.Hide();
                _modelOf = null;
                return;
            }
            if (character != _modelOf)
            {
                // 別のキャラクターは、正面から見せ直す。
                _modelOf = character;
                _model.Spin = 0f;
            }
            _model.MachineZoom = MachineZoom;
            _model.Show(character, palette, false);
        }

        // 戦車は横に長いので、左の説明の札と画面の右端に掛からない大きさまで引く。
        private const float MachineZoom = 0.74f;

        private CharacterConfigAsset _modelOf;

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

        // 色の名前（キャラクターの一覧の行はキャラクターの名前）。
        private string ColorName(string key, bool japanese)
        {
            if (IsCharacterRow(key))
            {
                return CharacterName(key.Substring(CharacterRow.Length));
            }
            if (!CharacterPalettes.TryParseKey(key, out _, out int palette))
            {
                return key;
            }
            return CharacterPalettes.All[palette].NameIn(japanese);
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
            if (Time.frameCount == _shownAtFrame || _dialog.IsShowing)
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
                Back();
            }
        }
    }
}
