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
    /// 水族館（AQUARIUM。2026-11-30 のユーザーの案）。夜の閉館後の水族館の大水槽ホール。真ん中に上が開いた大水槽（泳げる。水）があり、その
    /// 下をアクリルのトンネル（シャークトンネル）が通る。水槽の中をサメと魚の群れが回り、クラゲが浮き沈みする。
    /// ギミック（docs/16 6.10）: クラゲ（水槽の中をゆっくり浮き沈みする跳ね返す物。水面に浮いている人を弾き出す）、回遊水槽の水流（水面の
    /// 近くをいつも横へ流れる弱い流れ）、噴水ショー（ホールの床から周期的に噴き上がる水の柱。発射台）、ペンギンの岩場（滑る氷）、
    /// 水槽の縁の飼育員の通路、上の吊り下げたクジラの骨格、ジャンプ台、加速リング。
    /// </summary>
    internal static class AquariumStage
    {
        private const float Floor = 0f;
        private const float TunnelRoof = 4.5f;
        private const float TankBottom = 5f;
        private const float WaterSurface = 14f;
        private const float TankRim = 15f;

        public static StageLayout Create()
        {
            var theme = new StageTheme
            {
                Terrain = new Color(0.22f, 0.3f, 0.4f),
                Attachable = new Color(0.26f, 0.36f, 0.5f),
                Anchor = new Color(1f, 0.82f, 0.3f),
                SkyTint = new Color(0.1f, 0.26f, 0.45f),
                Ground = new Color(0.04f, 0.08f, 0.14f),
                Exposure = 0.5f,
                AtmosphereThickness = 0.6f,
                Light = new Color(0.55f, 0.8f, 1f),
                LightIntensity = 0.85f,
                LightEuler = new Vector3(70f, 10f, 0f),
                AmbientSky = new Color(0.2f, 0.4f, 0.58f),
                AmbientEquator = new Color(0.13f, 0.28f, 0.42f),
                AmbientGround = new Color(0.06f, 0.12f, 0.19f),
                FogColor = new Color(0.03f, 0.12f, 0.2f),
                FogStart = 40f,
                FogEnd = 140f,
            };
            theme.ZoneColors[StageZoneKind.Water] = new Color(0.1f, 0.42f, 0.6f);
            theme.ZoneColors[StageZoneKind.Bumper] = new Color(0.65f, 0.8f, 1f);
            theme.ZoneColors[StageZoneKind.Launcher] = new Color(0.55f, 0.85f, 1f);
            theme.ZoneColors[StageZoneKind.Ice] = new Color(0.8f, 0.95f, 1f);
            theme.ZoneColors[StageZoneKind.Gust] = new Color(0.5f, 0.85f, 1f);

            return new StageLayout
            {
                Id = "Aquarium",
                DisplayName = "AQUARIUM",
                Description = "A great tank over a shark tunnel. Swim with the current, get bounced out by jellyfish, ride the fountain show.",
                DescriptionJa = "シャークトンネルの上の大水槽。水流に乗って泳ぎ、クラゲに弾かれ、噴水ショーで舞い上がれ。",
                Color = new Color(0.3f, 0.75f, 1f),
                Terrain = new[]
                {
                    // ホールの床（トンネルも同じ床）と、両端の壁。
                    new TerrainBox("HallFloor", -50f, -14f, 50f, Floor),
                    new TerrainBox("HallWallWest", -50f, Floor, -48.5f, 34f),
                    new TerrainBox("HallWallEast", 48.5f, Floor, 50f, 34f),
                    // 大水槽: アクリルのトンネルの屋根（水槽の底）と、左右のアクリルの壁（縁は飼育員の通路）。
                    new TerrainBox("TunnelRoof", -12f, TunnelRoof, 12f, TankBottom),
                    new TerrainBox("TankWallWest", -13f, TunnelRoof, -12f, TankRim),
                    new TerrainBox("TankWallEast", 12f, TunnelRoof, 13f, TankRim),
                    // 左右の 2 階の回廊と、水槽の上の給餌の橋、ペンギンの岩場。
                    new TerrainBox("GalleryWest", -40f, 9f, -24f, 9.5f, attachable: true),
                    new TerrainBox("GalleryEast", 24f, 9f, 40f, 9.5f, attachable: true),
                    new TerrainBox("FeedingBridge", -6f, 20f, 6f, 20.4f, attachable: true),
                    new TerrainBox("PenguinRock", 28f, Floor, 44f, 3f),
                    new TerrainBox("PenguinRockTop", 34f, 3f, 40f, 5f),
                    // ホールの柱（天井の梁を支える。ワイヤーがつながる）。
                    new TerrainBox("PillarWest", -22f, Floor, -21f, 26f, attachable: true),
                    new TerrainBox("PillarEast", 21f, Floor, 22f, 26f, attachable: true),
                },
                Anchors = new[]
                {
                    new Vector2(-30f, 22f), new Vector2(30f, 22f), new Vector2(0f, 30f), new Vector2(-14f, 26f), new Vector2(14f, 26f),
                    new Vector2(-42f, 18f), new Vector2(42f, 18f), new Vector2(0f, 2.6f),
                },
                BoundsMin = new Vector2(-60f, -6f),
                BoundsMax = new Vector2(60f, 46f),
                Theme = theme,
                Zones = new[]
                {
                    // 大水槽（泳げる。5 秒浮いていられる。底はトンネルの屋根）。
                    new ZoneSpec("GreatTank", StageZoneKind.Water, new Vector2(0f, (TankBottom + WaterSurface) * 0.5f), new Vector2(24f, WaterSurface - TankBottom),
                        Vector2.zero, 5f, 24f).Bottomed(),
                    // 回遊水槽の水流（水面の近くをいつも右へ）。
                    new ZoneSpec("TankCurrent", StageZoneKind.Gust, new Vector2(0f, WaterSurface - 1.2f), new Vector2(24f, 2.6f), Vector2.right, 18f, 4f)
                        .Styled(StageZoneView.ZoneLook.Flow),
                    // クラゲ（水槽の中をゆっくり浮き沈みする。水面に浮いている人を弾き出す）。
                    new ZoneSpec("JellyfishWest", StageZoneKind.Bumper, new Vector2(-6f, 8f), new Vector2(2.2f, 2.2f), Vector2.zero, 15f)
                        .Moving(new Vector2(0f, 5.6f), 9f, 1f).Styled(StageZoneView.ZoneLook.Jellyfish).Tinted(new Color(0.65f, 0.8f, 1f)),
                    new ZoneSpec("JellyfishEast", StageZoneKind.Bumper, new Vector2(6f, 9.5f), new Vector2(2.2f, 2.2f), Vector2.zero, 15f)
                        .Moving(new Vector2(0f, 4.2f), 7f, 0.8f).Styled(StageZoneView.ZoneLook.Jellyfish).Tinted(new Color(1f, 0.65f, 0.9f)),
                    // 噴水ショー（ホールの床から 10 秒ごとに 1.2 秒噴き上がる水の柱。左右で交互）。
                    ZoneSpec.OnFloor("FountainWest", StageZoneKind.Launcher, -18f, -16f, Floor, Vector2.up, 26f, 0.6f).Every(10f, 1.2f, 0f, 0f, 1.5f),
                    ZoneSpec.OnFloor("FountainEast", StageZoneKind.Launcher, 16f, 18f, Floor, Vector2.up, 26f, 0.6f).Every(10f, 1.2f, 5f, 0f, 1.5f),
                    // ペンギンの岩場の氷。
                    ZoneSpec.OnFloor("PenguinIce", StageZoneKind.Ice, 28f, 34f, 3f, Vector2.zero, 0.06f),
                    ZoneSpec.OnFloor("PenguinIceTop", StageZoneKind.Ice, 34f, 40f, 5f, Vector2.zero, 0.06f),
                    // ジャンプ台と加速リング。
                    ZoneSpec.OnFloor("HallPad", StageZoneKind.JumpPad, -44f, -42f, Floor, Vector2.up, 24f, 0.4f),
                    new ZoneSpec("HallRing", StageZoneKind.BoostRing, new Vector2(0f, 26f), new Vector2(2.4f, 3f), Vector2.right, 18f),
                },
                Coins = new (Vector2, int)[]
                {
                    // ホールの床とトンネルの中。
                    (new Vector2(-46f, 1.5f), 1), (new Vector2(-38f, 1.5f), 1), (new Vector2(-28f, 1.5f), 1), (new Vector2(-18f, 1.5f), 1),
                    (new Vector2(-8f, 1.5f), 1), (new Vector2(0f, 1.5f), 3), (new Vector2(8f, 1.5f), 1), (new Vector2(20f, 1.5f), 1),
                    (new Vector2(-4f, 3.4f), 1), (new Vector2(4f, 3.4f), 1), (new Vector2(46f, 1.5f), 1),
                    // 回廊・柱・給餌の橋。
                    (new Vector2(-36f, 11f), 1), (new Vector2(-28f, 11f), 3), (new Vector2(28f, 11f), 3), (new Vector2(36f, 11f), 1),
                    (new Vector2(-21.5f, 28f), 3), (new Vector2(21.5f, 28f), 3), (new Vector2(-3f, 22f), 1), (new Vector2(3f, 22f), 1),
                    // 水槽の縁と水面（泳いで取る）。
                    (new Vector2(-15f, 16f), 1), (new Vector2(12.5f, 16.5f), 1), (new Vector2(-8f, 15f), 1), (new Vector2(0f, 15.2f), 3),
                    (new Vector2(8f, 15f), 1),
                    // 水槽の中（潜る）。
                    (new Vector2(-9f, 7f), 20), (new Vector2(9f, 7f), 20), (new Vector2(0f, 9f), 20),
                    // ペンギンの岩場。
                    (new Vector2(31f, 4.5f), 1), (new Vector2(37f, 6.5f), 3), (new Vector2(42.5f, 4.5f), 1),
                    // 高い所と左右の端。
                    (new Vector2(-30f, 30f), 20), (new Vector2(30f, 30f), 20), (new Vector2(0f, 38f), 20), (new Vector2(-12f, 34f), 3),
                    (new Vector2(12f, 34f), 3), (new Vector2(-44f, 24f), 20), (new Vector2(44f, 24f), 20), (new Vector2(-46f, 20f), 20),
                    (new Vector2(46f, 20f), 20), (new Vector2(-40f, 32f), 20), (new Vector2(40f, 32f), 20), (new Vector2(0f, 24f), 3), (new Vector2(-32f, 16f), 20), (new Vector2(32f, 16f), 20), (new Vector2(-6f, 30f), 3),
                    (new Vector2(6f, 30f), 3), (new Vector2(-16f, 12f), 3), (new Vector2(16f, 12f), 3),
                },
                Jackpots = new[]
                {
                    new Vector2(-32f, 22f), new Vector2(32f, 22f), new Vector2(0f, 34f), new Vector2(-34f, 4.5f), new Vector2(0f, 2.4f),
                    new Vector2(18f, 18f),
                },
                Banks = new[]
                {
                    new Vector2(-40f, 1.4f), new Vector2(24f, 1.4f), new Vector2(-32f, 10.9f), new Vector2(32f, 10.9f), new Vector2(0f, 21.8f),
                    new Vector2(-12.5f, 16.4f), new Vector2(37f, 9f), new Vector2(-12f, 1.4f),
                },
                Spawns = new[]
                {
                    new Vector3(-26f, Floor + 1f, 0f), new Vector3(26f, Floor + 1f, 0f), new Vector3(-14.5f, Floor + 1f, 0f), new Vector3(10f, Floor + 1f, 0f),
                    // 5〜8 人目（チーム対戦。docs/19 T9-4。散らして置く D-84）。
                    new Vector3(-36f, 10.5f, 0f), new Vector3(28.5f, 10.5f, 0f), new Vector3(-46f, Floor + 1f, 0f), new Vector3(46f, Floor + 1f, 0f),
                },
                Decorate = Decorate,
                Look = StageLook.FromTheme("Aquarium", theme, StageMood.Indoor),
            };
        }

        private static void Decorate(StageDecor decor)
        {
            Acrylic(decor);
            Hall(decor);
            Panorama(decor);
            TankLife(decor);
            Penguins(decor);
            Whale(decor);
        }

        // 水槽の壁とトンネルの屋根はアクリル（透明）。地形の見た目を外して、自前の透明な板で見せる（名前 + "Model"）。
        private static void Acrylic(StageDecor decor)
        {
            Material acrylic = decor.Transparent("Acrylic", new Color(0.7f, 0.9f, 1f, 0.16f));
            Material frame = decor.Lit("AcrylicFrame", new Color(0.12f, 0.16f, 0.2f));
            frame.SetFloat("_Metallic", 0.6f);
            Transform terrain = GameObject.Find("Terrain").transform;
            foreach (string name in new[] { "TunnelRoof", "TankWallWest", "TankWallEast" })
            {
                Transform box = terrain.Find(name);
                var collider = box.GetComponent<BoxCollider>();
                var bounds = new Bounds(box.TransformPoint(collider.center), Vector3.Scale(box.lossyScale, collider.size));
                Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(box.GetComponent<MeshFilter>());
                var model = new GameObject(name + "Model").transform;
                model.SetParent(decor.Root, false);
                decor.Box("Pane", model, bounds.center, bounds.size, acrylic).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                // 縁の金属の枠（上と下）。
                decor.Box("FrameTop", model, new Vector3(bounds.center.x, bounds.max.y - 0.06f, bounds.min.z - 0.03f), new Vector3(bounds.size.x, 0.12f, 0.06f), frame);
                decor.Box("FrameBottom", model, new Vector3(bounds.center.x, bounds.min.y + 0.06f, bounds.min.z - 0.03f), new Vector3(bounds.size.x, 0.12f, 0.06f), frame);
            }
            // トンネルのアーチ（奥へ続くアクリルの筒。手前と奥の縁の金属のリブ）。
            Mesh arch = ProceduralMesh.Lathe("Aquarium", "TunnelArch", new[] { new Vector2(4.6f, -0.05f), new Vector2(4.6f, 0.05f) }, 24, false);
            for (float z = 2.2f; z < 30f; z += 3f)
            {
                ProceduralMesh.Place("TunnelRib", decor.Root, arch, new Vector3(0f, 0f, z), Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, 1f, 1f), frame)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ホール: 床の反射、天井の梁、ベンチ、案内の灯り（奥の壁は一面のパノラマの水槽。Panorama）。
        private static void Hall(StageDecor decor)
        {
            Material wall = decor.Lit("HallWall", new Color(0.05f, 0.09f, 0.14f));
            Material floor = decor.Lit("HallFloorTile", new Color(0.06f, 0.08f, 0.12f));
            floor.SetFloat("_Smoothness", 0.92f);
            Material beam = decor.Lit("HallBeam", new Color(0.12f, 0.15f, 0.2f));
            Material sign = decor.Unlit("ExitSign", new Color(0.3f, 1.4f, 0.6f));
            decor.Box("BackFloor", new Vector3(0f, -0.5f, 7f), new Vector3(110f, 1f, 10f), floor);
            decor.Box("Ceiling", new Vector3(0f, 36f, 6f), new Vector3(110f, 1f, 14f), wall);
            for (float x = -44f; x <= 44f; x += 11f)
            {
                decor.Box("CeilingBeam", new Vector3(x, 35.2f, 6f), new Vector3(0.8f, 0.8f, 14f), beam);
            }
            // 大水槽の奥の深い青（水槽が奥まで続く）。
            Material deep = decor.Water("TankDepth", new Color(0.12f, 0.45f, 0.65f), new Color(0.02f, 0.1f, 0.2f), true, WaterSurface, false);
            decor.Box("TankBack", new Vector3(0f, (TankBottom + WaterSurface) * 0.5f, 7f), new Vector3(24f, WaterSurface - TankBottom, 10f), deep);
            decor.Box("ExitSign", new Vector3(-46.5f, 6f, PanoramaZ - 0.08f), new Vector3(1.6f, 0.6f, 0.1f), sign);
            decor.Box("ExitSign", new Vector3(46.5f, 6f, PanoramaZ - 0.08f), new Vector3(1.6f, 0.6f, 0.1f), sign);
            // ベンチ。
            foreach (float x in new[] { -40f, -28f, 26f, 44f })
            {
                decor.Box("Bench", new Vector3(x, 0.45f, 3.4f), new Vector3(2.4f, 0.12f, 0.6f), beam);
            }
            // 水面からの光の揺らぎ（ホールの天井に揺れる光の網。ParticleFx の大きく淡い粒）。
            var fx = new GameObject("CausticsFx").transform;
            fx.SetParent(decor.Root, false);
            new ParticleFx
            {
                Name = "Caustics", Rate = 6f, LifetimeMin = 4f, LifetimeMax = 6f, SpeedMin = 0f, SpeedMax = 0.2f, SizeMin = 5f, SizeMax = 9f,
                ConeAngle = 0f, BoxSize = new Vector3(90f, 0.1f, 4f), EdgeNoise = 0.7f, Softness = 1f, Turbulence = 0.2f, Additive = true, Intensity = 0.6f,
                MaxParticles = 40,
                Colors = ParticleFx.Ramp(new[] { (new Color(0.4f, 0.8f, 1f), 0f), (new Color(0.3f, 0.6f, 1f), 1f) }, new[] { (0f, 0f), (0.08f, 0.4f), (0f, 1f) }),
            }.Build(fx, new Vector3(0f, 34.5f, 10f), Quaternion.Euler(90f, 0f, 0f), decor.Folder);
        }

        // 奥の壁一面のパノラマの水槽（沖縄美ら海水族館の「黒潮の海」のような大きなアクリルの窓。2026-11-30: 館内が暗く空っぽに見えた）。
        // 窓（z 12.4）は透ける水の断面（光の網と差し込む光の筋）。奥に砂の底と岩、いちばん奥（z 46）に深い青の水。中をジンベエザメと
        // マンタがゆっくり横切り（BackdropMotion。端で反対へ回り込む）、イワシの群れが球になって回る。窓のまわりは暗い壁の枠。
        private const float PanoramaZ = 12.4f;
        private const float PanoramaLeft = -44f;
        private const float PanoramaRight = 44f;
        private const float PanoramaBottom = 1.2f;
        private const float PanoramaTop = 31f;

        private static void Panorama(StageDecor decor)
        {
            Material wall = decor.Lit("HallWall", new Color(0.05f, 0.09f, 0.14f));
            Material frame = decor.Lit("AcrylicFrame", new Color(0.12f, 0.16f, 0.2f));
            // 窓のまわりの壁（上・下・左右）と、窓を 4 枚に分ける細い枠。
            const float wallZ = PanoramaZ + 0.5f;
            // 左右の壁はホールの外まで伸ばす（奥の水と砂の底が、ホールの外から見えないように）。
            decor.Box("PanoramaWallTop", new Vector3(0f, (PanoramaTop + 42f) * 0.5f, wallZ), new Vector3(200f, 42f - PanoramaTop, 1f), wall);
            decor.Box("PanoramaWallBottom", new Vector3(0f, (PanoramaBottom - 16f) * 0.5f, wallZ), new Vector3(200f, PanoramaBottom + 16f, 1f), wall);
            decor.Box("PanoramaWallWest", new Vector3((PanoramaLeft - 100f) * 0.5f, 16f, wallZ), new Vector3(100f + PanoramaLeft, 52f, 1f), wall);
            decor.Box("PanoramaWallEast", new Vector3((PanoramaRight + 100f) * 0.5f, 16f, wallZ), new Vector3(100f - PanoramaRight, 52f, 1f), wall);
            foreach (float x in new[] { PanoramaLeft, -22f, 0f, 22f, PanoramaRight })
            {
                decor.Box("PanoramaMullion", new Vector3(x, (PanoramaBottom + PanoramaTop) * 0.5f, PanoramaZ - 0.06f), new Vector3(0.35f, PanoramaTop - PanoramaBottom, 0.12f), frame);
            }
            decor.Box("PanoramaSill", new Vector3(0f, PanoramaBottom - 0.06f, PanoramaZ - 0.1f), new Vector3(PanoramaRight - PanoramaLeft + 0.4f, 0.12f, 0.3f), frame);
            decor.Box("PanoramaHead", new Vector3(0f, PanoramaTop + 0.06f, PanoramaZ - 0.1f), new Vector3(PanoramaRight - PanoramaLeft + 0.4f, 0.12f, 0.3f), frame);
            // 窓の水（透ける。上から下へ明るい青から深い青。光の網と差し込む光の筋を強めに）。
            Material glass = decor.Water("PanoramaGlass", new Color(0.22f, 0.66f, 0.9f), new Color(0.02f, 0.12f, 0.32f), true, PanoramaTop + 4f, false);
            glass.SetFloat("_DepthRange", 34f);
            glass.SetFloat("_Opacity", 0.2f);
            glass.SetFloat("_DeepOpacity", 0.42f);
            glass.SetFloat("_Caustics", 0.9f);
            glass.SetFloat("_Shafts", 1.1f);
            decor.Quad("PanoramaGlass", new Vector3(0f, (PanoramaBottom + PanoramaTop) * 0.5f, PanoramaZ), new Vector2(PanoramaRight - PanoramaLeft, PanoramaTop - PanoramaBottom), glass);
            // いちばん奥の深い水（不透明）と、砂の底・岩。
            Material deep = decor.Water("PanoramaDeep", new Color(0.12f, 0.46f, 0.7f), new Color(0.01f, 0.05f, 0.15f), true, PanoramaTop + 4f, true);
            deep.SetFloat("_DepthRange", 40f);
            deep.SetFloat("_Caustics", 0.3f);
            deep.SetFloat("_Shafts", 0.8f);
            decor.Quad("PanoramaBack", new Vector3(0f, 16f, 46f), new Vector2(200f, 62f), deep);
            Material sand = decor.Lit("PanoramaSand", new Color(0.36f, 0.48f, 0.56f));
            decor.Box("PanoramaFloor", new Vector3(0f, -0.2f, 29.4f), new Vector3(200f, 0.4f, 33f), sand).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 16; i++)
            {
                var p = new Vector3(decor.Range(-60f, 60f), 0f, decor.Range(16f, 42f));
                ThirdPartyProps.PlaceMtl(decor, "Kenney/Nature", decor.Random.NextDouble() < 0.5 ? "rock_largeB" : "rock_tallA", p, decor.Range(0f, 360f), decor.Range(3f, 7f),
                    new Color(0.5f, 0.62f, 0.7f), decor.Folder);
            }
            // ジンベエザメ（約 11m。背中の白い斑点）とマンタ 2 匹。
            Material skin = decor.Lit("WhaleSharkSkin", new Color(0.2f, 0.27f, 0.36f));
            Material spots = decor.Lit("WhaleSharkSpots", new Color(0.78f, 0.84f, 0.88f));
            Transform whaleShark = WhaleShark(decor, skin, spots);
            whaleShark.position = new Vector3(-20f, 15f, 27f);
            whaleShark.gameObject.AddComponent<BackdropMotion>().ConfigureDrift(new Vector3(1.6f, 0f, 0f), -80f, 80f);
            Material manta = decor.Lit("MantaSkin", new Color(0.12f, 0.15f, 0.2f));
            Mesh mantaMesh = MantaMesh();
            foreach ((Vector3 at, float speed, float scale) in new[] { (new Vector3(18f, 22f, 22f), -2.2f, 1f), (new Vector3(-36f, 8f, 35f), 1.8f, 1.3f) })
            {
                var ray = new GameObject("Manta").transform;
                ray.SetParent(decor.Root, false);
                ray.position = at;
                ProceduralMesh.Place("Body", ray, mantaMesh, Vector3.zero, Quaternion.Euler(0f, speed > 0f ? 90f : -90f, speed > 0f ? -8f : 8f), Vector3.one * scale, manta)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                ray.gameObject.AddComponent<BackdropMotion>().ConfigureDrift(new Vector3(speed, 0f, 0f), -80f, 80f);
            }
            // イワシの群れ（球になって回る。1 つの網にまとめる）。
            Material silver = decor.Lit("SardineSilver", new Color(0.72f, 0.8f, 0.88f));
            silver.SetFloat("_Metallic", 0.5f);
            silver.SetFloat("_Smoothness", 0.8f);
            Mesh fish = ProceduralMesh.Lathe("Aquarium", "FishBody", new[] { new Vector2(0f, -0.3f), new Vector2(0.08f, -0.15f), new Vector2(0.1f, 0.05f),
                new Vector2(0.05f, 0.25f), new Vector2(0f, 0.32f) }, 8);
            foreach ((Vector3 at, float radius, float spin) in new[] { (new Vector3(-28f, 12f, 24f), 3.6f, 34f), (new Vector3(30f, 17f, 30f), 4.2f, -28f) })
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

        // 水槽の中: サメ（奥で大きく円を描いて回る）、魚の群れ、砂と岩とサンゴ、立ちのぼる泡。
        private static void TankLife(StageDecor decor)
        {
            Material shark = decor.Lit("Shark", new Color(0.42f, 0.48f, 0.55f));
            Material belly = decor.Lit("SharkBelly", new Color(0.82f, 0.84f, 0.86f));
            Material[] fishColors = { decor.Lit("FishYellow", new Color(0.95f, 0.8f, 0.2f)), decor.Lit("FishSilver", new Color(0.75f, 0.8f, 0.86f)),
                decor.Lit("FishBlue", new Color(0.2f, 0.45f, 0.95f)) };
            Material sand = decor.Lit("TankSand", new Color(0.72f, 0.66f, 0.52f));
            Material coral = decor.Lit("TankCoral", new Color(0.9f, 0.38f, 0.42f));
            Material kelp = decor.Lit("TankKelp", new Color(0.2f, 0.45f, 0.2f));
            Mesh body = ProceduralMesh.Lathe("Aquarium", "SharkBody", new[] { new Vector2(0f, -1.8f), new Vector2(0.28f, -1.3f), new Vector2(0.46f, -0.3f),
                new Vector2(0.4f, 0.6f), new Vector2(0.18f, 1.4f), new Vector2(0.05f, 1.9f) }, 14);
            Mesh fish = ProceduralMesh.Lathe("Aquarium", "FishBody", new[] { new Vector2(0f, -0.3f), new Vector2(0.08f, -0.15f), new Vector2(0.1f, 0.05f),
                new Vector2(0.05f, 0.25f), new Vector2(0f, 0.32f) }, 8);
            // サメ: 縦の軸の周りに回る腕の先に付ける（奥の z 6〜14 を回る。遊ぶ面には出ない）。
            for (int i = 0; i < 2; i++)
            {
                var pivot = new GameObject("SharkOrbit").transform;
                pivot.SetParent(decor.Root, false);
                pivot.position = new Vector3(i == 0 ? -4f : 4f, 7.5f + i * 2.5f, 10f);
                pivot.rotation = Quaternion.Euler(0f, i * 150f, 0f);
                var s = new GameObject("Shark").transform;
                s.SetParent(pivot, false);
                s.localPosition = new Vector3(4f, 0f, 0f);
                s.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ProceduralMesh.Place("Body", s, body, Vector3.zero, Quaternion.identity, new Vector3(1.4f, 1.2f, 1.1f), shark);
                decor.Box("Dorsal", s, new Vector3(0f, 0.2f, -0.6f), new Vector3(0.06f, 0.9f, 0.7f), shark).transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);
                decor.Box("Tail", s, new Vector3(0f, -2.4f, 0f), new Vector3(0.06f, 0.6f, 1.2f), shark).transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
                decor.Box("Belly", s, new Vector3(0f, 0.2f, 0.42f), new Vector3(0.5f, 1.6f, 0.06f), belly);
                pivot.gameObject.AddComponent<BackdropMotion>().ConfigureSpin(new Vector3(0f, i == 0 ? 14f : -11f, 0f));
            }
            // 魚の群れ: 小さな魚をまとめた輪が回る。
            for (int g = 0; g < 4; g++)
            {
                var pivot = new GameObject("FishSchool").transform;
                pivot.SetParent(decor.Root, false);
                pivot.position = new Vector3(decor.Range(-6f, 6f), decor.Range(7f, 12f), decor.Range(8f, 11f));
                Material color = fishColors[g % fishColors.Length];
                for (int f = 0; f < 14; f++)
                {
                    float a = f / 14f * Mathf.PI * 2f;
                    var at = new Vector3(Mathf.Cos(a) * decor.Range(2f, 3f), decor.Range(-0.6f, 0.6f), Mathf.Sin(a) * decor.Range(2f, 3f));
                    ProceduralMesh.Place("Fish", pivot, fish, at, Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a))) * Quaternion.Euler(90f, 0f, 0f),
                        Vector3.one, color).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                pivot.gameObject.AddComponent<BackdropMotion>().ConfigureSpin(new Vector3(0f, decor.Range(25f, 40f) * (g % 2 == 0 ? 1f : -1f), 0f));
            }
            // 水槽の底の砂と岩、サンゴ、海藻（トンネルの屋根の奥）。
            decor.Box("Sand", new Vector3(0f, TankBottom + 0.15f, 7f), new Vector3(24f, 0.3f, 9.6f), sand);
            for (int i = 0; i < 10; i++)
            {
                var p = new Vector3(decor.Range(-11f, 11f), TankBottom + 0.3f, decor.Range(4f, 11f));
                if (i % 3 == 0)
                {
                    ThirdPartyProps.PlaceMtl(decor, "Kenney/Nature", "rock_largeD", p, decor.Range(0f, 360f), decor.Range(1.2f, 2f), new Color(0.7f, 0.75f, 0.8f), decor.Folder);
                }
                else if (i % 3 == 1)
                {
                    decor.Sphere("Coral", p + Vector3.up * 0.3f, new Vector3(decor.Range(0.6f, 1.2f), decor.Range(0.5f, 0.9f), decor.Range(0.6f, 1f)), coral);
                }
                else
                {
                    decor.Box("Kelp", p + Vector3.up * 2f, new Vector3(0.18f, decor.Range(3f, 5f), 0.06f), kelp).transform.rotation = Quaternion.Euler(0f, 0f, decor.Range(-8f, 8f));
                }
            }
            // 立ちのぼる泡（水槽の底の左右から水面へ）。
            var fx = new GameObject("BubbleFx").transform;
            fx.SetParent(decor.Root, false);
            foreach (float x in new[] { -10f, 10f })
            {
                new ParticleFx
                {
                    Name = "Bubbles", Rate = 18f, LifetimeMin = 2.5f, LifetimeMax = 3.2f, SpeedMin = 2.6f, SpeedMax = 3.4f, SizeMin = 0.08f, SizeMax = 0.22f,
                    ConeAngle = 6f, ConeRadius = 0.3f, Turbulence = 0.5f, Softness = 0.2f, MaxParticles = 80,
                    Colors = ParticleFx.Ramp(new[] { (new Color(0.85f, 0.95f, 1f), 0f), (Color.white, 1f) }, new[] { (0.7f, 0f), (0.6f, 0.8f), (0f, 1f) }),
                }.Build(fx, new Vector3(x, TankBottom + 0.3f, 3f), Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            }
        }

        // ペンギンの岩場の飾り: 小さなペンギン（黒い背中・白いお腹・黄色いくちばし）と、雪の吹きだまり。
        private static void Penguins(StageDecor decor)
        {
            Material black = decor.Lit("PenguinBack", new Color(0.08f, 0.08f, 0.1f));
            Material white = decor.Lit("PenguinBelly", new Color(0.92f, 0.93f, 0.94f));
            Material beak = decor.Lit("PenguinBeak", new Color(0.95f, 0.6f, 0.15f));
            Material snow = decor.Lit("PenguinSnow", new Color(0.88f, 0.94f, 1f));
            var at = new[] { new Vector3(29.5f, 3f, 1.4f), new Vector3(31.5f, 3f, 1.6f), new Vector3(36f, 5f, 1.4f), new Vector3(38.5f, 5f, 1.5f), new Vector3(42f, 3f, 1.6f),
                new Vector3(43f, 3f, 0.8f) };
            foreach (Vector3 p in at)
            {
                var penguin = new GameObject("Penguin").transform;
                penguin.SetParent(decor.Root, false);
                penguin.position = p;
                penguin.rotation = Quaternion.Euler(0f, decor.Range(140f, 220f), 0f);
                decor.Sphere("Body", penguin, new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.85f, 0.45f), black);
                decor.Sphere("Belly", penguin, new Vector3(0f, 0.42f, 0.12f), new Vector3(0.38f, 0.7f, 0.3f), white);
                decor.Sphere("Head", penguin, new Vector3(0f, 0.95f, 0f), new Vector3(0.34f, 0.32f, 0.32f), black);
                decor.Box("Beak", penguin, new Vector3(0f, 0.93f, 0.2f), new Vector3(0.08f, 0.06f, 0.16f), beak);
            }
            decor.Box("SnowDrift", new Vector3(36f, 3.06f, 2.4f), new Vector3(15f, 0.1f, 1.6f), snow);
        }

        // 天井から吊り下げたクジラの骨格（背骨と肋骨と頭骨。奥）。
        private static void Whale(StageDecor decor)
        {
            Material bone = decor.Lit("WhaleBone", new Color(0.86f, 0.82f, 0.74f));
            var b = new TerrainSculpt.BoxBatch(1);
            const float y = 31f;
            const float z = 8f;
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
                b.Add(new Vector3(x, (y + 35.5f) * 0.5f, z), new Vector3(0.04f, 35.5f - y, 0.04f), 0);
            }
            GameObject whale = b.Place(decor, "Aquarium", "WhaleSkeleton", new[] { bone });
            whale.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
