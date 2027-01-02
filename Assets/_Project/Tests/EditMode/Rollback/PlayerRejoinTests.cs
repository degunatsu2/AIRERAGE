using System;
using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Rollback;
using Airerage.Core.Simulation;
using Airerage.Core.Tests.Support;
using NUnit.Framework;

namespace Airerage.Core.Tests.Rollback
{
    /// <summary>
    /// 切断からの復帰（docs/23 T10-23 A-12）: 抜けた人の入力は、ホストが延ばす期限までだけ「抜けた」で確定し、ホストが決めた戻るティックから
    /// その人の入力を使う。戻る人は確定した入力でワールドを進めてから途中で始める。全員が同じ結果になる。
    /// </summary>
    public class PlayerRejoinTests
    {
        private static readonly RollbackSettings Settings = new RollbackSettings { InputDelayTicks = 2, MaxPredictionTicks = 8 };

        [Test]
        public void LeaverRejoins_EveryoneStaysInSync_WithTheTrueInputs()
        {
            var network = new PseudoNetwork(3, Settings, latencyFrames: 3, jitterFrames: 2, lossRate: 0.1, seed: 11);
            network.RunUntil(150, maxFrames: 2000);

            int fromTick = network.RemovePlayer(2, noticeLatencyFrames: 4, leaseLeadTicks: 20);
            network.RunUntil(320, maxFrames: 4000);
            Assert.That(network.Sessions[0].HasLeft(2), Is.True);
            Assert.That(network.Worlds[0].GetState(2).Combat.HasLeft, Is.True, "抜けた人に印がつかない");
            Assert.That(network.Sessions[0].ConfirmedTick, Is.LessThanOrEqualTo(network.Sessions[0].DepartedThrough(2)),
                "期限より先まで、抜けた入力で確定した");

            int returnTick = network.Rejoin(2);
            network.RunUntil(700, maxFrames: 6000);

            Assert.That(returnTick, Is.GreaterThan(320), "戻るティックが、残りの人がもう確定したティックより前");
            Assert.That(network.ChecksumMismatches, Is.EqualTo(0), "確定した状態がそろわない");
            Assert.That(network.ComparedTicks, Is.GreaterThan(600));
            Assert.That(network.ResumedWorldStates.Count, Is.EqualTo(1));
            Assert.That(network.ResumedWorldStates[0].Combat.HasLeft, Is.True, "途中から始めたワールドで、戻る人がまだ抜けていない");
            ulong reference = network.Reference(700).Checksum();
            for (int p = 0; p < 3; p++)
            {
                Assert.That(network.Worlds[p].Checksum(), Is.EqualTo(reference), $"プレイヤー {p} の状態が、本当の入力だけで計算したものと違う");
                Assert.That(network.Worlds[p].GetState(2).Combat.HasLeft, Is.False, "戻った人の印が外れない");
                Assert.That(network.Exchanges[p].UnackedCount, Is.LessThan(40), "だれかの確認を待ち続けている");
            }
            for (int p = 0; p < 2; p++)
            {
                Assert.That(network.Sessions[p].HasLeft(2), Is.False);
            }
            IReadOnlyList<PlayerInput[]> log = network.ConfirmedLog;
            Assert.That(log[fromTick - 1][2].IsHeld(InputButtons.Leave), Is.False);
            Assert.That(log[fromTick][2], Is.EqualTo(PlayerInput.Departed), "抜けたティックから抜けた入力で確定していない");
            Assert.That(log[returnTick - 1][2], Is.EqualTo(PlayerInput.Departed));
            Assert.That(log[returnTick][2].IsHeld(InputButtons.Leave), Is.False, "戻るティックから、その人の入力で確定していない");
        }

        [Test]
        public void RejoinWithoutLoss_DoesNotStallTheOthersForLong()
        {
            var network = new PseudoNetwork(3, Settings, latencyFrames: 2, jitterFrames: 0, lossRate: 0.0, seed: 3);
            network.RunUntil(120, maxFrames: 2000);
            network.RemovePlayer(1, noticeLatencyFrames: 2, leaseLeadTicks: 20);
            network.RunUntil(240, maxFrames: 4000);
            int stalled = network.StalledFramesOf(0) + network.StalledFramesOf(2);

            network.Rejoin(1);
            network.RunUntil(400, maxFrames: 4000);

            Assert.That(network.ChecksumMismatches, Is.EqualTo(0));
            Assert.That(network.StalledFramesOf(0) + network.StalledFramesOf(2) - stalled, Is.LessThan(10), "戻る人を待って、ほかの人が長く止まった");
            Assert.That(network.Worlds[0].Checksum(), Is.EqualTo(network.Reference(400).Checksum()));
        }

        [Test]
        public void LeaseLimitsTheConfirmedTick_UntilItIsExtended()
        {
            RollbackSession session = Create(0, out _);
            session.AddRemoteInput(1, 2, Inputs.Right);
            session.RemovePlayer(1, 3, 10);
            for (int i = 0; i < 12; i++)
            {
                session.AdvanceFrame(Inputs.Right);
            }

            Assert.That(session.ConfirmedTick, Is.EqualTo(10), "期限より先まで確定した");
            Assert.That(session.CanAdvance, Is.True, "期限の先を予測で進められない");
            Assert.That(session.ExtendDeparture(1, 30), Is.True);
            Assert.That(session.ExtendDeparture(1, 20), Is.False, "期限が短くなった（遅れて届いた古い期限）");
            Assert.That(session.DepartedThrough(1), Is.EqualTo(30));
            Assert.That(session.ConfirmedTick, Is.EqualTo(Math.Min(30, session.LocalInputTick - 1)));
            int rollbacks = session.RollbackCount;
            session.AdvanceFrame(Inputs.Right);
            Assert.That(session.RollbackCount, Is.EqualTo(rollbacks), "期限の先は抜けたままと予測していたのに、巻き戻した");
        }

        [Test]
        public void EndDeparture_CannotReturnBeforeTheLease_AndUsesTheInputsFromTheReturnTick()
        {
            RollbackSession session = Create(0, out SimWorld world);
            session.AddRemoteInput(1, 2, Inputs.Right);
            session.RemovePlayer(1, 3, 10);
            for (int i = 0; i < 6; i++)
            {
                session.AdvanceFrame(Inputs.Right);
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => session.EndDeparture(1, 10), "期限（10）までに戻った");
            session.EndDeparture(1, 12);
            Assert.That(session.HasLeft(1), Is.False);
            Assert.Throws<InvalidOperationException>(() => session.EndDeparture(1, 20), "戻った人がもう一度戻った");
            for (int t = 12; t < 20; t++)
            {
                session.AddRemoteInput(1, t, Inputs.Left);
            }
            for (int i = 0; i < 16; i++)
            {
                session.AdvanceFrame(Inputs.Right);
            }

            Assert.That(world.GetState(1).Combat.HasLeft, Is.False, "戻った人の印が外れない");
            Assert.That(session.TryGetInput(1, 11, out _), Is.False);
            Assert.That(session.ConfirmedTick, Is.EqualTo(19), "戻った人の入力で確定していない");
            Assert.Throws<InvalidOperationException>(() => session.RemovePlayer(1, 5, 30), "前に抜けていた区間と重なる");
        }

        [Test]
        public void ForeverDeparture_CannotEnd()
        {
            RollbackSession session = Create(0, out _);
            session.AddRemoteInput(1, 2, Inputs.Right);
            session.RemovePlayer(1, 3);

            Assert.That(session.DepartedThrough(1), Is.EqualTo(AwaySpans.Forever));
            Assert.Throws<InvalidOperationException>(() => session.EndDeparture(1, 100));
            Assert.That(session.ExtendDeparture(1, 50), Is.False);
        }

        [Test]
        public void ResumedSession_StartsMidMatch_WithTheLocalInputsAtTheReturnTick()
        {
            SimWorld world = MakeWorld(3);
            var inputs = new[] { default(PlayerInput), PlayerInput.Departed, default(PlayerInput) };
            for (int t = 0; t < 40; t++)
            {
                world.Step(inputs);
            }
            var others = new[] { new RollbackSession.AwayPlayer(2, 30, 45, false) };
            RollbackSession session = RollbackSession.Resume(world, 1, Settings, 5, others);

            Assert.That(session.CurrentTick, Is.EqualTo(40));
            Assert.That(session.FirstInputTick, Is.EqualTo(40));
            Assert.That(session.LocalInputTick, Is.EqualTo(42), "戻るティック（始めるティック＋入力遅延）から自分の入力を使わない");
            Assert.That(session.HasLeft(1), Is.False);
            Assert.That(session.HasLeft(2), Is.True);
            Assert.That(session.ConfirmedTick, Is.EqualTo(39), "始めるティックより前が確定していない");
            Assert.Throws<ArgumentOutOfRangeException>(() => session.AddRemoteInput(0, 39, default), "始めるティックより前の入力を受け取った");

            session.AddRemoteInput(0, 40, Inputs.Right);
            session.AddRemoteInput(0, 41, Inputs.Right);
            session.AdvanceFrame(Inputs.Left);
            session.AdvanceFrame(Inputs.Left);
            session.AddRemoteInput(0, 42, Inputs.Right);
            session.AdvanceFrame(Inputs.Left);

            Assert.That(world.GetState(1).Combat.HasLeft, Is.False, "戻るティックで、自分の印が外れない");
            Assert.Throws<ArgumentOutOfRangeException>(
                () => RollbackSession.Resume(MakeWorld(3), 1, Settings, 0, new[] { new RollbackSession.AwayPlayer(2, 10, 20, false) }),
                "始めるティック（0）より後に抜けた人を、抜けているものとして渡せた");
        }

        [Test]
        public void Exchange_RestoredAfterBeingAlone_SendsOnlyTheInputsItStillHas()
        {
            InputExchange a = CreateExchange(0);
            a.AdvanceFrame(Inputs.Jump);
            a.RemovePlayer(1, 2, 2, new List<PlayerInput>(), 2);
            for (int i = 0; i < 30; i++)
            {
                a.AdvanceFrame(Inputs.Right);
                a.ExtendDeparture(1, a.Session.LocalInputTick + 5);
            }
            Assert.That(a.UnackedCount, Is.EqualTo(0), "相手がいないのに入力を残している");

            int returnTick = a.Session.DepartedThrough(1) + 1;
            a.RestorePlayer(1, returnTick);
            InputMessage empty = a.BuildMessage(1);
            a.AdvanceFrame(Inputs.Left);
            InputMessage next = a.BuildMessage(1);

            Assert.That(a.HasLeft(1), Is.False);
            Assert.That(empty.Inputs.Count, Is.EqualTo(0), "もう持っていない入力を送ろうとした");
            Assert.That(next.Inputs.Count, Is.EqualTo(1));
            Assert.That(next.StartTick, Is.EqualTo(a.Session.LocalInputTick - 1));
            Assert.Throws<InvalidOperationException>(() => a.RestorePlayer(1, returnTick + 10), "抜けていない人を戻した");
        }

        [Test]
        public void RejoinedCharacter_WaitsToRespawn_AtItsSpawn_AndKeepsItsCoins()
        {
            SimWorld world = MakeWorld(2);
            CharacterState state = world.GetState(1);
            state.Coins.Banked = 30;
            world.SetState(1, state);
            var away = new[] { default(PlayerInput), PlayerInput.Departed };
            for (int t = 0; t < 30; t++)
            {
                world.Step(away);
            }
            CharacterState departed = world.GetState(1);
            world.Step(new[] { default(PlayerInput), Inputs.Right });
            CharacterState back = world.GetState(1);

            Assert.That(departed.Combat.HasLeft, Is.True);
            Assert.That(back.Combat.HasLeft, Is.False, "戻った人の印が外れない");
            Assert.That(back.Combat.RespawnTicksLeft, Is.EqualTo(world.Rules.RespawnDelayTicks - 1), "撃破の後と同じように復帰を待たない");
            Assert.That(back.Combat.IsUntouchable, Is.True);
            Assert.That(back.Position, Is.EqualTo(departed.Position), "戻った人が出現位置にいない");
            Assert.That(back.Combat.Falls, Is.EqualTo(departed.Combat.Falls), "戻ったことを撃破されたと数えた");
            Assert.That(back.Coins.Banked, Is.EqualTo(30));
        }

        [Test]
        public void RejoinedCharacter_InMissions_WaitsForTheNextRound()
        {
            var rules = new MatchRules { CountdownTicks = 0, DurationTicks = 0, Game = MatchGame.Missions };
            CharacterState back = KnockoutResolver.Rejoined(LeftState(), rules);

            Assert.That(back.Combat.HasLeft, Is.False);
            Assert.That(back.Combat.Eliminated, Is.True, "ラウンドの途中から加わった");
            Assert.That(MissionRules.Participates(back), Is.True, "次のラウンドで復活しない");
        }

        [Test]
        public void AwaySpans_KeepTheirOrder_AndForgetOldClosedSpans()
        {
            var spans = new AwaySpans();
            spans.Begin(10, 9);
            Assert.That(spans.IsAway && !spans.Covers(10), Is.True, "期限が決まっていないティックを抜けたとした");
            Assert.That(spans.Extend(20), Is.True);
            spans.End(25);
            Assert.Throws<ArgumentOutOfRangeException>(() => spans.Begin(25, 30), "前の区間と重なった");
            spans.Begin(40, 50);

            Assert.That(spans.Covers(10) && spans.Covers(25) && spans.Covers(45), Is.True);
            Assert.That(spans.Covers(26) || spans.Covers(51), Is.False);
            spans.Forget(30);
            Assert.That(spans.Count, Is.EqualTo(1));
            Assert.That(spans.Covers(10), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => spans.End(45), "期限より前に戻った");
        }

        private static CharacterState LeftState()
        {
            SimWorld world = MakeWorld(2);
            world.Step(new[] { default(PlayerInput), PlayerInput.Departed });
            return world.GetState(1);
        }

        private static SimWorld MakeWorld(int players)
        {
            var world = new SimWorld(TestArenas.Playground());
            for (int p = 0; p < players; p++)
            {
                world.AddCharacter(new CharacterConfig(), PseudoNetwork.Spawns[p]);
            }
            return world;
        }

        private static RollbackSession Create(int localPlayer, out SimWorld world)
        {
            world = MakeWorld(2);
            return new RollbackSession(world, localPlayer, Settings);
        }

        private static InputExchange CreateExchange(int localPlayer)
        {
            return new InputExchange(Create(localPlayer, out _), Settings);
        }
    }
}
