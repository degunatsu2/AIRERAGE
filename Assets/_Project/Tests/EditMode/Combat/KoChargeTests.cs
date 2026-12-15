using System.Numerics;
using Airerage.Core.Combat;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Core.Tests.Support;
using NUnit.Framework;

namespace Airerage.Core.Tests.Combat
{
    /// <summary>
    /// 撃破技の溜め（S-8。docs/23_quality_up_plan.md 6.6）: 撃破技を出して攻撃ボタンを押し続けると、判定が出る 1 ティック前で止まって
    /// ためる（最長 1 秒）。ためた分だけ威力と吹き飛びが上がり、FATAL になりやすくなる。
    /// </summary>
    public class KoChargeTests
    {
        private static PlayerInput HoldDownAttack => PlayerInput.FromAxes(0f, -1f, InputButtons.Attack);

        // 高い空中で、撃破技（STANDARD は空中・下）を出したところ。
        private static SimHarness StartKoMove()
        {
            var harness = new SimHarness(TestArenas.Ground(), spawn: new Vector3(0f, 80f, 0f));
            harness.Step(HoldDownAttack);
            Assert.That(harness.State.Action.Attack, Is.EqualTo(harness.Config.Combat.KoAttack), "前提: 撃破技を出した");
            Assert.That(harness.State.Action.Ticks, Is.EqualTo(0));
            return harness;
        }

        [Test]
        public void HoldingAttack_StopsTheKoMoveJustBeforeItsHit_AndChargesUpToTheMax()
        {
            SimHarness harness = StartKoMove();
            CombatTuning combat = harness.Config.Combat;
            int pause = combat.KoChargeTick();
            Assert.That(pause, Is.EqualTo(combat.AirDown.FirstHitTick - 1), "判定の 1 ティック前で止まる");

            harness.Step(HoldDownAttack, pause);
            Assert.That(harness.State.Action.Ticks, Is.EqualTo(pause));
            Assert.That(harness.State.Action.KoCharge, Is.EqualTo(0), "止まる所に来るまではためない");

            harness.Step(HoldDownAttack, 20);
            Assert.That(harness.State.Action.Ticks, Is.EqualTo(pause), "押している間に進んだ");
            Assert.That(harness.State.Action.KoCharge, Is.EqualTo(20));
            Assert.That(harness.State.Action.KoCharging, Is.True);
            Assert.That(ActionController.CurrentPhase(harness.State, combat), Is.EqualTo(AttackPhase.Startup), "ためている間に判定が出た");

            harness.Step(HoldDownAttack, combat.KoChargeMaxTicks);
            Assert.That(harness.State.Action.KoCharge, Is.EqualTo(combat.KoChargeMaxTicks), "最長を超えてためた");
            Assert.That(harness.State.Action.Ticks, Is.GreaterThan(pause), "最長までためたら、押していても出る");
            Assert.That(harness.State.Action.KoCharging, Is.False);
        }

        [Test]
        public void ReleasingTheButton_FiresAtOnce_WithTheChargeSoFar()
        {
            SimHarness harness = StartKoMove();
            int pause = harness.Config.Combat.KoChargeTick();
            harness.Step(HoldDownAttack, pause + 25);
            Assert.That(harness.State.Action.KoCharge, Is.EqualTo(25), "前提: 25 ティックためた");

            harness.Step(default);
            Assert.That(harness.State.Action.Ticks, Is.EqualTo(pause + 1), "離したのに出ない");
            Assert.That(harness.State.Action.KoCharge, Is.EqualTo(25), "ためた長さが消えた");
            Assert.That(harness.Config.Combat.KoChargeBonus(25), Is.EqualTo(40 * 25 / 60));
        }

        [Test]
        public void TappingAttack_DoesNotCharge_AndKeepsTheUsualTiming()
        {
            SimHarness harness = StartKoMove();
            CombatTuning combat = harness.Config.Combat;
            harness.Step(default, combat.AirDown.FirstHitTick);

            Assert.That(harness.State.Action.Ticks, Is.EqualTo(combat.AirDown.FirstHitTick), "いつもの発生から遅れた");
            Assert.That(harness.State.Action.KoCharge, Is.EqualTo(0));
            Assert.That(ActionController.CurrentPhase(harness.State, combat), Is.EqualTo(AttackPhase.Active));
        }

        [Test]
        public void HoldingANormalAttack_DoesNotCharge()
        {
            var harness = new SimHarness(TestArenas.Ground(), spawn: new Vector3(0f, 80f, 0f));
            harness.Step(PlayerInput.FromAxes(0f, 0f, InputButtons.Attack));
            Assert.That(harness.State.Action.Attack, Is.EqualTo(AttackSlot.AirNeutral), "前提: 撃破技でない攻撃");
            harness.Step(PlayerInput.FromAxes(0f, 0f, InputButtons.Attack), 10);

            Assert.That(harness.State.Action.Ticks, Is.EqualTo(10));
            Assert.That(harness.State.Action.KoCharge, Is.EqualTo(0));
        }

        [Test]
        public void TheCharge_RaisesThePower_AndLowersTheFatalSpeed()
        {
            // 速さで強くなる撃破技（STANDARD）: FATAL になる速さが、最後までためると半分（14 → 7 m/s）。威力と吹き飛びは +40%。
            CharacterConfig standard = CharacterPresets.Standard();
            CombatTuning combat = standard.Combat;
            AttackPower none = AttackPower.Of(KoState(combat, 0, 10f), 0, standard, 1);
            AttackPower half = AttackPower.Of(KoState(combat, 30, 10f), 0, standard, 1);
            AttackPower full = AttackPower.Of(KoState(combat, combat.KoChargeMaxTicks, 10f), 0, standard, 1);

            Assert.That(none.Fatal, Is.False, "前提: 10 m/s ではふつう FATAL でない");
            Assert.That(half.Fatal, Is.False, "半分ためて 10.5 m/s まで下がっただけ");
            Assert.That(full.Fatal, Is.True, "最後までためても FATAL にならない");
            Assert.That(combat.FatalStrikeSpeedAfter(combat.KoChargeMaxTicks), Is.EqualTo(combat.FatalStrikeSpeed / 2f));
            Assert.That(full.BonusPercent - none.BonusPercent, Is.EqualTo(combat.KoChargeBonusPercent));
            Assert.That(full.KnockbackBonusPercent - none.KnockbackBonusPercent, Is.EqualTo(combat.KoChargeBonusPercent));
            Assert.That(half.BonusPercent - none.BonusPercent, Is.EqualTo(combat.KoChargeBonusPercent / 2));
            Assert.That((full.Sources & PowerSource.KoCharge) != 0, Is.True);
            Assert.That((none.Sources & PowerSource.KoCharge) != 0, Is.False);
        }

        [Test]
        public void AFullCharge_IsFatal_ForKoMovesThatDoNotUseSpeed()
        {
            // 速さで強くならない撃破技（SOLDERER の空中横など）は、最後までためると FATAL。
            CharacterConfig solderer = CharacterPresets.Solderer();
            CombatTuning combat = solderer.Combat;
            Assert.That(combat.Get(combat.KoAttack).SpeedScaled, Is.False, "前提");

            Assert.That(AttackPower.Of(KoState(combat, combat.KoChargeMaxTicks - 1, 0f), 0, solderer, 1).Fatal, Is.False);
            AttackPower full = AttackPower.Of(KoState(combat, combat.KoChargeMaxTicks, 0f), 0, solderer, 1);
            Assert.That(full.Fatal, Is.True);
            Assert.That(full.BonusPercent, Is.EqualTo(combat.KoChargeBonusPercent));
        }

        [Test]
        public void OnlySimpleKoMoves_CanBeCharged()
        {
            // 押し続ける技（JUGGERNAUT の地上技）と判定のない技（PASTRY CHEF のスケールを落とす技）は、その技の決まりのまま。
            Assert.That(CharacterPresets.Juggernaut().Combat.KoChargeTick(), Is.EqualTo(-1));
            Assert.That(CharacterPresets.PastryChef().Combat.KoChargeTick(), Is.EqualTo(-1));
            foreach (CharacterConfig config in new[]
            {
                CharacterPresets.Standard(), CharacterPresets.RiskTaker(), CharacterPresets.StormRunner(), CharacterPresets.SpaceTraveler(),
                CharacterPresets.Solderer(), CharacterPresets.Thief(),
            })
            {
                CombatTuning combat = config.Combat;
                Assert.That(combat.KoChargeTick(), Is.EqualTo(System.Math.Max(0, combat.Get(combat.KoAttack).FirstHitTick - 1)),
                    $"{combat.Get(combat.KoAttack).Name} が判定の前で止まらない");
            }
        }

        [Test]
        public void TheRuleOff_DisablesTheCharge_ForEveryone()
        {
            var rules = new MatchRules { CountdownTicks = 0, DurationTicks = 0, KoCharge = false };
            var config = new CharacterConfig();
            var world = new SimWorld(TestArenas.Ground(), null, null, rules);
            world.AddCharacter(config, new Vector3(0f, 80f, 0f));
            Assert.That(world.GetConfig(0).Combat.KoChargeMaxTicks, Is.EqualTo(0));
            Assert.That(config.Combat.KoChargeMaxTicks, Is.GreaterThan(0), "もとの調整値を書き換えた");

            int pause = config.Combat.KoChargeTick();
            world.Step(new[] { HoldDownAttack });
            for (int i = 0; i < pause + 5; i++)
            {
                world.Step(new[] { HoldDownAttack });
            }
            Assert.That(world.GetState(0).Action.Ticks, Is.EqualTo(pause + 5), "溜めを切ったのに止まった");
            Assert.That(world.GetState(0).Action.KoCharge, Is.EqualTo(0));
        }

        [Test]
        public void TheCharge_IsTheSameWhenReplayed()
        {
            ulong Run()
            {
                SimHarness harness = StartKoMove();
                harness.Step(HoldDownAttack, 40);
                harness.Step(default, 30);
                return StateCodec.Checksum(harness.State);
            }
            Assert.That(Run(), Is.EqualTo(Run()));
        }

        private static CharacterState KoState(CombatTuning combat, int charge, float strikeSpeed)
        {
            CharacterState state = CharacterState.Spawn(Vector3.Zero, 1);
            state.Action = new ActionState
            {
                Kind = ActionKind.Attack, Attack = combat.KoAttack, Ticks = combat.Get(combat.KoAttack).FirstHitTick, KoCharge = charge,
                StrikeSpeed = strikeSpeed,
            };
            return state;
        }
    }
}
