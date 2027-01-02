using System;
using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;
using Airerage.Runtime.Data;
using Airerage.Runtime.Input;
using Airerage.Runtime.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using SimInput = Airerage.Core.Input.PlayerInput;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// シミュレーションを固定ティック（60Hz）で進め、表示を更新する（docs/03_architecture.md 4.1）。
    /// Update で経過時間をためて、1/60 秒ごとに SimWorld.Step を呼ぶ。表示は直前と現在のティックの状態を補間する。
    /// プロトタイプでは、操作するキャラクター1人と、攻撃を当てて試すためのダミー（入力なしでその場に立つ。
    /// docs/11_combat_plan.md T3-2）を動かす。位置のリセット（R）でダミーも出現位置に戻す。
    /// シーンにステージの範囲（KnockoutBounds）があれば、外に出たキャラクターは撃破されて出現位置に戻る（T3-3）。
    /// シーンにギミック（StageZoneAuthoring）、コインの出現地点（CoinSpawnAuthoring）、拠点の候補（BankSpotAuthoring）があれば、それも使う。
    /// </summary>
    public sealed class SimulationRunner : MonoBehaviour, ISimulationFeed, IPauseTarget, ILocalAimSource, ILocalItemMenu
    {
        // 1フレームで進める最大のティック数。処理が遅れたときに追いつこうとして、さらに遅れるのを防ぐ（技術的な上限）。
        private const int MaxTicksPerFrame = 5;

        // ダミーに攻撃させるときの間隔（ティック。デバッグ用。ガードを試すため）。
        public const int DummyAttackIntervalTicks = 90;

        [Tooltip("操作するキャラクターの初めのキャラクター。ダミーもこのキャラクター")]
        [SerializeField] private CharacterConfigAsset _character;
        [Tooltip("操作するキャラクターを切り替えられる一覧（デバッグ。F3。なくてもよい。docs/13 T5-5）")]
        [SerializeField] private CharacterRoster _roster;
        [Tooltip("前に選んだキャラクター（PlayerPrefs。オンラインの待機所と同じ）で始め、F3 で変えたら覚える（トレーニング。docs/15 T6-6）")]
        [SerializeField] private bool _rememberCharacter;
        [SerializeField] private InputActionAsset _inputActions;
        [Tooltip("出現位置（なければ、読み込んだステージのシーンの SpawnPointAuthoring の 1 番目。docs/15 T6-2）")]
        [SerializeField] private Transform _spawnPoint;
        [Tooltip("地形として読み込むコライダーの層")]
        [SerializeField] private LayerMask _terrainMask = 1;
        [Tooltip("マウスポインターでの照準に使うカメラ")]
        [SerializeField] private Camera _camera;
        [SerializeField] private CharacterView _characterView;
        [SerializeField] private WireView _wireView;
        [SerializeField] private AimIndicatorView _aimIndicator;
        [Tooltip("ダミーの出現位置（攻撃を当てて試す相手。入力なし。なければ、ステージの SpawnPointAuthoring の 2 番目から表示の数だけ）")]
        [SerializeField] private Transform[] _dummySpawns = new Transform[0];
        [Tooltip("ダミーの表示（出現位置と同じ数・順番）")]
        [SerializeField] private CharacterView[] _dummyViews = new CharacterView[0];
        [Tooltip("撃破されてから復帰するまでの秒数（0 ならルールの初めの値。チュートリアルは短くして、すぐやり直せるようにする）")]
        [SerializeField] private float _respawnDelaySeconds;

        private SimInput[] _inputs = new SimInput[1];
        private CharacterState[] _previousDummies = new CharacterState[0];
        // 100 枚のコインを取った人に JACKPOT の演出を出す（2026-11-25 の要望）。
        private readonly JackpotPickupWatch _jackpotWatch = new JackpotPickupWatch();
        private Vector3 _playerSpawn;
        private Vector3[] _dummySpawnPositions = new Vector3[0];
        private SimWorld _world;
        private InputSystemAdapter _input;
        private int _player;
        private CharacterState _previous;
        private CharacterConfigAsset _playerCharacter;
        // 自分の衣装の色違い（V-14。キャラクター選択で決めてプロフィールに残した色。キャラクターを替えたら読み直す）。
        private CharacterConfigAsset _paletteOf;
        private int _playerPalette;
        private int _rosterIndex;
        private float _accumulator;
        private bool _dummiesAttack;
        private int _dummyAttackTicks;
        private bool _inputBlocked;
        private bool _toolInputHeld;
        // A-3: 吹っ飛びの予測（PredictLaunch）の間、今の状態を預けておく所。
        private readonly WorldSnapshot _predictSnapshot = new WorldSnapshot();
        private SimInput[] _neutralInputs = new SimInput[0];

        /// <summary>操作するキャラクターの1ティックが終わるたびに、その状態を通知する（計測などのデバッグ機能用）。</summary>
        public event Action<CharacterState> PlayerTicked;

        /// <summary>操作するキャラクターの位置をリセットしたときに通知する。</summary>
        public event Action PlayerReset;

        /// <summary>1ティック進めるたびに、全員を進めた後に通知する（効果音など、状態の変化を見る表示用）。</summary>
        public event Action Ticked;

        /// <summary>操作するキャラクターの調整値（値はシミュレーションと共有している）。</summary>
        public CharacterConfig PlayerConfig => _playerCharacter.Config;

        /// <summary>操作するキャラクターのアセット（F3 で切り替える）。</summary>
        public CharacterConfigAsset PlayerCharacter => _playerCharacter;

        /// <summary>F3 で切り替えるキャラクターの一覧（なければ null）。</summary>
        public CharacterRoster Roster => _roster;

        /// <summary>操作するキャラクターの今の状態。</summary>
        public CharacterState PlayerState => _world.GetState(_player);

        /// <summary>最後のティックで使った入力。</summary>
        public SimInput LastInput { get; private set; }

        /// <summary>操作するキャラクターの表示。</summary>
        public CharacterView PlayerView => _characterView;

        /// <summary>ワイヤーの照準を出さない（チュートリアルの、ワイヤーを教える手順の前。docs/23 6.30）。</summary>
        public bool AimHidden { get; set; }

        /// <summary>ダミーの数。</summary>
        public int DummyCount => _previousDummies.Length;

        /// <summary>ダミー index の今の状態。</summary>
        public CharacterState GetDummyState(int index)
        {
            return _world.GetState(_player + 1 + index);
        }

        /// <summary>これまでに進めたティック数。</summary>
        public int CurrentTick => _world.Tick;

        // 表示と効果音の読み取り口（ISimulationFeed）。番号 0 が操作するキャラクター、1 からがダミー。
        int ISimulationFeed.CharacterCount => _world == null ? 0 : _world.CharacterCount;

        bool ILocalAimSource.TryPeekAim(int index, out System.Numerics.Vector2 aim)
        {
            aim = default;
            if (_world == null || _input == null || index != _player)
            {
                return false;
            }
            SimInput shown = InputOverride != null ? LastInput : _input.Peek(_world.GetState(_player).Position);
            aim = shown.HasAim ? shown.Aim : shown.Move;
            return true;
        }

        bool ILocalAimSource.TryGetTargetCursor(int index, out System.Numerics.Vector2 cursor)
        {
            cursor = default;
            if (_input == null || index != _player || !_input.Targeting)
            {
                return false;
            }
            cursor = _input.TargetCursor;
            return true;
        }

        bool ILocalItemMenu.TryGetItemMenu(int index, out LocalItemMenu menu)
        {
            menu = default;
            if (_world == null || _input == null || index != _player || _inputBlocked || _toolInputHeld || InputOverride != null)
            {
                return false;
            }
            menu = new LocalItemMenu { Held = _input.ItemMenuHeld, Choices = _input.ItemMenuChoices, Slot = _input.ItemMenuSlot, Drop = _input.ItemMenuDrop, DropHeld = _input.ItemMenuDropHeld };
            return true;
        }

        Airerage.Core.Physics.ICollisionQuery ILocalAimSource.Collision => _world?.Collision;
        StageBounds? ILocalAimSource.Bounds => _world?.Bounds;
        int ISimulationFeed.LocalCharacter => _world == null ? -1 : _player;
        CharacterState ISimulationFeed.GetState(int index) => _world.GetState(index);
        CharacterConfig ISimulationFeed.GetConfig(int index) => _world.GetConfig(index);
        CharacterConfigAsset ISimulationFeed.CharacterOf(int index) => index == _player ? _playerCharacter : _character;

        // 自分の衣装の色違い（ダミーは いつもの色の STANDARD なので重ならない）。
        private int PlayerPalette()
        {
            if (_playerCharacter != _paletteOf)
            {
                _paletteOf = _playerCharacter;
                _playerPalette = CharacterPalettes.HasColors(_playerCharacter)
                    ? Airerage.Runtime.Profile.ProfileStore.Default.Load().ColorOf(_playerCharacter.name)
                    : 0;
            }
            return _playerPalette;
        }
        CharacterView ISimulationFeed.ViewOf(int index) => ViewOf(index);

        // 操作している人か、ダミーの表示。
        private CharacterView ViewOf(int index)
        {
            int dummy = index - _player - 1;
            return index == _player ? _characterView : dummy >= 0 && dummy < _dummyViews.Length ? _dummyViews[dummy] : null;
        }

        string ISimulationFeed.LabelOf(int index) => index == _player ? "PLAYER" : $"DUMMY {index - _player}";
        MatchRules ISimulationFeed.Rules => _world?.Rules;
        MatchState ISimulationFeed.Match => _world != null ? _world.Match : MatchState.None;
        CoinField ISimulationFeed.Coins => _world?.Coins.Field;
        WorldObjects ISimulationFeed.Objects => _world?.Objects;
        IReadOnlyList<StagePlatform> ISimulationFeed.Platforms => _world?.Platforms;
        IReadOnlyList<StageTrap> ISimulationFeed.Traps => _world?.Traps;
        StageState ISimulationFeed.Stage => _world?.Stage;
        IReadOnlyList<StageZone> ISimulationFeed.Zones => _world?.Zones;
        IReadOnlyList<StageZone> ISimulationFeed.ActiveZones => _world?.ActiveZones;
        bool ISimulationFeed.TryGetClone(int index, out CharacterState clone) => SimWorldFeed.TryGetClone(_world, index, out clone);

        PlayerStats ISimulationFeed.StatsOf(int index) => SimWorldFeed.StatsOf(_world, index);
        IReadOnlyList<CoinSpawnPoint> ISimulationFeed.CoinSpawns => _world != null ? _world.CoinSpawns : (IReadOnlyList<CoinSpawnPoint>)Array.Empty<CoinSpawnPoint>();
        IReadOnlyList<BankSpot> ISimulationFeed.BankSpots => _world != null ? _world.BankSpots : (IReadOnlyList<BankSpot>)Array.Empty<BankSpot>();
        Color ISimulationFeed.ColorOf(int index) => index == _player ? new Color(0.95f, 0.55f, 0.2f) : new Color(0.7f, 0.7f, 0.75f);

        /// <summary>ステージの範囲があるか（外に出ると撃破になるか。T3-3）。</summary>
        public bool HasStageBounds => _world.Bounds.HasValue;

        /// <summary>操作するキャラクターが最後に当てた命中（なければ null。デバッグ表示用）。</summary>
        public HitRecord? LastPlayerHit { get; private set; }

        /// <summary>
        /// ダミーを向いている方向へ歩かせるか（デバッグ用。F7）。ダミーを足場から落として、撃破の手柄を確かめるため。
        /// 位置のリセット、入力の記録と再生の始めに止める。
        /// </summary>
        public bool DummiesWalk { get; set; }

        /// <summary>
        /// ダミーに、操作するキャラクターの方を向いて DummyAttackIntervalTicks ごとに攻撃させるか（デバッグ用。F8。ガードを試すため）。
        /// 有効にしたティックに最初の攻撃を押す。位置のリセット、入力の記録と再生の始めに止める。
        /// </summary>
        public bool DummiesAttack
        {
            get => _dummiesAttack;
            set
            {
                _dummiesAttack = value;
                _dummyAttackTicks = 0;
            }
        }

        /// <summary>マウスポインターで照準しているか。</summary>
        public bool UsingPointer => _input != null && _input.UsingPointer;

        /// <summary>シミュレーションの速さの倍率（デバッグ用。1 = 等速、0 = 一時停止）。</summary>
        public float SpeedScale { get; set; } = 1f;

        /// <summary>一時停止のメニューの RESET POSITION を出す（IPauseTarget）。</summary>
        public bool CanResetPosition => true;

        /// <summary>ゲームの入力を止めるか（一時停止のメニューを開いている間。IPauseTarget）。</summary>
        public bool InputBlocked
        {
            get => _inputBlocked;
            set
            {
                if (_inputBlocked && !value)
                {
                    _input?.SuppressHeld();
                }
                _inputBlocked = value;
            }
        }

        /// <summary>
        /// 設定されている間は、プレイヤーの入力の代わりにこの入力を使う（入力の再生など、デバッグ用）。
        /// 入力が尽きたら null に戻る。プレイヤーの入力は読み捨てる（再生の後に、押したボタンが残らないように）。
        /// </summary>
        public ITickInputSource InputOverride { get; set; }

        /// <summary>
        /// A-3（docs/23 T10-18）: 練習場の機能の操作の間（ゲームパッドの SELECT を押している間）、ゲームの入力を止める。一時停止の
        /// InputBlocked とは別に持つ（SELECT を離しても、一時停止のメニューが開いていれば止めたまま）。
        /// </summary>
        public bool ToolInputHeld
        {
            get => _toolInputHeld;
            set
            {
                if (_toolInputHeld && !value && !_inputBlocked)
                {
                    _input?.SuppressHeld();
                }
                _toolInputHeld = value;
            }
        }

        /// <summary>
        /// A-3（docs/23 T10-18）: ダミー index（0 から。-1 なら動かさない）を、この PC の入力で動かす（ダミーの行動の録画）。動かしている
        /// 間、操作するキャラクターは何も押さず、照準のインジケーターも出さない。
        /// </summary>
        public int ControlledDummy { get; set; } = -1;

        /// <summary>A-3: ダミーの入力を差し替える（ダミーの行動の再生）。null なら今までどおり（止まる・歩く・攻撃する）。</summary>
        public IDummyInputSource DummyInputs { get; set; }

        /// <summary>操作するキャラクターの番号（状態を読む口 ISimulationFeed の番号）。ダミー i は PlayerIndex + 1 + i。</summary>
        public int PlayerIndex => _player;

        /// <summary>1ティックだけ進める（デバッグ用。一時停止中のコマ送り）。</summary>
        public void StepOnce()
        {
            if (!enabled)
            {
                return;
            }
            StepTick();
            _accumulator = 0f;
        }

        private void Awake()
        {
            if (_character == null || _inputActions == null)
            {
                Debug.LogError($"{name}: CharacterConfigAsset か InputActionAsset が設定されていません", this);
                enabled = false;
                return;
            }
            // 出現位置: 設定したもの、なければ読み込んだステージのシーンのもの（試合の仕組みとステージが別のシーン。D-66）。
            List<Vector3> stageSpawns = SpawnPointAuthoring.Collect();
            if (_spawnPoint == null && stageSpawns.Count == 0)
            {
                Debug.LogError($"{name}: 出現位置がありません（_spawnPoint も、ステージの SpawnPointAuthoring もない）", this);
                enabled = false;
                return;
            }
            _playerSpawn = _spawnPoint != null ? _spawnPoint.position : stageSpawns[0];
            if (_dummySpawns.Length > 0)
            {
                _dummySpawnPositions = System.Array.ConvertAll(_dummySpawns, t => t.position);
            }
            else
            {
                // ステージの 2 番目からダミーの表示の数だけ（ステージには 8 人分あるが、5 人目からはチーム対戦用。docs/19 T9-4）。
                int first = Mathf.Min(1, stageSpawns.Count);
                _dummySpawnPositions = stageSpawns.GetRange(first, Mathf.Min(_dummyViews.Length, stageSpawns.Count - first)).ToArray();
            }

            // トレーニング（メニューから。前に選んだキャラクターを使うとき）は、オプションの ITEMS のアイテムのモードで遊ぶ
            // （docs/20_item_plan.md）。検証用のシーンは今までどおりアイテムなし。
            MatchRules rules = null;
            Airerage.Runtime.Settings.ItemSettings items = null;
            if (_rememberCharacter)
            {
                rules = MatchRules.FreePlay();
                // 試合ごとの乱数の種（落ちてくるアイテム・ランダムセレクトの初期アイテムなど）。決まった種だと、毎回同じ所に同じアイテムが落ちる
                // （ユーザーの指摘、2026-11-05）。
                rules.Seed = Environment.TickCount;
                items = Airerage.Runtime.Settings.ItemSettings.Load();
                items.ApplyTo(rules);
            }
            if (_respawnDelaySeconds > 0f)
            {
                rules = rules ?? MatchRules.FreePlay();
                rules.RespawnDelayTicks = Mathf.RoundToInt(_respawnDelaySeconds * SimTime.TicksPerSecond);
            }
            _world = BuildWorld(rules);
            _playerCharacter = _character;
            if (_rememberCharacter && _roster != null && _roster.Count > 0)
            {
                _rosterIndex = _roster.Clamp(PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0));
                _playerCharacter = _roster.Get(_rosterIndex);
            }
            _player = _world.AddCharacter(_playerCharacter.Config, _playerSpawn.ToNumerics());
            if (items != null && rules.ItemMode == Airerage.Core.Items.ItemMode.PreItem)
            {
                _world.SetItems(_player, items.StartItemsUpTo(rules.StartItemCount));
            }
            _previous = _world.GetState(_player);
            if (_dummyViews.Length != _dummySpawnPositions.Length)
            {
                Debug.LogError($"{name}: ダミーの出現位置（{_dummySpawnPositions.Length}）と表示（{_dummyViews.Length}）の数が違います", this);
            }
            int dummies = Mathf.Min(_dummySpawnPositions.Length, _dummyViews.Length);
            _previousDummies = new CharacterState[dummies];
            for (int i = 0; i < dummies; i++)
            {
                _world.AddCharacter(_character.Config, _dummySpawnPositions[i].ToNumerics(), -1);
                _previousDummies[i] = GetDummyState(i);
            }
            _inputs = new SimInput[1 + dummies];
            _input = new InputSystemAdapter(_inputActions);
        }

        // 読み込んだシーンの今有効な物（地形・範囲・ギミック・コイン・拠点・動く足場・仕掛け）から、キャラクターのいないワールドを作る。
        private SimWorld BuildWorld(MatchRules rules)
        {
            var errors = new List<string>();
            BoxTerrain terrain = SceneTerrainBuilder.Build(_terrainMask, errors);
            StageBounds? bounds = KnockoutBounds.Find(errors);
            List<StageZone> zones = StageZoneAuthoring.Collect(errors);
            List<CoinSpawnPoint> coinSpawns = CoinSpawnAuthoring.Collect(errors);
            List<BankSpot> bankSpots = BankSpotAuthoring.Collect(errors);
            List<StagePlatform> platforms = StagePlatformAuthoring.Collect(errors);
            List<StageTrap> traps = StageTrapAuthoring.Collect(errors);
            foreach (string error in errors)
            {
                Debug.LogError(error, this);
            }
            return new SimWorld(terrain, bounds, zones, rules, coinSpawns, bankSpots, platforms, traps);
        }

        /// <summary>
        /// ステージに物を足した後（チュートリアルが、アンカー・コイン・拠点を手順に合わせて出したとき。docs/23 6.30）、シーンの今有効な物を
        /// 集め直して、同じルール・同じキャラクターのワールドに入れ替える。全員の状態・コイン・ティックは引き継ぐので、遊んでいる人には
        /// 物が増えただけに見える。1 人用の実行だけの仕組み（ネットワーク対戦・リプレイのワールドは途中で変えない）。
        /// </summary>
        public void RebuildStage()
        {
            var snapshot = new WorldSnapshot();
            _world.SaveTo(snapshot);
            SimWorld next = BuildWorld(_world.Rules);
            next.AddCharacter(_playerCharacter.Config, _playerSpawn.ToNumerics());
            for (int i = 0; i < _previousDummies.Length; i++)
            {
                next.AddCharacter(_character.Config, _dummySpawnPositions[i].ToNumerics(), -1);
            }
            next.LoadFrom(snapshot);
            _world = next;
        }

        private void OnEnable()
        {
            _input?.Enable();
        }

        private void OnDisable()
        {
            _input?.Disable();
        }

        private void OnDestroy()
        {
            _input?.Dispose();
        }

        private void Update()
        {
            if (!_inputBlocked && !_toolInputHeld)
            {
                // メーデー（JUGGERNAUT の R）で場所を選んでいる間は、照準に場所を入れる。
                _input.UpdateTargeting(_world.GetState(_player), _world.GetConfig(_player), _world.Bounds);
                _input.Poll(_camera, PlayerConfig.Wire.AimDeadzone);
                if (_input.ResetRequested)
                {
                    ResetPlayer();
                }
            }

            _accumulator += Time.deltaTime * SpeedScale;
            int ticks = 0;
            while (_accumulator >= SimTime.DeltaTime && ticks < MaxTicksPerFrame)
            {
                StepTick();
                _accumulator -= SimTime.DeltaTime;
                ticks++;
            }
            if (ticks == MaxTicksPerFrame && _accumulator >= SimTime.DeltaTime)
            {
                // 追いつけない分は捨てる（ゲームの時間が実時間より遅れる）。
                _accumulator = 0f;
            }

            // 一時停止中は補間せず、今のティックの状態を表示する（コマ送りの結果がすぐ見えるように）。
            Render(SpeedScale > 0f ? _accumulator / SimTime.DeltaTime : 1f);
        }

        private void StepTick()
        {
            _previous = _world.GetState(_player);
            for (int i = 0; i < _previousDummies.Length; i++)
            {
                _previousDummies[i] = GetDummyState(i);
            }
            int controlled = ControlledDummy >= 0 && ControlledDummy < _previousDummies.Length ? ControlledDummy : -1;
            // ダミーを動かしている間は、照準をそのダミーから測る（マウスポインターの向き）。
            SimInput input = _input.ConsumeTick(controlled >= 0 ? _previousDummies[controlled].Position : _previous.Position);
            if (InputOverride != null)
            {
                if (InputOverride.TryGetNext(out SimInput overridden))
                {
                    input = overridden;
                }
                else
                {
                    InputOverride = null;
                }
            }
            _inputs[0] = controlled >= 0 ? default : input;
            LastInput = input;
            bool dummyAttack = _dummiesAttack && _dummyAttackTicks++ % DummyAttackIntervalTicks == 0;
            for (int i = 0; i < _previousDummies.Length; i++)
            {
                if (i == controlled)
                {
                    _inputs[1 + i] = input;
                }
                else if (DummyInputs != null && DummyInputs.TryGetDummyInput(i, _previousDummies[i], out SimInput played))
                {
                    _inputs[1 + i] = played;
                }
                else
                {
                    _inputs[1 + i] = DummyInput(_previousDummies[i], dummyAttack);
                }
            }
            _world.Step(_inputs);
            foreach (HitRecord hit in _world.LastHits)
            {
                if (hit.Attacker == _player)
                {
                    LastPlayerHit = hit;
                }
            }
            PlayerTicked?.Invoke(_world.GetState(_player));
            Ticked?.Invoke();
        }

        private void Render(float alpha)
        {
            CharacterState current = _world.GetState(_player);
            if (_characterView != null)
            {
                _characterView.SetCostume(_playerCharacter, PlayerPalette());
                _characterView.Render(_previous, current, alpha, PlayerConfig.Movement.HalfExtents.ToUnity(), _world.Tick);
                _characterView.RenderAction(current, PlayerConfig.Combat, _world.Rules.RespawnDelayTicks, PlayerConfig.Movement, PlayerConfig.Skills);
                bool cloned = SimWorldFeed.TryGetClone(_world, _player, out CharacterState clone);
                _characterView.RenderClone(cloned, clone, PlayerConfig.Movement.HalfExtents.ToUnity(), _world.Tick, _wireView);
            }
            for (int i = 0; i < _previousDummies.Length; i++)
            {
                CharacterState dummy = GetDummyState(i);
                _dummyViews[i].SetCostume(_character);
                _dummyViews[i].Render(_previousDummies[i], dummy, alpha, _character.Config.Movement.HalfExtents.ToUnity(), _world.Tick);
                _dummyViews[i].RenderAction(dummy, _character.Config.Combat, _world.Rules.RespawnDelayTicks, _character.Config.Movement, _character.Config.Skills);
            }
            foreach (int picker in _jackpotWatch.Observe(this))
            {
                CharacterView picked = ViewOf(picker);
                if (picked != null)
                {
                    picked.PlayJackpotPickup();
                }
            }
            if (_wireView != null)
            {
                _wireView.Render(_previous, current, alpha, PlayerConfig.Wire, StageZones.IsWireCharged(current, _world.ActiveZones), _characterView != null ? _characterView.WireOrigin : WireOrigin.Body);
            }
            if (_aimIndicator != null)
            {
                // 表示の位置（補間した位置）から、今の入力で射出したときの結果を予測して示す。
                // 入力を差し替えている間（再生中）は、プレイヤーの今の入力ではなく、最後のティックで使った入力で示す。
                Vector3 origin = Vector3.Lerp(_previous.Position.ToUnity(), current.Position.ToUnity(), alpha);
                System.Numerics.Vector3 simOrigin = origin.ToNumerics();
                SimInput shown = InputOverride != null ? LastInput : _input.Peek(simOrigin);
                var frame = new InputFrame(shown, current.PreviousButtons);
                // 強化（キャッスルインジエアーの空中への接続など）とパッシブアイテム（ロングフックの射程）も含めた、今のティックの調整値で
                // 予測する（もとの調整値ではアイテムの射程が照準に出なかった。2026-11-06）。
                WireTuning wire = Airerage.Core.Skills.SpeedBoosts.EffectiveConfig(current, _world.GetConfig(_player)).Wire;
                // 置かれた物のアンカー（ミラーボール）も含めて予測する。
                // 照準の届く先（マウスカーソル・右スティックの倒し具合）まで（2026-11-12）。
                WireShotPreview preview = WireTargeting.PredictShot(simOrigin, frame.Aim, current.Facing, wire, _world.Collision, frame.Reach);
                // 結果の画面（試合が終わった後）では出さない。始まる前のカウントダウンでは出す（動き出しの計画を立てやすい）。
                // 照準を技に使っている間（Q の構え・R の場所選び・長押しの矢印）も出さない。
                bool hidden = AimHidden || current.Combat.InvisibleTicksLeft > 0 || _world.Phase == Airerage.Core.Match.MatchPhase.Finished || ControlledDummy >= 0
                    || Airerage.Core.Skills.SkillRules.AimsWithCursor(current, _world.GetConfig(_player));
                bool hasCursor = AimIndicatorView.TryGetCursor(InputOverride != null ? null : _input, shown, frame, origin, wire, out Vector3 cursor);
                _aimIndicator.Render(origin, current.Wire, preview, wire.MaxLength, hidden, hasCursor, cursor);
            }
        }

        // ダミーの入力（デバッグ用）。攻撃するティックは操作するキャラクターの方へ向いて押し、それ以外は歩くか止まる。
        private SimInput DummyInput(in CharacterState dummy, bool attack)
        {
            if (attack)
            {
                float toPlayer = _previous.Position.X >= dummy.Position.X ? 1f : -1f;
                return SimInput.FromAxes(toPlayer, 0f, InputButtons.Attack);
            }
            return DummiesWalk ? SimInput.FromAxes(dummy.Facing, 0f, InputButtons.None) : default;
        }

        /// <summary>A-3: 今の全状態（全員・コイン・置かれた物・ステージの仕掛け・ティック）を snapshot に書き写す（位置の保存）。</summary>
        public void SaveWorld(WorldSnapshot snapshot)
        {
            _world.SaveTo(snapshot);
        }

        /// <summary>
        /// A-3: snapshot の全状態に戻す（位置の呼び出し。ティックも戻るので、ステージの仕掛けの周期も保存したときのまま）。
        /// 入力以外で状態が変わったことを PlayerReset で知らせる（軌跡・入力の記録などが取り直す）。
        /// </summary>
        public void LoadWorld(WorldSnapshot snapshot)
        {
            _world.LoadFrom(snapshot);
            _previous = _world.GetState(_player);
            for (int i = 0; i < _previousDummies.Length; i++)
            {
                _previousDummies[i] = GetDummyState(i);
            }
            _accumulator = 0f;
            LastPlayerHit = null;
            PlayerReset?.Invoke();
        }

        /// <summary>
        /// A-3: キャラクター index が、だれも何も押さなかったら、このあと吹っ飛ぶ道のり（のけぞりが終わるか、撃破されるまで。最長
        /// maxTicks）を path に入れる（最初の点は今の位置）。撃破されるなら knockedOut（最後の点は撃破された位置）。今の状態を預けて
        /// 先を計算し、終わったら必ず元に戻す（ゲームの進み・チェックサムは変わらない）。のけぞっていなければ false。
        /// </summary>
        public bool PredictLaunch(int index, int maxTicks, List<System.Numerics.Vector2> path, out bool knockedOut)
        {
            path.Clear();
            knockedOut = false;
            if (index < 0 || index >= _world.CharacterCount || maxTicks <= 0)
            {
                return false;
            }
            CharacterState start = _world.GetState(index);
            if (start.Action.Kind != ActionKind.Hitstun || start.Combat.IsWaitingToRespawn)
            {
                return false;
            }
            if (_neutralInputs.Length != _inputs.Length)
            {
                _neutralInputs = new SimInput[_inputs.Length];
            }
            path.Add(new System.Numerics.Vector2(start.Position.X, start.Position.Y));
            _world.SaveTo(_predictSnapshot);
            try
            {
                int falls = start.Combat.Falls;
                for (int t = 0; t < maxTicks; t++)
                {
                    _world.Step(_neutralInputs);
                    foreach (KnockoutRecord knockout in _world.LastKnockouts)
                    {
                        if (knockout.Victim == index)
                        {
                            path.Add(knockout.Position);
                            knockedOut = true;
                        }
                    }
                    CharacterState state = _world.GetState(index);
                    if (knockedOut || state.Combat.Falls != falls || state.Combat.IsWaitingToRespawn)
                    {
                        knockedOut = true;
                        break;
                    }
                    path.Add(new System.Numerics.Vector2(state.Position.X, state.Position.Y));
                    if (state.Action.Kind != ActionKind.Hitstun && state.Combat.HitstopTicksLeft == 0)
                    {
                        break;
                    }
                }
            }
            finally
            {
                _world.LoadFrom(_predictSnapshot);
            }
            return true;
        }

        /// <summary>
        /// 操作するキャラクターの状態を置き換える（入力の再生の開始など、デバッグ用）。
        /// 入力以外で状態が変わったことを PlayerReset で知らせる。
        /// </summary>
        public void SetPlayerState(CharacterState state)
        {
            _world.SetState(_player, state);
            _previous = state;
            PlayerReset?.Invoke();
        }

        /// <summary>
        /// 「抜けた」入力で隠していたダミーを、復帰を待たせずにその場へ出す（チュートリアルの的。docs/23 6.30）。入力の「抜けた」も同時に
        /// やめること。
        /// </summary>
        public void ShowDummy(int index)
        {
            CharacterState state = GetDummyState(index);
            if (!state.Combat.HasLeft)
            {
                return;
            }
            state.Combat.HasLeft = false;
            _world.SetState(_player + 1 + index, state);
            _previousDummies[index] = state;
        }

        /// <summary>
        /// ダミーを出現位置に戻す。入力の記録と再生の始めにも呼ぶ（ダミーに当てた記録を、同じ条件で再生するため。
        /// ただし、ダミーのいない照合のテスト（RecordedReplayTests）とは一致しない）。
        /// </summary>
        public void ResetDummies()
        {
            DummiesWalk = false;
            DummiesAttack = false;
            for (int i = 0; i < _previousDummies.Length; i++)
            {
                _world.SetState(_player + 1 + i, CharacterState.Spawn(_dummySpawnPositions[i].ToNumerics(), -1));
                _previousDummies[i] = GetDummyState(i);
            }
        }

        /// <summary>
        /// 操作するキャラクターを、一覧（_roster）の次のキャラクターに切り替えて、出現位置に戻す（デバッグ。F3。docs/13 T5-5）。
        /// 一覧がなければ何もしない。切り替えたキャラクターを返す。
        /// </summary>
        public CharacterConfigAsset CycleCharacter()
        {
            if (_roster == null || _roster.Count == 0)
            {
                return _playerCharacter;
            }
            _rosterIndex = (_rosterIndex + 1) % _roster.Count;
            _playerCharacter = _roster.Get(_rosterIndex);
            _world.SetConfig(_player, _playerCharacter.Config);
            if (_rememberCharacter)
            {
                PlayerPrefs.SetInt(CharacterRoster.SelectedPreferenceKey, _rosterIndex);
            }
            ResetPlayer();
            return _playerCharacter;
        }

        /// <summary>操作するキャラクターとダミーを出現位置に戻す（Backspace と同じ。一時停止のメニューからも使う）。</summary>
        public void ResetPlayer()
        {
            ResetDummies();
            SetPlayerState(CharacterState.Spawn(_playerSpawn.ToNumerics(), 1));
        }
    }
}
