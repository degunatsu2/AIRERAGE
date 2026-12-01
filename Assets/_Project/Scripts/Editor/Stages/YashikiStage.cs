using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
using TerrainBox = Airerage.Editor.SandboxWireSceneBuilder.TerrainBox;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// からくり屋敷（KARAKURI HOUSE。2026-11-30 のユーザーの案「和風屋敷」）。夕暮れの忍者屋敷の断面（1 階・2 階・屋根裏・瓦の屋根）と、
    /// 左の庭（鯉の池・ししおどし・石灯籠・松）、右の竹林。
    /// ギミック（docs/16 6.10。伊賀流忍者博物館の忍者屋敷の仕掛けが手本）: どんでん返し（1 階の壁の板に触れると壁の向こうへ抜ける。
    /// ワープゲート）、隠し梯子（押入れから 2 階を抜けて屋根裏へ。梯子）、落とし穴（2 階の床の一部が 12 秒ごとに横へ引き込まれて 1 階へ
    /// 落ちる。動く足場）、ししおどし（庭。水がたまって傾き、跳ね戻る瞬間に口の上の人を打ち上げて「カコーン」。周期のある発射台）、
    /// 鯉の池（水）、竹林（細い竹にワイヤーがつながる）、松の枝、ジャンプ台、加速リング。
    /// </summary>
    internal static class YashikiStage
    {
        private const float GroundTop = 0f;
        private const float HouseFloor = 1.2f;
        private const float UpperFloor = 5.6f;
        private const float AtticFloor = 9.8f;
        private const float RoofBottom = 12.5f;
        private const float PondSurface = -0.8f;
        private const float KnockoutBottom = -12f;

        public static StageLayout Create()
        {
            var theme = new StageTheme
            {
                Terrain = new Color(0.4f, 0.28f, 0.2f),
                Attachable = new Color(0.36f, 0.3f, 0.24f),
                Anchor = new Color(1f, 0.6f, 0.3f),
                SkyTint = new Color(0.9f, 0.5f, 0.45f),
                Ground = new Color(0.3f, 0.26f, 0.24f),
                Exposure = 1f,
                AtmosphereThickness = 1.5f,
                Light = new Color(1f, 0.66f, 0.45f),
                LightIntensity = 0.95f,
                LightEuler = new Vector3(14f, 55f, 0f),
                AmbientSky = new Color(0.55f, 0.46f, 0.6f),
                AmbientEquator = new Color(0.5f, 0.38f, 0.36f),
                AmbientGround = new Color(0.26f, 0.2f, 0.2f),
                FogColor = new Color(0.85f, 0.55f, 0.5f),
                FogStart = 50f,
                FogEnd = 220f,
            };
            theme.ZoneColors[StageZoneKind.Water] = new Color(0.14f, 0.32f, 0.3f);
            theme.ZoneColors[StageZoneKind.Warp] = new Color(0.86f, 0.8f, 0.66f);
            theme.ZoneColors[StageZoneKind.Launcher] = new Color(0.62f, 0.7f, 0.35f);

            return new StageLayout
            {
                Id = "Yashiki",
                DisplayName = "KARAKURI HOUSE",
                Description = "A ninja house at dusk: a revolving wall, a hidden ladder to the attic, a trapdoor floor, and a giant shishi-odoshi in the garden.",
                DescriptionJa = "夕暮れの忍者屋敷。どんでん返し、屋根裏への隠し梯子、落とし穴、そして庭の大きなししおどし。",
                Color = new Color(0.85f, 0.35f, 0.3f),
                Terrain = new[]
                {
                    // 庭（左）と池の飛び石、竹林の地面（右）。
                    new TerrainBox("Garden", -50f, KnockoutBottom - 2f, -30f, GroundTop),
                    new TerrainBox("PondStone", -26f, -1.4f, -24f, -0.3f),
                    new TerrainBox("BambooGround", 30f, KnockoutBottom - 2f, 50f, GroundTop),
                    // 屋敷の 1 階の床（左の端は縁側）と、2 階の床（真ん中に隠し梯子の穴。右に落とし穴の引き込み）、屋根裏の床。
                    new TerrainBox("HouseFloor", -18f, KnockoutBottom - 2f, 30f, HouseFloor),
                    new TerrainBox("UpperFloorWest", -14f, UpperFloor - 0.4f, -0.8f, UpperFloor),
                    new TerrainBox("UpperFloorMid", 0.8f, UpperFloor - 0.4f, 16f, UpperFloor),
                    new TerrainBox("UpperFloorEast", 22f, UpperFloor - 0.4f, 28f, UpperFloor),
                    new TerrainBox("AtticFloorWest", -10f, AtticFloor - 0.4f, -0.8f, AtticFloor),
                    new TerrainBox("AtticFloorEast", 0.8f, AtticFloor - 0.4f, 22f, AtticFloor),
                    // どんでん返しの壁（1 階）。
                    new TerrainBox("RevolvingWall", 8f, HouseFloor, 9f, UpperFloor - 0.4f),
                    // 縁側の庇と、瓦の屋根（下の段・真ん中・棟）。
                    new TerrainBox("EaveWest", -20f, UpperFloor, -14f, UpperFloor + 0.4f),
                    new TerrainBox("RoofLowWest", -20f, RoofBottom, -10f, RoofBottom + 0.7f),
                    new TerrainBox("RoofMid", -10f, RoofBottom, 22f, RoofBottom + 1.9f),
                    new TerrainBox("RoofRidge", -4f, RoofBottom + 1.9f, 16f, RoofBottom + 2.9f),
                    new TerrainBox("RoofLowEast", 22f, RoofBottom, 32f, RoofBottom + 0.7f),
                    // 庭の松（幹と、整えた横の枝）と石灯籠、竹林の竹（細い。ワイヤーがつながる）。
                    new TerrainBox("PineTrunk", -47f, GroundTop, -46.2f, 12f, attachable: true),
                    new TerrainBox("PineBranch", -48f, 9f, -42f, 9.4f, attachable: true),
                    new TerrainBox("StoneLantern", -31.4f, GroundTop, -30.4f, 2.6f),
                    new TerrainBox("BambooA", 33f, GroundTop, 33.4f, 24f, attachable: true),
                    new TerrainBox("BambooB", 38f, GroundTop, 38.4f, 30f, attachable: true),
                    new TerrainBox("BambooC", 43f, GroundTop, 43.4f, 26f, attachable: true),
                    new TerrainBox("BambooD", 47f, GroundTop, 47.4f, 22f, attachable: true),
                },
                Anchors = new[]
                {
                    new Vector2(-30.9f, 3.8f), new Vector2(-17f, 4.6f), new Vector2(30.5f, 11.6f), new Vector2(-30f, 16f), new Vector2(20f, 24f),
                    new Vector2(-46f, 18f), new Vector2(6f, 19f), new Vector2(40f, 34f), new Vector2(-12f, 22f),
                },
                BoundsMin = new Vector2(-60f, KnockoutBottom),
                BoundsMax = new Vector2(60f, 46f),
                Theme = theme,
                Zones = new[]
                {
                    // 鯉の池（5 秒浮いていられる。底は撃破の線）。
                    new ZoneSpec("KoiPond", StageZoneKind.Water, new Vector2(-24f, (KnockoutBottom + PondSurface) * 0.5f), new Vector2(12f, PondSurface - KnockoutBottom),
                        Vector2.zero, 5f, 24f),
                    // どんでん返し（壁の左の面に触れると右の部屋へ、右の面に触れると左の部屋へ）。
                    new ZoneSpec("DondenWest", StageZoneKind.Warp, new Vector2(7.4f, (HouseFloor + UpperFloor - 0.4f) * 0.5f), new Vector2(1.2f, UpperFloor - 0.4f - HouseFloor),
                        Vector2.zero, 1f).To(new Vector2(10.8f, HouseFloor + 1.8f)).Styled(StageZoneView.ZoneLook.Revolving),
                    new ZoneSpec("DondenEast", StageZoneKind.Warp, new Vector2(9.6f, (HouseFloor + UpperFloor - 0.4f) * 0.5f), new Vector2(1.2f, UpperFloor - 0.4f - HouseFloor),
                        Vector2.zero, 1f).To(new Vector2(6.2f, HouseFloor + 1.8f)).Styled(StageZoneView.ZoneLook.Revolving),
                    // 隠し梯子（1 階の押入れから、2 階の穴を抜けて屋根裏の 1m 上まで）。
                    new ZoneSpec("HiddenLadder", StageZoneKind.Ladder, new Vector2(0f, (HouseFloor + AtticFloor + 1f) * 0.5f), new Vector2(1.2f, AtticFloor + 1f - HouseFloor),
                        Vector2.zero, 14f, 8f),
                    // ししおどし（7 秒ごと。跳ね戻る瞬間の 0.25 秒、竹の口の上の人を左上へ打ち上げる）。
                    new ZoneSpec("ShishiOdoshi", StageZoneKind.Launcher, new Vector2(-34f, 1f), new Vector2(2.4f, 2f), new Vector2(-0.22f, 1f), 22f)
                        .Every(7f, 0.25f, 0f, 0f, 0.8f).Styled(StageZoneView.ZoneLook.ShishiOdoshi),
                    // 庭のジャンプ台と、屋根の上の加速リング。
                    ZoneSpec.OnFloor("GardenPad", StageZoneKind.JumpPad, -45f, -43f, GroundTop, Vector2.up, 24f, 0.4f),
                    new ZoneSpec("RoofRing", StageZoneKind.BoostRing, new Vector2(6f, 21f), new Vector2(2.4f, 3f), Vector2.right, 18f),
                },
                Platforms = new[]
                {
                    // 落とし穴（2 階の床の x 16〜22。12 秒ごとに、6 秒目から右の床の下へ引き込まれて 2 秒開く）。
                    new PlatformSpec("Trapdoor", new Vector2(19f, UpperFloor - 0.2f), new Vector2(6f, 0.4f), false)
                        .Path(12f, (0f, Vector2.zero), (6f, Vector2.zero), (6.35f, new Vector2(6f, 0f)), (8.4f, new Vector2(6f, 0f)), (8.75f, Vector2.zero))
                        .Tinted(new Color(0.46f, 0.36f, 0.24f)),
                },
                Coins = new (Vector2, int)[]
                {
                    // 庭と池。
                    (new Vector2(-49.2f, 1.5f), 1), (new Vector2(-38f, 1.5f), 1), (new Vector2(-33f, 3.6f), 1), (new Vector2(-43f, 10.8f), 3),
                    (new Vector2(-46.6f, 13.5f), 1), (new Vector2(-30.9f, 4.4f), 1), (new Vector2(-25f, 0.6f), 1), (new Vector2(-24f, 4f), 3),
                    (new Vector2(-21f, -5f), 20), (new Vector2(-27f, -5f), 20),
                    // 縁側・庇・1 階。
                    (new Vector2(-16f, 2.5f), 1), (new Vector2(-17f, 7.2f), 3), (new Vector2(-8f, 2.6f), 1), (new Vector2(-2f, 2.6f), 1),
                    (new Vector2(5f, 2.6f), 3), (new Vector2(12f, 2.6f), 1), (new Vector2(17f, 2.6f), 1), (new Vector2(26f, 2.6f), 1),
                    // 2 階（落とし穴の上に赤いコイン）。
                    (new Vector2(-10f, 7f), 1), (new Vector2(-4f, 7f), 1), (new Vector2(4f, 7f), 1), (new Vector2(12f, 7f), 3),
                    (new Vector2(19f, 7f), 20), (new Vector2(25f, 7f), 1),
                    // 屋根裏（隠れ家）。
                    (new Vector2(-6f, 11f), 20), (new Vector2(8f, 11f), 20), (new Vector2(18f, 11f), 3),
                    // 屋根。
                    (new Vector2(-16f, 14.2f), 1), (new Vector2(0f, 16.6f), 1), (new Vector2(12f, 16.6f), 1), (new Vector2(27f, 14.2f), 1),
                    (new Vector2(0f, 22f), 3),
                    // 竹林。
                    (new Vector2(33.2f, 26f), 3), (new Vector2(38.2f, 32f), 3), (new Vector2(43.2f, 28f), 3), (new Vector2(40.5f, 14f), 1),
                    (new Vector2(35.5f, 18f), 1), (new Vector2(45f, 10f), 1),
                    // 高い所と左右の端。
                    (new Vector2(-30f, 24f), 20), (new Vector2(24f, 26f), 20), (new Vector2(0f, 34f), 20), (new Vector2(-44f, 22f), 20),
                    (new Vector2(46f, 36f), 20), (new Vector2(-12f, 28f), 3), (new Vector2(14f, 30f), 3), (new Vector2(-53f, 6f), 20),
                    (new Vector2(53f, 10f), 20), (new Vector2(-36f, 30f), 20), (new Vector2(36f, 20f), 20), (new Vector2(-36f, 8f), 1),
                },
                Jackpots = new[]
                {
                    new Vector2(-34f, 18f), new Vector2(35.5f, 22f), new Vector2(6f, 26f), new Vector2(-30f, 9f), new Vector2(-10f, 20f),
                    new Vector2(24f, 20f),
                },
                Banks = new[]
                {
                    new Vector2(-44f, 1.4f), new Vector2(-12f, 2.6f), new Vector2(20f, 2.6f), new Vector2(-6.5f, 6.8f), new Vector2(2f, 10.9f),
                    new Vector2(6f, 16.6f), new Vector2(40.5f, 1.4f), new Vector2(-46f, 10.6f),
                },
                Spawns = new[]
                {
                    new Vector3(-12f, HouseFloor + 1f, 0f), new Vector3(14f, HouseFloor + 1f, 0f), new Vector3(4f, HouseFloor + 1f, 0f), new Vector3(24f, HouseFloor + 1f, 0f),
                    // 5〜8 人目（チーム対戦。docs/19 T9-4。散らして置く D-84）。
                    new Vector3(-48.5f, GroundTop + 1f, 0f), new Vector3(36f, GroundTop + 1f, 0f), new Vector3(-8f, UpperFloor + 1f, 0f), new Vector3(6f, RoofBottom + 3.9f, 0f),
                },
                Decorate = YashikiDecor.Decorate,
                Look = StageLook.FromTheme("Yashiki", theme, StageMood.Day),
            };
        }

        internal const float Ground = GroundTop;
        internal const float Floor1 = HouseFloor;
        internal const float Floor2 = UpperFloor;
        internal const float Floor3 = AtticFloor;
        internal const float Roof = RoofBottom;
        internal const float Pond = PondSurface;
    }
}
