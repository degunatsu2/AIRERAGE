using System.Collections.Generic;
using System.Linq;
using Airerage.Runtime.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>STORM RUNNER の 3D モデル（docs/26）のプレハブ: 人型に共通の決まりと、小物・ストックホルダー。</summary>
    public sealed class StormRunnerModelTests : HumanoidModelTests
    {
        protected override Spec Model { get; } = new Spec
        {
            Name = "StormRunner", Prefix = "SR", Shoe = "SR_Shoe_L",
            Parts = new[]
            {
                "SR_Body", "SR_Eyes", "SR_Teeth", "SR_Hair_Base", "SR_Hair_Bangs", "SR_Hair_Ponytail", "SR_Hair_Strands", "SR_Jacket", "SR_Shirt", "SR_Shorts",
                "SR_CompressionShorts", "SR_Socks", "SR_Shoe_L", "SR_Shoe_R", "SR_Gear", "SR_GearLight",
            },
            OtherShaders = { ["GearLight"] = "Airerage/CharacterLit" },
            Top = new Vector2(1.55f, 1.65f), ShoulderHeight = new Vector2(1.20f, 1.25f), ShoulderWidth = new Vector2(0.11f, 0.14f), HemAt65 = 70f,
        };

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
        public void HoldingPoint_IsAtTheLeftAnkle()
        {
            Transform socket = Bone("SOCKET_StockHolder_LeftAnkle");
            Assert.That(socket.parent.name, Is.EqualTo("LowerLeg.L").Or.EqualTo("Foot.L"));
            Assert.That(socket.position.y, Is.InRange(0.05f, 0.25f));
            Assert.That(socket.GetComponents<Component>().Length, Is.EqualTo(1), "見えない目印だけ");
        }
    }
}
