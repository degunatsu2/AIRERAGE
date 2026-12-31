using System;
using System.Collections.Generic;
using Airerage.Core.Ai;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Input;
using Airerage.Runtime.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using SimInput = Airerage.Core.Input.PlayerInput;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// ローカル対戦の試合（docs/15 T6-5。D-67）: 1 台の PC で 2〜4 人が、それぞれの機器（キーボード＋マウス、ゲームパッド）で操作する。
    /// 試合の仕組みはオンラインと同じ SimWorld（試合のルール、コイン、拠点、撃破、結果）で、ロールバックはしない。
    /// - 参加した人（機器とキャラクター）と時間の制限は GameFlow から受け取る（ローカル対戦の参加の画面で決める）。シーンを直接再生した
    ///   ときは、キーボード＋マウスとつながっているゲームパッドで参加する（足りなければ 2 人目は操作なしで立つ）。
    /// - 人ごとに、入力のアセットを複製して機器を限る（InputActionAsset.devices）。照準は人ごとの機器で決まる（マウスはキーボードの人だけ）。
    /// - カメラは全員が入る 1 つのカメラ（SharedCamera。タイムアタックだけは、自分を真ん中に追う）。技の札は人ごと（SkillHud の _player）、コンボはだれのものでも出す（ComboHud）。
    /// - 結果の REMATCH で同じ人で始め直し、CHARACTER SELECT で同じ人のままキャラクター選択へ、MAIN MENU でメニューへ（IMatchControls。
    ///   結果の画面は ResultsMenu。docs/15 T6-8）。Esc・Start で一時停止（IPauseTarget）。
    /// - シングルモード（docs/16 T7-2）: CPU の人（LocalPlayerSetup.IsCpu）は、CpuPlayer が入力を作る（機器は読まない。照準の表示と技の札は出さない）。
    /// - タイムアタック（M-4。docs/23 T10-8）: 1 人で、ステージのコインを全部集めるまでの時間を競う（Core の TimeAttackRules）。ルールは決まった
    ///   もの（オプションの RULES・ITEMS は当てない。記録を比べられるように）で、拠点は置かない。Backspace と一時停止の RETRY ですぐやり直す
    ///   （2 回目からはカウントダウンを短く）。クリアしたら記録をプロフィールに保存する（ステージとキャラクターの組ごとの自己ベスト）。
    /// ステージの地形・範囲・ギミック・コインの出現地点・拠点・出現位置は、読み込んだステージのシーンから探す（D-66）。
    /// </summary>
    public sealed class LocalMatchRunner : MonoBehaviour, ISimulationFeed, IMatchControls, IPauseTarget, ICpuRoster, ILocalAimSource, ILocalItemMenu,
        ITimeAttackFeed, IInstantReplaySource, Airerage.Runtime.Profile.ICareerSource, Airerage.Runtime.Profile.IPlayerCards
    {
        /// <summary>試合に出られる人数（人は機器ごとに 4 人まで、残りは CPU。チーム対戦で 8 人まで。docs/19 T9-6・D-85）。</summary>
        public const int MaxPlayers = 8;

        // 1フレームで進める最大のティック数（SimulationRunner と同じ。技術的な上限）。
        private const int MaxTicksPerFrame = 5;

        [Tooltip("選べるキャラクターの一覧（参加の画面と同じ番号）")]
        [SerializeField] private CharacterRoster _roster;
        [SerializeField] private InputActionAsset _inputActions;
        [Tooltip("地形として読み込むコライダーの層")]
        [SerializeField] private LayerMask _terrainMask = 1;
        [Tooltip("マウスポインターでの照準に使うカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("プレイヤーごとの表示（4 人分。番号の順）")]
        [SerializeField] private CharacterView[] _characterViews = new CharacterView[0];
        [SerializeField] private WireView[] _wireViews = new WireView[0];
        [SerializeField] private AimIndicatorView[] _aimIndicators = new AimIndicatorView[0];
        [Tooltip("プレイヤーごとの色（P1〜P4）")]
        [SerializeField] private Color[] _playerColors = new Color[0];
        [Tooltip("試合のルール（すべて【仮】。docs/12）。参加の画面で時間の制限を外すと、制限だけをなくす")]
        [SerializeField] private MatchRules _match = new MatchRules();
        [Tooltip("タイムアタックをやり直したときのカウントダウン（ティック。初めの挑戦はいつもの始まりの演出。【仮】。docs/23 T10-8）")]
        [SerializeField] private int _timeAttackRetryCountdownTicks = 150;

        private readonly List<LocalPlayerSetup> _players = new List<LocalPlayerSetup>();
        private readonly List<InputActionAsset> _assets = new List<InputActionAsset>();
        private readonly List<InputSystemAdapter> _inputs = new List<InputSystemAdapter>();
        private BoxTerrain _terrain;
        private StageBounds? _bounds;
        private List<StageZone> _zones;
        private List<CoinSpawnPoint> _coinSpawns;
        private List<BankSpot> _bankSpots;
        private List<StagePlatform> _platforms;
        private List<StageTrap> _traps;
        private List<Vector3> _spawns;
        private SimWorld _world;
        private SimInput[] _tickInputs = new SimInput[0];
        private CpuPlayer[] _cpus = new CpuPlayer[0];
        // 人ごとの衣装の色違い（V-14。見た目だけ。同じキャラクターで同じ色の人は後ろの人を替えた後の色）。
        private int[] _palettes = new int[0];
        private CharacterState[] _previous = new CharacterState[0];
        // 100 枚のコインを取った人に JACKPOT の演出を出す（2026-11-25 の要望）。
        private JackpotPickupWatch _jackpotWatch = new JackpotPickupWatch();
        private GameFlow _flow;
        private bool _timed = true;
        // タイムアタック（docs/23 T10-8）: 今の挑戦、何回目か、記録の鍵（ステージ・キャラクター）、自己ベスト。
        private bool _timeAttack;
        // シングルモード（自分＋CPU。GameFlow.LocalSingle）から始めた試合か（戦績の種類 VS CPU）。
        private bool _single;
        private int _attempt;
        private TimeAttackRun _run;
        private string _stageKey = string.Empty;
        private Airerage.Runtime.Profile.TimeAttackRecord _best;
        private Airerage.Runtime.Profile.ProfileStore _records;
        // 試合の記録（docs/23 T10-9）: ステージの物（ワールドを作り直すのに使う）、今の試合の記録係、保存する所。
        private MatchStage _stage;
        private ReplayCapture _capture;
        // 試合の後のリプレイ（docs/23 T10-11。タイムアタックにはない）。
        private InstantReplay _instant;
        private Airerage.Runtime.Audio.GameAudio _audio;
        // 映すワールドを入れ替えた後、効果音を止めておく残りのフレーム（入れ替えの差を出来事と見なした音を鳴らさない）。
        private int _mutedFrames;
        private Airerage.Runtime.Profile.ReplayStore _replays;
        private float _accumulator;
        private bool _inputBlocked;

        /// <summary>1ティック進めるたびに通知する（ISimulationFeed）。</summary>
        public event Action Ticked;

        /// <summary>参加している人（P1 から順。テスト用）。</summary>
        public IReadOnlyList<LocalPlayerSetup> Players => _players;

        /// <summary>シミュレーションの速さの倍率（1 = 等速、0 = 一時停止。IPauseTarget）。</summary>
        public float SpeedScale { get; set; } = 1f;

        /// <summary>対戦なので、一時停止のメニューに RESET POSITION は出さない。タイムアタックは RETRY（やり直し）として出す（IPauseTarget）。</summary>
        public bool CanResetPosition => _timeAttack;

        /// <summary>今のタイムアタックの挑戦（タイムアタックでなければ null。ITimeAttackFeed）。</summary>
        public TimeAttackRun TimeAttack => _timeAttack ? _run : null;

        /// <summary>今の試合の記録係（docs/23 T10-9。テスト用）。</summary>
        public ReplayCapture Capture => _capture;

        /// <summary>今の試合の後のリプレイ（docs/23 T10-11。タイムアタックは null。IInstantReplaySource）。</summary>
        public InstantReplay InstantReplay => _instant;

        // 表示に映すワールド（試合の後のリプレイを見せている間はその見せるワールド、ほかは試合のワールド）。
        private SimWorld Shown => _instant != null && _instant.Showing ? _instant.World : _world;

        /// <summary>試合のステージの物（docs/23 T10-9。記録からワールドを作り直すとき。テスト用）。</summary>
        public MatchStage Stage => _stage;

        /// <summary>試合の記録を保存する所（初めは ReplayStore.Default。テストで一時的なフォルダにする）。</summary>
        public Airerage.Runtime.Profile.ReplayStore ReplayStorage
        {
            get => _replays ?? (_replays = Airerage.Runtime.Profile.ReplayStore.Default);
            set => _replays = value;
        }

        /// <summary>タイムアタックの記録を保存する所（初めは ProfileStore.Default。テストで一時的なフォルダにする）。</summary>
        public Airerage.Runtime.Profile.ProfileStore RecordStore
        {
            get => _records ?? (_records = Airerage.Runtime.Profile.ProfileStore.Default);
            set
            {
                _records = value;
                _best = _timeAttack ? LoadBest() : null;
            }
        }

        /// <summary>
        /// 戦績（U-4。docs/23 6.15）に数える人: 1 人目の人（CPU でない人）だけ【仮】（ローカル対戦の 2P〜4P はこの PC のプロフィールの
        /// 持ち主とは限らない）。タイムアタックは自己ベストで別に残すので数えない。人がいなければ -1。
        /// </summary>
        public int CareerPlayer
        {
            get
            {
                return _timeAttack ? -1 : FirstHuman();
            }
        }

        // 1 人目の人（CPU でない人）の番号（いなければ -1）。
        private int FirstHuman()
        {
            for (int i = 0; i < _players.Count; i++)
            {
                if (!_players[i].IsCpu)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>戦績の試合の種類（シングルモードは VS CPU、ほかはローカル対戦）。</summary>
        public Airerage.Runtime.Profile.CareerMode CareerMode
            => _single ? Airerage.Runtime.Profile.CareerMode.VsCpu : Airerage.Runtime.Profile.CareerMode.Local;

        /// <summary>戦績のステージ（StageDefinition.SceneName）。</summary>
        public string CareerStage => _stageKey;

        /// <summary>戦績を書くプロフィール（タイムアタックの記録と同じ所）。</summary>
        public Airerage.Runtime.Profile.ProfileStore CareerStore => RecordStore;

        /// <summary>
        /// プレイヤーの札（L-2。docs/23 6.27）: 1 人目の人（戦績に数える人と同じ）だけがこの PC のプロフィールの札を持つ【仮】。CPU とほかの人は札なし。
        /// 札は試合の初めに 1 回だけ読む（試合中にプロフィールを変えても変わらない）。
        /// </summary>
        public Airerage.Runtime.Profile.PlayerCard CardOf(int index)
        {
            if (index < 0 || index != FirstHuman())
            {
                return Airerage.Runtime.Profile.PlayerCard.None;
            }
            if (!_cardLoaded)
            {
                _cardLoaded = true;
                _card = Airerage.Runtime.Profile.PlayerCard.Of(RecordStore.Load());
            }
            return _card;
        }

        private Airerage.Runtime.Profile.PlayerCard _card;
        private bool _cardLoaded;

        /// <summary>ゲームの入力を止めるか（一時停止のメニューを開いている間。IPauseTarget）。</summary>
        public bool InputBlocked
        {
            get => _inputBlocked;
            set
            {
                if (_inputBlocked && !value)
                {
                    foreach (InputSystemAdapter input in _inputs)
                    {
                        input.SuppressHeld();
                    }
                }
                _inputBlocked = value;
            }
        }

        /// <summary>結果の Restart はいつでも押せる（IMatchControls）。</summary>
        public bool CanRestart => _world != null;

        /// <summary>今の試合のワールド（テスト用）。</summary>
        public SimWorld World => _world;

        /// <summary>次の試合（Restart）のルール（値はシーンの設定。テストで短くするのに使う）。</summary>
        public MatchRules MatchRules => _match;

        // 表示と効果音の読み取り口（ISimulationFeed）。試合の後のリプレイを見せている間は、その見せるワールド（Shown）を読ませる。番号はプレイヤーの番号（P1 が 0）。この PC の全員が操作するので LocalCharacter はない（1 人で遊ぶタイムアタックだけは、ネットワーク対戦と同じく自分）。
        public int CharacterCount => Shown == null ? 0 : Shown.CharacterCount;
        int ISimulationFeed.LocalCharacter => _timeAttack ? 0 : -1;
        public CharacterState GetState(int index) => Shown.GetState(index);
        CharacterConfig ISimulationFeed.GetConfig(int index) => Shown.GetConfig(index);
        public CharacterConfigAsset CharacterOf(int index) => index >= 0 && index < _players.Count ? _roster.Get(_players[index].Character) : null;

        /// <summary>人 index の衣装の色違い（CharacterPalettes の番号。V-14。テスト用にも公開）。</summary>
        public int PaletteOf(int index) => index >= 0 && index < _palettes.Length ? _palettes[index] : 0;
        CharacterView ISimulationFeed.ViewOf(int index) => index >= 0 && index < _characterViews.Length ? _characterViews[index] : null;

        public string LabelOf(int index) => IsCpu(index) ? SlotLabels.Cpu(index) : SlotLabels.Player(index);

        /// <summary>キャラクター index を CPU が操作しているか（ICpuRoster）。</summary>
        public bool IsCpu(int index) => index >= 0 && index < _players.Count && _players[index].IsCpu;

        bool ILocalAimSource.TryPeekAim(int index, out System.Numerics.Vector2 aim)
        {
            aim = default;
            if (_world == null || index < 0 || index >= _inputs.Count || index >= _world.CharacterCount || IsCpu(index))
            {
                return false;
            }
            SimInput shown = _inputs[index].Peek(_world.GetState(index).Position);
            aim = shown.HasAim ? shown.Aim : shown.Move;
            return true;
        }

        bool ILocalAimSource.TryGetTargetCursor(int index, out System.Numerics.Vector2 cursor)
        {
            cursor = default;
            if (index < 0 || index >= _inputs.Count || IsCpu(index) || !_inputs[index].Targeting)
            {
                return false;
            }
            cursor = _inputs[index].TargetCursor;
            return true;
        }

        bool ILocalItemMenu.TryGetItemMenu(int index, out LocalItemMenu menu)
        {
            menu = default;
            if (_world == null || index < 0 || index >= _inputs.Count || IsCpu(index) || _inputBlocked)
            {
                return false;
            }
            InputSystemAdapter input = _inputs[index];
            menu = new LocalItemMenu { Held = input.ItemMenuHeld, Choices = input.ItemMenuChoices, Slot = input.ItemMenuSlot, Drop = input.ItemMenuDrop, DropHeld = input.ItemMenuDropHeld };
            return true;
        }

        Airerage.Core.Physics.ICollisionQuery ILocalAimSource.Collision => _world?.Collision;
        StageBounds? ILocalAimSource.Bounds => _world?.Bounds;

        /// <summary>キャラクター index の CPU（人なら null。テスト用）。</summary>
        public CpuPlayer CpuOf(int index) => index >= 0 && index < _cpus.Length ? _cpus[index] : null;
        // チーム対戦ならチームの色（T9-6）。
        public Color ColorOf(int index)
        {
            Color player = index >= 0 && index < _playerColors.Length ? TeamColors.Player(index, _playerColors[index]) : Color.white;
            return Shown != null && index >= 0 && index < Shown.CharacterCount ? TeamColors.ForCharacter(Shown.GetState(index), player) : player;
        }
        public int CurrentTick => Shown == null ? 0 : Shown.Tick;
        MatchRules ISimulationFeed.Rules => Shown?.Rules;
        MatchState ISimulationFeed.Match => Shown != null ? Shown.Match : MatchState.None;
        CoinField ISimulationFeed.Coins => Shown?.Coins.Field;
        WorldObjects ISimulationFeed.Objects => Shown?.Objects;
        IReadOnlyList<StagePlatform> ISimulationFeed.Platforms => Shown?.Platforms;
        IReadOnlyList<StageTrap> ISimulationFeed.Traps => Shown?.Traps;
        StageState ISimulationFeed.Stage => Shown?.Stage;
        IReadOnlyList<StageZone> ISimulationFeed.Zones => Shown?.Zones;
        IReadOnlyList<StageZone> ISimulationFeed.ActiveZones => Shown?.ActiveZones;
        bool ISimulationFeed.TryGetClone(int index, out CharacterState clone) => SimWorldFeed.TryGetClone(Shown, index, out clone);

        PlayerStats ISimulationFeed.StatsOf(int index) => SimWorldFeed.StatsOf(Shown, index);
        IReadOnlyList<CoinSpawnPoint> ISimulationFeed.CoinSpawns => Shown != null ? Shown.CoinSpawns : (IReadOnlyList<CoinSpawnPoint>)Array.Empty<CoinSpawnPoint>();
        IReadOnlyList<BankSpot> ISimulationFeed.BankSpots => Shown != null ? Shown.BankSpots : (IReadOnlyList<BankSpot>)Array.Empty<BankSpot>();

        private void Awake()
        {
            if (_roster == null || _roster.Count == 0 || _inputActions == null || _camera == null)
            {
                Debug.LogError($"{name}: キャラクターの一覧・入力・カメラのどれかが設定されていません", this);
                enabled = false;
                return;
            }
            if (_characterViews.Length < MaxPlayers || _wireViews.Length < MaxPlayers || _aimIndicators.Length < MaxPlayers)
            {
                Debug.LogError($"{name}: キャラクター・ワイヤー・照準の表示が {MaxPlayers} 人分ありません", this);
                enabled = false;
                return;
            }
            _spawns = SpawnPointAuthoring.Collect();
            if (_spawns.Count == 0)
            {
                Debug.LogError($"{name}: ステージの出現位置（SpawnPointAuthoring）がありません", this);
                enabled = false;
                return;
            }
            var errors = new List<string>();
            _terrain = SceneTerrainBuilder.Build(_terrainMask, errors);
            _bounds = KnockoutBounds.Find(errors);
            _zones = StageZoneAuthoring.Collect(errors);
            _coinSpawns = CoinSpawnAuthoring.Collect(errors);
            _bankSpots = BankSpotAuthoring.Collect(errors);
            _platforms = StagePlatformAuthoring.Collect(errors);
            _traps = StageTrapAuthoring.Collect(errors);
            _stage = new MatchStage(_terrain, _bounds, _zones, _coinSpawns, _bankSpots, _platforms, _traps);
            foreach (string error in errors)
            {
                Debug.LogError(error, this);
            }
            _match.Validate().ThrowIfInvalid();

            // 参加した人: App から始めたら参加の画面で決めた人、シーンを直接再生したら、今つながっている機器。
            _flow = FindFirstObjectByType<GameFlow>();
            if (_flow != null && _flow.LocalPlayers.Count > 0)
            {
                _players.AddRange(_flow.LocalPlayers);
                _timed = _flow.LocalTimed;
                _timeAttack = _flow.LocalTimeAttack;
                _single = _flow.LocalSingle;
                _stageKey = _flow.TargetStage != null ? _flow.TargetStage.SceneName : string.Empty;
            }
            else
            {
                _players.AddRange(DevicePlayers(_roster.Count));
            }
            if (_players.Count > MaxPlayers)
            {
                _players.RemoveRange(MaxPlayers, _players.Count - MaxPlayers);
            }
            if (_timeAttack)
            {
                // タイムアタックは 1 人（CPU は入れない）。
                _players.RemoveAll(player => player.IsCpu);
                if (_players.Count > 1)
                {
                    _players.RemoveRange(1, _players.Count - 1);
                }
            }
            if (string.IsNullOrEmpty(_stageKey))
            {
                _stageKey = gameObject.scene.name;
            }
            foreach (LocalPlayerSetup player in _players)
            {
                player.Character = _roster.Clamp(player.Character);
                // 人ごとに入力のアセットを複製し、その人の機器だけを読む（機器がなければ読まない）。
                InputActionAsset asset = Instantiate(_inputActions);
                asset.devices = player.Devices;
                _assets.Add(asset);
                _inputs.Add(new InputSystemAdapter(asset));
            }
            // 色違い: 選んだ色（CPU は いつもの色）から、同じキャラクターで同じ色の人がいないように後ろの人を替える。
            var paletteNames = new List<string>();
            var wanted = new List<int>();
            foreach (LocalPlayerSetup player in _players)
            {
                CharacterConfigAsset asset = _roster.Get(player.Character);
                paletteNames.Add(asset != null ? asset.name : string.Empty);
                wanted.Add(player.IsCpu ? 0 : player.Palette);
            }
            _palettes = CharacterPalettes.Resolve(paletteNames, wanted);
            if (_timeAttack && _players.Count > 0)
            {
                _best = LoadBest();
            }
            StartMatch();
        }

        private void OnEnable()
        {
            foreach (InputSystemAdapter input in _inputs)
            {
                input.Enable();
            }
        }

        private void OnDisable()
        {
            foreach (InputSystemAdapter input in _inputs)
            {
                input.Disable();
            }
        }

        private void OnDestroy()
        {
            // 抜けたときも、終わった試合（と 30 秒以上の試合）の記録は残す（docs/23 T10-9）。
            DisposeInstantReplay(notify: false);
            FinishCapture();
            foreach (InputSystemAdapter input in _inputs)
            {
                input.Dispose();
            }
            foreach (InputActionAsset asset in _assets)
            {
                Destroy(asset);
            }
        }

        /// <summary>
        /// シーンを直接再生したときの参加: キーボード＋マウスが P1、つながっているゲームパッドが P2 から。2 人に満たなければ、操作しない人を
        /// 足す（動かない相手）。キャラクターは番号の順に一覧から。
        /// </summary>
        public static List<LocalPlayerSetup> DevicePlayers(int characterCount)
        {
            var players = new List<LocalPlayerSetup>();
            if (Keyboard.current != null)
            {
                var devices = new List<InputDevice> { Keyboard.current };
                if (Mouse.current != null)
                {
                    devices.Add(Mouse.current);
                }
                players.Add(new LocalPlayerSetup(devices.ToArray(), "KEYBOARD", 0));
            }
            foreach (Gamepad gamepad in Gamepad.all)
            {
                players.Add(new LocalPlayerSetup(new InputDevice[] { gamepad }, $"GAMEPAD {players.Count + 1}", players.Count));
            }
            while (players.Count < 2)
            {
                players.Add(new LocalPlayerSetup(new InputDevice[0], "NONE", players.Count));
            }
            for (int i = 0; i < players.Count; i++)
            {
                players[i].Character = characterCount > 0 ? players[i].Character % characterCount : 0;
            }
            return players;
        }

        /// <summary>同じ人で試合を始め直す（IMatchControls）。</summary>
        public void Restart()
        {
            StartMatch();
        }

        /// <summary>キャラクター選択へ戻れるか（App のシーンから始めたときだけ。IMatchControls）。</summary>
        public bool CanReturnToCharacterSelect => _flow != null;

        // ローカル対戦には待機所がない（結果の画面は MAIN MENU のまま。IMatchControls）。
        bool IMatchControls.HasRoom => false;
        bool IMatchControls.CanBackToRoom => false;
        void IMatchControls.BackToRoom()
        {
        }
        bool IMatchControls.NewcomersWaiting => false;

        bool IMatchControls.TooFewPlayers => false;

        /// <summary>同じ人（機器）とキャラクターで、ローカル対戦のキャラクター選択へ戻る（IMatchControls。docs/15 T6-8）。</summary>
        public void ReturnToCharacterSelect()
        {
            if (_flow != null && !_flow.IsLoading)
            {
                _flow.ReturnToLocalSelect();
            }
        }

        /// <summary>メニューへ戻る（App のシーンから始めていなければ、再生を止める。IMatchControls）。</summary>
        public void Quit()
        {
            if (_flow != null)
            {
                if (!_flow.IsLoading)
                {
                    _flow.ShowMenu();
                }
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>
        /// タイムアタックはやり直す（一時停止の RETRY。Backspace と同じ）。対戦では何もしない（出現位置に戻さない。IPauseTarget）。
        /// </summary>
        public void ResetPlayer()
        {
            if (_timeAttack)
            {
                Restart();
            }
        }

        // タイムアタックの記録のキャラクターの鍵（アセットの名前）。
        private string CharacterKey => _players.Count > 0 ? _roster.Get(_players[0].Character).name : string.Empty;

        private Airerage.Runtime.Profile.TimeAttackRecord LoadBest()
        {
            return RecordStore.Load().BestTime(_stageKey, CharacterKey);
        }

        // クリアした挑戦を保存する（自己ベストの更新は PlayerProfile.RecordTimeAttack が決める）。
        private void SaveRun()
        {
            Airerage.Runtime.Profile.TimeAttackRecord record = _run.ToRecord(_stageKey, CharacterKey, BuildFingerprint.Value, DateTime.UtcNow);
            bool newRecord = false;
            System.Collections.Generic.List<Airerage.Runtime.Profile.RewardNotice> notices = null;
            RecordStore.Update(profile =>
            {
                newRecord = profile.RecordTimeAttack(record);
                // 日替わりのミッション（クリアの数。docs/23 6.28）と実績（クリアの数。6.27）。
                notices = Airerage.Runtime.Profile.DailyMissions.RecordTimeAttackClear(profile, DateTime.Now);
                notices.AddRange(Airerage.Runtime.Profile.ProfileRewards.Refresh(profile, Airerage.Runtime.Tutorial.TutorialRecord.Completed, DateTime.UtcNow));
            });
            if (notices != null && notices.Count > 0)
            {
                Airerage.Runtime.Presentation.RewardToastHud.Find().Show(notices);
            }
            _run.MarkSaved(newRecord);
            if (newRecord)
            {
                _best = record;
            }
            // ネットワークのランキング（docs/23 6.25）: 自己ベストを送り、今の順位を結果に出す（終わるのを待たない。できなくても遊べる）。
            Airerage.Runtime.Profile.OnlineRanking ranking = Airerage.Runtime.Profile.OnlineRanking.Find();
            if (ranking != null)
            {
                _run.Ranking = ranking.Load(Airerage.Runtime.Profile.RankingBoards.TimeBoard(_stageKey), RecordStore, newRecord);
            }
        }

        // 試合の記録（docs/23 T10-9）: ローカルの試合の入力はいつも確定しているので、毎ティックの全員の入力（CPU の入力も）を加える。
        // 終わってから ReplayCapture.TailTicks 記録したら保存する。
        private void RecordTick(int tick)
        {
            if (_capture == null || !_capture.WantsInputs)
            {
                return;
            }
            _capture.Record(tick, _tickInputs);
            if (_capture.WantsCheckpoint)
            {
                _capture.Checkpoint(_world.Checksum());
            }
            _capture.ObserveEnd(_world.Rules, _world.Match);
            if (_capture.IsComplete)
            {
                FinishCapture();
            }
        }

        // 今の試合の記録を残す（同じ記録は 2 回残さない）。対戦は終わった試合と 30 秒以上の試合を最近の試合へ。タイムアタックは
        // 自己ベストを更新した走りだけを TimeAttack へ（何度もやり直すので、最近の試合には入れない）。残せなくてもゲームは止めない。
        private void FinishCapture()
        {
            if (_capture == null || _capture.Saved || _capture.TickCount == 0)
            {
                return;
            }
            try
            {
                if (_world != null && _world.Tick == _capture.NextTick)
                {
                    // 最後に記録したティックのすぐ後のワールドなら、終わりのチェックサムも残す（同じティックに 2 回は残さない）。
                    _capture.Checkpoint(_world.Checksum());
                }
                if (_capture.Setup.Mode == ReplaySetup.Modes.TimeAttack)
                {
                    if (_run != null && _run.Cleared && _run.NewRecord)
                    {
                        _capture.MarkSaved(ReplayStorage.SaveTimeAttackBest(_capture.ToRecording(), _stageKey, CharacterKey));
                    }
                    return;
                }
                if (_capture.EndedAt >= 0 || _capture.IsComplete || _capture.LongEnoughToKeep)
                {
                    _capture.MarkSaved(ReplayStorage.SaveRecent(_capture.ToRecording(), DateTime.UtcNow, _capture.Setup.Mode, _capture.Setup.StageScene));
                }
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException || exception is System.IO.IOException)
            {
                Debug.LogError($"{name}: 試合の記録を残せませんでした（ゲームは続けます）: {exception}", this);
                _capture.MarkSaved(null);
            }
        }

        // 新しい試合のワールドを作る（試合ごとに乱数の種を変える。100 枚のコインの場所など）。
        private void StartMatch()
        {
            MatchRules rules = _match.Clone();
            if (!_timed)
            {
                rules.DurationTicks = 0;
            }
            rules.Seed = Environment.TickCount;
            Airerage.Runtime.Settings.ItemSettings items = Airerage.Runtime.Settings.ItemSettings.Load();
            if (_timeAttack)
            {
                // タイムアタック（docs/23 T10-8）: 決まったルール（オプションの RULES・ITEMS は当てない。アイテムなし・ステージの危険あり）。
                // 時間の制限はない（ホットエリア・100 枚のコインも出ない）。WANTED は出さない（集めたコインを持ち歩くのが前提）。
                rules.Game = MatchGame.TimeAttack;
                rules.DurationTicks = 0;
                rules.WantedHeldCoins = int.MaxValue;
                if (_attempt > 0)
                {
                    rules.CountdownTicks = Mathf.Max(1, _timeAttackRetryCountdownTicks);
                }
                _attempt++;
            }
            else
            {
                // 試合のルール（カスタムルール・ステージの危険。docs/23_quality_up_plan.md 6.5）はオプションの RULES のプリセット
                // （STANDARD なら何もしない）。
                Airerage.Runtime.Settings.RuleSettings.Load().ApplyTo(rules);
                // アイテムのモードはオプションの ITEMS で決める（ユーザーの要望、2026-11-05。docs/20_item_plan.md）。
                items.ApplyTo(rules);
            }
            // 前の試合の記録を残してから始める（再戦・やり直し）。
            FinishCapture();
            // ステージの危険を切った試合は、入れなかった危険の見た目と音も隠す（docs/23 6.5）。
            Airerage.Runtime.Presentation.StageHazardVisibility.Apply(rules.StageHazards);
            int count = _players.Count;
            // 試合の始めの設定（docs/23 T10-9）。ワールドはこの設定を JSON にして読み直した値で作るので、試合の記録から同じワールドを作り直せる。
            // タイムアタックには拠点を置かない。
            var setup = new ReplaySetup
            {
                Mode = _timeAttack ? ReplaySetup.Modes.TimeAttack : _flow != null && _flow.LocalSingle ? ReplaySetup.Modes.Single : ReplaySetup.Modes.Local,
                StageScene = _stageKey,
                Stage = _flow != null && _flow.Stages != null && _flow.TargetStage != null ? _flow.Stages.IndexOf(_flow.TargetStage) : -1,
                Match = rules,
                NoBank = _timeAttack,
                Viewer = 0,
                Date = DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture),
            };
            for (int p = 0; p < count; p++)
            {
                Vector3 spawn = SpawnPosition(p, count);
                IReadOnlyList<Airerage.Core.Items.ItemId> startItems = null;
                if (rules.ItemMode == Airerage.Core.Items.ItemMode.PreItem)
                {
                    // プリアイテム: 人はオプションの初期アイテム、CPU はランダムな違うアイテム（数は初期アイテム数）。
                    startItems = _players[p].IsCpu
                        ? Airerage.Runtime.Settings.ItemSettings.RandomItems(rules.StartItemCount, new System.Random(rules.Seed + 97 * (p + 1)))
                        : items.StartItemsUpTo(rules.StartItemCount);
                }
                CharacterConfigAsset character = _roster.Get(_players[p].Character);
                // チーム対戦（docs/19 T9-6）: 試合の前にチームを決める。
                setup.AddPlayer(character.Config, _players[p].Character, character.name, _players[p].DeviceName, spawn.ToNumerics(), SpawnFacing(spawn, count),
                    _players[p].Team, startItems, _players[p].IsCpu ? (int)_players[p].CpuLevel : -1);
            }
            _world = MatchWorldFactory.FromStored(_stage, setup, out string setupJson, out ReplaySetup stored);
            _capture = new ReplayCapture(setupJson, stored, _world.Tick, BuildFingerprint.Value);
            // 試合の後のリプレイ（docs/23 T10-11）: 記録係が加える確定した入力で、同じ設定の影のワールドを進めて名場面を集める。
            DisposeInstantReplay();
            _instant = InstantReplay.TryCreate(_stage, _capture);
            if (_instant != null)
            {
                _instant.Stepped += OnInstantStepped;
                _instant.Switched += OnInstantSwitched;
            }
            _run = _timeAttack ? new TimeAttackRun(_attempt, TimeAttackRules.TotalSpots(_coinSpawns), _best) : null;
            _tickInputs = new SimInput[count];
            _previous = new CharacterState[count];
            _cpus = new CpuPlayer[count];
            for (int p = 0; p < count; p++)
            {
                if (_players[p].IsCpu)
                {
                    _cpus[p] = new CpuPlayer(p, CpuTuning.For(_players[p].CpuLevel), rules.Seed + p);
                }
            }
            for (int p = 0; p < count; p++)
            {
                _previous[p] = _world.GetState(p);
            }
            _accumulator = 0f;
            for (int p = 0; p < _characterViews.Length; p++)
            {
                bool shown = p < count;
                _characterViews[p].gameObject.SetActive(shown);
                _wireViews[p].gameObject.SetActive(shown);
                _aimIndicators[p].gameObject.SetActive(shown && !IsCpu(p));
            }
            Ticked?.Invoke();
        }

        // 出現位置: ステージの出現位置の番号の順（人数より少なければ、最初の位置から横に並べる）。
        private Vector3 SpawnPosition(int player, int count)
        {
            if (_spawns.Count >= count)
            {
                return _spawns[player];
            }
            return _spawns[0] + new Vector3((player - (count - 1) * 0.5f) * 3f, 0f, 0f);
        }

        // 出現したときの向き: 全員の出現位置の中心の方を向く。
        private int SpawnFacing(Vector3 spawn, int count)
        {
            float center = 0f;
            for (int p = 0; p < count; p++)
            {
                center += SpawnPosition(p, count).x;
            }
            return spawn.x <= center / count ? 1 : -1;
        }

        private void Update()
        {
            for (int p = 0; p < _inputs.Count && !_inputBlocked; p++)
            {
                // メーデー（JUGGERNAUT の R）で場所を選んでいる間は、照準に場所を入れる。
                _inputs[p].UpdateTargeting(_world.GetState(p), IsCpu(p) ? null : _world.GetConfig(p), _world.Bounds);
                _inputs[p].Poll(_camera, _world.GetConfig(p).Wire.AimDeadzone);
            }
            if (_timeAttack && !_inputBlocked && SpeedScale > 0f && _inputs.Count > 0 && _inputs[0].ResetRequested)
            {
                // Backspace（位置のリセットのキー）ですぐやり直す（タイムアタック。docs/23 T10-8）。やり直す前に押したボタンは持ち越さない。
                _inputs[0].SuppressHeld();
                Restart();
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
            if (_mutedFrames > 0 && --_mutedFrames == 0 && _audio != null)
            {
                _audio.EffectsMuted = false;
            }
            // 試合の後のリプレイ（一時停止の間は止める）。
            _instant?.Update(Time.deltaTime * SpeedScale, _world.Phase == Airerage.Core.Match.MatchPhase.Finished);
            Render(SpeedScale > 0f ? _accumulator / SimTime.DeltaTime : 1f);
        }

        // 試合の後のリプレイの見せるワールドが 1 ティック進んだ: 表示と効果音に知らせる（試合の Ticked の代わり）。
        private void OnInstantStepped()
        {
            Ticked?.Invoke();
        }

        // 映すワールドが入れ替わった: 表示の覚えを新しいワールドで取り直す（その差を出来事として鳴らさない）。
        private void OnInstantSwitched()
        {
            _jackpotWatch = new JackpotPickupWatch();
            _audio = _audio != null ? _audio : FindFirstObjectByType<Airerage.Runtime.Audio.GameAudio>();
            if (_audio != null)
            {
                _audio.EffectsMuted = true;
                // 毎フレーム状態を見る表示（ステージの仕掛け・置かれた物）も同じ差を見るので、2 フレームは止めておく。
                _mutedFrames = 2;
            }
            Ticked?.Invoke();
        }

        private void DisposeInstantReplay(bool notify = true)
        {
            if (_instant == null)
            {
                return;
            }
            bool wasShowing = _instant.Showing;
            _instant.Stepped -= OnInstantStepped;
            _instant.Switched -= OnInstantSwitched;
            _instant.Dispose();
            _instant = null;
            if (wasShowing && notify)
            {
                OnInstantSwitched();
            }
        }

        private void StepTick()
        {
            for (int p = 0; p < _previous.Length; p++)
            {
                _previous[p] = _world.GetState(p);
                _tickInputs[p] = _inputs[p].ConsumeTick(_previous[p].Position);
                if (_cpus[p] != null)
                {
                    _tickInputs[p] = _cpus[p].Think(_world);
                }
            }
            int tick = _world.Tick;
            _world.Step(_tickInputs);
            if (_run != null)
            {
                _run.Observe(_world);
                if (_run.Cleared && !_run.Saved)
                {
                    SaveRun();
                }
            }
            RecordTick(tick);
            // 試合の後のリプレイを見せている間は、表示は見せるワールドを読むので知らせない（OnInstantStepped が知らせる）。
            if (_instant == null || !_instant.Showing)
            {
                Ticked?.Invoke();
            }
        }

        private void Render(float alpha)
        {
            // 試合の後のリプレイを見せている間は、その見せるワールドを描く（照準は出さない）。
            bool replaying = _instant != null && _instant.Showing;
            SimWorld world = replaying ? _instant.World : _world;
            if (replaying)
            {
                alpha = _instant.Alpha;
            }
            foreach (int picker in _jackpotWatch.Observe(this))
            {
                if (picker < _characterViews.Length && _characterViews[picker] != null)
                {
                    _characterViews[picker].PlayJackpotPickup();
                }
            }
            for (int p = 0; p < _previous.Length; p++)
            {
                CharacterState previous = replaying ? _instant.PreviousOf(p) : _previous[p];
                CharacterState current = world.GetState(p);
                CharacterConfig config = world.GetConfig(p);
                _characterViews[p].SetCostume(CharacterOf(p), PaletteOf(p), ColorOf(p));
                _characterViews[p].Render(previous, current, alpha, config.Movement.HalfExtents.ToUnity(), world.Tick);
                _characterViews[p].RenderAction(current, config.Combat, world.Rules.RespawnDelayTicks, config.Movement, config.Skills);
                _wireViews[p].Render(previous, current, alpha, config.Wire, StageZones.IsWireCharged(current, world.ActiveZones), _characterViews[p].WireOrigin);
                bool cloned = SimWorldFeed.TryGetClone(world, p, out CharacterState clone);
                _characterViews[p].RenderClone(cloned, clone, config.Movement.HalfExtents.ToUnity(), world.Tick, _wireViews[p]);

                if (_cpus[p] != null)
                {
                    continue;
                }
                // 照準: 表示の位置（補間した位置）から、その人の今の入力で射出したときの結果を予測して示す（強化と置かれた物も含める）。
                Vector3 origin = Vector3.Lerp(previous.Position.ToUnity(), current.Position.ToUnity(), alpha);
                System.Numerics.Vector3 simOrigin = origin.ToNumerics();
                SimInput shown = _inputs[p].Peek(simOrigin);
                var frame = new InputFrame(shown, current.PreviousButtons);
                WireTuning wire = Airerage.Core.Skills.SpeedBoosts.EffectiveConfig(current, config).Wire;
                // 照準の届く先（マウスカーソル・右スティックの倒し具合）まで（2026-11-12）。
                WireShotPreview preview = WireTargeting.PredictShot(simOrigin, frame.Aim, current.Facing, wire, world.Collision, frame.Reach);
                // 結果の画面（試合が終わった後）では出さない。始まる前のカウントダウンでは出す。
                // 照準を技に使っている間（Q の構え・R の場所選び・長押しの矢印）も出さない。
                bool hidden = replaying || current.Combat.InvisibleTicksLeft > 0 || world.Phase == Airerage.Core.Match.MatchPhase.Finished
                    || Airerage.Core.Skills.SkillRules.AimsWithCursor(current, config);
                bool hasCursor = AimIndicatorView.TryGetCursor(_inputs[p], shown, frame, origin, wire, out Vector3 cursor);
                _aimIndicators[p].Render(origin, current.Wire, preview, wire.MaxLength, hidden, hasCursor, cursor);
            }
        }
    }
}
