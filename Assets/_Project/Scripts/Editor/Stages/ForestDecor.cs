using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 秋の森（ForestStage）の飾り。見た目だけ（当たりは地形と動物の仕掛け）。紅葉の木々（Kenney の Nature Kit の秋の木。CC0）を奥へ何列も、
    /// 左の中をくりぬいた巨大な木のアスレチック（GiantTree）、木の上から右の地面へ下りるゲートウェイの吊り橋（Gateway）、地面の落ち葉と
    /// 茸と切り株、奥へ続く川面と川の中の石、夕日に染まる遠くの山（雑音の高さの網）、舞い散る落ち葉（2026-12-02 の要望で作り直した）。
    /// </summary>
    internal static class ForestDecor
    {
        private const string Stage = "Forest";
        private const string Nature = "Kenney/Nature";

        public static void Decorate(StageDecor decor)
        {
            GiantTree(decor);
            Gateway(decor);
            Woods(decor);
            Ground(decor);
            River(decor);
            Mountains(decor);
            OtterRock(decor);
            FallingLeaves(decor);
        }

        private static readonly Color[] AutumnTints =
        {
            new Color(1f, 0.82f, 0.7f), new Color(1f, 0.7f, 0.55f), new Color(1f, 0.9f, 0.62f), new Color(0.95f, 0.76f, 0.62f),
        };

        // 地形の箱の見た目を外す（自前の模型で見せる。StageDressing はブロックを作らない）。模型の印として、名前 + "Model" の空の物体を置く
        // （路地裏の電柱やキッチンのトースターと同じ決まり）。
        private static void Hide(StageDecor decor, string name)
        {
            Transform box = GameObject.Find("Terrain").transform.Find(name);
            if (box == null)
            {
                return;
            }
            Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(box.GetComponent<MeshFilter>());
            var model = new GameObject(name + "Model").transform;
            model.SetParent(decor.Root, false);
        }

        private static void NoShadow(GameObject go)
        {
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // 巨大な木のアスレチック（2026-12-02 の要望。くりぬかれた太い幹の前を切り取って中が見える形）: 奥の暗い洞（うろ）、左右の木の皮の
        // 壁（縦の筋・こぶ・苔）、根の張った根元、穴の縁、割れたてっぺんの縁と紅葉の樹冠、中の板の床と、節の代わりのサルノコシカケ
        // （棚のような茸）、枝のバルコニー（太い枝の上の板と小枝の手すり、先に葉の塊）、うろの中でほのかに光る茸。
        private static void GiantTree(StageDecor decor)
        {
            Material bark = decor.Lit("GiantBark", new Color(0.34f, 0.23f, 0.14f));
            Material ridge = decor.Lit("GiantBarkRidge", new Color(0.2f, 0.13f, 0.08f));
            Material hollow = decor.Lit("GiantHollow", new Color(0.14f, 0.09f, 0.05f));
            Material heart = decor.Lit("GiantHeartwood", new Color(0.55f, 0.37f, 0.21f));
            Material moss = decor.Lit("GiantMoss", new Color(0.34f, 0.42f, 0.17f));
            Material plank = decor.Lit("TreePlank", new Color(0.6f, 0.43f, 0.26f));
            Material plankDark = decor.Lit("TreePlankDark", new Color(0.4f, 0.27f, 0.15f));
            Material fungus = decor.Lit("BracketFungus", new Color(0.8f, 0.6f, 0.34f));
            Material fungusEdge = decor.Lit("BracketFungusEdge", new Color(0.95f, 0.86f, 0.62f));
            Material glow = decor.Unlit("GlowShroom", new Color(0.9f, 1.4f, 0.7f));
            var root = new GameObject("GiantTree").transform;
            root.SetParent(decor.Root, false);
            float left = ForestStage.TreeLeft;
            float right = ForestStage.TreeRight;
            float wall = ForestStage.Wall;
            float center = (left + right) * 0.5f;
            foreach (string name in new[] { "TrunkWestLow", "TrunkWestHigh", "TrunkEastLow", "TrunkEastHigh", "TreeCap", "KnotEast", "KnotWest", "MidFloor",
                "KnotWestHigh", "TopFloor", "BranchWest", "BranchEast" })
            {
                Hide(decor, name);
            }
            // 奥の洞（うろの奥の壁。遊ぶ面より奥の、半分に切った太い幹の内側）。
            NoShadow(decor.Cylinder("HollowBack", root, new Vector3(center, ForestStage.TreeTop * 0.5f, 5.2f), new Vector3(right - left + 1f, ForestStage.TreeTop * 0.5f + 1f, 8f), hollow));
            for (int i = 0; i < 9; i++)
            {
                // うろの奥の木目（縦の明るい筋）。
                float x = Mathf.Lerp(left + wall + 1f, right - wall - 1f, i / 8f) + decor.Range(-0.4f, 0.4f);
                NoShadow(decor.Box("HollowGrain", root, new Vector3(x, ForestStage.TreeTop * 0.5f, 1.3f), new Vector3(decor.Range(0.08f, 0.2f), ForestStage.TreeTop - 1f, 0.05f), heart));
            }
            // 左右の壁（穴のところで分かれた木の皮の柱）。
            (float X, float Bottom, float Top)[] walls =
            {
                (left + wall * 0.5f, ForestStage.BottomHole, ForestStage.MidFloor), (left + wall * 0.5f, ForestStage.MidHoleTop, ForestStage.TreeTop),
                (right - wall * 0.5f, ForestStage.BottomHole, ForestStage.TopFloor), (right - wall * 0.5f, ForestStage.TopHoleTop, ForestStage.TreeTop),
            };
            foreach (var w in walls)
            {
                float h = w.Top - w.Bottom;
                decor.Cylinder("BarkWall", root, new Vector3(w.X, (w.Bottom + w.Top) * 0.5f, 0f), new Vector3(wall + 0.5f, h * 0.5f, 4.4f), bark);
                // 縦の筋（樹皮の割れ目）と、穴の縁の明るい木口。
                for (int k = 0; k < 4; k++)
                {
                    float dx = (k - 1.5f) * 0.55f;
                    NoShadow(decor.Box("BarkRidge", root, new Vector3(w.X + dx, (w.Bottom + w.Top) * 0.5f + decor.Range(-0.3f, 0.3f), -2.15f),
                        new Vector3(decor.Range(0.07f, 0.14f), h * decor.Range(0.75f, 0.95f), 0.06f), ridge));
                }
                // 穴の縁（地形の面と重ならないように、壁の端から少し内側に。2026-12-02 の検査）。
                NoShadow(decor.Box("HoleLip", root, new Vector3(w.X, w.Bottom + 0.11f, -1.5f), new Vector3(wall + 0.4f, 0.16f, 1.6f), heart));
                NoShadow(decor.Box("HoleLip", root, new Vector3(w.X, w.Top - 0.11f, -1.5f), new Vector3(wall + 0.4f, 0.16f, 1.6f), heart));
                // 苔（壁の下の方と、こぶの上）。
                NoShadow(decor.Sphere("Moss", root, new Vector3(w.X + decor.Range(-0.6f, 0.6f), w.Bottom + decor.Range(0.6f, 2f), -2.05f), new Vector3(1.3f, 0.7f, 0.3f), moss));
                NoShadow(decor.Sphere("Burl", root, new Vector3(w.X + decor.Range(-0.4f, 0.4f), Mathf.Lerp(w.Bottom, w.Top, decor.Range(0.4f, 0.8f)), -2.1f), new Vector3(0.9f, 1.1f, 0.5f), ridge));
            }
            // 根元の根（外へ張り出す。下の穴の入り口はふさがない）。
            foreach ((float x, float tilt) in new[] { (left - 1.6f, 38f), (left - 3f, 62f), (right + 1.6f, -38f), (right + 3f, -62f) })
            {
                GameObject rootSpur = decor.Cylinder("Root", root, new Vector3(x, 0.6f, decor.Range(0.6f, 1.6f)), new Vector3(1.4f, 2.2f, 1.6f), bark);
                rootSpur.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }
            // てっぺん: 割れた幹の縁（ぎざぎざ）と、紅葉の樹冠。
            for (int i = 0; i < 9; i++)
            {
                float x = Mathf.Lerp(left - 0.6f, right + 0.6f, i / 8f);
                float h = decor.Range(0.8f, 2.6f);
                decor.Box("BrokenTop", root, new Vector3(x, ForestStage.CapTop + h * 0.5f - 0.3f, decor.Range(0.4f, 1.6f)), new Vector3(decor.Range(1.6f, 2.4f), h, 2.4f), bark);
            }
            decor.Cylinder("CapRing", root, new Vector3(center, (ForestStage.TreeTop + ForestStage.CapTop) * 0.5f, 0f), new Vector3(right - left + 2.4f, 1.3f, 4.6f), bark);
            Material[] leaves =
            {
                decor.Lit("ForestLeafRed", new Color(0.72f, 0.14f, 0.08f)), decor.Lit("ForestLeafOrange", new Color(0.88f, 0.4f, 0.1f)),
                decor.Lit("ForestLeafYellow", new Color(0.9f, 0.68f, 0.16f)), decor.Lit("ForestLeafBrown", new Color(0.5f, 0.28f, 0.12f)),
            };
            FacetedCrown(decor, "GiantCrown", new Vector3(center, ForestStage.CapTop + 2.6f, 0f), 6.5f, 24, 1, leaves);
            // 中の床（板張り。手前の縁に濃い板）。
            foreach ((float x0, float x1, float y) in new[] { (left + wall, -34f, ForestStage.MidFloor), (-36f, right - wall, ForestStage.TopFloor) })
            {
                Planks(decor, root, x0, x1, y, 0.7f, plank, plankDark);
            }
            // 節の代わりのサルノコシカケ（壁から張り出す棚のような茸）。
            foreach ((float x0, float x1, float y, float side) in new[] { (right - wall - 3f, right - wall, 4f, 1f), (left + wall, left + wall + 3.2f, 8f, -1f),
                (left + wall, left + wall + 3.2f, 16.5f, -1f) })
            {
                float cx = (x0 + x1) * 0.5f;
                decor.Sphere("Bracket", root, new Vector3(cx, y - 0.25f, 0f), new Vector3(x1 - x0 + 0.6f, 0.55f, 3.4f), fungus);
                NoShadow(decor.Sphere("BracketRim", root, new Vector3(cx + side * -0.1f, y - 0.3f, -0.1f), new Vector3(x1 - x0 + 0.75f, 0.16f, 3.55f), fungusEdge));
                NoShadow(decor.Sphere("GlowShroom", root, new Vector3(x1 - 0.4f * side - (side > 0 ? 2.4f : 0f), y + 0.15f, 1.2f), new Vector3(0.3f, 0.24f, 0.3f), glow));
            }
            // 枝のバルコニー（太い枝の上に板を渡し、小枝の手すり、先に葉の塊）。
            foreach ((float x0, float x1, float y, float dir) in new[] { (-49.8f, left, ForestStage.MidFloor, -1f), (right, ForestStage.GatewayFromX, ForestStage.TopFloor, 1f) })
            {
                float length = x1 - x0;
                GameObject limb = decor.Cylinder("Branch", root, new Vector3((x0 + x1) * 0.5f, y - 0.55f, 0.2f), new Vector3(0.9f, length * 0.5f + 0.6f, 1.1f), bark);
                limb.transform.localRotation = Quaternion.Euler(0f, 0f, 90f + dir * 4f);
                Planks(decor, root, x0, x1, y, 0.25f, plank, plankDark);
                for (int k = 0; k < 4; k++)
                {
                    float x = Mathf.Lerp(x0 + 0.4f, x1 - 0.4f, k / 3f);
                    NoShadow(decor.Cylinder("Twig", root, new Vector3(x, y + 0.55f, 1.15f), new Vector3(0.1f, 0.55f, 0.1f), ridge));
                }
                GameObject rail = decor.Cylinder("TwigRail", root, new Vector3((x0 + x1) * 0.5f, y + 1.05f, 1.15f), new Vector3(0.08f, length * 0.5f, 0.08f), ridge);
                rail.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                NoShadow(rail);
                float tip = dir < 0f ? x0 : x1;
                FacetedCrown(decor, $"BranchLeaves{(dir < 0f ? "West" : "East")}", new Vector3(tip + dir * 0.8f, y + 1.6f, 0f), 2.2f, 8, 0, leaves);
            }
        }

        // 板の床（x0〜x1、上の面 y、厚さ thickness。板を並べ、手前の縁に濃い板）。地形の面と同じ所に面を作らない（ちらつく）ように、板の上の
        // 面を 2cm 上げ、縁の板を少し短くする。
        private static void Planks(StageDecor decor, Transform root, float x0, float x1, float y, float thickness, Material plank, Material edge)
        {
            float length = x1 - x0;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / 0.55f));
            float top = y + 0.02f;
            float depth = thickness - 0.07f;
            for (int i = 0; i < count; i++)
            {
                float w = length / count;
                float x = x0 + w * (i + 0.5f);
                decor.Box("Plank", root, new Vector3(x, top - depth * 0.5f, 0f), new Vector3(w - 0.04f, depth, 3.6f), i % 3 == 1 ? edge : plank);
            }
            NoShadow(decor.Box("PlankEdge", root, new Vector3((x0 + x1) * 0.5f, top - depth * 0.5f, -1.85f), new Vector3(length - 0.08f, depth + 0.03f, 0.12f), edge));
        }

        // ゲートウェイ（木の上の右のバルコニーから右の地面へ下りる吊り橋。当たりは段〈StairStep〉で、見た目は段に沿って斜めに渡した板と、
        // 両側の綱の手すり・支柱、川の両岸に立てた支えの柱、橋の上から木へ張った吊り綱）。
        private static void Gateway(StageDecor decor)
        {
            Material plank = decor.Lit("GatewayPlank", new Color(0.58f, 0.42f, 0.25f));
            Material plankDark = decor.Lit("GatewayPlankDark", new Color(0.42f, 0.29f, 0.16f));
            Material rope = decor.Lit("GatewayRope", new Color(0.72f, 0.6f, 0.4f));
            Material post = decor.Lit("GatewayPost", new Color(0.36f, 0.25f, 0.15f));
            var root = new GameObject("Gateway").transform;
            root.SetParent(decor.Root, false);
            for (int i = 0; i < ForestStage.GatewaySteps; i++)
            {
                Hide(decor, $"Gateway{i:00}");
            }
            float from = ForestStage.GatewayFromX;
            float to = ForestStage.GatewayToX;
            float angle = Mathf.Atan2(ForestStage.StepRise, ForestStage.StepRun) * Mathf.Rad2Deg;
            float slope = 1f / Mathf.Cos(angle * Mathf.Deg2Rad);
            // 渡り板（段の上の面をならした線の少し下に、斜めに並べる）。
            int planks = Mathf.RoundToInt((to - from) / 0.62f);
            for (int i = 0; i < planks; i++)
            {
                float x = Mathf.Lerp(from, to, (i + 0.5f) / planks);
                float y = ForestStage.GatewayDeck(x) - 0.12f;
                GameObject board = decor.Box("Board", root, new Vector3(x, y - 0.05f, 0f), new Vector3((to - from) / planks * slope - 0.06f, 0.1f, 2.6f), i % 4 == 2 ? plankDark : plank);
                board.transform.localRotation = Quaternion.Euler(0f, 0f, -angle);
            }
            // 板の下の 2 本の縦の梁。
            foreach (float z in new[] { -1.1f, 1.1f })
            {
                float mid = (from + to) * 0.5f;
                GameObject beam = decor.Box("Stringer", root, new Vector3(mid, ForestStage.GatewayDeck(mid) - 0.3f, z), new Vector3((to - from) * slope, 0.22f, 0.18f), post);
                beam.transform.localRotation = Quaternion.Euler(0f, 0f, -angle);
            }
            // 手すりの支柱（4.5m ごと）と、支柱を結ぶ綱（少したるむ）。
            var tops = new List<Vector3>[] { new List<Vector3>(), new List<Vector3>() };
            for (float x = from + 0.5f; x <= to - 0.5f; x += 4.5f)
            {
                float y = ForestStage.GatewayDeck(x);
                for (int s = 0; s < 2; s++)
                {
                    float z = s == 0 ? -1.25f : 1.25f;
                    NoShadow(decor.Cylinder("RailPost", root, new Vector3(x, y + 0.5f, z), new Vector3(0.12f, 0.6f, 0.12f), post));
                    tops[s].Add(new Vector3(x, y + 1.1f, z));
                }
            }
            for (int s = 0; s < 2; s++)
            {
                for (int i = 0; i + 1 < tops[s].Count; i++)
                {
                    Rope(root, $"Rail{s}_{i}", tops[s][i], tops[s][i + 1], 0.18f, rope);
                    Rope(root, $"RailLow{s}_{i}", tops[s][i] + Vector3.down * 0.5f, tops[s][i + 1] + Vector3.down * 0.5f, 0.12f, rope);
                }
            }
            // 支えの柱（川の両岸）と、木の幹から橋へ張った吊り綱。
            foreach (float x in new[] { -13f, 13f })
            {
                float y = ForestStage.GatewayDeck(x) - 0.4f;
                foreach (float z in new[] { -1.3f, 1.3f })
                {
                    decor.Cylinder("Pier", root, new Vector3(x, y * 0.5f, z + Mathf.Sign(z) * 0.4f), new Vector3(0.45f, y * 0.5f, 0.45f), post);
                }
                // 手前と奥の柱をつなぐ横木（橋の下と、柱の中ほど）。
                foreach (float h in new[] { y - 0.3f, y * 0.5f })
                {
                    NoShadow(decor.Box("PierTie", root, new Vector3(x, h, 0f), new Vector3(0.16f, 0.16f, 3.4f), post));
                }
            }
            for (int i = 0; i < 4; i++)
            {
                float x = from + 3f + i * 6f;
                Rope(root, $"Hanger{i}", new Vector3(ForestStage.TreeRight - 1f, ForestStage.TreeTop - 1f, 1.5f), new Vector3(x, ForestStage.GatewayDeck(x) + 1.1f, 1.25f), 0.4f, rope);
            }
        }

        private static void Rope(Transform root, string name, Vector3 a, Vector3 b, float sag, Material material)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(root, false);
            line.useWorldSpace = true;
            line.sharedMaterial = material;
            line.startWidth = line.endWidth = 0.07f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            const int Points = 10;
            line.positionCount = Points;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (float)(Points - 1);
                line.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t));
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

        // 地面の飾り: 落ち葉（色とりどりの薄い葉）、茸、切り株、倒木、草。遊ぶ面の地形の上の奥寄り（z 0.5〜2）。巨大な木の中とゲートウェイの
        // 下りきった所も（2026-12-02）。
        private static void Ground(StageDecor decor)
        {
            Material[] leafColors =
            {
                decor.Lit("LitterRed", new Color(0.7f, 0.15f, 0.08f)), decor.Lit("LitterOrange", new Color(0.86f, 0.42f, 0.12f)),
                decor.Lit("LitterYellow", new Color(0.88f, 0.66f, 0.18f)), decor.Lit("LitterBrown", new Color(0.46f, 0.26f, 0.12f)),
            };
            var b = new TerrainSculpt.BoxBatch(leafColors.Length);
            (float MinX, float MaxX, float Top)[] grounds = { (-62f, -10f, 0f), (10f, 62f, 0f), (ForestStage.TreeLeft + ForestStage.Wall, -34f, ForestStage.MidFloor),
                (-36f, ForestStage.TreeRight - ForestStage.Wall, ForestStage.TopFloor) };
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
            ThirdPartyProps.PlaceMtl(decor, Nature, "mushroom_redGroup", new Vector3(-53f, 0f, 1.4f), 20f, 2.4f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "mushroom_tanGroup", new Vector3(-31f, 0f, 1.6f), 70f, 2.2f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "mushroom_red", new Vector3(-13f, 0f, 1.6f), 0f, 2f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "mushroom_tanGroup", new Vector3(44f, 0f, 1.5f), 140f, 2.4f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "stump_old", new Vector3(-56f, 0f, 2.6f), 30f, 3f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "stump_round", new Vector3(52f, 0f, 2.8f), 0f, 3f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "log_large", new Vector3(40f, 0f, 3.2f), 10f, 3.4f, tint, decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, Nature, "log_stack", new Vector3(-18f, 0f, 3.4f), 0f, 2.6f, tint, decor.Folder);
            foreach (float x in new[] { -58f, -48f, -20f, 12f, 33f, 47f })
            {
                ThirdPartyProps.PlaceMtl(decor, Nature, "grass_large", new Vector3(x, 0f, 1.8f), decor.Range(0f, 360f), 2.4f, tint, decor.Folder);
            }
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

        // 川の中の石（カワウソが座る。水面から頭を出した、丸く削れた岩と、上の苔）。上の面は地形の石の上の面（y −1.8）に合わせる。
        private static void OtterRock(StageDecor decor)
        {
            Hide(decor, "OtterRock");
            Material stone = decor.Lit("RiverStone", new Color(0.46f, 0.43f, 0.38f));
            Material stoneDark = decor.Lit("RiverStoneWet", new Color(0.3f, 0.28f, 0.25f));
            Material moss = decor.Lit("GiantMoss", new Color(0.34f, 0.42f, 0.17f));
            var root = new GameObject("OtterRock").transform;
            root.SetParent(decor.Root, false);
            decor.Sphere("Stone", root, new Vector3(0f, -2.55f, 0.2f), new Vector3(3.5f, 1.5f, 3.2f), stone);
            decor.Sphere("StoneSide", root, new Vector3(1.1f, -2.75f, -0.6f), new Vector3(1.6f, 1f, 1.6f), stoneDark);
            decor.Sphere("StoneBack", root, new Vector3(-1.2f, -2.8f, 0.9f), new Vector3(1.8f, 1.1f, 1.7f), stoneDark);
            // 水際の濡れた帯と、上の苔の塊。
            NoShadow(decor.Sphere("WetLine", root, new Vector3(0f, -2.5f, 0.2f), new Vector3(3.65f, 0.25f, 3.35f), stoneDark));
            NoShadow(decor.Sphere("Moss", root, new Vector3(-0.4f, -1.88f, 0.4f), new Vector3(1.4f, 0.2f, 1.2f), moss));
            NoShadow(decor.Sphere("Moss", root, new Vector3(0.7f, -1.95f, -0.2f), new Vector3(0.8f, 0.16f, 0.7f), moss));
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
    }
}
