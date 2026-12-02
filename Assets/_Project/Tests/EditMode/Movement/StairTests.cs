using System.Numerics;
using Airerage.Core.Input;
using Airerage.Core.Movement;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using NUnit.Framework;

namespace Airerage.Core.Tests.Movement
{
    /// <summary>
    /// 階段の段（BoxTerrain の step。秋の森の斜めのゲートウェイ。2026-12-02 の要望）: 歩いて当たると乗り越えて上り、下りでは段の上の面へ
    /// 下ろされて立ったまま進む。段でない同じ形の箱は、今までどおり壁として止まる。
    /// </summary>
    public class StairTests
    {
        private const float Rise = 0.25f;
        private const float Run = 0.75f;
        private const int Steps = 16;
        private static readonly MovementTuning Movement = new MovementTuning();

        // 床（上面 y 0）と、x 2 から右へ上る階段（段 i の上面は (i + 1) × Rise、厚さ 0.35）。
        private static SimWorld World(bool step, float startX)
        {
            var terrain = new BoxTerrain().AddBox(-40f, -10f, 40f, 0f);
            for (int i = 0; i < Steps; i++)
            {
                float top = (i + 1) * Rise;
                terrain.AddBox(2f + i * Run, top - 0.35f, 2f + (i + 1) * Run, top, step: step);
            }
            // 階段の上の踊り場。
            terrain.AddBox(2f + Steps * Run, Steps * Rise - 0.35f, 2f + Steps * Run + 6f, Steps * Rise, step: step);
            var world = new SimWorld(terrain, new StageBounds(-60f, -20f, 60f, 40f), new StageZone[0]);
            float floor = startX > 2f + Steps * Run ? Steps * Rise : 0f;
            world.AddCharacter(new CharacterConfig(), new Vector3(startX, floor + Movement.HalfHeight + 0.01f, 0f), 1);
            return world;
        }

        private static void Walk(SimWorld world, float dirX, int ticks)
        {
            PlayerInput input = PlayerInput.FromAxes(dirX, 0f, InputButtons.None);
            for (int i = 0; i < ticks; i++)
            {
                world.Step(new[] { input });
            }
        }

        [Test]
        public void WalkingIntoStairs_ClimbsThem()
        {
            SimWorld world = World(step: true, startX: -2f);
            // 9.5 m/s でおよそ 1.9 秒（踊り場の端より手前で止まる）。
            Walk(world, 1f, 115);
            CharacterState state = world.GetState(0);
            Assert.That(state.Position.X, Is.GreaterThan(2f + Steps * Run).And.LessThan(2f + Steps * Run + 6f), "階段を上りきれない");
            Assert.That(state.Position.Y - Movement.HalfHeight, Is.EqualTo(Steps * Rise).Within(0.05f), "踊り場に立っていない");
            Assert.That(state.Grounded, Is.True);
        }

        [Test]
        public void WalkingDownStairs_StaysOnThem()
        {
            SimWorld world = World(step: true, startX: 2f + Steps * Run + 4f);
            Walk(world, 0f, 5);
            int airborne = 0;
            for (int i = 0; i < 130; i++)
            {
                Walk(world, -1f, 1);
                CharacterState s = world.GetState(0);
                if (s.Position.X > 2.5f && s.Position.X < 2f + Steps * Run - 0.5f && !s.Grounded)
                {
                    airborne++;
                }
            }
            Assert.That(airborne, Is.LessThanOrEqualTo(2), "階段を下りる間に浮いている");
            Assert.That(world.GetState(0).Position.X, Is.LessThan(2f), "階段を下りきれない");
        }

        [Test]
        public void OrdinaryBoxes_OfTheSameShape_StillBlock()
        {
            SimWorld world = World(step: false, startX: -2f);
            Walk(world, 1f, 150);
            Assert.That(world.GetState(0).Position.X, Is.LessThan(2f), "段でない箱を乗り越えた");
        }
    }
}
