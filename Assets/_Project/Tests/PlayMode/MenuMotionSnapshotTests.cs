using System.Collections;
using System.IO;
using Airerage.Runtime.Flow;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// メニューの演出（D-87・D-88）の途中のコマを Logs/Snapshots/Menu_*.png に保存する（名前で選んだときだけ動く。見た目の確認用）。
    /// メニューの Canvas をカメラの前に置いて、背景のステージと一緒に 1920×1080 で描く。
    /// </summary>
    [Explicit("画像を撮るときだけ")]
    public sealed class MenuMotionSnapshotTests
    {
        private const string Folder = "Logs/Snapshots";

        /// <summary>タイトルロゴ（D-96）の出す演出を 1/30 秒ごとに撮る（Logs/Snapshots/TitleLogo_*.png）。</summary>
        [UnityTest]
        public IEnumerator CaptureTitleLogo()
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            while (flow.Current != GameFlow.FlowScreen.Menu || flow.IsLoading)
            {
                yield return null;
            }
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            yield return Wait(0.3f);
            TitleLogo logo = menu.TitleLogo;
            Assert.That(logo, Is.Not.Null);
            int frames = Mathf.CeilToInt(TitleLogoTimeline.Duration * 30f) + 6;
            for (int i = 0; i <= frames; i++)
            {
                logo.Seek(i / 30f);
                Capture(menu, $"TitleLogo_{i:000}");
            }
        }

        [UnityTest]
        public IEnumerator CaptureTransitionsAndButtons()
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            while (flow.Current != GameFlow.FlowScreen.Menu || flow.IsLoading)
            {
                yield return null;
            }
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            yield return Wait(0.5f);
            Capture(menu, "Menu_Title");

            // 画面の切り替え: 進みを決まった秒数に合わせて撮る（この環境は 1 コマが遅いので、時刻を待つと途中を撮れない）。
            ScreenTransition transition = menu.Transition;
            menu.ContinueFromTitle();
            foreach (float t in new[] { 0.12f, 0.24f, 0.33f, 0.45f, 0.6f })
            {
                transition.SeekForTest(t);
                Capture(menu, $"Menu_SkyDive_{t * 100f:000}");
            }
            transition.Complete();
            yield return Wait(0.3f);
            Capture(menu, "Menu_Main");

            EventSystem.current.SetSelectedGameObject(menu.Training.gameObject);
            yield return null;
            Capture(menu, "Menu_Main_Select");
            yield return Wait(0.6f);
            Capture(menu, "Menu_Main_Training");

            menu.Training.Button.onClick.Invoke();
            foreach (float t in new[] { 0.05f, 0.18f, 0.3f, 0.42f, 0.55f, 0.7f, 0.85f })
            {
                transition.SeekForTest(t);
                Capture(menu, $"Menu_Slant_{t * 100f:000}");
            }
            transition.Complete();
            yield return Wait(0.3f);
            Capture(menu, "Menu_CharacterSelect");

            // キャラクター選択の決定（D-89）: ロゴが枠へ飛び、判が押される。
            CharacterSelectScreen characters = menu.CharacterSelect;
            characters.Icon(characters.CursorIndex(0)).OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });
            yield return null;
            Capture(menu, "Menu_CharacterLock_A");
            yield return Wait(0.25f);
            Capture(menu, "Menu_CharacterLock_B");
            yield return Wait(0.6f);

            // 戻る（逆向きの風）。
            var back = typeof(MenuScreens).GetMethod("ShowMain", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.That(back, Is.Not.Null);
            transition.Run(TransitionKind.Gust, -1, null, () => back.Invoke(menu, new object[] { menu.Training }));
            foreach (float t in new[] { 0.08f, 0.18f, 0.3f, 0.42f })
            {
                transition.SeekForTest(t);
                Capture(menu, $"Menu_Gust_{t * 100f:000}");
            }
            transition.Complete();
            yield return Wait(0.3f);

            // 試合へ入る黒い帯（閉じきったところ）。
            var curtain = Object.FindFirstObjectByType<ScreenCurtain>();
            flow.StartTraining(flow.Stages.Get(0));
            yield return Wait(0.48f);
            CaptureCanvas(curtain.GetComponent<Canvas>(), Object.FindFirstObjectByType<MenuCameraDrift>().GetComponent<Camera>(), "Menu_Curtain");
            while (flow.IsLoading)
            {
                yield return null;
            }
        }

        /// <summary>
        /// キャラクター選択の大きな 3D モデルの動き（docs/15 6.78）を 1/30 秒ごとに撮る: 決めたときの動き（Logs/Film/decide/）と、準備運動（Logs/Film/hover/。
        /// 1/4 秒ごと）。モデルの絵だけを、灰色の背景に重ねて保存する。最後に、画面全体（Logs/Snapshots/Select_*.png）。
        /// </summary>
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator CaptureSelectModel()
        {
            // クラウドの OpenGL のソフト描画では、重ね書き（MSAA）の絵の後にエディタの画面が Unity の内部の警告を出す。
            LogAssert.ignoreFailingMessages = true;
            string only = System.Environment.GetEnvironmentVariable("AIRERAGE_FILM_TAKES") ?? "hover,decide,screen";
            OnGuiCapture.SetScreen(only.Contains("screen") ? 1920 : 960, only.Contains("screen") ? 1080 : 540);
            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            while (flow.Current != GameFlow.FlowScreen.Menu || flow.IsLoading)
            {
                yield return null;
            }
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            menu.Transition.Complete();
            menu.Training.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            CharacterSelectScreen select = menu.CharacterSelect;
            int runner = 0;
            while (select.CharacterAt(runner).DisplayName != "STORM RUNNER")
            {
                runner++;
            }
            select.ShowSingle(runner);
            SelectModelStage stage = select.ModelStage;
            stage.Manual = true;
            IEnumerator Film(string folder, int count, float step)
            {
                string path = $"Logs/Film/{folder}";
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
                Directory.CreateDirectory(path);
                for (int i = 0; i < count; i++)
                {
                    for (float t = 0f; t < step - 1e-4f; t += 1f / 30f)
                    {
                        stage.Advance(1f / 30f);
                    }
                    yield return null;
                    stage.RenderNow();
                    SavePicture(stage.Texture, $"{path}/{i:0000}.png");
                }
            }
            // 背景のステージを描く時間を省く。
            Camera world = Object.FindFirstObjectByType<MenuCameraDrift>().GetComponent<Camera>();
            world.enabled = false;
            if (only.Contains("hover"))
            {
                yield return Film("hover", 120, 0.25f);
            }
            if (only.Contains("decide"))
            {
                stage.Show(select.CharacterAt(runner), 0, true);
                yield return Film("decide", 80, 1f / 30f);
            }
            if (only.Contains("screen"))
            {
                stage.Show(select.CharacterAt(runner), 0, false);
                foreach ((string name, float seconds) in new[] { ("Select_Jog", 1.5f), ("Select_Lunge", 15f) })
                {
                    for (float t = 0f; t < seconds; t += 1f / 30f)
                    {
                        stage.Advance(1f / 30f);
                    }
                    yield return null;
                    stage.RenderNow();
                    Capture(menu, name);
                }
                // 決定の操作をすると、描くのに時間がかかる間に次の画面へ進んでしまうので、モデルだけを決めた後の動きにする。
                stage.Show(select.CharacterAt(runner), 0, true);
                for (float t = 0f; t < 2.2f; t += 1f / 30f)
                {
                    stage.Advance(1f / 30f);
                }
                yield return null;
                stage.RenderNow();
                Capture(menu, "Select_Decided");
            }
        }

        private static void SavePicture(RenderTexture texture, string path)
        {
            // 透明な絵を、灰色の背景に重ねて保存する。
            var small = new RenderTexture(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(texture, small);
            RenderTexture.active = small;
            var image = new Texture2D(small.width, small.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, small.width, small.height), 0, 0);
            Color32[] pixels = image.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                int left = 255 - pixels[i].a;
                pixels[i] = new Color32((byte)Mathf.Min(255, pixels[i].r + 112 * left / 255), (byte)Mathf.Min(255, pixels[i].g + 122 * left / 255),
                    (byte)Mathf.Min(255, pixels[i].b + 138 * left / 255), 255);
            }
            image.SetPixels32(pixels);
            File.WriteAllBytes(path, image.EncodeToPNG());
            RenderTexture.active = null;
            Object.Destroy(image);
            small.Release();
            Object.Destroy(small);
        }

        /// <summary>
        /// 待機所の項目の「›››」と札の右の小さな説明（2026-11-09）: ホストとして待機所を開き、チーム対戦・アイテムのモードを変えながら
        /// 項目を選んで撮る（Logs/Snapshots/Waiting_*.png）。
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureWaitingRoom()
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            while (flow.Current != GameFlow.FlowScreen.Menu || flow.IsLoading)
            {
                yield return null;
            }
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            menu.Transition.Complete();
            yield return null;
            yield return MenuNavigation.OpenOnline(menu);
            var online = Object.FindFirstObjectByType<Airerage.Net.OnlineMenu>();
            online.PortField.text = "0";
            online.NameField.text = "DEGU";
            online.Host();
            float start = Time.realtimeSinceStartup;
            while (online.ShownPanel != "Waiting" && Time.realtimeSinceStartup - start < 5f)
            {
                yield return null;
            }
            menu.Transition.Complete();
            yield return Wait(0.4f);
            yield return Shoot(menu, online.ReadyButton, "Waiting_Ready");
            online.ModeButton.Button.onClick.Invoke();
            yield return null;
            online.TeamHeader(3).Button.onClick.Invoke();
            yield return Wait(0.2f);
            yield return Shoot(menu, online.TeamButton, "Waiting_Team");
            online.ItemModeButton.Button.onClick.Invoke();
            yield return Wait(0.2f);
            yield return Shoot(menu, online.DropPoolButton, "Waiting_Drop");
            online.ItemModeButton.Button.onClick.Invoke();
            yield return Wait(0.2f);
            yield return Shoot(menu, online.ItemPickButton, "Waiting_Preset");
            // ランク戦（O-3。docs/23 6.25）: 札の右に段位の紋章とレート。アイテムとルールの項目は出ない。
            online.ModeButton.Button.onClick.Invoke();
            yield return Wait(0.3f);
            yield return Shoot(menu, online.ModeButton, "Waiting_Ranked");
            Object.FindFirstObjectByType<Airerage.Net.OnlineConnection>().Leave();
            yield return null;
        }

        /// <summary>ランキングの画面（docs/23 T10-25）を、見本の表で撮る（Logs/Snapshots/RankingPlay_*.png）。</summary>
        [UnityTest]
        public IEnumerator CaptureRankingScreen()
        {
            Airerage.Runtime.Profile.ProfileStore.Default.Update(profile =>
            {
                profile.TimeAttack.Clear();
                profile.RecordTimeAttack(new Airerage.Runtime.Profile.TimeAttackRecord { Stage = "Stage_Athletic", Character = "Thief", Ticks = 4579 });
                profile.Ranked = new Airerage.Runtime.Profile.RankedRecord { Season = 1, Rating = 1014, Matches = 36, Wins = 11, Best = 1088 };
            });
            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            while (flow.Current != GameFlow.FlowScreen.Menu || flow.IsLoading)
            {
                yield return null;
            }
            Object.FindFirstObjectByType<Airerage.Net.RankingService>().UseBackend(new RankingFlowTests.CrowdBackend());
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            menu.Transition.Complete();
            yield return null;
            menu.Network.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            yield return Shoot(menu, menu.NetworkMenu.Option(SubMenuScreen.Ranking), "RankingPlay_NetworkMenu");
            menu.NetworkMenu.Option(SubMenuScreen.Ranking).Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return Wait(1f);
            RankingScreen screen = menu.Ranking;
            Capture(menu, "RankingPlay_Top");
            screen.Rows[1].Button.Select();
            yield return Wait(1f);
            screen.Rows[1].Button.onClick.Invoke();
            yield return Wait(0.12f);
            Capture(menu, "RankingPlay_AroundSliding");
            yield return Wait(1f);
            Capture(menu, "RankingPlay_Around");
            screen.SwitchTab(RankingScreen.RankedTab);
            yield return Wait(1f);
            Capture(menu, "RankingPlay_Season");
            screen.Rows[1].Button.Select();
            yield return Wait(1f);
            Capture(menu, "RankingPlay_Tiers");
        }

        private static IEnumerator Shoot(MenuScreens menu, MenuOption option, string name)
        {
            EventSystem.current.SetSelectedGameObject(option.gameObject);
            yield return Wait(0.6f);
            Capture(menu, name);
        }

        private static void Capture(MenuScreens menu, string name)
        {
            Camera camera = Object.FindFirstObjectByType<MenuCameraDrift>().GetComponent<Camera>();
            CaptureCanvas(menu.GetComponent<Canvas>(), camera, name);
        }

        private static void CaptureCanvas(Canvas canvas, Camera camera, string name)
        {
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

        private static IEnumerator Until(float start, float seconds)
        {
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null;
            }
        }

        private static IEnumerator Wait(float seconds)
        {
            yield return Until(Time.realtimeSinceStartup, seconds);
        }
    }
}
