using System.Collections.Generic;
using System.Linq;
using Airerage.Runtime.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Characters
{
    /// <summary>
    /// JUGGERNAUT が技で使う物のプレハブを作る（docs/13 3.42）: 空中横の砲弾・フラックの砲弾・地雷・重輸送ヘリコプター。形と絵は
    /// tools/characters/juggernaut_arms の道具が書き出す。材質は戦車と同じ Airerage/CharacterLit。シーンのビルダー（SandboxWireSceneBuilder の
    /// CreateJuggernautEffects）が、JuggernautEffectsView の見本として置く。
    /// </summary>
    internal static class JuggernautArmsBuilder
    {
        private const string Folder = CharacterModelImport.ModelFolder + "JuggernautArms/";
        private const string ModelPath = Folder + "JuggernautArms.fbx";

        // ローターの中心（FBX の部品の原点。tools/characters/juggernaut_arms/design.py の FRONT_HUB・REAR_HUB）と半径。
        private static readonly Vector3 FrontHub = new Vector3(1.78f, 3.13f, 0f);
        private static readonly Vector3 RearHub = new Vector3(-1.86f, 3.6f, 0f);
        private const float RotorRadius = 2.55f;

        // 地雷の足の付け根（足の部品の原点）。
        private static readonly Vector3 LegPin = new Vector3(0.26f, -0.046f, 0f);

        public static string ShellPath => Folder + "CannonShell.prefab";

        public static string FlakPath => Folder + "FlakShell.prefab";

        public static string MinePath => Folder + "Mine.prefab";

        public static string HelicopterPath => Folder + "Helicopter.prefab";

        [MenuItem("Airerage/キャラクター/JUGGERNAUT の砲弾・地雷・ヘリコプターのプレハブを作り直す")]
        public static void Build()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (source == null)
            {
                throw new System.InvalidOperationException($"{ModelPath} が読み込めない（Git LFS を取り込んだか確かめる）");
            }
            Dictionary<string, Mesh> meshes = source.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name, f => f.sharedMesh);
            Material material = LoadMaterial();

            GameObject Part(string mesh, Transform parent, Vector3 position, bool shadows = true, string name = null)
            {
                var go = new GameObject(name ?? mesh);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = position;
                go.AddComponent<MeshFilter>().sharedMesh = meshes[mesh];
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return go;
            }

            SaveAs(ShellPath, "CannonShell", root =>
            {
                Part("Shell", root.transform, Vector3.zero, shadows: false);
                Trail(root.transform, new Color(1f, 0.72f, 0.34f), 0.2f, 0.3f);
            });
            SaveAs(FlakPath, "FlakShell", root =>
            {
                Part("Flak", root.transform, Vector3.zero, shadows: false);
                Trail(root.transform, new Color(0.86f, 0.86f, 0.84f), 0.34f, 0.26f);
            });
            SaveAs(MinePath, "Mine", root =>
            {
                Part("Mine", root.transform, Vector3.zero, name: "Body");
                GameObject lamp = Part("Lamp", root.transform, new Vector3(0f, 0.15f, 0f), shadows: false);
                var legs = new Transform[4];
                for (int i = 0; i < legs.Length; i++)
                {
                    var mount = new GameObject("LegMount" + i).transform;
                    mount.SetParent(root.transform, false);
                    mount.localRotation = Quaternion.Euler(0f, 90f * i, 0f);
                    legs[i] = Part("MineLeg", mount, LegPin, name: "Leg").transform;
                }
                root.AddComponent<LimpetMineView>().Configure(legs, lamp.GetComponent<Renderer>());
            });
            SaveAs(HelicopterPath, "Helicopter", root =>
            {
                var air = new GameObject("Air").transform;
                air.SetParent(root.transform, false);
                air.localPosition = new Vector3(0f, CarrierHelicopterView.CenterY, 0f);
                Vector3 down = Vector3.down * CarrierHelicopterView.CenterY;
                Part("Heli", air, down, name: "Body");
                Transform front = Part("RotorFront", air, FrontHub + down).transform;
                Transform rear = Part("RotorRear", air, RearHub + down).transform;
                Transform frame = Part("Frame", root.transform, new Vector3(0f, 0.16f, 0f)).transform;
                var up = new Transform[4];
                var low = new Transform[4];
                for (int i = 0; i < 4; i++)
                {
                    up[i] = Part("StrapUp", root.transform, Vector3.zero, name: "StrapUp" + i).transform;
                    low[i] = Part("StrapLow", root.transform, Vector3.zero, name: "StrapLow" + i).transform;
                }
                Renderer[] painted = root.GetComponentsInChildren<MeshRenderer>(true);
                var discs = new Transform[2];
                var rings = new Renderer[2];
                for (int i = 0; i < 2; i++)
                {
                    discs[i] = Disc("Blur" + i, air, (i == 0 ? FrontHub : RearHub) + down + Vector3.up * 0.07f, BlurMesh(), out _);
                    Disc("Ring", discs[i], Vector3.zero, RingMesh(), out rings[i]);
                }
                var view = root.AddComponent<CarrierHelicopterView>();
                view.Configure(air, frame, front, rear, discs, rings, up, low, painted);
                view.Render(Vector3.zero, 1, true, 0f);
            });
            AssetDatabase.SaveAssets();
        }

        private static void SaveAs(string path, string name, System.Action<GameObject> fill)
        {
            var root = new GameObject(name);
            try
            {
                fill(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // 砲弾の後ろに残る、細くなって消える筋（曳光・煙）。
        private static void Trail(Transform parent, Color color, float seconds, float width)
        {
            var go = new GameObject("Trail");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(-0.42f, 0f, 0f);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            trail.time = seconds;
            trail.minVertexDistance = 0.15f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, width), new Keyframe(0.35f, width * 0.8f), new Keyframe(1f, 0f));
            trail.numCapVertices = 2;
            trail.alignment = LineAlignment.View;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.Lerp(color, Color.white, 0.55f), 0f), new GradientColorKey(color, 0.3f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.3f, 0.4f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
        }

        private static Transform Disc(string name, Transform parent, Vector3 position, Mesh mesh, out Renderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            renderer = r;
            return go.transform;
        }

        // 羽の回った跡: 羽の通った所（3 か所）が少し濃い、薄い灰色の円。先の端は黄色の細い輪。
        private static Mesh BlurMesh()
        {
            return Annulus("RotorBlur", new[] { 0.45f, 0.8f, 2.36f, 2.37f, RotorRadius }, (ring, turn) =>
            {
                float sweep = Mathf.Pow(Mathf.Repeat(turn * 3f, 1f), 2.2f);
                return ring switch
                {
                    0 => new Color(0.1f, 0.11f, 0.11f, 0f),
                    1 => new Color(0.1f, 0.11f, 0.11f, 0.1f + 0.2f * sweep),
                    2 => new Color(0.1f, 0.11f, 0.11f, 0.07f + 0.16f * sweep),
                    3 => new Color(0.95f, 0.76f, 0.14f, 0.16f + 0.22f * sweep),
                    _ => new Color(0.95f, 0.76f, 0.14f, 0.1f + 0.15f * sweep),
                };
            });
        }

        // プレイヤーの色の輪（色は CarrierHelicopterView が材質の _Color で掛ける）。
        private static Mesh RingMesh() => Annulus("RotorRing", new[] { 2.1f, 2.2f, 2.3f },
            (ring, turn) => new Color(1f, 1f, 1f, (ring == 1 ? 0.3f : 0.16f) + 0.2f * Mathf.Pow(Mathf.Repeat(turn * 3f, 1f), 2.2f)));

        private static Mesh Annulus(string name, float[] radii, System.Func<int, float, Color> color)
        {
            const int Segments = 72;
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (int r = 0; r < radii.Length; r++)
            {
                for (int s = 0; s <= Segments; s++)
                {
                    float turn = s / (float)Segments;
                    float angle = turn * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * radii[r], -0.055f * radii[r] / RotorRadius, Mathf.Sin(angle) * radii[r]));
                    Color c = color(r, turn);
                    // 網の色は変換されないので、リニアにしておく。
                    colors.Add(new Color(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b), c.a));
                    if (r > 0 && s > 0)
                    {
                        int b = r * (Segments + 1) + s;
                        int a = b - Segments - 1;
                        triangles.AddRange(new[] { a - 1, a, b, a - 1, b, b - 1 });
                    }
                }
            }
            string path = Folder + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Material LoadMaterial()
        {
            string path = Folder + "JuggernautArms.mat";
            Shader shader = Shader.Find("Airerage/CharacterLit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            foreach ((string slot, string kind) in new[] { ("_BaseMap", "Base"), ("_PaintMap", "Paint"), ("_MaskMap", "Mask"), ("_BumpMap", "Normal") })
            {
                string texturePath = $"{Folder}JuggernautArms_{kind}.png";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                if (texture == null)
                {
                    throw new System.InvalidOperationException($"{texturePath} が読み込めない（Git LFS を取り込んだか確かめる）");
                }
                material.SetTexture(slot, texture);
            }
            material.SetFloat("_Gear", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
