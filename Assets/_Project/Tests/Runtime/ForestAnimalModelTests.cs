using System.Linq;
using Airerage.Runtime.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>秋の森の動物の 3D モデル（docs/16 6.33）のプレハブ: 材質・骨・大きさと、骨を回す部品・動きの曲線。</summary>
    public sealed class ForestAnimalModelTests
    {
        private const string Folder = "Assets/_Project/Models/Animals/";

        private static readonly string[] DeerBones =
        {
            "Hips", "Spine", "Chest", "Neck", "NeckTop", "Head", "Ear.L", "Ear.R", "Tail", "TailTip", "Scapula.L", "ForeUpper.L", "ForeLower.L", "ForeCannon.L",
            "ForeFoot.L", "Thigh.L", "Shank.L", "HindCannon.L", "HindFoot.L", "Scapula.R", "ForeUpper.R", "ForeLower.R", "ForeCannon.R", "ForeFoot.R", "Thigh.R",
            "Shank.R", "HindCannon.R", "HindFoot.R",
        };

        private static readonly string[] OtterBones =
        {
            "Spine", "SpineTop", "Chest", "Neck", "Head", "Tail1", "Tail2", "Tail3", "Tail4", "ForeUpper.L", "ForeLower.L", "ForeFoot.L", "Thigh.L", "Shank.L",
            "HindFoot.L", "ForeUpper.R", "ForeLower.R", "ForeFoot.R", "Thigh.R", "Shank.R", "HindFoot.R",
        };

        private static readonly string[] HeronBones =
        {
            "NeckBase", "NeckTop", "Head", "Tail", "Leg.L", "Leg.R", "Foot.L", "Foot.R", "Arm.L", "Arm.R", "Forearm.L", "Forearm.R", "Hand.L", "Hand.R", "Tip.L", "Tip.R",
        };

        private GameObject _model;

        [TearDown]
        public void TearDown()
        {
            if (_model != null)
            {
                Object.DestroyImmediate(_model);
            }
        }

        private AnimalRig Load(string name)
        {
            string path = $"{Folder}{name}/{name}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path);
            _model = Object.Instantiate(prefab);
            return _model.GetComponent<AnimalRig>();
        }

        // 今の姿勢の、体の範囲（モデルの中の長さ。m）。
        private Bounds Measure()
        {
            bool first = true;
            var bounds = new Bounds();
            foreach (SkinnedMeshRenderer skin in _model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                foreach (Vector3 v in mesh.vertices)
                {
                    Vector3 p = _model.transform.InverseTransformPoint(skin.transform.TransformPoint(v));
                    if (first)
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        first = false;
                    }
                    bounds.Encapsulate(p);
                }
                Object.DestroyImmediate(mesh);
            }
            return bounds;
        }

        [TestCase("Deer")]
        [TestCase("Otter")]
        [TestCase("Heron")]
        [TestCase("Nut")]
        public void EveryRenderer_HasTheFurMaterialWithItsPictures(string name)
        {
            Load(name);
            foreach (Renderer renderer in _model.GetComponentsInChildren<Renderer>())
            {
                Material material = renderer.sharedMaterial;
                Assert.That(material, Is.Not.Null, renderer.name);
                Assert.That(material.shader.name, Is.EqualTo("Airerage/AnimalFur"), renderer.name);
                foreach (string map in new[] { "_BaseMap", "_MaskMap", "_StrandMap" })
                {
                    Assert.That(material.GetTexture(map), Is.Not.Null, $"{renderer.name} の {map}");
                }
            }
        }

        [Test]
        public void EveryBoneTheViewsTurn_Exists()
        {
            foreach ((string name, string[] bones) in new[] { ("Deer", DeerBones), ("Otter", OtterBones), ("Heron", HeronBones) })
            {
                AnimalRig rig = Load(name);
                foreach (string bone in bones)
                {
                    Assert.That(rig.Has(bone), Is.True, $"{name} の骨 {bone}");
                }
                Object.DestroyImmediate(_model);
            }
        }

        [Test]
        public void Deer_HasTheSizeOfAStag_AndStandsOnItsHooves()
        {
            Load("Deer");
            Bounds b = Measure();
            Assert.That(b.min.y, Is.EqualTo(0f).Within(0.03f), "ひづめが地面に着いていない");
            Assert.That(b.size.x, Is.InRange(1.2f, 1.75f), "鼻先から尻まで");
            Assert.That(b.size.y, Is.InRange(1.3f, 2f), "角の先までの高さ");
            // ステージで、体の中心が Core の鹿の高さ（地面から 1.35m）になる。
            Assert.That(DeerView.Center.y * DeerView.Scale, Is.EqualTo(1.35f).Within(0.02f));
        }

        [Test]
        public void Otter_And_Heron_HaveRealProportions()
        {
            Load("Otter");
            Bounds otter = Measure();
            Assert.That(otter.size.x, Is.InRange(1f, 1.3f), "カワウソの鼻先からしっぽの先まで");
            Object.DestroyImmediate(_model);
            Load("Heron");
            Bounds heron = Measure();
            Assert.That(heron.size.z, Is.InRange(1.55f, 1.95f), "アオサギの翼を広げた幅");
            Assert.That(heron.size.z * HeronView.Scale, Is.InRange(3.6f, 4.5f));
        }

        [Test]
        public void Turn_RotatesAboutTheModelAxes_AndRestPutsItBack()
        {
            AnimalRig rig = Load("Deer");
            _model.transform.rotation = Quaternion.Euler(0f, 130f, 0f);
            var nose = new Vector3(0.9f, 1.25f, 0f);
            Vector3 before = _model.transform.InverseTransformPoint(rig.Point("Head", nose));
            Assert.That((before - nose).magnitude, Is.LessThan(1e-3f), "作ったときの姿勢で、点がずれる");
            rig.Turn("Head", 30f);
            Vector3 up = _model.transform.InverseTransformPoint(rig.Point("Head", nose));
            Assert.That(up.y, Is.GreaterThan(before.y + 0.05f), "+ の pitch で頭が上がらない");
            rig.Turn("Head", 0f, 30f);
            Vector3 near = _model.transform.InverseTransformPoint(rig.Point("Head", nose));
            Assert.That(near.z, Is.LessThan(before.z - 0.05f), "+ の yaw で頭がカメラの側（−Z）を向かない");
            rig.Turn("Head", 0f, 0f, 0f, 0.5f);
            Vector3 half = _model.transform.InverseTransformPoint(rig.Point("Head", nose));
            Assert.That(half.z, Is.InRange(near.z + 0.01f, before.z - 0.01f), "weight で途中の姿勢にならない");
            rig.Rest();
            Assert.That((_model.transform.InverseTransformPoint(rig.Point("Head", nose)) - before).magnitude, Is.LessThan(1e-3f));
        }

        [Test]
        public void GaitCurve_PassesThroughItsKeys_AndIsContinuousAroundTheLoop()
        {
            var curve = new GaitCurve(new[] { 0f, 10f }, new[] { 0.3f, -20f }, new[] { 0.6f, 40f }, new[] { 0.9f, 12f });
            Assert.That(curve.At(0f, 0), Is.EqualTo(10f).Within(1e-3f));
            Assert.That(curve.At(0.3f, 0), Is.EqualTo(-20f).Within(1e-3f));
            Assert.That(curve.At(2.6f, 0), Is.EqualTo(40f).Within(0.05f));
            float last = curve.At(0f, 0);
            for (int i = 1; i <= 400; i++)
            {
                float now = curve.At(i / 200f, 0);
                Assert.That(Mathf.Abs(now - last), Is.LessThan(2.5f), $"時刻 {i / 200f} で跳ぶ");
                Assert.That(now, Is.InRange(-20.01f, 40.01f), "鍵の間で行きすぎる");
                last = now;
            }
        }

        [Test]
        public void Shells_RiseFromTheSkinToTheTip()
        {
            Load("Deer");
            Mesh mesh = _model.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == "Body").sharedMesh;
            int[] layers = mesh.colors32.Select(c => (int)c.r).Distinct().OrderBy(r => r).ToArray();
            Assert.That(layers.First(), Is.EqualTo(0));
            Assert.That(layers.Last(), Is.EqualTo(255));
            Assert.That(layers.Length, Is.EqualTo(10), "皮と 9 枚の毛の層");
            Assert.That(mesh.uv2.Length, Is.EqualTo(mesh.vertexCount), "毛の粒の UV がない");
        }
    }
}
