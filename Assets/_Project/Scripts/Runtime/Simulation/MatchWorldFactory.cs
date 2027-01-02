using System;
using System.Collections.Generic;
using Airerage.Core.Economy;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// 試合のステージの物（地形・撃破の範囲・ギミック・コインの地点・拠点の地点・動く足場・仕掛け）。読み込んだステージのシーンから集める。
    /// </summary>
    public sealed class MatchStage
    {
        public MatchStage(ICollisionQuery terrain, StageBounds? bounds, IReadOnlyList<StageZone> zones, IReadOnlyList<CoinSpawnPoint> coinSpawns,
            IReadOnlyList<BankSpot> bankSpots, IReadOnlyList<StagePlatform> platforms, IReadOnlyList<StageTrap> traps)
        {
            Terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
            Bounds = bounds;
            Zones = zones ?? Array.Empty<StageZone>();
            CoinSpawns = coinSpawns ?? Array.Empty<CoinSpawnPoint>();
            BankSpots = bankSpots ?? Array.Empty<BankSpot>();
            Platforms = platforms ?? Array.Empty<StagePlatform>();
            Traps = traps ?? Array.Empty<StageTrap>();
        }

        public ICollisionQuery Terrain { get; }
        public StageBounds? Bounds { get; }
        public IReadOnlyList<StageZone> Zones { get; }
        public IReadOnlyList<CoinSpawnPoint> CoinSpawns { get; }
        public IReadOnlyList<BankSpot> BankSpots { get; }
        public IReadOnlyList<StagePlatform> Platforms { get; }
        public IReadOnlyList<StageTrap> Traps { get; }

        /// <summary>読み込んでいるシーンからステージの物を集める（読めなかった物の理由は errors に足す）。</summary>
        public static MatchStage FromScene(LayerMask terrainMask, List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }
            return new MatchStage(SceneTerrainBuilder.Build(terrainMask, errors), KnockoutBounds.Find(errors), StageZoneAuthoring.Collect(errors),
                CoinSpawnAuthoring.Collect(errors), BankSpotAuthoring.Collect(errors), StagePlatformAuthoring.Collect(errors),
                StageTrapAuthoring.Collect(errors));
        }
    }

    /// <summary>
    /// 試合の始めの設定（ReplaySetup）とステージから、試合のワールドを作る（docs/23_quality_up_plan.md T10-9）。ローカルの試合・ネットワーク対戦・
    /// リプレイの再生が同じ作り方を使うので、記録した試合と再生した試合が同じワールドから始まる。
    /// </summary>
    public static class MatchWorldFactory
    {
        /// <summary>setup のとおりにワールドを作る（キャラクターを番号の順に加え、チームとアイテムを決める。まだ進めない）。</summary>
        public static SimWorld Create(MatchStage stage, ReplaySetup setup)
        {
            if (stage == null)
            {
                throw new ArgumentNullException(nameof(stage));
            }
            if (setup == null)
            {
                throw new ArgumentNullException(nameof(setup));
            }
            IReadOnlyList<BankSpot> bankSpots = setup.NoBank ? (IReadOnlyList<BankSpot>)Array.Empty<BankSpot>() : stage.BankSpots;
            var world = new SimWorld(stage.Terrain, stage.Bounds, stage.Zones, setup.Match, stage.CoinSpawns, bankSpots, stage.Platforms, stage.Traps);
            int count = setup.PlayerCount;
            for (int p = 0; p < count; p++)
            {
                world.AddCharacter(setup.ConfigOf(p), setup.SpawnOf(p), setup.Facings[p]);
            }
            for (int p = 0; p < count; p++)
            {
                world.SetTeam(p, (byte)setup.Teams[p]);
                // プリアイテムでなければ何もしない（SimWorld.SetItems）。
                world.SetItems(p, setup.ItemsOf(p));
            }
            return world;
        }

        /// <summary>
        /// setup を JSON にして読み直した値で作る（試合の記録に入れる JSON と、ワールドの調整値・ルールを確実に同じにする）。
        /// json に記録へ入れる JSON を返す。
        /// </summary>
        public static SimWorld FromStored(MatchStage stage, ReplaySetup setup, out string json, out ReplaySetup stored)
        {
            if (setup == null)
            {
                throw new ArgumentNullException(nameof(setup));
            }
            json = setup.ToJson();
            stored = ReplaySetup.FromJson(json);
            return Create(stage, stored);
        }
    }
}
