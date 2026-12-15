using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Common;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using NUnit.Framework;

namespace Airerage.Core.Tests.Match
{
    /// <summary>カスタムルール（M-1）とステージの危険の ON/OFF（M-2。docs/23_quality_up_plan.md 6.5）、連鎖と溜めの ON/OFF（6.6）。</summary>
    public class CustomRulesTests
    {
        [Test]
        public void Standard_KeepsTheCurrentRules()
        {
            var expected = new MatchRules();
            var rules = new MatchRules();
            CustomRules.Standard.ApplyTo(rules);

            Assert.That(rules.DurationTicks, Is.EqualTo(expected.DurationTicks));
            Assert.That(rules.RespawnDelayTicks, Is.EqualTo(expected.RespawnDelayTicks));
            Assert.That(rules.CoinSpawnIntervalTicks, Is.EqualTo(expected.CoinSpawnIntervalTicks));
            Assert.That(rules.KoRewardBase, Is.EqualTo(expected.KoRewardBase));
            Assert.That(rules.KoRewardPerRank, Is.EqualTo(expected.KoRewardPerRank));
            Assert.That(rules.KoRewardMaxBonus, Is.EqualTo(expected.KoRewardMaxBonus));
            Assert.That(rules.HitDropPercent, Is.EqualTo(expected.HitDropPercent));
            Assert.That(rules.HitDropMax, Is.EqualTo(expected.HitDropMax));
            Assert.That(rules.CatchUpGaugeRank2, Is.EqualTo(expected.CatchUpGaugeRank2));
            Assert.That(rules.CatchUpGaugeRank3, Is.EqualTo(expected.CatchUpGaugeRank3));
            Assert.That(rules.CatchUpGaugeRank4, Is.EqualTo(expected.CatchUpGaugeRank4));
            Assert.That(rules.WantedHeldCoins, Is.EqualTo(expected.WantedHeldCoins));
            Assert.That(rules.StageHazards, Is.True);
            Assert.That(rules.CoinChain, Is.True);
            Assert.That(rules.KoCharge, Is.True);
            Assert.That(rules.Game, Is.EqualTo(MatchGame.Coins));
            Assert.That(rules.MissionTargetPoints, Is.EqualTo(expected.MissionTargetPoints));
            Assert.That(rules.MissionStartSeconds, Is.EqualTo(expected.MissionStartSeconds));
            Assert.That(rules.MissionShortenEvery, Is.EqualTo(expected.MissionShortenEvery));
            Assert.That(rules.MissionMinSeconds, Is.EqualTo(expected.MissionMinSeconds));
            Assert.That(CustomRules.Standard.ChangedCount(), Is.EqualTo(0));
        }

        [Test]
        public void ApplyTo_SetsEveryRow_AndKeepsTheRulesValid()
        {
            var custom = new CustomRules
            {
                Time = 5, Respawn = 0, CoinRespawn = 2, KoReward = 0, HitDrop = 3, CatchUp = 0, Wanted = false, Hazards = false, CoinChain = false,
                KoCharge = false, MissionTarget = 0, MissionStart = 8, MissionShorten = 5, MissionMin = 6,
            };
            var rules = new MatchRules();
            custom.ApplyTo(rules);

            Assert.That(rules.DurationTicks, Is.EqualTo(10 * 60 * SimTime.TicksPerSecond));
            Assert.That(rules.RespawnDelayTicks, Is.EqualTo(2 * SimTime.TicksPerSecond));
            Assert.That(rules.CoinSpawnIntervalTicks, Is.EqualTo(15 * SimTime.TicksPerSecond));
            Assert.That(rules.KoRewardBase, Is.EqualTo(0));
            Assert.That(rules.KoRewardMaxBonus, Is.EqualTo(0));
            Assert.That(rules.HitDropPercent, Is.EqualTo(20));
            Assert.That(rules.CatchUpGaugeRank4, Is.EqualTo(0));
            Assert.That(CatchUpRules.IsWanted(rules, 100000), Is.False, "WANTED を切ったら、どれだけ持っていても WANTED にならない");
            Assert.That(rules.StageHazards, Is.False);
            Assert.That(rules.CoinChain, Is.False);
            Assert.That(rules.KoCharge, Is.False);
            Assert.That(rules.Game, Is.EqualTo(MatchGame.Coins), "勝ち方は変えていない");
            Assert.That(rules.MissionTargetPoints, Is.EqualTo(1));
            Assert.That(rules.MissionStartSeconds, Is.EqualTo(20));
            Assert.That(rules.MissionShortenEvery, Is.EqualTo(CustomRules.NeverShorten), "OFF は短くならない");
            Assert.That(rules.MissionMinSeconds, Is.EqualTo(10));
            Assert.That(rules.Validate().Errors, Is.Empty);
            Assert.That(custom.ChangedCount(), Is.EqualTo(CustomRules.RowCount - 1));
        }

        [Test]
        public void ApplyTo_MissionSurvival_TurnsOffTheTimeLimit_AndKeepsTheMinimumBelowTheStart()
        {
            var custom = new CustomRules { Missions = true, MissionStart = 0, MissionMin = 6 };
            var rules = new MatchRules();
            custom.ApplyTo(rules);

            Assert.That(rules.Game, Is.EqualTo(MatchGame.Missions));
            Assert.That(rules.IsMissions, Is.True);
            Assert.That(rules.DurationTicks, Is.EqualTo(0), "ミッションサバイバルは、だれかが勝ちのポイントに届くまで続く");
            Assert.That(rules.MissionStartSeconds, Is.EqualTo(5));
            Assert.That(rules.MissionMinSeconds, Is.EqualTo(5), "いちばん短い値は 1 問目より長くしない");
            Assert.That(rules.Validate().Errors, Is.Empty);
            Assert.That(custom.Label(10), Is.EqualTo("MISSION"));
            Assert.That(custom.Label(11), Is.EqualTo("3 PTS"));
            Assert.That(custom.Label(13), Is.EqualTo("EVERY 2"));
        }

        [Test]
        public void ApplyTo_KeepsAnUntimedMatchUntimed()
        {
            var rules = new MatchRules { DurationTicks = 0 };
            new CustomRules { Time = 0 }.ApplyTo(rules);

            Assert.That(rules.DurationTicks, Is.EqualTo(0), "ネットワーク対戦の TIME LIMIT: OFF は時間の制限を入れない");
        }

        [Test]
        public void Step_WrapsAround_AndLabelsFollow()
        {
            var rules = new CustomRules();
            rules.Step(0, -1);
            Assert.That(rules.Label(0), Is.EqualTo("2:00"));
            rules.Step(0, -1);
            Assert.That(rules.Label(0), Is.EqualTo("10:00"), "端から反対の端へ回る");
            rules.Step(3, 1);
            Assert.That(rules.Label(3), Is.EqualTo("HIGH"));
            rules.Step(3, 1);
            Assert.That(rules.Label(3), Is.EqualTo("OFF"));
            rules.Step(7, 1);
            Assert.That(rules.Label(7), Is.EqualTo("OFF"));
            rules.Step(9, -1);
            Assert.That(rules.Label(9), Is.EqualTo("OFF"));
            rules.Step(9, 2);
            Assert.That(rules.Label(9), Is.EqualTo("OFF"), "2 つ進めたら同じ");
            rules.Step(10, 1);
            Assert.That(rules.Label(10), Is.EqualTo("MISSION"));
            rules.Step(13, -2);
            Assert.That(rules.Label(13), Is.EqualTo("OFF"), "2 問ごとから 2 つ戻すと OFF（端から反対の端へ）");
            Assert.Throws<ArgumentOutOfRangeException>(() => rules.Step(CustomRules.RowCount, 1));
        }

        [Test]
        public void Bytes_RoundTrip_AndRejectBrokenValues()
        {
            var custom = new CustomRules
            {
                Time = 4, Respawn = 2, CoinRespawn = 0, KoReward = 3, HitDrop = 1, CatchUp = 0, Wanted = false, Hazards = false, CoinChain = false,
                Missions = true, MissionTarget = 4, MissionStart = 2, MissionShorten = 3, MissionMin = 1,
            };
            byte[] data = custom.ToBytes();
            Assert.That(data, Has.Length.EqualTo(CustomRules.RowCount));
            var padded = new byte[data.Length + 3];
            Array.Copy(data, 0, padded, 3, data.Length);

            Assert.That(CustomRules.FromBytes(padded, 3), Is.EqualTo(custom));
            Assert.Throws<FormatException>(() => CustomRules.FromBytes(data, 1), "途中で切れたメッセージ");
            byte[] broken = custom.ToBytes();
            broken[0] = 99;
            Assert.Throws<FormatException>(() => CustomRules.FromBytes(broken, 0), "範囲の外の番号");
            broken = custom.ToBytes();
            broken[7] = 2;
            Assert.Throws<FormatException>(() => CustomRules.FromBytes(broken, 0), "ON/OFF に 0・1 以外");
            broken = custom.ToBytes();
            broken[9] = 5;
            Assert.Throws<FormatException>(() => CustomRules.FromBytes(broken, 0), "KO CHARGE に 0・1 以外");
            broken = custom.ToBytes();
            broken[10] = 3;
            Assert.Throws<FormatException>(() => CustomRules.FromBytes(broken, 0), "勝ち方に 0・1 以外");
            broken = custom.ToBytes();
            broken[12] = 40;
            Assert.Throws<FormatException>(() => CustomRules.FromBytes(broken, 0), "ミッションの秒数の番号が範囲の外");
        }

        [Test]
        public void Normalized_FixesOutOfRangeSavedValues()
        {
            var saved = new CustomRules { Time = 40, Respawn = -3 };
            CustomRules fixedRules = saved.Normalized();

            Assert.That(fixedRules.Time, Is.EqualTo(CustomRules.TimeMinutes.Length - 1));
            Assert.That(fixedRules.Respawn, Is.EqualTo(0));
        }

        [Test]
        public void HazardsOff_LeavesOutDangerousZonesAndTraps_ButKeepsMovementGimmicks()
        {
            var zones = new List<StageZone>
            {
                new StageZone(StageZoneKind.JumpPad, -1f, 0f, 1f, 0.3f, Vector2.UnitY, 20f),
                new StageZone(StageZoneKind.Hazard, -2f, 0f, 2f, 4f, Vector2.UnitY, 60f, 0f, new StageZoneTiming(600, 10, 590), Vector2.Zero, 4f),
                new StageZone(StageZoneKind.Blizzard, 10f, 0f, 20f, 8f, Vector2.UnitX, 10f, 0f, new StageZoneTiming(600, 120, 0), Vector2.Zero),
                new StageZone(StageZoneKind.Water, -30f, -10f, 30f, -2f, Vector2.Zero, 5f, 20f),
                new StageZone(StageZoneKind.Water, -30f, -2f, 30f, 3f, Vector2.Zero, 5f, 20f, 2400, 480, 0, Vector2.Zero),
                new StageZone(StageZoneKind.Updraft, 4f, 0f, 6f, 12f, Vector2.Zero, 40f, 8f),
            };
            var traps = new List<StageTrap>
            {
                StageTrap.Pitcher(new Vector2(-20f, 1f), new Vector2(16f, 14f), 1200, 0, 0.35f, 10, 20f, 6f, 90),
            };

            SimWorld on = World(zones, traps, true);
            SimWorld off = World(zones, traps, false);

            Assert.That(on.Zones.Count, Is.EqualTo(zones.Count));
            Assert.That(on.Traps.Count, Is.EqualTo(1));
            Assert.That(off.Zones.Count, Is.EqualTo(3), "ジャンプ台・いつもある水・上昇気流だけが残る");
            foreach (StageZone zone in off.Zones)
            {
                Assert.That(StageHazardRules.IsHazard(zone), Is.False, zone.Kind.ToString());
            }
            Assert.That(off.Traps.Count, Is.EqualTo(0), "ピッチャーマシンは人を攻撃する仕掛け");
        }

        [Test]
        public void HazardKinds_KeepTheFriendlyTraps()
        {
            Assert.That(StageHazardRules.IsHazard(StageTrapKind.Otter), Is.True);
            Assert.That(StageHazardRules.IsHazard(StageTrapKind.Koi), Is.True);
            Assert.That(StageHazardRules.IsHazard(StageTrapKind.Bird), Is.False, "アオサギの足はアンカー");
            Assert.That(StageHazardRules.IsHazard(StageTrapKind.WispRing), Is.False, "鬼火の輪はコインをくれる");
            Assert.That(StageHazardRules.IsHazard(StageTrapKind.WoodenDummy), Is.False, "木人は攻撃したときだけ動く");
        }

        [Test]
        public void HazardsOff_StaysDeterministic()
        {
            var zones = new List<StageZone>
            {
                new StageZone(StageZoneKind.Hazard, -2f, 0f, 2f, 4f, Vector2.UnitY, 60f, 0f, new StageZoneTiming(120, 30, 0), Vector2.Zero, 4f),
                new StageZone(StageZoneKind.JumpPad, 4f, 0f, 6f, 0.3f, Vector2.UnitY, 20f),
            };
            ulong a = Run(World(zones, null, false));
            ulong b = Run(World(zones, null, false));
            ulong on = Run(World(zones, null, true));

            Assert.That(a, Is.EqualTo(b), "同じルールなら同じ結果");
            Assert.That(on, Is.Not.EqualTo(a), "溶岩に触れる試合と触れない試合は違う結果になる");
        }

        private static SimWorld World(IReadOnlyList<StageZone> zones, IReadOnlyList<StageTrap> traps, bool hazards)
        {
            var terrain = new BoxTerrain().AddBox(-40f, -1f, 40f, 0f);
            var rules = MatchRules.FreePlay();
            rules.StageHazards = hazards;
            var world = new SimWorld(terrain, null, zones, rules, traps: traps);
            world.AddCharacter(new CharacterConfig(), new Vector3(0f, 0.91f, 0f));
            return world;
        }

        private static ulong Run(SimWorld world)
        {
            var inputs = new[] { new Airerage.Core.Input.PlayerInput(0, 0, Airerage.Core.Input.InputButtons.None) };
            for (int i = 0; i < 180; i++)
            {
                world.Step(inputs);
            }
            return world.Checksum();
        }
    }
}
