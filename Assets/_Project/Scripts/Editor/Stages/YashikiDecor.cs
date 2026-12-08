using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Blob = Airerage.Editor.Stages.ForestFoliage.Blob;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// からくり屋敷（YashikiStage）の飾り。見た目だけ（当たりは YashikiStage の地形）。2026-12-08 の要望で作り直した（docs/16 6.19。調べたことと
    /// 出典はそこに書く）。地面・縁側・太鼓橋の地形の箱は見た目を外し（当たりは残る）、ここで作り直す:
    /// - 地面: 庭は苔、屋敷の前は白砂と砂紋、訓練場は踏み固めた土。手前は土の断面。敷地の左右の端は扇の勾配の石垣で、外は堀と土手。
    /// - 池泉の庭（左）: 護岸の石組み・景石・三尊石・飛石・雪見灯籠（池の縁）・春日灯籠・織部灯籠・縁先手水鉢、黒松の仕立て（雲のような
    ///   段の枝）と紅葉、築山のツツジの大刈込、奥の建仁寺垣と竹林、泳ぐ鯉、池の縁の杜若。朱塗りの太鼓橋（擬宝珠の高欄）。
    /// - 書院造の屋敷（真ん中。YashikiMansion.cs）と、右の訓練場の道場（武者窓・切妻の瓦屋根）・巻藁・木刀掛け・太鼓・幟。
    /// - 遠景: 夕焼けの山並み、築地塀、奥の木立、五重塔。
    /// </summary>
    internal static partial class YashikiDecor
    {
        private const string Stage = "Yashiki";

        /// <summary>地面の手前の面（断面）・敷地の奥（ここから奥は芝の地面）・左右の端（石垣）・断面の下の端。</summary>
        private const float Front = -6f;
        private const float Back = 34f;
        private const float Edge = 50f;
        private const float Depth = -14f;

        /// <summary>堀の水面・堀の外の土手が上がり始める所（|x|）・石垣と堀を奥へ続ける所。</summary>
        private const float MoatSurface = -9.2f;
        private const float MoatOuter = 58f;
        private const float Far = 140f;

        public static void Decorate(StageDecor decor)
        {
            HideTerrain();
            Ground(decor);
            Moat(decor);
            Taikobashi(decor);
            Garden(decor);
            Mansion(decor);
            TrainingYard(decor);
            Distance(decor);
        }

        // ---- 共通 ----

        // 地形の箱の見た目を外す（当たりは残る）。StageDressing は見た目のない箱に足場の塊を作らない。
        private static void HideTerrain()
        {
            var names = new List<string> { "GardenWest", "PondEastBank", "Engawa", "TrainingYard", "KutsunugiWest", "KutsunugiEast" };
            for (int i = 0; i < YashikiStage.BridgeSteps; i++)
            {
                names.Add($"Taikobashi{i:00}");
            }
            Transform terrain = GameObject.Find("Terrain").transform;
            foreach (string name in names)
            {
                Transform box = terrain.Find(name);
                if (box == null)
                {
                    throw new InvalidOperationException($"からくり屋敷の地形 {name} が見つからない（YashikiStage の地形の名前と合わせる）");
                }
                Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(box.GetComponent<MeshFilter>());
            }
        }

        private static Transform Group(StageDecor decor, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(decor.Root, false);
            return group;
        }

        private static GameObject NoShadow(GameObject go)
        {
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static Material Wood(StageDecor decor, string name, Color color, float smoothness)
        {
            Material material = decor.Lit(name, color);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private static Material Metal(StageDecor decor, string name, Color color, float metallic, float smoothness)
        {
            Material material = decor.Lit(name, color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        // 写真の地面・石の材質（Airerage/TerrainRock。上を向く面は top の写真、横の面は side の写真）。
        private static Material Photo(StageDecor decor, string name, Color side, string sidePhoto, Color top, string topPhoto, float scale, float photoColor = 1f)
        {
            return TerrainSculpt.RockMaterial(decor, name, m =>
            {
                m.SetColor("_RockColor", side);
                m.SetColor("_RockDark", side * 0.78f);
                m.SetColor("_TopColor", top);
                m.SetFloat("_TopSlope", 0.6f);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 1f);
                m.SetFloat("_Strata", 0f);
                m.SetFloat("_NoiseScale", 0.25f);
                m.SetColor("_GlowColor", Color.black);
                m.SetFloat("_Cracks", 0f);
                m.SetFloat("_Ambient", 0.95f);
                TerrainSculpt.ApplyPhotos(m, sidePhoto, topPhoto, scale, 1f, 0.8f);
                m.SetFloat("_PhotoColor", photoColor);
            });
        }

        // 格子の面を、表が outward の側を向くように足す（ForestMeshes.Grid の表は Cross(dP/dv, dP/du) の向き）。
        private static void Patch(ForestMeshes mesh, int submesh, int nu, int nv, Func<float, float, Vector3> point, Vector3 outward,
            Func<float, float, bool> keep = null)
        {
            Vector3 du = point(0.6f, 0.5f) - point(0.4f, 0.5f);
            Vector3 dv = point(0.5f, 0.6f) - point(0.5f, 0.4f);
            bool flip = Vector3.Dot(Vector3.Cross(dv, du), outward) < 0f;
            mesh.Grid(submesh, nu, nv, point, flip, keep);
        }

        /// <summary>
        /// 敷地の地面の高さ。遊ぶ面と池の縁は 0。奥（z 4 から）に小さな起伏、池の奥の築山と庭の左の奥の小山、ずっと奥は山のふもとへ少し下がる。
        /// </summary>
        private static float SiteHeight(float x, float z)
        {
            float relief = (TerrainSculpt.Fbm(x * 0.35f, z * 0.35f, 61, 3) - 0.5f) * 0.18f * TerrainSculpt.Smooth(4f, 8f, z);
            float hills = Hill(x, z, -25.5f, 17.5f, 7.5f, 5f, 2.4f) + Hill(x, z, -44f, 15.5f, 5f, 4f, 1.3f) + Hill(x, z, -35.5f, 20f, 4f, 3.5f, 1f);
            float far = -TerrainSculpt.Smooth(40f, 110f, z) * 1.5f + (TerrainSculpt.Fbm(x * 0.05f, z * 0.05f, 43, 3) - 0.5f) * 1.2f * TerrainSculpt.Smooth(36f, 60f, z);
            return relief + hills + far;
        }

        private static float Hill(float x, float z, float cx, float cz, float rx, float rz, float height)
        {
            float dx = (x - cx) / rx;
            float dz = (z - cz) / rz;
            float t = 1f - (dx * dx + dz * dz);
            return t <= 0f ? 0f : height * t * t * (3f - 2f * t);
        }

        // 石垣の反り（扇の勾配）: 上は切り立ち、下へ行くほど外へ張り出す。v は上 0〜下 1。
        private static float Flare(float v)
        {
            return 3.2f * Mathf.Pow(v, 2.2f);
        }

        // 堀の外の土手の高さ（|x| が MoatOuter で堀の底、そこから上がって 20m 先でふもと）。
        private static float BankHeight(float x, float z)
        {
            float ax = Mathf.Abs(x);
            return -10.6f + 9f * TerrainSculpt.Smooth(MoatOuter, MoatOuter + 20f, ax)
                + (TerrainSculpt.Fbm(x * 0.06f, z * 0.06f, 47, 3) - 0.5f) * 1.6f * TerrainSculpt.Smooth(MoatOuter + 4f, MoatOuter + 24f, ax);
        }

        // ---- 地面 ----

        // 庭の苔・屋敷の前の白砂・訓練場の土と、手前の土の断面、左右の石垣、池の護岸の面。
        private static void Ground(StageDecor decor)
        {
            var soil = new Color(0.44f, 0.34f, 0.25f);
            Material moss = Photo(decor, "YashikiMossGround", soil, TerrainSculpt.Photos.Soil, new Color(0.34f, 0.43f, 0.2f), TerrainSculpt.Photos.Grass, 0.3f);
            Material gravel = Photo(decor, "YashikiWhiteGravel", soil, TerrainSculpt.Photos.Soil, new Color(0.84f, 0.82f, 0.76f), TerrainSculpt.Photos.Snow, 0.9f, 0.4f);
            Material yard = Photo(decor, "YashikiYardEarth", soil, TerrainSculpt.Photos.Soil, new Color(0.62f, 0.56f, 0.48f), TerrainSculpt.Photos.Soil, 0.35f, 0.5f);
            Material wall = Photo(decor, "YashikiIshigaki", new Color(0.6f, 0.57f, 0.52f), TerrainSculpt.Photos.Rock, new Color(0.5f, 0.52f, 0.44f), TerrainSculpt.Photos.Rock, 0.3f);
            Material bank = Photo(decor, "YashikiPondBank", new Color(0.46f, 0.44f, 0.4f), TerrainSculpt.Photos.Rock, new Color(0.36f, 0.44f, 0.24f), TerrainSculpt.Photos.Grass, 0.6f);
            const int Moss = 0, Gravel = 1, Yard = 2, Wall = 3, Bank = 4;
            var mesh = new ForestMeshes(5);
            float pondMin = YashikiStage.PondMinX;
            float pondMax = YashikiStage.PondMaxX;
            float pondBack = YashikiStage.PondBack;
            float house0 = YashikiStage.EngawaMinX;
            float house1 = YashikiStage.EngawaMaxX;

            // 上の面（0.5m の格子。池の穴を空ける）。
            Vector3 Top(float x0, float x1, float z0, float z1, float u, float v)
            {
                float x = Mathf.Lerp(x0, x1, u);
                float z = Mathf.Lerp(z0, z1, v);
                return new Vector3(x, SiteHeight(x, z), z);
            }
            Patch(mesh, Moss, 70, 80, (u, v) => Top(-Edge, house0, Front, Back, u, v), Vector3.up, (u, v) =>
            {
                float x = Mathf.Lerp(-Edge, house0, u);
                float z = Mathf.Lerp(Front, Back, v);
                return !(x > pondMin && x < pondMax && z < pondBack);
            });
            Patch(mesh, Gravel, 76, 40, (u, v) => Top(house0, house1, Front, 14f, u, v), Vector3.up);
            Patch(mesh, Moss, 38, 20, (u, v) => Top(house0, house1, 14f, Back, u, v), Vector3.up);
            Patch(mesh, Yard, 54, 80, (u, v) => Top(house1, Edge, Front, Back, u, v), Vector3.up);

            // 手前の断面（土）。左右の端は石垣の反りに合わせて広げる。
            Vector3 Section(float x0, float x1, float u, float v, float flare0, float flare1)
            {
                float x = Mathf.Lerp(x0 - flare0 * Flare(v), x1 + flare1 * Flare(v), u);
                float top = SiteHeight(x, Front);
                return new Vector3(x, Mathf.Lerp(top, Depth, v), Front);
            }
            Patch(mesh, Moss, 40, 14, (u, v) => Section(-Edge, pondMin, u, v, 1f, 0f), Vector3.back);
            Patch(mesh, Moss, 8, 14, (u, v) => Section(pondMax, house0, u, v, 0f, 0f), Vector3.back);
            Patch(mesh, Gravel, 76, 14, (u, v) => Section(house0, house1, u, v, 0f, 0f), Vector3.back);
            Patch(mesh, Yard, 56, 14, (u, v) => Section(house1, Edge, u, v, 0f, 1f), Vector3.back);

            // 左右の石垣（扇の勾配。上は地面の縁の高さ）。
            foreach (float side in new[] { -1f, 1f })
            {
                Patch(mesh, Wall, 146, 14, (u, v) =>
                {
                    float z = Mathf.Lerp(Front, Far, u);
                    float top = SiteHeight(side * Edge, z);
                    return new Vector3(side * (Edge + Flare(v)), Mathf.Lerp(top, Depth, v), z);
                }, new Vector3(side, 0f, 0f));
            }

            // 池の護岸（左右と奥の面。水面の下まで）。
            Patch(mesh, Bank, 30, 14, (u, v) =>
            {
                float z = Mathf.Lerp(Front, pondBack, u);
                return new Vector3(pondMin, Mathf.Lerp(SiteHeight(pondMin, z), Depth, v), z);
            }, Vector3.right);
            Patch(mesh, Bank, 30, 14, (u, v) =>
            {
                float z = Mathf.Lerp(Front, pondBack, u);
                return new Vector3(pondMax, Mathf.Lerp(SiteHeight(pondMax, z), Depth, v), z);
            }, Vector3.left);
            Patch(mesh, Bank, 24, 14, (u, v) =>
            {
                float x = Mathf.Lerp(pondMin, pondMax, u);
                return new Vector3(x, Mathf.Lerp(SiteHeight(x, pondBack), Depth, v), pondBack);
            }, Vector3.back);

            GameObject ground = mesh.Place(Stage, "YashikiGround", decor.Root, moss, gravel, yard, wall, bank);
            NoShadow(ground);

            // 白砂の砂紋（屋敷の前。縁側と平行に引いた筋）と、縁側の前の雨落ち（黒い玉石の帯と葛石の縁）。
            Material rake = decor.Lit("YashikiGravelRake", new Color(0.72f, 0.7f, 0.65f));
            Material drain = Photo(decor, "YashikiDrainPebbles", new Color(0.3f, 0.3f, 0.3f), TerrainSculpt.Photos.Rock, new Color(0.26f, 0.26f, 0.27f),
                TerrainSculpt.Photos.Snow, 1.6f, 0.2f);
            Material curb = Photo(decor, "YashikiCurbStone", new Color(0.62f, 0.6f, 0.56f), TerrainSculpt.Photos.Concrete, new Color(0.62f, 0.6f, 0.56f),
                TerrainSculpt.Photos.Concrete, 1.2f, 0.5f);
            var lines = new TerrainSculpt.BoxBatch(3);
            float width = house1 - house0;
            float center = (house0 + house1) * 0.5f;
            for (float z = Front + 0.3f; z < -2.9f; z += 0.26f)
            {
                lines.Add(new Vector3(center, 0.012f, z), new Vector3(width - 0.2f, 0.024f, 0.06f), 0);
            }
            lines.Add(new Vector3(center, 0.03f, -2.28f), new Vector3(width, 0.06f, 0.5f), 1);
            lines.Add(new Vector3(center, 0.06f, -2.62f), new Vector3(width + 0.3f, 0.12f, 0.22f), 2);
            NoShadow(lines.Place(decor, Stage, "YashikiRakedGravel", new[] { rake, drain, curb }));
        }

        // 左右の堀（水面と手前の断面）と、外の土手（草の上の面と土の断面）。土手の木は Distance で植える。
        private static void Moat(StageDecor decor)
        {
            var shallow = new Color(0.16f, 0.27f, 0.22f);
            var deep = new Color(0.03f, 0.07f, 0.06f);
            Material surface = decor.Water("YashikiMoat", shallow, deep, false, MoatSurface, false);
            Material cross = decor.Water("YashikiMoatSection", shallow, deep, true, MoatSurface, false);
            Material grass = Photo(decor, "YashikiBankGrass", new Color(0.44f, 0.34f, 0.25f), TerrainSculpt.Photos.Soil, new Color(0.36f, 0.4f, 0.2f),
                TerrainSculpt.Photos.Grass, 0.2f);
            Transform root = Group(decor, "Moat");
            var bank = new ForestMeshes(1);
            foreach (float side in new[] { -1f, 1f })
            {
                float inner = Edge;
                float outer = MoatOuter + 6f;
                float cx = side * (inner + outer) * 0.5f;
                GameObject top = decor.Quad("MoatSurface", root, new Vector3(cx, MoatSurface, (Front + Far) * 0.5f), new Vector2(outer - inner, Far - Front), surface);
                top.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                NoShadow(top);
                float bottom = Depth - 4f;
                NoShadow(decor.Quad("MoatSection", root, new Vector3(cx, (MoatSurface + bottom) * 0.5f, Front - 0.02f), new Vector2(outer - inner, MoatSurface - bottom), cross));
                // 土手（堀の底から上がって、ふもとの野原へ）。
                float x0 = side * (MoatOuter - 4f);
                float x1 = side * 230f;
                Patch(bank, 0, 86, 73, (u, v) =>
                {
                    float x = Mathf.Lerp(x0, x1, u);
                    float z = Mathf.Lerp(Front, Far, v);
                    return new Vector3(x, BankHeight(x, z), z);
                }, Vector3.up);
                Patch(bank, 0, 86, 6, (u, v) =>
                {
                    float x = Mathf.Lerp(x0, x1, u);
                    return new Vector3(x, Mathf.Lerp(BankHeight(x, Front), bottom, v), Front);
                }, Vector3.back);
            }
            NoShadow(bank.Place(Stage, "MoatBanks", root, grass));
        }

        // ---- 太鼓橋 ----

        /// <summary>
        /// 朱塗りの太鼓橋（池の上の丸い橋）。踏み板は地形の段と同じ高さ（歩く足が板の上に乗る）。横の桁の化粧板は滑らかな弧で、段の横を隠す。
        /// 高欄は笠木・平桁・地覆と束、両端の親柱に擬宝珠。池の中に橋脚と貫、岸に切石の橋台。手前の高欄は細い横木だけ（遊ぶ人を隠さない）。
        /// </summary>
        private static void Taikobashi(StageDecor decor)
        {
            Transform root = Group(decor, "Taikobashi");
            Material shu = Wood(decor, "TaikobashiShu", new Color(0.72f, 0.15f, 0.07f), 0.45f);
            Material plank = Photo(decor, "TaikobashiPlank", new Color(0.6f, 0.5f, 0.4f), TerrainSculpt.Photos.WeatheredPlanks, new Color(0.62f, 0.52f, 0.42f),
                TerrainSculpt.Photos.WeatheredPlanks, 0.9f, 0.8f);
            Material bronze = Metal(decor, "TaikobashiGiboshi", new Color(0.42f, 0.34f, 0.2f), 0.75f, 0.6f);
            Material black = Metal(decor, "TaikobashiFitting", new Color(0.06f, 0.05f, 0.05f), 0.4f, 0.5f);
            Material granite = Photo(decor, "TaikobashiAbutment", new Color(0.62f, 0.6f, 0.56f), TerrainSculpt.Photos.Concrete, new Color(0.5f, 0.54f, 0.42f),
                TerrainSculpt.Photos.Grass, 1.1f, 0.5f);
            float x0 = YashikiStage.BridgeMinX;
            float x1 = YashikiStage.BridgeMaxX;
            int steps = YashikiStage.BridgeSteps;
            float step = (x1 - x0) / steps;
            const float Half = 1.15f;
            const float Side = 1.21f;

            var boards = new TerrainSculpt.BoxBatch(1);
            for (int i = 0; i < steps; i++)
            {
                float cx = x0 + (i + 0.5f) * step;
                float top = YashikiStage.BridgeDeck(cx);
                boards.Add(new Vector3(cx, top - 0.2f, 0f), new Vector3(step + 0.004f, 0.4f, Half * 2f), 0, 0f, true);
            }
            boards.Place(decor, Stage, "TaikobashiBoards", new[] { plank });

            // 横の桁の化粧板（朱の弧。上の縁は踏み板より下）と、高欄の横木（笠木・平桁・地覆）。
            var curve = new ForestMeshes(2);
            foreach (float side in new[] { -1f, 1f })
            {
                float z = side * Side;
                Patch(curve, 0, 60, 2, (u, v) =>
                {
                    float x = Mathf.Lerp(x0 - 0.1f, x1 + 0.1f, u);
                    float deck = YashikiStage.BridgeDeck(Mathf.Clamp(x, x0, x1));
                    return new Vector3(x, Mathf.Lerp(deck - 0.78f, deck - 0.2f, v), z);
                }, new Vector3(0f, 0f, side));
                Patch(curve, 0, 60, 1, (u, v) =>
                {
                    float x = Mathf.Lerp(x0 - 0.1f, x1 + 0.1f, u);
                    float deck = YashikiStage.BridgeDeck(Mathf.Clamp(x, x0, x1));
                    return new Vector3(x, deck - 0.78f, z - side * Mathf.Lerp(0f, 0.12f, v));
                }, Vector3.down);
                foreach ((float height, float radius) in new[] { (0.02f, 0.065f), (0.52f, 0.04f), (0.95f, 0.055f) })
                {
                    var path = new List<Vector3>();
                    var radii = new List<float>();
                    for (float x = x0 + 0.15f; x <= x1 - 0.149f; x += 0.375f)
                    {
                        path.Add(new Vector3(x, YashikiStage.BridgeDeck(x) + height, z));
                        radii.Add(radius);
                    }
                    curve.Tube(0, path, radii, 8, true);
                }
            }
            curve.Place(Stage, "TaikobashiRails", root, shu, black);

            var posts = new TerrainSculpt.BoxBatch(2);
            Mesh giboshi = ProceduralMesh.Lathe(Stage, "Giboshi", new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.11f, 0f), new Vector2(0.11f, 0.05f), new Vector2(0.075f, 0.08f), new Vector2(0.075f, 0.14f),
                new Vector2(0.115f, 0.2f), new Vector2(0.135f, 0.28f), new Vector2(0.115f, 0.36f), new Vector2(0.06f, 0.43f), new Vector2(0.02f, 0.5f),
                new Vector2(0.001f, 0.54f),
            }, 14);
            foreach (float side in new[] { -1f, 1f })
            {
                float z = side * Side;
                int count = 11;
                for (int k = 0; k <= count; k++)
                {
                    float x = Mathf.Lerp(x0 + 0.15f, x1 - 0.15f, k / (float)count);
                    float deck = YashikiStage.BridgeDeck(x);
                    bool end = k == 0 || k == count;
                    float top = deck + (end ? 1.15f : 0.97f);
                    float size = end ? 0.2f : 0.1f;
                    posts.Add(new Vector3(x, (deck - 0.25f + top) * 0.5f, z), new Vector3(size, top - deck + 0.25f, size), 0);
                    if (end)
                    {
                        // 親柱の頭の金具の帯と擬宝珠。
                        posts.Add(new Vector3(x, top - 0.05f, z), new Vector3(size + 0.03f, 0.08f, size + 0.03f), 1);
                        ProceduralMesh.Place("Giboshi", root, giboshi, new Vector3(x, top, z), Quaternion.identity, Vector3.one, bronze);
                    }
                }
            }
            // 橋脚（池の中の丸柱 3 組）と、水面の上の貫。
            foreach (float x in new[] { -28.5f, -25f, -21.5f })
            {
                float deck = YashikiStage.BridgeDeck(x);
                foreach (float z in new[] { -0.85f, 0.85f })
                {
                    float bottom = YashikiStage.Pond - 5f;
                    float top = deck - 0.7f;
                    decor.Cylinder("TaikobashiPier", root, new Vector3(x, (bottom + top) * 0.5f, z), new Vector3(0.28f, (top - bottom) * 0.5f, 0.28f), shu);
                }
                posts.Add(new Vector3(x, YashikiStage.Pond + 0.32f, 0f), new Vector3(0.16f, 0.16f, 2.05f), 0);
                posts.Add(new Vector3(x, deck - 0.86f, 0f), new Vector3(0.16f, 0.16f, 2.05f), 0);
            }
            posts.Place(decor, Stage, "TaikobashiPosts", new[] { shu, black });
            // 岸の橋台（切石）。
            foreach (float x in new[] { YashikiStage.PondMinX + 0.25f, YashikiStage.PondMaxX - 0.25f })
            {
                decor.Box("TaikobashiAbutment", root, new Vector3(x, -0.75f, 0f), new Vector3(0.9f, 1.6f, 2.7f), granite);
            }
        }

        // ---- 訓練場 ----

        /// <summary>
        /// 右の訓練場: 奥の道場（石の基壇・板壁・武者窓・漆喰の帯・格子戸と扁額・切妻の本瓦葺きの屋根）、巻藁、木刀掛け、太鼓、幟、手桶。
        /// 木人は StageSceneBuilder の仕掛け（YashikiProps.CreateWoodenDummy）。
        /// </summary>
        private static void TrainingYard(StageDecor decor)
        {
            Transform root = Group(decor, "TrainingYard");
            Material board = Photo(decor, "DojoBoardWall", new Color(0.36f, 0.27f, 0.2f), TerrainSculpt.Photos.WeatheredPlanks, new Color(0.36f, 0.27f, 0.2f),
                TerrainSculpt.Photos.WeatheredPlanks, 0.8f, 0.55f);
            Material post = Wood(decor, "DojoPost", new Color(0.26f, 0.17f, 0.11f), 0.35f);
            Material bar = Wood(decor, "DojoMushaBar", new Color(0.2f, 0.14f, 0.1f), 0.3f);
            Material plaster = Wood(decor, "DojoPlaster", new Color(0.9f, 0.88f, 0.82f), 0.12f);
            Material dark = decor.Lit("DojoInterior", new Color(0.04f, 0.035f, 0.03f));
            Material glow = decor.Unlit("DojoLampGlow", new Color(1.2f, 0.78f, 0.46f));
            Material gold = Metal(decor, "DojoGold", new Color(0.86f, 0.66f, 0.3f), 0.8f, 0.65f);
            Material granite = Photo(decor, "DojoPlinth", new Color(0.6f, 0.58f, 0.54f), TerrainSculpt.Photos.Concrete, new Color(0.6f, 0.58f, 0.54f),
                TerrainSculpt.Photos.Concrete, 1f, 0.5f);
            const float X0 = 27.5f, X1 = 48.5f, Z0 = 6f, Z1 = 14f, FloorY = 0.6f, Top = 3.85f;
            const int Bays = 10;
            float bay = (X1 - X0) / Bays;
            decor.Box("DojoPlinth", root, new Vector3((X0 + X1) * 0.5f, FloorY * 0.5f - 0.1f, (Z0 + Z1) * 0.5f), new Vector3(X1 - X0 + 0.6f, FloorY + 0.2f, Z1 - Z0 + 0.6f), granite);
            var b = new TerrainSculpt.BoxBatch(7);
            const int Board = 0, Post = 1, Bar = 2, Plaster = 3, Dark = 4, Glow = 5, Gold = 6;
            // 中（暗い）。
            b.Add(new Vector3((X0 + X1) * 0.5f, (FloorY + Top) * 0.5f, (Z0 + Z1) * 0.5f + 0.2f), new Vector3(X1 - X0 - 0.3f, Top - FloorY, Z1 - Z0 - 0.3f), Dark);
            for (int i = 0; i <= Bays; i++)
            {
                float x = X0 + i * bay;
                b.Add(new Vector3(x, (FloorY + Top) * 0.5f, Z0), new Vector3(0.24f, Top - FloorY, 0.24f), Post);
            }
            for (int i = 0; i < Bays; i++)
            {
                float cx = X0 + (i + 0.5f) * bay;
                float w = bay - 0.24f;
                bool door = i == 4 || i == 5;
                if (door)
                {
                    // 格子戸（真ん中が少し開いて、中の明かりが漏れる）。
                    float open = i == 4 ? -0.35f : 0.35f;
                    b.Add(new Vector3(cx, (FloorY + 2.9f) * 0.5f, Z0 + 0.18f), new Vector3(w, 2.9f - FloorY, 0.05f), Glow);
                    for (int k = 0; k < 2; k++)
                    {
                        float dx = (k == 0 ? -0.25f : 0.25f) * w + (k == (i == 4 ? 1 : 0) ? open : 0f);
                        float pw = w * 0.5f;
                        b.Add(new Vector3(cx + dx, (FloorY + 2.9f) * 0.5f, Z0 + 0.05f - k * 0.05f), new Vector3(pw, 2.9f - FloorY, 0.04f), Dark);
                        for (float s = -pw * 0.5f + 0.05f; s < pw * 0.5f - 0.02f; s += 0.11f)
                        {
                            b.Add(new Vector3(cx + dx + s, (FloorY + 2.9f) * 0.5f, Z0 + 0.02f - k * 0.05f), new Vector3(0.04f, 2.9f - FloorY - 0.06f, 0.04f), Bar);
                        }
                        b.Add(new Vector3(cx + dx, 2.9f - 0.04f, Z0 + 0.02f - k * 0.05f), new Vector3(pw, 0.08f, 0.05f), Post);
                        b.Add(new Vector3(cx + dx, FloorY + 0.04f, Z0 + 0.02f - k * 0.05f), new Vector3(pw, 0.08f, 0.05f), Post);
                    }
                    b.Add(new Vector3(cx, 2.95f, Z0), new Vector3(w, 0.1f, 0.2f), Post);
                    b.Add(new Vector3(cx, 3.3f, Z0 + 0.06f), new Vector3(w, 0.7f, 0.08f), Plaster);
                    continue;
                }
                // 腰の板壁、武者窓（太い縦の格子の奥は暗い）、漆喰の帯。
                b.Add(new Vector3(cx, (FloorY + 2.15f) * 0.5f, Z0 + 0.04f), new Vector3(w, 2.15f - FloorY, 0.08f), Board);
                b.Add(new Vector3(cx, 2.15f, Z0 - 0.02f), new Vector3(w, 0.1f, 0.14f), Post);
                b.Add(new Vector3(cx, 2.6f, Z0 + 0.2f), new Vector3(w, 0.8f, 0.04f), Dark);
                for (float s = -w * 0.5f + 0.1f; s < w * 0.5f - 0.05f; s += 0.17f)
                {
                    b.Add(new Vector3(cx + s, 2.6f, Z0), new Vector3(0.085f, 0.8f, 0.085f), Bar);
                }
                b.Add(new Vector3(cx, 3.05f, Z0 - 0.02f), new Vector3(w, 0.1f, 0.14f), Post);
                b.Add(new Vector3(cx, (3.1f + Top) * 0.5f, Z0 + 0.06f), new Vector3(w, Top - 3.1f, 0.08f), Plaster);
            }
            // 扁額（入口の上。黒い板に金の縁）と、桁。
            float doorX = X0 + 5f * bay;
            b.Add(new Vector3(doorX, 3.32f, Z0 - 0.08f), new Vector3(1.7f, 0.56f, 0.06f), Gold);
            b.Add(new Vector3(doorX, 3.32f, Z0 - 0.12f), new Vector3(1.58f, 0.44f, 0.04f), Dark);
            b.Add(new Vector3((X0 + X1) * 0.5f, Top + 0.12f, Z0), new Vector3(X1 - X0 + 0.6f, 0.26f, 0.3f), Post);
            // 横の壁（漆喰と腰板）。
            foreach (float x in new[] { X0, X1 })
            {
                b.Add(new Vector3(x, (FloorY + 1.6f) * 0.5f, (Z0 + Z1) * 0.5f), new Vector3(0.12f, 1.6f - FloorY, Z1 - Z0), Board);
                b.Add(new Vector3(x, (1.6f + Top) * 0.5f, (Z0 + Z1) * 0.5f), new Vector3(0.1f, Top - 1.6f, Z1 - Z0), Plaster);
                b.Add(new Vector3(x, (FloorY + Top) * 0.5f, Z1), new Vector3(0.24f, Top - FloorY, 0.24f), Post);
            }
            // 入口の踏み石。
            b.Add(new Vector3(doorX, 0.18f, Z0 - 0.7f), new Vector3(1.6f, 0.36f, 0.8f), Plaster);
            b.Place(decor, Stage, "Dojo", new[] { board, post, bar, plaster, dark, glow, gold });
            GableRoof(decor, root, "DojoRoof", X0 - 1.1f, X1 + 1.1f, Z0 - 1.6f, Z1 + 1.6f, Top + 0.05f, 3.4f);

            YardProps(decor, root, post, gold);
        }

        // 切妻の本瓦葺きの屋根（棟は x に沿う）。x0〜x1・z0〜z1 は軒の外まで、eave は軒先の高さ、rise は棟までの高さ。
        private static void GableRoof(StageDecor decor, Transform parent, string name, float x0, float x1, float z0, float z1, float eave, float rise)
        {
            Material tile = Metal(decor, "YashikiKawara", new Color(0.2f, 0.21f, 0.24f), 0.2f, 0.45f);
            Material row = Metal(decor, "YashikiKawaraRow", new Color(0.28f, 0.29f, 0.32f), 0.3f, 0.6f);
            Material hafu = Wood(decor, "YashikiHafu", new Color(0.26f, 0.17f, 0.11f), 0.4f);
            Material plaster = Wood(decor, "DojoPlaster", new Color(0.9f, 0.88f, 0.82f), 0.12f);
            float half = (z1 - z0) * 0.5f;
            float ridgeZ = (z0 + z1) * 0.5f;
            float Height(float d) => eave + rise * Mathf.Pow(Mathf.Clamp01(d / half), 1.15f);
            var roof = new ForestMeshes(4);
            Patch(roof, 0, 40, 12, (u, v) => new Vector3(Mathf.Lerp(x0, x1, u), Height(v * half), z0 + v * half), new Vector3(0f, 1f, -1f));
            Patch(roof, 0, 40, 12, (u, v) => new Vector3(Mathf.Lerp(x0, x1, u), Height(v * half), z1 - v * half), new Vector3(0f, 1f, 1f));
            // 軒裏（化粧の野地）。
            Patch(roof, 2, 20, 2, (u, v) => new Vector3(Mathf.Lerp(x0, x1, u), Mathf.Lerp(eave - 0.25f, eave + 0.1f, v), Mathf.Lerp(z0, z0 + 1.6f, v)), Vector3.down);
            // 妻（漆喰の三角）と、破風板。
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side < 0f ? x0 + 1.05f : x1 - 1.05f;
                Patch(roof, 3, 20, 4, (u, v) =>
                {
                    float z = Mathf.Lerp(z0 + 1.6f, z1 - 1.6f, u);
                    float top = Height(Mathf.Min(z - z0, z1 - z)) - 0.25f;
                    return new Vector3(x, Mathf.Lerp(eave - 0.2f, top, v), z);
                }, new Vector3(side, 0f, 0f));
                float xb = side < 0f ? x0 - 0.02f : x1 + 0.02f;
                Patch(roof, 2, 24, 1, (u, v) =>
                {
                    float z = Mathf.Lerp(z0, z1, u);
                    float top = Height(Mathf.Min(z - z0, z1 - z));
                    return new Vector3(xb, Mathf.Lerp(top - 0.4f, top + 0.04f, v), z);
                }, new Vector3(side, 0f, 0f));
            }
            // 瓦の列（丸瓦）と、棟・鬼瓦。
            for (float x = x0 + 0.17f; x < x1 - 0.1f; x += 0.34f)
            {
                TileRow(roof, 1, d => new Vector3(x, Height(d), z0 + d), half);
            }
            var ridgePath = new List<Vector3> { new Vector3(x0 - 0.1f, eave + rise + 0.55f, ridgeZ), new Vector3(x1 + 0.1f, eave + rise + 0.55f, ridgeZ) };
            roof.Tube(1, ridgePath, new List<float> { 0.17f, 0.17f }, 10, true);
            roof.Place(Stage, name, parent, tile, row, hafu, plaster);
            var ridge = new TerrainSculpt.BoxBatch(1);
            ridge.Add(new Vector3((x0 + x1) * 0.5f, eave + rise + 0.25f, ridgeZ), new Vector3(x1 - x0, 0.5f, 0.6f), 0, 0f, true);
            foreach (float x in new[] { x0 + 0.1f, x1 - 0.1f })
            {
                ridge.Add(new Vector3(x, eave + rise + 0.55f, ridgeZ), new Vector3(0.32f, 1.05f, 0.85f), 0, 0f, true);
            }
            ridge.Place(decor, Stage, name + "Ridge", new[] { row });
        }

        // 瓦の列（丸瓦の筒）。at(d) は軒先から d の所の屋根の面の点、length は列の長さ。軒先の少し外から始める（軒丸瓦の口）。
        private static void TileRow(ForestMeshes mesh, int submesh, Func<float, Vector3> at, float length)
        {
            if (length < 0.25f)
            {
                return;
            }
            int n = Mathf.Max(2, Mathf.CeilToInt(length / 0.55f));
            var path = new List<Vector3>(n + 2);
            var radii = new List<float>(n + 2);
            for (int k = 0; k <= n; k++)
            {
                float d = length * k / n;
                Vector3 p = at(d);
                // 面の傾きに合わせて、筒が半分ほど面の上に出るように持ち上げる。
                Vector3 q = at(Mathf.Min(length, d + 0.1f)) - at(Mathf.Max(0f, d - 0.1f));
                float slope = q.y / Mathf.Max(1e-3f, new Vector2(q.x, q.z).magnitude);
                p.y += 0.05f * Mathf.Sqrt(1f + slope * slope);
                if (k == 0)
                {
                    Vector3 outward = new Vector3(q.x, 0f, q.z).normalized;
                    p -= outward * 0.06f;
                }
                path.Add(p);
                radii.Add(0.075f);
            }
            mesh.Tube(submesh, path, radii, 6, true);
        }

        // 訓練場の小物: 巻藁 2 つ・木刀掛け・太鼓・幟 2 本・手桶。
        private static void YardProps(StageDecor decor, Transform root, Material post, Material gold)
        {
            Material straw = Wood(decor, "Makiwara", new Color(0.74f, 0.62f, 0.36f), 0.05f);
            Material rope = Wood(decor, "MakiwaraRope", new Color(0.16f, 0.11f, 0.07f), 0.1f);
            Material bokken = Wood(decor, "Bokken", new Color(0.52f, 0.36f, 0.2f), 0.55f);
            Material hide = Wood(decor, "TaikoSkin", new Color(0.86f, 0.8f, 0.66f), 0.2f);
            Material lacquer = Wood(decor, "TaikoBody", new Color(0.36f, 0.08f, 0.05f), 0.65f);
            Material indigo = decor.Lit("NoboriIndigo", new Color(0.1f, 0.14f, 0.3f));
            Material white = decor.Lit("NoboriWhite", new Color(0.92f, 0.9f, 0.84f));
            Material black = Metal(decor, "NoboriPole", new Color(0.05f, 0.04f, 0.04f), 0.2f, 0.6f);
            // 巻藁（杭に藁を巻いて縄で締める）。
            Mesh bundle = ProceduralMesh.Lathe(Stage, "MakiwaraBundle", new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.15f, 0.02f), new Vector2(0.18f, 0.12f), new Vector2(0.18f, 0.78f), new Vector2(0.15f, 0.9f),
                new Vector2(0.001f, 0.92f),
            }, 14);
            foreach (Vector3 at in new[] { new Vector3(25.6f, 0f, 3.4f), new Vector3(49.1f, 0f, 3.6f) })
            {
                decor.Box("MakiwaraPost", root, at + new Vector3(0f, 0.6f, 0f), new Vector3(0.12f, 1.2f, 0.12f), post);
                ProceduralMesh.Place("MakiwaraStraw", root, bundle, at + new Vector3(0f, 0.55f, 0f), Quaternion.identity, Vector3.one, straw);
                foreach (float y in new[] { 0.72f, 1.05f, 1.32f })
                {
                    decor.Cylinder("MakiwaraBand", root, at + new Vector3(0f, y, 0f), new Vector3(0.38f, 0.02f, 0.38f), rope);
                }
            }
            // 木刀掛け（道場の壁の前。横木に木刀を 5 本）。
            var rack = new GameObject("BokkenRack").transform;
            rack.SetParent(root, false);
            rack.position = new Vector3(32.2f, 0.6f, 5.55f);
            decor.Box("RackFrame", rack, new Vector3(0f, 1.25f, 0f), new Vector3(1.5f, 0.08f, 0.1f), post);
            decor.Box("RackFrame", rack, new Vector3(0f, 0.12f, 0.15f), new Vector3(1.5f, 0.08f, 0.3f), post);
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                decor.Box("RackLeg", rack, new Vector3(x, 0.65f, 0.05f), new Vector3(0.08f, 1.3f, 0.08f), post);
            }
            for (int i = 0; i < 5; i++)
            {
                GameObject sword = decor.Box("Bokken", rack, new Vector3(-0.5f + i * 0.25f, 0.72f, -0.02f), new Vector3(0.05f, 1.05f, 0.035f), bokken);
                sword.transform.localRotation = Quaternion.Euler(0f, 0f, -4f + i * 2f);
            }
            // 太鼓（軒下の台の上。皮が手前を向く）。
            var taiko = new GameObject("Taiko").transform;
            taiko.SetParent(root, false);
            taiko.position = new Vector3(45.8f, 0.6f, 5.2f);
            Mesh drum = ProceduralMesh.Lathe(Stage, "TaikoBarrel", new[]
            {
                new Vector2(0.001f, -0.32f), new Vector2(0.4f, -0.32f), new Vector2(0.46f, -0.15f), new Vector2(0.48f, 0f), new Vector2(0.46f, 0.15f),
                new Vector2(0.4f, 0.32f), new Vector2(0.001f, 0.32f),
            }, 20);
            ProceduralMesh.Place("TaikoBarrel", taiko, drum, new Vector3(0f, 1.05f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, lacquer);
            decor.Cylinder("TaikoSkin", taiko, new Vector3(0f, 1.05f, -0.33f), new Vector3(0.82f, 0.01f, 0.82f), hide).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            foreach (float x in new[] { -0.36f, 0.36f })
            {
                GameObject leg = decor.Box("TaikoStand", taiko, new Vector3(x, 0.4f, 0f), new Vector3(0.08f, 0.85f, 0.08f), post);
                leg.transform.localRotation = Quaternion.Euler(0f, 0f, x > 0f ? -12f : 12f);
            }
            foreach (float x in new[] { -0.12f, 0.12f })
            {
                GameObject stick = decor.Cylinder("Bachi", taiko, new Vector3(x, 1.0f, -0.45f), new Vector3(0.04f, 0.22f, 0.04f), bokken);
                stick.transform.localRotation = Quaternion.Euler(70f, x * 80f, 0f);
            }
            // 幟（黒い竿に藍の布、白い帯）。
            foreach (Vector3 at in new[] { new Vector3(24.8f, 0f, 2.9f), new Vector3(49.5f, 0f, 2.9f) })
            {
                decor.Cylinder("NoboriPole", root, at + new Vector3(0f, 3.2f, 0f), new Vector3(0.08f, 3.2f, 0.08f), black);
                decor.Cylinder("NoboriArm", root, at + new Vector3(0.38f, 6.1f, 0f), new Vector3(0.04f, 0.4f, 0.04f), black).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                decor.Quad("NoboriCloth", root, at + new Vector3(0.4f, 4.1f, -0.06f), new Vector2(0.72f, 4f), indigo);
                decor.Quad("NoboriBand", root, at + new Vector3(0.4f, 5.6f, -0.07f), new Vector2(0.72f, 0.3f), white);
                decor.Quad("NoboriMark", root, at + new Vector3(0.4f, 4.4f, -0.07f), new Vector2(0.3f, 0.3f), white).transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            // 手桶（入口の脇）。
            Mesh pail = ProceduralMesh.Lathe(Stage, "Teoke", new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.17f, 0f), new Vector2(0.2f, 0.32f), new Vector2(0.18f, 0.32f), new Vector2(0.15f, 0.04f),
                new Vector2(0.001f, 0.04f),
            }, 14);
            ProceduralMesh.Place("Teoke", root, pail, new Vector3(36.6f, 0f, 5.1f), Quaternion.identity, Vector3.one, bokken);
            decor.Box("TeokeHandle", root, new Vector3(36.6f, 0.45f, 5.1f), new Vector3(0.04f, 0.26f, 0.04f), post);
        }

        // ---- 遠景 ----

        // 夕焼けの山並み、敷地の奥の芝、築地塀、奥の木立と土手の木立、五重塔。
        private static void Distance(StageDecor decor)
        {
            Material mountain = TerrainSculpt.GroundMaterial(decor, "DuskMountain", new Color(0.34f, 0.26f, 0.3f), TerrainSculpt.Photos.Rock,
                new Color(0.46f, 0.32f, 0.3f), TerrainSculpt.Photos.Grass, 0.05f);
            TerrainSculpt.Place(decor, Stage, "FarMountains", new TerrainSculpt.Field(-360f, 360f, 90f, 280f, 5f, (x, z) =>
            {
                float rise = TerrainSculpt.Smooth(90f, 170f, z);
                return -8f + (Mathf.Pow(TerrainSculpt.Ridged(x * 0.009f, z * 0.009f, 41, 4), 1.3f) * 60f + TerrainSculpt.Fbm(x * 0.03f, z * 0.03f, 42, 3) * 6f) * rise;
            }), mountain);
            Material lawn = TerrainSculpt.GroundMaterial(decor, "YashikiLawn", new Color(0.24f, 0.3f, 0.16f), TerrainSculpt.Photos.Grass,
                new Color(0.36f, 0.3f, 0.18f), TerrainSculpt.Photos.Soil, 0.15f);
            TerrainSculpt.Place(decor, Stage, "BackLawn", new TerrainSculpt.Field(-Edge, Edge, Back, Far, 2f, SiteHeight), lawn);

            // 築地塀（白い漆喰に 5 本の筋と瓦の笠）。
            Material plaster = decor.Lit("TsuijiPlaster", new Color(0.86f, 0.82f, 0.72f));
            Material line = decor.Lit("TsuijiLine", new Color(0.72f, 0.66f, 0.56f));
            Material capTile = decor.Lit("TsuijiTile", new Color(0.2f, 0.21f, 0.24f));
            var wall = new TerrainSculpt.BoxBatch(3);
            const float WallZ = 30f;
            wall.Add(new Vector3(0f, 1.0f, WallZ), new Vector3(Edge * 2f, 2.8f, 0.9f), 0, 0f, true);
            for (int i = 0; i < 5; i++)
            {
                wall.Add(new Vector3(0f, 1.2f + i * 0.22f, WallZ - 0.46f), new Vector3(Edge * 2f, 0.05f, 0.04f), 1);
            }
            wall.Add(new Vector3(0f, 2.5f, WallZ), new Vector3(Edge * 2f, 0.22f, 1.5f), 2, 0f, true);
            wall.Add(new Vector3(0f, 2.68f, WallZ), new Vector3(Edge * 2f, 0.16f, 0.5f), 2);
            NoShadow(wall.Place(decor, Stage, "TsuijiWall", new[] { plaster, line, capTile }));

            // 木立（紅葉と、暗く沈んだ杉）: 塀の奥と、堀の外の土手。葉は庭の木と同じ写真の葉の板（遠いので板を大きく、数を少なく）。
            Material farMaple = ForestFoliage.Material(decor, "YashikiFarMaple", new Color(1f, 0.92f, 0.86f), 0.75f, 0.04f);
            Material farCedar = ForestFoliage.Material(decor, "YashikiFarCedar", new Color(0.34f, 0.44f, 0.32f), 0.25f, 0.02f);
            Material farBark = decor.Lit("YashikiFarBark", new Color(0.2f, 0.15f, 0.12f));
            var trunks = new ForestMeshes(1);
            var maples = new List<Blob>();
            var cedars = new List<Blob>();
            void Plant(float x, float y, float z)
            {
                float s = decor.Range(0.85f, 1.35f);
                var at = new Vector3(x, y - 0.3f, z);
                if (decor.Random.NextDouble() < 0.45)
                {
                    // 紅葉: 低く分かれる幹と、横に広い丸い樹冠。
                    trunks.Tube(0, new List<Vector3> { at, at + new Vector3(0.2f, 3f * s, 0f), at + new Vector3(-0.2f, 5.5f * s, 0.2f) },
                        new List<float> { 0.42f * s, 0.3f * s, 0.12f * s }, 6, true);
                    maples.Add(new Blob(at + Vector3.up * 6.2f * s, new Vector3(4.2f, 2.6f, 3.6f) * s, 0, 0, 1));
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * 2.09f + decor.Range(-0.4f, 0.4f);
                        maples.Add(new Blob(at + new Vector3(Mathf.Cos(a) * 3f, decor.Range(4.6f, 7.4f), Mathf.Sin(a) * 2.4f) * s,
                            new Vector3(2.4f, 1.7f, 2.1f) * s, 0, 1, 1, 2));
                    }
                }
                else
                {
                    // 杉: まっすぐな幹と、上ほど細い円錐の樹冠。
                    float height = 15f * s;
                    trunks.Tube(0, new List<Vector3> { at, at + Vector3.up * height }, new List<float> { 0.4f * s, 0.08f * s }, 6, true);
                    for (int k = 0; k < 6; k++)
                    {
                        float t = k / 5f;
                        float r = Mathf.Lerp(2.7f, 0.6f, t) * s;
                        cedars.Add(new Blob(at + Vector3.up * Mathf.Lerp(4f, 14.2f, t) * s, new Vector3(r, 1.5f * s, r * 0.9f), 3));
                    }
                }
            }
            for (float x = -Edge + 3f; x < Edge - 2f; x += decor.Range(6f, 9f))
            {
                float z = decor.Range(36f, 70f);
                Plant(x, SiteHeight(x, z), z);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                for (float ax = MoatOuter + 16f; ax < 170f; ax += decor.Range(8f, 13f))
                {
                    for (int k = 0; k < 3; k++)
                    {
                        float z = decor.Range(Front + 4f, 95f);
                        float x = side * (ax + decor.Range(-2f, 2f));
                        Plant(x, BankHeight(x, z), z);
                    }
                }
            }
            Transform woods = Group(decor, "FarWoods");
            NoShadow(trunks.Place(Stage, "FarTrunks", woods, farBark));
            ForestFoliage.Crown(decor, Stage, "FarMapleLeaves", woods, Vector3.zero, maples, 1.1f, 1.7f, farMaple, false);
            ForestFoliage.Crown(decor, Stage, "FarCedarLeaves", woods, Vector3.zero, cedars, 2.2f, 1.3f, farCedar, false);

            // 五重塔（左の奥の土手の上。屋根の軒は反り上がる）。
            Material pagoda = decor.Lit("PagodaWood", new Color(0.3f, 0.12f, 0.08f));
            Material pagodaRoof = decor.Lit("PagodaRoof", new Color(0.12f, 0.11f, 0.12f));
            Material sorin = Metal(decor, "PagodaSorin", new Color(0.36f, 0.3f, 0.18f), 0.7f, 0.5f);
            var root = Group(decor, "Pagoda");
            root.position = new Vector3(-96f, BankHeight(-96f, 72f), 72f);
            for (int i = 0; i < 5; i++)
            {
                float y = 2.5f + i * 5f;
                float w = 8.5f - i * 1.0f;
                decor.Box("Story", root, new Vector3(0f, y, 0f), new Vector3(w * 0.62f, 4.2f, w * 0.62f), pagoda);
                decor.Box("Eave", root, new Vector3(0f, y + 2.3f, 0f), new Vector3(w * 1.2f, 0.45f, w * 1.2f), pagodaRoof);
                decor.Box("EaveTop", root, new Vector3(0f, y + 2.65f, 0f), new Vector3(w * 0.85f, 0.4f, w * 0.85f), pagodaRoof);
            }
            decor.Cylinder("Sorin", root, new Vector3(0f, 30.5f, 0f), new Vector3(0.36f, 4.5f, 0.36f), sorin);
            for (int i = 0; i < 9; i++)
            {
                decor.Cylinder("SorinRing", root, new Vector3(0f, 28f + i * 0.6f, 0f), new Vector3(1.1f - i * 0.05f, 0.05f, 1.1f - i * 0.05f), sorin);
            }
        }
    }
}
