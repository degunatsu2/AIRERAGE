using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Combat;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using NUnit.Framework;

namespace Airerage.Core.Tests.Simulation
{
    /// <summary>
    /// からくり屋敷の仕掛け（2026-12-08 の要望）: 訓練場の木人（攻撃で吹き飛びに応じて揺れ、触れた人を弾き、強い攻撃で折れて飛び、触れた人と
    /// 木人にその攻撃を当て、10 秒で直る）と、池で跳ねる鯉（20〜40 秒のランダムな間隔・予告の後に跳ね、当たった人は吹き飛ぶ）。
    /// </summary>
    public class YashikiTrapTests
    {
        private const float Ground = 0f;
        private const int Repair = 600;

        private static StageTrap Dummy(float x = 0f) => StageTrap.WoodenDummy(new Vector2(x, Ground), new Vector2(0.4f, 0.85f), 22f, Repair);

        private static StageTrap Koi() => StageTrap.Koi(new Vector2(-6f, -0.8f), new Vector2(6f, -0.8f), 4f, new Vector2(0.7f, 0.3f), 600, 1200, 2400, 90,
            66, 8, 20f);

        private static readonly AttackHit Weak = new AttackHit { Damage = 2, Gauge = 80, HitstopTicks = 10, HitstunTicks = 22, KnockbackX = 13f, KnockbackY = 5f };

        private static BoxTerrain Floor() => new BoxTerrain().AddBox(-100f, -10f, 100f, Ground);

        private static SimWorld World(IReadOnlyList<StageTrap> traps, params Vector3[] positions)
        {
            var rules = MatchRules.FreePlay();
            rules.Seed = 11;
            var world = new SimWorld(Floor(), new StageBounds(-60f, -20f, 60f, 40f), new StageZone[0], rules, traps: traps);
            for (int i = 0; i < positions.Length; i++)
            {
                world.AddCharacter(new CharacterConfig(), positions[i], i + 1);
            }
            return world;
        }

        private static void Idle(SimWorld world, int ticks)
        {
            var inputs = new PlayerInput[world.CharacterCount];
            for (int i = 0; i < ticks; i++)
            {
                world.Step(inputs);
            }
        }

        // 木人を直接打つ（HitResolver が呼ぶのと同じ）。
        private static bool Strike(SimWorld world, int trap, int attacker, int key, Vector2 knock, int damage = 2)
        {
            StageTrap dummy = world.Traps[trap];
            return StageTraps.StrikeDummies(world.Traps, world.Stage, attacker, key, dummy.DummyRestCenter, new Vector2(0.5f, 0.5f), knock, damage, Weak,
                world.Tick);
        }

        [Test]
        public void AWeakHit_SwingsTheDummy_BackAndForth_AndItSettles()
        {
            SimWorld world = World(new[] { Dummy() }, new Vector3(-30f, 1f, 0f));
            Assert.That(Strike(world, 0, 0, 101, new Vector2(13f, 5f)), Is.True, "重なった判定が木人に当たらない");
            Assert.That(world.Stage.DummyOf(0).Broken, Is.False, "弱い攻撃で折れた");
            float most = 0f;
            float least = 0f;
            int settled = -1;
            for (int t = 0; t < 60 * 8; t++)
            {
                Idle(world, 1);
                DummyState dummy = world.Stage.DummyOf(0);
                most = MathF.Max(most, dummy.Angle);
                least = MathF.Min(least, dummy.Angle);
                if (settled < 0 && dummy.Angle == 0f && dummy.Spin == 0f)
                {
                    settled = t;
                }
            }
            Assert.That(most, Is.GreaterThan(0.08f), "吹き飛びの向き（右）に傾かない");
            Assert.That(least, Is.LessThan(-0.02f), "反動で逆へ揺れ戻らない");
            Assert.That(most, Is.LessThanOrEqualTo(StageTrap.DummyMaxAngle));
            Assert.That(settled, Is.InRange(60, 60 * 6), "揺れがいつまでも止まらない（または揺れない）");
        }

        [Test]
        public void AStrongerHit_SwingsFarther_AndTheSameHitboxOnlyCountsOnce()
        {
            SimWorld weak = World(new[] { Dummy() }, new Vector3(-30f, 1f, 0f));
            SimWorld strong = World(new[] { Dummy() }, new Vector3(-30f, 1f, 0f));
            Strike(weak, 0, 0, 7, new Vector2(-8f, 2f));
            Assert.That(Strike(weak, 0, 0, 7, new Vector2(-8f, 2f)), Is.False, "同じ判定が 2 回当たった");
            Strike(strong, 0, 0, 7, new Vector2(-18f, 2f));
            float weakMost = 0f;
            float strongMost = 0f;
            for (int t = 0; t < 60; t++)
            {
                Idle(weak, 1);
                Idle(strong, 1);
                weakMost = MathF.Min(weakMost, weak.Stage.DummyOf(0).Angle);
                strongMost = MathF.Min(strongMost, strong.Stage.DummyOf(0).Angle);
            }
            Assert.That(weakMost, Is.LessThan(0f), "左向きの吹き飛びで左へ傾かない");
            Assert.That(strongMost, Is.LessThan(weakMost * 1.8f), "強い攻撃ほど大きく揺れない");
        }

        [Test]
        public void TouchingTheDummy_PushesThePlayerAway_HarderWhenItSwingsIntoThem()
        {
            // 木人の右に重なって立つ人。
            SimWorld still = World(new[] { Dummy() }, new Vector3(0.6f, Ground + 0.9f, 0f));
            Idle(still, 1);
            float stillPush = still.GetState(0).Velocity.X;
            Assert.That(stillPush, Is.GreaterThan(3f), "止まっている木人に触れても押し返されない");

            SimWorld swinging = World(new[] { Dummy() }, new Vector3(-30f, 1f, 0f));
            Strike(swinging, 0, 0, 3, new Vector2(20f, 0f));
            // 右へ振れ始めた木人の右へ人を置く。
            Idle(swinging, 2);
            CharacterState target = swinging.GetState(0);
            target.Position = new Vector3(0.7f, Ground + 0.9f, 0f);
            target.Velocity = Vector3.Zero;
            swinging.SetState(0, target);
            Idle(swinging, 1);
            float swingPush = swinging.GetState(0).Velocity.X;
            Assert.That(swingPush, Is.GreaterThan(stillPush + 3f), "揺れて向かってくる木人のほうが強く弾かない");
        }

        [Test]
        public void AGroundAttack_SwingsTheDummy_AndTheAttackerStopsOnImpact()
        {
            SimWorld world = World(new[] { Dummy(1.2f) }, new Vector3(0f, Ground + 0.9f, 0f));
            Idle(world, 5);
            bool stopped = false;
            world.Step(new[] { PlayerInput.FromAxes(0f, 0f, InputButtons.Attack) });
            for (int t = 0; t < 40; t++)
            {
                stopped |= world.GetState(0).Combat.HitstopTicksLeft > 0;
                Idle(world, 1);
            }
            DummyState dummy = world.Stage.DummyOf(0);
            Assert.That(dummy.Broken, Is.False, "地上技で折れた（折れる吹き飛びより弱い）");
            Assert.That(dummy.Angle != 0f || dummy.Spin != 0f, Is.True, "地上技が木人に当たって揺れない");
            Assert.That(stopped, Is.True, "木人に当てた人がヒットストップで止まらない");
        }

        [Test]
        public void AStrongHit_BreaksTheDummy_ItFliesLands_AndIsRepairedAfterTenSeconds()
        {
            SimWorld world = World(new[] { Dummy() }, new Vector3(-30f, 1f, 0f));
            Strike(world, 0, 0, 5, new Vector2(26f, 14f), damage: 9);
            DummyState broken = world.Stage.DummyOf(0);
            Assert.That(broken.Broken, Is.True, "強い攻撃で折れない");
            Assert.That(broken.Breaker, Is.EqualTo(0));
            Assert.That(broken.Damage, Is.EqualTo(9));
            int brokeAt = broken.BrokenTick;
            float farthest = 0f;
            for (int t = 0; t < Repair - 2; t++)
            {
                Idle(world, 1);
                DummyState dummy = world.Stage.DummyOf(0);
                Assert.That(dummy.Broken, Is.True, $"{t} ティックで直った（早すぎる）");
                Assert.That(dummy.Position.Y, Is.GreaterThan(Ground - 0.05f), "地面を抜けた");
                farthest = MathF.Max(farthest, dummy.Position.X);
            }
            Assert.That(farthest, Is.GreaterThan(8f), "吹き飛びで飛ばない");
            DummyState resting = world.Stage.DummyOf(0);
            Assert.That(resting.Velocity.Length(), Is.LessThan(0.5f), "地面で止まらない");
            Idle(world, (brokeAt + Repair) - world.Tick + 1);
            Assert.That(world.Stage.DummyOf(0).Equals(default(DummyState)), Is.True, "10 秒たっても直らない");
        }

        [Test]
        public void TheFlyingDummy_HitsPlayersInItsPath_WithTheBreakingAttack_ButNotTheBreaker()
        {
            // 0 番が折る人、1 番が飛ぶ木人の先にいる人。
            SimWorld world = World(new[] { Dummy() }, new Vector3(-30f, 1f, 0f), new Vector3(5f, Ground + 0.9f, 0f));
            Strike(world, 0, 0, 5, new Vector2(30f, 4f), damage: 9);
            bool hit = false;
            for (int t = 0; t < 40 && !hit; t++)
            {
                Idle(world, 1);
                foreach (HitRecord record in world.LastHits)
                {
                    if (record.Victim == 1)
                    {
                        hit = true;
                        Assert.That(record.Attacker, Is.EqualTo(0), "手柄が折った人にならない");
                        Assert.That(record.Data.Damage, Is.EqualTo(9), "折った攻撃の威力でない");
                        Assert.That(record.Data.KnockbackX, Is.EqualTo(30f).Within(1e-3f), "折った攻撃の吹き飛びでない");
                        Assert.That(record.FromObject, Is.True);
                    }
                    Assert.That(record.Victim, Is.Not.EqualTo(0), "折った人に当たった");
                }
            }
            Assert.That(hit, Is.True, "飛ぶ木人が先にいる人に当たらない");
            Assert.That(world.GetState(1).Combat.LastAttacker, Is.EqualTo((byte)0), "最後に攻撃した人が折った人にならない");
        }

        [Test]
        public void TheFlyingDummy_StrikesAnotherDummy_AndBreaksIt_InAChain()
        {
            SimWorld world = World(new[] { Dummy(0f), Dummy(4f) }, new Vector3(-30f, 1f, 0f));
            Strike(world, 0, 2, 5, new Vector2(30f, 3f));
            bool chained = false;
            for (int t = 0; t < 40 && !chained; t++)
            {
                Idle(world, 1);
                chained = world.Stage.DummyOf(1).Broken;
            }
            Assert.That(chained, Is.True, "飛ぶ木人が隣の木人を折らない");
            Assert.That(world.Stage.DummyOf(1).Breaker, Is.EqualTo(2), "続けて折れた木人の手柄が折った人にならない");
        }

        [Test]
        public void AWire_HooksTheDummy_FollowsItsSwing_AndLetsGoWhenItBreaks()
        {
            // 2026-12-08 の要望: 木人にもワイヤーがつながる（揺れる体の真ん中が動くアンカー。折れたら外れる）。
            SimWorld world = World(new[] { Dummy() }, new Vector3(-7f, Ground + 0.91f, 0f));
            var fire = new[] { PlayerInput.FromAxes(1f, 0f, InputButtons.Wire) };
            var hold = new[] { new PlayerInput(0, 0, InputButtons.Wire) };
            for (int t = 0; t < 30 && world.GetState(0).Wire.Phase != Core.Wire.WirePhase.Attached; t++)
            {
                world.Step(fire);
            }
            CharacterState attached = world.GetState(0);
            Assert.That(attached.Wire.Phase, Is.EqualTo(Core.Wire.WirePhase.Attached), "木人にワイヤーがつながらない");
            Assert.That(attached.Wire.AnchorBody, Is.EqualTo(StageTraps.DonutBody(0, 0)), "木人の体の番号でつながっていない");
            Vector2 rest = world.Traps[0].DummyRestCenter;
            Assert.That(attached.Wire.Anchor.X, Is.EqualTo(rest.X).Within(0.05f));
            Assert.That(attached.Wire.Anchor.Y, Is.EqualTo(rest.Y).Within(0.05f));

            // 揺らすと、接続点が体の真ん中について動く。
            Assert.That(Strike(world, 0, 0, 101, new Vector2(13f, 5f)), Is.True);
            float moved = 0f;
            for (int t = 0; t < 30 && world.GetState(0).Wire.Phase == Core.Wire.WirePhase.Attached; t++)
            {
                world.Step(hold);
                Vector2 center = world.Traps[0].DummyCenterAt(world.Stage.DummyOf(0).Angle);
                CharacterState state = world.GetState(0);
                moved = MathF.Max(moved, MathF.Abs(state.Wire.Anchor.X - rest.X));
                Assert.That(Vector2.Distance(new Vector2(state.Wire.Anchor.X, state.Wire.Anchor.Y), center), Is.LessThan(0.35f),
                    "接続点が揺れる木人から離れた");
            }
            Assert.That(moved, Is.GreaterThan(0.1f), "接続点が木人の揺れについて動かない");

            // 折れたら外れる（飛ぶ木人に引きずられない）。
            Strike(world, 0, 0, 7, new Vector2(26f, 14f), damage: 9);
            world.Step(hold);
            Assert.That(world.Stage.DummyOf(0).Broken, Is.True);
            Assert.That(world.GetState(0).Wire.Phase, Is.Not.EqualTo(Core.Wire.WirePhase.Attached), "折れた木人にワイヤーがつながったまま");
            Assert.That(world.GetState(0).Wire.LastReleaseReason, Is.EqualTo(Core.Wire.WireReleaseReason.AnchorGone));
        }

        [Test]
        public void TheDummyState_RollsBackAndIsInTheChecksum()
        {
            SimWorld world = World(new[] { Dummy() }, new Vector3(-30f, 1f, 0f));
            Idle(world, 3);
            var snapshot = new WorldSnapshot();
            world.SaveTo(snapshot);
            ulong before = world.Checksum();
            Strike(world, 0, 0, 5, new Vector2(30f, 4f));
            Idle(world, 5);
            Assert.That(world.Checksum(), Is.Not.EqualTo(before), "木人の状態がチェックサムに入っていない");
            world.LoadFrom(snapshot);
            Assert.That(world.Stage.DummyOf(0).Equals(default(DummyState)), Is.True, "巻き戻しで木人が戻らない");
            Assert.That(world.Checksum(), Is.EqualTo(before));
        }

        [Test]
        public void TheKoi_JumpsEvery20To40Seconds_AfterAWarning_FromRandomSpots()
        {
            StageTrap koi = Koi();
            foreach (int seed in new[] { 1, 7, 4242 })
            {
                var starts = new List<int>();
                bool east = false;
                bool west = false;
                bool wasActive = false;
                var spots = new HashSet<float>();
                for (int tick = 0; tick < 60 * 60 * 10; tick++)
                {
                    bool active = koi.TryGetKoi(tick, seed, out int age, out Vector2 from, out Vector2 to, out Vector2 at, out _, out bool warning,
                        out bool airborne);
                    if (active && !wasActive)
                    {
                        starts.Add(tick);
                        Assert.That(age, Is.EqualTo(0));
                        Assert.That(warning && !airborne, Is.True, "予告なしに跳ねた");
                        east |= to.X > from.X;
                        west |= to.X < from.X;
                        // 跳ね出す所は池の端から KoiDrift の内側のどこかで、横へは KoiDrift だけ流れる（池の手前から奥へ、ほぼ真上に跳ねる）。
                        Assert.That(from.X, Is.InRange(-6f + StageTrap.KoiDrift - 1e-3f, 6f - StageTrap.KoiDrift + 1e-3f), "池の外から跳ねた");
                        Assert.That(System.Math.Abs(to.X - from.X), Is.EqualTo(StageTrap.KoiDrift).Within(1e-4f), "横へ流れる距離が違う");
                        spots.Add(from.X);
                    }
                    if (airborne)
                    {
                        Assert.That(at.Y, Is.GreaterThanOrEqualTo(-0.8f - 1e-3f), "水面より下を跳ねた");
                        Assert.That(at.Y, Is.LessThanOrEqualTo(-0.8f + 4f + 1e-3f), "跳ねの高さを越えた");
                    }
                    wasActive = active;
                }
                Assert.That(starts.Count, Is.GreaterThan(10), $"種 {seed}: 10 分で跳ねる回数が少ない");
                bool varied = false;
                for (int i = 1; i < starts.Count; i++)
                {
                    int gap = starts[i] - starts[i - 1];
                    Assert.That(gap, Is.InRange(1200, 2400), $"種 {seed}: 間隔が 20〜40 秒でない");
                    varied |= gap != starts[1] - starts[0];
                }
                Assert.That(varied, Is.True, $"種 {seed}: 間隔がランダムでない");
                Assert.That(east && west, Is.True, $"種 {seed}: 片方へしか流れない");
                Assert.That(spots.Count, Is.GreaterThan(5), $"種 {seed}: 跳ね出す所がランダムでない");
                Assert.That(koi.NextKoiTick(starts[2] - 5, seed), Is.EqualTo(starts[2]));
                Assert.That(koi.KoiStartOf(2, seed), Is.EqualTo(starts[2]));
            }
        }

        [Test]
        public void TheLeapingKoi_KnocksAPlayerOnTheBridge_AndDropsCoins()
        {
            StageTrap koi = Koi();
            const int seed = 11;
            int start = koi.KoiStartOf(0, seed);
            // 跳ねの頂上（真ん中）にいる人。
            koi.TryGetKoi(start + koi.KoiWarnTicks + koi.KoiLeapTicks / 2, seed, out _, out _, out _, out Vector2 top, out _, out _, out _);
            SimWorld world = World(new[] { koi }, new Vector3(top.X, top.Y, 0f));
            CharacterState state = world.GetState(0);
            // 予告が終わるまでは当たらない（予告の間の鯉は水の中）。
            while (world.Tick < start + koi.KoiWarnTicks)
            {
                state = world.GetState(0);
                state.Position = new Vector3(top.X, top.Y, 0f);
                state.Velocity = Vector3.Zero;
                world.SetState(0, state);
                Idle(world, 1);
            }
            int before = world.GetState(0).Combat.HazardHitCount;
            Assert.That(before, Is.EqualTo(0), "予告の間に当たった");
            for (int t = 0; t < koi.KoiLeapTicks; t++)
            {
                state = world.GetState(0);
                state.Position = new Vector3(top.X, top.Y, 0f);
                world.SetState(0, state);
                Idle(world, 1);
            }
            Assert.That(world.GetState(0).Combat.HazardHitCount, Is.GreaterThan(before), "跳ねる鯉に当たらない");
        }

        [Test]
        public void TheKoi_DoesNotHitNearTheWater_WhileInFrontOfOrBehindTheBridge()
        {
            StageTrap koi = Koi();
            const int seed = 11;
            int start = koi.KoiStartOf(0, seed);
            Assert.That(koi.KoiCrossing(koi.KoiWarnTicks), Is.False, "跳ね出した瞬間（手前の水面）に当たる");
            Assert.That(koi.KoiCrossing(koi.KoiWarnTicks + koi.KoiLeapTicks / 2), Is.True, "頂上（橋の上）で当たらない");
            Assert.That(koi.KoiCrossing(koi.KoiWarnTicks + koi.KoiLeapTicks - 1), Is.False, "落ちる直前（奥の水面）に当たる");
            // 跳ねの初めの 4 分の 1 の間、鯉の体と同じ所にいても当たらない（鯉はまだ手前にいる）。
            SimWorld world = World(new[] { koi }, new Vector3(0f, 10f, 0f));
            while (world.Tick < start + koi.KoiWarnTicks + koi.KoiLeapTicks / 4 - 1)
            {
                koi.TryGetKoi(world.Tick + 1, seed, out _, out _, out _, out Vector2 at, out _, out _, out _);
                CharacterState state = world.GetState(0);
                state.Position = new Vector3(at.X, at.Y, 0f);
                state.Velocity = Vector3.Zero;
                world.SetState(0, state);
                Idle(world, 1);
            }
            Assert.That(world.GetState(0).Combat.HazardHitCount, Is.EqualTo(0), "手前の水面の近くで当たった");
        }
    }
}
