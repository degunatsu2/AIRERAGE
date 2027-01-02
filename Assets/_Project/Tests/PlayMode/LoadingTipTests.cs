using System.Collections;
using System.Linq;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// ロード中のヒント（docs/23 T10-20。A-8）: 試合へ入るゲートが閉じると、行き先のステージ・遊び方に合ったヒントを 1 つ選び、ゲートが
    /// 開いたら消える。チュートリアルではチュートリアルのヒント。最近出したものとして覚える。ゲートが開くのを待たせない。
    /// </summary>
    public sealed class LoadingTipTests
    {
        private string _recentBefore;
        private bool _hadRecent;

        [SetUp]
        public void RememberRecent()
        {
            _hadRecent = PlayerPrefs.HasKey(LoadingTips.RecentKey);
            _recentBefore = PlayerPrefs.GetString(LoadingTips.RecentKey, string.Empty);
            PlayerPrefs.DeleteKey(LoadingTips.RecentKey);
        }

        [TearDown]
        public void RestoreRecent()
        {
            if (_hadRecent)
            {
                PlayerPrefs.SetString(LoadingTips.RecentKey, _recentBefore);
            }
            else
            {
                PlayerPrefs.DeleteKey(LoadingTips.RecentKey);
            }
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator EnteringTraining_PicksATipForTheStageAndMode_ThenHidesItWhenTheGateOpens()
        {
            yield return OpenApp();
            var flow = Object.FindFirstObjectByType<GameFlow>();
            StageDefinition stage = flow.Stages.Stages.First(s => s.SceneName == "Stage_Volcano");
            flow.StartTraining(stage);
            LoadingTipView view = null;
            yield return WaitUntil(() => (view = Object.FindFirstObjectByType<LoadingTipView>()) != null, 3f, "ゲートにヒントが出ない");
            Assert.That(view.Current, Is.Not.Null, "ヒントを選んでいない");
            Assert.That(view.Current.Modes & TipModes.Training, Is.Not.EqualTo(TipModes.None), $"{view.Current.Key} はトレーニングのヒントでない");
            Assert.That(string.IsNullOrEmpty(view.Current.Stage) || view.Current.Stage == "Stage_Volcano", Is.True,
                $"{view.Current.Key} はほかのステージのヒント");
            Assert.That(LoadingTips.LoadRecent(), Does.Contain(view.Current.Key), "出したヒントを覚えていない");
            float start = Time.realtimeSinceStartup;
            yield return WaitUntil(() => flow.Current == GameFlow.FlowScreen.Training && !flow.IsLoading, 15f, "トレーニングにならない");
            yield return WaitUntil(() => Object.FindFirstObjectByType<LoadingTipView>() == null, 5f, "ゲートが開いてもヒントが残る");
            Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(10f));
        }

        [UnityTest]
        public IEnumerator EnteringTheTutorial_ShowsTheTutorialTip()
        {
            yield return OpenApp();
            var flow = Object.FindFirstObjectByType<GameFlow>();
            flow.StartTutorial();
            LoadingTipView view = null;
            yield return WaitUntil(() => (view = Object.FindFirstObjectByType<LoadingTipView>()) != null, 3f, "ゲートにヒントが出ない");
            Assert.That(view.Current, Is.Not.Null);
            Assert.That(view.Current.Key, Is.EqualTo("TutorialStart"));
            yield return WaitUntil(() => flow.Current == GameFlow.FlowScreen.Tutorial && !flow.IsLoading, 15f, "チュートリアルにならない");
        }

        private static IEnumerator OpenApp()
        {
            if (Object.FindFirstObjectByType<GameFlow>() == null)
            {
                SceneManager.LoadScene("App");
                yield return null;
            }
            var flow = Object.FindFirstObjectByType<GameFlow>();
            yield return WaitUntil(() => !flow.IsLoading && flow.Current != GameFlow.FlowScreen.None, 10f, "メニューにならない");
            if (flow.Current != GameFlow.FlowScreen.Menu)
            {
                flow.ShowMenu();
                yield return WaitUntil(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューに戻らない");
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
    }
}
