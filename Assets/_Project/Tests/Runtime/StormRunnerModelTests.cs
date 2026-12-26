using System.Collections.Generic;
using System.Linq;
using Airerage.Runtime.Presentation;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>STORM RUNNER の 3D モデル（docs/26）のプレハブ: 部品の名前・材質・骨・表情・大きさ・上着のすその補助の骨。</summary>
    public sealed class StormRunnerModelTests
    {
        private const string PrefabPath = "Assets/_Project/Models/Characters/StormRunner/StormRunner.prefab";

        private static readonly string[] Parts =
        {
            "SR_Body", "SR_Eyes", "SR_Teeth", "SR_Hair_Base", "SR_Hair_Bangs", "SR_Hair_Ponytail", "SR_Hair_Strands", "SR_Jacket", "SR_Shirt", "SR_Shorts",
            "SR_CompressionShorts", "SR_Socks", "SR_Shoe_L", "SR_Shoe_R", "SR_Gear", "SR_GearLight",
        };

        private GameObject _model;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, PrefabPath);
            _model = Object.Instantiate(prefab);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_model);
        }

        [Test]
        public void Parts_HaveTheAgreedNamesAndToonMaterials()
        {
            SkinnedMeshRenderer[] renderers = _model.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.That(renderers.Select(r => r.name), Is.EquivalentTo(Parts));
            foreach (Material material in renderers.SelectMany(r => r.sharedMaterials))
            {
                Assert.That(material.name, Does.StartWith("M_SR_"));
                if (material.name == "M_SR_Cornea" || material.name == "M_SR_GearLight")
                {
                    Assert.That(material.shader.name, Is.EqualTo(material.name == "M_SR_Cornea" ? "Airerage/CharacterCornea" : "Airerage/CharacterLit"));
                    continue;
                }
                Assert.That(material.shader.name, Is.EqualTo("Airerage/CharacterToon"));
                Assert.That(material.GetTexture("_BaseMap"), Is.Not.Null, material.name);
                Assert.That(material.GetTexture("_ShadeMap"), Is.Not.Null, material.name);
            }
        }

        [Test]
        public void Avatar_IsHumanoidWithFingersAndToes()
        {
            var animator = _model.GetComponent<Animator>();
            Assert.That(animator.avatar.isValid && animator.avatar.isHuman, Is.True);
            foreach (HumanBodyBones bone in new[]
            {
                HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head, HumanBodyBones.LeftShoulder,
                HumanBodyBones.RightHand, HumanBodyBones.LeftIndexDistal, HumanBodyBones.RightThumbProximal, HumanBodyBones.LeftToes, HumanBodyBones.RightToes,
            })
            {
                Assert.That(animator.GetBoneTransform(bone), Is.Not.Null, bone.ToString());
            }
            // 左右が入れ替わっていない（正面は +Z なので、本人の左は −X）。
            Assert.That(animator.GetBoneTransform(HumanBodyBones.LeftHand).position.x, Is.LessThan(-0.1f));
        }

        [Test]
        public void Size_IsAbout160Centimetres()
        {
            Assert.That(_model.transform.localScale, Is.EqualTo(Vector3.one));
            Bounds body = BoundsOf("SR_Shoe_L", "SR_Hair_Base");
            Assert.That(body.min.y, Is.InRange(-0.01f, 0.01f), "靴の底");
            Assert.That(body.max.y, Is.InRange(1.55f, 1.65f), "頭の上");
        }

        [Test]
        public void Face_HasTheExpressionShapes()
        {
            var shapes = new HashSet<string>();
            foreach (SkinnedMeshRenderer renderer in _model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                for (int i = 0; i < renderer.sharedMesh.blendShapeCount; i++)
                {
                    shapes.Add(renderer.sharedMesh.GetBlendShapeName(i));
                }
            }
            Assert.That(shapes, Is.SupersetOf(new[]
            {
                "Blink_L", "Blink_R", "EyeJoy_L", "EyeJoy_R", "EyeWide_L", "EyeWide_R", "EyeAngry", "EyeSad", "EyeRelax", "BrowUp", "BrowAngry", "BrowSad",
                "IrisSmall", "Mouth_Smile", "Mouth_A", "Mouth_I", "Mouth_U", "Mouth_E", "Mouth_O", "Mouth_Joy", "Mouth_Angry", "Mouth_Sad", "Mouth_Relax",
                "Mouth_Surprise",
            }));
        }

        [Test]
        public void Mouth_OpensWithTeethAndTongueOnlyWhenItSpeaks()
        {
            // 歯と舌は、口を開く形と一緒に出てくる。閉じているときに出ていると、唇から歯が突き抜ける。
            SkinnedMeshRenderer teeth = _model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "SR_Teeth");
            SkinnedMeshRenderer body = _model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "SR_Body");
            foreach (string vowel in new[] { "Mouth_A", "Mouth_E", "Mouth_O", "Mouth_U" })
            {
                Assert.That(teeth.sharedMesh.GetBlendShapeIndex(vowel), Is.GreaterThanOrEqualTo(0), "歯と舌: " + vowel);
                int shape = body.sharedMesh.GetBlendShapeIndex(vowel);
                var moved = new Vector3[body.sharedMesh.vertexCount];
                body.sharedMesh.GetBlendShapeFrameVertices(shape, 0, moved, null, null);
                Assert.That(moved.Max(v => v.magnitude), Is.GreaterThan(0.004f), "唇が動く: " + vowel);
            }
        }

        [Test]
        public void Shoulders_AreJustBelowTheShoulderLineOfTheJacket()
        {
            // 腕の付け根が低いと、腕を上げたときに肩から離れて見える（ユーザーの指摘、2026-12-24）。
            var animator = _model.GetComponent<Animator>();
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
            {
                Transform upper = animator.GetBoneTransform(bone);
                Assert.That(upper.name, Does.StartWith("UpperArm."), "振りだけの補助の骨が、人の二の腕に割り当てられていない");
                Vector3 joint = upper.position;
                Assert.That(joint.y, Is.InRange(1.20f, 1.25f), bone.ToString());
                Assert.That(Mathf.Abs(joint.x), Is.InRange(0.11f, 0.14f), bone.ToString());
            }
        }

        [Test]
        public void Eyes_HaveBonesOfTheirOwnAndAGlossyLayer()
        {
            var animator = _model.GetComponent<Animator>();
            SkinnedMeshRenderer eyes = _model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "SR_Eyes");
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftEye, HumanBodyBones.RightEye })
            {
                Transform eye = animator.GetBoneTransform(bone);
                Assert.That(eye, Is.Not.Null, bone.ToString());
                Assert.That(eye.name, Does.StartWith("Eye."), "横髪などの別の骨が目に割り当てられていない");
                Assert.That(eyes.bones, Does.Contain(eye), "虹彩が目の骨に付いていく");
            }
            Assert.That(eyes.sharedMaterials.Select(m => m.name), Is.EquivalentTo(new[] { "M_SR_Eyes", "M_SR_Cornea" }));
        }

        [Test]
        public void Avatar_KeepsEveryBoneWhereTheModelHasIt()
        {
            // 取り込みの設定に前の版の骨の位置が残ると、姿勢を付けたときに、その骨だけが前の位置へ戻る（目が外へずれていた。2026-12-24）。
            var animator = _model.GetComponent<Animator>();
            Dictionary<string, Vector3> model = _model.GetComponentsInChildren<Transform>().Where(t => t.GetComponentInParent<StockHolderView>(true) == null).ToDictionary(t => t.name, t => t.localPosition);
            foreach (SkeletonBone bone in animator.avatar.humanDescription.skeleton.Skip(1))
            {
                Assert.That(model.TryGetValue(bone.name, out Vector3 at), Is.True, bone.name);
                Assert.That(Vector3.Distance(at, bone.position), Is.LessThan(1e-4f), bone.name);
            }
            Assert.That(animator.GetBoneTransform(HumanBodyBones.Jaw), Is.Null, "横髪の骨があごに割り当てられていない");
        }

        [Test]
        public void Gear_IsBoundToTheBodysOwnBones()
        {
            // 小物は別の FBX から来る。身体の骨へつなぎ直してあり、揺れる骨だけが足されている（骨の名前は 1 つずつ）。
            Dictionary<string, Transform> bones = _model.GetComponentsInChildren<Transform>().Where(t => t.GetComponentInParent<StockHolderView>(true) == null)
                .ToDictionary(t => t.name);
            SkinnedMeshRenderer gear = _model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "SR_Gear");
            SkinnedMeshRenderer body = _model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "SR_Body");
            Assert.That(gear.bones.All(b => b != null && bones[b.name] == b), Is.True, "身体の骨");
            Assert.That(gear.bones, Does.Contain(bones["LowerLeg.L"]));
            Assert.That(body.bones, Does.Contain(bones["LowerLeg.L"]), "装着具と、すねの肌が同じ骨に付いていく");
            foreach ((string chain, int count, string parent) in new[] { ("StreamerA", 5, "Spine"), ("StreamerB", 4, "Spine"), ("TagCord", 2, "Hips"), ("Charm", 2, "Spine") })
            {
                Assert.That(bones[chain + "1"].parent, Is.EqualTo(bones[parent]), chain);
                for (int i = 2; i <= count; i++)
                {
                    Assert.That(bones[chain + i].parent, Is.EqualTo(bones[chain + (i - 1)]), chain + i);
                }
            }
        }

        [Test]
        public void StockHolder_SitsOnTheDockAndLightsTheLines()
        {
            var holder = _model.GetComponentInChildren<StockHolderView>();
            SkinnedMeshRenderer light = _model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "SR_GearLight");
            Assert.That(holder.transform.parent, Is.EqualTo(Bone("LowerLeg.L")));
            Assert.That(holder.transform.lossyScale.x, Is.EqualTo(1.15f).Within(0.001f));
            Assert.That(holder.transform.position.x, Is.LessThan(-0.10f), "左のすねの外側（正面は +Z なので、本人の左は −X）");
            Assert.That(holder.transform.position.y, Is.InRange(0.20f, 0.30f));
            Assert.That(holder.Paints(light), Is.True, "小物の光る線は、コアと同じ色で光る");
            holder.Resonance = Color.red;
            var block = new MaterialPropertyBlock();
            light.GetPropertyBlock(block);
            Assert.That(block.GetColor("_PaintColor"), Is.EqualTo(Color.red));
        }

        [Test]
        public void JacketHem_LiftsWithTheThigh()
        {
            Transform thigh = Bone("UpperLeg.L");
            Transform hem = Bone("JacketHem.L");
            var follow = _model.GetComponent<HelperBoneFollow>();
            Quaternion rest = hem.localRotation;
            follow.Apply();
            Assert.That(Quaternion.Angle(rest, hem.localRotation), Is.LessThan(0.1f), "元の姿勢では動かない");
            thigh.localRotation *= Quaternion.Euler(65f, 0f, 0f);
            follow.Apply();
            Assert.That(Quaternion.Angle(rest, hem.localRotation), Is.EqualTo(70f).Within(1f), "ももを 65 度上げると、すそは 70 度上がる");
        }

        [Test]
        public void ArmSwing_FollowsTheElbowButNotTheTwist()
        {
            // 手を腰に当てると、二の腕は 80 度あまりねじれる。肩の布までねじれると、わきの前が裏返って染みになる（docs/26 5.2）。
            Transform upper = Bone("UpperArm.L");
            Transform swing = Bone("ArmSwing.L");
            Vector3 toElbow = Bone("LowerArm.L").localPosition.normalized;
            var follow = _model.GetComponent<HelperBoneFollow>();
            Quaternion rest = swing.localRotation;
            Vector3 restAxis = upper.localRotation * toElbow;
            follow.Apply();
            Assert.That(Quaternion.Angle(rest, swing.localRotation), Is.LessThan(0.1f), "元の姿勢では動かない");

            upper.localRotation *= Quaternion.AngleAxis(80f, toElbow);
            follow.Apply();
            Assert.That(Quaternion.Angle(rest, swing.localRotation), Is.LessThan(0.1f), "ねじれは写さない");

            upper.localRotation = Quaternion.AngleAxis(50f, Vector3.Cross(restAxis, Vector3.up)) * upper.localRotation;
            follow.Apply();
            Vector3 axis = upper.localRotation * toElbow;
            Vector3 shown = swing.localRotation * Quaternion.Inverse(rest) * restAxis;
            Assert.That(Vector3.Angle(restAxis, axis), Is.EqualTo(50f).Within(0.5f));
            Assert.That(Vector3.Angle(axis, shown), Is.LessThan(0.1f), "二の腕と同じ方を向く");
        }

        [Test]
        public void HoldingPoint_IsAtTheLeftAnkle()
        {
            Transform socket = Bone("SOCKET_StockHolder_LeftAnkle");
            Assert.That(socket.parent.name, Is.EqualTo("LowerLeg.L").Or.EqualTo("Foot.L"));
            Assert.That(socket.position.y, Is.InRange(0.05f, 0.25f));
            Assert.That(socket.GetComponents<Component>().Length, Is.EqualTo(1), "見えない目印だけ");
        }

        // 頂点から求めた範囲（Renderer.bounds は動きの分の余裕を含む）。元の姿勢なので、どの骨を通しても同じ位置になる。
        private Bounds BoundsOf(params string[] names)
        {
            var all = new List<Vector3>();
            foreach (SkinnedMeshRenderer renderer in _model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => names.Contains(r.name)))
            {
                Matrix4x4 toWorld = renderer.bones[0].localToWorldMatrix * renderer.sharedMesh.bindposes[0];
                using Mesh.MeshDataArray array = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(renderer.sharedMesh);
                using var positions = new NativeArray<Vector3>(array[0].vertexCount, Allocator.TempJob);
                array[0].GetVertices(positions);
                all.AddRange(positions.Select(p => toWorld.MultiplyPoint3x4(p)));
            }
            Vector3 min = all.Aggregate(Vector3.Min);
            Vector3 max = all.Aggregate(Vector3.Max);
            return new Bounds((min + max) * 0.5f, max - min);
        }

        private Transform Bone(string name)
        {
            return _model.GetComponentsInChildren<Transform>().Single(t => t.name == name);
        }
    }
}
