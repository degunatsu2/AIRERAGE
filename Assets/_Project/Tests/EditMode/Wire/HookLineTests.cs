using System.Numerics;
using Airerage.Core.Physics;
using Airerage.Core.Tests.Support;
using Airerage.Core.Wire;
using NUnit.Framework;

namespace Airerage.Core.Tests.Wire
{
    /// <summary>
    /// フックだけが掛かる線（BoxTerrain.HookLine。からくり屋敷の屋根の輪郭。2026-12-08 の要望）: ワイヤーはどちらの側からも掛かってつながり、
    /// 人とロープと地形の当たりは通り抜ける。
    /// </summary>
    public class HookLineTests
    {
        // 屋根の輪郭のような閉じた形（下の辺 y 4、上の辺 y 9、左右 ±5）。
        private static BoxTerrain WithRoof()
        {
            return TestArenas.Ground()
                .AddHookLine(-5f, 4f, 5f, 4f)
                .AddHookLine(5f, 4f, 5f, 9f)
                .AddHookLine(5f, 9f, -5f, 9f)
                .AddHookLine(-5f, 9f, -5f, 4f);
        }

        [Test]
        public void ARayFromBelow_CatchesTheLowerEdge_AndTheSolidQueriesIgnoreTheLines()
        {
            BoxTerrain terrain = WithRoof();
            Assert.That(terrain.RaycastHook(new Vector3(0f, 1f, 0f), Vector3.UnitY, 20f, out CastHit hit), Is.True);
            Assert.That(hit.Point.Y, Is.EqualTo(4f).Within(1e-4f));
            Assert.That(hit.Distance, Is.EqualTo(3f).Within(1e-4f));
            Assert.That(hit.Normal.Y, Is.EqualTo(-1f).Within(1e-4f), "面の向きが撃った側でない");
            Assert.That(hit.Attachable, Is.True);
            Assert.That(hit.Body, Is.EqualTo(0));

            Assert.That(terrain.Raycast(new Vector3(0f, 1f, 0f), Vector3.UnitY, 20f, out _), Is.False, "線が地形の当たりに入っている");
            Assert.That(terrain.IsOverlapping(new Vector3(0f, 4f, 0f), new Vector3(0.4f, 0.9f, 0.4f)), Is.False);
            Assert.That(terrain.SweepBox(new Vector3(0f, 2f, 0f), new Vector3(0.4f, 0.9f, 0.4f), new Vector3(0f, 10f, 0f), out _), Is.False);
            Assert.That(terrain.RopeCorners.Count, Is.EqualTo(TestArenas.Ground().RopeCorners.Count), "線の角にロープが巻き付く");
        }

        [Test]
        public void FromInsideTheOutline_TheHookCatchesTheEdgeItLeavesThrough()
        {
            BoxTerrain terrain = WithRoof();
            var inside = new Vector3(1f, 6f, 0f);
            Assert.That(terrain.RaycastHook(inside, Vector3.UnitY, 20f, out CastHit up), Is.True);
            Assert.That(up.Point.Y, Is.EqualTo(9f).Within(1e-4f), "上へ撃つと上の辺（棟）に掛からない");
            Assert.That(up.Normal.Y, Is.EqualTo(-1f).Within(1e-4f));
            Assert.That(terrain.RaycastHook(inside, Vector3.UnitX, 20f, out CastHit right), Is.True);
            Assert.That(right.Point.X, Is.EqualTo(5f).Within(1e-4f));
            Assert.That(terrain.RaycastHook(inside, -Vector3.UnitY, 20f, out CastHit down), Is.True);
            Assert.That(down.Point.Y, Is.EqualTo(4f).Within(1e-4f), "下へ撃つと下の辺（軒）に掛からない");
        }

        [Test]
        public void TheNearerOfTheGroundAndTheLine_Wins_AndOutOfReachMisses()
        {
            BoxTerrain terrain = WithRoof().AddBox(-20f, 3f, 20f, 3.2f);
            Assert.That(terrain.RaycastHook(new Vector3(0f, 1f, 0f), Vector3.UnitY, 20f, out CastHit hit), Is.True);
            Assert.That(hit.Point.Y, Is.EqualTo(3f).Within(1e-4f), "手前の地形より奥の線に掛かった");

            Assert.That(WithRoof().RaycastHook(new Vector3(0f, 1f, 0f), Vector3.UnitY, 2.5f, out _), Is.False, "届かない線に掛かった");
            Assert.That(WithRoof().RaycastHook(new Vector3(-8f, 1f, 0f), Vector3.UnitY, 20f, out _), Is.False, "線の端の外に掛かった");
        }

        [Test]
        public void TheWire_AttachesToTheRoofLine_AndThePlayerFliesThroughIt()
        {
            var harness = new SimHarness(WithRoof());
            harness.StepUntil(s => s.Wire.Phase == WirePhase.Attached, Inputs.Wire(0f, 1f), 30);
            Assert.That(harness.State.Wire.Anchor.Y, Is.EqualTo(4f).Within(1e-3f), "屋根の軒の線につながらない");
            Assert.That(harness.State.Wire.AnchorBody, Is.EqualTo(0));

            // 巻き取って上がると、線（屋根）を通り抜けて上へ出られる（足場にならない）。
            var climb = new SimHarness(WithRoof(), spawn: new Vector3(0f, 6f, 0f));
            var launched = climb.State;
            launched.Velocity = new Vector3(0f, 20f, 0f);
            launched.Grounded = false;
            climb.State = launched;
            float highest = climb.State.Position.Y;
            for (int i = 0; i < 40; i++)
            {
                climb.Step(Inputs.None);
                highest = System.Math.Max(highest, climb.State.Position.Y);
            }
            Assert.That(highest, Is.GreaterThan(10f), "屋根の輪郭（上の辺）に止められた");
        }
    }
}
