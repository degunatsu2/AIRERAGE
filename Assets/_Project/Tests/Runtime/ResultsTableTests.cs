using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using NUnit.Framework;

namespace Airerage.Runtime.Tests
{
    /// <summary>結果の画面の 2 ページ目（データの表。docs/23 6.30）の値と、いちばんよい数字の決め方。</summary>
    public class ResultsTableTests
    {
        private static readonly bool[] Everyone = { true, true, true };

        [Test]
        public void HighestValue_IsBest_AndTiesAreAllBest()
        {
            Assert.That(ResultsTable.TryGetBest(ResultRow.Damage, new long[] { 120, 300, 300 }, Everyone, out long best), Is.True);
            Assert.That(best, Is.EqualTo(300));
        }

        [TestCase(ResultRow.Falls)]
        [TestCase(ResultRow.DamageTaken)]
        public void LowestValue_IsBest_ForWhatHappensToYou(ResultRow row)
        {
            Assert.That(ResultsTable.LowestIsBest(row), Is.True);
            Assert.That(ResultsTable.TryGetBest(row, new long[] { 3, 0, 2 }, Everyone, out long best), Is.True, "0 もいちばんになれる");
            Assert.That(best, Is.EqualTo(0));
        }

        [Test]
        public void NoBest_WhenEveryoneIsLevel_OrAlone()
        {
            Assert.That(ResultsTable.TryGetBest(ResultRow.Knockouts, new long[] { 0, 0, 0 }, Everyone, out _), Is.False);
            Assert.That(ResultsTable.TryGetBest(ResultRow.Falls, new long[] { 2, 2, 2 }, Everyone, out _), Is.False);
            Assert.That(ResultsTable.TryGetBest(ResultRow.Damage, new long[] { 50 }, new[] { true }, out _), Is.False, "1 人では比べない");
        }

        [Test]
        public void ThoseWhoLeft_AreNotCompared()
        {
            Assert.That(ResultsTable.TryGetBest(ResultRow.DamageTaken, new long[] { 10, 40, 90 }, new[] { false, true, true }, out long best), Is.True);
            Assert.That(best, Is.EqualTo(40), "途中で抜けた人の受けた威力は少なくて当たり前なので比べない");
        }

        [Test]
        public void EveryRow_HasANameANoteAndAValue()
        {
            var stats = new PlayerStats { TopSpeedCm = 3126, Damage = 1240, DamageTaken = 80, Assists = 2, CoinsEarned = 210 };
            var state = new CharacterState();
            state.Coins.Banked = 1234;
            state.Mission.Points = 3;
            int group = 0;
            foreach (ResultRow row in ResultsTable.Rows)
            {
                Assert.That(ResultsTable.NameOf(row, false), Is.Not.Empty, row.ToString());
                Assert.That(ResultsTable.NoteOf(row, false), Is.Not.Empty, row.ToString());
                Assert.That(ResultsTable.GroupOf(row), Is.InRange(group, group + 1), "まとまりは上から順に続く");
                group = ResultsTable.GroupOf(row);
            }
            Assert.That(ResultsTable.Format(ResultRow.TopSpeed, ResultsTable.ValueOf(ResultRow.TopSpeed, stats, state, false)), Is.EqualTo("31.3"));
            Assert.That(ResultsTable.Format(ResultRow.Score, ResultsTable.ValueOf(ResultRow.Score, stats, state, false)), Is.EqualTo("1,234"));
            Assert.That(ResultsTable.ValueOf(ResultRow.Score, stats, state, true), Is.EqualTo(3), "ミッションサバイバルはミッションのポイント");
            Assert.That(ResultsTable.ValueOf(ResultRow.Assists, stats, state, false), Is.EqualTo(2));
            Assert.That(ResultsTable.ValueOf(ResultRow.DamageTaken, stats, state, false), Is.EqualTo(80));
        }
    }
}
