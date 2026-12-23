using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Airerage.Runtime.Presentation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Characters
{
    /// <summary>
    /// ストックホルダー（選手が身に付ける装置。docs/25）のプレハブを作る: FBX の材質（M_SH_*）を同じ名前の材質につなぎ、門の部品の親子を組み、
    /// 色と門を動かす StockHolderView を付ける。正面は +Z、大きさは実寸（高さ約 83 mm）。まだどのキャラクターにも付けていない（付ける場所が未決定）。
    /// </summary>
    internal static class StockHolderBuilder
    {
        private const string Folder = CharacterModelImport.EquipmentFolder + "StockHolder/";
        public const string PrefabPath = Folder + "StockHolder.prefab";
        private const string ModelPath = Folder + "StockHolder.fbx";
        private const string FarSuffix = "_Far";

        // 近くの形で描く大きさ（画面の高さに対する割合）と、消す大きさ。
        private const float NearHeight = 0.12f;
        private const float CullHeight = 0.002f;

        // 材質の名前と、光の強さ（0 は光らない）。
        private static readonly (string Name, float Glow)[] LitMaterials =
        {
            ("M_SH_Metal_Light", 0f), ("M_SH_Metal_Dark", 0f), ("M_SH_Accent", 1.1f), ("M_SH_Core_Emission", 3.4f),
        };

        [MenuItem("Airerage/ストックホルダーのプレハブを作り直す")]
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
                throw new InvalidOperationException($"ストックホルダーのモデル {ModelPath} が読み込めない（Git LFS を取り込んだか確かめる）");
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

            var root = new GameObject("StockHolder");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), root.transform);
                // 門の部品の親子を組み替えるので、部品（網は FBX のもの）を持つふつうの物にする。
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.name = "Model";
                Dictionary<string, Transform> parts = model.GetComponentsInChildren<Transform>(true).Where(t => t != model.transform).ToDictionary(t => t.name);
                foreach (Transform part in parts.Values)
                {
                    if (Quaternion.Angle(part.localRotation, Quaternion.identity) > 0.01f || (part.localScale - Vector3.one).sqrMagnitude > 1e-6f)
                    {
                        throw new InvalidOperationException($"部品 {part.name} の向きか大きさが変わって取り込まれた（{part.localEulerAngles}、{part.localScale}）");
                    }
                }
                parts["SH_Accent_Gate"].SetParent(parts["SH_Lock_Gate"], true);
                MeshRenderer[] renderers = model.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer renderer in renderers)
                {
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        if (material == null || !materials.ContainsValue(material))
                        {
                            throw new InvalidOperationException($"部品 {renderer.name} の材質がつながっていない");
                        }
                    }
                }
                // 近くでは元の形（文字や平らな面が崩れないように）、遠くでは取り込みで作った粗い形（Mesh LOD）。遠くの写しは部品の子に置き、細かい刻印と窓は省く。
                var far = new List<Renderer>();
                foreach (MeshRenderer renderer in renderers)
                {
                    renderer.forceMeshLod = 0;
                    if (renderer.name != "SH_Engraving" && renderer.name != "SH_Core_Glass")
                    {
                        var copy = new GameObject(renderer.name + FarSuffix);
                        copy.transform.SetParent(renderer.transform, false);
                        copy.AddComponent<MeshFilter>().sharedMesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                        var part = copy.AddComponent<MeshRenderer>();
                        part.sharedMaterials = renderer.sharedMaterials;
                        far.Add(part);
                    }
                }
                Renderer[] tinted = renderers.Concat(far).Where(r => r.sharedMaterials.Contains(materials["M_SH_Accent"])
                    || r.sharedMaterials.Contains(materials["M_SH_Core_Emission"])).ToArray();
                root.AddComponent<StockHolderView>().Configure(parts["SH_Lock_Gate"], tinted);
                var group = root.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(NearHeight, renderers.ToArray<Renderer>()), new LOD(CullHeight, far.ToArray()) });
                group.RecalculateBounds();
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
            foreach ((string name, float glow) in LitMaterials)
            {
                Material material = Material($"{folder}/{name}.mat", "Airerage/CharacterLit");
                material.SetTexture("_BaseMap", Texture("Base"));
                material.SetTexture("_PaintMap", Texture("Paint"));
                material.SetTexture("_MaskMap", Texture("Mask"));
                material.SetTexture("_BumpMap", Texture("Normal"));
                material.SetColor("_PaintColor", StockHolderView.DefaultResonance);
                material.SetFloat("_GlowBoost", glow);
                material.SetFloat("_EnvStrength", 1.35f);
                made[name] = material;
            }
            Material glass = Material($"{folder}/M_SH_Core_Glass.mat", "Airerage/ItemGlass");
            glass.SetFloat("_FresnelAlpha", 0.35f);
            glass.SetFloat("_Reflection", 0.45f);
            made[glass.name] = glass;
            Material engraving = Material($"{folder}/M_SH_Engraving.mat", "Universal Render Pipeline/Unlit");
            engraving.SetColor("_BaseColor", new Color(0.035f, 0.035f, 0.04f));
            made[engraving.name] = engraving;
            AssetDatabase.SaveAssets();
            return made;
        }

        private static Material Material(string path, string shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find(shader);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D Texture(string kind)
        {
            string path = $"{Folder}StockHolder_{kind}.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                throw new InvalidOperationException($"ストックホルダーの絵 {path} が読み込めない（Git LFS を取り込んだか確かめる）");
            }
            return texture;
        }
    }
}
