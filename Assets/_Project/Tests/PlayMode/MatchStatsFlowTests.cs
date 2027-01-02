using System;
using System.Collections;
using System.Collections.Generic;
using Airerage.Core.Ai;
using Airerage.Core.Match;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 試合の成績と称号（docs/23_quality_up_plan.md T10-14。U-3）: 本物のステージで CPU 4 体の試合を終わりまで進めると、
    /// - 表示が読む成績（ISimulationFeed.StatsOf）は試合のワールドの成績と同じで、当てた・ワイヤーをつないだ・動いた成績が数えてある。
    /// - 結果の画面で称号を決める（1 人 2 つまで。成績と撃破の数から決め直すと同じ）。表は画面に収まる。
    /// </summary>
    public sealed class MatchStatsFlowTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "airerage-match-stats-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (System.IO.Directory.Exists(_root))
            {
                System.IO.Directory.Delete(_root, true);
            }
        }

        [UnityTest]
        public IEnumerator AfterTheMatch_TheResultsShowTheStatsAndAwards()
        {
            LocalMatchRunner runner = null;
            MatchHud hud = null;
            yield return PlayToResults(_root, 4, (r, h) =>
            {
                runner = r;
                hud = h;
            });
            int count = runner.World.CharacterCount;
            ISimulationFeed feed = runner;
            var stats = new PlayerStats[count];
            var states = new Airerage.Core.Simulation.CharacterState[count];
            bool hits = false;
            bool wires = false;
            bool speed = false;
            for (int i = 0; i < count; i++)
            {
                stats[i] = feed.StatsOf(i);
                states[i] = runner.World.GetState(i);
                Assert.That(stats[i], Is.EqualTo(runner.World.GetStats(i)), $"{i}: 表示が読む成績が試合のワールドと違う");
                hits |= stats[i].Hits > 0;
                wires |= stats[i].Wires > 0;
                speed |= stats[i].TopSpeedCm > 0;
                Debug.Log($"MatchStatsFlowTests: {feed.LabelOf(i)} KO {states[i].Combat.Knockouts} FALL {states[i].Combat.Falls} {stats[i]} " +
                    $"称号 {string.Join(",", hud.Awards[i])}");
            }
            Assert.That(hits, Is.True, "HELL の CPU の試合で、だれも当てていない（命中を数えていない）");
            Assert.That(wires, Is.True, "ワイヤーをつないだ数を数えていない");
            Assert.That(speed, Is.True, "最高速度を数えていない");
            Assert.That(hud.Awards.Count, Is.EqualTo(count), "称号を決めていない");
            MatchAward[][] expected = MatchAwards.Decide(stats, states);
            int given = 0;
            for (int i = 0; i < count; i++)
            {
                Assert.That(hud.Awards[i], Is.EqualTo(expected[i]), $"{i}: 結果の画面の称号が、成績から決めた称号と違う");
                Assert.That(hud.Awards[i].Length, Is.LessThanOrEqualTo(MatchAwards.MaxPerPlayer));
                given += hud.Awards[i].Length;
            }
            Assert.That(given, Is.GreaterThan(0), "4 人の試合で称号が 1 つも出ない");
            yield return null;
            Assert.That(hud.ResultsScale, Is.InRange(0.3f, 1f), "結果の表の大きさがおかしい");
        }

        /// <summary>CPU（HELL）count 体の試合（30 秒）を 6 倍の速さで進め、試合の後のリプレイを飛ばして、結果の画面まで進める。</summary>
        public static IEnumerator PlayToResults(string root, int count, Action<LocalMatchRunner, MatchHud> done, bool teams = false)
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");
            StageDefinition stage = flow.Stages.Stages[0];
            var players = new List<LocalPlayerSetup>();
            for (int i = 0; i < count; i++)
            {
                LocalPlayerSetup cpu = LocalPlayerSetup.Cpu(i % 8, CpuLevel.Hell);
                if (teams)
                {
                    cpu.Team = (byte)(1 + i % 4);
                }
                players.Add(cpu);
            }
            flow.StartLocal(stage, players, timed: true, single: true);
            LocalMatchRunner runner = null;
            yield return WaitFor(() =>
            {
                runner = UnityEngine.Object.FindFirstObjectByType<LocalMatchRunner>();
                return flow.Current == GameFlow.FlowScreen.Local && !flow.IsLoading && runner != null && runner.World != null;
            }, 30f, "試合にならない");
            runner.ReplayStorage = new ReplayStore(root);
            var hud = UnityEngine.Object.FindFirstObjectByType<MatchHud>();
            Assert.That(hud, Is.Not.Null);
            runner.MatchRules.CountdownTicks = 60;
            runner.MatchRules.DurationTicks = 30 * 60;
            runner.Restart();
            runner.SpeedScale = 6f;
            float limit = Time.realtimeSinceStartup + 120f;
            while (!hud.ShowingResults)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), "結果を出さない");
                InstantReplay replay = runner.InstantReplay;
                if (replay != null && replay.CanSkip)
                {
                    replay.Skip();
                }
                yield return null;
            }
            done(runner, hud);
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
