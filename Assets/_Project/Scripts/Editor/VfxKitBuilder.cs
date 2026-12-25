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
            kit.Wings.SetTexture("_Noise", noise);
            kit.Shards = Keep(kit, "Shards", "Airerage/WindShards");
            kit.Circle = Keep(kit, "Circle", "Airerage/ResonanceCircle");
            kit.Wire = Keep(kit, "Wire", "Airerage/ResonanceWire");
            kit.Film = Keep(kit, "Film", "Airerage/ResonanceFilm");
            kit.Glow = Keep(kit, "Glow", "Airerage/ResonanceGlow");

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

        // 前の縁の骨: 付け根 → 手首 → 手の先。開いた形とたたんだ形。
        private static readonly Vector2[] OpenArm = { new Vector2(0f, 0f), new Vector2(0.10f, 0.20f), new Vector2(0.22f, 0.36f), new Vector2(0.40f, 0.42f), new Vector2(0.56f, 0.43f) };
        private static readonly Vector2[] FoldedArm = { new Vector2(0f, 0f), new Vector2(0.03f, 0.16f), new Vector2(0.10f, 0.26f), new Vector2(0.20f, 0.24f), new Vector2(0.28f, 0.17f) };

        // 骨の上の点（t は 0 = 付け根 → 1 = 手の先。なめらかな曲線）。
        private static Vector2 OnArm(Vector2[] arm, float t)
        {
            float x = Mathf.Clamp01(t) * (arm.Length - 1);
            int i = Mathf.Min((int)x, arm.Length - 2);
            float k = x - i;
            Vector2 a = arm[Mathf.Max(0, i - 1)], b = arm[i], c = arm[i + 1], d = arm[Mathf.Min(arm.Length - 1, i + 2)];
            return 0.5f * (2f * b + (c - a) * k + (2f * a - 5f * b + 4f * c - d) * k * k + (3f * b - a - 3f * c + d) * k * k * k);
        }

        private static Vector2 Toward(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        // 羽根 1 枚。付け根 root から angle（度）へ length 伸び、curl の分だけ前の縁の側へ反る。先は片側へ流した剣先。
        private static Vector3 OnFeather(Vector2 root, float angle, float length, float half, float curl, float depth, float u, float v)
        {
            Vector2 along = Toward(angle);
            var side = new Vector2(-along.y, along.x);
            // 付け根は細い軸、先の 3 分の 2 あたりがいちばん広く、そこから鋭くとがる。
            float width = half * Mathf.Pow(Smooth(-0.12f, 0.42f, u), 0.8f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(u, 3.2f)), 0.85f);
            Vector2 point = root + along * (u * length) + side * (curl * length * u * u + (v - 0.5f) * 2f * width + half * 0.9f * Mathf.Pow(u, 6f));
            return new Vector3(point.x, point.y, depth + 0.10f * u * u);
        }

        private struct Feather
        {
            public float At, FoldedAt, Angle, FoldedAngle, Length, FoldedLength, Half, Curl, Depth, Order, Layer;
        }

        private static void AddFeather(Sheet sheet, in Feather f)
        {
            Feather w = f;
            Vector2 open = OnArm(OpenArm, w.At), folded = OnArm(FoldedArm, w.FoldedAt);
            int first = sheet.Points.Count;
            sheet.Grid(20, 4, (u, v) => (OnFeather(open, w.Angle, w.Length, w.Half, w.Curl, w.Depth, u, v), Vector3.back, 1f));
            for (int i = 0; i <= 20; i++)
            {
                for (int j = 0; j <= 4; j++)
                {
                    sheet.Others.Add(OnFeather(folded, w.FoldedAngle, w.FoldedLength, w.Half * 0.8f, w.Curl * 0.4f, w.Depth, i / 20f, j / 4f));
                }
            }
            for (int i = first; i < sheet.Points.Count; i++)
            {
                sheet.Colors[i] = new Color(0f, w.Order, w.Layer, Smooth(0f, 0.05f, sheet.Uvs[i].x));
            }
        }

        // 骨に沿う光の線（offset は骨から羽根の側へのずれ、from〜to は骨の上の範囲）。
        private static void AddArmLine(Sheet sheet, float from, float to, float half, float offset, float bright)
        {
            const int steps = 26;
            int first = sheet.Points.Count;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float t = Mathf.Lerp(from, to, u);
                float width = half * Mathf.Pow(Hump(0.06f + 0.9f * u, 0.6f), 1f);
                for (int j = 0; j <= 1; j++)
                {
                    float side = (j - 0.5f) * 2f;
                    Vector2 At(Vector2[] arm)
                    {
                        Vector2 along = (OnArm(arm, t + 0.02f) - OnArm(arm, t - 0.02f)).normalized;
                        var up = new Vector2(-along.y, along.x);
                        return OnArm(arm, t) + up * (side * width - offset);
                    }
                    Vector2 open = At(OpenArm), folded = At(FoldedArm);
                    sheet.Add(new Vector3(open.x, open.y, -0.03f), Vector3.back, new Vector2(u, j), new Color(0.5f, 0.35f * u, bright, 1f));
                    sheet.Others.Add(new Vector3(folded.x, folded.y, -0.03f));
                }
            }
            for (int i = 0; i < steps; i++)
            {
                int a = first + i * 2;
                sheet.Triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
            }
        }

        // 結晶（細長いひし形。4 つの面で明るさを変える）。
        private static void AddCrystal(Sheet sheet, Vector2 open, Vector2 folded, float degrees, float length, float half, float order)
        {
            Vector2 along = Toward(degrees);
            var side = new Vector2(-along.y, along.x);
            Vector2[] corners = { along * length, side * half, along * (-length * 0.62f), side * -half };
            float[] shade = { 1f, 0.55f, 0.15f, 0.7f };
            for (int i = 0; i < 4; i++)
            {
                int first = sheet.Points.Count;
                foreach (Vector2 corner in new[] { Vector2.zero, corners[i], corners[(i + 1) % 4] })
                {
                    Vector2 p = open + corner, q = folded + corner;
                    sheet.Add(new Vector3(p.x, p.y, -0.05f), Vector3.back, new Vector2(shade[i], 0.5f), new Color(1f, order, 1f, 1f));
                    sheet.Others.Add(new Vector3(q.x, q.y, -0.05f));
                }
                sheet.Triangles.AddRange(new[] { first, first + 1, first + 2 });
            }
        }

        // 光の翼 1 枚（付け根が原点、+X が先、+Y が前の縁の側）: 風切り羽 9 枚・次列風切 7 枚・雨覆 8 枚を奥から重ね、前の縁に 2 本の光の線、
        // 手首に結晶、付け根に切れ目のある輪を置く。鳥の翼と同じ順（長い羽根ほど外・奥、短い羽根ほど付け根・手前）。
        private static Mesh Wing()
        {
            var sheet = new Sheet();
            const int primaries = 9, secondaries = 7, coverts = 8;
            for (int i = secondaries - 1; i >= 0; i--)
            {
                float k = i / (secondaries - 1f);                                   // 0 = 手首の側、1 = 付け根の側
                AddFeather(sheet, new Feather
                {
                    At = Mathf.Lerp(0.66f, 0.12f, k), FoldedAt = Mathf.Lerp(0.66f, 0.12f, k), Angle = Mathf.Lerp(-34f, -92f, k), FoldedAngle = Mathf.Lerp(-66f, -96f, k),
                    Length = Mathf.Lerp(0.56f, 0.26f, k), FoldedLength = Mathf.Lerp(0.46f, 0.22f, k), Half = Mathf.Lerp(0.074f, 0.056f, k), Curl = 0.16f, Depth = 0.05f + 0.006f * i,
                    Order = 0.35f * (1f - k), Layer = 0.72f,
                });
            }
            for (int i = primaries - 1; i >= 0; i--)
            {
                float k = i / (primaries - 1f);                                     // 0 = いちばん外（前の縁）、1 = 手首の側
                AddFeather(sheet, new Feather
                {
                    At = Mathf.Lerp(1f, 0.68f, k), FoldedAt = Mathf.Lerp(1f, 0.68f, k), Angle = Mathf.Lerp(24f, -32f, Mathf.Pow(k, 0.92f)), FoldedAngle = Mathf.Lerp(-44f, -64f, k),
                    Length = (0.80f - 0.20f * k - 0.10f * Mathf.Pow(1f - k, 6f)) * 0.98f, FoldedLength = Mathf.Lerp(0.72f, 0.5f, k), Half = Mathf.Lerp(0.062f, 0.076f, k),
                    Curl = Mathf.Lerp(0.20f, 0.14f, k), Depth = 0.08f + 0.006f * i, Order = Mathf.Lerp(1f, 0.4f, k), Layer = 1f,
                });
            }
            for (int i = coverts - 1; i >= 0; i--)
            {
                float k = i / (coverts - 1f);
                AddFeather(sheet, new Feather
                {
                    At = Mathf.Lerp(0.98f, 0.16f, k), FoldedAt = Mathf.Lerp(0.98f, 0.16f, k), Angle = Mathf.Lerp(8f, -80f, k), FoldedAngle = Mathf.Lerp(-50f, -88f, k),
                    Length = Mathf.Lerp(0.27f, 0.15f, k), FoldedLength = Mathf.Lerp(0.24f, 0.13f, k), Half = Mathf.Lerp(0.044f, 0.044f, k), Curl = 0.14f, Depth = 0.01f + 0.002f * i,
                    Order = Mathf.Lerp(0.8f, 0.1f, k), Layer = 0.9f,
                });
            }
            AddArmLine(sheet, 0f, 1f, 0.017f, 0f, 1f);
            AddArmLine(sheet, 0.10f, 0.86f, 0.006f, 0.042f, 0.8f);
            AddCrystal(sheet, OnArm(OpenArm, 0.62f) + new Vector2(0.004f, 0.012f), OnArm(FoldedArm, 0.62f), 62f, 0.075f, 0.024f, 0.3f);
            AddCrystal(sheet, OnArm(OpenArm, 1f) + new Vector2(0.03f, 0.045f), OnArm(FoldedArm, 1f) + new Vector2(0.03f, 0.03f), 40f, 0.042f, 0.014f, 0.8f);
            AddCrystal(sheet, OnArm(OpenArm, 0.30f) + new Vector2(-0.045f, 0.03f), OnArm(FoldedArm, 0.30f) + new Vector2(-0.03f, 0.02f), 96f, 0.036f, 0.012f, 0.15f);
            // 付け根の輪: 切れ目のある弧を 2 重に。
            foreach ((float radius, float half, float from, float to) in new[] { (0.105f, 0.006f, -40f, 150f), (0.105f, 0.006f, 176f, 290f), (0.142f, 0.0035f, 10f, 116f), (0.142f, 0.0035f, 200f, 262f) })
            {
                const int steps = 24;
                int first = sheet.Points.Count;
                for (int i = 0; i <= steps; i++)
                {
                    Vector2 out01 = Toward(Mathf.Lerp(from, to, i / (float)steps));
                    for (int j = 0; j <= 1; j++)
                    {
                        Vector2 p = out01 * (radius + (j - 0.5f) * 2f * half);
                        sheet.Add(new Vector3(p.x, p.y, -0.02f), Vector3.back, new Vector2(i / (float)steps, j), new Color(0.5f, 0f, 0.75f, 1f));
                        sheet.Others.Add(new Vector3(p.x * 0.6f, p.y * 0.6f, -0.02f));
                    }
                }
                for (int i = 0; i < steps; i++)
                {
                    int a = first + i * 2;
                    sheet.Triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                }
            }
            return sheet.Build("Wing");
        }

        // 舞う羽根 1 枚（光の翼と同じ材質で描く）。
        private static Mesh Plume()
        {
            var sheet = new Sheet();
            sheet.Grid(12, 4, (u, v) => (OnFeather(Vector2.zero, 0f, 1f, 0.13f, 0.18f, 0f, u, v), Vector3.back, 1f));
            for (int i = 0; i < sheet.Points.Count; i++)
            {
                sheet.Colors[i] = new Color(0f, 0f, 1f, 1f);
                sheet.Others.Add(sheet.Points[i]);
            }
            return sheet.Build("Plume");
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
