using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Presentation.Vfx;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Characters
{
    /// <summary>
    /// 人型のキャラクターの、試合用のプレハブを作る（docs/27 12 章）。見た目のプレハブ（材質と補助の骨をつないだもの）を写して試合の大きさにし、
    /// 動きのデータ（tools/characters/kit の motion export が書く *Motion.bytes）・揺れる髪・身に付けた装置を HumanoidModelView につなぐ。
    /// キャラクターごとの違いは Spec に書く（コードは増やさない）。
    /// </summary>
    internal static class HumanoidModelBuilder
    {
        /// <summary>揺れる髪の束 1 本。Prefix1, Prefix2, … の骨の並び（左右があれば、名前の終わりは Suffix）。</summary>
        internal struct Hair
        {
            public string Prefix;
            public string Suffix;

            /// <summary>最後の骨の先（骨の付け根から。Unity でのモデルの軸で、モデルの寸法の m）。</summary>
            public Vector3 Tip;

            /// <summary>元へ戻る力・重さ・抵抗・束の太さ（m）・風の受けやすさ（HairSway.Strand）。</summary>
            public float Stiffness, Gravity, Drag, Radius, Wind;

            /// <summary>はためき（吹き流し）。</summary>
            public float Flutter;

            /// <summary>後ろ髪か（頭と首の前へ回り込まない）。</summary>
            public bool Behind;
        }

        /// <summary>髪が入り込まない当たり。位置は骨の付け根から（Unity でのモデルの軸で、モデルの寸法の m）。</summary>
        internal struct Body
        {
            public string Bone;
            public Vector3 From, To;
            public float Radius;
        }

        internal sealed class Spec
        {
            /// <summary>ファイルの名前（{Name}Motion.bytes を読み、{Name}Motion.asset と {Name}Match.prefab を作る）。</summary>
            public string Name;
            public string Folder;

            /// <summary>モデルの身長（m）と、試合の当たりの箱の高さの半分（m）。足もとと頭のてっぺんを箱に合わせる。</summary>
            public float ModelHeight;
            public float HalfHeight;

            public HumanoidMove[] Moves;

            public Hair[] Hairs;
            public Body[] Bodies;

            /// <summary>右手の、ワイヤーを握る所（手の骨の付け根から。Unity でのモデルの軸で、モデルの寸法の m）。左手は左右を反対にする。</summary>
            public Vector3 Grip;

            /// <summary>アニメ調の動きで、速く振った脚と腕が残す絵の色の帯（付け根から先へ）。</summary>
            public LimbSmear.Band[] LeftLegBands = Array.Empty<LimbSmear.Band>();
            public LimbSmear.Band[] RightLegBands = Array.Empty<LimbSmear.Band>();
            public LimbSmear.Band[] ArmBands = Array.Empty<LimbSmear.Band>();
        }

        // つま先（つま先の骨から）・かかと（足の骨から）・中指の先と親指の付け根（手の骨から）。左の手足の、Unity でのモデルの軸（m）。
        // 動きの道具（tools/characters/kit/motion.py の joints）と同じ所。
        private static readonly Vector3 ToeTip = new Vector3(0f, 0f, 0.075f);
        private static readonly Vector3 HeelEnd = new Vector3(-0.022f, -0.068f, -0.051f);
        private static readonly Vector3 FingerTip = new Vector3(-0.094f, -0.065f, 0.007f);
        private static readonly Vector3 ThumbRoot = new Vector3(-0.004f, -0.010f, 0.012f);

        // 足首の骨から、靴のかかとの後ろ（光の羽が浮く線の始まり）まで（Unity でのモデルの軸、m）。
        private static readonly Vector3 Heel = new Vector3(0f, -0.012f, -0.095f);

        // 見えない所に出たと判断されて消えないように、体の真ん中からこれだけは描く範囲とみなす（m。伸ばした手足と、なびく髪まで）。
        private const float DrawnRadius = 1.6f;

        // 動きのデータの腰の位置と、モデルの腰の骨の位置のずれの上限（m）。
        private const float SamePlace = 0.002f;

        public static string PrefabPath(Spec spec)
        {
            return spec.Folder + spec.Name + "Match.prefab";
        }

        /// <summary>試合用のプレハブを作り直して返す。look は見た目のプレハブ。</summary>
        public static GameObject Build(Spec spec, GameObject look)
        {
            HumanoidMotionAsset motionAsset = Motion(spec);
            HumanoidMotion motion = motionAsset.Motion;
            var root = new GameObject(spec.Name + "Match");
            try
            {
                Transform pose = new GameObject("Pose").transform;
                pose.SetParent(root.transform, false);
                Transform model = Object.Instantiate(look, pose).transform;
                model.name = "Model";
                model.localPosition = Vector3.down * spec.HalfHeight;
                model.localRotation = Quaternion.identity;
                model.localScale = Vector3.one * (2f * spec.HalfHeight / spec.ModelHeight);
                // 骨は HumanoidModelView が動かす。Animator があると、毎フレーム元の姿勢に戻される。
                Object.DestroyImmediate(model.GetComponent<Animator>());
                var helpers = model.GetComponent<HelperBoneFollow>();
                if (helpers != null)
                {
                    helpers.enabled = false;        // 骨を動かした直後に、HumanoidModelView が Apply を呼ぶ
                }

                Dictionary<string, Transform> bones = model.GetComponentsInChildren<Transform>(true)
                    .Where(t => t.GetComponentInParent<StockHolderView>(true) == null).ToDictionary(t => t.name);
                Transform Find(string name)
                {
                    return bones.TryGetValue(name, out Transform bone) ? bone : throw new InvalidOperationException($"{spec.Name} のモデルに骨 {name} がない");
                }
                Transform hips = Find(motion.Bones[0]);
                float apart = Vector3.Distance(model.InverseTransformPoint(hips.position), motion.RestHips);
                if (apart > SamePlace)
                {
                    throw new InvalidOperationException($"{spec.Name}: 動きのデータの腰の位置が、モデルと {apart * 1000f:0.0} mm 違う（motion export をやり直す）");
                }

                var renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (SkinnedMeshRenderer renderer in renderers)
                {
                    renderer.rootBone = hips;
                    renderer.updateWhenOffscreen = false;
                    renderer.skinnedMotionVectors = false;
                    float size = 2f * DrawnRadius / hips.lossyScale.x;
                    renderer.localBounds = new Bounds(Vector3.zero, new Vector3(size, size, size));
                }

                var view = root.AddComponent<HumanoidModelView>();
                view.Configure(motionAsset, spec.Moves, pose, model, motion.Bones.Select(name => Joint(model, Find(name))).ToArray(), hips, helpers,
                    model.GetComponentInChildren<StockHolderView>(true),
                    new[] { Find("Hand.L"), Find("Hand.R") },
                    new[] { Local(model, Find("Hand.L"), new Vector3(-spec.Grip.x, spec.Grip.y, spec.Grip.z)), Local(model, Find("Hand.R"), spec.Grip) },
                    new[] { Find("Foot.L"), Find("Foot.R") },
                    new[] { Local(model, Find("Foot.L"), Heel), Local(model, Find("Foot.R"), Heel) },
                    new[] { Heelward(model, Find("Foot.L")), Heelward(model, Find("Foot.R")) });
                view.Smear.Configure(SmearPart(root.transform),
                    new[]
                    {
                        Limb(model, Find, "Leg", "Foot", "Toes", ".L", ToeTip, HeelEnd), Limb(model, Find, "Leg", "Foot", "Toes", ".R", ToeTip, HeelEnd),
                        Limb(model, Find, "Arm", "Hand", "Hand", ".L", FingerTip, ThumbRoot), Limb(model, Find, "Arm", "Hand", "Hand", ".R", FingerTip, ThumbRoot),
                    }, spec.LeftLegBands, spec.RightLegBands, spec.ArmBands);
                HairSway.Strand[] strands = spec.Hairs.Select(hair => Strand(model, hair, bones)).ToArray();
                view.Hair.Configure(strands, spec.Bodies.Select(body => Collider(model, body, Find(body.Bone), strands)).ToArray(),
                    new[] { Wall(model, Find("Head"), Find("Head")), Wall(model, Find("UpperChest"), Find("Neck")) });
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(spec));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // 速く振った手足が残す絵の部品（形は LimbSmear が試合の中で作る）。
        private static MeshFilter SmearPart(Transform root)
        {
            var part = new GameObject("Smear");
            part.transform.SetParent(root, false);
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = VfxKit.Load().Smear;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return part.AddComponent<MeshFilter>();
        }

        // 手足 1 本の骨と先の位置（tip と heel は左の手足の値。右は左右を反対にする）。
        private static LimbSmear.Limb Limb(Transform model, Func<string, Transform> find, string kind, string end, string tipBone, string side, Vector3 tip, Vector3 heel)
        {
            var mirror = new Vector3(side == ".L" ? 1f : -1f, 1f, 1f);
            return new LimbSmear.Limb
            {
                Root = find("Upper" + kind + side), Joint = find("Lower" + kind + side), End = find(end + side), TipBone = find(tipBone + side),
                Tip = Local(model, find(tipBone + side), Vector3.Scale(tip, mirror)), Heel = Local(model, find(end + side), Vector3.Scale(heel, mirror)),
            };
        }

        // 動きのデータ（バイト列）を読む小さなアセット。
        private static HumanoidMotionAsset Motion(Spec spec)
        {
            string file = $"{spec.Folder}{spec.Name}Motion.bytes";
            var bytes = AssetDatabase.LoadAssetAtPath<TextAsset>(file);
            if (bytes == null)
            {
                throw new InvalidOperationException($"動きのデータ {file} がない（tools/characters の motion export で書き出す）");
            }
            string path = Path.ChangeExtension(file, ".asset");
            var asset = AssetDatabase.LoadAssetAtPath<HumanoidMotionAsset>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<HumanoidMotionAsset>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.Configure(bytes);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        // 骨 1 本: モデルの軸で書いた回転 R を、親の骨から見た回転 Before * R * After にする。
        private static HumanoidModelView.Bone Joint(Transform model, Transform bone)
        {
            Quaternion toModel = Quaternion.Inverse(model.rotation);
            return new HumanoidModelView.Bone { Transform = bone, Before = Quaternion.Inverse(toModel * bone.parent.rotation), After = toModel * bone.rotation };
        }

        // 骨の付け根から offset（モデルの軸と寸法）離れた点の、骨の軸での位置。
        private static Vector3 Local(Transform model, Transform bone, Vector3 offset)
        {
            return bone.InverseTransformPoint(bone.position + model.TransformVector(offset));
        }

        // かかとの向き（モデルの後ろ）を、足の骨の軸で表す。
        private static Vector3 Heelward(Transform model, Transform bone) => bone.InverseTransformDirection(model.TransformDirection(Vector3.back));

        private static HairSway.Strand Strand(Transform model, Hair hair, Dictionary<string, Transform> bones)
        {
            var chain = new List<Transform>();
            while (bones.TryGetValue($"{hair.Prefix}{chain.Count + 1}{hair.Suffix}", out Transform bone))
            {
                chain.Add(bone);
            }
            if (chain.Count == 0)
            {
                throw new InvalidOperationException($"髪の骨 {hair.Prefix}1{hair.Suffix} がない");
            }
            float scale = model.lossyScale.x;
            Vector3[] tails = chain.Select((bone, i) => i + 1 < chain.Count ? chain[i + 1].position : bone.position + model.TransformVector(hair.Tip)).ToArray();
            return new HairSway.Strand
            {
                Bones = chain.ToArray(), Rest = chain.Select(bone => bone.localRotation).ToArray(),
                Axis = chain.Select((bone, i) => (Quaternion.Inverse(bone.rotation) * (tails[i] - bone.position)).normalized).ToArray(),
                Length = chain.Select((bone, i) => Vector3.Distance(tails[i], bone.position)).ToArray(),
                Stiffness = hair.Stiffness, Gravity = hair.Gravity, Drag = hair.Drag, Radius = hair.Radius * scale, Wind = hair.Wind,
                Flutter = hair.Flutter, Behind = hair.Behind,
            };
        }

        // 後ろ髪が越えない面: joint の付け根を通り、bone と一緒に傾く（頭の面と、首の付け根で胸と一緒に傾く面の 2 枚）。
        private static HairSway.Wall Wall(Transform model, Transform bone, Transform joint)
        {
            return new HairSway.Wall { Bone = bone, Point = bone.InverseTransformPoint(joint.position), Front = bone.InverseTransformDirection(model.forward) };
        }

        // 髪の当たり: 元の姿勢の髪が入り込んでいるなら、触れない所まで細くする（立っているだけで髪が押し出されないように）。
        private static HairSway.Body Collider(Transform model, Body body, Transform bone, HairSway.Strand[] strands)
        {
            Vector3 from = bone.position + model.TransformVector(body.From);
            Vector3 axis = model.TransformVector(body.To - body.From);
            float radius = body.Radius * model.lossyScale.x;
            foreach (HairSway.Strand strand in strands)
            {
                for (int k = 0; k < strand.Bones.Length; k++)
                {
                    Vector3 tail = strand.Bones[k].position + strand.Bones[k].rotation * strand.Axis[k] * strand.Length[k];
                    float t = axis.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(tail - from, axis) / axis.sqrMagnitude) : 0f;
                    radius = Mathf.Min(radius, Vector3.Distance(tail, from + axis * t) - strand.Radius - 0.002f);
                }
            }
            return new HairSway.Body
            {
                Bone = bone, From = bone.InverseTransformPoint(from), To = bone.InverseTransformPoint(from + axis), Radius = Mathf.Max(0f, radius),
            };
        }
    }
}
