using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Airerage.Core.Combat;
using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Presentation.Vfx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Characters
{
    /// <summary>
    /// STORM RUNNER の 3D モデルのプレハブを作る（docs/26）: FBX の材質（M_SR_*）を、同じ名前の材質（Airerage/CharacterToon。目の角膜だけ
    /// Airerage/CharacterCornea）につなぎ、補助の骨（上着のすそ・二の腕の振り）と小物・ストックホルダーを付ける。正面は +Z、足もとが原点、背の高さは約 1.6 m。
    /// そのプレハブを写して、試合用のプレハブ（動き・揺れる髪・色違い。HumanoidModelBuilder）も作る。シーンのビルダー（CostumeBuilder）が、
    /// キャラクターの箱の子に試合用のプレハブを置く。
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
            ("Gear", 0.30f, 0.03f, 0.0010f, "#14161F"),
        };

        // 色違いの塗り分け: 材質ごとの役（塗り分けの絵 T_SR_*_Zones の R・G・B・A の順）と、絵の中の元の色（明るい面・影の面）。
        // 並びは tools/characters/storm_runner/zones.py と同じ。塗り分けの絵のない材質は、全部が 1 つ目の役。
        private static readonly Dictionary<string, (ColorRole Role, string Lit, string Shade)[]> Zones = new Dictionary<string, (ColorRole, string, string)[]>
        {
            ["Jacket"] = new[] { (ColorRole.Main, "#07DECB", "#079DA3"), (ColorRole.Accent, "#C5F506", "#86C800") },
            ["Shirt"] = new[] { (ColorRole.Light, "#FCFCFF", "#CDD2EA"), (ColorRole.Sub, "#213358", "#141F3C") },
            ["Shorts"] = new[] { (ColorRole.Sub, "#203257", "#131E3E"), (ColorRole.Light, "#E1E3EA", "#B1B7D5") },
            ["Compression"] = new[] { (ColorRole.Dark, "#15181F", "#11131A") },
            ["Socks"] = new[] { (ColorRole.Light, "#FAFBFF", "#C9CEE8"), (ColorRole.Main, "#09C9C2", "#0797A0") },
            ["Shoes"] = new[] { (ColorRole.Accent, "#BDF000", "#70BC0A"), (ColorRole.Sub, "#18213F", "#0E142B"), (ColorRole.Light, "#F8F9FD", "#C3C9E7") },
            ["Hair"] = new[] { (ColorRole.Hair, "#453839", "#2C232E"), (ColorRole.Main, "#15CDBE", "#067F94") },
            ["Face"] = new[] { (ColorRole.Skin, "#FFDCC5", "#F0AE9C") },
            ["Skin"] = new[] { (ColorRole.Skin, "#FFDCC5", "#F0AE9C") },
            // 小物の金属・真ちゅう・紙・反射材は、どの役でもない（色違いでも変えない）。
            ["Gear"] = new[]
            {
                (ColorRole.Light, "#F3F5FB", "#B9C1DC"), (ColorRole.Dark, "#2B3040", "#171A25"), (ColorRole.Accent, "#C6F20A", "#82C200"), (ColorRole.Core, "#14D8C6", "#0591A0"),
            },
            // 目の絵は影を付けないので、影の色も同じ。まつげと眉は髪、まぶたの裏と目頭は肌の色。
            ["Eyes"] = new[]
            {
                (ColorRole.Eye, "#1C9FB4", "#1C9FB4"), (ColorRole.Hair, "#1B252A", "#1B252A"), (ColorRole.Hair, "#2C2320", "#2C2320"), (ColorRole.Skin, "#EAB09E", "#EAB09E"),
            },
        };

        // 塗り分けの絵のない材質。
        private static readonly string[] OneZone = { "Compression", "Face", "Skin" };

        // 小物（tools/characters/storm_runner/gear.py）と、左のすねの装着具に付けるストックホルダー（docs/25）。
        private const string GearPath = Folder + "StormRunnerGear.fbx";
        private const string GearLight = "SR_GearLight";
        private const string GearLightMaterial = "M_SR_GearLight";
        private const string HolderBone = "LowerLeg.L";
        private const string HolderSocket = "SOCKET_StockHolder";
        private const float HolderScale = 1.15f;            // gear.py の HOLDER_SCALE と同じ
        private const float LineGlow = 1.1f;                // 小物の光る線の明るさ（ストックホルダーの線と同じ）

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

        // 試合での動きと髪（docs/26 8 章）。技の動きの名前は tools/characters/storm_runner/motions.py、髪の値は vrm.py（VRM の揺れ骨）と同じ。
        private static readonly HumanoidModelBuilder.Spec Match = new HumanoidModelBuilder.Spec
        {
            Name = "StormRunner", Folder = Folder, ModelHeight = 1.60f, HalfHeight = CharacterPresets.StormRunner().Movement.HalfHeight,
            Moves = new[]
            {
                Move(AttackSlot.Ground, HumanoidMoveStyle.Dash, "dash0", "dash"),
                Move(AttackSlot.AirNeutral, HumanoidMoveStyle.Full, "whirl"),
                Move(AttackSlot.AirSide, HumanoidMoveStyle.Full, "gale", anime: "gale_anime"),
                Move(AttackSlot.AirUp, HumanoidMoveStyle.Full, "rise"),
                Move(AttackSlot.AirDown, HumanoidMoveStyle.Full, "burst", "slam"),
                Move(AttackSlot.Special1, HumanoidMoveStyle.Upper, "cloak"),
                Move(AttackSlot.Special1, HumanoidMoveStyle.Aimed, "gust", recast: true),
                Move(AttackSlot.Special2, HumanoidMoveStyle.Aimed, "rocket"),
                Move(AttackSlot.Super, HumanoidMoveStyle.Upper, "castle"),
            },
            Hairs = new[]
            {
                new HumanoidModelBuilder.Hair
                {
                    Prefix = "Ponytail", Tip = new Vector3(-0.0388f, -0.0732f, -0.0208f), Stiffness = 1f, Gravity = 0.1f, Drag = 0.5f, Radius = 0.022f, Wind = 1f,
                    Behind = true,
                },
                SideLock(".L", 0.0066f), SideLock(".R", -0.0066f),
                // 小物: 腰の後ろの吹き流し 2 本・大会の参加証・お守り（値は gear.py の SWAY と同じ。風とはためきは試合だけ）。
                Cloth("StreamerA", new Vector3(0.004f, -0.094f, -0.004f), 0.25f, 0.55f, 0.006f, 1.35f, 0.55f),
                Cloth("StreamerB", new Vector3(-0.005f, -0.0788f, -0.0036f), 0.30f, 0.50f, 0.006f, 1.25f, 0.50f),
                Cloth("TagCord", new Vector3(0.0007f, -0.056f, 0.0006f), 0.30f, 0.60f, 0.006f, 0.55f, 0f),
                Cloth("Charm", new Vector3(0f, -0.050f, -0.001f), 0.45f, 0.45f, 0.012f, 0.50f, 0f),
            },
            Bodies = new[]
            {
                Ball("Head", new Vector3(0f, 0.115f, -0.010f), 0.098f),
                Capsule("Neck", new Vector3(0f, 0.010f, -0.004f), new Vector3(0f, 0.060f, 0f), 0.046f),
                Ball("UpperChest", new Vector3(0f, 0.200f, 0.006f), 0.110f),
                Capsule("UpperChest", new Vector3(-0.055f, 0.120f, -0.006f), new Vector3(0.055f, 0.120f, -0.006f), 0.088f),
                Capsule("Chest", new Vector3(-0.045f, 0.010f, 0f), new Vector3(0.045f, 0.010f, 0f), 0.108f),
                Capsule("UpperArm.L", Vector3.zero, new Vector3(-0.050f, -0.0965f, -0.0045f), 0.056f),
                Capsule("UpperArm.R", Vector3.zero, new Vector3(0.050f, -0.0965f, -0.0045f), 0.056f),
                // 吹き流しと札が入り込まない所: 腰・もも・ふくらはぎ・かばん（gear.py の BODIES と同じ）。
                Capsule("Hips", new Vector3(-0.050f, 0.020f, 0f), new Vector3(0.050f, 0.020f, 0f), 0.118f),
                Capsule("UpperLeg.L", new Vector3(0f, -0.020f, 0f), new Vector3(0f, -0.290f, 0.010f), 0.082f),
                Capsule("UpperLeg.R", new Vector3(0f, -0.020f, 0f), new Vector3(0f, -0.290f, 0.010f), 0.082f),
                Capsule("LowerLeg.L", Vector3.zero, new Vector3(0f, -0.330f, -0.040f), 0.056f),
                Capsule("LowerLeg.R", Vector3.zero, new Vector3(0f, -0.330f, -0.040f), 0.056f),
                Capsule("Spine", new Vector3(-0.060f, 0.062f, -0.148f), new Vector3(0.060f, 0.062f, -0.148f), 0.052f),
            },
            Grip = new Vector3(0.0247f, -0.0429f, 0f),
            // 速く振った脚と腕が残す絵の、色の境目（靴下は足首の少し上から、靴は足首から。腕は袖と手）。
            // 左すねはストックホルダーの装着具（濃い色と白い殻）、右ひざはサポーター。
            LeftLegBands = new[] { Band(ColorRole.Skin, 0.36f, 0.66f), Band(ColorRole.Dark, 0.64f, 0.90f), Band(ColorRole.Light, 0.88f, 0.97f), Band(ColorRole.Accent, 0.95f, 0f) },
            RightLegBands = new[] { Band(ColorRole.Dark, 0.36f, 0.53f), Band(ColorRole.Skin, 0.51f, 0.84f), Band(ColorRole.Light, 0.82f, 0.97f), Band(ColorRole.Accent, 0.95f, 0f) },
            ArmBands = new[] { Band(ColorRole.Main, 0.30f, 0.95f), Band(ColorRole.Skin, 0.93f, 0f) },
        };

        /// <summary>試合用のプレハブ。</summary>
        public static string MatchPrefabPath => HumanoidModelBuilder.PrefabPath(Match);

        private static HumanoidMove Move(AttackSlot slot, HumanoidMoveStyle style, string clip, string follow = "", bool recast = false, string anime = "")
        {
            return new HumanoidMove { Slot = slot, Recast = recast, Style = style, Clip = clip, Follow = follow, Anime = anime };
        }

        private static LimbSmear.Band Band(ColorRole role, float from, float to)
        {
            return new LimbSmear.Band { Role = role, From = from, To = to };
        }

        private static HumanoidModelBuilder.Hair SideLock(string side, float tipX)
        {
            return new HumanoidModelBuilder.Hair
            {
                Prefix = "HairSide", Suffix = side, Tip = new Vector3(tipX, -0.0416f, 0.0109f), Stiffness = 1.3f, Gravity = 0.05f, Drag = 0.5f, Radius = 0.010f, Wind = 0.55f,
            };
        }

        private static HumanoidModelBuilder.Hair Cloth(string prefix, Vector3 tip, float stiffness, float gravity, float radius, float wind, float flutter)
        {
            return new HumanoidModelBuilder.Hair
            {
                Prefix = prefix, Tip = tip, Stiffness = stiffness, Gravity = gravity, Drag = 0.35f, Radius = radius, Wind = wind, Flutter = flutter,
            };
        }

        private static HumanoidModelBuilder.Body Ball(string bone, Vector3 center, float radius)
        {
            return Capsule(bone, center, center, radius);
        }

        private static HumanoidModelBuilder.Body Capsule(string bone, Vector3 from, Vector3 to, float radius)
        {
            return new HumanoidModelBuilder.Body { Bone = bone, From = from, To = to, Radius = radius };
        }

        // 骨の位置が同じとみなす差（m）。
        private const float SamePosition = 1e-5f;

        [MenuItem("Airerage/STORM RUNNER のモデルのプレハブを作り直す")]
        private static void BuildFromMenu()
        {
            Build();
        }

        /// <summary>見た目のプレハブと、試合用のプレハブを作り直す（返すのは見た目のプレハブ）。</summary>
        public static GameObject Build()
        {
            GameObject look = BuildLook();
            HumanoidModelBuilder.Build(Match, look);
            return look;
        }

        private static GameObject BuildLook()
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
                WearGear(root.transform, bones, materials);
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // 小物とストックホルダーを身に付ける。小物の FBX は身体と同じ骨組みで書き出してあるので、網を身体の骨へつなぎ直し、身体にない骨（揺れる骨）は
        // 身体の骨の子へ移す。光る線は、ストックホルダーのコアと同じ色で光る。
        private static void WearGear(Transform root, Dictionary<string, Transform> bones, Dictionary<string, Material> materials)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(GearPath);
            var holder = AssetDatabase.LoadAssetAtPath<GameObject>(StockHolderBuilder.PrefabPath);
            if (model == null || holder == null)
            {
                throw new InvalidOperationException($"小物 {GearPath} か、ストックホルダー {StockHolderBuilder.PrefabPath} が読み込めない（Git LFS を取り込んだか確かめる）");
            }
            GameObject gear = Object.Instantiate(model, root);
            Dictionary<string, Transform> own = gear.GetComponentsInChildren<Transform>().Where(t => t != gear.transform).ToDictionary(t => t.name);
            SkinnedMeshRenderer[] parts = gear.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (parts.Length == 0)
            {
                throw new InvalidOperationException($"小物 {GearPath} に、骨の付いた網がない");
            }
            foreach (Transform bone in parts.SelectMany(part => part.bones).Distinct().ToArray())
            {
                if (bones.TryGetValue(bone.name, out Transform mine))
                {
                    if (Vector3.Distance(bone.position, mine.position) > SamePosition * 10f || Quaternion.Angle(bone.rotation, mine.rotation) > 0.1f)
                    {
                        throw new InvalidOperationException($"小物の骨 {bone.name} の位置が、身体の骨と違う（gear.py の fbx をやり直す）");
                    }
                    continue;
                }
                Transform top = bone;
                while (!bones.ContainsKey(top.parent.name))
                {
                    top = top.parent;
                }
                if (own.TryGetValue(top.parent.name, out Transform from) && from == top.parent)
                {
                    top.SetParent(bones[top.parent.name], true);
                }
            }
            Transform Bone(Transform bone) => bones.TryGetValue(bone.name, out Transform mine) ? mine : bone;
            SkinnedMeshRenderer light = null;
            foreach (SkinnedMeshRenderer part in parts)
            {
                bool glows = part.name == GearLight;
                part.sharedMaterials = new[] { materials[glows ? GearLightMaterial : "M_SR_Gear"] };
                part.shadowCastingMode = glows ? ShadowCastingMode.Off : ShadowCastingMode.On;
                part.bones = part.bones.Select(Bone).ToArray();
                part.rootBone = Bone(part.rootBone);
                part.transform.SetParent(root, true);
                light = glows ? part : light;
            }
            Transform socket = own[HolderSocket];
            Transform worn = Object.Instantiate(holder).transform;
            worn.name = "StockHolder";
            worn.SetPositionAndRotation(socket.position, socket.rotation);
            worn.localScale = Vector3.one * HolderScale;
            worn.SetParent(bones[HolderBone], true);
            var view = worn.GetComponent<StockHolderView>();
            view.Share(light != null ? light : throw new InvalidOperationException($"小物に、光る線 {GearLight} がない"));
            view.Resonance = CharacterLooks.Of(0)[ColorRole.Core];
            Object.DestroyImmediate(gear);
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
                (ColorRole Role, string Lit, string Shade)[] zones = Zones[name];
                material.SetTexture("_ZoneMap", OneZone.Contains(name) ? null : Texture(name, "Zones"));
                var roles = -Vector4.one;
                for (int i = 0; i < zones.Length; i++)
                {
                    roles[i] = (int)zones[i].Role;
                    material.SetVector("_ZoneFrom" + i, Source(zones[i].Lit, zones[i].Role));
                    material.SetVector("_ShadeFrom" + i, Source(zones[i].Shade, zones[i].Role));
                }
                material.SetVector("_ZoneRoles", roles);
                EditorUtility.SetDirty(material);
                made[material.name] = material;
            }
            Material glow = LoadOrCreate(folder, GearLightMaterial, "Airerage/CharacterLit");
            glow.SetTexture("_BaseMap", Texture("GearLight", "Base"));
            glow.SetTexture("_PaintMap", Texture("GearLight", "Paint"));
            glow.SetTexture("_MaskMap", Texture("GearLight", "Mask"));
            glow.SetFloat("_GlowBoost", LineGlow);
            EditorUtility.SetDirty(glow);
            made[glow.name] = glow;
            AssetDatabase.SaveAssets();
            return made;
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
