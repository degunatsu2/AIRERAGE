using Airerage.Core.Replay;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 試合の後のリプレイの見せ方（docs/23_quality_up_plan.md T10-11。V-1 決着の場面のスロー・V-2 ハイライト）。
    /// リプレイを見せている間だけ、いつものカメラ（Cinemachine の CinemachineBrain）を止めて、決め手の 2 人に寄ったカメラにする
    /// （スローの間はさらに寄る）。上下に黒い帯（シネマスコープ）を付け、上の帯に「● REPLAY」と場面の名前（FINAL BLOW・HIGHLIGHT と
    /// その人）、下の帯に決め手の数字（何ヒット・ダメージ・撃破）、右下に飛ばす操作。切り替えと決め手の瞬間に白い光（A-6 の光の強さ）。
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
        private int _lastTick = -1;
        private GUIStyle _tag;
        private GUIStyle _title;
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

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _replays = _source as IInstantReplaySource;
            _pause = _source as IPauseTarget;
            if (_feed == null || _replays == null || _camera == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed・IInstantReplaySource）かカメラが設定されていません", this);
                enabled = false;
            }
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
            }
            _lastTick = tick;
            Frame(cut);
        }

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
            if (other >= 0 && other < _replay.World.CharacterCount && !_replay.World.GetState(other).Combat.IsWaitingToRespawn)
            {
                Vector3 otherPosition = Displayed(other);
                float spread = Vector3.Distance(focusPosition, otherPosition);
                if (spread < _pairRange)
                {
                    // 2 人とも入るように、決め手の人寄りの間を映す。
                    target = Vector3.Lerp(focusPosition, otherPosition, 0.4f);
                    distance = Mathf.Clamp(spread * 0.9f + 11f, _distance * 0.8f, _distance * 1.45f);
                }
            }
            target.z = 0f;
            target.y += 1f;
            // スローの間は寄る。場面が進むにつれて少しずつ寄る。
            float slow = _replay.Speed < 1f ? _slowZoom : 1f;
            distance *= slow * Mathf.Lerp(1.04f, 0.96f, _replay.Progress);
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
            float width = Screen.width;
            float height = Screen.height;
            float since = Time.unscaledTime - _shownSince;
            float bar = height * 0.1f * Ease(since / 0.22f);
            Color accent = _feed.ColorOf(_replay.Focus);

            // 上下の黒い帯と、内側の縁の決め手の人の色の線。
            GUI.color = new Color(0f, 0f, 0f, 0.92f);
            GUI.DrawTexture(new Rect(0f, 0f, width, bar), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, height - bar, width, bar), Texture2D.whiteTexture);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(0f, bar - 3f, width, 3f), Texture2D.whiteTexture);
            // 下の帯の縁は、場面の進み具合のバー。
            GUI.color = new Color(1f, 1f, 1f, 0.25f);
            GUI.DrawTexture(new Rect(0f, height - bar, width, 3f), Texture2D.whiteTexture);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(0f, height - bar, width * _replay.Progress, 3f), Texture2D.whiteTexture);

            if (bar > height * 0.06f)
            {
                float pad = height * 0.04f;
                // 上の帯の左: 点滅する赤い丸と REPLAY、スローなら速さ。
                bool blink = Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;
                GUI.color = blink ? new Color(1f, 0.22f, 0.2f) : new Color(1f, 0.22f, 0.2f, 0.25f);
                GameFonts.Label(new Rect(pad, 0f, 60f, bar), "●", _tag);
                GUI.color = Color.white;
                string replayTag = _replay.Speed < 1f ? $"REPLAY  ×{_replay.Speed:0.00}" : "REPLAY";
                GameFonts.Label(new Rect(pad + 34f, 0f, 360f, bar), replayTag, _tag);
                // 上の帯の右: 場面の名前と、その人（名前とキャラクター）。
                string who = Who(_replay.Focus);
                GUI.color = accent;
                GameFonts.Label(new Rect(width * 0.4f, 0f, width * 0.6f - pad, bar * 0.66f), Title, _title);
                GUI.color = new Color(1f, 1f, 1f, 0.85f);
                GameFonts.Label(new Rect(width * 0.4f, bar * 0.56f, width * 0.6f - pad, bar * 0.4f), who, _sub);
                // 下の帯: 決め手の数字（真ん中）と、飛ばす操作（右）。
                GUI.color = Color.white;
                GameFonts.Label(new Rect(0f, height - bar, width, bar), Stats, _statsStyle);
                if (since >= SkipLockSeconds)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.7f);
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
            if (_tag != null)
            {
                return;
            }
            float scale = Mathf.Max(0.6f, Screen.height / 1080f);
            _tag = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(30 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
            _title = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(44 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight });
            _sub = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(22 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight });
            _statsStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(30 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
            _hint = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(20 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight }, Loc.Japanese);
            foreach (GUIStyle style in new[] { _tag, _title, _sub, _statsStyle, _hint })
            {
                style.normal.textColor = Color.white;
                style.clipping = TextClipping.Overflow;
                style.wordWrap = false;
            }
        }

        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }
    }
}
