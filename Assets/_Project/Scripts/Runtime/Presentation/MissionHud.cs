using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// ミッションサバイバル（M-10。docs/23 T10-7）の表示。状態を読むだけで、書き換えない（MissionRules が決めた結果を見せる）。
    /// - ミッションが出た瞬間: 画面を横切る帯（BannerStrip）に、ミッションの文を大きく（メイド イン ワリオの「指示を一言で大きく出す」の考え）。
    ///   帯は約 1.6 秒で去り、その後はタイマー（MatchHud の TimerPlate。「MISSION」と残りの秒）の下の札に小さく残る。
    /// - 札: ミッションの文、ラウンドと何問目か、自分の進み具合（「2 / 3」、終わり方のミッションは今の状態の OK / NG）。
    ///   その下に全員の札（だれがクリアしたか・失敗したか・脱落しているか。Fall Guys の「残りの人数」の考えで、見ている人にも分かる）。
    /// - 自分の結果は、決まった瞬間に画面の真ん中の少し上へ大きく（CLEAR! / FAILED。メイド イン ワリオの即時の手ごたえ）。
    /// - 判定: 脱落した人の名前（OUT）、全員が失敗したら「全員失敗 —— 脱落なし」、最後の 1 人（1 チーム）が決まったら帯に「+1 POINT」。
    /// - 脱落している間は、カメラがステージ全体を見せる（CameraZoom.SetSpectatorOverview。Fall Guys で、脱落した人が観戦の相手を
    ///   毎回選び直すのが不評だった点から、自動で全体を見せる）。
    /// </summary>
    public sealed class MissionHud : MonoBehaviour
    {
        [Tooltip("状態を読む相手（SimulationRunner・LocalMatchRunner・OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("音（なくてもよい）")]
        [SerializeField] private GameAudio _audio;
        [Tooltip("ミッションが出たときの帯を出す秒数")]
        [SerializeField] private float _announceSeconds = 1.6f;
        [Tooltip("「+1 POINT」の帯を出す秒数")]
        [SerializeField] private float _pointSeconds = 2f;
        [Tooltip("自分の CLEAR! / FAILED / OUT を大きく出す秒数")]
        [SerializeField] private float _feedbackSeconds = 1.1f;
        [Tooltip("脱落して全体を見せるときの、ステージの範囲の外の余白（m）")]
        [SerializeField] private float _overviewMargin = 4f;

        // 色（ミッションの種類ごと。達成 = 水色、回避 = 橙、終わり方 = 紫）。
        private static readonly Color AchieveColor = new Color(0.35f, 0.9f, 1f);
        private static readonly Color AvoidColor = new Color(1f, 0.62f, 0.22f);
        private static readonly Color EndStateColor = new Color(0.78f, 0.55f, 1f);
        private static readonly Color ClearColor = new Color(0.4f, 1f, 0.5f);
        private static readonly Color FailColor = new Color(1f, 0.35f, 0.32f);
        private static readonly Color OutColor = new Color(0.55f, 0.55f, 0.6f);

        private ISimulationFeed _feed;
        private ILocalAimSource _aim;
        private CameraZoom _zoom;
        private Camera _camera;
        private MatchRules _rules;
        private readonly BannerStrip _strip = new BannerStrip();
        private int _serial = -1;
        private int _judgedSerial = -1;
        private MissionResult _localResult;
        private int _localIndex = -1;
        private bool _localOut;
        private float _announceAt = float.NegativeInfinity;
        private bool _announced = true;
        private float _pointAt = float.NegativeInfinity;
        private float _feedbackAt = float.NegativeInfinity;
        private string _feedbackText = string.Empty;
        private Color _feedbackColor = Color.white;
        private string _pointTitle = string.Empty;
        private string _pointSub = string.Empty;
        private Color _pointColor = Color.white;
        private readonly List<int> _outThisTime = new List<int>();
        private bool _spectating;
        private GUIStyle _missionStyle;
        private GUIStyle _subStyle;
        private GUIStyle _statusStyle;
        private GUIStyle _chipStyle;
        private readonly VerdictAct _verdict = new VerdictAct();
        private ActLayer _verdictLayer;
        private System.Action<ShapeBrush, float> _paintVerdict;
        private GUIStyle _feedbackSubStyle;

        /// <summary>今出しているミッションの文（ミッションがなければ空。テスト用）。</summary>
        public string MissionText { get; private set; } = string.Empty;

        /// <summary>判定の結果の行（「OUT: P2」「ALL CLEAR!」など。判定の後だけ。テスト用）。</summary>
        public string JudgementText { get; private set; } = string.Empty;

        /// <summary>自分の結果を大きく出している文（CLEAR! / FAILED / OUT。テスト用）。</summary>
        public string FeedbackText => Time.time - _feedbackAt < _feedbackSeconds ? _feedbackText : string.Empty;

        /// <summary>脱落してステージ全体を見せているか（テスト用）。</summary>
        public bool Spectating => _spectating;

        /// <summary>ミッションが出た帯を出した数と、「+1 POINT」の帯を出した数（テスト用）。</summary>
        public int Announcements { get; private set; }
        public int PointBanners { get; private set; }

        /// <summary>ミッションの文（日本語の設定では日本語）。</summary>
        public static string Describe(MissionKind kind)
        {
            int n = MissionRules.SpecOf(kind).Amount;
            switch (kind)
            {
                case MissionKind.GainCoins: return Loc.T($"GAIN {n} COINS", $"コインを{n}枚獲得しろ");
                case MissionKind.AttachWire: return Loc.T($"ATTACH THE WIRE {n} TIMES", $"ワイヤーを{n}回接続しろ");
                case MissionKind.LandHit: return Loc.T("LAND A HIT", "攻撃を当てろ");
                case MissionKind.Climb: return Loc.T($"CLIMB {n}m", $"{n}m 上昇しろ");
                case MissionKind.TouchBank: return Loc.T("TOUCH THE BANK", "拠点に触れろ");
                case MissionKind.Travel: return Loc.T($"GET {n}m AWAY", $"開始地点から{n}m 離れろ");
                case MissionKind.Attack: return Loc.T($"ATTACK {n} TIMES", $"攻撃を{n}回出せ");
                case MissionKind.NoGround: return Loc.T("DON'T TOUCH THE GROUND", "地面に触れるな");
                case MissionKind.NoHit: return Loc.T("DON'T GET HIT", "攻撃を受けるな");
                case MissionKind.NoWire: return Loc.T("NO WIRE", "ワイヤー禁止");
                case MissionKind.KeepMoving: return Loc.T("KEEP MOVING", "止まるな");
                case MissionKind.EndLeft: return Loc.T("BE ON THE LEFT SIDE", "左側にいろ");
                case MissionKind.EndRight: return Loc.T("BE ON THE RIGHT SIDE", "右側にいろ");
                case MissionKind.EndAirborne: return Loc.T("BE IN THE AIR", "空中にいろ");
                default: return kind.ToString();
            }
        }

        /// <summary>ミッションの種類の補足（いつまでに・いつ決まるか）。</summary>
        public static string HintOf(MissionStyle style)
        {
            switch (style)
            {
                case MissionStyle.Avoid: return Loc.T("UNTIL TIME RUNS OUT", "制限時間の終了まで");
                case MissionStyle.EndState: return Loc.T("WHEN TIME RUNS OUT", "制限時間の終了時に");
                default: return Loc.T("BEFORE TIME RUNS OUT", "制限時間内に");
            }
        }

        private static Color ColorOf(MissionStyle style)
        {
            return style == MissionStyle.Avoid ? AvoidColor : style == MissionStyle.EndState ? EndStateColor : AchieveColor;
        }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _aim = _source as ILocalAimSource;
            if (_feed == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）が設定されていません", this);
                enabled = false;
            }
        }

        private void OnDisable()
        {
            SetSpectating(false);
        }

        private void Update()
        {
            // 試合の後のリプレイを見せている間は止める（docs/23 T10-11）。覚えている様子を試合のままにしておけば、戻ったときに
            // リプレイとの差を出来事と見なさない。
            if (InstantReplay.ShowingOn(_feed))
            {
                return;
            }
            MatchRules rules = _feed.Rules;
            if (!ReferenceEquals(rules, _rules))
            {
                // 試合が始まった・始め直した。
                _rules = rules;
                _serial = -1;
                _judgedSerial = -1;
                _localResult = MissionResult.Pending;
                _localOut = false;
                _announceAt = float.NegativeInfinity;
                _announced = true;
                _pointAt = float.NegativeInfinity;
                _feedbackAt = float.NegativeInfinity;
            }
            MissionText = string.Empty;
            JudgementText = string.Empty;
            if (rules == null || !rules.IsMissions || _feed.CharacterCount == 0)
            {
                SetSpectating(false);
                return;
            }
            MatchState match = _feed.Match;
            _localIndex = LocalIndex();
            if (match.MissionSerial < 0)
            {
                SetSpectating(false);
                return;
            }
            MissionText = Describe(match.MissionKind);
            TrackStart(match);
            PlayAnnouncement();
            TrackLocal(match);
            TrackJudgement(match);
            bool spectate = _localIndex >= 0 && !match.HasEnded && _feed.GetState(_localIndex).Combat.Eliminated;
            SetSpectating(spectate);
            ShowBand(match);
            ShowFeedback();
        }

        // 自分の結果の札（CLEAR!・FAILED・OUT）。
        private void ShowFeedback()
        {
            if (FeedbackText.Length == 0 || !HudFade.Revealed)
            {
                return;
            }
            if (_verdictLayer == null)
            {
                _verdictLayer = ActLayer.Create(this, "Verdict", 1);
                _paintVerdict = (b, width) => _verdict.Paint(b, width, Time.time - _feedbackAt, _feedbackSeconds, new VerdictAct.Look
                {
                    Text = _feedbackText, Color = _feedbackColor, Clear = _feedbackText != "OUT" && _feedbackText != "FAILED", Flash = AccessibilitySettings.Current.Flash01,
                });
            }
            _verdictLayer.Draw(_paintVerdict);
            float age = Time.time - _feedbackAt;
            if (age > 0.03f && age < _feedbackSeconds - 0.1f)
            {
                float unit = Screen.height / ShapeGraphic.Height;
                float half = ShapeBrush.Width(_feedbackText, VerdictAct.Size, 0.02f) * 0.5f + 190f;
                // 脱落の札は、下に添える文の所まで。
                float below = _feedbackText == "OUT" ? 44f : 0f;
                HudFade.CoverLabels(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f + (below * 0.5f - VerdictAct.Y) * unit), half * unit,
                    ((VerdictAct.Height + below) * 0.5f + 16f) * unit);
            }
        }

        // 画面を横切る帯（画面の真ん中より少し上）: ポイントを取ったとき、ミッションが出たとき。文字は OnGUI で重ねる。
        private void ShowBand(in MatchState match)
        {
            if (!HudFade.Revealed || (match.HasEnded && _feed.CurrentTick >= match.EndTick))
            {
                return;
            }
            float point = Time.time - _pointAt;
            float announce = Time.time - _announceAt;
            if (point < _pointSeconds)
            {
                _strip.Show(this, _pointTitle, _pointColor, false, point, _pointSeconds, 0.4f);
            }
            else if (announce >= 0f && announce < _announceSeconds)
            {
                _strip.Show(this, MissionText, ColorOf(MissionRules.SpecOf(match.MissionKind).Style), false, announce, _announceSeconds, 0.4f);
            }
        }

        // この PC で見ている人（ローカル対戦・シングルモードは、人が 1 人だけならその人。ほかは -1）。
        private int LocalIndex()
        {
            int local = _feed.LocalCharacter;
            if (local >= 0 || !(_feed is ICpuRoster cpus))
            {
                return local;
            }
            int human = -1;
            for (int i = 0; i < _feed.CharacterCount; i++)
            {
                if (cpus.IsCpu(i))
                {
                    continue;
                }
                if (human >= 0)
                {
                    return -1;
                }
                human = i;
            }
            return human;
        }

        // 新しいミッションが出た: 帯と音。
        private void TrackStart(in MatchState match)
        {
            if (match.MissionSerial == _serial)
            {
                return;
            }
            _serial = match.MissionSerial;
            _localResult = MissionResult.Pending;
            if (!MissionRules.IsRunning(match))
            {
                return;
            }
            // 試合の始まりと同時のミッションは、真ん中を横切っている「ROLL!」が抜けてから帯を出す（上の札は、すぐに出ている）。
            float sinceStart = (_feed.CurrentTick - _feed.Rules.CountdownTicks) * SimTime.DeltaTime;
            _announceAt = Time.time + Mathf.Max(0f, RoundCallAct.GoSeconds - 0.15f - sinceStart);
            _announced = false;
        }

        // 帯が開く瞬間に、音を鳴らす。
        private void PlayAnnouncement()
        {
            if (_announced || Time.time < _announceAt)
            {
                return;
            }
            _announced = true;
            Announcements++;
            Play(SoundId.BankNotice);
        }

        // 自分の結果が決まった瞬間（クリア・失敗）と、判定で脱落した瞬間。
        private void TrackLocal(in MatchState match)
        {
            if (_localIndex < 0)
            {
                return;
            }
            CharacterState state = _feed.GetState(_localIndex);
            MissionResult result = state.Mission.Result;
            bool running = MissionRules.IsRunning(match);
            if (running && result != _localResult && _localResult == MissionResult.Pending && !state.Combat.Eliminated)
            {
                if (result == MissionResult.Cleared)
                {
                    Feedback("CLEAR!", ClearColor);
                    Play(SoundId.MissionClear);
                }
                else if (result == MissionResult.Failed)
                {
                    Feedback("FAILED", FailColor);
                    Play(SoundId.MissionFail);
                }
            }
            _localResult = result;
            bool isOut = state.Combat.Eliminated;
            if (isOut && !_localOut)
            {
                Feedback("OUT", FailColor);
            }
            _localOut = isOut;
        }

        // 判定した瞬間: 脱落した人、全員失敗、ラウンドの勝者。
        private void TrackJudgement(in MatchState match)
        {
            if (!match.MissionJudged)
            {
                return;
            }
            JudgementText = Judgement(match);
            if (_judgedSerial == match.MissionSerial)
            {
                return;
            }
            _judgedSerial = match.MissionSerial;
            if (match.MissionAllFailed)
            {
                Play(SoundId.ShieldBlock);
            }
            else if (_outThisTime.Count > 0)
            {
                Play(SoundId.Knockout);
            }
            if (match.RoundWinner >= 0)
            {
                int team = _feed.GetState(match.RoundWinner).Combat.Team;
                string who = team != 0 ? TeamColors.NameOf(team) : _feed.LabelOf(match.RoundWinner);
                int points = TeamRules.ScoreOf(States(), match.RoundWinner, _rules);
                _pointTitle = $"{who}  +1 POINT";
                _pointSub = Loc.T($"ROUND {match.MissionRound}  ·  {points} / {_rules.MissionTargetPoints}",
                    $"ラウンド {match.MissionRound}  ·  {points} / {_rules.MissionTargetPoints}ポイント");
                _pointColor = team != 0 ? TeamColors.Of(team) : _feed.ColorOf(match.RoundWinner);
                _pointAt = Time.time;
                PointBanners++;
                Play(SoundId.Bank);
            }
        }

        // 判定の結果の行（判定してから次のミッションまで）。
        private string Judgement(in MatchState match)
        {
            _outThisTime.Clear();
            if (match.MissionAllFailed)
            {
                return Loc.T("ALL FAILED. NO ONE IS OUT", "全員失敗。脱落なし");
            }
            int count = _feed.CharacterCount;
            for (int i = 0; i < count; i++)
            {
                CharacterState state = _feed.GetState(i);
                // この判定で脱落した人（脱落して、このミッションを失敗している）。前のミッションで脱落した人は数えない。
                if (state.Combat.Eliminated && state.Mission.Result == MissionResult.Failed && !state.Combat.HasLeft)
                {
                    _outThisTime.Add(i);
                }
            }
            if (_outThisTime.Count == 0)
            {
                return Loc.T("ALL CLEAR!", "全員達成！");
            }
            var names = new List<string>();
            foreach (int index in _outThisTime)
            {
                names.Add(_feed.LabelOf(index));
            }
            return "OUT:  " + string.Join("  ", names);
        }

        private void Feedback(string text, Color color)
        {
            _feedbackText = text;
            _feedbackColor = color;
            _feedbackAt = Time.time;
        }

        private void SetSpectating(bool on)
        {
            if (on == _spectating && !on)
            {
                return;
            }
            _spectating = on;
            if (_zoom == null)
            {
                _zoom = FindFirstObjectByType<CameraZoom>();
                if (_zoom == null)
                {
                    return;
                }
            }
            if (!on || _aim == null || !_aim.Bounds.HasValue)
            {
                _zoom.SetSpectatorOverview(false, Vector3.zero, 0f);
                return;
            }
            StageBounds bounds = _aim.Bounds.Value;
            var center = new Vector3((bounds.MinX + bounds.MaxX) * 0.5f, (bounds.MinY + bounds.MaxY) * 0.5f, 0f);
            var half = new Vector2((bounds.MaxX - bounds.MinX) * 0.5f + _overviewMargin, (bounds.MaxY - bounds.MinY) * 0.5f + _overviewMargin);
            if (_camera == null)
            {
                _camera = Camera.main;
            }
            float fov = _camera != null ? _camera.fieldOfView : 40f;
            float aspect = _camera != null ? _camera.aspect : 16f / 9f;
            _zoom.SetSpectatorOverview(true, center, SharedCamera.RequiredDistance(half, fov, aspect));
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

        // ---------------------------------------------------------------- 描く

        private void OnGUI()
        {
            if (_rules == null || !_rules.IsMissions || MissionText.Length == 0 || !HudFade.Revealed)
            {
                return;
            }
            EnsureStyles();
            MatchState match = _feed.Match;
            if (match.HasEnded && _feed.CurrentTick >= match.EndTick)
            {
                // 終わった後は MatchHud の FINISH! と結果だけ。
                return;
            }
            Color previous = GUI.color;
            MissionSpec spec = MissionRules.SpecOf(match.MissionKind);
            // HUD SIZE（HudScale）は、タイマーと同じ上の真ん中を軸にする。
            Matrix4x4 matrix = HudScale.Begin(new Vector2(Screen.width * 0.5f, 0f));
            float y = TimerPlate.Height + 10f;
            y = DrawMissionPlate(y, match, spec);
            DrawChips(y + 6f, match);
            GUI.matrix = matrix;

            // 帯の上の文字（帯は Update の ShowBand）。
            if (Time.time - _pointAt < _pointSeconds)
            {
                _strip.DrawText(_pointSub);
            }
            else
            {
                _strip.DrawText($"MISSION {match.MissionSerial + 1}  ·  {HintOf(spec.Style)}");
            }
            DrawFeedback();
            DrawSpectatorNote();
            GUI.color = previous;
        }

        // タイマーの下の札: ミッションの文と、ラウンド・何問目か、自分の進み具合。判定の後は結果の行。下の端の y を返す。
        private float DrawMissionPlate(float y, in MatchState match, in MissionSpec spec)
        {
            const float width = 600f;
            const float height = 62f;
            var rect = new Rect(Screen.width * 0.5f - width * 0.5f, y, width, height);
            Color accent = ColorOf(spec.Style);
            bool judged = match.MissionJudged;
            GUI.color = HudFade.Apply(new Color(0.02f, 0.03f, 0.07f, 0.78f));
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = HudFade.Apply(judged ? new Color(1f, 1f, 1f, 0.5f) : accent);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 6f, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), Texture2D.whiteTexture);

            string sub = Loc.T($"ROUND {match.MissionRound}  ·  MISSION {match.MissionInRound + 1}  ·  FIRST TO {_rules.MissionTargetPoints}",
                $"ラウンド {match.MissionRound}  ·  ミッション {match.MissionInRound + 1}  ·  {_rules.MissionTargetPoints}ポイント先取");
            if (judged)
            {
                Color line = match.MissionAllFailed ? AvoidColor : JudgementText.StartsWith("OUT") ? FailColor : ClearColor;
                GuidePlate.DrawText(new Rect(rect.x + 18f, rect.y + 4f, rect.width - 36f, 34f), JudgementText, _missionStyle, line);
                GuidePlate.DrawText(new Rect(rect.x + 18f, rect.y + 36f, rect.width - 36f, 22f), MissionText, _subStyle, new Color(1f, 1f, 1f, 0.55f));
                return rect.yMax;
            }
            GuidePlate.DrawText(new Rect(rect.x + 18f, rect.y + 4f, rect.width - 150f, 34f), MissionText, _missionStyle, accent);
            GuidePlate.DrawText(new Rect(rect.x + 18f, rect.y + 36f, rect.width - 150f, 22f), sub, _subStyle, new Color(1f, 1f, 1f, 0.7f));
            if (_localIndex >= 0)
            {
                Color statusColor;
                string status = LocalStatus(match, spec, out statusColor);
                if (status.Length > 0)
                {
                    GuidePlate.DrawText(new Rect(rect.xMax - 140f, rect.y, 124f, rect.height), status, _statusStyle, statusColor);
                }
            }
            return rect.yMax;
        }

        // 自分の進み具合（札の右）: クリア・失敗・脱落、数えるミッションは「2 / 3」、終わり方のミッションは今の状態の OK / NG。
        private string LocalStatus(in MatchState match, in MissionSpec spec, out Color color)
        {
            CharacterState state = _feed.GetState(_localIndex);
            color = Color.white;
            if (state.Combat.Eliminated)
            {
                color = OutColor;
                return "OUT";
            }
            if (state.Mission.Result == MissionResult.Cleared)
            {
                color = ClearColor;
                return "CLEAR!";
            }
            if (state.Mission.Result == MissionResult.Failed)
            {
                color = FailColor;
                return "FAILED";
            }
            MissionStatus status = state.Mission;
            switch (match.MissionKind)
            {
                case MissionKind.GainCoins:
                    return $"{Mathf.Clamp(state.Coins.Held + state.Coins.Banked - status.Base, 0, spec.Amount)} / {spec.Amount}";
                case MissionKind.AttachWire:
                    return $"{Mathf.Min(status.Count, spec.Amount)} / {spec.Amount}";
                case MissionKind.Attack:
                    return $"{Mathf.Clamp(state.Combat.AttackSerial - status.Base, 0, spec.Amount)} / {spec.Amount}";
                case MissionKind.Climb:
                    {
                        float target = MissionRules.ClimbTarget(status.StartY, spec.Amount, _aim != null ? _aim.Bounds : null) - status.StartY;
                        float done = Mathf.Clamp(state.Position.Y - status.StartY, 0f, target);
                        return $"{done:0} / {target:0}m";
                    }
                case MissionKind.Travel:
                    {
                        float dx = state.Position.X - status.StartX;
                        float dy = state.Position.Y - status.StartY;
                        return $"{Mathf.Min(Mathf.Sqrt(dx * dx + dy * dy), spec.Amount):0} / {spec.Amount}m";
                    }
            }
            if (spec.Style == MissionStyle.EndState && _aim != null && _aim.Bounds.HasValue)
            {
                StageBounds bounds = _aim.Bounds.Value;
                bool holds = MissionRules.EndStateHolds(match.MissionKind, state, (bounds.MinX + bounds.MaxX) * 0.5f);
                color = holds ? ClearColor : FailColor;
                return holds ? "OK" : "NG";
            }
            return string.Empty;
        }

        // 全員の札: プレイヤーの色の縁、中は結果の色（クリア 緑・失敗 赤・脱落 灰色と OUT・まだ 暗い色）。
        private void DrawChips(float y, in MatchState match)
        {
            int count = _feed.CharacterCount;
            const float chipWidth = 92f;
            const float chipHeight = 24f;
            const float gap = 6f;
            int shown = 0;
            for (int i = 0; i < count; i++)
            {
                shown += _feed.GetState(i).Combat.HasLeft ? 0 : 1;
            }
            float x = Screen.width * 0.5f - (shown * chipWidth + (shown - 1) * gap) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                CharacterState state = _feed.GetState(i);
                if (state.Combat.HasLeft)
                {
                    continue;
                }
                var rect = new Rect(x, y, chipWidth, chipHeight);
                Color player = _feed.ColorOf(i);
                Color fill = state.Combat.Eliminated ? new Color(0.18f, 0.18f, 0.2f, 0.85f)
                    : state.Mission.Result == MissionResult.Cleared ? new Color(0.12f, 0.45f, 0.18f, 0.9f)
                    : state.Mission.Result == MissionResult.Failed ? new Color(0.55f, 0.1f, 0.1f, 0.9f)
                    : new Color(0.03f, 0.04f, 0.08f, 0.8f);
                GUI.color = HudFade.Apply(fill);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = HudFade.Apply(state.Combat.Eliminated ? OutColor : player);
                GUI.DrawTexture(new Rect(rect.x, rect.y, 4f, rect.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), Texture2D.whiteTexture);
                string label = state.Combat.Eliminated ? $"{_feed.LabelOf(i)}  OUT" : _feed.LabelOf(i);
                GuidePlate.DrawText(new Rect(rect.x + 8f, rect.y, rect.width - 10f, rect.height), label, _chipStyle,
                    state.Combat.Eliminated ? OutColor : Color.white);
                x += chipWidth + gap;
            }
        }

        // 自分の結果を大きく（決まった瞬間に大きく出てから縮み、薄くなって消える）。
        private void DrawFeedback()
        {
            // 札そのもの（VerdictAct）は、Update の ShowFeedback が描く。脱落したときだけ、札の下に、いつ戻れるかを添える。
            float age = Time.time - _feedbackAt;
            if (age < 0f || age >= _feedbackSeconds || _feedbackText != "OUT")
            {
                return;
            }
            float bottom = (ShapeGraphic.Height * 0.5f - VerdictAct.Y + VerdictAct.Height * 0.5f) * Screen.height / ShapeGraphic.Height;
            float alpha = UiEase.Span(age, 0.15f, 0.12f) * (1f - UiEase.Span(age, _feedbackSeconds - VerdictAct.Exit, VerdictAct.Exit * 0.5f));
            GuidePlate.DrawText(new Rect(0f, bottom + 12f, Screen.width, 30f), Loc.T("BACK NEXT ROUND", "次のラウンドで復活"), _feedbackSubStyle, new Color(1f, 1f, 1f, alpha));
        }

        // 脱落している間の、下の真ん中の案内。
        private void DrawSpectatorNote()
        {
            if (!_spectating && !(_localIndex >= 0 && _feed.GetState(_localIndex).Combat.Eliminated))
            {
                return;
            }
            if (_feed is ISpectatorBoard board && board.SpectatorBoardShown)
            {
                // 観戦の帯の札に OUT を出している（docs/23 T10-22）。
                return;
            }
            GuidePlate.DrawText(new Rect(0f, Screen.height - 120f, Screen.width, 30f),
                Loc.T("OUT UNTIL THE NEXT ROUND", "脱落中。次のラウンドで復活"), _feedbackSubStyle, new Color(1f, 1f, 1f, 0.8f));
        }

        private void EnsureStyles()
        {
            if (_missionStyle != null)
            {
                return;
            }
            _missionStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
            _subStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
            _statusStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight });
            _chipStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
            _feedbackSubStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
            foreach (GUIStyle style in new[] { _missionStyle, _subStyle, _statusStyle, _chipStyle, _feedbackSubStyle })
            {
                style.normal.textColor = Color.white;
                style.clipping = TextClipping.Overflow;
            }
        }
    }
}
