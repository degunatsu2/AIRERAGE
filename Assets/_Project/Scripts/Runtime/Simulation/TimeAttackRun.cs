using System;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Profile;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// タイムアタック（M-4。docs/23 T10-8）の 1 回の挑戦の記録係: 集めた地点の数、途中の区切り（25%・50%・75%・100%）の時間、クリアの時間、
    /// 挑戦の前の自己ベスト（区切りの差を出す）、自己ベストを更新したか。区切りはトラックマニアのチェックポイントの差（速い 青・遅い 赤）に
    /// ならった。ワールドを読むだけで、シミュレーションには何も書かない（ティックを進めた後に Observe を呼ぶ）。
    /// </summary>
    public sealed class TimeAttackRun
    {
        private readonly int[] _splits = new int[TimeAttackRecord.SplitCount];

        public TimeAttackRun(int attempt, int total, TimeAttackRecord best)
        {
            Attempt = attempt;
            Total = Math.Max(0, total);
            Best = best;
            for (int i = 0; i < _splits.Length; i++)
            {
                _splits[i] = -1;
            }
        }

        /// <summary>何回目の挑戦か（1 から。やり直すたびに増える。表示が前の挑戦の演出を捨てるのに使う）。</summary>
        public int Attempt { get; }

        /// <summary>集めるコインの地点の数。</summary>
        public int Total { get; }

        /// <summary>集めた地点の数。</summary>
        public int Collected { get; private set; }

        /// <summary>挑戦の前の自己ベスト（同じステージとキャラクター。なければ null）。</summary>
        public TimeAttackRecord Best { get; }

        /// <summary>クリアの時間（ティック。まだなら -1）。</summary>
        public int ClearTicks { get; private set; } = -1;

        public bool Cleared => ClearTicks >= 0;

        /// <summary>最後に届いた区切りの番号（まだなら -1）。</summary>
        public int LastSplit { get; private set; } = -1;

        /// <summary>記録を保存したか（Saved）と、自己ベストを更新したか（NewRecord）。ランナーが保存した後に入れる。</summary>
        public bool Saved { get; private set; }
        public bool NewRecord { get; private set; }

        /// <summary>
        /// ネットワークのランキング（T10-25）に送って読んだ、このステージの表（ランナーがクリアを保存した後に入れる。表示が終わったかを見る。
        /// ランキングを使わないシーンでは null）。試合には関わらない。
        /// </summary>
        public System.Threading.Tasks.Task<RankingView> Ranking { get; set; }

        /// <summary>区切り index の時間（まだなら -1）。</summary>
        public int SplitAt(int index) => index >= 0 && index < _splits.Length ? _splits[index] : -1;

        /// <summary>区切り index に届くのに要る、集めた地点の数（4 等分の切り上げ。最後は全部）。</summary>
        public static int Threshold(int total, int index)
        {
            int count = TimeAttackRecord.SplitCount;
            return (total * (index + 1) + count - 1) / count;
        }

        /// <summary>区切り index の自己ベストとの差（ティック。負なら速い）。比べられなければ false。</summary>
        public bool TryDelta(int index, out int delta)
        {
            delta = 0;
            int mine = SplitAt(index);
            int best = Best != null ? Best.SplitAt(index) : -1;
            if (mine < 0 || best < 0)
            {
                return false;
            }
            delta = mine - best;
            return true;
        }

        /// <summary>ティックを進めた後に呼ぶ（集めた数・区切り・クリアを読む）。</summary>
        public void Observe(SimWorld world)
        {
            if (world == null || !world.Rules.IsTimeAttack)
            {
                return;
            }
            Collected = TimeAttackRules.CollectedSpots(world.Coins.Field, world.CoinSpawns);
            int elapsed = TimeAttackRules.ElapsedTicks(world.Rules, world.Match, world.Tick);
            for (int i = 0; i < _splits.Length; i++)
            {
                if (_splits[i] < 0 && Total > 0 && Collected >= Threshold(Total, i))
                {
                    _splits[i] = elapsed;
                    LastSplit = i;
                }
            }
            if (!Cleared && world.Match.ClearTick >= 0)
            {
                ClearTicks = elapsed;
                // 最後の区切りはクリアの時間（同じティックに届く）。
                _splits[_splits.Length - 1] = elapsed;
                LastSplit = _splits.Length - 1;
            }
        }

        /// <summary>保存する記録（クリアしたときだけ意味がある）。</summary>
        public TimeAttackRecord ToRecord(string stage, string character, string build, DateTime utcNow)
        {
            return new TimeAttackRecord
            {
                Stage = stage ?? string.Empty,
                Character = character ?? string.Empty,
                Ticks = ClearTicks,
                Splits = (int[])_splits.Clone(),
                Date = utcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture),
                Build = build ?? string.Empty,
                Course = TimeAttackRecord.CurrentCourse,
            };
        }

        /// <summary>保存した（newRecord は自己ベストを更新したか）。</summary>
        public void MarkSaved(bool newRecord)
        {
            Saved = true;
            NewRecord = newRecord;
        }
    }

    /// <summary>タイムアタックの挑戦を読める試合の実行（LocalMatchRunner。表示 TimeAttackHud・MatchHud・結果の画面が読む）。</summary>
    public interface ITimeAttackFeed
    {
        /// <summary>今の挑戦（タイムアタックでなければ null）。</summary>
        TimeAttackRun TimeAttack { get; }
    }
}
