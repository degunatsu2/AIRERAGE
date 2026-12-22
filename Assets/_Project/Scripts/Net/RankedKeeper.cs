using System;
using Airerage.Core.Match;
using Airerage.Runtime.Data;
using Airerage.Runtime.Profile;
using UnityEngine;

namespace Airerage.Net
{
    /// <summary>
    /// 自分のランク戦の成績を守る係（O-3。docs/23 6.25。OnlineConnection が持つ）。セッションの知らせを聞いて、プロフィールを書く。
    /// - 始まったら: 最下位で終わったときの増減を控える（ゲームを途中で終えたら、次に開いたときにこの分だけ下がる。RankedStore）。
    /// - 結果が決まったら: 増減を足して保存し、次の試合のためにホストへ新しいレートを送り、ランキングの表へも送る。
    /// - 自分で抜けた（EXIT・メニューへ戻る）: 控えた分だけすぐに下げる。
    /// - 接続が切れて戻れなかった・ホストが抜けた・ホストが待機所へ戻した: レートは動かさない【仮】（自分のせいでない終わり方で下げない）。
    /// </summary>
    public sealed class RankedKeeper
    {
        private readonly OnlineSession _session;
        private readonly ProfileStore _store;
        private readonly CharacterRoster _roster;
        private readonly Action<ProfileStore> _submit;
        private readonly Action<RewardNotice> _notify;
        private bool _open;

        /// <summary>
        /// session を見守る。submit は、レートが変わったときに呼ぶ（ランキングの表へ送る）。notify は、結果の画面がないときの知らせを出す。
        /// </summary>
        public RankedKeeper(OnlineSession session, ProfileStore store, CharacterRoster roster, Action<ProfileStore> submit, Action<RewardNotice> notify)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _roster = roster;
            _submit = submit;
            _notify = notify;
            _session.LocalRank = RankedStore.Current(store, DateTime.UtcNow).Info;
            _session.RankedBegan += OnBegan;
            _session.RankedDecided += OnDecided;
        }

        private bool Plays => _session.LocalPlayer >= 0 && _session.LocalPlayer < _session.PlayerRanks.Count;

        private void OnBegan()
        {
            if (!Plays)
            {
                return;
            }
            _open = true;
            int id = _session.LocalPlayer < _session.PlayerCharacters.Count ? _session.PlayerCharacters[_session.LocalPlayer] : -1;
            CharacterConfigAsset character = _roster != null && id >= 0 && id < _roster.Count ? _roster.Get(id) : null;
            RankedStore.Begin(_store, RankedOutcome.LossOf(_session.PlayerRanks, _session.LocalPlayer), character != null ? character.name : string.Empty);
        }

        private void OnDecided(RankedOutcome outcome)
        {
            if (!_open || !Plays)
            {
                return;
            }
            _open = false;
            if (!outcome.Valid)
            {
                RankedStore.Cancel(_store);
                return;
            }
            int me = _session.LocalPlayer;
            RankedRecord record = RankedStore.Finish(_store, outcome.Deltas[me], outcome.Places[me] == 1);
            _session.LocalRank = record.Info;
            _submit?.Invoke(_store);
            if (_session.World != null && _session.World.Phase != MatchPhase.Finished)
            {
                // ほかの人が全員抜けて、結果の画面を出さずに終わった。
                Notify(record, outcome.Deltas[me], "ALL OTHER PLAYERS LEFT. YOU WIN", "ほかのプレイヤーが全員退出したため、勝利になりました");
            }
        }

        // 結果の画面がないときの、レートの増減の知らせ。
        private void Notify(RankedRecord record, int delta, string english, string japanese)
        {
            _notify?.Invoke(new RewardNotice { Kind = RewardNoticeKind.Rank, Level = record.Rating, Points = delta, NameEn = english, NameJa = japanese });
        }

        /// <summary>毎フレーム: 結果が決まらずに終わった試合の控えを消す。</summary>
        public void Update()
        {
            if (_open && (_session.State == OnlineSession.SessionState.Ended || !_session.RankedMatch))
            {
                _open = false;
                Debug.Log("RankedKeeper: 結果が決まる前に終わったので、レートは動かしません");
                RankedStore.Cancel(_store);
            }
        }

        /// <summary>自分から接続を閉じる前に呼ぶ（試合の途中なら負けにする。もう切れている・終わった後なら動かさない）。</summary>
        public void Leave()
        {
            _session.RankedBegan -= OnBegan;
            _session.RankedDecided -= OnDecided;
            if (!_open)
            {
                return;
            }
            bool inMatch = _session.State == OnlineSession.SessionState.Running && _session.RankedMatch && _session.World != null
                && _session.World.Phase != MatchPhase.Finished;
            _open = false;
            if (inMatch)
            {
                int before = RankedStore.Current(_store, DateTime.UtcNow).Rating;
                RankedRecord record = RankedStore.Forfeit(_store);
                _submit?.Invoke(_store);
                Notify(record, record.Rating - before, "YOU LEFT THE MATCH. COUNTED AS LAST PLACE", "途中退出のため、最下位になりました");
            }
            else
            {
                RankedStore.Cancel(_store);
            }
        }
    }
}
