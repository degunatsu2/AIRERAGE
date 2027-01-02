using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>SPACE TRAVELER の 3D モデル（docs/30）のプレハブ: 人型に共通の決まりと、長い髪・長いコートの揺れる骨。</summary>
    public sealed class SpaceTravelerModelTests : HumanoidModelTests
    {
        protected override Spec Model { get; } = new Spec
        {
            Name = "SpaceTraveler", Prefix = "ST", Shoe = "ST_Boot_L",
            Parts = new[]
            {
                "ST_Body", "ST_Eyes", "ST_Teeth", "ST_Hair_Base", "ST_Hair_Bangs", "ST_Hair_Sides", "ST_Hair_Back", "ST_Coat", "ST_Shirt", "ST_Jeans", "ST_Boot_L", "ST_Boot_R",
            },
            Top = new Vector2(1.66f, 1.71f), ShoulderHeight = new Vector2(1.31f, 1.37f), ShoulderWidth = new Vector2(0.10f, 0.13f), HemAt65 = 65f,
        };

        // 揺れる骨の鎖（tools/characters/space_traveler/rig.py の CHAINS と同じ）: 名前・左右・付け根の骨・数。
        private static readonly (string Chain, string Side, string Parent, int Count)[] Chains =
        {
            ("HairBang", "", "Head", 2), ("HairSide", ".L", "Head", 4), ("HairSide", ".R", "Head", 4),
            ("HairBack", "", "Head", 6), ("HairBack", ".L", "Head", 6), ("HairBack", ".R", "Head", 6), ("HairFlow", ".L", "Head", 5), ("HairFlow", ".R", "Head", 5),
            ("CoatFront", ".L", "JacketHem.L", 5), ("CoatFront", ".R", "JacketHem.R", 5), ("CoatSide", ".L", "Hips", 5), ("CoatSide", ".R", "Hips", 5),
            ("CoatRear", ".L", "Hips", 5), ("CoatRear", ".R", "Hips", 5), ("CoatBack", ".L", "Hips", 5), ("CoatBack", ".R", "Hips", 5),
        };

        [Test]
        public void HairAndCoat_HaveChainsOfBonesToSway()
        {
            Transform[] used = _model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.name == "ST_Hair_Bangs" || r.name == "ST_Hair_Sides" || r.name == "ST_Hair_Back" || r.name == "ST_Coat")
                .SelectMany(r => r.bones).ToArray();
            foreach ((string chain, string side, string parent, int count) in Chains)
            {
                for (int i = 1; i <= count; i++)
                {
                    Transform bone = Bone($"{chain}{i}{side}");
                    Assert.That(bone.parent.name, Is.EqualTo(i == 1 ? parent : $"{chain}{i - 1}{side}"), bone.name);
                    Assert.That(used, Does.Contain(bone), "髪かコートの網が付いていく: " + bone.name);
                }
            }
        }

        [Test]
        public void LongHairAndCoat_ReachTheAgreedHeights()
        {
            // 立ち絵の、腰までの長い髪と、足首の近くまでの長いコート。
            Bounds hair = BoundsOf("ST_Hair_Back");
            Assert.That(hair.min.y, Is.InRange(0.78f, 0.90f), "後ろ髪の毛先");
            Bounds coat = BoundsOf("ST_Coat");
            Assert.That(coat.min.y, Is.InRange(0.12f, 0.20f), "コートのすそ");
        }
    }
}
