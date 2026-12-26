using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using SimInput = Airerage.Core.Input.PlayerInput;

namespace Airerage.Runtime.DebugTools
{
    /// <summary>
    /// 練習場の機能（A-3。docs/23 T10-18）。トレーニング（Match_Training の SimulationRunner）だけに置く。
    /// - 位置の保存と呼び出し（1 ／ SELECT + ↑、2 ／ SELECT + ↓）: 全員・コイン・置かれた物・ステージの仕掛け・ティックをまるごと保存し、
    ///   呼び出すとその瞬間に戻る（Rivals of Aether の Save State）。キャラクターを切り替えた後は呼び出せない。
    /// - ダミーの行動の録画と再生（3 ／ SELECT + ←、4 ／ SELECT + →）: 録画の間は、いちばん近いダミーをこの PC の入力で動かし（カメラも
    ///   そのダミーを追う）、自分のキャラクターは止まる。最長 MaxRecordTicks。再生すると、そのダミーが録画した入力をくり返す。
    ///   くり返しの始めにダミーの向きが録画の始めと逆なら、左右を反転して再生する（格闘ゲームの「向きに合わせて再生」）。
    ///   位置を呼び出すと、再生も頭から（保存した場面と録画を組み合わせて、同じ状況を何度も練習できる）。
    /// - 吹っ飛びの予測線（5 ／ SELECT + LB）: だれかがのけぞったら、だれも何も押さなかったときの道のりを先に計算して線で出す
    ///   （スマブラ SP の「ふっとび予測」。撃破されるなら赤く、端に KO）。予測は今の状態を預けて計算し、必ず元に戻す。
    /// - 当たり判定（6 ／ SELECT + RB）: 体の当たり（黄。無敵は緑、ガード中は水色）、出ている攻撃の判定（赤）、置かれた物（オレンジ）を
    ///   線で出す（TrainingOverlay）。
    /// - 技の動きの見せ方（7 ／ SELECT + Y）: アニメ調の動きを持つ技（STORM RUNNER の空中横。docs/26 8.8）を、アニメ調となめらかな動きの
    ///   どちらで見せるか。ほかの遊び方の試合でも同じ（MotionSettings）。
    /// 予測線・当たり判定・動きの見せ方は覚える（PlayerPrefs）。ゲームパッドは SELECT を押している間、キャラクターの操作を止めて
    /// 十字キーと LB ／ RB ／ Y をこの機能に使う。F4（トレーニングの表示）を出している間は、左下に操作の一覧を出す。
    /// 状態は SimulationRunner を通して変えるだけで、試合の規則には触れない（トレーニングだけ。ロールバックへの影響なし）。
    /// </summary>
    public sealed class TrainingTools : MonoBehaviour, IDummyInputSource
    {
        /// <summary>録画できる長さ（ティック。10 秒）【仮】。</summary>
        public const int MaxRecordTicks = 600;

        /// <summary>吹っ飛びの予測を計算する長さの上限（ティック。3 秒）【仮】。</summary>
        public const int TrajectoryMaxTicks = 180;

        private const float MessageSeconds = 2.2f;

        [SerializeField] private SimulationRunner _runner;
        [Tooltip("自分を追うカメラ（録画の間はダミーを追う。なくてもよい）")]
        [SerializeField] private CinemachineCamera _followCamera;
        [Tooltip("ダミーの表示（カメラで追う。SimulationRunner と同じ順）")]
        [SerializeField] private Transform[] _dummyViews = new Transform[0];
        [SerializeField] private TrainingOverlay _overlay;
        [Tooltip("F4 のトレーニングの表示（出している間は操作の一覧も出す。なくてもよい）")]
        [SerializeField] private DebugHud _hud;

        private readonly WorldSnapshot _saved = new WorldSnapshot();
        private readonly List<SimInput> _recording = new List<SimInput>();
        private readonly List<System.Numerics.Vector2> _path = new List<System.Numerics.Vector2>();
        private int[] _lastDamaged = new int[0];
        private Data.CharacterConfigAsset _savedCharacter;
        private bool _hasSaved;
        private int _recordDummy = -1;
        private int _recordFacing = 1;
        private bool _recordingNow;
        private bool _playing;
        private int _cursor;
        private bool _mirror;
        private Transform _cameraTarget;
        private bool _loading;
        private string _message;
        private float _messageAt = float.NegativeInfinity;
        private readonly HudSheet _legend = new HudSheet();
        private static readonly Color Accent = new Color(0.35f, 0.85f, 1f);
        private readonly HudOcclusion.Link _occlusion = new HudOcclusion.Link();

        /// <summary>位置を保存しているか。</summary>
        public bool HasSavedState => _hasSaved;

        /// <summary>ダミーの行動を録画しているか・再生しているか。</summary>
        public bool IsRecording => _recordingNow;
        public bool IsPlaying => _playing;

        /// <summary>録画した長さ（ティック）と、録画・再生しているダミー（0 から。なければ -1）。</summary>
        public int RecordedTicks => _recording.Count;
        public int RecordDummy => _recordDummy;

        /// <summary>最後に出した知らせ（テスト用）。</summary>
        public string LastMessage => _message;

        /// <summary>吹っ飛びの予測線を出すか。</summary>
        public bool TrajectoryEnabled
        {
            get => _overlay != null && _overlay.TrajectoryEnabled;
            set
            {
                if (_overlay == null)
                {
                    return;
                }
                _overlay.TrajectoryEnabled = value;
                SyncDamaged();
            }
        }

        /// <summary>当たり判定を出すか。</summary>
        public bool HitboxesEnabled
        {
            get => _overlay != null && _overlay.HitboxesEnabled;
            set
            {
                if (_overlay == null)
                {
                    return;
                }
                _overlay.HitboxesEnabled = value;
            }
        }

        /// <summary>設定する（テスト用）。</summary>
        public void Configure(SimulationRunner runner, TrainingOverlay overlay, Transform[] dummyViews, CinemachineCamera followCamera = null)
        {
            _runner = runner;
            _overlay = overlay;
            _dummyViews = dummyViews ?? new Transform[0];
            _followCamera = followCamera;
        }

        private void Awake()
        {
            if (_runner == null || _overlay == null)
            {
                Debug.LogError($"{name}: SimulationRunner か TrainingOverlay が設定されていません", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (_runner == null)
            {
                return;
            }
            _runner.Ticked += OnTicked;
            _runner.PlayerReset += OnPlayerReset;
            _runner.DummyInputs = this;
        }

        private void OnDisable()
        {
            if (_runner == null)
            {
                return;
            }
            _runner.Ticked -= OnTicked;
            _runner.PlayerReset -= OnPlayerReset;
            if (ReferenceEquals(_runner.DummyInputs, this))
            {
                _runner.DummyInputs = null;
            }
            if (_recordingNow)
            {
                StopRecording();
            }
            _runner.ToolInputHeld = false;
        }

        private void Start()
        {
            SyncDamaged();
        }

        // --- 位置の保存と呼び出し ---

        /// <summary>今の全状態を保存する。</summary>
        public void SaveState()
        {
            _runner.SaveWorld(_saved);
            _savedCharacter = _runner.PlayerCharacter;
            _hasSaved = true;
            Notify(Loc.T("STATE SAVED", "状態を保存しました"));
        }

        /// <summary>保存した状態に戻す（再生中の録画は頭から）。保存していない・キャラクターが違うなら false。</summary>
        public bool LoadState()
        {
            if (!_hasSaved)
            {
                Notify(Loc.T("NO SAVED STATE", "保存した状態がありません"));
                return false;
            }
            if (_savedCharacter != _runner.PlayerCharacter)
            {
                Notify(Loc.T("SAVED WITH ANOTHER CHARACTER", "キャラクターが異なるため呼び出せません"));
                return false;
            }
            if (_recordingNow)
            {
                StopRecording();
            }
            _loading = true;
            try
            {
                _runner.LoadWorld(_saved);
            }
            finally
            {
                _loading = false;
            }
            _cursor = 0;
            _overlay.ClearTrajectories();
            SyncDamaged();
            Notify(Loc.T("STATE LOADED", "状態を呼び出しました"));
            return true;
        }

        // --- ダミーの行動の録画と再生 ---

        /// <summary>録画を始める・終える。</summary>
        public void ToggleRecording()
        {
            if (_recordingNow)
            {
                StopRecording();
                return;
            }
            int dummy = NearestDummy();
            if (dummy < 0)
            {
                Notify(Loc.T("NO DUMMY TO RECORD", "録画できるダミーがいません"));
                return;
            }
            _playing = false;
            _recording.Clear();
            _recordDummy = dummy;
            _recordFacing = _runner.GetDummyState(dummy).Facing >= 0 ? 1 : -1;
            _recordingNow = true;
            _runner.ControlledDummy = dummy;
            FollowDummy(dummy);
            Notify(Loc.T("RECORDING DUMMY " + (dummy + 1), "ダミー " + (dummy + 1) + " を録画中"));
        }

        /// <summary>録画した行動の再生を始める・止める。</summary>
        public void TogglePlayback()
        {
            if (_recordingNow)
            {
                StopRecording();
            }
            if (_playing)
            {
                _playing = false;
                Notify(Loc.T("PLAYBACK STOPPED", "再生を停止しました"));
                return;
            }
            if (_recording.Count == 0 || _recordDummy < 0)
            {
                Notify(Loc.T("NOTHING RECORDED", "録画がありません"));
                return;
            }
            _playing = true;
            _cursor = 0;
            Notify(Loc.T("PLAYING DUMMY " + (_recordDummy + 1), "ダミー " + (_recordDummy + 1) + " の録画を再生中"));
        }

        /// <summary>IDummyInputSource: 再生しているダミーに、録画した入力を順に渡す（最後まで行ったら頭から）。</summary>
        public bool TryGetDummyInput(int dummy, in CharacterState state, out SimInput input)
        {
            input = default;
            if (!_playing || dummy != _recordDummy || _recording.Count == 0)
            {
                return false;
            }
            if (_cursor <= 0 || _cursor >= _recording.Count)
            {
                _cursor = 0;
                // くり返しの始めに、ダミーの向きが録画の始めと逆なら左右を反転する。
                _mirror = (state.Facing >= 0 ? 1 : -1) != _recordFacing;
            }
            SimInput recorded = _recording[_cursor++];
            input = _mirror ? Mirror(recorded) : recorded;
            return true;
        }

        /// <summary>入力の左右を反転する（移動と照準の横の向き）。</summary>
        public static SimInput Mirror(SimInput input)
        {
            return new SimInput(Negate(input.MoveX), input.MoveY, input.Buttons, Negate(input.AimX), input.AimY, input.AimReach);
        }

        private static sbyte Negate(sbyte value)
        {
            return (sbyte)Mathf.Clamp(-value, -SimInput.AxisMax, SimInput.AxisMax);
        }

        private void StopRecording()
        {
            _recordingNow = false;
            _runner.ControlledDummy = -1;
            RestoreCamera();
            if (_recording.Count > 0)
            {
                string seconds = (_recording.Count / 60f).ToString("0.0");
                Notify(Loc.T($"RECORDED {seconds}s", $"{seconds}秒を録画しました（再生: 4 ／ SELECT + →）"));
            }
            else
            {
                Notify(Loc.T("RECORDING CANCELED", "録画をキャンセルしました"));
            }
        }

        // 自分にいちばん近い、復帰を待っていないダミー（いなければ -1）。
        private int NearestDummy()
        {
            CharacterState me = _runner.PlayerState;
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _runner.DummyCount; i++)
            {
                CharacterState dummy = _runner.GetDummyState(i);
                if (dummy.Combat.IsWaitingToRespawn)
                {
                    continue;
                }
                float distance = System.Numerics.Vector3.DistanceSquared(dummy.Position, me.Position);
                if (distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private void FollowDummy(int dummy)
        {
            if (_followCamera == null || dummy < 0 || dummy >= _dummyViews.Length || _dummyViews[dummy] == null)
            {
                return;
            }
            _cameraTarget = _followCamera.Follow;
            _followCamera.Follow = _dummyViews[dummy];
        }

        private void RestoreCamera()
        {
            if (_followCamera != null && _cameraTarget != null)
            {
                _followCamera.Follow = _cameraTarget;
            }
            _cameraTarget = null;
        }

        // --- ティックごと ---

        private void OnTicked()
        {
            if (_recordingNow)
            {
                _recording.Add(_runner.LastInput);
                if (_recording.Count >= MaxRecordTicks)
                {
                    StopRecording();
                }
            }
            if (_overlay.TrajectoryEnabled)
            {
                WatchLaunches();
            }
        }

        // だれかが新しくのけぞったら、その人の吹っ飛びを予測する（1 ティックに 1 人 1 回まで）。
        private void WatchLaunches()
        {
            ISimulationFeed feed = _runner;
            int count = feed.CharacterCount;
            if (_lastDamaged.Length != count)
            {
                SyncDamaged();
                return;
            }
            for (int i = 0; i < count; i++)
            {
                CharacterState state = feed.GetState(i);
                if (state.Combat.LastDamagedTick == _lastDamaged[i])
                {
                    continue;
                }
                _lastDamaged[i] = state.Combat.LastDamagedTick;
                if (_runner.PredictLaunch(i, TrajectoryMaxTicks, _path, out bool knockedOut))
                {
                    _overlay.SetTrajectory(i, _path, knockedOut);
                }
            }
        }

        private void SyncDamaged()
        {
            if (_runner == null || !_runner.enabled)
            {
                return;
            }
            ISimulationFeed feed = _runner;
            int count = feed.CharacterCount;
            if (_lastDamaged.Length != count)
            {
                _lastDamaged = new int[count];
            }
            for (int i = 0; i < count; i++)
            {
                _lastDamaged[i] = feed.GetState(i).Combat.LastDamagedTick;
            }
        }

        private void OnPlayerReset()
        {
            if (_loading)
            {
                return;
            }
            // 位置のリセット（Backspace）・キャラクターの切り替え: 録画は終え、再生は頭から、予測線は消す。
            if (_recordingNow)
            {
                StopRecording();
            }
            _cursor = 0;
            _overlay.ClearTrajectories();
            SyncDamaged();
        }

        // --- 操作 ---

        private void Update()
        {
            if (!_runner.enabled)
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool select = pad != null && pad.selectButton.isPressed;
            // ゲームパッドの SELECT を押している間は、キャラクターの操作を止める（十字キーと LB ／ RB をこの機能に使う）。
            _runner.ToolInputHeld = select;
            // 一時停止のメニューを開いている間は受け付けない。
            if (_runner.InputBlocked)
            {
                return;
            }
            if (Pressed(keyboard, Key.Digit1) || (select && pad.dpad.up.wasPressedThisFrame))
            {
                SaveState();
            }
            if (Pressed(keyboard, Key.Digit2) || (select && pad.dpad.down.wasPressedThisFrame))
            {
                LoadState();
            }
            if (Pressed(keyboard, Key.Digit3) || (select && pad.dpad.left.wasPressedThisFrame))
            {
                ToggleRecording();
            }
            if (Pressed(keyboard, Key.Digit4) || (select && pad.dpad.right.wasPressedThisFrame))
            {
                TogglePlayback();
            }
            if (Pressed(keyboard, Key.Digit5) || (select && pad.leftShoulder.wasPressedThisFrame))
            {
                TrajectoryEnabled = !TrajectoryEnabled;
                Notify(TrajectoryEnabled ? Loc.T("TRAJECTORY ON", "吹き飛びの予測線: ON") : Loc.T("TRAJECTORY OFF", "吹き飛びの予測線: OFF"));
            }
            if (Pressed(keyboard, Key.Digit6) || (select && pad.rightShoulder.wasPressedThisFrame))
            {
                HitboxesEnabled = !HitboxesEnabled;
                Notify(HitboxesEnabled ? Loc.T("HITBOXES ON", "当たり判定: ON") : Loc.T("HITBOXES OFF", "当たり判定: OFF"));
            }
            if (Pressed(keyboard, Key.Digit7) || (select && pad.buttonNorth.wasPressedThisFrame))
            {
                MotionSettings.Anime = !MotionSettings.Anime;
                Notify(MotionSettings.Anime ? Loc.T("AIR SIDE: ANIME", "空中横の動き: アニメ調") : Loc.T("AIR SIDE: SMOOTH", "空中横の動き: なめらか"));
            }
        }

        private static bool Pressed(Keyboard keyboard, Key key)
        {
            return keyboard != null && keyboard[key].wasPressedThisFrame;
        }

        private void Notify(string message)
        {
            _message = message;
            _messageAt = Time.unscaledTime;
        }

        private void OnDestroy()
        {
            _legend.Dispose();
        }

        // --- 表示（左下） ---

        private void OnGUI()
        {
            if (!_runner.enabled || Event.current.type != EventType.Repaint || !HudFade.Revealed)
            {
                return;
            }
            Color previous = GUI.color;
            // オプションの HUD SIZE で、左下の角を軸に大きくする（HudScale）。
            Matrix4x4 matrix = HudScale.Begin(new Vector2(0f, Screen.height));
            float bottom = Screen.height - 24f;
            bool legend = _hud == null || _hud.Visible;
            if (legend)
            {
                bottom = DrawLegend(bottom) - 8f;
            }
            DrawStatus(bottom);
            GUI.matrix = matrix;
            GUI.color = previous;
        }

        // 操作の一覧（下の辺を bottom にそろえる）。上の辺の y を返す。
        private float DrawLegend(float bottom)
        {
            bool pad = InputPrompts.Active == PromptDevice.Gamepad;
            string[] keys = pad
                ? new[] { "SELECT+↑", "SELECT+↓", "SELECT+←", "SELECT+→", "SELECT+LB", "SELECT+RB", "SELECT+Y" }
                : new[] { "1", "2", "3", "4", "5", "6", "7" };
            string[] labels =
            {
                Loc.T("Save state", "状態の保存"),
                Loc.T("Load state", "状態の呼び出し"),
                Loc.T("Record dummy", "ダミーの録画"),
                Loc.T("Play recording", "録画の再生"),
                Loc.T("Launch trajectory", "吹き飛びの予測線"),
                Loc.T("Hitboxes", "当たり判定"),
                Loc.T("STORM RUNNER air side", "STORM RUNNER 空中横"),
            };
            string[] states =
            {
                _hasSaved ? "✓" : string.Empty,
                string.Empty,
                _recordingNow ? "REC" : _recording.Count > 0 ? (_recording.Count / 60f).ToString("0.0") + "s" : string.Empty,
                _playing ? "ON" : "OFF",
                TrajectoryEnabled ? "ON" : "OFF",
                HitboxesEnabled ? "ON" : "OFF",
                MotionSettings.Anime ? Loc.T("ANIME", "アニメ調") : Loc.T("SMOOTH", "なめらか"),
            };
            const float width = 390f;
            const float rowHeight = 25f;
            float keyWidth = pad ? 92f : 26f;
            float height = 46f + rowHeight * labels.Length + 14f;
            var panel = new Rect(16f, bottom - height, width, height);
            HudFade.Begin(_occlusion.AlphaFor(this, 0, HudScale.ToScreen(panel)));
            HudKey key = new HudKey().Add(pad).Add(Loc.Japanese);
            foreach (string state in states)
            {
                key = key.Add(state);
            }
            if (HudCanvas.Begin(_legend, key, new Vector2(panel.x, panel.yMax), out ShapeBrush b))
            {
                float lean = HudPlate.LeanOf(height);
                b.Save();
                b.Move(width * 0.5f, height * 0.5f);
                HudPlate.Paint(b, width, height, Skin.Ink, Accent, 0.08f, HudPlate.Edge);
                b.Restore();
                float top = height - 32f;
                HudCanvas.Text("TRAINING", 22f + top * lean, top, 15f, 0f, Accent, 0f, 0.06f);
                for (int i = 0; i < labels.Length; i++)
                {
                    float y = height - 46f - rowHeight * (i + 0.5f);
                    float left = 22f + y * lean;
                    float right = width - (height - y) * lean - 14f;
                    b.Slant(left + keyWidth * 0.5f, y, keyWidth, 19f, Skin.Lean, Skin.Paper);
                    HudCanvas.Text(keys[i], left + keyWidth * 0.5f, y - 5f, 10.5f, 0.5f, Skin.Ink, keyWidth - 10f);
                    bool on = states[i] == "ON" || states[i] == "✓";
                    Color stateColor = on ? new Color(0.45f, 1f, 0.6f) : states[i] == "REC" ? new Color(1f, 0.35f, 0.3f) : new Color(0.62f, 0.68f, 0.8f);
                    if (states[i] == "✓")
                    {
                        HudGlyphs.Check(b, right - 8f, y, 15f, stateColor);
                    }
                    else
                    {
                        HudCanvas.Text(states[i], right, y - 5f, 10.5f, 1f, stateColor);
                    }
                    HudCanvas.Text(labels[i], left + keyWidth + 13f, y - 5.5f, 11.5f, 0f, Color.white, right - left - keyWidth - 86f);
                }
            }
            HudCanvas.End();
            HudFade.End();
            return panel.y;
        }

        // 録画・再生の状態と、最後の知らせ（下の辺を bottom にそろえる）。
        private void DrawStatus(float bottom)
        {
            float y = bottom - 16f;
            if (_recordingNow)
            {
                // 録画中は赤い丸が点滅し、残りの長さのゲージ。
                float blink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
                string seconds = (_recording.Count / 60f).ToString("0.0");
                ShapeBrush b = HudCanvas.Begin(new Vector2(28f, y));
                b.Regular(Vector2.zero, 10f, 16, 0f, Skin.Ink);
                b.Regular(Vector2.zero, 7f, 16, 0f, Color.Lerp(Skin.Ink, new Color(1f, 0.25f, 0.22f), 0.45f + 0.55f * blink));
                HudCanvas.End();
                HudCanvas.Word($"REC  {seconds}s / {MaxRecordTicks / 60}s   DUMMY {_recordDummy + 1}", new Vector2(46f, y), 14f, new Color(1f, 0.45f, 0.4f), 0f);
                HudPlate.Bar(new Vector2(144f, y + 20f), 240f, 6f, _recording.Count / (float)MaxRecordTicks, new Color(1f, 0.35f, 0.3f));
                y -= 40f;
            }
            else if (_playing)
            {
                HudCanvas.Word($"PLAY  DUMMY {_recordDummy + 1}", new Vector2(20f, y), 14f, new Color(0.45f, 1f, 0.6f), 0f);
                y -= 32f;
            }
            float age = Time.unscaledTime - _messageAt;
            if (_message != null && age < MessageSeconds)
            {
                HudCanvas.Word(_message, new Vector2(20f, y), 14.5f, new Color(1f, 1f, 1f, Mathf.Clamp01((MessageSeconds - age) / 0.4f)), 0f);
            }
        }
    }
}
