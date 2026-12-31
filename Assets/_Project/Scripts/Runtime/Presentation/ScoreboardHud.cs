using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 右上の全員の情報（ユーザーの要望、2026-10-14）。1 人 1 枚の札（PlayerStatusPlate）で、縁はプレイヤーの色。2026-11-06 から 2 段の
    /// 札（上の段に順位の四角・ロゴ・名前・アイテムバッグ、下の段に印つきの BANK（確定コイン）/ COIN（所持コイン）/ K（撃破した数）/
    /// F（撃破された数）。案 A + C + F + B）。順位の四角は 1 位 金・2 位 銀・3 位 銅・4 位以下 鉄（チーム対戦はチームの順位）。
    /// BANK が増えたら数を数え上げ、「+増えた数」を浮かべる。
    /// いつも今の順位（MatchResults.Rank。確定コインの順）に並べ、順位が変わると札が滑って入れ替わる。確定コインが最も多い人
    /// （1 枚以上）には、札の左に王冠をつける（同じ数なら全員）。
    /// 撃破されたら（復帰を待っている間）: 札がひび割れて揺れ、灰色に暗くなり、「RESPAWN n」（復帰までの秒）を出す。復帰したら、
    /// 白く光ってからふつうの見た目に戻る。
    /// 100 枚のコインを取った人の札は、派手な音とともに虹色に光り「JACKPOT!」を出し、少しの後にふつうの見た目に戻る（ユーザーの要望、
    /// 2026-10-15）。取った人は、100 枚のコインが前のフレームにあった（または、この間に出た）のに今はなく、確定＋所持が 100 枚以上
    /// 増えた人（出たティックにその場にいれば、出たのと同じティックに拾うので、出ている間を見られないことがある）。
    /// WANTED（所持コインが MatchRules.WantedHeldCoins 以上。CatchUpRules。ユーザーの要望、2026-11-02）の人は、札のロゴの所に手配書の印を押す
    /// （印鑑を押すように落ちてきて、朱色の輪が広がり、札が揺れる）、札を赤く強調して斜めに大きな「WANTED!」のスタンプを押し、低めの
    /// サイレンを鳴らす。赤い強調とスタンプは 1 秒たつと薄くなって消え、手配書の印だけが残る（下の数を隠さないように。ユーザーの指摘、
    /// 2026-11-02）。所持コインが減って外れたら、印が光の粒になって消える（赤い強調がまだ残っていれば、それも一緒に薄くなる）。
    /// チーム対戦（docs/19 T9-6）: 札の色はチームの色（ISimulationFeed.ColorOf）。チームごとにまとまって並び（順位はチームの確定の合計）、
    /// 各チームの先頭に、チームの色の細い見出し（チームの名前と、チームの BANK の合計）を出す。
    /// 大逆転の演出（V-7。docs/23 T10-16）: 確定コイン（チーム対戦はチームの合計、ミッションサバイバルはポイント）で前にいた人を抜いたら、
    /// 抜いた札は弧を描いて外側を回りながら上へ滑り（抜かれた札の上に重ねて描く）、白く光って緑の枠が広がり、札の左に抜いた数だけ
    /// 上向きの山形が浮かぶ（F1 の中継の順位の上下の印と、レースゲームの順位表の入れ替わりの動き）。抜かれた札は一瞬だけ薄く赤くなる。
    /// 同点に並んだだけでは抜いたことにしない。首位が替わったときの告知は NoticeHud。
    /// 状態を読むだけで、書き換えない。
    /// </summary>
    public sealed class ScoreboardHud : MonoBehaviour
    {
        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [SerializeField] private float _rowGap = 6f;
        [Tooltip("チーム対戦のチームの見出しの高さ（画面の点）")]
        [SerializeField] private float _teamHeaderHeight = 24f;

        // キャラクターと重なった札を透かす（HudOcclusion）。
        private readonly HudOcclusion.Link _occlusion = new HudOcclusion.Link();
        [Tooltip("画面の右上からの余白（ピクセル）")]
        [SerializeField] private Vector2 _margin = new Vector2(12f, 10f);
        [Tooltip("順位が変わったときに、札が新しい位置へ滑る速さ（1 秒あたりの割合）")]
        [SerializeField] private float _slideSpeed = 10f;
        [SerializeField] private Color _bankColor = new Color(1f, 0.85f, 0.2f);
        [Tooltip("撃破されたときに、ひび割れてから灰色になるまでの秒数")]
        [SerializeField] private float _crackSeconds = 0.35f;
        [Tooltip("灰色になりきるまでの秒数")]
        [SerializeField] private float _graySeconds = 0.3f;
        [Tooltip("復帰したときに白く光る秒数")]
        [SerializeField] private float _flashSeconds = 0.45f;
        [Tooltip("100 枚のコインを取ったときに虹色に光る秒数（最後の 0.5 秒で消える）")]
        [SerializeField] private float _jackpotSeconds = 3f;
        [Tooltip("100 枚のコインを取ったときの音（なくてもよい）")]
        [SerializeField] private GameAudio _audio;
        [Tooltip("WANTED の印を押す動きの秒数")]
        [SerializeField] private float _stampSeconds = 0.6f;
        [Tooltip("WANTED の印が光の粒になって消える秒数")]
        [SerializeField] private float _dissolveSeconds = 0.9f;
        [Tooltip("WANTED になってから、赤い強調と「WANTED!」のスタンプを出し続ける秒数（その後は薄くなって消え、手配書の印だけが残る）")]
        [SerializeField] private float _emphasisSeconds = 1f;
        [Tooltip("赤い強調と「WANTED!」のスタンプが薄くなって消える秒数")]
        [SerializeField] private float _emphasisFadeSeconds = 0.5f;
        [Tooltip("WANTED になった瞬間の手配書（WantedAct）と、右上の札の間の空き（ピクセル）")]
        [SerializeField] private float _wantedGap = 40f;
        [Tooltip("手配書の上の端の、いちばん高い所（ピクセル。タイマーの右の告知の札より下）")]
        [SerializeField] private float _wantedTop = 138f;
        [Tooltip("BANK が増えたときに数え上げる秒数")]
        [SerializeField] private float _countSeconds = 0.6f;
        [Tooltip("BANK が増えたときの「+増えた数」が浮かんで消える秒数")]
        [SerializeField] private float _gainSeconds = 1.6f;
        [Tooltip("確定コインの順位で人を抜いたときの強調の秒数（V-7）")]
        [SerializeField] private float _overtakeSeconds = 1.6f;
        [Tooltip("人を抜いた札が外側を回る弧の深さ（ピクセル。V-7）")]
        [SerializeField] private float _overtakeArc = 30f;
        [Tooltip("抜かれた札が薄く赤くなる秒数（V-7）")]
        [SerializeField] private float _overtakenSeconds = 0.6f;

        private readonly List<float> _rowY = new List<float>();
        // チームの見出し（チームの番号 1〜4 ごと）の今の位置（-1 なら出していない）と、出す見出し（上から、チームの番号）。
        private readonly float[] _headerY = { -1f, -1f, -1f, -1f, -1f };
        private readonly List<int> _headers = new List<int>();
        private readonly HudSheet[] _headerSheets = { new HudSheet(), new HudSheet(), new HudSheet(), new HudSheet(), new HudSheet() };
        private ISimulationFeed _feed;
        private PlayerStatusPlate _plate;
        private int[] _order = new int[0];
        private int[] _ranks = new int[0];
        private bool[] _scored = new bool[0];
        // BANK の数え上げ: 数え始めた数、目標（今の確定コイン）、数え始めた時刻、増えた数と増えた時刻。
        private float[] _bankFrom = new float[0];
        private int[] _bankTarget = new int[0];
        private float[] _bankAt = new float[0];
        private int[] _gain = new int[0];
        private float[] _gainAt = new float[0];
        private bool[] _waiting = new bool[0];
        private float[] _fellAt = new float[0];
        private float[] _backAt = new float[0];
        private float[] _jackpotAt = new float[0];
        private readonly JackpotPickupWatch _jackpotWatch = new JackpotPickupWatch();
        private bool[] _wanted = new bool[0];
        private float[] _wantedAt = new float[0];
        private float[] _unwantedAt = new float[0];
        // 大逆転の演出（V-7）: 前のフレームの順位の点数、人を抜いた時刻と抜いた数、抜かれた時刻。
        private int[] _lastScore = new int[0];
        private int[] _nowScore = new int[0];
        private float[] _overtakeAt = new float[0];
        private int[] _overtakeJump = new int[0];
        private float[] _overtakenAt = new float[0];
        private readonly List<int> _drawOrder = new List<int>();

        /// <summary>確定コインの順位で人を抜いた回数（人ごとに数える。テスト用。V-7）。</summary>
        public int Overtakes { get; private set; }

        /// <summary>キャラクター index が、今、人を抜いた演出をしているか（テスト用）。</summary>
        public bool IsOvertaking(int index)
        {
            return index >= 0 && index < _overtakeAt.Length && Time.time - _overtakeAt[index] < _overtakeSeconds;
        }

        /// <summary>キャラクター index が最後に抜いた人（チーム）の数（テスト用）。</summary>
        public int OvertakeJumpOf(int index)
        {
            return index >= 0 && index < _overtakeJump.Length ? _overtakeJump[index] : 0;
        }

        /// <summary>キャラクター index が、今、抜かれた演出をしているか（テスト用）。</summary>
        public bool IsOvertaken(int index)
        {
            return index >= 0 && index < _overtakenAt.Length && Time.time - _overtakenAt[index] < _overtakenSeconds;
        }

        /// <summary>100 枚のコインを取って虹色に光った回数（テスト用）。</summary>
        public int JackpotCelebrations { get; private set; }

        /// <summary>WANTED の印を押した回数と、消した回数（テスト用）。</summary>
        public int WantedStamps { get; private set; }
        public int WantedDissolves { get; private set; }

        /// <summary>キャラクター index の札に WANTED の印を出しているか（テスト用）。</summary>
        public bool IsWanted(int index)
        {
            return index < _wanted.Length && _wanted[index];
        }

        /// <summary>キャラクター index の札が、100 枚のコインを取って虹色に光っているか（テスト用）。</summary>
        public bool IsCelebrating(int index)
        {
            return index < _jackpotAt.Length && Time.time - _jackpotAt[index] < _jackpotSeconds;
        }

        /// <summary>チームの見出し（上から、チームの番号。個人戦なら空。テスト用）。</summary>
        public IReadOnlyList<int> TeamHeaders => _headers;

        /// <summary>キャラクター index の札の順位の四角に書く順位（1 から。テスト用）。</summary>
        public int RankOf(int index)
        {
            return index >= 0 && index < _ranks.Length ? _ranks[index] : 0;
        }

        /// <summary>今の並び（上から、キャラクターの番号）と、王冠をつけている人の数（テスト用）。</summary>
        public IReadOnlyList<int> Order => _order;
        public int CrownCount { get; private set; }

        /// <summary>キャラクター index に王冠をつけているか（テスト用）。</summary>
        public bool HasCrown(int index)
        {
            return IsLeader(_feed, index);
        }

        /// <summary>キャラクター index の札に出すロゴ（キャラクターのアセットの Logo。なければ null）。結果の画面でも使う。</summary>
        public static Texture2D LogoOf(ISimulationFeed feed, int index)
        {
            CharacterConfigAsset character = index >= 0 && index < feed.CharacterCount ? feed.CharacterOf(index) : null;
            return character != null ? character.Logo : null;
        }

        /// <summary>キャラクター index の札の今の見た目（テスト用）。</summary>
        public PlayerStatusPlate.Look LookOf(int index)
        {
            return index < _waiting.Length ? CurrentLook(index) : default;
        }

        /// <summary>
        /// 確定コインが最も多い人（1 枚以上。同じ数なら全員。チーム対戦なら確定の合計が最も多いチームの全員。TeamRules.ScoreOf）か。
        /// 結果の画面でも使う。
        /// </summary>
        public static bool IsLeader(ISimulationFeed feed, int index)
        {
            int count = feed.CharacterCount;
            if (index < 0 || index >= count)
            {
                return false;
            }
            var states = new CharacterState[count];
            for (int i = 0; i < count; i++)
            {
                states[i] = feed.GetState(i);
            }
            int best = 0;
            for (int i = 0; i < count; i++)
            {
                best = Mathf.Max(best, TeamRules.ScoreOf(states, i, feed.Rules));
            }
            return best > 0 && TeamRules.ScoreOf(states, index, feed.Rules) == best;
        }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            if (_feed == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）が設定されていません", this);
                enabled = false;
            }
        }

        private void OnDestroy()
        {
            _plate?.Dispose();
            foreach (HudSheet sheet in _headerSheets)
            {
                sheet.Dispose();
            }
        }

        private void Update()
        {
            // 試合の後のリプレイを見せている間は止める（docs/23 T10-11）。覚えている様子を試合のままにしておけば、戻ったときに
            // リプレイとの差を出来事と見なさない。
            if (InstantReplay.ShowingOn(_feed))
            {
                return;
            }
            int count = _feed.CharacterCount;
            var states = new CharacterState[count];
            for (int i = 0; i < count; i++)
            {
                states[i] = _feed.GetState(i);
            }
            _order = MatchResults.Rank(states, _feed.Match.Winner, _feed.Rules);
            RankAll(states);
            TrackBank(states);
            TrackFalls(states);
            TrackJackpot(states);
            TrackWanted(states);
            TrackOvertakes(states);

            while (_rowY.Count < count)
            {
                _rowY.Add(-1f);
            }
            float blend = 1f - Mathf.Exp(-_slideSpeed * Time.unscaledDeltaTime);
            int crowns = 0;
            bool teams = TeamRules.IsTeamMatch(states);
            _headers.Clear();
            float y = _margin.y;
            int lastTeam = -1;
            for (int rank = 0; rank < _order.Length; rank++)
            {
                int index = _order[rank];
                int team = states[index].Combat.Team;
                if (teams && team != lastTeam && team > 0 && team < _headerY.Length)
                {
                    // チームの先頭の見出し（チームはまとまって並ぶ。MatchResults.Rank）。
                    _headers.Add(team);
                    _headerY[team] = _headerY[team] < 0f ? y : Mathf.Lerp(_headerY[team], y, blend);
                    y += _teamHeaderHeight + _rowGap * 0.5f;
                }
                lastTeam = team;
                _rowY[index] = _rowY[index] < 0f ? y : Mathf.Lerp(_rowY[index], y, blend);
                y += PlayerStatusPlate.BaseHeight + PlayerBlade.Edge + _rowGap;
                crowns += IsLeader(_feed, index) ? 1 : 0;
            }
            for (int t = 0; t < _headerY.Length; t++)
            {
                if (!_headers.Contains(t))
                {
                    _headerY[t] = -1f;
                }
            }
            CrownCount = crowns;
        }

        /// <summary>
        /// 順位の四角に書く順位: 確定コイン（チーム対戦はチームの合計。TeamRules.ScoreOf）が自分より多い人（チーム対戦はチーム）の数 + 1。
        /// 同じ数なら同じ順位。結果の画面でも使う。
        /// </summary>
        public static int RankOf(CharacterState[] states, int index, MatchRules rules = null)
        {
            int mine = TeamRules.ScoreOf(states, index, rules);
            int higher = 0;
            for (int i = 0; i < states.Length; i++)
            {
                if (TeamRules.ScoreOf(states, i, rules) <= mine)
                {
                    continue;
                }
                // チーム対戦は、同じチームの人を 1 つに数える（前の番号に同じチームの人がいれば数えない）。
                int team = states[i].Combat.Team;
                bool counted = false;
                for (int j = 0; j < i && team > 0 && !counted; j++)
                {
                    counted = states[j].Combat.Team == team;
                }
                higher += counted ? 0 : 1;
            }
            return higher + 1;
        }

        /// <summary>
        /// U-6: index の人が今の所持コイン（Coins.Held）をすべて確定したら何位になるか（RankOf と同じ数え方。チーム対戦はチームの合計に
        /// 足す。同じチームの人は数えない）。ほかの人の所持は数えない（確定していないので）。bonus は拠点で一緒に受け取る枚数（コインの
        /// 連鎖のボーナス。FieldCoinRules.ChainBonusOf）。
        /// </summary>
        public static int RankIfBanked(CharacterState[] states, int index, MatchRules rules = null, int bonus = 0)
        {
            int mine = TeamRules.ScoreOf(states, index, rules) + Mathf.Max(0, states[index].Coins.Held) + Mathf.Max(0, bonus);
            int myTeam = states[index].Combat.Team;
            int higher = 0;
            for (int i = 0; i < states.Length; i++)
            {
                int team = states[i].Combat.Team;
                if (i == index || (myTeam > 0 && team == myTeam) || TeamRules.ScoreOf(states, i, rules) <= mine)
                {
                    continue;
                }
                bool counted = false;
                for (int j = 0; j < i && team > 0 && !counted; j++)
                {
                    counted = states[j].Combat.Team == team;
                }
                higher += counted ? 0 : 1;
            }
            return higher + 1;
        }

        private void RankAll(CharacterState[] states)
        {
            if (_ranks.Length != states.Length)
            {
                _ranks = new int[states.Length];
                _scored = new bool[states.Length];
            }
            for (int i = 0; i < states.Length; i++)
            {
                _ranks[i] = RankOf(states, i, _feed.Rules);
                _scored[i] = TeamRules.ScoreOf(states, i, _feed.Rules) > 0;
            }
        }

        // BANK が増えたら、今出している数から新しい数へ数え上げ、「+増えた数」を浮かべる（減ったときはすぐに合わせる）。
        private void TrackBank(CharacterState[] states)
        {
            float now = Time.time;
            if (_bankTarget.Length != states.Length)
            {
                _bankFrom = new float[states.Length];
                _bankTarget = new int[states.Length];
                _bankAt = new float[states.Length];
                _gain = new int[states.Length];
                _gainAt = new float[states.Length];
                for (int i = 0; i < states.Length; i++)
                {
                    _bankFrom[i] = ScoreValue(states[i]);
                    _bankTarget[i] = ScoreValue(states[i]);
                    _bankAt[i] = float.NegativeInfinity;
                    _gainAt[i] = float.NegativeInfinity;
                }
                return;
            }
            for (int i = 0; i < states.Length; i++)
            {
                int banked = ScoreValue(states[i]);
                if (banked == _bankTarget[i])
                {
                    continue;
                }
                if (banked > _bankTarget[i])
                {
                    // まだ前の「+」が出始めたばかりなら、足して 1 つにする。
                    bool fresh = now - _gainAt[i] < _gainSeconds * 0.3f;
                    _gain[i] = (fresh ? _gain[i] : 0) + banked - _bankTarget[i];
                    _gainAt[i] = now;
                    _bankFrom[i] = ShownBank(i, now);
                    _bankAt[i] = now;
                    BankGains++;
                }
                else
                {
                    _bankFrom[i] = banked;
                    _bankAt[i] = float.NegativeInfinity;
                }
                _bankTarget[i] = banked;
            }
        }

        // 札の大きな欄の数: コインの試合は確定コイン、ミッションサバイバル（M-10）はミッションのポイント（数え上げと「+」は同じ）。
        private int ScoreValue(in CharacterState state)
        {
            return Missions ? state.Mission.Points : state.Coins.Banked;
        }

        private bool Missions => _feed.Rules != null && _feed.Rules.IsMissions;

        // 数え上げている途中の BANK の数（なめらかに減速して目標に着く）。
        private float ShownBank(int index, float now)
        {
            float t = Mathf.Clamp01((now - _bankAt[index]) / Mathf.Max(0.01f, _countSeconds));
            float eased = 1f - (1f - t) * (1f - t);
            return Mathf.Lerp(_bankFrom[index], _bankTarget[index], eased);
        }

        /// <summary>
        /// 順位の点数（V-7）: コインの試合は確定コイン（チーム対戦はチームの合計。TeamRules.ScoreOf）、ミッションサバイバルはポイント。
        /// </summary>
        public static int StandingScore(CharacterState[] states, int index, MatchRules rules)
        {
            return TeamRules.ScoreOf(states, index, rules);
        }

        /// <summary>
        /// index の人（チーム）が、前のフレームの点数 before から今の点数 now の間に抜いた人（チーム）の数（V-7）: 前は自分より多く、
        /// 今は自分より少ない人。同点に並んだだけでは数えない。同じチームの人と、自分のチームの人は 1 つに数える。
        /// </summary>
        public static int Passed(CharacterState[] states, int[] before, int[] now, int index)
        {
            int passed = 0;
            int myTeam = states[index].Combat.Team;
            for (int j = 0; j < states.Length; j++)
            {
                int team = states[j].Combat.Team;
                if (j == index || (myTeam > 0 && team == myTeam) || before[j] <= before[index] || now[j] >= now[index])
                {
                    continue;
                }
                // 同じチームの人は 1 つに数える（前の番号に同じチームの人がいれば数えない）。
                bool counted = false;
                for (int k = 0; k < j && team > 0 && !counted; k++)
                {
                    counted = k != index && states[k].Combat.Team == team;
                }
                passed += counted ? 0 : 1;
            }
            return passed;
        }

        // 確定コインの順位で人を抜いた人・抜かれた人を見つける（V-7）。試合が替わって点数が戻っても、点数が減った人は抜いたことにならない。
        private void TrackOvertakes(CharacterState[] states)
        {
            int count = states.Length;
            if (_nowScore.Length != count)
            {
                _nowScore = new int[count];
            }
            int[] now = _nowScore;
            for (int i = 0; i < count; i++)
            {
                now[i] = StandingScore(states, i, _feed.Rules);
            }
            if (_lastScore.Length != count)
            {
                _lastScore = (int[])now.Clone();
                _overtakeAt = new float[count];
                _overtakeJump = new int[count];
                _overtakenAt = new float[count];
                for (int i = 0; i < count; i++)
                {
                    _overtakeAt[i] = float.NegativeInfinity;
                    _overtakenAt[i] = float.NegativeInfinity;
                }
                return;
            }
            float time = Time.time;
            for (int i = 0; i < count; i++)
            {
                if (now[i] <= _lastScore[i])
                {
                    continue;
                }
                int passed = Passed(states, _lastScore, now, i);
                if (passed <= 0)
                {
                    continue;
                }
                _overtakeAt[i] = time;
                _overtakeJump[i] = passed;
                Overtakes++;
                for (int j = 0; j < count; j++)
                {
                    if (j != i && _lastScore[j] > _lastScore[i] && now[j] < now[i]
                        && (states[i].Combat.Team <= 0 || states[j].Combat.Team != states[i].Combat.Team))
                    {
                        _overtakenAt[j] = time;
                    }
                }
            }
            // 前のフレームの点数と入れ替えて使い回す。
            _nowScore = _lastScore;
            _lastScore = now;
        }

        // 人を抜いた札の進み（0〜1。していなければ 0）。
        private float OvertakeProgress(int index)
        {
            if (index >= _overtakeAt.Length)
            {
                return 0f;
            }
            float p = (Time.time - _overtakeAt[index]) / Mathf.Max(0.01f, _overtakeSeconds);
            return p >= 0f && p < 1f ? Mathf.Max(0.001f, p) : 0f;
        }

        /// <summary>BANK が増えて「+増えた数」を浮かべた回数（テスト用）。</summary>
        public int BankGains { get; private set; }

        // 100 枚のコインを取った人（JackpotPickupWatch。取った人の JACKPOT の演出と同じ見つけ方）。
        private void TrackJackpot(CharacterState[] states)
        {
            if (_jackpotAt.Length != states.Length)
            {
                _jackpotAt = new float[states.Length];
                for (int i = 0; i < states.Length; i++)
                {
                    _jackpotAt[i] = float.NegativeInfinity;
                }
            }
            foreach (int picker in _jackpotWatch.Observe(_feed))
            {
                if (picker >= _jackpotAt.Length)
                {
                    continue;
                }
                _jackpotAt[picker] = Time.time;
                JackpotCelebrations++;
                if (_audio != null)
                {
                    _audio.Play(SoundId.JackpotGet);
                }
            }
        }

        // 撃破された瞬間（復帰を待ち始めた）と、復帰した瞬間を覚える（人数が変わったら、今の様子から数え直す）。
        private void TrackFalls(CharacterState[] states)
        {
            if (_waiting.Length != states.Length)
            {
                _waiting = new bool[states.Length];
                _fellAt = new float[states.Length];
                _backAt = new float[states.Length];
                for (int i = 0; i < states.Length; i++)
                {
                    _waiting[i] = states[i].Combat.IsWaitingToRespawn;
                    _fellAt[i] = float.NegativeInfinity;
                    _backAt[i] = float.NegativeInfinity;
                }
                return;
            }
            for (int i = 0; i < states.Length; i++)
            {
                bool waiting = states[i].Combat.IsWaitingToRespawn;
                if (waiting && !_waiting[i])
                {
                    _fellAt[i] = Time.time;
                }
                else if (!waiting && _waiting[i])
                {
                    _backAt[i] = Time.time;
                }
                _waiting[i] = waiting;
            }
        }

        // WANTED になった瞬間と、外れた瞬間を覚える（人数が変わったら、今の様子から数え直す。最初から WANTED なら押す動きは出さない）。
        private void TrackWanted(CharacterState[] states)
        {
            MatchRules rules = _feed.Rules;
            if (_wanted.Length != states.Length)
            {
                _wanted = new bool[states.Length];
                _wantedAt = new float[states.Length];
                _unwantedAt = new float[states.Length];
                for (int i = 0; i < states.Length; i++)
                {
                    _wanted[i] = CatchUpRules.IsWanted(rules, states[i].Coins.Held) && !states[i].Combat.HasLeft;
                    _wantedAt[i] = float.NegativeInfinity;
                    _unwantedAt[i] = float.NegativeInfinity;
                }
                return;
            }
            for (int i = 0; i < states.Length; i++)
            {
                bool wanted = CatchUpRules.IsWanted(rules, states[i].Coins.Held) && !states[i].Combat.HasLeft;
                if (wanted && !_wanted[i])
                {
                    _wantedAt[i] = Time.time;
                    WantedStamps++;
                    // 警戒させる低めのサイレン（2026-11-02 の要望）。手配書（WantedAct）のしまの帯が、高い音と低い音に合わせて入れ替わる。
                    if (_audio != null)
                    {
                        _audio.Play(SoundId.WantedSiren);
                    }
                }
                else if (!wanted && _wanted[i])
                {
                    _unwantedAt[i] = Time.time;
                    WantedDissolves++;
                }
                _wanted[i] = wanted;
            }
        }

        // WANTED になってから since 秒の、赤い強調とスタンプの強さ: 初めの _emphasisSeconds は 1、その後 _emphasisFadeSeconds で 0 へ
        // （表示を始める前から WANTED だった人は 0。印だけを出す）。
        private float EmphasisAfter(float since)
        {
            if (float.IsInfinity(since) || float.IsNaN(since))
            {
                return 0f;
            }
            if (since <= _emphasisSeconds)
            {
                return 1f;
            }
            return Mathf.Clamp01(1f - (since - _emphasisSeconds) / Mathf.Max(0.01f, _emphasisFadeSeconds));
        }

        private PlayerStatusPlate.Look CurrentLook(int index)
        {
            var look = new PlayerStatusPlate.Look();
            if (index < _bankTarget.Length)
            {
                look.HasShownBank = true;
                look.ShownBank = Mathf.RoundToInt(ShownBank(index, Time.time));
                look.Points = Missions;
                float age = (Time.time - _gainAt[index]) / Mathf.Max(0.01f, _gainSeconds);
                if (age < 1f)
                {
                    look.Gain = _gain[index];
                    look.GainAge = Mathf.Max(0f, age);
                }
            }
            look.Overtake = OvertakeProgress(index);
            look.OvertakeJump = index < _overtakeJump.Length ? _overtakeJump[index] : 0;
            if (index < _overtakenAt.Length)
            {
                float lost = (Time.time - _overtakenAt[index]) / Mathf.Max(0.01f, _overtakenSeconds);
                look.Overtaken = lost >= 0f && lost < 1f ? Mathf.Max(0.001f, lost) : 0f;
            }
            if (_feed.GetState(index).Combat.HasLeft)
            {
                // 試合から抜けた人（ネットワーク対戦。docs/15 T6-10）: 灰色のまま「LEFT」。
                look.Gray = 1f;
                look.Overlay = "LEFT";
            }
            else if (_waiting[index])
            {
                float t = Time.time - _fellAt[index];
                if (float.IsInfinity(t))
                {
                    t = _crackSeconds + _graySeconds;
                }
                look.Crack = Mathf.Clamp01(t / (_crackSeconds * 0.4f));
                float shake = Mathf.Clamp01(1f - t / _crackSeconds) * 4f;
                look.Shake = new Vector2(Mathf.Sin(Time.time * 90f) * shake, Mathf.Cos(Time.time * 70f) * shake * 0.5f);
                look.Gray = Mathf.Clamp01((t - _crackSeconds) / _graySeconds);
                float seconds = _feed.GetState(index).Combat.RespawnTicksLeft / (float)SimTime.TicksPerSecond;
                // ミッションサバイバルで脱落した人は、次のラウンドまで「OUT」（M-10）。
                look.Overlay = _feed.GetState(index).Combat.Eliminated ? "OUT" : $"RESPAWN {seconds:0.0}";
            }
            else
            {
                look.Flash = Mathf.Clamp01(1f - (Time.time - _backAt[index]) / _flashSeconds);
            }
            if (index < _jackpotAt.Length)
            {
                look.Jackpot = Mathf.Clamp01((_jackpotSeconds - (Time.time - _jackpotAt[index])) / 0.5f);
            }
            if (index < _wanted.Length)
            {
                if (_wanted[index])
                {
                    look.Wanted = true;
                    // 手配書（WantedAct）が札に収まってから、判を押す。
                    float since = Time.time - _wantedAt[index] - WantedAct.Seconds;
                    look.WantedCalling = since < 0f;
                    look.WantedStamp = float.IsInfinity(since) ? 1f : Mathf.Clamp01(since / Mathf.Max(0.01f, _stampSeconds));
                    // 押した瞬間に札が少し揺れる。
                    float impact = look.WantedStamp >= PlayerStatusPlate.StampLand ? Mathf.Clamp01(1f - (look.WantedStamp - PlayerStatusPlate.StampLand) / 0.35f) : 0f;
                    look.Shake += new Vector2(Mathf.Sin(Time.time * 80f), Mathf.Cos(Time.time * 95f)) * 5f * impact * impact * AccessibilitySettings.Current.Shake01;
                    look.WantedEmphasis = EmphasisAfter(since);
                }
                else
                {
                    float since = Time.time - _unwantedAt[index];
                    float t = float.IsInfinity(since) ? 1f : since / Mathf.Max(0.01f, _dissolveSeconds);
                    look.WantedDissolve = t < 1f ? Mathf.Max(0.001f, t) : 0f;
                    // 赤い強調とスタンプがまだ残っていれば、印が消えるのと同じ間に薄くなって消える（フェードアウト）。
                    float left = EmphasisAfter(_unwantedAt[index] - _wantedAt[index] - WantedAct.Seconds);
                    look.WantedEmphasis = t < 1f ? Mathf.Min(left, 1f - Mathf.Max(0.001f, t)) : 0f;
                }
            }
            return look;
        }

        // チームの見出し: チームの色の刃に、左にチームの名前、右の墨の面にチームの BANK の合計（黄色）。
        private void DrawTeamHeaders(float x, float width)
        {
            int count = _feed.CharacterCount;
            var states = new CharacterState[count];
            for (int i = 0; i < count; i++)
            {
                states[i] = _feed.GetState(i);
            }
            foreach (int team in _headers)
            {
                int member = -1;
                for (int i = 0; i < count && member < 0; i++)
                {
                    member = states[i].Combat.Team == team ? i : -1;
                }
                if (member < 0 || _headerY[team] < 0f)
                {
                    continue;
                }
                var rect = new Rect(x, _headerY[team], width, _teamHeaderHeight);
                HudFade.Begin(_occlusion.AlphaFor(this, 100 + team, HudScale.ToScreen(rect)));
                int score = TeamRules.ScoreOf(states, member, _feed.Rules);
                if (HudCanvas.Begin(_headerSheets[team], new HudKey().Add(team).Add(score).Add(width).Add(Missions), rect.center, out ShapeBrush b))
                {
                    HudSkin.TeamHeader(b, width, _teamHeaderHeight, TeamColors.NameOf(team), HudCanvas.Number(score), Missions, TeamColors.Of(team));
                }
                HudCanvas.End();
                HudFade.End();
            }
        }

        private void OnGUI()
        {
            int count = _feed.CharacterCount;
            // 観戦の人に全員の札の帯を出している間は、帯が代わりに出す（SpectatorBoardHud。docs/23 T10-22）。
            if (_feed is ISpectatorBoard board && board.SpectatorBoardShown)
            {
                return;
            }
            if (count == 0 || _order.Length != count || _waiting.Length != count || _ranks.Length != count || _bankTarget.Length != count)
            {
                return;
            }
            // アイテムのモードでは、上の段の右にアイテムバッグを出す（札の幅は変わらない。docs/20_item_plan.md）。
            bool bag = _feed.Rules != null && _feed.Rules.ItemMode != Airerage.Core.Items.ItemMode.Default;
            if (_plate == null)
            {
                _plate = new PlayerStatusPlate();
            }
            int width = _plate.Width;
            float x = Screen.width - _margin.x - width;
            // オプションの HUD SIZE で、右上の角を軸に大きくする（HudScale。docs/23 6.4）。
            Matrix4x4 matrix = HudScale.Begin(new Vector2(Screen.width, 0f));
            if (_headers.Count > 0)
            {
                DrawTeamHeaders(x, width);
            }
            // 人を抜いた札は、抜かれた札の上に重ねて描く（V-7）。
            _drawOrder.Clear();
            foreach (int index in _order)
            {
                if (OvertakeProgress(index) <= 0f)
                {
                    _drawOrder.Add(index);
                }
            }
            foreach (int index in _order)
            {
                if (OvertakeProgress(index) > 0f)
                {
                    _drawOrder.Add(index);
                }
            }
            foreach (int index in _drawOrder)
            {
                // 人を抜いた札は、滑る間（初めの 45%）に左へ弧を描いて外側を回る。
                float p = OvertakeProgress(index);
                float arc = p > 0f && p < 0.45f ? _overtakeArc * Mathf.Sin(p / 0.45f * Mathf.PI) : 0f;
                var rect = new Rect(x - arc, _rowY[index], width, _plate.Height);
                // キャラクターと重なったら透かす（王冠の分を含めて調べる。HudOcclusion）。
                var area = new Rect(rect.x - _plate.CrownWidth, rect.y, rect.width + _plate.CrownWidth, rect.height + PlayerBlade.Edge);
                Rect onScreen = HudScale.ToScreen(area);
                EdgeGuideLayer.KeepClear(this, index, onScreen);
                HudFade.Begin(_occlusion.AlphaFor(this, index, onScreen));
                _plate.Draw(rect, _ranks[index], _scored[index], _feed.LabelOf(index), _feed.ColorOf(index), _feed.GetState(index),
                    IsLeader(_feed, index), CurrentLook(index), _bankColor, LogoOf(_feed, index), bag,
                    pattern: Airerage.Runtime.Profile.PlayerCards.PatternOf(_feed, index), slot: index);
                HudFade.End();
            }
            DrawWantedCalls(x, bag);
            GUI.matrix = matrix;
        }

        // WANTED になった人の手配書（WantedAct）: その人の札の左へ叩きつけられ、札のロゴの所へ飛び込む。告知の札（NoticeHud）が並ぶ所より下に出し、
        // 続けて 2 人がなったら、後の人の分を左へずらす。
        private void DrawWantedCalls(float x, bool bag)
        {
            int shown = 0;
            foreach (int index in _order)
            {
                float t = _wanted.Length > index && _wanted[index] ? Time.time - _wantedAt[index] : float.PositiveInfinity;
                if (t < 0f || t >= WantedAct.Seconds)
                {
                    continue;
                }
                float scale = _plate.Width / PlayerBlade.Width;
                var plate = new Vector2(x + _plate.Width * 0.5f, _rowY[index] + _plate.Height * 0.5f);
                var home = new Vector2(x - _wantedGap - WantedAct.Width * (0.5f + 1.35f * shown), Mathf.Max(plate.y + 30f, _wantedTop + WantedAct.Height * 0.5f));
                Rect logo = PlayerBlade.Of(bag).Logo;
                var to = new Vector2(plate.x + PlayerBlade.X(logo.center.x) * scale - home.x, home.y - plate.y + PlayerBlade.Y(logo.center.y) * scale);
                shown++;
                Rect area = HudScale.ToScreen(new Rect(home.x - WantedAct.Width * 0.5f, home.y - WantedAct.Height * 0.5f, WantedAct.Width, WantedAct.Height));
                EdgeGuideLayer.KeepClear(this, 200 + index, area);
                if (!HudCanvas.Painting)
                {
                    continue;
                }
                HudFade.Begin(_occlusion.AlphaFor(this, 200 + index, area));
                string who = _feed.LabelOf(index);
                bool plain = HudCanvas.IsPlain(who);
                float flash = AccessibilitySettings.Current.Flash01;
                WantedAct.Place(t, to, out Vector2 at, out float degrees, out float size);
                ShapeBrush b = HudCanvas.Begin(home);
                WantedAct.Paint(b, t, to, _feed.GetState(index).Coins.Held, plain ? who : null, flash);
                if (!plain && t > WantedAct.LandAt && t < WantedAct.FoldAt)
                {
                    b.Save();
                    b.Move(at);
                    b.Rotate(degrees);
                    b.Scale(size);
                    Rect box = WantedAct.NameBox;
                    HudCanvas.Text(who, box.xMin, box.center.y - WantedAct.NameSize * 0.5f, WantedAct.NameSize, 0f, Skin.Ink, box.width, 0.03f);
                    b.Restore();
                }
                HudCanvas.End();
                Texture2D picture = LogoOf(_feed, index);
                if (picture != null)
                {
                    Matrix4x4 before = GUI.matrix;
                    Color tint = GUI.color;
                    GUI.matrix = before * Matrix4x4.TRS(new Vector3(home.x + at.x, home.y - at.y, 0f), Quaternion.Euler(0f, 0f, -degrees), new Vector3(size, size, 1f));
                    GUI.color = new Color(1f, 1f, 1f, HudFade.Alpha);
                    const float half = WantedAct.LogoSize * 0.5f;
                    GUI.DrawTexture(new Rect(WantedAct.LogoAt.x - half, -WantedAct.LogoAt.y - half, half * 2f, half * 2f), picture, ScaleMode.ScaleToFit);
                    GUI.color = tint;
                    GUI.matrix = before;
                }
                HudFade.End();
            }
        }
    }
}
