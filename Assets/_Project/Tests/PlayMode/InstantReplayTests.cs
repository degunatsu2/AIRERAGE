using System;
using System.Collections;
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
    /// 試合の後のリプレイ（docs/23_quality_up_plan.md T10-11）: 本物のステージで CPU 4 体の試合を終わりまで進めると、
    /// - 影のワールドが試合と同じ状態で進み（記録した確定した入力だけで）、名場面を集める。
    /// - 試合が終わると、決着の場面（あれば）→ FINISH の札 → ハイライト（あれば）→ 結果の順に出す。見せている間は、表示がリプレイの
    ///   ワールドを読み、試合中の表示を隠し、カメラを借りる。見終わったらカメラを返す。
    /// - 飛ばすと、すぐ結果へ進む。試合の結果（順位）はリプレイの有無で変わらない。
    /// </summary>
    public sealed class InstantReplayTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "airerage-instant-replay-" + Guid.NewGuid().ToString("N"));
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
        public IEnumerator AfterTheMatch_TheFinalBlowAndHighlightPlay_ThenTheResults()
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");
            StageDefinition stage = flow.Stages.Stages[0];
            var players = new[]
            {
                LocalPlayerSetup.Cpu(0, CpuLevel.Hell), LocalPlayerSetup.Cpu(3, CpuLevel.Hell), LocalPlayerSetup.Cpu(5, CpuLevel.Hell),
                LocalPlayerSetup.Cpu(7, CpuLevel.Hell),
            };
            flow.StartLocal(stage, players, timed: true, single: true);
            LocalMatchRunner runner = null;
            yield return WaitFor(() =>
            {
                runner = UnityEngine.Object.FindFirstObjectByType<LocalMatchRunner>();
                return flow.Current == GameFlow.FlowScreen.Local && !flow.IsLoading && runner != null && runner.World != null;
            }, 30f, "試合にならない");
            runner.ReplayStorage = new ReplayStore(_root);
            var hud = UnityEngine.Object.FindFirstObjectByType<MatchHud>();
            var view = UnityEngine.Object.FindFirstObjectByType<InstantReplayView>();
            Assert.That(hud, Is.Not.Null);
            Assert.That(view, Is.Not.Null, "試合の後のリプレイの表示がシーンにない");

            // 30 秒の試合（HELL の CPU は撃ち合うので、たいていハイライトになる場面がある）。乱数の種は試合ごとに変わるので、
            // ハイライトのある試合になるまで 8 回まで（ハイライトは勝った人のプレイだけから選ぶので、ない試合もある）。
            bool sawHighlight = false;
            bool sawFinal = false;
            for (int attempt = 0; attempt < 8 && !sawHighlight; attempt++)
            {
                runner.MatchRules.CountdownTicks = 60;
                runner.MatchRules.DurationTicks = 30 * 60;
                runner.Restart();
                InstantReplay replay = runner.InstantReplay;
                Assert.That(replay, Is.Not.Null, "試合の後のリプレイを作っていない");
                Assert.That(replay.Stage, Is.EqualTo(InstantReplayStage.Watching));
                runner.SpeedScale = 6f;

                // 試合の途中: 影のワールドは試合と同じ状態（ローカルは同じティックに記録するので、いつも同じティック）。
                yield return WaitFor(() => runner.World.Tick >= 900, 60f, "試合が進まない");
                runner.SpeedScale = 0f;
                yield return null;
                Assert.That(replay.Shadow.Tick, Is.EqualTo(runner.World.Tick), "影のワールドが試合に付いてきていない");
                Assert.That(replay.Shadow.Checksum(), Is.EqualTo(runner.World.Checksum()), "影のワールドが試合とずれた");
                Assert.That(replay.Showing, Is.False);
                runner.SpeedScale = 6f;

                // 終わったら: 決着の場面とハイライトを見せている間は、表示がリプレイのワールドを読み、試合中の表示を隠し、カメラを借りる。
                bool showedFinal = false;
                bool showedHighlight = false;
                bool hiddenWhileShowing = true;
                bool feedFollowsReplay = true;
                bool directedWhileShowing = true;
                bool resultsTooEarly = false;
                int showingFrames = 0;
                float limit = Time.realtimeSinceStartup + 90f;
                while (!hud.ShowingResults)
                {
                    if (Time.realtimeSinceStartup > limit)
                    {
                        Assert.Fail($"結果を出さない（段階 {replay.Stage}、{replay.Failure}）");
                    }
                    showingFrames = replay.Showing ? showingFrames + 1 : 0;
                    if (replay.Showing)
                    {
                        showedFinal |= replay.Stage == InstantReplayStage.FinalBlow;
                        showedHighlight |= replay.Stage == InstantReplayStage.Highlight;
                        feedFollowsReplay &= runner.CurrentTick == replay.World.Tick;
                    }
                    if (showingFrames >= 2)
                    {
                        // 見せ始めたフレームは、先に動いた表示がまだ前の様子なので、2 フレーム目から確かめる。
                        hiddenWhileShowing &= HudFade.Reveal <= 0f;
                        directedWhileShowing &= view.Directing;
                    }
                    resultsTooEarly |= hud.ShowingResults && replay.HoldsResults;
                    yield return null;
                }
                Debug.Log($"InstantReplayTests: 試合 {attempt + 1} 名場面 {replay.Moments.Count}（{Summary(replay)}）ハイライト {replay.Highlight.Score} 決着 {replay.Final.IsValid}");
                Assert.That(replay.Failed, Is.False, replay.Failure);
                Assert.That(replay.Moments.Count, Is.GreaterThan(0), "HELL の CPU の試合で名場面が 1 つもない");
                Assert.That(replay.Final.IsValid, Is.EqualTo(showedFinal), "決着の場面があるのに見せていない（ないのに見せた）");
                Assert.That(replay.Highlight.IsValid, Is.EqualTo(showedHighlight), "ハイライトがあるのに見せていない（ないのに見せた）");
                Assert.That(hiddenWhileShowing, Is.True, "リプレイの間に試合中の表示を隠していない");
                Assert.That(feedFollowsReplay, Is.True, "リプレイの間に表示が試合のワールドを読んでいる");
                Assert.That(directedWhileShowing, Is.True, "リプレイの間にカメラを借りていない");
                Assert.That(resultsTooEarly, Is.False, "リプレイの前に結果を出した");
                Assert.That(replay.Stage, Is.EqualTo(InstantReplayStage.Done));
                yield return null;
                Assert.That(view.Directing, Is.False, "見終わってもカメラを返していない");
                Assert.That(runner.CurrentTick, Is.EqualTo(runner.World.Tick), "見終わっても表示がリプレイのワールドを読んでいる");
                Assert.That(HudFade.Reveal, Is.EqualTo(1f), "結果の画面で表示を隠したまま");
                // 決着の場面は終わりの直前（4 秒以内）の撃破か、拠点へのたどり着き。
                if (replay.Final.IsValid)
                {
                    int end = Airerage.Core.Replay.MatchMomentScanner.EndTickOf(runner.World.Rules, runner.World.Match);
                    Assert.That(replay.Final.Impact, Is.InRange(end - Airerage.Core.Replay.MatchMomentScanner.FinalSearchTicks - 1, end));
                }
                // ハイライトは、勝った人のプレイから選ぶ（ユーザーの要望、2026-12-22）。
                if (replay.Highlight.IsValid)
                {
                    var states = new Airerage.Core.Simulation.CharacterState[runner.World.CharacterCount];
                    for (int i = 0; i < states.Length; i++)
                    {
                        states[i] = runner.World.GetState(i);
                    }
                    bool[] winners = Airerage.Core.Match.MatchResults.Winners(states, runner.World.Match.Winner, runner.World.Rules);
                    Assert.That(winners[replay.Highlight.Player], Is.True, $"負けた人（{replay.Highlight.Player}）のプレイをハイライトに選んだ");
                    Assert.That(winners[hud.Ranking[0]], Is.True);
                }
                sawHighlight |= showedHighlight;
                sawFinal |= showedFinal;
                runner.SpeedScale = 1f;
            }
            Assert.That(sawHighlight, Is.True, "8 試合ともハイライトがなかった");
            Debug.Log($"InstantReplayTests: 決着の場面を見た {sawFinal}");

            // 飛ばす: ハイライトの途中で飛ばすと、少しだけ待ってから結果へ。
            bool skipped = false;
            for (int attempt = 0; attempt < 8 && !skipped; attempt++)
            {
                runner.MatchRules.CountdownTicks = 60;
                runner.MatchRules.DurationTicks = 30 * 60;
                runner.Restart();
                InstantReplay replay = runner.InstantReplay;
                runner.SpeedScale = 6f;
                // 再戦した直後は、前の試合の結果の画面がまだ出ている（表示は次のフレームで閉じる）。新しい試合が始まるまで待つ。
                yield return WaitFor(() => !hud.ShowingResults && runner.World.Tick > runner.MatchRules.CountdownTicks, 30f, "再戦が始まらない");
                float limit = Time.realtimeSinceStartup + 90f;
                while (!hud.ShowingResults)
                {
                    if (Time.realtimeSinceStartup > limit)
                    {
                        Assert.Fail($"飛ばす試合: 結果を出さない（段階 {replay.Stage}、{replay.Failure}）");
                    }
                    if (replay.Showing && replay.Stage == InstantReplayStage.Highlight && replay.CanSkip && !skipped)
                    {
                        replay.Skip();
                        skipped = true;
                        Assert.That(replay.Showing, Is.False, "飛ばしたのに見せ続けている");
                        Assert.That(replay.HoldsResults, Is.True, "飛ばした直後に結果を出す（飛ばしたボタンで結果のボタンを押してしまう）");
                    }
                    yield return null;
                }
                Debug.Log($"InstantReplayTests: 飛ばす試合 {attempt + 1} 名場面 {replay.Moments.Count}（{Summary(replay)}）ハイライト {replay.Highlight.Score}");
                runner.SpeedScale = 1f;
            }
            Assert.That(skipped, Is.True, "4 試合ともハイライトがなく、飛ばす操作を試せなかった");

            runner.Quit();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 20f, "メニューに戻らない");
        }

        private static string Summary(InstantReplay replay)
        {
            var counts = new System.Collections.Generic.Dictionary<Airerage.Core.Replay.MomentKind, int>();
            int best = 0;
            foreach (Airerage.Core.Replay.MatchMoment moment in replay.Moments)
            {
                counts.TryGetValue(moment.Kind, out int n);
                counts[moment.Kind] = n + 1;
                best = Math.Max(best, moment.Value);
            }
            var text = new System.Text.StringBuilder();
            foreach (var pair in counts)
            {
                text.Append(pair.Key).Append(' ').Append(pair.Value).Append(' ');
            }
            return text.Append("最高 ").Append(best).ToString();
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
