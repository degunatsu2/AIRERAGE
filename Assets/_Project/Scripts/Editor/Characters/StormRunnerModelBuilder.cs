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
    /// STORM RUNNER の 3D モデルのプレハブを作る（docs/26）: FBX の材質（M_SR_*）を、同じ名前の材質（Airerage/CharacterToon。目の角膜だけ
    /// Airerage/CharacterCornea）につなぎ、補助の骨（上着のすそ・二の腕の振り）を付ける。正面は +Z、足もとが原点、背の高さは約 1.6 m。まだ試合には出していない（動きを付けるのは次の段階）。
    /// </summary>
    internal static class StormRunnerModelBuilder
    {
        private const string Folder = CharacterModelImport.ModelFolder + "StormRunner/";
        public const string PrefabPath = Folder + "StormRunner.prefab";
        private const string ModelPath = Folder + "StormRunner.fbx";

        // 材質の名前、影の境目、境目のぼかし、輪郭線の太さ（m）、輪郭線の色。値は tools/characters/storm_runner の scene.py の EDGE・SOFT・LINES と build.py の LINE と同じ。
        // 線の色は、地の色を暗くした色（黒 1 色にしない）。
        private static readonly (string Name, float Edge, float Soft, float Line, string Color)[] MaterialList =
        {
            ("Face", 0.04f, 0.022f, 0.0013f, "#9C5448"), ("Skin", 0.24f, 0.022f, 0.0013f, "#9C5448"), ("Eyes", -1f, 0.022f, 0f, null), ("Hair", 0.30f, 0.022f, 0.0011f, "#1F171C"),
            ("Jacket", 0.34f, 0.07f, 0.0019f, "#07525E"), ("Shirt", 0.30f, 0.06f, 0.0012f, "#6A7192"), ("Shorts", 0.32f, 0.05f, 0.0017f, "#0D1430"),
            ("Compression", 0.46f, 0.022f, 0.0015f, "#08090D"), ("Socks", 0.30f, 0.04f, 0.0015f, "#6A7192"), ("Shoes", 0.32f, 0.022f, 0.0017f, "#33550C"),
        };

        // 目の角膜（透明な光沢の面。絵は使わない）。
        private const string CorneaMaterial = "M_SR_Cornea";

        // 影を落とさない部品（scene.py の NO_SHADOW と同じ）。顔へ落ちる髪の影と、スパッツへ落ちるショーツの影は絵に描いてある。
        private static readonly string[] NoShadow = { "SR_Hair_Bangs", "SR_Hair_Strands", "SR_Eyes", "SR_Teeth", "SR_Shorts" };

        // 上着のすそ: ももが 10 → 120 度上がる間に、0 → 140 度まで押し上げる（rig.py の HEM と同じ）。
        private static readonly Vector2 HemFrom = new Vector2(10f, 120f);
        private const float HemTo = 140f;

        // 目の骨と、動かせる範囲（度。虹彩がまぶたの奥へ隠れきらない所まで）。HumanLimit の y は左右、z は上下。
        private static readonly (string Human, string Bone)[] EyeBones = { ("LeftEye", "Eye.L"), ("RightEye", "Eye.R") };
        private static readonly (string Human, string Bone)[] ArmBones = { ("LeftUpperArm", "UpperArm.L"), ("RightUpperArm", "UpperArm.R") };
        private static readonly Vector3 EyeMin = new Vector3(0f, -7f, -6f);
        private static readonly Vector3 EyeMax = new Vector3(0f, 7f, 5f);

        // 骨の位置が同じとみなす差（m）。
        private const float SamePosition = 1e-5f;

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
            ConfigureAvatar(importer);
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
                var sides = new[] { ".L", ".R" };
                HelperBoneFollow.Pair[] hems = sides.Select(side =>
                {
                    Transform thigh = bones["UpperLeg" + side];
                    Transform hem = bones["JacketHem" + side];
                    return new HelperBoneFollow.Pair
                    {
                        Source = thigh, Target = hem, SourceRest = thigh.localRotation, TargetRest = hem.localRotation, From = HemFrom, To = HemTo,
                    };
                }).ToArray();
                HelperBoneFollow.Swing[] arms = sides.Select(side =>
                {
                    Transform upper = bones["UpperArm" + side];
                    Transform swing = bones["ArmSwing" + side];
                    return new HelperBoneFollow.Swing
                    {
                        Source = upper, Target = swing, SourceRest = upper.localRotation, TargetRest = swing.localRotation,
                        Axis = upper.localRotation * bones["LowerArm" + side].localPosition.normalized,
                    };
                }).ToArray();
                root.AddComponent<HelperBoneFollow>().Configure(hems, arms);
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// 人の骨の割り当てを、今の FBX に合わせる。取り込みの設定には、前の版で決めた割り当てと、骨の元の位置が残る
        /// （残ったままだと、目に横髪の骨が割り当てられたり、姿勢を付けたときに、動かした骨だけが前の位置へ戻ったりする）。
        /// 今の骨と違っていたら、割り当てを空にして自動で決め直させる。
        /// </summary>
        private static void ConfigureAvatar(ModelImporter importer)
        {
            bool Assigned() => EyeBones.Concat(ArmBones).All(eye => importer.humanDescription.human.Any(h => h.humanName == eye.Human && h.boneName == eye.Bone));
            if (!Assigned() || MovedBones(importer.humanDescription).Any())
            {
                HumanDescription empty = importer.humanDescription;
                empty.human = Array.Empty<HumanBone>();
                empty.skeleton = Array.Empty<SkeletonBone>();
                importer.humanDescription = empty;
                importer.autoGenerateAvatarMappingIfUnspecified = true;
                importer.SaveAndReimport();
                if (!Assigned())
                {
                    throw new InvalidOperationException("STORM RUNNER の目か二の腕の骨が、人の骨に割り当てられない");
                }
                string moved = string.Join(", ", MovedBones(importer.humanDescription));
                if (moved.Length > 0)
                {
                    throw new InvalidOperationException($"STORM RUNNER の骨の元の位置が、取り込みの設定と FBX で違う: {moved}");
                }
            }
            HumanDescription description = importer.humanDescription;
            // あごの骨はない（口は形で動かす）。自動の割り当ては、近くの横髪の骨をあごにしてしまうので外す。
            HumanBone[] human = description.human.Where(h => h.humanName != "Jaw").ToArray();
            bool changed = human.Length != description.human.Length;
            for (int i = 0; i < human.Length; i++)
            {
                HumanLimit limit = human[i].limit;
                if (EyeBones.Any(eye => eye.Human == human[i].humanName) && (limit.useDefaultValues || limit.min != EyeMin || limit.max != EyeMax))
                {
                    human[i].limit = new HumanLimit { useDefaultValues = false, min = EyeMin, max = EyeMax, center = Vector3.zero, axisLength = limit.axisLength };
                    changed = true;
                }
            }
            if (changed)
            {
                description.human = human;
                importer.humanDescription = description;
                importer.SaveAndReimport();
            }
        }

        // 取り込みの設定にある元の位置と、FBX の位置が違う骨と、設定にまだない骨。
        private static IEnumerable<string> MovedBones(HumanDescription description)
        {
            Dictionary<string, Vector3> model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath).GetComponentsInChildren<Transform>()
                .ToDictionary(t => t.name, t => t.localPosition);
            SkeletonBone[] known = description.skeleton.Skip(1).ToArray();
            string root = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath).name;
            return known.Where(b => !model.TryGetValue(b.name, out Vector3 at) || Vector3.Distance(at, b.position) > SamePosition).Select(b => b.name)
                .Concat(known.Length == 0 ? Enumerable.Empty<string>() : model.Keys.Where(name => name != root && known.All(b => b.name != name)));
        }

        private static Dictionary<string, Material> Materials()
        {
            string folder = Folder + "Materials";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), "Materials");
            }
            var made = new Dictionary<string, Material> { [CorneaMaterial] = LoadOrCreate(folder, CorneaMaterial, "Airerage/CharacterCornea") };
            foreach ((string name, float edge, float soft, float line, string color) in MaterialList)
            {
                Material material = LoadOrCreate(folder, "M_SR_" + name, "Airerage/CharacterToon");
                Texture2D lit = Texture(name, "BaseColor");
                material.SetTexture("_BaseMap", lit);
                material.SetTexture("_ShadeMap", name == "Eyes" ? lit : Texture(name, "ShadeColor"));
                material.SetFloat("_Edge", edge);
                material.SetFloat("_Soft", soft);
                material.SetFloat("_OutlineWidth", line);
                if (color != null && ColorUtility.TryParseHtmlString(color, out Color outline))
                {
                    material.SetColor("_OutlineColor", outline);
                }
                material.SetFloat("_Cull", name == "Jacket" || name == "Shorts" || name == "Face" || name == "Skin" ? 0f : 2f); // 両面を描く材質（scene.py の BOTH_SIDES と同じ）
                EditorUtility.SetDirty(material);
                made[material.name] = material;
            }
            AssetDatabase.SaveAssets();
            return made;
        }

        private static Material LoadOrCreate(string folder, string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"シェーダー {shaderName} がない");
            }
            string path = $"{folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            return material;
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
