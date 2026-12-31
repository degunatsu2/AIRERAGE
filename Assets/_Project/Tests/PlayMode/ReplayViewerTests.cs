using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Airerage.Core.Ai;
using Airerage.Core.Replay;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// リプレイの一覧・再生・編集（docs/23_quality_up_plan.md T10-10）: CPU 4 体のシングルモードを 30 秒あまり進めて抜けると、SINGLE の
    /// 下の REPLAYS の一覧（RECENT）に出る。SAVED に残す・消す（2 回押し）ができる。再生すると記録の終わりで抜けたときと同じ状態になり
    /// （チェックサムのずれなし）、前へ戻ってもキーフレームから同じ状態になる。止める・速さ・切り抜き（SAVED へ新しいリプレイ。見始めの
    /// 位置を覚える）ができ、抜けると一覧の同じ行へ戻る。
    /// </summary>
    public sealed class ReplayViewerTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "airerage-replay-viewer-" + Guid.NewGuid().ToString("N"));
            ReplayStore.DefaultRootOverride = _root;
        }

        [TearDown]
        public void TearDown()
        {
            ReplayStore.DefaultRootOverride = null;
            ReplayRunner.FileOverride = null;
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }

        [UnityTest]
        public IEnumerator Replays_AreListed_PlayToTheRecordedState_AndCanBeClipped()
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");

            // 1. シングルモードの試合を 30 秒あまり進めて抜ける（最近の試合として残る）。
            StageDefinition stage = flow.FindStage("Stage_Athletic");
            Assert.That(stage, Is.Not.Null, "ATHLETIC がステージの一覧にない");
            var players = new[]
            {
                LocalPlayerSetup.Cpu(0, CpuLevel.Hell), LocalPlayerSetup.Cpu(2, CpuLevel.Hard), LocalPlayerSetup.Cpu(4, CpuLevel.Normal),
                LocalPlayerSetup.Cpu(6, CpuLevel.Hell),
            };
            flow.StartLocal(stage, players, timed: true, single: true);
            LocalMatchRunner match = null;
            yield return WaitFor(() =>
            {
                match = UnityEngine.Object.FindFirstObjectByType<LocalMatchRunner>();
                return flow.Current == GameFlow.FlowScreen.Local && !flow.IsLoading && match != null && match.World != null && match.Capture != null;
            }, 30f, "試合にならない");
            int ticks = ReplayCapture.MinimumIncompleteTicks + 240;
            match.SpeedScale = 4f;
            yield return WaitFor(() => match.Capture.TickCount >= ticks, 180f, "記録が進まない");
            match.SpeedScale = 0f;
            yield return null;
            int recorded = match.Capture.TickCount;
            ulong finalChecksum = match.World.Checksum();
            match.Quit();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 20f, "メニューに戻らない");
            List<string> recent = new ReplayStore(_root).List(ReplayStore.RecentFolder);
            Assert.That(recent, Has.Count.EqualTo(1), "抜けた試合を残していない");

            // 2. SINGLE → REPLAYS の一覧。
            var menu = UnityEngine.Object.FindFirstObjectByType<MenuScreens>();
            if (menu.ShowingTitle)
            {
                menu.ContinueFromTitle();
                yield return null;
                yield return null;
            }
            menu.Single.Button.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(menu.SingleMenu.IsShowing, Is.True, "SINGLE で下のページを出さない");
            Assert.That(menu.SingleMenu.Has(SubMenuScreen.Replays), Is.True, "SINGLE の下に REPLAYS がない");
            menu.SingleMenu.Option(SubMenuScreen.Replays).Button.onClick.Invoke();
            yield return null;
            yield return null;
            ReplayListScreen list = menu.Replays;
            Assert.That(list.IsShowing, Is.True, "REPLAYS で一覧を出さない");
            Assert.That(list.Tab, Is.EqualTo(0), "初めは RECENT のタブ");
            Assert.That(list.Entries, Has.Count.EqualTo(1));
            ReplayEntry entry = list.Entries[0];
            Assert.That(entry.Playable, Is.True, $"再生できない: {entry.Problem}");
            Assert.That(entry.SameBuild, Is.True, "同じ版の記録なのに別の版と言う");
            Assert.That(list.SelectedIndex, Is.EqualTo(0), "最初の行を選んでいない");
            Assert.That(list.Rows[0].LabelText.text, Does.Contain(stage.DisplayName), "行にステージの名前がない");
            Assert.That(list.DescriptionText, Does.Contain("CPU"), "説明に人とキャラクターがない");

            // SAVED に残す → SAVED のタブに出る → 消す（1 回目は確かめるだけ）。
            string kept = list.KeepSelected();
            Assert.That(kept, Is.Not.Null.And.Matches<string>(File.Exists), "SAVED に残していない");
            list.SwitchTab(1);
            Assert.That(list.Entries, Has.Count.EqualTo(1), "SAVED のタブに出ない");
            Assert.That(list.DeleteSelected(), Is.False, "1 回で消した（確かめていない）");
            Assert.That(list.DeleteSelected(), Is.True, "2 回押しても消さない");
            Assert.That(File.Exists(kept), Is.False);
            Assert.That(list.Entries, Has.Count.EqualTo(0));
            list.SwitchTab(2);
            Assert.That(list.DeleteSelected(), Is.False, "空の一覧で消した");
            list.SwitchTab(0);
            Assert.That(list.Entries, Has.Count.EqualTo(1));

            // 3. 再生する。
            list.Rows[0].Button.onClick.Invoke();
            ReplayRunner replay = null;
            yield return WaitFor(() =>
            {
                replay = UnityEngine.Object.FindFirstObjectByType<ReplayRunner>();
                return flow.Current == GameFlow.FlowScreen.Replay && !flow.IsLoading && replay != null && (replay.World != null || replay.Failure != null);
            }, 30f, "リプレイの再生にならない");
            Assert.That(replay.Failure, Is.Null, $"再生できない: {replay.Failure}");
            Assert.That(replay.Length, Is.EqualTo(recorded));
            Assert.That(replay.SameBuild, Is.True);
            Assert.That(replay.CharacterCount, Is.EqualTo(4));
            Assert.That(UnityEngine.Object.FindFirstObjectByType<ReplayHud>(), Is.Not.Null, "タイムラインの表示がない");
            // 試合と同じ技の効果とアイテムの表示がある（2026-12-31 まで、再生のシーンに入っていなかった。docs/15 6.86）。
            foreach (Type view in new[]
            {
                typeof(WorldObjectsView), typeof(ChargeAuraView), typeof(SpaceEffectsView), typeof(PastryEffectsView), typeof(ElectricEffectsView),
                typeof(ThiefEffectsView), typeof(JuggernautEffectsView), typeof(ItemEffectsView),
            })
            {
                Assert.That(UnityEngine.Object.FindFirstObjectByType(view), Is.Not.Null, $"再生の画面に {view.Name} がない");
            }

            // 先へ飛ぶ（少しずつ）: 600 ティックの状態を覚えて、終わりまで飛ぶと、抜けたときと同じ状態。
            replay.TogglePause();
            Assert.That(replay.Paused, Is.True);
            replay.SeekTo(600);
            yield return WaitFor(() => !replay.Seeking, 60f, "600 ティックへ飛ばない");
            Assert.That(replay.Position, Is.EqualTo(600));
            ulong at600 = replay.World.Checksum();
            replay.SeekTo(replay.Length);
            yield return WaitFor(() => !replay.Seeking, 120f, "終わりへ飛ばない");
            Assert.That(replay.Position, Is.EqualTo(recorded));
            Assert.That(replay.DivergedAt, Is.EqualTo(-1), $"{replay.DivergedAt} ティックでずれた");
            Assert.That(replay.World.Checksum(), Is.EqualTo(finalChecksum), "記録の終わりの状態が、抜けたときの試合と違う");
            // 先読みで撃破の印と始まりの印を探し終える。
            yield return WaitFor(() => replay.Scan.Done, 120f, "先読みが終わらない");
            Assert.That(replay.Marks, Has.Some.Matches<ReplayMark>(m => m.Kind == ReplayMarkKind.Start), "始まりの印がない");
            Assert.That(replay.Scan.DivergedAt, Is.EqualTo(-1), "先読みでずれた");

            // 前へ戻る（キーフレームから）: 同じ状態。
            replay.SeekTo(600);
            yield return WaitFor(() => !replay.Seeking, 60f, "600 ティックへ戻らない");
            Assert.That(replay.World.Checksum(), Is.EqualTo(at600), "戻ったときの状態が、進んで来たときと違う");

            // 再生と速さ。
            replay.ChangeSpeed(true);
            Assert.That(replay.Speed, Is.EqualTo(2f));
            replay.TogglePause();
            int before = replay.Position;
            yield return WaitFor(() => replay.Position > before + 30, 10f, "再生しても進まない");
            replay.TogglePause();
            yield return null;
            int paused = replay.Position;
            yield return null;
            yield return null;
            Assert.That(replay.Position, Is.EqualTo(paused), "止めても進む");
            replay.ChangeSpeed(false);
            Assert.That(replay.Speed, Is.EqualTo(1f));

            // 切り抜き: 600〜1200 を SAVED へ。始めから入力を持ち、見始めの位置を覚える。
            replay.SeekTo(600);
            yield return WaitFor(() => !replay.Seeking, 60f, "600 ティックへ飛ばない");
            replay.MarkClip(true);
            replay.SeekTo(1200);
            yield return WaitFor(() => !replay.Seeking, 60f, "1200 ティックへ飛ばない");
            replay.MarkClip(false);
            string clipPath = replay.Save();
            Assert.That(clipPath, Is.Not.Null.And.Matches<string>(File.Exists), "切り抜きを保存していない");
            var store = new ReplayStore(_root);
            Assert.That(store.KindOf(clipPath), Is.EqualTo(ReplayStore.SavedFolder));
            MatchRecording clip = ReplayStore.Load(clipPath);
            Assert.That(clip.ViewStart, Is.EqualTo(600));
            Assert.That(clip.TickCount, Is.EqualTo(1200));

            // 4. 抜けると、一覧の同じ行へ戻る。
            replay.Quit();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 20f, "メニューに戻らない");
            menu = UnityEngine.Object.FindFirstObjectByType<MenuScreens>();
            yield return WaitFor(() => menu.Replays != null && menu.Replays.IsShowing, 5f, "リプレイの一覧へ戻らない");
            Assert.That(menu.Replays.Tab, Is.EqualTo(0), "見ていたリプレイのタブ（RECENT）でない");
            Assert.That(menu.Replays.SelectedIndex, Is.EqualTo(0));

            // 切り抜きは SAVED に、見始めの位置の印つきで出る。
            menu.Replays.SwitchTab(1);
            Assert.That(menu.Replays.Entries, Has.Count.EqualTo(1));
            Assert.That(menu.Replays.Entries[0].Recording.ViewStart, Is.EqualTo(600));
            Assert.That(menu.Replays.Rows[0].LabelText.text, Does.Contain("✂"), "切り抜きの印がない");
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
