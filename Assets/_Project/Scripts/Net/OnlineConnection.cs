using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Airerage.Core.Match;
using Airerage.Core.Rollback;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Settings;
using Unity.Networking.Transport.Relay;
using Unity.Services.Core;
using UnityEngine;
using SimInput = Airerage.Core.Input.PlayerInput;

namespace Airerage.Net
{
    /// <summary>
    /// ネットワーク対戦の接続（docs/15 T6-7）。いつも読み込んでおく App のシーンに置き、画面のシーン（メニュー、試合）が変わっても
    /// 接続（OnlineSession）を保つ。
    /// - メニュー（OnlineMenu）がホスト・参加・抜けるを頼み、ロビー（待機所、キャラクター選択、ステージ選択）の間はここが送受信を進める。
    /// - 開始のメッセージが届いたら（ステージを読み込む待ち）、GameFlow にそのステージと試合の仕組みのシーンを読み込ませる。試合の仕組み
    ///   （OnlineRunner）が BeginPending で始め、試合中は試合の仕組みが自分の入力で送受信を進める（Pump）。
    /// - 試合の後にホストがロビーへ戻したら（ReturnToLobby）、メニューへ戻す（メニューが今の段階の画面を開く）。
    /// つなぎ方は 2 つ: 直接（IP アドレスとポート。LAN）と、参加コード（Unity の Relay。docs/15 T6-10）。参加コードでは、サービスに
    /// 問い合わせている間（数秒）は Busy で、終わったら接続を作る。問い合わせの間に抜けたら、届いた結果は捨てる。
    /// </summary>
    public sealed class OnlineConnection : MonoBehaviour
    {
        /// <summary>プレイヤーネーム・アドレス・ポートを覚えておくキー（PlayerPrefs）。</summary>
        public const string PlayerNameKey = "Airerage.PlayerName";
        public const string AddressKey = "Airerage.Address";
        public const string PortKey = "Airerage.Port";

        public const ushort DefaultPort = 7777;

        /// <summary>QUICK MATCH で 1 回に入ってみる部屋の数。</summary>
        public const int QuickMatchTries = 3;

        /// <summary>QUICK MATCH で探す回数（見つからなければ、少し待ってもう一度探してから部屋を立てる）。</summary>
        public const int QuickMatchRounds = 2;

        /// <summary>探し直す前に待つ時間（ミリ秒。この間でばらばらに）【仮】。</summary>
        public const int QuickMatchRetryMinMs = 1000;
        public const int QuickMatchRetryMaxMs = 2500;

        /// <summary>QUICK MATCH で入ってみた部屋から返事を待つ時間【仮】。</summary>
        public const float QuickJoinTimeoutSeconds = 8f;

        [Tooltip("選べるキャラクターの一覧（全員が同じビルドのこと）")]
        [SerializeField] private CharacterRoster _roster;
        [Tooltip("ロールバックの設定（OnlineRunner と同じ値。D-34）")]
        [SerializeField] private RollbackSettings _rollback = new RollbackSettings();
        [Tooltip("試合のルール（すべて【仮】。docs/12）。待機所で時間の制限を外すと、制限だけをなくす")]
        [SerializeField] private MatchRules _match = new MatchRules();

        private OnlineSession _session;
        private GameFlow _flow;
        private int _pumpedFrame = -1;
        private int _request;
        private IRoomDirectory _roomDirectory = new UnityLobbyDirectory();
        private PublicRoom _publicRoom;
        private int _quickMatch;
        private RankedKeeper _rankedKeeper;
        private Airerage.Runtime.Profile.ProfileStore _profileStore;

        /// <summary>今の接続（つながっていなければ null）。</summary>
        public OnlineSession Session => _session;

        /// <summary>接続があり、切れていないか。</summary>
        public bool IsConnected => _session != null && _session.State != OnlineSession.SessionState.Ended;

        /// <summary>最後に起きたこと（接続できなかった理由など。画面に出す）。</summary>
        public string Message { get; private set; } = string.Empty;

        /// <summary>時間の制限ありで始めるか（ホストが待機所で選ぶ）。</summary>
        public bool Timed { get; set; } = true;

        /// <summary>参加コードのサービス（Relay）に問い合わせているか（その間はボタンを押せない）。</summary>
        public bool Busy { get; private set; }

        /// <summary>参加コードのサービス（テストでは偽物に差し替える）。</summary>
        public IRelayBackend RelayBackend { get; set; } = new UnityRelayBackend();

        /// <summary>公開の部屋の一覧のサービス（docs/23 T10-24。テストでは偽物に差し替える）。</summary>
        public IRoomDirectory RoomDirectory
        {
            get => _roomDirectory;
            set
            {
                _publicRoom?.Abandon();
                _publicRoom = null;
                _roomDirectory = value ?? new UnityLobbyDirectory();
            }
        }

        /// <summary>
        /// ホスト: 部屋を公開の一覧に載せるか（待機所の ROOM: PUBLIC。参加コードの部屋だけ。docs/23 T10-24）。抜けると元に戻る（次の部屋は
        /// 非公開から）。ROOM LIST の HOST PUBLIC ROOM と QUICK MATCH で立てた部屋は初めから公開。
        /// </summary>
        public bool PublicRoomWanted { get; set; }

        /// <summary>この部屋が公開の一覧に載っているか。</summary>
        public bool PublicRoomListed => _publicRoom != null && _publicRoom.IsListed;

        /// <summary>公開の一覧に載せられなかった理由（なければ空）。</summary>
        public string PublicRoomProblem => _publicRoom != null ? _publicRoom.Problem : string.Empty;

        /// <summary>QUICK MATCH で部屋を探している・入ろうとしている途中か（docs/23 T10-24。O-2）。</summary>
        public bool QuickMatching { get; private set; }

        /// <summary>QUICK MATCH で立てた部屋か（だれも見つからなかったので、自分が公開の部屋を立てて待っている）。</summary>
        public bool QuickMatchHost { get; private set; }

        public CharacterRoster Roster => _roster;

        /// <summary>自分のプロフィール（札・色・ランク戦のレート。初めは ProfileStore.Default。テストで一時的なフォルダにする）。</summary>
        public Airerage.Runtime.Profile.ProfileStore Profile
        {
            get => _profileStore ?? Airerage.Runtime.Profile.ProfileStore.Default;
            set => _profileStore = value;
        }

        public RollbackSettings Rollback => _rollback;

        /// <summary>次の試合のルール（値はシーンの設定。テストで短くするのに使う）。</summary>
        public MatchRules MatchRules => _match;

        // プロジェクトの設定の「裏でも動かす」（つないでいないときはこれに戻す）。
        private bool _backgroundDefault;

        private void Awake()
        {
            if (_roster == null || _roster.Count == 0)
            {
                Debug.LogError($"{name}: キャラクターの一覧が設定されていません", this);
                enabled = false;
                return;
            }
            _rollback.Validate();
            _match.Validate().ThrowIfInvalid();
            _backgroundDefault = Application.runInBackground;
        }

        private void Start()
        {
            _flow = FindFirstObjectByType<GameFlow>();
        }

        private void OnDestroy()
        {
            _publicRoom?.Abandon();
            // ゲームを閉じるとき: ランク戦の途中なら、ここでは下げずに控えを残す（次に開いたときに下がる。落ちたときと同じ扱い）。
            _rankedKeeper = null;
            _session?.Dispose();
            _session = null;
            Application.runInBackground = _backgroundDefault;
        }

        // ウインドウが裏にあっても動かし続けるのは、つないでいる間だけ（通信を止めないため。同じ PC で複数のプレイヤーを動かす
        // Multiplayer Play Mode でも、操作していないウインドウを止めない）。前は App のシーンを開いたときからいつも動かしていたが、
        // 裏で動かしたままウインドウを切り替えて戻り、入力すると止まる Unity の不具合（UUM-130495）があるので、オフラインの試合と
        // メニューでは止める（2026-11-17 の指摘: ウインドウを戻すと同時に Esc を押すと止まる）。
        private void KeepRunningInBackground(bool connected)
        {
            Application.runInBackground = connected || _backgroundDefault;
        }

        /// <summary>ホストとして port で待ち受ける。失敗したら false（理由は Message）。</summary>
        public bool Host(ushort port, string playerName, int character)
        {
            var configs = new List<CharacterConfig>();
            for (int i = 0; i < _roster.Count; i++)
            {
                configs.Add(_roster.Get(i).Config);
            }
            return Open(() => OnlineSession.Host(port, configs, _rollback), playerName, character);
        }

        /// <summary>address:port のホストに参加する。失敗したら false（理由は Message）。</summary>
        public bool Join(string address, ushort port, string playerName, int character)
        {
            return Open(() => OnlineSession.Join(address, port, _rollback), playerName, character);
        }

        /// <summary>
        /// 参加コードでホストになる（Relay の割り当てと参加コードを作り、それで待ち受ける。docs/15 T6-10）。サービスの問い合わせが
        /// 終わるまで待つ。失敗したら false（理由は Message）。
        /// </summary>
        public async Task<bool> HostOnline(string playerName, int character)
        {
            var configs = new List<CharacterConfig>();
            for (int i = 0; i < _roster.Count; i++)
            {
                configs.Add(_roster.Get(i).Config);
            }
            int request = BeginRequest(Loc.T("Creating an online room...", "オンラインの部屋を作っています……"));
            RelayHostAllocation allocation;
            try
            {
                allocation = await RelayBackend.CreateAsync(OnlineSession.MaxPlayers - 1);
            }
            catch (Exception e) when (IsServiceError(e))
            {
                return FailRequest(request, Loc.T($"Could not create an online room: {e.Message}", $"オンラインの部屋を作れませんでした: {e.Message}"), e);
            }
            finally
            {
                if (request == _request)
                {
                    Busy = false;
                }
            }
            if (request != _request)
            {
                return false;
            }
            return Open(() => OnlineSession.HostRelay(allocation, configs, _rollback), playerName, character);
        }

        /// <summary>参加コード code のホストに参加する（docs/15 T6-10）。失敗したら false（理由は Message）。</summary>
        public async Task<bool> JoinOnline(string code, string playerName, int character)
        {
            string joinCode = JoinCodes.Normalize(code);
            if (joinCode.Length == 0)
            {
                Message = Loc.T("ENTER THE JOIN CODE FROM THE HOST", "ホストの参加コードを入れてください");
                return false;
            }
            int request = BeginRequest(Loc.T($"Looking for the room {joinCode}...", $"部屋 {joinCode} を探しています……"));
            RelayServerData relay;
            try
            {
                relay = await RelayBackend.JoinAsync(joinCode);
            }
            catch (Exception e) when (IsServiceError(e))
            {
                return FailRequest(request, Loc.T($"Could not join {joinCode}: {e.Message}", $"{joinCode} に参加できませんでした: {e.Message}"), e);
            }
            finally
            {
                if (request == _request)
                {
                    Busy = false;
                }
            }
            if (request != _request)
            {
                return false;
            }
            // 試合中に通信が途切れたら、同じ参加コードで割り当てを取り直してつなぎ直す（A-12。docs/23 T10-23）。
            IRelayBackend backend = RelayBackend;
            return Open(() => OnlineSession.JoinRelay(relay, joinCode, _rollback,
                async () => TransportLink.ConnectRelay(await backend.JoinAsync(joinCode))), playerName, character);
        }

        // サービスの問い合わせで起こりうる失敗（サービスの拒否・通信の失敗、サービスを初期化できない、割り当てが使えない）。
        // ほかの例外は問い合わせの外へそのまま出す。
        private static bool IsServiceError(Exception e)
        {
            return e is RequestFailedException || e is ServicesInitializationException || e is ArgumentException;
        }

        // サービスへの問い合わせを始める（前の問い合わせの結果は捨てる。QUICK MATCH の途中なら、QUICK MATCH は続ける）。
        private int BeginRequest(string message)
        {
            CloseSession();
            Busy = true;
            Message = message;
            return _request;
        }

        private bool FailRequest(int request, string message, Exception error)
        {
            if (request == _request)
            {
                Message = message;
            }
            Debug.LogWarning($"{name}: {message}\n{error}", this);
            return false;
        }

        /// <summary>
        /// 接続を閉じる（ロビーから抜ける、試合をやめる）。問い合わせ中なら、その結果は捨てる。QUICK MATCH の途中ならやめ、公開の一覧に
        /// 載せていた部屋は外す。
        /// </summary>
        public void Leave()
        {
            _quickMatch++;
            QuickMatching = false;
            QuickMatchHost = false;
            PublicRoomWanted = false;
            _publicRoom?.Abandon();
            CloseSession();
        }

        private void CloseSession()
        {
            _request++;
            Busy = false;
            // ランク戦の途中で自分から抜けたら負けにする（docs/23 6.25）。
            _rankedKeeper?.Leave();
            _rankedKeeper = null;
            _session?.Dispose();
            _session = null;
            KeepRunningInBackground(false);
        }

        /// <summary>ホスト: 選んだステージで試合を始める（全員がそのステージを読み込んでから始まる）。</summary>
        public void StartMatch(int stage)
        {
            _session.StartMatch(RulesForNextMatch(), stage);
        }

        /// <summary>ホスト: 同じ人・同じステージで始め直す（結果の Restart）。</summary>
        public void Restart()
        {
            _session.RestartMatch(RulesForNextMatch());
        }

        // 次の試合のルール: 待機所の選択（時間の制限なしなら制限だけをなくす）と、試合ごとの乱数の種（100 枚のコインの場所など）。
        private MatchRules RulesForNextMatch()
        {
            MatchRules rules = _match.Clone();
            if (!Timed && !_session.Ranked)
            {
                // ランク戦はいつも時間の制限あり（O-3）。
                rules.DurationTicks = 0;
            }
            rules.Seed = Environment.TickCount;
            return rules;
        }

        /// <summary>
        /// 公開の部屋の一覧（docs/23 T10-24。O-1）から、同じ版の部屋を探す（サービスが断ったら例外。呼ぶ側が理由を出す）。並びは
        /// RoomPicker.ForList（すぐ遊べる部屋・人の多い部屋から）。
        /// </summary>
        public async Task<IReadOnlyList<RoomListing>> FindRoomsAsync()
        {
            string version = BuildFingerprint.Value;
            IReadOnlyList<RoomListing> rooms = await _roomDirectory.FindAsync(version);
            return RoomPicker.ForList(rooms, version, _publicRoom != null ? _publicRoom.Id : string.Empty);
        }

        /// <summary>公開の部屋を立てる（参加コードの部屋を作り、一覧に載せる。ROOM LIST の HOST PUBLIC ROOM）。</summary>
        public async Task<bool> HostPublic(string playerName, int character)
        {
            if (!await HostOnline(playerName, character))
            {
                return false;
            }
            PublicRoomWanted = true;
            return true;
        }

        /// <summary>一覧で選んだ部屋に入る（参加コードで入るのと同じ）。</summary>
        public Task<bool> JoinRoom(RoomListing room, string playerName, int character)
        {
            return JoinOnline(room.JoinCode, playerName, character);
        }

        /// <summary>
        /// QUICK MATCH（docs/23 T10-24。O-2）: 同じ版の公開の部屋を探して、すぐ遊べる部屋・人の多い部屋から順に入ってみる（3 つまで）。
        /// 見つからなければ少し待ってもう一度探し（同時に探した人どうしが別々の部屋を立てないように）、それでもなければ自分が公開の部屋を
        /// 立てて待つ（Steam の「探して、なければ作る」・Unity の Quick Join の「失敗したら部屋を作ってホストになる」と同じ流れ）。
        /// 入れたら（待機所の知らせが届いたら）true。途中で Leave したら false。様子は Message。
        /// </summary>
        public async Task<bool> QuickMatch(string playerName, int character)
        {
            Leave();
            int token = _quickMatch;
            QuickMatching = true;
            Message = Loc.T("Searching for a room...", "部屋を探しています……");
            try
            {
                string version = BuildFingerprint.Value;
                for (int round = 0; round < QuickMatchRounds; round++)
                {
                    IReadOnlyList<RoomListing> rooms;
                    try
                    {
                        rooms = await _roomDirectory.FindAsync(version);
                    }
                    catch (Exception e) when (IsServiceError(e))
                    {
                        if (token == _quickMatch)
                        {
                            Message = Loc.T($"Could not search for rooms: {e.Message}", $"部屋を探せませんでした: {e.Message}");
                            Debug.LogWarning($"{name}: {Message}\n{e}", this);
                        }
                        return false;
                    }
                    if (token != _quickMatch)
                    {
                        return false;
                    }
                    foreach (RoomListing room in RoomPicker.ForQuickMatch(rooms, version, QuickMatchTries))
                    {
                        Message = Loc.T($"Joining {room.HostName}'s room...", $"{room.HostName} の部屋に入っています……");
                        if (await TryQuickJoin(room, playerName, character, token))
                        {
                            return true;
                        }
                        if (token != _quickMatch)
                        {
                            return false;
                        }
                    }
                    if (round + 1 < QuickMatchRounds)
                    {
                        // 同時に探した人どうしが、それぞれ部屋を立てないように、ばらばらの時間だけ待って探し直す。
                        Message = Loc.T("Searching for a room...", "部屋を探しています……");
                        await Task.Delay(UnityEngine.Random.Range(QuickMatchRetryMinMs, QuickMatchRetryMaxMs));
                        if (token != _quickMatch)
                        {
                            return false;
                        }
                    }
                }
                Message = Loc.T("No open rooms. Opening a public room...", "空いている部屋がないので、公開の部屋を立てています……");
                if (!await HostOnline(playerName, character) || token != _quickMatch)
                {
                    return false;
                }
                PublicRoomWanted = true;
                QuickMatchHost = true;
                return true;
            }
            finally
            {
                if (token == _quickMatch)
                {
                    QuickMatching = false;
                }
            }
        }

        // QUICK MATCH で 1 つの部屋に入ってみる: 参加コードでつなぎ、ホストから待機所の知らせが届くまで待つ（満員・版の違い・消えた部屋なら
        // 閉じて false）。
        private async Task<bool> TryQuickJoin(RoomListing room, string playerName, int character, int token)
        {
            if (!await JoinOnline(room.JoinCode, playerName, character))
            {
                Debug.Log($"{name}: QUICK MATCH: {room} に入れませんでした: {Message}", this);
                return false;
            }
            Message = Loc.T($"Joining {room.HostName}'s room...", $"{room.HostName} の部屋に入っています……");
            float start = Time.realtimeSinceStartup;
            while (token == _quickMatch && _session != null)
            {
                switch (_session.State)
                {
                    case OnlineSession.SessionState.Lobby:
                    case OnlineSession.SessionState.Loading:
                    case OnlineSession.SessionState.Running:
                        return true;
                    case OnlineSession.SessionState.Ended:
                        Debug.Log($"{name}: QUICK MATCH: {room} に断られました: {_session.Status}", this);
                        CloseSession();
                        return false;
                }
                if (Time.realtimeSinceStartup - start > QuickJoinTimeoutSeconds)
                {
                    Debug.Log($"{name}: QUICK MATCH: {room} から {QuickJoinTimeoutSeconds} 秒返事がないので、次を探します", this);
                    CloseSession();
                    return false;
                }
                await Task.Delay(50);
            }
            return false;
        }

        // ホストの公開の部屋を一覧に載せておく（載せたい中身を毎フレーム渡す）。
        private void UpdatePublicRoom(float deltaTime)
        {
            RoomListing? desired = DesiredListing();
            if (desired == null && _publicRoom == null)
            {
                return;
            }
            _publicRoom ??= new PublicRoom(_roomDirectory);
            _publicRoom.Update(deltaTime, desired);
        }

        // 今載せたい中身（ホストが公開を選んだ、参加コードの部屋で、つながっている間。そうでなければ null）。
        private RoomListing? DesiredListing()
        {
            OnlineSession session = _session;
            if (!PublicRoomWanted || session == null || !session.IsHost || session.JoinCode.Length == 0)
            {
                return null;
            }
            RoomStage stage;
            switch (session.State)
            {
                case OnlineSession.SessionState.Lobby:
                    stage = session.Phase == LobbyPhase.Waiting ? RoomStage.Waiting : RoomStage.Selecting;
                    break;
                case OnlineSession.SessionState.Loading:
                case OnlineSession.SessionState.Running:
                    stage = RoomStage.InMatch;
                    break;
                default:
                    return null;
            }
            return new RoomListing(string.Empty, RoomListing.DisplayName(session.LocalName), session.JoinCode, BuildFingerprint.Value, session.LobbyPlayerCount,
                session.TeamMode, stage, session.Rules.Preset, (int)session.Items.Mode, 0L, session.Ranked);
        }

        /// <summary>
        /// 送受信を進める（試合中は OnlineRunner が自分の入力を渡して毎フレーム呼ぶ。呼ばれなかったフレームは、ここが入力なしで進める）。
        /// </summary>
        public void Pump(float deltaTime, Func<int, SimInput> localInput)
        {
            _pumpedFrame = Time.frameCount;
            _session?.Update(deltaTime, localInput ?? NoInput);
        }

        private static SimInput NoInput(int tick)
        {
            return default;
        }

        private void LateUpdate()
        {
            UpdatePublicRoom(Time.unscaledDeltaTime);
            if (_session == null)
            {
                return;
            }
            if (_pumpedFrame != Time.frameCount)
            {
                Pump(Time.deltaTime, null);
            }
            _rankedKeeper?.Update();
            if (_flow == null || _flow.IsLoading)
            {
                return;
            }
            if (_session.HasPendingStart && _flow.Current != GameFlow.FlowScreen.OnlineMatch)
            {
                // 開始のメッセージのステージと、試合の仕組みを読み込む（読み込んだ OnlineRunner が BeginPending で始める）。
                StageDefinition stage = _flow.Stages.Get(_session.PendingStage);
                // 試合の記録（docs/23 T10-9）にステージのシーンの名前を入れる。
                _session.StageSceneName = stage != null ? stage.SceneName : string.Empty;
                _flow.StartOnlineMatch(stage);
            }
            else if (_session.State == OnlineSession.SessionState.Lobby && _flow.Current == GameFlow.FlowScreen.OnlineMatch)
            {
                // ホストが試合の後にロビーへ戻した（メニューが今の段階の画面を開く）。
                _flow.ShowMenu();
            }
        }

        // 変わったレートをランキングの表へ送る（終わるのを待たない。できなければ、次に表を開いたときに送り直す）。
        private static void SubmitRating(Airerage.Runtime.Profile.ProfileStore store)
        {
            Airerage.Runtime.Profile.OnlineRanking ranking = Airerage.Runtime.Profile.OnlineRanking.Find();
            if (ranking != null)
            {
                ranking.Load(Airerage.Runtime.Profile.RankingBoards.Ranked, store, true);
            }
        }

        private bool Open(Func<OnlineSession> open, string playerName, int character)
        {
            CloseSession();
            try
            {
                _session = open();
                _session.LocalName = playerName;
                _session.LocalCharacter = Mathf.Clamp(character, 0, _roster.Count - 1);
                // プレイヤーの札（プロフィールで選んだ称号と模様。見た目だけ。docs/23 T10-27）。
                Airerage.Runtime.Profile.PlayerProfile profile = Profile.Load();
                _session.LocalCard = Airerage.Runtime.Profile.PlayerCard.Of(profile);
                // 衣装の色違い（そのキャラクターで前に選んだ色。キャラクター選択で変えたら送り直す。docs/23 T10-28b）。
                CharacterConfigAsset picked = _roster.Get(_session.LocalCharacter);
                _session.LocalPalette = Airerage.Runtime.Presentation.CharacterPalettes.HasColors(picked) ? profile.ColorOf(picked.name) : 0;
                // RANDOM で選んでよいステージ（オプションの RANDOM STAGES。ホストは全員の共通のステージから選ぶ）。
                _session.LocalStagePool = RandomStagePool.Mask(_flow != null && _flow.Stages != null ? _flow.Stages.Stages : null);
                // アイテム（docs/20_item_plan.md）: 自分の初期アイテムと、ホストならドロップするアイテム・初期アイテム数・ドロップ頻度の
                // 初めの値は、オプションの ITEMS の設定（モードは DEFAULT から。待機所でホストが選ぶ）。
                ItemSettings items = ItemSettings.Load();
                _session.LocalStartItems = items.StartItemsUpTo(Airerage.Core.Items.ItemCatalog.BagSlots);
                if (_session.IsHost)
                {
                    _session.Items = new LobbyItems(Airerage.Core.Items.ItemMode.Default, items.StartCount, items.DropRate, items.DropPool);
                    // 試合のルール（docs/23 6.5）の初めの値は、オプションの RULES で選んでいるプリセット（待機所でホストが変えられる）。
                    _session.Rules = LobbyRules.From(RuleSettings.Load());
                }
                // ランク戦のレート（プロフィールの値をホストへ送り、結果をプロフィールに書く。O-3。docs/23 6.25）。
                _rankedKeeper = new RankedKeeper(_session, Profile, _roster, SubmitRating,
                    notice => Airerage.Runtime.Presentation.RewardToastHud.Find().Show(new[] { notice }));
                Message = string.Empty;
                KeepRunningInBackground(true);
                return true;
            }
            catch (InvalidOperationException e)
            {
                Message = e.Message;
                Debug.LogError($"{name}: 接続を始められません: {e.Message}", this);
            }
            catch (ArgumentException e)
            {
                Message = e.Message;
                Debug.LogError($"{name}: 接続を始められません: {e.Message}", this);
            }
            return false;
        }
    }
}
