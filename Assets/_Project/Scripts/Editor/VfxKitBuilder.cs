using System;
using System.Collections.Generic;
using System.Linq;
using Airerage.Runtime.Presentation.Vfx;
using UnityEditor;
using UnityEngine;

namespace Airerage.Editor
{
    /// <summary>
    /// エフェクトの部品（VfxKit。docs/28）を数式の形から作る: 風の三日月・らせん・筒・殻・輪・翼・かけらと、魔法陣の線・球、それぞれの材質。
    /// 絵（VfxNoise.png）は tools/assets/vfx_noise.py で作る。形を変えたら、メニューの Airerage > Vfx > Build Vfx Kit で作り直してコミットする。
    /// </summary>
    public static class VfxKitBuilder
    {
        private const string Folder = "Assets/_Project/Resources/Vfx";
        private const string KitPath = Folder + "/VfxKit.asset";
        private const string NoisePath = Folder + "/VfxNoise.png";

        [MenuItem("Airerage/Vfx/Build Vfx Kit")]
        public static void Build()
        {
            var kit = AssetDatabase.LoadAssetAtPath<VfxKit>(KitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<VfxKit>();
                AssetDatabase.CreateAsset(kit, KitPath);
            }
            Texture2D noise = ImportNoise();
            kit.Wind = Keep(kit, "Wind", "Airerage/WindVfx");
            kit.Wind.SetTexture("_Noise", noise);
            kit.Veil = Keep(kit, "Veil", "Airerage/WindVeil");
            kit.Veil.SetTexture("_Noise", noise);
            kit.Wings = Keep(kit, "Wings", "Airerage/WingOfLight");
            kit.Shards = Keep(kit, "Shards", "Airerage/WindShards");
            kit.Circle = Keep(kit, "Circle", "Airerage/ResonanceCircle");
            kit.Wire = Keep(kit, "Wire", "Airerage/ResonanceWire");
            kit.Film = Keep(kit, "Film", "Airerage/ResonanceFilm");
            kit.Glow = Keep(kit, "Glow", "Airerage/ResonanceGlow");
            kit.Behind = Keep(kit, "Behind", "Airerage/ActBehind");
            kit.Smear = Keep(kit, "Smear", "Airerage/AnimeSmear");
            kit.Hud = Keep(kit, "Hud", "Airerage/HudShape");

            kit.Crescent = Keep(kit, Crescent("Crescent", 215f, 0.52f, 0.22f));
            kit.Blade = Keep(kit, Crescent("Blade", 128f, 0.40f, 0.12f));
            kit.ThinCrescent = Keep(kit, Crescent("ThinCrescent", 240f, 0.13f, 0.10f));
            kit.Coil = Keep(kit, Coil("Coil", 1.4f, u => 1f, u => u - 0.5f, u => 0.15f));
            kit.RisingCoil = Keep(kit, Coil("RisingCoil", 2.1f, u => Mathf.Lerp(0.28f, 1f, Mathf.Pow(u, 1.5f)), u => u, u => Mathf.Lerp(0.06f, 0.13f, u)));
            kit.Funnel = Keep(kit, Funnel());
            kit.Bow = Keep(kit, Bow());
            kit.Ring = Keep(kit, Ring());
            kit.Strip = Keep(kit, Strip());
            kit.Wing = Keep(kit, Wing());
            kit.Plume = Keep(kit, Plume());
            kit.Shards2D = Keep(kit, ShardBurst());
            kit.CircleLayers = new[] { Keep(kit, OuterCircle()), Keep(kit, HexagonCircle()), Keep(kit, InnerCircle()) };
            kit.Ball = Keep(kit, Ball());
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"エフェクトの部品を作りました: {KitPath}");
        }

        private static Texture2D ImportNoise()
        {
            AssetDatabase.ImportAsset(NoisePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(NoisePath);
            if (importer.sRGBTexture || importer.wrapMode != TextureWrapMode.Repeat || importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.sRGBTexture = false;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.alphaIsTransparency = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
        }

        // 前に作った同じ名前の部品があれば、中身だけを入れ替える（参照が切れない）。
        private static T Find<T>(VfxKit kit, string name) where T : UnityEngine.Object
        {
            return AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(kit)).OfType<T>().FirstOrDefault(part => part.name == name);
        }

        private static Material Keep(VfxKit kit, string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"シェーダー {shaderName} がない");
            }
            Material material = Find<Material>(kit, name);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.AddObjectToAsset(material, kit);
            }
            else
            {
                // シェーダーの初めの値に戻す（値はシェーダーの Properties にだけ書く）。
                material.shader = shader;
                material.CopyPropertiesFromMaterial(new Material(shader));
            }
            material.enableInstancing = false;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Mesh Keep(VfxKit kit, Mesh made)
        {
            made.RecalculateBounds();
            // 頂点シェーダーで動くかけらも、画面の端で消えないように、少し広く取る。
            Bounds bounds = made.bounds;
            bounds.Expand(made.name == "Shards2D" ? 12f : 0.2f);
            made.bounds = bounds;
            Mesh kept = Find<Mesh>(kit, made.name);
            if (kept == null)
            {
                AssetDatabase.AddObjectToAsset(made, kit);
                return made;
            }
            EditorUtility.CopySerialized(made, kept);
            UnityEngine.Object.DestroyImmediate(made);
            EditorUtility.SetDirty(kept);
            return kept;
        }

        // ---------------------------------------------------------------- 面を並べる道具

        private sealed class Sheet
        {
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Color> Colors = new List<Color>();

            /// <summary>もう 1 つの形（光の翼のたたんだ形。使うメッシュだけ、点と同じ数を入れる）。</summary>
            public readonly List<Vector3> Others = new List<Vector3>();

            public readonly List<int> Triangles = new List<int>();

            public int Add(Vector3 point, Vector3 normal, Vector2 uv, Color color)
            {
                Points.Add(point);
                Normals.Add(normal);
                Uvs.Add(uv);
                Colors.Add(color);
                return Points.Count - 1;
            }

            /// <summary>u の向きに columns、v の向きに rows の升目の面。</summary>
            public void Grid(int columns, int rows, Func<float, float, (Vector3 point, Vector3 normal, float alpha)> at)
            {
                int first = Points.Count;
                for (int i = 0; i <= columns; i++)
                {
                    for (int j = 0; j <= rows; j++)
                    {
                        float u = i / (float)columns;
                        float v = j / (float)rows;
                        (Vector3 point, Vector3 normal, float alpha) = at(u, v);
                        Add(point, normal, new Vector2(u, v), new Color(1f, 1f, 1f, alpha));
                    }
                }
                for (int i = 0; i < columns; i++)
                {
                    for (int j = 0; j < rows; j++)
                    {
                        int a = first + i * (rows + 1) + j;
                        int b = a + rows + 1;
                        Triangles.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                    }
                }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(Points);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, Uvs);
                mesh.SetColors(Colors);
                if (Others.Count > 0)
                {
                    mesh.SetUVs(1, Others);
                }
                mesh.SetTriangles(Triangles, 0);
                return mesh;
            }
        }

        private static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        // 両端が 0、真ん中が 1 の山（端の sin がわずかに負になると累乗が NaN になるので、0 で止める）。
        private static float Hump(float t, float power)
        {
            return Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(t))), power);
        }

        // ---------------------------------------------------------------- 風

        // 三日月: 弧の真ん中が +X。u = 0（下の端。尾）→ 1（上の端。先）。真ん中より少し先がいちばん太い。
        private static Mesh Crescent(string name, float degrees, float width, float dish)
        {
            var sheet = new Sheet();
            sheet.Grid(64, 5, (u, v) =>
            {
                float angle = (u - 0.5f) * degrees * Mathf.Deg2Rad;
                float thick = Hump(Mathf.Pow(u, 1.35f), 0.85f);
                float radius = 1f - width * thick * (1f - v);
                var point = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, -dish * thick * (1f - v));
                return (point, Vector3.back, Smooth(0f, 0.12f, u) * Smooth(1f, 0.94f, u));
            });
            return sheet.Build(name);
        }

        // Y 軸の周りのらせんの帯。radius・height・width は u ごとの半径・高さ・帯の幅。
        private static Mesh Coil(string name, float turns, Func<float, float> radius, Func<float, float> height, Func<float, float> width)
        {
            var sheet = new Sheet();
            sheet.Grid(72, 2, (u, v) =>
            {
                float angle = u * turns * Mathf.PI * 2f;
                float taper = Hump(Mathf.Pow(u, 1.2f), 0.7f);
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 point = outward * radius(u) + Vector3.up * (height(u) + (v - 0.5f) * width(u) * taper);
                return (point, outward, Smooth(0f, 0.1f, u) * Smooth(1f, 0.92f, u));
            });
            return sheet.Build(name);
        }

        // 上へ広がる筒（竜巻の壁）。u = 角度（1 周で 0 → 1。上へ行くほど先へずれて、筋が斜めに巻き上がる）、v = 高さ。
        private static Mesh Funnel()
        {
            var sheet = new Sheet();
            sheet.Grid(56, 12, (u, v) =>
            {
                float angle = u * Mathf.PI * 2f + v * 2.2f;
                float radius = Mathf.Lerp(0.27f, 1f, Mathf.Pow(v, 2.1f));
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                return (outward * radius + Vector3.up * v, (outward + Vector3.down * 0.5f).normalized, 1f);
            });
            return sheet.Build("Funnel");
        }

        // 風を切る殻: 先端が原点、後ろ（−X）へ開く。u = 1 が先端、0 が後ろの縁。v = 周り（継ぎ目は奥）。
        private static Mesh Bow()
        {
            var sheet = new Sheet();
            sheet.Grid(14, 40, (u, v) =>
            {
                float back = 1f - u;
                float angle = v * Mathf.PI * 2f + Mathf.PI * 0.5f;
                float radius = Mathf.Pow(back, 0.55f);
                var outward = new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle));
                Vector3 normal = (outward + Vector3.right * (0.35f + 1.2f * u * u)).normalized;
                return (Vector3.left * back + outward * radius, normal, 1f);
            });
            return sheet.Build("Bow");
        }

        private static Mesh Ring()
        {
            var sheet = new Sheet();
            sheet.Grid(72, 3, (u, v) =>
            {
                float angle = u * Mathf.PI * 2f;
                float radius = Mathf.Lerp(0.66f, 1f, v);
                return (new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f), Vector3.back, 1f);
            });
            return sheet.Build("Ring");
        }

        private static Mesh Strip()
        {
            var sheet = new Sheet();
            // 両端を細らせる（u の端で薄くすると、削る計算で幅も細くなる）。
            sheet.Grid(12, 1, (u, v) => (new Vector3(u - 0.5f, v - 0.5f, 0f), Vector3.back, Smooth(0f, 0.3f, u) * Smooth(1f, 0.72f, u)));
            return sheet.Build("Strip");
        }

        // ---------------------------------------------------------------- 光の翼（docs/28 3.3）

        // ---------------------------------------------------------------- 光の翼（幾何学の翼。docs/28 3.4）

        // 翼の腕（折れ線）。開いた形と、たたんだ形。付け根が原点、+X が先、+Y が前の縁の側。
        private static readonly Vector2[] OpenArm = { new Vector2(0f, 0f), new Vector2(0.13f, 0.235f), new Vector2(0.36f, 0.375f), new Vector2(0.52f, 0.41f) };
        private static readonly Vector2[] FoldedArm = { new Vector2(0f, 0f), new Vector2(0.03f, 0.09f), new Vector2(0.09f, 0.13f), new Vector2(0.15f, 0.12f) };

        // 腕の上の点（t = 0 付け根 → 1 先。長さで測る）。
        private static Vector2 OnArm(Vector2[] arm, float t)
        {
            float total = 0f;
            for (int i = 1; i < arm.Length; i++)
            {
                total += Vector2.Distance(arm[i - 1], arm[i]);
            }
            float rest = Mathf.Clamp01(t) * total;
            for (int i = 1; i < arm.Length; i++)
            {
                float length = Vector2.Distance(arm[i - 1], arm[i]);
                if (rest <= length || i == arm.Length - 1)
                {
                    return Vector2.LerpUnclamped(arm[i - 1], arm[i], rest / length);
                }
                rest -= length;
            }
            return arm[arm.Length - 1];
        }

        private static Vector2 Toward(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        /// <summary>
        /// 面と線だけで、幾何学の形を組み立てる道具。1 つの形は「開いた形」と「たたんだ形（散った形）」の 2 つの置き方を持ち、シェーダーがその間を動かす。
        /// color.r = 種類（0 面、1 線）、g = 開く順（0 先 → 1 後）、b = 濃さ、a = 1。uv.x = 面の明るさ（線は 1 = 白い線、0 = 主な色の線）、uv.y = 線を横切る向き。
        /// </summary>
        private sealed class Facets
        {
            // 線の太さの倍率（試合の画面の大きさで、線が細くなりすぎないように）。
            private const float LineWidth = 1.2f;

            private readonly Sheet _sheet = new Sheet();

            /// <summary>置き方（場所・向き・大きさ）。</summary>
            public struct Pose
            {
                public Vector2 At;
                public float Degrees;
                public float Scale;

                public Pose(Vector2 at, float degrees = 0f, float scale = 1f)
                {
                    At = at;
                    Degrees = degrees;
                    Scale = scale;
                }

                public Vector2 Of(Vector2 p)
                {
                    Vector2 x = Toward(Degrees);
                    return At + (x * p.x + new Vector2(-x.y, x.x) * p.y) * Scale;
                }
            }

            public Pose Open, Folded;
            public float Order, Strength = 1f, Depth;

            private int Point(Vector2 p, Vector2 uv, float kind, float depth)
            {
                Vector2 open = Open.Of(p), folded = Folded.Of(p);
                _sheet.Others.Add(new Vector3(folded.x, folded.y, depth));
                return _sheet.Add(new Vector3(open.x, open.y, depth), Vector3.back, uv, new Color(kind, Order, Strength, 1f));
            }

            public void Triangle(Vector2 a, Vector2 b, Vector2 c, float tone)
            {
                var uv = new Vector2(tone, 0.5f);
                int first = Point(a, uv, 0f, Depth);
                Point(b, uv, 0f, Depth);
                Point(c, uv, 0f, Depth);
                _sheet.Triangles.AddRange(new[] { first, first + 1, first + 2 });
            }

            /// <summary>線（half は太さの半分。white なら白い線）。面より少し手前に置く。</summary>
            public void Line(Vector2 a, Vector2 b, float half, float strength, bool white = true)
            {
                half *= LineWidth;
                Vector2 along = (b - a).normalized;
                Vector2 side = new Vector2(-along.y, along.x) * half;
                float kept = Strength;
                Strength *= strength;
                int first = _sheet.Points.Count;
                float tone = white ? 1f : 0f;
                foreach (Vector2 end in new[] { a - along * half * 0.5f, b + along * half * 0.5f })
                {
                    Point(end + side, new Vector2(tone, 0f), 1f, Depth - 0.004f);
                    Point(end - side, new Vector2(tone, 1f), 1f, Depth - 0.004f);
                }
                _sheet.Triangles.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
                Strength = kept;
            }

            public void Outline(IReadOnlyList<Vector2> points, float half, float strength, bool white = true)
            {
                for (int i = 0; i < points.Count; i++)
                {
                    Line(points[i], points[(i + 1) % points.Count], half, strength, white);
                }
            }

            /// <summary>ひし形の結晶（4 つの面）。+X が長い側。</summary>
            public void Rhomb(Vector2 center, float length, float half)
            {
                Vector2[] corners = { new Vector2(length, 0f), new Vector2(0f, half), new Vector2(-0.7f * length, 0f), new Vector2(0f, -half) };
                float[] tones = { 1f, 0.6f, 0.2f, 0.75f };
                for (int i = 0; i < 4; i++)
                {
                    Triangle(center, center + corners[i], center + corners[(i + 1) % 4], tones[i]);
                }
            }

            /// <summary>六角形の結晶（6 つの面）。</summary>
            public void Hexagon(float radius)
            {
                float[] tones = { 1f, 0.7f, 0.35f, 0.1f, 0.3f, 0.8f };
                for (int i = 0; i < 6; i++)
                {
                    Triangle(Vector2.zero, Toward(60f * i + 30f) * radius, Toward(60f * i + 90f) * radius, tones[i]);
                }
            }

            public Mesh Build(string name) => _sheet.Build(name);
        }

        // 翼の刃 1 枚（+X が先）: 平たい板。前の縁に明るい帯、根元に暗い三角、先はどれも同じ角度で斜めに切り落とす。真ん中に、先と平行な切れ目を 1 本。
        // edged = false は、奥で隙間を埋める、切れ目のない薄い板。
        private static void AddBlade(Facets facets, float length, float half, bool edged)
        {
            Vector2 At(float u, float v) => new Vector2(u * length, v * half);
            Vector2 root = At(0f, 0f), shoulder = At(0.20f, 1f), tip = At(1f, 1f), lower = At(0.80f, -0.80f), hip = At(0.30f, -0.95f);
            if (!edged)
            {
                facets.Triangle(root, shoulder, tip, 0.40f);
                facets.Triangle(root, tip, lower, 0.20f);
                facets.Triangle(root, lower, hip, 0.10f);
                return;
            }
            Vector2 bandIn = At(0.24f, 0.42f), bandOut = At(0.94f, 0.42f);
            Vector2 cutIn = At(0.56f, 0.42f), cutInLow = At(0.43f, -0.87f), cutOut = At(0.60f, 0.42f), cutOutLow = At(0.47f, -0.86f);
            facets.Triangle(root, shoulder, bandIn, 1f);
            facets.Triangle(shoulder, tip, bandOut, 0.95f);
            facets.Triangle(shoulder, bandOut, bandIn, 0.88f);
            facets.Triangle(root, bandIn, hip, 0.10f);
            facets.Triangle(bandIn, cutIn, cutInLow, 0.52f);
            facets.Triangle(bandIn, cutInLow, hip, 0.36f);
            facets.Triangle(cutOut, bandOut, lower, 0.60f);
            facets.Triangle(cutOut, lower, cutOutLow, 0.28f);
            facets.Line(root, shoulder, 0.0032f, 0.9f);
            facets.Line(shoulder, tip, 0.0040f, 1f);
            facets.Line(tip, lower, 0.0032f, 0.9f);
            facets.Line(lower, cutOutLow, 0.0020f, 0.8f, false);
            facets.Line(cutInLow, hip, 0.0020f, 0.8f, false);
        }

        /// <summary>翼の刃の数（光の翼 1 枚。WingPainter が、刃の先から羽根を放すのにも使う形）。</summary>
        private const int Blades = 7;

        private static readonly float[] BladeLengths = { 0.80f, 0.76f, 0.69f, 0.60f, 0.50f, 0.40f, 0.30f };

        // 光の翼 1 枚（付け根が原点、+X が先、+Y が前の縁の側）: 折れ線の腕に沿って、斜めに切り落とした刃を 15 度ずつ開き、腕のきわを三角の升目で埋める。
        // 付け根に回る六角形、刃の先に浮くひし形、刃をつなぐ折れ線。たたんだ形は、刃が付け根へ滑り込んで 1 本にそろう。
        private static Mesh Wing()
        {
            var facets = new Facets();
            float Angle(float k) => 30f - 108f * k;
            float ArmAt(float k) => 1f - 0.86f * k;
            // 奥の細い刃（刃と刃の間を、薄い色で埋める）。
            for (int i = Blades - 1; i > 0; i--)
            {
                float k = (i - 0.5f) / (Blades - 1f);
                facets.Open = new Facets.Pose(OnArm(OpenArm, 1f - 0.8f * k), Angle(k) + 1f);
                facets.Folded = new Facets.Pose(OnArm(FoldedArm, 1f - 0.8f * k), 24f, 0.3f);
                facets.Order = 1f - k;
                facets.Strength = 0.42f;
                facets.Depth = 0.10f + 0.006f * i;
                AddBlade(facets, 0.74f - 0.40f * k, 0.030f, false);
            }
            for (int i = Blades - 1; i >= 0; i--)
            {
                float k = i / (Blades - 1f);
                facets.Open = new Facets.Pose(OnArm(OpenArm, ArmAt(k)), Angle(k));
                facets.Folded = new Facets.Pose(OnArm(FoldedArm, ArmAt(k)), 30f, 0.34f);
                facets.Order = 1f - k;
                facets.Strength = 0.92f;
                facets.Depth = 0.05f + 0.006f * i;
                AddBlade(facets, BladeLengths[i], 0.056f - 0.006f * k, true);
            }
            // 雨覆い: 腕に沿う三角の升目。外向きの三角（明るい）と、その間の逆向きの三角（暗い）を交互に。
            const int tiles = 6;
            facets.Depth = 0.02f;
            for (int i = 0; i < tiles; i++)
            {
                float Along(int step) => 1f - 0.92f * step / tiles;
                float Turn(int step) => 14f - 96f * step / tiles;
                Vector2 Peak(int step, float high) => (OnArm(OpenArm, Along(step)) + OnArm(OpenArm, Along(step + 1))) * 0.5f
                    + Toward((Turn(step) + Turn(step + 1)) * 0.5f) * high;
                facets.Order = 0.15f + 0.6f * (1f - i / (float)tiles);
                facets.Open = new Facets.Pose(Vector2.zero);
                facets.Folded = new Facets.Pose(Vector2.zero, 0f, 0.3f);
                float high = 0.155f - 0.012f * i;
                AddTile(facets, OnArm(OpenArm, Along(i)), OnArm(OpenArm, Along(i + 1)), Peak(i, high), 0.84f, i % 2 == 0 ? 0.90f : 0.52f, 0.9f, true);
                if (i < tiles - 1)
                {
                    AddTile(facets, OnArm(OpenArm, Along(i + 1)), Peak(i, high), Peak(i + 1, high - 0.012f), 0.74f, 0.2f, 0.75f, false);
                }
            }
            // 腕の板（折れ線の 1 本ずつに、細い六角の板）と、その外の細い線。
            facets.Depth = -0.01f;
            for (int i = 1; i < OpenArm.Length; i++)
            {
                float half = new[] { 0.030f, 0.026f, 0.020f }[i - 1];
                float length = Vector2.Distance(OpenArm[i - 1], OpenArm[i]);
                Vector2 toward = OpenArm[i] - OpenArm[i - 1], kept = FoldedArm[i] - FoldedArm[i - 1];
                facets.Open = new Facets.Pose(OpenArm[i - 1], Mathf.Atan2(toward.y, toward.x) * Mathf.Rad2Deg);
                facets.Folded = new Facets.Pose(FoldedArm[i - 1], Mathf.Atan2(kept.y, kept.x) * Mathf.Rad2Deg, kept.magnitude / length);
                facets.Order = 0.2f * i;
                facets.Strength = 1f;
                var plate = new[]
                {
                    new Vector2(0.018f, 0f), new Vector2(0.05f, half), new Vector2(length - 0.05f, half), new Vector2(length - 0.018f, 0f),
                    new Vector2(length - 0.05f, -half * 0.5f), new Vector2(0.05f, -half * 0.5f),
                };
                facets.Triangle(plate[0], plate[1], plate[2], 1f);
                facets.Triangle(plate[0], plate[2], plate[3], 0.8f);
                facets.Triangle(plate[0], plate[3], plate[4], 0.35f);
                facets.Triangle(plate[0], plate[4], plate[5], 0.25f);
                facets.Outline(plate, 0.0024f, 0.9f);
                facets.Line(new Vector2(0.03f, half + 0.03f), new Vector2(length + (i == OpenArm.Length - 1 ? 0.08f : -0.02f), half + 0.03f), 0.0020f, 0.6f);
            }
            // 刃の先に浮くひし形（先へ行くほど小さい）と、刃をつなぐ折れ線。
            var joints = new Vector2[Blades];
            for (int i = 0; i < Blades; i++)
            {
                float k = i / (Blades - 1f);
                joints[i] = OnArm(OpenArm, ArmAt(k)) + Toward(Angle(k)) * BladeLengths[i] * 0.62f;
                if (i < 4)
                {
                    facets.Open = new Facets.Pose(OnArm(OpenArm, ArmAt(k)) + Toward(Angle(k)) * (BladeLengths[i] + 0.085f - 0.008f * i), Angle(k));
                    facets.Folded = new Facets.Pose(OnArm(FoldedArm, ArmAt(k)), 30f, 0.1f);
                    facets.Order = 1f;
                    facets.Depth = 0.03f;
                    float size = new[] { 0.040f, 0.030f, 0.023f, 0.018f }[i];
                    facets.Rhomb(Vector2.zero, size, size * 0.5f);
                }
            }
            facets.Open = new Facets.Pose(Vector2.zero);
            facets.Folded = new Facets.Pose(Vector2.zero, 0f, 0.2f);
            facets.Order = 0.8f;
            for (int i = 1; i < Blades; i++)
            {
                facets.Line(joints[i - 1], joints[i], 0.0018f, 0.45f);
            }
            // 付け根の六角形と、向きを 30 度ずらした 2 重の枠。
            facets.Folded = new Facets.Pose(Vector2.zero, 90f, 0.4f);
            facets.Order = 0f;
            facets.Depth = -0.03f;
            facets.Hexagon(0.062f);
            facets.Outline(Enumerable.Range(0, 6).Select(i => Toward(60f * i) * 0.084f).ToArray(), 0.0026f, 0.9f);
            facets.Outline(Enumerable.Range(0, 6).Select(i => Toward(60f * i + 30f) * 0.108f).ToArray(), 0.0017f, 0.45f);
            return facets.Build("Wing");
        }

        // 三角の升目 1 つ（中心へ縮めて、升目の間に細い隙間を空ける）。
        private static void AddTile(Facets facets, Vector2 a, Vector2 b, Vector2 c, float shrink, float tone, float strength, bool white)
        {
            Vector2 middle = (a + b + c) / 3f;
            var corners = new[] { a, b, c }.Select(corner => middle + (corner - middle) * shrink).ToArray();
            facets.Strength = strength;
            facets.Triangle(corners[0], corners[1], corners[2], tone);
            facets.Outline(corners, 0.0020f, white ? 0.8f : 0.6f, white);
        }

        // 散る羽根 1 枚（長さ 1、中心が原点、+X が先）: 1 本の軸に、斜めの平行四辺形を左右に 3 対（矢羽根の形）、先と根元にひし形。
        // もう 1 つの形は、かけらが 1 つずつ外へ離れて小さくなった形（消えるときに、羽根がほどける）。
        private static Mesh Plume()
        {
            var facets = new Facets();
            const int pairs = 3;
            float[] wide = { 0.135f, 0.165f, 0.130f };
            void Place(Vector2 center, Vector2 away, float spin)
            {
                facets.Open = new Facets.Pose(center);
                facets.Folded = new Facets.Pose(center + away, spin, 0.25f);
            }
            for (int i = 0; i < pairs; i++)
            {
                float from = -0.34f + 0.235f * i;
                for (int side = -1; side <= 1; side += 2)
                {
                    // 前の縁の側は細く明るく、後ろの縁の側は広く暗い（本物の羽根と同じで、左右で幅が違う）。
                    float width = wide[i] * (side > 0 ? 0.72f : 1f) * side;
                    const float slant = 0.17f, length = 0.195f;
                    Vector2 a = new Vector2(from, 0.014f * side), b = new Vector2(from + slant, width);
                    Vector2 c = new Vector2(from + slant + length * 0.92f, width * 0.90f), d = new Vector2(from + length, 0.014f * side);
                    Vector2 center = (a + b + c + d) * 0.25f;
                    facets.Order = i / (pairs - 1f);
                    Place(center, new Vector2(0.10f * (i - 1f), 0.24f * side), 45f * side);
                    a -= center;
                    b -= center;
                    c -= center;
                    d -= center;
                    facets.Triangle(a, b, d, side > 0 ? 0.98f : 0.34f);
                    facets.Triangle(b, c, d, side > 0 ? 0.84f : 0.14f);
                    facets.Line(b, c, 0.005f, 1f, side > 0);
                    facets.Line(a, b, 0.004f, 0.8f, side > 0);
                }
            }
            facets.Order = 1f;
            Place(new Vector2(0.46f, 0f), new Vector2(0.16f, 0f), 0f);
            facets.Rhomb(Vector2.zero, 0.095f, 0.045f);
            facets.Order = 0f;
            Place(Vector2.zero, Vector2.zero, 0f);
            facets.Line(new Vector2(-0.50f, 0f), new Vector2(0.36f, 0f), 0.006f, 1f);
            Place(new Vector2(-0.54f, 0f), new Vector2(-0.12f, 0f), 0f);
            facets.Rhomb(Vector2.zero, 0.035f, 0.020f);
            return facets.Build("Plume");
        }

        // 散るかけら: 細いひし形と三角。uv = 飛ぶ向き、color = (速さ, 大きさ, 回り方, 出る順)。
        private static Mesh ShardBurst()
        {
            var sheet = new Sheet();
            var random = new System.Random(77);
            const int count = 26;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + 0.8f * (float)random.NextDouble()) / count * Mathf.PI * 2f;
                var toward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var color = new Color((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                bool triangle = i % 3 == 0;
                Vector3[] corners = triangle
                    ? new[] { new Vector3(0.62f, 0f), new Vector3(-0.38f, 0.42f), new Vector3(-0.38f, -0.42f) }
                    : new[] { new Vector3(0.8f, 0f), new Vector3(0f, 0.24f), new Vector3(-0.8f, 0f), new Vector3(0f, -0.24f) };
                int first = sheet.Points.Count;
                foreach (Vector3 corner in corners)
                {
                    sheet.Add(corner, Vector3.back, toward, color);
                }
                for (int c = 2; c < corners.Length; c++)
                {
                    sheet.Triangles.AddRange(new[] { first, first + c - 1, first + c });
                }
            }
            return sheet.Build("Shards2D");
        }

        // ---------------------------------------------------------------- 魔法陣

        /// <summary>魔法陣の線を引く道具。uv = (角度 0〜1, 半径)、color.r = 白い芯、color.a = 明るさ。</summary>
        private sealed class Pen
        {
            private readonly Sheet _sheet = new Sheet();

            private int Point(float radius, float angle, float white, float bright)
            {
                var p = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                return _sheet.Add(p, Vector3.back, new Vector2(Mathf.Repeat(angle / (Mathf.PI * 2f), 1f), radius), new Color(white, 0f, 0f, bright));
            }

            private int Point(Vector2 p, float white, float bright)
            {
                return _sheet.Add(p, Vector3.back, new Vector2(Mathf.Repeat(Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2f), 1f), p.magnitude), new Color(white, 0f, 0f, bright));
            }

            /// <summary>輪の一部（度）。</summary>
            public void Arc(float inner, float outer, float from, float to, float white, float bright)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) / 4f));
                for (int i = 0; i < steps; i++)
                {
                    float a = Mathf.Lerp(from, to, i / (float)steps) * Mathf.Deg2Rad;
                    float b = Mathf.Lerp(from, to, (i + 1) / (float)steps) * Mathf.Deg2Rad;
                    Quad(Point(inner, a, white, bright), Point(outer, a, white, bright), Point(outer, b, white, bright), Point(inner, b, white, bright));
                }
            }

            public void Line(Vector2 from, Vector2 to, float width, float white, float bright)
            {
                Vector2 along = (to - from).normalized;
                Vector2 side = new Vector2(-along.y, along.x) * (width * 0.5f);
                const int steps = 6;
                for (int i = 0; i < steps; i++)
                {
                    Vector2 a = Vector2.Lerp(from, to, i / (float)steps);
                    Vector2 b = Vector2.Lerp(from, to, (i + 1) / (float)steps);
                    Quad(Point(a - side, white, bright), Point(a + side, white, bright), Point(b + side, white, bright), Point(b - side, white, bright));
                }
            }

            /// <summary>正多角形の線。</summary>
            public void Polygon(int sides, float radius, float turn, float width, float white, float bright)
            {
                for (int i = 0; i < sides; i++)
                {
                    Line(On(radius, turn + 360f * i / sides), On(radius, turn + 360f * (i + 1) / sides), width, white, bright);
                }
            }

            /// <summary>中を塗ったひし形（長さと幅。向きは中心から外）。</summary>
            public void Diamond(float radius, float angle, float length, float width, float white, float bright)
            {
                Vector2 center = On(radius, angle);
                Vector2 along = On(1f, angle);
                var side = new Vector2(-along.y, along.x);
                Quad(Point(center - along * length * 0.5f, white, bright), Point(center + side * width * 0.5f, white, bright),
                    Point(center + along * length * 0.5f, white, bright), Point(center - side * width * 0.5f, white, bright));
            }

            public Mesh Build(string name) => _sheet.Build(name);

            private void Quad(int a, int b, int c, int d)
            {
                _sheet.Triangles.AddRange(new[] { a, b, c, a, c, d });
            }

            public static Vector2 On(float radius, float degrees)
            {
                return new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * radius;
            }
        }

        // 外の輪: 3 つに切れた太い輪、切れ目のひし形、内側の細い輪、その間の目盛り（信号の符号のように、長さがまちまち）。
        private static Mesh OuterCircle()
        {
            var pen = new Pen();
            var random = new System.Random(20);
            for (int i = 0; i < 3; i++)
            {
                float start = 120f * i;
                pen.Arc(0.925f, 0.985f, start + 9f, start + 111f, 0f, 1f);
                pen.Arc(0.985f, 1.01f, start + 9f, start + 111f, 0.9f, 1f);
                pen.Diamond(0.965f, start, 0.22f, 0.12f, 1f, 1f);
                pen.Arc(1.05f, 1.09f, start + 38f, start + 82f, 0f, 1f);
            }
            pen.Arc(0.765f, 0.80f, 0f, 360f, 0.1f, 1f);
            for (int i = 0; i < 48; i++)
            {
                if (random.NextDouble() < 0.68)
                {
                    float angle = 7.5f * i;
                    float height = random.NextDouble() < 0.35 ? 0.085f : 0.045f;
                    pen.Arc(0.815f, 0.815f + height, angle, angle + (random.NextDouble() < 0.3 ? 5f : 3f), 0f, 0.95f);
                }
            }
            return pen.Build("CircleOuter");
        }

        // 真ん中: 30 度ずらした 2 つの六角形（結晶の核の断面）と、角の粒。
        private static Mesh HexagonCircle()
        {
            var pen = new Pen();
            pen.Polygon(6, 0.76f, 0f, 0.05f, 0.35f, 1f);
            pen.Polygon(6, 0.76f, 30f, 0.03f, 0f, 0.9f);
            for (int i = 0; i < 6; i++)
            {
                pen.Diamond(0.76f, 60f * i, 0.13f, 0.10f, 0.9f, 1f);
                pen.Line(Pen.On(0.66f, 60f * i + 30f), Pen.On(0.52f, 60f * i + 30f), 0.028f, 0f, 0.7f);
            }
            return pen.Build("CircleHexagon");
        }

        // 中の輪: 細い輪、3 つの弧、放射の目盛り、真ん中の結晶（ひし形の線と芯）。
        private static Mesh InnerCircle()
        {
            var pen = new Pen();
            pen.Arc(0.42f, 0.475f, 0f, 360f, 0.3f, 1f);
            for (int i = 0; i < 3; i++)
            {
                pen.Arc(0.545f, 0.585f, 120f * i + 20f, 120f * i + 85f, 0f, 1f);
            }
            for (int i = 0; i < 24; i++)
            {
                pen.Arc(0.355f, 0.395f, 15f * i, 15f * i + (i % 4 == 0 ? 7f : 3f), 0.1f, 0.8f);
            }
            Vector2 up = new Vector2(0f, 0.27f);
            Vector2 right = new Vector2(0.155f, 0f);
            pen.Line(up, right, 0.03f, 0.6f, 1f);
            pen.Line(right, -up, 0.03f, 0.6f, 1f);
            pen.Line(-up, -right, 0.03f, 0.6f, 1f);
            pen.Line(-right, up, 0.03f, 0.6f, 1f);
            pen.Diamond(0f, 90f, 0.24f, 0.12f, 1f, 1f);
            return pen.Build("CircleInner");
        }

        private static Mesh Ball()
        {
            var sheet = new Sheet();
            sheet.Grid(48, 28, (u, v) =>
            {
                float turn = u * Mathf.PI * 2f;
                float lift = (v - 0.5f) * Mathf.PI;
                var p = new Vector3(Mathf.Cos(turn) * Mathf.Cos(lift), Mathf.Sin(lift), Mathf.Sin(turn) * Mathf.Cos(lift));
                return (p, p, 1f);
            });
            return sheet.Build("Ball");
        }
    }
}
