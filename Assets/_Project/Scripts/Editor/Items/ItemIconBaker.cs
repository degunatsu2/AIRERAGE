using System.Collections.Generic;
using System.IO;
using Airerage.Core.Items;
using Airerage.Runtime.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Airerage.Editor.Items
{
    /// <summary>
    /// アイテムの 3D モデル（Resources/ItemModels）から、HUD・メニューのアイコン（Resources/ItemIcons/&lt;ItemId&gt;.png、256 ピクセル）を焼く（docs/20 10 章）。
    /// 斜め上の手前から（モデルの右手前）、左上の手前からの光と ItemLit のスタジオの映り込みで撮る。背景は透明。
    /// 透明は黒と白の背景で 2 回撮って差から求める（半透明のガラスも正しく透ける）。どの背景の上でも形が読めるように、暗い縁取りを付ける。
    /// 2 倍の大きさで撮って縮める（ふちのギザギザを消す）。材質 ItemLit.mat・ItemGlass.mat がなければここで作る。
    /// バッチモード: -executeMethod Airerage.Editor.Items.ItemIconBaker.BakeAll
    /// </summary>
    public static class ItemIconBaker
    {
        public const string IconFolder = "Assets/_Project/Resources/ItemIcons/";
        public const string LitMaterialPath = ItemModelImport.ModelFolder + "ItemLit.mat";
        public const string GlassMaterialPath = ItemModelImport.ModelFolder + "ItemGlass.mat";
        public const int IconSize = 256;
        private const int Supersample = 2;
        private const string SnapshotFolder = "Logs/Snapshots/";

        // 撮る向き（モデルの右手前・少し上から）と、光の向き（左上の手前から当たる）。Blender の下見（tools/items）と同じ向き。
        private static readonly Vector3 ViewFrom = new Vector3(1.6f, 1.5f, -3.2f);
        private static readonly Vector3 LightTravel = new Vector3(0.55f, -0.75f, 0.5f);
        // 縁取り（撮った大きさでのピクセル）と色。
        private const float OutlineRadius = 7f;
        private static readonly Color OutlineColor = new Color(0.04f, 0.045f, 0.07f, 0.9f);

        [MenuItem("Airerage/Items/Bake Item Icons")]
        public static void BakeAll()
        {
            // 撮るために空のシーンを開く（開いているシーンの変更は先に保存を聞く）。
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            EnsureMaterials();
            Directory.CreateDirectory(IconFolder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera camera = CreateStudio();
            var baked = new List<ItemId>();
            var icons = new List<(ItemId id, Color32[] pixels)>();
            for (int i = 0; i < ItemCatalog.Count; i++)
            {
                ItemId id = ItemCatalog.At(i);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ItemModelImport.ModelFolder + id + ".fbx");
                if (model == null)
                {
                    continue;
                }
                Color32[] pixels = Bake(camera, model);
                string path = IconFolder + id + ".png";
                var texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                baked.Add(id);
                icons.Add((id, pixels));
            }
            AssetDatabase.Refresh();
            foreach (ItemId id in baked)
            {
                AssetDatabase.ImportAsset(IconFolder + id + ".png", ImportAssetOptions.ForceUpdate);
            }
            WriteSheet(icons);
            Debug.Log($"[ItemIconBaker] {baked.Count} 個のアイコンを焼いた: {string.Join(", ", baked)}");
            PreviewWorld();
        }

        /// <summary>材質（ItemLit.mat・ItemGlass.mat）がなければ作る。</summary>
        public static void EnsureMaterials()
        {
            Directory.CreateDirectory(ItemModelImport.ModelFolder);
            EnsureMaterial(LitMaterialPath, "Airerage/ItemLit");
            EnsureMaterial(GlassMaterialPath, "Airerage/ItemGlass");
        }

        private static void EnsureMaterial(string path, string shaderName)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
            {
                return;
            }
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new System.InvalidOperationException($"シェーダー {shaderName} が見つからない（Assets/_Project/Shaders）。");
            }
            var material = new Material(shader) { enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssets();
        }

        private static Camera CreateStudio()
        {
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            var ambient = new SphericalHarmonicsL2();
            ambient.AddAmbientLight(new Color(0.42f, 0.44f, 0.5f));
            RenderSettings.ambientProbe = ambient;

            var lightObject = new GameObject("Key");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.None;
            lightObject.transform.rotation = Quaternion.LookRotation(LightTravel.normalized);

            var cameraObject = new GameObject("IconCamera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 20f;
            cameraObject.transform.position = ViewFrom.normalized * 6f;
            cameraObject.transform.LookAt(Vector3.zero);
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            return camera;
        }

        // 1 個を撮る: 置く → 収まる大きさに合わせる → 黒と白の背景で撮る → 透明を求める → 縁取り → 縮める。
        private static Color32[] Bake(Camera camera, GameObject model)
        {
            GameObject instance = Object.Instantiate(model);
            try
            {
                MeshRenderer renderer = instance.GetComponentInChildren<MeshRenderer>();
                MeshFilter filter = instance.GetComponentInChildren<MeshFilter>();
                renderer.sharedMaterials = ItemModelsMaterials(filter.sharedMesh);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                Frame(camera, renderer.bounds);
                int size = IconSize * Supersample;
                Color[] black = Shoot(camera, size, Color.black);
                Color[] white = Shoot(camera, size, Color.white);
                Color[] large = Composite(black, white, size);
                return Downsample(large, size);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static Material[] ItemModelsMaterials(Mesh mesh)
        {
            var lit = AssetDatabase.LoadAssetAtPath<Material>(LitMaterialPath);
            var glass = AssetDatabase.LoadAssetAtPath<Material>(GlassMaterialPath);
            var materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = i == 1 ? glass : lit;
            }
            return materials;
        }

        // 箱の 8 つの角をカメラの向きで見て、いちばん外の角が枠の 86% に収まる大きさにする（縁取りの分の余白）。
        private static void Frame(Camera camera, Bounds bounds)
        {
            Transform view = camera.transform;
            view.position = bounds.center + ViewFrom.normalized * 6f;
            view.LookAt(bounds.center);
            float extent = 0.01f;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                Vector3 local = view.InverseTransformPoint(corner);
                extent = Mathf.Max(extent, Mathf.Abs(local.x), Mathf.Abs(local.y));
            }
            camera.orthographicSize = extent / 0.86f;
        }

        // 光の量に比例する値（リニア）で返す。
        private static Color[] Shoot(Camera camera, int size, Color background)
        {
            var target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                camera.backgroundColor = background;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
                image.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                image.Apply();
                Color[] pixels = image.GetPixels();
                Object.DestroyImmediate(image);
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = pixels[i].linear;
                }
                return pixels;
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
            }
        }

        // 黒の上 B = a·c、白の上 W = a·c + (1 − a) から a と c を求め、縁取りの上に重ねる（結果は a を掛けた色・リニア）。
        private static Color[] Composite(Color[] black, Color[] white, int size)
        {
            var alpha = new float[black.Length];
            for (int i = 0; i < black.Length; i++)
            {
                float diff = ((white[i].r - black[i].r) + (white[i].g - black[i].g) + (white[i].b - black[i].b)) / 3f;
                alpha[i] = Mathf.Clamp01(1f - diff);
            }
            float[] distance = DistanceToShape(alpha, size);
            var result = new Color[black.Length];
            Color outline = OutlineColor.linear;
            for (int i = 0; i < black.Length; i++)
            {
                float a = alpha[i];
                float outlineAlpha = OutlineColor.a * Mathf.Clamp01(OutlineRadius * Supersample + 0.5f - distance[i]);
                // 物の色（a を掛けた色）を、縁取りの上に重ねる。
                float r = black[i].r + outline.r * outlineAlpha * (1f - a);
                float g = black[i].g + outline.g * outlineAlpha * (1f - a);
                float b = black[i].b + outline.b * outlineAlpha * (1f - a);
                result[i] = new Color(r, g, b, a + outlineAlpha * (1f - a));
            }
            return result;
        }

        // 形（不透明の半分以上）までのおおよその距離（ピクセル。2 回の走査の面取りの距離 3-4）。
        private static float[] DistanceToShape(float[] alpha, int size)
        {
            const float Far = 1e6f;
            var d = new float[alpha.Length];
            for (int i = 0; i < d.Length; i++)
            {
                d[i] = alpha[i] >= 0.5f ? 0f : Far;
            }
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    float v = d[i];
                    if (x > 0) v = Mathf.Min(v, d[i - 1] + 1f);
                    if (y > 0) v = Mathf.Min(v, d[i - size] + 1f);
                    if (x > 0 && y > 0) v = Mathf.Min(v, d[i - size - 1] + 1.4142f);
                    if (x < size - 1 && y > 0) v = Mathf.Min(v, d[i - size + 1] + 1.4142f);
                    d[i] = v;
                }
            }
            for (int y = size - 1; y >= 0; y--)
            {
                for (int x = size - 1; x >= 0; x--)
                {
                    int i = y * size + x;
                    float v = d[i];
                    if (x < size - 1) v = Mathf.Min(v, d[i + 1] + 1f);
                    if (y < size - 1) v = Mathf.Min(v, d[i + size] + 1f);
                    if (x < size - 1 && y < size - 1) v = Mathf.Min(v, d[i + size + 1] + 1.4142f);
                    if (x > 0 && y < size - 1) v = Mathf.Min(v, d[i + size - 1] + 1.4142f);
                    d[i] = v;
                }
            }
            return d;
        }

        // 2×2 の平均で縮め（a を掛けた色のまま）、a で割って sRGB の 8 ビットにする。
        private static Color32[] Downsample(Color[] large, int size)
        {
            int small = size / Supersample;
            var result = new Color32[small * small];
            for (int y = 0; y < small; y++)
            {
                for (int x = 0; x < small; x++)
                {
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    for (int dy = 0; dy < Supersample; dy++)
                    {
                        for (int dx = 0; dx < Supersample; dx++)
                        {
                            Color c = large[(y * Supersample + dy) * size + x * Supersample + dx];
                            r += c.r;
                            g += c.g;
                            b += c.b;
                            a += c.a;
                        }
                    }
                    float n = Supersample * Supersample;
                    a /= n;
                    Color straight = a > 0.0001f ? new Color(r / n / a, g / n / a, b / n / a, a) : new Color(0f, 0f, 0f, 0f);
                    Color gamma = new Color(straight.r, straight.g, straight.b).gamma;
                    result[y * small + x] = new Color(Mathf.Clamp01(gamma.r), Mathf.Clamp01(gamma.g), Mathf.Clamp01(gamma.b), Mathf.Clamp01(a));
                }
            }
            return result;
        }

        // 見比べ用の一覧（暗い背景と明るい背景を交互に。Logs/Snapshots/ItemIconSheet.png）。
        private static void WriteSheet(List<(ItemId id, Color32[] pixels)> icons)
        {
            if (icons.Count == 0)
            {
                return;
            }
            const int Cell = 128;
            const int Columns = 8;
            int rows = (icons.Count + Columns - 1) / Columns;
            var sheet = new Texture2D(Columns * Cell, rows * Cell, TextureFormat.RGB24, false);
            var dark = new Color(0.12f, 0.13f, 0.17f);
            var light = new Color(0.78f, 0.8f, 0.84f);
            for (int index = 0; index < icons.Count; index++)
            {
                int column = index % Columns;
                int row = rows - 1 - index / Columns;
                Color background = (column + index / Columns) % 2 == 0 ? dark : light;
                Color32[] pixels = icons[index].pixels;
                for (int y = 0; y < Cell; y++)
                {
                    for (int x = 0; x < Cell; x++)
                    {
                        Color32 p = pixels[(y * 2) * IconSize + x * 2];
                        float a = p.a / 255f;
                        Color c = new Color(p.r / 255f, p.g / 255f, p.b / 255f);
                        sheet.SetPixel(column * Cell + x, row * Cell + y, Color.Lerp(background, c, a));
                    }
                }
            }
            sheet.Apply();
            Directory.CreateDirectory(SnapshotFolder);
            File.WriteAllBytes(SnapshotFolder + "ItemIconSheet.png", sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
        }

        /// <summary>
        /// 試合の画面に近い見え方の確認（Logs/Snapshots/ItemModelsWorld.png）: 全部のモデルを並べ、ステージのカメラと同じく手前（−Z）から撮る。
        /// 正面が手前を向いているか（文字が読めるか）を確かめる。
        /// </summary>
        public static void PreviewWorld()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera camera = CreateStudio();
            camera.orthographic = false;
            camera.fieldOfView = 30f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.2f, 0.28f);
            int count = 0;
            for (int i = 0; i < ItemCatalog.Count; i++)
            {
                ItemId id = ItemCatalog.At(i);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ItemModelImport.ModelFolder + id + ".fbx");
                if (model == null)
                {
                    continue;
                }
                GameObject instance = Object.Instantiate(model);
                MeshRenderer renderer = instance.GetComponentInChildren<MeshRenderer>();
                renderer.sharedMaterials = ItemModelsMaterials(instance.GetComponentInChildren<MeshFilter>().sharedMesh);
                instance.transform.position = new Vector3((count % 8 - 3.5f) * 1.4f, (2 - count / 8) * 1.4f, 0f);
                count++;
            }
            camera.transform.position = new Vector3(0f, 0f, -22f);
            camera.transform.rotation = Quaternion.identity;
            string path = SnapshotFolder + "ItemModelsWorld.png";
            Directory.CreateDirectory(SnapshotFolder);
            var target = new RenderTexture(1600, 1000, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(target);
            Debug.Log($"[ItemIconBaker] {path}（{count} 個）");
        }
    }
}
