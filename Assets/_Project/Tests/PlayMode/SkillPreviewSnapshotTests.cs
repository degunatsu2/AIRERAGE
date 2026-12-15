using System.Collections;
using System.IO;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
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
    /// 技の見本（docs/23 T10-13）の画を Logs/Snapshots/SkillPreview_*.png に保存する（名前で選んだときだけ動く。見た目の確認用）。
    /// キャラクターごと・技ごとに、見本の途中（半分）と的に当たった直後（当たらない技は 8 割）の見本の絵と、技の説明を出した画面全体を撮る。
    /// 見本は止めて 1 ティックずつ進める（この環境は 1 コマが遅いので、時刻を待つと撮る瞬間が決まらない）。
    /// </summary>
    [Explicit("画像を撮るときだけ")]
    public sealed class SkillPreviewSnapshotTests
    {
        private const string Folder = "Logs/Snapshots";

        [UnityTest]
        public IEnumerator CaptureSkillPreviews()
        {
            // クラウドの仮想の画面（OpenGL）では、4 倍のアンチエイリアスの絵をまとめるときに Unity の中の確認の警告が出る（DirectX では出ない）。
            // 画像を撮るためのテストなので、警告では止めない（見本が正しく動くかは SkillPreviewTests が確かめる）。
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            while (flow.Current != GameFlow.FlowScreen.Menu || flow.IsLoading)
            {
                yield return null;
            }
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            menu.Transition?.Complete();
            yield return null;
            menu.Training.Button.onClick.Invoke();
            menu.Transition?.Complete();
            while (!menu.ShowingCharacterSelect)
            {
                yield return null;
            }
            CharacterSelectScreen characters = menu.CharacterSelect;
            SkillPreview preview = characters.Preview;
            Assert.That(preview, Is.Not.Null);
            characters.ToggleDetails(0);
            for (int index = 0; index < characters.Count; index++)
            {
                // カーソルを動かす（マウスでアイコンに乗せたときと同じ流れ。ShowSingle は説明を閉じる）。画面を開いた直後のコマは
                // 乗せても動かないので、替わるまで乗せ直す。
                CharacterConfigAsset character = characters.CharacterAt(index);
                for (int frame = 0; frame < 60 && preview.Character != character; frame++)
                {
                    characters.Icon(index).OnPointerEnter(new PointerEventData(EventSystem.current));
                    yield return null;
                }
                Assert.That(preview.Character, Is.SameAs(character));
                string name = character.DisplayName.Replace(' ', '_');
                for (int slot = 0; slot < SkillPreview.Slots.Length; slot++)
                {
                    preview.Paused = true;
                    preview.Play(character, slot, false);
                    // 的に当たった直後（当たらない技は半分）。半分より前に当たる技もあるので、先に当たった方で撮る。
                    while (!preview.Demo.Finished && !preview.Demo.TargetHit && preview.Progress < 0.5f)
                    {
                        preview.Advance(1);
                    }
                    if (preview.Demo.TargetHit)
                    {
                        preview.Advance(3);
                    }
                    yield return Settle();
                    CapturePreview(preview, $"SkillPreview_{name}_{CharacterSelectScreen.SkillKeys[slot]}_a");
                    if (index == 0 && slot == 0)
                    {
                        Capture(menu, "SkillPreview_Screen");
                    }
                    // 8 割（当たった後の動きと、置いた物が残っているか）。
                    while (!preview.Demo.Finished && preview.Progress < 0.8f)
                    {
                        preview.Advance(1);
                    }
                    yield return Settle();
                    CapturePreview(preview, $"SkillPreview_{name}_{CharacterSelectScreen.SkillKeys[slot]}_b");
                }
            }
            preview.Paused = false;
        }

        // 表示の部品が新しい状態を読んで描き直すまで、何コマか待つ。
        private static IEnumerator Settle()
        {
            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }
        }

        private static void CapturePreview(SkillPreview preview, string name)
        {
            Camera camera = preview.PreviewCamera;
            var target = (RenderTexture)preview.Texture;
            camera.Render();
            var resolved = new RenderTexture(target.width, target.height, 0);
            try
            {
                Graphics.Blit(target, resolved);
                RenderTexture.active = resolved;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes($"{Folder}/{name}.png", image.EncodeToPNG());
                Object.Destroy(image);
            }
            finally
            {
                RenderTexture.active = null;
                Object.Destroy(resolved);
            }
        }

        private static void Capture(MenuScreens menu, string name)
        {
            Camera camera = Object.FindFirstObjectByType<MenuCameraDrift>().GetComponent<Camera>();
            Canvas canvas = menu.GetComponent<Canvas>();
            var size = new Vector2Int(1920, 1080);
            var texture = new RenderTexture(size.x, size.y, 24);
            RenderMode mode = canvas.renderMode;
            try
            {
                camera.targetTexture = texture;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + 0.5f;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = texture;
                var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                image.Apply();
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes($"{Folder}/{name}.png", image.EncodeToPNG());
                Object.Destroy(image);
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                canvas.renderMode = mode;
                Object.Destroy(texture);
            }
        }
    }
}
