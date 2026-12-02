using System;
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
    /// 水族館の仕掛け（2026-12-03 の要望）: 氷の上を歩くペンギン（立ち止まったり歩いたりして、触れると弾き返す）と、アシカのビーチボール
    /// （予告の後に着地点へ飛び、着地の前後だけ当たり、跳ねて手前へ消える）。どちらもティック数と試合の種だけで決まる。
    /// </summary>
    public class AquariumTrapTests
    {
        private const float Ground = 2f;

        private static StageTrap Penguin(float home = 30f) => StageTrap.Penguin(home, 24f, 46f, Ground, new Vector2(0.45f, 0.55f), 1.1f, 240);

        private static StageTrap Ball() => StageTrap.BeachBall(new Vector2(34f, 4f), 9f, 25f, 45f, Ground, 0.7f, 14 * 60, 6 * 60, 0, 90, 72, 70);

        private static SimWorld World(StageTrap trap, Vector3 position)
        {
            var terrain = new BoxTerrain().AddBox(-100f, -10f, 100f, Ground);
            var rules = MatchRules.FreePlay();
            rules.Seed = 9;
            var world = new SimWorld(terrain, new StageBounds(-60f, -20f, 60f, 40f), new StageZone[0], rules, traps: new[] { trap });
            world.AddCharacter(new CharacterConfig(), position, 1);
            return world;
        }

        [Test]
        public void ThePenguin_WandersInsideTheIce_StopsAndGoes_AndTurnsBothWays()
        {
            StageTrap penguin = Penguin();
            foreach (int seed in new[] { 1, 42, 9001 })
            {
                penguin.GetPenguin(0, seed, out Vector2 previous, out _, out _, out _, out _);
                Assert.That(previous.X, Is.EqualTo(30f).Within(1e-4f), "最初は家にいない");
                int walking = 0;
                int standing = 0;
                int sliding = 0;
                bool left = false;
                bool right = false;
                for (int tick = 1; tick < 60 * 60 * 6; tick++)
                {
                    penguin.GetPenguin(tick, seed, out Vector2 at, out int facing, out bool walk, out bool slide, out _);
                    Assert.That(at.X, Is.InRange(24f + 0.45f, 46f - 0.45f), $"種 {seed} のティック {tick}: 氷の外へ出た");
                    Assert.That(at.Y, Is.EqualTo(Ground + 0.55f).Within(1e-4f));
                    // 1 ティックで動く距離は、滑っていても数十 cm まで（瞬間移動しない）。
                    Assert.That(MathF.Abs(at.X - previous.X), Is.LessThan(0.5f), $"種 {seed} のティック {tick}: 飛んだ");
                    walking += walk ? 1 : 0;
                    sliding += slide ? 1 : 0;
                    standing += !walk && !slide ? 1 : 0;
                    left |= facing < 0;
                    right |= facing > 0;
                    previous = at;
                }
                Assert.That(walking, Is.GreaterThan(60 * 60), $"種 {seed}: ほとんど歩かない");
                Assert.That(standing, Is.GreaterThan(60 * 60), $"種 {seed}: 立ち止まらない");
                Assert.That(left && right, Is.True, $"種 {seed}: 片方の向きにしか向かない");
                Assert.That(sliding, Is.LessThan(walking), $"種 {seed}: 歩くより滑るほうが多い");
            }
        }

        [Test]
        public void TwoPenguins_WalkDifferently_AndTheSameSeedGivesTheSameWalk()
        {
            StageTrap a = Penguin(30f);
            StageTrap b = Penguin(40f);
            int differ = 0;
            for (int tick = 0; tick < 60 * 60; tick += 15)
            {
                a.GetPenguin(tick, 3, out Vector2 pa, out _, out _, out _, out _);
                b.GetPenguin(tick, 3, out Vector2 pb, out _, out _, out _, out _);
                a.GetPenguin(tick, 3, out Vector2 again, out _, out _, out _, out _);
                Assert.That(again, Is.EqualTo(pa), "同じ種・同じティックで違う所にいる");
                differ += MathF.Abs(pa.X - pb.X) > 0.5f ? 1 : 0;
            }
            Assert.That(differ, Is.GreaterThan(100), "2 羽が同じように歩く");
        }

        [Test]
        public void TouchingThePenguin_BouncesYouAway_WithoutLosingCoins()
        {
            StageTrap penguin = Penguin();
            var movement = new MovementTuning();
            penguin.GetPenguin(1, 9, out Vector2 at, out _, out _, out _, out _);
            SimWorld world = World(penguin, new Vector3(at.X + 0.6f, Ground + movement.HalfHeight, 0f));
            world.Step(new[] { default(PlayerInput) });
            CharacterState state = world.GetState(0);
            Assert.That(state.Velocity.X, Is.GreaterThan(5f), "ペンギンに触れても弾かれない");
            Assert.That(state.Combat.HazardHitCount, Is.EqualTo(0), "ペンギンでダメージを受けた");
        }

        [Test]
        public void TheBeachBall_WarnsFirst_LandsOnTheIce_AndIsOnlyLiveAroundTheLanding()
        {
            StageTrap ball = Ball();
            foreach (int seed in new[] { 2, 77 })
            {
                int events = 0;
                int lastStart = -1;
                for (int tick = 0; tick < 60 * 60 * 3; tick++)
                {
                    if (!ball.TryGetBeachBall(tick, seed, out int age, out Vector2 target, out Vector3 at, out bool warning, out bool live))
                    {
                        continue;
                    }
                    Assert.That(target.X, Is.InRange(25f, 45f), "着地点が氷の外");
                    if (age == 0)
                    {
                        events++;
                        if (lastStart >= 0)
                        {
                            // 不定期（周期 14 秒に 0〜6 秒の遅れ）。
                            Assert.That(tick - lastStart, Is.InRange(8 * 60, 20 * 60), "出番の間隔が周期と遅れから外れる");
                        }
                        lastStart = tick;
                        Assert.That(warning, Is.True, "出番の初めに予告がない");
                        Assert.That(live, Is.False, "予告の間に当たる");
                    }
                    if (age == ball.BallWarnTicks + ball.BallFlightTicks)
                    {
                        // 着地の瞬間は遊ぶ面にあり、当たる。
                        Assert.That(at.Z, Is.EqualTo(0f).Within(0.05f));
                        Assert.That(at.X, Is.EqualTo(target.X).Within(0.01f));
                        Assert.That(at.Y, Is.EqualTo(Ground + 0.7f).Within(0.01f));
                        Assert.That(live, Is.True, "着地の瞬間に当たらない");
                    }
                    if (age == ball.BallEventTicks - 1)
                    {
                        // 消える前は手前へ飛んでいて、当たらない。
                        Assert.That(at.Z, Is.LessThan(-3f), "手前へ飛ばずに消える");
                        Assert.That(live, Is.False);
                    }
                    if (live)
                    {
                        Assert.That(MathF.Abs(at.Z), Is.LessThan(StageTrap.BeachBallPlaneDepth), "遊ぶ面から遠いのに当たる");
                    }
                }
                Assert.That(events, Is.GreaterThanOrEqualTo(9), $"種 {seed} の出番が少ない");
            }
        }

        [Test]
        public void TheBeachBall_BouncesPeopleAtTheLandingSpot()
        {
            StageTrap ball = Ball();
            var movement = new MovementTuning();
            int landing = -1;
            Vector2 target = default;
            for (int tick = 0; tick < 60 * 60 && landing < 0; tick++)
            {
                if (ball.TryGetBeachBall(tick, 9, out int age, out target, out _, out _, out _) && age == ball.BallWarnTicks + ball.BallFlightTicks)
                {
                    landing = tick;
                }
            }
            Assert.That(landing, Is.GreaterThan(0), "ボールが着地しない");
            SimWorld world = World(ball, new Vector3(target.X + 0.4f, Ground + movement.HalfHeight, 0f));
            float best = 0f;
            for (int t = 0; t < landing + 12; t++)
            {
                world.Step(new[] { default(PlayerInput) });
                CharacterState state = world.GetState(0);
                if (t < landing - 10)
                {
                    Assert.That(MathF.Abs(state.Velocity.X), Is.LessThan(1f), $"ティック {t}: ボールが来る前に弾かれた");
                }
                best = MathF.Max(best, state.Velocity.Length());
            }
            Assert.That(best, Is.GreaterThan(8f), "着地点にいてもボールに弾かれない");
        }

        [Test]
        public void TheBeachBall_RejectsAnEventLongerThanItsPeriod()
        {
            Assert.Throws<ArgumentException>(() => StageTrap.BeachBall(new Vector2(34f, 4f), 9f, 25f, 45f, Ground, 0.7f, 200, 100, 0, 90, 72, 70));
        }
    }
}
