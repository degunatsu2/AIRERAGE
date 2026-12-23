using System.Collections.Generic;
using System.Linq;
using Airerage.Runtime.Presentation;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>ストックホルダー（docs/25）のプレハブ: 部品の名前・大きさ・材質・色・門が、制作の指示どおりか。</summary>
    public sealed class StockHolderTests
    {
        private const string PrefabPath = "Assets/_Project/Models/Equipment/StockHolder/StockHolder.prefab";

        private static readonly string[] Parts =
        {
            "SH_Body_Frame", "SH_Core_Housing", "SH_Core_Glass", "SH_Core_Inner", "SH_Accent_Ring", "SH_Accent_Line", "SH_Lock_Gate", "SH_Accent_Gate", "SH_Hinge",
            "SH_Back_Mount", "SH_Details", "SH_Engraving",
        };

        private GameObject _holder;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, PrefabPath);
            _holder = Object.Instantiate(prefab);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_holder);
        }

        [Test]
        public void Parts_HaveTheAgreedNamesAndMaterials()
        {
            Dictionary<string, MeshRenderer> found = _holder.GetComponentsInChildren<MeshRenderer>().Where(r => !r.name.EndsWith("_Far")).ToDictionary(r => r.name);
            Assert.That(found.Keys, Is.EquivalentTo(Parts));
            foreach (MeshRenderer part in found.Values)
            {
                Assert.That(part.sharedMaterials.All(m => m != null && m.name.StartsWith("M_SH_")), Is.True, part.name);
            }
            Assert.That(found["SH_Core_Glass"].sharedMaterial.name, Is.EqualTo("M_SH_Core_Glass"));
            Assert.That(found["SH_Accent_Ring"].sharedMaterial.name, Is.EqualTo("M_SH_Accent"));
        }

        [Test]
        public void Size_IsWithinTheBrief()
        {
            Bounds bounds = _holder.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) =>
            {
                a.Encapsulate(b);
                return a;
            });
            Vector3 size = bounds.size * 1000f;
            Assert.That(size.x, Is.InRange(50f, 70f), "幅 mm");
            Assert.That(size.y, Is.InRange(65f, 85f), "高さ mm");
            Assert.That(size.z, Is.InRange(15f, 25f), "厚み mm");
        }

        [Test]
        public void Resonance_TintsCoreAndAccentsTogether()
        {
            var view = _holder.GetComponent<StockHolderView>();
            var red = new Color(1f, 0.2f, 0.1f);
            view.Resonance = red;
            var block = new MaterialPropertyBlock();
            foreach (string name in new[] { "SH_Core_Inner", "SH_Accent_Ring", "SH_Accent_Line", "SH_Accent_Gate", "SH_Core_Inner_Far", "SH_Accent_Gate_Far" })
            {
                Part(name).GetComponent<Renderer>().GetPropertyBlock(block);
                // 色は線形に直して持つので、丸めの分だけ違ってよい（Unity の Color の == は近ければ等しい）。
                Assert.That(block.GetColor("_PaintColor") == red, Is.True, $"{name}: {block.GetColor("_PaintColor")}");
            }
        }

        [Test]
        public void Gate_SwingsIntoTheLoop()
        {
            var view = _holder.GetComponent<StockHolderView>();
            Transform gate = Part("SH_Lock_Gate");
            Vector3 middle = Part("SH_Body_Frame").GetComponent<Renderer>().bounds.center;
            Bounds shut = gate.GetComponent<Renderer>().bounds;
            view.GateOpen = 1f;
            Bounds open = gate.GetComponent<Renderer>().bounds;
            Assert.That(Mathf.Abs(open.center.x - middle.x), Is.LessThan(Mathf.Abs(shut.center.x - middle.x) - 0.002f));
            Assert.That(Part("SH_Accent_Gate").parent, Is.EqualTo(gate));
        }

        // 大きな平らな面の頂点の法線は、面の向きとそろっている（ずれていると、平らな板に折れ目のような陰が出る）。
        [Test]
        public void LargeFlatFaces_KeepTheirNormals([Values("SH_Back_Mount", "SH_Core_Housing")] string name)
        {
            Mesh mesh = Part(name).GetComponent<MeshFilter>().sharedMesh;
            using Mesh.MeshDataArray array = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
            Mesh.MeshData data = array[0];
            using var positions = new NativeArray<Vector3>(data.vertexCount, Allocator.TempJob);
            using var normals = new NativeArray<Vector3>(data.vertexCount, Allocator.TempJob);
            data.GetVertices(positions);
            data.GetNormals(normals);
            int checkedFaces = 0;
            int bent = 0;
            float worst = 1f;
            for (int sub = 0; sub < data.subMeshCount; sub++)
            {
                using var indices = new NativeArray<int>(data.GetSubMesh(sub).indexCount, Allocator.TempJob);
                data.GetIndices(indices, sub);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 cross = Vector3.Cross(positions[indices[i + 1]] - positions[indices[i]], positions[indices[i + 2]] - positions[indices[i]]);
                    // 両側に広い面だけ（8 mm² より大きい三角形）。
                    if (cross.magnitude * 0.5f < 8e-6f)
                    {
                        continue;
                    }
                    checkedFaces++;
                    float least = 1f;
                    for (int k = 0; k < 3; k++)
                    {
                        least = Mathf.Min(least, Vector3.Dot(cross.normalized, normals[indices[i + k]]));
                    }
                    worst = Mathf.Min(worst, least);
                    bent += least < 0.99f ? 1 : 0;
                }
            }
            Assert.That(checkedFaces, Is.GreaterThan(0));
            Assert.That(bent, Is.Zero, $"{name}: 大きな面 {checkedFaces} 枚のうち {bent} 枚の法線がずれている（最小 {worst:F3}）");
        }

        private Transform Part(string name)
        {
            return _holder.GetComponentsInChildren<Transform>().Single(t => t.name == name);
        }
    }
}
