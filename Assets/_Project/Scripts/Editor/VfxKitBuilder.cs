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
            kit.Gauge = Keep(kit, "Gauge", SandboxWireSceneBuilder.AimShaderName);
            kit.Gauge.SetFloat("_OccludedAlpha", 0.55f);

            kit.Crescent = Keep(kit, Crescent("Crescent", 215f, 0.52f, 0.22f));
            kit.Blade = Keep(kit, Crescent("Blade", 128f, 0.40f, 0.12f));
            kit.ThinCrescent = Keep(kit, Crescent("ThinCrescent", 240f, 0.13f, 0.10f));
            kit.Coil = Keep(kit, Coil("Coil", 1.4f, u => 1f, u => u - 0.5f, u => 0.15f));
            kit.RisingCoil = Keep(kit, Coil("RisingCoil", 2.1f, u => Mathf.Lerp(0.28f, 1f, Mathf.Pow(u, 1.5f)), u => u, u => Mathf.Lerp(0.06f, 0.13f, u)));
            kit.Funnel = Keep(kit, Funnel());
            kit.Bow = Keep(kit, Bow());
            kit.Ring = Keep(kit, Ring());
            kit.Strip = Keep(kit, Strip());
            kit.Wing = Keep(kit, WingFeathers());
            kit.WingFrame = Keep(kit, WingFrame());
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

        // ---------------------------------------------------------------- 光の翼（硬い骨組みと、そこから離れて浮く光の羽。docs/28 3.4）

        private static Vector2 Toward(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        /// <summary>
        /// 面と線だけで、幾何学の形を組み立てる道具。1 つの形は「開いた形」と「たたんだ形（散った形）」の 2 つの置き方を持ち、シェーダーがその間を動かす。
        /// color.r = 種類（WingOfLight.shader と同じ番号: 0 硬い面、0.25 縁の外のにじみ、0.5 光の羽の中、0.75 流れる光の粒、1 縁の線）、g = 開く順（0 先 → 1 後）、
        /// b = 濃さ、a = 羽の付け根 0 → 先 1。uv は、硬い面では x = 明るさ、羽の中では付け根からの長さと横の位置（メッシュの長さ）、線とにじみでは y = 横切る向き、
        /// 光の粒では x = 流れ始める時刻のずれ・y = 速さ（法線が、流れる向きと長さ）。
        /// </summary>
        private sealed class Facets
        {
            public const float Solid = 0f, Halo = 0.25f, Light = 0.5f, Photon = 0.75f, Edge = 1f;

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

                public Vector2 Turned(Vector2 p)
                {
                    Vector2 x = Toward(Degrees);
                    return (x * p.x + new Vector2(-x.y, x.x) * p.y) * Scale;
                }

                public Vector2 Of(Vector2 p) => At + Turned(p);
            }

            public Pose Open, Folded;
            public float Order, Strength = 1f, Depth;

            private int Point(Vector2 p, Vector2 uv, float kind, float depth, float along = 1f)
            {
                Vector2 open = Open.Of(p), folded = Folded.Of(p);
                _sheet.Others.Add(new Vector3(folded.x, folded.y, depth));
                return _sheet.Add(new Vector3(open.x, open.y, depth), Vector3.back, uv, new Color(kind, Order, Strength, along));
            }

            /// <summary>硬い面の三角（tone = 明るさ。0 濃い色 → 0.5 主な色 → 1 白）。</summary>
            public void Triangle(Vector2 a, Vector2 b, Vector2 c, float tone)
            {
                var uv = new Vector2(tone, 0.5f);
                int first = Point(a, uv, Solid, Depth);
                Point(b, uv, Solid, Depth);
                Point(c, uv, Solid, Depth);
                _sheet.Triangles.AddRange(new[] { first, first + 1, first + 2 });
            }

            /// <summary>ひし形の結晶（4 つの面）。+X が長い側。</summary>
            public void Rhomb(Vector2 center, float length, float half)
            {
                Vector2[] corners = { new Vector2(length, 0f), new Vector2(0f, half), new Vector2(-length, 0f), new Vector2(0f, -half) };
                float[] tones = { 1f, 0.8f, 0.5f, 0.66f };
                for (int i = 0; i < 4; i++)
                {
                    Triangle(center, center + corners[i], center + corners[(i + 1) % 4], tones[i]);
                }
            }

            /// <summary>
            /// 光の羽 1 枚（points は反時計回りの凸な形。+X が先、付け根が x = 0、先が x = length）: 光の粒でできた面と、縁の線、縁の外のにじみ。
            /// line は縁の線の太さの半分、halo はにじみの幅。
            /// </summary>
            public void Feather(IReadOnlyList<Vector2> points, float length, float line, float halo)
            {
                int first = _sheet.Points.Count;
                foreach (Vector2 p in points)
                {
                    Point(p, p, Light, Depth, Mathf.Clamp01(p.x / length));
                }
                for (int i = 1; i < points.Count - 1; i++)
                {
                    _sheet.Triangles.AddRange(new[] { first, first + i, first + i + 1 });
                }
                Around(points, line, line + halo, Halo, Depth - 0.002f, length);
                Around(points, -line, line, Edge, Depth - 0.004f, length);
            }

            // 形のふちに沿う帯（inner から outer まで。外が正）。uv.y = 0 内側 → 1 外側。角は、隣の辺の帯と同じ点を使う（切れ目が出ない）。
            private void Around(IReadOnlyList<Vector2> points, float inner, float outer, float kind, float depth, float length)
            {
                int first = _sheet.Points.Count;
                int n = points.Count;
                for (int i = 0; i <= n; i++)
                {
                    Vector2 p = points[i % n];
                    Vector2 a = (p - points[(i + n - 1) % n]).normalized, b = (points[(i + 1) % n] - p).normalized;
                    var na = new Vector2(a.y, -a.x);
                    var nb = new Vector2(b.y, -b.x);
                    Vector2 miter = (na + nb).normalized;
                    miter /= Mathf.Max(0.45f, Vector2.Dot(miter, nb));
                    float along = Mathf.Clamp01(p.x / length);
                    Point(p + miter * inner, new Vector2(1f, 0f), kind, depth, along);
                    Point(p + miter * outer, new Vector2(1f, 1f), kind, depth, along);
                    if (i > 0)
                    {
                        int k = first + i * 2;
                        _sheet.Triangles.AddRange(new[] { k - 2, k - 1, k, k, k - 1, k + 1 });
                    }
                }
            }

            /// <summary>流れる光の粒（ひし形）: at から away だけ流れて消えるのをくり返す。phase は始まりのずれ（0〜1）、speed は 1 秒に何回流れるか。</summary>
            public void Speck(Vector2 at, Vector2 away, float size, float phase, float speed)
            {
                Vector2 center = Open.Of(at), travel = Open.Turned(away);
                Vector2[] corners = { new Vector2(size, 0f), new Vector2(0f, size * 0.62f), new Vector2(-size, 0f), new Vector2(0f, -size * 0.62f) };
                int first = _sheet.Points.Count;
                foreach (Vector2 corner in corners)
                {
                    Vector2 p = center + Open.Turned(corner);
                    // もう 1 つの形は、粒の真ん中（シェーダーが、ここへ縮めて消す）。
                    _sheet.Others.Add(new Vector3(center.x, center.y, Depth - 0.006f));
                    _sheet.Add(new Vector3(p.x, p.y, Depth - 0.006f), new Vector3(travel.x, travel.y, 0f), new Vector2(phase, speed), new Color(Photon, Order, Strength, 1f));
                }
                _sheet.Triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            public Mesh Build(string name) => _sheet.Build(name);
        }

        // 羽 1 枚の形（付け根が原点、+X が先、長さ 1・幅 1 のときの割合）: 付け根は細く、3 割の所がいちばん広い。先と付け根は、どちらも同じ角度で斜めに切り落とす。
        private static Vector2[] FeatherShape(float length, float width)
        {
            Vector2 At(float u, float v) => new Vector2(u * length, v * width);
            return new[] { At(0f, -0.16f), At(0.20f, -0.5f), At(0.80f, -0.26f), At(1f, 0.34f), At(0.24f, 0.5f), At(0.05f, 0.30f) };
        }

        // 骨組み（足 1 つに 1 本。付け根が原点、+X が後ろ、+Y が上）: 「く」の字に折れた硬い刃と、下へ短く伸びる刃。付け根に光るひし形。羽は付けない（羽は WingFeathers を離して浮かせる）。
        private static Mesh WingFrame()
        {
            var facets = new Facets { Depth = 0f };
            void Blade(Vector2 from, Vector2 to, float wideFrom, float wideTo, float order)
            {
                // 稜線で 2 つの面に分ける: 上は白、下は濃い色。
                Vector2 along = (to - from).normalized;
                var up = new Vector2(-along.y, along.x);
                facets.Open = new Facets.Pose(Vector2.zero);
                facets.Folded = new Facets.Pose(Vector2.zero, -24f, 0.25f);
                facets.Order = order;
                Vector2 a = from + up * wideFrom * 0.62f, b = to + up * wideTo * 0.62f, c = to - up * wideTo * 0.38f, d = from - up * wideFrom * 0.38f;
                facets.Triangle(a, b, from, 1f);
                facets.Triangle(b, to, from, 1f);
                facets.Triangle(from, to, d, 0.30f);
                facets.Triangle(to, c, d, 0.18f);
            }
            var elbow = new Vector2(0.155f, 0.265f);
            Blade(new Vector2(0.035f, 0.055f), elbow, 0.052f, 0.066f, 0f);
            Blade(elbow + new Vector2(0.012f, 0.010f), new Vector2(0.50f, 0.425f), 0.066f, 0.004f, 0.35f);
            Blade(new Vector2(0.055f, -0.012f), new Vector2(0.285f, -0.105f), 0.050f, 0.003f, 0.2f);
            facets.Open = new Facets.Pose(Vector2.zero, 45f);
            facets.Folded = new Facets.Pose(Vector2.zero, 225f, 0.3f);
            facets.Order = 0f;
            facets.Depth = -0.02f;
            facets.Rhomb(Vector2.zero, 0.058f, 0.058f);
            return facets.Build("WingFrame");
        }

        // 光の羽 1 組（3 枚。真ん中の羽の付け根が原点、+X が先）。上の組と下の組は、同じ形を大きさと向きを変えて置く（WingPainter）。
        private static Mesh WingFeathers()
        {
            var facets = new Facets();
            Vector2[] roots = { new Vector2(0.105f, 0.125f), Vector2.zero, new Vector2(-0.075f, -0.125f) };
            float[] degrees = { 15f, 0f, -16f };
            float[] lengths = { 0.74f, 0.60f, 0.42f };
            float[] widths = { 0.135f, 0.125f, 0.110f };
            for (int i = 0; i < 3; i++)
            {
                facets.Open = new Facets.Pose(roots[i], degrees[i]);
                // たたんだ形は、骨組みの付け根の側の 1 点。そこから、光が放たれるように伸びる。
                facets.Folded = new Facets.Pose(new Vector2(-0.22f, -0.10f), degrees[i], 0.08f);
                facets.Order = 0.45f + 0.25f * i;
                facets.Strength = 1f;
                facets.Depth = 0.03f * i;
                facets.Feather(FeatherShape(lengths[i], widths[i]), lengths[i], 0.0110f, 0.060f);
                // 羽の先から離れて流れていく粒。
                int specks = 5 - i;
                for (int k = 0; k < specks; k++)
                {
                    float spread = Mathf.Repeat(k * 0.618f + i * 0.31f, 1f);
                    facets.Speck(new Vector2(lengths[i] * Mathf.Lerp(0.55f, 0.98f, spread), widths[i] * Mathf.Lerp(-0.45f, 0.5f, Mathf.Repeat(k * 0.382f + 0.2f, 1f))),
                        new Vector2(0.30f, 0.02f * (k % 3 - 1)), Mathf.Lerp(0.016f, 0.030f, Mathf.Repeat(k * 0.7549f, 1f)), Mathf.Repeat(k * 0.618f + i * 0.4f, 1f), Mathf.Lerp(0.75f, 1.15f, spread));
                }
            }
            return facets.Build("Wing");
        }

        // 散る羽根 1 枚（長さ 1、中心が原点、+X が先）: 翼の羽と同じ、光の板。もう 1 つの形では、小さく縮む（消えるときは、光の粒にほどける）。
        private static Mesh Plume()
        {
            const float length = 0.86f;
            var facets = new Facets { Open = new Facets.Pose(new Vector2(-0.5f * length, 0f)), Folded = new Facets.Pose(new Vector2(-0.3f * length, 0f), 0f, 0.6f) };
            facets.Feather(FeatherShape(length, 0.25f), length, 0.021f, 0.085f);
            facets.Order = 1f;
            for (int k = 0; k < 4; k++)
            {
                facets.Speck(new Vector2(length * (0.3f + 0.2f * k), 0.06f * (k % 2 == 0 ? 1f : -1f)), new Vector2(0.16f, 0.22f * (k % 2 == 0 ? 1f : -1f)), 0.034f, k * 0.27f, 0.9f);
            }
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
