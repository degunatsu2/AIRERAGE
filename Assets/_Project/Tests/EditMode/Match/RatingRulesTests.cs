using System;
using Airerage.Core.Match;
using NUnit.Framework;

namespace Airerage.Core.Tests.Match
{
    /// <summary>ランク戦のレート・段位・シーズンの決まり（O-3。docs/23 6.25）。</summary>
    public sealed class RatingRulesTests
    {
        private static int[] Same(int value, int count)
        {
            var values = new int[count];
            for (int i = 0; i < count; i++)
            {
                values[i] = value;
            }
            return values;
        }

        [Test]
        public void EqualPlayers_WinnerGainsHalfOfK_LoserLosesTheSame()
        {
            int[] deltas = RatingRules.Deltas(Same(1000, 2), Same(RatingRules.PlacementMatches, 2), new[] { 1, 2 });
            Assert.That(deltas, Is.EqualTo(new[] { RatingRules.K / 2, -RatingRules.K / 2 }));
        }

        [Test]
        public void FirstMatches_MoveFaster()
        {
            int[] deltas = RatingRules.Deltas(Same(1000, 2), new[] { RatingRules.PlacementMatches - 1, RatingRules.PlacementMatches }, new[] { 1, 2 });
            Assert.That(deltas, Is.EqualTo(new[] { RatingRules.PlacementK / 2, -RatingRules.K / 2 }));
        }

        [Test]
        public void FourEqualPlayers_AreOrderedAndSumToZero()
        {
            int[] deltas = RatingRules.Deltas(Same(1000, 4), Same(20, 4), new[] { 1, 2, 3, 4 });
            Assert.That(deltas[0], Is.EqualTo(20));
            Assert.That(deltas[1], Is.GreaterThan(0));
            Assert.That(deltas[2], Is.LessThan(0));
            Assert.That(deltas[3], Is.EqualTo(-20));
            Assert.That(deltas[0] + deltas[1] + deltas[2] + deltas[3], Is.EqualTo(0));
        }

        [Test]
        public void Upset_MovesMore_ThanTheExpectedWin()
        {
            int[] upset = RatingRules.Deltas(new[] { 900, 1300 }, Same(20, 2), new[] { 1, 2 });
            int[] expected = RatingRules.Deltas(new[] { 900, 1300 }, Same(20, 2), new[] { 2, 1 });
            Assert.That(upset[0], Is.GreaterThan(30));
            Assert.That(upset[1], Is.LessThan(-30));
            Assert.That(expected[1], Is.InRange(1, 10));
            Assert.That(expected[0], Is.InRange(-10, -1));
        }

        [Test]
        public void HugeGap_StillMovesByOne()
        {
            int[] deltas = RatingRules.Deltas(new[] { 3000, 300 }, Same(20, 2), new[] { 1, 2 });
            Assert.That(deltas, Is.EqualTo(new[] { 1, -1 }));
        }

        [Test]
        public void Tie_BetweenEqualPlayers_DoesNotMove()
        {
            Assert.That(RatingRules.Deltas(Same(1000, 3), Same(20, 3), Same(1, 3)), Is.EqualTo(new[] { 0, 0, 0 }));
        }

        [Test]
        public void OnePlayer_DoesNotMove_AndSizesMustMatch()
        {
            Assert.That(RatingRules.Deltas(new[] { 1000 }, new[] { 0 }, new[] { 1 }), Is.EqualTo(new[] { 0 }));
            Assert.Throws<ArgumentException>(() => RatingRules.Deltas(new[] { 1000, 1000 }, new[] { 0 }, new[] { 1, 2 }));
        }

        [Test]
        public void Rating_StaysInRange()
        {
            int[] deltas = RatingRules.Deltas(new[] { RatingRules.Max, RatingRules.Max }, Same(0, 2), new[] { 1, 2 });
            Assert.That(deltas[0], Is.EqualTo(0));
            deltas = RatingRules.Deltas(new[] { RatingRules.Min, RatingRules.Min }, Same(0, 2), new[] { 1, 2 });
            Assert.That(deltas[1], Is.EqualTo(0));
        }

        [TestCase(100, RankTier.Bronze, 3)]
        [TestCase(799, RankTier.Bronze, 3)]
        [TestCase(800, RankTier.Bronze, 2)]
        [TestCase(850, RankTier.Bronze, 1)]
        [TestCase(899, RankTier.Bronze, 1)]
        [TestCase(900, RankTier.Silver, 3)]
        [TestCase(1000, RankTier.Silver, 1)]
        [TestCase(1050, RankTier.Gold, 3)]
        [TestCase(1200, RankTier.Platinum, 3)]
        [TestCase(1350, RankTier.Diamond, 3)]
        [TestCase(1499, RankTier.Diamond, 1)]
        [TestCase(1500, RankTier.Master, 0)]
        [TestCase(4000, RankTier.Master, 0)]
        public void StepOf_Ladder(int rating, RankTier tier, int division)
        {
            RankStep step = RatingRules.StepOf(rating);
            Assert.That(step.Tier, Is.EqualTo(tier));
            Assert.That(step.Division, Is.EqualTo(division));
        }

        [Test]
        public void Steps_OnlyGoUp_AndNextStepIsExactlyTheNextOne()
        {
            int order = -1;
            for (int rating = RatingRules.Min; rating < 1600; rating++)
            {
                RankStep step = RatingRules.StepOf(rating);
                Assert.That(step.Order, Is.GreaterThanOrEqualTo(order), $"レート {rating}");
                order = step.Order;
                int next = RatingRules.NextStepAt(rating);
                if (step.Tier == RankTier.Master)
                {
                    Assert.That(next, Is.EqualTo(-1));
                    continue;
                }
                Assert.That(next, Is.GreaterThan(rating), $"レート {rating}");
                Assert.That(RatingRules.StepOf(next).Order, Is.EqualTo(step.Order + 1), $"レート {rating} の次 {next}");
                Assert.That(RatingRules.StepOf(next - 1), Is.EqualTo(step), $"レート {rating} の次 {next}");
                Assert.That(RatingRules.StepProgress(rating), Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Seasons_AreThreeMonths()
        {
            Assert.That(RatingRules.SeasonOf(new DateTime(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc)), Is.EqualTo(1));
            Assert.That(RatingRules.SeasonOf(RatingRules.FirstSeasonEnd.AddSeconds(-1)), Is.EqualTo(1));
            Assert.That(RatingRules.SeasonOf(RatingRules.FirstSeasonEnd), Is.EqualTo(2));
            Assert.That(RatingRules.SeasonOf(new DateTime(2027, 6, 30, 23, 59, 0, DateTimeKind.Utc)), Is.EqualTo(2));
            Assert.That(RatingRules.SeasonOf(new DateTime(2027, 7, 1, 0, 0, 0, DateTimeKind.Utc)), Is.EqualTo(3));
            Assert.That(RatingRules.SeasonOf(new DateTime(2028, 1, 1, 0, 0, 0, DateTimeKind.Utc)), Is.EqualTo(5));
            for (int season = 1; season < 8; season++)
            {
                Assert.That(RatingRules.SeasonOf(RatingRules.SeasonEnd(season)), Is.EqualTo(season + 1));
                Assert.That(RatingRules.SeasonOf(RatingRules.SeasonEnd(season).AddSeconds(-1)), Is.EqualTo(season));
            }
        }

        [Test]
        public void SoftReset_HalvesTheDistance()
        {
            Assert.That(RatingRules.SoftReset(1400), Is.EqualTo(1200));
            Assert.That(RatingRules.SoftReset(800), Is.EqualTo(900));
            Assert.That(RatingRules.SoftReset(1000), Is.EqualTo(1000));
        }
    }
}
