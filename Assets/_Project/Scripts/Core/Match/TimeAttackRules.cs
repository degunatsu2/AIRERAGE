using System.Collections.Generic;
using Airerage.Core.Economy;

namespace Airerage.Core.Match
{
    /// <summary>
    /// タイムアタック（M-4。docs/23 T10-8。MatchRules.Game が TimeAttack）の決まり。1 人用。
    /// - ステージのふつうの出現地点（CoinSpawnKind.Regular）に、試合の始まりに 1 枚ずつ出る。拾った地点には出直さない（FieldCoinRules）。
    /// - 全部の地点のコインを拾ったティックがクリア（MatchState.ClearTick）。MatchRules.TimeAttackEndDelayTicks の後に試合が終わる。
    ///   落としたコイン・技で出たコインは数えない（地点のコインだけ）。撃破されたら、いつもどおり復帰を待つ（その間も時間は進む）。
    /// - クリアの時間は、試合が始まった（GO の）ティックからクリアのティックまで。読み込みの時間は入らない（ティックで数える）ので、
    ///   PC が違っても同じ入力なら同じ時間になる（記録とランキングで比べられる）。
    /// SimWorld が、コインの増減が全部済んだ後に呼ぶ。状態を読むだけの関数は、表示（TimeAttackHud）にも使う。
    /// </summary>
    public static class TimeAttackRules
    {
        /// <summary>拾った地点に付ける「もう出ない」印（FieldCoinRules と同じ値）。</summary>
        public const int Collected = int.MaxValue;

        /// <summary>集めるコインの地点の数（ふつうの出現地点の数）。</summary>
        public static int TotalSpots(IReadOnlyList<CoinSpawnPoint> spawns)
        {
            int total = 0;
            if (spawns != null)
            {
                foreach (CoinSpawnPoint spawn in spawns)
                {
                    total += spawn.Kind == CoinSpawnKind.Regular ? 1 : 0;
                }
            }
            return total;
        }

        /// <summary>集めるコインの枚数の合計（ふつうの出現地点の価値の合計。表示用）。</summary>
        public static int TotalValue(IReadOnlyList<CoinSpawnPoint> spawns)
        {
            int total = 0;
            if (spawns != null)
            {
                foreach (CoinSpawnPoint spawn in spawns)
                {
                    total += spawn.Kind == CoinSpawnKind.Regular ? spawn.Value : 0;
                }
            }
            return total;
        }

        /// <summary>地点 point のコインを、もう拾ったか。</summary>
        public static bool IsCollected(CoinField field, int point)
        {
            return field.SpawnReadyTick(point) == Collected;
        }

        /// <summary>拾った地点の数。</summary>
        public static int CollectedSpots(CoinField field, IReadOnlyList<CoinSpawnPoint> spawns)
        {
            int count = 0;
            if (spawns != null)
            {
                for (int i = 0; i < spawns.Count; i++)
                {
                    count += spawns[i].Kind == CoinSpawnKind.Regular && IsCollected(field, i) ? 1 : 0;
                }
            }
            return count;
        }

        /// <summary>
        /// ティック tick（それまでに進めたティック数）までの時間（ティック）: クリアしていればクリアの時間、まだならカウントダウンの後から今まで
        /// （カウントダウン中は 0）。
        /// </summary>
        public static int ElapsedTicks(MatchRules rules, in MatchState match, int tick)
        {
            int end = match.ClearTick >= 0 ? match.ClearTick : tick;
            return end > rules.CountdownTicks ? end - rules.CountdownTicks : 0;
        }

        /// <summary>
        /// ティックの終わりに呼ぶ（tick は進めた後のティック。playing は試合中か）。全部の地点のコインを拾ったら、クリアにして試合を終わらせる。
        /// 勝者は 0 番（1 人用）。
        /// </summary>
        public static void Step(ref MatchState match, CoinField field, IReadOnlyList<CoinSpawnPoint> spawns, MatchRules rules, int tick,
            bool playing)
        {
            if (!rules.IsTimeAttack || !playing || match.HasEnded || match.ClearTick >= 0)
            {
                return;
            }
            int total = TotalSpots(spawns);
            if (total == 0 || CollectedSpots(field, spawns) < total)
            {
                return;
            }
            match.ClearTick = tick;
            match.Winner = 0;
            match.EndTick = tick + rules.TimeAttackEndDelayTicks;
        }
    }
}
