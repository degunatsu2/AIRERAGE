using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using UnityEngine;
using Blob = Airerage.Editor.Stages.ForestFoliage.Blob;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// からくり屋敷の左の池泉の庭（見た目だけ。2026-12-08 の要望。docs/16 6.19）。手本にした造り:
    /// - 池の護岸は自然石を据えた石組み。池の中に亀島の石と夜泊石、築山の上に三尊石組み（真ん中に高い石、左右に低い石）。景石は寝かせて
    ///   据える（立てるのは要の石だけ）。歩く所は飛石（平らな面を上に、互い違い）。縁側の前は沓脱石。
    /// - 灯籠: 春日灯籠（六角の基礎・竿・中台・火袋・笠・宝珠）を庭の奥、雪見灯籠（三本脚・広い笠）を池の縁の石の上、織部灯籠（竿を地面に
    ///   埋める四角）を飛石の脇。縁先手水鉢は縁側の端の脇。
    /// - 木: 池に差し出す見越しの松（雲のような段の枝に仕立てる）と、庭の奥の黒松、紅葉（イロハモミジ）、道場の裏の銀杏。築山はツツジの
    ///   大刈込。池の縁は石菖とススキ。
    /// - 奥は建仁寺垣（割竹を隙間なく立て、押縁を黒い棕櫚縄で結ぶ。上に玉縁）と竹林。
    /// - 池を泳ぐ錦鯉（跳ねる鯉の仕掛けとは別の、見た目だけの鯉）。
    /// </summary>
    internal static partial class YashikiDecor
    {
        private static void Garden(StageDecor decor)
        {
            Transform root = Group(decor, "Garden");
            GardenStones(decor, root);
            Lanterns(decor, root);
            Chozubachi(decor, root);
            GardenTrees(decor, root);
            Kenninji(decor, root);
            BambooGrove(decor, root);
            PondPlants(decor, root);
            YashikiProps.CreateSwimmingKoi(root, decor, new Vector3(-25.5f, YashikiStage.Pond - 0.22f, 4.6f), new[]
            {
                (2.8f, 0f, 0f, 0.78f, 14f), (2.1f, 140f, -0.08f, 0.62f, 18f), (3.2f, 230f, -0.04f, 0.7f, -12f), (1.4f, 60f, -0.12f, 0.5f, -22f),
                (2.6f, 300f, -0.06f, 0.56f, 16f),
            });
        }

        // ---- 石組み ----

        private static void GardenStones(StageDecor decor, Transform root)
        {
            Material stone = Photo(decor, "YashikiGardenStone", new Color(0.55f, 0.53f, 0.5f), TerrainSculpt.Photos.Rock, new Color(0.38f, 0.46f, 0.26f),
                TerrainSculpt.Photos.Grass, 0.9f);
            Material flat = Photo(decor, "YashikiTobiishi", new Color(0.6f, 0.58f, 0.55f), TerrainSculpt.Photos.Rock, new Color(0.62f, 0.6f, 0.56f),
                TerrainSculpt.Photos.Concrete, 0.8f, 0.7f);
            var stones = new ForestMeshes(2);
            int seed = 900;
            float pondW = YashikiStage.PondMinX, pondE = YashikiStage.PondMaxX;
            float back = YashikiStage.PondBack;
            // 護岸: 池の左右の縁と奥の縁に、半分水に沈めて据える（橋の下 |z| < 1.7 は空ける）。手前ほど低く（遊ぶ人の足もとを隠さない）。
            foreach (float x in new[] { pondW, pondE })
            {
                float inward = x < -25f ? 1f : -1f;
                for (float z = -5.3f; z < back - 0.4f; z += decor.Range(1.0f, 1.4f))
                {
                    if (Mathf.Abs(z) < 1.7f)
                    {
                        continue;
                    }
                    float top = z < 0f ? -0.08f : 0.12f;
                    var radii = new Vector3(decor.Range(0.55f, 0.8f), decor.Range(0.42f, 0.6f), decor.Range(0.55f, 0.85f));
                    stones.Boulder(0, new Vector3(x + inward * decor.Range(0.05f, 0.35f), top - radii.y * 0.85f, z), radii, seed++, 0.35f, top);
                }
            }
            for (float x = pondW + 0.6f; x < pondE - 0.3f; x += decor.Range(1.0f, 1.5f))
            {
                var radii = new Vector3(decor.Range(0.6f, 0.9f), decor.Range(0.45f, 0.65f), decor.Range(0.5f, 0.7f));
                stones.Boulder(0, new Vector3(x, 0.1f - radii.y * 0.8f, back - decor.Range(0.1f, 0.4f)), radii, seed++, 0.35f, 0.1f + decor.Range(0f, 0.15f));
            }
            // 亀島の石（池の奥）と夜泊石（池の中に一列に並ぶ低い石）。どれも池の底から立ち上がり、頭だけ水面に出る。
            float bed = YashikiStage.PondBed;
            float pond = YashikiStage.Pond;
            stones.Boulder(0, new Vector3(-28f, (bed + pond + 0.32f) * 0.5f - 0.1f, 6.5f), new Vector3(1.1f, (pond + 0.32f - bed) * 0.5f + 0.25f, 0.8f), seed++, 0.4f,
                pond + 0.32f);
            stones.Boulder(0, new Vector3(-27.1f, pond + 0.05f, 6.1f), new Vector3(0.32f, 0.38f, 0.28f), seed++, 0.3f);
            foreach (float x in new[] { -24.4f, -23f, -21.7f })
            {
                stones.Boulder(0, new Vector3(x, (bed + pond + 0.08f) * 0.5f - 0.1f, 7.2f + decor.Range(-0.2f, 0.2f)),
                    new Vector3(0.4f, (pond + 0.08f - bed) * 0.5f + 0.2f, 0.36f), seed++, 0.3f, pond + 0.08f);
            }
            // 水際の根石（左右と奥の壁の根元に半分沈めて据える。橋の下と岩屋の口の前 |z| < 2 は空ける）。庭のほかの物の並びを変えないように、
            // 自分の乱数で置く（石の形の種も 5000 から）。
            var waterline = new System.Random(5207);
            float R(float a, float b) => a + (float)waterline.NextDouble() * (b - a);
            int rootSeed = 5000;
            foreach ((float x, float inward) in new[] { (pondW, 1f), (pondE, -1f) })
            {
                for (float z = -5.2f; z < back - 0.5f; z += R(0.9f, 1.3f))
                {
                    if (Mathf.Abs(z) < 2f)
                    {
                        continue;
                    }
                    var radii = new Vector3(R(0.4f, 0.6f), R(0.32f, 0.45f), R(0.45f, 0.7f));
                    stones.Boulder(0, new Vector3(x + inward * R(0.1f, 0.35f), pond + R(-0.12f, 0.08f), z), radii, rootSeed++, 0.35f);
                }
            }
            for (float x = pondW + 0.7f; x < pondE - 0.5f; x += R(0.9f, 1.3f))
            {
                var radii = new Vector3(R(0.45f, 0.7f), R(0.32f, 0.45f), R(0.4f, 0.55f));
                stones.Boulder(0, new Vector3(x, pond + R(-0.12f, 0.08f), back - R(0.15f, 0.4f)), radii, rootSeed++, 0.35f);
            }
            // 築山の三尊石組みと、そのまわりの寝かせた石。
            (Vector3 At, Vector3 Radii)[] sanzon =
            {
                (new Vector3(-26f, 0f, 15.5f), new Vector3(0.9f, 1.6f, 0.8f)), (new Vector3(-27.6f, 0f, 15.2f), new Vector3(0.75f, 0.9f, 0.7f)),
                (new Vector3(-24.4f, 0f, 15.9f), new Vector3(0.7f, 0.8f, 0.65f)), (new Vector3(-28.6f, 0f, 14.4f), new Vector3(0.9f, 0.4f, 0.6f)),
                (new Vector3(-23f, 0f, 15f), new Vector3(0.8f, 0.36f, 0.55f)), (new Vector3(-31.4f, 0f, 16.8f), new Vector3(0.7f, 0.42f, 0.6f)),
                (new Vector3(-20.6f, 0f, 17.2f), new Vector3(0.65f, 0.4f, 0.55f)),
            };
            foreach ((Vector3 at, Vector3 radii) in sanzon)
            {
                float ground = SiteHeight(at.x, at.z);
                stones.Boulder(0, new Vector3(at.x, ground + radii.y * 0.55f, at.z), radii, seed++, 0.42f);
            }
            // 景石（庭の要所と、池の手前の角）。
            (Vector3 At, Vector3 Radii)[] accents =
            {
                (new Vector3(-44.2f, 0f, 2.6f), new Vector3(0.7f, 0.55f, 0.6f)), (new Vector3(-33.6f, 0f, 2.8f), new Vector3(0.55f, 0.45f, 0.5f)),
                (new Vector3(-31.8f, -0.1f, -5.2f), new Vector3(0.75f, 0.35f, 0.6f)), (new Vector3(-18.4f, -0.1f, -5.3f), new Vector3(0.7f, 0.32f, 0.6f)),
                (new Vector3(-18.1f, 0f, 2.9f), new Vector3(0.5f, 0.42f, 0.45f)), (new Vector3(-49f, 0f, 3.2f), new Vector3(0.6f, 0.4f, 0.55f)),
                (new Vector3(-38.8f, 0f, 7.4f), new Vector3(0.8f, 0.5f, 0.7f)),
            };
            foreach ((Vector3 at, Vector3 radii) in accents)
            {
                stones.Boulder(0, new Vector3(at.x, at.y + radii.y * 0.3f, at.z), radii, seed++, 0.38f);
            }
            // 雪見灯籠の載る水際の石（池の底から立ち上がり、上を平らに）。
            stones.Boulder(0, new Vector3(-29.9f, (bed + YashikiStage.Pond + 0.35f) * 0.5f, 5.6f),
                new Vector3(1.0f, (YashikiStage.Pond + 0.35f - bed) * 0.5f + 0.2f, 0.9f), seed++, 0.3f, YashikiStage.Pond + 0.35f);
            // 飛石（平らな面を上に、互い違い。鹿威しの所は空ける）。
            foreach ((float from, float to) in new[] { (-49.4f, -44.6f), (-34f, -32.6f), (-18.8f, -16.6f) })
            {
                int k = 0;
                for (float x = from; x <= to + 0.01f; x += 0.95f, k++)
                {
                    var radii = new Vector3(decor.Range(0.34f, 0.44f), 0.12f, decor.Range(0.3f, 0.4f));
                    stones.Boulder(1, new Vector3(x, -0.08f, (k % 2 == 0 ? 0.45f : -0.45f) + decor.Range(-0.1f, 0.1f)), radii, seed++, 0.2f, 0.03f);
                }
            }
            // 沓脱石（縁側の両端の前）。
            foreach (float x in new[] { YashikiStage.EngawaMinX - 0.6f, YashikiStage.EngawaMaxX + 0.6f })
            {
                stones.Boulder(1, new Vector3(x, 0.02f, -0.3f), new Vector3(0.78f, 0.38f, 1.25f), seed++, 0.18f, YashikiStage.Step);
            }
            // 鹿威しの水受け（口の下の小石の輪）。
            var mouth = new Vector3(-36.8f, 0f, 0.6f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f + 0.3f;
                stones.Boulder(0, mouth + new Vector3(Mathf.Cos(a) * 0.75f, 0f, Mathf.Sin(a) * 0.62f), new Vector3(0.2f, 0.13f, 0.18f), seed++, 0.3f);
            }
            stones.Place(Stage, "GardenStones", root, stone, flat);
        }

        // ---- 灯籠 ----

        private static void Lanterns(StageDecor decor, Transform root)
        {
            Material stone = Photo(decor, "YashikiLanternStone", new Color(0.6f, 0.59f, 0.56f), TerrainSculpt.Photos.Concrete, new Color(0.42f, 0.5f, 0.3f),
                TerrainSculpt.Photos.Grass, 1.4f, 0.8f);
            Material glow = decor.Unlit("LanternGlow", new Color(1.25f, 0.78f, 0.4f));
            Kasuga(decor, root, new Vector3(-47.3f, SiteHeight(-47.3f, 5.6f), 5.6f), stone, glow);
            Yukimi(decor, root, new Vector3(-29.9f, YashikiStage.Pond + 0.35f, 5.6f), 1.2f, stone, glow);
            Oribe(decor, root, new Vector3(-33.4f, 0f, 3.8f), stone, glow);
        }

        private static Transform LanternRoot(Transform parent, string name, Vector3 at, float scale)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localScale = Vector3.one * scale;
            return t;
        }

        // 火袋の正面の明かり（6 角の手前の面。apothem は半径 × cos30）。
        private static void LanternWindow(StageDecor decor, Transform t, float radius, float bottom, float top, Material glow)
        {
            float apothem = radius * 0.866f;
            NoShadow(decor.Quad("LanternWindow", t, new Vector3(0f, (bottom + top) * 0.5f, -apothem - 0.004f), new Vector2(radius * 0.62f, (top - bottom) * 0.72f), glow));
        }

        private static void Kasuga(StageDecor decor, Transform parent, Vector3 at, Material stone, Material glow)
        {
            Transform t = LanternRoot(parent, "KasugaDoro", at, 1f);
            void Part(string name, Vector2[] profile, int segments)
            {
                ProceduralMesh.Place(name, t, ProceduralMesh.Lathe(Stage, name, profile, segments), Vector3.zero, Quaternion.identity, Vector3.one, stone);
            }
            Part("KasugaKiso", new[] { new Vector2(0.001f, -0.1f), new Vector2(0.44f, -0.1f), new Vector2(0.44f, 0.08f), new Vector2(0.38f, 0.12f),
                new Vector2(0.26f, 0.22f), new Vector2(0.001f, 0.22f) }, 6);
            Part("KasugaSao", new[] { new Vector2(0.001f, 0.22f), new Vector2(0.13f, 0.22f), new Vector2(0.11f, 0.3f), new Vector2(0.1f, 0.62f),
                new Vector2(0.125f, 0.64f), new Vector2(0.125f, 0.68f), new Vector2(0.1f, 0.7f), new Vector2(0.1f, 1.0f), new Vector2(0.14f, 1.04f),
                new Vector2(0.001f, 1.04f) }, 14);
            Part("KasugaChudai", new[] { new Vector2(0.001f, 1.02f), new Vector2(0.16f, 1.02f), new Vector2(0.34f, 1.13f), new Vector2(0.34f, 1.21f),
                new Vector2(0.001f, 1.21f) }, 6);
            Part("KasugaHibukuro", new[] { new Vector2(0.001f, 1.21f), new Vector2(0.22f, 1.21f), new Vector2(0.22f, 1.6f), new Vector2(0.001f, 1.6f) }, 6);
            Part("KasugaKasa", new[] { new Vector2(0.001f, 1.58f), new Vector2(0.5f, 1.58f), new Vector2(0.53f, 1.64f), new Vector2(0.46f, 1.66f),
                new Vector2(0.24f, 1.82f), new Vector2(0.11f, 1.9f), new Vector2(0.001f, 1.91f) }, 6);
            Part("KasugaHoju", new[] { new Vector2(0.001f, 1.89f), new Vector2(0.08f, 1.9f), new Vector2(0.1f, 1.97f), new Vector2(0.07f, 2.05f),
                new Vector2(0.025f, 2.13f), new Vector2(0.001f, 2.15f) }, 12);
            LanternWindow(decor, t, 0.22f, 1.25f, 1.56f, glow);
            // 笠の 6 つの角の蕨手（巻き上がる小さな突起）。
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                decor.Sphere("KasugaWarabite", t, new Vector3(Mathf.Cos(a) * 0.5f, 1.67f, Mathf.Sin(a) * 0.5f), new Vector3(0.07f, 0.08f, 0.07f), stone);
            }
        }

        private static void Yukimi(StageDecor decor, Transform parent, Vector3 at, float scale, Material stone, Material glow)
        {
            Transform t = LanternRoot(parent, "YukimiDoro", at, scale);
            var legs = new ForestMeshes(1);
            for (int k = 0; k < 3; k++)
            {
                float a = k * Mathf.PI * 2f / 3f - Mathf.PI * 0.5f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                legs.Tube(0, new List<Vector3> { dir * 0.58f, dir * 0.5f + Vector3.up * 0.22f, dir * 0.36f + Vector3.up * 0.42f, dir * 0.24f + Vector3.up * 0.52f },
                    new List<float> { 0.075f, 0.065f, 0.06f, 0.07f }, 7, true);
            }
            Mesh legMesh = legs.Save(Stage, "YukimiLegs");
            ProceduralMesh.Place("YukimiLegs", t, legMesh, Vector3.zero, Quaternion.identity, Vector3.one, stone);
            void Part(string name, Vector2[] profile, int segments)
            {
                ProceduralMesh.Place(name, t, ProceduralMesh.Lathe(Stage, name, profile, segments), Vector3.zero, Quaternion.identity, Vector3.one, stone);
            }
            Part("YukimiChudai", new[] { new Vector2(0.001f, 0.5f), new Vector2(0.32f, 0.5f), new Vector2(0.32f, 0.58f), new Vector2(0.001f, 0.58f) }, 6);
            Part("YukimiHibukuro", new[] { new Vector2(0.001f, 0.58f), new Vector2(0.21f, 0.58f), new Vector2(0.21f, 0.88f), new Vector2(0.001f, 0.88f) }, 6);
            Part("YukimiKasa", new[] { new Vector2(0.001f, 0.86f), new Vector2(0.76f, 0.86f), new Vector2(0.8f, 0.9f), new Vector2(0.7f, 0.95f),
                new Vector2(0.44f, 1.06f), new Vector2(0.17f, 1.17f), new Vector2(0.001f, 1.19f) }, 6);
            Part("YukimiHoju", new[] { new Vector2(0.001f, 1.17f), new Vector2(0.07f, 1.18f), new Vector2(0.085f, 1.23f), new Vector2(0.05f, 1.3f),
                new Vector2(0.001f, 1.33f) }, 12);
            LanternWindow(decor, t, 0.21f, 0.61f, 0.85f, glow);
        }

        private static void Oribe(StageDecor decor, Transform parent, Vector3 at, Material stone, Material glow)
        {
            Transform t = LanternRoot(parent, "OribeDoro", at, 1f);
            // 四角の灯籠（4 分割の回転体を 45 度回して、面を正面へ）。竿は地面に埋める。
            Quaternion square = Quaternion.Euler(0f, 45f, 0f);
            void Part(string name, Vector2[] profile)
            {
                ProceduralMesh.Place(name, t, ProceduralMesh.Lathe(Stage, name, profile, 4), Vector3.zero, square, Vector3.one, stone);
            }
            Part("OribeSao", new[] { new Vector2(0.001f, -0.2f), new Vector2(0.15f, -0.2f), new Vector2(0.15f, 0.62f), new Vector2(0.2f, 0.72f),
                new Vector2(0.24f, 0.84f), new Vector2(0.24f, 0.9f), new Vector2(0.001f, 0.9f) });
            Part("OribeChudai", new[] { new Vector2(0.001f, 0.9f), new Vector2(0.34f, 0.9f), new Vector2(0.34f, 0.98f), new Vector2(0.001f, 0.98f) });
            Part("OribeHibukuro", new[] { new Vector2(0.001f, 0.98f), new Vector2(0.27f, 0.98f), new Vector2(0.27f, 1.3f), new Vector2(0.001f, 1.3f) });
            Part("OribeKasa", new[] { new Vector2(0.001f, 1.28f), new Vector2(0.5f, 1.28f), new Vector2(0.5f, 1.34f), new Vector2(0.24f, 1.46f),
                new Vector2(0.001f, 1.5f) });
            ProceduralMesh.Place("OribeHoju", t, ProceduralMesh.Lathe(Stage, "OribeHoju", new[] { new Vector2(0.001f, 1.48f), new Vector2(0.07f, 1.5f),
                new Vector2(0.08f, 1.56f), new Vector2(0.001f, 1.62f) }, 10), Vector3.zero, Quaternion.identity, Vector3.one, stone);
            // 火袋の正面の窓（四角の手前の面。apothem は半径 × cos45）。
            NoShadow(decor.Quad("LanternWindow", t, new Vector3(0f, 1.14f, -0.27f * 0.7071f - 0.004f), new Vector2(0.18f, 0.2f), glow));
        }

        // ---- 縁先手水鉢 ----

        private static void Chozubachi(StageDecor decor, Transform root)
        {
            Material stone = Photo(decor, "YashikiLanternStone", new Color(0.6f, 0.59f, 0.56f), TerrainSculpt.Photos.Concrete, new Color(0.42f, 0.5f, 0.3f),
                TerrainSculpt.Photos.Grass, 1.4f, 0.8f);
            Material water = Metal(decor, "ChozuWater", new Color(0.06f, 0.09f, 0.1f), 0f, 0.98f);
            Material bamboo = Wood(decor, "HishakuBamboo", new Color(0.62f, 0.58f, 0.36f), 0.45f);
            var at = new Vector3(YashikiStage.EngawaMinX - 1.3f, 0f, 3.4f);
            Mesh basin = ProceduralMesh.Lathe(Stage, "Chozubachi", new[]
            {
                new Vector2(0.001f, -0.05f), new Vector2(0.3f, -0.05f), new Vector2(0.36f, 0.25f), new Vector2(0.4f, 0.56f), new Vector2(0.37f, 0.66f),
                new Vector2(0.27f, 0.68f), new Vector2(0.24f, 0.58f), new Vector2(0.001f, 0.58f),
            }, 16);
            ProceduralMesh.Place("Chozubachi", root, basin, at, Quaternion.identity, Vector3.one, stone);
            ProceduralMesh.Place("ChozuWater", root, ProceduralMesh.Disc(Stage, "ChozuWaterDisc", 2, 16), at + new Vector3(0f, 0.62f, 0f), Quaternion.identity,
                new Vector3(0.25f, 1f, 0.25f), water);
            // 柄杓（縁に渡した竹の柄と、小さな杓）。
            decor.Box("HishakuHandle", root, at + new Vector3(0.05f, 0.7f, -0.02f), new Vector3(0.62f, 0.022f, 0.022f), bamboo).transform.localRotation =
                Quaternion.Euler(0f, 18f, 0f);
            decor.Cylinder("HishakuCup", root, at + new Vector3(-0.2f, 0.72f, 0.06f), new Vector3(0.09f, 0.04f, 0.09f), bamboo);
            // 前石と湯桶石（手水鉢の前と左右の低い石）。
            var stones = new ForestMeshes(1);
            stones.Boulder(0, at + new Vector3(0f, 0f, -0.8f), new Vector3(0.45f, 0.14f, 0.35f), 1201, 0.2f, 0.06f);
            stones.Boulder(0, at + new Vector3(-0.7f, 0.05f, -0.2f), new Vector3(0.3f, 0.22f, 0.28f), 1202, 0.3f);
            stones.Boulder(0, at + new Vector3(0.62f, 0.05f, -0.1f), new Vector3(0.26f, 0.18f, 0.24f), 1203, 0.3f);
            stones.Place(Stage, "ChozuStones", root, stone);
        }

        // ---- 木（松の仕立て・紅葉・銀杏・ツツジの大刈込） ----

        private static void GardenTrees(StageDecor decor, Transform root)
        {
            Material pineBark = Photo(decor, "YashikiPineBark", new Color(0.36f, 0.3f, 0.26f), TerrainSculpt.Photos.ZelkovaBark, new Color(0.36f, 0.3f, 0.26f),
                TerrainSculpt.Photos.ZelkovaBark, 0.7f, 0.7f);
            Material mapleBark = Photo(decor, "YashikiMapleBark", new Color(0.42f, 0.38f, 0.34f), TerrainSculpt.Photos.MapleBark, new Color(0.42f, 0.38f, 0.34f),
                TerrainSculpt.Photos.MapleBark, 0.8f, 0.75f);
            Material needles = ForestFoliage.Material(decor, "YashikiPineNeedles", new Color(0.4f, 0.54f, 0.38f), 0.35f, 0.03f, false, true);
            Material maple = ForestFoliage.Material(decor, "YashikiMapleLeaves", Color.white, 0.85f, 0.08f, false, true);
            Material ginkgo = ForestFoliage.Material(decor, "YashikiGinkgoLeaves", new Color(1.05f, 1f, 0.72f), 0.8f, 0.07f, false, true);
            Material azalea = ForestFoliage.Material(decor, "YashikiAzalea", new Color(0.52f, 0.62f, 0.42f), 0.3f, 0.01f, false, true);

            var bark = new ForestMeshes(2);
            var pineBlobs = new List<Blob>();
            // 見越しの松: 池の奥の右から、池の上へ大きく差し出す（幹は低く傾き、枝先に段の葉の塊）。
            Pine(bark, pineBlobs, new Vector3(-21.6f, 0f, 12.6f), new[]
            {
                new Vector3(-21.6f, -0.2f, 12.6f), new Vector3(-22.1f, 1.4f, 12.2f), new Vector3(-23.3f, 2.8f, 11.3f), new Vector3(-24.9f, 3.9f, 10.2f),
                new Vector3(-26.6f, 4.7f, 9.1f), new Vector3(-27.9f, 5.4f, 8.6f),
            }, 0.34f, new[]
            {
                (2, new Vector3(-19.6f, 2.9f, 10.8f), 1.2f), (3, new Vector3(-23.1f, 4.9f, 13.6f), 1.15f), (4, new Vector3(-26.4f, 5.6f, 7.1f), 1.35f),
                (5, new Vector3(-28.9f, 6.1f, 8.9f), 1.1f), (4, new Vector3(-25f, 6.4f, 10.3f), 1.05f), (3, new Vector3(-21.2f, 3.6f, 9.4f), 0.95f),
            });
            // 庭の左の奥の黒松（まっすぐ立ち、段の枝）。
            Pine(bark, pineBlobs, new Vector3(-46.6f, 0f, 9.4f), new[]
            {
                new Vector3(-46.6f, SiteHeight(-46.6f, 9.4f) - 0.2f, 9.4f), new Vector3(-46.3f, 2.2f, 9.6f), new Vector3(-46.9f, 4.4f, 9.3f),
                new Vector3(-46.4f, 6.4f, 9.6f), new Vector3(-46.7f, 7.8f, 9.4f),
            }, 0.3f, new[]
            {
                (1, new Vector3(-44.4f, 2.9f, 8.6f), 1.25f), (2, new Vector3(-49f, 4.1f, 9.8f), 1.3f), (2, new Vector3(-44.8f, 5.2f, 10.2f), 1.1f),
                (3, new Vector3(-48.4f, 6.3f, 8.9f), 1f), (4, new Vector3(-46.6f, 7.9f, 9.4f), 1.0f),
            });
            // 縁側の脇の松（低く、池の方へ傾く）。
            Pine(bark, pineBlobs, new Vector3(-18.2f, 0f, 6.4f), new[]
            {
                new Vector3(-18.2f, -0.2f, 6.4f), new Vector3(-18.6f, 1.3f, 6.3f), new Vector3(-19.6f, 2.4f, 6f), new Vector3(-20.6f, 3.1f, 5.6f),
            }, 0.2f, new[]
            {
                (1, new Vector3(-17.4f, 1.9f, 7.1f), 0.8f), (2, new Vector3(-20.9f, 3.25f, 5.4f), 0.95f), (2, new Vector3(-19.2f, 2.9f, 7.2f), 0.7f),
            });
            ForestFoliage.Crown(decor, Stage, "GardenPinePads", root, Vector3.zero, pineBlobs, 140f, 0.42f, needles, true);

            // 紅葉（細い幹が何本か分かれて立ち上がり、横に広い樹冠）。
            var mapleBlobs = new List<Blob>();
            Maple(bark, mapleBlobs, new Vector3(-38.6f, 0f, 9.6f), 4.2f, 2.7f);
            Maple(bark, mapleBlobs, new Vector3(-31.2f, SiteHeight(-31.2f, 17.6f), 17.6f), 4.6f, 2.6f);
            Maple(bark, mapleBlobs, new Vector3(-49.2f, SiteHeight(-49.2f, 15.4f), 15.4f), 5f, 2.8f);
            Maple(bark, mapleBlobs, new Vector3(-17.2f, SiteHeight(-17.2f, 20f), 20f), 4.4f, 2.4f);
            ForestFoliage.Crown(decor, Stage, "GardenMapleLeaves", root, Vector3.zero, mapleBlobs, 46f, 0.5f, maple, true);
            // 道場の裏の銀杏（黄色）。
            var ginkgoBlobs = new List<Blob>();
            var ginkgoAt = new Vector3(40.5f, SiteHeight(40.5f, 20f), 20f);
            bark.Tube(1, new List<Vector3> { ginkgoAt + Vector3.down * 0.3f, ginkgoAt + new Vector3(0.1f, 4f, 0f), ginkgoAt + new Vector3(-0.1f, 9f, 0.1f),
                ginkgoAt + new Vector3(0f, 12.5f, 0f) }, new List<float> { 0.42f, 0.34f, 0.22f, 0.08f }, 9, true);
            for (int i = 0; i < 6; i++)
            {
                float y = 5f + i * 1.3f;
                float r = Mathf.Lerp(3.2f, 1.4f, i / 5f);
                ginkgoBlobs.Add(new Blob(ginkgoAt + new Vector3(decor.Range(-0.4f, 0.4f), y, decor.Range(-0.3f, 0.3f)), new Vector3(r, 1.2f, r * 0.85f), 2));
            }
            ForestFoliage.Crown(decor, Stage, "GardenGinkgoLeaves", root, Vector3.zero, ginkgoBlobs, 30f, 0.55f, ginkgo, true);
            bark.Place(Stage, "GardenTrunks", root, pineBark, mapleBark);

            // ツツジの大刈込（築山の斜面に、丸く刈り込んだ塊を連ねる）と、庭の要所の小さな刈込。
            var shrubs = new List<Blob>();
            (float X, float Z, float R)[] mounds =
            {
                (-33.4f, 12.2f, 1.3f), (-31.4f, 11.8f, 1.1f), (-29.6f, 12.4f, 1.4f), (-27.6f, 11.6f, 1.0f), (-22.4f, 12.2f, 1.2f), (-20.4f, 13.4f, 1.0f),
                (-34.6f, 14.2f, 1.1f), (-29f, 18.6f, 1.2f), (-23.2f, 18.8f, 1.3f), (-41.8f, 11.4f, 1.2f), (-43.6f, 12.6f, 0.9f), (-15.9f, 6.2f, 0.7f),
                (-44.6f, 1.9f, 0.6f), (-42.9f, 2.3f, 0.5f), (-48.6f, 1.6f, 0.55f),
            };
            foreach ((float x, float z, float r) in mounds)
            {
                float ground = SiteHeight(x, z);
                shrubs.Add(new Blob(new Vector3(x, ground + r * 0.42f, z), new Vector3(r, r * 0.62f, r * 0.85f), 3));
            }
            ForestFoliage.Crown(decor, Stage, "GardenAzalea", root, Vector3.zero, shrubs, 190f, 0.3f, azalea, true);
        }

        // 松: 幹（path）と、段の葉の塊ごとの枝（幹の何番目の点から出るか・塊の中心・塊の大きさ）。塊は平たく横に広い（雲の段の仕立て）。
        private static void Pine(ForestMeshes bark, List<Blob> blobs, Vector3 at, Vector3[] trunk, float radius, (int From, Vector3 Pad, float Size)[] pads)
        {
            var radii = new List<float>();
            for (int i = 0; i < trunk.Length; i++)
            {
                radii.Add(Mathf.Lerp(radius, radius * 0.35f, i / (float)(trunk.Length - 1)));
            }
            // 幹のうねり（松らしい曲がり）。
            var path = new List<Vector3>(trunk);
            bark.Tube(0, path, radii, 9, true, (ring, side) => 1f + 0.06f * Mathf.Sin(ring * 2.3f + side * 1.7f));
            foreach ((int from, Vector3 pad, float size) in pads)
            {
                Vector3 start = trunk[Mathf.Clamp(from, 0, trunk.Length - 1)];
                Vector3 mid = Vector3.Lerp(start, pad, 0.5f) + Vector3.up * 0.25f;
                float r0 = radii[Mathf.Clamp(from, 0, radii.Count - 1)] * 0.55f;
                bark.Tube(0, new List<Vector3> { start, mid, pad + Vector3.down * size * 0.15f }, new List<float> { r0, r0 * 0.6f, r0 * 0.3f }, 7, true);
                blobs.Add(new Blob(pad, new Vector3(size, size * 0.34f, size * 0.8f), 3));
                blobs.Add(new Blob(pad + new Vector3(size * 0.45f, -size * 0.06f, 0.1f), new Vector3(size * 0.6f, size * 0.26f, size * 0.55f), 3));
            }
        }

        // 紅葉: 根元から 3 本の細い幹が分かれ、横に広い樹冠（赤と橙の房）。
        private static void Maple(ForestMeshes bark, List<Blob> blobs, Vector3 at, float height, float spread)
        {
            var rng = new System.Random(Mathf.RoundToInt(at.x * 31f + at.z * 7f));
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int k = 0; k < 3; k++)
            {
                float a = k * 2.1f + R(-0.3f, 0.3f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a) * 0.6f);
                Vector3 top = at + dir * spread * 0.45f + Vector3.up * height * R(0.78f, 0.95f);
                bark.Tube(1, new List<Vector3> { at + Vector3.down * 0.2f, at + dir * 0.15f + Vector3.up * height * 0.3f, Vector3.Lerp(at, top, 0.7f) + dir * 0.3f, top },
                    new List<float> { 0.16f, 0.12f, 0.08f, 0.035f }, 7, true);
            }
            blobs.Add(new Blob(at + new Vector3(0f, height * 0.82f, 0f), new Vector3(spread, height * 0.24f, spread * 0.8f), 0, 0, 1));
            for (int k = 0; k < 5; k++)
            {
                float a = k * 1.256f + R(-0.2f, 0.2f);
                var c = at + new Vector3(Mathf.Cos(a) * spread * 0.6f, height * R(0.62f, 0.9f), Mathf.Sin(a) * spread * 0.45f);
                blobs.Add(new Blob(c, new Vector3(spread * 0.5f, height * 0.17f, spread * 0.42f), 0, 1, 1, 2));
            }
        }

        // ---- 建仁寺垣 ----

        private static void Kenninji(StageDecor decor, Transform root)
        {
            Material slatA = Wood(decor, "KenninjiSlatA", new Color(0.66f, 0.56f, 0.36f), 0.35f);
            Material slatB = Wood(decor, "KenninjiSlatB", new Color(0.58f, 0.48f, 0.3f), 0.3f);
            Material batten = Wood(decor, "KenninjiBatten", new Color(0.5f, 0.42f, 0.27f), 0.4f);
            Material rope = Wood(decor, "KenninjiRope", new Color(0.06f, 0.05f, 0.04f), 0.2f);
            Material post = Wood(decor, "KenninjiPost", new Color(0.34f, 0.25f, 0.17f), 0.35f);
            var b = new TerrainSculpt.BoxBatch(5);
            const float Z = 26f, X0 = -50f, X1 = -17.6f, Height = 1.8f;
            const float Slat = 0.075f;
            for (float x = X0 + Slat * 0.5f; x < X1; x += Slat)
            {
                float ground = SiteHeight(x, Z) - 0.15f;
                b.Add(new Vector3(x, ground + (Height + 0.15f) * 0.5f, Z), new Vector3(Slat - 0.004f, Height + 0.15f, 0.03f), decor.Random.NextDouble() < 0.55 ? 0 : 1);
            }
            // 押縁（割竹の横の縁。4 段）と結び目、上の玉縁、親柱。
            float baseY = SiteHeight((X0 + X1) * 0.5f, Z);
            foreach (float y in new[] { 0.3f, 0.75f, 1.2f, 1.6f })
            {
                b.Add(new Vector3((X0 + X1) * 0.5f, baseY + y, Z - 0.035f), new Vector3(X1 - X0, 0.045f, 0.035f), 2);
                for (float x = X0 + 0.45f; x < X1; x += 0.9f)
                {
                    b.Add(new Vector3(x, baseY + y, Z - 0.06f), new Vector3(0.05f, 0.08f, 0.03f), 3, 0f, false);
                }
            }
            b.Add(new Vector3((X0 + X1) * 0.5f, baseY + Height + 0.05f, Z), new Vector3(X1 - X0 + 0.1f, 0.12f, 0.12f), 2);
            for (float x = X0; x <= X1 + 0.01f; x += 1.8f)
            {
                b.Add(new Vector3(x, baseY + (Height + 0.1f) * 0.5f - 0.1f, Z + 0.06f), new Vector3(0.11f, Height + 0.3f, 0.11f), 4);
            }
            b.Place(decor, Stage, "Kenninjigaki", new[] { slatA, slatB, batten, rope, post });
        }

        // ---- 竹林 ----

        private static void BambooGrove(StageDecor decor, Transform root)
        {
            Material culm = Wood(decor, "YashikiBambooCulm", new Color(0.5f, 0.6f, 0.32f), 0.6f);
            Material leaves = ForestFoliage.Material(decor, "YashikiBambooLeaves", new Color(0.62f, 0.76f, 0.44f), 0.7f, 0.12f, false, false);
            var stems = new ForestMeshes(1);
            var blobs = new List<Blob>();
            for (int i = 0; i < 46; i++)
            {
                float x = decor.Range(-50f, -30f);
                float z = decor.Range(27f, 29.6f);
                float height = decor.Range(9f, 16f);
                float radius = decor.Range(0.05f, 0.09f);
                Vector3 lean = new Vector3(decor.Range(-0.6f, 0.6f), 0f, decor.Range(-0.3f, 0.3f));
                float ground = SiteHeight(x, z) - 0.2f;
                var path = new List<Vector3>();
                var radii = new List<float>();
                // 節（少し太い所）を 0.45m ごとに。
                for (float y = 0f; y <= height; y += 0.45f)
                {
                    float t = y / height;
                    Vector3 p = new Vector3(x, ground + y, z) + lean * t * t;
                    float r = radius * Mathf.Lerp(1f, 0.45f, t);
                    path.Add(p + Vector3.down * 0.03f);
                    radii.Add(r);
                    path.Add(p);
                    radii.Add(r * 1.14f);
                    path.Add(p + Vector3.up * 0.03f);
                    radii.Add(r);
                }
                stems.Tube(0, path, radii, 6, true);
                // 葉は上の 4 割に、細い枝先から垂れる小さな房（竹の葉は軽く、空が透ける）。
                for (int k = 0; k < 4; k++)
                {
                    float t = Mathf.Lerp(0.62f, 0.98f, k / 3f);
                    Vector3 p = new Vector3(x, ground + height * t, z) + lean * t * t;
                    float side = k % 2 == 0 ? 1f : -1f;
                    blobs.Add(new Blob(p + new Vector3(side * decor.Range(0.3f, 0.7f), 0f, decor.Range(-0.3f, 0.3f)),
                        new Vector3(decor.Range(0.7f, 1.1f), height * 0.06f, 0.6f), 3));
                }
            }
            stems.Place(Stage, "BambooCulms", root, culm);
            ForestFoliage.Crown(decor, Stage, "BambooLeaves", root, Vector3.zero, blobs, 9f, 0.38f, leaves, false);
        }

        // ---- 池の縁の草（石菖）とススキ ----

        private static void PondPlants(StageDecor decor, Transform root)
        {
            Material blade = Wood(decor, "SekishoBlade", new Color(0.26f, 0.4f, 0.18f), 0.3f);
            Material dry = Wood(decor, "SusukiBlade", new Color(0.6f, 0.56f, 0.34f), 0.2f);
            Material plume = Wood(decor, "SusukiPlume", new Color(0.86f, 0.8f, 0.68f), 0.1f);
            var b = new TerrainSculpt.BoxBatch(3);
            (float X, float Y, float Z, int Count, float Height)[] sedge =
            {
                (-30.5f, YashikiStage.Pond, 8.2f, 14, 0.55f), (-19.5f, YashikiStage.Pond, 7.6f, 12, 0.5f), (-30.4f, YashikiStage.Pond, 3.2f, 10, 0.45f),
                (-19.6f, YashikiStage.Pond, 4.4f, 10, 0.45f),
                (-26.6f, YashikiStage.Pond, 6.9f, 9, 0.5f), (-36f, 0f, 1.6f, 8, 0.4f), (-37.8f, 0f, 1.3f, 8, 0.4f),
            };
            foreach ((float x, float y, float z, int count, float height) in sedge)
            {
                for (int i = 0; i < count; i++)
                {
                    float yaw = decor.Range(0f, 360f);
                    float tilt = decor.Range(10f, 35f);
                    float h = height * decor.Range(0.7f, 1.2f);
                    Quaternion rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt, 0f, 0f);
                    Vector3 at = new Vector3(x + decor.Range(-0.25f, 0.25f), y, z + decor.Range(-0.2f, 0.2f));
                    b.Add(at + rotation * new Vector3(0f, h * 0.5f, 0f), new Vector3(0.03f, h, 0.006f), 0, rotation, false, true);
                }
            }
            // ススキ（庭の左の奥の築山のふもと。穂は秋の白い房）。
            foreach ((float x, float z) in new[] { (-41f, 13.4f), (-36.8f, 16.4f), (-47.6f, 12.2f) })
            {
                float ground = SiteHeight(x, z);
                for (int i = 0; i < 26; i++)
                {
                    float yaw = decor.Range(0f, 360f);
                    float tilt = decor.Range(8f, 30f);
                    float h = decor.Range(1.0f, 1.6f);
                    Quaternion rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt, 0f, 0f);
                    Vector3 at = new Vector3(x + decor.Range(-0.3f, 0.3f), ground, z + decor.Range(-0.25f, 0.25f));
                    b.Add(at + rotation * new Vector3(0f, h * 0.5f, 0f), new Vector3(0.025f, h, 0.005f), 1, rotation, false, true);
                    if (i % 3 == 0)
                    {
                        Quaternion bend = rotation * Quaternion.Euler(decor.Range(15f, 30f), 0f, 0f);
                        b.Add(at + rotation * new Vector3(0f, h, 0f) + bend * new Vector3(0f, 0.16f, 0f), new Vector3(0.06f, 0.34f, 0.05f), 2, bend, true, true);
                    }
                }
            }
            b.Place(decor, Stage, "PondPlants", new[] { blade, dry, plume });
        }
    }
}
