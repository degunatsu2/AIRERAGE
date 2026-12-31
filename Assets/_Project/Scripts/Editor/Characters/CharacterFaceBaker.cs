using System;
using System.IO;
using Airerage.Runtime.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Airerage.Editor.Characters
{
    /// <summary>
    /// キャラクター選択の名前の札に出す顔の絵を、試合用の 3D モデルから焼く（docs/15 6.78）。描く装置が要るので、シーンのビルダーからは焼かず、
    /// モデルの顔や髪を変えたときに、このメニュー（または -executeMethod）で焼き直して PNG をコミットする。
    /// </summary>
    public static class CharacterFaceBaker
    {
        public const string Folder = "Assets/_Project/Data/Characters/Faces";

        // 札の中の絵の形（横 : 縦 = 132 : 68）の 4 倍。2 倍の大きさで描いて縮める。
        private const int Width = 528;
        private const int Height = 272;
        private const int Over = 4;

        [MenuItem("Airerage/Characters/Bake Face Icons")]
        public static void BakeAll()
        {
            Bake("StormRunner", StormRunnerModelBuilder.MatchPrefabPath, 70f, new Vector2(0.012f, 0.100f), 0.345f);
        }

        /// <summary>顔の絵（なければ null）。</summary>
        public static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(PathOf(name));

        private static string PathOf(string name) => $"{Folder}/{name}Face.png";

        // turn は顔をカメラの側へ向ける角度、offset は頭の骨から見た絵の真ん中（右, 上。m）、height は絵の高さに写す長さ（m）。
        private static void Bake(string name, string prefabPath, float turn, Vector2 offset, float height)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = false;
            var prefab = AssetDatabase.LoadAssetAtPath<HumanoidModelView>(prefabPath);
            if (prefab == null)
            {
                throw new InvalidOperationException($"{name}: 3D モデルのプレハブがない（{prefabPath}）");
            }
            HumanoidModelView view = UnityEngine.Object.Instantiate(prefab);
            view.Present("idle", 0f, turn, 0f, true, 0f, Color.clear);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(30f, 22f, 0f);
            sun.color = new Color(1f, 0.985f, 0.96f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.None;
            RenderSettings.sun = sun;
            Transform head = Find(view.transform, "Head");
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.fieldOfView = 12f;
            camera.nearClipPlane = 0.05f;
            camera.aspect = (float)Width / Height;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            float distance = height * 0.5f / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            camera.transform.position = head.position + new Vector3(offset.x, offset.y, -distance);
            var target = new RenderTexture(Width * Over, Height * Over, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var image = new Texture2D(Width * Over, Height * Over, TextureFormat.RGBA32, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply(false);
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
            Write(PathOf(name), Shrink(image.GetPixels()));
            UnityEngine.Object.DestroyImmediate(image);
            Debug.Log($"[CharacterFaceBaker] {PathOf(name)}");
        }

        // Over × Over の点を 1 つに平均する。背景が透明な絵の色には不透明度が掛かっているので、割り戻して普通の PNG の色にする。
        private static Color[] Shrink(Color[] source)
        {
            var result = new Color[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    Vector4 sum = Vector4.zero;
                    for (int v = 0; v < Over; v++)
                    {
                        for (int u = 0; u < Over; u++)
                        {
                            sum += (Vector4)source[(y * Over + v) * Width * Over + x * Over + u];
                        }
                    }
                    float alpha = Mathf.Clamp01(sum.w / (Over * Over));
                    result[y * Width + x] = alpha > 0f ? new Color(sum.x / sum.w, sum.y / sum.w, sum.z / sum.w, alpha) : Color.clear;
                }
            }
            return result;
        }

        private static void Write(string path, Color[] pixels)
        {
            Directory.CreateDirectory(Folder);
            var image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            image.SetPixels(pixels);
            image.Apply(false);
            File.WriteAllBytes(path, image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }
            throw new InvalidOperationException($"{root.name}: 骨 {name} がない");
        }
    }
}
