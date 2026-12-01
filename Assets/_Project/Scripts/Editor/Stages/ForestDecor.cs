using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 秋の森（ForestStage）の飾り。見た目だけ（当たりはない）。紅葉の木々（Kenney の Nature Kit の秋の木。CC0）を奥へ何列も、
    /// 遊ぶ面の幹と枝の上に大きな樹冠、地面の落ち葉と茸と切り株と倒木、奥へ続く川面、崖から落ちる滝（流れる水の筋としぶきと霧）、
    /// 夕日に染まる遠くの山（雑音の高さの網）、舞い散る落ち葉。舞い落ちる大きな落ち葉の足場の葉の形（Leaf）もここ。
    /// </summary>
    internal static class ForestDecor
    {
        private const string Stage = "Forest";
        private const string Nature = "Kenney/Nature";

        public static void Decorate(StageDecor decor)
        {
            Canopies(decor);
            Woods(decor);
            Ground(decor);
            River(decor);
            Waterfall(decor);
            Mountains(decor);
            FallingLeaves(decor);
        }

        private static readonly Color[] AutumnTints =
        {
            new Color(1f, 0.82f, 0.7f), new Color(1f, 0.7f, 0.55f), new Color(1f, 0.9f, 0.62f), new Color(0.95f, 0.76f, 0.62f),
        };

        // 遊ぶ面の木（栗・紅葉・白樺）の樹冠: 幹の奥に大きな秋の木を置き、幹の上と枝の先を葉の塊で包む。葉の塊は、奥の Kenney の木と
        // 同じ低ポリの面のある形（でこぼこにゆがめた 80 面の球。面ごとに陰が付く）。なめらかな球は風船に見えた（2026-11-30）。
        private static void Canopies(StageDecor decor)
        {
            Material[] leaves =
            {
                decor.Lit("ForestLeafRed", new Color(0.72f, 0.14f, 0.08f)), decor.Lit("ForestLeafOrange", new Color(0.88f, 0.4f, 0.1f)),
                decor.Lit("ForestLeafYellow", new Color(0.9f, 0.68f, 0.16f)), decor.Lit("ForestLeafBrown", new Color(0.5f, 0.28f, 0.12f)),
            };
            int crowns = 0;
            void Crown(Vector3 center, float radius, int clusters, int palette)
            {
                FacetedCrown(decor, $"Crown{crowns++}", center, radius, clusters, palette, leaves);
            }
            // 栗の大木（茶と黄色）、紅葉（赤と橙）、白樺（黄色）。
            Crown(new Vector3(-39f, 20.5f, 0f), 7.5f, 22, 2);
            Crown(new Vector3(-15f, 22f, 0f), 7f, 20, 0);
            Crown(new Vector3(19f, 23.5f, 0f), 5.5f, 15, 2);
            ThirdPartyProps.PlaceMtl(decor, Nature, "tree_fat_fall", new Vector3(-39f, 4f, 6f), 0f, 9f, AutumnTints[0], decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "tree_detailed_fall", new Vector3(-15f, 0f, 6f), 30f, 10f, AutumnTints[1], decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "tree_tall_fall", new Vector3(19f, 0f, 6f), 0f, 9f, AutumnTints[2], decor.Folder);
            // 白樺の幹の白と黒の模様（幹の正面に張る）。
            Material birch = decor.Lit("BirchBark", new Color(0.9f, 0.88f, 0.84f));
            Material birchMark = decor.Lit("BirchMark", new Color(0.12f, 0.1f, 0.1f));
            decor.Box("BirchFace", new Vector3(18.5f, 11f, -2.04f), new Vector3(0.92f, 22f, 0.02f), birch);
            for (float y = 1f; y < 21.5f; y += decor.Range(0.9f, 1.8f))
            {
                decor.Box("BirchMark", new Vector3(18.5f + decor.Range(-0.2f, 0.2f), y, -2.06f), new Vector3(decor.Range(0.25f, 0.6f), 0.08f, 0.02f), birchMark);
            }
            // 栗のいがぐりの実（枝の下にたくさん。落ちてくるのは危険のギミック）。
            Material bur = decor.Lit("ChestnutBurStatic", new Color(0.55f, 0.6f, 0.22f));
            for (int i = 0; i < 18; i++)
            {
                var p = new Vector3(decor.Range(-46f, -32f), decor.Range(13.6f, 17.5f), decor.Range(1f, 4f));
                decor.Sphere("Bur", p, Vector3.one * decor.Range(0.35f, 0.5f), bur);
            }
        }

        /// <summary>
        /// 低ポリの樹冠（でこぼこにゆがめた正二十面体を 1 回細かくした 80 面の塊を、少しずつ重ねる。面ごとの法線で角ばった陰）。
        /// 葉の色ごとに網の部分を分けて 1 つの網にまとめる。
        /// </summary>
        private static void FacetedCrown(StageDecor decor, string name, Vector3 center, float radius, int clusters, int palette, Material[] leaves)
        {
            (List<Vector3> unit, List<int> faces) = Icosphere();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>[leaves.Length];
            for (int i = 0; i < triangles.Length; i++)
            {
                triangles[i] = new List<int>();
            }
            for (int c = 0; c < clusters; c++)
            {
                // 大きな塊を上と真ん中に、小さな塊を下の縁と外側に（葉の重なりが下へ垂れる形）。
                float t = c / (float)Mathf.Max(1, clusters - 1);
                float size = Mathf.Lerp(radius * 0.85f, radius * 0.42f, t) * decor.Range(0.85f, 1.1f);
                float spread = Mathf.Lerp(0.55f, 1f, t);
                Vector3 p = center + new Vector3(decor.Range(-radius, radius) * spread, decor.Range(-radius * 0.5f, radius * 0.5f) * spread - t * radius * 0.15f,
                    decor.Range(2.6f, 5.5f));
                var scale = new Vector3(size * 0.65f, size * 0.48f, size * 0.55f);
                Quaternion rotation = Quaternion.Euler(decor.Range(-12f, 12f), decor.Range(0f, 360f), decor.Range(-12f, 12f));
                int material = (palette + decor.Random.Next(2)) % leaves.Length;
                var jitter = new float[unit.Count];
                for (int v = 0; v < jitter.Length; v++)
                {
                    jitter[v] = decor.Range(0.82f, 1.16f);
                }
                for (int f = 0; f < faces.Count; f += 3)
                {
                    Vector3 Corner(int k) => p + rotation * Vector3.Scale(unit[faces[f + k]] * jitter[faces[f + k]], scale);
                    Vector3 a = Corner(0), b = Corner(1), d = Corner(2);
                    Vector3 normal = Vector3.Cross(b - a, d - a).normalized;
                    if (Vector3.Dot(normal, (a + b + d) / 3f - p) < 0f)
                    {
                        (b, d) = (d, b);
                        normal = -normal;
                    }
                    int start = vertices.Count;
                    vertices.Add(a);
                    vertices.Add(b);
                    vertices.Add(d);
                    normals.Add(normal);
                    normals.Add(normal);
                    normals.Add(normal);
                    triangles[material].Add(start);
                    triangles[material].Add(start + 1);
                    triangles[material].Add(start + 2);
                }
            }
            Mesh mesh = TerrainSculpt.LoadOrCreateMesh(Stage, name);
            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++)
            {
                mesh.SetTriangles(triangles[i], i);
            }
            mesh.RecalculateBounds();
            UnityEditor.EditorUtility.SetDirty(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(decor.Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = leaves;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>正二十面体を 1 回細かくした単位球（頂点 42・三角 80）。</summary>
        private static (List<Vector3>, List<int>) Icosphere()
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var vertices = new List<Vector3>
            {
                new Vector3(-1f, g, 0f), new Vector3(1f, g, 0f), new Vector3(-1f, -g, 0f), new Vector3(1f, -g, 0f),
                new Vector3(0f, -1f, g), new Vector3(0f, 1f, g), new Vector3(0f, -1f, -g), new Vector3(0f, 1f, -g),
                new Vector3(g, 0f, -1f), new Vector3(g, 0f, 1f), new Vector3(-g, 0f, -1f), new Vector3(-g, 0f, 1f),
            };
            for (int i = 0; i < vertices.Count; i++)
            {
                vertices[i] = vertices[i].normalized;
            }
            int[] baseFaces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var midpoints = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (!midpoints.TryGetValue(key, out int index))
                {
                    index = vertices.Count;
                    vertices.Add(((vertices[a] + vertices[b]) * 0.5f).normalized);
                    midpoints.Add(key, index);
                }
                return index;
            }
            var faces = new List<int>();
            for (int f = 0; f < baseFaces.Length; f += 3)
            {
                int a = baseFaces[f], b = baseFaces[f + 1], c = baseFaces[f + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                faces.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            return (vertices, faces);
        }

        // 奥の森: 秋の木を 4 列（奥ほど大きく、霧に溶ける）。足もとに茂み。
        private static void Woods(StageDecor decor)
        {
            string[] trees = { "tree_oak_fall", "tree_fat_fall", "tree_default_fall", "tree_detailed_fall", "tree_tall_fall", "tree_thin_fall", "tree_simple_fall",
                "tree_small_fall", "tree_plateau_fall", "tree_cone_fall" };
            for (int row = 0; row < 4; row++)
            {
                float z = 12f + row * 14f;
                float baseY = row == 0 ? 0f : -2f;
                for (float x = -110f; x < 110f; x += decor.Range(5f, 9f) + row * 2f)
                {
                    if (Mathf.Abs(x) < 14f)
                    {
                        // 川の上と川岸の岩は空ける（奥へ流れる川面が見えるように。どの列も。木が川の中に立っていた）。
                        continue;
                    }
                    string model = trees[decor.Random.Next(trees.Length)];
                    float scale = decor.Range(7f, 11f) * (1f + row * 0.25f);
                    ThirdPartyProps.PlaceMtl(decor, Nature, model, new Vector3(x + decor.Range(-1.5f, 1.5f), baseY, z + decor.Range(-3f, 3f)), decor.Range(0f, 360f), scale,
                        AutumnTints[decor.Random.Next(AutumnTints.Length)], decor.Folder);
                    if (row < 2 && decor.Random.NextDouble() < 0.6)
                    {
                        ThirdPartyProps.PlaceMtl(decor, Nature, decor.Random.NextDouble() < 0.5 ? "plant_bushLarge" : "plant_bushDetailed",
                            new Vector3(x + decor.Range(-2f, 2f), baseY, z - 4f), decor.Range(0f, 360f), decor.Range(3f, 5f), AutumnTints[decor.Random.Next(AutumnTints.Length)],
                            decor.Folder);
                    }
                }
            }
            // 奥の地面（落ち葉の色）。
            Material floor = TerrainSculpt.GroundMaterial(decor, "ForestFloor", new Color(0.4f, 0.28f, 0.17f), TerrainSculpt.Photos.Soil,
                new Color(0.72f, 0.42f, 0.18f), TerrainSculpt.Photos.Soil, 0.2f);
            TerrainSculpt.Place(decor, Stage, "ForestFloor", new TerrainSculpt.Field(-200f, 200f, 4f, 90f, 3f, (x, z) =>
            {
                // 真ん中は川（奥へ続く川面の下）。両岸は少し起伏のある落ち葉の地面。
                float edge = TerrainSculpt.Smooth(10f, 16f, Mathf.Abs(x));
                return Mathf.Lerp(-3.2f, -0.2f, edge) + TerrainSculpt.Fbm(x * 0.08f, z * 0.08f, 31, 3) * 1.2f * edge;
            }), floor);
        }

        // 地面の飾り: 落ち葉（色とりどりの薄い葉）、茸、切り株、倒木、草。遊ぶ面の地形の上の奥寄り（z 0.5〜2）。
        private static void Ground(StageDecor decor)
        {
            Material[] leafColors =
            {
                decor.Lit("LitterRed", new Color(0.7f, 0.15f, 0.08f)), decor.Lit("LitterOrange", new Color(0.86f, 0.42f, 0.12f)),
                decor.Lit("LitterYellow", new Color(0.88f, 0.66f, 0.18f)), decor.Lit("LitterBrown", new Color(0.46f, 0.26f, 0.12f)),
            };
            var b = new TerrainSculpt.BoxBatch(leafColors.Length);
            (float MinX, float MaxX, float Top)[] grounds = { (-50f, -30f, 4f), (-30f, -22f, 2f), (-22f, -10f, 0f), (10f, 31f, 0f), (31f, 40f, 0f), (31f, 50f, 16f) };
            foreach (var g in grounds)
            {
                for (float x = g.MinX + 0.3f; x < g.MaxX - 0.3f; x += decor.Range(0.25f, 0.55f))
                {
                    var p = new Vector3(x, g.Top + decor.Range(0.004f, 0.02f), decor.Range(-1.9f, 1.9f));
                    b.Add(p, new Vector3(decor.Range(0.25f, 0.45f), 0.008f, decor.Range(0.2f, 0.35f)), decor.Random.Next(leafColors.Length), decor.Range(0f, 360f));
                }
            }
            GameObject litter = b.Place(decor, Stage, "LeafLitter", leafColors);
            litter.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Color tint = new Color(1f, 0.92f, 0.82f);
            ThirdPartyProps.PlaceMtl(decor, Nature, "mushroom_redGroup", new Vector3(-47f, 4f, 1.4f), 20f, 2.4f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "mushroom_tanGroup", new Vector3(-33f, 4f, 1.6f), 70f, 2.2f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "mushroom_red", new Vector3(-13f, 0f, 1.6f), 0f, 2f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "mushroom_tanGroup", new Vector3(24f, 0f, 1.5f), 140f, 2.4f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "stump_old", new Vector3(-44f, 4f, 2.6f), 30f, 3f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "stump_round", new Vector3(14f, 0f, 2.8f), 0f, 3f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "log_large", new Vector3(26f, 0f, 3.2f), 10f, 3.4f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "log_stack", new Vector3(-27f, 2f, 3.4f), 0f, 2.6f, tint, decor.Folder);
            foreach (float x in new[] { -48f, -36f, -20f, 12f, 23f, 37f })
            {
                ThirdPartyProps.PlaceMtl(decor, Nature, "grass_large", new Vector3(x, x < -30f ? 4f : x < -22f ? 2f : 0f, 1.8f), decor.Range(0f, 360f), 2.4f, tint, decor.Folder);
            }
            // 倒木のトンネルの丸太（中が空洞の木の皮）。
            Material bark = decor.Lit("HollowLogBark", new Color(0.36f, 0.24f, 0.14f));
            Material inner = decor.Lit("HollowLogInner", new Color(0.62f, 0.44f, 0.28f));
            GameObject log = ProceduralMesh.Place("HollowLogShell", decor.Root, ProceduralMesh.Lathe(Stage, "HollowLogShell",
                new[] { new Vector2(1.9f, -3.5f), new Vector2(2.05f, -3.3f), new Vector2(2.05f, 3.3f), new Vector2(1.9f, 3.5f), new Vector2(1.75f, 3.5f), new Vector2(1.75f, -3.5f) }, 24, false),
                new Vector3(-26f, 3.6f, 2.4f), Quaternion.Euler(0f, 0f, 90f), Vector3.one, bark);
            log.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            decor.Cylinder("HollowLogRing", new Vector3(-29.55f, 3.6f, 2.4f), new Vector3(3.6f, 0.04f, 3.6f), inner).transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        }

        // 奥へ続く川面と、川の両岸の石。
        private static void River(StageDecor decor)
        {
            Material water = decor.Water("ForestRiver", new Color(0.3f, 0.5f, 0.42f), new Color(0.06f, 0.16f, 0.14f), false, -2.5f, true);
            decor.Box("RiverSurface", new Vector3(0f, -3.5f, 48f), new Vector3(22f, 2f, 92f), water);
            foreach (float side in new[] { -1f, 1f })
            {
                for (float z = 3f; z < 80f; z += decor.Range(4f, 8f))
                {
                    ThirdPartyProps.PlaceMtl(decor, Nature, decor.Random.NextDouble() < 0.5 ? "rock_largeB" : "rock_tallA",
                        new Vector3(side * decor.Range(10.5f, 12.5f), -2.8f, z), decor.Range(0f, 360f), decor.Range(1.5f, 3f), new Color(0.82f, 0.8f, 0.74f), decor.Folder);
                }
            }
        }

        // 崖の口から落ちる滝（流れる水の筋）と、滝つぼのしぶき・霧。
        private static void Waterfall(StageDecor decor)
        {
            Material stream = StageSceneBuilder.StreamMaterial("Waterfall", new Color(0.78f, 0.9f, 1f, 0.62f), new Color(0.45f, 0.65f, 0.85f, 0.8f),
                new Color(1f, 1f, 1f, 0.95f), 2.4f, new Vector2(10f, 1.6f), 0.55f, 0.1f, decor.Folder);
            decor.Quad("WaterfallSheet", new Vector3(29.6f, 8.2f, 0.7f), new Vector2(2.8f, 16.4f), stream);
            decor.Quad("WaterfallSheetBack", new Vector3(29.8f, 8.2f, 1.6f), new Vector2(3.2f, 16.4f), stream);
            var fx = new GameObject("WaterfallFx").transform;
            fx.SetParent(decor.Root, false);
            new ParticleFx
            {
                Name = "Spray", Rate = 60f, LifetimeMin = 0.6f, LifetimeMax = 1.1f, SpeedMin = 2f, SpeedMax = 5f, SizeMin = 0.25f, SizeMax = 0.6f, GrowFrom = 0.6f,
                GrowTo = 2.4f, Gravity = 0.4f, ConeAngle = 60f, ConeRadius = 1.2f, EdgeNoise = 0.5f, Softness = 0.9f, Turbulence = 0.6f, MaxParticles = 160,
                Colors = ParticleFx.Ramp(new[] { (Color.white, 0f), (new Color(0.85f, 0.92f, 1f), 1f) }, new[] { (0.5f, 0f), (0.3f, 0.5f), (0f, 1f) }),
            }.Build(fx, new Vector3(29.6f, 0.3f, 0.6f), Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            new ParticleFx
            {
                Name = "Mist", Rate = 8f, LifetimeMin = 2.5f, LifetimeMax = 4f, SpeedMin = 0.3f, SpeedMax = 0.8f, SizeMin = 2f, SizeMax = 3.5f, GrowFrom = 0.7f,
                GrowTo = 1.8f, ConeAngle = 80f, ConeRadius = 1.6f, EdgeNoise = 0.6f, Softness = 1f, Turbulence = 0.3f, MaxParticles = 40,
                Colors = ParticleFx.Ramp(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (0.16f, 0.3f), (0f, 1f) }),
            }.Build(fx, new Vector3(29f, 0.8f, 1.2f), Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            // 崖の口の岩と、滝つぼの石。
            ThirdPartyProps.PlaceMtl(decor, Nature, "rock_tallB", new Vector3(31.4f, 15.6f, 1.2f), 40f, 2.4f, new Color(0.7f, 0.66f, 0.6f), decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "rock_largeD", new Vector3(27.4f, 0f, 2f), 10f, 2f, new Color(0.7f, 0.66f, 0.6f), decor.Folder);
        }

        // 夕日に染まる遠くの山（紅葉の斜面。霧に溶ける）。
        private static void Mountains(StageDecor decor)
        {
            Material material = TerrainSculpt.GroundMaterial(decor, "AutumnMountain", new Color(0.46f, 0.26f, 0.16f), TerrainSculpt.Photos.Rock,
                new Color(0.86f, 0.42f, 0.16f), TerrainSculpt.Photos.Grass, 0.05f);
            TerrainSculpt.Place(decor, Stage, "FarMountains", new TerrainSculpt.Field(-360f, 360f, 110f, 300f, 5f, (x, z) =>
            {
                float rise = TerrainSculpt.Smooth(110f, 190f, z);
                float hills = Mathf.Pow(TerrainSculpt.Ridged(x * 0.008f, z * 0.008f, 77, 4), 1.4f) * 70f;
                return -6f + (hills + TerrainSculpt.Fbm(x * 0.02f, z * 0.02f, 78, 3) * 10f) * rise;
            }), material);
        }

        // 舞い散る小さな落ち葉（ステージ全体。くるくる回りながら落ちる）。
        private static void FallingLeaves(StageDecor decor)
        {
            var root = new GameObject("FallingLeafFx").transform;
            root.SetParent(decor.Root, false);
            new ParticleFx
            {
                Name = "Leaves", Rate = 14f, LifetimeMin = 9f, LifetimeMax = 14f, SpeedMin = 1f, SpeedMax = 2f, SizeMin = 0.25f, SizeMax = 0.45f, Gravity = 0.03f,
                ConeAngle = 20f, BoxSize = new Vector3(110f, 0.1f, 14f), Spin = 220f, Turbulence = 0.8f, EdgeNoise = 0.3f, Softness = 0.15f, MaxParticles = 220,
                WorldVelocity = new Vector3(0.6f, 0f, 0f),
                Colors = ParticleFx.Ramp(new[] { (new Color(0.85f, 0.25f, 0.08f), 0f), (new Color(0.95f, 0.62f, 0.15f), 0.5f), (new Color(0.9f, 0.75f, 0.2f), 1f) },
                    new[] { (0f, 0f), (1f, 0.05f), (1f, 0.9f), (0f, 1f) }),
            }.Build(root, new Vector3(0f, 44f, 3f), Quaternion.Euler(90f, 0f, 0f), decor.Folder);
        }

        /// <summary>
        /// 舞い落ちる大きな落ち葉の足場の葉（もみじの形: 7 つの裂片を持つ平たい葉と、葉脈・柄）。足場の箱より少し大きく、左右へ傾けて
        /// 揺らす（LeafFlutterView）。
        /// </summary>
        public static void Leaf(StageDecor decor, Transform visual, PlatformSpec spec, Color color)
        {
            Mesh mesh = TerrainSculpt.LoadOrCreateMesh(Stage, "MapleLeaf");
            if (mesh.vertexCount == 0)
            {
                BuildMapleLeaf(mesh);
            }
            Material blade = decor.Lit("FallingLeaf" + ColorUtility.ToHtmlStringRGB(color), color);
            blade.SetFloat("_Smoothness", 0.35f);
            Material vein = decor.Lit("FallingLeafVein", Color.Lerp(color, new Color(1f, 0.85f, 0.4f), 0.5f));
            var leaf = new GameObject("Leaf").transform;
            leaf.SetParent(visual, false);
            float scale = spec.Size.x * 0.62f;
            var go = new GameObject("Blade", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(leaf, false);
            go.transform.localScale = new Vector3(scale, scale, scale);
            go.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = blade;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            decor.Box("Vein", leaf, new Vector3(0f, 0.18f, -0.2f), new Vector3(0.05f, 0.03f, scale * 1.4f), vein);
            decor.Box("Stem", leaf, new Vector3(0f, 0.16f, -scale * 0.95f), new Vector3(0.06f, 0.05f, scale * 0.5f), vein);
            visual.parent.gameObject.AddComponent<LeafFlutterView>().Configure(leaf, 6f, 20f);
        }

        // もみじの葉の網（xz 平面。原点が葉の付け根の少し先。7 つの裂片、裏表の両面、少し反った厚み）。
        private static void BuildMapleLeaf(Mesh mesh)
        {
            const int Points = 84;
            var outline = new List<Vector3>();
            for (int i = 0; i < Points; i++)
            {
                float a = i / (float)Points * Mathf.PI * 2f;
                // 7 つの裂片（上ほど長い）。葉の付け根（下）は切れ込む。
                float lobe = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 3.5f)), 0.6f);
                float up = 0.75f + 0.25f * Mathf.Cos(a - Mathf.PI * 0.5f);
                float r = (0.42f + 0.58f * lobe) * up;
                float notch = 1f - 0.65f * Mathf.Exp(-Mathf.Pow((a - Mathf.PI * 1.5f) / 0.35f, 2f));
                r *= notch;
                // 縁のぎざぎざ。
                r *= 1f + 0.05f * Mathf.Sin(a * 42f);
                outline.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
            // 表と裏は別の頂点（法線を分ける）。真ん中を少し持ち上げて反らせる。
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                int start = vertices.Count;
                Vector3 normal = side == 0 ? Vector3.up : Vector3.down;
                vertices.Add(new Vector3(0f, 0.04f, 0f));
                normals.Add(normal);
                foreach (Vector3 p in outline)
                {
                    vertices.Add(p);
                    normals.Add(normal);
                }
                for (int i = 0; i < Points; i++)
                {
                    int a = start + 1 + i;
                    int b = start + 1 + (i + 1) % Points;
                    triangles.Add(start);
                    triangles.Add(side == 0 ? b : a);
                    triangles.Add(side == 0 ? a : b);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            UnityEditor.EditorUtility.SetDirty(mesh);
        }
    }
}
