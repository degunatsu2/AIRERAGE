using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Ai;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Replay;
using Airerage.Core.Simulation;
using Airerage.Core.Tests.Support;
using NUnit.Framework;

namespace Airerage.Core.Tests.Replay
{
    /// <summary>
    /// 名場面の採点（docs/23_quality_up_plan.md T10-11）: コンボ・FATAL・撃破・続けての撃破・逆転を集め、ハイライト（V-2）と決着の場面（V-1）を
    /// 選ぶ。自分で外へ出た撃破は数えない。同じ試合からはいつも同じ結果。試合の間に残した写しを再生へ渡しても同じ状態になる。
    /// </summary>
    public class MatchMomentScannerTests
    {
        private const int Players = 3;

        // 人ごとの状態を書き換えながら、1 ティックずつ見せる小さな台本。
        private sealed class Script
        {
            public readonly CharacterState[] States = new CharacterState[Players];
            public readonly MatchMomentScanner Scanner = new MatchMomentScanner(Players);
            public int Tick;

            public Script()
            {
                Scanner.Observe(Tick, States);
            }

            public void Next(int ticks = 1)
            {
                for (int i = 0; i < ticks; i++)
                {
                    Tick++;
                    Scanner.Observe(Tick, States);
                }
            }

            // attacker が victim に damage の命中（コンボのつながった数は ComboCount）。命中のティックは今のティック。
            public void Hit(int attacker, int victim, int damage, int comboCount)
            {
                ref CombatState combat = ref States[victim].Combat;
                combat.HasLastAttacker = true;
                combat.LastAttacker = (byte)attacker;
                combat.LastDamagedTick = Tick;
                combat.ComboCount = comboCount;
                combat.ComboDamage = comboCount == 1 ? damage : combat.ComboDamage + damage;
                States[victim].Action = new ActionState { Kind = ActionKind.Hitstun, Duration = 20 };
            }

            public void Recover(int victim)
            {
                States[victim].Action = default;
            }

            // victim が外へ出た。手柄の人がいれば、その人の撃破の数が増える。
            public void Fall(int victim, int scorer)
            {
                States[victim].Combat.Falls++;
                if (scorer >= 0)
                {
                    States[scorer].Combat.Knockouts++;
                }
            }
        }

        private static MatchRules Rules(int countdown = 60, int duration = 3600)
        {
            return new MatchRules { CountdownTicks = countdown, DurationTicks = duration, Seed = 7 };
        }

        [Test]
        public void ACombo_IsScoredWhenTheVictimRecovers()
        {
            var script = new Script();
            script.Next(100);
            script.Hit(0, 1, 5, 1);
            script.Next(10);
            script.Hit(0, 1, 4, 2);
            script.Next(10);
            script.Hit(0, 1, 6, 3);
            script.Next(15);
            Assert.AreEqual(0, script.Scanner.Moments.Count, "のけぞりの間はまだ終わっていない");
            script.Recover(1);
            script.Next();

            Assert.AreEqual(1, script.Scanner.Moments.Count);
            MatchMoment combo = script.Scanner.Moments[0];
            Assert.AreEqual(MomentKind.Combo, combo.Kind);
            Assert.AreEqual(0, combo.Player);
            Assert.AreEqual(1, combo.Other);
            Assert.AreEqual(3, combo.Hits);
            Assert.AreEqual(15, combo.Damage);
            Assert.AreEqual(15 + MatchMomentScanner.ComboHitValue * 2, combo.Value);
            Assert.AreEqual(101, combo.Start + 20, "最初の命中の 20 ティック前から");
            Assert.AreEqual(121, combo.Anchor, "決め手は最後の命中（見えるのは命中の次のティック）");
        }

        [Test]
        public void ASingleHit_IsNotACombo()
        {
            var script = new Script();
            script.Next(100);
            script.Hit(2, 0, 8, 1);
            script.Next(5);
            script.Recover(0);
            script.Next();
            Assert.AreEqual(0, script.Scanner.Moments.Count);
        }

        [Test]
        public void Knockouts_AreCreditedToTheLastAttacker_AndASecondOneSoonAfterEarnsABonus()
        {
            var script = new Script();
            script.Next(200);
            script.Hit(0, 1, 9, 1);
            script.Next(40);
            script.Fall(1, 0);
            script.Next();
            script.Next(100);
            script.Hit(0, 2, 9, 1);
            script.Next(30);
            script.Fall(2, 0);
            script.Next();

            var knockouts = new List<MatchMoment>();
            foreach (MatchMoment moment in script.Scanner.Moments)
            {
                if (moment.Kind == MomentKind.Knockout)
                {
                    knockouts.Add(moment);
                }
            }
            Assert.AreEqual(2, knockouts.Count);
            Assert.AreEqual(0, knockouts[0].Player);
            Assert.AreEqual(1, knockouts[0].Other);
            Assert.AreEqual(201, knockouts[0].Anchor, "決め手は撃破につながった命中");
            Assert.AreEqual(241, knockouts[0].At, "外へ出たティック");
            Assert.AreEqual(MatchMomentScanner.KnockoutValue, knockouts[0].Value);
            Assert.AreEqual(MatchMomentScanner.KnockoutValue + MatchMomentScanner.MultiKnockoutBonus, knockouts[1].Value, "6 秒の中の 2 人目");
        }

        [Test]
        public void FallingWithoutAScorer_IsNotAKnockout()
        {
            var script = new Script();
            script.Next(100);
            script.Hit(0, 1, 3, 1);
            script.Next(30);
            script.Recover(1);
            // 攻撃は受けていたが、手柄の人の撃破の数が増えていない（自分で外へ出た・手柄の期限など）。
            script.Fall(1, -1);
            script.Next();
            foreach (MatchMoment moment in script.Scanner.Moments)
            {
                Assert.AreNotEqual(MomentKind.Knockout, moment.Kind);
            }
        }

        [Test]
        public void BankingIntoTheSoleLead_IsALeadChange()
        {
            var script = new Script();
            script.Next(100);
            script.States[1].Coins.Banked = 30;
            script.Next();
            script.States[0].Coins.Banked = 60;
            script.Next();

            Assert.AreEqual(2, script.Scanner.Moments.Count);
            MatchMoment bank = script.Scanner.Moments[1];
            Assert.AreEqual(MomentKind.LeadChange, bank.Kind, "30 枚の人を抜いて、ただ一人の首位に");
            Assert.AreEqual(0, bank.Player);
            Assert.AreEqual(60, bank.Amount);
            Assert.AreEqual(60 / MatchMomentScanner.BankDivisor + MatchMomentScanner.LeadChangeValue, bank.Value);

            // 少しの確定（下限より少ない）は名場面にしない。
            script.States[2].Coins.Banked = 5;
            script.Next();
            Assert.AreEqual(2, script.Scanner.Moments.Count);

            // 首位にならない確定は、ただの確定。
            script.States[1].Coins.Banked = 45;
            script.Next();
            Assert.AreEqual(3, script.Scanner.Moments.Count);
            Assert.AreEqual(MomentKind.Bank, script.Scanner.Moments[2].Kind);
            Assert.AreEqual(15, script.Scanner.Moments[2].Amount);
        }

        [Test]
        public void TheHighlight_IsThePlayersBestClusterOfMoments_FittedTo5To8Seconds()
        {
            var script = new Script();
            script.Next(300);
            // プレイヤー 2: 4 回のコンボ（点数 18＋9＝27）。
            script.Hit(2, 0, 6, 1);
            script.Next(8);
            script.Hit(2, 0, 6, 2);
            script.Next(8);
            script.Hit(2, 0, 6, 3);
            script.Next(8);
            script.Hit(2, 0, 0, 4);
            script.Next(10);
            script.Recover(0);
            script.Next(400);
            // プレイヤー 1: コンボの後に撃破（点数は撃破 40 ＋ コンボ）。
            script.Hit(1, 0, 5, 1);
            script.Next(10);
            script.Hit(1, 0, 5, 2);
            script.Next(20);
            script.Fall(0, 1);
            script.Next(200);

            MatchHighlight highlight = script.Scanner.BestHighlight(60, script.Tick);
            Assert.IsTrue(highlight.IsValid);
            Assert.AreEqual(1, highlight.Player);
            Assert.AreEqual(1, highlight.Knockouts);
            Assert.AreEqual(2, highlight.MaxHits);
            Assert.AreEqual(0, highlight.Other);
            Assert.AreEqual(MatchMomentScanner.KnockoutValue + 10 + MatchMomentScanner.ComboHitValue, highlight.Score);
            Assert.GreaterOrEqual(highlight.End - highlight.Start, MatchMomentScanner.HighlightMinTicks);
            Assert.LessOrEqual(highlight.End - highlight.Start, MatchMomentScanner.HighlightMaxTicks);
            Assert.That(highlight.SlowAnchor, Is.InRange(highlight.Start, highlight.End), "撃破につながった命中をスローに");
            Assert.LessOrEqual(highlight.End, script.Tick + 1);

            // 勝った人のプレイだけから選ぶ（2026-12-22）: プレイヤー 1 の点数が高くても、勝ったのが 2 なら 2 の場面。勝った人に場面がなければ出さない。
            MatchHighlight winners = script.Scanner.BestHighlight(60, script.Tick, new[] { false, false, true });
            Assert.AreEqual(2, winners.Player);
            Assert.AreEqual(4, winners.MaxHits);
            Assert.IsFalse(script.Scanner.BestHighlight(60, script.Tick, new[] { true, false, false }).IsValid);

            // 点数が下限より低い試合にはハイライトを出さない。
            var quiet = new Script();
            quiet.Next(300);
            quiet.Hit(0, 1, 2, 1);
            quiet.Next(5);
            quiet.Hit(0, 1, 2, 2);
            quiet.Next(5);
            quiet.Recover(1);
            quiet.Next(50);
            Assert.IsFalse(quiet.Scanner.BestHighlight(60, quiet.Tick).IsValid);
        }

        [Test]
        public void TheHighlight_StaysInsideTheRecording()
        {
            var script = new Script();
            script.Next(70);
            script.Hit(0, 1, 9, 1);
            script.Next(10);
            script.Fall(1, 0);
            script.Next(20);
            MatchHighlight highlight = script.Scanner.BestHighlight(60, script.Tick);
            Assert.IsTrue(highlight.IsValid);
            Assert.AreEqual(60, highlight.Start, "試合の始まりより前は映さない");
            Assert.AreEqual(script.Tick + 1, highlight.End, "記録の終わりより後は映さない");
        }

        [Test]
        public void TheFinalMoment_IsAKnockoutJustBeforeTimeUp()
        {
            MatchRules rules = Rules(countdown: 60, duration: 600);
            int end = 660;
            var script = new Script();
            script.Next(end - 100);
            script.Hit(2, 1, 9, 1);
            script.Next(40);
            script.Fall(1, 2);
            script.Next(100 - 40 + 30);

            FinalMoment final = script.Scanner.FindFinal(rules, MatchState.None, script.Tick);
            Assert.AreEqual(FinalMomentKind.Knockout, final.Kind);
            Assert.AreEqual(2, final.Focus);
            Assert.AreEqual(1, final.Other);
            Assert.AreEqual(end - 99, final.Impact);
            Assert.AreEqual(final.Impact - MatchMomentScanner.SlowBeforeTicks, final.SlowFrom);
            Assert.AreEqual(final.Impact + MatchMomentScanner.SlowAfterTicks, final.SlowTo);
            Assert.AreEqual(final.Impact - MatchMomentScanner.FinalLeadTicks, final.Start);
            Assert.AreEqual(end - 59 + MatchMomentScanner.FinalTailTicks, final.End, "外へ出た（のが見えた）ティックから少し後まで");

            // 終わりより 4 秒以上前の撃破は決着の場面にしない。
            var early = new Script();
            early.Next(end - 400);
            early.Hit(2, 1, 9, 1);
            early.Next(10);
            early.Fall(1, 2);
            early.Next(420);
            Assert.IsFalse(early.Scanner.FindFinal(rules, MatchState.None, early.Tick).IsValid);

            // 記録がまだ終わりまで届いていなければ決めない。
            Assert.IsFalse(script.Scanner.FindFinal(rules, MatchState.None, end - 1).IsValid);
            // タイムアタックは対象にしない。
            MatchRules timeAttack = Rules(countdown: 60, duration: 600);
            timeAttack.Game = MatchGame.TimeAttack;
            Assert.IsFalse(script.Scanner.FindFinal(timeAttack, MatchState.None, script.Tick).IsValid);
        }

        [Test]
        public void TheFinalMoment_OfAnOvertimeWin_IsReachingTheBank()
        {
            MatchRules rules = Rules(countdown: 60, duration: 600);
            MatchState match = MatchState.None;
            match.OvertimeStartTick = 660;
            match.EndTick = 700;
            match.Winner = 1;
            var script = new Script();
            script.Next(760);

            FinalMoment final = script.Scanner.FindFinal(rules, match, script.Tick);
            Assert.AreEqual(FinalMomentKind.Bank, final.Kind);
            Assert.AreEqual(1, final.Focus);
            Assert.AreEqual(700, final.Impact);
            Assert.AreEqual(700 - MatchMomentScanner.FinalBankLeadTicks, final.Start);
            Assert.AreEqual(700 + MatchMomentScanner.SlowAfterTicks + MatchMomentScanner.FinalTailTicks, final.End);
        }

        // CPU 4 体の試合を 2 回、同じ入力で進めると、名場面は同じ。試合の間に残した写しを再生に渡して飛んでも、まっすぐ進めた状態と同じ。
        [Test]
        public void ARealMatch_GivesTheSameMoments_AndSnapshotsSeedThePlayback()
        {
            List<MatchMoment> first = PlayAndScan(out MatchRecording recording, out Dictionary<int, WorldSnapshot> snapshots, out ulong finalChecksum);
            List<MatchMoment> second = PlayAndScan(out _, out _, out _);
            Assert.Greater(first.Count, 0, "CPU（HELL）同士の 25 秒の試合には名場面がある");
            CollectionAssert.AreEqual(first, second);

            var playback = new MatchPlayback(recording, NewWorld(), keyframeInterval: 100000);
            foreach (KeyValuePair<int, WorldSnapshot> pair in snapshots)
            {
                playback.AddKeyframe(pair.Key, pair.Value);
            }
            Assert.AreEqual(snapshots.Count + 1, playback.KeyframeCount, "始めの写し＋渡した写し");
            playback.SeekTo(recording.TickCount);
            Assert.IsFalse(playback.Diverged);
            Assert.AreEqual(finalChecksum, playback.World.Checksum());
            Assert.Throws<System.ArgumentException>(() => playback.AddKeyframe(5, snapshots[120]), "位置と写しのティックが合わない");
        }

        private static SimWorld NewWorld()
        {
            var coins = new[] { new CoinSpawnPoint(new Vector2(-6f, 3f), 1), new CoinSpawnPoint(new Vector2(6f, 3f), 3) };
            var world = new SimWorld(TestArenas.Playground(), new StageBounds(-30f, -15f, 30f, 30f), null,
                new MatchRules { CountdownTicks = 30, DurationTicks = 60 * 30, Seed = 99 }, coins);
            CharacterConfig[] configs = { CharacterPresets.Standard(), CharacterPresets.StormRunner(), CharacterPresets.Solderer(), CharacterPresets.Thief() };
            for (int p = 0; p < configs.Length; p++)
            {
                world.AddCharacter(configs[p], new Vector3(-9f + p * 6f, 0.91f, 0f), p < 2 ? 1 : -1);
            }
            return world;
        }

        private static List<MatchMoment> PlayAndScan(out MatchRecording recording, out Dictionary<int, WorldSnapshot> snapshots, out ulong finalChecksum)
        {
            SimWorld world = NewWorld();
            var cpus = new CpuPlayer[world.CharacterCount];
            for (int p = 0; p < cpus.Length; p++)
            {
                cpus[p] = new CpuPlayer(p, CpuTuning.For(CpuLevel.Hell), 31 + p);
            }
            var scanner = new MatchMomentScanner(world.CharacterCount);
            scanner.Observe(world);
            var recorder = new MatchRecorder(world.CharacterCount, world.Tick);
            snapshots = new Dictionary<int, WorldSnapshot>();
            var inputs = new PlayerInput[world.CharacterCount];
            for (int t = 0; t < 1500; t++)
            {
                for (int p = 0; p < inputs.Length; p++)
                {
                    inputs[p] = cpus[p].Think(world);
                }
                recorder.Add(world.Tick, inputs);
                world.Step(inputs);
                scanner.Observe(world);
                if (recorder.WantsCheckpoint)
                {
                    recorder.Checkpoint(world.Checksum());
                }
                if ((t + 1) % 120 == 0)
                {
                    var snapshot = new WorldSnapshot();
                    world.SaveTo(snapshot);
                    snapshots[t + 1] = snapshot;
                }
            }
            finalChecksum = world.Checksum();
            recording = recorder.Build("test-build", "{}");
            return new List<MatchMoment>(scanner.Moments);
        }
    }
}
