using System;
using System.Collections.Generic;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Profile;
using UnityEngine;

namespace Airerage.Net
{
    /// <summary>
    /// ランク戦（O-3。docs/23_quality_up_plan.md 6.25）。待機所の MODE の 3 つ目で、2〜4 人の個人戦を STANDARD のルール・アイテムなし・時間の制限あり
    /// で行う。シミュレーションには関わらない（レートは名前や札と同じ、ロビーと開始のメッセージの荷物）。
    /// - 各自のレートはそれぞれの PC にあり、ロビーに入るときにホストへ送る。ホストが開始のメッセージで全員分を配る。
    /// - 全員の入力が確定した最後の状態から、ホストが順位を 1 回だけ決めて送る（ホストはずれの裁定をするので、ずれを見つけた試合は無効にする）。
    ///   増減は、全員が開始のメッセージのレートから同じ計算をする。
    /// - 途中で抜けた人はいちばん下の順位。残りが 1 人になったら、その人の勝ちで終わる。
    /// 自分のレートの保存と、途中でやめたときの扱いは RankedKeeper。
    /// </summary>
    public sealed partial class OnlineSession
    {
        private readonly RankInfo[] _lobbyRanks = new RankInfo[MaxPlayers];
        private RankInfo _localRank;
        private bool _ranked;
        private bool _clientRanked;
        // ランク戦の終わりを初めて見たティック（巻き戻しで試合中に戻ったら -1）と、試合の始めのずれの数。
        private int _finishedAtTick = -1;
        private int _desyncsAtBegin;

        /// <summary>ランク戦が始まった（途中から試合に戻ったときも）。</summary>
        public event Action RankedBegan;

        /// <summary>ランク戦の結果が決まった（ホストは自分で決めたとき、ほかの人はホストの知らせが届いたとき）。</summary>
        public event Action<RankedOutcome> RankedDecided;

        /// <summary>
        /// ランク戦の部屋か（待機所でホストが決める。クライアントはホストから最後に届いた値）。ホストが変えると全員の準備完了を外す。ランク戦の間は、
        /// アイテムとルールはいつも なし・STANDARD（前の選択は残り、やめると戻る）。チーム対戦とは同時にならない。
        /// </summary>
        public bool Ranked
        {
            get => IsHost ? _ranked : _clientRanked;
            set
            {
                if (!IsHost)
                {
                    throw new InvalidOperationException("ランク戦にするかを決められるのはホストだけです");
                }
                if (State != SessionState.Lobby || _phase != LobbyPhase.Waiting || value == _ranked)
                {
                    return;
                }
                if (value)
                {
                    TeamMode = false;
                }
                _ranked = value;
                SetPhase(LobbyPhase.Waiting);
                BroadcastLobby();
            }
        }

        /// <summary>自分のレート（プロフィールの値）。クライアントは、ロビーにいればすぐにホストへ送る。試合中に変えたら次の試合から使われる。</summary>
        public RankInfo LocalRank
        {
            get => _localRank;
            set
            {
                if (value.Equals(_localRank))
                {
                    return;
                }
                _localRank = value;
                if (IsHost)
                {
                    _lobbyRanks[_hostSlot] = value;
                    BroadcastLobby();
                }
                else if (LocalPlayer >= 0)
                {
                    _link.Send(0, NetMessages.Rank(value), reliable: true);
                }
            }
        }

        /// <summary>今の試合がランク戦か（開始のメッセージの値）。</summary>
        public bool RankedMatch { get; private set; }

        /// <summary>今の試合の、プレイヤーごとの試合の前のレート（ランク戦でなければ空）。</summary>
        public IReadOnlyList<RankInfo> PlayerRanks { get; private set; } = Array.Empty<RankInfo>();

        /// <summary>今の試合のランク戦の結果（まだ決まっていなければ null）。</summary>
        public RankedOutcome RankedResult { get; private set; }

        // 試合を始めるとき: 開始の設定のレートを使い、前の試合の結果を消す。
        private void BeginRanked(StartSettings settings, int playerCount)
        {
            RankedMatch = settings.Ranked && playerCount >= 2;
            RankedResult = null;
            _finishedAtTick = -1;
            _desyncsAtBegin = Desyncs.Count;
            if (!RankedMatch)
            {
                PlayerRanks = Array.Empty<RankInfo>();
                return;
            }
            var ranks = new RankInfo[playerCount];
            for (int p = 0; p < playerCount; p++)
            {
                ranks[p] = new RankInfo(settings.Ratings != null && p < settings.Ratings.Length ? settings.Ratings[p] : 0,
                    settings.RatedMatches != null && p < settings.RatedMatches.Length ? settings.RatedMatches[p] : 0);
            }
            PlayerRanks = ranks;
        }

        // ホスト: 毎フレーム。試合の終わりのティックまで全員の入力が確定したら、順位を決めて全員へ送る。
        private void UpdateRanked()
        {
            if (!IsHost || !RankedMatch || RankedResult != null || State != SessionState.Running || World == null)
            {
                return;
            }
            if (World.Phase != MatchPhase.Finished)
            {
                // 予測で終わったように見えて、巻き戻しで続きになった。
                _finishedAtTick = -1;
                return;
            }
            if (_finishedAtTick < 0)
            {
                _finishedAtTick = World.Tick;
            }
            if (Session != null && Session.ConfirmedTick < _finishedAtTick)
            {
                return;
            }
            bool agreed = Desyncs.Count == _desyncsAtBegin;
            if (!agreed)
            {
                Debug.LogWarning("OnlineSession: 途中でずれを見つけたので、このランク戦のレートは動かしません");
            }
            var states = new CharacterState[PlayerCount];
            for (int p = 0; p < PlayerCount; p++)
            {
                states[p] = World.GetState(p);
            }
            DecideRanked(MatchResults.Places(states, World.Match.Winner, World.Rules), agreed);
        }

        // ホスト: 1 人だけ残って試合が終わる（ほかの人が抜けた・戻らなかった）。残った人の勝ち。接続を切る前に呼ぶ。
        private void DecideRankedAlone()
        {
            if (!IsHost || !RankedMatch || RankedResult != null || World == null)
            {
                return;
            }
            var places = new int[PlayerCount];
            int remaining = 0;
            for (int p = 0; p < PlayerCount; p++)
            {
                bool present = !_departed[p] && (p == _hostSlot || (_playerPeer[p] >= 0 && !_tentative[p]));
                places[p] = present ? 1 : 2;
                remaining += present ? 1 : 0;
            }
            DecideRanked(places, remaining == 1 && Desyncs.Count == _desyncsAtBegin);
        }

        // ホスト: 結果を決めて全員へ送り、待機所のレートも試合の後の値にする（すぐに再戦しても、新しいレートで始められる）。
        private void DecideRanked(int[] places, bool valid)
        {
            RankedOutcome outcome = RankedOutcome.Of(MatchNumber, PlayerRanks, places, valid);
            byte[] message = NetMessages.RankResult(MatchNumber, valid, places);
            for (int p = 0; p < MaxPlayers; p++)
            {
                if (_playerPeer[p] >= 0 && !_tentative[p])
                {
                    _link.Send(_playerPeer[p], message, reliable: true);
                }
            }
            for (int p = 0; valid && p < PlayerCount; p++)
            {
                if (p == _hostSlot || (_playerPeer[p] >= 0 && !_departed[p]))
                {
                    _lobbyRanks[p] = new RankInfo(outcome.Before[p] + outcome.Deltas[p], PlayerRanks[p].Matches + 1);
                }
            }
            RankedResult = outcome;
            RankedDecided?.Invoke(outcome);
        }

        // クライアント: ホストが決めた結果が届いた。
        private void HandleRankResult(byte[] data)
        {
            int[] places = NetMessages.ReadRankResult(data, out int match, out bool valid);
            if (!RankedMatch || RankedResult != null || match != MatchNumber || places.Length != PlayerRanks.Count)
            {
                // 前の試合の結果が遅れて届いた・途中から入って試合をしていない。
                return;
            }
            RankedResult = RankedOutcome.Of(match, PlayerRanks, places, valid);
            RankedDecided?.Invoke(RankedResult);
        }

        // ホスト: 参加している人のレートが届いた。
        private void HandleRank(int player, byte[] data)
        {
            RankInfo rank = NetMessages.ReadRank(data);
            if (rank.Equals(_lobbyRanks[player]))
            {
                return;
            }
            _lobbyRanks[player] = rank;
            BroadcastLobby();
        }
    }
}
