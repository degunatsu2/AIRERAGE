using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Movement;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using NUnit.Framework;

namespace Airerage.Core.Tests.Simulation
{
    /// <summary>
    /// 森の動物（秋の森。2026-12-02 の要望）: カワウソ・鹿・鳥は同じ予定で不定期に 1 匹ずつ出てくる。カワウソの木の実と鹿の体は当たると
    /// 吹き飛ぶ。鳥のアクセサリはアンカーで、ワイヤーがつながると一緒に運ばれる。どれもティック数と試合の種だけで決まる。
    /// </summary>
    public class ForestAnimalTests
    {
        private const int Period = 24 * 60;
        private const int Jitter = 6 * 60;

        private static AnimalSchedule Schedule(int slot) => new AnimalSchedule(Period, Jitter, 0, slot, 3);

        private static StageTrap Otter(IReadOnlyList<Vector2> throws = null)
        {
            throws ??= new[] { new Vector2(-12f, 14f), new Vector2(12f, 14f), new Vector2(-18f, 10f), new Vector2(18f, 10f) };
            return StageTrap.Otter(new Vector2(0f, 1.0f), new Vector2(-2f, -1.5f), throws, 60, 96, 45, 12, 60, 0.35f, 3, 12f, Schedule(0));
        }

        private static StageTrap Deer()
        {
            var course = new DonutCourse(new[] { new Vector2(20f, 1f), new Vector2(15f, 1f), new Vector2(10f, 1f), new Vector2(5f, 1f), new Vector2(0f, 1f),
                new Vector2(-5f, 1f), new Vector2(-10f, 1f) }, 1.6f);
            return StageTrap.Deer(new[] { course }, 90, 90, new Vector2(0.9f, 0.8f), 8, 18f, Schedule(1));
        }

        private static StageTrap Bird() => StageTrap.Bird(new[] { 8f }, 76f, 11f, 0.9f, Schedule(2));

        [Test]
        public void TheAnimals_TakeTurns_OneAtATime_AndEachAppearsEveryRound()
        {
            StageTrap[] animals = { Otter(), Deer(), Bird() };
            foreach (int seed in new[] { 1, 7, 12345 })
            {
                var seen = new int[3];
                int lastOwner = -1;
                int turns = 0;
                for (int tick = 0; tick < Period * 30; tick += 6)
                {
                    int active = -1;
                    for (int a = 0; a < animals.Length; a++)
                    {
                        if (animals[a].TryGetAnimalEvent(tick, seed, out _, out _))
                        {
                            Assert.That(active, Is.EqualTo(-1), $"種 {seed} のティック {tick} に 2 匹が同時に出ている");
                            active = a;
                        }
                    }
                    if (active >= 0 && active != lastOwner)
                    {
                        seen[active]++;
                        turns++;
                    }
                    lastOwner = active;
                }
                Assert.That(turns, Is.GreaterThanOrEqualTo(25), $"種 {seed} の出番が少ない");
                for (int a = 0; a < 3; a++)
                {
                    // 3 回ずつの組ごとにどの動物も 1 回ずつ出る（同じ動物が続けて出ることは、組の境目でだけある）。
                    Assert.That(seen[a], Is.GreaterThanOrEqualTo(8), $"種 {seed} で {animals[a].Kind} の出番が少ない");
                }
            }
        }

        [Test]
        public void TheSchedule_DependsOnTheSeed()
        {
            StageTrap bird = Bird();
            var first = new List<int>();
            var second = new List<int>();
            for (int tick = 0; tick < Period * 12; tick += 30)
            {
                first.Add(bird.TryGetAnimalEvent(tick, 3, out _, out _) ? 1 : 0);
                second.Add(bird.TryGetAnimalEvent(tick, 4, out _, out _) ? 1 : 0);
            }
            Assert.That(first, Is.Not.EqualTo(second), "試合の種が違っても同じ予定");
        }

        [Test]
        public void AnEventThatDoesNotFit_IsRejected()
        {
            Assert.Throws<System.ArgumentException>(() => StageTrap.Bird(new[] { 8f }, 76f, 11f, 0.9f, new AnimalSchedule(10 * 60, 0, 0, 0, 3)));
        }

        // 床（上面 y 0）の世界。
        private static SimWorld World(StageTrap trap, Vector3 position)
        {
            var terrain = new BoxTerrain().AddBox(-100f, -10f, 100f, 0f);
            var rules = MatchRules.FreePlay();
            rules.Seed = 5;
            var world = new SimWorld(terrain, new StageBounds(-60f, -20f, 60f, 40f), new StageZone[0], rules, traps: new[] { trap });
            world.AddCharacter(new CharacterConfig(), position, 1);
            return world;
        }

        private static int FirstEventTick(StageTrap trap, int seed)
        {
            for (int tick = 0; tick < Period * 6; tick++)
            {
                if (trap.TryGetAnimalEvent(tick, seed, out int age, out _) && age == 0)
                {
                    return tick;
                }
            }
            Assert.Fail($"{trap.Kind} が出てこない");
            return -1;
        }

        [Test]
        public void TheOttersNuts_LandOnTheGround_AndKnockPeopleAway()
        {
            // 投げ方を 1 つにして、木の実の落ちる所に立つ。
            StageTrap otter = Otter(new[] { new Vector2(8f, 12f) });
            var movement = new MovementTuning();
            var probe = World(otter, new Vector3(30f, movement.HalfHeight, 0f));
            IReadOnlyList<Vector2> path = otter.NutPath(0);
            Vector2 landing = path[path.Count - 1];
            Assert.That(landing.Y, Is.EqualTo(otter.HalfSize.Y).Within(0.1f), "木の実が地面で止まらない");
            Assert.That(landing.X, Is.GreaterThan(4f), "木の実が飛ばない");

            SimWorld world = World(otter, new Vector3(landing.X, movement.HalfHeight, 0f));
            int start = FirstEventTick(otter, world.Rules.Seed);
            bool struck = false;
            for (int t = 0; t < start + otter.EventTicks && !struck; t++)
            {
                world.Step(new[] { default(PlayerInput) });
                struck = world.GetState(0).Combat.HazardHitCount > 0;
            }
            Assert.That(struck, Is.True, "木の実が当たらない");
        }

        [Test]
        public void TheDeer_HitsOnlyWhileBounding_OnThePlane()
        {
            StageTrap deer = Deer();
            int seed = 5;
            int start = FirstEventTick(deer, seed);
            Assert.That(deer.TryGetDeer(start + 10, seed, out _, out _, out _, out _, out bool entering), Is.True);
            Assert.That(entering, Is.False, "奥から出てくる間に当たる");
            Assert.That(deer.TryGetDeer(start + deer.EnterTicks + 5, seed, out _, out _, out Vector2 bounding, out _, out bool onPlane), Is.True);
            Assert.That(onPlane, Is.True, "跳ねている間に当たらない");
            Assert.That(bounding.Y, Is.GreaterThan(1f), "跳ねていない");

            var movement = new MovementTuning();
            SimWorld world = World(deer, new Vector3(0f, movement.HalfHeight, 0f));
            bool struck = false;
            for (int t = 0; t < start + deer.EventTicks && !struck; t++)
            {
                world.Step(new[] { default(PlayerInput) });
                struck = world.GetState(0).Combat.HazardHitCount > 0;
            }
            Assert.That(struck, Is.True, "鹿が通っても当たらない");
        }

        [Test]
        public void TheBirdsCharm_IsAnAnchor_ThatCarriesTheWire()
        {
            StageTrap bird = Bird();
            int seed = 5;
            int start = FirstEventTick(bird, seed);
            Assert.That(bird.TryGetCarrier(start, seed, 0, out _, out Vector2 from), Is.True);
            Assert.That(bird.TryGetCarrier(start + bird.EventTicks - 1, seed, 0, out _, out Vector2 to), Is.True);
            Assert.That(System.MathF.Abs(from.X), Is.GreaterThan(70f), "ステージの外から来ない");
            Assert.That(System.MathF.Abs(to.X), Is.GreaterThan(70f), "ステージの外へ抜けない");
            Assert.That(System.MathF.Sign(from.X), Is.Not.EqualTo(System.MathF.Sign(to.X)), "逆の外へ抜けない");

            // 鳥の真下で、アクセサリが真上に来る少し前にワイヤーを真上へ撃つ。
            var movement = new MovementTuning();
            SimWorld world = World(bird, new Vector3(0f, movement.HalfHeight, 0f));
            int overhead = start;
            for (int t = start; t < start + bird.EventTicks; t++)
            {
                bird.TryGetCarrier(t, seed, 0, out _, out Vector2 p);
                if (System.MathF.Abs(p.X) < 0.2f)
                {
                    overhead = t;
                    break;
                }
            }
            PlayerInput idle = default;
            PlayerInput fire = idle;
            for (int t = 0; t < overhead - 12; t++)
            {
                world.Step(new[] { idle });
            }
            bool attached = false;
            for (int t = 0; t < 40 && !attached; t++)
            {
                // アクセサリのある方へ照準を向けて撃つ。
                bird.TryGetCarrier(world.Tick, seed, 0, out _, out Vector2 charm);
                CharacterState me = world.GetState(0);
                Vector2 aim = Vector2.Normalize(charm - new Vector2(me.Position.X, me.Position.Y));
                fire = PlayerInput.FromAxes(0f, 0f, InputButtons.Wire).WithAim(aim);
                world.Step(new[] { fire });
                attached = world.GetState(0).Wire.Phase == Airerage.Core.Wire.WirePhase.Attached && world.GetState(0).Wire.AnchorBody >= StageTraps.DonutBodyBase;
            }
            Assert.That(attached, Is.True, "鳥のアクセサリにワイヤーがつながらない");
            float before = world.GetState(0).Wire.Anchor.X;
            for (int t = 0; t < 30; t++)
            {
                world.Step(new[] { fire });
            }
            Assert.That(System.MathF.Abs(world.GetState(0).Wire.Anchor.X - before), Is.GreaterThan(3f), "ワイヤーの接続点が鳥と一緒に動かない");
        }
    }
}
