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
    /// 自分の戦績（U-4。docs/23_quality_up_plan.md T10-15。NETWORK の下の PROFILE）。
    /// - 上のタブ: OVERVIEW（全体と試合の種類ごと）・CHARACTERS（キャラクターごと。試合の多い順）・HISTORY（最近の 20 試合）。
    ///   ← → ／ LB RB とクリックで切り替える。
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
        public static readonly string[] TabNames = { "OVERVIEW", "CHARACTERS", "HISTORY" };

        public const string HintEnglish = "↑↓: select     ← → / LB RB: tab     Esc / B: back";
        public const string HintJapanese = "↑↓:選択　　← → ／ LB RB: タブ　　Esc ／ B: 戻る";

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

        private readonly List<MenuOption> _rows = new List<MenuOption>();
        // CHARACTERS のタブの行のキャラクター（ロスターの順を試合の多い順に並べ替えた物）。
        private readonly List<CharacterConfigAsset> _characters = new List<CharacterConfigAsset>();
        private ProfileStore _store;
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
            _career = Store.Load().Career ?? new CareerRecord();
            _tab = 0;
            _selected = -1;
            _shownAtFrame = Time.frameCount;
            Refresh();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>タブ tab（0〜2）に切り替える。</summary>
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
            int count;
            switch (_tab)
            {
                case 1:
                    SortCharacters();
                    count = _characters.Count;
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
            return row;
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
                    string sub = career != null && career.Totals.Matches > 0
                        ? $"{career.Totals.Matches} / {Percent(career.Totals.WinRate)}"
                        : "-";
                    row.SetSub(sub, career != null && career.Totals.Matches > 0 ? $"{career.Totals.Matches}戦 {Percent(career.Totals.WinRate)}" : "未使用");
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
                    _description?.Show(CharacterText(career), accent);
                    ShowMoveBars(character, career, accent);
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

        private string CharacterText(CharacterCareer career)
        {
            if (career == null || career.Totals.Matches == 0)
            {
                return Loc.T("Not played yet.", "まだ使っていません。");
            }
            var text = new StringBuilder();
            AppendTotals(text, career.Totals);
            return text.ToString();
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
