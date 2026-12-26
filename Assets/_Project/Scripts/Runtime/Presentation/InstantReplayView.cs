using Airerage.Core.Replay;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 試合の後のリプレイの見せ方（docs/23_quality_up_plan.md T10-11。V-1 決着の場面のスロー・V-2 ハイライト）。
    /// リプレイを見せている間だけ、いつものカメラ（Cinemachine の CinemachineBrain）を止めて、決め手の 2 人に寄ったカメラにする
    /// （スローの間はさらに寄る）。上下の帯・「REPLAY」の札・場面の名前（FINAL BLOW・HIGHLIGHT）・決め手の瞬間の動きは、図形の演出
    /// （ReplayAct。docs/15 6.80）。その中に、上の帯はその人の名前、下の帯は決め手の数字（何ヒット・ダメージ・撃破）と飛ばす操作の文字を
    /// 重ねる。切り替えと決め手の瞬間に白い光（A-6 の光の強さ）。
    /// Enter ／ ゲームパッドの A（南のボタン）で飛ばす（一時停止の間と、場面の始めの 0.5 秒は受け付けない）。
    /// 表示だけで、シミュレーションには何も書かない（MatchIntroCamera と同じカメラの借り方）。
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class InstantReplayView : MonoBehaviour
    {
        /// <summary>場面の始めから飛ばす操作を受け付けるまでの秒（試合の終わりに押していたボタンで飛ばさない）。</summary>
        public const float SkipLockSeconds = 0.5f;

        [Tooltip("状態を読む相手（ISimulationFeed と IInstantReplaySource）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("動かすカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("止めるいつものカメラの仕組み（CinemachineBrain）")]
        [SerializeField] private Behaviour _brain;
        [Tooltip("切り替えの音を鳴らす相手（なくてもよい）")]
        [SerializeField] private GameAudio _audio;
        [Tooltip("ふつうのときのカメラの距離（m）")]
        [SerializeField] private float _distance = 17f;
        [Tooltip("スローの間のカメラの距離の割合")]
        [SerializeField] private float _slowZoom = 0.78f;
        [Tooltip("2 人を一緒に映す距離の上限（m。離れたら決め手の人だけを映す）")]
        [SerializeField] private float _pairRange = 22f;

        // 上下の黒い帯の間は、画面の高さの 8 割。人の真ん中から帯と画面の端までは、これだけ（m）空けておく。
        private const float ClearHeight = 0.8f;
        private const float Room = 1.6f;
        // 2 人を収めるために引く距離の上限（ふつうの距離の倍数）。
        private const float WidestPair = 1.9f;

        private ISimulationFeed _feed;
        private IInstantReplaySource _replays;
        private IPauseTarget _pause;
        private InstantReplay _replay;
        private InstantReplayStage _shownStage = InstantReplayStage.Done;
        private bool _directing;
        private Vector3 _homePosition;
        private Quaternion _homeRotation;
        private float _homeFov;
        private Vector3 _target;
        private float _currentDistance;
        private float _shownSince;
        private float _flashAt = -10f;
        private float _impactAt = -10f;
        private bool _hasImpact;
        private int _lastTick = -1;
        private ActLayer _layer;
        private readonly ReplayAct _act = new ReplayAct();
        private System.Action<ShapeBrush, float> _paint;
        private GUIStyle _sub;
        private GUIStyle _hint;

        /// <summary>カメラを動かしているか（テスト用）。</summary>
        public bool Directing => _directing;

        /// <summary>今見せている場面の名前（テスト用。FINAL BLOW ／ HIGHLIGHT ／ 空）。</summary>
        public string Title { get; private set; } = string.Empty;

        /// <summary>下の帯の決め手の数字（テスト用）。</summary>
        public string Stats { get; private set; } = string.Empty;

        /// <summary>飛ばした回数（テスト用）。</summary>
        public int Skips { get; private set; }

        /// <summary>決め手の瞬間の動きを見せた回数（テスト用）。</summary>
        public int Impacts { get; private set; }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _replays = _source as IInstantReplaySource;
            _pause = _source as IPauseTarget;
            if (_feed == null || _replays == null || _camera == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed・IInstantReplaySource）かカメラが設定されていません", this);
                enabled = false;
                return;
            }
            // 試合の図形の演出（撃破の柱など）より手前。
            _layer = ActLayer.Create(this, "ReplayActs", ActOrder.Replay);
            _paint = Paint;
        }

        private void OnDisable()
        {
            Release();
        }

        private void Update()
        {
            _replay = _replays.InstantReplay;
            if (_replay == null || !_replay.Showing || !_replay.CanSkip)
            {
                return;
            }
            bool paused = _pause != null && (_pause.InputBlocked || _pause.SpeedScale <= 0f);
            if (paused || Time.unscaledTime - _shownSince < SkipLockSeconds)
            {
                return;
            }
            if (SkipPressed())
            {
                Skips++;
                _replay.Skip();
            }
        }

        private void LateUpdate()
        {
            _replay = _replays.InstantReplay;
            bool showing = _replay != null && _replay.Showing;
            if (!showing)
            {
                if (_directing && _shownStage == InstantReplayStage.FinalBlow)
                {
                    // 決着の場面から試合の画面へ戻る: 白い光の中で FINISH の札（V-1）。
                    _flashAt = Time.unscaledTime;
                }
                Release();
                _shownStage = InstantReplayStage.Done;
                Title = string.Empty;
                Stats = string.Empty;
                return;
            }
            bool cut = false;
            if (!_directing)
            {
                Capture();
                cut = true;
            }
            if (_replay.Stage != _shownStage)
            {
                // 新しい場面: カメラは寄った所へ切り替え、白い光と風の音。
                _shownStage = _replay.Stage;
                _shownSince = Time.unscaledTime;
                _flashAt = Time.unscaledTime;
                _hasImpact = false;
                _lastTick = _replay.World.Tick;
                cut = true;
                Describe();
                if (_audio != null)
                {
                    _audio.Play(SoundId.UiWhoosh);
                }
            }
            int tick = _replay.World.Tick;
            int impact = _replay.Impact;
            if (impact >= 0 && _lastTick < impact && tick >= impact)
            {
                _flashAt = Time.unscaledTime;
                _impactAt = Time.unscaledTime;
                _hasImpact = true;
                Impacts++;
            }
            _lastTick = tick;
            Frame(cut);
            _layer.Draw(_paint);
            // 上下の帯の中の文字に、キャラクターのそばの文字（CHARGE! など）を重ねない。円形ゲージの名前の札も、見せている間は付けない。
            float unit = Screen.height / ShapeGraphic.Height;
            float half = ReplayAct.Height(SinceImpact) * 0.5f * unit;
            HudFade.CoverLabels(new Vector2(Screen.width * 0.5f, half), Screen.width, half);
            HudFade.CoverLabels(new Vector2(Screen.width * 0.5f, Screen.height - half), Screen.width, half);
            HudFade.SetGaugeNames(false);
        }

        private void Paint(ShapeBrush b, float width)
        {
            if (_replay == null)
            {
                return;
            }
            _act.Paint(b, width, new ReplayAct.Look
            {
                Title = Title,
                Color = _feed.ColorOf(_replay.Focus),
                Time = Time.unscaledTime - _shownSince,
                Since = SinceImpact,
                Progress = _replay.Progress,
                Slow = _replay.Speed < 1f,
                Flash = AccessibilitySettings.Current.Flash01,
            });
        }

        // 決め手の瞬間からの秒（まだなら負）。
        private float SinceImpact => _hasImpact ? Time.unscaledTime - _impactAt : -1f;

        // 場面の名前と、下の帯の数字。
        private void Describe()
        {
            if (_replay.Stage == InstantReplayStage.FinalBlow)
            {
                FinalMoment final = _replay.Final;
                Title = final.Kind == FinalMomentKind.Bank ? "WINNING RUN" : "FINAL BLOW";
                Stats = final.Kind == FinalMomentKind.Bank
                    ? $"{_feed.LabelOf(final.Focus)}  ·  {Loc.T("REACHED THE BANK", "拠点へ到達")}"
                    : $"{_feed.LabelOf(final.Focus)}  ▶  {_feed.LabelOf(final.Other)}";
                return;
            }
            MatchHighlight highlight = _replay.Highlight;
            Title = "HIGHLIGHT";
            Stats = HighlightStats(highlight);
        }

        /// <summary>ハイライトの下の帯の数字（「7 HITS · 42 DMG · KO ×2」など。ないものは出さない）。</summary>
        public static string HighlightStats(in MatchHighlight highlight)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (highlight.MaxHits >= 2)
            {
                parts.Add($"{highlight.MaxHits} HITS");
            }
            if (highlight.Damage > 0)
            {
                parts.Add($"{highlight.Damage} DMG");
            }
            if (highlight.Knockouts > 0)
            {
                parts.Add(highlight.Knockouts > 1 ? $"KO ×{highlight.Knockouts}" : "KO");
            }
            if (highlight.Fatals > 0)
            {
                parts.Add(highlight.Fatals > 1 ? $"FATAL ×{highlight.Fatals}" : "FATAL");
            }
            if (highlight.Jackpots > 0)
            {
                parts.Add("JACKPOT");
            }
            if (highlight.Banked > 0)
            {
                parts.Add($"+{highlight.Banked} BANK");
            }
            if (highlight.LeadChange)
            {
                parts.Add(Loc.T("TAKES THE LEAD", "首位に浮上"));
            }
            return string.Join("  ·  ", parts);
        }

        private void Capture()
        {
            Transform cam = _camera.transform;
            _homePosition = cam.position;
            _homeRotation = cam.rotation;
            _homeFov = _camera.fieldOfView;
            if (_brain != null)
            {
                _brain.enabled = false;
            }
            _directing = true;
        }

        private void Release()
        {
            HudFade.SetGaugeNames(true);
            if (!_directing)
            {
                return;
            }
            _directing = false;
            if (_camera == null)
            {
                // 見せている途中でシーンを閉じた（カメラが先に壊された）。戻す相手がいない。
                return;
            }
            _camera.transform.SetPositionAndRotation(_homePosition, _homeRotation);
            _camera.fieldOfView = _homeFov;
            if (_brain != null)
            {
                _brain.enabled = true;
            }
        }

        /// <summary>画面の真ん中から offset（m）離れた人が、上下の帯の間と画面の左右に収まる、カメラの距離（m）。</summary>
        public static float DistanceToFit(Vector2 offset, float fieldOfView, float aspect)
        {
            float slope = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            return Mathf.Max((Mathf.Abs(offset.y) + Room) / (slope * ClearHeight), (Mathf.Abs(offset.x) + Room) / (slope * aspect));
        }

        /// <summary>距離 distance（m）のカメラの狙い target を、at にいる人が帯の下や画面の外に入らない所まで寄せる。</summary>
        public static Vector3 KeepInside(Vector3 target, Vector3 at, float distance, float fieldOfView, float aspect)
        {
            float slope = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            float high = Mathf.Max(0f, distance * slope * ClearHeight - Room);
            float wide = Mathf.Max(0f, distance * slope * aspect - Room);
            target.x = Mathf.Clamp(target.x, at.x - wide, at.x + wide);
            target.y = Mathf.Clamp(target.y, at.y - high, at.y + high);
            return target;
        }

        // 決め手の人（と近くにいる相手）に寄る。cut なら滑らかにせずにその位置へ。
        private void Frame(bool cut)
        {
            int focus = _replay.Focus;
            int other = _replay.Other;
            if (focus < 0 || focus >= _replay.World.CharacterCount)
            {
                return;
            }
            Vector3 focusPosition = Displayed(focus);
            Vector3 target = focusPosition;
            float distance = _distance;
            float fit = 0f;
            if (other >= 0 && other < _replay.World.CharacterCount && !_replay.World.GetState(other).Combat.IsWaitingToRespawn)
            {
                Vector3 otherPosition = Displayed(other);
                float spread = Vector3.Distance(focusPosition, otherPosition);
                // 2 人とも入るように、決め手の人寄りの間を映す（上下に離れていると、横に離れているときより遠くへ引く）。
                Vector3 between = Vector3.Lerp(focusPosition, otherPosition, 0.4f);
                float needed = DistanceToFit(otherPosition - between - Vector3.up, _homeFov, _camera.aspect);
                if (spread < _pairRange && needed <= _distance * WidestPair)
                {
                    target = between;
                    fit = needed;
                    distance = Mathf.Clamp(spread * 0.9f + 11f, _distance * 0.8f, _distance * 1.45f);
                }
            }
            target.z = 0f;
            target.y += 1f;
            // スローの間は寄る。場面が進むにつれて少しずつ寄る。
            float slow = _replay.Speed < 1f ? _slowZoom : 1f;
            distance = Mathf.Max(distance * slow * Mathf.Lerp(1.04f, 0.96f, _replay.Progress), fit);
            float dt = Time.unscaledDeltaTime;
            if (cut)
            {
                _target = target;
                _currentDistance = distance;
            }
            else
            {
                _target = Vector3.Lerp(_target, target, 1f - Mathf.Exp(-7f * dt));
                _currentDistance = Mathf.Lerp(_currentDistance, distance, 1f - Mathf.Exp(-4f * dt));
            }
            // 速く動いた人にカメラが遅れても、黒い帯の下へは入れない。
            _target = KeepInside(_target, focusPosition, _currentDistance, _homeFov, _camera.aspect);
            Vector3 forward = _homeRotation * Vector3.forward;
            _camera.transform.SetPositionAndRotation(_target - forward * _currentDistance, _homeRotation);
            _camera.fieldOfView = _homeFov;
        }

        // 人 index の表示の位置（直前と今のティックを補間）。
        private Vector3 Displayed(int index)
        {
            CharacterState previous = _replay.PreviousOf(index);
            CharacterState current = _replay.World.GetState(index);
            return Vector3.Lerp(previous.Position.ToUnity(), current.Position.ToUnity(), _replay.Alpha);
        }

        private static bool SkipPressed()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                return true;
            }
            foreach (Gamepad gamepad in Gamepad.all)
            {
                if (gamepad.buttonSouth.wasPressedThisFrame)
                {
                    return true;
                }
            }
            return false;
        }

        private void OnGUI()
        {
            if (!_directing || _replay == null || !_replay.Showing || Title.Length == 0)
            {
                DrawFlash();
                return;
            }
            EnsureStyles();
            Color previous = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            float width = Screen.width;
            float height = Screen.height;
            float unit = height / 1080f;
            float since = Time.unscaledTime - _shownSince;
            float shown = ReplayAct.TextIn(since);
            if (shown > 0f)
            {
                // 帯の中の文字（帯・札・場面の名前は ReplayAct）。どれも、帯の中ですべり込む。
                float bar = ReplayAct.Band * unit;
                float pad = 44f * unit;
                float slide = 60f * unit * (1f - shown);
                float push = (ReplayAct.Height(SinceImpact) - ReplayAct.Band) * unit;
                // 上の帯の右: 場面の名前の下に、その人（名前とキャラクター）。
                GUI.color = new Color(1f, 1f, 1f, 0.85f * shown);
                GameFonts.Label(new Rect(width * 0.4f + slide, bar * 0.6f, width * 0.6f - pad, bar * 0.36f), Who(_replay.Focus), _sub);
                // 下の帯: 決め手の数字（真ん中。決め手の瞬間に大きく跳ねる）と、飛ばす操作（右）。
                float pop = _hasImpact ? 0.35f * Mathf.Exp(-9f * SinceImpact) : 0f;
                var stats = new Rect(-slide, height - bar - push * 0.5f, width, bar);
                GUI.matrix = matrix * HudScale.Around(stats.center, 1f + pop);
                GUI.color = new Color(1f, 1f, 1f, shown);
                GameFonts.Label(stats, Stats, _statsStyle);
                GUI.matrix = matrix;
                if (since >= SkipLockSeconds)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.7f * UiEase.OutCubic((since - SkipLockSeconds) / 0.2f));
                    GameFonts.Label(new Rect(width * 0.6f, height - bar, width * 0.4f - pad, bar), Loc.T("SKIP  ▶▶  Enter / Ⓐ", "スキップ  ▶▶  Enter / Ⓐ"), _hint);
                }
            }

            DrawFlash();
            GUI.color = previous;
        }

        // 切り替えと決め手の瞬間の白い光（A-6 の光の強さで弱める）。
        private void DrawFlash()
        {
            float flash = 1f - (Time.unscaledTime - _flashAt) / 0.3f;
            if (flash <= 0f || flash > 1f)
            {
                return;
            }
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.5f * flash * flash * AccessibilitySettings.Current.Flash01);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        // 「P1 · STORM RUNNER」。
        private string Who(int index)
        {
            CharacterConfigAsset character = _feed.CharacterOf(index);
            string label = _feed.LabelOf(index);
            return character != null ? $"{label}  ·  {character.DisplayName}" : label;
        }

        private GUIStyle _statsStyle;

        private void EnsureStyles()
        {
            if (_sub != null)
            {
                return;
            }
            float scale = Mathf.Max(0.6f, Screen.height / 1080f);
            _sub = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(22 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight });
            _statsStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(30 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
            _hint = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(20 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight }, Loc.Japanese);
            foreach (GUIStyle style in new[] { _sub, _statsStyle, _hint })
            {
                style.normal.textColor = Color.white;
                style.clipping = TextClipping.Overflow;
                style.wordWrap = false;
            }
        }
    }
}
