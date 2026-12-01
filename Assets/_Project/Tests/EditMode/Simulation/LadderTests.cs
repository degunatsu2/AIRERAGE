using System.Numerics;
using Airerage.Core.Input;
using Airerage.Core.Movement;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using NUnit.Framework;

namespace Airerage.Core.Tests.Simulation
{
    /// <summary>
    /// 梯子（StageZoneKind.Ladder。ユーザーの要望、2026-11-30: 路地裏と下水道のマンホールの梯子。梯子に重なって上下を押すと高速で
    /// 上り下りできる。2026-12-01: ほかの操作をしない限り、その場につかまったまま止まる）。
    /// </summary>
    public class LadderTests
    {
        private const float ClimbSpeed = 14f;
        private const float StreetTop = 0f;
        private const float SewerFloor = -12f;
        private static readonly MovementTuning Movement = new MovementTuning();

        // 下水道の床（y -12）と、マンホールの穴（x -0.8〜0.8）のある通り（上面 y 0。厚さ 2）。穴の中に梯子（下水道の床から通りの上 1m まで）。
        private static SimWorld World(float ladderX = 0f)
        {
            BoxTerrain terrain = new BoxTerrain()
                .AddBox(-30f, SewerFloor - 2f, 30f, SewerFloor)
                .AddBox(-30f, StreetTop - 2f, -0.8f, StreetTop)
                .AddBox(0.8f, StreetTop - 2f, 30f, StreetTop);
            var ladder = new StageZone(StageZoneKind.Ladder, ladderX - 0.6f, SewerFloor, ladderX + 0.6f, StreetTop + 1f, Vector2.Zero, ClimbSpeed, 8f);
            var world = new SimWorld(terrain, new StageBounds(-50f, -30f, 50f, 40f), new[] { ladder });
            world.AddCharacter(new CharacterConfig(), new Vector3(0f, SewerFloor + Movement.HalfHeight, 0f), 1);
            return world;
        }

        private static void Step(SimWorld world, int ticks, PlayerInput input = default)
        {
            for (int i = 0; i < ticks; i++)
            {
                world.Step(new[] { input });
            }
        }

        private static void Place(SimWorld world, Vector3 position)
        {
            CharacterState state = world.GetState(0);
            state.Position = position;
            state.Velocity = Vector3.Zero;
            world.SetState(0, state);
        }

        [Test]
        public void HoldingUp_ClimbsOutOfTheManhole_Fast_AndPopsOntoTheStreet()
        {
            SimWorld world = World();
            Step(world, 5);
            Assert.That(world.GetState(0).Grounded, Is.True);
            Step(world, 3, PlayerInput.FromAxes(0f, 1f, InputButtons.None));
            Assert.That(world.GetState(0).Velocity.Y, Is.EqualTo(ClimbSpeed).Within(0.01f), "梯子を上る速さ");
            // 12m を 14 m/s で上る（1 秒かからない）。上りきったら勢いで通りより上に出る。
            Step(world, 60, PlayerInput.FromAxes(0f, 1f, InputButtons.None));
            CharacterState state = world.GetState(0);
            Assert.That(state.Position.Y - Movement.HalfHeight, Is.GreaterThan(StreetTop + 1f), "マンホールから出られない");
            // 手を離して横へ動けば、通りに降りる。
            Step(world, 90, PlayerInput.FromAxes(1f, 0f, InputButtons.None));
            state = world.GetState(0);
            Assert.That(state.Grounded, Is.True, "通りに降りない");
            Assert.That(state.Position.Y, Is.EqualTo(StreetTop + Movement.HalfHeight).Within(0.05f));
        }

        [Test]
        public void HoldingDown_ClimbsDownIntoTheSewer_Fast()
        {
            SimWorld world = World();
            Place(world, new Vector3(0f, StreetTop + Movement.HalfHeight + 0.2f, 0f));
            Step(world, 2, PlayerInput.FromAxes(0f, -1f, InputButtons.None));
            Assert.That(world.GetState(0).Velocity.Y, Is.EqualTo(-ClimbSpeed).Within(0.01f), "梯子を下りる速さ");
            Step(world, 60, PlayerInput.FromAxes(0f, -1f, InputButtons.None));
            CharacterState state = world.GetState(0);
            Assert.That(state.Grounded, Is.True, "下水道の床に着かない");
            Assert.That(state.Position.Y, Is.EqualTo(SewerFloor + Movement.HalfHeight).Within(0.05f));
        }

        [Test]
        public void Climbing_PullsYouToTheMiddleOfTheLadder()
        {
            SimWorld world = World(0.3f);
            Place(world, new Vector3(-0.4f, SewerFloor + Movement.HalfHeight + 3f, 0f));
            Step(world, 20, PlayerInput.FromAxes(0.2f, 1f, InputButtons.None));
            Assert.That(world.GetState(0).Position.X, Is.EqualTo(0.3f).Within(0.05f), "梯子の真ん中へ寄らない");
        }

        [Test]
        public void WithoutUpOrDown_YouDoNotHoldOn_AndFallAsUsual()
        {
            SimWorld world = World();
            Place(world, new Vector3(0f, SewerFloor + Movement.HalfHeight + 6f, 0f));
            Step(world, 10, PlayerInput.FromAxes(1f, 0f, InputButtons.None));
            Assert.That(world.GetState(0).Velocity.Y, Is.LessThan(-1f), "上下を押していないのに梯子につかまる");
        }

        [Test]
        public void Climbing_RestoresTheAirJump()
        {
            SimWorld world = World();
            CharacterState state = world.GetState(0);
            state.Position = new Vector3(0f, SewerFloor + Movement.HalfHeight + 4f, 0f);
            state.AirJumpsUsed = Movement.AirJumps;
            state.Grounded = false;
            world.SetState(0, state);
            Step(world, 2, PlayerInput.FromAxes(0f, 1f, InputButtons.None));
            Assert.That(world.GetState(0).AirJumpsUsed, Is.EqualTo(0), "空中ジャンプが戻らない");
        }

        [Test]
        public void AwayFromTheLadder_UpDoesNothing()
        {
            SimWorld world = World();
            Place(world, new Vector3(10f, SewerFloor + Movement.HalfHeight, 0f));
            Step(world, 10, PlayerInput.FromAxes(0f, 1f, InputButtons.None));
            Assert.That(world.GetState(0).Position.Y, Is.EqualTo(SewerFloor + Movement.HalfHeight).Within(0.05f), "梯子のない所で上る");
        }

        // 梯子の途中で上を少し押してつかまる。
        private static void GrabMidway(SimWorld world)
        {
            Place(world, new Vector3(0f, SewerFloor + Movement.HalfHeight + 5f, 0f));
            Step(world, 3, PlayerInput.FromAxes(0f, 1f, InputButtons.None));
            Assert.That(world.GetState(0).OnLadder, Is.True, "梯子につかまらない");
        }

        [Test]
        public void AfterGrabbing_LettingGoOfTheStick_HoldsYouInPlace()
        {
            SimWorld world = World();
            GrabMidway(world);
            float y = world.GetState(0).Position.Y;
            Step(world, 120);
            CharacterState state = world.GetState(0);
            Assert.That(state.OnLadder, Is.True, "何もしていないのに梯子から離れる");
            Assert.That(state.Position.Y, Is.EqualTo(y).Within(0.001f), "つかまったまま止まらない");
            Assert.That(state.Velocity.Y, Is.EqualTo(0f), "止まっている間に落ちる");
        }

        [Test]
        public void Jumping_LetsGoOfTheLadder()
        {
            SimWorld world = World();
            GrabMidway(world);
            Step(world, 1, PlayerInput.FromAxes(0f, 0f, InputButtons.Jump));
            Step(world, 40);
            CharacterState state = world.GetState(0);
            Assert.That(state.OnLadder, Is.False, "跳んでも梯子から離れない");
            Assert.That(state.Velocity.Y, Is.LessThan(0f), "離れた後に落ちない");
        }

        [Test]
        public void PushingSideways_LetsGoOfTheLadder()
        {
            SimWorld world = World();
            GrabMidway(world);
            Step(world, 2, PlayerInput.FromAxes(1f, 0f, InputButtons.None));
            Assert.That(world.GetState(0).OnLadder, Is.False, "横へ倒しても梯子から離れない");
            // つかまる前に上っていた勢いが残るので、少し待ってから見る。
            Step(world, 40);
            Assert.That(world.GetState(0).Velocity.Y, Is.LessThan(0f), "離れた後に落ちない");
        }

        [Test]
        public void Attacking_LetsGoOfTheLadder()
        {
            SimWorld world = World();
            GrabMidway(world);
            Step(world, 1, PlayerInput.FromAxes(0f, 0f, InputButtons.Attack));
            Assert.That(world.GetState(0).OnLadder, Is.False, "攻撃しても梯子から離れない");
        }

        [Test]
        public void StandingOnTheFloorWithoutUpOrDown_IsNotHoldingTheLadder()
        {
            SimWorld world = World();
            Step(world, 5);
            Step(world, 2, PlayerInput.FromAxes(0f, -1f, InputButtons.None));
            Step(world, 2);
            CharacterState state = world.GetState(0);
            Assert.That(state.Grounded, Is.True);
            Assert.That(state.OnLadder, Is.False, "床に立って何もしていないのに梯子につかまっている");
        }
    }
}
