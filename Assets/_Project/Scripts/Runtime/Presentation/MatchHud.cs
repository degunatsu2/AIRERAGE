using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using Airerage.Runtime.Settings;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 試合の表示（docs/12_match_plan.md T4-1）: 始まる前の演出、上の中央の残り時間、終わったときの「FINISH!」と結果（順位）。
    /// 結果は 2 ページ（順位・データの表。ResultsView）。検証用のシーンには「Restart」と「Quit」（IMatchControls があれば）。復帰までの残りは、出現位置の周りのゲージで示す（CharacterView）。
    /// 始まる前の演出（D-98。2026-11-17 のユーザーの決定: I1 + I2、最後に集中線とズームからラウンドコール）: ゲート（ScreenCurtain）が開いた
    /// ときには、もう上下に黒い帯（シネマスコープ）が付いている。カメラが空撮でステージを回る間（MatchIntroCamera）に、上の帯へステージの
    /// 名前、下の帯へプレイヤーの札（斜めの札。プレイヤーの色）が滑り込み、上の帯の右で Loading のゲージがグリッチとともに増える
    /// （100% で Complete を 2 回点滅）。名前と札が去ると、集中線とともにカメラが突進し、白い光で帯が外れて、試合中の表示（タイマー・
    /// 右上の札・技の札など）がフェードインし（HudFade.Reveal）、「ON YOUR MARKS」→「GET READY……」→ 試合が始まった瞬間に「ROLL!」。
    /// 文字の下に、始まりまでのゲージ（緑 → 黄 → 赤）。2026-11-18 の要望。時間割は MatchIntroTimeline（カウントダウンの長さに合わせて縮む）。
    /// 残り時間は、上の辺に付いた台形の札と、その下の試合の流れのバー（TimerPlate。ユーザーの選択、2026-10-14）。残り 10 秒は
    /// 赤く脈打ち、1 秒ごとに短い音。アディショナルタイムは橙色。お知らせ（拠点の移動、100 枚のコイン、ホットエリア）は NoticeHud。
    /// 2026-12-25 に、飛び込み（IntroAct）・ラウンドコール（RoundCallAct）・アディショナルタイムの始まり（OVERTIME）と試合の終わり（FINISH! /
    /// 名前 WINS!。DecisionAct）を、図形の演出（ActLayer）に作り直した。ラウンドコールはステージの曲の拍に合わせ、曲の小節の頭が ROLL! に来るように
    /// 鳴らし始める（GameAudio.StartMusicFor）。音は絵の決まる瞬間に合わせて予約する（docs/15 6.80、docs/18 4.22）。
    /// 試合の段階と残りは、ティック数と MatchRules から求める（ISimulationFeed）。状態を読むだけで、書き換えない。
    /// </summary>
    public sealed class MatchHud : MonoBehaviour
    {
        // 演出の音を鳴らしたか（1 試合に 1 回ずつ）。
        private const int SoundDive = 1;
        private const int SoundSet = 2;
        private const int SoundReady = 4;
        private const int SoundRise = 8;
        private const int SoundGo = 16;

        // 音を予約する早さ（鳴る何秒前に予約するか）と、始まりへ向けて吸い込まれる音の長さ（秒。docs/18 4.22 の CallRise）。
        private const float ScheduleAhead = 0.25f;
        private const float RiseSeconds = 0.86f;
        // 始まりまでがこれより短いとき（タイムアタックのやり直し）は、曲を鳴らし直さない（秒）。
        private const float ShortestAlignedStart = 4f;

        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("結果の画面のボタン（OnlineRunner。IMatchControls。なくてもよい）")]
        [SerializeField] private MonoBehaviour _controls;
        [Tooltip("演出と FINISH! の音（なくてもよい）")]
        [SerializeField] private GameAudio _audio;
        [Tooltip("「FINISH!」を出してから結果を出すまで（秒）")]
        [SerializeField] private float _finishSeconds = 2f;
        [Tooltip("残り時間を目立たせる秒数")]
        [SerializeField] private int _warningSeconds = 10;
        [Tooltip("「OVERTIME」を大きく出す秒数")]
        [SerializeField] private float _bannerSeconds = 2f;

        private ISimulationFeed _feed;
        private IMatchControls _matchControls;
        private MatchRules _rules;
        private MatchPhase? _lastPhase;
        private int _platesStarted;
        private float _goAt = -1f;
        private float _finishAt = -1f;
        private float _introTime = -1f;
        private int _introSounds;
        private readonly MatchIntroTimeline.TickClock _clock = new MatchIntroTimeline.TickClock();
        private string _stageName = string.Empty;
        private string _stageNameJa = string.Empty;
        private Color _stageColor = new Color(0.35f, 0.85f, 1f);
        private GUIStyle _winner;
        private GUIStyle _winnerSub;
        private GUIStyle _stageTitle;
        private GUIStyle _stageSub;
        private GUIStyle _plateName;
        private GUIStyle _plateSub;
        private GUIStyle _plateTitle;
        private GUIStyle _loading;
        private float _overtimeAt = -1f;
        private int _lastWarningSecond = -1;
        private readonly List<float> _bankMoves = new List<float>();
        private TimerPlate _timerPlate;
        private readonly HudOcclusion.Link _occlusion = new HudOcclusion.Link();
        private readonly RoundCallAct _callAct = new RoundCallAct();
        private readonly DecisionAct _decision = new DecisionAct();
        private ActLayer _acts;
        private System.Action<ShapeBrush, float> _paint;
        private MusicClock _music;
        private ScreenCurtain _curtain;
        private bool _musicAligned;
        // 始まりまで（始まった後は負）と、2 つの呼び出しの、始まりの何秒前か（演出の基準の秒）。
        private float _before;
        private float _marks = MatchIntroTimeline.DefaultMarks;
        private float _ready = MatchIntroTimeline.DefaultReady;
        private string _centerSub = string.Empty;

        // 最後に描いた、帯の下の説明の札（OnGUI の座標。出していなければ幅 0）。
        private Rect _caption;
        private Color _centerColor = Color.white;
        // 大きな文字（OVERTIME・決着）を出してからの秒と、出す長さ。
        private float _centerAge;
        private float _centerSeconds;
        private GUIStyle _timer;
        private GUIStyle _plate;
        private GUIStyle _small;
        private ResultsView _results;

        /// <summary>図形の演出の層（テスト用）。</summary>
        public ActLayer Acts => _acts;

        /// <summary>2 つの呼び出しを、始まりの何秒前に出すか（曲の拍で決まる。テスト用）。</summary>
        public Vector2 CallTimes => new Vector2(_marks, _ready);

        /// <summary>画面の中央に出している文字（なければ空。テスト用）。</summary>
        public string CenterText { get; private set; } = string.Empty;

        /// <summary>上の中央の残り時間（時間の制限がなければ空）。</summary>
        public string TimerText { get; private set; } = string.Empty;

        /// <summary>タイマーの札の見出し（TIME / OVERTIME）と数字（テスト用）。</summary>
        public string TimerLabel { get; private set; } = string.Empty;
        public string TimerDigits { get; private set; } = string.Empty;

        /// <summary>残り 10 秒の、1 秒ごとの音を鳴らした数（テスト用）。</summary>
        public int CountdownTicksPlayed { get; private set; }

        /// <summary>始まる前の演出（黒い帯と名前）を出しているか。</summary>
        public bool ShowingIntro => _introTime >= 0f;

        /// <summary>突進の白い光で、帯が外れているところか。</summary>
        public bool OpeningIntro => _introTime >= MatchIntroTimeline.Flash && _introTime < MatchIntroTimeline.Flash + 0.3f;

        /// <summary>演出の基準の秒（MatchIntroTimeline。カウントダウンでなければ -1。テスト用）。</summary>
        public float IntroTime => _introTime;

        /// <summary>今のラウンドコール（「ON YOUR MARKS」「GET READY……」「ROLL!」。出していなければ空。テスト用）。</summary>
        public string RoundCall { get; private set; } = string.Empty;

        /// <summary>ラウンドコールの下の、始まりまでのゲージ（0〜1。始まった後の ROLL! では 1。テスト用）。</summary>
        public float StartGauge { get; private set; }

        /// <summary>上の帯の右の Loading の数（0〜100。出していなければ -1）と、Complete を出しているか（テスト用）。</summary>
        public int LoadingPercent => ShowingIntro && _introTime < MatchIntroTimeline.Flash ? MatchIntroTimeline.LoadingPercent(_introTime) : -1;
        public bool LoadingComplete => ShowingIntro && _introTime < MatchIntroTimeline.Flash && MatchIntroTimeline.CompleteVisible(_introTime);

        /// <summary>上の帯に出すステージの名前（テスト用）。</summary>
        public string StageName => _stageName;

        /// <summary>滑り込み始めた名前の数（テスト用）。</summary>
        public int PlatesShown => _platesStarted;

        /// <summary>結果を出しているか。</summary>
        public bool ShowingResults { get; private set; }

        /// <summary>結果の順位（キャラクターの番号。出していなければ空）。</summary>
        public IReadOnlyList<int> Ranking { get; private set; } = new int[0];

        /// <summary>結果の称号（U-3。キャラクターの番号の順。出していなければ空）。</summary>
        public IReadOnlyList<MatchAward[]> Awards { get; private set; } = new MatchAward[0][];

        /// <summary>結果の画面（2 ページ: 順位・データの表。docs/23 6.30）。</summary>
        public ResultsView Results => _results ?? (_results = new ResultsView());

        /// <summary>結果の画面の倍率（1920×1080 に対する。テスト用）。</summary>
        public float ResultsScale => Results.Scale;

        /// <summary>結果の画面のランク戦の表示（テスト用にも見せる）。</summary>
        public RankedResultPanel RankedPanel => Results.RankedPanel;

        /// <summary>アディショナルタイムに、拠点に着けば勝てる人の名前（「BANK = WIN」の行。テスト用）。</summary>
        public string ChallengersText { get; private set; } = string.Empty;

        private void OnDestroy()
        {
            _results?.Dispose();
            _timerPlate?.Dispose();
        }

        private void OnDisable()
        {
            // 試合中の表示を隠したまま外れない（メニューへ戻ったときなど）。
            HudFade.SetReveal(1f);
            HudFade.SetWorldLabels(true);
        }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _matchControls = _controls as IMatchControls;
            if (_feed == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）が設定されていません", this);
                enabled = false;
            }
            if (_controls != null && _matchControls == null)
            {
                Debug.LogError($"{name}: 結果の画面のボタンの相手が IMatchControls ではありません（{_controls.GetType().Name}）", this);
            }
            _acts = ActLayer.Create(this, "MatchActs", ActOrder.Match);
            _paint = PaintActs;
            if (_audio != null)
            {
                // 曲は、始まりの合図に拍を合わせて鳴らし始める（AlignMusic）。
                _audio.HoldMusic();
            }
        }

        private void Update()
        {
            MatchRules rules = _feed.Rules;
            if (!ReferenceEquals(rules, _rules))
            {
                // 試合が始まった、始め直した、または抜けた（オンライン）。表示を初めからにする。
                _rules = rules;
                _lastPhase = null;
                _platesStarted = 0;
                _goAt = -1f;
                _introSounds = 0;
                _musicAligned = false;
                FindStage();
                _finishAt = -1f;
                _overtimeAt = -1f;
                _lastWarningSecond = -1;
            }
            CenterText = string.Empty;
            _centerSub = string.Empty;
            TimerText = string.Empty;
            TimerLabel = string.Empty;
            TimerDigits = string.Empty;
            bool wasShowing = ShowingResults;
            ShowingResults = false;
            Ranking = new int[0];
            Awards = new MatchAward[0][];
            ChallengersText = string.Empty;
            RoundCall = string.Empty;
            StartGauge = 0f;
            _introTime = -1f;
            // 試合中の表示の出し具合（始まりの演出の間だけ 0 から上げる。決着の札の間は消す。ほかは 1）。
            float reveal = 1f;
            HudFade.SetWorldLabels(true);
            if (rules == null)
            {
                ReleaseMusic();
                HudFade.SetReveal(reveal);
                return;
            }

            // 試合の後のリプレイ（docs/23 T10-11）を見せている間は、試合中の表示を全部隠す（リプレイの表示は InstantReplayView）。
            InstantReplay instant = InstantReplay.Of(_feed);
            if (instant != null && instant.Showing)
            {
                HudFade.SetReveal(0f);
                return;
            }
            int tick = _feed.CurrentTick;
            MatchState match = _feed.Match;
            MatchPhase phase = MatchFlow.PhaseAt(rules, match, tick);
            int left = MatchFlow.TicksLeftAt(rules, match, tick);
            bool cleared = rules.IsTimeAttack && match.ClearTick >= 0;
            if (phase != MatchPhase.Finished && !cleared)
            {
                // ネットワーク対戦の予測で終わったように見えて、巻き戻しで戻ったときも、札を初めから出し直す。
                _finishAt = -1f;
            }
            if (phase != MatchPhase.Countdown)
            {
                ReleaseMusic();
            }
            switch (phase)
            {
                case MatchPhase.Countdown:
                    _introTime = MatchIntroTimeline.DesignTime(rules, tick, _clock.Between(tick));
                    // 札が滑り込み始めた数（音は鳴らさない。札の音と、白い光の切り裂く高い音は消した。2026-11-18 の要望）。
                    // 集中線の突進の風を切る音と、ラウンドコールの音（曲の拍に合わせて予約する）は鳴らす。
                    _platesStarted = Mathf.Min(_feed.CharacterCount, PlatesStartedAt(_introTime));
                    PlayOnce(SoundDive, MatchIntroTimeline.AerialEnd, SoundId.UiWhoosh);
                    UpdateCall(rules);
                    RoundCall = MatchIntroTimeline.CallAt(_before, _marks, _ready);
                    StartGauge = MatchIntroTimeline.StartGauge(_before, _marks);
                    reveal = MatchIntroTimeline.HudReveal(_introTime);
                    if (rules.IsMissions)
                    {
                        // ミッションサバイバル（M-10）: 始まるまでは、最初のミッションの制限時間。
                        TimerLabel = "MISSION";
                        TimerDigits = rules.MissionStartSeconds.ToString();
                        TimerText = TimerDigits;
                    }
                    else if (rules.IsTimeAttack)
                    {
                        // タイムアタック（M-4。docs/23 T10-8）: 始まるまでは 0。
                        UpdateTimeAttackTimer(rules, match, tick);
                    }
                    else if (rules.HasTimeLimit)
                    {
                        // 試合中の表示と一緒にタイマーも出す（始まるまでは試合の長さのまま）。
                        int full = Seconds(rules.DurationTicks);
                        TimerText = $"{full / 60}:{full % 60:00}";
                        TimerLabel = "TIME";
                        TimerDigits = TimerText;
                    }
                    break;
                case MatchPhase.Playing:
                    if (_lastPhase == MatchPhase.Countdown)
                    {
                        _goAt = Time.time;
                        if ((_introSounds & SoundGo) == 0)
                        {
                            _introSounds |= SoundGo;
                            Play(SoundId.CallGo);
                        }
                    }
                    if (_goAt >= 0f && Time.time - _goAt < MatchIntroTimeline.GoSeconds)
                    {
                        RoundCall = MatchIntroTimeline.CallGo;
                        StartGauge = 1f;
                    }
                    if (rules.IsMissions)
                    {
                        UpdateMissionTimer(match, tick);
                    }
                    else if (rules.IsTimeAttack)
                    {
                        UpdateTimeAttackTimer(rules, match, tick);
                        if (cleared)
                        {
                            // 最後のコインを取った瞬間に、クリアの札を出す（試合の終わりは、その 2 秒後。待たせない）。
                            StartFinish();
                            ShowTimeAttackClear(rules, match, tick);
                            reveal = 1f - Mathf.Clamp01(_centerAge / DecisionAct.Impact);
                        }
                    }
                    else if (rules.HasTimeLimit)
                    {
                        int seconds = Seconds(left);
                        TimerText = $"{seconds / 60}:{seconds % 60:00}";
                        TimerLabel = "TIME";
                        TimerDigits = TimerText;
                        // 残り 10 秒は、1 秒ごとに短い音。
                        if (seconds <= _warningSeconds && seconds > 0 && seconds != _lastWarningSecond)
                        {
                            _lastWarningSecond = seconds;
                            CountdownTicksPlayed++;
                            Play(SoundId.CountdownTick);
                        }
                    }
                    break;
                case MatchPhase.Overtime:
                    if (_lastPhase != MatchPhase.Overtime)
                    {
                        _overtimeAt = Time.time;
                        Play(SoundId.Overtime);
                    }
                    TimerText = $"OVERTIME {Seconds(left)}";
                    TimerLabel = "OVERTIME";
                    TimerDigits = Seconds(left).ToString();
                    if (Time.time - _overtimeAt < _bannerSeconds)
                    {
                        CenterText = "OVERTIME";
                        _centerSub = Loc.T("REACH THE BANK TO WIN", "先に拠点へ着いたプレイヤーの勝利");
                        _centerColor = new Color(1f, 0.6f, 0.15f);
                        _centerAge = Time.time - _overtimeAt;
                        _centerSeconds = _bannerSeconds;
                    }
                    ChallengersText = Challengers();
                    break;
                case MatchPhase.Finished:
                    TimerText = rules.IsMissions ? "0" : "0:00";
                    TimerLabel = rules.IsMissions ? "MISSION" : "TIME";
                    TimerDigits = TimerText;
                    if (instant != null && instant.HoldsFinish)
                    {
                        // 決着の場面（終わりの直前の撃破・拠点への到達）をスローで見せ終わるまで、FINISH の札は出さない（docs/23 T10-11）。
                        break;
                    }
                    StartFinish();
                    if (rules.IsTimeAttack)
                    {
                        // タイムアタック: クリアの時間のまま止める。結果は TimeAttackHud が出す（札の結果は出さない）。
                        UpdateTimeAttackTimer(rules, match, tick);
                    }
                    if (rules.IsTimeAttack && Time.time - _finishAt < _finishSeconds)
                    {
                        ShowTimeAttackClear(rules, match, tick);
                    }
                    else if (Time.time - _finishAt < _finishSeconds)
                    {
                        // チーム対戦は勝ったチームの名前（RED WINS! など。T9-6）。
                        int winnerTeam = match.Winner >= 0 ? _feed.GetState(match.Winner).Combat.Team : 0;
                        CenterText = match.Winner < 0 ? "FINISH!"
                            : winnerTeam != 0 ? $"{TeamColors.NameOf(winnerTeam)} WINS!" : $"{_feed.LabelOf(match.Winner)} WINS!";
                        _centerSub = rules.IsMissions
                            ? (match.Winner >= 0 ? Loc.T($"FIRST TO {rules.MissionTargetPoints} POINTS", $"{rules.MissionTargetPoints}ポイント先取") : "TIME UP")
                            : match.Winner >= 0 ? Loc.T("REACHED THE BANK IN OVERTIME", "アディショナルタイムに拠点へ到達") : "TIME UP";
                        _centerColor = match.Winner >= 0 ? _feed.ColorOf(match.Winner) : new Color(1f, 0.85f, 0.3f);
                        _centerAge = Time.time - _finishAt;
                        _centerSeconds = _finishSeconds;
                    }
                    else if (instant == null || !instant.HoldsResults)
                    {
                        // ハイライト（docs/23 T10-11）を見せ終わってから結果。
                        ShowingResults = true;
                        CharacterState[] finalStates = States();
                        Ranking = MatchResults.Rank(finalStates, match.Winner, rules);
                        // 称号（U-3）: 成績と撃破の数だけから決まる（全員の画面で同じ）。
                        Awards = MatchAwards.Decide(StatsArray(), finalStates);
                        if (!wasShowing)
                        {
                            Results.Open(_feed, finalStates, Ranking);
                            PlayResultSounds(rules);
                        }
                    }
                    if (CenterText.Length > 0)
                    {
                        // 決着の札の間は、試合中の表示を消す（刃が画面を覆うときに、上に残らないように）。
                        reveal = 1f - Mathf.Clamp01(_centerAge / DecisionAct.Impact);
                    }
                    break;
            }
            _lastPhase = phase;
            HudFade.SetReveal(reveal);
            HudFade.SetWorldLabels(_finishAt < 0f || (CenterText.Length == 0 && !ShowingResults));
            if (_introTime >= MatchIntroTimeline.AerialEnd || RoundCall.Length > 0 || CenterText.Length > 0)
            {
                _acts.Draw(_paint);
            }
            if (ShowsCall && RoundCallAct.TryGetCover(ActLayer.ScreenWidth, CallTime, _marks, _ready, out float callMiddle, out Vector2 callHalf, out float callTilt))
            {
                // 合図の文字に、番号の札・所持コイン・照準の距離が重ならないように。
                float unit = Screen.height / ShapeGraphic.Height;
                HudFade.CoverLabels(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f - callMiddle * unit), callHalf.x * unit,
                    (callHalf.y + 14f) * unit, callTilt);
            }
            if (_finishAt < 0f && CenterText.Length > 0 && DecisionAct.TryGetOvertimeBand(_centerAge, _centerSeconds, out float overtimeHalf))
            {
                // 「OVERTIME」の帯と、その下の説明の札にも（札の右には所持コインが並ぶので、横は広めに）。
                float unit = Screen.height / ShapeGraphic.Height;
                HudFade.CoverLabels(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f - DecisionAct.Middle * unit), Screen.width, (overtimeHalf + 14f) * unit);
                if (_caption.width > 0f)
                {
                    HudFade.CoverLabels(_caption.center, _caption.width * 0.5f + 90f, _caption.height * 0.5f + 16f);
                }
            }
        }

        // 決着の札を出し始める（1 回だけ）。
        private void StartFinish()
        {
            if (_finishAt < 0f)
            {
                _finishAt = Time.time;
                // 2 枚の刃がぶつかる瞬間に鳴らす。
                _audio?.PlayIn(SoundId.Finish, DecisionAct.Impact);
            }
        }

        private void ShowTimeAttackClear(MatchRules rules, in MatchState match, int tick)
        {
            CenterText = "CLEAR!";
            _centerSub = Airerage.Runtime.Profile.TimeAttackRecord.Format(TimeAttackRules.ElapsedTicks(rules, match, tick));
            _centerColor = new Color(1f, 0.85f, 0.3f);
            _centerAge = Time.time - _finishAt;
            _centerSeconds = _finishSeconds;
        }

        // 結果の札が着く瞬間に、音の山を合わせる（ResultAct の時刻。タイムアタックの結果は TimeAttackHud）。
        private void PlayResultSounds(MatchRules rules)
        {
            if (_audio == null || rules.IsTimeAttack)
            {
                return;
            }
            // 風と、札が滑り込む音は、山が音の頭から少し後にある（tools/audio/sounds の値）。
            const float WhooshPeak = 0.108f;
            const float RowPeak = 0.115f;
            _audio.PlayIn(SoundId.UiWhoosh, ResultAct.Covered - WhooshPeak, 0.8f);
            _audio.PlayIn(SoundId.ResultSlam, ResultAct.Impact);
            for (int i = 0; i < Results.RowCount; i++)
            {
                _audio.PlayIn(SoundId.ResultRow, ResultAct.RowAt(i) - RowPeak);
            }
            int stamps = 0;
            foreach (MatchAward[] awards in Awards)
            {
                stamps += Mathf.Min(awards.Length, MatchAwards.MaxPerPlayer);
            }
            for (int n = 0; n < stamps; n++)
            {
                _audio.PlayIn(SoundId.ResultStamp, Results.StampAt(n), n < 4 ? 1f : 0.7f);
            }
        }

        // ラウンドコールの時刻（曲の拍で決める）と、音の予約。曲がまだ鳴っていなければ、始まりに小節の頭が来るように鳴らし始める。
        private void UpdateCall(MatchRules rules)
        {
            _before = MatchIntroTimeline.DesignSeconds - _introTime;
            // 演出の基準の 1 秒が、実際の何秒か（短いカウントダウンでは縮む。タイムアタックのやり直しは等速）。
            float real = rules.IsTimeAttack ? 1f : Mathf.Min(1f, rules.CountdownTicks / (MatchIntroTimeline.DesignSeconds * SimTime.TicksPerSecond));
            float left = _before * real;
            AlignMusic(left);
            _music = _music != null ? _music : MusicClock.Find();
            if (_introTime < MatchIntroTimeline.AerialEnd)
            {
                // 呼び出しが始まった後は変えない。
                _marks = MatchIntroTimeline.DefaultMarks;
                _ready = MatchIntroTimeline.DefaultReady;
                if (_music.Playing && real >= 1f)
                {
                    MatchIntroTimeline.CallTimes(_music.BeatSeconds, out _marks, out _ready);
                }
            }
            Schedule(SoundReady, left - _marks * real, SoundId.CallMarks);
            Schedule(SoundSet, left - _ready * real, SoundId.CallReady);
            Schedule(SoundRise, left - RiseSeconds, SoundId.CallRise);
            Schedule(SoundGo, left, SoundId.CallGo);
        }

        // 音を、seconds 秒後に聞こえるように予約する（1 試合に 1 回。過ぎていたら鳴らさない）。
        private void Schedule(int flag, float seconds, SoundId id)
        {
            if (seconds > ScheduleAhead || (_introSounds & flag) != 0)
            {
                return;
            }
            _introSounds |= flag;
            if (_audio != null && seconds > -0.1f)
            {
                _audio.PlayIn(id, Mathf.Max(0f, seconds));
            }
        }

        // 始まりまで left 秒。ゲートが開き始めたら（なければすぐに）、始まりに合わせて曲を鳴らし始める。
        private void AlignMusic(float left)
        {
            if (_audio == null || _musicAligned)
            {
                return;
            }
            if (!_audio.MusicHeld && left < ShortestAlignedStart)
            {
                // すぐに始まるやり直しでは、鳴っている曲をそのまま続ける。
                _musicAligned = true;
                return;
            }
            _curtain = _curtain != null ? _curtain : FindFirstObjectByType<ScreenCurtain>();
            if (_curtain != null && _curtain.Showing && _curtain.OpenProgressSeconds <= 0f)
            {
                return;
            }
            _musicAligned = true;
            _audio.StartMusicFor(left);
        }

        private void ReleaseMusic()
        {
            if (_audio != null && _audio.MusicHeld)
            {
                _audio.ReleaseMusic();
            }
        }

        // 合図（ON YOUR MARKS → GET READY…… → ROLL!）を出しているか。
        private bool ShowsCall => RoundCall.Length > 0 || (ShowingIntro && _before <= _marks + RoundCallAct.Lead);

        // 合図の時刻（ROLL! の何秒前か。始まった後は負）。
        private float CallTime => ShowingIntro ? Mathf.Max(0.0001f, _before) : -(Time.time - _goAt);

        // 図形の演出（飛び込み・ラウンドコール・OVERTIME・決着）を描く。
        private void PaintActs(ShapeBrush b, float width)
        {
            float flash = AccessibilitySettings.Current.Flash01;
            if (ShowingIntro)
            {
                IntroAct.Paint(b, width, _introTime - MatchIntroTimeline.AerialEnd, MatchIntroTimeline.Flash - MatchIntroTimeline.AerialEnd, _stageName,
                    Glowing(_stageColor), flash);
            }
            if (ShowsCall)
            {
                _callAct.Accent = Glowing(_stageColor);
                _callAct.Flash = flash;
                _callAct.Shake = AccessibilitySettings.Current.Shake01;
                _callAct.Paint(b, width, CallTime, _marks, _ready);
            }
            if (CenterText.Length == 0)
            {
                return;
            }
            _decision.Flash = flash;
            if (_overtimeAt >= 0f && _finishAt < 0f)
            {
                double beat = _music != null && _music.Playing ? _music.Beat : _centerAge * 2.0;
                _decision.PaintOvertime(b, width, _centerAge, _centerSeconds, _centerColor, beat);
            }
            else
            {
                _decision.PaintFinish(b, width, _centerAge, _centerSeconds, CenterText, _centerColor, _rules != null && _rules.IsTimeAttack);
            }
        }

        // アディショナルタイムに、拠点に着けば勝てる人（確定＋所持が、ほかの人の確定の最大以上）の名前。
        private string Challengers()
        {
            CharacterState[] states = States();
            var names = new List<string>();
            for (int i = 0; i < states.Length; i++)
            {
                if (MatchFlow.CanWinAtTheBank(states, i))
                {
                    names.Add(_feed.LabelOf(i));
                }
            }
            return string.Join("  ", names);
        }

        // タイムアタック（M-4）のタイマー: 始まってからの時間（分:秒.百分の一）。クリアしたらクリアの時間で止まる。
        private void UpdateTimeAttackTimer(MatchRules rules, in MatchState match, int tick)
        {
            TimerLabel = "TIME";
            TimerDigits = Airerage.Runtime.Profile.TimeAttackRecord.Format(TimeAttackRules.ElapsedTicks(rules, match, tick));
            TimerText = TimerDigits;
        }

        // ミッションサバイバル（M-10）のタイマー: ミッションが出ている間は残りの秒（残り 3 秒から 1 秒ごとに短い音）、
        // 判定してから次のミッションまでは「NEXT」と次までの秒。
        private void UpdateMissionTimer(in MatchState match, int tick)
        {
            if (MissionRules.IsRunning(match))
            {
                int seconds = Seconds(MissionRules.TicksLeft(match, tick));
                TimerLabel = "MISSION";
                TimerDigits = seconds.ToString();
                TimerText = TimerDigits;
                if (seconds <= MissionWarningSeconds && seconds > 0 && seconds != _lastWarningSecond)
                {
                    _lastWarningSecond = seconds;
                    CountdownTicksPlayed++;
                    Play(SoundId.CountdownTick);
                }
                return;
            }
            if (match.MissionJudged)
            {
                TimerLabel = "NEXT";
                TimerDigits = Seconds(Mathf.Max(0, match.MissionNextTick - tick)).ToString();
                TimerText = TimerDigits;
                _lastWarningSecond = -1;
            }
        }

        // ミッションの残りを目立たせる秒数（ミッションは 5〜10 秒と短いので、試合の残り 10 秒より短く）。
        private const int MissionWarningSeconds = 3;

        // 基準の秒 t までに、滑り込み始めた札の数。
        private static int PlatesStartedAt(float t)
        {
            if (t < MatchIntroTimeline.PlatesStart)
            {
                return 0;
            }
            return 1 + Mathf.FloorToInt((t - MatchIntroTimeline.PlatesStart) / MatchIntroTimeline.PlateInterval);
        }

        // 演出の区切り at を過ぎたら、1 試合に 1 回だけ音を鳴らす。
        private void PlayOnce(int flag, float at, SoundId id)
        {
            if (_introTime >= at && (_introSounds & flag) == 0)
            {
                _introSounds |= flag;
                Play(id);
            }
        }

        // 上の帯に出すステージの名前と色（ゲームの流れの行き先。検証用のシーンはシーンの名前）。
        private void FindStage()
        {
            var flow = FindFirstObjectByType<Airerage.Runtime.Flow.GameFlow>();
            // CurrentStage は読み込みが済んでから入るので、試合のシーンが動き出したときには行き先（TargetStage）を見る（GameAudio と同じ）。
            Airerage.Runtime.Flow.StageDefinition stage = flow != null ? (flow.TargetStage != null ? flow.TargetStage : flow.CurrentStage) : null;
            if (stage != null)
            {
                _stageName = stage.DisplayName;
                _stageNameJa = stage.NameJa;
                _stageColor = stage.Color;
                return;
            }
            _stageName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Replace("Stage_", string.Empty).ToUpperInvariant();
            _stageNameJa = string.Empty;
        }

        private PlayerStats[] StatsArray()
        {
            int count = _feed != null ? _feed.CharacterCount : 0;
            var stats = new PlayerStats[count];
            for (int i = 0; i < count; i++)
            {
                stats[i] = _feed.StatsOf(i);
            }
            return stats;
        }

        private CharacterState[] States()
        {
            var states = new CharacterState[_feed.CharacterCount];
            for (int i = 0; i < states.Length; i++)
            {
                states[i] = _feed.GetState(i);
            }
            return states;
        }

        private void Play(SoundId id)
        {
            if (_audio != null)
            {
                _audio.Play(id);
            }
        }

        // 残りのティックを、切り上げた秒にする（残り時間の表示）。
        private static int Seconds(int ticks)
        {
            return (ticks + SimTime.TicksPerSecond - 1) / SimTime.TicksPerSecond;
        }

        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        private void OnGUI()
        {
            if (_timer == null)
            {
                _timer = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
                _plate = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
                _small = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
            }
            Color previous = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            if (ShowingIntro)
            {
                DrawIntro(_introTime);
            }
            GUI.matrix = matrix;
            if (TimerText.Length > 0 && !ShowingResults)
            {
                DrawTimer();
            }
            if (CenterText.Length > 0)
            {
                DrawDecisionText(matrix);
            }
            if (ShowingResults && (_rules == null || !_rules.IsTimeAttack))
            {
                DrawResults();
            }
            GUI.color = previous;
        }

        /// <summary>
        /// 時間切れが近いか（残り left ティックが _warningSeconds 以下。文字を赤く脈打たせる）。時間の制限のない試合（タイムアタック・練習・
        /// 制限を外した対戦）では、いつもの白のまま（制限がないと残りはいつも 0 で、ずっと赤く脈打っていた。ユーザーの指摘、2026-12-22）。
        /// </summary>
        public bool TimerRunsOut(MatchRules rules, int left)
        {
            return rules.HasTimeLimit && left <= _warningSeconds * SimTime.TicksPerSecond;
        }

        // 上の中央の台形の札と、試合の流れのバー（TimerPlate）。その下に、アディショナルタイムに拠点に着けば勝てる人。
        private void DrawTimer()
        {
            if (_timerPlate == null)
            {
                _timerPlate = new TimerPlate();
            }
            MatchState match = _feed.Match;
            int tick = _feed.CurrentTick;
            MatchPhase phase = MatchFlow.PhaseAt(_rules, match, tick);
            int left = MatchFlow.TicksLeftAt(_rules, match, tick);
            bool warning = phase == MatchPhase.Playing && TimerRunsOut(_rules, left);
            float remaining = phase == MatchPhase.Playing && _rules.DurationTicks > 0 ? (float)left / _rules.DurationTicks : phase == MatchPhase.Overtime ? 0f : -1f;
            if (_rules.IsMissions)
            {
                // ミッションの残り（バーはミッションの制限時間に対する残り。次のミッションを待つ間はバーなし）。
                bool running = phase == MatchPhase.Playing && MissionRules.IsRunning(match);
                int missionLeft = MissionRules.TicksLeft(match, tick);
                warning = running && missionLeft <= MissionWarningSeconds * SimTime.TicksPerSecond;
                remaining = running && match.MissionLimitTicks > 0 ? (float)missionLeft / match.MissionLimitTicks : -1f;
            }
            else if (_rules.IsTimeAttack)
            {
                // タイムアタック: バーは残りのコイン（集めるほど短くなる）。
                int total = TimeAttackRules.TotalSpots(_feed.CoinSpawns);
                remaining = total > 0 ? 1f - (float)TimeAttackRules.CollectedSpots(_feed.Coins, _feed.CoinSpawns) / total : -1f;
            }
            Color color = phase == MatchPhase.Overtime ? new Color(1f, 0.6f, 0.15f) : warning ? new Color(1f, 0.35f, 0.3f) : Color.white;
            // 残り 10 秒は、数字が替わった瞬間に大きく跳ねて、すぐ戻る。
            int counted = _rules.IsMissions ? MissionRules.TicksLeft(match, tick) : left;
            float sinceSecond = Seconds(counted) - counted / (float)SimTime.TicksPerSecond;
            float scale = warning ? 1f + 0.3f * Mathf.Exp(-7f * sinceSecond) : 1f;
            TimerPlate.Timeline timeline = TimerPlate.TimelineOf(_rules, tick, _bankMoves);
            // オプションの HUD SIZE で、上の真ん中を軸に大きくする（タイマーの右の告知 NoticeHud も同じ軸。HudScale。docs/23 6.4）。
            Matrix4x4 matrix = HudScale.Begin(new Vector2(Screen.width * 0.5f, 0f));
            // キャラクターと重なったら、タイマーと流れのバーを透かす（HudOcclusion）。
            float wide = Mathf.Max(TimerPlate.Width, TimerPlate.TimelineWidth);
            var area = new Rect(Screen.width * 0.5f - wide * 0.5f, 0f, wide, TimerPlate.Height + 22f);
            Rect timerArea = HudScale.ToScreen(area);
            EdgeGuideLayer.KeepClear(this, 0, timerArea);
            HudFade.Begin(_occlusion.AlphaFor(this, 0, timerArea));
            float bottom = _timerPlate.Draw(Screen.width * 0.5f, TimerLabel, TimerDigits, color, remaining, scale, timeline);
            HudFade.End();
            if (ChallengersText.Length > 0)
            {
                Shadowed(new Rect(Screen.width * 0.5f - 300f, bottom + 4f, 600f, 30f), $"BANK = WIN:  {ChallengersText}", _small, new Color(1f, 0.85f, 0.4f));
            }
            GUI.matrix = matrix;
        }

        // 始まる前の演出（基準の秒 t。MatchIntroTimeline）: シネマスコープの帯、上の帯のステージの名前、下の帯のプレイヤーの札、集中線、
        // 突進の終わりの白い光。帯はゲートが開いたときから付いていて、白い光で上下へ外れる。
        private void DrawIntro(float t)
        {
            EnsureIntroStyles();
            Matrix4x4 baseMatrix = GUI.matrix;
            float width = Screen.width;
            float height = Screen.height;
            float bar = height * 0.13f;
            // 帯は、突進の終わりの白い光（IntroAct）の中で一度に外れる。光を弱める設定では、上下へ滑って外れる。
            float off = AccessibilitySettings.Current.Flash01 > 0.5f ? (t >= MatchIntroTimeline.Flash ? 1f : 0f) : Ease((t - MatchIntroTimeline.Flash) / 0.28f);
            float labelsOut = Ease((t - MatchIntroTimeline.LabelsOut) / 0.3f);

            // 突進の集中線・通り過ぎる名前・弾ける輪は、図形の演出（IntroAct。PaintActs）。
            // 上下の黒い帯。
            float barShift = off * bar * 1.4f;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, -barShift, width, bar), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, height - bar + barShift, width, bar), Texture2D.whiteTexture);
            // 帯の内側の縁にステージの色の細い線。
            Color edge = _stageColor;
            edge.a = 1f - off;
            GUI.color = edge;
            GUI.DrawTexture(new Rect(0f, bar - 3f - barShift, width, 3f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, height - bar + barShift, width, 3f), Texture2D.whiteTexture);

            // 上の帯: ステージの名前（左から滑り込み、去るときは上へ）。
            float nameIn = Ease((t - MatchIntroTimeline.NameIn) / 0.45f);
            if (nameIn > 0f && labelsOut < 1f)
            {
                float x = Mathf.Lerp(-width * 0.5f, height * 0.06f, nameIn);
                float y = bar * 0.12f - labelsOut * bar - barShift;
                float alpha = 1f - labelsOut;
                // ステージの色の菱形の印。
                GUI.matrix *= HudScale.Around(new Vector2(x + bar * 0.12f, y + bar * 0.34f), 1f, 45f);
                GUI.color = new Color(_stageColor.r, _stageColor.g, _stageColor.b, alpha);
                GUI.DrawTexture(new Rect(x + bar * 0.04f, y + bar * 0.26f, bar * 0.16f, bar * 0.16f), Texture2D.whiteTexture);
                GUI.matrix = baseMatrix;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GameFonts.Label(new Rect(x + bar * 0.32f, y, width, bar * 0.6f), _stageName, _stageTitle);
                if (_stageNameJa.Length > 0)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.8f * alpha);
                    GameFonts.Label(new Rect(x + bar * 0.34f, y + bar * 0.56f, width, bar * 0.3f), _stageNameJa, _stageSub);
                }
            }

            // 上の帯の右: Loading のゲージ（グリッチ。100% で Complete を 2 回点滅。去るときは名前と一緒に上へ）。
            DrawLoading(t, width - height * 0.06f, bar * 0.2f - labelsOut * bar - barShift, bar, 1f - labelsOut);

            // 下の帯: プレイヤーの札（右から順に滑り込み、去るときは下へ）。
            int count = _feed.CharacterCount;
            if (count > 0 && labelsOut < 1f)
            {
                float gap = 14f;
                float plateHeight = bar * 0.62f;
                float plateWidth = Mathf.Min(340f, (width - 80f - gap * (count - 1)) / count);
                float total = plateWidth * count + gap * (count - 1);
                float left = (width - total) * 0.5f;
                float y = height - bar + (bar - plateHeight) * 0.5f + labelsOut * bar + barShift;
                for (int i = 0; i < count; i++)
                {
                    float k = Ease((t - (MatchIntroTimeline.PlatesStart + i * MatchIntroTimeline.PlateInterval)) / MatchIntroTimeline.PlateSlide);
                    if (k <= 0f)
                    {
                        continue;
                    }
                    float target = left + i * (plateWidth + gap);
                    float x = Mathf.Lerp(width + 40f + i * 60f, target, k);
                    CharacterConfigAsset character = _feed.CharacterOf(i);
                    DrawPlate(new Rect(x, y, plateWidth, plateHeight), _feed.ColorOf(i), _feed.LabelOf(i),
                        character != null ? character.DisplayName : string.Empty, 1f - labelsOut, baseMatrix,
                        Airerage.Runtime.Profile.PlayerCards.Of(_feed, i));
                }
            }

            GUI.matrix = baseMatrix;
        }

        // 斜めの札（裏の札つき。メニューの札と同じ形）: プレイヤーの色の面に、名前とキャラクターの名前。プレイヤーの札（L-2。docs/23 6.27）が
        // あれば、面に模様を薄く重ね、札の左上に称号の小さな札を出す。
        private void DrawPlate(Rect rect, Color color, string label, string sub, float alpha, Matrix4x4 baseMatrix,
            Airerage.Runtime.Profile.PlayerCard card = default)
        {
            // 横へずらす斜め（下ほど左へ）。札の真ん中を中心に。
            Matrix4x4 shear = Matrix4x4.identity;
            shear.m01 = -0.32f;
            Vector3 center = rect.center;
            GUI.matrix = baseMatrix * Matrix4x4.Translate(center) * shear * Matrix4x4.Translate(-center);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 5f, rect.width, rect.height), Texture2D.whiteTexture);
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            if (card.Pattern != 0)
            {
                // 模様は札の色の上で読めるように、模様の地の色（暗い色）で重ねる。
                Airerage.Runtime.Profile.PatternDef pattern = card.PatternDef;
                CardPatterns.DrawTiled(rect, pattern.Shape, CardPatterns.ToColor(pattern.Base, 0.32f * alpha), rect.height * 0.16f);
            }
            GUI.color = new Color(1f, 1f, 1f, 0.9f * alpha);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 3f, rect.width, 3f), Texture2D.whiteTexture);
            string title = card.Title != 0
                ? Airerage.Runtime.Profile.CardCatalog.TitleText(card.TitleDef, Airerage.Runtime.Settings.Loc.Japanese)
                : string.Empty;
            if (title.Length > 0)
            {
                // 称号の小さな札（黒い面に白い文字。札の左上から上へはみ出す）。
                bool japanese = Airerage.Runtime.Settings.Loc.Japanese;
                GUIStyle style = _plateTitle;
                style.font = GameFonts.For(FontStyle.Bold, japanese);
                float tagHeight = rect.height * 0.34f;
                float tagWidth = Mathf.Min(rect.width * 0.9f, GameFonts.CalcSize(style, new GUIContent(title)).x + tagHeight * 1.2f);
                var tag = new Rect(rect.x + rect.height * 0.25f, rect.y - tagHeight * 0.62f, tagWidth, tagHeight);
                GUI.color = new Color(0.05f, 0.06f, 0.09f, 0.92f * alpha);
                GUI.DrawTexture(tag, Texture2D.whiteTexture);
                GUI.color = new Color(color.r, color.g, color.b, alpha);
                GUI.DrawTexture(new Rect(tag.x, tag.y, 3f, tag.height), Texture2D.whiteTexture);
                GUI.matrix = baseMatrix;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GameFonts.Label(tag, title, style);
            }
            GUI.matrix = baseMatrix;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GameFonts.Label(new Rect(rect.x, rect.y + rect.height * 0.04f, rect.width, rect.height * 0.62f), label, _plateName);
            if (sub.Length > 0)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.85f * alpha);
                GameFonts.Label(new Rect(rect.x, rect.y + rect.height * 0.6f, rect.width, rect.height * 0.36f), sub, _plateSub);
            }
        }

        /// <summary>縁を光らせる色: ステージの色を明るく鮮やかに（暗い色のステージでも沈まないように。テスト用に公開）。
        /// 2026-11-26 の要望（縁をもっと鮮やかに）で、白へ寄せるのをやめ、彩度を上げた。</summary>
        public static Color Glowing(Color stage)
        {
            Color.RGBToHSV(stage, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Clamp(s * 1.15f + 0.12f, 0.55f, 1f), 1f);
        }

        // 決着と OVERTIME の文字のうち、図形で描けない分（字の形のない名前と、下の説明の札）。
        private void DrawDecisionText(Matrix4x4 baseMatrix)
        {
            EnsureIntroStyles();
            float unit = Screen.height / ShapeGraphic.Height;
            float middle = Screen.height * 0.5f - DecisionAct.Middle * unit;
            bool overtime = _overtimeAt >= 0f && _finishAt < 0f;
            if (!overtime && !DecisionAct.CanDraw(CenterText))
            {
                float land = UiEase.Expo(UiEase.Span(_centerAge, DecisionAct.Impact, 0.22f));
                float alpha = DecisionAct.Hold(_centerAge, _centerSeconds);
                if (alpha > 0f)
                {
                    var rect = new Rect(0f, middle - 110f * unit, Screen.width, 220f * unit);
                    float width = GameFonts.CalcSize(_winner, new GUIContent(CenterText)).x;
                    float scale = Mathf.Lerp(1.8f, 1f, land) * Mathf.Min(1f, Screen.width * 0.8f / Mathf.Max(1f, width));
                    GUI.matrix *= HudScale.Around(new Vector2(Screen.width * 0.5f, middle), scale);
                    float shift = 9f * unit;
                    GUI.color = new Color(0.02f, 0.03f, 0.05f, alpha);
                    GameFonts.Label(new Rect(rect.x + shift, rect.y + shift, rect.width, rect.height), CenterText, _winner);
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    GameFonts.Label(rect, CenterText, _winner);
                    GUI.matrix = baseMatrix;
                }
            }
            _caption = default;
            if (string.IsNullOrEmpty(_centerSub))
            {
                return;
            }
            // 説明の札（帯の下の辺から、少し遅れて滑り出る）。
            float from = overtime ? DecisionAct.SecondHit : DecisionAct.Impact;
            float show = UiEase.Expo(UiEase.Span(_centerAge, from + 0.12f, 0.3f)) * (1f - UiEase.InQuint(UiEase.Span(_centerAge, _centerSeconds - 0.34f, 0.18f)));
            if (show <= 0f)
            {
                return;
            }
            float height = 52f * unit;
            var at = new Vector2(Screen.width * 0.5f + 60f * unit * (1f - show), middle + 165f * unit + 14f * unit + height * 0.5f);
            float drawn = SlantLabel.Draw(at, 0.5f, height, _centerSub, _winnerSub, _centerColor, show);
            _caption = new Rect(at.x - drawn * 0.5f, at.y - height * 0.5f, drawn, height);
        }

        // 上の帯の右の Loading（2026-11-18 の要望）: 「Loading……  37%」とゲージを右寄せで。数は少し止まっては跳び、跳んだ直後とときどき
        // グリッチ（赤と水色のずれ・横にずれる切れ目・ノイズの小さな四角）。100% で「Complete」に替わり、2 回点滅する（ゲージは満ちたまま光る）。
        private void DrawLoading(float t, float right, float top, float bar, float alpha)
        {
            float from = MatchIntroTimeline.LoadingStart - 0.15f;
            if (t < from || alpha <= 0f)
            {
                return;
            }
            alpha *= Mathf.Clamp01((t - from) / 0.15f);
            int percent = MatchIntroTimeline.LoadingPercent(t);
            bool complete = t >= MatchIntroTimeline.LoadingEnd;
            int bucket = Mathf.FloorToInt(t * 24f);
            bool glitch = MatchIntroTimeline.LoadingJumped(t) || Noise(bucket, 7) < 0.1f;
            float textHeight = bar * 0.36f;
            var textRect = new Rect(right - Screen.width * 0.5f, top, Screen.width * 0.5f, textHeight);
            string text = complete ? (MatchIntroTimeline.CompleteVisible(t) ? "Complete" : string.Empty) : $"Loading……  {percent}%";
            Color main = complete ? Color.Lerp(_stageColor, Color.white, 0.45f) : Color.white;
            if (text.Length > 0)
            {
                DrawGlitchText(textRect, text, main, alpha, glitch && !complete || (complete && t < MatchIntroTimeline.LoadingEnd + 0.08f), bucket);
            }
            float gaugeWidth = Mathf.Min(Screen.width * 0.24f, bar * 3.4f);
            float gaugeHeight = Mathf.Max(5f, bar * 0.07f);
            var track = new Rect(right - gaugeWidth, top + textHeight + bar * 0.05f, gaugeWidth, gaugeHeight);
            GUI.color = new Color(1f, 1f, 1f, 0.18f * alpha);
            GUI.DrawTexture(track, Texture2D.whiteTexture);
            float fill = percent / 100f;
            float jitter = glitch ? (Noise(bucket, 3) - 0.5f) * bar * 0.12f : 0f;
            GUI.color = new Color(_stageColor.r, _stageColor.g, _stageColor.b, alpha);
            GUI.DrawTexture(new Rect(track.x + jitter, track.y, track.width * fill, track.height), Texture2D.whiteTexture);
            if (fill > 0f)
            {
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(new Rect(track.x + track.width * fill - 3f + jitter, track.y - 2f, 3f, track.height + 4f), Texture2D.whiteTexture);
            }
            if (complete)
            {
                // 満ちたゲージが Complete と一緒に光る。
                GUI.color = new Color(1f, 1f, 1f, (MatchIntroTimeline.CompleteVisible(t) ? 0.55f : 0.1f) * alpha);
                GUI.DrawTexture(track, Texture2D.whiteTexture);
            }
            if (glitch)
            {
                // ノイズの小さな四角（文字とゲージのまわり）。
                for (int i = 0; i < 6; i++)
                {
                    float w = Mathf.Lerp(4f, bar * 0.6f, Noise(bucket, 20 + i));
                    float h = Mathf.Lerp(2f, bar * 0.05f, Noise(bucket, 40 + i));
                    float x = right - gaugeWidth * 1.15f + Noise(bucket, 60 + i) * gaugeWidth * 1.15f;
                    float y = top + Noise(bucket, 80 + i) * (track.yMax - top);
                    float pick = Noise(bucket, 100 + i);
                    Color c = pick < 0.33f ? new Color(1f, 0.15f, 0.4f) : pick < 0.66f ? new Color(0.1f, 0.95f, 1f) : Color.white;
                    GUI.color = new Color(c.r, c.g, c.b, 0.6f * alpha);
                    GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
                }
            }
        }

        // グリッチの文字: 赤と水色を左右にずらして重ね、文字を横に 3 つに切ってそれぞれ横へずらす。glitch でなければふつうに描く。
        private void DrawGlitchText(Rect rect, string text, Color color, float alpha, bool glitch, int bucket)
        {
            if (!glitch)
            {
                GUI.color = new Color(color.r, color.g, color.b, alpha);
                GameFonts.Label(rect, text, _loading);
                return;
            }
            float split = Mathf.Max(2f, rect.height * 0.07f);
            GUI.color = new Color(1f, 0.15f, 0.4f, 0.75f * alpha);
            GameFonts.Label(new Rect(rect.x + split, rect.y, rect.width, rect.height), text, _loading);
            GUI.color = new Color(0.1f, 0.95f, 1f, 0.75f * alpha);
            GameFonts.Label(new Rect(rect.x - split, rect.y, rect.width, rect.height), text, _loading);
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            const int slices = 3;
            for (int i = 0; i < slices; i++)
            {
                float y0 = rect.height * i / slices;
                float dx = (Noise(bucket, 10 + i) - 0.5f) * rect.height * 0.7f;
                GUI.BeginGroup(new Rect(rect.x, rect.y + y0, rect.width, rect.height / slices + 1f));
                GameFonts.Label(new Rect(dx, -y0, rect.width, rect.height), text, _loading);
                GUI.EndGroup();
            }
        }

        // 0〜1 の決まった乱れ（表示だけ。グリッチの形）。
        private static float Noise(int a, int b)
        {
            return Mathf.Repeat(Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f, 1f);
        }

        private void EnsureIntroStyles()
        {
            int h = Screen.height;
            if (_stageTitle != null && _stageTitle.fontSize == Mathf.RoundToInt(h * 0.058f))
            {
                return;
            }
            // 文字そのものの色は白にする（既定のラベルの色は灰色で、GUI.color と掛け合わさって文字の中が灰色になっていた。2026-11-26 の指摘）。
            // 大きく拡大して入る文字もあるので、枠からはみ出しても切らない（Overflow・折り返しなし）。
            _winner = Plain(new GUIStyle(GUI.skin.label) { font = GameFonts.LatinBlack, fontSize = Mathf.RoundToInt(h * 0.12f), alignment = TextAnchor.MiddleCenter });
            _winnerSub = Plain(new GUIStyle(GUI.skin.label) { font = GameFonts.For(FontStyle.Bold, Loc.Japanese), fontSize = Mathf.RoundToInt(h * 0.024f), alignment = TextAnchor.MiddleCenter });
            _stageTitle = Plain(new GUIStyle(GUI.skin.label) { font = GameFonts.LatinBlack, fontSize = Mathf.RoundToInt(h * 0.058f), alignment = TextAnchor.MiddleLeft });
            _stageSub = Plain(new GUIStyle(GUI.skin.label) { font = GameFonts.JapaneseBold, fontSize = Mathf.RoundToInt(h * 0.024f), alignment = TextAnchor.UpperLeft });
            _plateName = Plain(new GUIStyle(GUI.skin.label) { font = GameFonts.LatinBlack, fontSize = Mathf.RoundToInt(h * 0.03f), alignment = TextAnchor.MiddleCenter });
            _plateSub = Plain(new GUIStyle(GUI.skin.label) { font = GameFonts.LatinBold, fontSize = Mathf.RoundToInt(h * 0.016f), alignment = TextAnchor.MiddleCenter });
            _plateTitle = Plain(new GUIStyle(GUI.skin.label) { font = GameFonts.LatinBold, fontSize = Mathf.RoundToInt(h * 0.0135f), alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow });
            _loading = Plain(new GUIStyle(GUI.skin.label) { font = GameFonts.LatinBold, fontSize = Mathf.RoundToInt(h * 0.026f), alignment = TextAnchor.MiddleRight });
        }

        // 演出の文字の共通の設定: 色は白（GUI.color で塗る）、枠で切らない、折り返さない。
        private static GUIStyle Plain(GUIStyle style)
        {
            style.normal.textColor = Color.white;
            style.clipping = TextClipping.Overflow;
            style.wordWrap = false;
            return style;
        }

        // 結果（2 ページ。ResultsView）と、検証用のシーンだけのボタン（ふだんは結果のメニュー ResultsMenu）。
        private void DrawResults()
        {
            if (Results.Draw(_feed, _rules, States(), Ranking, Awards))
            {
                UiSounds.Find()?.Play(SoundId.UiMove);
            }
            if (_matchControls == null)
            {
                return;
            }
            GUI.color = Color.white;
            var restart = new Rect(Screen.width * 0.5f - 240f, Screen.height - 56f, 220f, 40f);
            var quit = new Rect(Screen.width * 0.5f + 20f, Screen.height - 56f, 220f, 40f);
            GUI.enabled = _matchControls.CanRestart;
            if (GUI.Button(restart, _matchControls.CanRestart ? "Restart" : Loc.T("Waiting for the host", "ホストを待っています")))
            {
                UiSounds.Find().Play(SoundId.UiConfirm);
                _matchControls.Restart();
            }
            GUI.enabled = true;
            if (GUI.Button(quit, "Quit"))
            {
                UiSounds.Find().Play(SoundId.UiConfirm);
                _matchControls.Quit();
            }
        }

        private static void Shadowed(Rect rect, string text, GUIStyle style, Color color)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GameFonts.Label(new Rect(rect.x + 3f, rect.y + 3f, rect.width, rect.height), text, style);
            GUI.color = color;
            GameFonts.Label(rect, text, style);
        }
    }
}
