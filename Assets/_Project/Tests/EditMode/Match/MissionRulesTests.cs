using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Common;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Core.Tests.Support;
using NUnit.Framework;

namespace Airerage.Core.Tests.Match
{
    /// <summary>
    /// ミッションサバイバル（M-10。docs/23_quality_up_plan.md 6.7）: ミッションを全員に出し、達成できなかった人が脱落、最後の 1 人が 1 ポイントを得て
    /// 全員が復活、規定のポイントで試合が終わる。制限時間は 10 秒から 2 問ごとに 1 秒短く、いちばん短くて 5 秒。全員が失敗したら、だれも脱落しない（D-108）。
    /// </summary>
    public class MissionRulesTests
    {
        private const float GroundY = 0.91f;
        private static readonly StageBounds Bounds = new StageBounds(-60f, -30f, 60f, 40f);

        private static MatchRules Rules(int seed, int target = 3)
        {
            return new MatchRules
            {
                CountdownTicks = 0, DurationTicks = 0, Game = MatchGame.Missions, Seed = seed, MissionTargetPoints = target,
                CoinChain = false,
            };
        }

        // 最初のミッションが kind になる種（拠点のないステージ・10 秒）。
        private static int SeedFor(MissionKind kind)
        {
            for (int seed = 0; seed < 100000; seed++)
            {
                if (MissionRules.Pick(seed, 0, null, 10, hasBank: false) == kind)
                {
                    return seed;
                }
            }
            Assert.Fail($"{kind} が最初に出る種が見つからない");
            return 0;
        }

        private static SimWorld World(MatchRules rules, params float[] xs)
        {
            var world = new SimWorld(TestArenas.Ground(), Bounds, null, rules);
            foreach (float x in xs)
            {
                world.AddCharacter(new CharacterConfig(), new Vector3(x, GroundY, 0f));
            }
            return world;
        }

        private static void Step(SimWorld world, int ticks, PlayerInput[] inputs = null)
        {
            inputs = inputs ?? new PlayerInput[world.CharacterCount];
            for (int i = 0; i < ticks; i++)
            {
                world.Step(inputs);
            }
        }

        private static void Place(SimWorld world, int index, float x, float y)
        {
            CharacterState state = world.GetState(index);
            state.Position = new Vector3(x, y, 0f);
            state.Velocity = Vector3.Zero;
            world.SetState(index, state);
        }

        private static List<CharacterState> States(SimWorld world)
        {
            var states = new List<CharacterState>();
            for (int i = 0; i < world.CharacterCount; i++)
            {
                states.Add(world.GetState(i));
            }
            return states;
        }

        // 最初のミッションが出てから、判定のティックまで進める（判定したティックで止まる）。
        private static void StepToJudgement(SimWorld world)
        {
            Step(world, 1);
            int judge = world.Match.MissionStartTick + world.Match.MissionLimitTicks;
            Step(world, judge - world.Tick);
            Assert.That(world.Match.MissionJudged, Is.True, world.Match.ToString());
        }

        [Test]
        public void TheTimeLimit_StartsAtTenSeconds_ShortensEveryTwoMissions_DownToFive()
        {
            var rules = new MatchRules();
            var seconds = new List<int>();
            for (int k = 0; k < 13; k++)
            {
                seconds.Add(MissionRules.LimitTicks(rules, k) / SimTime.TicksPerSecond);
            }
            Assert.That(seconds, Is.EqualTo(new[] { 10, 10, 9, 9, 8, 8, 7, 7, 6, 6, 5, 5, 5 }));
            var custom = new MatchRules { MissionStartSeconds = 8, MissionShortenEvery = 3, MissionMinSeconds = 6 };
            Assert.That(MissionRules.LimitTicks(custom, 0), Is.EqualTo(8 * 60));
            Assert.That(MissionRules.LimitTicks(custom, 3), Is.EqualTo(7 * 60));
            Assert.That(MissionRules.LimitTicks(custom, 30), Is.EqualTo(6 * 60));
        }

        [Test]
        public void TheMissionKind_ComesFromTheSeed_NeverRepeats_AndSkipsTheBankWhenItIsFarOrMissing()
        {
            var seen = new HashSet<MissionKind>();
            MissionKind? previous = null;
            for (int serial = 0; serial < 400; serial++)
            {
                MissionKind kind = MissionRules.Pick(77, serial, previous, 10, hasBank: true);
                Assert.That(kind, Is.EqualTo(MissionRules.Pick(77, serial, previous, 10, hasBank: true)), "同じ種なら同じ種類");
                Assert.That(kind, Is.Not.EqualTo(previous), "前と同じ種類は続けない");
                seen.Add(kind);
                previous = kind;
                Assert.That(MissionRules.Pick(77, serial, null, 5, hasBank: true), Is.Not.EqualTo(MissionKind.TouchBank), "5 秒では拠点まで行かせない");
                Assert.That(MissionRules.Pick(77, serial, null, 10, hasBank: false), Is.Not.EqualTo(MissionKind.TouchBank), "拠点のないステージ");
            }
            Assert.That(seen.Count, Is.EqualTo(MissionRules.Catalog.Length), "どの種類も出る");
        }

        [Test]
        public void TheFirstMission_IsGivenToEveryoneWhenTheMatchStarts()
        {
            SimWorld world = World(Rules(5), -10f, 10f);
            Assert.That(world.Match.MissionSerial, Is.EqualTo(-1));
            Step(world, 1);
            MatchState match = world.Match;
            Assert.That(match.MissionSerial, Is.EqualTo(0));
            Assert.That(match.MissionRound, Is.EqualTo(1));
            Assert.That(match.MissionLimitTicks, Is.EqualTo(10 * SimTime.TicksPerSecond));
            Assert.That(MissionRules.TicksLeft(match, world.Tick), Is.EqualTo(match.MissionLimitTicks));
            Assert.That(world.GetState(0).Mission.Result, Is.EqualTo(MissionResult.Pending));
        }

        [Test]
        public void ThoseWhoFail_AreEliminated_AndTheLastOneStandingGetsAPoint_ThenEveryoneComesBack()
        {
            SimWorld world = World(Rules(SeedFor(MissionKind.EndLeft)), -10f, 10f, 12f);
            Assert.That(world.Rules.Seed, Is.GreaterThanOrEqualTo(0));
            StepToJudgement(world);
            MatchState match = world.Match;
            Assert.That(match.MissionKind, Is.EqualTo(MissionKind.EndLeft));
            Assert.That(world.GetState(0).Mission.Result, Is.EqualTo(MissionResult.Cleared));
            Assert.That(world.GetState(1).Combat.Eliminated, Is.True, "右にいた人は脱落");
            Assert.That(world.GetState(2).Combat.Eliminated, Is.True);
            Assert.That(world.GetState(0).Combat.Eliminated, Is.False);
            Assert.That(match.RoundWinner, Is.EqualTo(0));
            Assert.That(world.GetState(0).Mission.Points, Is.EqualTo(1));
            Assert.That(world.GetState(1).Mission.Points, Is.EqualTo(0));
            Assert.That(match.MissionNextTick, Is.EqualTo(world.Tick + world.Rules.MissionRoundGapTicks));

            // 脱落した人は見えず、触れられず、動かない。
            CharacterState out1 = world.GetState(1);
            Assert.That(out1.Combat.IsWaitingToRespawn && out1.Combat.IsUntouchable, Is.True);
            var right = new PlayerInput[] { default, new PlayerInput(127, 0, InputButtons.None), default };
            Step(world, 30, right);
            Assert.That(world.GetState(1).Position.X, Is.EqualTo(out1.Position.X), "脱落した人は動かない");

            // 次のラウンド: 全員が出現位置から復活し、制限時間も初めに戻る。
            Step(world, match.MissionNextTick - world.Tick);
            match = world.Match;
            Assert.That(match.MissionRound, Is.EqualTo(2));
            Assert.That(match.MissionInRound, Is.EqualTo(0));
            Assert.That(match.MissionSerial, Is.EqualTo(1));
            Assert.That(match.MissionLimitTicks, Is.EqualTo(10 * SimTime.TicksPerSecond));
            for (int i = 0; i < 3; i++)
            {
                CharacterState state = world.GetState(i);
                Assert.That(state.Combat.Eliminated, Is.False);
                Assert.That(state.Combat.InvincibleTicksLeft, Is.EqualTo(world.Rules.InvincibleTicks));
                Assert.That(state.Combat.Falls, Is.EqualTo(0), "復活は撃破に数えない");
            }
            Assert.That(world.GetState(0).Position.X, Is.EqualTo(-10f), "残った人も出現位置から");
            Assert.That(world.GetState(0).Mission.Points, Is.EqualTo(1), "ポイントは残る");
        }

        [Test]
        public void WhenEveryoneFails_NobodyIsEliminated_AndTheNextMissionIsShorterOnlyEveryTwo()
        {
            SimWorld world = World(Rules(SeedFor(MissionKind.EndRight)), -10f, -12f);
            StepToJudgement(world);
            MatchState match = world.Match;
            Assert.That(match.MissionAllFailed, Is.True);
            Assert.That(world.GetState(0).Combat.Eliminated || world.GetState(1).Combat.Eliminated, Is.False, "全員が失敗したら、だれも脱落しない");
            Assert.That(match.RoundWinner, Is.EqualTo(-1));
            Assert.That(match.MissionNextTick, Is.EqualTo(world.Tick + world.Rules.MissionGapTicks));
            Step(world, match.MissionNextTick - world.Tick);
            Assert.That(world.Match.MissionInRound, Is.EqualTo(1));
            Assert.That(world.Match.MissionLimitTicks, Is.EqualTo(10 * SimTime.TicksPerSecond), "2 問目はまだ 10 秒");
            Assert.That(world.Match.MissionKind, Is.Not.EqualTo(MissionKind.EndRight), "同じ種類は続けない");
        }

        [Test]
        public void ReachingTheTarget_EndsTheMatch_AndTheRankingUsesPoints()
        {
            SimWorld world = World(Rules(SeedFor(MissionKind.EndLeft), target: 1), 10f, -10f);
            StepToJudgement(world);
            int judged = world.Tick;
            MatchState match = world.Match;
            Assert.That(match.Winner, Is.EqualTo(1));
            Assert.That(match.EndTick, Is.EqualTo(judged + world.Rules.MissionEndDelayTicks));
            Assert.That(world.Phase, Is.EqualTo(MatchPhase.Playing), "+1 を見せる間は続く");
            Step(world, match.EndTick - world.Tick);
            Assert.That(world.Phase, Is.EqualTo(MatchPhase.Finished));
            List<CharacterState> states = States(world);
            Assert.That(TeamRules.ScoreOf(states, 1, world.Rules), Is.EqualTo(1));
            Assert.That(TeamRules.ScoreOf(states, 0, world.Rules), Is.EqualTo(0));
            Assert.That(MatchResults.Rank(states, -1, world.Rules)[0], Is.EqualTo(1), "ポイントの多い人が 1 位");
            Assert.That(world.Match.MissionSerial, Is.EqualTo(0), "終わったら次のミッションは出ない");
        }

        [Test]
        public void DontTouchTheGround_FailsTheMomentYouLand_AfterTheGraceTime()
        {
            SimWorld world = World(Rules(SeedFor(MissionKind.NoGround)), -10f, 10f);
            Step(world, 1);
            Assert.That(world.Match.MissionKind, Is.EqualTo(MissionKind.NoGround));
            // 1 番の人は空中にとどめる。
            for (int t = 0; t < world.Rules.MissionGraceTicks; t++)
            {
                Place(world, 1, 10f, 20f);
                Step(world, 1);
            }
            Assert.That(world.GetState(0).Mission.Result, Is.EqualTo(MissionResult.Pending), "出てすぐは失敗にしない");
            Place(world, 1, 10f, 20f);
            Step(world, 1);
            Assert.That(world.GetState(0).Mission.Result, Is.EqualTo(MissionResult.Failed), "猶予が過ぎたら、地面にいた人はその場で失敗");
            Assert.That(world.GetState(1).Mission.Result, Is.EqualTo(MissionResult.Pending));
            int judge = world.Match.MissionStartTick + world.Match.MissionLimitTicks;
            while (world.Tick < judge)
            {
                Place(world, 1, 10f, 20f);
                Step(world, 1);
            }
            Assert.That(world.GetState(1).Mission.Result, Is.EqualTo(MissionResult.Cleared), "最後まで触れなければ達成");
            Assert.That(world.GetState(0).Combat.Eliminated, Is.True);
        }

        [Test]
        public void BeingKnockedOutDuringAMission_FailsIt()
        {
            SimWorld world = World(Rules(SeedFor(MissionKind.EndLeft)), -10f, -12f);
            Step(world, 5);
            Place(world, 1, -10f, -50f);
            Step(world, 1);
            CharacterState knocked = world.GetState(1);
            Assert.That(knocked.Combat.Falls, Is.EqualTo(1));
            Assert.That(knocked.Mission.Result, Is.EqualTo(MissionResult.Failed), "落ちたらアウト");
        }

        [Test]
        public void AttackFourTimes_ClearsTheMomentTheFourthAttackStarts()
        {
            SimWorld world = World(Rules(SeedFor(MissionKind.Attack)), -10f, 10f);
            Step(world, 1);
            Assert.That(world.Match.MissionKind, Is.EqualTo(MissionKind.Attack));
            var press = new PlayerInput[] { new PlayerInput(0, 0, InputButtons.Attack), default };
            var release = new PlayerInput[2];
            int attacks = 0;
            for (int t = 0; t < 500 && world.GetState(0).Mission.Result == MissionResult.Pending; t++)
            {
                int serial = world.GetState(0).Combat.AttackSerial;
                Step(world, 1, t % 60 == 0 ? press : release);
                attacks += world.GetState(0).Combat.AttackSerial - serial;
            }
            Assert.That(world.GetState(0).Mission.Result, Is.EqualTo(MissionResult.Cleared));
            Assert.That(attacks, Is.EqualTo(4));
            Assert.That(world.GetState(1).Mission.Result, Is.EqualTo(MissionResult.Pending), "攻撃していない人はまだ");
        }

        [Test]
        public void InATeamMatch_TheLastTeamStanding_GivesEveryMemberAPoint()
        {
            SimWorld world = World(Rules(SeedFor(MissionKind.EndLeft)), -10f, 10f, -12f, 12f);
            world.SetTeam(0, 1);
            world.SetTeam(1, 2);
            world.SetTeam(2, 1);
            world.SetTeam(3, 2);
            StepToJudgement(world);
            Assert.That(world.Match.RoundWinner, Is.EqualTo(0));
            List<CharacterState> states = States(world);
            Assert.That(states[0].Mission.Points, Is.EqualTo(1));
            Assert.That(states[2].Mission.Points, Is.EqualTo(1), "同じチームの人も 1 ポイント");
            Assert.That(states[1].Mission.Points, Is.EqualTo(0));
            Assert.That(TeamRules.ScoreOf(states, 2, world.Rules), Is.EqualTo(1), "チームの値は全員が一緒に得た数（足さない）");
        }

        [Test]
        public void PointsSurviveBeingKnockedOut()
        {
            SimWorld world = World(Rules(SeedFor(MissionKind.EndLeft)), -10f, 10f);
            StepToJudgement(world);
            Assert.That(world.GetState(0).Mission.Points, Is.EqualTo(1));
            Place(world, 0, -10f, -50f);
            Step(world, 1);
            Assert.That(world.GetState(0).Combat.Falls, Is.EqualTo(1));
            Assert.That(world.GetState(0).Mission.Points, Is.EqualTo(1));
        }

        [Test]
        public void TheSameInputs_GiveTheSameMatch()
        {
            ulong Run()
            {
                SimWorld world = World(Rules(1234), -10f, 10f, 0f);
                var inputs = new PlayerInput[3];
                ulong sum = 0;
                for (int t = 0; t < 1500; t++)
                {
                    inputs[0] = new PlayerInput((sbyte)(t % 120 < 60 ? 127 : -127), 0, t % 40 == 0 ? InputButtons.Jump : InputButtons.None);
                    inputs[1] = new PlayerInput(0, 0, t % 50 == 0 ? InputButtons.Attack : InputButtons.None);
                    world.Step(inputs);
                    sum = sum * 31 + world.Checksum();
                }
                Assert.That(world.Match.MissionSerial, Is.GreaterThan(0), "何問か進む");
                return sum;
            }

            Assert.That(Run(), Is.EqualTo(Run()));
        }

        [Test]
        public void CoinMatches_GiveNoMissions_AndTheBankStillBanksInCoinMatchesOnly()
        {
            var coins = new MatchRules { CountdownTicks = 0, DurationTicks = 0 };
            var world = new SimWorld(TestArenas.Ground(), Bounds, null, coins);
            world.AddCharacter(new CharacterConfig(), new Vector3(0f, GroundY, 0f));
            Step(world, 120);
            Assert.That(world.Match.MissionSerial, Is.EqualTo(-1));
            Assert.That(world.GetState(0).Mission, Is.EqualTo(default(MissionStatus)));
        }
    }
}
