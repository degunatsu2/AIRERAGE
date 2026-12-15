using System;
using System.Collections.Generic;
using Airerage.Core.Simulation;

namespace Airerage.Core.Match
{
    /// <summary>試合の後の称号（U-3。docs/23_quality_up_plan.md 6.14）。並びは渡す順（MatchAwards.Order）と同じではない。</summary>
    public enum MatchAward : byte
    {
        None = 0,

        /// <summary>いちばん活躍した人（威力の合計 + 撃破 × KoPoints + 得たコイン）。</summary>
        Mvp = 1,

        /// <summary>いちばん撃破した人。</summary>
        KoKing = 2,

        /// <summary>いちばんコインを得た人。</summary>
        CoinKing = 3,

        /// <summary>いちばんコインを確定した人。</summary>
        BankMaster = 4,

        /// <summary>いちばん威力を与えた人。</summary>
        HeavyHitter = 5,

        /// <summary>いちばん長いコンボを決めた人（MinimumCombo 以上）。</summary>
        ComboArtist = 6,

        /// <summary>いちばん速く動いた人。</summary>
        Speedster = 7,

        /// <summary>いちばんワイヤーをつないだ人。</summary>
        WireMaster = 8,

        /// <summary>いちばんジャストガードした人。</summary>
        IronWall = 9,

        /// <summary>いちばん撃破されなかった人（ほかの人より少ない。何かをした人だけ）。</summary>
        Survivor = 10,

        /// <summary>いちばん撃破された人（MinimumFalls 以上。笑える称号）。</summary>
        Skydiver = 11,
    }

    /// <summary>
    /// 試合の後の称号を決める（U-3。docs/23 6.14）。Splatoon 3 の表彰・大乱闘スマッシュブラザーズ DX のボーナス・Rocket League の MVP を参考に、
    /// 勝った人だけでなく、それぞれの人の見せ場が出るようにする。成績（PlayerStats）と状態（撃破の数）だけから決まるので、全員の画面で同じ。
    /// - 抜けた人（CombatState.HasLeft）は除く。称号を得られる人が 2 人より少なければ、だれにも出さない。
    /// - いちばんの値の人が全員（同点）に出す。全員が同じ値なら、だれにも出さない。値は最低の値（MinimumOf）以上のときだけ。
    /// - 1 人に MaxPerPlayer 個まで（Order の前から）。
    /// </summary>
    public static class MatchAwards
    {
        /// <summary>1 人に出す称号の数の上限【仮】。</summary>
        public const int MaxPerPlayer = 2;

        /// <summary>MVP の点数で、撃破 1 回の重さ【仮】。</summary>
        public const int KoPoints = 20;

        /// <summary>COMBO ARTIST に要るコンボの数【仮】。</summary>
        public const int MinimumCombo = 3;

        /// <summary>SKYDIVER に要る撃破された数【仮】。</summary>
        public const int MinimumFalls = 3;

        /// <summary>出す順（上ほど大事。1 人の上限に当たったら、後の称号はその人に出さない）。</summary>
        public static readonly MatchAward[] Order =
        {
            MatchAward.Mvp, MatchAward.KoKing, MatchAward.CoinKing, MatchAward.BankMaster, MatchAward.HeavyHitter, MatchAward.ComboArtist,
            MatchAward.Speedster, MatchAward.WireMaster, MatchAward.IronWall, MatchAward.Survivor, MatchAward.Skydiver,
        };

        /// <summary>MVP の点数（威力の合計 + 撃破 × KoPoints + 得たコイン）。</summary>
        public static long MvpScore(in PlayerStats stats, in CharacterState state)
        {
            return (long)stats.Damage + (long)KoPoints * state.Combat.Knockouts + stats.CoinsEarned;
        }

        /// <summary>称号の値（大きいほどよい。SURVIVOR は撃破された数を負にした値）。</summary>
        public static long ValueOf(MatchAward award, in PlayerStats stats, in CharacterState state)
        {
            switch (award)
            {
                case MatchAward.Mvp:
                    return MvpScore(stats, state);
                case MatchAward.KoKing:
                    return state.Combat.Knockouts;
                case MatchAward.CoinKing:
                    return stats.CoinsEarned;
                case MatchAward.BankMaster:
                    return stats.CoinsBanked;
                case MatchAward.HeavyHitter:
                    return stats.Damage;
                case MatchAward.ComboArtist:
                    return stats.MaxCombo;
                case MatchAward.Speedster:
                    return stats.TopSpeedCm;
                case MatchAward.WireMaster:
                    return stats.Wires;
                case MatchAward.IronWall:
                    return stats.JustGuards;
                case MatchAward.Survivor:
                    return -(long)state.Combat.Falls;
                case MatchAward.Skydiver:
                    return state.Combat.Falls;
                default:
                    return 0;
            }
        }

        /// <summary>称号を得るのに要る値（これより小さければ出さない）。</summary>
        public static long MinimumOf(MatchAward award)
        {
            switch (award)
            {
                case MatchAward.ComboArtist:
                    return MinimumCombo;
                case MatchAward.Skydiver:
                    return MinimumFalls;
                case MatchAward.Survivor:
                    return long.MinValue;
                default:
                    return 1;
            }
        }

        /// <summary>
        /// それぞれの人の称号（番号の順。1 人 MaxPerPlayer 個まで、Order の順）。stats と states は同じ人数・同じ番号の順。
        /// </summary>
        public static MatchAward[][] Decide(IReadOnlyList<PlayerStats> stats, IReadOnlyList<CharacterState> states)
        {
            if (stats == null)
            {
                throw new ArgumentNullException(nameof(stats));
            }
            if (states == null)
            {
                throw new ArgumentNullException(nameof(states));
            }
            int count = Math.Min(stats.Count, states.Count);
            var lists = new List<MatchAward>[count];
            for (int i = 0; i < count; i++)
            {
                lists[i] = new List<MatchAward>(MaxPerPlayer);
            }
            int eligible = 0;
            for (int i = 0; i < count; i++)
            {
                if (Eligible(states[i]))
                {
                    eligible++;
                }
            }
            if (eligible >= 2)
            {
                foreach (MatchAward award in Order)
                {
                    Give(award, stats, states, count, lists);
                }
            }
            var result = new MatchAward[count][];
            for (int i = 0; i < count; i++)
            {
                result[i] = lists[i].ToArray();
            }
            return result;
        }

        // 抜けた人は称号を得ない。
        private static bool Eligible(in CharacterState state)
        {
            return !state.Combat.HasLeft;
        }

        // SURVIVOR は、何かをした人（当てた・コインを得た・ワイヤーをつないだ）だけ（置いていかれた人に出さない）。
        private static bool Qualifies(MatchAward award, in PlayerStats stats, in CharacterState state)
        {
            if (!Eligible(state))
            {
                return false;
            }
            if (award == MatchAward.Survivor && stats.Hits + stats.CoinsEarned + stats.Wires == 0)
            {
                return false;
            }
            return ValueOf(award, stats, state) >= MinimumOf(award);
        }

        private static void Give(MatchAward award, IReadOnlyList<PlayerStats> stats, IReadOnlyList<CharacterState> states, int count,
            List<MatchAward>[] lists)
        {
            long best = long.MinValue;
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                if (Qualifies(award, stats[i], states[i]))
                {
                    long value = ValueOf(award, stats[i], states[i]);
                    if (!any || value > best)
                    {
                        best = value;
                        any = true;
                    }
                }
            }
            if (!any)
            {
                return;
            }
            // 全員（抜けた人を除く）が同じ値なら、差がないので出さない。
            bool someoneBelow = false;
            for (int i = 0; i < count; i++)
            {
                if (Eligible(states[i]) && ValueOf(award, stats[i], states[i]) < best)
                {
                    someoneBelow = true;
                    break;
                }
            }
            if (!someoneBelow)
            {
                return;
            }
            for (int i = 0; i < count; i++)
            {
                if (lists[i].Count < MaxPerPlayer && Qualifies(award, stats[i], states[i]) && ValueOf(award, stats[i], states[i]) == best)
                {
                    lists[i].Add(award);
                }
            }
        }
    }
}
