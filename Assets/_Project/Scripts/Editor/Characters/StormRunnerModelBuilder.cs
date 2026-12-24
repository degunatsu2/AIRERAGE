using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Airerage.Runtime.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Characters
{
    /// <summary>
    /// STORM RUNNER の 3D モデルのプレハブを作る（docs/26）: FBX の材質（M_SR_*）を、同じ名前の材質（Airerage/CharacterToon）につなぎ、上着のすその
    /// 補助の骨を付ける。正面は +Z、足もとが原点、背の高さは約 1.6 m。まだ試合には出していない（動きを付けるのは次の段階）。
    /// </summary>
    internal static class StormRunnerModelBuilder
    {
        private const string Folder = CharacterModelImport.ModelFolder + "StormRunner/";
        public const string PrefabPath = Folder + "StormRunner.prefab";
        private const string ModelPath = Folder + "StormRunner.fbx";

        // 材質の名前、影の境目、輪郭線の太さ（m）。値は tools/characters/storm_runner の scene.py の EDGE と build.py の LINE と同じ。
        private static readonly (string Name, float Edge, float Line)[] MaterialList =
        {
            ("Face", 0.04f, 0.0013f), ("Skin", 0.24f, 0.0013f), ("Eyes", -1f, 0f), ("Hair", 0.30f, 0.0011f), ("Jacket", 0.34f, 0.0019f), ("Shirt", 0.30f, 0.0012f),
            ("Shorts", 0.32f, 0.0017f), ("Compression", 0.46f, 0.0015f), ("Socks", 0.30f, 0.0015f), ("Shoes", 0.32f, 0.0017f),
        };

        // 顔へ落ちる影は絵に描いてあるので、影を落とさない部品。
        private static readonly string[] NoShadow = { "SR_Hair_Bangs", "SR_Hair_Strands", "SR_Eyes", "SR_Teeth" };

        // 上着のすそ: ももが 10 → 120 度上がる間に、0 → 140 度まで押し上げる（rig.py の HEM と同じ）。
        private static readonly Vector2 HemFrom = new Vector2(10f, 120f);
        private const float HemTo = 140f;

        [MenuItem("Airerage/STORM RUNNER のモデルのプレハブを作り直す")]
        private static void BuildFromMenu()
        {
            Build();
        }

        /// <summary>プレハブを作り直して返す。</summary>
        public static GameObject Build()
        {
            Dictionary<string, Material> materials = Materials();
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
            {
                throw new InvalidOperationException($"STORM RUNNER のモデル {ModelPath} が読み込めない（Git LFS を取り込んだか確かめる）");
            }
            Dictionary<AssetImporter.SourceAssetIdentifier, Object> map = importer.GetExternalObjectMap();
            bool changed = false;
            foreach (KeyValuePair<string, Material> entry in materials)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), entry.Key);
                if (!map.TryGetValue(id, out Object current) || current != entry.Value)
                {
                    importer.AddRemap(id, entry.Value);
                    changed = true;
                }
            }
            if (changed)
            {
                importer.SaveAndReimport();
            }

            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
            try
            {
                root.name = "StormRunner";
                var animator = root.GetComponent<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                {
                    throw new InvalidOperationException("STORM RUNNER の骨が Humanoid として取り込まれていない");
                }
                foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (renderer.sharedMaterials.Any(m => m == null || !materials.ContainsValue(m)))
                    {
                        throw new InvalidOperationException($"部品 {renderer.name} の材質がつながっていない");
                    }
                    renderer.shadowCastingMode = NoShadow.Contains(renderer.name) ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
                Dictionary<string, Transform> bones = root.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
                root.AddComponent<HelperBoneFollow>().Configure(new[] { ".L", ".R" }.Select(side =>
                {
                    Transform thigh = bones["UpperLeg" + side];
                    Transform hem = bones["JacketHem" + side];
                    return new HelperBoneFollow.Pair
                    {
                        Source = thigh, Target = hem, SourceRest = thigh.localRotation, TargetRest = hem.localRotation, From = HemFrom, To = HemTo,
                    };
                }).ToArray());
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Dictionary<string, Material> Materials()
        {
            string folder = Folder + "Materials";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), "Materials");
            }
            var made = new Dictionary<string, Material>();
            Shader shader = Shader.Find("Airerage/CharacterToon");
            foreach ((string name, float edge, float line) in MaterialList)
            {
                string path = $"{folder}/M_SR_{name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, path);
                }
                material.shader = shader;
                Texture2D lit = Texture(name, "BaseColor");
                material.SetTexture("_BaseMap", lit);
                material.SetTexture("_ShadeMap", name == "Eyes" ? lit : Texture(name, "ShadeColor"));
                material.SetFloat("_Edge", edge);
                material.SetFloat("_OutlineWidth", line);
                EditorUtility.SetDirty(material);
                made[material.name] = material;
            }
            AssetDatabase.SaveAssets();
            return made;
        }

        private static Texture2D Texture(string part, string kind)
        {
            string path = $"{Folder}Textures/T_SR_{part}_{kind}.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                throw new InvalidOperationException($"STORM RUNNER の絵 {path} が読み込めない（Git LFS を取り込んだか確かめる）");
            }
            return texture;
        }
    }
}
