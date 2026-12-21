using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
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
    /// ネットワークのランキング（docs/23_quality_up_plan.md 6.25。NETWORK の下の RANKING）。
    /// - TIME ATTACK（M-4）: 左にステージの一覧と自己ベスト、右に選んだステージの表（クリアの時間の短い順）。
    /// - RANKED（O-3）: 左にシーズンの表と段位の一覧、その下に自分の段位の札。右にレートの表か、段位の一覧。
    /// - 表は上位 10 人と、載っていれば自分の行（11 行目に離して出す）。決定で「上位」と「自分の周り」を切り替える。すぐ上の人までの差を下に出す
    ///   （遠い 1 位だけでなく、次に抜ける相手を見せる。手本: トラックマニア・Polytrack・Neon White の近い順位の表示）。
    /// - 前に読んだ表はすぐに出し、新しい物が届いたら入れ替える。カーソルを速く動かしている間は問い合わせない。
    /// 読み書きは OnlineRanking（App のシーンの RankingService）に任せる。つながらなくても画面は使える（自己ベストと理由の文）。
    /// </summary>
    public sealed class RankingScreen : MonoBehaviour
    {
        /// <summary>左の札の左の端と間隔（PROFILE と同じ）。</summary>
        public const float RowLeft = 66f;
        public const float RowStep = 78f;

        /// <summary>右の表の行の数（上位 10 人と自分）と、間隔・離す幅。</summary>
        public const int BoardRows = 11;
        public const float BoardRowStep = 56f;
        public const float OwnGap = 12f;

        /// <summary>カーソルが止まってから問い合わせるまで（秒）。</summary>
        public const float SettleSeconds = 0.25f;

        public static readonly string[] TabNames = { "TIME ATTACK", "RANKED" };
        public const int TimeTab = 0;
        public const int RankedTab = 1;

        public const string HintEnglish = "↑↓: select     Enter / A: top / around you     R / Y: reload     ← → / LB RB: tab     Esc / B: back";
        public const string HintJapanese = "↑↓:選択　　Enter ／ A: 上位・自分の周り　　R ／ Y: 読み直し　　← → ／ LB RB: タブ　　Esc ／ B: 戻る";

        [Tooltip("左の札の元（隠しておき、実行中に行の数だけ複製する）")]
        [SerializeField] private MenuOption _template;
        [Tooltip("左の札を並べるスクロールの中身")]
        [SerializeField] private RectTransform _content;
        [Tooltip("タブの名前（TIME ATTACK・RANKED。押すと切り替える）")]
        [SerializeField] private Text[] _tabs = new Text[0];
        [SerializeField] private RectTransform _tabLine;
        [Tooltip("左の白い背景（帯を行の色に）")]
        [SerializeField] private MainMenuPanel _panel;
        [Tooltip("右の見出しの札（ステージの名前・SEASON）")]
        [SerializeField] private HeadingPlate _heading;
        [Tooltip("右の表の台")]
        [SerializeField] private SlantedPlate _boardPlate;
        [Tooltip("表の上の左（TOP 10 ／ AROUND YOU）と右（人数）の文字")]
        [SerializeField] private Text _boardMode;
        [SerializeField] private Text _boardTotal;
        [Tooltip("表の行（BoardRows 個）")]
        [SerializeField] private RankingRowView[] _boardRows = new RankingRowView[0];
        [Tooltip("表の真ん中の文字（読み込み中・まだ記録がない・つながらない）")]
        [SerializeField] private Text _message;
        [Tooltip("表の下の札と文字（自分の記録と、すぐ上の人までの差）")]
        [SerializeField] private GameObject _footerRoot;
        [SerializeField] private Text _footer;
        [Tooltip("自分の段位の札（RANKED のタブだけ）")]
        [SerializeField] private GameObject _ownCard;
        [SerializeField] private RawImage _ownEmblem;
        [SerializeField] private Text _ownStep;
        [SerializeField] private Text _ownRating;
        [SerializeField] private Image _ownGauge;
        [SerializeField] private Text _ownNext;
        [SerializeField] private Text _ownStats;
        [SerializeField] private CharacterRoster _roster;
        [SerializeField] private StageCatalog _stages;

        private readonly List<MenuOption> _rows = new List<MenuOption>();
        private readonly List<StageDefinition> _listed = new List<StageDefinition>();
        private ProfileStore _store;
        private PlayerProfile _profile = new PlayerProfile();
        private RankedRecord _ranked = new RankedRecord();
        private OnlineRanking _ranking;
        private GameFlow _flow;
        private int _tab;
        private int _selected = -1;
        private int _shownAtFrame = -1;
        private bool _around;
        private string _board = string.Empty;
        private float _loadAt = -1f;
        private bool _forceLoad;
        private Task<RankingView> _task;
        private string _taskBoard = string.Empty;
        private Color _tabColor = Color.black;
        private float _gaugeWidth = -1f;

        /// <summary>戻る操作をした。</summary>
        public event Action Cancelled;

        public bool IsShowing => gameObject.activeSelf;

        /// <summary>プロフィールの置き場所（初めは ProfileStore.Default。テストで一時的なフォルダにする）。</summary>
        public ProfileStore Store
        {
            get => _store ?? (_store = ProfileStore.Default);
            set => _store = value;
        }

        /// <summary>ランキングの窓口（なければ App のシーンから探す。テストで入れ替える）。</summary>
        public OnlineRanking Ranking
        {
            get => _ranking != null ? _ranking : _ranking = OnlineRanking.Find();
            set => _ranking = value;
        }

        public int Tab => _tab;
        public int RowCount { get; private set; }
        public int SelectedIndex => _selected;
        public IReadOnlyList<MenuOption> Rows => _rows;

        /// <summary>右の表の番号（段位の一覧なら空）。</summary>
        public string Board => _board;

        /// <summary>自分の周りを出しているか。</summary>
        public bool ShowingAround => _around;

        public string MessageText => _message != null && _message.gameObject.activeSelf ? _message.text : string.Empty;
        public string FooterText => _footerRoot != null && _footerRoot.activeSelf ? _footer.text : string.Empty;
        public string HeadingText { get; private set; } = string.Empty;
        public string OwnCardText => _ownCard != null && _ownCard.activeSelf ? $"{_ownStep.text} {_ownRating.text}" : string.Empty;

        /// <summary>右の表の、出している行の数（テスト用）。</summary>
        public int BoardRowCount { get; private set; }

        /// <summary>右の表の行（テスト用）。</summary>
        public RankingRowView BoardRow(int index) => _boardRows[index];

        private void Awake()
        {
            if (_template == null || _content == null || _boardRows.Length != BoardRows)
            {
                Debug.LogError($"{name}: 札の元・スクロールの中身・表の行（{BoardRows} 個）が設定されていません", this);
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

        /// <summary>出す（いつも TIME ATTACK の最初のステージから）。まだ送っていない記録があれば送る。</summary>
        public void Show()
        {
            gameObject.SetActive(true);
            _flow = _flow != null ? _flow : FindFirstObjectByType<GameFlow>();
            _ranked = RankedStore.Current(Store, DateTime.UtcNow);
            _profile = Store.Load();
            _tab = TimeTab;
            _around = false;
            _task = null;
            _shownAtFrame = Time.frameCount;
            Refresh();
            // つながらなかった間の自己ベストを送る（待たない。できなければ、その表を開いたときにまた送る）。
            Ranking?.SyncTimes(Store);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>タブ tab（0 TIME ATTACK・1 RANKED）に切り替える。</summary>
        public void SwitchTab(int tab)
        {
            tab = Mathf.Clamp(tab, 0, TabNames.Length - 1);
            if (tab == _tab)
            {
                return;
            }
            _tab = tab;
            _around = false;
            UiSounds.Find()?.Play(SoundId.UiMove);
            Refresh();
        }

        /// <summary>今の表を読み直す。</summary>
        public void Reload()
        {
            if (_board.Length == 0)
            {
                return;
            }
            UiSounds.Find()?.Play(SoundId.UiConfirm);
            _forceLoad = true;
            _loadAt = Time.unscaledTime;
            ShowBoard(Ranking != null ? Ranking.Cached(_board) : null, false);
        }

        // 今のタブの左の札を作り直して、最初の札を選ぶ。
        private void Refresh()
        {
            _template.gameObject.SetActive(false);
            _selected = -1;
            _listed.Clear();
            if (_tab == TimeTab && _stages != null)
            {
                foreach (StageDefinition stage in _stages.Stages)
                {
                    if (stage != null)
                    {
                        _listed.Add(stage);
                    }
                }
            }
            int count = _tab == TimeTab ? _listed.Count : 2;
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
            RefreshOwnCard();
            if (count > 0)
            {
                _rows[0].SelectQuietly();
                Describe(0);
            }
            else if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private MenuOption CreateRow(int index)
        {
            MenuOption row = Instantiate(_template, _content);
            row.name = $"Row{index + 1}";
            row.gameObject.SetActive(true);
            row.Selected += () => Describe(index);
            row.Cancelled += () => Cancelled?.Invoke();
            row.Clicked.AddListener(() => ToggleAround(index));
            return row;
        }

        private void FillRow(MenuOption row, int index)
        {
            if (_tab == TimeTab)
            {
                StageDefinition stage = _listed[index];
                TimeAttackRecord best = _profile.BestTimeOfStage(stage.SceneName);
                string time = best != null ? TimeAttackRecord.Format(best.Ticks) : string.Empty;
                row.SetLabel(stage.DisplayName);
                row.SetSub(time.Length > 0 ? time : "NO TIME", time.Length > 0 ? time : "記録なし");
                row.SetAccent(Opaque(stage.Color), true);
                return;
            }
            if (index == 0)
            {
                row.SetLabel($"SEASON {Season}");
                row.SetSub("STANDINGS", "順位表");
                row.SetAccent(MenuAccents.Network, true);
                return;
            }
            row.SetLabel("RANK TIERS");
            row.SetSub("BRONZE - MASTER", "段位の一覧");
            row.SetAccent(RankEmblems.ColorOf(StepNow.Tier), true);
        }

        private int Season => Math.Max(RatingRules.SeasonOf(DateTime.UtcNow), _ranked.Season);

        private RankStep StepNow => RatingRules.StepOf(_ranked.Rating);

        // 上下は端でつながる。左右はタブの切り替えに使うので、札の移動には使わない。
        private void LinkRows(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _rows[i].Button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = _rows[(i + count - 1) % count].Button,
                    selectOnDown = _rows[(i + 1) % count].Button,
                };
            }
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i] == null)
                {
                    continue;
                }
                bool current = i == _tab;
                Color color = _tabColor;
                color.a = current ? 1f : 0.35f;
                _tabs[i].color = color;
                if (current && _tabLine != null)
                {
                    RectTransform rect = _tabs[i].rectTransform;
                    _tabLine.anchoredPosition = new Vector2(rect.anchoredPosition.x, _tabLine.anchoredPosition.y);
                    _tabLine.sizeDelta = new Vector2(rect.sizeDelta.x, _tabLine.sizeDelta.y);
                }
            }
        }

        // カーソルの札 index の中身を右に出す。
        private void Describe(int index)
        {
            if (index < 0 || index >= RowCount || index == _selected)
            {
                return;
            }
            _selected = index;
            _around = false;
            Color accent;
            if (_tab == TimeTab)
            {
                StageDefinition stage = _listed[index];
                accent = Opaque(stage.Color);
                _board = RankingBoards.TimeBoard(stage.SceneName);
                HeadingText = stage.DisplayName;
                _flow?.PreviewStage(stage);
            }
            else if (index == 0)
            {
                accent = MenuAccents.Network;
                _board = RankingBoards.Ranked;
                HeadingText = $"SEASON {Season}";
            }
            else
            {
                accent = RankEmblems.ColorOf(StepNow.Tier);
                _board = string.Empty;
                HeadingText = "RANK TIERS";
            }
            _heading.Show(HeadingText, accent);
            _boardPlate.BorderColor = accent;
            _panel?.SetAccent(accent);
            _forceLoad = false;
            if (_board.Length == 0)
            {
                _loadAt = -1f;
                ShowTiers();
                return;
            }
            // 前に読んだ物があればすぐに出し、カーソルが止まったら読む。
            _loadAt = Time.unscaledTime + SettleSeconds;
            ShowBoard(Ranking != null ? Ranking.Cached(_board) : null, true);
        }

        // 札を決定した: 上位と、自分の周りを切り替える（自分が載っていなければ、その理由の音だけ）。
        private void ToggleAround(int index)
        {
            Describe(index);
            RankingView view = Ranking != null && _board.Length > 0 ? Ranking.Cached(_board) : null;
            if (view == null || !view.Succeeded || view.Own == null)
            {
                return;
            }
            _around = !_around;
            ShowBoard(view, true);
        }

        // 表 view を右に出す（null は読み込み中）。
        private void ShowBoard(RankingView view, bool animate)
        {
            Color accent = AccentNow;
            int shown = 0;
            string message = string.Empty;
            if (Ranking == null)
            {
                message = Loc.T("The ranking is not available here", "ここではランキングを使えません");
            }
            else if (view == null)
            {
                message = Loc.T("LOADING...", "読み込み中……");
            }
            else if (!view.Succeeded)
            {
                message = view.ProblemText;
            }
            else if (view.Top.Count == 0)
            {
                message = _board == RankingBoards.Ranked
                    ? Loc.T("NO RANKED PLAYERS YET THIS SEASON", "このシーズンはまだだれも載っていません")
                    : Loc.T("NO TIMES YET. BE THE FIRST!", "まだ記録がありません。最初の 1 人になろう！");
            }
            else
            {
                IReadOnlyList<RankingRow> rows = _around && view.Around.Count > 0 ? view.Around : view.Top;
                bool ownInRows = false;
                int limit = _around ? BoardRows : BoardRows - 1;
                RankingRow first = view.Top[0];
                for (int i = 0; i < rows.Count && shown < limit; i++)
                {
                    ownInRows |= rows[i].IsMe;
                    _boardRows[shown].Place(-shown * BoardRowStep);
                    ShowRow(_boardRows[shown], rows[i], first, accent, shown, animate);
                    shown++;
                }
                if (!_around && !ownInRows && view.Own != null)
                {
                    // 自分は上位の外: いちばん下に少し離して出す。
                    _boardRows[shown].Place(-shown * BoardRowStep - OwnGap);
                    ShowRow(_boardRows[shown], view.Own, first, accent, shown, animate);
                    shown++;
                }
            }
            for (int i = shown; i < _boardRows.Length; i++)
            {
                _boardRows[i].Hide();
            }
            BoardRowCount = shown;
            _message.gameObject.SetActive(message.Length > 0);
            _message.text = message;
            bool loaded = view != null && view.Succeeded;
            _boardMode.text = _around ? Loc.T("AROUND YOU", "自分の周り") : Loc.T("TOP 10", "上位 10 人");
            _boardTotal.text = loaded && view.Total > 0 ? Loc.T($"{view.Total} PLAYERS", $"{view.Total} 人") : string.Empty;
            _boardMode.color = Color.Lerp(accent, Color.white, 0.5f);
            ShowFooter(loaded ? view : null);
        }

        private void ShowRow(RankingRowView row, RankingRow entry, RankingRow first, Color accent, int order, bool animate)
        {
            Color rankColor = entry.Rank <= 3 ? TimeAttackHud.RankColor(entry.Rank) : new Color(0.62f, 0.68f, 0.78f);
            CharacterConfigAsset character = FindCharacter(entry.Character);
            string rank = entry.Rank.ToString(CultureInfo.InvariantCulture);
            string title = entry.Name;
            if (_board == RankingBoards.Ranked)
            {
                string card = entry.Card.Title != 0 ? CardCatalog.TitleText(entry.Card.TitleDef, Loc.Japanese) : string.Empty;
                string detail = card.Length > 0 ? card : character != null ? character.DisplayName : string.Empty;
                row.Show(rank, rankColor, RankEmblems.Texture(RatingRules.StepOf(entry.Score)), Color.white, title, detail, $"{entry.Score} RP",
                    entry.Matches > 0 ? Loc.T($"{entry.Wins}W / {entry.Matches}", $"{entry.Matches}戦{entry.Wins}勝") : string.Empty, entry.IsMe, accent, order,
                    animate);
                return;
            }
            row.Show(rank, rankColor, character != null ? character.Logo : null, Color.white, title, character != null ? character.DisplayName : string.Empty,
                TimeAttackRecord.Format(entry.Score), entry.Rank == 1 ? string.Empty : TimeAttackRecord.FormatDelta(entry.Score - first.Score), entry.IsMe,
                accent, order, animate);
        }

        // 段位の一覧（MASTER から）。自分の段位を強調する。
        private void ShowTiers()
        {
            RankStep mine = StepNow;
            int shown = 0;
            for (int t = (int)RankTier.Master; t >= 0; t--)
            {
                var tier = (RankTier)t;
                int floor = tier == RankTier.Bronze ? RatingRules.Min : RatingRules.SilverFloor + (t - 1) * RatingRules.TierWidth;
                string range = tier == RankTier.Master ? $"{floor}+" : $"{floor} - {RatingRules.SilverFloor + t * RatingRules.TierWidth - 1}";
                bool here = mine.Tier == tier;
                _boardRows[shown].Place(-shown * BoardRowStep);
                _boardRows[shown].Show(string.Empty, Color.white, RankEmblems.Texture(new RankStep(tier, 0)), Color.white,
                    RankEmblems.NameOf(tier, Loc.Japanese), tier == RankTier.Master ? string.Empty : "III → II → I", range,
                    here ? Loc.T("YOU", "あなた") : string.Empty, here, RankEmblems.ColorOf(tier), shown, true);
                shown++;
            }
            for (int i = shown; i < _boardRows.Length; i++)
            {
                _boardRows[i].Hide();
            }
            BoardRowCount = shown;
            _message.gameObject.SetActive(false);
            _boardMode.text = Loc.T("RATING (RP)", "レート（RP）");
            _boardMode.color = Color.white;
            _boardTotal.text = string.Empty;
            _footerRoot.SetActive(true);
            _footer.text = Loc.T(
                "Beat stronger players to gain more. A new season starts every 3 months.",
                "強い相手に勝つほど多く上がります。シーズンは 3 か月ごとです。");
        }

        // 表の下: 自分の記録と、すぐ上の人までの差。
        private void ShowFooter(RankingView view)
        {
            string text = string.Empty;
            if (view != null && view.Own != null)
            {
                string gap = view.GapText();
                string place = Loc.T($"YOU: #{view.Own.Rank}", $"あなたは {view.Own.Rank} 位");
                text = view.Own.Rank == 1 ? Loc.T("YOU ARE #1!", "あなたが 1 位！") : gap.Length > 0 ? $"{place}　　{gap}" : place;
            }
            else if (_tab == TimeTab && _selected >= 0 && _selected < _listed.Count)
            {
                TimeAttackRecord best = _profile.BestTimeOfStage(_listed[_selected].SceneName);
                text = best != null
                    ? Loc.T($"YOUR BEST: {TimeAttackRecord.Format(best.Ticks)}", $"自己ベスト: {TimeAttackRecord.Format(best.Ticks)}")
                    : Loc.T("CLEAR THIS STAGE IN SINGLE > TIME ATTACK TO ENTER", "SINGLE の TIME ATTACK でこのステージをクリアすると載ります");
            }
            else if (_tab == RankedTab && _ranked.Matches == 0)
            {
                text = Loc.T("PLAY A RANKED MATCH TO ENTER (WAITING ROOM > MODE: RANKED)", "待機所の MODE を RANKED にして 1 試合すると載ります");
            }
            _footerRoot.SetActive(text.Length > 0);
            _footer.text = text;
        }

        private void RefreshOwnCard()
        {
            _ownCard.SetActive(_tab == RankedTab);
            if (_tab != RankedTab)
            {
                return;
            }
            RankStep step = StepNow;
            Color color = RankEmblems.ColorOf(step.Tier);
            _ownEmblem.texture = RankEmblems.Texture(step);
            _ownStep.text = RankEmblems.NameOf(step, Loc.Japanese);
            _ownStep.color = Color.Lerp(color, Color.white, 0.4f);
            _ownRating.text = $"{_ranked.Rating} RP";
            if (_gaugeWidth < 0f)
            {
                _gaugeWidth = _ownGauge.rectTransform.sizeDelta.x;
            }
            _ownGauge.color = color;
            _ownGauge.rectTransform.sizeDelta = new Vector2(_gaugeWidth * RatingRules.StepProgress(_ranked.Rating), _ownGauge.rectTransform.sizeDelta.y);
            int next = RatingRules.NextStepAt(_ranked.Rating);
            _ownNext.text = next < 0
                ? Loc.T("TOP TIER", "いちばん上の段位")
                : Loc.T($"{next - _ranked.Rating} RP TO {RankEmblems.NameOf(RatingRules.StepOf(next))}",
                    $"{RankEmblems.NameOf(RatingRules.StepOf(next), true)} まであと {next - _ranked.Rating} RP");
            int days = Math.Max(0, (int)Math.Ceiling((RatingRules.SeasonEnd(Season) - DateTime.UtcNow).TotalDays));
            string record = _ranked.Matches > 0
                ? Loc.T($"{_ranked.Wins} WINS / {_ranked.Matches} MATCHES   BEST {_ranked.Best}", $"{_ranked.Matches} 戦 {_ranked.Wins} 勝　最高 {_ranked.Best} RP")
                : Loc.T("NO RANKED MATCHES YET", "ランク戦はまだです");
            string season = Loc.T($"SEASON {Season} ENDS IN {days} DAYS", $"シーズン {Season} はあと {days} 日");
            string last = _ranked.LastSeason > 0
                ? "\n" + Loc.T($"SEASON {_ranked.LastSeason}: {RankEmblems.NameOf(RatingRules.StepOf(_ranked.LastRating))} ({_ranked.LastRating} RP)",
                    $"シーズン {_ranked.LastSeason}: {RankEmblems.NameOf(RatingRules.StepOf(_ranked.LastRating), true)}（{_ranked.LastRating} RP）")
                : string.Empty;
            _ownStats.text = $"{record}\n{season}{last}";
        }

        private Color AccentNow => _tab == TimeTab && _selected >= 0 && _selected < _listed.Count ? Opaque(_listed[_selected].Color) : MenuAccents.Network;

        private CharacterConfigAsset FindCharacter(string key)
        {
            if (_roster == null || string.IsNullOrEmpty(key))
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

        private static Color Opaque(Color color)
        {
            color.a = 1f;
            return color;
        }

        private void Update()
        {
            UpdateLoading();
            if (Time.frameCount == _shownAtFrame)
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool Pressed(Key key) => keyboard != null && keyboard[key].wasPressedThisFrame;
            if (Pressed(Key.LeftArrow) || Pressed(Key.Q) || (pad != null && (pad.leftShoulder.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame)))
            {
                SwitchTab(_tab - 1);
            }
            if (Pressed(Key.RightArrow) || Pressed(Key.E) || (pad != null && (pad.rightShoulder.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame)))
            {
                SwitchTab(_tab + 1);
            }
            if (Pressed(Key.R) || (pad != null && pad.buttonNorth.wasPressedThisFrame))
            {
                Reload();
            }
            if (RowCount == 0 && (Pressed(Key.Escape) || (pad != null && pad.buttonEast.wasPressedThisFrame)))
            {
                Cancelled?.Invoke();
            }
        }

        // カーソルが止まったら問い合わせ、届いたら（まだその表を見ていれば）入れ替える。
        private void UpdateLoading()
        {
            if (_loadAt >= 0f && Time.unscaledTime >= _loadAt && _board.Length > 0)
            {
                _loadAt = -1f;
                if (Ranking != null)
                {
                    _taskBoard = _board;
                    _task = Ranking.Load(_board, Store, _forceLoad);
                    _forceLoad = false;
                }
            }
            if (_task == null || !_task.IsCompleted)
            {
                return;
            }
            Task<RankingView> done = _task;
            _task = null;
            if (done.Status != TaskStatus.RanToCompletion)
            {
                // Load は例外を投げない約束なので、ここに来るのは不具合。
                Debug.LogError($"{name}: ランキングを読むときに例外が出ました: {done.Exception}", this);
                return;
            }
            if (_taskBoard == _board && done.Result != null)
            {
                bool fresh = BoardRowCount == 0;
                _around &= done.Result.Own != null;
                ShowBoard(done.Result, fresh);
            }
        }
    }
}
