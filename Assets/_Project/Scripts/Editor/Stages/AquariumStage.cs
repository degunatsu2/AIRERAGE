using System.Collections.Generic;
using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using TerrainBox = Airerage.Editor.SandboxWireSceneBuilder.TerrainBox;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 水族館（AQUARIUM。2026-11-30 のユーザーの案。2026-12-02 の要望で作り直した。docs/16 6.17）。閉館後の夕暮れの水族館。
    /// - 左: クラゲの展示室。床に掘り込んだ細長いクラゲの水槽（泳げる。上は開いていて、横の仕切りはない）と、奥の壁の丸いクライゼル水槽。
    /// - 中央: 巨大な水中トンネル（左右へ通り抜ける。上は大水槽〈入れない〉で、水槽の上は給餌のデッキ）。奥にジンベエザメとマンタの大水槽。
    /// - 右: 建物の外の海獣エリア（陸に上がれる水の生き物の飼育場）。氷の上を歩くキングペンギン 2 羽（触れると弾かれる）と、奥のプールの
    ///   岩の上のアシカ（不定期に予告して、ペンギンの氷へビーチボールを跳ね飛ばす）。奥にショーのスタンドと夕暮れの空。
    /// 縦に長い仕切りの足場・噴き出す装置はなくした。天井は撃破の線より上（届かない）。
    /// </summary>
    internal static class AquariumStage
    {
        private const float Floor = 0f;
        // クラゲの水槽（床に掘り込んだ堀）。
        private const float PitLeft = -44f;
        private const float PitRight = -28f;
        private const float PitBottom = -8f;
        private const float PitSurface = -0.6f;
        // 水槽の手前のアクリル（床の箱の手前の面より少し前）と奥の壁。
        private const float PitFrontZ = -2.08f;
        private const float PitBackZ = 2.45f;
        // 水中トンネルと大水槽。
        private const float TankLeft = -18f;
        private const float TankRight = 18f;
        private const float TunnelTop = 9f;
        private const float TankTop = 20f;
        private const float TubeHalfWidth = 4.5f;
        private const float TubeWall = 4.5f;
        private const float TankFrontZ = -6f;
        private const float TankBackZ = 46f;
        // 建物の右の端（ここから右は屋外）と、展示室の奥の壁、屋根（撃破の線より上）。
        private const float BuildingEdge = 22f;
        private const float GalleryBackZ = 16f;
        private const float RoofY = 52f;
        // 屋外のプールの水面と、アシカの岩。
        private const float PoolSurface = -0.45f;
        // ペンギンの持ち場の境目（氷 x 24〜47 の真ん中。2026-12-03）。
        private const float PenguinSplit = 35.5f;
        private const float SeaLionX = 38f;
        private const float SeaLionZ = 10f;
        private const float SeaLionRockTop = 2.8f;

        public static StageLayout Create()
        {
            var theme = new StageTheme
            {
                Terrain = new Color(0.22f, 0.3f, 0.4f),
                Attachable = new Color(0.26f, 0.36f, 0.5f),
                Anchor = new Color(1f, 0.82f, 0.3f),
                SkyTint = new Color(0.12f, 0.2f, 0.42f),
                Ground = new Color(0.04f, 0.08f, 0.14f),
                Exposure = 0.5f,
                AtmosphereThickness = 0.6f,
                Light = new Color(0.62f, 0.78f, 1f),
                LightIntensity = 0.85f,
                LightEuler = new Vector3(58f, -20f, 0f),
                AmbientSky = new Color(0.24f, 0.36f, 0.58f),
                AmbientEquator = new Color(0.16f, 0.26f, 0.42f),
                AmbientGround = new Color(0.06f, 0.11f, 0.18f),
                FogColor = new Color(0.08f, 0.12f, 0.24f),
                FogStart = 60f,
                FogEnd = 190f,
            };
            theme.ZoneColors[StageZoneKind.Water] = new Color(0.1f, 0.42f, 0.6f);
            theme.ZoneColors[StageZoneKind.Bumper] = new Color(0.65f, 0.8f, 1f);
            theme.ZoneColors[StageZoneKind.Ice] = new Color(0.8f, 0.95f, 1f);
            theme.ZoneColors[StageZoneKind.Gust] = new Color(0.5f, 0.85f, 1f);

            return new StageLayout
            {
                Id = "Aquarium",
                DisplayName = "AQUARIUM",
                Description = "Run the giant underwater tunnel, dive into the jellyfish tank, and dodge the sea lion's beach ball among the penguins outside.",
                DescriptionJa = "巨大な水中トンネルを駆け抜け、クラゲの水槽に潜り、外ではペンギンの間でアシカのビーチボールをかわせ。",
                Color = new Color(0.3f, 0.75f, 1f),
                Terrain = new[]
                {
                    // 床（左の端・クラゲの水槽の底・トンネルから屋外の氷まで）。クラゲの水槽は床に掘り込んだ堀（横の仕切りはない）。
                    new TerrainBox("HallFloorWest", -50f, -14f, PitLeft, Floor),
                    new TerrainBox("JellyPitBottom", PitLeft, -14f, PitRight, PitBottom),
                    new TerrainBox("HallFloor", PitRight, -14f, 50f, Floor),
                    // 水中トンネルの上の大水槽（入れない。見た目は TunnelTankModel）と、その上の給餌のデッキ。
                    new TerrainBox("TunnelTank", TankLeft, TunnelTop, TankRight, TankTop),
                    new TerrainBox("FeedingDeck", TankLeft - 1.5f, TankTop, TankRight + 1.5f, TankTop + 0.6f, attachable: true),
                    // クラゲの水槽の上の見学の橋、左上のロフト、屋外の観覧デッキ、右の端の岩場。
                    new TerrainBox("JellyBridge", -42f, 9f, -30f, 9.5f, attachable: true),
                    new TerrainBox("WestLoft", -47f, 21f, -37f, 21.5f, attachable: true),
                    new TerrainBox("ShowDeck", 27f, 12f, 37f, 12.5f, attachable: true),
                    new TerrainBox("EastRock", 47f, Floor, 50f, 3f),
                },
                Anchors = new[]
                {
                    new Vector2(-30f, 17f), new Vector2(-26f, 28f), new Vector2(-12f, 29f), new Vector2(12f, 29f), new Vector2(0f, 37f),
                    new Vector2(0f, 6.8f), new Vector2(26f, 26f), new Vector2(42f, 20f), new Vector2(-46f, 32f),
                },
                BoundsMin = new Vector2(-60f, -14f),
                BoundsMax = new Vector2(60f, 46f),
                Theme = theme,
                Zones = new[]
                {
                    // クラゲの水槽（泳げる。5 秒浮いていられる。底がある）。
                    new ZoneSpec("JellyTank", StageZoneKind.Water, new Vector2((PitLeft + PitRight) * 0.5f, (PitBottom + PitSurface) * 0.5f),
                        new Vector2(PitRight - PitLeft, PitSurface - PitBottom), Vector2.zero, 5f, 24f).Bottomed().Spanning(PitFrontZ, PitBackZ),
                    // クライゼル水槽の水流（クラゲを浮かせておく流れ。水面の近くをいつも右へ）。
                    new ZoneSpec("JellyCurrent", StageZoneKind.Gust, new Vector2((PitLeft + PitRight) * 0.5f, PitSurface - 1.4f), new Vector2(PitRight - PitLeft, 2.4f),
                        Vector2.right, 14f, 4f).Styled(StageZoneView.ZoneLook.Flow),
                    // クラゲ（水槽の中をゆっくり浮き沈みする。水面に浮いている人を弾き出す）。
                    new ZoneSpec("JellyfishWest", StageZoneKind.Bumper, new Vector2(-39.5f, -5.6f), new Vector2(2.2f, 2.2f), Vector2.zero, 15f)
                        .Moving(new Vector2(0f, 4.4f), 9f, 1f).Styled(StageZoneView.ZoneLook.Jellyfish).Tinted(new Color(0.65f, 0.8f, 1f)),
                    new ZoneSpec("JellyfishEast", StageZoneKind.Bumper, new Vector2(-32.5f, -5f), new Vector2(2.2f, 2.2f), Vector2.zero, 15f)
                        .Moving(new Vector2(0f, 3.8f), 7f, 0.8f).Styled(StageZoneView.ZoneLook.Jellyfish).Tinted(new Color(1f, 0.65f, 0.9f)),
                    // 屋外のペンギンの氷。
                    ZoneSpec.OnFloor("PenguinIce", StageZoneKind.Ice, 24f, 47f, Floor, Vector2.zero, 0.06f),
                    // ジャンプ台（クラゲの水槽の右）と加速リング（給餌のデッキの上）。
                    ZoneSpec.OnFloor("HallPad", StageZoneKind.JumpPad, -26f, -24f, Floor, Vector2.up, 24f, 0.4f),
                    new ZoneSpec("HallRing", StageZoneKind.BoostRing, new Vector2(0f, 30f), new Vector2(2.4f, 3f), Vector2.right, 18f),
                },
                Traps = new[]
                {
                    // 氷の上を歩くキングペンギン 2 羽（立ち止まったり歩いたり、ときどき腹ばいで滑る。触れると弾かれる）。
                    // 2026-12-03 の要望: 持ち場を分ける（氷の左半分と右半分。境目は PenguinSplit。体が境目を越えない）。
                    TrapSpec.Penguin("PenguinWest", 31f, Floor, new Vector2(26.5f, PenguinSplit - 0.3f), new Vector2(0.66f, 1.1f), 0.9f, 4f),
                    TrapSpec.Penguin("PenguinEast", 41f, Floor, new Vector2(PenguinSplit + 0.3f, 46f), new Vector2(0.66f, 1.1f), 0.9f, 4f),
                    // 奥のプールの岩の上のアシカ（13 秒に 0〜6 秒の遅れで、1.6 秒の予告の後、氷のどこかへビーチボールを跳ね飛ばす）。
                    TrapSpec.BeachBall("SeaLionBall", new Vector2(SeaLionX, SeaLionRockTop + AquariumAnimals.NoseHeight), SeaLionZ, new Vector2(27.5f, 45.5f), Floor, 0.6f,
                        13f, 6f, 3f, 1.6f, 1.2f, 1.3f),
                },
                Coins = new (Vector2, int)[]
                {
                    // クラゲの水槽の中（潜る）。
                    (new Vector2(-41.5f, -6.5f), 20), (new Vector2(-30.5f, -6.5f), 20), (new Vector2(-38f, -2.5f), 1), (new Vector2(-34f, -2.5f), 1),
                    // 床と水中トンネルの中。
                    (new Vector2(-48.6f, 3.2f), 3), (new Vector2(-25f, 1.5f), 1), (new Vector2(-21.5f, 1.5f), 1), (new Vector2(-14f, 1.5f), 1),
                    (new Vector2(-7f, 1.5f), 1), (new Vector2(-3.6f, 1.5f), 3), (new Vector2(3.6f, 1.5f), 3), (new Vector2(7f, 1.5f), 1),
                    (new Vector2(14f, 1.5f), 1), (new Vector2(-10.5f, 5.5f), 3), (new Vector2(10.5f, 5.5f), 3), (new Vector2(19.5f, 1.5f), 1),
                    // 屋外の氷。
                    (new Vector2(25.5f, 1.5f), 1), (new Vector2(29.5f, 1.5f), 1), (new Vector2(34f, 1.5f), 1), (new Vector2(37.4f, 2.6f), 3),
                    (new Vector2(44f, 1.5f), 1), (new Vector2(48.5f, 5.2f), 3), (new Vector2(44f, 8f), 3),
                    // 見学の橋と左の端。
                    (new Vector2(-40.5f, 10.9f), 1), (new Vector2(-31.5f, 10.9f), 1), (new Vector2(-45.5f, 14f), 3), (new Vector2(-26.5f, 14f), 3),
                    (new Vector2(-52f, 15f), 3),
                    // ロフト。
                    (new Vector2(-45.5f, 22.9f), 1), (new Vector2(-38.5f, 22.9f), 1), (new Vector2(-50f, 27f), 20), (new Vector2(-24f, 24f), 3),
                    // 給餌のデッキ。
                    (new Vector2(-15f, 22f), 1), (new Vector2(-8f, 22f), 1), (new Vector2(8f, 22f), 1), (new Vector2(15f, 22f), 1),
                    (new Vector2(-4f, 24.6f), 3), (new Vector2(4f, 24.6f), 3),
                    // 大水槽の左右。
                    (new Vector2(-21.5f, 14f), 3), (new Vector2(21.5f, 14f), 3), (new Vector2(-22f, 6f), 1), (new Vector2(22f, 6f), 1),
                    // 高い所。
                    (new Vector2(-30f, 35f), 20), (new Vector2(30f, 34f), 20), (new Vector2(-12f, 34f), 3), (new Vector2(12f, 34f), 3),
                    (new Vector2(-20f, 41f), 20), (new Vector2(20f, 41f), 20), (new Vector2(0f, 32.2f), 3), (new Vector2(0f, 43.5f), 20),
                    (new Vector2(-50f, 38f), 20), (new Vector2(44f, 34f), 20), (new Vector2(-36f, 30f), 3), (new Vector2(36f, 40f), 3),
                    (new Vector2(24f, 28f), 3), (new Vector2(10f, 38f), 3), (new Vector2(-8f, 38f), 3),
                    // 屋外の高い所。
                    (new Vector2(28.5f, 14f), 1), (new Vector2(35.5f, 14f), 1), (new Vector2(44f, 24f), 20), (new Vector2(50f, 15f), 20),
                    (new Vector2(40f, 18f), 3), (new Vector2(26f, 20f), 3),
                },
                Jackpots = new[]
                {
                    new Vector2(-36f, -5f), new Vector2(0f, 4.5f), new Vector2(-28f, 30f), new Vector2(32f, 27f), new Vector2(0f, 39f),
                    new Vector2(38f, 7f),
                },
                Banks = new[]
                {
                    new Vector2(-47f, 1.4f), new Vector2(-36f, 10.9f), new Vector2(0f, 1.4f), new Vector2(0f, 21.9f), new Vector2(-42f, 22.9f),
                    new Vector2(32f, 13.9f), new Vector2(40f, 1.4f),
                },
                Spawns = new[]
                {
                    new Vector3(-22f, Floor + 1f, 0f), new Vector3(22f, Floor + 1f, 0f), new Vector3(-9f, Floor + 1f, 0f), new Vector3(9f, Floor + 1f, 0f),
                    // 5〜8 人目（チーム対戦。docs/19 T9-4。散らして置く D-84）。
                    new Vector3(-47f, Floor + 1f, 0f), new Vector3(48.5f, 4f, 0f), new Vector3(-36f, 10.5f, 0f), new Vector3(0f, TankTop + 1.6f, 0f),
                },
                Decorate = Decorate,
                Look = StageLook.FromTheme("Aquarium", theme, StageMood.Indoor),
            };
        }

        private static void Decorate(StageDecor decor)
        {
            Building(decor);
            FishGallery(decor);
            JellyPit(decor);
            TunnelTank(decor);
            TankLife(decor);
            FeedingDeckRails(decor);
            Whale(decor);
            Outdoor(decor);
            PenguinShore(decor);
            Stadium(decor);
        }

        // ---- 建物 ----

        // 館の床・奥の壁・屋根（撃破の線より上。2026-12-02: 天井があるのに当たりがなかったので、届かない高さへ）・建物の右の端の柱と軒。
        private static void Building(StageDecor decor)
        {
            Material wall = decor.Lit("HallWall", new Color(0.05f, 0.09f, 0.14f));
            Material floor = decor.Lit("HallFloorTile", new Color(0.06f, 0.08f, 0.12f));
            floor.SetFloat("_Smoothness", 0.92f);
            Material beam = decor.Lit("HallBeam", new Color(0.12f, 0.15f, 0.2f));
            Material facade = decor.Lit("AquariumFacade", new Color(0.78f, 0.82f, 0.86f));
            Material glass = decor.Transparent("FacadeGlass", new Color(0.5f, 0.7f, 0.9f, 0.18f));
            Material sign = decor.Unlit("ExitSign", new Color(0.3f, 1.4f, 0.6f));
            // 展示室の床（遊ぶ面の奥。クラゲの水槽の奥の壁 z 2.45 から）と、建物の右の部分の床。
            decor.Box("GalleryFloor", new Vector3((-66f + TankLeft) * 0.5f, -0.5f, (2.45f + GalleryBackZ) * 0.5f), new Vector3(TankLeft + 66f, 1f, GalleryBackZ - 2.45f), floor);
            decor.Box("ExitFloor", new Vector3((TankRight + BuildingEdge) * 0.5f, -0.5f, (2.45f + GalleryBackZ) * 0.5f), new Vector3(BuildingEdge - TankRight, 1f, GalleryBackZ - 2.45f), floor);
            // 奥の壁（展示室・大水槽の上・建物の右の部分）と、左の端の壁（撃破の線の外）。
            decor.Box("GalleryBackWall", new Vector3((-66f + TankLeft) * 0.5f, (RoofY - 1f) * 0.5f, GalleryBackZ + 0.5f), new Vector3(TankLeft + 66f, RoofY + 1f, 1f), wall);
            decor.Box("ExitBackWall", new Vector3((TankRight + BuildingEdge) * 0.5f, (RoofY - 1f) * 0.5f, GalleryBackZ + 0.5f), new Vector3(BuildingEdge - TankRight, RoofY + 1f, 1f), wall);
            decor.Box("NaveBackWall", new Vector3(0f, (TankTop + RoofY) * 0.5f, TankBackZ + 0.5f), new Vector3(TankRight - TankLeft + 1f, RoofY - TankTop, 1f), wall);
            foreach (float x in new[] { TankLeft, TankRight })
            {
                // 大水槽の上の、奥へ続く吹き抜けの壁。
                decor.Box("NaveWall", new Vector3(x + (x < 0f ? -0.5f : 0.5f), (TankTop + RoofY) * 0.5f, (GalleryBackZ + TankBackZ) * 0.5f), new Vector3(1f, RoofY - TankTop, TankBackZ - GalleryBackZ), wall);
            }
            decor.Box("WestEndWall", new Vector3(-66.5f, (RoofY - 15f) * 0.5f, 6f), new Vector3(1f, RoofY + 15f, 22f), wall);
            // 屋根と梁（撃破の線より上）。
            decor.Box("HallRoof", new Vector3((-66f + BuildingEdge + 1.5f) * 0.5f, RoofY + 0.75f, (TankFrontZ + TankBackZ) * 0.5f), new Vector3(BuildingEdge + 1.5f + 66f, 1.5f, TankBackZ - TankFrontZ + 2f), wall);
            for (float x = -60f; x <= BuildingEdge; x += 11f)
            {
                decor.Box("RoofTruss", new Vector3(x, RoofY - 0.6f, (TankFrontZ + TankBackZ) * 0.5f), new Vector3(0.7f, 1.2f, TankBackZ - TankFrontZ), beam);
            }
            // 建物の右の端: 白い外壁の柱と、軒の庇、ガラスの扉（開いている）。
            decor.Box("FacadePillar", new Vector3(BuildingEdge + 0.75f, (RoofY - 1f) * 0.5f, (2.6f + GalleryBackZ) * 0.5f), new Vector3(1.5f, RoofY + 1f, GalleryBackZ - 2.6f), facade);
            decor.Box("FacadeCornice", new Vector3(BuildingEdge + 0.75f, RoofY - 2f, (TankFrontZ + GalleryBackZ) * 0.5f), new Vector3(1.9f, 4f, GalleryBackZ - TankFrontZ), facade);
            decor.Box("Canopy", new Vector3(BuildingEdge + 3f, 8.2f, 9f), new Vector3(6f, 0.25f, 10f), facade);
            for (int i = 0; i < 2; i++)
            {
                GameObject door = decor.Box("OpenDoor", new Vector3(BuildingEdge + 0.9f, 3f, 5.6f + i * 4.6f), new Vector3(0.08f, 6f, 2.2f), glass);
                door.transform.rotation = Quaternion.Euler(0f, i == 0 ? 70f : -70f, 0f);
                door.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            decor.Box("ExitSign", new Vector3(20f, 7.5f, GalleryBackZ - 0.08f), new Vector3(2.4f, 0.7f, 0.1f), sign);
            decor.Box("ExitSign", new Vector3(-56f, 7.5f, GalleryBackZ - 0.08f), new Vector3(1.6f, 0.6f, 0.1f), sign);
        }

        // ---- 魚の展示室（左の奥の壁の丸窓の水槽と、床に立つ円柱の水槽） ----

        // 2026-12-03 の要望: 左の背景の簡易な見た目のクラゲを、中央の水中トンネルの奥の魚のように綺麗に描ける別の生き物に（手前の掘り込みの
        // クラゲの水槽はそのまま）。丸窓は、トンネルの大水槽と同じ水の断面（深さで青が濃くなる・光の網と筋。Airerage/Water）の奥から、
        // 魚の群れが横切って現れては奥へ消える水槽にした（手本: 沖縄美ら海水族館の「サンゴの海」「熱帯魚の海」の小窓、海遊館の「グレート・
        // バリア・リーフ」。カクレクマノミとイソギンチャク、ナンヨウハギの群れ、イルカ）。円柱の水槽はイワシの群れの竜巻（手本: 海遊館・
        // 名古屋港水族館のマイワシのトルネード）。魚の形は Quaternius の Animated Fish Pack（CC0）。

        // 丸窓の水槽の中身。
        private enum ReefTheme
        {
            Clownfish,
            Tang,
            Tropical,
            Dolphin,
        }

        private const string FishPack = "Quaternius/AnimatedFish";

        private static void FishGallery(StageDecor decor)
        {
            Material ring = decor.Lit("KreiselRing", new Color(0.1f, 0.12f, 0.16f));
            ring.SetFloat("_Metallic", 0.7f);
            ring.SetFloat("_Smoothness", 0.7f);
            (Vector2 At, float Radius, ReefTheme Theme)[] windows =
            {
                (new Vector2(-58f, 12f), 4.2f, ReefTheme.Tang), (new Vector2(-46.5f, 27f), 5f, ReefTheme.Dolphin), (new Vector2(-33f, 17f), 3.4f, ReefTheme.Clownfish),
                (new Vector2(-24.5f, 32f), 3.2f, ReefTheme.Tropical), (new Vector2(-60f, 33f), 3f, ReefTheme.Clownfish), (new Vector2(-36f, 39f), 3.6f, ReefTheme.Tang),
            };
            for (int w = 0; w < windows.Length; w++)
            {
                (Vector2 at, float radius, ReefTheme theme) = windows[w];
                var window = new GameObject("ReefWindow").transform;
                window.SetParent(decor.Root, false);
                window.position = new Vector3(at.x, at.y, GalleryBackZ - 0.05f);
                GameObject frame = decor.Cylinder("Frame", window, Vector3.zero, new Vector3(radius * 2f + 0.7f, 0.12f, radius * 2f + 0.7f), ring);
                frame.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                // 水の断面（上は明るい水色、下ほど深い青。光の網と筋が揺れる）。イルカの水槽は外洋の青、ほかはサンゴ礁の明るい青。
                bool open = theme == ReefTheme.Dolphin;
                Material water = decor.Water($"ReefWater{w}", open ? new Color(0.12f, 0.48f, 0.8f) : new Color(0.1f, 0.62f, 0.8f),
                    open ? new Color(0.01f, 0.07f, 0.2f) : new Color(0.02f, 0.2f, 0.4f), true, at.y + radius + 0.5f, true);
                water.SetFloat("_DepthRange", radius * 2.4f);
                // 光の網は控えめに（強いと割れたガラスの模様に見えた）。光の筋は残す。
                water.SetFloat("_Caustics", 0.32f);
                water.SetFloat("_Shafts", 0.9f);
                GameObject disc = decor.Cylinder("Water", window, new Vector3(0f, 0f, -0.14f), new Vector3(radius * 2f, 0.04f, radius * 2f), water);
                disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                disc.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                ReefFloor(decor, window, radius, theme);
                // 魚の大きさは窓の大きさに合わせる（体長が半径のおよそ 2 割。小さいと暗い点にしか見えなかった）。模型の体長: Fish1 約 8、
                // Fish2 約 10、Fish3 約 7.6、Dolphin 約 9.2（模型の単位）。
                float fish = radius * 0.2f;
                switch (theme)
                {
                    case ReefTheme.Clownfish:
                        FishRing(decor, window, radius, "Fish3", fish / 7.6f, 0.5f, 3, 2, 0.15f, 0.7f);
                        FishRing(decor, window, radius, "Fish2", fish * 0.8f / 10f, 0.45f, 2, 3, -0.3f, -0.9f);
                        break;
                    case ReefTheme.Tang:
                        FishRing(decor, window, radius, "Fish2", fish / 10f, 0.55f, 3, 3, 0.2f, 1f);
                        FishRing(decor, window, radius, "Fish3", fish * 0.8f / 7.6f, 0.45f, 2, 2, -0.25f, -0.8f);
                        break;
                    case ReefTheme.Tropical:
                        FishRing(decor, window, radius, "Fish1", fish / 8f, 0.5f, 3, 3, 0.15f, 0.9f);
                        FishRing(decor, window, radius, "Fish3", fish * 0.8f / 7.6f, 0.45f, 2, 2, -0.3f, -0.8f);
                        break;
                    case ReefTheme.Dolphin:
                        FishRing(decor, window, radius, "Dolphin", radius * 0.45f / 9.2f, 1f, 2, 1, 0.1f, 1.6f);
                        FishRing(decor, window, radius, "Fish1", fish * 0.7f / 8f, 0.5f, 2, 5, -0.4f, -1.1f);
                        break;
                }
                // 水槽の中（魚・サンゴ・砂）は影を受けない: 展示室の天井の影の中でも、水槽の照明に照らされたように日の光で明るく色が見える
                // （トンネルの大水槽の魚と同じ照らされ方）。2026-12-03: 影を受けると、明るい水の前で黒い影絵になった。窓ごとの点の光も
                // 試したが、背景の小物のシェーダー（PropLit）は Forward+ の点の光を受けないので効かなかった。
                foreach (Renderer renderer in window.GetComponentsInChildren<Renderer>())
                {
                    if (renderer.name != "Frame")
                    {
                        renderer.receiveShadows = false;
                    }
                }
            }
            // 床に立つ円柱の水槽（ガラスの筒と水、上下の金具）。中はイワシの群れの竜巻。
            Material glass = decor.Transparent("ColumnGlass", new Color(0.6f, 0.85f, 1f, 0.16f));
            // 筒の中の水は半透明（中の魚が見えるように）。
            Material[] columnWaters = { decor.Transparent("ColumnWaterBlue", new Color(0.1f, 0.45f, 0.85f, 0.42f)),
                decor.Transparent("ColumnWaterTeal", new Color(0.05f, 0.5f, 0.62f, 0.42f)) };
            Material silver = decor.Lit("SardineSilver", new Color(0.72f, 0.8f, 0.88f));
            silver.SetFloat("_Metallic", 0.5f);
            silver.SetFloat("_Smoothness", 0.8f);
            int index = 0;
            foreach ((float x, float z, Material water) in new[] { (-55f, 8f, columnWaters[0]), (-24f, 9.5f, columnWaters[1]) })
            {
                var column = new GameObject("FishColumn").transform;
                column.SetParent(decor.Root, false);
                column.position = new Vector3(x, 0f, z);
                decor.Cylinder("Base", column, new Vector3(0f, 0.5f, 0f), new Vector3(4f, 0.5f, 4f), ring);
                decor.Cylinder("Cap", column, new Vector3(0f, 11.3f, 0f), new Vector3(4f, 0.3f, 4f), ring);
                decor.Cylinder("Water", column, new Vector3(0f, 6f, 0f), new Vector3(3.3f, 5f, 3.3f), water).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                decor.Cylinder("Glass", column, new Vector3(0f, 6f, 0f), new Vector3(3.6f, 5f, 3.6f), glass).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                // イワシの竜巻: 筒の中を同じ向きに回る銀色の小魚（1 つの網にまとめる）。上下の端ほど輪が細い。
                var parts = new List<CombineInstance>();
                Mesh fish = SmallFishMesh();
                for (int f = 0; f < 150; f++)
                {
                    float a = decor.Range(0f, Mathf.PI * 2f);
                    float y = decor.Range(-1f, 1f);
                    float r = Mathf.Lerp(0.55f, 1.3f, decor.Range(0f, 1f)) * (1f - 0.35f * y * y);
                    var p = new Vector3(Mathf.Cos(a) * r, y * 4.3f, Mathf.Sin(a) * r);
                    // 回る向きの接線へ頭を向ける（右回り）。少し上下に傾ける。
                    Quaternion facing = Quaternion.LookRotation(new Vector3(Mathf.Sin(a), decor.Range(-0.15f, 0.15f), -Mathf.Cos(a))) * Quaternion.Euler(90f, 0f, 0f);
                    parts.Add(new CombineInstance { mesh = fish, transform = Matrix4x4.TRS(p, facing, Vector3.one * decor.Range(0.5f, 0.62f)) });
                }
                Mesh school = TerrainSculpt.LoadOrCreateMesh("Aquarium", index == 0 ? "SardineColumnWest" : "SardineColumnEast");
                school.Clear();
                school.CombineMeshes(parts.ToArray(), true, true);
                UnityEditor.EditorUtility.SetDirty(school);
                var tornado = new GameObject("SardineTornado").transform;
                tornado.SetParent(column, false);
                tornado.localPosition = new Vector3(0f, 6f, 0f);
                tornado.gameObject.AddComponent<MeshFilter>().sharedMesh = school;
                var renderer = tornado.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = silver;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                tornado.gameObject.AddComponent<BackdropMotion>().ConfigureSpin(new Vector3(0f, index == 0 ? 42f : 36f, 0f));
                // 筒の底から立ちのぼる泡。
                new ParticleFx
                {
                    Name = "Bubbles", Rate = 8f, LifetimeMin = 3.2f, LifetimeMax = 3.8f, SpeedMin = 2.6f, SpeedMax = 3.2f, SizeMin = 0.06f, SizeMax = 0.16f,
                    ConeAngle = 4f, ConeRadius = 0.6f, Turbulence = 0.4f, Softness = 0.2f, MaxParticles = 40,
                    Colors = ParticleFx.Ramp(new[] { (new Color(0.85f, 0.95f, 1f), 0f), (Color.white, 1f) }, new[] { (0.7f, 0f), (0.6f, 0.8f), (0f, 1f) }),
                }.Build(column, new Vector3(0f, 1.2f, 0f), Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
                index++;
            }
            // 展示室の床の青い誘導灯（奥の壁に沿って）。
            Material guide = decor.Unlit("GalleryGuide", new Color(0.2f, 0.6f, 1.4f));
            decor.Box("GalleryGuide", new Vector3((-64f + TankLeft) * 0.5f, 0.03f, GalleryBackZ - 0.7f), new Vector3(TankLeft + 64f, 0.04f, 0.12f), guide);
        }

        // トンネルの大水槽と円柱の水槽の小魚（回転体。頭は +Y。Euler(90, 0, 0) で +Z へ向く）。
        private static Mesh SmallFishMesh()
        {
            return ProceduralMesh.Lathe("Aquarium", "FishBody", new[] { new Vector2(0f, -0.3f), new Vector2(0.08f, -0.15f), new Vector2(0.1f, 0.05f),
                new Vector2(0.05f, 0.25f), new Vector2(0f, 0.32f) }, 8);
        }

        /// <summary>
        /// 丸窓の水槽を横切る魚の群れ。窓の奥に中心を置いた大きな水平の輪の上を回り、輪の手前の端だけが水の断面より手前に出る（その間だけ
        /// 見える。ほかは不透明な水の断面と壁に隠れる）ので、魚は窓の奥から現れて横切り、奥へ消えて見える。見える幅は窓の半径の 0.72 倍、
        /// 高さは中心から ±height（窓の半径の割合）、手前に出るのは protrude m まで。schools 群 × 群ごとに perSchool 匹。speed は m/秒
        /// （負なら左へ）。
        /// </summary>
        private static void FishRing(StageDecor decor, Transform window, float radius, string model, float scale, float protrude, int schools, int perSchool,
            float height, float speed)
        {
            float half = radius * 0.72f;
            float ringRadius = (half * half + protrude * protrude) / (2f * protrude);
            var pivot = new GameObject($"FishRing_{model}").transform;
            pivot.SetParent(window, false);
            pivot.localPosition = new Vector3(0f, height * radius, -0.14f + ringRadius - protrude);
            float sign = speed >= 0f ? 1f : -1f;
            for (int g = 0; g < schools; g++)
            {
                float center = g / (float)schools * Mathf.PI * 2f + decor.Range(-0.3f, 0.3f);
                for (int f = 0; f < perSchool; f++)
                {
                    // 群れの中で少しずつ前後・上下にずらす（輪の手前の端の近くは窓の中に収まる）。
                    // 隣の魚とは体長（模型の約 9 単位 × scale）より少し広く空ける。
                    float a = center + decor.Range(-0.05f, 0.05f) + f * (scale * 12f / ringRadius) * sign;
                    float y = decor.Range(-0.18f, 0.18f) * radius;
                    float r = ringRadius - decor.Range(0f, protrude * 0.5f);
                    GameObject fish = ThirdPartyProps.PlaceMtl(decor, FishPack, model, Vector3.zero, 0f, 1f, new Color(0.92f, 0.98f, 1f), decor.Folder);
                    if (fish == null)
                    {
                        return;
                    }
                    fish.transform.SetParent(pivot, false);
                    // 輪の上の位置（角度 a。a = 0 が手前の端）と、泳ぐ向き（輪の接線。speed が正なら手前の端で +X）。
                    fish.transform.localPosition = new Vector3(Mathf.Sin(a) * r, y, -Mathf.Cos(a) * r);
                    fish.transform.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * sign);
                    fish.transform.localScale = Vector3.one * scale * decor.Range(0.85f, 1.15f);
                    foreach (Renderer renderer in fish.GetComponentsInChildren<Renderer>())
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }
            // Y の軸の正の回転では手前の端が −X へ動くので、+X へ泳がせる（speed が正）ときは負の角速度。
            pivot.gameObject.AddComponent<BackdropMotion>().ConfigureSpin(new Vector3(0f, -speed / ringRadius * Mathf.Rad2Deg, 0f));
        }

        // 丸窓の水槽の底（窓の円の中に収まる、サンゴとイソギンチャク）。
        private static void ReefFloor(StageDecor decor, Transform window, float radius, ReefTheme theme)
        {
            Material coral = decor.Lit("TankCoral", new Color(0.9f, 0.38f, 0.42f));
            Material coralB = decor.Lit("TankCoralViolet", new Color(0.55f, 0.35f, 0.85f));
            Material anemone = decor.Lit("ReefAnemone", new Color(0.95f, 0.62f, 0.78f));
            Material sand = decor.Lit("ReefSand", new Color(0.62f, 0.7f, 0.74f));
            if (theme == ReefTheme.Dolphin)
            {
                return;
            }
            // 砂の小山（円の下の縁の内側）。
            decor.Sphere("ReefSand", window, new Vector3(0f, -radius * 0.78f, -0.2f), new Vector3(radius * 1.1f, radius * 0.26f, 0.2f), sand)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * radius * 0.26f + decor.Range(-0.1f, 0.1f) * radius;
                float size = decor.Range(0.12f, 0.2f) * radius;
                decor.Sphere("Coral", window, new Vector3(x, -radius * 0.64f, -0.26f), new Vector3(size, size * 0.8f, 0.24f), i % 2 == 0 ? coral : coralB)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            if (theme != ReefTheme.Clownfish)
            {
                return;
            }
            // イソギンチャク（細い触手の束。カクレクマノミのすみか）。
            var tuft = new GameObject("Anemone").transform;
            tuft.SetParent(window, false);
            tuft.localPosition = new Vector3(radius * 0.12f, -radius * 0.6f, -0.32f);
            for (int k = 0; k < 18; k++)
            {
                float lean = decor.Range(-40f, 40f);
                GameObject arm = decor.Sphere("Tentacle", tuft, Vector3.zero, new Vector3(0.07f, 0.42f, 0.07f) * radius * 0.4f, anemone);
                arm.transform.localRotation = Quaternion.Euler(decor.Range(-15f, 15f), 0f, lean);
                arm.transform.localPosition = arm.transform.localRotation * new Vector3(0f, 0.15f * radius * 0.4f, 0f);
                arm.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // 床に掘り込んだクラゲの水槽: 手前のアクリルと金具、奥の光る壁、縁の金具（水はギミックの見た目 StageZoneView が描く）。
        private static void JellyPit(StageDecor decor)
        {
            Material acrylic = decor.Transparent("Acrylic", new Color(0.7f, 0.9f, 1f, 0.14f));
            Material frame = decor.Lit("AcrylicFrame", new Color(0.12f, 0.16f, 0.2f));
            frame.SetFloat("_Metallic", 0.6f);
            Material back = decor.Water("JellyPitBack", new Color(0.12f, 0.45f, 0.8f), new Color(0.04f, 0.08f, 0.3f), true, PitSurface, true);
            back.SetFloat("_DepthRange", 8f);
            back.SetFloat("_Caustics", 0.8f);
            back.SetFloat("_Shafts", 0.9f);
            const float left = PitLeft + 0.02f;
            const float right = PitRight - 0.02f;
            float width = right - left;
            float cx = (left + right) * 0.5f;
            decor.Box("PitGlass", new Vector3(cx, (PitBottom + Floor) * 0.5f, PitFrontZ - 0.12f), new Vector3(width, Floor - PitBottom - 0.04f, 0.06f), acrylic)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            decor.Box("PitGlassTop", new Vector3(cx, Floor - 0.06f, PitFrontZ - 0.2f), new Vector3(width, 0.14f, 0.12f), frame);
            decor.Box("PitGlassBottom", new Vector3(cx, PitBottom + 0.06f, PitFrontZ - 0.2f), new Vector3(width, 0.14f, 0.12f), frame);
            for (float x = left + 4f; x < right - 1f; x += 4f)
            {
                decor.Box("PitMullion", new Vector3(x, (PitBottom + Floor) * 0.5f, PitFrontZ - 0.2f), new Vector3(0.1f, Floor - PitBottom - 0.1f, 0.1f), frame);
            }
            decor.Box("PitBack", new Vector3(cx, (PitBottom + Floor) * 0.5f, PitBackZ + 0.15f), new Vector3(width, Floor - PitBottom - 0.04f, 0.3f), back);
            // 縁の金具（床の高さの手すりの土台）と、水面の下の青い照明。
            foreach (float x in new[] { PitLeft, PitRight })
            {
                decor.Box("PitEdge", new Vector3(x, 0.04f, 0f), new Vector3(0.24f, 0.1f, 4.2f), frame);
            }
            Material light = decor.Unlit("PitLight", new Color(0.4f, 0.9f, 1.6f));
            decor.Box("PitLight", new Vector3(cx, PitSurface - 0.3f, 2.38f), new Vector3(width - 0.4f, 0.1f, 0.1f), light);
        }

        // ---- 中央の水中トンネルと大水槽 ----

        // トンネルの筒の断面（z, y）: 手前の縦の壁 → 半円のアーチ → 奥の縦の壁（前から後ろへ）。
        private static List<Vector2> TubeProfile(int arc)
        {
            var points = new List<Vector2> { new Vector2(-TubeHalfWidth, 0f), new Vector2(-TubeHalfWidth, TubeWall) };
            for (int i = 1; i < arc; i++)
            {
                float a = Mathf.PI - Mathf.PI * i / arc;
                points.Add(new Vector2(Mathf.Cos(a) * TubeHalfWidth, TubeWall + Mathf.Sin(a) * TubeHalfWidth));
            }
            points.Add(new Vector2(TubeHalfWidth, TubeWall));
            points.Add(new Vector2(TubeHalfWidth, 0f));
            return points;
        }

        // 筒のアクリルの網（x の向きに length。面は両面に見える半透明の材質で使う）。
        private static Mesh TubeShell(float length)
        {
            List<Vector2> profile = TubeProfile(20);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i < profile.Count; i++)
            {
                Vector2 p = profile[i];
                Vector2 n = p.y > TubeWall ? (p - new Vector2(0f, TubeWall)).normalized : new Vector2(Mathf.Sign(p.x), 0f);
                foreach (float x in new[] { -length * 0.5f, length * 0.5f })
                {
                    vertices.Add(new Vector3(x, p.y, p.x));
                    normals.Add(new Vector3(0f, n.y, n.x));
                    uvs.Add(new Vector2(x / length + 0.5f, i / (float)(profile.Count - 1)));
                }
            }
            for (int i = 0; i < profile.Count - 1; i++)
            {
                int a = i * 2;
                triangles.Add(a);
                triangles.Add(a + 2);
                triangles.Add(a + 1);
                triangles.Add(a + 1);
                triangles.Add(a + 2);
                triangles.Add(a + 3);
            }
            Mesh mesh = TerrainSculpt.LoadOrCreateMesh("Aquarium", "TunnelShell");
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            UnityEditor.EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // 水中トンネル（手本: 海遊館・八景島シーパラダイス・ドバイ水族館の水中トンネル。アクリルの筒を金属のリブで区切り、床は暗い通路と
        // 青い誘導灯。筒の外は青い水で、上を魚が泳ぐ）。遊ぶ面の上の大水槽（地形 TunnelTank）は見た目を外し、手前の水と枠で見せる。
        private static void TunnelTank(StageDecor decor)
        {
            Transform terrain = GameObject.Find("Terrain").transform;
            Transform tankBox = terrain.Find("TunnelTank");
            Object.DestroyImmediate(tankBox.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(tankBox.GetComponent<MeshFilter>());
            var model = new GameObject("TunnelTankModel").transform;
            model.SetParent(decor.Root, false);

            Material acrylic = decor.Transparent("TubeAcrylic", new Color(0.72f, 0.9f, 1f, 0.1f));
            Material frame = decor.Lit("AcrylicFrame", new Color(0.12f, 0.16f, 0.2f));
            Material walk = decor.Lit("TunnelWalkway", new Color(0.05f, 0.07f, 0.11f));
            walk.SetFloat("_Smoothness", 0.85f);
            Material guide = decor.Unlit("TunnelGuide", new Color(0.25f, 0.75f, 1.6f));
            Material rail = decor.Lit("TunnelRail", new Color(0.6f, 0.65f, 0.7f));
            rail.SetFloat("_Metallic", 0.8f);
            float length = TankRight - TankLeft;

            // 筒（アクリル）と金属のリブ（3m ごと。両端は太い口の枠）。
            ProceduralMesh.Place("TubeShell", model, TubeShell(length), Vector3.zero, Quaternion.identity, Vector3.one, acrylic)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            List<Vector2> profile = TubeProfile(16);
            var path = new Vector3[profile.Count];
            var radii = new float[profile.Count];
            for (int i = 0; i < profile.Count; i++)
            {
                path[i] = new Vector3(0f, profile[i].y, profile[i].x);
                radii[i] = 0.08f;
            }
            Mesh rib = ProceduralMesh.Tube("Aquarium", "TunnelRib", path, radii, 6);
            for (float x = TankLeft + 3f; x < TankRight - 1f; x += 3f)
            {
                ProceduralMesh.Place("TunnelRib", model, rib, new Vector3(x, 0f, 0f), Quaternion.identity, Vector3.one, frame)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (float x in new[] { TankLeft, TankRight })
            {
                ProceduralMesh.Place("TunnelMouth", model, rib, new Vector3(x, 0f, 0f), Quaternion.identity, new Vector3(5f, 1.02f, 1.02f), frame);
            }
            // 通路の床（暗い床と両側の青い誘導灯）と手すり。
            decor.Box("Walkway", model, new Vector3(0f, -0.1f, 0f), new Vector3(length, 0.24f, TubeHalfWidth * 2f - 0.1f), walk);
            foreach (float z in new[] { -1f, 1f })
            {
                decor.Box("WalkGuide", model, new Vector3(0f, 0.035f, z * (TubeHalfWidth - 0.35f)), new Vector3(length - 0.4f, 0.03f, 0.08f), guide)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                decor.Box("HandRail", model, new Vector3(0f, 0.95f, z * (TubeHalfWidth - 0.25f)), new Vector3(length - 0.6f, 0.05f, 0.05f), rail)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // 大水槽の手前のガラス（z -6）: 筒より上は青い水の断面、筒の高さはうすい水色（中の人が見えるように）。枠と縦の桟。
            Material front = decor.Water("TunnelTankFront", new Color(0.18f, 0.6f, 0.86f), new Color(0.02f, 0.14f, 0.34f), true, TankTop, false);
            front.SetFloat("_DepthRange", 14f);
            front.SetFloat("_Opacity", 0.32f);
            front.SetFloat("_DeepOpacity", 0.55f);
            front.SetFloat("_Caustics", 0.7f);
            front.SetFloat("_Shafts", 0.9f);
            decor.Quad("TankFrontWater", model, new Vector3(0f, (TunnelTop + TankTop) * 0.5f, TankFrontZ), new Vector2(length, TankTop - TunnelTop), front);
            decor.Quad("TankFrontTint", model, new Vector3(0f, TunnelTop * 0.5f, TankFrontZ), new Vector2(length, TunnelTop),
                decor.Transparent("TankFrontTint", new Color(0.18f, 0.5f, 0.9f, 0.12f)));
            decor.Box("TankFrameTop", model, new Vector3(0f, TankTop - 0.1f, TankFrontZ - 0.08f), new Vector3(length + 0.6f, 0.3f, 0.16f), frame);
            decor.Box("TankFrameBottom", model, new Vector3(0f, 0.12f, TankFrontZ - 0.08f), new Vector3(length + 0.6f, 0.24f, 0.16f), frame);
            foreach (float x in new[] { TankLeft, TankRight })
            {
                decor.Box("TankFramePost", model, new Vector3(x, TankTop * 0.5f, TankFrontZ - 0.08f), new Vector3(0.5f, TankTop, 0.2f), frame);
                // 大水槽の横の壁（筒より奥。内側は暗い青の擬岩）。
                decor.Box("TankSideWall", model, new Vector3(x + (x < 0f ? -0.25f : 0.25f), TankTop * 0.5f, (TubeHalfWidth + TankBackZ) * 0.5f + 0.2f),
                    new Vector3(0.5f, TankTop, TankBackZ - TubeHalfWidth), decor.Lit("TankInnerWall", new Color(0.04f, 0.11f, 0.19f)));
            }
            foreach (float x in new[] { -6f, 6f })
            {
                decor.Box("TankMullion", model, new Vector3(x, (TunnelTop + TankTop) * 0.5f, TankFrontZ - 0.06f), new Vector3(0.12f, TankTop - TunnelTop, 0.1f), frame);
            }
            // 筒の奥の水: 半透明の水の断面を奥行きの違う 3 枚重ねて、奥へ行くほど青く濃く見せる（水の中の見通しは数十 m で青に溶ける）。
            // 筒より奥なので、トンネルの中の人には重ならない。
            Material haze = decor.Water("TankHaze", new Color(0.1f, 0.46f, 0.76f), new Color(0.02f, 0.11f, 0.28f), true, TankTop, false);
            haze.SetFloat("_DepthRange", 16f);
            haze.SetFloat("_Opacity", 0.24f);
            haze.SetFloat("_DeepOpacity", 0.42f);
            haze.SetFloat("_Caustics", 0.45f);
            haze.SetFloat("_Shafts", 0.8f);
            foreach (float z in new[] { 7f, 15f, 26f })
            {
                decor.Quad("TankHaze", model, new Vector3(0f, TankTop * 0.5f, z), new Vector2(length, TankTop), haze)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // 水面: 下からは銀色に光る裏（全反射）、給餌のデッキからは室内の暗い天井を映す水面（デッキの格子より奥）。
            GameObject under = decor.Quad("TankSurfaceUnder", model, new Vector3(0f, TankTop - 0.3f, (TankFrontZ + TankBackZ) * 0.5f), new Vector2(length, TankBackZ - TankFrontZ),
                decor.Transparent("TankSurfaceUnder", new Color(0.65f, 0.88f, 1f, 0.22f)));
            under.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            Material top = decor.Water("TankSurfaceTop", new Color(0.12f, 0.45f, 0.62f), new Color(0.02f, 0.1f, 0.22f), false, TankTop, false);
            top.SetColor("_SkyColor", new Color(0.05f, 0.08f, 0.14f));
            top.SetColor("_HorizonColor", new Color(0.16f, 0.26f, 0.36f));
            GameObject surface = decor.Quad("TankSurface", model, new Vector3(0f, TankTop - 0.15f, (8f + TankBackZ) * 0.5f), new Vector2(length, TankBackZ - 8f), top);
            surface.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Material deep = decor.Water("TankDeep", new Color(0.12f, 0.46f, 0.7f), new Color(0.01f, 0.05f, 0.15f), true, TankTop + 4f, true);
            deep.SetFloat("_DepthRange", 24f);
            deep.SetFloat("_Caustics", 0.35f);
            deep.SetFloat("_Shafts", 0.9f);
            decor.Quad("TankBack", model, new Vector3(0f, TankTop * 0.5f, TankBackZ), new Vector2(length + 2f, TankTop + 1f), deep);
        }

        // 大水槽の中: 砂と岩とサンゴと海藻、筒のまわりを回るサメ、魚の群れ、奥を横切るジンベエザメとマンタ、イワシの群れ、立ちのぼる泡。
        private static void TankLife(StageDecor decor)
        {
            // 水の中の砂（水の青に染まって見える）。
            Material sand = decor.Lit("TankSand", new Color(0.32f, 0.42f, 0.48f));
            Material coral = decor.Lit("TankCoral", new Color(0.9f, 0.38f, 0.42f));
            Material coralB = decor.Lit("TankCoralViolet", new Color(0.55f, 0.35f, 0.85f));
            Material kelp = decor.Lit("TankKelp", new Color(0.2f, 0.45f, 0.2f));
            decor.Box("TankSandFront", new Vector3(0f, 0.15f, (TankFrontZ + -TubeHalfWidth) * 0.5f), new Vector3(TankRight - TankLeft, 0.3f, -TankFrontZ - TubeHalfWidth - 0.1f), sand)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            decor.Box("TankSand", new Vector3(0f, 0.2f, (TubeHalfWidth + TankBackZ) * 0.5f), new Vector3(TankRight - TankLeft, 0.4f, TankBackZ - TubeHalfWidth - 0.2f), sand)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 26; i++)
            {
                var p = new Vector3(decor.Range(TankLeft + 1.5f, TankRight - 1.5f), 0.35f, decor.Range(TubeHalfWidth + 1f, 30f));
                switch (i % 4)
                {
                    case 0:
                        ThirdPartyProps.PlaceMtl(decor, "Kenney/Nature", i % 8 == 0 ? "rock_tallA" : "rock_largeD", p, decor.Range(0f, 360f), decor.Range(1.6f, 3.2f),
                            new Color(0.55f, 0.66f, 0.74f), decor.Folder);
                        break;
                    case 1:
                        decor.Sphere("Coral", p + Vector3.up * 0.3f, new Vector3(decor.Range(0.7f, 1.4f), decor.Range(0.5f, 1f), decor.Range(0.7f, 1.2f)), i % 8 == 1 ? coral : coralB);
                        break;
                    default:
                        decor.Box("Kelp", p + Vector3.up * 2.5f, new Vector3(0.18f, decor.Range(3.5f, 6f), 0.06f), kelp).transform.rotation = Quaternion.Euler(decor.Range(-6f, 6f), decor.Range(0f, 90f), decor.Range(-8f, 8f));
                        break;
                }
            }
            // サメ（筒の上と奥で大きく回る。手前の水では人に重ならない高さ）。
            Material shark = decor.Lit("Shark", new Color(0.42f, 0.48f, 0.55f));
            Material belly = decor.Lit("SharkBelly", new Color(0.82f, 0.84f, 0.86f));
            Mesh body = ProceduralMesh.Lathe("Aquarium", "SharkBody", new[] { new Vector2(0f, -1.8f), new Vector2(0.28f, -1.3f), new Vector2(0.46f, -0.3f),
                new Vector2(0.4f, 0.6f), new Vector2(0.18f, 1.4f), new Vector2(0.05f, 1.9f) }, 14);
            for (int i = 0; i < 3; i++)
            {
                var pivot = new GameObject("SharkOrbit").transform;
                pivot.SetParent(decor.Root, false);
                pivot.position = new Vector3(-8f + i * 8f, 12.5f + i * 2f, 12f + i * 3f);
                pivot.rotation = Quaternion.Euler(0f, i * 130f, 0f);
                var s = new GameObject("Shark").transform;
                s.SetParent(pivot, false);
                s.localPosition = new Vector3(4.5f, 0f, 0f);
                s.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ProceduralMesh.Place("Body", s, body, Vector3.zero, Quaternion.identity, new Vector3(1.4f, 1.2f, 1.1f), shark);
                decor.Box("Dorsal", s, new Vector3(0f, 0.2f, -0.6f), new Vector3(0.06f, 0.9f, 0.7f), shark).transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);
                decor.Box("Tail", s, new Vector3(0f, -2.4f, 0f), new Vector3(0.06f, 0.6f, 1.2f), shark).transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
                decor.Box("Belly", s, new Vector3(0f, 0.2f, 0.42f), new Vector3(0.5f, 1.6f, 0.06f), belly);
                pivot.gameObject.AddComponent<BackdropMotion>().ConfigureSpin(new Vector3(0f, i % 2 == 0 ? 13f : -10f, 0f));
            }
            // 小さな魚の群れ（輪になって回る）。
            Material[] fishColors = { decor.Lit("FishYellow", new Color(0.95f, 0.8f, 0.2f)), decor.Lit("FishSilver", new Color(0.75f, 0.8f, 0.86f)),
                decor.Lit("FishBlue", new Color(0.2f, 0.45f, 0.95f)) };
            Mesh fish = SmallFishMesh();
            for (int g = 0; g < 5; g++)
            {
                var pivot = new GameObject("FishSchool").transform;
                pivot.SetParent(decor.Root, false);
                pivot.position = new Vector3(decor.Range(-12f, 12f), decor.Range(10.5f, 17f), decor.Range(7f, 16f));
                Material color = fishColors[g % fishColors.Length];
                for (int f = 0; f < 16; f++)
                {
                    float a = f / 16f * Mathf.PI * 2f;
                    var at = new Vector3(Mathf.Cos(a) * decor.Range(2f, 3f), decor.Range(-0.6f, 0.6f), Mathf.Sin(a) * decor.Range(2f, 3f));
                    ProceduralMesh.Place("Fish", pivot, fish, at, Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a))) * Quaternion.Euler(90f, 0f, 0f),
                        Vector3.one, color).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                pivot.gameObject.AddComponent<BackdropMotion>().ConfigureSpin(new Vector3(0f, decor.Range(25f, 40f) * (g % 2 == 0 ? 1f : -1f), 0f));
            }
            // 奥: ジンベエザメ（約 11m。左右の壁の向こうで回り込む）、マンタ 2 匹、イワシの群れ。
            Material skin = decor.Lit("WhaleSharkSkin", new Color(0.2f, 0.27f, 0.36f));
            Material spots = decor.Lit("WhaleSharkSpots", new Color(0.78f, 0.84f, 0.88f));
            Transform whaleShark = WhaleShark(decor, skin, spots);
            whaleShark.position = new Vector3(-10f, 11f, 34f);
            whaleShark.gameObject.AddComponent<BackdropMotion>().ConfigureDrift(new Vector3(1.4f, 0f, 0f), -60f, 60f);
            Material manta = decor.Lit("MantaSkin", new Color(0.12f, 0.15f, 0.2f));
            Mesh mantaMesh = MantaMesh();
            foreach ((Vector3 at, float speed, float scale) in new[] { (new Vector3(14f, 15f, 24f), -2f, 1f), (new Vector3(-30f, 6f, 40f), 1.6f, 1.3f) })
            {
                var ray = new GameObject("Manta").transform;
                ray.SetParent(decor.Root, false);
                ray.position = at;
                ProceduralMesh.Place("Body", ray, mantaMesh, Vector3.zero, Quaternion.Euler(0f, speed > 0f ? 90f : -90f, speed > 0f ? -8f : 8f), Vector3.one * scale, manta)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                ray.gameObject.AddComponent<BackdropMotion>().ConfigureDrift(new Vector3(speed, 0f, 0f), -60f, 60f);
            }
            Material silver = decor.Lit("SardineSilver", new Color(0.72f, 0.8f, 0.88f));
            silver.SetFloat("_Metallic", 0.5f);
            silver.SetFloat("_Smoothness", 0.8f);
            foreach ((Vector3 at, float radius, float spin) in new[] { (new Vector3(-9f, 8f, 26f), 3.2f, 34f), (new Vector3(9f, 14f, 32f), 3.8f, -28f) })
            {
                var parts = new List<CombineInstance>();
                for (int f = 0; f < 180; f++)
                {
                    float a = decor.Range(0f, Mathf.PI * 2f);
                    float y = decor.Range(-1f, 1f);
                    float r = radius * decor.Range(0.7f, 1f) * Mathf.Sqrt(1f - y * y * 0.8f);
                    var p = new Vector3(Mathf.Cos(a) * r, y * radius * 0.8f, Mathf.Sin(a) * r);
                    Quaternion facing = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(spin)) * Quaternion.Euler(90f, 0f, 0f);
                    parts.Add(new CombineInstance { mesh = fish, transform = Matrix4x4.TRS(p, facing, Vector3.one * decor.Range(0.9f, 1.2f)) });
                }
                Mesh school = TerrainSculpt.LoadOrCreateMesh("Aquarium", at.x < 0f ? "SardineBallWest" : "SardineBallEast");
                school.Clear();
                school.CombineMeshes(parts.ToArray(), true, true);
                UnityEditor.EditorUtility.SetDirty(school);
                var ball = new GameObject("SardineBall").transform;
                ball.SetParent(decor.Root, false);
                ball.position = at;
                ball.gameObject.AddComponent<MeshFilter>().sharedMesh = school;
                var renderer = ball.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = silver;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                ball.gameObject.AddComponent<BackdropMotion>().ConfigureSpin(new Vector3(0f, spin, 0f));
            }
            // 立ちのぼる泡（筒の奥の砂から水面へ）。
            var fx = new GameObject("BubbleFx").transform;
            fx.SetParent(decor.Root, false);
            foreach (float x in new[] { -12f, 4f, 13f })
            {
                new ParticleFx
                {
                    Name = "Bubbles", Rate = 14f, LifetimeMin = 4.5f, LifetimeMax = 5.5f, SpeedMin = 3f, SpeedMax = 3.8f, SizeMin = 0.08f, SizeMax = 0.22f,
                    ConeAngle = 6f, ConeRadius = 0.3f, Turbulence = 0.5f, Softness = 0.2f, MaxParticles = 90,
                    Colors = ParticleFx.Ramp(new[] { (new Color(0.85f, 0.95f, 1f), 0f), (Color.white, 1f) }, new[] { (0.7f, 0f), (0.6f, 0.8f), (0f, 1f) }),
                }.Build(fx, new Vector3(x, 0.4f, 7f), Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            }
        }

        // 給餌のデッキのまわり（地形のデッキの奥と手前へ広がる格子の床と、縁の手すり）。
        private static void FeedingDeckRails(StageDecor decor)
        {
            Material grate = decor.Lit("DeckGrating", new Color(0.32f, 0.36f, 0.4f));
            grate.SetFloat("_Metallic", 0.6f);
            Material rail = decor.Lit("DeckRail", new Color(0.85f, 0.75f, 0.2f));
            float width = TankRight - TankLeft;
            decor.Box("DeckGratingBack", new Vector3(0f, TankTop + 0.25f, 5f), new Vector3(width, 0.18f, 5.8f), grate);
            decor.Box("DeckGratingFront", new Vector3(0f, TankTop + 0.25f, -3.9f), new Vector3(width, 0.18f, 3.6f), grate);
            decor.Box("DeckRailBack", new Vector3(0f, TankTop + 1.6f, 7.8f), new Vector3(width, 0.06f, 0.06f), rail);
            for (float x = TankLeft + 1f; x <= TankRight - 1f; x += 3f)
            {
                decor.Box("DeckPost", new Vector3(x, TankTop + 0.95f, 7.8f), new Vector3(0.06f, 1.3f, 0.06f), rail);
            }
            // 給餌のバケツと網（デッキの奥）。
            Material bucket = decor.Lit("FeedBucket", new Color(0.9f, 0.9f, 0.88f));
            decor.Cylinder("FeedBucket", new Vector3(-6f, TankTop + 0.65f, 5.5f), new Vector3(0.7f, 0.3f, 0.7f), bucket);
            decor.Cylinder("FeedBucket", new Vector3(-5.1f, TankTop + 0.65f, 6.1f), new Vector3(0.7f, 0.3f, 0.7f), bucket);
        }

        // ---- 屋外の海獣エリア ----

        // 屋外の地面（遊ぶ面の奥の舗装）・アシカのプール（水面・縁・岩）・アシカの岩・柵・街灯・木（手本: 鴨川シーワールド・八景島
        // シーパラダイス・名古屋港水族館の屋外の海獣のプール。白い縁石の囲いに擬岩、水面の上の岩でアシカやアザラシが休む）。
        private static void Outdoor(StageDecor decor)
        {
            Material pave = decor.Lit("OutdoorPaving", new Color(0.66f, 0.66f, 0.64f));
            Material coping = decor.Lit("PoolCoping", new Color(0.88f, 0.88f, 0.85f));
            Material rock = decor.Lit("PoolRock", new Color(0.52f, 0.49f, 0.45f));
            rock.SetFloat("_Smoothness", 0.4f);
            Material fence = decor.Lit("PoolFence", new Color(0.92f, 0.92f, 0.9f));
            const float right = 95f;
            float poolFront = 5f;
            float poolBack = 28f;
            decor.Box("OutdoorPaving", new Vector3((BuildingEdge + right) * 0.5f, -0.3f, (2.05f + poolFront) * 0.5f), new Vector3(right - BuildingEdge, 0.6f, poolFront - 2.05f), pave);
            decor.Box("PoolCopingFront", new Vector3((BuildingEdge + 2f + right) * 0.5f, 0.06f, poolFront + 0.3f), new Vector3(right - BuildingEdge - 2f, 0.36f, 0.6f), coping);
            decor.Box("PoolCopingBack", new Vector3((BuildingEdge + 2f + right) * 0.5f, 0.06f, poolBack + 0.3f), new Vector3(right - BuildingEdge - 2f, 0.36f, 0.6f), coping);
            decor.Box("PoolCopingWest", new Vector3(BuildingEdge + 1.7f, 0.06f, (poolFront + poolBack) * 0.5f + 0.3f), new Vector3(0.6f, 0.36f, poolBack - poolFront), coping);
            // プールの水面（不透明の水。夕暮れの空を映す）。
            Material pool = decor.Water("SeaLionPool", new Color(0.1f, 0.32f, 0.42f), new Color(0.02f, 0.1f, 0.18f), false, PoolSurface, true);
            // 夕暮れの空を映す（群青の空と、地平線の夕焼け）。
            pool.SetColor("_SkyColor", new Color(0.12f, 0.18f, 0.36f));
            pool.SetColor("_HorizonColor", new Color(0.5f, 0.36f, 0.4f));
            pool.SetFloat("_Caustics", 0.2f);
            GameObject water = decor.Quad("SeaLionPool", new Vector3((BuildingEdge + 2f + right) * 0.5f, PoolSurface, (poolFront + poolBack) * 0.5f + 0.3f),
                new Vector2(right - BuildingEdge - 2.6f, poolBack - poolFront), pool);
            water.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            // 縁の柵（白い手すり。プールの手前）。
            decor.Box("FenceRail", new Vector3((BuildingEdge + 2f + right) * 0.5f, 1.05f, poolFront - 0.1f), new Vector3(right - BuildingEdge - 2f, 0.07f, 0.07f), fence);
            decor.Box("FenceRailLow", new Vector3((BuildingEdge + 2f + right) * 0.5f, 0.55f, poolFront - 0.1f), new Vector3(right - BuildingEdge - 2f, 0.05f, 0.05f), fence);
            for (float x = BuildingEdge + 2.5f; x < right; x += 2.5f)
            {
                decor.Box("FencePost", new Vector3(x, 0.55f, poolFront - 0.1f), new Vector3(0.07f, 1.1f, 0.07f), fence);
            }
            // アシカの岩（平らな頂き。アシカとボールのかごが乗る）と、プールの擬岩。
            Mesh rockMesh = ProceduralMesh.Lathe("Aquarium", "SeaLionRock", new[] { new Vector2(2.9f, -1.4f), new Vector2(2.7f, -0.2f), new Vector2(2.5f, 0.9f),
                new Vector2(2.3f, 1.9f), new Vector2(2.05f, 2.55f), new Vector2(1.5f, 2.78f), new Vector2(0f, SeaLionRockTop) }, 9);
            ProceduralMesh.Place("SeaLionRock", decor.Root, rockMesh, new Vector3(SeaLionX, 0f, SeaLionZ), Quaternion.Euler(0f, 17f, 0f), Vector3.one, rock);
            foreach ((Vector3 at, string model, float scale) in new[]
            {
                (new Vector3(SeaLionX - 2.6f, PoolSurface - 0.3f, SeaLionZ - 1.8f), "rock_largeB", 2.6f), (new Vector3(SeaLionX + 2.8f, PoolSurface - 0.3f, SeaLionZ + 1.2f), "rock_largeD", 2.4f),
                (new Vector3(28.5f, PoolSurface - 0.4f, 12f), "rock_largeB", 3.4f), (new Vector3(52f, PoolSurface - 0.4f, 16f), "rock_tallA", 3.8f),
                (new Vector3(60f, PoolSurface - 0.4f, 9f), "rock_largeD", 3.6f), (new Vector3(70f, PoolSurface - 0.4f, 20f), "rock_tallC", 4.2f),
                (new Vector3(46f, PoolSurface - 0.4f, 24f), "rock_largeB", 3f),
            })
            {
                ThirdPartyProps.PlaceMtl(decor, "Kenney/Nature", model, at, decor.Range(0f, 360f), scale, new Color(0.5f, 0.47f, 0.43f), decor.Folder);
            }
            // 岩の上で休むゴマフアザラシ 2 頭（灰色に黒い斑点の、丸い体）。
            Material seal = decor.Lit("SealCoat", new Color(0.58f, 0.6f, 0.62f));
            seal.SetFloat("_Smoothness", 0.7f);
            Material spot = decor.Lit("SealSpot", new Color(0.18f, 0.19f, 0.2f));
            foreach ((Vector3 at, float yaw) in new[] { (new Vector3(28.5f, 1.15f, 12.6f), 30f), (new Vector3(60f, 1.25f, 9.4f), -140f) })
            {
                var body = new GameObject("HarborSeal").transform;
                body.SetParent(decor.Root, false);
                body.position = at;
                body.rotation = Quaternion.Euler(0f, yaw, 0f);
                decor.Sphere("Body", body, Vector3.zero, new Vector3(1.6f, 0.62f, 0.7f), seal);
                decor.Sphere("Head", body, new Vector3(0.82f, 0.22f, 0f), new Vector3(0.42f, 0.38f, 0.4f), seal);
                decor.Sphere("Nose", body, new Vector3(1.02f, 0.2f, 0f), new Vector3(0.08f, 0.07f, 0.1f), spot);
                decor.Box("Tail", body, new Vector3(-0.9f, -0.12f, 0f), new Vector3(0.3f, 0.05f, 0.34f), seal);
                for (int i = 0; i < 9; i++)
                {
                    decor.Sphere("Spot", body, new Vector3(decor.Range(-0.6f, 0.6f), decor.Range(0.12f, 0.28f), decor.Range(-0.28f, 0.28f)), Vector3.one * decor.Range(0.06f, 0.11f), spot)
                        .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            // 街灯（夕方の暖かい灯り）と、プールの奥の木。
            Material lamp = decor.Unlit("LampGlow", new Color(2.2f, 1.7f, 1.1f));
            Material pole = decor.Lit("LampPole", new Color(0.2f, 0.22f, 0.25f));
            foreach (float x in new[] { 26f, 44f, 62f, 80f })
            {
                decor.Cylinder("LampPole", new Vector3(x, 2.6f, 3.4f), new Vector3(0.14f, 2.6f, 0.14f), pole);
                decor.Sphere("LampGlobe", new Vector3(x, 5.4f, 3.4f), Vector3.one * 0.5f, lamp).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            string[] trees = { "CommonTree_1", "CommonTree_3", "CommonTree_5" };
            for (int i = 0; i < 12; i++)
            {
                var at = new Vector3(BuildingEdge + 6f + i * 6.2f + decor.Range(-1.5f, 1.5f), 0f, decor.Range(50f, 58f));
                ThirdPartyProps.PlaceMtl(decor, "Quaternius/Nature", trees[i % trees.Length], at, decor.Range(0f, 360f), decor.Range(1.8f, 2.4f),
                    new Color(0.3f, 0.36f, 0.42f), decor.Folder);
            }
            // スタンドの奥の地面（夕暮れの芝）。
            Material lawn = decor.Lit("OutdoorLawn", new Color(0.14f, 0.2f, 0.18f));
            decor.Box("OutdoorLawn", new Vector3((BuildingEdge + 140f) * 0.5f, -0.6f, 100f), new Vector3(140f - BuildingEdge, 0.4f, 140f), lawn)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ペンギンの氷のまわり: 奥の雪の吹きだまりと氷の塊、右の端の岩場の雪（ペンギンそのものは仕掛け。AquariumAnimals）。
        private static void PenguinShore(StageDecor decor)
        {
            Material snow = decor.Lit("PenguinSnow", new Color(0.9f, 0.95f, 1f));
            Material ice = decor.Lit("IceBlock", new Color(0.72f, 0.88f, 0.96f));
            ice.SetFloat("_Smoothness", 0.85f);
            decor.Box("SnowDrift", new Vector3(35.5f, 0.12f, 2.9f), new Vector3(23f, 0.26f, 1.6f), snow);
            for (int i = 0; i < 9; i++)
            {
                var at = new Vector3(decor.Range(25f, 47f), 0.1f, decor.Range(2.6f, 4.2f));
                GameObject chunk = decor.Box("IceChunk", at, new Vector3(decor.Range(0.5f, 1.3f), decor.Range(0.4f, 0.9f), decor.Range(0.5f, 1.1f)), ice);
                chunk.transform.rotation = Quaternion.Euler(decor.Range(-10f, 10f), decor.Range(0f, 90f), decor.Range(-12f, 12f));
                chunk.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            decor.Box("EastRockSnow", new Vector3(48.5f, 3.05f, 0f), new Vector3(3.2f, 0.08f, 4.3f), snow);
        }

        // ショーのスタンド（プールの奥の段々の客席と、白い膜の屋根）。閉館後で誰もいない。
        // 2026-12-03 の要望（椅子が小さくて多い。小人しか座れない）: このゲームの人の大きさ（キャラクターやペンギンは 2m ほど）に合わせて、
        // 椅子を 1.7 倍ほどに大きく（幅 0.85m・座面の高さ 0.5m・背もたれ 0.75m。椅子の間隔 1.3m、段の奥行き 2.1m・高さ 1.1m）、段を 9 段から
        // 6 段に減らした（椅子は 693 脚から 264 脚）。
        private const int StandRows = 6;
        private const float SeatPitch = 1.3f;
        private const float RowDepth = 2.1f;
        private const float RowRise = 1.1f;

        private static void Stadium(StageDecor decor)
        {
            Material step = decor.Lit("StandStep", new Color(0.55f, 0.56f, 0.58f));
            Material seat = decor.Lit("StandSeat", new Color(0.12f, 0.42f, 0.78f));
            Material roof = decor.Lit("StandRoof", new Color(0.9f, 0.92f, 0.94f));
            Material column = decor.Lit("StandColumn", new Color(0.75f, 0.77f, 0.8f));
            var b = new TerrainSculpt.BoxBatch(2);
            const float left = 30f;
            const float right = 88f;
            const float front = 30f;
            for (int i = 0; i < StandRows; i++)
            {
                float z = front + RowDepth * 0.5f + i * RowDepth;
                float top = 0.6f + i * RowRise;
                b.Add(new Vector3((left + right) * 0.5f, top * 0.5f - 0.3f, z), new Vector3(right - left, top + 0.6f, RowDepth), 0);
                for (float x = left + SeatPitch * 0.6f; x < right - SeatPitch * 0.4f; x += SeatPitch)
                {
                    // 座面（段の手前寄り）と背もたれ（座面の奥）。
                    b.Add(new Vector3(x, top + 0.44f, z - 0.25f), new Vector3(0.85f, 0.12f, 0.7f), 1);
                    b.Add(new Vector3(x, top + 0.2f, z - 0.25f), new Vector3(0.12f, 0.36f, 0.5f), 1);
                    b.Add(new Vector3(x, top + 0.85f, z + 0.14f), new Vector3(0.85f, 0.75f, 0.1f), 1);
                }
            }
            GameObject stand = b.Place(decor, "Aquarium", "ShowStand", new[] { step, seat });
            stand.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            float back = front + StandRows * RowDepth;
            float height = 0.6f + StandRows * RowRise + 6.5f;
            GameObject canopy = decor.Box("StandRoof", new Vector3((left + right) * 0.5f, height, (front + back) * 0.5f + 1f), new Vector3(right - left + 2f, 0.3f, back - front + 1f), roof);
            canopy.transform.rotation = Quaternion.Euler(-8f, 0f, 0f);
            for (float x = left + 2f; x < right; x += 9f)
            {
                decor.Box("StandColumn", new Vector3(x, height * 0.5f, back + 0.4f), new Vector3(0.4f, height, 0.4f), column);
            }
        }

        // 天井から吊り下げたクジラの骨格（背骨と肋骨と頭骨。大水槽の上の吹き抜け）。
        private static void Whale(StageDecor decor)
        {
            Material bone = decor.Lit("WhaleBone", new Color(0.86f, 0.82f, 0.74f));
            var b = new TerrainSculpt.BoxBatch(1);
            const float y = 34f;
            const float z = 24f;
            for (int i = 0; i < 26; i++)
            {
                float x = -14f + i * 1.1f;
                float size = Mathf.Sin((i + 2) / 28f * Mathf.PI);
                b.Add(new Vector3(x, y, z), new Vector3(0.7f, 0.45f, 0.45f), 0, 0f, true);
                if (i > 3 && i < 20)
                {
                    float rib = 1.2f + size * 2.4f;
                    b.Strut(new Vector3(x, y, z), new Vector3(x - 0.3f, y - rib, z - rib * 0.5f), 0.12f, 0.12f, 0);
                    b.Strut(new Vector3(x, y, z), new Vector3(x - 0.3f, y - rib, z + rib * 0.5f), 0.12f, 0.12f, 0);
                }
            }
            b.Add(new Vector3(-16.4f, y - 0.4f, z), new Vector3(3.4f, 1.1f, 1.5f), 0, 0f, true);
            b.Strut(new Vector3(-17.5f, y - 0.8f, z - 0.6f), new Vector3(-20.5f, y - 1.2f, z - 1.2f), 0.18f, 0.18f, 0);
            b.Strut(new Vector3(-17.5f, y - 0.8f, z + 0.6f), new Vector3(-20.5f, y - 1.2f, z + 1.2f), 0.18f, 0.18f, 0);
            foreach (float x in new[] { -10f, 2f, 12f })
            {
                b.Add(new Vector3(x, (y + RoofY) * 0.5f, z), new Vector3(0.04f, RoofY - y, 0.04f), 0);
            }
            GameObject whale = b.Place(decor, "Aquarium", "WhaleSkeleton", new[] { bone });
            whale.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ジンベエザメ（体の向きは +x。体と鰭・斑点を 1 つの親に。体は回転体の網: 平たく幅の広い頭、細くなる尾）。
        private static Transform WhaleShark(StageDecor decor, Material skin, Material spots)
        {
            var root = new GameObject("WhaleShark").transform;
            root.SetParent(decor.Root, false);
            Mesh body = ProceduralMesh.Lathe("Aquarium", "WhaleSharkBody", new[] { new Vector2(0f, -6f), new Vector2(0.45f, -5f), new Vector2(1.1f, -3f),
                new Vector2(1.65f, -0.5f), new Vector2(1.75f, 2f), new Vector2(1.55f, 4f), new Vector2(1f, 5f), new Vector2(0f, 5.25f) }, 18);
            // 回転体の軸（+y）を +x へ。網の x は上下になるので、上下を少しつぶす（平たい頭）。
            Quaternion along = Quaternion.Euler(0f, 0f, -90f);
            ProceduralMesh.Place("Body", root, body, Vector3.zero, along, new Vector3(0.78f, 1f, 1f), skin);
            decor.Box("Tail", root, new Vector3(-6.4f, 0.3f, 0f), new Vector3(1.1f, 3.6f, 0.14f), skin).transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            decor.Box("Dorsal", root, new Vector3(-1.2f, 1.7f, 0f), new Vector3(1.6f, 1.5f, 0.14f), skin).transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
            foreach (float side in new[] { -1f, 1f })
            {
                decor.Box("Pectoral", root, new Vector3(1.4f, -0.8f, side * 1.9f), new Vector3(1.4f, 0.12f, 2.4f), skin).transform.localRotation = Quaternion.Euler(side * 14f, side * 20f, 0f);
            }
            for (int i = 0; i < 46; i++)
            {
                float x = decor.Range(-4.5f, 4.2f);
                float r = Mathf.Max(0.5f, 1.72f - Mathf.Pow((x - 1f) / 5.4f, 2f) * 1.6f);
                float angle = decor.Range(-70f, 70f) * Mathf.Deg2Rad;
                var p = new Vector3(x, Mathf.Cos(angle) * r * 0.78f, Mathf.Sin(angle) * r);
                decor.Sphere("Spot", root, p, Vector3.one * decor.Range(0.16f, 0.26f), spots).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return root;
        }

        // マンタの網（翼の輪郭の平たい菱形。真ん中が少し盛り上がる。前に頭鰭、後ろに細い尾。体の向きは +z。面ごとの法線）。
        private static Mesh MantaMesh()
        {
            Vector2[] outline =
            {
                new Vector2(0f, 1.3f), new Vector2(-0.9f, 1.15f), new Vector2(-2.2f, 0.55f), new Vector2(-3.6f, -0.15f), new Vector2(-2.1f, -0.6f), new Vector2(-0.8f, -1.15f),
                new Vector2(0f, -1.35f), new Vector2(0.8f, -1.15f), new Vector2(2.1f, -0.6f), new Vector2(3.6f, -0.15f), new Vector2(2.2f, 0.55f), new Vector2(0.9f, 1.15f),
            };
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                normals.Add(n);
                normals.Add(n);
                normals.Add(n);
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
            }
            var top = new Vector3(0f, 0.32f, 0f);
            var bottom = new Vector3(0f, -0.14f, 0f);
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a2 = outline[i];
                Vector2 b2 = outline[(i + 1) % outline.Length];
                // 翼の先は薄く、体の近くは厚く（輪郭の高さを 0 にして、真ん中の点で厚みを出す）。
                var a = new Vector3(a2.x, 0f, a2.y);
                var b = new Vector3(b2.x, 0f, b2.y);
                Triangle(top, a, b);
                Triangle(bottom, b, a);
            }
            // 頭鰭（前の左右）と尾（後ろの細い棒）。
            foreach (float side in new[] { -1f, 1f })
            {
                var f0 = new Vector3(side * 0.45f, 0.05f, 1.2f);
                var f1 = new Vector3(side * 0.7f, 0.05f, 1.15f);
                var f2 = new Vector3(side * 0.55f, -0.1f, 1.85f);
                Triangle(f0, side > 0f ? f1 : f2, side > 0f ? f2 : f1);
                Triangle(f0, side > 0f ? f2 : f1, side > 0f ? f1 : f2);
            }
            var t0 = new Vector3(-0.05f, 0f, -1.3f);
            var t1 = new Vector3(0.05f, 0f, -1.3f);
            var t2 = new Vector3(0f, 0f, -3.6f);
            Triangle(t0, t1, t2);
            Triangle(t1, t0, t2);
            Mesh mesh = TerrainSculpt.LoadOrCreateMesh("Aquarium", "MantaRay");
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            UnityEditor.EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
