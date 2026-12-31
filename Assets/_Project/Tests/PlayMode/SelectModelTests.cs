using System;
using System.Collections;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// キャラクター選択の顔の絵と大きな 3D モデル（ユーザーの要望、2026-12-25。docs/15 6.78）: 3D モデルのあるキャラクターは名前の札に動かない顔の絵、
    /// カーソルを合わせると準備運動をするモデル。決めると決定の動きを見せ終わってから次の画面へ進み、もう一度押すとすぐ進む。取り消すと準備運動に戻る。
    /// モデルのないキャラクターは、ロゴのままで何も出さない。
    /// </summary>
    public sealed class SelectModelTests
    {
        [UnityTest]
        public IEnumerator CharacterSelect_ShowsTheModel_WarmsUp_AndPlaysTheDecideMotion()
        {
            InputSettings.EditorInputBehaviorInPlayMode savedBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSettings.BackgroundBehavior savedBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                SceneManager.LoadScene("App");
                yield return null;
                var flow = Object.FindFirstObjectByType<GameFlow>();
                yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");
                var menu = Object.FindFirstObjectByType<MenuScreens>();
                menu.ContinueFromTitle();
                menu.Transition.Complete();
                menu.Training.Button.onClick.Invoke();
                menu.Transition.Complete();
                yield return null;
                CharacterSelectScreen select = menu.CharacterSelect;
                SelectModelStage stage = select.ModelStage;
                Assert.That(stage, Is.Not.Null, "大きな 3D モデルの舞台がない");

                int runner = Find(select, "STORM RUNNER");
                int thief = Find(select, "THIEF");
                int tank = Find(select, "JUGGERNAUT");

                // 名前の札: モデルのあるキャラクターは顔（ロゴは出さない）、ほかはロゴ。
                RectTransform face = select.Icon(runner).transform.Find("Face") as RectTransform;
                Assert.That(face, Is.Not.Null, "STORM RUNNER の札に顔の絵がない");
                Assert.That(face.GetComponentInChildren<SlantedPicture>().Picture, Is.SameAs(select.CharacterAt(runner).Face));
                Assert.That(select.Icon(runner).transform.Find("Logo"), Is.Null, "顔の絵の下にロゴが残っている");
                Assert.That(select.Icon(thief).transform.Find("Logo"), Is.Not.Null, "モデルのないキャラクターの札にロゴがない");
                var plate = (RectTransform)select.Icon(runner).transform;
                Assert.That(face.rect.height, Is.LessThanOrEqualTo(plate.rect.height), "顔の絵が札の枠からはみ出す");
                Assert.That(face.localPosition.x + face.rect.xMin, Is.GreaterThanOrEqualTo(plate.rect.xMin), "顔の絵が札の枠からはみ出す");

                select.ShowSingle(runner);
                yield return null;
                yield return null;
                Assert.That(stage.Shown, Is.True, "カーソルを合わせてもモデルが出ない");
                Assert.That(stage.Current, Is.InstanceOf<HumanoidModelView>());
                Assert.That(stage.Clip, Does.StartWith("rest"), "カーソルを合わせている間に準備運動をしない");
                Assert.That(stage.Picture.enabled, Is.True);
                Vector2 facePosition = face.anchoredPosition;
                Vector3 faceScale = face.localScale;

                // 色違いを選ぶと、モデルの色も変わる。
                int before = ((HumanoidModelView)stage.Current).Palette;
                select.StepPalette(0, 1);
                yield return null;
                Assert.That(((HumanoidModelView)stage.Current).Palette, Is.Not.EqualTo(before), "色違いを選んでもモデルの色が変わらない");
                select.StepPalette(0, -1);

                // 決める → 決定の動き。取り消す → 準備運動。
                yield return Tap(keyboard, Key.Enter);
                yield return null;
                Assert.That(select.IsReady(0), Is.True, "決めても READY にならない");
                Assert.That(stage.Clip, Is.EqualTo(SelectModelStage.DecideClip), "決めても決定の動きをしない");
                Assert.That(stage.Decided, Is.True);
                yield return Tap(keyboard, Key.Escape);
                yield return null;
                Assert.That(stage.Decided, Is.False, "取り消しても決定の動きのまま");
                Assert.That(stage.Clip, Does.StartWith("rest"));
                Assert.That(face.anchoredPosition, Is.EqualTo(facePosition), "顔の絵が動いている");
                Assert.That(face.localScale, Is.EqualTo(faceScale), "顔の絵が動いている");

                // 決定の動きを見せ終わるまで待ってから進む。
                float seconds = stage.DecideSeconds(select.CharacterAt(runner));
                Assert.That(seconds, Is.GreaterThan(1f), "決定の動きがない");
                Assert.That(stage.WindParts, Is.Zero, "準備運動の間に風が出ている");
                yield return Tap(keyboard, Key.Enter);
                float start = Time.unscaledTime;
                yield return WaitFor(() => stage.WindParts > 3, seconds, "決定の動きで風を纏わない");
                yield return WaitFor(() => menu.ShowingStageSelect, seconds + 3f, "決定の動きの後にステージ選択へ進まない");
                Assert.That(Time.unscaledTime - start, Is.GreaterThan(seconds - 0.2f), "決定の動きを見せ終わる前に進んだ");
                Assert.That(stage.Shown, Is.False, "ステージ選択でもモデルを出したまま");

                // 戦車は立っているモデル、モデルのないキャラクターは何も出さない（待ち時間も今までどおり）。
                menu.Transition.Complete();
                yield return Tap(keyboard, Key.Escape);
                menu.Transition.Complete();
                yield return null;
                select.ShowSingle(tank);
                yield return null;
                Assert.That(stage.Shown, Is.True, "JUGGERNAUT のモデルが出ない");
                Assert.That(stage.Current, Is.Not.InstanceOf<HumanoidModelView>());
                Assert.That(stage.DecideSeconds(select.CharacterAt(tank)), Is.Zero);
                select.ShowSingle(thief);
                yield return null;
                Assert.That(stage.Shown, Is.False, "モデルのないキャラクターで何か出ている");
                Assert.That(stage.Picture.enabled, Is.False);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = savedBehavior;
                InputSystem.settings.backgroundBehavior = savedBackground;
            }
        }

        private static int Find(CharacterSelectScreen select, string name)
        {
            for (int i = 0; i < select.Count; i++)
            {
                if (select.CharacterAt(i).DisplayName == name)
                {
                    return i;
                }
            }
            throw new AssertionException($"{name} がいない");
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
