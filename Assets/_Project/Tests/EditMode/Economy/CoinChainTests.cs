using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Items;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Core.Tests.Support;
using NUnit.Framework;

namespace Airerage.Core.Tests.Economy
{
    /// <summary>
    /// コインの連鎖（S-3。docs/23_quality_up_plan.md 6.6）: 3 秒以内に続けてステージのコインを拾うと連鎖の数が増え、続いている間に拠点へ
    /// 着くと、連鎖の数だけのボーナスを一緒に確定する（ユーザーの決定、2026-12-22）。ボーナスも台帳の取引（ChainBonus）で、総量が合う。あわせて、金庫の鍵（アイテム）のボーナスが台帳に断られていた不具合の確認。
    /// </summary>
    public class CoinChainTests
    {
        private const float GroundY = 0.91f;

        // 地面の上に 1 枚のコインを 2m おきに並べる（ほかの人は触れない遠さ）。
        private static CoinSpawnPoint[] Row(int count)
        {
            var spawns = new CoinSpawnPoint[count];
            for (int i = 0; i < count; i++)
            {
                spawns[i] = new CoinSpawnPoint(new Vector2(10f + i * 2f, 1f), 1);
            }
            return spawns;
        }

        private static MatchRules Rules(bool chain = true)
        {
            // 拾った地点にはしばらく出ない（同じ地点のコインを拾い直さない）。
            return new MatchRules { CountdownTicks = 0, DurationTicks = 0, CoinSpawnIntervalTicks = 6000, BankMoveIntervalTicks = 60000, CoinChain = chain };
        }

        private static SimWorld World(MatchRules rules, CoinSpawnPoint[] spawns)
        {
            var world = new SimWorld(TestArenas.Ground(), null, null, rules, spawns, new[] { new BankSpot(Bank, isFirst: true) });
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

        // 0 番の人をコインの所へ動かして、1 ティック進める（拾う）。
        private static void PickAt(SimWorld world, CoinSpawnPoint coin, int waitBefore = 10)
        {
            Step(world, waitBefore);
            CharacterState state = world.GetState(0);
            state.Position = new Vector3(coin.Position.X, GroundY, 0f);
            state.Velocity = Vector3.Zero;
            world.SetState(0, state);
            Step(world, 1);
        }

        private static void AssertConserved(SimWorld world)
        {
            var states = new List<CharacterState>();
            for (int i = 0; i < world.CharacterCount; i++)
            {
                states.Add(world.GetState(i));
            }
            CoinTotals totals = world.Coins.Totals(states);
            Assert.That(totals.IsConserved, Is.True, totals.ToString());
        }

        private static readonly Vector2 Bank = new Vector2(-10f, 1.5f);

        // 0 番の人を拠点へ動かして、1 ティック進める。
        private static void GoToBank(SimWorld world, int waitBefore = 10)
        {
            Step(world, waitBefore);
            CharacterState state = world.GetState(0);
            state.Position = new Vector3(Bank.X, GroundY, 0f);
            state.Velocity = Vector3.Zero;
            world.SetState(0, state);
            Step(world, 1);
        }

        [Test]
        public void PickingUpCoinsInARow_OnlyCounts_AndTheBankPaysOneCoinPerChain()
        {
            CoinSpawnPoint[] spawns = Row(8);
            SimWorld world = World(Rules(), spawns);
            Step(world, 1);
            for (int i = 0; i < spawns.Length; i++)
            {
                PickAt(world, spawns[i]);
                Assert.That(world.GetState(0).CoinChain, Is.EqualTo(i + 1), $"{i + 1} 枚目で連鎖の数が合わない");
                Assert.That(world.GetState(0).Coins.Held, Is.EqualTo(i + 1), $"{i + 1} 枚目を拾っただけでボーナスが付いた");
            }
            Assert.That(FieldCoinRules.ChainBonusOf(world.GetState(0), world.Rules, world.Tick), Is.EqualTo(8));

            GoToBank(world);
            Assert.That(world.GetState(0).Coins.Banked, Is.EqualTo(8 + 8), "8 CHAIN のボーナスが 8 枚でない");
            Assert.That(world.GetState(0).Coins.Held, Is.EqualTo(0));
            Assert.That(world.GetState(0).CoinChain, Is.EqualTo(0), "受け取っても連鎖が残っている");
            Assert.That(world.GetStats(0).ChainCoins, Is.EqualTo(8));
            Assert.That(world.GetStats(0).CoinsEarned, Is.EqualTo(16));
            Assert.That(world.Coins.RejectedCount, Is.EqualTo(0), world.Coins.LastRejection);
            AssertConserved(world);

            // 拠点の中にいても、もう一度は受け取れない。
            Step(world, 30);
            Assert.That(world.GetState(0).Coins.Banked, Is.EqualTo(16));
        }

        [Test]
        public void AChainThatRunsOutBeforeTheBank_PaysNothing()
        {
            CoinSpawnPoint[] spawns = Row(3);
            SimWorld world = World(Rules(), spawns);
            Step(world, 1);
            foreach (CoinSpawnPoint coin in spawns)
            {
                PickAt(world, coin);
            }
            GoToBank(world, world.Rules.CoinChainWindowTicks + 5);
            Assert.That(world.GetState(0).Coins.Banked, Is.EqualTo(3), "切れた連鎖のボーナスが付いた");
            Assert.That(world.GetStats(0).ChainCoins, Is.EqualTo(0));
            AssertConserved(world);
        }

        [Test]
        public void ASingleCoin_IsNotAChain()
        {
            CoinSpawnPoint[] spawns = Row(1);
            SimWorld world = World(Rules(), spawns);
            Step(world, 1);
            PickAt(world, spawns[0]);
            GoToBank(world);
            Assert.That(world.GetState(0).Coins.Banked, Is.EqualTo(1));
        }

        [Test]
        public void AGapLongerThanTheWindow_StartsTheChainOver()
        {
            CoinSpawnPoint[] spawns = Row(3);
            SimWorld world = World(Rules(), spawns);
            Step(world, 1);
            PickAt(world, spawns[0]);
            PickAt(world, spawns[1], world.Rules.CoinChainWindowTicks - 1);
            Assert.That(world.GetState(0).CoinChain, Is.EqualTo(2), "3 秒ちょうどまではつながる");
            Assert.That(FieldCoinRules.ChainAlive(world.GetState(0), world.Rules, world.Tick), Is.True);

            PickAt(world, spawns[2], world.Rules.CoinChainWindowTicks + 5);
            Assert.That(world.GetState(0).CoinChain, Is.EqualTo(1), "間があいたのに数え直さない");
            Assert.That(world.GetState(0).Coins.Held, Is.EqualTo(3));
            AssertConserved(world);
        }

        [Test]
        public void ChainOff_AndOtherModes_DoNotChain()
        {
            CoinSpawnPoint[] spawns = Row(4);
            SimWorld world = World(Rules(chain: false), spawns);
            Step(world, 1);
            foreach (CoinSpawnPoint coin in spawns)
            {
                PickAt(world, coin);
            }
            Assert.That(world.GetState(0).CoinChain, Is.EqualTo(0));
            GoToBank(world);
            Assert.That(world.GetState(0).Coins.Banked, Is.EqualTo(4));
            // 拠点で確定しないミッションサバイバルとタイムアタックでは数えない。
            Assert.That(new MatchRules().UsesCoinChain, Is.True, "前提: コインの試合では数える");
            Assert.That(new MatchRules { Game = MatchGame.Missions }.UsesCoinChain, Is.False);
            Assert.That(new MatchRules { Game = MatchGame.TimeAttack }.UsesCoinChain, Is.False);
        }

        [Test]
        public void OnlyRegularStageCoins_Chain()
        {
            var spawns = new[]
            {
                new CoinSpawnPoint(new Vector2(0f, 1f), 1),
                new CoinSpawnPoint(new Vector2(5f, 1f), 100, CoinSpawnKind.Jackpot),
            };
            Assert.That(FieldCoinRules.IsStageCoin(new FieldCoin(1, Vector2.Zero, 1, 0, int.MaxValue, 0), spawns), Is.True);
            Assert.That(FieldCoinRules.IsStageCoin(new FieldCoin(2, Vector2.Zero, 100, 0, int.MaxValue, 1), spawns), Is.False,
                "100 枚のコインがつながる");
            Assert.That(FieldCoinRules.IsStageCoin(new FieldCoin(3, Vector2.Zero, 1, 0, 600, -1, CoinEventKind.HotArea), spawns), Is.False,
                "ホットエリアのコインがつながる");
            Assert.That(FieldCoinRules.IsStageCoin(new FieldCoin(4, Vector2.Zero, 3, 0, 600, -1, CoinEventKind.HitDrop), spawns), Is.False,
                "ドロップのコインがつながる");
            Assert.That(FieldCoinRules.IsStageCoin(new FieldCoin(5, Vector2.Zero, 1, 0, int.MaxValue, 7), spawns), Is.False, "範囲の外の地点");
        }

        [Test]
        public void TheChain_IsTheSameWhenReplayed()
        {
            // 同じ入力なら、連鎖とボーナスも同じ（巻き戻しで同じ結果になる）。
            ulong Run()
            {
                CoinSpawnPoint[] spawns = Row(5);
                SimWorld world = World(Rules(), spawns);
                Step(world, 1);
                foreach (CoinSpawnPoint coin in spawns)
                {
                    PickAt(world, coin, 7);
                }
                GoToBank(world, 7);
                return StateCodec.Checksum(world.GetState(0));
            }
            Assert.That(Run(), Is.EqualTo(Run()));
        }

        [Test]
        public void TheVaultKeyBonus_IsAcceptedByTheLedger_AndBanked()
        {
            // 金庫の鍵（アイテム）: 確定した枚数の 10% のボーナスも確定する（台帳が「報酬の種類ではない」と断っていた。2026-12-15 に直した）。
            var rules = new MatchRules { CountdownTicks = 0, DurationTicks = 0, BankMoveIntervalTicks = 6000 };
            var world = new SimWorld(TestArenas.Ground(), null, null, rules, null, new[] { new BankSpot(new Vector2(0f, 1.5f), isFirst: true) });
            world.AddCharacter(new CharacterConfig(), new Vector3(-20f, GroundY, 0f));
            CharacterState state = world.GetState(0);
            state.Coins.Held = 50;
            state.Items = ItemRules.StartingBag(new[] { ItemId.VaultKey }, 1);
            world.SetState(0, state);
            Step(world, 1);

            state = world.GetState(0);
            state.Position = new Vector3(0f, GroundY, 0f);
            world.SetState(0, state);
            Step(world, 1);

            Assert.That(world.Coins.RejectedCount, Is.EqualTo(0), world.Coins.LastRejection);
            Assert.That(world.GetState(0).Coins.Banked, Is.EqualTo(55), "金庫の鍵のボーナスが確定しない");
            Assert.That(world.GetState(0).Coins.Held, Is.EqualTo(0));
        }
    }
}
