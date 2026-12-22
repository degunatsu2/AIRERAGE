using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Airerage.Core.Input;
using Airerage.Core.Items;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Core.Tutorial;
using Airerage.Runtime.DebugTools;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.Tutorial;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// チュートリアル（A-1。docs/23 T10-19）: SINGLE の下のページから入り（まだ終えていなければ TUTORIAL を選んである）、STANDARD・的 1 体・
    /// アイテムなしで始まり、手順が進み、最後まで進むと終えた記録が残り、メニューの SINGLE の下のページへ戻る（終えた後は VS CPU を選んである）。
    /// ガードの手順で、的が近くの自分に「!」を出してから攻撃してくる。コースの輪が地形に埋まっておらず、光らせるアンカーがステージにある。
    /// 専用の簡易なステージで、初めは足場だけ。アンカー・的・技の札・コイン・拠点は、教える手順で初めて出る（docs/23 6.30）。
    /// 終えた記録（PlayerPrefs）はテストの後に元へ戻す。
    /// </summary>
    public sealed class TutorialFlowTests
    {
        private bool _hadCompleted;
        private int _completedBefore;

        [SetUp]
        public void RememberPrefs()
        {
            _hadCompleted = PlayerPrefs.HasKey(TutorialRecord.CompletedKey);
            _completedBefore = PlayerPrefs.GetInt(TutorialRecord.CompletedKey, 0);
            PlayerPrefs.DeleteKey(TutorialRecord.CompletedKey);
        }

        [TearDown]
        public void RestorePrefs()
        {
            if (_hadCompleted)
            {
                PlayerPrefs.SetInt(TutorialRecord.CompletedKey, _completedBefore);
            }
            else
            {
                PlayerPrefs.DeleteKey(TutorialRecord.CompletedKey);
            }
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator FromTheSingleMenu_StepsAdvance_AndFinishingReturnsToTheSingleMenu()
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            yield return WaitUntil(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            if (menu.ShowingTitle)
            {
                menu.ContinueFromTitle();
                yield return null;
                yield return null;
            }

            // SINGLE → 下のページ。まだ終えていないので TUTORIAL を選んである。
            menu.Single.Button.onClick.Invoke();
            yield return WaitUntil(() => menu.SingleMenu.IsShowing, 3f, "SINGLE で下のページを出さない");
            yield return null;
            Assert.That(menu.SingleMenu.Has(SubMenuScreen.Tutorial), Is.True, "SINGLE の下に TUTORIAL がない");
            Assert.That(menu.SingleMenu.KeyAt(0), Is.EqualTo(SubMenuScreen.Tutorial), "TUTORIAL が先頭にない");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(menu.SingleMenu.Option(SubMenuScreen.Tutorial).gameObject),
                "まだ終えていないのに TUTORIAL を選んでいない");

            menu.SingleMenu.Option(SubMenuScreen.Tutorial).Button.onClick.Invoke();
            yield return WaitUntil(() => flow.Current == GameFlow.FlowScreen.Tutorial && !flow.IsLoading
                && Object.FindFirstObjectByType<TutorialDirector>() != null, 15f, "チュートリアルにならない");
            yield return Wait(0.3f);

            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            var director = Object.FindFirstObjectByType<TutorialDirector>();
            var feed = (ISimulationFeed)runner;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Stage_Tutorial"), "チュートリアルのステージで始まらない");
            Assert.That(runner.PlayerCharacter.DisplayName, Is.EqualTo("STANDARD"), "STANDARD で始まらない");
            Assert.That(runner.DummyCount, Is.EqualTo(1), "的が 1 体でない");
            Assert.That(feed.Rules.ItemMode, Is.EqualTo(ItemMode.Default), "アイテムがある");
            Assert.That(feed.Rules.HasTimeLimit, Is.False, "時間の制限がある");
            Assert.That(Object.FindFirstObjectByType<TrainingTools>(), Is.Null, "練習場の機能がある");
            Assert.That(Object.FindFirstObjectByType<DebugHud>(), Is.Null, "デバッグ表示がある");
            Assert.That(director.Progress.StepIndex, Is.EqualTo(0));
            Assert.That(director.MarkerLines, Is.GreaterThan(0), "輪の目印を出していない");

            // 初めは足場だけ（アンカー・コイン・拠点・的・技の札・右上の札・ミニマップはない）。
            AssertShown(runner, director, TutorialProps.None);

            // MOVE: 輪の中へ置くと次へ。JUMP: 空中の輪の中へ置くと次へ。
            IReadOnlyList<TutorialStep> course = TutorialCourse.Create();
            PlaceAt(runner, course[0].Target);
            yield return WaitUntil(() => director.Progress.StepIndex == 1, 2f, "MOVE の輪に触れても進まない");
            PlaceAt(runner, course[1].Target);
            yield return WaitUntil(() => director.Progress.StepIndex == 2, 2f, "JUMP の輪に触れても進まない");

            // 残りは飛ばして最後まで（飛ばした数を数える）。
            while (!director.Progress.Finished)
            {
                director.SkipStep();
                yield return null;
            }
            yield return Wait(0.15f);
            AssertShown(runner, director, TutorialProps.All);
            Assert.That(director.Progress.Skipped, Is.EqualTo(course.Count - 2));
            Assert.That(director.ShowingCompletion, Is.True, "終えた後の札を出さない");
            Assert.That(TutorialRecord.Completed, Is.True, "終えた記録が残らない");

            director.ReturnToMenu();
            yield return WaitUntil(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 15f, "メニューに戻らない");
            menu = Object.FindFirstObjectByType<MenuScreens>();
            yield return WaitUntil(() => menu.SingleMenu.IsShowing, 3f, "SINGLE の下のページへ戻らない");
            yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(menu.SingleMenu.Option(SubMenuScreen.VsCpu).gameObject),
                "終えた後は VS CPU を選んでいない");
        }

        [UnityTest]
        public IEnumerator GuardStep_TheDummyWarnsThenAttacks_AndGuardingCounts()
        {
            yield return EnterTutorial();
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            var director = Object.FindFirstObjectByType<TutorialDirector>();
            int guard = TutorialCourse.Create().Select((s, i) => (s, i)).First(p => p.s.Goal == TutorialGoal.Guard).i;
            while (director.Progress.StepIndex < guard - 1)
            {
                director.SkipStep();
            }
            // 攻撃の手順の間、的は攻撃してこない。
            System.Numerics.Vector3 dummy = runner.GetDummyState(0).Position;
            PlaceAt(runner, new Vector2(dummy.X - 2.5f, dummy.Y));
            yield return Wait(2.2f);
            Assert.That(director.GuardWarning, Is.EqualTo(0f), "攻撃の手順で的が攻撃しようとした");
            director.SkipStep();
            Assert.That(director.Progress.StepIndex, Is.EqualTo(guard));

            // ガードの手順: 近くにいると「!」を出し、赤くなったら（押す合図）ガードを 1 回押す。2 回防ぐと次へ。
            float warned = -1f;
            var press = new GuardOnSignal(director);
            runner.InputOverride = press;
            float start = Time.realtimeSinceStartup;
            while (director.Progress.StepIndex == guard)
            {
                if (warned < 0f && director.GuardWarning > 0f)
                {
                    warned = Time.realtimeSinceStartup - start;
                }
                // 押されて離れたら戻す（的の近くにいるときだけ攻撃してくる）。
                CharacterState player = runner.PlayerState;
                System.Numerics.Vector3 d = runner.GetDummyState(0).Position;
                if (System.Math.Abs(player.Position.X - d.X) > TutorialDirector.GuardReach - 0.5f && player.Grounded)
                {
                    PlaceAt(runner, new Vector2(d.X + (player.Position.X < d.X ? -2.5f : 2.5f), d.Y));
                }
                if (Time.realtimeSinceStartup - start > 14f)
                {
                    Assert.Fail($"ガードの手順が終わらない（防いだ数 {director.Progress.Count}、押した数 {press.Presses}、「!」を出した時刻 {warned}）");
                }
                yield return null;
            }
            runner.InputOverride = null;
            Assert.That(warned, Is.GreaterThanOrEqualTo(0f), "攻撃の前に「!」を出していない");
            Assert.That(director.Progress.StepIndex, Is.EqualTo(guard + 1));
        }

        [UnityTest]
        public IEnumerator Course_RingsAreClearOfTheTerrain_AndTheAnchorIsOnTheStage()
        {
            yield return EnterTutorial();
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            var director = Object.FindFirstObjectByType<TutorialDirector>();
            while (director.Progress.StepIndex < 2)
            {
                director.SkipStep();
            }
            ICollisionQuery collision = ((ILocalAimSource)runner).Collision;
            Assert.That(collision, Is.Not.Null);
            var half = new System.Numerics.Vector3(0.4f, 0.9f, 0.4f);
            foreach (TutorialStep step in TutorialCourse.Create())
            {
                if (step.Goal == TutorialGoal.ReachRing)
                {
                    var center = new System.Numerics.Vector3(step.Target.X, step.Target.Y, 0f);
                    Assert.That(collision.ComputePenetration(center, half, out _), Is.False, $"{step.Id} の輪が地形に埋まっている");
                }
                if (step.HasAnchor)
                {
                    bool found = collision.AnchorPoints.Any(a =>
                        System.Math.Abs(a.X - step.AnchorPoint.X) < 0.01f && System.Math.Abs(a.Y - step.AnchorPoint.Y) < 0.01f);
                    Assert.That(found, Is.True, $"{step.Id} で光らせるアンカー {step.AnchorPoint} がステージにない");
                }
            }
            // 自分と的の出現位置（コースが前提にしている場所）。
            Assert.That(runner.PlayerState.Position.X, Is.EqualTo(-5f).Within(0.01f), "自分が (-5, 1) に出ていない");
            Assert.That(runner.GetDummyState(0).Position.X, Is.EqualTo(5f).Within(0.01f), "的が (5, 1) に出ていない");
        }

        [UnityTest]
        public IEnumerator Props_AppearOnlyAtTheStepThatTeachesThem()
        {
            yield return EnterTutorial();
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            var director = Object.FindFirstObjectByType<TutorialDirector>();
            IReadOnlyList<TutorialStep> course = TutorialCourse.Create();
            var expected = TutorialProps.None;
            for (int i = 0; i < course.Count; i++)
            {
                expected |= course[i].Reveals;
                int tick = runner.CurrentTick;
                CharacterState before = runner.PlayerState;
                yield return Wait(0.15f);
                Assert.That(runner.CurrentTick, Is.GreaterThanOrEqualTo(tick), $"{course[i].Id}: 物を出したらティックが戻った");
                Assert.That(runner.PlayerState.Position.X, Is.EqualTo(before.Position.X).Within(0.01f), $"{course[i].Id}: 物を出したら自分が動いた");
                AssertShown(runner, director, expected);
                if (i < course.Count - 1)
                {
                    director.SkipStep();
                }
            }
            // 的はもう戦える（復帰を待たない）。コインは全部出ていて、近くに置けば拾える。
            Assert.That(runner.GetDummyState(0).Combat.IsWaitingToRespawn, Is.False, "的が復帰を待っている");
            PlaceAt(runner, TutorialCourse.CoinSpots[0]);
            yield return WaitUntil(() => runner.PlayerState.Coins.Held > 0, 2f, "コインを拾えない");
            // 拠点に触れると終わる。
            PlaceAt(runner, TutorialCourse.BankSpot);
            yield return WaitUntil(() => director.Progress.Finished, 2f, "拠点に触れても終わらない");
        }

        // 出ている物が props のとおりか（ワールドのアンカー・コイン・拠点・的と、画面の札）。
        private static void AssertShown(SimulationRunner runner, TutorialDirector director, TutorialProps props)
        {
            var feed = (ISimulationFeed)runner;
            string step = director.Progress.Finished ? "END" : director.Progress.Current.Id;
            ICollisionQuery collision = ((ILocalAimSource)runner).Collision;
            Assert.That(director.Shown, Is.EqualTo(props), $"{step}: 出した物の記録");
            Assert.That(collision.AnchorPoints.Any(), Is.EqualTo((props & TutorialProps.Anchors) != 0), $"{step}: アンカー");
            Assert.That(feed.CoinSpawns.Count, Is.EqualTo((props & TutorialProps.Coins) != 0 ? TutorialCourse.CoinSpots.Count : 0), $"{step}: コインの出現地点");
            Assert.That(feed.BankSpots.Count, Is.EqualTo((props & TutorialProps.Bank) != 0 ? 1 : 0), $"{step}: 拠点");
            Assert.That(feed.Zones.Count, Is.EqualTo(0), "ギミックがある");
            Assert.That(runner.GetDummyState(0).Combat.HasLeft, Is.EqualTo((props & TutorialProps.Dummy) == 0), $"{step}: 的");
            Assert.That(Object.FindFirstObjectByType<SkillHud>().enabled, Is.EqualTo((props & TutorialProps.SkillPlates) != 0), $"{step}: 技の札");
            Assert.That(Object.FindFirstObjectByType<ScoreboardHud>().enabled, Is.EqualTo((props & TutorialProps.Coins) != 0), $"{step}: 右上の札");
            Assert.That(Object.FindFirstObjectByType<CoinHud>().enabled, Is.EqualTo((props & TutorialProps.Coins) != 0), $"{step}: 頭上の所持コイン");
            Assert.That(runner.AimHidden, Is.EqualTo((props & TutorialProps.Anchors) == 0), $"{step}: ワイヤーの照準");
            Assert.That(Object.FindFirstObjectByType<MinimapHud>().enabled, Is.EqualTo((props & TutorialProps.Bank) != 0), $"{step}: ミニマップ");
        }

        private static void PlaceAt(SimulationRunner runner, System.Numerics.Vector2 target)
        {
            CharacterState state = runner.PlayerState;
            state.Position = new System.Numerics.Vector3(target.X, target.Y, 0f);
            state.Velocity = System.Numerics.Vector3.Zero;
            runner.SetPlayerState(state);
        }

        private static void PlaceAt(SimulationRunner runner, Vector2 target)
        {
            PlaceAt(runner, new System.Numerics.Vector2(target.x, target.y));
        }

        private static IEnumerator EnterTutorial()
        {
            if (Object.FindFirstObjectByType<GameFlow>() == null)
            {
                SceneManager.LoadScene("App");
                yield return null;
            }
            var flow = Object.FindFirstObjectByType<GameFlow>();
            yield return WaitUntil(() => !flow.IsLoading && flow.Current != GameFlow.FlowScreen.None, 10f, "メニューにならない");
            flow.StartTutorial();
            yield return WaitUntil(() => flow.Current == GameFlow.FlowScreen.Tutorial && !flow.IsLoading
                && Object.FindFirstObjectByType<TutorialDirector>() != null, 15f, "チュートリアルにならない");
            yield return Wait(0.3f);
        }

        private static IEnumerator Wait(float seconds)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null;
            }
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string message)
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

        // 「!」が赤くなったら（押す合図）ガードを 1 回押す入力（押してから 3 ティック押したまま、「!」が消えたら次に備える）。
        private sealed class GuardOnSignal : ITickInputSource
        {
            private readonly TutorialDirector _director;
            private bool _pressedThisWarning;
            private int _holdTicks;

            public GuardOnSignal(TutorialDirector director)
            {
                _director = director;
            }

            public int Presses { get; private set; }

            public bool TryGetNext(out PlayerInput input)
            {
                if (_director.GuardWarning <= 0f)
                {
                    _pressedThisWarning = false;
                }
                if (!_pressedThisWarning && _director.GuardSignal)
                {
                    _pressedThisWarning = true;
                    _holdTicks = 3;
                    Presses++;
                }
                InputButtons buttons = InputButtons.None;
                if (_holdTicks > 0)
                {
                    _holdTicks--;
                    buttons = InputButtons.Guard;
                }
                input = new PlayerInput(0, 0, buttons);
                return true;
            }
        }
    }
}
