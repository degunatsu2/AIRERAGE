using System.Linq;
using Airerage.Runtime.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Characters
{
    /// <summary>
    /// 秋の森の動物（カワウソ・ニホンジカ・アオサギ）と木の実のプレハブを作る（docs/16 6.33）。形・毛並み・骨は tools/animals の道具が書き出す。材質は
    /// Airerage/AnimalFur（毛の層と羽）。ステージのビルダー（ForestAnimals）が、ステージの仕掛けの見た目として置く。
    /// </summary>
    internal static class AnimalModelBuilder
    {
        private const string Folder = CharacterModelImport.AnimalFolder;
        private const string StrandPath = Folder + "T_AnimalStrand.png";

        public static string PrefabPath(string name)
        {
            return $"{Folder}{name}/{name}.prefab";
        }

        [MenuItem("Airerage/キャラクター/秋の森の動物のプレハブを作り直す")]
        public static void Build()
        {
            // 鹿は乾いた冬毛（つやは弱く、輪郭の毛が明るい）。カワウソは水に濡れた毛。木の実は毛がない。
            BuildOne("Deer", m =>
            {
                m.SetFloat("_RootDark", 0.45f);
                m.SetFloat("_Sheen", 0.35f);
                m.SetFloat("_Gloss", 0.8f);
            });
            BuildOne("Otter", m =>
            {
                m.SetFloat("_RootDark", 0.5f);
                m.SetFloat("_Sheen", 0.2f);
                m.SetFloat("_Gloss", 1.1f);
            });
            BuildOne("Heron", m => m.SetFloat("_Sheen", 0f));
            BuildOne("Nut", m => m.SetFloat("_Sheen", 0f));
            AssetDatabase.SaveAssets();
        }

        /// <summary>プレハブを、親の下に置く（なければ作る）。</summary>
        public static GameObject Place(string name, Transform parent, Vector3 position, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(name));
            if (prefab == null)
            {
                Build();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(name));
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = position;
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        private static void BuildOne(string name, System.Action<Material> look)
        {
            string path = $"{Folder}{name}/{name}.fbx";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null)
            {
                throw new System.InvalidOperationException($"{path} が読み込めない（Git LFS を取り込んだか確かめる）");
            }
            Material skin = Load(name, "", look);
            var root = new GameObject(name);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    renderer.sharedMaterial = renderer.name == "Feathers" ? Load(name, "Feather", m =>
                    {
                        m.SetFloat("_Cutoff", 0.5f);
                        m.SetFloat("_Cull", (float)CullMode.Off);
                        m.SetFloat("_Translucency", 0.35f);
                    }) : skin;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                    renderer.quality = SkinQuality.Bone4;
                    // 骨が動いても画面から消えないように、範囲を広めに取る。
                    Bounds bounds = renderer.localBounds;
                    bounds.Expand(bounds.size.magnitude * 0.35f);
                    renderer.localBounds = bounds;
                }
                Transform[] bones = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r => r.bones).Where(b => b != null).Distinct().ToArray();
                root.AddComponent<AnimalRig>().Configure(bones);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(name));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Material Load(string name, string kind, System.Action<Material> look)
        {
            string path = $"{Folder}{name}/M_{name}{kind}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Airerage/AnimalFur");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}{name}/T_{name}_{(kind.Length > 0 ? kind : "Base")}.png"));
            material.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}{name}/T_{name}_Mask.png"));
            material.SetTexture("_StrandMap", AssetDatabase.LoadAssetAtPath<Texture2D>(StrandPath));
            look(material);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
