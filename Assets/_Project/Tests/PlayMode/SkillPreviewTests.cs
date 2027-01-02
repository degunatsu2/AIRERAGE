using System;
using System.Collections;
using System.Reflection;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 技の説明（F1）の技の見本（docs/23 T10-13、A-2）: 説明を出すとカーソルのキャラクターの見本を Q → E → R の順に流し、カーソルを動かすと
    /// そのキャラクターに替わり、列をクリックするとその技から見せ直し、説明を引っ込めると止まって部屋を隠す。見本の部屋の部品は、画面の外の
    /// 部屋のカメラだけを使う（画面に文字や閃光を描かない）。
    /// </summary>
    public sealed class SkillPreviewTests
    {
        [UnityTest]
        public IEnumerator Details_PlayTheSkillDemos_AndStopWhenClosed()
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            if (menu.Transition != null)
            {
                menu.Transition.Complete();
            }
            yield return null;
            menu.Training.Button.onClick.Invoke();
            if (menu.Transition != null)
            {
                menu.Transition.Complete();
            }
            yield return WaitFor(() => menu.ShowingCharacterSelect, 3f, "キャラクター選択にならない");
            CharacterSelectScreen characters = menu.CharacterSelect;
            SkillPreview preview = characters.Preview;
            Assert.That(preview, Is.Not.Null, "キャラクター選択に技の見本の部品がない");
            Assert.That(preview.Playing, Is.False, "技の説明を出す前から見本を流している");

            // 見本の部屋の部品は、部屋のカメラだけを使う（画面のカメラで文字・閃光・衝撃波を描かない）。
            Camera camera = (Camera)typeof(SkillPreview).GetField("_camera", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(preview);
            Assert.That(camera, Is.Not.Null, "見本のカメラがない");
            foreach (MonoBehaviour behaviour in preview.GetComponentsInChildren<MonoBehaviour>(true))
            {
                for (Type type = behaviour.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                {
                    foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                    {
                        if (field.FieldType == typeof(Camera) && field.GetCustomAttribute<SerializeField>() != null)
                        {
                            var value = (Camera)field.GetValue(behaviour);
                            Assert.That(value == null || value == camera, Is.True,
                                $"{behaviour.name} の {type.Name}.{field.Name} が見本の部屋の外のカメラを指している");
                        }
                    }
                }
            }

            characters.ToggleDetails(0);
            yield return WaitFor(() => characters.DetailsOpen && preview.Playing, 3f, "技の説明を出しても見本を流さない");
            Assert.That(preview.Character, Is.SameAs(characters.CharacterAt(characters.CharacterOf(0))), "カーソルのキャラクターの見本でない");
            Assert.That(preview.Texture, Is.Not.Null, "見本の絵がない");
            Assert.That(OffscreenView.Skips(camera), Is.True, "見本のカメラが絵に写していない（画面に描いてしまう）");
            Assert.That(preview.SlotIndex, Is.EqualTo(0), "Q から始めない");

            // Q の見本が終わると E へ。
            int runs = preview.Runs;
            yield return WaitFor(() => preview.SlotIndex == 1, 30f, "Q の見本の後に E へ進まない");
            Assert.That(preview.Runs, Is.EqualTo(runs + 1));

            // 列をクリックすると、その技から見せ直す。
            characters.PreviewSkill(2);
            Assert.That(preview.SlotIndex, Is.EqualTo(2), "R の列を押しても R の見本にならない");
            yield return WaitFor(() => preview.Demo != null && preview.Demo.Tick > 30, 10f, "R の見本が進まない");

            // カーソルを動かすと、そのキャラクターの見本に替わる（Q から）。
            // （マウスでアイコンに乗せたときと同じ流れ。ShowSingle は画面を開き直して説明も閉じる。）
            int before = characters.CharacterOf(0);
            characters.Icon((before + 1) % characters.Count).OnPointerEnter(new PointerEventData(EventSystem.current));
            Assert.That(characters.CharacterOf(0), Is.Not.EqualTo(before), "アイコンに乗せてもカーソルが動かない");
            yield return null;
            yield return null;
            Assert.That(preview.Character, Is.SameAs(characters.CharacterAt(characters.CharacterOf(0))), "カーソルを動かしても見本が替わらない");
            Assert.That(preview.SlotIndex, Is.EqualTo(0));

            // 引っ込めると止めて、部屋を隠す。
            characters.ToggleDetails(0);
            yield return WaitFor(() => !characters.DetailsOpen && !preview.Playing, 3f, "技の説明を引っ込めても見本を止めない");
            Assert.That(camera.gameObject.activeInHierarchy, Is.False, "見本を止めても部屋を隠さない");
        }

        private static IEnumerator WaitFor(Func<bool> condition, float seconds, string message)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Assert.Fail(message);
                }
                yield return null;
            }
        }
    }
}
