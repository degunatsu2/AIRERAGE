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
    /// 人型の 3D モデルの、見た目のプレハブを作る共通の部分（docs/27 7.7）: 塗り分けの材質（Airerage/CharacterToon。目の角膜だけ Airerage/CharacterCornea）、
    /// FBX の取り込み（人の骨の割り当てと材質のつなぎ）、補助の骨（服の前のすそ・二の腕の振り）。
    /// キャラクターごとに違うのは表だけで、それぞれのビルダーの Spec に書く。
    /// </summary>
    internal static class HumanoidLookBuilder
    {
        /// <summary>
        /// 材質 1 つの、影の境目・境目のぼかし・輪郭線の太さ（m）・輪郭線の色（null = 変えない）・両面を描くか。
        /// 値は、キャラクターの道具の scene.py の EDGE・SOFT・LINES・BOTH_SIDES と、build.py の LINE と同じ。線の色は、地の色を暗くした色にする。
        /// </summary>
        internal readonly struct Paint
        {
            public readonly string Name;
            public readonly float Edge, Soft, Line;
            public readonly string Color;
            public readonly bool BothSides;

            public Paint(string name, float edge, float soft, float line, string color, bool bothSides = false)
            {
                Name = name;
                Edge = edge;
                Soft = soft;
                Line = line;
                Color = color;
                BothSides = bothSides;
            }
        }

        internal sealed class Spec
        {
            /// <summary>知らせに出す名前・ファイルの名前・材質と部品の名前の頭（M_{Prefix}_*）・フォルダ。</summary>
            public string Title, Name, Prefix, Folder;

            public Paint[] Paints;

            /// <summary>
            /// 色違いの塗り分け: 材質ごとの役（塗り分けの絵 T_*_Zones の R・G・B・A の順）と、絵の中の元の色（明るい面・影の面）。
            /// 空なら色違いを持たない。塗り分けの絵のない材質（OneZone）は、全部が 1 つ目の役。
            /// </summary>
            public Dictionary<string, (ColorRole Role, string Lit, string Shade)[]> Zones = new Dictionary<string, (ColorRole, string, string)[]>();
            public string[] OneZone = Array.Empty<string>();

            /// <summary>影を落とさない部品（scene.py の NO_SHADOW と同じ）。</summary>
            public string[] NoShadow = Array.Empty<string>();

            /// <summary>服の前のすそ（骨 JacketHem）: ももがこの間に上がると、0 度から HemTo 度まで押し上げる（rig.py の HEM と同じ）。</summary>
            public Vector2 HemFrom;
            public float HemTo;

            /// <summary>目の骨を動かせる範囲（度。虹彩がまぶたの奥へ隠れきらない所まで）。HumanLimit の y は左右、z は上下。</summary>
            public Vector3 EyeMin, EyeMax;

            public string ModelPath => $"{Folder}{Name}.fbx";
            public string PrefabPath => $"{Folder}{Name}.prefab";
            public string MaterialName(string part) => $"M_{Prefix}_{part}";
        }

        private static readonly (string Human, string Bone)[] EyeBones = { ("LeftEye", "Eye.L"), ("RightEye", "Eye.R") };
        private static readonly (string Human, string Bone)[] ArmBones = { ("LeftUpperArm", "UpperArm.L"), ("RightUpperArm", "UpperArm.R") };

        /// <summary>骨の位置が同じとみなす差（m）。</summary>
        internal const float SamePosition = 1e-5f;

        /// <summary>見た目のプレハブを作り直す。dress は、保存の前に小物などを付ける処理（骨は名前から引ける）。</summary>
        public static GameObject Build(Spec spec, Dictionary<string, Material> materials, Action<Transform, Dictionary<string, Transform>> dress = null)
        {
            var importer = AssetImporter.GetAtPath(spec.ModelPath) as ModelImporter;
            if (importer == null)
            {
                throw new InvalidOperationException($"{spec.Title} のモデル {spec.ModelPath} が読み込めない（Git LFS を取り込んだか確かめる）");
            }
            ConfigureAvatar(spec, importer);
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

            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(spec.ModelPath));
            try
            {
                root.name = spec.Name;
                var animator = root.GetComponent<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                {
                    throw new InvalidOperationException($"{spec.Title} の骨が Humanoid として取り込まれていない");
                }
                foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (renderer.sharedMaterials.Any(m => m == null || !materials.ContainsValue(m)))
                    {
                        throw new InvalidOperationException($"部品 {renderer.name} の材質がつながっていない");
                    }
                    renderer.shadowCastingMode = spec.NoShadow.Contains(renderer.name) ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
                Dictionary<string, Transform> bones = root.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
                var sides = new[] { ".L", ".R" };
                HelperBoneFollow.Pair[] hems = sides.Select(side =>
                {
                    Transform thigh = bones["UpperLeg" + side];
                    Transform hem = bones["JacketHem" + side];
                    return new HelperBoneFollow.Pair
                    {
                        Source = thigh, Target = hem, SourceRest = thigh.localRotation, TargetRest = hem.localRotation, From = spec.HemFrom, To = spec.HemTo,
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
                dress?.Invoke(root.transform, bones);
                return PrefabUtility.SaveAsPrefabAsset(root, spec.PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>塗り分けの材質と角膜の材質を作り直す（名前 → 材質）。</summary>
        public static Dictionary<string, Material> Materials(Spec spec)
        {
            string folder = spec.Folder + "Materials";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), "Materials");
            }
            string cornea = spec.MaterialName("Cornea");
            var made = new Dictionary<string, Material> { [cornea] = LoadOrCreate(folder, cornea, "Airerage/CharacterCornea") };
            foreach (Paint paint in spec.Paints)
            {
                Material material = LoadOrCreate(folder, spec.MaterialName(paint.Name), "Airerage/CharacterToon");
                Texture2D lit = Texture(spec, paint.Name, "BaseColor");
                material.SetTexture("_BaseMap", lit);
                material.SetTexture("_ShadeMap", paint.Name == "Eyes" ? lit : Texture(spec, paint.Name, "ShadeColor"));
                material.SetFloat("_Edge", paint.Edge);
                material.SetFloat("_Soft", paint.Soft);
                material.SetFloat("_OutlineWidth", paint.Line);
                if (paint.Color != null && ColorUtility.TryParseHtmlString(paint.Color, out Color outline))
                {
                    material.SetColor("_OutlineColor", outline);
                }
                material.SetFloat("_Cull", paint.BothSides ? 0f : 2f);
                var roles = -Vector4.one;
                if (spec.Zones.TryGetValue(paint.Name, out (ColorRole Role, string Lit, string Shade)[] zones))
                {
                    material.SetTexture("_ZoneMap", spec.OneZone.Contains(paint.Name) ? null : Texture(spec, paint.Name, "Zones"));
                    for (int i = 0; i < zones.Length; i++)
                    {
                        roles[i] = (int)zones[i].Role;
                        material.SetVector("_ZoneFrom" + i, Source(zones[i].Lit, zones[i].Role));
                        material.SetVector("_ShadeFrom" + i, Source(zones[i].Shade, zones[i].Role));
                    }
                }
                material.SetVector("_ZoneRoles", roles);
                EditorUtility.SetDirty(material);
                made[material.name] = material;
            }
            AssetDatabase.SaveAssets();
            return made;
        }

        public static Material LoadOrCreate(string folder, string name, string shaderName)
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

        public static Texture2D Texture(Spec spec, string part, string kind)
        {
            string path = $"{spec.Folder}Textures/T_{spec.Prefix}_{part}_{kind}.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                throw new InvalidOperationException($"{spec.Title} の絵 {path} が読み込めない（Git LFS を取り込んだか確かめる）");
            }
            return texture;
        }

        /// <summary>
        /// 人の骨の割り当てを、今の FBX に合わせる。取り込みの設定には、前の版で決めた割り当てと、骨の元の位置が残る
        /// （残ったままだと、目に横髪の骨が割り当てられたり、姿勢を付けたときに、動かした骨だけが前の位置へ戻ったりする）。
        /// 今の骨と違っていたら、割り当てを空にして自動で決め直させる。
        /// </summary>
        private static void ConfigureAvatar(Spec spec, ModelImporter importer)
        {
            bool Assigned() => EyeBones.Concat(ArmBones).All(eye => importer.humanDescription.human.Any(h => h.humanName == eye.Human && h.boneName == eye.Bone));
            if (!Assigned() || MovedBones(spec, importer.humanDescription).Any())
            {
                HumanDescription empty = importer.humanDescription;
                empty.human = Array.Empty<HumanBone>();
                empty.skeleton = Array.Empty<SkeletonBone>();
                importer.humanDescription = empty;
                importer.autoGenerateAvatarMappingIfUnspecified = true;
                importer.SaveAndReimport();
                if (!Assigned())
                {
                    throw new InvalidOperationException($"{spec.Title} の目か二の腕の骨が、人の骨に割り当てられない");
                }
                string moved = string.Join(", ", MovedBones(spec, importer.humanDescription));
                if (moved.Length > 0)
                {
                    throw new InvalidOperationException($"{spec.Title} の骨の元の位置が、取り込みの設定と FBX で違う: {moved}");
                }
            }
            HumanDescription description = importer.humanDescription;
            // あごの骨はない（口は形で動かす）。自動の割り当ては、近くの横髪の骨をあごにしてしまうので外す。
            HumanBone[] human = description.human.Where(h => h.humanName != "Jaw").ToArray();
            bool changed = human.Length != description.human.Length;
            for (int i = 0; i < human.Length; i++)
            {
                HumanLimit limit = human[i].limit;
                if (EyeBones.Any(eye => eye.Human == human[i].humanName) && (limit.useDefaultValues || limit.min != spec.EyeMin || limit.max != spec.EyeMax))
                {
                    human[i].limit = new HumanLimit { useDefaultValues = false, min = spec.EyeMin, max = spec.EyeMax, center = Vector3.zero, axisLength = limit.axisLength };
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
        private static IEnumerable<string> MovedBones(Spec spec, HumanDescription description)
        {
            Dictionary<string, Vector3> model = AssetDatabase.LoadAssetAtPath<GameObject>(spec.ModelPath).GetComponentsInChildren<Transform>()
                .ToDictionary(t => t.name, t => t.localPosition);
            SkeletonBone[] known = description.skeleton.Skip(1).ToArray();
            string root = AssetDatabase.LoadAssetAtPath<GameObject>(spec.ModelPath).name;
            return known.Where(b => !model.TryGetValue(b.name, out Vector3 at) || Vector3.Distance(at, b.position) > SamePosition).Select(b => b.name)
                .Concat(known.Length == 0 ? Enumerable.Empty<string>() : model.Keys.Where(name => name != root && known.All(b => b.name != name)));
        }

        // 絵の中の元の色（OKLab）と、色みを回して移すか（w = 1）。白・黒・髪のように色みの薄い所と肌は、色みを足して移す
        // （回すと、ほおの赤みなどの小さな差が大きく振れる）。
        private static Vector4 Source(string html, ColorRole role)
        {
            if (!ColorUtility.TryParseHtmlString(html, out Color color))
            {
                throw new InvalidOperationException($"色 {html} が読めない");
            }
            Vector3 lab = OkLab.From(color);
            return new Vector4(lab.x, lab.y, lab.z, role == ColorRole.Skin ? 0f : Mathf.SmoothStep(0f, 1f, (new Vector2(lab.y, lab.z).magnitude - 0.04f) / 0.05f));
        }
    }
}
