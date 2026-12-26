using System;
using System.Collections;
using Airerage.Core.Ai;
using Airerage.Core.Common;
using Airerage.Core.Match;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// ミッションサバイバル（M-10。docs/23 T10-7）: オプションの RULES で MISSION を選ぶと、シングルモードの試合が制限時間なしのミッションの
    /// 試合になり、カウントダウンの後に最初のミッションが出て、タイマーが「MISSION」と残りの秒、ミッションの表示（MissionHud）に文と帯が出る。
    /// 制限時間で判定し、結果の行を出し、少し待って次のミッションが出る。
    /// </summary>
    public sealed class MissionModeTests
    {
        [SetUp]
        public void SetUp()
        {
            RuleSettings.DeleteSaved();
        }

        [TearDown]
        public void TearDown()
        {
            RuleSettings.DeleteSaved();
        }

        [UnityTest]
        public IEnumerator MissionPreset_PlaysMissions_WithTheTimerAndTheMissionHud()
        {
            RuleSettings settings = RuleSettings.Load();
            settings.StepPreset(RuleSettings.MissionPreset - settings.Preset);
            Assert.That(RuleSettings.Load().Preset, Is.EqualTo(RuleSettings.MissionPreset));

            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");
            var players = new[] { LocalPlayerSetup.Cpu(0, CpuLevel.Easy), LocalPlayerSetup.Cpu(1, CpuLevel.Easy) };
            flow.StartLocal(flow.Stages.Stages[0], players, timed: true, single: true);
            LocalMatchRunner runner = null;
            yield return WaitFor(() =>
            {
                runner = UnityEngine.Object.FindFirstObjectByType<LocalMatchRunner>();
                return flow.Current == GameFlow.FlowScreen.Local && !flow.IsLoading && runner != null && runner.World != null;
            }, 20f, "試合にならない");
            MatchRules rules = runner.World.Rules;
            Assert.That(rules.IsMissions, Is.True, "MISSION のプリセットが試合に入らない");
            Assert.That(rules.HasTimeLimit, Is.False, "ミッションの試合に制限時間がある");
            Assert.That(rules.MissionTargetPoints, Is.EqualTo(3));
            var hud = UnityEngine.Object.FindFirstObjectByType<MissionHud>();
            var matchHud = UnityEngine.Object.FindFirstObjectByType<MatchHud>();
            Assert.That(hud, Is.Not.Null, "ミッションの表示（MissionHud）がない");

            // カウントダウン（6 秒）の後に最初のミッション。
            yield return WaitFor(() => runner.World.Match.MissionSerial >= 0, 30f, "最初のミッションが出ない");
            yield return null;
            yield return null;
            MatchState match = runner.World.Match;
            Assert.That(match.MissionRound, Is.EqualTo(1));
            Assert.That(match.MissionLimitTicks, Is.EqualTo(10 * SimTime.TicksPerSecond), "最初の制限時間が 10 秒でない");
            Assert.That(hud.MissionText, Is.EqualTo(MissionHud.Describe(match.MissionKind)), "ミッションの文を出さない");
            // 最初の帯は、始まりの「ROLL!」が抜けてから。
            yield return WaitFor(() => hud.Announcements == 1, 2f, "ミッションが出たときの帯を出さない");
            Assert.That(matchHud.TimerLabel, Is.EqualTo("MISSION"), "タイマーがミッションの残りでない");
            Assert.That(int.Parse(matchHud.TimerDigits), Is.InRange(1, 10));

            // 制限時間で判定し、結果の行を出す。次のミッションまでは NEXT。
            yield return WaitFor(() => runner.World.Match.MissionJudged, 20f, "ミッションを判定しない");
            yield return null;
            yield return null;
            Assert.That(hud.JudgementText, Is.Not.Empty, "判定の結果の行を出さない");
            if (!runner.World.Match.HasEnded)
            {
                Assert.That(matchHud.TimerLabel, Is.EqualTo("NEXT"), "次のミッションを待つ間のタイマーでない");
            }

            // 少し待って次のミッション（同じミッションは続けて出ない）。
            MissionKind first = match.MissionKind;
            yield return WaitFor(() => runner.World.Match.MissionSerial >= 1 || runner.World.Match.HasEnded, 15f, "次のミッションが出ない");
            if (!runner.World.Match.HasEnded)
            {
                Assert.That(runner.World.Match.MissionKind, Is.Not.EqualTo(first), "同じミッションが続けて出た");
                yield return null;
                yield return null;
                yield return WaitFor(() => hud.Announcements == 2, 2f, "次のミッションの帯を出さない");
            }
        }

        private static IEnumerator WaitFor(Func<bool> condition, float seconds, string message)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > seconds)
                {
                    Assert.Fail(message);
                }
                yield return null;
            }
        }
    }
}
