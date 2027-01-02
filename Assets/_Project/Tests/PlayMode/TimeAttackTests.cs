using System;
using System.Collections;
using System.IO;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// タイムアタック（M-4。docs/23 T10-8）: SINGLE の下の TIME ATTACK → キャラクター選択 → ステージ選択（CPU の強さは出ない。案内に自己ベスト）
    /// → 1 人の試合（制限時間なし・拠点なし）。コインを全部集めるとクリアし、記録を保存して、結果に NEW RECORD! と RETRY。やり直すと
    /// カウントダウンが短く、前の記録と比べる。結果の「キャラクター選択へ」でタイムアタックのキャラクター選択へ戻る。
    /// </summary>
    public sealed class TimeAttackTests
    {
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "airerage-timeattack-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        [UnityTest]
        public IEnumerator TimeAttack_CollectsEveryCoin_SavesTheRecord_AndRetries()
        {
            int savedCharacter = PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0);
            InputSettings.EditorInputBehaviorInPlayMode savedBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSettings.BackgroundBehavior savedBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                PlayerPrefs.SetInt(CharacterRoster.SelectedPreferenceKey, 0);
                SceneManager.LoadScene("App");
                yield return null;
                var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
                yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");
                var menu = UnityEngine.Object.FindFirstObjectByType<MenuScreens>();
                menu.ContinueFromTitle();
                yield return null;
                yield return null;

                // SINGLE → TIME ATTACK → キャラクター選択 → (決定) → ステージ選択。
                menu.Single.Button.onClick.Invoke();
                yield return null;
                yield return null;
                Assert.That(menu.SingleMenu.IsShowing, Is.True, "SINGLE で下のページを出さない");
                menu.SingleMenu.Option(SubMenuScreen.TimeAttack).Button.onClick.Invoke();
                yield return null;
                yield return null;
                Assert.That(menu.ShowingCharacterSelect, Is.True, "TIME ATTACK でキャラクター選択を出さない");
                Assert.That(menu.CharacterSelect.Mode, Is.EqualTo(CharacterSelectScreen.SelectMode.Single));
                yield return Tap(keyboard, Key.Enter);
                yield return WaitFor(() => menu.ShowingStageSelect, 3f, "キャラクターを決めてもステージ選択を出さない（CPU の強さを出した？）");
                Assert.That(menu.ShowingCpuLevel, Is.False, "タイムアタックで CPU の強さを出した");
                yield return null;
                Assert.That(menu.StageSelect.NoteText, Does.Contain("BEST").Or.Contain("自己ベスト"), "ステージ選択に自己ベストを出さない");

                menu.StageSelect.Option(0).Button.onClick.Invoke();
                LocalMatchRunner runner = null;
                yield return WaitFor(() =>
                {
                    runner = UnityEngine.Object.FindFirstObjectByType<LocalMatchRunner>();
                    return flow.Current == GameFlow.FlowScreen.Local && !flow.IsLoading && runner != null && runner.World != null;
                }, 20f, "試合にならない");
                Assert.That(flow.LocalTimeAttack, Is.True);
                runner.RecordStore = new ProfileStore(_folder);
                runner.ReplayStorage = new ReplayStore(Path.Combine(_folder, "Replays"));
                SimWorld world = runner.World;
                MatchRules rules = world.Rules;
                Assert.That(rules.IsTimeAttack, Is.True, "タイムアタックのルールでない");
                Assert.That(rules.HasTimeLimit, Is.False, "タイムアタックに制限時間がある");
                Assert.That(runner.CharacterCount, Is.EqualTo(1), "タイムアタックが 1 人でない");
                Assert.That(world.BankSpots.Count, Is.EqualTo(0), "タイムアタックに拠点がある");
                TimeAttackRun run = runner.TimeAttack;
                Assert.That(run, Is.Not.Null);
                Assert.That(run.Attempt, Is.EqualTo(1));
                Assert.That(run.Total, Is.EqualTo(TimeAttackRules.TotalSpots(world.CoinSpawns)).And.GreaterThan(0));
                Assert.That(run.Best, Is.Null, "記録がないのに自己ベストがある");
                var pause = UnityEngine.Object.FindFirstObjectByType<PauseMenu>();
                Assert.That(pause.ResetPosition.gameObject.activeSelf, Is.True, "一時停止に RETRY がない");
                Assert.That(pause.ResetPosition.Label, Is.EqualTo("RETRY"));
                var hud = UnityEngine.Object.FindFirstObjectByType<TimeAttackHud>();
                var matchHud = UnityEngine.Object.FindFirstObjectByType<MatchHud>();
                var results = UnityEngine.Object.FindFirstObjectByType<ResultsMenu>();
                Assert.That(hud, Is.Not.Null, "タイムアタックの表示（TimeAttackHud）がない");

                // 始まったら、コインの所へ順に動かして全部集める（シミュレーションを速く進める）。
                runner.SpeedScale = 4f;
                yield return WaitFor(() => runner.World.Tick > rules.CountdownTicks + 2, 20f, "始まらない");
                yield return null;
                Assert.That(matchHud.TimerLabel, Is.EqualTo("TIME"));
                Assert.That(matchHud.TimerRunsOut(rules, 0), Is.False, "時間の制限がないのに、時計を赤く脈打たせている");
                // カメラはネットワーク対戦と同じく自分を真ん中に追い、ズームでき、ステージ全体が映らないのでミニマップが出る（2026-12-22）。
                var shared = UnityEngine.Object.FindFirstObjectByType<SharedCamera>(FindObjectsInactive.Include);
                Assert.That(shared.FollowsPlayer, Is.True, "カメラが自分を追っていない");
                Assert.That(UnityEngine.Object.FindFirstObjectByType<CameraZoom>().enabled, Is.True, "カメラのズームが効かない");
                Assert.That(((ISimulationFeed)runner).LocalCharacter, Is.EqualTo(0));
                var minimap = UnityEngine.Object.FindFirstObjectByType<MinimapHud>();
                yield return WaitFor(() => minimap.Shown, 3f, "ミニマップを出さない");
                Camera main = Camera.main;
                yield return WaitFor(() => Mathf.Abs(main.transform.position.x - runner.World.GetState(0).Position.X) < 1f, 5f, "カメラの真ん中に自分がいない");
                Assert.That(hud.CoinsText, Is.EqualTo($"0 / {run.Total}"));
                Assert.That(hud.BestText, Does.Contain("-:--.--"));
                float start = Time.realtimeSinceStartup;
                while (!runner.World.Match.HasEnded)
                {
                    Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(60f), $"集め終わらない（{run.Collected} / {run.Total}）");
                    if (TryNextCoin(runner.World, out FieldCoin coin))
                    {
                        CharacterState state = runner.World.GetState(0);
                        state.Position = new System.Numerics.Vector3(coin.Position.X, coin.Position.Y, 0f);
                        state.Velocity = System.Numerics.Vector3.Zero;
                        runner.World.SetState(0, state);
                    }
                    int tick = runner.World.Tick;
                    yield return WaitFor(() => runner.World.Tick > tick, 5f, "試合が進まない");
                }
                Assert.That(runner.World.Match.ClearTick, Is.GreaterThan(rules.CountdownTicks), "クリアのティックがない");
                // クリアの札は、試合の終わり（2 秒後）を待たず、最後のコインを取ったところから出す。
                yield return WaitFor(() => matchHud.CenterText == "CLEAR!", 1f, "最後のコインを取ってすぐに、クリアの札が出ない");
                Assert.That(MatchFlow.PhaseAt(rules, runner.World.Match, runner.World.Tick), Is.EqualTo(MatchPhase.Playing), "クリアの札が、試合が終わってから出た");
                Assert.That(run.Cleared, Is.True);
                Assert.That(run.Saved, Is.True, "記録を保存しない");
                Assert.That(run.NewRecord, Is.True, "初めての記録が自己ベストにならない");
                Assert.That(run.ClearTicks, Is.EqualTo(TimeAttackRules.ElapsedTicks(rules, runner.World.Match, runner.World.Tick)));
                for (int i = 0; i < TimeAttackRecord.SplitCount; i++)
                {
                    Assert.That(run.SplitAt(i), Is.GreaterThanOrEqualTo(i == 0 ? 0 : run.SplitAt(i - 1)), $"区切り {i} の時間がおかしい");
                }
                Assert.That(run.SplitAt(TimeAttackRecord.SplitCount - 1), Is.EqualTo(run.ClearTicks));
                string stageKey = flow.TargetStage.SceneName;
                string characterKey = runner.CharacterOf(0).name;
                TimeAttackRecord saved = new ProfileStore(_folder).Load().BestTime(stageKey, characterKey);
                Assert.That(saved, Is.Not.Null, "記録をファイルに書かない");
                Assert.That(saved.Ticks, Is.EqualTo(run.ClearTicks));
                Assert.That(saved.Build, Is.EqualTo(BuildFingerprint.Value));

                // 結果: NEW RECORD! と RETRY。
                yield return WaitFor(() => matchHud.ShowingResults && results.IsOpen, 20f, "結果を出さない");
                yield return null;
                Assert.That(hud.ShowingResult, Is.True, "タイムアタックの結果を出さない");
                Assert.That(hud.ResultHeadline, Is.EqualTo("NEW RECORD!"));
                Assert.That(results.Rematch.Label, Is.EqualTo("RETRY"), "結果の再戦が RETRY になっていない");

                // RETRY: 短いカウントダウンでやり直し、前の記録と比べる。
                int firstClear = run.ClearTicks;
                results.Rematch.Button.onClick.Invoke();
                yield return null;
                yield return null;
                run = runner.TimeAttack;
                Assert.That(run.Attempt, Is.EqualTo(2));
                Assert.That(runner.World.Rules.CountdownTicks, Is.LessThan(rules.CountdownTicks), "やり直しのカウントダウンが短くない");
                Assert.That(run.Best, Is.Not.Null, "やり直しで自己ベストを読まない");
                Assert.That(run.Best.Ticks, Is.EqualTo(firstClear));
                Assert.That(run.Collected, Is.EqualTo(0));
                Assert.That(runner.World.Match.ClearTick, Is.EqualTo(-1));
                // 自己ベストを更新した走りは、リプレイ（試合の記録。docs/23 T10-9）としても残す（最近の試合には入れない）。
                var replays = new ReplayStore(Path.Combine(_folder, "Replays"));
                Assert.That(File.Exists(replays.TimeAttackPath(stageKey, characterKey)), Is.True, "自己ベストの走りのリプレイを残していない");
                Assert.That(replays.List(ReplayStore.RecentFolder), Is.Empty, "タイムアタックを最近の試合に入れた");
                yield return null;
                Assert.That(hud.BestText, Does.Contain(TimeAttackRecord.Format(firstClear)), "札に自己ベストを出さない");

                // 一時停止の RETRY（Backspace と同じ）もやり直す。
                runner.ResetPlayer();
                Assert.That(runner.TimeAttack.Attempt, Is.EqualTo(3));

                // 結果の「キャラクター選択へ」: タイムアタックのキャラクター選択へ戻り、決めるとステージ選択（CPU の強さは出ない）。
                runner.ReturnToCharacterSelect();
                yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューに戻らない");
                yield return null;
                menu = UnityEngine.Object.FindFirstObjectByType<MenuScreens>();
                Assert.That(menu.ShowingCharacterSelect, Is.True, "キャラクター選択に戻らない");
                yield return Tap(keyboard, Key.Enter);
                yield return WaitFor(() => menu.ShowingStageSelect, 3f, "タイムアタックのキャラクター選択でない（ステージ選択へ進まない）");
            }
            finally
            {
                PlayerPrefs.SetInt(CharacterRoster.SelectedPreferenceKey, savedCharacter);
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = savedBehavior;
                InputSystem.settings.backgroundBehavior = savedBackground;
            }
        }

        // まだ残っている、ステージの地点のコイン。
        private static bool TryNextCoin(SimWorld world, out FieldCoin next)
        {
            foreach (FieldCoin coin in world.Coins.Field.Coins)
            {
                if (coin.Source >= 0 && coin.Source < world.CoinSpawns.Count && world.CoinSpawns[coin.Source].Kind == CoinSpawnKind.Regular)
                {
                    next = coin;
                    return true;
                }
            }
            next = default;
            return false;
        }

        private static IEnumerator Tap(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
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
