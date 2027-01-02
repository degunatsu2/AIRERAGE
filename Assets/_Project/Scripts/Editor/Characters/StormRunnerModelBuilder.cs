using System;
using System.Collections.Generic;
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
    /// STORM RUNNER の 3D モデルのプレハブを作る（docs/26）: 材質・骨の割り当て・補助の骨（上着のすそ・二の腕の振り）は HumanoidLookBuilder が付け、
    /// ここでは表と、小物・ストックホルダーを持つ。正面は +Z、足もとが原点、背の高さは約 1.6 m。
    /// そのプレハブを写して、試合用のプレハブ（動き・揺れる髪・色違い。HumanoidModelBuilder）も作る。シーンのビルダー（CostumeBuilder）が、
    /// キャラクターの箱の子に試合用のプレハブを置く。
    /// </summary>
    internal static class StormRunnerModelBuilder
    {
        private const string Folder = CharacterModelImport.ModelFolder + "StormRunner/";
        public const string PrefabPath = Folder + "StormRunner.prefab";

        // 見た目の表。塗り分けの並び（Zones）は tools/characters/storm_runner/zones.py と同じ。
        private static readonly HumanoidLookBuilder.Spec Look = new HumanoidLookBuilder.Spec
        {
            Title = "STORM RUNNER", Name = "StormRunner", Prefix = "SR", Folder = Folder,
            Paints = new[]
            {
                new HumanoidLookBuilder.Paint("Face", 0.04f, 0.022f, 0.0013f, "#9C5448", bothSides: true),
                new HumanoidLookBuilder.Paint("Skin", 0.24f, 0.022f, 0.0013f, "#9C5448", bothSides: true),
                new HumanoidLookBuilder.Paint("Eyes", -1f, 0.022f, 0f, null),
                new HumanoidLookBuilder.Paint("Hair", 0.30f, 0.022f, 0.0011f, "#1F171C"),
                new HumanoidLookBuilder.Paint("Jacket", 0.34f, 0.07f, 0.0019f, "#07525E", bothSides: true),
                new HumanoidLookBuilder.Paint("Shirt", 0.30f, 0.06f, 0.0012f, "#6A7192"),
                new HumanoidLookBuilder.Paint("Shorts", 0.32f, 0.05f, 0.0017f, "#0D1430", bothSides: true),
                new HumanoidLookBuilder.Paint("Compression", 0.46f, 0.022f, 0.0015f, "#08090D"),
                new HumanoidLookBuilder.Paint("Socks", 0.30f, 0.04f, 0.0015f, "#6A7192"),
                new HumanoidLookBuilder.Paint("Shoes", 0.32f, 0.022f, 0.0017f, "#33550C"),
                new HumanoidLookBuilder.Paint("Gear", 0.30f, 0.03f, 0.0010f, "#14161F"),
            },
            Zones = new Dictionary<string, (ColorRole, string, string)[]>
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
            },
            OneZone = new[] { "Compression", "Face", "Skin" },
            // 顔へ落ちる髪の影と、スパッツへ落ちるショーツの影は絵に描いてある。
            NoShadow = new[] { "SR_Hair_Bangs", "SR_Hair_Strands", "SR_Eyes", "SR_Teeth", "SR_Shorts" },
            HemFrom = new Vector2(10f, 120f), HemTo = 140f,
            EyeMin = new Vector3(0f, -7f, -6f), EyeMax = new Vector3(0f, 7f, 5f),
        };

        // 小物（tools/characters/storm_runner/gear.py）と、左のすねの装着具に付けるストックホルダー（docs/25）。
        private const string GearPath = Folder + "StormRunnerGear.fbx";
        private const string GearLight = "SR_GearLight";
        private const string GearLightMaterial = "M_SR_GearLight";
        private const string HolderBone = "LowerLeg.L";
        private const string HolderSocket = "SOCKET_StockHolder";
        private const float HolderScale = 1.15f;            // gear.py の HOLDER_SCALE と同じ
        private const float LineGlow = 1.1f;                // 小物の光る線の明るさ（ストックホルダーの線と同じ）

        // 試合での動きと髪（docs/26 8 章）。技の動きの名前は tools/characters/storm_runner/motions.py、髪の値は vrm.py（VRM の揺れ骨）と同じ。
        private static readonly HumanoidModelBuilder.Spec Match = new HumanoidModelBuilder.Spec
        {
            Name = "StormRunner", Folder = Folder, ModelHeight = 1.60f, HalfHeight = CharacterPresets.StormRunner().Movement.HalfHeight,
            Moves = new[]
            {
                Move(AttackSlot.Ground, HumanoidMoveStyle.Dash, "dash0", "dash"),
                Move(AttackSlot.AirNeutral, HumanoidMoveStyle.Full, "whirl"),
                Move(AttackSlot.AirSide, HumanoidMoveStyle.Full, "gale"),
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
            ArmBands = new[] { Band(ColorRole.Main, 0.30f, 1.14f), Band(ColorRole.Skin, 1.12f, 0f) },
        };

        /// <summary>試合用のプレハブ。</summary>
        public static string MatchPrefabPath => HumanoidModelBuilder.PrefabPath(Match);

        private static HumanoidMove Move(AttackSlot slot, HumanoidMoveStyle style, string clip, string follow = "", bool recast = false)
        {
            return new HumanoidMove { Slot = slot, Recast = recast, Style = style, Clip = clip, Follow = follow };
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
            Dictionary<string, Material> materials = HumanoidLookBuilder.Materials(Look);
            Material glow = HumanoidLookBuilder.LoadOrCreate(Folder + "Materials", GearLightMaterial, "Airerage/CharacterLit");
            glow.SetTexture("_BaseMap", HumanoidLookBuilder.Texture(Look, "GearLight", "Base"));
            glow.SetTexture("_PaintMap", HumanoidLookBuilder.Texture(Look, "GearLight", "Paint"));
            glow.SetTexture("_MaskMap", HumanoidLookBuilder.Texture(Look, "GearLight", "Mask"));
            glow.SetFloat("_GlowBoost", LineGlow);
            EditorUtility.SetDirty(glow);
            AssetDatabase.SaveAssets();
            materials[glow.name] = glow;
            return HumanoidLookBuilder.Build(Look, materials, (root, bones) => WearGear(root, bones, materials));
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
                    if (Vector3.Distance(bone.position, mine.position) > HumanoidLookBuilder.SamePosition * 10f || Quaternion.Angle(bone.rotation, mine.rotation) > 0.1f)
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
    }
}
