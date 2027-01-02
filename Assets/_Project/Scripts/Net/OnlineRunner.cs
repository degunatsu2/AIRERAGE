using System;
using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Physics;
using Airerage.Core.Rollback;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Input;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using SimInput = Airerage.Core.Input.PlayerInput;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Social;

namespace Airerage.Net
{
    /// <summary>
    /// オンライン接続の検証用シーン（Sandbox_Online）の進行と表示（docs/10_online_plan.md T2-7）。
    /// 画面左上のボタンで、ホストとして待ち受けるか、アドレスを指定して参加する。ホストが「Start」を押すと、
    /// そのとき参加している全員（最大4人）で始まる。通信とロールバックは OnlineSession が受け持ち、ここは入力と表示だけを扱う。
    /// 位置のリセットはできない（全員のシミュレーションを同じに保つため、入力以外で状態を変えない）。
    /// 巻き戻しでキャラクターの位置が飛んだときは、表示だけを少しずつ寄せる（CorrectionSmoother。T2-8）。
    /// 検証のため、自分が送るパケットに遅延と欠落を加えられる（往復の遅延を模擬するには全員で同じ値を選ぶ）。
    /// ステージ（T3-8）: シーンのステージの範囲（KnockoutBounds）、ギミック（StageZoneAuthoring）、出現位置（_spawnPoints）を使う。
    /// 右上の全員の情報（ScoreboardHud）、コンボの表示、効果音などは ISimulationFeed で読ませる。
    /// ロビーでは、画面の中央に待機所（WaitingRoomPanel。だれがつながっていて、どの番号がまだ空いているか）を、ホストにも
    /// クライアントにも出す。ホストはその下の「START」で始める。
    /// ネットワーク対戦の試合の仕組み（Match_Online。docs/15 T6-7）では _useConnection にする: App のシーンの OnlineConnection の接続を
    /// 使い、ロビー（待機所・キャラクター選択・ステージ選択）はメニューで済んでいる。読み込んだステージ（出現位置はステージの
    /// SpawnPointAuthoring）で、待っていた試合を始める（BeginPending）。接続の画面と待機所は出さない。Quit で接続を閉じてメニューへ。
    /// </summary>
    public sealed class OnlineRunner : MonoBehaviour, ISimulationFeed, IMatchControls, ILocalAimSource, ILocalItemMenu, IInstantReplaySource,
        Airerage.Runtime.Profile.ICareerSource, ISocialFeed, IRematchVote, ISpectatorBoard, Airerage.Runtime.Profile.IPlayerCards,
        Airerage.Runtime.Profile.IRankedFeed
    {
        [Tooltip("一覧がないときのキャラクター")]
        [SerializeField] private CharacterConfigAsset _character;
        [Tooltip("ロビーで選べるキャラクターの一覧（番号の順。全員が同じビルドのこと。なければ _character だけ。docs/13 T5-5）")]
        [SerializeField] private CharacterRoster _roster;
        [SerializeField] private InputActionAsset _inputActions;
        [Tooltip("試合の前にカメラを向ける位置。_spawnPoints がなければ、ここを中心に横に並べて出す")]
        [SerializeField] private Transform _spawnPoint;
        [Tooltip("プレイヤーごとの出現位置（番号の順）。人数より少なければ _spawnPoint を中心に横に並べる")]
        [SerializeField] private Transform[] _spawnPoints = new Transform[0];
        [Tooltip("プレイヤーごとの色（右上の表示に使う）")]
        [SerializeField] private Color[] _playerColors = new Color[0];
        [Tooltip("BGM の切り替えに使う（なくてもよい）")]
        [SerializeField] private GameAudio _audio;
        [Tooltip("地形として読み込むコライダーの層")]
        [SerializeField] private LayerMask _terrainMask = 1;
        [Tooltip("マウスポインターでの照準に使うカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("自分のキャラクターを追従するカメラ")]
        [SerializeField] private CinemachineCamera _followCamera;
        [Tooltip("プレイヤーごとの表示（最大4人分。番号の順）")]
        [SerializeField] private CharacterView[] _characterViews = new CharacterView[0];
        [SerializeField] private WireView[] _wireViews = new WireView[0];
        [SerializeField] private AimIndicatorView _aimIndicator;
        [SerializeField] private string _address = "127.0.0.1";
        [Tooltip("プレイヤーネーム（空なら P1〜P4）。前に入れた名前を PlayerPrefs から読む")]
        [SerializeField] private string _playerName = string.Empty;
        [SerializeField] private ushort _port = 7777;
        [Tooltip("ロールバックの設定（すべて【仮】。T2-9 で決める）")]
        [SerializeField] private RollbackSettings _rollback = new RollbackSettings();
        [Tooltip("巻き戻しで位置が飛んだときの表示の補正（すべて【仮】）")]
        [SerializeField] private CorrectionSmoothingSettings _smoothing = new CorrectionSmoothingSettings();
        [Tooltip("試合のルール（すべて【仮】。docs/12）。ホストのものを全員が使う。ロビーで「Timed match」を外すと時間の制限なし")]
        [SerializeField] private MatchRules _match = new MatchRules();
        [Tooltip("App のシーンの OnlineConnection の接続を使う（ネットワーク対戦の試合の仕組み Match_Online。docs/15 T6-7）")]
        [SerializeField] private bool _useConnection;

        // 遅延の模擬の選択肢（docs/10_online_plan.md T2-9 の評価の条件）。自分が送る側の遅延なので、往復はこの2倍。
        private static readonly (string Label, int DelayMs, int JitterMs)[] DelayPresets =
        {
            ("Off", 0, 0),
            ("RTT 50", 25, 3),
            ("RTT 100", 50, 5),
            ("RTT 150", 75, 8),
        };
        private static readonly int[] DropPresets = { 0, 2, 5 };
        // 100 枚のコインを取った人に JACKPOT の演出を出す（2026-11-25 の要望）。
        private JackpotPickupWatch _jackpotWatch = new JackpotPickupWatch();
        private static readonly string[] DelayLabels = Array.ConvertAll(DelayPresets, preset => preset.Label);
        private static readonly string[] DropLabels = Array.ConvertAll(DropPresets, percent => $"Loss {percent}%");

        private readonly List<string> _errors = new List<string>();
        private BoxTerrain _terrain;
        private OnlineStage _stage;
        private int _notifiedTick = -1;
        private bool _showDetails;
        private bool _timedMatch = true;
        private InputSystemAdapter _input;
        private CameraZoom _cameraZoom;
        private OnlineSession _session;
        private string _portText;
        private CorrectionSmoother _smoother;
        private string _message = string.Empty;
        private GUIStyle _style;
        private int _delayPreset;
        private int _dropPreset;
        private WaitingRoomPanel _waitingRoom;
        private GameFlow _flow;
        private GUIStyle _footer;
        private OnlineConnection _connection;
        // ステージの危険の見た目を合わせた試合のワールド（StageHazardVisibility）。
        private SimWorld _hazardWorld;

        /// <summary>今のセッション（始めていなければ null）。</summary>
        public OnlineSession Session => _session;

        /// <summary>このシーンのステージ（地形、出現位置、ステージの範囲、ギミック）。</summary>
        public OnlineStage Stage => _stage;

        /// <summary>シミュレーションが進んだときに通知する（ISimulationFeed。巻き戻しで計算し直したときも含む）。</summary>
        public event Action Ticked;

        private bool Running => _session != null && _session.World != null;

        /// <summary>戦績（U-4。docs/23 6.15）に数える自分の番号（観戦・途中から入って見ている間は数えない）。</summary>
        public int CareerPlayer => Running && !_session.IsSpectating ? _session.LocalPlayer : -1;

        /// <summary>プレイヤーの札（L-2。開始のメッセージで受け取った全員の札。見た目だけ。docs/23 6.27）。</summary>
        public Airerage.Runtime.Profile.PlayerCard CardOf(int index)
        {
            IReadOnlyList<Airerage.Runtime.Profile.PlayerCard> cards = _session != null ? _session.PlayerCards : null;
            return cards != null && index >= 0 && index < cards.Count ? cards[index] : Airerage.Runtime.Profile.PlayerCard.None;
        }

        /// <summary>ランク戦（O-3。docs/23 6.25）の読み取り口（試合の画面の表示が使う）。</summary>
        public bool RankedMatch => Running && _session.RankedMatch;

        public Airerage.Runtime.Profile.RankInfo RankOf(int index)
        {
            return RankedMatch && index >= 0 && index < _session.PlayerRanks.Count ? _session.PlayerRanks[index] : default;
        }

        public Airerage.Runtime.Profile.RankedOutcome RankedOutcome => RankedMatch ? _session.RankedResult : null;

        public int RankedLocalPlayer => CareerPlayer;

        /// <summary>戦績の試合の種類（ネットワーク対戦）。</summary>
        public Airerage.Runtime.Profile.CareerMode CareerMode => Airerage.Runtime.Profile.CareerMode.Network;

        /// <summary>戦績のステージ（StageDefinition.SceneName）。</summary>
        public string CareerStage => _session != null ? _session.StageSceneName : string.Empty;

        /// <summary>戦績を書くプロフィール（初めは ProfileStore.Default。テストで一時的なフォルダにする）。</summary>
        public Airerage.Runtime.Profile.ProfileStore CareerStorage
        {
            get => _careerStore ?? (_careerStore = Airerage.Runtime.Profile.ProfileStore.Default);
            set => _careerStore = value;
        }

        Airerage.Runtime.Profile.ProfileStore Airerage.Runtime.Profile.ICareerSource.CareerStore => CareerStorage;

        private Airerage.Runtime.Profile.ProfileStore _careerStore;

        // 試合の後のリプレイ（docs/23 T10-11）と、それを作った試合のワールド。確定した入力だけで影のワールドを進めるので、
        // 予測と巻き戻しで消える場面は出ない。
        private InstantReplay _instant;
        private SimWorld _instantWorld;
        // 映すワールドを入れ替えた後、効果音を止めておく残りのフレーム。
        private int _mutedFrames;

        /// <summary>今の試合の後のリプレイ（docs/23 T10-11。IInstantReplaySource）。</summary>
        public InstantReplay InstantReplay => _instant;

        // 表示に映すワールド（試合の後のリプレイを見せている間はその見せるワールド、ほかは試合のワールド）。
        private SimWorld Shown => _instant != null && _instant.Showing ? _instant.World : _session.World;

        // 観戦（docs/19）で見ているプレイヤーの番号（←→ ／ 十字キー・LB RB で切り替える）。
        private int _viewed;

        /// <summary>
        /// 画面の中心にするプレイヤー（参加していれば自分。観戦なら見ているプレイヤー）。カメラ・技の札・照準などは、この人について出す。
        /// </summary>
        public int ViewedPlayer => !Running ? -1 : _session.IsSpectating ? Mathf.Clamp(_viewed, 0, _session.PlayerCount - 1) : _session.LocalPlayer;

        /// <summary>
        /// 観戦の人の全員の札の帯（SpectatorBoardHud。docs/23 T10-22。O-5）を出しているか: 試合中に観戦していて、帯を隠していない
        /// （H ／ Y。SpectatorBoardHud.Enabled）。試合の後のリプレイを見せている間と、試合が終わった後は出さない。
        /// </summary>
        public bool SpectatorBoardShown => Running && _session.IsSpectating && SpectatorBoardHud.Enabled
            && !(_instant != null && _instant.Showing) && _session.World.Phase != MatchPhase.Finished;

        /// <summary>観戦で追う人を index にする（帯の札のクリック・数字のキー。抜けた人・範囲の外は何もしない）。</summary>
        public void ViewPlayer(int index)
        {
            if (!Running || !_session.IsSpectating || index < 0 || index >= _session.PlayerCount || _session.HasDeparted(index))
            {
                return;
            }
            _viewed = index;
        }

        // 表示と効果音の読み取り口（ISimulationFeed）。番号はプレイヤーの番号。
        int ISimulationFeed.CharacterCount => Running ? _session.PlayerCount : 0;
        int ISimulationFeed.LocalCharacter => ViewedPlayer;

        bool ILocalAimSource.TryPeekAim(int index, out System.Numerics.Vector2 aim)
        {
            aim = default;
            if (!Running || _input == null || index != _session.LocalPlayer)
            {
                return false;
            }
            Airerage.Core.Input.PlayerInput shown = _input.Peek(_session.World.GetState(index).Position);
            aim = shown.HasAim ? shown.Aim : shown.Move;
            return true;
        }

        bool ILocalAimSource.TryGetTargetCursor(int index, out System.Numerics.Vector2 cursor)
        {
            cursor = default;
            if (!Running || _input == null || index != _session.LocalPlayer || !_input.Targeting)
            {
                return false;
            }
            cursor = _input.TargetCursor;
            return true;
        }

        bool ILocalItemMenu.TryGetItemMenu(int index, out LocalItemMenu menu)
        {
            menu = default;
            if (!Running || _input == null || _session.IsSpectating || index != _session.LocalPlayer)
            {
                return false;
            }
            menu = new LocalItemMenu { Held = _input.ItemMenuHeld, Choices = _input.ItemMenuChoices, Slot = _input.ItemMenuSlot, Drop = _input.ItemMenuDrop, DropHeld = _input.ItemMenuDropHeld };
            return true;
        }

        Airerage.Core.Physics.ICollisionQuery ILocalAimSource.Collision => Running ? _session.World.Collision : null;
        StageBounds? ILocalAimSource.Bounds => Running ? _session.World.Bounds : null;
        CharacterState ISimulationFeed.GetState(int index) => Shown.GetState(index);
        CharacterConfig ISimulationFeed.GetConfig(int index) => Shown.GetConfig(index);
        CharacterConfigAsset ISimulationFeed.CharacterOf(int index) => CharacterAsset(
            Running && index >= 0 && index < _session.PlayerCharacters.Count ? _session.PlayerCharacters[index] : 0);

        // 試合の人ごとの衣装の色違い（V-14。開始の設定の色から、同じキャラクターで同じ色の人は後ろの人を替える。どの PC でも同じ結果。
        // 試合が変わったら作り直す）。
        private int[] _palettes = new int[0];
        private int _palettesMatch = -1;

        private int PaletteOf(int index)
        {
            if (!Running)
            {
                return 0;
            }
            int count = _session.PlayerCharacters.Count;
            if (_palettesMatch != _session.MatchNumber || _palettes.Length != count)
            {
                var names = new string[count];
                for (int p = 0; p < count; p++)
                {
                    CharacterConfigAsset asset = CharacterAsset(_session.PlayerCharacters[p]);
                    names[p] = asset != null ? asset.name : string.Empty;
                }
                _palettes = CharacterPalettes.Resolve(names, _session.PlayerPalettes);
                _palettesMatch = _session.MatchNumber;
            }
            return index >= 0 && index < _palettes.Length ? _palettes[index] : 0;
        }
        CharacterView ISimulationFeed.ViewOf(int index) => index >= 0 && index < _characterViews.Length ? _characterViews[index] : null;

        string ISimulationFeed.LabelOf(int index) => LabelOf(index);
        int ISimulationFeed.CurrentTick => Running ? Shown.Tick : 0;
        MatchRules ISimulationFeed.Rules => Running ? Shown.Rules : null;
        MatchState ISimulationFeed.Match => Running ? Shown.Match : MatchState.None;
        CoinField ISimulationFeed.Coins => Running ? Shown.Coins.Field : null;
        WorldObjects ISimulationFeed.Objects => Running ? Shown.Objects : null;
        IReadOnlyList<StagePlatform> ISimulationFeed.Platforms => Running ? Shown.Platforms : null;
        IReadOnlyList<StageTrap> ISimulationFeed.Traps => Running ? Shown.Traps : null;
        StageState ISimulationFeed.Stage => Running ? Shown.Stage : null;
        IReadOnlyList<StageZone> ISimulationFeed.Zones => Running ? Shown.Zones : null;
        IReadOnlyList<StageZone> ISimulationFeed.ActiveZones => Running ? Shown.ActiveZones : null;
        bool ISimulationFeed.TryGetClone(int index, out CharacterState clone) => SimWorldFeed.TryGetClone(Running ? Shown : null, index, out clone);

        PlayerStats ISimulationFeed.StatsOf(int index) => SimWorldFeed.StatsOf(Running ? Shown : null, index);
        IReadOnlyList<CoinSpawnPoint> ISimulationFeed.CoinSpawns => Running ? Shown.CoinSpawns : (IReadOnlyList<CoinSpawnPoint>)Array.Empty<CoinSpawnPoint>();
        IReadOnlyList<BankSpot> ISimulationFeed.BankSpots => Running ? Shown.BankSpots : (IReadOnlyList<BankSpot>)Array.Empty<BankSpot>();
        // チーム対戦ならチームの色（T9-6）。
        Color ISimulationFeed.ColorOf(int index) => Running && index >= 0 && index < Shown.CharacterCount
            ? TeamColors.ForCharacter(Shown.GetState(index), PlayerColor(index))
            : PlayerColor(index);

        // 人 index の色（色覚の補正を入れる。A-5）。
        private Color PlayerColor(int index) => index < _playerColors.Length ? TeamColors.Player(index, _playerColors[index]) : Color.white;

        /// <summary>ホストとして待ち受ける（port が 0 なら空いているポート）。失敗したら false で、理由を画面に出す。</summary>
        public bool StartHost(ushort port)
        {
            var configs = new List<CharacterConfig>();
            for (int i = 0; i < CharacterCount; i++)
            {
                configs.Add(CharacterAsset(i).Config);
            }
            return Open(() => OnlineSession.Host(port, _stage, configs, _rollback));
        }

        /// <summary>address:port のホストに参加する。失敗したら false で、理由を画面に出す。</summary>
        public bool StartJoin(string address, ushort port)
        {
            return Open(() => OnlineSession.Join(address, port, _stage, _rollback));
        }

        /// <summary>試合を始める（ホストのみ）。ロビーの選択で、時間の制限ありか、なしか。</summary>
        public void StartMatch()
        {
            _session.StartMatch(RulesForNextMatch());
        }

        /// <summary>
        /// 結果の画面の「Restart」を押せるか（ホストだけ。途中から部屋に入って待っている人がいれば押せない。BACK ROOM で待機所へ戻す。
        /// IMatchControls）。
        /// </summary>
        public bool CanRestart => HostRunning && !_session.HasLateJoiners && !TooFewPlayers;

        /// <summary>
        /// 2 人以上で始めた試合で、試合に出られる人が 1 人だけになったか（結果の画面でほかの人が EXIT で抜けた。再戦もキャラクター選択も
        /// できないので、BACK ROOM で待機所へ戻る。IMatchControls）。1 人で始めた検証用の試合（Sandbox_Online）は当てはまらない。
        /// </summary>
        public bool TooFewPlayers => _session != null && _session.State == OnlineSession.SessionState.Running
            && _session.LobbyParticipantCount < Mathf.Min(2, _session.PlayerCount);

        // ホストが試合中（結果を含む）か。
        private bool HostRunning => _session != null && _session.IsHost && _session.State == OnlineSession.SessionState.Running;

        /// <summary>結果の画面の 3 つ目の項目は BACK ROOM（App の接続を使う試合。IMatchControls）。</summary>
        public bool HasRoom => _connection != null;

        /// <summary>BACK ROOM を押せるか（ホストだけ。IMatchControls）。</summary>
        public bool CanBackToRoom => _connection != null && HostRunning;

        /// <summary>途中から部屋に入って待っている人がいるか（IMatchControls）。</summary>
        public bool NewcomersWaiting => _session != null && _session.HasLateJoiners;

        /// <summary>ホスト: 全員を待機所へ戻す（2026-11-03 のユーザーの要望。途中から入った人も、ここから参加を選べる）。</summary>
        public void BackToRoom()
        {
            if (!CanBackToRoom)
            {
                return;
            }
            _session.ReturnToLobby(LobbyPhase.Waiting);
            _smoother = null;
            _notifiedTick = -1;
        }

        /// <summary>同じ人で試合を始め直す（ホストのみ。ロビーで選んだルールで）。</summary>
        public void Restart()
        {
            if (!CanRestart)
            {
                return;
            }
            if (_connection != null)
            {
                _connection.Restart();
            }
            else
            {
                _session.RestartMatch(RulesForNextMatch());
            }
            _smoother = null;
            _notifiedTick = -1;
        }

        // ---- ピン（U-1）・エモート（U-2）・定型文（U-9）・再戦の投票（A-11）。docs/23 T10-21 ----

        private readonly PingButton _pingButton = new PingButton();
        private bool _pingWasHeld;
        private bool _pingByGamepad;
        private int _heardCommSerial;
        private readonly List<Vector2> _pingEnemies = new List<Vector2>();
        private readonly List<Vector2> _pingCoins = new List<Vector2>();

        public bool CommsAvailable => _session != null && _session.CommsAvailable;
        public int SocialLocalPlayer => _session != null ? _session.LocalPlayer : -1;
        public bool InMatch => _session != null && _session.LocalInMatch;
        public bool CanPing => _session != null && _session.CanPing;
        public IReadOnlyList<SocialEvent> SocialEvents => _session != null ? _session.CommsEvents : (IReadOnlyList<SocialEvent>)Array.Empty<SocialEvent>();
        public bool CanSend(CommsKind kind) => _session != null && _session.CanSendComms(kind);
        public bool SendEmote(EmoteId id) => _session != null && _session.SendEmote(id);
        public bool SendChat(ChatPhrase phrase) => _session != null && _session.SendChat(phrase);
        public bool SendPing(PingKind kind, Vector2 position) => _session != null && _session.SendPing(kind, position);

        public bool CanVoteRematch => _session != null && _session.CanVoteRematch && !_session.HasLateJoiners;
        public bool VotedRematch => _session != null && _session.LocalVotedRematch;
        public void VoteRematch(bool vote) => _session?.VoteRematch(vote);
        public bool HasVotedRematch(int player) => _session != null && _session.HasVotedRematch(player);
        public int RematchVotes => _session != null ? _session.RematchVotes : 0;
        public int RematchVoters => _session != null ? _session.RematchVoters : 0;
        public float RematchCountdown => _session != null ? _session.RematchCountdown : -1f;

        // 毎フレーム: 全員の投票がそろったら再戦を始め（ホスト）、ピンのボタンを見て、新しく届いたやり取りの音を鳴らす。
        private void UpdateComms()
        {
            if (_session == null)
            {
                return;
            }
            if (_session.RematchAgreed && CanRestart)
            {
                // ホスト以外の全員が「もう一回」に投票して、カウントダウンが終わった（A-11）。ホストの REMATCH と同じ。
                Restart();
                return;
            }
            UpdatePingButton();
            PlayCommsSounds();
        }

        private void UpdatePingButton()
        {
            bool canPing = _session.CanPing && Shown == _session.World;
            bool held = canPing && _input != null && _input.PingHeld;
            if (held && !_pingWasHeld)
            {
                _pingByGamepad = _input.PingByGamepad;
            }
            _pingWasHeld = held;
            PingGesture gesture = _pingButton.Update(held, Time.unscaledDeltaTime);
            if (gesture == PingGesture.None || !canPing)
            {
                return;
            }
            CharacterState me = _session.World.GetState(_session.LocalPlayer);
            var own = new Vector2(me.Position.X, me.Position.Y);
            if (gesture == PingGesture.Hold)
            {
                // 長押し: 自分の場所に「助けて」。
                _session.SendPing(PingKind.Help, own);
                return;
            }
            Vector2 point = own;
            if (!_pingByGamepad && Mouse.current != null && _camera != null
                && InputSystemAdapter.TryProjectToGameplayPlane(_camera, Mouse.current.position.ReadValue(), out Vector2 pointer))
            {
                point = pointer;
            }
            else if (_pingByGamepad)
            {
                Vector2 stick = _input.AimStick;
                if (stick.magnitude > 0.3f)
                {
                    point = own + stick.normalized * PingRules.GamepadReach * Mathf.Clamp01(stick.magnitude);
                }
            }
            CollectPingTargets(me);
            Vector2? bank = null;
            SimWorld world = _session.World;
            if (world.BankSpots.Count > 0)
            {
                System.Numerics.Vector2 spot = world.BankSpots[BankRules.SpotAt(world.Rules, world.BankSpots.Count, world.Tick)].Position;
                bank = new Vector2(spot.X, spot.Y);
            }
            PingKind kind = PingRules.Resolve(point, _pingEnemies, _pingCoins, bank, world.Rules.BankRadius, out Vector2 at);
            _session.SendPing(kind, at);
        }

        // ピンで指せる物: 見えている敵（煙の中・透明の敵は入れない。隠れている物は明かさない）と、拾えるコイン。
        private void CollectPingTargets(in CharacterState me)
        {
            _pingEnemies.Clear();
            _pingCoins.Clear();
            SimWorld world = _session.World;
            for (int p = 0; p < world.CharacterCount; p++)
            {
                if (p == _session.LocalPlayer || _session.HasDeparted(p))
                {
                    continue;
                }
                CharacterState other = world.GetState(p);
                var position = new System.Numerics.Vector2(other.Position.X, other.Position.Y);
                if (other.Combat.Team == me.Combat.Team || other.Combat.InvisibleTicksLeft > 0 || MinimapHud.InSmoke(world.Objects, position))
                {
                    continue;
                }
                _pingEnemies.Add(new Vector2(position.X, position.Y));
            }
            foreach (FieldCoin coin in world.Coins.Field.Coins)
            {
                _pingCoins.Add(new Vector2(coin.Position.X, coin.Position.Y));
            }
        }

        // 新しく届いたやり取りの音（ピンは「助けて」を低く、結果の画面のエモートは弾ける音）。待機所の音はメニューが鳴らす。
        private void PlayCommsSounds()
        {
            IReadOnlyList<SocialEvent> events = _session.CommsEvents;
            int newest = _heardCommSerial;
            for (int i = 0; i < events.Count; i++)
            {
                SocialEvent e = events[i];
                if (e.Serial <= _heardCommSerial)
                {
                    continue;
                }
                newest = Mathf.Max(newest, e.Serial);
                if (_audio == null || !e.FromMatch || !CommsSettings.Shows(e, _session.LocalPlayer))
                {
                    continue;
                }
                if (e.Kind == CommsKind.Ping)
                {
                    _audio.PlayPitched(SoundId.Ping, 0.8f, (PingKind)e.Id == PingKind.Help ? 0.75f : 1f);
                }
                else if (e.Kind == CommsKind.Emote)
                {
                    _audio.Play(SoundId.EmotePop, 0.7f, 0.08f);
                }
            }
            _heardCommSerial = newest;
        }

        // 試合中のピンの印（チームの味方のピンだけが届く）。
        private void DrawPings()
        {
            if (_session == null || !Running || _camera == null || Shown != _session.World || _session.World.Phase == MatchPhase.Finished)
            {
                return;
            }
            Vector2? from = null;
            if (_session.LocalPlayer >= 0 && _session.LocalPlayer < _session.World.CharacterCount && !_session.IsSpectating)
            {
                System.Numerics.Vector3 position = _session.World.GetState(_session.LocalPlayer).Position;
                from = new Vector2(position.X, position.Y);
            }
            SocialHud.DrawPings(_session.CommsEvents, _camera, _session.LocalPlayer, PlayerColor, from,
                HudScale.Factor);
        }

        /// <summary>
        /// 「キャラクター選択へ」を押せるか（App の接続を使う試合のホストだけ。IMatchControls）。クライアントはホストを待つ。
        /// </summary>
        public bool CanReturnToCharacterSelect => _connection != null && CanRestart;

        /// <summary>
        /// ホスト: 全員でロビーのキャラクター選択へ戻る（docs/15 T6-8）。接続はそのまま。全員の接続（OnlineConnection）がメニューを読み込み、
        /// ネットワーク対戦のメニューがキャラクター選択の画面を出す。
        /// </summary>
        public void ReturnToCharacterSelect()
        {
            if (!CanReturnToCharacterSelect)
            {
                return;
            }
            _session.ReturnToLobby(LobbyPhase.CharacterSelect);
            _smoother = null;
            _notifiedTick = -1;
        }

        /// <summary>ゲームを終える（エディタでは再生を止める）。App のシーンから始めたときは、メニューへ戻る（docs/15 T6-1）。</summary>
        public void Quit()
        {
            Leave();
            if (_flow != null)
            {
                _flow.ShowMenu();
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>ホストが使う試合のルール（値はシーンの設定。テストで短くするのに使う）。</summary>
        public MatchRules HostRules => _match;

        /// <summary>時間の制限ありで始めるか（ホストのロビーの選択。テスト用に公開）。</summary>
        public bool TimedMatch
        {
            get => _timedMatch;
            set => _timedMatch = value;
        }

        // 次の試合のルール: ロビーの選択（時間の制限なしなら制限だけをなくす）と、試合ごとの乱数の種（100 枚のコインの場所など）。
        private MatchRules RulesForNextMatch()
        {
            MatchRules rules = _match.Clone();
            // ランク戦（O-3）はいつも時間の制限あり。
            if (!_timedMatch && !(_session != null && _session.Ranked))
            {
                rules.DurationTicks = 0;
            }
            rules.Seed = Environment.TickCount;
            return rules;
        }

        /// <summary>セッションを閉じて、最初の画面に戻る（接続を使うときは、接続を閉じる）。</summary>
        public void Leave()
        {
            if (_connection != null)
            {
                _connection.Leave();
            }
            else
            {
                _session?.Dispose();
            }
            DisposeInstantReplay(notify: false);
            _session = null;
            _smoother = null;
            _delayPreset = 0;
            _dropPreset = 0;
            _notifiedTick = -1;
            UpdateViews();
            Ticked?.Invoke();
        }

        private void Awake()
        {
            if (_character == null || _inputActions == null || (_spawnPoint == null && !_useConnection) || _camera == null)
            {
                Debug.LogError($"{name}: CharacterConfigAsset、InputActionAsset、出現位置、Camera のどれかが設定されていません", this);
                enabled = false;
                return;
            }
            if (_useConnection)
            {
                _connection = FindFirstObjectByType<OnlineConnection>();
                if (_connection == null)
                {
                    Debug.LogError($"{name}: App のシーンの OnlineConnection がありません（App のシーンから始めてください）", this);
                    enabled = false;
                    return;
                }
            }
            if (string.IsNullOrEmpty(_playerName))
            {
                _playerName = OnlineSession.SanitizeName(PlayerPrefs.GetString(PlayerNameKey, string.Empty));
            }
            _localCharacter = Mathf.Clamp(PlayerPrefs.GetInt(CharacterKey, 0), 0, CharacterCount - 1);
            if (_characterViews.Length < OnlineSession.MaxPlayers || _wireViews.Length < OnlineSession.MaxPlayers)
            {
                Debug.LogError($"{name}: キャラクターとワイヤーの表示が {OnlineSession.MaxPlayers} 人分ありません", this);
                enabled = false;
                return;
            }
            _rollback.Validate();
            _smoothing.Validate();
            _match.Validate().ThrowIfInvalid();

            // App のシーンから始めたときの、ゲームの流れ（なければ null。Quit でメニューへ戻る）。
            _flow = FindFirstObjectByType<GameFlow>();

            // 複数のプレイヤーを同じ PC で動かすとき（Multiplayer Play Mode）、操作していないウィンドウも止めない。
            Application.runInBackground = true;

            _terrain = SceneTerrainBuilder.Build(_terrainMask, _errors);
            StageBounds? bounds = KnockoutBounds.Find(_errors);
            List<StageZone> zones = StageZoneAuthoring.Collect(_errors);
            List<CoinSpawnPoint> coinSpawns = CoinSpawnAuthoring.Collect(_errors);
            List<BankSpot> bankSpots = BankSpotAuthoring.Collect(_errors);
            List<StagePlatform> platforms = StagePlatformAuthoring.Collect(_errors);
            List<StageTrap> traps = StageTrapAuthoring.Collect(_errors);
            _stage = new OnlineStage(_terrain, SpawnPositions(), bounds, zones, coinSpawns, bankSpots, platforms, traps);
            foreach (string error in _errors)
            {
                Debug.LogError(error, this);
            }
            _input = new InputSystemAdapter(_inputActions);
            _portText = _port.ToString();
            if (_connection != null)
            {
                // ロビーで決めた試合を、読み込んだこのステージで始める（ほかの人も、それぞれ読み込んでから始める）。
                _session = _connection.Session;
                if (_session != null && _session.HasPendingStart)
                {
                    _session.BeginPending(_stage, _session.PendingStage);
                }
            }
        }

        private void Start()
        {
            // 表示は、同じシーンの表示（WireView など）の Awake が済んでから合わせる（読み込んだ順によらないように）。
            UpdateViews();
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
            DisposeInstantReplay(notify: false);
            if (_connection == null)
            {
                _session?.Dispose();
            }
            _session = null;
            _input?.Dispose();
            _waitingRoom?.Dispose();
        }

        private void Update()
        {
            if (_connection != null)
            {
                _session = _connection.Session;
                if (_session == null || _session.State == OnlineSession.SessionState.Ended)
                {
                    // 切れた（だれかが抜けた）。Esc・B・Start でもメニューへ戻れる。
                    if (BackPressed())
                    {
                        Quit();
                    }
                    if (_session == null)
                    {
                        return;
                    }
                }
            }
            if (_session == null)
            {
                return;
            }
            if (_session.State == OnlineSession.SessionState.Running && _session.Rejoining != OnlineSession.RejoinPhase.None && BackPressed())
            {
                // 切断から戻る途中（A-12）でも、待たずにメニューへ戻れる。
                Quit();
                return;
            }
            if (_session.State == OnlineSession.SessionState.Running && _session.IsSpectating)
            {
                // 観戦: 入力は送らない。見るプレイヤーを切り替える。
                SwitchViewed();
            }
            else if (_session.State == OnlineSession.SessionState.Running)
            {
                // 試合の前に押したボタンを、最初のティックに持ち込まない。メーデー（JUGGERNAUT の R）で場所を選んでいる間は、照準に場所を入れる。
                _input.UpdateTargeting(_session.World.GetState(_session.LocalPlayer), _session.World.GetConfig(_session.LocalPlayer), _session.World.Bounds);
                _input.Poll(_camera, _session.World.GetConfig(_session.LocalPlayer).Wire.AimDeadzone);
            }
            if (_connection != null)
            {
                _connection.Pump(Time.deltaTime, ConsumeLocalInput);
            }
            else
            {
                _session.Update(Time.deltaTime, ConsumeLocalInput);
            }
            UpdateSmoothing(Time.deltaTime);
            UpdateComms();
            if (_session == null)
            {
                return;
            }
            if (Running && _session.World != _hazardWorld)
            {
                // 新しい試合のワールド: ステージの危険を切った試合は、入れなかった危険の見た目と音も隠す（docs/23 6.5。観戦も同じ）。
                _hazardWorld = _session.World;
                StageHazardVisibility.Apply(_hazardWorld.Rules.StageHazards);
            }
            UpdateInstantReplay();
            UpdateViews();
            // 試合の後のリプレイを見せている間は、表示は見せるワールドを読むので知らせない（OnInstantStepped が知らせる）。
            if (Running && Shown == _session.World && _session.World.Tick != _notifiedTick)
            {
                _notifiedTick = _session.World.Tick;
                Ticked?.Invoke();
            }
        }

        // 試合の後のリプレイ（docs/23 T10-11）: 新しい試合のワールドができたら作り直し、試合がなくなったら捨てる。
        private void UpdateInstantReplay()
        {
            if (_mutedFrames > 0 && --_mutedFrames == 0 && _audio != null)
            {
                _audio.EffectsMuted = false;
            }
            SimWorld world = Running ? _session.World : null;
            if (world != _instantWorld)
            {
                DisposeInstantReplay();
                _instantWorld = world;
                if (world != null && _stage != null)
                {
                    var stage = new MatchStage(_stage.Terrain, _stage.Bounds, _stage.Zones, _stage.CoinSpawns, _stage.BankSpots, _stage.Platforms, _stage.Traps);
                    _instant = InstantReplay.TryCreate(stage, _session.Capture);
                    if (_instant != null)
                    {
                        _instant.Stepped += OnInstantStepped;
                        _instant.Switched += OnInstantSwitched;
                    }
                }
            }
            if (_instant != null && world != null)
            {
                // ネットワーク対戦は止められないので、実時間で進める。
                _instant.Update(Time.deltaTime, world.Phase == Airerage.Core.Match.MatchPhase.Finished);
            }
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
            _audio = _audio != null ? _audio : FindFirstObjectByType<GameAudio>();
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
            _instantWorld = null;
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

        // 観戦: ← → ／ A D（キーボード）、十字キーの左右・LB RB（ゲームパッド）で、見るプレイヤーを順に切り替える（抜けた人は飛ばす）。
        // 全員の札の帯（docs/23 T10-22）を出している間は、1〜8 のキーでその番号の人を選ぶ。H ／ Y で帯を出す・隠す。
        private void SwitchViewed()
        {
            int step = 0;
            Keyboard keyboard = Keyboard.current;
            bool toggle = false;
            if (keyboard != null)
            {
                step += keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame ? 1 : 0;
                step -= keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame ? 1 : 0;
                toggle |= keyboard.hKey.wasPressedThisFrame;
                if (SpectatorBoardShown)
                {
                    int picked = PickedDigit(keyboard);
                    if (picked >= 0 && picked < _session.PlayerCount && !_session.HasDeparted(picked) && picked != ViewedPlayer)
                    {
                        _viewed = picked;
                        UiSounds.Find().Play(SoundId.UiMove);
                    }
                }
            }
            foreach (Gamepad gamepad in Gamepad.all)
            {
                step += gamepad.dpad.right.wasPressedThisFrame || gamepad.rightShoulder.wasPressedThisFrame ? 1 : 0;
                step -= gamepad.dpad.left.wasPressedThisFrame || gamepad.leftShoulder.wasPressedThisFrame ? 1 : 0;
                toggle |= gamepad.buttonNorth.wasPressedThisFrame;
            }
            if (toggle && _session.World.Phase != MatchPhase.Finished)
            {
                SpectatorBoardHud.Enabled = !SpectatorBoardHud.Enabled;
                UiSounds.Find().Play(SoundId.UiMove);
            }
            int count = _session.PlayerCount;
            if (step == 0 || count <= 0)
            {
                _viewed = Mathf.Clamp(_viewed, 0, Mathf.Max(0, count - 1));
                return;
            }
            int viewed = Mathf.Clamp(_viewed, 0, count - 1);
            for (int i = 0; i < count; i++)
            {
                viewed = ((viewed + (step > 0 ? 1 : -1)) % count + count) % count;
                if (!_session.HasDeparted(viewed))
                {
                    break;
                }
            }
            _viewed = viewed;
            UiSounds.Find().Play(SoundId.UiMove);
        }

        // 押された数字のキー（1〜8。上の段とテンキー）の番号（0 から。押されていなければ -1）。
        private static int PickedDigit(Keyboard keyboard)
        {
            Key[] row = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8 };
            Key[] pad = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8 };
            for (int i = 0; i < row.Length; i++)
            {
                if (keyboard[row[i]].wasPressedThisFrame || keyboard[pad[i]].wasPressedThisFrame)
                {
                    return i;
                }
            }
            return -1;
        }

        private static bool BackPressed()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                return true;
            }
            foreach (Gamepad gamepad in Gamepad.all)
            {
                if (gamepad.buttonEast.wasPressedThisFrame || gamepad.startButton.wasPressedThisFrame)
                {
                    return true;
                }
            }
            return false;
        }

        // 出現位置（_spawnPoints がなければ _spawnPoint。人数分なければ、最初の位置を中心に横に並べる。OnlineStage.SpawnPosition）。接続を使うときは、
        // 読み込んだステージのシーンの出現位置（SpawnPointAuthoring）。
        private List<System.Numerics.Vector3> SpawnPositions()
        {
            var spawns = new List<System.Numerics.Vector3>();
            if (_useConnection)
            {
                foreach (Vector3 spawn in SpawnPointAuthoring.Collect())
                {
                    spawns.Add(spawn.ToNumerics());
                }
                return spawns;
            }
            foreach (Transform spawn in _spawnPoints)
            {
                if (spawn != null)
                {
                    spawns.Add(spawn.position.ToNumerics());
                }
            }
            if (spawns.Count == 0)
            {
                // 人数より少なければ、OnlineStage が最初の位置を中心に横に並べる。
                spawns.Add(_spawnPoint.position.ToNumerics());
            }
            return spawns;
        }

        private void UpdateSmoothing(float deltaTime)
        {
            if (_session.World == null)
            {
                return;
            }
            if (_smoother == null)
            {
                _smoother = new CorrectionSmoother(_session.PlayerCount, _smoothing);
            }
            for (int p = 0; p < _session.PlayerCount; p++)
            {
                _smoother.AddCorrection(p, _session.ConsumeCorrection(p).ToUnity());
            }
            _smoother.Update(deltaTime);
        }

        // 表示に使う、直前と今のティックの状態（表示の補正のずれを足す）。
        private void DisplayedStates(int player, out CharacterState previous, out CharacterState current)
        {
            previous = _session.PreviousStates[player];
            current = _session.World.GetState(player);
            if (_smoother == null)
            {
                return;
            }
            System.Numerics.Vector3 offset = _smoother.Offset(player).ToNumerics();
            previous.Position += offset;
            current.Position += offset;
        }

        private SimInput ConsumeLocalInput(int tick)
        {
            // 照準の方向は、今の自分の位置から求める（入力遅延の間の移動は小さいので無視する）。
            return _input.ConsumeTick(_session.World.GetState(_session.LocalPlayer).Position);
        }

        private bool Open(Func<OnlineSession> open)
        {
            Leave();
            try
            {
                _session = open();
                _session.LocalName = _playerName;
                _session.LocalCharacter = _localCharacter;
                _message = string.Empty;
                return true;
            }
            catch (InvalidOperationException e)
            {
                _message = e.Message;
                Debug.LogError($"{name}: 接続を始められません: {e.Message}", this);
            }
            catch (ArgumentException e)
            {
                _message = e.Message;
                Debug.LogError($"{name}: 接続を始められません: {e.Message}", this);
            }
            return false;
        }

        private void UpdateViews()
        {
            bool running = _session != null && _session.World != null;
            int count = running ? _session.PlayerCount : 0;
            for (int p = 0; p < _characterViews.Length; p++)
            {
                bool shown = p < count;
                _characterViews[p].gameObject.SetActive(shown);
                _wireViews[p].gameObject.SetActive(shown);
            }
            bool spectating = running && _session.IsSpectating;
            if (_aimIndicator != null)
            {
                // 観戦では照準を出さない（操作していない）。
                _aimIndicator.gameObject.SetActive(running && !spectating);
            }
            if (!running)
            {
                if (_followCamera != null)
                {
                    _followCamera.Follow = _spawnPoint;
                }
                return;
            }

            // 試合の後のリプレイを見せている間は、その見せるワールドを描く（補正のずれは足さない。照準は出さない）。
            bool replaying = _instant != null && _instant.Showing;
            SimWorld world = replaying ? _instant.World : _session.World;
            float alpha = replaying ? _instant.Alpha : Mathf.Clamp01(_session.Alpha);
            int viewed = ViewedPlayer;
            WireTuning wire = world.GetConfig(viewed).Wire;
            for (int p = 0; p < count; p++)
            {
                // 体の大きさはキャラクターごと（JUGGERNAUT はふつうより大きい）。
                CharacterConfig config = world.GetConfig(p);
                Vector3 halfExtents = config.Movement.HalfExtents.ToUnity();
                CharacterState previous;
                CharacterState current;
                if (replaying)
                {
                    previous = _instant.PreviousOf(p);
                    current = world.GetState(p);
                }
                else
                {
                    DisplayedStates(p, out previous, out current);
                }
                _characterViews[p].SetCostume(((ISimulationFeed)this).CharacterOf(p), PaletteOf(p), ((ISimulationFeed)this).ColorOf(p));
                _characterViews[p].Render(previous, current, alpha, halfExtents, world.Tick);
                _characterViews[p].RenderAction(current, config.Combat, world.Rules.RespawnDelayTicks, config.Movement, config.Skills);
                _wireViews[p].Render(previous, current, alpha, wire, StageZones.IsWireCharged(current, world.ActiveZones), _characterViews[p].WireOrigin);
                bool cloned = SimWorldFeed.TryGetClone(world, p, out CharacterState clone);
                _characterViews[p].RenderClone(cloned, clone, halfExtents, world.Tick, _wireViews[p]);
            }

            foreach (int picker in _jackpotWatch.Observe(this))
            {
                if (picker < count && _characterViews[picker] != null)
                {
                    _characterViews[picker].PlayJackpotPickup();
                }
            }

            Transform local = _characterViews[viewed].transform;
            if (_followCamera != null && _cameraZoom == null)
            {
                _cameraZoom = _followCamera.GetComponent<CameraZoom>();
            }
            // ステージ全体を見せている間（JUGGERNAUT のフラックの構え・メーデーの場所選び。CameraZoom.SetOverview）は、追う相手を変えない。
            bool overview = _cameraZoom != null && _cameraZoom.InOverview;
            if (_followCamera != null && _followCamera.Follow != local && !overview)
            {
                _followCamera.Follow = local;
            }
            if (!spectating && !replaying)
            {
                RenderAim(alpha, wire);
            }
            else if (_aimIndicator != null && replaying)
            {
                _aimIndicator.gameObject.SetActive(false);
            }
        }

        private void RenderAim(float alpha, WireTuning wire)
        {
            if (_aimIndicator == null)
            {
                return;
            }
            // 表示の位置（補間した位置）から、今の入力で射出したときの結果を予測して示す。
            DisplayedStates(_session.LocalPlayer, out CharacterState previous, out CharacterState current);
            Vector3 origin = Vector3.Lerp(previous.Position.ToUnity(), current.Position.ToUnity(), alpha);
            System.Numerics.Vector3 simOrigin = origin.ToNumerics();
            Airerage.Core.Input.PlayerInput shownInput = _input.Peek(simOrigin);
            var frame = new InputFrame(shownInput, current.PreviousButtons);
            // 強化（キャッスルインジエアーの空中への接続など）も含めた調整値で予測する。照準の届く先（マウスカーソル・右スティックの
            // 倒し具合）まで（2026-11-12）。
            wire = Airerage.Core.Skills.SpeedBoosts.EffectiveConfig(current, _session.World.GetConfig(_session.LocalPlayer)).Wire;
            WireShotPreview preview = WireTargeting.PredictShot(simOrigin, frame.Aim, current.Facing, wire, _session.World.Collision, frame.Reach);
            // 結果の画面（試合が終わった後）では出さない。始まる前のカウントダウンでは出す。
            // 照準を技に使っている間（Q の構え・R の場所選び・長押しの矢印）も出さない。
            bool hidden = current.Combat.InvisibleTicksLeft > 0 || _session.World.Phase == Airerage.Core.Match.MatchPhase.Finished
                || Airerage.Core.Skills.SkillRules.AimsWithCursor(current, _session.World.GetConfig(_session.LocalPlayer));
            bool hasCursor = Airerage.Runtime.Presentation.AimIndicatorView.TryGetCursor(_input, shownInput, frame, origin, wire, out Vector3 cursor);
            _aimIndicator.Render(origin, current.Wire, preview, wire.MaxLength, hidden, hasCursor, cursor);
        }

        private void OnGUI()
        {
            if (_style == null)
            {
                _style = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 14 });
                _style.normal.textColor = Color.white;
            }
            DrawSpectatorBanner();
            DrawPings();
            if (_session != null)
            {
                // 途中から人が入った知らせ（左下の黄色い文字。2026-11-03）。
                // 観戦の帯を出している間は、帯の上に出す（docs/23 T10-22）。
                JoinNoticeHud.Draw(_session.JoinNotices, SpectatorBoardShown ? SpectatorBoardHud.ReservedHeight(_session.PlayerCount) : 0f);
            }
            DrawRejoinOverlay();
            if (_connection != null)
            {
                DrawConnectionState();
                return;
            }

            // 試合中は小さくして、コンボの表示（左）と重ならないようにする（詳細は「Details」で開く）。
            bool compact = Running && !_showDetails;
            GUILayout.BeginArea(new Rect(10f, 10f, 460f, compact ? 120f : 600f), GUI.skin.box);
            if (_session == null)
            {
                DrawConnectPanel();
            }
            else
            {
                DrawSessionPanel(compact);
            }
            GUILayout.EndArea();

            if (_session != null && _session.State == OnlineSession.SessionState.Lobby)
            {
                DrawWaitingRoom();
            }
        }

        // 接続を使うとき: 試合中は何も出さない（HUD だけ）。切れたら、理由とメニューへ戻るボタン。
        // 観戦の間は、画面の下の真ん中に「SPECTATING: 見ている人」と切り替えの案内（docs/19）。
        private void DrawSpectatorBanner()
        {
            if (!Running || !_session.IsSpectating || SpectatorBoardShown)
            {
                return;
            }
            if (!HudCanvas.Painting)
            {
                return;
            }
            int viewed = ViewedPlayer;
            IReadOnlyList<string> names = _session.PlayerNames;
            string name = viewed < names.Count && !string.IsNullOrEmpty(names[viewed]) ? names[viewed] : $"P{viewed + 1}";
            Color color = PlayerColor(viewed);
            float unit = HudScale.Factor;
            var rect = new Rect(Screen.width * 0.5f - 280f * unit, Screen.height - 104f * unit, 560f * unit, 74f * unit);
            HudPlate.Ink(rect, color, 1f, 0.16f, 5f * unit);
            HudCanvas.Begin(rect);
            HudCanvas.Text(Loc.T($"SPECTATING: {name}", $"観戦中: {name}"), 0f, 6f * unit, 17f * unit, 0.5f, Color.white, 480f * unit);
            HudCanvas.Text(InputPrompts.Resolve(Loc.T("< >  /  LB RB: SWITCH PLAYER", "← → ／ LB RB: 視点の切り替え")), 0f, -22f * unit, 12f * unit, 0.5f, new Color(0.7f, 0.76f, 0.88f), 460f * unit);
            HudCanvas.End();
        }

        // 切断から戻る途中（docs/23 T10-23 A-12）: 画面の中央に、つなぎ直している・追いついている割合。試合の表示は止まったまま。
        private void DrawRejoinOverlay()
        {
            if (_session == null || _session.State != OnlineSession.SessionState.Running || _session.Rejoining == OnlineSession.RejoinPhase.None)
            {
                return;
            }
            if (!HudCanvas.Painting)
            {
                return;
            }
            string title;
            switch (_session.Rejoining)
            {
                case OnlineSession.RejoinPhase.Reconnecting:
                case OnlineSession.RejoinPhase.AwaitingWelcome:
                    title = Loc.T("RECONNECTING...", "再接続中……");
                    break;
                case OnlineSession.RejoinPhase.CatchingUp:
                    int percent = Mathf.FloorToInt(_session.RejoinProgress * 100f);
                    title = Loc.T($"SYNCING {percent}%", $"試合を同期中 {percent}%");
                    break;
                default:
                    title = Loc.T("REJOINING THE MATCH...", "試合に復帰中……");
                    break;
            }
            float unit = HudScale.Fit;
            var accent = new Color(0.35f, 0.9f, 1f);
            var box = new Rect(Screen.width * 0.5f - 330f * unit, Screen.height * 0.5f - 74f * unit, 660f * unit, 148f * unit);
            HudPlate.Ink(box, accent, 1f, 0.14f, 6f * unit);
            HudCanvas.Begin(box);
            HudCanvas.Text(title, 0f, 24f * unit, 24f * unit, 0.5f, Color.white, 560f * unit);
            if (_session.Rejoining != OnlineSession.RejoinPhase.CatchingUp)
            {
                HudCanvas.Text(_session.Status, 0f, -8f * unit, 13f * unit, 0.5f, new Color(0.74f, 0.8f, 0.92f), 560f * unit);
            }
            HudCanvas.Text(InputPrompts.Resolve(Loc.T("Esc / B: BACK TO MENU", "Esc ／ B: メニューへ戻る")), 0f, -50f * unit, 12f * unit, 0.5f, new Color(0.62f, 0.68f, 0.8f), 520f * unit);
            HudCanvas.End();
            if (_session.Rejoining == OnlineSession.RejoinPhase.CatchingUp)
            {
                HudPlate.Bar(box.center + new Vector2(0f, 6f * unit), 480f * unit, 11f * unit, _session.RejoinProgress, accent);
            }
        }

        private void DrawConnectionState()
        {
            if (_session != null && _session.State != OnlineSession.SessionState.Ended)
            {
                return;
            }
            float unit = HudScale.Fit;
            var accent = new Color(1f, 0.32f, 0.3f);
            var box = new Rect(Screen.width * 0.5f - 350f * unit, Screen.height * 0.5f - 120f * unit, 700f * unit, 240f * unit);
            var button = new Rect(Screen.width * 0.5f - 230f * unit, box.yMax - 88f * unit, 460f * unit, 52f * unit);
            bool over = button.Contains(Event.current.mousePosition);
            HudPlate.Ink(box, accent, 1f, 0.12f, 7f * unit);
            HudPlate.Plate(button, over ? accent : Skin.Paper, over ? Skin.Paper : accent, 1f, 0.2f, 5f * unit);
            if (HudCanvas.Painting)
            {
                HudCanvas.Begin(box);
                HudCanvas.Text(_session != null ? _session.Status : Loc.T("Disconnected", "切断されました"), 0f, 62f * unit, 21f * unit, 0.5f, Color.white, 590f * unit);
                HudCanvas.Text(Loc.T("The match ended because a player left.", "プレイヤーが退出したため、試合を終了しました"), 0f, 20f * unit, 14f * unit, 0.5f,
                    new Color(0.74f, 0.8f, 0.92f), 580f * unit);
                HudCanvas.End();
                HudPlate.Text(button, InputPrompts.Resolve(Loc.T("Back to menu (Esc / B)", "メニューへ戻る（Esc ／ B）")), 16f * unit, over ? Color.white : Skin.Ink, 0.5f);
            }
            if (GUI.Button(button, GUIContent.none, GUIStyle.none))
            {
                UiSounds.Find().Play(SoundId.UiConfirm);
                Quit();
                ExitGui();
            }
        }

        // 待機所: 画面の中央に、番号ごとの札。ホストは下に時間の制限の切り替えと「START」、クライアントは待っている案内。
        private void DrawWaitingRoom()
        {
            if (_waitingRoom == null)
            {
                _waitingRoom = new WaitingRoomPanel();
                _footer = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter });
                _footer.normal.textColor = Color.white;
            }
            const float padding = 18f;
            float width = WaitingRoomPanel.PlateWidth + padding * 2f;
            float height = WaitingRoomPanel.Height + 70f + CharacterRowHeight + padding * 2f;
            var box = new Rect((Screen.width - width) * 0.5f, Mathf.Max(10f, (Screen.height - height) * 0.5f), width, height);
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = previous;

            string subtitle = _session.IsHost
                ? $"Hosting on port {_session.Port}. Friends join with your address."
                : "Connected. The host starts the match.";
            float y = _waitingRoom.Draw(new Vector2(box.x + padding, box.y + padding), _session.Roster, _session.LocalPlayer,
                PlayerColor, subtitle,
                character => CharacterAsset(character).DisplayName, character => CharacterAsset(character).Logo);

            // 自分のキャラクターの選択（◀ ▶ で一覧を回る。docs/13 T5-5）。
            var row = new Rect(box.x + padding, y + 2f, WaitingRoomPanel.PlateWidth, CharacterRowHeight - 6f);
            if (GUI.Button(new Rect(row.x, row.y, 40f, row.height), "<"))
            {
                UiSounds.Find().Play(SoundId.UiMove);
                LocalCharacter = (_localCharacter + CharacterCount - 1) % CharacterCount;
            }
            if (GUI.Button(new Rect(row.xMax - 40f, row.y, 40f, row.height), ">"))
            {
                UiSounds.Find().Play(SoundId.UiMove);
                LocalCharacter = (_localCharacter + 1) % CharacterCount;
            }
            // 選んでいるキャラクターのロゴ（docs/13 T5-8）と名前を、並べて中央に。
            CharacterConfigAsset selected = CharacterAsset(_localCharacter);
            string label = $"CHARACTER: {selected.DisplayName}";
            float logoSize = row.height - 2f;
            float labelWidth = GameFonts.CalcSize(_footer, new GUIContent(label)).x;
            float logoWidth = selected.Logo != null ? logoSize + 6f : 0f;
            float labelX = row.center.x - (labelWidth + logoWidth) * 0.5f;
            if (selected.Logo != null)
            {
                GUI.DrawTexture(new Rect(labelX, row.y + 1f, logoSize, logoSize), selected.Logo, ScaleMode.ScaleToFit);
            }
            GuidePlate.DrawText(new Rect(labelX + logoWidth, row.y, labelWidth + 4f, row.height), label, _footer, Color.white);
            y += CharacterRowHeight;

            var footer = new Rect(box.x + padding, y + 4f, WaitingRoomPanel.PlateWidth, 56f);
            if (_session.IsHost)
            {
                int seconds = _match.DurationTicks / SimTime.TicksPerSecond;
                _timedMatch = GUI.Toggle(new Rect(footer.x, footer.y, footer.width, 20f), _timedMatch,
                    $" Timed match ({seconds / 60}:{seconds % 60:00}). Off = free play");
                // この検証用のシーンは個人戦だけ（チーム対戦はメニューの NETWORK VS）。5 人以上では始めない。
                string problem = _session.WaitingProblem;
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && problem == null;
                bool start = GUI.Button(new Rect(footer.x, footer.y + 24f, footer.width, 32f), problem ?? "START");
                GUI.enabled = enabled;
                if (start)
                {
                    UiSounds.Find().Play(SoundId.UiConfirm);
                    StartMatch();
                    ExitGui();
                }
            }
            else
            {
                int dots = 1 + (int)(Time.unscaledTime * 2f) % 3;
                GuidePlate.DrawText(footer, Loc.T("Waiting for the host to start", "ホストの開始を待っています") + new string('.', dots), _footer,
                    new Color(1f, 1f, 1f, 0.8f));
            }
        }

        private const string PlayerNameKey = OnlineConnection.PlayerNameKey;
        private const string CharacterKey = CharacterRoster.SelectedPreferenceKey;
        private const float CharacterRowHeight = 38f;

        private int _localCharacter;

        /// <summary>選べるキャラクターの数（一覧がなければ 1）。</summary>
        public int CharacterCount => _roster != null && _roster.Count > 0 ? _roster.Count : 1;

        /// <summary>番号のキャラクターのアセット（一覧がなければ _character）。</summary>
        public CharacterConfigAsset CharacterAsset(int index)
        {
            return _roster != null && _roster.Count > 0 ? _roster.Get(index) : _character;
        }

        /// <summary>自分が選んだキャラクターの番号（ロビーで ◀ ▶。覚えておき、セッションにも渡す。テスト用にも公開）。</summary>
        public int LocalCharacter
        {
            get => _localCharacter;
            set
            {
                _localCharacter = Mathf.Clamp(value, 0, CharacterCount - 1);
                PlayerPrefs.SetInt(CharacterKey, _localCharacter);
                if (_session != null)
                {
                    _session.LocalCharacter = _localCharacter;
                }
            }
        }

        /// <summary>表示用の名前（入力したプレイヤーネーム。なければ P1〜P4）。</summary>
        public string LabelOf(int index)
        {
            IReadOnlyList<string> names = _session != null ? _session.PlayerNames : null;
            string name = names != null && index >= 0 && index < names.Count ? names[index] : string.Empty;
            return string.IsNullOrEmpty(name) ? SlotLabels.Player(index) : name;
        }

        /// <summary>自分のプレイヤーネーム（テスト用にも公開。セッションにも渡す）。</summary>
        public string PlayerName
        {
            get => _playerName;
            set
            {
                _playerName = OnlineSession.SanitizeName(value);
                if (_session != null)
                {
                    _session.LocalName = _playerName;
                }
            }
        }

        // プレイヤーネームの入力欄（ロビーの前とロビーで）。変えたら覚えておき、セッションにも渡す。
        private void DrawNameField()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Name", _style, GUILayout.Width(70f));
            string edited = GUILayout.TextField(_playerName, OnlineSession.MaxNameLength, GUILayout.Width(160f));
            GUILayout.Label("(empty = P1-P4)", _style);
            GUILayout.EndHorizontal();
            if (edited != _playerName)
            {
                PlayerName = edited;
                PlayerPrefs.SetString(PlayerNameKey, _playerName);
            }
        }

        private void DrawConnectPanel()
        {
            GUILayout.Label("Online (T2-7)", _style);
            DrawNameField();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Address", _style, GUILayout.Width(70f));
            _address = GUILayout.TextField(_address, GUILayout.Width(160f));
            GUILayout.Label("Port", _style, GUILayout.Width(40f));
            _portText = GUILayout.TextField(_portText, GUILayout.Width(70f));
            GUILayout.EndHorizontal();

            bool validPort = ushort.TryParse(_portText, out ushort port);
            GUILayout.BeginHorizontal();
            GUI.enabled = validPort;
            if (GUILayout.Button("Host"))
            {
                UiSounds.Find().Play(SoundId.UiConfirm);
                StartHost(port);
                ExitGui();
            }
            if (GUILayout.Button("Join"))
            {
                UiSounds.Find().Play(SoundId.UiConfirm);
                StartJoin(_address, port);
                ExitGui();
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (!validPort)
            {
                GUILayout.Label(Loc.T("Port must be 0-65535", "ポートは0〜65535の範囲で入力してください"), _style);
            }
            if (_message.Length > 0)
            {
                GUILayout.Label(_message, _style);
            }
            // App のシーンから始めたときは、メニューへ戻れる（docs/15 T6-1）。
            if (_flow != null && GUILayout.Button("Back to menu"))
            {
                UiSounds.Find().Play(SoundId.UiConfirm);
                _flow.ShowMenu();
                ExitGui();
            }
        }

        private void DrawSessionPanel(bool compact)
        {
            GUILayout.Label(_session.Status, _style);
            if (Running)
            {
                GUILayout.BeginHorizontal();
                _showDetails = GUILayout.Toggle(_showDetails, "Details");
                if (_audio != null)
                {
                    bool bgm = GUILayout.Toggle(_audio.BgmEnabled, "BGM");
                    if (bgm != _audio.BgmEnabled)
                    {
                        _audio.BgmOn = bgm;
                    }
                }
                if (GUILayout.Button("Leave"))
                {
                    Leave();
                    ExitGui();
                }
                GUILayout.EndHorizontal();
                if (compact)
                {
                    if (_session.IsHost && _session.Desyncs.Count > 0)
                    {
                        GUILayout.Label($"Desyncs {_session.Desyncs.Count}", _style);
                    }
                    return;
                }
            }
            if (_session.State == OnlineSession.SessionState.Lobby)
            {
                DrawNameField();
            }

            RollbackSession rollback = _session.Session;
            if (rollback != null)
            {
                GUILayout.Label($"Tick {rollback.CurrentTick}  Confirmed {rollback.ConfirmedTick}", _style);
                GUILayout.Label($"Delay {_rollback.InputDelayTicks}F  Max prediction {_rollback.MaxPredictionTicks}F", _style);
                GUILayout.Label($"Rollbacks {rollback.RollbackCount}  Longest {rollback.LongestRollback}F  Resimulated {rollback.ResimulatedTicks}F", _style);
                GUILayout.Label($"Stalled {_session.StalledFrames}F  Time sync waits {_session.TimeSyncWaitFrames}F  Ahead {_session.Exchange.TicksAhead:0.0}F", _style);
                GUILayout.Label($"Corrections {_session.CorrectionCount}  Largest {_session.LargestCorrection:0.00}m", _style);
                if (_session.IsHost)
                {
                    GUILayout.Label($"Checksums compared {_session.ComparedChecksums}  Desyncs {_session.Desyncs.Count}", _style);
                    if (_session.Desyncs.Count > 0)
                    {
                        GUILayout.Label(_session.Desyncs[_session.Desyncs.Count - 1], _style);
                    }
                }
            }

            DrawTestControls();

            if (!Running && GUILayout.Button("Leave"))
            {
                Leave();
                ExitGui();
            }
        }

        // 検証用: 表示の補正の切り替えと、自分が送るパケットの遅延・欠落の模擬。
        private void DrawTestControls()
        {
            _smoothing.Enabled = GUILayout.Toggle(_smoothing.Enabled, "Smooth corrections");
            int delay = GUILayout.Toolbar(_delayPreset, DelayLabels);
            int drop = GUILayout.Toolbar(_dropPreset, DropLabels);
            if (delay != _delayPreset || drop != _dropPreset)
            {
                _delayPreset = delay;
                _dropPreset = drop;
                var (_, delayMs, jitterMs) = DelayPresets[delay];
                _session.Link.SetSimulatedConditions(delayMs, jitterMs, DropPresets[drop]);
            }
            GUILayout.Label($"Sending: +{_session.Link.SimulatedDelayMs}±{_session.Link.SimulatedJitterMs}ms, loss {_session.Link.SimulatedDropPercent}% (set the same on every player)", _style);
        }

        // 画面の項目が変わったので、このイベントでの描画をやめる（IMGUI の配置の計算と食い違わないように）。
        private static void ExitGui()
        {
            GUI.enabled = true;
            GUIUtility.ExitGUI();
        }
    }
}
