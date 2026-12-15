using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Core.Tests.Support;
using NUnit.Framework;

namespace Airerage.Core.Tests.Match
{
    /// <summary>
    /// タイムアタック（M-4。docs/23_quality_up_plan.md 6.8）: ステージの地点のコインは 1 回だけ出て、全部拾ったらクリア。
    /// クリアの時間はティックで数え、同じ入力なら同じ時間になる。コインの試合（ふつうのルール）は今までどおり。
    /// </summary>
    public class TimeAttackRulesTests
    {
        private const float GroundY = 0.91f;

        private static CoinSpawnPoint[] Row(int count)
        {
            var spawns = new CoinSpawnPoint[count];
            for (int i = 0; i < count; i++)
            {
                spawns[i] = new CoinSpawnPoint(new Vector2(10f + i * 3f, 1f), i % 2 == 0 ? 1 : 5);
            }
            return spawns;
        }

        private static MatchRules TimeAttack(int countdown = 30)
        {
            return new MatchRules
            {
                Game = MatchGame.TimeAttack,
                CountdownTicks = countdown,
                DurationTicks = 0,
                CoinSpawnIntervalTicks = 60,
            };
        }

        private static SimWorld World(MatchRules rules, CoinSpawnPoint[] spawns)
        {
            var world = new SimWorld(TestArenas.Ground(), null, null, rules, spawns);
            world.AddCharacter(new CharacterConfig(), new Vector3(-20f, GroundY, 0f));
            return world;
        }

        private static void Step(SimWorld world, int ticks)
        {
            var inputs = new PlayerInput[world.CharacterCount];
            for (int i = 0; i < ticks; i++)
            {
                world.Step(inputs);
            }
        }

        private static void PickAt(SimWorld world, CoinSpawnPoint coin, int waitBefore = 10)
        {
            Step(world, waitBefore);
            CharacterState state = world.GetState(0);
            state.Position = new Vector3(coin.Position.X, GroundY, 0f);
            state.Velocity = Vector3.Zero;
            world.SetState(0, state);
            Step(world, 1);
        }

        private static int FieldCoinsFromSpots(SimWorld world)
        {
            int count = 0;
            foreach (FieldCoin coin in world.Coins.Field.Coins)
            {
                count += coin.Source >= 0 ? 1 : 0;
            }
            return count;
        }

        [Test]
        public void CoinsSpawnOnceAtTheStart_AndDoNotRespawnAfterPickup()
        {
            CoinSpawnPoint[] spawns = Row(3);
            SimWorld world = World(TimeAttack(), spawns);
            Step(world, world.Rules.CountdownTicks + 1);
            Assert.That(FieldCoinsFromSpots(world), Is.EqualTo(3), "始まったら全部の地点に出る");

            PickAt(world, spawns[0]);
            Assert.That(TimeAttackRules.IsCollected(world.Coins.Field, 0), Is.True);
            Assert.That(TimeAttackRules.CollectedSpots(world.Coins.Field, spawns), Is.EqualTo(1));
            Step(world, world.Rules.CoinSpawnIntervalTicks * 3);
            Assert.That(FieldCoinsFromSpots(world), Is.EqualTo(2), "拾った地点にまた出た");
            Assert.That(world.Match.HasEnded, Is.False);
        }

        [Test]
        public void CollectingEveryCoin_ClearsAndEndsAfterTheDelay()
        {
            CoinSpawnPoint[] spawns = Row(4);
            SimWorld world = World(TimeAttack(), spawns);
            Step(world, world.Rules.CountdownTicks);
            Assert.That(TimeAttackRules.ElapsedTicks(world.Rules, world.Match, world.Tick), Is.EqualTo(0), "カウントダウン中は 0");
            for (int i = 0; i < spawns.Length; i++)
            {
                PickAt(world, spawns[i], 20);
                if (i < spawns.Length - 1)
                {
                    Assert.That(world.Match.ClearTick, Is.EqualTo(-1), $"{i + 1} 枚目でクリアになった");
                }
            }
            int clear = world.Match.ClearTick;
            Assert.That(clear, Is.EqualTo(world.Tick), "最後のコインを拾ったティックがクリア");
            Assert.That(world.Match.Winner, Is.EqualTo(0));
            Assert.That(world.Match.EndTick, Is.EqualTo(clear + world.Rules.TimeAttackEndDelayTicks));
            int elapsed = TimeAttackRules.ElapsedTicks(world.Rules, world.Match, world.Tick);
            Assert.That(elapsed, Is.EqualTo(clear - world.Rules.CountdownTicks));
            Assert.That(elapsed, Is.EqualTo(4 * 21), "前提: 21 ティックごとに 1 枚");

            Step(world, 30);
            Assert.That(TimeAttackRules.ElapsedTicks(world.Rules, world.Match, world.Tick), Is.EqualTo(elapsed), "クリアの後も時間が進む");
            Assert.That(world.Phase, Is.EqualTo(MatchPhase.Playing), "終わるまでの余韻がない");
            Step(world, world.Rules.TimeAttackEndDelayTicks);
            Assert.That(world.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(world.Match.ClearTick, Is.EqualTo(clear), "クリアのティックが変わった");
        }

        [Test]
        public void TotalsCountOnlyRegularSpots()
        {
            var spawns = new[]
            {
                new CoinSpawnPoint(new Vector2(0f, 1f), 1),
                new CoinSpawnPoint(new Vector2(3f, 1f), 100, CoinSpawnKind.Jackpot),
                new CoinSpawnPoint(new Vector2(6f, 1f), 5),
            };
            Assert.That(TimeAttackRules.TotalSpots(spawns), Is.EqualTo(2));
            Assert.That(TimeAttackRules.TotalValue(spawns), Is.EqualTo(6));
            Assert.That(TimeAttackRules.TotalSpots(null), Is.EqualTo(0));
        }

        [Test]
        public void AStageWithoutCoins_NeverClears()
        {
            SimWorld world = World(TimeAttack(0), new CoinSpawnPoint[0]);
            Step(world, 120);
            Assert.That(world.Match.ClearTick, Is.EqualTo(-1));
            Assert.That(world.Match.HasEnded, Is.False);
        }

        [Test]
        public void SameInputs_GiveTheSameClearTimeAndChecksum()
        {
            CoinSpawnPoint[] spawns = Row(3);
            SimWorld a = World(TimeAttack(), spawns);
            SimWorld b = World(TimeAttack(), spawns);
            foreach (SimWorld world in new[] { a, b })
            {
                Step(world, world.Rules.CountdownTicks);
                foreach (CoinSpawnPoint coin in spawns)
                {
                    PickAt(world, coin, 17);
                }
                Step(world, 5);
            }
            Assert.That(a.Match.ClearTick, Is.GreaterThan(0));
            Assert.That(b.Match, Is.EqualTo(a.Match));
            Assert.That(b.Checksum(), Is.EqualTo(a.Checksum()));
        }

        [Test]
        public void CoinMatches_StillRespawnCoins_AndNeverClear()
        {
            CoinSpawnPoint[] spawns = Row(2);
            MatchRules rules = TimeAttack();
            rules.Game = MatchGame.Coins;
            SimWorld world = World(rules, spawns);
            Step(world, rules.CountdownTicks + 1);
            PickAt(world, spawns[0]);
            PickAt(world, spawns[1]);
            Assert.That(world.Match.ClearTick, Is.EqualTo(-1), "コインの試合でクリアになった");
            // コインから離れて待つ（立ったままだと出たコインをすぐ拾う）。
            CharacterState state = world.GetState(0);
            state.Position = new Vector3(-20f, GroundY, 0f);
            world.SetState(0, state);
            Step(world, rules.CoinSpawnIntervalTicks + 2);
            Assert.That(FieldCoinsFromSpots(world), Is.EqualTo(2), "コインの試合で出直さない");
        }

        [Test]
        public void SnapshotRestore_KeepsTheClearTick()
        {
            CoinSpawnPoint[] spawns = Row(2);
            SimWorld world = World(TimeAttack(), spawns);
            Step(world, world.Rules.CountdownTicks);
            PickAt(world, spawns[0]);
            var before = new WorldSnapshot();
            world.SaveTo(before);
            PickAt(world, spawns[1]);
            int clear = world.Match.ClearTick;
            Assert.That(clear, Is.GreaterThan(0));
            world.LoadFrom(before);
            Assert.That(world.Match.ClearTick, Is.EqualTo(-1), "巻き戻してもクリアのまま");
            Assert.That(TimeAttackRules.CollectedSpots(world.Coins.Field, spawns), Is.EqualTo(1), "巻き戻しで拾った地点の印が戻らない");
            PickAt(world, spawns[1]);
            Assert.That(world.Match.ClearTick, Is.EqualTo(clear), "やり直したらクリアのティックが変わった");
        }
    }
}
