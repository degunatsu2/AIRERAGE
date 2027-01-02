using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Movement;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;
using NUnit.Framework;

namespace Airerage.Core.Tests.Simulation
{
    /// <summary>
    /// 恐怖の館の悪魔の手と、研究所・競技場の仕掛け（ユーザーの要望、2026-10-26）:
    /// - 悪魔の手（StageZoneKind.Grab）: 触れた人を握って動けなくし（手と一緒に動き、何にも触れない）、時間が来たら牢屋へ移す。
    /// - 赤外線とミサイル（StageTrapKind.Tripwire）: レーダーに触れると、予告の後にミサイルがレーダーに沿って飛び、当たった人は
    ///   吹き飛んで威力の枚数のコインを落とす。触れた時刻は状態で、巻き戻しで戻る。
    /// - ピッチャーマシン（StageTrapKind.Pitcher）: ボールは跳ねて転がり、止まったら点滅して消える。速いボールに当たると吹き飛ぶ。
    ///   天井と壁ではよく跳ね返り、触れた人はバンパーのように弾き返される（遅いボールでもコインは落とさない。2026-10-26）。
    /// - 赤外線の待ち: 撃ってから、また触れられるようになるまで（表示は赤外線を消して、円形のゲージを出す。2026-10-26）。
    /// </summary>
    public class StageTrapTests
    {
        private static readonly MovementTuning Movement = new MovementTuning();

        private static BoxTerrain Floor()
        {
            return new BoxTerrain().AddBox(-60f, -2f, 60f, 0f);
        }

        private static void Step(SimWorld world, int ticks)
        {
            var inputs = new PlayerInput[world.CharacterCount];
            for (int t = 0; t < ticks; t++)
            {
                world.Step(inputs);
            }
        }

        [Test]
        public void TheDemonHand_GrabsYou_CarriesYou_ThenSendsYouToThePrison()
        {
            // 地面の上の手（幅 2m・高さ 2m）が、10 秒で 20m 行って戻る。握ってから 1.2 秒で (0, 20) の牢屋へ。
            var hand = new StageZone(StageZoneKind.Grab, -11f, 0f, -9f, 2f, Vector2.UnitY, 1.2f, 0f, default, new Vector2(0f, 20f),
                travel: new Vector2(20f, 0f), travelPeriod: 600);
            var world = new SimWorld(Floor(), null, new[] { hand });
            world.AddCharacter(new CharacterConfig(), new Vector3(-6f, Movement.HalfHeight, 0f), 1);
            int grabbedAt = -1;
            for (int t = 0; t < 200 && grabbedAt < 0; t++)
            {
                Step(world, 1);
                if (world.GetState(0).Combat.IsCaptured)
                {
                    grabbedAt = world.Tick;
                }
            }
            Assert.That(grabbedAt, Is.GreaterThan(0), "手が来ても握られない");
            CharacterState held = world.GetState(0);
            Assert.That(held.Combat.IsUntouchable, Is.True, "握られている間に触れられる");
            Assert.That(held.Combat.CaptureCount, Is.EqualTo(1));
            float heldX = held.Position.X;
            Step(world, 30);
            Assert.That(world.GetState(0).Position.X, Is.GreaterThan(heldX + 0.5f), "握られたまま手と一緒に動かない");
            Step(world, 60);
            CharacterState jailed = world.GetState(0);
            Assert.That(jailed.Combat.IsCaptured, Is.False, "1.2 秒たっても放されない");
            Assert.That(jailed.Position.Y, Is.GreaterThan(15f), "牢屋へ移らない");
            Assert.That(jailed.Combat.HazardImmunityTicks, Is.GreaterThan(0), "移った後に、また握られる");
        }

        // 宙に浮いたコイルガン（中心 (0, 6)、長さ 4m・内径 2.6m。右向きに 26 m/s で撃ち出す。2026-11-24）。
        private static StageZone Coil()
        {
            return new StageZone(StageZoneKind.CoilGun, -2f, 4.7f, 2f, 7.3f, Vector2.UnitX, 26f);
        }

        private static void StepWith(SimWorld world, int ticks, PlayerInput input)
        {
            var inputs = new PlayerInput[world.CharacterCount];
            for (int i = 0; i < inputs.Length; i++)
            {
                inputs[i] = input;
            }
            for (int t = 0; t < ticks; t++)
            {
                world.Step(inputs);
            }
        }

        [Test]
        public void TheCoilGun_HoldsYouInside_ChargesForASecond_ThenShootsYouWhereYouAim()
        {
            var world = new SimWorld(Floor(), null, new[] { Coil() });
            // 下から跳んで、コイルの中へ入る。
            world.AddCharacter(new CharacterConfig(), new Vector3(0f, 2f, 0f), 1);
            CharacterState jumper = world.GetState(0);
            jumper.Velocity = new Vector3(0f, 12f, 0f);
            jumper.Grounded = false;
            world.SetState(0, jumper);
            int capturedAt = -1;
            for (int t = 0; t < 40 && capturedAt < 0; t++)
            {
                Step(world, 1);
                if (world.GetState(0).Combat.IsCaptured)
                {
                    capturedAt = world.Tick;
                }
            }
            Assert.That(capturedAt, Is.GreaterThan(0), "コイルに触れても収まらない");
            CharacterState held = world.GetState(0);
            Assert.That(held.Position.X, Is.EqualTo(0f).Within(1e-4f), "コイルの中心に収まらない");
            Assert.That(held.Position.Y, Is.EqualTo(6f).Within(1e-4f));
            Assert.That(held.Combat.IsUntouchable, Is.True, "コイルの中で触れられる");
            Assert.That(ActionController.TracksAimNow(held, new CombatTuning()), Is.True, "コイルの中で照準を送らない（オンラインで向きが変わらない）");
            Assert.That(StageZones.IsInCoil(held, world.Zones), Is.True);
            // ためている間に左上へ照準を向ける。動けない。
            var aim = Vector2.Normalize(new Vector2(-1f, 1f));
            PlayerInput aiming = PlayerInput.FromAxes(1f, 0f, InputButtons.Jump).WithAim(aim);
            StepWith(world, StageZones.CoilChargeTicks - 5, aiming);
            CharacterState charging = world.GetState(0);
            Assert.That(charging.Combat.IsCaptured, Is.True, "1 秒たつ前に出てしまう");
            Assert.That(charging.Position.X, Is.EqualTo(0f).Within(1e-4f), "ためている間に動ける");
            Assert.That(StageZones.CoilCharge(charging), Is.InRange(0.85f, 1f));
            StepWith(world, 10, aiming);
            CharacterState shot = world.GetState(0);
            Assert.That(shot.Combat.IsCaptured, Is.False, "1 秒たっても撃ち出されない");
            Vector2 velocity = new Vector2(shot.Velocity.X, shot.Velocity.Y);
            Assert.That(velocity.X, Is.LessThan(-12f), "照準の向き（左上）へ撃ち出されない");
            Assert.That(velocity.Y, Is.GreaterThan(8f), "照準の向き（左上）へ撃ち出されない");
            Assert.That(shot.Combat.CoilCooldownTicks, Is.GreaterThan(0), "撃ち出した直後のコイルガンが使用中にならない");
            Assert.That(StageZones.IsCoilBusy(0, new[] { shot }), Is.True, "撃ち出した直後のコイルガンが使用中にならない");
            Assert.That(shot.Combat.HazardImmunityTicks, Is.EqualTo(0), "人の側の免除が残っている（コイルガンの側で数える）");
            Assert.That(shot.AirJumpsUsed, Is.EqualTo(0), "撃ち出されて空中ジャンプが戻らない");
        }

        // 2026-11-25 の要望: コイルガンのクールタイムはコイルガンの側で数える（同時に 1 人だけ・撃ち出した直後に明ける・
        // 撃ち出された人はほかのコイルガンにすぐ入れる）。
        [Test]
        public void TheCoilGun_TakesOnlyOnePerson_EvenWhenTwoTouchItInTheSameTick()
        {
            var world = new SimWorld(Floor(), null, new[] { Coil() });
            world.AddCharacter(new CharacterConfig(), new Vector3(-1f, 6f, 0f), 1);
            world.AddCharacter(new CharacterConfig(), new Vector3(1f, 6f, 0f), -1);
            Step(world, 1);
            CharacterState first = world.GetState(0);
            CharacterState second = world.GetState(1);
            Assert.That(first.Combat.IsCaptured, Is.True, "前提: 先に進めた人が収まる");
            Assert.That(second.Combat.IsCaptured, Is.False, "使用中のコイルガンに、同じティックに 2 人目が入った");
            // 2 人目がためている間にコイルの中に戻ってきても入らない。
            for (int t = 0; t < StageZones.CoilChargeTicks - 5; t++)
            {
                CharacterState inside = world.GetState(1);
                inside.Position = new Vector3(1f, 6f, 0f);
                inside.Velocity = Vector3.Zero;
                world.SetState(1, inside);
                Step(world, 1);
                Assert.That(world.GetState(1).Combat.IsCaptured, Is.False, $"使用中のコイルガンに 2 人目が入った（{t} ティック目）");
            }
            Assert.That(world.GetState(0).Combat.IsCaptured, Is.True, "1 人目がまだ中にいない");
        }

        [Test]
        public void TheCoilGun_FreesUpRightAfterItShoots_AndTheNextPersonGetsIn()
        {
            var world = new SimWorld(Floor(), null, new[] { Coil() });
            world.AddCharacter(new CharacterConfig(), new Vector3(-1f, 6f, 0f), 1);
            world.AddCharacter(new CharacterConfig(), new Vector3(10f, 0.9f, 0f), -1);
            Step(world, 1);
            Assert.That(world.GetState(0).Combat.IsCaptured, Is.True, "前提: 収まった");
            int shotAt = -1;
            for (int t = 0; t < StageZones.CoilChargeTicks + 5 && shotAt < 0; t++)
            {
                Step(world, 1);
                if (!world.GetState(0).Combat.IsCaptured)
                {
                    shotAt = world.Tick;
                }
            }
            Assert.That(shotAt, Is.GreaterThan(0), "前提: 撃ち出された");
            // 撃ち出された人は、撃ち出した直後のコイルガンに戻らない（中心から撃ち出されて、まだ重なっている間も）。
            int busyTicks = 0;
            while (StageZones.IsCoilBusy(0, new[] { world.GetState(0), world.GetState(1) }) && busyTicks < 60)
            {
                Assert.That(world.GetState(0).Combat.IsCaptured, Is.False, "撃ち出した直後に、また収まった");
                Step(world, 1);
                busyTicks++;
            }
            Assert.That(busyTicks, Is.InRange(StageZones.CoilCooldownTicks - 1, StageZones.CoilCooldownTicks + 1),
                "撃ち出してからコイルガンが空くまでの長さが違う");
            float exit = world.GetState(0).Position.X - 2f - 0.4f;
            Assert.That(exit, Is.GreaterThan(0f), "空いたときに、撃ち出された人がまだコイルの中にいる（クールタイムが短すぎる）");
            // 空いたコイルガンには、次の人がすぐ入れる。
            CharacterState next = world.GetState(1);
            next.Position = new Vector3(0f, 6f, 0f);
            next.Velocity = Vector3.Zero;
            world.SetState(1, next);
            Step(world, 1);
            Assert.That(world.GetState(1).Combat.IsCaptured, Is.True, "空いたコイルガンに次の人が入れない");
            Assert.That(world.GetState(1).Combat.CaptureZone, Is.EqualTo(0));
        }

        [Test]
        public void ShotFromOneCoilGun_YouCanGetIntoTheNextOneRightAway()
        {
            // 左のコイルガン（右向き）のすぐ右に、もう 1 つのコイルガン（上向き）。撃ち出されたらすぐ次に収まる（人の側のクールタイムはない）。
            var next = new StageZone(StageZoneKind.CoilGun, 3f, 4.7f, 7f, 7.3f, Vector2.UnitY, 26f);
            var world = new SimWorld(Floor(), null, new[] { Coil(), next });
            world.AddCharacter(new CharacterConfig(), new Vector3(-1f, 6f, 0f), 1);
            Step(world, 1);
            CharacterState held = world.GetState(0);
            Assert.That(held.Combat.IsCaptured, Is.True, "前提: 収まった");
            int first = held.Combat.CaptureZone;
            int secondZone = -1;
            int ticks = 0;
            for (int t = 0; t < StageZones.CoilChargeTicks + 30 && secondZone < 0; t++)
            {
                Step(world, 1);
                CharacterState state = world.GetState(0);
                if (state.Combat.IsCaptured && state.Combat.CaptureZone != first)
                {
                    secondZone = state.Combat.CaptureZone;
                    ticks = t;
                }
            }
            Assert.That(secondZone, Is.GreaterThanOrEqualTo(0), "撃ち出された後、隣のコイルガンに入れない");
            Assert.That(world.ActiveZones[secondZone].Kind, Is.EqualTo(StageZoneKind.CoilGun));
            Assert.That(ticks, Is.LessThan(StageZones.CoilChargeTicks + 10), "隣のコイルガンに入るまでが遅い");
            // 2 つ目のコイルガンも、ためてから撃ち出す（上へ）。
            Step(world, StageZones.CoilChargeTicks + 1);
            CharacterState shot = world.GetState(0);
            Assert.That(shot.Combat.IsCaptured, Is.False, "2 つ目のコイルガンが撃ち出さない");
            Assert.That(shot.Velocity.Y, Is.GreaterThan(20f), "2 つ目のコイルガンの向き（上）へ撃ち出さない");
        }

        [Test]
        public void TheCoilGun_ShootsAlongItsOwnDirection_WhenYouDoNotAim()
        {
            var world = new SimWorld(Floor(), null, new[] { Coil() });
            world.AddCharacter(new CharacterConfig(), new Vector3(-1f, 6f, 0f), 1);
            Step(world, 1);
            Assert.That(world.GetState(0).Combat.IsCaptured, Is.True, "前提: 収まった");
            Step(world, StageZones.CoilChargeTicks + 1);
            CharacterState shot = world.GetState(0);
            Assert.That(shot.Combat.IsCaptured, Is.False);
            Assert.That(shot.Velocity.X, Is.GreaterThan(24f), "照準を入れなければ、コイルの向き（右）へ撃ち出されない");
            Assert.That(MathF.Abs(shot.Velocity.Y), Is.LessThan(1f));
        }

        // 左の出口 (-20, 3) から、床（y = 0）の上を右へ 4 回弾んで、ステージの外 (40, 1) へ消えるドーナツ（半径 0.9m・跳ね 2m。3 秒ごと）。
        private static StageTrap Donuts(int period = 180)
        {
            return StageTrap.DonutFryer(new Vector2(-20f, 3f), new[] { new Vector2(-14f, 0.9f), new Vector2(-6f, 0.9f), new Vector2(2f, 0.9f),
                new Vector2(10f, 0.9f), new Vector2(40f, 1f) }, period, 0, 0.9f, 2f);
        }

        [Test]
        public void Donuts_BounceThroughEachLandingPoint_AndComeOutOneByOne()
        {
            StageTrap fryer = Donuts();
            Assert.That(fryer.DonutSlots, Is.InRange(2, StageTrap.MaxDonuts));
            // 1 つ目は 180 ティック（Period）に出る（試合の始まりより前のドーナツはない）。
            Assert.That(fryer.TryGetDonut(100, 0, 0, out _, out _, out _) || fryer.TryGetDonut(100, 0, 1, out _, out _, out _), Is.False);
            int slot = -1;
            for (int s = 0; s < fryer.DonutSlots; s++)
            {
                if (fryer.TryGetDonut(181, 0, s, out int age, out _, out _) && age == 1)
                {
                    slot = s;
                }
            }
            Assert.That(slot, Is.GreaterThanOrEqualTo(0), "周期のティックにドーナツが出ない");
            // 着地点を順に通り、跳ねるたびに上がる（どの着地点でも、そのティックの位置が着地点）。
            for (int i = 0; i < fryer.LandingTicks(0).Count; i++)
            {
                Assert.That(fryer.TryGetDonut(180 + fryer.LandingTicks(0)[i], 0, slot, out _, out Vector2 at, out _), Is.True, $"{i} 番目の着地点の前に消える");
                Vector2 landing = new[] { new Vector2(-14f, 0.9f), new Vector2(-6f, 0.9f), new Vector2(2f, 0.9f), new Vector2(10f, 0.9f), new Vector2(40f, 1f) }[i];
                Assert.That(Vector2.Distance(at, landing), Is.LessThan(0.6f), $"{i} 番目の着地点を通らない（{at}）");
            }
            Assert.That(fryer.TryGetDonut(180 + fryer.LandingTicks(0)[1] - 10, 0, slot, out _, out Vector2 mid, out _), Is.True);
            Assert.That(mid.Y, Is.GreaterThan(1.5f), "着地点の間で跳ねない");
            // 次のドーナツは 3 秒後に、別の番号で出る（前のドーナツもまだ出ている）。
            bool second = false;
            for (int s = 0; s < fryer.DonutSlots; s++)
            {
                second |= s != slot && fryer.TryGetDonut(361, 0, s, out int age, out _, out _) && age == 1;
            }
            Assert.That(second, Is.True, "次のドーナツが別の番号で出ない");
            Assert.That(fryer.TryGetDonut(361, 0, slot, out _, out _, out _), Is.True, "前のドーナツが消えた");
        }

        [Test]
        public void Donuts_PickOneOfTheCourses_EachLaunch_FromTheMatchSeed()
        {
            // 2026-11-24 の要望: いろいろな跳ね方（コース）から、出るたびにランダムに選ぶ。どの PC でも同じ（試合の種と何番目かだけで決まる）。
            var courses = new[]
            {
                new DonutCourse(new[] { new Vector2(-14f, 0.9f), new Vector2(40f, 1f) }, 2f),
                new DonutCourse(new[] { new Vector2(-10f, 0.9f), new Vector2(0f, 0.9f), new Vector2(40f, 1f) }, 4f),
                new DonutCourse(new[] { new Vector2(-6f, 0.9f), new Vector2(0f, -20f) }, 1f),
            };
            StageTrap fryer = StageTrap.DonutFryer(new Vector2(-20f, 3f), courses, 180, 0, 0.9f);
            Assert.That(fryer.CourseCount, Is.EqualTo(3));
            var seen = new HashSet<int>();
            for (int n = 1; n <= 60; n++)
            {
                int course = fryer.CourseOf(n, 1234);
                Assert.That(course, Is.EqualTo(fryer.CourseOf(n, 1234)), "同じ種と番号でコースが変わる");
                seen.Add(course);
            }
            Assert.That(seen.Count, Is.EqualTo(3), "どのコースも選ばれる");
            bool differs = false;
            for (int n = 1; n <= 20; n++)
            {
                differs |= fryer.CourseOf(n, 1234) != fryer.CourseOf(n, 99);
            }
            Assert.That(differs, Is.True, "試合の種が違っても同じ順番になる");
            // 出たドーナツは、選ばれたコースの着地点を通る（コースごとに長さも違う。穴に落ちるコースは早く消える）。
            for (int n = 1; n <= 6; n++)
            {
                int tick = 180 * n;
                int course = fryer.CourseOf(n, 7);
                bool found = false;
                for (int s = 0; s < fryer.DonutSlots; s++)
                {
                    if (fryer.TryGetDonut(tick + fryer.LandingTicks(course)[0], 7, s, out int age, out int shown, out Vector2 at, out _)
                        && age == fryer.LandingTicks(course)[0])
                    {
                        found = true;
                        Assert.That(shown, Is.EqualTo(course));
                        Assert.That(Vector2.Distance(at, fryer.CourseLandings(course)[0]), Is.LessThan(0.01f), $"{n} 番目のドーナツが選ばれたコースを通らない");
                    }
                }
                Assert.That(found, Is.True, $"{n} 番目のドーナツが見つからない");
            }
        }

        [Test]
        public void TouchingADonut_BouncesYouAway_WithoutDroppingCoins()
        {
            StageTrap fryer = Donuts();
            var world = new SimWorld(Floor(), null, null, null, null, null, null, new[] { fryer });
            world.AddCharacter(new CharacterConfig(), new Vector3(-6f, Movement.HalfHeight, 0f), 1);
            CharacterState start = world.GetState(0);
            start.Coins.Held = 50;
            world.SetState(0, start);
            bool bounced = false;
            for (int t = 0; t < 600 && !bounced; t++)
            {
                Step(world, 1);
                bounced = world.GetState(0).Velocity.Length() > 10f;
            }
            Assert.That(bounced, Is.True, "ドーナツに触れても弾かれない");
            Assert.That(world.GetState(0).Coins.Held, Is.EqualTo(50), "ドーナツに触れてコインを落とした（弾くだけのはず）");
        }

        [Test]
        public void AWireOnADonut_RidesWithIt_AndLetsGoWhenItLeavesTheStage()
        {
            StageTrap fryer = Donuts();
            var bounds = new StageBounds(-30f, -10f, 30f, 30f);
            var world = new SimWorld(Floor(), bounds, null, null, null, null, null, new[] { fryer });
            world.AddCharacter(new CharacterConfig(), new Vector3(-2f, Movement.HalfHeight, 0f), 1);
            // 1 つ目のドーナツが出てくるまで待って、ドーナツを狙って撃ち続ける。
            var collision = (Airerage.Core.Objects.WorldCollision)world.Collision;
            int attachedAt = -1;
            for (int t = 0; t < 600 && attachedAt < 0; t++)
            {
                Vector2 aim = Vector2.UnitY;
                for (int i = 0; i < collision.AnchorPoints.Count; i++)
                {
                    if (collision.AnchorBodyOf(i) >= StageTraps.DonutBodyBase)
                    {
                        Vector3 p = collision.AnchorPoints[i];
                        CharacterState me = world.GetState(0);
                        aim = Vector2.Normalize(new Vector2(p.X - me.Position.X, p.Y - me.Position.Y));
                    }
                }
                // 外れたら、押し直して撃ち直す（ドーナツが出ていない間は押さない）。
                bool shoot = aim != Vector2.UnitY && world.GetState(0).Wire.Phase == WirePhase.Ready && t % 2 == 0;
                var inputs = new[] { PlayerInput.FromAxes(0f, 0f, shoot || world.GetState(0).Wire.Phase != WirePhase.Ready ? InputButtons.Wire : InputButtons.None).WithAim(aim) };
                world.Step(inputs);
                if (world.GetState(0).Wire.Phase == WirePhase.Attached)
                {
                    attachedAt = world.Tick;
                }
            }
            Assert.That(attachedAt, Is.GreaterThan(0), "ドーナツにワイヤーがつながらない");
            CharacterState attached = world.GetState(0);
            Assert.That(attached.Wire.AnchorBody, Is.GreaterThanOrEqualTo(StageTraps.DonutBodyBase), "ドーナツのアンカーにつながっていない");
            float anchorX = attached.Wire.Anchor.X;
            var holding = new[] { PlayerInput.FromAxes(0f, 0f, InputButtons.Wire) };
            for (int t = 0; t < 20; t++)
            {
                world.Step(holding);
            }
            CharacterState carried = world.GetState(0);
            Assert.That(carried.Wire.Phase, Is.EqualTo(WirePhase.Attached), "運ばれる間にワイヤーが外れた");
            Assert.That(carried.Wire.Anchor.X, Is.GreaterThan(anchorX + 1f), "接続点がドーナツと一緒に動かない");
            // ドーナツがステージの外へ出たら、ワイヤーが外れる。
            for (int t = 0; t < 600 && world.GetState(0).Wire.Phase == WirePhase.Attached; t++)
            {
                world.Step(holding);
            }
            CharacterState released = world.GetState(0);
            Assert.That(released.Wire.Phase, Is.Not.EqualTo(WirePhase.Attached), "ドーナツが外へ出てもワイヤーが外れない");
            Assert.That(released.Wire.LastReleaseReason, Is.EqualTo(WireReleaseReason.AnchorGone));
        }

        // 床の上の高さ 1m を横切る赤外線（x = -10〜10）と、左の端の発射口から右へ撃つミサイル。
        private static StageTrap Tripwire()
        {
            return StageTrap.Tripwire(new Vector2(-10f, 0.9f), new Vector2(10f, 1.1f), new Vector2(-10f, 1f), Vector2.UnitX, 50f, 20f, 60, 40f, 30,
                120, new Vector2(0.6f, 0.25f));
        }

        [Test]
        public void TouchingTheInfrared_FiresAMissileAlongIt_ThatKnocksYouFar_AndDropsItsPower()
        {
            var world = new SimWorld(Floor(), null, null, null, null, null, null, new[] { Tripwire() });
            world.AddCharacter(new CharacterConfig(), new Vector3(4f, Movement.HalfHeight, 0f), 1);
            CharacterState start = world.GetState(0);
            start.Coins.Held = 100;
            world.SetState(0, start);
            Step(world, 1);
            int tripped = world.Stage.TrapTickOf(0);
            Assert.That(tripped, Is.EqualTo(1), "レーダーに触れても反応しない");
            Assert.That(StageTraps.TryGetMissile(world.Traps[0], world.Stage, 0, world.Tick, out bool arming, out _), Is.True);
            Assert.That(arming, Is.True, "撃つ前の予告がない");

            var snapshot = new WorldSnapshot();
            world.SaveTo(snapshot);
            int hitAt = -1;
            for (int t = 0; t < 120 && hitAt < 0; t++)
            {
                Step(world, 1);
                if (world.GetState(0).Combat.HazardHitCount > 0)
                {
                    hitAt = world.Tick;
                }
            }
            Assert.That(hitAt, Is.GreaterThan(tripped + 30), "予告の前に当たった、か当たらない");
            CharacterState hit = world.GetState(0);
            Assert.That(hit.Velocity.X, Is.GreaterThan(30f), "ミサイルの向きに大きく吹き飛ばない");
            Assert.That(hit.Coins.Held, Is.EqualTo(40), "威力 60 の枚数を落とさない");
            Assert.That(world.Stage.TrapSpentOf(0), Is.True, "当たったミサイルが消えない");

            world.LoadFrom(snapshot);
            Assert.That(world.Stage.TrapTickOf(0), Is.EqualTo(tripped), "巻き戻しで触れた時刻が戻らない");
            Assert.That(world.Stage.TrapSpentOf(0), Is.False);
            Assert.That(world.Checksum(), Is.EqualTo(snapshot.Checksum()));

            // 飛び終わって待つ時間が過ぎたら、また撃てる（誰もいなければ待ったまま）。
            CharacterState away = world.GetState(0);
            away.Position = new Vector3(30f, Movement.HalfHeight, 0f);
            world.SetState(0, away);
            Step(world, 30 + world.Traps[0].FlightTicks + 120);
            Assert.That(world.Stage.TrapTickOf(0), Is.Zero, "待つ時間が過ぎても戻らない");
        }

        // 2026-12-31 の指摘: トレーニングで、研究所のミサイルがダミーに当たると、前に当てたコンボの続きに数えられた。
        [TestCase(false)]
        [TestCase(true)]
        public void AMissile_DoesNotCountTowardsAnyonesCombo(bool duringHitstun)
        {
            var world = new SimWorld(Floor(), null, null, null, null, null, null, new[] { Tripwire() });
            world.AddCharacter(new CharacterConfig(), new Vector3(30f, Movement.HalfHeight, 0f), 1);
            world.AddCharacter(new CharacterConfig(), new Vector3(4f, Movement.HalfHeight, 0f), -1);
            // 0 が 1 に 3 回つないだところ（のけぞりが続いている間か、終わった後）。
            CharacterState victim = world.GetState(1);
            victim.Combat.HasLastAttacker = true;
            victim.Combat.LastAttacker = 0;
            victim.Combat.ComboCount = 3;
            victim.Combat.ComboDamage = 30;
            victim.Combat.RewardAttacker = 0;
            victim.Combat.RewardDamage = duringHitstun ? 30 : 0;
            if (duringHitstun)
            {
                victim.Action = new ActionState { Kind = ActionKind.Hitstun, Duration = 200 };
            }
            world.SetState(1, victim);
            for (int t = 0; t < 120 && world.GetState(1).Combat.HazardHitCount == 0; t++)
            {
                Step(world, 1);
            }
            victim = world.GetState(1);
            Assert.That(victim.Combat.HazardHitCount, Is.EqualTo(1), "前提: ミサイルが当たった");
            Assert.That(victim.Action.Kind, Is.EqualTo(ActionKind.Hitstun));
            Assert.That(victim.Combat.ComboCount, Is.Zero, "ミサイルで、前のコンボが続いていることになる");
            Assert.That(victim.Combat.ComboDamage, Is.Zero);
            Assert.That(victim.Combat.RewardDamage, Is.EqualTo(duringHitstun ? 30 : 0), "つないだ分の報酬が消えた");
            Assert.That(victim.Combat.LastAttacker, Is.Zero, "撃破の手柄が消えた");

            // ミサイルでのけぞっている間に当てたら、1 回目から数える。
            while (world.GetState(1).Combat.HitstopTicksLeft > 0)
            {
                Step(world, 1);
            }
            victim = world.GetState(1);
            victim.Position = new Vector3(1.6f, 20f, 0f);
            victim.Velocity = Vector3.Zero;
            world.SetState(1, victim);
            CharacterState attacker = world.GetState(0);
            attacker.Position = new Vector3(0f, 20f, 0f);
            attacker.Velocity = Vector3.Zero;
            attacker.Facing = 1;
            attacker.Grounded = false;
            world.SetState(0, attacker);
            int before = world.GetState(1).Combat.LastDamagedTick;
            world.Step(new[] { PlayerInput.FromAxes(1f, 0f, InputButtons.Attack), default });
            for (int t = 0; t < 40 && world.GetState(1).Combat.LastDamagedTick == before; t++)
            {
                Step(world, 1);
            }
            victim = world.GetState(1);
            Assert.That(victim.Combat.LastDamagedTick, Is.Not.EqualTo(before), "前提: 攻撃が当たった");
            Assert.That(victim.Combat.ComboCount, Is.EqualTo(1), "ミサイルのあとの攻撃が、前のコンボに加算された");
        }

        [Test]
        public void ThePitchedBall_BouncesRolls_StopsAndBlinks_ThenVanishes()
        {
            // 床の左に高さ 1m で、右上へ打ち出す（20 秒ごと）。
            StageTrap pitcher = StageTrap.Pitcher(new Vector2(-20f, 1f), new Vector2(16f, 14f), 1200, 0, 0.35f, 10, 20f, 6f, 90);
            pitcher.Prepare(Floor());
            Assert.That(pitcher.Path.Count, Is.GreaterThan(pitcher.StopTick + 89), "止まった後に点滅しない");
            int bounces = 0;
            float maxY = 0f;
            for (int age = 1; age < pitcher.StopTick; age++)
            {
                Vector2 before = pitcher.Path[age - 1];
                Vector2 now = pitcher.Path[age];
                maxY = MathF.Max(maxY, now.Y);
                if (age >= 2)
                {
                    Vector2 earlier = pitcher.Path[age - 2];
                    if (now.Y - before.Y > 0f && before.Y - earlier.Y < 0f)
                    {
                        bounces++;
                    }
                }
                Assert.That(now.Y, Is.GreaterThanOrEqualTo(0.3f), $"ボールが床に沈んだ（{age} ティック）");
            }
            Assert.That(maxY, Is.GreaterThan(4f), "空中に打ち出されない");
            Assert.That(bounces, Is.GreaterThanOrEqualTo(2), "跳ねない");
            Assert.That(pitcher.TryGetBall(pitcher.StopTick + 10, out _, out _, out _, out bool blinking), Is.True);
            Assert.That(blinking, Is.True, "止まったのに点滅しない");
            Assert.That(pitcher.TryGetBall(pitcher.Path.Count + 5, out _, out _, out _, out _), Is.False, "点滅の後に消えない");
            Assert.That(pitcher.TryGetBall(1200 + 3, out int age2, out _, out _, out _), Is.True, "次の周期に打ち出さない");
            Assert.That(age2, Is.EqualTo(3));
            // ずれのある機械は、試合の始まりに飛んでいるボールがなく、最初は周期 - ずれのティックに打ち出す。
            StageTrap late = StageTrap.Pitcher(new Vector2(-20f, 1f), new Vector2(16f, 14f), 1200, 300, 0.35f, 10, 20f, 6f, 90);
            late.Prepare(Floor());
            Assert.That(late.TryGetBall(0, out _, out _, out _, out _), Is.False, "試合の始まりにボールが飛んでいる");
            Assert.That(late.TryGetBall(899, out _, out _, out _, out _), Is.False);
            Assert.That(late.TryGetBall(900, out int firstAge, out _, out _, out _), Is.True, "周期 - ずれのティックに打ち出さない");
            Assert.That(firstAge, Is.Zero);
        }

        [Test]
        public void AFastBall_KnocksYouAway()
        {
            // 床のすぐ上をまっすぐ右へ転がる速いボール。
            StageTrap pitcher = StageTrap.Pitcher(new Vector2(-20f, 0.4f), new Vector2(24f, 0f), 1200, 0, 0.35f, 10, 20f, 6f, 60);
            var world = new SimWorld(Floor(), null, null, null, null, null, null, new[] { pitcher });
            world.AddCharacter(new CharacterConfig(), new Vector3(-14f, Movement.HalfHeight, 0f), 1);
            for (int t = 0; t < 60 && world.GetState(0).Combat.HazardHitCount == 0; t++)
            {
                Step(world, 1);
            }
            CharacterState hit = world.GetState(0);
            Assert.That(hit.Combat.HazardHitCount, Is.EqualTo(1), "速いボールに当たらない");
            Assert.That(hit.Velocity.X, Is.GreaterThan(5f), "ボールの向きに吹き飛ばない");
            Assert.That(hit.Action.Kind, Is.EqualTo(ActionKind.Hitstun));
        }

        [Test]
        public void AfterTheMissile_TheInfraredReloads_UntilItCanBeTouchedAgain()
        {
            var world = new SimWorld(Floor(), null, null, null, null, null, null, new[] { Tripwire() });
            world.AddCharacter(new CharacterConfig(), new Vector3(4f, Movement.HalfHeight, 0f), 1);
            Step(world, 1);
            StageTrap trap = world.Traps[0];
            Assert.That(StageTraps.TryGetReload(trap, world.Stage, 0, world.Tick, out _, out _), Is.False, "予告の間に待ちになった");
            Step(world, trap.ArmTicks);
            Assert.That(StageTraps.TryGetReload(trap, world.Stage, 0, world.Tick, out int first, out int total), Is.True, "撃っても待ちにならない");
            Assert.That(total, Is.EqualTo(trap.FlightTicks + trap.CooldownTicks));
            Assert.That(first, Is.EqualTo(total), "撃った瞬間に待ちの全体が残っていない");
            // 当たった人を離しておき、待ちが減っていって、終わると待ちでなくなる（また触れられる）。
            CharacterState away = world.GetState(0);
            away.Position = new Vector3(30f, Movement.HalfHeight, 0f);
            away.Velocity = Vector3.Zero;
            world.SetState(0, away);
            Step(world, 30);
            Assert.That(StageTraps.TryGetReload(trap, world.Stage, 0, world.Tick, out int later, out _), Is.True);
            Assert.That(later, Is.EqualTo(first - 30), "待ちが減らない");
            Step(world, later);
            Assert.That(StageTraps.TryGetReload(trap, world.Stage, 0, world.Tick, out _, out _), Is.False, "待ちが終わらない");
            Assert.That(world.Stage.TrapTickOf(0), Is.Zero, "待ちが終わっても触れられるようにならない");
        }

        [Test]
        public void TheBall_BouncesOffWallsAndCeilings_MuchHarderThanTheFloor()
        {
            // 床と、右の壁（x = 6）。右へまっすぐ投げたボールは壁でほとんど速さを失わずに跳ね返る。
            BoxTerrain room = new BoxTerrain().AddBox(-60f, -2f, 60f, 0f).AddBox(6f, 0f, 8f, 20f).AddBox(-60f, 12f, 60f, 14f);
            StageTrap wall = StageTrap.Pitcher(new Vector2(-4f, 6f), new Vector2(20f, 0f), 1200, 0, 0.8f, 10, 20f, 6f, 60);
            wall.Prepare(room);
            // 跳ね返ったティックの前後の、まるごと動いたティックの横の速さ。
            float before = 0f;
            float after = 0f;
            for (int age = 3; age + 2 < wall.Path.Count; age++)
            {
                if (wall.Path[age].X - wall.Path[age - 1].X < 0f)
                {
                    before = (wall.Path[age - 2].X - wall.Path[age - 3].X) * 60f;
                    after = (wall.Path[age + 1].X - wall.Path[age + 2].X) * 60f;
                    break;
                }
            }
            Assert.That(before, Is.GreaterThan(15f), "壁に当たらない");
            Assert.That(after, Is.GreaterThan(before * StageTrap.BallWallRestitution * 0.9f), "壁で大きく跳ね返らない");
            Assert.That(StageTrap.BallWallRestitution, Is.GreaterThan(StageTrap.BallRestitution), "壁が床より跳ね返らない");
            // 天井（y = 12）へまっすぐ上へ投げると、下向きに大きく跳ね返る。
            StageTrap ceiling = StageTrap.Pitcher(new Vector2(0f, 2f), new Vector2(0f, 30f), 1200, 0, 0.8f, 10, 20f, 6f, 60);
            ceiling.Prepare(room);
            int top = 1;
            while (top < ceiling.Path.Count && ceiling.Path[top].Y > ceiling.Path[top - 1].Y)
            {
                top++;
            }
            float down = (ceiling.Path[top - 1].Y - ceiling.Path[top].Y) * 60f;
            Assert.That(ceiling.Path[top - 1].Y, Is.GreaterThan(11f - 0.8f - 0.1f), "天井まで届かない");
            Assert.That(down, Is.GreaterThan(15f), "天井で大きく跳ね返らない");
        }

        [Test]
        public void TouchingTheBall_BouncesYouAwayLikeABumper_OnlyAFastBallKnocksCoinsOut()
        {
            // 床の上をゆっくり右へ転がるボール（当たる速さ 6 m/s より遅い）が、右に立っている人に触れる。
            StageTrap slow = StageTrap.Pitcher(new Vector2(-20f, 0.81f), new Vector2(5.5f, 0f), 1200, 0, 0.8f, 10, 20f, 6f, 60);
            var world = new SimWorld(Floor(), null, null, null, null, null, null, new[] { slow });
            world.AddCharacter(new CharacterConfig(), new Vector3(-17.5f, Movement.HalfHeight, 0f), 1);
            CharacterState start = world.GetState(0);
            start.Coins.Held = 50;
            world.SetState(0, start);
            float pushed = 0f;
            for (int t = 0; t < 180 && pushed <= 0f; t++)
            {
                Step(world, 1);
                if (world.GetState(0).Velocity.X > 10f)
                {
                    pushed = world.GetState(0).Velocity.X;
                }
            }
            CharacterState bumped = world.GetState(0);
            Assert.That(pushed, Is.GreaterThan(10f), "遅いボールに触れても弾き返されない");
            Assert.That(bumped.Combat.HazardHitCount, Is.Zero, "遅いボールで吹き飛んだ");
            Assert.That(bumped.Coins.Held, Is.EqualTo(50), "遅いボールでコインを落とした");
        }

        [Test]
        public void InvalidTraps_AreRejected()
        {
            Assert.Throws<ArgumentException>(() => StageTrap.Tripwire(new Vector2(1f, 0f), new Vector2(0f, 1f), Vector2.Zero, Vector2.UnitX, 10f, 5f,
                10, 10f, 0, 0, Vector2.One));
            Assert.Throws<ArgumentException>(() => StageTrap.Pitcher(Vector2.Zero, Vector2.One, 0, 0, 0.3f, 1, 1f, 0f, 0));
            Assert.Throws<ArgumentException>(() => new StageZone(StageZoneKind.Grab, -1f, -1f, 1f, 1f, Vector2.UnitY, 1f, 0f, default, Vector2.Zero));
        }
    
        // 鬼火の輪（2026-11-21）: 4 つの地点の間を秒速 12m で飛び、地点で 0.5 秒漂う。くぐると 30 枚。20〜30 秒でまた現れる。
        private static StageTrap Wisp()
        {
            return StageTrap.WispRing(new[] { new Vector2(-20f, 5f), new Vector2(0f, 12f), new Vector2(20f, 5f), new Vector2(0f, 2f) }, 12f, 30,
                new Vector2(1.2f, 1.5f), 30, 1200, 1800);
        }

        [Test]
        public void WispRing_FliesBetweenItsPoints_InAnOrderSetByTheSeed()
        {
            StageTrap wisp = Wisp();
            var visits = new System.Collections.Generic.List<int>();
            int last = -1;
            float fastest = 0f;
            bool seedMatters = false;
            for (int t = 0; t < 3600; t++)
            {
                Vector2 at = wisp.WispAt(t, 7);
                Assert.That(wisp.WispAt(t, 7), Is.EqualTo(at), "同じ種とティックで道のりが変わる");
                seedMatters |= Vector2.Distance(at, wisp.WispAt(t, 8)) > 1f;
                fastest = Math.Max(fastest, Vector2.Distance(at, wisp.WispAt(t + 1, 7)) * 60f);
                for (int w = 0; w < wisp.Waypoints.Count; w++)
                {
                    if (Vector2.Distance(at, wisp.Waypoints[w]) < 1e-3f && w != last)
                    {
                        visits.Add(w);
                        last = w;
                    }
                }
            }
            Assert.That(visits.Count, Is.GreaterThanOrEqualTo(8), "1 分で地点をあまり回らない");
            Assert.That(new System.Collections.Generic.HashSet<int>(visits).Count, Is.EqualTo(4), "飛び回る地点が偏る");
            Assert.That(fastest, Is.LessThanOrEqualTo(12f * 1.5f + 0.5f), "速すぎる");
            Assert.That(fastest, Is.GreaterThan(12f), "動き出して止まる途中の速さが出ない");
            Assert.That(seedMatters, Is.True, "試合の種で順番が変わらない");
            Assert.Throws<ArgumentException>(() => StageTrap.WispRing(new[] { Vector2.Zero }, 12f, 30, Vector2.One, 30, 60, 120), "地点 1 つで作れた");
        }

        [Test]
        public void WispRing_GivesCoinsToWhoPassesThroughIt_ThenComesBackAfter20To30Seconds()
        {
            var world = new SimWorld(Floor(), null, null, null, null, null, null, new[] { Wisp() });
            world.AddCharacter(new CharacterConfig(), new Vector3(-40f, Movement.HalfHeight, 0f), 1);
            StageTrap wisp = world.Traps[0];
            int seed = world.Rules.Seed;
            // 輪の次のティックの位置に置く（重力の影響の前に触れる）。
            void HoldAtTheRing()
            {
                Vector2 next = wisp.WispAt(world.Tick + 1, seed);
                CharacterState state = world.GetState(0);
                state.Position = new Vector3(next.X, next.Y, 0f);
                state.Velocity = Vector3.Zero;
                world.SetState(0, state);
            }
            HoldAtTheRing();
            Step(world, 1);
            int taken = world.Tick;
            Assert.That(world.GetState(0).Coins.Held, Is.EqualTo(30), "くぐっても 30 枚もらえない");
            Assert.That(world.Stage.TrapTickOf(0), Is.EqualTo(taken), "くぐったティックを覚えない");
            Assert.That(world.Stage.TrapOwnerOf(0), Is.EqualTo(0), "くぐった人を覚えない");
            Assert.That(world.Coins.Field.Generated, Is.EqualTo(30), "台帳の生成に入らない");
            Assert.That(world.Coins.Totals(new System.Collections.Generic.List<CharacterState> { world.GetState(0) }).IsConserved, Is.True, "コインの総量が合わない");

            // 消えている間は、輪の所にいてももらえない。
            int back = wisp.RespawnTickAfter(taken, seed);
            Assert.That(back - taken, Is.InRange(1200, 1800), "20〜30 秒でまた現れない");
            while (world.Tick < back - 2)
            {
                HoldAtTheRing();
                Step(world, 1);
            }
            Assert.That(world.GetState(0).Coins.Held, Is.EqualTo(30), "消えている間にもらえた");

            // 巻き戻し: くぐった人も戻る。
            var snapshot = new WorldSnapshot();
            world.SaveTo(snapshot);
            HoldAtTheRing();
            Step(world, 3);
            Assert.That(world.GetState(0).Coins.Held, Is.EqualTo(60), "また現れた輪をくぐってももらえない");
            Assert.That(world.Stage.TrapOwnerOf(0), Is.EqualTo(0));
            world.LoadFrom(snapshot);
            Assert.That(world.Stage.TrapTickOf(0), Is.EqualTo(taken), "巻き戻しで、くぐったティックが戻らない");
            Assert.That(world.Checksum(), Is.EqualTo(snapshot.Checksum()));
        }
}
}
