using System.Linq;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using Airerage.Runtime.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>JUGGERNAUT の砲弾・地雷・ヘリコプターの 3D モデル（docs/13 3.42）のプレハブ: 材質・大きさ・動く部品。</summary>
    public sealed class JuggernautArmsTests
    {
        private const string Folder = "Assets/_Project/Models/Characters/JuggernautArms/";

        private GameObject _model;
        private GameObject _tank;

        [TearDown]
        public void TearDown()
        {
            if (_tank != null)
            {
                Object.DestroyImmediate(_tank);
            }
            if (_model != null)
            {
                Object.DestroyImmediate(_model);
            }
        }

        private GameObject Load(string name)
        {
            string path = $"{Folder}{name}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path);
            _model = Object.Instantiate(prefab);
            return _model;
        }

        private static Bounds Measure(GameObject go)
        {
            MeshRenderer[] parts = go.GetComponentsInChildren<MeshRenderer>();
            Bounds bounds = parts[0].bounds;
            foreach (MeshRenderer part in parts)
            {
                bounds.Encapsulate(part.bounds);
            }
            return bounds;
        }

        [TestCase("CannonShell")]
        [TestCase("FlakShell")]
        [TestCase("Mine")]
        [TestCase("Helicopter")]
        public void Prefab_UsesTheTankMaterialWithItsPictures(string name)
        {
            foreach (MeshRenderer part in Load(name).GetComponentsInChildren<MeshRenderer>())
            {
                Assert.That(part.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null, part.name);
                if (part.name.StartsWith("Blur") || part.name == "Ring")
                {
                    continue;
                }
                Assert.That(part.sharedMaterial.shader.name, Is.EqualTo("Airerage/CharacterLit"), part.name);
                foreach (string map in new[] { "_BaseMap", "_PaintMap", "_MaskMap", "_BumpMap" })
                {
                    Assert.That(part.sharedMaterial.GetTexture(map), Is.Not.Null, $"{part.name} の {map}");
                }
            }
        }

        [Test]
        public void Sizes_MatchWhatTheRulesHit()
        {
            var tuning = new JuggernautTuning();
            // 当たりは円（半径）。砲弾は飛ぶ向き（+X）に長く、太さは当たりより少し細い。地雷は、足の先が当たりの外へ少し出る。
            foreach ((string name, float radius) in new[] { ("CannonShell", tuning.CannonRadius), ("FlakShell", tuning.FlakRadius), ("Mine", tuning.MineRadius) })
            {
                Bounds b = Measure(Load(name));
                float across = name == "Mine" ? b.size.x : b.size.y;
                float along = name == "Mine" ? b.size.z : b.size.x;
                Assert.That(across, Is.InRange(radius * 0.75f, radius * (name == "Mine" ? 2.8f : 2.1f)), $"{name} の太さ");
                Assert.That(along, Is.InRange(radius * 1.8f, radius * 3.6f), $"{name} の長さ");
                Object.DestroyImmediate(_model);
            }
        }

        [Test]
        public void Mine_OpensItsLegsWhenItSticks()
        {
            var mine = Load("Mine").GetComponent<LimpetMineView>();
            mine.Render(Vector3.zero, Vector3.up, false);
            Assert.That(mine.IsOpen, Is.False, "飛んでいる間に足が開いている");
            mine.PreviewSet(Vector3.zero, Vector3.up);
            Assert.That(mine.IsOpen, Is.True, "張り付いても足が開かない");
        }

        [Test]
        public void Helicopter_TurnsItsRotorsAgainstEachOther_AndCarriesWithShortStraps()
        {
            GameObject go = Load("Helicopter");
            var view = go.GetComponent<CarrierHelicopterView>();
            view.Restart();
            view.Render(Vector3.up * 3f, 1, true, 0f);
            Transform front = go.GetComponentsInChildren<Transform>().First(t => t.name == "RotorFront");
            Transform rear = go.GetComponentsInChildren<Transform>().First(t => t.name == "RotorRear");
            Quaternion f0 = front.localRotation;
            Quaternion r0 = rear.localRotation;
            view.Render(Vector3.up * 3f, 1, true, 0.01f);
            (Quaternion.Inverse(f0) * front.localRotation).ToAngleAxis(out float fa, out Vector3 fx);
            (Quaternion.Inverse(r0) * rear.localRotation).ToAngleAxis(out float ra, out Vector3 rx);
            Assert.That(fa, Is.GreaterThan(1f), "前のローターが回らない");
            Assert.That(ra, Is.GreaterThan(1f), "後ろのローターが回らない");
            Assert.That(Vector3.Dot(fx, rx), Is.LessThan(0f), "2 つのローターが同じ向きに回っている（実物は逆に回して、機体が回らないようにする）");
            Assert.That(view.LongestStrap, Is.LessThan(1.25f), "吊り帯が伸びすぎている");
            Assert.That(CarrierHelicopterView.LoadBelow, Is.EqualTo(CharacterPresets.Juggernaut().Movement.HalfHeight + 0.25f).Within(1e-4f), "戦車の体の大きさと、吊る高さが合わない");
        }

        [Test]
        public void Straps_EndOnTheHull()
        {
            // 帯の先（輪の長さ 0.08m ほど上）が、戦車の車体の面に載っている（宙に浮かない・車体に埋まらない）。
            var view = Load("Helicopter").GetComponent<CarrierHelicopterView>();
            var tank = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Characters/Juggernaut/Juggernaut.prefab"));
            _tank = tank;
            Transform body = tank.GetComponentsInChildren<Transform>().First(t => t.name == "Body");
            var hull = body.gameObject.AddComponent<MeshCollider>();
            hull.sharedMesh = body.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            for (int i = 0; i < 4; i++)
            {
                Vector3 lug = tank.transform.position + view.LugAt(i) + new Vector3(0f, CarrierHelicopterView.LoadBelow, 0f);
                Assert.That(hull.Raycast(new Ray(lug + Vector3.up, Vector3.down), out RaycastHit hit, 3f), Is.True, $"帯 {i} の下に車体がない");
                Assert.That(lug.y - hit.point.y, Is.InRange(0.03f, 0.13f), $"帯 {i} の先が車体の面に載っていない");
            }
        }
    }
}
