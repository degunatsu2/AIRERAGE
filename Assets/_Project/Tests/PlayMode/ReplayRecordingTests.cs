using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Airerage.Core.Ai;
using Airerage.Core.Replay;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 試合の記録（docs/23_quality_up_plan.md T10-9）: 本物のステージのシーンで CPU 4 体のシングルモードの試合を進めると、毎ティックの全員の入力を
    /// 記録している。記録の始めの設定とステージから作り直したワールドで再生すると、チェックサムがすべて合い、今の試合と同じ状態になる
    /// （ギミック・仕掛け・動く足場・CPU を含めて、記録だけで試合を再現できる）。30 秒以上の試合は、抜けたときに最近の試合として残す。
    /// </summary>
    public sealed class ReplayRecordingTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "airerage-replay-tests-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }

        [UnityTest]
        public IEnumerator SingleMatches_AreRecorded_ReplayToTheSameState_AndAreKeptWhenLeaving()
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");

            // 仕掛け・扉とボタン（研究所）と、木人・鯉・段（からくり屋敷）のステージ。研究所は抜けて保存するまで。
            string[] scenes = { "Stage_Lab", "Stage_Yashiki" };
            for (int s = 0; s < scenes.Length; s++)
            {
                StageDefinition stage = null;
                foreach (StageDefinition candidate in flow.Stages.Stages)
                {
                    if (candidate.SceneName == scenes[s])
                    {
                        stage = candidate;
                    }
                }
                Assert.That(stage, Is.Not.Null, $"ステージ {scenes[s]} が一覧にない");
                var players = new[]
                {
                    LocalPlayerSetup.Cpu(0, CpuLevel.Hell), LocalPlayerSetup.Cpu(3, CpuLevel.Hard), LocalPlayerSetup.Cpu(5, CpuLevel.Normal),
                    LocalPlayerSetup.Cpu(7, CpuLevel.Hell),
                };
                flow.StartLocal(stage, players, timed: true, single: true);
                LocalMatchRunner runner = null;
                yield return WaitFor(() =>
                {
                    runner = UnityEngine.Object.FindFirstObjectByType<LocalMatchRunner>();
                    return flow.Current == GameFlow.FlowScreen.Local && !flow.IsLoading && runner != null && runner.World != null && runner.Capture != null;
                }, 30f, "試合にならない");
                runner.ReplayStorage = new ReplayStore(_root);
                bool keep = s == 0;
                int ticks = keep ? ReplayCapture.MinimumIncompleteTicks + 120 : 1200;
                runner.SpeedScale = 4f;
                yield return WaitFor(() => runner.Capture.TickCount >= ticks, 180f, $"{scenes[s]}: 記録が進まない");
                runner.SpeedScale = 0f;
                yield return null;

                ReplayCapture capture = runner.Capture;
                Assert.That(runner.World.Tick, Is.EqualTo(capture.NextTick), "毎ティック記録していない");
                MatchRecording recording = MatchRecording.FromBytes(capture.ToRecording().ToBytes());
                ReplaySetup setup = ReplaySetup.FromJson(recording.Setup);
                Assert.That(setup.Mode, Is.EqualTo(ReplaySetup.Modes.Single));
                Assert.That(setup.PlayerCount, Is.EqualTo(4));
                Assert.That(setup.StageScene, Is.EqualTo(scenes[s]));
                Assert.That(setup.Stage, Is.EqualTo(flow.Stages.IndexOf(stage)));
                Assert.That(setup.IsCpu(0) && setup.IsCpu(3), Is.True, "CPU の印がない");
                Assert.That(setup.CpuLevels[0], Is.EqualTo((int)CpuLevel.Hell));
                Assert.That(setup.Characters.Length, Is.EqualTo(4), "4 人とも違うキャラクター");
                Assert.That(recording.Build, Is.EqualTo(BuildFingerprint.Value));

                var playback = new MatchPlayback(recording, MatchWorldFactory.Create(runner.Stage, setup));
                Assert.That(playback.RunToEnd(), Is.True, $"{scenes[s]}: 再生のチェックサムが {playback.DivergedAt} ティックで違った");
                Assert.That(playback.VerifiedCheckpoints, Is.GreaterThanOrEqualTo(ticks / 60), "チェックサムを残していない");
                Assert.That(playback.World.Checksum(), Is.EqualTo(runner.World.Checksum()), $"{scenes[s]}: 再生した状態が今の試合と違う");
                for (int p = 0; p < 4; p++)
                {
                    Assert.That(playback.World.GetState(p), Is.EqualTo(runner.World.GetState(p)), $"{scenes[s]}: プレイヤー {p} の状態が違う");
                }

                if (keep)
                {
                    int recorded = capture.TickCount;
                    // メニューへ戻ると（試合のシーンを閉じると）、30 秒以上の試合は最近の試合として残す。
                    runner.Quit();
                    yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 20f, "メニューに戻らない");
                    List<string> files = new ReplayStore(_root).List(ReplayStore.RecentFolder);
                    Assert.That(files, Has.Count.EqualTo(1), "抜けた試合を残していない");
                    StringAssert.Contains("_single_Stage_Lab", Path.GetFileName(files[0]));
                    MatchRecording kept = ReplayStore.Load(files[0]);
                    Assert.That(kept.TickCount, Is.EqualTo(recorded));
                    Assert.That(kept.Setup, Is.EqualTo(recording.Setup));
                }
                else
                {
                    runner.Quit();
                    yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 20f, "メニューに戻らない");
                    Assert.That(new ReplayStore(_root).List(ReplayStore.RecentFolder), Has.Count.EqualTo(1), "30 秒より短い試合は残さない");
                }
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
