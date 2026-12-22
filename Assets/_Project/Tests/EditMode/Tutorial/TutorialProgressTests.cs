using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Core.Tutorial;
using NUnit.Framework;

namespace Airerage.Core.Tests.Tutorial
{
    /// <summary>
    /// チュートリアルの進み具合（docs/23 T10-19。A-1）: 手順ごとの目標の判定（作った状態で）と、チュートリアルのステージ（Stage_Tutorial）を
    /// 写した地形で、輪・アンカー・コイン・拠点が本当の動きで届くか（JUMP の輪は 1 回のジャンプでは届かず、空中ジャンプで届くなど）。
    /// </summary>
    public sealed class TutorialProgressTests
    {
        private static readonly Vector3 Half = new Vector3(0.4f, 0.9f, 0.4f);

        private static TutorialObservation At(Vector3 position)
        {
            var player = new CharacterState { Position = position, Grounded = true };
            return new TutorialObservation { Player = player, PlayerHalf = Half };
        }

        private static TutorialProgress Single(TutorialStep step)
        {
            return new TutorialProgress(new[] { step, new TutorialStep("END", TutorialGoal.Bank) });
        }

        [Test]
        public void ReachRing_CompletesOnlyWhenTheBoxTouchesTheRing()
        {
            TutorialProgress progress = Single(new TutorialStep("MOVE", TutorialGoal.ReachRing, new Vector2(3f, 1f), 0.9f));
            Assert.IsFalse(progress.Observe(At(new Vector3(0f, 0.9f, 0f))));
            Assert.IsFalse(progress.Observe(At(new Vector3(1.6f, 0.9f, 0f))), "箱の端 2.0 は輪の端 2.1 に届いていない");
            Assert.IsTrue(progress.Observe(At(new Vector3(1.8f, 0.9f, 0f))));
            Assert.AreEqual(1, progress.StepIndex);
        }

        [Test]
        public void ReachRing_RequireWire_CountsOnlyWhileAttached()
        {
            TutorialProgress progress = Single(new TutorialStep("REEL", TutorialGoal.ReachRing, new Vector2(0f, 5f), 1f, requireWire: true));
            TutorialObservation inside = At(new Vector3(0f, 5f, 0f));
            Assert.IsFalse(progress.Observe(inside), "つながっていなければ数えない");
            inside.Player.Wire.Phase = Airerage.Core.Wire.WirePhase.Attached;
            Assert.IsTrue(progress.Observe(inside));
        }

        [Test]
        public void HitDummy_CountsOnlyHitsAfterTheStepStarted()
        {
            var steps = new[]
            {
                new TutorialStep("MOVE", TutorialGoal.ReachRing, new Vector2(100f, 0f), 0.5f),
                new TutorialStep("ATTACK", TutorialGoal.HitDummy, count: 2),
                new TutorialStep("END", TutorialGoal.Bank),
            };
            var progress = new TutorialProgress(steps);
            TutorialObservation o = At(Vector3.Zero);
            o.HasDummy = true;
            progress.Observe(o);
            o.Dummy.Combat.LastDamagedTick = 10;
            progress.Observe(o);
            Assert.AreEqual(0, progress.Count, "前の手順の間に当てた分は数えない");
            progress.Skip();
            Assert.AreEqual(1, progress.StepIndex);
            progress.Observe(o);
            Assert.AreEqual(0, progress.Count, "当て直していなければ数えない");
            o.Dummy.Combat.LastDamagedTick = 20;
            Assert.IsFalse(progress.Observe(o));
            Assert.AreEqual(1, progress.Count);
            progress.Observe(o);
            Assert.AreEqual(1, progress.Count, "同じ命中を 2 回数えない");
            o.Dummy.Combat.LastDamagedTick = 26;
            Assert.IsTrue(progress.Observe(o));
            Assert.AreEqual(2, progress.StepIndex);
            Assert.AreEqual(1, progress.Skipped);
        }

        [Test]
        public void Guard_CountsGuardsAndJustGuards_AndIgnoresAReset()
        {
            TutorialProgress progress = Single(new TutorialStep("GUARD", TutorialGoal.Guard, count: 3));
            TutorialObservation o = At(Vector3.Zero);
            o.Player.Combat.GuardedCount = 5;
            progress.Observe(o);
            o.Player.Combat.GuardedCount = 6;
            progress.Observe(o);
            Assert.AreEqual(1, progress.Count);
            o.Player.Combat.GuardedCount = 0;
            o.Player.Combat.JustGuardCount = 0;
            progress.Observe(o);
            Assert.AreEqual(1, progress.Count, "撃破で数が元に戻っても減らさない");
            o.Player.Combat.JustGuardCount = 1;
            progress.Observe(o);
            o.Player.Combat.GuardedCount = 1;
            Assert.IsTrue(progress.Observe(o));
        }

        [Test]
        public void Swing_NeedsSpeedSoonAfterReleasingTheWire()
        {
            TutorialProgress progress = Single(new TutorialStep("SWING", TutorialGoal.Swing, speed: 16f));
            TutorialObservation o = At(new Vector3(0f, 8f, 0f));
            o.Player.Grounded = false;
            o.Player.Velocity = new Vector3(20f, 0f, 0f);
            Assert.IsFalse(progress.Observe(o), "ワイヤーを使っていなければ数えない（走ってからのジャンプなど）");
            o.Player.Wire.Phase = Airerage.Core.Wire.WirePhase.Attached;
            Assert.IsFalse(progress.Observe(o), "つながっている間は数えない");
            o.Player.Wire.Phase = Airerage.Core.Wire.WirePhase.Ready;
            o.Player.Velocity = new Vector3(10f, 5f, 0f);
            Assert.IsFalse(progress.Observe(o), "外した瞬間の速さが足りない");
            for (int i = 0; i < TutorialCourse.SwingWindowTicks + 2; i++)
            {
                progress.Observe(o);
            }
            o.Player.Velocity = new Vector3(20f, 0f, 0f);
            Assert.IsFalse(progress.Observe(o), "外してから時間がたった後の速さは数えない");
            o.Player.Wire.Phase = Airerage.Core.Wire.WirePhase.Attached;
            progress.Observe(o);
            o.Player.Wire.Phase = Airerage.Core.Wire.WirePhase.Ready;
            o.Player.Velocity = new Vector3(13f, 10f, 0f);
            Assert.IsTrue(progress.Observe(o));
        }

        [Test]
        public void UseSkills_NeedsBothSpecials()
        {
            TutorialProgress progress = Single(new TutorialStep("SKILLS", TutorialGoal.UseSkills));
            TutorialObservation o = At(Vector3.Zero);
            o.Player.Action = new ActionState { Kind = ActionKind.Attack, Attack = AttackSlot.Special1 };
            Assert.IsFalse(progress.Observe(o));
            Assert.IsTrue(progress.UsedSpecial1);
            o.Player.Action = new ActionState { Kind = ActionKind.Attack, Attack = AttackSlot.Ground };
            Assert.IsFalse(progress.Observe(o));
            Assert.AreEqual(1, progress.Count);
            o.Player.Action = new ActionState { Kind = ActionKind.Attack, Attack = AttackSlot.Special2 };
            Assert.IsTrue(progress.Observe(o));
        }

        [Test]
        public void CollectCoins_CountsCoinsThatVanishNearThePlayerOnly()
        {
            TutorialProgress progress = Single(new TutorialStep("COINS", TutorialGoal.CollectCoins, count: 2));
            var near = new FieldCoin(1, new Vector2(0.5f, 1f), 1, 0, 0);
            var far = new FieldCoin(2, new Vector2(20f, 10f), 1, 0, 0);
            var nearer = new FieldCoin(3, new Vector2(-0.5f, 1.5f), 3, 0, 0);
            TutorialObservation o = At(new Vector3(0f, 0.9f, 0f));
            o.Coins = new List<FieldCoin> { near, far, nearer };
            progress.Observe(o);
            o.Coins = new List<FieldCoin> { nearer };
            Assert.IsFalse(progress.Observe(o));
            Assert.AreEqual(1, progress.Count, "遠くで消えたコインは数えない");
            o.Coins = new List<FieldCoin> { new FieldCoin(4, new Vector2(30f, 0f), 1, 0, 0) };
            Assert.IsTrue(progress.Observe(o));
        }

        [Test]
        public void Bank_CompletesWhenBankedCoinsIncrease_AndSkipFinishesTheCourse()
        {
            var progress = new TutorialProgress(new[] { new TutorialStep("BANK", TutorialGoal.Bank), new TutorialStep("X", TutorialGoal.AttachWire) });
            TutorialObservation o = At(Vector3.Zero);
            o.Player.Coins.Held = 3;
            o.Player.Coins.Banked = 4;
            Assert.IsFalse(progress.Observe(o));
            o.Player.Coins.Held = 0;
            o.Player.Coins.Banked = 7;
            Assert.IsTrue(progress.Observe(o));
            progress.Skip();
            Assert.IsTrue(progress.Finished);
            Assert.IsNull(progress.Current);
            Assert.IsFalse(progress.Observe(o), "終えた後は何もしない");
            progress.Skip();
            Assert.AreEqual(2, progress.StepIndex);
        }

        [Test]
        public void Course_HasTenStepsInTeachingOrder()
        {
            IReadOnlyList<TutorialStep> steps = TutorialCourse.Create();
            var ids = new List<string>();
            foreach (TutorialStep step in steps)
            {
                ids.Add(step.Id);
            }
            CollectionAssert.AreEqual(new[] { "MOVE", "JUMP", "WIRE", "REEL", "SWING", "ATTACK", "GUARD", "SKILLS", "COINS", "BANK" }, ids);
            Assert.IsTrue(steps[6].DummyAttacks, "ガードの手順の間だけ的が攻撃してくる");
            Assert.IsFalse(steps[5].DummyAttacks);
        }

        // ---- チュートリアルのステージを写した地形で、本当の動きで届くか ----

        private const int Player = 0;

        private static SimWorld TutorialGround()
        {
            BoxTerrain terrain = new BoxTerrain()
                .AddBox(-8f, -2f, 22f, 0f, attachable: false)
                .AddBox(-26f, -2f, -14f, 0f, attachable: false)
                .AddBox(10f, 5.4f, 16f, 6f, attachable: true)
                .AddAnchor(TutorialCourse.WireAnchor.X, TutorialCourse.WireAnchor.Y);
            var coins = new List<CoinSpawnPoint>();
            foreach (Vector2 spot in TutorialCourse.CoinSpots)
            {
                coins.Add(new CoinSpawnPoint(spot, 1));
            }
            var world = new SimWorld(terrain, new StageBounds(-42f, -16f, 38f, 30f), null, MatchRules.FreePlay(), coins,
                new[] { new BankSpot(TutorialCourse.BankSpot, true) });
            CharacterConfig standard = CharacterPresets.Standard();
            world.AddCharacter(standard, new Vector3(TutorialCourse.PlayerSpawn.X, standard.Movement.HalfHeight + 0.01f, 0f), 1);
            world.AddCharacter(standard, new Vector3(TutorialCourse.DummySpawn.X, standard.Movement.HalfHeight + 0.01f, 0f), -1);
            return world;
        }

        private static TutorialObservation Observe(SimWorld world)
        {
            return new TutorialObservation
            {
                Player = world.GetState(Player),
                PlayerHalf = world.GetConfig(Player).Movement.HalfExtents,
                HasDummy = true,
                Dummy = world.GetState(1),
                Coins = world.Coins.Field.Coins,
            };
        }

        // inputFor(tick) で maxTicks 進め、手順 stepIndex（ほかの手順は飛ばす）を終えたティックを返す（終えなければ -1）。
        private static int Run(int stepIndex, System.Func<int, SimWorld, PlayerInput> inputFor, int maxTicks, int settleTicks = 30)
        {
            SimWorld world = TutorialGround();
            var inputs = new PlayerInput[2];
            for (int i = 0; i < settleTicks; i++)
            {
                world.Step(inputs);
            }
            var progress = new TutorialProgress(TutorialCourse.Create());
            progress.Observe(Observe(world));
            while (progress.StepIndex < stepIndex)
            {
                progress.Skip();
            }
            for (int tick = 0; tick < maxTicks; tick++)
            {
                inputs[Player] = inputFor(tick, world);
                world.Step(inputs);
                if (progress.Observe(Observe(world)))
                {
                    return tick;
                }
            }
            return -1;
        }

        [Test]
        public void Shown_AddsEachThingAtTheStepThatTeachesIt_AndSkippingKeepsUp()
        {
            var progress = new TutorialProgress(TutorialCourse.Create());
            var expected = new[]
            {
                TutorialProps.None,
                TutorialProps.None,
                TutorialProps.Anchors,
                TutorialProps.Anchors,
                TutorialProps.Anchors,
                TutorialProps.Anchors | TutorialProps.Dummy,
                TutorialProps.Anchors | TutorialProps.Dummy,
                TutorialProps.Anchors | TutorialProps.Dummy | TutorialProps.SkillPlates,
                TutorialProps.Anchors | TutorialProps.Dummy | TutorialProps.SkillPlates | TutorialProps.Coins,
                TutorialProps.All,
            };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], progress.Shown, progress.Current.Id);
                progress.Skip();
            }
            Assert.IsTrue(progress.Finished);
            Assert.AreEqual(TutorialProps.All, progress.Shown);
        }

        [Test]
        public void Attack_DoesNotCountTheDummyBeingReset()
        {
            TutorialProgress progress = Single(new TutorialStep("ATTACK", TutorialGoal.HitDummy, count: 3));
            TutorialObservation o = At(Vector3.Zero);
            o.HasDummy = true;
            progress.Observe(o);
            o.Dummy.Combat.LastDamagedTick = 40;
            progress.Observe(o);
            Assert.AreEqual(1, progress.Count);
            o.Dummy.Combat.LastDamagedTick = 0;
            progress.Observe(o);
            Assert.AreEqual(1, progress.Count, "撃破などで時刻が 0 に戻っても数えない");
            o.Dummy.Combat.LastDamagedTick = 90;
            progress.Observe(o);
            Assert.AreEqual(2, progress.Count);
        }

        [Test]
        public void Coins_JumpingUpTheLineCollectsThree_AndTheBankIsReachableAcrossTheGap()
        {
            int coins = System.Array.FindIndex(new List<TutorialStep>(TutorialCourse.Create()).ToArray(), s => s.Id == "COINS");
            // 右へ走りながら跳び、頂点で空中ジャンプ（的の上を越える）。
            int collected = Run(coins, (t, w) => PlayerInput.FromAxes(1f, 0f,
                (t >= 24 && t < 34) || (t >= 48 && t < 54) ? InputButtons.Jump : InputButtons.None), 180);
            Assert.GreaterOrEqual(collected, 0, "跳んで空中ジャンプすれば、並んだコインを 3 つ拾える");

            // 左へ走って谷の手前で跳び、空中ジャンプして左の床へ。床の上で跳べば拠点に触れる（所持コインは先に渡しておく）。
            int bank = coins + 1;
            bool given = false;
            int banked = Run(bank, (t, w) =>
            {
                if (!given)
                {
                    given = true;
                    CharacterState state = w.GetState(Player);
                    state.Coins.Held = 3;
                    w.SetState(Player, state);
                }
                float x = w.GetState(Player).Position.X;
                bool jump = (t >= 8 && t < 22) || (t >= 34 && t < 44) || (x < -16f && t % 60 < 12);
                float move = x > -18.5f ? -1f : 0f;
                return PlayerInput.FromAxes(move, 0f, jump ? InputButtons.Jump : InputButtons.None);
            }, 400);
            Assert.GreaterOrEqual(banked, 0, "谷を跳び越えて、左の床で跳べば拠点に届く");
        }

        [Test]
        public void Move_RunningRightReachesTheRing()
        {
            int done = Run(0, (t, w) => PlayerInput.FromAxes(1f, 0f, InputButtons.None), 120);
            Assert.GreaterOrEqual(done, 0, "右へ走って 2 秒以内に MOVE の輪に届く");
        }

        // 輪の下へ走ってから、tick ごとに跳ぶ（secondJumpTick が負なら 1 回だけ）。
        private static PlayerInput Jumps(int tick, SimWorld world, int secondJumpTick)
        {
            float dx = TutorialCourse.Create()[1].Target.X - world.GetState(Player).Position.X;
            float move = System.Math.Abs(dx) > 0.2f ? System.Math.Sign(dx) : 0f;
            bool jump = (tick >= 20 && tick < 26) || (secondJumpTick >= 0 && tick >= secondJumpTick && tick < secondJumpTick + 4);
            return PlayerInput.FromAxes(move, 0f, jump ? InputButtons.Jump : InputButtons.None);
        }

        [Test]
        public void Jump_OneJumpFallsShort_ButAnAirJumpReaches()
        {
            Assert.AreEqual(-1, Run(1, (t, w) => Jumps(t, w, -1), 150), "1 回のジャンプ（押し続け）では JUMP の輪に届かない");
            Assert.GreaterOrEqual(Run(1, (t, w) => Jumps(t, w, 44), 150), 0, "頂点の近くで空中ジャンプすれば届く");
        }

        // アンカーへワイヤーを撃って、つないだまま上（巻き取り）を押し続ける。
        private static PlayerInput ReelToAnchor(int tick, SimWorld world)
        {
            CharacterState state = world.GetState(Player);
            Vector2 toAnchor = TutorialCourse.WireAnchor - new Vector2(state.Position.X, state.Position.Y);
            bool jump = tick < 4;
            InputButtons buttons = (jump ? InputButtons.Jump : InputButtons.None) | (tick >= 10 ? InputButtons.Wire : InputButtons.None);
            return PlayerInput.FromAxes(0f, tick >= 14 ? 1f : 0f, buttons).WithAim(toAnchor, 1f);
        }

        [Test]
        public void Wire_FromTheSpawnTheAnchorIsInReach()
        {
            Assert.GreaterOrEqual(Run(2, ReelToAnchor, 90), 0, "出現位置で跳んで撃てば、光らせたアンカーにつながる");
        }

        [Test]
        public void Reel_HoldingUpWhileAttachedReachesTheRing()
        {
            Assert.GreaterOrEqual(Run(3, ReelToAnchor, 200), 0, "アンカーにつないで上を押し続ければ REEL の輪に届く");
        }

        [Test]
        public void Swing_ReleasingAFastSwingIsFastEnough()
        {
            // アンカーにつなぎ、右へ振ってから、いちばん速くなる頃に離す（外した直後の速さを見る）。
            int released = -1;
            int done = Run(4, (tick, world) =>
            {
                CharacterState state = world.GetState(Player);
                Vector2 toAnchor = TutorialCourse.WireAnchor - new Vector2(state.Position.X, state.Position.Y);
                bool attached = state.Wire.IsPulling;
                if (released < 0 && attached && TutorialProgress.Speed(state) >= TutorialCourse.SwingSpeed + 1f)
                {
                    released = tick;
                }
                bool hold = tick >= 10 && released < 0;
                InputButtons buttons = (tick < 4 ? InputButtons.Jump : InputButtons.None) | (hold ? InputButtons.Wire : InputButtons.None);
                return PlayerInput.FromAxes(attached ? 1f : 0f, 0f, buttons).WithAim(toAnchor, 1f);
            }, 240);
            Assert.GreaterOrEqual(released, 0, "振っている間に SWING の速さを超える");
            Assert.GreaterOrEqual(done, released, "超えたところで離せば SWING を終える");
        }
    }
}
