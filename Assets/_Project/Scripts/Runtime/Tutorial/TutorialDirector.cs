using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Simulation;
using Airerage.Core.Tutorial;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.InputSystem;
using SimInput = Airerage.Core.Input.PlayerInput;

namespace Airerage.Runtime.Tutorial
{
    /// <summary>
    /// チュートリアル（A-1。docs/23 T10-19）の進行と表示。トレーニングと同じ実行（SimulationRunner。STANDARD・的 1 体・アイテムなし・時間の
    /// 制限なし）の上で、TutorialProgress に毎ティックの状態の写しを渡し、手順を 1 つずつ進める。キャラクターの状態には何も書かない（的の
    /// 入力は差し替える: 出すまでは「抜けた」入力で隠し、ガードの手順では攻撃させる。トレーニングのダミーの再生と同じ口 IDummyInputSource）。
    /// 専用の簡易なステージ（Stage_Tutorial）で、最初は足場だけを出し、手順の Reveals の物をその手順で初めて出す（docs/23 6.30。2026-12-22 の
    /// ユーザーの要望）: アンカーとオレンジの足場は WIRE、的は ATTACK、技の札は SKILLS、コインと所持の表示は COINS、拠点とミニマップは BANK。
    /// 作りの手本（docs/23 6.19）:
    /// - 1 つの手順に 1 つのこと、安全な場所でやってみせる（スーパーマリオブラザーズの 1-1、Celeste）。文は短く、場所は動く目印で見せる。
    /// - 何のためにあるかを添える（スカルガールズ・ストリートファイター 6 のチュートリアル）。キーは今の割り当ての名前の絵で、押す拍子に動かす。
    /// - できたらすぐ褒める（音と「CLEAR」）。詰まったら 15 秒でヒント。知っている人は Tab ／ SELECT の長押しで飛ばせる。
    /// - 最後に、試合のルール（撃破・確定コインで勝つ）と次にやること（VS CPU・トレーニング）を 3 行で。
    /// </summary>
    public sealed class TutorialDirector : MonoBehaviour, IDummyInputSource
    {
        /// <summary>ガードの手順で、的が近くにいる自分を攻撃する間隔の最短（ティック）。実際の間隔は、自分のガードの長さとクールタイムに
        /// GuardIntervalMargin を足した長さとの大きい方（ガードを 1 回使っても、次の攻撃までに必ずまた構えられる）。【仮】</summary>
        public const int GuardMinInterval = 110;

        /// <summary>ガードが構え直せるようになってから、次の「!」が赤くなるまでの余裕（ティック）。【仮】</summary>
        public const int GuardIntervalMargin = 40;

        /// <summary>的の攻撃が当たる瞬間の前に「!」を出す長さ（ティック）。最後の GuardRedTicks は赤（押す合図）。【仮】</summary>
        public const int GuardWarnTicks = 60;

        /// <summary>「!」が赤い長さ（ティック）。この間に押せば、ガード（STANDARD は 30F）が当たる瞬間を覆う。【仮】</summary>
        public const int GuardRedTicks = 24;

        /// <summary>的が攻撃してくる距離（m。横）。</summary>
        public const float GuardReach = 5.5f;

        private static readonly Color Accent = new Color(0.3f, 0.9f, 1f);
        private static readonly Color AnchorColor = new Color(1f, 0.82f, 0.25f);
        private static readonly Color DummyColor = new Color(1f, 0.4f, 0.35f);
        private static readonly Color Done = new Color(0.45f, 1f, 0.55f);

        // 物が現れたときの光の輪の長さ（秒）。
        private const float RevealSeconds = 0.8f;

        [SerializeField] private SimulationRunner _runner;
        [Tooltip("キーの名前を引く入力のアセット（実行と同じもの）")]
        [SerializeField] private InputActionAsset _inputActions;
        [Tooltip("音（なくてもよい）")]
        [SerializeField] private GameAudio _audio;
        [Tooltip("画面の端の誘導表示（なくてもよい）")]
        [SerializeField] private EdgeGuideLayer _guides;
        [Tooltip("目印の線の材質")]
        [SerializeField] private Material _lineMaterial;
        [Tooltip("SKILLS の手順から出す表示（技の札）")]
        [SerializeField] private Behaviour[] _skillHuds = new Behaviour[0];
        [Tooltip("COINS の手順から出す表示（右上の札）")]
        [SerializeField] private Behaviour[] _coinHuds = new Behaviour[0];
        [Tooltip("BANK の手順から出す表示（ミニマップ）")]
        [SerializeField] private Behaviour[] _bankHuds = new Behaviour[0];
        [Tooltip("ヒントを出すまでの秒数")]
        [SerializeField] private float _hintSeconds = 15f;
        [Tooltip("手順を飛ばす長押しの秒数")]
        [SerializeField] private float _skipHoldSeconds = 0.5f;

        private TutorialProgress _progress;
        private ISimulationFeed _feed;
        private TutorialMarkers _markers;
        private TutorialStageProps _props;
        private TutorialProps _shown;
        private readonly List<Vector2> _revealed = new List<Vector2>();
        private float _revealedAt = float.NegativeInfinity;
        private float _stepShownAt;
        private float _clearAt = float.NegativeInfinity;
        private string _clearTitle = string.Empty;
        private float _skipHeld;
        private bool _skipLatched;
        private bool _cardDismissed;
        private float _finishedAt;

        // 手順を終えた瞬間の「CLEAR!」と、全部終えたときの「COMPLETE!」（図形の演出。docs/15 6.80）。
        private const float ClearSeconds = 1.1f;
        private const float FinishSeconds = 1.45f;
        // 終えた後の札は、「COMPLETE!」の帯が閉じて 1 本の線になった所から開く。
        private const float CardDelay = FinishSeconds - 0.08f;
        private readonly VerdictAct _verdict = new VerdictAct();
        private readonly DecisionAct _decision = new DecisionAct();
        private ActLayer _layer;
        private System.Action<ShapeBrush, float> _paintClear;
        private System.Action<ShapeBrush, float> _paintFinish;
        private int _guardClock;
        private float _swingBest;
        private List<TutorialTexts.Token> _tokens;
        private string _tokensFor;
        private PromptDevice _tokensDevice;

        /// <summary>進み具合（テスト用）。</summary>
        public TutorialProgress Progress => _progress;

        /// <summary>終えた後の札を出しているか（テスト用）。</summary>
        public bool ShowingCompletion => _progress != null && _progress.Finished && !_cardDismissed;

        /// <summary>的が攻撃する前の「!」の進み（0〜1。出していなければ 0。テスト用）。</summary>
        public float GuardWarning { get; private set; }

        /// <summary>このフレームにヒントを出しているか（テスト用）。</summary>
        public bool ShowingHint { get; private set; }

        /// <summary>今まで出した物（テスト用）。</summary>
        public TutorialProps Shown => _shown;

        /// <summary>このフレームに出した目印の線の数（テスト用）。</summary>
        public int MarkerLines => _markers != null ? _markers.VisibleLines : 0;

        private void Awake()
        {
            _feed = _runner as ISimulationFeed;
            if (_runner == null || _feed == null)
            {
                Debug.LogError($"{name}: 実行（SimulationRunner）が設定されていません", this);
                enabled = false;
                return;
            }
            _progress = new TutorialProgress(TutorialCourse.Create());
            _markers = new TutorialMarkers(transform, _lineMaterial);
            // まだ教えていない表示は隠しておく（出す手順で Reveal が出す）。
            SetEnabled(_skillHuds, false);
            SetEnabled(_coinHuds, false);
            SetEnabled(_bankHuds, false);
            _runner.AimHidden = true;
            _layer = ActLayer.Create(this, "TutorialActs", ActOrder.Tutorial);
            _paintClear = (b, width) => _verdict.Paint(b, width, Time.unscaledTime - _clearAt, ClearSeconds, new VerdictAct.Look
            {
                Text = "CLEAR!", Color = Done, Clear = true, Flash = AccessibilitySettings.Current.Flash01,
            });
            _paintFinish = (b, width) =>
            {
                _decision.Flash = AccessibilitySettings.Current.Flash01;
                _decision.PaintFinish(b, width, Time.unscaledTime - _finishedAt, FinishSeconds, "COMPLETE!", new Color(1f, 0.85f, 0.3f), true);
            };
        }

        private void Start()
        {
            // 一時停止の間（この部品は止まる）も状態を見続けるように、ここで受け取りを始める（OnDestroy でやめる）。
            if (_runner != null && _progress != null)
            {
                _runner.Ticked += OnTicked;
                _runner.DummyInputs = this;
                _stepShownAt = Time.unscaledTime;
                _props = FindFirstObjectByType<TutorialStageProps>();
                if (_props == null)
                {
                    Debug.LogError($"{name}: チュートリアルのステージ（TutorialStageProps のあるシーン）が読み込まれていません", this);
                }
                Reveal();
            }
        }

        // 今の手順までに出す物のうち、まだ出していない物を出す（手順が進んだとき・飛ばしたとき・始まり）。物が増えたら実行にステージを集め
        // 直させ、現れた所に光の輪を出して音を鳴らす。
        private void Reveal()
        {
            TutorialProps added = _progress.Shown & ~_shown;
            if (added == TutorialProps.None)
            {
                return;
            }
            _shown |= added;
            _revealed.Clear();
            if (_props != null && _props.Show(added, _revealed))
            {
                _runner.RebuildStage();
            }
            if ((added & TutorialProps.Dummy) != 0 && _runner.DummyCount > 0)
            {
                _runner.ShowDummy(0);
                System.Numerics.Vector3 dummy = _runner.GetDummyState(0).Position;
                _revealed.Add(new Vector2(dummy.X, dummy.Y));
            }
            SetEnabled(_skillHuds, (_shown & TutorialProps.SkillPlates) != 0);
            SetEnabled(_coinHuds, (_shown & TutorialProps.Coins) != 0);
            SetEnabled(_bankHuds, (_shown & TutorialProps.Bank) != 0);
            _runner.AimHidden = (_shown & TutorialProps.Anchors) == 0;
            _revealedAt = Time.unscaledTime;
            Play(SoundId.ChargeUp);
        }

        private static void SetEnabled(Behaviour[] targets, bool enabled)
        {
            foreach (Behaviour target in targets)
            {
                if (target != null)
                {
                    target.enabled = enabled;
                }
            }
        }

        // 的が出ていて、戦える状態か（出す手順の前は「抜けた」扱いで隠れている）。
        private bool DummyShown => _runner.DummyCount > 0 && (_shown & TutorialProps.Dummy) != 0 && !_runner.GetDummyState(0).Combat.HasLeft;

        private void OnDestroy()
        {
            if (_runner != null)
            {
                _runner.Ticked -= OnTicked;
                if (ReferenceEquals(_runner.DummyInputs, this))
                {
                    _runner.DummyInputs = null;
                }
            }
        }

        /// <summary>今の手順を飛ばす（Tab ／ SELECT の長押しと同じ。テスト用にも使う）。</summary>
        public void SkipStep()
        {
            if (_progress == null || _progress.Finished)
            {
                return;
            }
            int index = _progress.StepIndex;
            _progress.Skip();
            Play(SoundId.UiMove);
            AfterStep(index, skipped: true);
        }

        /// <summary>終えた後の札で「メニューへ」を選ぶ（SINGLE の下のページへ戻る）。</summary>
        public void ReturnToMenu()
        {
            GameFlow flow = FindFirstObjectByType<GameFlow>();
            if (flow != null && !flow.IsLoading)
            {
                Play(SoundId.UiConfirm);
                flow.ShowMenu();
            }
        }

        /// <summary>終えた後の札を閉じて、このまま練習を続ける。</summary>
        public void ContinuePractice()
        {
            if (ShowingCompletion)
            {
                _cardDismissed = true;
                Play(SoundId.UiMove);
            }
        }

        // 1 ティック進むたび（実行の Update の中）。
        private void OnTicked()
        {
            if (_progress.Finished)
            {
                return;
            }
            CharacterState player = _runner.PlayerState;
            var observation = new TutorialObservation
            {
                Player = player,
                PlayerHalf = _runner.PlayerConfig.Movement.HalfExtents,
                HasDummy = DummyShown,
                Dummy = DummyShown ? _runner.GetDummyState(0) : default,
                Coins = _feed.Coins != null ? _feed.Coins.Coins : null,
            };
            TutorialStep step = _progress.Current;
            if (step.Goal == TutorialGoal.Swing && !player.Grounded && !player.Wire.IsPulling)
            {
                _swingBest = Mathf.Max(_swingBest, TutorialProgress.Speed(player));
            }
            int index = _progress.StepIndex;
            if (_progress.Observe(observation))
            {
                if (!_progress.Finished)
                {
                    Play(SoundId.MissionClear);
                }
                AfterStep(index, skipped: false);
            }
        }

        private void AfterStep(int index, bool skipped)
        {
            // 最後の手順は「COMPLETE!」だけを見せる。
            bool shown = !skipped && !_progress.Finished;
            _clearTitle = shown ? TutorialTexts.Title(_progress.StepAt(index).Id) : string.Empty;
            _clearAt = shown ? Time.unscaledTime : float.NegativeInfinity;
            _stepShownAt = Time.unscaledTime;
            _guardClock = 0;
            _swingBest = 0f;
            Reveal();
            if (_progress.Finished)
            {
                _finishedAt = Time.unscaledTime;
                TutorialRecord.Completed = true;
                Play(SoundId.Finish);
                // 実績 GRADUATE（docs/23 6.27）。プロフィールに書けなくてもチュートリアルは終わる（ProfileStore が記録を残す）。
                System.Collections.Generic.List<Profile.RewardNotice> notices = null;
                Profile.ProfileStore.Default.Update(profile => notices = Profile.ProfileRewards.Refresh(profile, true, System.DateTime.UtcNow));
                if (notices != null && notices.Count > 0)
                {
                    Presentation.RewardToastHud.Find().Show(notices);
                }
            }
        }

        // 的を出す手順（ATTACK）の前は、「抜けた」入力で隠しておく（出すときは SimulationRunner.ShowDummy）。
        // ガードの手順だけ、的が近くの自分へ攻撃する。攻撃が当たる瞬間の GuardWarnTicks 前から「!」を出し、最後の GuardRedTicks は赤
        // （押す合図）。ほかの手順は差し替えない（トレーニングと同じく立つだけ）。的は自分と同じ STANDARD（SimulationRunner の既定の
        // キャラクター）なので、当たるまでの長さは自分の地上技の発生から求める。
        bool IDummyInputSource.TryGetDummyInput(int dummy, in CharacterState state, out SimInput input)
        {
            input = default;
            if ((_shown & TutorialProps.Dummy) == 0)
            {
                input = SimInput.Departed;
                return true;
            }
            TutorialStep step = _progress != null ? _progress.Current : null;
            if (dummy != 0 || step == null || !step.DummyAttacks)
            {
                _guardClock = 0;
                GuardWarning = 0f;
                return false;
            }
            CombatTuning combat = _runner.PlayerConfig.Combat;
            int pressAt = GuardInterval(combat);
            int hitAt = pressAt + Mathf.Max(1, combat.Ground.FirstHitTick);
            if (_guardClock >= pressAt)
            {
                // 押した後: 当たる瞬間まで「!」を出し続ける（的は攻撃中なので入力は差し替えない）。
                _guardClock++;
                GuardWarning = WarningAt(_guardClock, hitAt);
                if (_guardClock > hitAt)
                {
                    _guardClock = 0;
                    GuardWarning = 0f;
                }
                return false;
            }
            CharacterState player = _runner.PlayerState;
            float dx = player.Position.X - state.Position.X;
            float dy = player.Position.Y - state.Position.Y;
            bool ready = Mathf.Abs(dx) <= GuardReach && Mathf.Abs(dy) <= 2.5f && state.Grounded && state.Action.Kind == ActionKind.Free
                && !state.Combat.IsWaitingToRespawn && !player.Combat.IsWaitingToRespawn;
            if (!ready)
            {
                // 離れたら「!」を出す前まで戻して待つ（近づいたらすぐ「!」から始める）。
                _guardClock = Mathf.Min(_guardClock, Mathf.Max(0, hitAt - GuardWarnTicks - 1));
                GuardWarning = 0f;
                return false;
            }
            _guardClock++;
            GuardWarning = WarningAt(_guardClock, hitAt);
            if (_guardClock < pressAt)
            {
                return false;
            }
            input = SimInput.FromAxes(dx >= 0f ? 1f : -1f, 0f, Airerage.Core.Input.InputButtons.Attack);
            return true;
        }

        /// <summary>的が攻撃する間隔（ティック）。ガードの長さ＋クールタイム＋余裕と GuardMinInterval の大きい方。</summary>
        public static int GuardInterval(CombatTuning combat)
        {
            return Mathf.Max(GuardMinInterval, combat.GuardTicks + combat.GuardCooldownTicks + GuardIntervalMargin);
        }

        /// <summary>「!」が赤い（押す合図の）間か。</summary>
        public bool GuardSignal => GuardWarning > 1f - (float)GuardRedTicks / GuardWarnTicks;

        private static float WarningAt(int clock, int hitAt)
        {
            int from = hitAt - GuardWarnTicks;
            return clock >= from ? Mathf.Clamp01((float)(clock - from) / GuardWarnTicks) : 0f;
        }

        private void Update()
        {
            if (_progress == null)
            {
                return;
            }
            UpdateSkip();
            UpdateGuides();
        }

        private void LateUpdate()
        {
            if (_progress == null)
            {
                return;
            }
            UpdateMarkers();
            // 札や帯の中に入った、照準の距離・所持コイン・拠点の案内は隠す（題の文字に重なる）。
            float clear = Time.unscaledTime - _clearAt;
            if (clear < ClearSeconds)
            {
                _layer.Draw(_paintClear);
                if (clear > 0.03f)
                {
                    HudFade.CoverVerdict("CLEAR!", 52f);
                }
            }
            float finish = Time.unscaledTime - _finishedAt;
            if (_progress.Finished && finish < FinishSeconds)
            {
                _layer.Draw(_paintFinish);
                if (DecisionAct.TryGetBand(finish, FinishSeconds, out float middle, out float half))
                {
                    float unit = Screen.height / ShapeGraphic.Height;
                    HudFade.CoverLabels(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f - middle * unit), Screen.width, half * unit);
                }
            }
            if (ShowingCompletion && finish > CardDelay)
            {
                HudFade.CoverLabels(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), (CardWidth * 0.5f + 40f) * HudScale.Factor,
                    (CardHeight * 0.5f + 20f) * HudScale.Factor);
            }
        }

        // Tab ／ SELECT の長押しで手順を飛ばす。終えた後の札は Enter ／ A でメニューへ、Tab ／ SELECT で練習を続ける。一時停止の間は受け付けない。
        private void UpdateSkip()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            bool held = (keyboard != null && keyboard.tabKey.isPressed) || (gamepad != null && gamepad.selectButton.isPressed);
            if (_runner.InputBlocked)
            {
                _skipHeld = 0f;
                return;
            }
            if (ShowingCompletion)
            {
                bool confirm = (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                    || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);
                bool keep = !_skipLatched && ((keyboard != null && keyboard.tabKey.wasPressedThisFrame)
                    || (gamepad != null && gamepad.selectButton.wasPressedThisFrame));
                if (confirm)
                {
                    ReturnToMenu();
                }
                else if (keep)
                {
                    ContinuePractice();
                }
            }
            if (!held)
            {
                _skipHeld = 0f;
                _skipLatched = false;
                return;
            }
            if (_skipLatched || _progress.Finished)
            {
                return;
            }
            _skipHeld += Time.unscaledDeltaTime;
            if (_skipHeld >= _skipHoldSeconds)
            {
                _skipLatched = true;
                _skipHeld = 0f;
                SkipStep();
            }
        }

        // 目標が画面の外なら、画面の端の札で向きを見せる（拠点は拠点の表示が自分で出す）。
        private void UpdateGuides()
        {
            TutorialStep step = _progress.Current;
            if (_guides == null || step == null)
            {
                return;
            }
            if (step.Goal == TutorialGoal.ReachRing)
            {
                _guides.Add(new Vector3(step.Target.X, step.Target.Y, 0f), Accent, GuideMark.Star, TutorialTexts.Title(step.Id));
            }
            else if (step.Goal == TutorialGoal.CollectCoins)
            {
                if (TryGetNearestCoin(out Vector2 coin))
                {
                    _guides.Add(new Vector3(coin.x, coin.y, 0f), AnchorColor, GuideMark.Coin, "COIN");
                }
            }
            else if (step.HasAnchor)
            {
                _guides.Add(new Vector3(step.AnchorPoint.X, step.AnchorPoint.Y, 0f), AnchorColor, GuideMark.Star, "ANCHOR");
            }
            else if ((step.Goal == TutorialGoal.HitDummy || step.Goal == TutorialGoal.Guard) && _runner.DummyCount > 0)
            {
                System.Numerics.Vector3 dummy = _runner.GetDummyState(0).Position;
                _guides.Add(new Vector3(dummy.X, dummy.Y, 0f), DummyColor, GuideMark.Person, "DUMMY");
            }
        }

        private void UpdateMarkers()
        {
            _markers.Begin();
            TutorialStep step = _progress.Current;
            if (step != null)
            {
                float time = Time.unscaledTime;
                System.Numerics.Vector3 p = _runner.PlayerState.Position;
                var player = new Vector2(p.X, p.Y);
                switch (step.Goal)
                {
                    case TutorialGoal.ReachRing:
                        _markers.Ring(ToUnity(step.Target), step.Radius, Accent, time);
                        _markers.Chevrons(player, ToUnity(step.Target), Accent, time);
                        break;
                    case TutorialGoal.HitDummy:
                    case TutorialGoal.Guard:
                        if (_runner.DummyCount > 0)
                        {
                            System.Numerics.Vector3 d = _runner.GetDummyState(0).Position;
                            var dummy = new Vector2(d.X, d.Y);
                            _markers.Ring(dummy, 1.3f, DummyColor, time);
                            _markers.Chevrons(player, dummy, DummyColor, time);
                        }
                        break;
                    case TutorialGoal.CollectCoins:
                        if (TryGetNearestCoin(out Vector2 coin))
                        {
                            _markers.Ring(coin, 0.8f, AnchorColor, time);
                            _markers.Chevrons(player, coin, AnchorColor, time);
                        }
                        break;
                    case TutorialGoal.Bank:
                        if (TryGetBank(out Vector2 bank))
                        {
                            _markers.Ring(bank, (_feed.Rules != null ? _feed.Rules.BankRadius : 1.7f) + 0.5f, Done, time);
                            _markers.Chevrons(player, bank, Done, time);
                        }
                        break;
                }
                if (step.HasAnchor)
                {
                    _markers.Diamond(ToUnity(step.AnchorPoint), 0.9f, AnchorColor, time);
                    if (step.Goal == TutorialGoal.AttachWire)
                    {
                        _markers.Chevrons(player, ToUnity(step.AnchorPoint), AnchorColor, time);
                    }
                }
            }
            float reveal = (Time.unscaledTime - _revealedAt) / RevealSeconds;
            if (reveal < 1f)
            {
                foreach (Vector2 center in _revealed)
                {
                    _markers.Burst(center, 2.4f, Accent, reveal);
                }
            }
            _markers.End();
        }

        // 自分からいちばん近いフィールドのコイン（まだ出ていなければ false）。
        private bool TryGetNearestCoin(out Vector2 position)
        {
            position = default;
            CoinField field = _feed.Coins;
            if (field == null)
            {
                return false;
            }
            System.Numerics.Vector3 p = _runner.PlayerState.Position;
            float best = float.PositiveInfinity;
            foreach (FieldCoin coin in field.Coins)
            {
                float distance = System.Numerics.Vector2.DistanceSquared(coin.Position, new System.Numerics.Vector2(p.X, p.Y));
                if (distance < best)
                {
                    best = distance;
                    position = ToUnity(coin.Position);
                }
            }
            return best < float.PositiveInfinity;
        }

        private bool TryGetBank(out Vector2 position)
        {
            position = default;
            IReadOnlyList<BankSpot> spots = _feed.BankSpots;
            if (_feed.Rules == null || spots == null || spots.Count == 0)
            {
                return false;
            }
            int spot = BankRules.SpotAt(_feed.Rules, spots.Count, _feed.CurrentTick);
            if (spot < 0)
            {
                return false;
            }
            position = ToUnity(spots[spot].Position);
            return true;
        }

        private static Vector2 ToUnity(System.Numerics.Vector2 v) => new Vector2(v.X, v.Y);

        private void Play(SoundId id)
        {
            if (_audio != null)
            {
                _audio.Play(id);
            }
        }

        private void OnGUI()
        {
            if (_progress == null || !HudFade.Revealed)
            {
                return;
            }
            ShowingHint = !_progress.Finished && Time.unscaledTime - _stepShownAt >= _hintSeconds;
            if (!HudCanvas.Painting)
            {
                return;
            }
            if (!_progress.Finished)
            {
                Matrix4x4 matrix = HudScale.Begin(new Vector2(Screen.width * 0.5f, Screen.height));
                DrawPanel(_progress.Current);
                GUI.matrix = matrix;
                DrawGuardWarning();
                DrawSkip();
            }
            else if (ShowingCompletion)
            {
                Matrix4x4 matrix = HudScale.Begin(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                DrawCompletion();
                GUI.matrix = matrix;
            }
            else
            {
                HudCanvas.Word(Loc.T("TUTORIAL COMPLETE  -  Esc: back to menu", "チュートリアル完了　Esc: メニューへ"),
                    new Vector2(Screen.width * 0.5f, 30f * HudScale.Factor), 14f * HudScale.Factor, Color.white);
            }
            DrawClear();
        }

        // 下の真ん中の札（技の札のすぐ上）: 手順の番号と目盛り、見出し、指示（キーの絵）、理由、数の進み、ヒント。ワイヤーの手順は上を狙うので、
        // 上に置くとアンカーや輪を隠す（2026-12-22 に上から下へ移した。床より下は何もない）。
        private const float PanelBottom = 116f;
        private const float HintHeight = 32f;

        private void DrawPanel(TutorialStep step)
        {
            float t = Time.unscaledTime - _stepShownAt;
            string progressText = ProgressText(step);
            // 札が左から斜めに開き、文字が上の行から順にすべり出る。ヒントは札が上へ伸びて、下に 1 行出る。
            float more = ShowingHint ? UiEase.Glide(UiEase.Span(t, _hintSeconds, 0.26f)) : 0f;
            float lift = HintHeight * more;
            float height = LessonBlade.Height + lift;
            var corner = new Vector2(Screen.width * 0.5f - LessonBlade.Width * 0.5f, Screen.height - PanelBottom);
            float pulse = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
            // 今終えた手順の目盛りは、白く光って少し太くなってから緑へ。
            float flash = Mathf.Exp(-5f * Mathf.Max(0f, t - 0.3f)) * AccessibilitySettings.Current.Flash01;
            ShapeBrush b = HudCanvas.Begin(corner);
            LessonBlade.Panel(b, height, UiEase.Glide(UiEase.Span(t, 0f, 0.32f)), _progress.StepIndex + 1, _progress.StepCount, t, pulse, flash, Accent, Done);

            float y = lift + 104f;
            float left = Row(t, 0.11f, out float appear);
            float end = LessonBlade.RightAt(y, height);
            float used = progressText.Length > 0 ? HudCanvas.Width(progressText, 28f) + 24f : 0f;
            HudCanvas.Text(TutorialTexts.Title(step.Id), LessonBlade.LeftAt(y) + left, y, 25f, 0f, WithAlpha(Color.white, appear), end - used - LessonBlade.LeftAt(y));
            if (progressText.Length > 0)
            {
                HudCanvas.Text(progressText, end - left, y - 1f, 28f, 1f, WithAlpha(Done, appear));
            }
            left = Row(t, 0.15f, out appear);
            DrawInstruction(b, step, LessonBlade.LeftAt(lift + 68f) + left, lift + 50f, LessonBlade.RightAt(lift + 50f, height) - LessonBlade.LeftAt(lift + 68f), appear);
            y = lift + 19f;
            left = Row(t, 0.19f, out appear);
            HudCanvas.Text(TutorialTexts.Why(step.Id), LessonBlade.LeftAt(y) + left, y, 14f, 0f, new Color(0.74f, 0.8f, 0.92f, appear), LessonBlade.RightAt(0f, height) - LessonBlade.LeftAt(y));
            if (ShowingHint)
            {
                left = Row(t - _hintSeconds, 0.08f, out appear);
                HudCanvas.Text("HINT  " + TutorialTexts.Hint(step.Id, _inputActions), LessonBlade.LeftAt(17f) + left, 17f, 14f, 0f, new Color(1f, 0.86f, 0.3f, appear),
                    LessonBlade.RightAt(0f, height) - LessonBlade.LeftAt(17f));
            }
            HudCanvas.End();
            if (step.Goal == TutorialGoal.Bank && _runner.PlayerState.Coins.Held <= 0)
            {
                HudCanvas.Word(Loc.T("No held coins", "所持コインがありません"), new Vector2(Screen.width * 0.5f, corner.y - height - 20f), 14f, new Color(1f, 0.86f, 0.3f));
            }
        }

        // 札の中の 1 行の出方: 左から右へすべり込む（戻り値は今の横のずれ、alpha は濃さ）。
        private static float Row(float t, float delay, out float alpha)
        {
            float p = UiEase.Glide(UiEase.Span(t, delay, 0.3f));
            alpha = UiEase.Clamp01(p * 1.5f);
            return -56f * (1f - p);
        }

        // 数の進み（「2 / 3」、技は「Q ✓ E」、振り子は今の速さ）。
        private string ProgressText(TutorialStep step)
        {
            switch (step.Goal)
            {
                case TutorialGoal.HitDummy:
                case TutorialGoal.Guard:
                case TutorialGoal.CollectCoins:
                    return $"{_progress.Count} / {step.Count}";
                case TutorialGoal.UseSkills:
                    return $"{TutorialTexts.KeysOf("Special1", _inputActions)[0]} {(_progress.UsedSpecial1 ? "✓" : "–")}   "
                        + $"{TutorialTexts.KeysOf("Special2", _inputActions)[0]} {(_progress.UsedSpecial2 ? "✓" : "–")}";
                case TutorialGoal.Swing:
                    return $"{_swingBest:0.0} / {step.Speed:0} m/s";
                default:
                    return string.Empty;
            }
        }

        // 指示の 1 行（文とキーの絵。キーの絵は押す拍子に沈む。押し続けるキーは沈んだまま、下に満ちていく線）。幅に収まらなければ縮める。
        private void DrawInstruction(ShapeBrush b, TutorialStep step, float x, float y, float room, float appear)
        {
            PromptDevice device = InputPrompts.Active;
            if (_tokens == null || _tokensFor != step.Id || _tokensDevice != device)
            {
                _tokens = TutorialTexts.Instruction(step.Id, _inputActions);
                _tokensFor = step.Id;
                _tokensDevice = device;
            }
            const float textSize = 17.5f;
            const float keySize = 15f;
            const float keyHeight = 36f;
            const float keyPad = 15f;
            const float gap = 9f;
            float total = 0f;
            foreach (TutorialTexts.Token token in _tokens)
            {
                total += token.IsKey ? HudCanvas.Width(token.Text, keySize) + keyPad * 2f + gap * 2f : HudCanvas.Width(token.Text, textSize);
            }
            float scale = total > room ? room / total : 1f;
            float beat = Mathf.Repeat(Time.unscaledTime, 0.9f);
            foreach (TutorialTexts.Token token in _tokens)
            {
                if (!token.IsKey)
                {
                    HudCanvas.Text(token.Text, x, y + (keyHeight - textSize * scale) * 0.5f, textSize * scale, 0f, WithAlpha(Color.white, appear));
                    x += HudCanvas.Width(token.Text, textSize) * scale;
                    continue;
                }
                x += gap * scale;
                float width = (HudCanvas.Width(token.Text, keySize) + keyPad * 2f) * scale;
                b.Save();
                b.Alpha *= appear;
                float up = LessonBlade.Key(b, x, y, width, keyHeight, token.Hold || beat < 0.16f, token.Hold ? Mathf.Repeat(Time.unscaledTime, 1.2f) / 1.2f : 0f, Accent);
                b.Restore();
                HudCanvas.Text(token.Text, x + width * 0.5f, y + (keyHeight - keySize * scale) * 0.5f + up, keySize * scale, 0.5f, WithAlpha(Skin.Ink, appear));
                x += width + gap * scale;
            }
        }

        // ガードの手順: 的の攻撃が当たる瞬間の前に、頭の上に「!」と、当たる瞬間に「!」まで縮む輪。黄色から始まり、最後の GuardRedTicks は
        // 赤く脈打つ（押す合図。音ゲームの近づく輪と同じ読み方）。
        private void DrawGuardWarning()
        {
            Camera camera = Camera.main;
            if (GuardWarning <= 0f || camera == null || _runner.DummyCount == 0)
            {
                return;
            }
            System.Numerics.Vector3 d = _runner.GetDummyState(0).Position;
            Vector3 screen = camera.WorldToScreenPoint(new Vector3(d.X, d.Y + 2.1f, 0f));
            if (screen.z <= 0f)
            {
                return;
            }
            bool signal = GuardSignal;
            float pulse = signal ? 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 40f) : 1f;
            float scale = HudScale.World;
            float size = Mathf.Lerp(46f, 66f, GuardWarning) * pulse;
            var center = new Vector2(screen.x, Screen.height - screen.y - size * 0.5f * scale);
            Color color = signal ? new Color(1f, 0.22f, 0.18f) : new Color(1f, 0.86f, 0.3f);
            // 縮む輪（当たる瞬間に「!」の大きさになる）。
            float ring = Mathf.Lerp(size * 1.7f, size * 0.72f, GuardWarning);
            ShapeBrush b = HudCanvas.Begin(center);
            b.Scale(scale);
            LessonBlade.Signal(b, size, ring, color, signal);
            HudCanvas.End();
            if (signal)
            {
                HudCanvas.Word(InputPrompts.Resolve(Loc.T("GUARD!", "ガード!")), center + new Vector2(0f, (size * 0.72f + 26f) * scale), 17f * scale, color);
            }
        }

        // 右下: 「Tab ／ SELECT 長押し: スキップ」と、押している間に満ちていく線。
        private void DrawSkip()
        {
            // 明るい空の上でも読めるように、暗い札に載せる。押している間は、札の中を左から色が満ちる。
            string text = InputPrompts.Resolve(Loc.T("Hold Tab / SELECT: skip", "Tab ／ SELECT 長押し: スキップ"));
            float scale = HudScale.Factor;
            float width = (HudCanvas.Width(text, 14f) + 58f) * scale;
            float height = 42f * scale;
            var rect = new Rect(Screen.width - width - 24f * scale, Screen.height - height - 24f * scale, width, height);
            HudPlate.Ink(rect, Accent, 1f, 0.2f, 4f * scale);
            float held = Mathf.Clamp01(_skipHeld / _skipHoldSeconds);
            if (held > 0f)
            {
                HudPlate.Slab(new Rect(rect.x + 4f * scale, rect.y, (rect.width - 4f * scale) * held, rect.height - 4f * scale), Color.Lerp(Accent, Skin.Ink, 0.35f), 1f, held > 0.9f ? 0.2f : 0f);
            }
            HudCanvas.Begin(rect);
            HudCanvas.Text(text, 2f * scale, -5f * scale, 14f * scale, 0.5f, Color.white);
            HudCanvas.End();
        }

        // 手順を終えた瞬間: 「CLEAR!」の札（VerdictAct）の下に、終えた手順の見出しがすべり込む。
        private void DrawClear()
        {
            float age = Time.unscaledTime - _clearAt;
            if (age < 0f || age >= ClearSeconds || _clearTitle.Length == 0)
            {
                return;
            }
            float shown = UiEase.Glide(UiEase.Span(age, 0.12f, 0.28f));
            float leave = UiEase.InCubic(UiEase.Span(age, ClearSeconds - VerdictAct.Exit, VerdictAct.Exit * 0.8f));
            float bottom = (ShapeGraphic.Height * 0.5f - VerdictAct.Y + VerdictAct.Height * 0.5f) * Screen.height / ShapeGraphic.Height;
            float unit = Screen.height / ShapeGraphic.Height;
            HudCanvas.Word(_clearTitle, new Vector2(Screen.width * 0.5f + (-70f * (1f - shown) + 220f * leave) * unit, bottom + 30f * unit), 27f * unit,
                WithAlpha(Color.white, UiEase.Clamp01(shown * 1.4f) * (1f - leave)));
        }

        // 終えた後の札の大きさ。
        private const float CardWidth = 760f;
        private const float CardHeight = 400f;

        // 終えた後の札: 見出し、かかった時間、試合のルールと次にやること、ボタン。
        private void DrawCompletion()
        {
            const float width = CardWidth;
            const float height = CardHeight;
            float t = Time.unscaledTime - _finishedAt - CardDelay;
            if (t < 0f)
            {
                // 「COMPLETE!」の札が去ってから出す（操作は、終えたときから受け付けている）。
                return;
            }
            var rect = new Rect(Screen.width * 0.5f - width * 0.5f, Screen.height * 0.5f - height * 0.5f, width, height);
            // 真ん中の線が左右へ伸び、上下へ開く。文字は上から順に出る。
            float wide = width * UiEase.Expo(UiEase.Span(t, 0f, 0.2f));
            float opened = UiEase.Glide(UiEase.Span(t, 0.1f, 0.34f));
            float tall = height * opened;
            // 線は帯が閉じた高さに出て、開きながら真ん中へ下りる。
            float middle = rect.center.y - DecisionAct.Middle * Screen.height / ShapeGraphic.Height / HudScale.Factor * (1f - opened);
            var card = new Rect(rect.center.x - wide * 0.5f, middle - Mathf.Max(tall, 8f) * 0.5f, wide, Mathf.Max(tall, 8f));
            HudPlate.Ink(card, Accent, 1f, 0.09f, 7f);
            HudCanvas.Begin(rect.center);
            const float half = CardHeight * 0.5f;
            float left = Row(t, 0.2f, out float appear);
            HudCanvas.Text(Loc.T("TUTORIAL COMPLETE", "チュートリアル完了"), left, half - 74f, 31f, 0.5f, WithAlpha(Color.white, appear), width - 160f);
            left = Row(t, 0.25f, out appear);
            int seconds = _progress.TotalTicks / SimTime.TicksPerSecond;
            string time = $"{seconds / 60}:{seconds % 60:00}";
            string skipped = _progress.Skipped > 0 ? Loc.T($"   {_progress.Skipped} skipped", $"　スキップ {_progress.Skipped}") : string.Empty;
            HudCanvas.Text($"TIME {time}{skipped}", left, half - 110f, 15f, 0.5f, WithAlpha(Skin.Gold, appear));
            string[] lines =
            {
                Loc.T("Launch an opponent off the stage for a KO. The last player to hit them gets the credit.",
                    "相手をステージの外へ吹き飛ばすと撃破。"),
                Loc.T("A match is 3 minutes. The most banked coins wins.", "試合時間は3分。確定コインが最も多いプレイヤーの勝利。"),
                Loc.T("Practice against CPUs in VS CPU, or test moves in TRAINING.", "実戦は VS CPU、技の確認は TRAINING で。"),
            };
            for (int i = 0; i < lines.Length; i++)
            {
                left = Row(t, 0.3f + 0.05f * i, out appear);
                float y = half - 164f - i * 40f;
                HudCanvas.Text(lines[i], 74f - width * 0.5f + (y + half) * HudPlate.LeanOf(CardHeight) + left, y, 17f, 0f, WithAlpha(Color.white, appear), width - 190f);
            }
            Row(t, 0.46f, out appear);
            HudCanvas.Text(InputPrompts.Resolve(Loc.T("Enter / A: back to menu    Tab / SELECT: keep practicing", "Enter ／ A: メニューへ　　Tab ／ SELECT: 練習を続ける")),
                0f, 34f - half, 15f, 0.5f, WithAlpha(Accent, appear), width - 160f);
            HudCanvas.End();
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
