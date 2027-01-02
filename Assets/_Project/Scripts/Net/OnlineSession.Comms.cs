using System;
using System.Collections.Generic;
using Airerage.Core.Match;
using Airerage.Runtime.Social;
using UnityEngine;

namespace Airerage.Net
{
    /// <summary>
    /// ピン（U-1）・エモート（U-2）・定型文（U-9）の中継と、結果の画面の再戦の投票（A-11）（docs/23 T10-21）。どれも入力（PlayerInput）とは
    /// 別の知らせで、シミュレーションには入らない（試合の結果に触れない）。ホストが送った人の番号を付け直し、回数の制限を確かめてから中継する。
    /// </summary>
    public sealed partial class OnlineSession
    {
        /// <summary>届いたやり取りを残しておく秒数。</summary>
        public const float CommsLogSeconds = 15f;

        /// <summary>届いたやり取りを残しておく数。</summary>
        public const int CommsLogMax = 24;

        /// <summary>ホスト以外の全員が再戦に投票してから、再戦が始まるまでの秒数【仮】。</summary>
        public const float RematchCountdownSeconds = 3f;

        /// <summary>再戦の投票を切り替えられる間隔（秒。押し続けて知らせがあふれないように）。</summary>
        public const float VoteToggleSeconds = 0.25f;

        // ピンの場所として受け付ける範囲（ステージの外の遠くを指した壊れた値を捨てる）。
        private const float PingLimit = 2000f;

        private readonly List<SocialEvent> _comms = new List<SocialEvent>();
        private readonly List<float> _commsReceived = new List<float>();
        private int _commsSerial;
        private readonly CommsLimiter _localLimiter = new CommsLimiter();

        // ホスト: 接続ごとの回数の制限（席の番号は待機所で詰め直されるので、接続の番号で持つ）。
        private readonly Dictionary<int, CommsLimiter> _peerLimiters = new Dictionary<int, CommsLimiter>();

        // ホスト: 席ごとの投票。クライアント: ホストから届いた投票と投票できる人のビット。
        private readonly bool[] _hostVotes = new bool[MaxPlayers];
        private int _votedBits;
        private int _voterBits;
        private float _rematchCountdown = -1f;
        private bool _sentVotesValid;
        private int _sentVoted;
        private int _sentVoters;
        private bool _sentCountdown;

        // 自分の投票（押したらすぐに印を出す）。
        private bool _localVote;
        private float _localVoteAt = -10f;

        /// <summary>届いた（自分が送ったものも含む）ピン・エモート・定型文（古い順）。</summary>
        public IReadOnlyList<SocialEvent> CommsEvents => _comms;

        /// <summary>ピン・エモート・定型文を送れるか（部屋の中にいる）。</summary>
        public bool CommsAvailable => LocalPlayer >= 0
            && (State == SessionState.Lobby || State == SessionState.Loading || State == SessionState.Running);

        /// <summary>
        /// ピンを送れるか（チーム対戦の試合中で、自分が試合に出ていて、終わっていない）。ピンは味方だけに届くので、個人戦では使わない
        /// （D-102 の案。敵に向けた合図は試合の中では出さない）。
        /// </summary>
        public bool CanPing => State == SessionState.Running && World != null && LocalInMatch && World.Phase != MatchPhase.Finished
            && World.GetState(LocalPlayer).Combat.Team != 0;

        /// <summary>自分が試合に出ていて、試合から送るか（ホストが送った人について決める規則と同じ）。</summary>
        public bool LocalInMatch => InMatchAt(LocalPlayer);

        // 番号 p の人が試合に出ているか（抜けた人・観戦の人・途中から入って待っている人は出ていない）。
        private bool InMatchAt(int p)
        {
            if (State != SessionState.Running || World == null || p < 0 || p >= PlayerCount || _departed[p])
            {
                return false;
            }
            if (IsHost)
            {
                return !_lobbyLate[p] && !_lobbySpectators[p];
            }
            return !(p == LocalPlayer && _spectator != null);
        }

        /// <summary>今、種類 kind のやり取りを送れるか（回数の制限）。</summary>
        public bool CanSendComms(CommsKind kind)
        {
            return CommsAvailable && (kind != CommsKind.Ping || CanPing) && _localLimiter.CanUse(kind, _clock);
        }

        /// <summary>エモートを送る（送れなければ false）。</summary>
        public bool SendEmote(EmoteId id)
        {
            return SendComm(CommsKind.Emote, (byte)id, Vector2.zero);
        }

        /// <summary>定型文を送る（送れなければ false）。</summary>
        public bool SendChat(ChatPhrase phrase)
        {
            return SendComm(CommsKind.Chat, (byte)phrase, Vector2.zero);
        }

        /// <summary>ピンを送る（チーム対戦の試合中だけ。味方だけに届く。送れなければ false）。</summary>
        public bool SendPing(PingKind kind, Vector2 position)
        {
            return SendComm(CommsKind.Ping, (byte)kind, position);
        }

        private bool SendComm(CommsKind kind, byte id, Vector2 position)
        {
            if (!CommsCatalog.IsValid(kind, id) || !CommsAvailable || (kind == CommsKind.Ping && !CanPing) || !Finite(position))
            {
                return false;
            }
            if (!_localLimiter.TryUse(kind, _clock))
            {
                return false;
            }
            bool fromMatch = LocalInMatch;
            if (IsHost)
            {
                Relay(LocalPlayer, kind, id, MatchNumber, fromMatch, position, exceptPeer: -1);
            }
            else
            {
                _link.Send(0, NetMessages.Comm(LocalPlayer, (byte)kind, id, MatchNumber, false, position.x, position.y), reliable: true);
            }
            AddComm(LocalPlayer, kind, id, fromMatch, position);
            return true;
        }

        // ホスト: 接続 peer から届いたやり取りを確かめて中継する。
        private void HandleHostComm(int peer, byte[] data)
        {
            int from = PlayerOfPeer(peer);
            NetMessages.ReadComm(data, out _, out byte kindByte, out byte id, out int match, out _, out float x, out float y);
            var kind = (CommsKind)kindByte;
            var position = new Vector2(x, y);
            if (from < 0 || !_versionOk[from] || !CommsCatalog.IsValid(kind, id) || !Finite(position))
            {
                return;
            }
            if (!_peerLimiters.TryGetValue(peer, out CommsLimiter limiter))
            {
                limiter = new CommsLimiter(lenient: true);
                _peerLimiters[peer] = limiter;
            }
            bool fromMatch = InMatchAt(from);
            if (kind == CommsKind.Ping && (!fromMatch || match != MatchNumber || World.Phase == MatchPhase.Finished
                || World.GetState(from).Combat.Team == 0))
            {
                // 個人戦か、前の試合・終わった試合のピン。
                return;
            }
            if (!limiter.TryUse(kind, _clock))
            {
                // 速すぎる（改造したクライアントなど）。はみ出した分は中継しない。
                return;
            }
            if (Relay(from, kind, id, MatchNumber, fromMatch, position, peer))
            {
                AddComm(from, kind, id, fromMatch, position);
            }
        }

        // ホスト: 番号 from の人のやり取りを届け先へ送る（送った人の接続 exceptPeer には送らない）。ホスト自身が届け先なら true。
        private bool Relay(int from, CommsKind kind, byte id, int match, bool fromMatch, Vector2 position, int exceptPeer)
        {
            byte[] data = NetMessages.Comm(from, (byte)kind, id, match, fromMatch, position.x, position.y);
            bool toHost = false;
            for (int q = 0; q < MaxPlayers; q++)
            {
                if (q == from || !ReceivesComm(q, from, kind))
                {
                    continue;
                }
                if (q == _hostSlot)
                {
                    toHost = true;
                }
                else if (_playerPeer[q] >= 0 && _playerPeer[q] != exceptPeer && _versionOk[q])
                {
                    _link.Send(_playerPeer[q], data, reliable: true);
                }
            }
            return toHost;
        }

        // ホスト: 番号 q の人に、番号 from の人のやり取りを届けるか。ピンは同じチームの、試合に出ている人だけ。エモートと定型文は部屋の全員。
        private bool ReceivesComm(int q, int from, CommsKind kind)
        {
            if (!IsPresent(q))
            {
                return false;
            }
            if (kind != CommsKind.Ping)
            {
                return true;
            }
            return InMatchAt(q) && World.GetState(q).Combat.Team == World.GetState(from).Combat.Team;
        }

        // クライアント: ホストから届いたやり取りを残す。
        private void HandleClientComm(byte[] data)
        {
            NetMessages.ReadComm(data, out int from, out byte kindByte, out byte id, out int match, out bool fromMatch, out float x, out float y);
            var kind = (CommsKind)kindByte;
            var position = new Vector2(x, y);
            if (from < 0 || from >= MaxPlayers || from == LocalPlayer || !CommsCatalog.IsValid(kind, id) || !Finite(position))
            {
                return;
            }
            if ((kind == CommsKind.Ping || fromMatch) && (State != SessionState.Running || match != MatchNumber))
            {
                // 前の試合の（再戦の前に送られて遅れて届いた）試合のやり取り。
                return;
            }
            AddComm(from, kind, id, fromMatch, position);
        }

        private void AddComm(int from, CommsKind kind, byte id, bool fromMatch, Vector2 position)
        {
            _commsSerial++;
            _comms.Add(new SocialEvent(kind, from, id, position, 0f, _commsSerial, CommsName(from, fromMatch), fromMatch));
            _commsReceived.Add(_clock);
            while (_comms.Count > CommsLogMax)
            {
                _comms.RemoveAt(0);
                _commsReceived.RemoveAt(0);
            }
        }

        // 送った人の名前（試合からなら試合の名前、待機所なら顔ぶれの名前。なければ P1 など）。
        private string CommsName(int from, bool fromMatch)
        {
            string name = string.Empty;
            if (fromMatch && from < PlayerNames.Count)
            {
                name = PlayerNames[from];
            }
            if (string.IsNullOrEmpty(name))
            {
                IReadOnlyList<LobbySlot> roster = Roster;
                name = from < roster.Count ? roster[from].Name : string.Empty;
            }
            return string.IsNullOrEmpty(name) ? $"P{from + 1}" : name;
        }

        private static bool Finite(Vector2 position)
        {
            return !float.IsNaN(position.x) && !float.IsNaN(position.y) && Mathf.Abs(position.x) <= PingLimit && Mathf.Abs(position.y) <= PingLimit;
        }

        // 毎フレーム: やり取りの経過時間を進め、古いものを消す。ホストは再戦の投票を数える。
        private void UpdateComms(float deltaTime)
        {
            for (int i = _comms.Count - 1; i >= 0; i--)
            {
                float age = _clock - _commsReceived[i];
                if (age > CommsLogSeconds)
                {
                    _comms.RemoveAt(i);
                    _commsReceived.RemoveAt(i);
                    continue;
                }
                _comms[i] = _comms[i].WithAge(age);
            }
            if (IsHost)
            {
                CountRematchVotes(deltaTime);
            }
            else if (_rematchCountdown > 0f)
            {
                // 届いた秒数から手もとで数える（毎回送らない）。
                _rematchCountdown = Mathf.Max(0f, _rematchCountdown - deltaTime);
            }
        }

        // 新しい試合・待機所へ戻ったとき: 投票と、前の試合のピンと試合のエモートを消す。
        private void ResetComms()
        {
            Array.Clear(_hostVotes, 0, _hostVotes.Length);
            _votedBits = 0;
            _voterBits = 0;
            _rematchCountdown = -1f;
            _sentVotesValid = false;
            _localVote = false;
            RematchAgreed = false;
            for (int i = _comms.Count - 1; i >= 0; i--)
            {
                if (_comms[i].FromMatch || _comms[i].Kind == CommsKind.Ping)
                {
                    _comms.RemoveAt(i);
                    _commsReceived.RemoveAt(i);
                }
            }
        }

        // ---- 再戦の投票（A-11） ----

        /// <summary>
        /// ホスト: ホスト以外の全員が再戦に投票し、カウントダウンが終わった（OnlineRunner が見て、再戦を始める）。投票を取り消すか、人が
        /// 抜けるか、途中から人が入れば false に戻る。
        /// </summary>
        public bool RematchAgreed { get; private set; }

        /// <summary>再戦の投票を受け付けているか（試合が終わって結果を出している）。</summary>
        public bool RematchVotingOpen => State == SessionState.Running && World != null && World.Phase == MatchPhase.Finished;

        /// <summary>自分が投票できるか（ホストでなく、試合に出ていて、結果を出している）。</summary>
        public bool CanVoteRematch => !IsHost && RematchVotingOpen && LocalInMatch && !IsSpectating;

        /// <summary>自分が投票しているか。</summary>
        public bool LocalVotedRematch => CanVoteRematch && _localVote;

        /// <summary>自分の投票を変える（クライアントだけ。切り替えが速すぎるときは false）。</summary>
        public bool VoteRematch(bool vote)
        {
            if (!CanVoteRematch || vote == _localVote || _clock - _localVoteAt < VoteToggleSeconds)
            {
                return false;
            }
            _localVote = vote;
            _localVoteAt = _clock;
            _link.Send(0, NetMessages.Vote(MatchNumber, vote), reliable: true);
            return true;
        }

        /// <summary>番号 player の人が再戦に投票しているか（結果の札の印）。</summary>
        public bool HasVotedRematch(int player)
        {
            if (player < 0 || player >= MaxPlayers || !RematchVotingOpen)
            {
                return false;
            }
            if (player == LocalPlayer && !IsHost)
            {
                return _localVote;
            }
            return (_votedBits & _voterBits & (1 << player)) != 0;
        }

        /// <summary>投票した人の数。</summary>
        public int RematchVotes
        {
            get
            {
                int count = 0;
                for (int p = 0; p < MaxPlayers; p++)
                {
                    count += (_voterBits & (1 << p)) != 0 && HasVotedRematch(p) ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>投票できる人の数（ホストを除く、試合に出ていた人。0 なら投票はない）。</summary>
        public int RematchVoters => RematchVotingOpen ? BitCount(_voterBits) : 0;

        /// <summary>全員がそろって再戦が始まるまでの秒数（そろっていなければ負）。</summary>
        public float RematchCountdown => RematchVotingOpen ? _rematchCountdown : -1f;

        // ホスト: 番号 voter の人の投票を受ける。
        private void HandleHostVote(int peer, byte[] data)
        {
            int voter = PlayerOfPeer(peer);
            NetMessages.ReadVote(data, out int match, out bool wants);
            if (voter >= 0 && match == MatchNumber && RematchVotingOpen && IsVoter(voter))
            {
                _hostVotes[voter] = wants;
            }
        }

        // クライアント: ホストから届いた投票の様子。
        private void HandleClientVotes(byte[] data)
        {
            NetMessages.ReadVotes(data, out int match, out int voted, out int voters, out byte tenths);
            if (State != SessionState.Running || match != MatchNumber)
            {
                return;
            }
            _votedBits = voted;
            _voterBits = voters;
            _rematchCountdown = tenths == NetMessages.NoCountdown ? -1f : tenths / 10f;
        }

        // ホスト: 番号 p の人が投票できるか（ホストでなく、試合に出ていて、まだ部屋にいる）。
        private bool IsVoter(int p)
        {
            return p != _hostSlot && InMatchAt(p) && _playerPeer[p] >= 0 && !_lobbySpectators[p];
        }

        // ホスト: 投票を数え、全員がそろったらカウントダウンを進める。様子が変わったら全員へ送る。
        private void CountRematchVotes(float deltaTime)
        {
            int voted = 0;
            int voters = 0;
            if (RematchVotingOpen)
            {
                for (int p = 0; p < MaxPlayers; p++)
                {
                    if (!IsVoter(p))
                    {
                        _hostVotes[p] = false;
                        continue;
                    }
                    voters |= 1 << p;
                    voted |= _hostVotes[p] ? 1 << p : 0;
                }
            }
            // 途中から入って待っている人がいるか、2 人より少なくなったら、再戦はできない（結果の画面で BACK ROOM を選んでもらう）。
            bool everyone = voters != 0 && voted == voters && !HasLateJoiners && RemainingPlayers() >= 2;
            if (everyone)
            {
                _rematchCountdown = _rematchCountdown < 0f ? RematchCountdownSeconds : Mathf.Max(0f, _rematchCountdown - deltaTime);
                RematchAgreed = _rematchCountdown <= 0f;
            }
            else
            {
                _rematchCountdown = -1f;
                RematchAgreed = false;
            }
            _votedBits = voted;
            _voterBits = voters;
            bool counting = _rematchCountdown >= 0f;
            if (_sentVotesValid && voted == _sentVoted && voters == _sentVoters && counting == _sentCountdown)
            {
                return;
            }
            _sentVotesValid = true;
            _sentVoted = voted;
            _sentVoters = voters;
            _sentCountdown = counting;
            byte tenths = counting ? (byte)Mathf.Clamp(Mathf.CeilToInt(_rematchCountdown * 10f), 0, 254) : NetMessages.NoCountdown;
            byte[] message = NetMessages.Votes(MatchNumber, voted, voters, tenths);
            for (int q = 0; q < MaxPlayers; q++)
            {
                if (q != _hostSlot && _playerPeer[q] >= 0 && _versionOk[q])
                {
                    _link.Send(_playerPeer[q], message, reliable: true);
                }
            }
        }

        private static int BitCount(int bits)
        {
            int count = 0;
            for (; bits != 0; bits &= bits - 1)
            {
                count++;
            }
            return count;
        }
    }
}
