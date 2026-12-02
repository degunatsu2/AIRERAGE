using System.Numerics;
using Airerage.Core.Input;
using Airerage.Core.Movement;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;
using NUnit.Framework;

namespace Airerage.Core.Tests.Simulation
{
    /// <summary>
    /// 激流（StageZone.Torrent。路地裏の下水道の放流。2026-12-01 の 2 回目の要望）: 流されているときにワイヤーをつないでも梯子をつかんでも、
    /// 0.5 秒（StageZone.TorrentHoldTicks）しかこらえられず、過ぎると外れて流される。激流から出れば数え直す。
    /// </summary>
    public class TorrentTests
    {
        private const float FlowSpeed = 30f;
        private static readonly MovementTuning Movement = new MovementTuning();

        // 床（上面 y 0）、天井（下面 y 9。ワイヤーがつながる）、真ん中に梯子（x -0.6〜0.6、y 0〜12）。水（水面 y 5）と右への激流（y 0〜top）。
        private static SimWorld World(float torrentTop = 20f, bool torrent = true, float torrentMaxX = 200f)
        {
            BoxTerrain terrain = new BoxTerrain()
                .AddBox(-200f, -10f, 200f, 0f)
                .AddBox(-200f, 9f, 200f, 10f, attachable: true);
            var ladder = new StageZone(StageZoneKind.Ladder, -0.6f, 0f, 0.6f, 12f, Vector2.Zero, 14f, 8f);
            var water = new StageZone(StageZoneKind.Water, -200f, -1f, 200f, 5f, Vector2.Zero, 5f, 24f);
            var current = new StageZone(StageZoneKind.Gust, -200f, -1f, torrentMaxX, torrentTop, Vector2.UnitX, 90f, FlowSpeed, default, Vector2.Zero,
                torrent: torrent);
            var world = new SimWorld(terrain, new StageBounds(-150f, -20f, 150f, 40f), new[] { ladder, water, current });
            world.AddCharacter(new CharacterConfig(), new Vector3(0f, Movement.HalfHeight, 0f), 1);
            return world;
        }

        private static void Step(SimWorld world, int ticks, PlayerInput input = default)
        {
            for (int i = 0; i < ticks; i++)
            {
                world.Step(new[] { input });
            }
        }

        private static readonly PlayerInput Up = PlayerInput.FromAxes(0f, 1f, InputButtons.None);

        [Test]
        public void OnlyAGust_CanBeATorrent()
        {
            var water = new StageZone(StageZoneKind.Water, 0f, 0f, 1f, 1f, Vector2.Zero, 5f, 24f, default, Vector2.Zero, torrent: true);
            var gust = new StageZone(StageZoneKind.Gust, 0f, 0f, 1f, 1f, Vector2.UnitX, 5f, 24f, default, Vector2.Zero, torrent: true);
            Assert.That(water.Torrent, Is.False);
            Assert.That(gust.Torrent, Is.True);
            Assert.That(gust.At(30).Torrent, Is.True, "動かした写しで激流が消える");
            Assert.That(gust.WithOwnerTeam(2).Torrent, Is.True, "置いた人のチームを持たせた写しで激流が消える");
            Assert.That(gust, Is.Not.EqualTo(new StageZone(StageZoneKind.Gust, 0f, 0f, 1f, 1f, Vector2.UnitX, 5f, 24f, default, Vector2.Zero)));
        }

        [Test]
        public void TheThief_CannotSnatchATorrent()
        {
            // 放流の激流（周期のある風）は THIEF の Q で奪えない（2026-12-02 の要望）。激流でない周期の風（つむじ風）は今までどおり奪える。
            var timing = new StageZoneTiming(600, 120, 0, 0, 60);
            var torrent = new StageZone(StageZoneKind.Gust, 0f, 0f, 1f, 1f, Vector2.UnitX, 90f, 24f, timing, Vector2.Zero, torrent: true);
            var whirl = new StageZone(StageZoneKind.Gust, 0f, 0f, 1f, 1f, Vector2.UnitX, 90f, 24f, timing, Vector2.Zero);
            var flood = new StageZone(StageZoneKind.Water, 0f, 0f, 1f, 1f, Vector2.Zero, 5f, 24f, timing, Vector2.Zero);
            Assert.That(Airerage.Core.Skills.ThiefRules.IsStealable(torrent), Is.False, "放流の激流を奪える");
            Assert.That(Airerage.Core.Skills.ThiefRules.IsStealable(flood), Is.False, "放流の水を奪える");
            Assert.That(Airerage.Core.Skills.ThiefRules.IsStealable(whirl), Is.True, "つむじ風を奪えなくなった");
        }

        [Test]
        public void HoldingTheLadder_InATorrent_OnlyLastsHalfASecond()
        {
            SimWorld world = World();
            // つかまってから 0.5 秒の少し前までは、梯子の真ん中にとどまる。
            Step(world, 2, Up);
            Assert.That(world.GetState(0).OnLadder, Is.True, "梯子につかまれない");
            Step(world, StageZone.TorrentHoldTicks - 4);
            CharacterState state = world.GetState(0);
            Assert.That(state.OnLadder, Is.True, "0.5 秒たつ前に梯子から離れた");
            Assert.That(state.Position.X, Is.EqualTo(0f).Within(0.3f), "つかまっている間に流された");
            Assert.That(state.TorrentHoldTicks, Is.GreaterThan(StageZone.TorrentHoldTicks / 2));
            // 0.5 秒で離れて流され、上下を押しても激流の中ではつかまり直せない。
            Step(world, 4);
            Assert.That(world.GetState(0).OnLadder, Is.False, "0.5 秒たっても梯子から離れない");
            Step(world, 20, Up);
            state = world.GetState(0);
            Assert.That(state.OnLadder, Is.False, "激流の中で梯子につかまり直せた");
            Assert.That(state.Position.X, Is.GreaterThan(3f), "梯子から離れた後に流されない");
        }

        [Test]
        public void AWireAttachedInATorrent_IsReleasedAfterHalfASecond()
        {
            SimWorld world = World();
            PlayerInput fire = PlayerInput.FromAxes(0f, 0f, InputButtons.Wire).WithAim(Vector2.UnitY);
            for (int t = 0; t < 30 && world.GetState(0).Wire.Phase != WirePhase.Attached; t++)
            {
                Step(world, 1, fire);
            }
            Assert.That(world.GetState(0).Wire.Phase, Is.EqualTo(WirePhase.Attached), "天井につながらない");
            Step(world, StageZone.TorrentHoldTicks - 3, fire);
            Assert.That(world.GetState(0).Wire.Phase, Is.EqualTo(WirePhase.Attached), "0.5 秒たつ前に外れた");
            Step(world, 4, fire);
            CharacterState state = world.GetState(0);
            Assert.That(state.Wire.Phase, Is.Not.EqualTo(WirePhase.Attached), "0.5 秒たっても外れない");
            Assert.That(state.Wire.LastReleaseReason, Is.EqualTo(WireReleaseReason.Torrent));
        }

        [Test]
        public void ClimbingOutOfTheTorrent_InTime_LetsYouKeepHolding()
        {
            // 激流は y 4 まで。すぐ上れば 0.5 秒のうちに抜けて、そのまま梯子につかまっていられる（抜けたら数え直す）。
            SimWorld world = World(torrentTop: 4f);
            Step(world, 40, Up);
            CharacterState state = world.GetState(0);
            Assert.That(state.OnLadder, Is.True, "激流を抜けても梯子につかまっていない");
            Assert.That(state.Position.Y - Movement.HalfHeight, Is.GreaterThan(4f), "激流を抜けていない");
            Assert.That(state.TorrentHoldTicks, Is.EqualTo(0), "激流を抜けても数え直さない");
            Step(world, 60);
            Assert.That(world.GetState(0).OnLadder, Is.True, "激流の外で梯子から離れた");
        }

        [Test]
        public void AnOrdinaryCurrent_DoesNotLimitHolding()
        {
            SimWorld world = World(torrent: false);
            Step(world, 2, Up);
            Step(world, StageZone.TorrentHoldTicks * 3);
            CharacterState state = world.GetState(0);
            Assert.That(state.OnLadder, Is.True, "激流でない流れでも梯子から離れた");
            Assert.That(state.TorrentHoldTicks, Is.EqualTo(0));
        }
    }
}
