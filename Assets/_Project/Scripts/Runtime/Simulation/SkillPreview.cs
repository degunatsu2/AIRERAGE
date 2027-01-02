using System;
using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Preview;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// キャラクター選択の技の説明（F1）に出す、技の動きの見本（docs/23 T10-13、A-2）。鉄拳 8 の技表の実演と同じく、動画ではなく
    /// ゲームそのもので見せる: Core の SkillDemo（台本の入力で 2 人だけの部屋を進める）を毎フレーム進め、試合と同じ表示（CharacterView・
    /// WireView・技の効果の表示）で、画面の外の部屋（Origin）を専用のカメラから絵（Texture）に写す。Q → E → R の順にくり返す。
    /// 技の値を変えても見本は作り直さなくてよい（データから台本を作るので、いつも今の技の動きになる）。
    /// 試合とは別のワールドで、表示だけに使う（記録・通信・効果音はない）。
    /// </summary>
    public sealed class SkillPreview : MonoBehaviour, ISimulationFeed, ICpuRoster, ILocalAimSource
    {
        /// <summary>見本で順に見せる技（Q・E・R。CharacterSelectScreen.SkillSlots と同じ順）。</summary>
        public static readonly AttackSlot[] Slots = { AttackSlot.Special1, AttackSlot.Special2, AttackSlot.Super };

        /// <summary>見本の部屋の床の上面の真ん中（シミュレーションの座標。メニューの背景のステージから十分に離す）。</summary>
        public static readonly System.Numerics.Vector2 Origin = new System.Numerics.Vector2(0f, -2000f);

        // 1 フレームで進めるティックの上限（重いフレームの後に追いつこうとして止まらないように）。
        private const int MaxTicksPerFrame = 4;

        // 新しい見本を始めた直後に、置かれた物を空と知らせるフレームの数（前の見本の物を、表示に消させる。物の番号は見本ごとに 0 から）。
        private const int BlankObjectFrames = 2;

        [Tooltip("部屋・表示・カメラ（止めている間は隠す）")]
        [SerializeField] private GameObject _rig;
        [Tooltip("見本を絵に写すカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("技を出す人と的の表示（2 つ）")]
        [SerializeField] private CharacterView[] _characterViews = new CharacterView[0];
        [SerializeField] private WireView[] _wireViews = new WireView[0];
        [Tooltip("的のキャラクター（STANDARD）")]
        [SerializeField] private CharacterConfigAsset _target;
        [Tooltip("技を出す人と的の色")]
        [SerializeField] private Color[] _colors = { new Color(1f, 0.35f, 0.3f), new Color(0.6f, 0.65f, 0.72f) };
        [Tooltip("絵の大きさ（16:9）")]
        [SerializeField] private Vector2Int _textureSize = new Vector2Int(960, 540);
        [Tooltip("カメラの距離の範囲（m。2 人と置かれた物が入る距離をこの範囲に収める）")]
        [SerializeField] private Vector2 _distance = new Vector2(10f, 18f);
        [Tooltip("映す範囲の周りの余白（m）")]
        [SerializeField] private float _margin = 2.5f;
        [Tooltip("カメラが追う速さ（秒。小さいほど速い）")]
        [SerializeField] private float _follow = 0.35f;
        [Tooltip("次の技の見本を始めるまでの間（秒）")]
        [SerializeField] private float _pauseSeconds = 0.5f;

        private readonly WorldObjects _noObjects = new WorldObjects();
        private CharacterConfigAsset _character;
        private SkillDemo _demo;
        private int _slotIndex;
        private bool _cycle;
        private float _accumulator;
        private float _restartAt = -1f;
        private int _blankFrames;
        private CharacterState[] _previous = new CharacterState[0];
        private RenderTexture _texture;
        private Vector3 _cameraVelocity;
        private bool _fogBefore;
        private bool _hooked;

        /// <summary>見本の絵（再生していなければ null）。</summary>
        public Texture Texture => _character != null ? _texture : null;

        /// <summary>見本を再生しているか。</summary>
        public bool Playing => _character != null;

        /// <summary>見本を見せているキャラクター（再生していなければ null）。</summary>
        public CharacterConfigAsset Character => _character;

        /// <summary>見せている技の番号（Slots の番号。Q が 0）。</summary>
        public int SlotIndex => _slotIndex;

        /// <summary>見せている技（Q・E・R）。</summary>
        public AttackSlot CurrentSlot => Slots[_slotIndex];

        /// <summary>今の見本の進み具合（0〜1）。</summary>
        public float Progress => _demo != null ? (_demo.Finished ? 1f : _demo.Progress) : 0f;

        /// <summary>今の見本（テスト用。再生していなければ null）。</summary>
        public SkillDemo Demo => _demo;

        /// <summary>見本を始めた回数（技を替えるたびに 1 増える。テストと表示の切り替えの合図）。</summary>
        public int Runs { get; private set; }

        public event Action Ticked;

        /// <summary>止めているか（止めている間も絵は写し続けるが、見本は進めない。撮影とテスト用）。</summary>
        public bool Paused { get; set; }

        /// <summary>見本を写すカメラ（撮影とテスト用）。</summary>
        public Camera PreviewCamera => _camera;

        /// <summary>
        /// 見本を ticks ティックだけその場で進め、カメラを合わせて写す（終わったらそれ以上は進めない）。
        /// 止めて（Paused）決まったティックの絵を撮るためのもの。
        /// </summary>
        public void Advance(int ticks)
        {
            if (_demo == null)
            {
                return;
            }
            int stepped = 0;
            for (int i = 0; i < ticks && !_demo.Finished; i++)
            {
                StepOnce();
                stepped++;
            }
            if (_blankFrames > 0)
            {
                _blankFrames = 0;
            }
            if (stepped > 0)
            {
                Ticked?.Invoke();
            }
            FrameCamera(true);
            Render(1f);
        }

        /// <summary>
        /// character の技の見本を、slotIndex の技（Q が 0）から始める。cycle なら Q → E → R をくり返し、そうでなければその技だけをくり返す。
        /// 同じキャラクター・同じ技を見せていれば何もしない。
        /// </summary>
        public void Play(CharacterConfigAsset character, int slotIndex = 0, bool cycle = true)
        {
            if (character == null)
            {
                Stop();
                return;
            }
            slotIndex = Mathf.Clamp(slotIndex, 0, Slots.Length - 1);
            if (_character == character && _slotIndex == slotIndex && _cycle == cycle && _demo != null)
            {
                return;
            }
            _character = character;
            _cycle = cycle;
            EnsureRig();
            Begin(slotIndex);
        }

        /// <summary>見本を止めて隠す（絵は残すが写さない）。</summary>
        public void Stop()
        {
            _character = null;
            _demo = null;
            _restartAt = -1f;
            if (_rig != null && _rig.activeSelf)
            {
                _rig.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (!_hooked)
            {
                RenderPipelineManager.beginCameraRendering += OnBeginCamera;
                RenderPipelineManager.endCameraRendering += OnEndCamera;
                _hooked = true;
            }
        }

        private void OnDisable()
        {
            if (_hooked)
            {
                RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
                RenderPipelineManager.endCameraRendering -= OnEndCamera;
                _hooked = false;
            }
            Stop();
        }

        private void OnDestroy()
        {
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
                _texture = null;
            }
        }

        // 見本のカメラだけ霧を切る（背景のステージの霧が、部屋の色を変えないように）。
        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _camera == null)
            {
                return;
            }
            _fogBefore = RenderSettings.fog;
            RenderSettings.fog = false;
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _camera == null)
            {
                return;
            }
            RenderSettings.fog = _fogBefore;
        }

        private void EnsureRig()
        {
            if (_texture == null)
            {
                _texture = new RenderTexture(Mathf.Max(16, _textureSize.x), Mathf.Max(16, _textureSize.y), 24, RenderTextureFormat.Default)
                {
                    name = "SkillPreview",
                    antiAliasing = 4,
                };
                _texture.Create();
            }
            if (_camera != null)
            {
                _camera.targetTexture = _texture;
                // 描く装置のない実行（-nographics のテストやサーバー）では、絵に写すカメラを描かない（Unity が線を描くところで落ちる）。
                // 見本は進めるので、再生の流れはそのまま確かめられる。
                _camera.enabled = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            }
            if (_rig != null && !_rig.activeSelf)
            {
                _rig.SetActive(true);
            }
        }

        // slotIndex の技の見本を新しく始める。
        private void Begin(int slotIndex)
        {
            _slotIndex = slotIndex;
            _restartAt = -1f;
            _accumulator = 0f;
            try
            {
                _demo = new SkillDemo(_character.Config, Slots[slotIndex], Origin, _target != null ? _target.Config : null);
            }
            catch (Exception exception)
            {
                // 見本を作れないキャラクター（技の値が壊れているなど）は、見本を出さずに知らせる（説明の画面はそのまま使える）。
                Debug.LogError($"技の見本を作れない（{_character.DisplayName} の {Slots[slotIndex]}）。説明だけを出す。");
                Debug.LogException(exception);
                Stop();
                return;
            }
            Runs++;
            _blankFrames = BlankObjectFrames;
            ResetPrevious();
            for (int p = 0; p < _characterViews.Length && p < _demo.World.CharacterCount; p++)
            {
                if (_characterViews[p] != null)
                {
                    _characterViews[p].SetCostume(CharacterOf(p));
                }
            }
            FrameCamera(true);
            Render(1f);
        }

        private void ResetPrevious()
        {
            if (_previous.Length != _demo.World.CharacterCount)
            {
                _previous = new CharacterState[_demo.World.CharacterCount];
            }
            for (int p = 0; p < _previous.Length; p++)
            {
                _previous[p] = _demo.World.GetState(p);
            }
        }

        private void Update()
        {
            if (_character == null)
            {
                return;
            }
            if (Paused)
            {
                if (_demo != null)
                {
                    FrameCamera(false);
                    Render(1f);
                }
                return;
            }
            if (_demo == null || (_restartAt >= 0f && Time.unscaledTime >= _restartAt))
            {
                Begin(_cycle ? (_demo == null ? _slotIndex : (_slotIndex + 1) % Slots.Length) : _slotIndex);
                return;
            }
            if (_blankFrames > 0)
            {
                _blankFrames--;
            }
            int ticks = 0;
            if (_restartAt < 0f)
            {
                _accumulator += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                while (_accumulator >= SimTime.DeltaTime && ticks < MaxTicksPerFrame && !_demo.Finished)
                {
                    StepOnce();
                    _accumulator -= SimTime.DeltaTime;
                    ticks++;
                }
                if (ticks > 0)
                {
                    Ticked?.Invoke();
                }
                if (_demo.Finished)
                {
                    // 終わった: 少し間を置いて次の技（cycle でなければ同じ技）。
                    _accumulator = 0f;
                    _restartAt = Time.unscaledTime + _pauseSeconds;
                }
            }
            FrameCamera(false);
            Render(_restartAt < 0f ? Mathf.Clamp01(_accumulator / SimTime.DeltaTime) : 1f);
        }

        // 前のティックの状態を覚えてから 1 ティック進める（表示の補間のため）。
        private void StepOnce()
        {
            for (int p = 0; p < _previous.Length; p++)
            {
                _previous[p] = _demo.World.GetState(p);
            }
            _demo.Step();
        }

        private void Render(float alpha)
        {
            SimWorld world = _demo.World;
            for (int p = 0; p < _previous.Length && p < _characterViews.Length && p < _wireViews.Length; p++)
            {
                CharacterState current = world.GetState(p);
                CharacterConfig config = world.GetConfig(p);
                CharacterView view = _characterViews[p];
                if (view == null || _wireViews[p] == null)
                {
                    continue;
                }
                view.Render(_previous[p], current, alpha, config.Movement.HalfExtents.ToUnity(), world.Tick);
                view.RenderAction(current, config.Combat, world.Rules.RespawnDelayTicks, config.Movement, config.Skills);
                _wireViews[p].Render(_previous[p], current, alpha, config.Wire, StageZones.IsWireCharged(current, world.ActiveZones), view.WireOrigin);
                bool cloned = SimWorldFeed.TryGetClone(world, p, out CharacterState clone);
                view.RenderClone(cloned, clone, config.Movement.HalfExtents.ToUnity(), world.Tick, _wireViews[p]);
            }
        }

        // 2 人（と部屋の中の置かれた物）が入るように、カメラを寄せる（snap なら追わずにその場所へ）。
        private void FrameCamera(bool snap)
        {
            if (_camera == null || _demo == null)
            {
                return;
            }
            SimWorld world = _demo.World;
            float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
            void Include(System.Numerics.Vector2 point)
            {
                float x = Mathf.Clamp(point.X, Origin.X - SkillDemo.RoomHalfWidth, Origin.X + SkillDemo.RoomHalfWidth);
                float y = Mathf.Clamp(point.Y, Origin.Y, Origin.Y + SkillDemo.RoomHeight);
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
            for (int p = 0; p < world.CharacterCount; p++)
            {
                CharacterState state = world.GetState(p);
                if (state.Combat.IsAway)
                {
                    continue;
                }
                Include(new System.Numerics.Vector2(state.Position.X, state.Position.Y));
                Include(new System.Numerics.Vector2(state.Position.X, state.Position.Y + 2f));
            }
            for (int i = 0; i < world.Objects.Count; i++)
            {
                WorldObject item = world.Objects[i];
                if (!item.Ended)
                {
                    Include(new System.Numerics.Vector2(item.Position.X, item.Position.Y));
                }
            }
            if (left > right)
            {
                Include(Origin);
            }
            float width = right - left + _margin * 2f;
            float height = top - bottom + _margin * 2f;
            float halfFov = _camera.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float aspect = _textureSize.y > 0 ? (float)_textureSize.x / _textureSize.y : 16f / 9f;
            float fitHeight = Mathf.Max(height, width / aspect);
            float distance = Mathf.Clamp(fitHeight * 0.5f / Mathf.Tan(halfFov), _distance.x, _distance.y);
            // 床が画面の下の方に来るように、真ん中を少し上げる（床より下は映さない）。
            float visibleHalf = distance * Mathf.Tan(halfFov);
            float centerY = Mathf.Max((bottom + top) * 0.5f, Origin.Y + visibleHalf - 1.2f);
            var goal = new Vector3((left + right) * 0.5f, centerY + 0.6f, -distance);
            if (snap)
            {
                _camera.transform.position = goal;
                _cameraVelocity = Vector3.zero;
            }
            else
            {
                _camera.transform.position = Vector3.SmoothDamp(_camera.transform.position, goal, ref _cameraVelocity, _follow,
                    float.PositiveInfinity, Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            }
            _camera.transform.rotation = Quaternion.Euler(4f, 0f, 0f);
        }

        // ---- ISimulationFeed（見本のワールド。2 人だけ） ----

        public int CharacterCount => _demo != null ? _demo.World.CharacterCount : 0;
        int ISimulationFeed.LocalCharacter => -1;
        public CharacterState GetState(int index) => _demo.World.GetState(index);
        public CharacterConfig GetConfig(int index) => _demo.World.GetConfig(index);
        public CharacterConfigAsset CharacterOf(int index) => index == SkillDemo.Performer ? _character : _target;
        public CharacterView ViewOf(int index) => index >= 0 && index < _characterViews.Length ? _characterViews[index] : null;

        public string LabelOf(int index) => index == SkillDemo.Performer && _character != null ? _character.DisplayName : "DUMMY";
        public Color ColorOf(int index) => index >= 0 && index < _colors.Length ? _colors[index] : Color.white;
        public int CurrentTick => _demo != null ? _demo.World.Tick : 0;
        MatchRules ISimulationFeed.Rules => _demo?.World.Rules;
        MatchState ISimulationFeed.Match => _demo != null ? _demo.World.Match : MatchState.None;
        CoinField ISimulationFeed.Coins => _demo?.World.Coins.Field;
        WorldObjects ISimulationFeed.Objects => _demo == null ? null : _blankFrames > 0 ? _noObjects : _demo.World.Objects;
        IReadOnlyList<StagePlatform> ISimulationFeed.Platforms => _demo?.World.Platforms;
        IReadOnlyList<StageTrap> ISimulationFeed.Traps => _demo?.World.Traps;
        StageState ISimulationFeed.Stage => _demo?.World.Stage;
        IReadOnlyList<StageZone> ISimulationFeed.Zones => _demo?.World.Zones;
        IReadOnlyList<StageZone> ISimulationFeed.ActiveZones => _demo?.World.ActiveZones;
        bool ISimulationFeed.TryGetClone(int index, out CharacterState clone) => SimWorldFeed.TryGetClone(_demo?.World, index, out clone);

        PlayerStats ISimulationFeed.StatsOf(int index) => SimWorldFeed.StatsOf(_demo?.World, index);
        IReadOnlyList<CoinSpawnPoint> ISimulationFeed.CoinSpawns =>
            _demo != null ? _demo.World.CoinSpawns : (IReadOnlyList<CoinSpawnPoint>)Array.Empty<CoinSpawnPoint>();
        IReadOnlyList<BankSpot> ISimulationFeed.BankSpots =>
            _demo != null ? _demo.World.BankSpots : (IReadOnlyList<BankSpot>)Array.Empty<BankSpot>();

        // ---- ICpuRoster（的は CPU 扱い。照準の矢印は技を出す人だけに出す） ----

        public bool IsCpu(int index) => index != SkillDemo.Performer;

        // ---- ILocalAimSource（技を出す人の台本の照準。フラックの予測線・メーデーのカーソル） ----

        bool ILocalAimSource.TryPeekAim(int index, out System.Numerics.Vector2 aim)
        {
            aim = default;
            if (_demo == null || index != SkillDemo.Performer)
            {
                return false;
            }
            Airerage.Core.Input.PlayerInput input = _demo.PerformerInput;
            aim = input.HasAim ? input.Aim : input.Move;
            return true;
        }

        bool ILocalAimSource.TryGetTargetCursor(int index, out System.Numerics.Vector2 cursor)
        {
            cursor = default;
            return _demo != null && index == SkillDemo.Performer && _demo.TryGetTargetCursor(out cursor);
        }

        Airerage.Core.Physics.ICollisionQuery ILocalAimSource.Collision => _demo?.World.Collision;
        StageBounds? ILocalAimSource.Bounds => _demo?.World.Bounds;
    }
}
