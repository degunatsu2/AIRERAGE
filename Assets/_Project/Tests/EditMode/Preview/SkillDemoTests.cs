using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Combat;
using Airerage.Core.Preview;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using NUnit.Framework;

namespace Airerage.Core.Tests.Preview
{
    /// <summary>
    /// 技の見本（docs/23 T10-13。A-2）: どのキャラクターのどの技（Q・E・R）でも、見本の台本で技が出て、終わり、演じる人が部屋から
    /// 出ない。攻撃の技は的に当たる。同じ見本は何度動かしても同じ。
    /// </summary>
    public sealed class SkillDemoTests
    {
        private static readonly (string Name, Func<CharacterConfig> Create)[] Characters =
        {
            ("STANDARD", CharacterPresets.Standard),
            ("RISK TAKER", CharacterPresets.RiskTaker),
            ("STORM RUNNER", CharacterPresets.StormRunner),
            ("SPACE TRAVELER", CharacterPresets.SpaceTraveler),
            ("PASTRY CHEF", CharacterPresets.PastryChef),
            ("SOLDERER", CharacterPresets.Solderer),
            ("THIEF", CharacterPresets.Thief),
            ("JUGGERNAUT", CharacterPresets.Juggernaut),
        };

        private static readonly AttackSlot[] Slots = { AttackSlot.Special1, AttackSlot.Special2, AttackSlot.Super };

        // 当てる技（見本で的に当たるはずの効果の種類）。
        private static readonly SkillEffect[] Strikes =
        {
            SkillEffect.None, SkillEffect.Missile, SkillEffect.BallLightning, SkillEffect.TeaParty, SkillEffect.Flak, SkillEffect.Mine,
            SkillEffect.CosmicRay, SkillEffect.CoinBoost,
        };

        public static IEnumerable<TestCaseData> AllSkills()
        {
            foreach ((string name, Func<CharacterConfig> create) in Characters)
            {
                foreach (AttackSlot slot in Slots)
                {
                    yield return new TestCaseData(name, slot).SetName($"Demo_{name.Replace(' ', '_')}_{slot}");
                }
            }
        }

        private static CharacterConfig Create(string name)
        {
            foreach ((string n, Func<CharacterConfig> create) in Characters)
            {
                if (n == name)
                {
                    return create();
                }
            }
            throw new ArgumentException(name);
        }

        [TestCaseSource(nameof(AllSkills))]
        public void Demo_UsesTheSkill_AndStaysInTheRoom(string name, AttackSlot slot)
        {
            var origin = new Vector2(0f, -2000f);
            var demo = new SkillDemo(Create(name), slot, origin);
            int limit = SkillDemo.MaxScriptTicks + SkillDemo.TailTicks + 1;
            float maxOut = 0f;
            while (!demo.Finished && demo.Tick < limit)
            {
                demo.Step();
                CharacterState self = demo.World.GetState(SkillDemo.Performer);
                if (!self.Combat.IsAway)
                {
                    float outX = Math.Abs(self.Position.X - origin.X) - SkillDemo.RoomHalfWidth;
                    float below = origin.Y - (self.Position.Y - demo.World.GetConfig(SkillDemo.Performer).Movement.HalfHeight);
                    maxOut = Math.Max(maxOut, Math.Max(outX, below));
                }
            }
            TestContext.WriteLine($"{name} {slot} {demo.Attack.Effect}: ticks={demo.Tick} estimate={demo.EstimatedTicks} used={demo.Used} hit={demo.TargetHit}");
            Assert.That(demo.Finished, Is.True, $"{name} の {slot} の見本が {limit} ティックで終わらない");
            Assert.That(demo.Used, Is.True, $"{name} の {slot}（{demo.Attack.Effect}）を見本で出せていない");
            Assert.That(demo.PerformerDefeated, Is.False, $"{name} の {slot} の見本で演じる人が撃破された");
            Assert.That(maxOut, Is.LessThan(0.05f), $"{name} の {slot} の見本で演じる人が部屋の外へ出た");
            if (Array.IndexOf(Strikes, demo.Attack.Effect) >= 0)
            {
                Assert.That(demo.TargetHit, Is.True, $"{name} の {slot}（{demo.Attack.Effect}）が見本で的に当たらない");
            }
        }

        [Test]
        public void Demo_IsTheSameEveryTime_AndWherever()
        {
            foreach ((string name, Func<CharacterConfig> create) in Characters)
            {
                foreach (AttackSlot slot in Slots)
                {
                    var a = new SkillDemo(create(), slot, Vector2.Zero);
                    var b = new SkillDemo(create(), slot, Vector2.Zero);
                    var far = new SkillDemo(create(), slot, new Vector2(0f, -2000f));
                    while (!a.Finished)
                    {
                        a.Step();
                        b.Step();
                        far.Step();
                    }
                    Assert.That(b.World.GetState(SkillDemo.Performer), Is.EqualTo(a.World.GetState(SkillDemo.Performer)), $"{name} {slot}: 同じ見本で違う結果");
                    Assert.That(far.Used, Is.EqualTo(a.Used), $"{name} {slot}: 遠くに置くと技が出るかが変わる");
                    Assert.That(far.TargetHit, Is.EqualTo(a.TargetHit), $"{name} {slot}: 遠くに置くと的に当たるかが変わる");
                }
            }
        }

        [Test]
        public void Demo_RejectsNormalAttacks()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SkillDemo(CharacterPresets.Standard(), AttackSlot.Ground, Vector2.Zero));
        }
    }
}
