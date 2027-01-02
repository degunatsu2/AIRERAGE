using System;
using System.Collections.Generic;

namespace Airerage.Core.Match
{
    /// <summary>ランク戦の段位（低い順）。</summary>
    public enum RankTier
    {
        Bronze = 0,
        Silver = 1,
        Gold = 2,
        Platinum = 3,
        Diamond = 4,
        Master = 5,
    }

    /// <summary>レートを段位と段（III → II → I）で表したもの。</summary>
    public readonly struct RankStep : IEquatable<RankStep>
    {
        public readonly RankTier Tier;

        /// <summary>段（3 がいちばん下、1 がいちばん上。Master は段がないので 0）。</summary>
        public readonly int Division;

        public RankStep(RankTier tier, int division)
        {
            Tier = tier;
            Division = division;
        }

        /// <summary>低い順の通し番号（段が上がったか下がったかを比べる）。</summary>
        public int Order => (int)Tier * 3 + (Tier == RankTier.Master ? 0 : 3 - Division);

        public bool Equals(RankStep other)
        {
            return Tier == other.Tier && Division == other.Division;
        }

        public override bool Equals(object obj)
        {
            return obj is RankStep other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Order;
        }
    }

    /// <summary>
    /// ランク戦（O-3。docs/23_quality_up_plan.md 6.25）のレート・段位・シーズンの決まり。値はすべて【仮】。試合のシミュレーションには使わない
    /// （試合が終わった後に、順位と始めのレートから計算する。どの PC で計算しても同じ値）。
    /// - レートは Elo。3 人以上の試合は「自分より下の人には勝ち、上の人には負け」の 1 対 1 の組に分けて、その平均で動かす（多人数の Elo の
    ///   よくある形）。1 試合で動くのは、勝ち負けの差が最大でも K まで。強い相手に勝つほど多く上がり、弱い相手に負けるほど多く下がる。
    /// - 始めの 10 試合は K を大きくして、早く本来の強さの所へ動かす。
    /// - シーズンは 3 か月。替わったらレートを初めの値へ半分だけ寄せる（やり直しの機会と、積み上げた分の両方を残す）。
    /// </summary>
    public static class RatingRules
    {
        /// <summary>始めのレート。</summary>
        public const int Initial = 1000;

        /// <summary>レートの下と上の限り（下がり続けて抜け出せない・書き換えた値を出さない）。</summary>
        public const int Min = 100;
        public const int Max = 4000;

        /// <summary>1 試合で動くいちばん大きい量（ふだん・始めの PlacementMatches 試合）。</summary>
        public const int K = 40;
        public const int PlacementK = 64;

        /// <summary>K を大きくする始めの試合の数。</summary>
        public const int PlacementMatches = 10;

        /// <summary>このレートの差があると、上の人の勝つ見込みが 10 倍（Elo の決まり）。</summary>
        public const double Scale = 400.0;

        /// <summary>段位 1 つの幅と、段 1 つの幅、いちばん下の段位の次（SILVER）の始まり。</summary>
        public const int TierWidth = 150;
        public const int DivisionWidth = 50;
        public const int SilverFloor = 900;

        /// <summary>シーズン 1 の終わり（シーズン 2 の始まり。UTC）。ここから 3 か月ごと（.lb の ResetConfig と同じにすること）。</summary>
        public static readonly DateTime FirstSeasonEnd = new DateTime(2027, 4, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>シーズンの長さ（月）。</summary>
        public const int SeasonMonths = 3;

        /// <summary>レートを限りの中に収める。</summary>
        public static int Clamp(int rating)
        {
            return Math.Max(Min, Math.Min(Max, rating));
        }

        /// <summary>レート mine の人が rival の人より上になる見込み（0〜1）。</summary>
        public static double Expected(int mine, int rival)
        {
            return 1.0 / (1.0 + Math.Pow(10.0, (rival - mine) / Scale));
        }

        /// <summary>
        /// 1 試合の全員のレートの増減。ratings は始めのレート、matches はそのシーズンの試合の数、places は順位（1 から。同じ順位は引き分け）。
        /// 1 人以下なら動かない。勝った人（だれにも負けていない人）は少なくとも 1 上がり、いちばん下の人は少なくとも 1 下がる。
        /// </summary>
        public static int[] Deltas(IReadOnlyList<int> ratings, IReadOnlyList<int> matches, IReadOnlyList<int> places)
        {
            if (ratings == null || matches == null || places == null)
            {
                throw new ArgumentNullException(ratings == null ? nameof(ratings) : matches == null ? nameof(matches) : nameof(places));
            }
            int count = ratings.Count;
            if (matches.Count != count || places.Count != count)
            {
                throw new ArgumentException($"人数が合いません（レート {count}、試合の数 {matches.Count}、順位 {places.Count}）", nameof(places));
            }
            var deltas = new int[count];
            if (count < 2)
            {
                return deltas;
            }
            for (int i = 0; i < count; i++)
            {
                double sum = 0.0;
                bool beatSomeone = false;
                bool lostToSomeone = false;
                for (int j = 0; j < count; j++)
                {
                    if (i == j)
                    {
                        continue;
                    }
                    double score = places[i] < places[j] ? 1.0 : places[i] > places[j] ? 0.0 : 0.5;
                    beatSomeone |= score > 0.5;
                    lostToSomeone |= score < 0.5;
                    sum += score - Expected(Clamp(ratings[i]), Clamp(ratings[j]));
                }
                int k = matches[i] < PlacementMatches ? PlacementK : K;
                int delta = (int)Math.Round(k * sum / (count - 1), MidpointRounding.AwayFromZero);
                if (beatSomeone && !lostToSomeone)
                {
                    delta = Math.Max(1, delta);
                }
                else if (lostToSomeone && !beatSomeone)
                {
                    delta = Math.Min(-1, delta);
                }
                deltas[i] = Clamp(ratings[i] + delta) - ratings[i];
            }
            return deltas;
        }

        /// <summary>レートの段位と段。</summary>
        public static RankStep StepOf(int rating)
        {
            if (rating < SilverFloor)
            {
                // BRONZE は 900 より下のすべて（III は 800 より下、II は 850 より下）。
                return new RankStep(RankTier.Bronze, rating < SilverFloor - DivisionWidth * 2 ? 3 : rating < SilverFloor - DivisionWidth ? 2 : 1);
            }
            int above = rating - SilverFloor;
            int tier = 1 + above / TierWidth;
            if (tier >= (int)RankTier.Master)
            {
                return new RankStep(RankTier.Master, 0);
            }
            return new RankStep((RankTier)tier, 3 - above % TierWidth / DivisionWidth);
        }

        /// <summary>次の段に上がるレート（MASTER は -1）。</summary>
        public static int NextStepAt(int rating)
        {
            RankStep step = StepOf(rating);
            if (step.Tier == RankTier.Master)
            {
                return -1;
            }
            if (rating < SilverFloor - DivisionWidth * 2)
            {
                return SilverFloor - DivisionWidth * 2;
            }
            // 負にならないように、BRONZE II・I も SILVER の始まりから 50 ずつ数える。
            int offset = rating - (SilverFloor - DivisionWidth * 2);
            return SilverFloor - DivisionWidth * 2 + (offset / DivisionWidth + 1) * DivisionWidth;
        }

        /// <summary>今の段の中の進み具合（0〜1。MASTER は 1、BRONZE III は 700 からを数える）。</summary>
        public static float StepProgress(int rating)
        {
            int next = NextStepAt(rating);
            if (next < 0)
            {
                return 1f;
            }
            int width = rating < SilverFloor - DivisionWidth * 2 ? DivisionWidth * 2 : DivisionWidth;
            return Math.Max(0f, Math.Min(1f, 1f - (next - rating) / (float)width));
        }

        /// <summary>日時（UTC）のシーズンの番号（1 から。始まる前も 1）。</summary>
        public static int SeasonOf(DateTime utc)
        {
            if (utc < FirstSeasonEnd)
            {
                return 1;
            }
            int months = (utc.Year - FirstSeasonEnd.Year) * 12 + utc.Month - FirstSeasonEnd.Month;
            return 2 + months / SeasonMonths;
        }

        /// <summary>シーズン season の終わり（UTC。次のシーズンの始まり）。</summary>
        public static DateTime SeasonEnd(int season)
        {
            return FirstSeasonEnd.AddMonths((Math.Max(1, season) - 1) * SeasonMonths);
        }

        /// <summary>シーズンが替わったときのレート（初めの値との差を半分にする）。</summary>
        public static int SoftReset(int rating)
        {
            return Clamp(Initial + (rating - Initial) / 2);
        }
    }
}
