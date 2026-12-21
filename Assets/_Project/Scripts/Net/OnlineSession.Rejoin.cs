using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Rollback;
using Airerage.Core.Simulation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Net
{
    /// <summary>
    /// 切断からの復帰（A-12。docs/23 T10-23）。通信が途切れた人を外しても、席を空けておき、同じ試合に戻れるようにする。
    ///
    /// ・ホストは途切れた人を「期限つき」で外す（NetKind.Left の期限 through）。全員がその人の入力を期限までは「抜けた」で確定し、その先は
    ///   「抜けた」と予測する。ホストは期限を自分の進み具合より少し先へ毎フレーム延ばす（NetKind.Away）。
    /// ・戻る人はつなぎ直して（同じ接続のままのときもある）合言葉で席を求め（Rejoin）、ホストから試合の開始のメッセージと試合の初めからの
    ///   確定した入力をもらい（Resume と SpectateInputs）、自分でワールドを進めて追いつく（観戦と同じ。結果は全員と同じ）。
    /// ・追いついたら知らせ（RejoinReady）、ホストが期限の次のティックを「戻るティック」に決めて全員へ知らせる（Returned）。期限より先を
    ///   確定した人はいないので、全員が食い違わずに戻るティックからその人の入力を使える。戻る人は 戻るティック − 入力遅延 のティックで
    ///   巻き戻しのセッションを作り直して（RollbackSession.Resume）続ける。
    /// ・ゲームを終えた・抜けた（相手が接続を閉じた）人は、今までどおり試合の終わりまで外す（戻れない）。
    /// </summary>
    public sealed partial class OnlineSession
    {
        /// <summary>途切れた人の期限を、ホストの進み具合より何ティック先まで延ばしておくか【仮】（長いほど戻るまでに少し待つ）。</summary>
        public const int RejoinLeaseTicks = 30;

        /// <summary>試合中の人から何も届かない秒数がこれを超えたら、通信が途切れたとみなして外す（ほかの人を待たせ続けない）【仮】。</summary>
        public const float SilentSeconds = 3f;

        /// <summary>
        /// クライアント: 試合中にホストから何も届かない秒数がこれを超えたら、接続を捨ててつなぎ直す【仮】（ホストからの知らせだけが届かない
        /// とき。ホストが外す SilentSeconds より長くして、ふつうはホストの知らせで同じ接続のまま戻る）。
        /// </summary>
        public const float HostSilentSeconds = 5f;

        /// <summary>ほかの人がいなくなって 1 人になったとき、途切れた人が戻るのを待つ秒数【仮】。過ぎたら試合を終える。</summary>
        public const float RejoinWaitSeconds = 60f;

        /// <summary>接続が切れたクライアントが、つなぎ直しを試みる秒数【仮】。</summary>
        public const float ReconnectSeconds = 60f;

        /// <summary>つなぎ直しに失敗したとき、次に試すまでの秒数。</summary>
        public const float ReconnectRetrySeconds = 2f;

        /// <summary>戻る人が「追いついた」と知らせ直す間隔（秒）。</summary>
        public const float RejoinReadySeconds = 0.25f;

        /// <summary>ホストが戻る人を「追いついた」とみなす、送った確定した入力との差（ティック）。</summary>
        public const int RejoinReadySlackTicks = 20;

        /// <summary>追いつくときに 1 フレームで進めるティックの最大の数（3 分の試合は約 10800 ティック）。</summary>
        public const int CatchUpTicksPerFrame = 900;

        // 外されたのにまだつながっている人へ、外した知らせを送り直す間隔（秒。確実に届ける経路があふれて落ちたときのため）と、期限の
        // 知らせを変わらなくても送り直す間隔（フレーム）。
        private const float KickResendSeconds = 1f;
        private const int AwayResendFrames = 15;
        private const float RejoinRequestResendSeconds = 1f;

        /// <summary>切断からの復帰の段階（クライアント）。</summary>
        public enum RejoinPhase
        {
            /// <summary>復帰していない（ふつうに試合中か、試合の外）。</summary>
            None,

            /// <summary>接続が切れたので、つなぎ直している。</summary>
            Reconnecting,

            /// <summary>つなぎ直して、ホストの最初の知らせ（Welcome）を待っている。</summary>
            AwaitingWelcome,

            /// <summary>席を求めて（Rejoin）、ホストの返事を待っている。</summary>
            Requested,

            /// <summary>確定した入力でワールドを進めて追いついている（戻るティックが決まったら、そこで試合に戻る）。</summary>
            CatchingUp,
        }

        // ホスト側の、席ごとの戻る人の段階。
        private enum HostRejoin
        {
            None,
            Streaming,
        }

        // ── 全員 ──
        // 試合から外れた区間（試合の初めに作り直す）。ホストは観戦しているときのワールドへ渡す入力にも使う。
        private readonly AwaySpans[] _away = NewAwaySpans();

        // ── ホスト ──
        // 途切れて外した（戻れる）か、外した時刻、最後に何か届いた時刻、席の合言葉、満員のときに外した人の席へ仮に置いた接続か、戻る人の段階、
        // チェックサムを比べ始めるティック（戻った人は戻ってから）。
        private readonly bool[] _rejoinable = new bool[MaxPlayers];
        private readonly float[] _departedAt = new float[MaxPlayers];
        private readonly float[] _lastHeard = new float[MaxPlayers];
        private readonly ulong[] _slotToken = new ulong[MaxPlayers];
        private readonly bool[] _tentative = new bool[MaxPlayers];
        private readonly HostRejoin[] _hostRejoin = new HostRejoin[MaxPlayers];
        private readonly int[] _checksumFrom = new int[MaxPlayers];
        // 戻ったときに全員へ送った知らせ（戻る人へ落ちていたら、追いついた知らせを受けて送り直す）。
        private readonly byte[][] _returnedMessage = new byte[MaxPlayers][];
        // 今の試合の開始のメッセージ（戻る人へ渡す）と、外した知らせを送り直すまでの秒数、期限を送り直すまでのフレーム。
        private byte[] _currentStart;
        private float _kickResendTimer;
        private int _awayResendCountdown;

        // ── クライアント ──
        private RejoinPhase _rejoin;
        private ulong _rejoinToken;
        // 最後にホストから何か届いた時刻。
        private float _lastHeardHost;
        private Task<TransportLink> _reconnectTask;
        private float _reconnectDeadline;
        private float _reconnectRetryAt;
        // 追いつくために進めるワールドと、届いた確定した入力の最後の次のティック。
        private SpectatorSession _catchUp;
        private int _catchUpReceived;
        private float _readyResendTimer;
        // 席を求め直すまでの秒数（確実に届ける経路があふれて、求め・返事が落ちたときのため）。
        private float _requestResendTimer;
        // ホストが決めた戻るティック（まだなら -1）と、自分が抜けたティック、ほかの人の外れた区間（Returned と、その後の知らせ）。
        private int _returnTick = -1;
        private int _ownLeftFrom;
        private readonly Dictionary<int, AwayNote> _rejoinNotes = new Dictionary<int, AwayNote>();
        // 戻ってからも、ホストが送り続ける確定した入力を巻き戻しのセッションへ渡す（もう捨てられて再送されない入力を埋める）。
        private bool _streamToSession;

        /// <summary>
        /// 接続が切れたときに、つなぎ直す接続を作る（LAN の参加ならアドレスとポートから自分で作る。Relay の参加は OnlineConnection が参加コード
        /// から作る）。null ならつなぎ直さない。
        /// </summary>
        public Func<Task<TransportLink>> Reconnector { get; set; }

        /// <summary>切断からの復帰の段階（クライアント。None でなければ、試合の表示は止まり、入力は送らない）。</summary>
        public RejoinPhase Rejoining => _rejoin;

        /// <summary>追いついている割合（0〜1。追いついている間だけ意味がある）。</summary>
        public float RejoinProgress
        {
            get
            {
                if (_rejoin != RejoinPhase.CatchingUp || _catchUp == null)
                {
                    return 0f;
                }
                int target = _returnTick >= 0 ? _returnTick - _settings.InputDelayTicks : Math.Max(_catchUpReceived, 1);
                return Mathf.Clamp01((float)_catchUp.CurrentTick / Math.Max(1, target));
            }
        }

        /// <summary>
        /// ホスト: プレイヤー player が通信の途切れで外れていて、戻るのを待っている秒数（待っていなければ -1）。1 人になってからは
        /// RejoinWaitSeconds まで待つ。
        /// </summary>
        public float AwaitingRejoinSeconds(int player)
        {
            if (!IsHost || player < 0 || player >= PlayerCount || !_departed[player] || !_rejoinable[player])
            {
                return -1f;
            }
            return _clock - _departedAt[player];
        }

        /// <summary>検証用: 自分の接続を、相手に知らせずに失う（ケーブルが抜けたのと同じ。TransportLink.SimulateConnectionLoss）。</summary>
        public void SimulateConnectionLoss()
        {
            _link.Abandon();
            if (!IsHost && State == SessionState.Running && CanTryRejoin())
            {
                BeginReconnect();
            }
        }

        private static AwaySpans[] NewAwaySpans()
        {
            var spans = new AwaySpans[MaxPlayers];
            for (int p = 0; p < MaxPlayers; p++)
            {
                spans[p] = new AwaySpans();
            }
            return spans;
        }

        // 試合の初めに、外れた区間と戻る人の状態を戻す（Begin から）。
        private void ResetRejoin()
        {
            for (int p = 0; p < MaxPlayers; p++)
            {
                _away[p] = new AwaySpans();
                _rejoinable[p] = false;
                _hostRejoin[p] = HostRejoin.None;
                _checksumFrom[p] = 0;
                _returnedMessage[p] = null;
                _lastHeard[p] = _clock;
            }
            _kickResendTimer = KickResendSeconds;
            _awayResendCountdown = 0;
            _rejoin = RejoinPhase.None;
            _catchUp = null;
            _returnTick = -1;
            _rejoinNotes.Clear();
            _streamToSession = false;
            _lastHeardHost = _clock;
        }

        // ── ホスト ──

        private static ulong NewToken()
        {
            var bytes = new byte[8];
            using (var random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }
            ulong token = BitConverter.ToUInt64(bytes, 0);
            return token == 0 ? 1UL : token;
        }

        // ホスト: 席 player の合言葉を作って、その接続へ送る（つながったとき）。
        private void IssueTicket(int player, int peer)
        {
            _slotToken[player] = NewToken();
            _link.Send(peer, NetMessages.Ticket(_slotToken[player]), reliable: true);
        }

        // ホスト: 試合中で、外した人が戻れる（試合が終わっていない）か。
        private bool MatchAcceptsRejoin => State == SessionState.Running && World != null && World.Phase != MatchPhase.Finished;

        // ホスト: 期限を延ばす元になる、今のいちばん先のティック（自分の入力を使うティックと、ほかの人から届いた入力の最後の次）。
        private int LeaseFrontier()
        {
            int frontier = Session != null ? Session.LocalInputTick : _hostFedTick + 1;
            for (int q = 0; q < PlayerCount; q++)
            {
                if (!_departed[q])
                {
                    frontier = Math.Max(frontier, _seenContiguous[q] + 1);
                }
            }
            return frontier;
        }

        // ホスト: 満員のとき、戻るかもしれない人の空いた席（新しい接続を仮に置く。Rejoin でなければ断る）。なければ -1。
        private int ReservedSeatForRejoin()
        {
            if (!MatchAcceptsRejoin)
            {
                return -1;
            }
            for (int p = 0; p < PlayerCount; p++)
            {
                if (p != _hostSlot && _departed[p] && _rejoinable[p] && _playerPeer[p] < 0)
                {
                    return p;
                }
            }
            return -1;
        }

        // ホスト: 試合中の毎フレーム。何も届かなくなった人を外し、外した人の期限を延ばし、1 人で待ちすぎたら試合を終える。
        private void UpdateHostRejoin(float deltaTime)
        {
            if (!IsHost || State != SessionState.Running || World == null)
            {
                return;
            }
            bool finished = World.Phase == MatchPhase.Finished;
            for (int p = 0; p < PlayerCount; p++)
            {
                if (!finished && p != _hostSlot && !_departed[p] && _playerPeer[p] >= 0 && _peerMatch[p] == MatchNumber
                    && _clock - _lastHeard[p] > SilentSeconds)
                {
                    // 始めてから何も届かない（ネットワークが途切れたか、止まった）。接続は残したまま外して、ほかの人を進める。届くように
                    // なったら、外した知らせを受けて戻ってくる。
                    Debug.LogWarning($"OnlineSession: プレイヤー {p + 1} から {SilentSeconds} 秒何も届かないので、戻れるように外します");
                    if (!RemoveDeparted(p, rejoinable: true))
                    {
                        EndMatch(Loc.T($"Player {p + 1} disconnected", $"プレイヤー {p + 1} の接続が切れました"));
                        return;
                    }
                }
            }
            ExtendLeases();
            _kickResendTimer -= deltaTime;
            if (_kickResendTimer <= 0f)
            {
                _kickResendTimer = KickResendSeconds;
                for (int p = 0; p < PlayerCount; p++)
                {
                    if (_departed[p] && _rejoinable[p] && _playerPeer[p] >= 0 && !_tentative[p] && _hostRejoin[p] == HostRejoin.None)
                    {
                        // 外したのにまだつながっている人（知らせが落ちたかもしれない）へ、外した知らせを送り直す。
                        _link.Send(_playerPeer[p], NetMessages.Left(MatchNumber, p, _away[p].From, _away[p].From, Array.Empty<PlayerInput>(),
                            _away[p].Through), reliable: true);
                    }
                }
            }
            if (!finished && RemainingPlayers() < 2)
            {
                // 途切れた人がいて 1 人になった: 戻るのを少し待ち、待ちすぎたら試合を終える。ホストだけで始めた試合（練習）は続ける
                // （だれも途切れていない。戻らない人が抜けて 1 人になったときは、抜けたときに ReleasePeer が終えている）。
                float longest = -1f;
                bool anyRejoinable = false;
                for (int p = 0; p < PlayerCount; p++)
                {
                    longest = Math.Max(longest, AwaitingRejoinSeconds(p));
                    anyRejoinable |= _departed[p] && _rejoinable[p];
                }
                if (anyRejoinable && longest > RejoinWaitSeconds)
                {
                    EndMatch(Loc.T("The others did not come back", "ほかの人が戻らなかったので、試合を終えました"));
                }
            }
        }

        // ホスト: 試合を終えて全員の接続を切る（残りが 1 人になって、だれも戻らない）。
        private void EndMatch(string status)
        {
            DecideRankedAlone();
            State = SessionState.Ended;
            Status = status;
            DisconnectAll();
        }

        // ホスト: 戻れる人の期限を、今のいちばん先のティックより RejoinLeaseTicks 先まで延ばして、全員へ知らせる。
        private void ExtendLeases()
        {
            int target = LeaseFrontier() + RejoinLeaseTicks;
            bool resend = --_awayResendCountdown <= 0;
            if (resend)
            {
                _awayResendCountdown = AwayResendFrames;
            }
            for (int p = 0; p < PlayerCount; p++)
            {
                AwaySpans away = _away[p];
                if (!away.IsAway || away.IsForever || !_rejoinable[p])
                {
                    continue;
                }
                bool extended = false;
                if (target > away.Through)
                {
                    if (Exchange != null)
                    {
                        Exchange.ExtendDeparture(p, target);
                    }
                    away.Extend(target);
                    extended = true;
                }
                if (extended || resend)
                {
                    byte[] message = NetMessages.Away(MatchNumber, p, away.Through);
                    for (int r = 0; r < MaxPlayers; r++)
                    {
                        if (_playerPeer[r] >= 0 && r != p)
                        {
                            _link.Send(_playerPeer[r], message, reliable: false);
                        }
                    }
                }
            }
        }

        // ホスト: 戻りたい人の求め（Rejoin）。合言葉が合えば、その席へ接続を移し、試合の開始のメッセージと確定した入力を送り始める。
        private void HandleRejoin(int peer, byte[] data)
        {
            NetMessages.ReadRejoin(data, out int match, out int slot, out ulong token);
            if (!MatchAcceptsRejoin || match != MatchNumber || _currentStart == null)
            {
                DenyRejoin(peer, RejoinRefusal.NoMatch);
                return;
            }
            if (slot < 0 || slot >= PlayerCount || slot == _hostSlot || token == 0 || token != _slotToken[slot]
                || (_departed[slot] && !_rejoinable[slot]))
            {
                DenyRejoin(peer, RejoinRefusal.NotYourSeat);
                return;
            }
            if (_departed[slot] && _hostRejoin[slot] == HostRejoin.Streaming && _playerPeer[slot] == peer && _spectatorNext[slot] >= 0)
            {
                // もう返事をして確定した入力を送っている（返事が届く前に求め直してきた）。
                return;
            }
            if (!_departed[slot])
            {
                // ホストがまだ気づいていない（ホストからは前の接続がまだ生きて見える）: ここで外す（前の接続は切る）。
                if (!RemoveDeparted(slot, rejoinable: true))
                {
                    DenyRejoin(peer, RejoinRefusal.NoMatch);
                    return;
                }
            }
            int temporary = PlayerOfPeer(peer);
            if (temporary >= 0 && temporary != slot)
            {
                // つなぎ直したときに仮に置いた席を空ける（待機所の表示からも消す）。
                ClearSeat(temporary);
            }
            int previous = _playerPeer[slot];
            if (previous >= 0 && previous != peer)
            {
                _link.Disconnect(previous);
                _peerLimiters.Remove(previous);
            }
            _playerPeer[slot] = peer;
            _tentative[slot] = false;
            _versionOk[slot] = true;
            // 試合が終わって待機所へ戻ったときのために、試合の名前・キャラクター・チームを待機所の値へ戻す。
            _lobbyNames[slot] = slot < PlayerNames.Count ? PlayerNames[slot] : string.Empty;
            _lobbyCards[slot] = slot < PlayerCards.Count ? PlayerCards[slot] : PlayerCard.None;
            _lobbyRanks[slot] = slot < PlayerRanks.Count ? PlayerRanks[slot] : default;
            _lobbyCharacters[slot] = slot < PlayerCharacters.Count ? PlayerCharacters[slot] : 0;
            _lobbyPalettes[slot] = slot < PlayerPalettes.Count ? PlayerPalettes[slot] : 0;
            _lobbyTeams[slot] = slot < PlayerTeams.Count ? PlayerTeams[slot] : (byte)0;
            _lobbyReady[slot] = false;
            _lobbySpectators[slot] = false;
            _lobbyLate[slot] = false;
            _lateAnnounced[slot] = true;
            _lobbyStagePools[slot] = ulong.MaxValue;
            _lobbyStartItems[slot] = null;
            _lobbyItemSelecting[slot] = false;
            _peerMatch[slot] = MatchNumber;
            _lastHeard[slot] = _clock;
            _hostRejoin[slot] = HostRejoin.Streaming;
            // 返事が送れたときだけ確定した入力を送り始める（送れなければ、戻る人が求め直してくる）。
            _spectatorNext[slot] = _link.Send(peer, NetMessages.Resume(slot, _currentStart), reliable: true) ? _confirmedLogStart : -1;
            Status = Loc.T($"Player {slot + 1} is coming back", $"プレイヤー {slot + 1} が戻ってきています");
            BroadcastLobby();
        }

        // ホスト: 戻る人のための席と段階を片づける（待機所へ戻るとき・席を詰めるとき）。仮に置いた接続は断って切る。
        private void ClearRejoinSeats()
        {
            if (!IsHost)
            {
                return;
            }
            for (int p = 0; p < MaxPlayers; p++)
            {
                if (_tentative[p] && _playerPeer[p] >= 0)
                {
                    int peer = _playerPeer[p];
                    _link.Send(peer, NetMessages.RejoinDenied(RejoinRefusal.NoMatch), reliable: true);
                    _link.Disconnect(peer);
                    _peerLimiters.Remove(peer);
                    ClearSeat(p);
                }
                _tentative[p] = false;
                _rejoinable[p] = false;
                _hostRejoin[p] = HostRejoin.None;
            }
        }

        private void DenyRejoin(int peer, RejoinRefusal reason)
        {
            Debug.LogWarning($"OnlineSession: 試合に戻ろうとした接続 {peer} を断りました（{reason}）");
            _link.Send(peer, NetMessages.RejoinDenied(reason), reliable: true);
            int seat = PlayerOfPeer(peer);
            if (seat >= 0 && _tentative[seat])
            {
                _playerPeer[seat] = -1;
                _tentative[seat] = false;
            }
        }

        // ホスト: 席 seat の接続と待機所の値を、外したことにせずに消す（つなぎ直した人を本来の席へ移したとき）。
        private void ClearSeat(int seat)
        {
            _playerPeer[seat] = -1;
            _versionOk[seat] = false;
            _lobbyNames[seat] = string.Empty;
            _lobbyCards[seat] = PlayerCard.None;
            _lobbyRanks[seat] = default;
            _lobbyCharacters[seat] = 0;
            _lobbyPalettes[seat] = 0;
            _lobbyStagePools[seat] = ulong.MaxValue;
            _lobbyReady[seat] = false;
            _lobbyTeams[seat] = 0;
            _lobbyStartItems[seat] = null;
            _lobbyItemSelecting[seat] = false;
            _lobbySpectators[seat] = false;
            _lobbyLate[seat] = false;
            _lateAnnounced[seat] = false;
            _spectatorNext[seat] = -1;
            _tentative[seat] = false;
        }

        // ホスト: 戻る人が追いついた（RejoinReady）。送った確定した入力に十分近ければ、期限の次を戻るティックに決めて全員へ知らせる。
        private void HandleRejoinReady(int peer, byte[] data)
        {
            NetMessages.ReadRejoinReady(data, out int match, out int slot, out int tick);
            if (State == SessionState.Running && match == MatchNumber && slot >= 0 && slot < PlayerCount && PlayerOfPeer(peer) == slot
                && _hostRejoin[slot] == HostRejoin.None && !_departed[slot] && _returnedMessage[slot] != null)
            {
                // もう戻るティックを決めたのに、まだ追いついたと知らせてくる（戻る知らせが落ちた）: 送り直す。
                _link.Send(peer, _returnedMessage[slot], reliable: true);
                return;
            }
            if (State != SessionState.Running || match != MatchNumber || slot < 0 || slot >= PlayerCount || PlayerOfPeer(peer) != slot
                || _hostRejoin[slot] != HostRejoin.Streaming || !_away[slot].IsAway || _away[slot].IsForever)
            {
                return;
            }
            int logEnd = _confirmedLogStart + _confirmedLog.Count;
            if (tick < logEnd - RejoinReadySlackTicks || _spectatorNext[slot] < logEnd)
            {
                // まだ遅れている（知らせ直してくる）。
                return;
            }
            int returnTick = _away[slot].Through + 1;
            int resumeTick = returnTick - _settings.InputDelayTicks;
            for (int q = 0; q < PlayerCount; q++)
            {
                if (q != slot && !_departed[q] && _seenOldest[q] > resumeTick)
                {
                    // 戻る人が始めるティックより後の入力を、もう捨ててしまった人がいる（期限が延び遅れた）。期限が延びてから決める。
                    return;
                }
            }
            DecideReturn(slot, returnTick);
        }

        // ホスト: プレイヤー p を returnTick から戻す（自分のセッションと記録を直して、全員へ知らせる）。
        private void DecideReturn(int p, int returnTick)
        {
            int resumeTick = returnTick - _settings.InputDelayTicks;
            int leftFrom = _away[p].From;
            if (Exchange != null)
            {
                Exchange.RestorePlayer(p, returnTick);
            }
            _away[p].End(returnTick - 1);
            _departed[p] = false;
            _rejoinable[p] = false;
            _hostRejoin[p] = HostRejoin.None;
            _lastHeard[p] = _clock;
            _seenInputs[p].Clear();
            _seenContiguous[p] = returnTick - 1;
            _seenOldest[p] = returnTick;
            for (int q = 0; q < MaxPlayers; q++)
            {
                // 戻る人は、始めるティックより前のほかの人の入力を要らない（確定した入力から作ったワールドで始める）。ほかの人は、戻る人の
                // 戻るティックより前の入力を「抜けた」で持っている。
                _seenAck[q, p] = Math.Max(_seenAck[q, p], resumeTick - 1);
                _seenAck[p, q] = Math.Max(_seenAck[p, q], returnTick - 1);
            }
            _checksumFrom[p] = resumeTick;
            var spans = new List<AwaySpan>();
            for (int q = 0; q < PlayerCount; q++)
            {
                if (q == p || !_away[q].Any)
                {
                    continue;
                }
                if (_away[q].IsAway)
                {
                    spans.Add(new AwaySpan(q, _away[q].From, _away[q].Through, false));
                }
                else if (_away[q].Through >= resumeTick - 1)
                {
                    // 戻る人が始めるティックの後まで外れていた（もう戻るティックが決まっている）。
                    spans.Add(new AwaySpan(q, _away[q].From, _away[q].Through, true));
                }
            }
            byte[] message = NetMessages.Returned(MatchNumber, p, returnTick, leftFrom, spans);
            _returnedMessage[p] = message;
            for (int r = 0; r < MaxPlayers; r++)
            {
                if (_playerPeer[r] >= 0)
                {
                    _link.Send(_playerPeer[r], message, reliable: true);
                }
            }
            Status = Loc.T($"Player {p + 1} is back in the match", $"プレイヤー {p + 1} が試合に戻りました");
            Debug.Log($"OnlineSession: プレイヤー {p + 1} がティック {returnTick} から試合に戻ります（{leftFrom} から外れていた）");
        }

        // ── クライアント ──

        // クライアント: 同じ試合に戻ろうとしてよいか（試合に出ていて、合言葉があり、試合が終わっていない）。
        private bool CanTryRejoin()
        {
            return !IsHost && World != null && LocalPlayer >= 0 && LocalPlayer < PlayerCount && _rejoinToken != 0
                && World.Phase != MatchPhase.Finished;
        }

        // クライアント: 接続が切れた（途切れた）。つなぎ直しを始める（つなぎ直す手段がなければ false）。
        private bool BeginReconnect()
        {
            if (Reconnector == null)
            {
                return false;
            }
            if (_rejoin == RejoinPhase.None)
            {
                _reconnectDeadline = _clock + ReconnectSeconds;
            }
            _rejoin = RejoinPhase.Reconnecting;
            _reconnectTask = null;
            _reconnectRetryAt = _clock;
            _catchUp = null;
            _returnTick = -1;
            Status = Loc.T("Connection lost. Reconnecting...", "接続が途切れました。つなぎ直しています……");
            return true;
        }

        // クライアント: 試合中にホストから何も届かなくなったら、接続を捨ててつなぎ直す（毎フレーム。送れても受け取れないとき）。
        private void WatchHost()
        {
            if (IsHost || State != SessionState.Running || _rejoin != RejoinPhase.None || !CanTryRejoin()
                || _clock - _lastHeardHost <= HostSilentSeconds || Reconnector == null)
            {
                return;
            }
            Debug.LogWarning($"OnlineSession: ホストから {HostSilentSeconds} 秒何も届かないので、つなぎ直します");
            _link.Abandon();
            BeginReconnect();
        }

        // クライアント: 接続は生きているが、ホストに外された（Left で自分）。同じ接続で席を求める。
        private void RequestRejoin()
        {
            if (_rejoin == RejoinPhase.None)
            {
                _reconnectDeadline = _clock + ReconnectSeconds;
            }
            _rejoin = RejoinPhase.Requested;
            _catchUp = null;
            _returnTick = -1;
            _link.Send(0, NetMessages.Rejoin(MatchNumber, LocalPlayer, _rejoinToken), reliable: true);
            _requestResendTimer = RejoinRequestResendSeconds;
            Status = Loc.T("Returning to the match...", "試合に戻っています……");
        }

        // クライアント: 復帰の途中の毎フレーム（つなぎ直す・追いつく・戻る）。
        private void UpdateRejoin(float deltaTime)
        {
            if (_clock > _reconnectDeadline)
            {
                State = SessionState.Ended;
                _rejoin = RejoinPhase.None;
                Status = Loc.T("Could not get back to the match", "試合に戻れませんでした");
                return;
            }
            switch (_rejoin)
            {
                case RejoinPhase.Reconnecting:
                    DriveReconnect();
                    break;
                case RejoinPhase.Requested:
                    _requestResendTimer -= deltaTime;
                    if (_requestResendTimer <= 0f)
                    {
                        _requestResendTimer = RejoinRequestResendSeconds;
                        _link.Send(0, NetMessages.Rejoin(MatchNumber, LocalPlayer, _rejoinToken), reliable: true);
                    }
                    break;
                case RejoinPhase.CatchingUp:
                    CatchUp(deltaTime);
                    break;
            }
        }

        // クライアント: つなぎ直す接続を作り、できたら入れ替えて Welcome を待つ。
        private void DriveReconnect()
        {
            if (_reconnectTask == null)
            {
                if (_clock < _reconnectRetryAt)
                {
                    return;
                }
                try
                {
                    _reconnectTask = Reconnector();
                }
                catch (Exception exception) when (!(exception is OutOfMemoryException))
                {
                    Debug.LogWarning($"OnlineSession: つなぎ直せませんでした（{ReconnectRetrySeconds} 秒後に試します）: {exception.Message}");
                    _reconnectRetryAt = _clock + ReconnectRetrySeconds;
                    return;
                }
            }
            if (!_reconnectTask.IsCompleted)
            {
                return;
            }
            Task<TransportLink> task = _reconnectTask;
            _reconnectTask = null;
            if (task.IsFaulted || task.IsCanceled || task.Result == null)
            {
                Debug.LogWarning($"OnlineSession: つなぎ直せませんでした（{ReconnectRetrySeconds} 秒後に試します）: "
                    + (task.Exception != null ? task.Exception.GetBaseException().Message : "接続を作れません"));
                _reconnectRetryAt = _clock + ReconnectRetrySeconds;
                return;
            }
            TransportLink old = _link;
            _link = task.Result;
            // 古い接続は知らせずに捨てる（閉じたと知らせると、ホストはゲームを終えた人として外す）。
            old.Abandon();
            _rejoin = RejoinPhase.AwaitingWelcome;
            Status = Loc.T("Reconnected. Asking to return...", "つながりました。試合に戻れるか確かめています……");
        }

        // クライアント: つなぎ直した接続が、ホストにつながらずに切れた。少し待って試し直す。
        private void ReconnectFailed()
        {
            _rejoin = RejoinPhase.Reconnecting;
            _reconnectTask = null;
            _reconnectRetryAt = _clock + ReconnectRetrySeconds;
        }

        // クライアント: Resume（戻ってよい）。開始のメッセージからワールドを作り直し、確定した入力で追いつく。
        private void HandleResume(byte[] data)
        {
            if (_rejoin != RejoinPhase.Requested)
            {
                return;
            }
            NetMessages.ReadResume(data, out int slot, out byte[] start);
            NetMessages.ReadStart(start, out int count, out int match, out string json);
            if (slot != LocalPlayer || match != MatchNumber || count != PlayerCount || _stage == null)
            {
                Debug.LogError($"OnlineSession: 戻ってよいという知らせが、今の試合と合いません（席 {slot}、試合 {match}、{count} 人）");
                State = SessionState.Ended;
                _rejoin = RejoinPhase.None;
                Status = Loc.T("Could not get back to the match", "試合に戻れませんでした");
                return;
            }
            _catchUp = new SpectatorSession(BuildWorld(SettingsFromJson(json, count), count));
            _catchUpReceived = _catchUp.CurrentTick;
            _returnTick = -1;
            _readyResendTimer = 0f;
            _rejoinNotes.Clear();
            _rejoin = RejoinPhase.CatchingUp;
            // 追いつくのにも同じだけ待つ（ホストが戻るティックを決めるまで）。
            _reconnectDeadline = _clock + ReconnectSeconds;
            Status = Loc.T("Catching up with the match...", "試合に追いついています……");
        }

        // クライアント: 追いつく（届いた確定した入力で進める）。戻るティックが決まっていれば、その入力遅延の前で試合に戻る。
        private void CatchUp(float deltaTime)
        {
            int resumeTick = _returnTick >= 0 ? _returnTick - _settings.InputDelayTicks : int.MaxValue;
            int steps = 0;
            while (steps < CatchUpTicksPerFrame && _catchUp.CurrentTick < resumeTick && _catchUp.CanStep)
            {
                _catchUp.Step();
                RecordCatchUpTick();
                steps++;
            }
            if (_catchUp.CurrentTick == resumeTick)
            {
                ConvertRejoin();
                return;
            }
            if (_catchUp.CurrentTick > resumeTick)
            {
                // 起きないはず（戻るティックは、ホストが送った確定した入力の先にある）。最初から求め直す。
                Debug.LogError($"OnlineSession: 戻るティック {_returnTick} より先まで進めてしまいました（{_catchUp.CurrentTick}）。求め直します");
                RequestRejoin();
                return;
            }
            if (_returnTick < 0 && !_catchUp.CanStep)
            {
                // 届いた分を進め終えた: 追いついたことを知らせる（ホストが十分近いと判断するまで、間隔をあけて知らせ直す）。
                _readyResendTimer -= deltaTime;
                if (_readyResendTimer <= 0f)
                {
                    _readyResendTimer = RejoinReadySeconds;
                    _link.Send(0, NetMessages.RejoinReady(MatchNumber, LocalPlayer, _catchUp.CurrentTick), reliable: true);
                }
            }
        }

        // クライアント: 追いつく間に進めたティックを、試合の記録の続きに入れる（記録が途切れていなければ）。
        private void RecordCatchUpTick()
        {
            if (_capture == null || !_capture.WantsInputs || _catchUp.LastInputs.Count != PlayerCount)
            {
                return;
            }
            int tick = _catchUp.CurrentTick - 1;
            if (tick < _capture.NextTick)
            {
                return;
            }
            if (tick != _capture.NextTick)
            {
                Debug.LogError($"OnlineSession: 追いつく間の記録のティックが続いていません（次は {_capture.NextTick}、進めたのは {tick}）。この試合の記録をやめます");
                _capture = null;
                return;
            }
            _capture.Record(tick, _catchUp.LastInputs);
            if (_capture.WantsCheckpoint)
            {
                _capture.Checkpoint(_catchUp.World.Checksum());
            }
        }

        // クライアント: 追いついたワールドで、巻き戻しのセッションを作り直して試合に戻る。
        private void ConvertRejoin()
        {
            SimWorld world = _catchUp.World;
            int start = world.Tick;
            var others = new List<RollbackSession.AwayPlayer>();
            var later = new List<AwayNote>();
            foreach (KeyValuePair<int, AwayNote> pair in _rejoinNotes)
            {
                AwayNote note = pair.Value;
                if (pair.Key == LocalPlayer || pair.Key < 0 || pair.Key >= PlayerCount || (note.Returned && note.Through < start))
                {
                    continue;
                }
                if (note.From <= start)
                {
                    others.Add(new RollbackSession.AwayPlayer(pair.Key, note.From, note.Through, note.Returned));
                }
                else if (note.Inputs != null)
                {
                    later.Add(note);
                }
                else
                {
                    // 起きないはず（戻るティックを決めたときに外れていた人は、それより前に外れている）。求め直す。
                    Debug.LogError($"OnlineSession: プレイヤー {pair.Key + 1} の外れた区間（{note.From}〜）を、始めるティック {start} に合わせられません。求め直します");
                    RequestRejoin();
                    return;
                }
            }
            World = world;
            Session = RollbackSession.Resume(world, LocalPlayer, _settings, Math.Min(_ownLeftFrom, start), others);
            Exchange = new InputExchange(Session, _settings);
            Session.TickConfirmed += RecordConfirmedTick;
            for (int p = 0; p < MaxPlayers; p++)
            {
                _away[p] = new AwaySpans();
                _departed[p] = false;
            }
            foreach (RollbackSession.AwayPlayer away in others)
            {
                if (!away.Returned)
                {
                    _away[away.Player].Begin(away.From, Math.Max(away.Through, start - 1));
                    _departed[away.Player] = true;
                }
            }
            foreach (AwayNote note in later)
            {
                Exchange.RemovePlayer(note.Player, note.From, note.Start, note.Inputs, note.Through);
                _away[note.Player].Begin(note.From, note.Through);
                _departed[note.Player] = true;
                if (note.Returned)
                {
                    Exchange.RestorePlayer(note.Player, note.Through + 1);
                    _away[note.Player].End(note.Through);
                    _departed[note.Player] = false;
                }
            }
            _previous = new CharacterState[PlayerCount];
            _corrections = new System.Numerics.Vector3[PlayerCount];
            _beforeReconcile = new System.Numerics.Vector3[PlayerCount];
            for (int p = 0; p < PlayerCount; p++)
            {
                _previous[p] = world.GetState(p);
            }
            _accumulator = 0f;
            _waitFrames = 0;
            _nextChecksumTick = (start + ChecksumIntervalTicks - 1) / ChecksumIntervalTicks * ChecksumIntervalTicks;
            _streamToSession = true;
            _lastHeardHost = _clock;
            _catchUp = null;
            _rejoinNotes.Clear();
            _rejoin = RejoinPhase.None;
            Status = Loc.T($"Back in the match as player {LocalPlayer + 1}", $"プレイヤー {LocalPlayer + 1} として試合に戻りました");
            Debug.Log($"OnlineSession: ティック {start} から試合に戻りました（自分の入力はティック {_returnTick} から）");
        }

        // クライアント: 復帰の途中に届いた、外れた・期限・戻るの知らせを覚える（戻るときに使う）。
        private void NoteDuringRejoin(NetKind kind, byte[] data)
        {
            switch (kind)
            {
                case NetKind.Left:
                    NetMessages.ReadLeft(data, out int leftMatch, out int leaver, out int from, out int start, out PlayerInput[] inputs,
                        out int through);
                    if (leftMatch == MatchNumber && leaver != LocalPlayer && _returnTick >= 0)
                    {
                        // 戻るティックが決まった後に外れた人（それより前の人は Returned に入っている）。
                        _rejoinNotes[leaver] = new AwayNote(leaver, from, through, false, start, inputs);
                    }
                    break;
                case NetKind.Away:
                    NetMessages.ReadAway(data, out int awayMatch, out int player, out int lease);
                    if (awayMatch == MatchNumber && _rejoinNotes.TryGetValue(player, out AwayNote extended) && !extended.Returned
                        && lease > extended.Through)
                    {
                        _rejoinNotes[player] = extended.WithThrough(lease, false);
                    }
                    break;
                case NetKind.Returned:
                    NetMessages.ReadReturned(data, out int match, out int returning, out int returnTick, out int leftFrom, out AwaySpan[] spans);
                    if (match != MatchNumber)
                    {
                        break;
                    }
                    if (returning == LocalPlayer)
                    {
                        if (_returnTick >= 0)
                        {
                            // 送り直された同じ知らせ。
                            break;
                        }
                        if (_rejoin != RejoinPhase.CatchingUp || _catchUp == null || returnTick - _settings.InputDelayTicks < _catchUp.CurrentTick)
                        {
                            // 前に求めたときの知らせが遅れて届いた（今は追いついていない）。
                            break;
                        }
                        _returnTick = returnTick;
                        _ownLeftFrom = leftFrom;
                        _rejoinNotes.Clear();
                        foreach (AwaySpan span in spans)
                        {
                            _rejoinNotes[span.Player] = new AwayNote(span.Player, span.From, span.Through, span.Returned, span.From, null);
                        }
                    }
                    else if (_returnTick >= 0 && _rejoinNotes.TryGetValue(returning, out AwayNote back))
                    {
                        _rejoinNotes[returning] = back.WithThrough(returnTick - 1, true);
                    }
                    break;
            }
        }

        // クライアント: 戻ってから届く確定した入力を、巻き戻しのセッションへ渡す（ほかの人がもう捨てて送り直さない入力を埋める）。
        private void FeedStreamToSession(int startTick, PlayerInput[][] ticks)
        {
            for (int i = 0; i < ticks.Length; i++)
            {
                int tick = startTick + i;
                if (tick < Session.FirstInputTick || ticks[i].Length != PlayerCount)
                {
                    continue;
                }
                for (int q = 0; q < PlayerCount; q++)
                {
                    if (q == LocalPlayer || Session.HasLeft(q))
                    {
                        continue;
                    }
                    try
                    {
                        Session.AddRemoteInput(q, tick, ticks[i][q]);
                    }
                    catch (InvalidOperationException exception)
                    {
                        // 確定した入力と、届いていた入力が違う（起きないはず。ずれはチェックサムでも分かる）。
                        Debug.LogError($"OnlineSession: 確定した入力と、プレイヤー {q + 1} から届いた入力が違います: {exception.Message}");
                    }
                }
            }
        }

        // クライアント: 復帰の途中に届いたほかの人の外れた区間。
        private readonly struct AwayNote
        {
            public readonly int Player;
            public readonly int From;
            public readonly int Through;
            public readonly bool Returned;
            public readonly int Start;
            public readonly PlayerInput[] Inputs;

            public AwayNote(int player, int from, int through, bool returned, int start, PlayerInput[] inputs)
            {
                Player = player;
                From = from;
                Through = through;
                Returned = returned;
                Start = start;
                Inputs = inputs;
            }

            public AwayNote WithThrough(int through, bool returned)
            {
                return new AwayNote(Player, From, through, returned, Start, Inputs);
            }
        }
    }
}
