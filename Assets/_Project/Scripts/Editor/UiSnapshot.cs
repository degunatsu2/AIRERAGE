using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Airerage.Editor
{
    /// <summary>
    /// メニューの画面の画像を撮る（クラウドで配置を確かめる。docs/08 4.2）。ステージとメニューのシーンを開き、キャラクター選択の画面
    /// （トレーニングのキャラクターごと、技の説明、ローカル対戦）を、いくつかの画面の大きさ（16:9、横に長い画面、16:10）で PNG にする。画面に重ねる Canvas は、撮る間だけカメラの
    /// 前に置く。保存先は Logs/Snapshots/。仮想の画面が要る（-nographics は使えない）:
    /// xvfb-run -a Unity -batchmode -quit -projectPath . -executeMethod Airerage.Editor.UiSnapshot.CaptureMenus -logFile Logs/snapshot.log
    /// </summary>
    public static class UiSnapshot
    {
        private const string StageScenePath = "Assets/_Project/Scenes/Stages/Stage_Athletic.unity";
        private const string MenuScenePath = "Assets/_Project/Scenes/Menu.unity";
        private const string OutputFolder = "Logs/Snapshots";

        private static readonly Vector2Int[] Sizes = { new Vector2Int(1920, 1080), new Vector2Int(1421, 682), new Vector2Int(1440, 900) };

        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        // エディタはシェーダーを後ろで組み立てるので、起動して最初の 1 枚に、まだ組み立て中の材質（キャラクターの塗り）が黒く写る。撮る前に待つ。
        static UiSnapshot() => ShaderUtil.allowAsyncCompilation = false;

        /// <summary>
        /// 1 回の起動で、いくつかの撮影を続けて行う。環境変数 AIRERAGE_SNAPSHOT_SET に、この型のメソッドの名前をコンマで区切って並べる
        /// （例: CaptureMain,CaptureStageSelect）。AIRERAGE_SNAPSHOT_FAST=1 なら 1920×1080 だけを撮る。
        /// </summary>
        public static void CaptureSet()
        {
            foreach (string name in (Environment.GetEnvironmentVariable("AIRERAGE_SNAPSHOT_SET") ?? string.Empty).Split(','))
            {
                MethodInfo method = typeof(UiSnapshot).GetMethod(name.Trim(), BindingFlags.Static | BindingFlags.Public);
                if (method == null)
                {
                    throw new InvalidOperationException($"撮影のメソッド {name} がない");
                }
                method.Invoke(null, null);
            }
        }

        /// <summary>メインメニュー（6 つの項目）・下のページ・CPU の強さ・終了の確認（docs/15 6.84）。</summary>
        public static void CaptureMain()
        {
            MenuScreens screens = OpenMenu();
            Transform main = screens.transform.Find("Main");
            ShowOnly(screens, main);
            MenuOption[] items = main.GetComponentsInChildren<MenuOption>(true);
            for (int i = 0; i < items.Length; i++)
            {
                ShowItem(main, items, i);
                CaptureAll(screens, $"Main_{i}");
            }
            foreach (string page in new[] { "SingleMenu", "NetworkMenu", "CpuLevel" })
            {
                Transform root = screens.transform.Find(page);
                ShowOnly(screens, root);
                ShowItem(root, root.GetComponentsInChildren<MenuOption>(true), 1);
                CaptureAll(screens, page);
            }
            ShowOnly(screens, main);
            Transform quit = screens.transform.Find("QuitConfirm");
            quit.gameObject.SetActive(true);
            MenuOption[] answers = quit.GetComponentsInChildren<MenuOption>(true);
            ShowItem(quit, answers, 1);
            CaptureAll(screens, "QuitConfirm");
        }

        // 画面 root の項目 items のうち、index 番目だけを選んでいる見た目にする。
        private static void ShowItem(Transform root, MenuOption[] items, int index)
        {
            for (int i = 0; i < items.Length; i++)
            {
                items[i].ShowSelected(i == index);
            }
            MainMenuBackdrop backdrop = root.GetComponent<MainMenuBackdrop>();
            if (backdrop != null)
            {
                backdrop.Show(index);
                // 主役（docs/15 6.84）は、姿と写す範囲が落ち着いた所を写す。
                SelectModelStage stage = backdrop.Hero != null ? backdrop.Hero.Stage : null;
                for (int i = 0; stage != null && i < 70; i++)
                {
                    stage.Advance(1f / 60f);
                }
            }
        }

        /// <summary>メニューの画面をまとめて撮る（キャラクター選択: トレーニング、技の説明、ローカル対戦）。</summary>
        public static void CaptureMenus()
        {
            CaptureCharacterSelect();
            CaptureLocalSelect();
            CaptureOnline();
        }

        /// <summary>
        /// ステージの画像（docs/15 6.11）: ステージごとに、全体（遠くから）と、試合のカメラの距離（30m）で真ん中を撮る。ステージのシーンには
        /// カメラがないので、撮る間だけ置く。ギミックの線（StageZoneView）は実行中に作るので写らない（台・柱・飾り・空・光を確かめる）。
        /// </summary>
        public static void CaptureStages()
        {
            Directory.CreateDirectory(OutputFolder);
            var catalog = AssetDatabase.LoadAssetAtPath<Airerage.Runtime.Flow.StageCatalog>(FlowSceneBuilder.StageCatalogPath);
            foreach (Airerage.Runtime.Flow.StageDefinition stage in catalog.Stages)
            {
                string[] found = AssetDatabase.FindAssets($"{stage.SceneName} t:Scene");
                if (found.Length == 0)
                {
                    throw new InvalidOperationException($"ステージのシーンがない: {stage.SceneName}");
                }
                EditorSceneManager.OpenScene(AssetDatabase.GUIDToAssetPath(found[0]), OpenSceneMode.Single);
                var go = new GameObject("SnapshotCamera");
                Camera camera = go.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.farClipPlane = 1000f;
                try
                {
                    camera.fieldOfView = 55f;
                    go.transform.position = new Vector3(0f, 12f, -78f);
                    RenderCamera(camera, new Vector2Int(1920, 1080), $"{OutputFolder}/Stage_{stage.SceneName}_Overview.png");
                    camera.fieldOfView = 40f;
                    go.transform.position = new Vector3(0f, 6f, -30f);
                    RenderCamera(camera, new Vector2Int(1920, 1080), $"{OutputFolder}/Stage_{stage.SceneName}_Close.png");
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
            // ステージ選択の画面。
            MenuScreens screens = OpenMenu();
            Transform select = screens.transform.Find("StageSelect");
            ShowOnly(screens, select);
            select.GetComponent<StageSelectScreen>().ShowNetwork(true, 3);
            CaptureAll(screens, "StageSelect");
        }

        /// <summary>
        /// ステージの見た目（D-97。背景とオブジェクトのクオリティアップ）を、試合のカメラ（距離 30m・画角 40°・後処理あり）でいくつかの所から撮る
        /// （Logs/Snapshots/Look_シーン名_*.png）。撮るステージは環境変数 AIRERAGE_LOOK_STAGES（, 区切り。なければ Stage_Athletic と Stage_CityNight）。
        /// </summary>
        public static void CaptureStageLooks()
        {
            Directory.CreateDirectory(OutputFolder);
            string names = Environment.GetEnvironmentVariable("AIRERAGE_LOOK_STAGES");
            foreach (string name in string.IsNullOrEmpty(names) ? new[] { "Stage_Athletic", "Stage_CityNight" } : names.Split(','))
            {
                string[] found = AssetDatabase.FindAssets($"{name} t:Scene");
                if (found.Length == 0)
                {
                    throw new InvalidOperationException($"ステージのシーンがない: {name}");
                }
                EditorSceneManager.OpenScene(AssetDatabase.GUIDToAssetPath(found[0]), OpenSceneMode.Single);
                // AIRERAGE_LOOK_FLOOD（0〜1）があれば、満ちる水（下水道の放流）をその水位で撮る。
                string flood = Environment.GetEnvironmentVariable("AIRERAGE_LOOK_FLOOD");
                if (!string.IsNullOrEmpty(flood))
                {
                    float level = float.Parse(flood, System.Globalization.CultureInfo.InvariantCulture);
                    foreach (FloodSurgeView surge in Object.FindObjectsByType<FloodSurgeView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        surge.Show(level, 0f);
                        // 泡・しぶき・霧の粒も 3 秒ぶん進めて写す（霧が天井より上へ出ないかを見る。2026-12-02）。
                        foreach (ParticleSystem particles in surge.GetComponentsInChildren<ParticleSystem>(true))
                        {
                            if (level > 0.6f)
                            {
                                particles.Simulate(3f, true, true);
                            }
                        }
                    }
                    // 回転灯も点ける（光の帯が見える向きに少し回す）。
                    foreach (FloodBeaconView beacon in Object.FindObjectsByType<FloodBeaconView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        beacon.Show(level > 0f, 0.05f);
                    }
                }
                // AIRERAGE_LOOK_ANIMALS があれば、森の動物を出番の中の時刻で写す（2026-12-02）。
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AIRERAGE_LOOK_ANIMALS")))
                {
                    foreach (AnimalViewBase animal in Object.FindObjectsByType<AnimalViewBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        if (!animal.PreviewAtEvent())
                        {
                            Debug.LogWarning($"{animal.name} の出番が見つからない");
                        }
                    }
                }
                var go = new GameObject("SnapshotCamera");
                Camera camera = go.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.farClipPlane = 1000f;
                camera.allowHDR = true;
                camera.allowMSAA = true;
                var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                try
                {
                    (string Tag, Vector3 Position, float Fov)[] shots =
                    {
                        ("Overview", new Vector3(0f, 12f, -78f), 55f),
                        ("Center", new Vector3(0f, 6f, -30f), 40f),
                        ("Left", new Vector3(-22f, 11f, -30f), 40f),
                        ("Top", new Vector3(6f, 22f, -30f), 40f),
                        ("Low", new Vector3(-6f, -14f, -30f), 40f),
                        ("Edge", new Vector3(48f, 4f, -30f), 40f),
                        // 近くから（足場とギミックの質感）。
                        ("DetailLeft", new Vector3(-21f, 9f, -14f), 40f),
                        ("DetailCenter", new Vector3(-2f, 3f, -12f), 40f),
                        ("DetailRing", new Vector3(-12f, 12f, -15f), 40f),
                    };
                    // AIRERAGE_LOOK_SHOTS（「名前:x:y:z:画角」を ; で区切る）があれば、その位置だけ撮る（ギミックの近くなど）。
                    string extra = Environment.GetEnvironmentVariable("AIRERAGE_LOOK_SHOTS");
                    if (!string.IsNullOrEmpty(extra))
                    {
                        shots = extra.Split(';').Select(ParseShot).ToArray();
                    }
                    foreach (var shot in shots)
                    {
                        camera.fieldOfView = shot.Fov;
                        go.transform.position = shot.Position;
                        RenderCamera(camera, new Vector2Int(1920, 1080), $"{OutputFolder}/Look_{name}_{shot.Tag}.png");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        }

        // 「名前:x:y:z:画角」を読む。
        private static (string Tag, Vector3 Position, float Fov) ParseShot(string text)
        {
            string[] parts = text.Split(':');
            if (parts.Length != 5)
            {
                throw new ArgumentException($"撮る位置の書き方が違う（名前:x:y:z:画角）: {text}");
            }
            float Parse(string value) => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            return (parts[0], new Vector3(Parse(parts[1]), Parse(parts[2]), Parse(parts[3])), Parse(parts[4]));
        }

        /// <summary>
        /// ステージ選択だけ（ステージの絵は撮らない）: 試合の前の選択と、オプションの RANDOM STAGES（チェック・すべてチェック・DONE。
        /// docs/20 の 3 回目の要望）。
        /// </summary>
        public static void CaptureStageSelect()
        {
            MenuScreens screens = OpenMenu();
            Transform select = screens.transform.Find("StageSelect");
            ShowOnly(screens, select);
            var screen = select.GetComponent<StageSelectScreen>();
            // いちばん長い名前（ORBITAL STATION）で、名前と説明がスクロールバーと重ならないかを見る。画面の色は NETWORK（2026-11-08）。
            screen.SetAccent(MenuAccents.Network);
            screen.ShowNetwork(true, 5);
            CaptureAll(screens, "StageSelect");
            screen.SetAccent(MenuAccents.Options);
            screen.ShowRandomPool();
            CaptureAll(screens, "StageSelect_RandomPool");
        }

        /// <summary>
        /// リプレイの一覧（docs/23 T10-10）: 一時的な置き場所に、CPU 4 体のシングルの記録・その切り抜き・壊れたファイルを置いて、RECENT と
        /// SAVED のタブを撮る（行の並び・右の見出しと説明・再生できない行の理由）。リプレイの共有（T10-12）の INBOX のタブ・送るリプレイを選ぶ
        /// 一覧・共有の画面も撮る。
        /// </summary>
        public static void CaptureReplays()
        {
            string root = Path.Combine(Path.GetTempPath(), "airerage-replay-snapshot-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new Airerage.Runtime.Profile.ReplayStore(root);
                CharacterRoster roster = SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig());
                var setup = new ReplaySetup { Mode = ReplaySetup.Modes.Single, StageScene = "Stage_Athletic", Stage = 0, Date = "2026-12-15T09:30:00.0000000Z" };
                for (int p = 0; p < 4; p++)
                {
                    CharacterConfigAsset character = roster.Get(p * 2 % roster.Count);
                    setup.AddPlayer(character.Config, p, character.name, string.Empty, new System.Numerics.Vector3(p * 4f, 2f, 0f), 1, 0, null, 2);
                }
                var recorder = new Airerage.Core.Replay.MatchRecorder(4, 0);
                var inputs = new Airerage.Core.Input.PlayerInput[4];
                for (int t = 0; t < 60 * 95; t++)
                {
                    recorder.Add(t, inputs);
                }
                Airerage.Core.Replay.MatchRecording recording = recorder.Build(Airerage.Runtime.Flow.BuildFingerprint.Value, setup.ToJson());
                string recent = store.SaveRecent(recording, new DateTime(2026, 12, 15, 9, 30, 0, DateTimeKind.Utc), setup.Mode, setup.StageScene);
                store.SaveRecent(recording, new DateTime(2026, 12, 15, 9, 10, 0, DateTimeKind.Utc), setup.Mode, setup.StageScene);
                Directory.CreateDirectory(store.FolderOf(Airerage.Runtime.Profile.ReplayStore.RecentFolder));
                File.WriteAllBytes(Path.Combine(store.FolderOf(Airerage.Runtime.Profile.ReplayStore.RecentFolder),
                    "20261214-220000-000_local_Stage_Volcano" + Airerage.Runtime.Profile.ReplayStore.Extension), new byte[] { 1, 2, 3, 4 });
                store.SaveClip(recording.Clip(600, 1800), recent);

                MenuScreens screens = OpenMenu();
                ReplayListScreen list = screens.Replays;
                ShowOnly(screens, list.transform);
                list.Store = store;
                list.Show();
                CaptureAll(screens, "Replays_Recent");
                list.SwitchTab(1);
                CaptureAll(screens, "Replays_Saved");
                list.SwitchTab(2);
                CaptureAll(screens, "Replays_TimeAttack");
                // 友だちから受け取ったリプレイ（docs/23 T10-12）: INBOX のタブと、送るリプレイを選ぶ一覧。
                store.SaveReceived(recording.Clip(0, 1200).ToBytes(), "FRIEND", new DateTime(2026, 12, 15, 10, 5, 0, DateTimeKind.Utc));
                list.SwitchTab(3);
                CaptureAll(screens, "Replays_Inbox");
                list.ShowPicker(recent);
                CaptureAll(screens, "Replays_Pick");
                list.Hide();

                // リプレイの共有の画面: 開いたところと、共有コードを出して友だちに送っているところ（実行中の文の代わりに子の文を書く）。
                var share = (Airerage.Net.ReplayShareScreen)screens.ReplayShare;
                ShowOnly(screens, share.transform);
                share.Store = store;
                share.Open();
                CaptureAll(screens, "ReplayShare_Open");
                share.transform.Find("CodeText").GetComponent<Text>().text = "K7Q2ZP";
                share.transform.Find("Replay").GetComponent<Text>().text = "12/15 09:30  ATHLETIC  VS CPU  1:35";
                share.transform.Find("Status").GetComponent<Text>().text =
                    "コードを相手に伝えてください。受信できるのは、この画面を開いている間だけです。\n送信済み 2人　　送信中 0人";
                Transform frame = share.transform.Find("ProgressFrame");
                frame.gameObject.SetActive(true);
                ((RectTransform)frame.Find("Fill")).anchorMax = new Vector2(0.62f, 1f);
                CaptureAll(screens, "ReplayShare_Sending");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        // ランキングの画面の見本の表（通信しない）。
        private sealed class SnapshotRanking : Airerage.Runtime.Profile.OnlineRanking
        {
            public readonly Dictionary<string, Airerage.Runtime.Profile.RankingView> Views = new Dictionary<string, Airerage.Runtime.Profile.RankingView>();

            public override System.Threading.Tasks.Task<Airerage.Runtime.Profile.RankingView> Load(string board, Airerage.Runtime.Profile.ProfileStore store, bool force)
                => System.Threading.Tasks.Task.FromResult(Cached(board));

            public override Airerage.Runtime.Profile.RankingView Cached(string board)
                => Views.TryGetValue(board, out Airerage.Runtime.Profile.RankingView view) ? view : null;

            public override System.Threading.Tasks.Task SyncTimes(Airerage.Runtime.Profile.ProfileStore store) => System.Threading.Tasks.Task.CompletedTask;
        }

        /// <summary>
        /// ネットワークのランキング（docs/23 T10-25）: タイムアタックの表（自分が上位の外・自分の周り・つながらない）と、RANKED のタブ（シーズンの表・
        /// 段位の一覧）。表の中身は見本。
        /// </summary>
        public static void CaptureRanking()
        {
            string folder = Path.Combine(Path.GetTempPath(), "airerage-ranking-snapshot-" + Guid.NewGuid().ToString("N"));
            GameObject owner = null;
            try
            {
                MenuScreens screens = OpenMenu();
                owner = new GameObject("SnapshotRanking");
                var ranking = owner.AddComponent<SnapshotRanking>();
                var store = new Airerage.Runtime.Profile.ProfileStore(folder);
                CharacterRoster roster = SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig());
                string[] names = { "MIKA", "とりにく大臣", "Rocket_Jumper", "SORA", "みどりのたぬき", "WIREWIREWIRE", "7", "コハク", "Grapple King", "ONIGIRI", "YUKI", "DEGU", "FRIEND" };
                Airerage.Runtime.Profile.RankingRow Row(string board, int rank)
                {
                    bool time = Airerage.Runtime.Profile.RankingBoards.IsTimeBoard(board);
                    return new Airerage.Runtime.Profile.RankingRow
                    {
                        Rank = rank, Name = rank == 24 ? "DEGU" : names[rank % names.Length], IsMe = rank == 24, Character = roster.Get(rank % roster.Count).name,
                        Score = time ? 2875 + rank * 47 + rank * rank : 1830 - rank * 34, Matches = 60 - rank, Wins = Math.Max(1, 34 - rank),
                    };
                }

                store.Update(profile =>
                {
                    foreach ((string stage, int ticks) in new[] { ("Stage_Athletic", 4579), ("Stage_CityDay", 6120), ("Stage_Kitchen", 7432) })
                    {
                        profile.RecordTimeAttack(new Airerage.Runtime.Profile.TimeAttackRecord { Stage = stage, Character = roster.Get(1).name, Ticks = ticks, Course = Airerage.Runtime.Profile.TimeAttackRecord.CurrentCourse });
                    }
                    profile.Ranked = new Airerage.Runtime.Profile.RankedRecord
                    {
                        Season = 1, Rating = 1014, Matches = 36, Wins = 11, Best = 1088, LastSeason = 0,
                    };
                });
                foreach (string board in new[] { "time_attack_2_athletic", Airerage.Runtime.Profile.RankingBoards.Ranked })
                {
                    ranking.Views[board] = new Airerage.Runtime.Profile.RankingView
                    {
                        Board = board, Total = 57, Top = Enumerable.Range(1, 10).Select(r => Row(board, r)).ToList(),
                        Around = Enumerable.Range(19, 11).Select(r => Row(board, r)).ToList(), Own = Row(board, 24), Above = Row(board, 23),
                    };
                }
                ranking.Views["time_attack_2_cityday"] = new Airerage.Runtime.Profile.RankingView
                {
                    Board = "time_attack_2_cityday", Problem = Airerage.Runtime.Profile.RankingProblem.Offline,
                };

                RankingScreen screen = screens.Ranking;
                ShowOnly(screens, screen.transform);
                screen.Store = store;
                screen.Ranking = ranking;
                void Shoot(string name)
                {
                    foreach (RankingRowView row in screen.GetComponentsInChildren<RankingRowView>(true))
                    {
                        row.Settle();
                    }
                    CaptureAll(screens, name);
                }

                screen.Show();
                Shoot("Ranking_Time");
                screen.Rows[0].Button.onClick.Invoke();
                if (!screen.ShowingAround)
                {
                    screen.Rows[0].Clicked.Invoke();
                }
                Shoot("Ranking_Time_Around");
                screen.Rows[1].Button.Select();
                Shoot("Ranking_Time_Offline");
                screen.SwitchTab(RankingScreen.RankedTab);
                Shoot("Ranking_Ranked");
                screen.Rows[1].Button.Select();
                Shoot("Ranking_Tiers");
            }
            finally
            {
                if (owner != null)
                {
                    Object.DestroyImmediate(owner);
                }
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        /// <summary>
        /// 自分の戦績（docs/23 T10-15）: 一時的なプロフィールに、遊び方とキャラクターの違う試合を入れて、OVERVIEW・CHARACTERS・HISTORY の
        /// タブを撮る（行の並び・右の見出しと説明・横棒）。ACHIEVEMENTS と CARD（T10-27）も撮る。
        /// </summary>
        public static void CaptureProfile()
        {
            string folder = Path.Combine(Path.GetTempPath(), "airerage-profile-snapshot-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new Airerage.Runtime.Profile.ProfileStore(folder);
                CharacterRoster roster = SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig());
                string[] stages = { "Stage_Athletic", "Stage_CityNight", "Stage_Volcano", "Stage_Kitchen" };
                store.Update(profile =>
                {
                    for (int m = 0; m < 26; m++)
                    {
                        var mode = (Airerage.Runtime.Profile.CareerMode)(m % 3);
                        CharacterConfigAsset character = roster.Get(m % 5 == 0 ? 3 : m % 3);
                        int place = 1 + (m * 7) % 4;
                        var summary = new Airerage.Runtime.Profile.MatchSummary
                        {
                            Date = new DateTime(2026, 12, 14, 18, 0, 0, DateTimeKind.Utc).AddMinutes(m * 7).ToString("o"),
                            Mode = (int)mode, Stage = stages[m % stages.Length], Character = character.name, Place = place, Players = 4,
                            Won = place == 1, Knockouts = (m * 3) % 5, Falls = (m * 2) % 4, Hits = 20 + m, Damage = 90 + m * 13, MaxCombo = 2 + m % 6,
                            Wires = 30 + m * 2, Guards = m % 5, CoinsEarned = 120 + m * 9, CoinsBanked = 60 + m * 7, TopSpeedCm = 2800 + m * 40,
                            Ticks = 3 * 60 * 60, Uses = new[] { 12 + m, 4, 6 + m % 3, 3, 5, 7 + m % 4, 2, m % 2 },
                            Awards = m % 4 == 0 ? new[] { (int)Airerage.Core.Match.MatchAward.Mvp, (int)Airerage.Core.Match.MatchAward.KoKing } : new[] { (int)Airerage.Core.Match.MatchAward.WireMaster },
                        };
                        profile.Career.Record(summary);
                    }
                });

                MenuScreens screens = OpenMenu();
                ProfileScreen screen = screens.Profile;
                ShowOnly(screens, screen.transform);
                screen.Store = store;
                screen.Show();
                CaptureAll(screens, "Profile_Overview");
                screen.Rows[3].Button.Select();
                CaptureAll(screens, "Profile_Overview_Network");
                screen.SwitchTab(1);
                CaptureAll(screens, "Profile_Characters");
                screen.SwitchTab(2);
                CaptureAll(screens, "Profile_History");
                // 実績（docs/23 T10-27 L-1）と札（L-2）。開いたときに戦績から実績を解いている。
                screen.SwitchTab(3);
                CaptureAll(screens, "Profile_Achievements");
                screen.SwitchTab(4);
                for (int i = 0; i < screen.Rows.Count; i++)
                {
                    if (screen.CardItemAt(i).IsTitle && !string.IsNullOrEmpty(screen.CardItemAt(i).Key) && screen.Profile.Owns(screen.CardItemAt(i).Key))
                    {
                        screen.ActivateRow(i);
                        break;
                    }
                }
                for (int i = 0; i < screen.Rows.Count; i++)
                {
                    if (!screen.CardItemAt(i).IsTitle && screen.CardItemAt(i).Key != Airerage.Runtime.Profile.CardCatalog.PlainPattern
                        && screen.Profile.Owns(screen.CardItemAt(i).Key))
                    {
                        screen.ActivateRow(i);
                        screen.Rows[i].Button.Select();
                        break;
                    }
                }
                CaptureAll(screens, "Profile_Card");
                // 何も遊んでいないとき。
                screen.Store = new Airerage.Runtime.Profile.ProfileStore(Path.Combine(folder, "Empty"));
                screen.Show();
                CaptureAll(screens, "Profile_Empty");
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        /// <summary>日替わりのミッションとショップ（docs/23 T10-28。NETWORK の下の MISSIONS &amp; SHOP）の 4 つのタブ。</summary>
        public static void CaptureShop()
        {
            string folder = Path.Combine(Path.GetTempPath(), "airerage-shop-snapshot-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new Airerage.Runtime.Profile.ProfileStore(folder);
                var now = new DateTime(2026, 12, 17, 21, 30, 0, DateTimeKind.Local);
                store.Update(profile =>
                {
                    Airerage.Runtime.Profile.DailyMissions.Refresh(profile, now);
                    profile.Missions[0].Progress = 1;
                    profile.Missions[2].Done = true;
                    profile.Missions[2].Progress = Airerage.Runtime.Profile.DailyMissions.Find(profile.Missions[2].Key).Goal;
                    profile.AddPoints(2350);
                    List<Airerage.Runtime.Profile.PatternDef> patterns = Airerage.Runtime.Profile.ShopCatalog.Patterns();
                    profile.Grant(patterns[1].Key);
                    profile.ChoosePattern(patterns[1].Key);
                    profile.Grant(Airerage.Runtime.Profile.ShopCatalog.Titles()[0].Key);
                });

                MenuScreens screens = OpenMenu();
                MissionShopScreen screen = screens.Shop;
                ShowOnly(screens, screen.transform);
                screen.Store = store;
                screen.Clock = () => now;
                screen.Show();
                CaptureAll(screens, "Shop_Missions");
                screen.ActivateRow(1);
                CaptureAll(screens, "Shop_Missions_Reroll");
                screen.Dialog.Hide();
                screen.SwitchTab(MissionShopScreen.PatternsTab);
                screen.Rows[3].Button.Select();
                CaptureAll(screens, "Shop_Patterns");
                screen.ActivateRow(3);
                CaptureAll(screens, "Shop_Patterns_Buy");
                screen.Dialog.Hide();
                screen.SwitchTab(MissionShopScreen.TitlesTab);
                CaptureAll(screens, "Shop_Titles");
                screen.SwitchTab(MissionShopScreen.MusicTab);
                CaptureAll(screens, "Shop_Music");
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        /// <summary>
        /// 衣装の色違い（docs/23 T10-28b。V-14）: ショップの COLORS のタブ（色の見本）と、キャラクター選択の右の色の見本（交換した色を含めて
        /// 回す）。プロフィールは一時的なフォルダ。
        /// </summary>
        public static void CaptureColors()
        {
            string folder = Path.Combine(Path.GetTempPath(), "airerage-colors-snapshot-" + Guid.NewGuid().ToString("N"));
            string previous = Airerage.Runtime.Profile.ProfileStore.DefaultFolderOverride;
            try
            {
                Airerage.Runtime.Profile.ProfileStore.DefaultFolderOverride = folder;
                MenuScreens screens = OpenMenu();
                CharacterSelectScreen select = PrepareSelect(screens);
                var store = Airerage.Runtime.Profile.ProfileStore.Default;
                store.Update(profile =>
                {
                    profile.AddPoints(1200);
                    for (int index = 0; index < select.Count; index++)
                    {
                        string name = select.CharacterAt(index).name;
                        for (int palette = Airerage.Runtime.Presentation.CharacterPalettes.FreeCount;
                             palette < Airerage.Runtime.Presentation.CharacterPalettes.Count; palette++)
                        {
                            if (index % 2 == 0 || palette == 3)
                            {
                                profile.Grant(Airerage.Runtime.Presentation.CharacterPalettes.Key(name, palette));
                            }
                        }
                    }
                });

                MissionShopScreen shop = screens.Shop;
                ShowOnly(screens, shop.transform);
                shop.Store = store;
                shop.Show();
                shop.SwitchTab(MissionShopScreen.ColorsTab);
                // 編集モードでは選択の知らせが届かないので、行に直接伝える。舞台のモデルは、出てくる動きが終わった所を写す。
                void Point(int row)
                {
                    if (shop.SelectedIndex >= 0)
                    {
                        shop.Rows[shop.SelectedIndex].OnDeselect(null);
                    }
                    shop.Rows[row].OnSelect(null);
                    for (int i = 0; i < 90; i++)
                    {
                        shop.Model.Advance(1f / 60f);
                    }
                }
                for (int row = 0; row < shop.RowCount; row++)
                {
                    Point(row);
                    CaptureAll(screens, $"Shop_Colors_List{row + 1}");
                }
                // 色の一覧へ入ると行の数が替わるので、キャラクターの数を先に覚える。
                int characters = shop.RowCount;
                for (int row = 0; row < characters; row++)
                {
                    // 3D モデルのあるキャラクターの、色の一覧（カーソルは後ろの方の色）。
                    shop.Show();
                    shop.SwitchTab(MissionShopScreen.ColorsTab);
                    Point(row);
                    if (shop.Model.ShowsLook)
                    {
                        continue;
                    }
                    shop.ActivateRow(row);
                    Point(3);
                    shop.Model.Spin = 60f;
                    CaptureAll(screens, $"Shop_Colors_Model{row + 1}");
                }
                shop.Show();
                shop.SwitchTab(MissionShopScreen.ColorsTab);
                shop.ActivateRow(1);
                Point(5);
                CaptureAll(screens, "Shop_Colors_One");
                shop.ActivateRow(5);
                shop.Dialog.Hide();
                CaptureAll(screens, "Shop_Colors_Bought");

                ShowOnly(screens, select.transform);
                select.SetAccent(MenuAccents.Training);
                for (int index = 1; index < select.Count; index++)
                {
                    select.ShowSingle(index);
                    for (int step = 0; step < index % 4; step++)
                    {
                        select.StepPalette(0, 1);
                    }
                    CaptureAll(screens, $"CharacterSelect_Color_{index}");
                }
            }
            finally
            {
                Airerage.Runtime.Profile.ProfileStore.DefaultFolderOverride = previous;
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        /// <summary>オプションの画面（docs/15 T6-9）の 5 つのページ（GENERAL・CONTROLS・ITEMS・RULES・ACCESSIBILITY）。</summary>
        public static void CaptureOptions()
        {
            MenuScreens screens = OpenMenu();
            OptionsScreen options = screens.OptionsScreen;
            ShowOnly(screens, options.transform);
            options.Show();
            CaptureAll(screens, "Options_General");
            options.Page.Button.onClick.Invoke();
            CaptureAll(screens, "Options_Controls");
            options.Page.Button.onClick.Invoke();
            CaptureAll(screens, "Options_Items");
            options.Page.Button.onClick.Invoke();
            CaptureAll(screens, "Options_Rules");
            options.Page.Button.onClick.Invoke();
            CaptureAll(screens, "Options_Access");
        }

        /// <summary>
        /// サウンドテスト（docs/23 T10-29。L-5）: オプションの GENERAL（RANDOM STAGES の右の SOUND TEST）、MUSIC（ステージの曲を選び、
        /// 再生中の札をその曲の 47 秒の所として出す。音は鳴らさない）、SOUNDS。
        /// </summary>
        public static void CaptureSoundTest()
        {
            MenuScreens screens = OpenMenu();
            OptionsScreen options = screens.OptionsScreen;
            ShowOnly(screens, options.transform);
            options.Show();
            options.SoundTest.SelectQuietly();
            CaptureAll(screens, "SoundTest_Options");
            SoundTestScreen sound = screens.SoundTest;
            ShowOnly(screens, sound.transform);
            sound.Show();
            int track = Mathf.Min(2, sound.RowCount - 1);
            sound.Rows[track].SelectQuietly();
            typeof(SoundTestScreen).GetMethod("Describe", Private).Invoke(sound, new object[] { track });
            sound.PreviewNowPlaying(track, 47.0);
            CaptureAll(screens, "SoundTest_Music");
            // タブの切り替え（音を鳴らさないように、メニューの効果音を使う SwitchTab は通さない）。
            typeof(SoundTestScreen).GetField("_tab", Private).SetValue(sound, SoundTestScreen.SoundsTab);
            typeof(SoundTestScreen).GetMethod("Refresh", Private).Invoke(sound, null);
            CaptureAll(screens, "SoundTest_Sounds");
        }

        /// <summary>
        /// アイテムを選ぶ画面（docs/20_item_plan.md）: 初期アイテム（2 つ選んで Z・X、カーソルのアイテムの効果のポップアップ）と、
        /// ドロップするアイテム（チェック）。
        /// </summary>
        public static void CaptureItemSelect()
        {
            MenuScreens screens = OpenMenu();
            ItemSelectScreen items = screens.ItemSelect;
            ShowOnly(screens, items.transform);
            items.ShowPick(3, new[] { Airerage.Core.Items.ItemId.EnergyShot, Airerage.Core.Items.ItemId.QuickBooster });
            MethodInfo highlight = typeof(ItemSelectScreen).GetMethod("Highlight", Private);
            highlight.Invoke(items, new object[] { 11 });
            CaptureAll(screens, "ItemSelect_Pick");
            items.ShowPool(Airerage.Core.Items.ItemCatalog.AllMask & ~Airerage.Core.Items.ItemCatalog.Bit(Airerage.Core.Items.ItemId.GreenBanana));
            highlight.Invoke(items, new object[] { 8 });
            CaptureAll(screens, "ItemSelect_Pool");
        }

        /// <summary>
        /// 見た目の確認（ユーザーの要望、2026-10-20）: キャラクターの仮の見た目（衣装 4 つ。正面と斜め）、ゲームを終了する前の確認、
        /// ギミックの予告（火口の溶岩流と間欠泉、雪原の吹雪とつらら。黄色の斜線と警告の記号）。実行中に作る物は、起動の処理を呼んで作る。
        /// </summary>
        public static void CaptureLooks()
        {
            Directory.CreateDirectory(OutputFolder);
            CaptureCostumes();
            CaptureQuitDialog();
            CaptureWarnings();
            CaptureCoins();
        }

        /// <summary>
        /// ワイヤーの照準が手前の物に隠れるときの見え方（2026-11-12）: 上は今の材質（AimIndicatorOverlay。隠れた所も薄く重ねる）、下は
        /// 前の材質（Sprites-Default。物に埋まる）。どちらも射程の外（OUT）の照準器を、手前へ張り出した箱の中に置き、カーソルの印も出す。
        /// Logs/Snapshots/AimOcclusion.png。
        /// </summary>
        public static void CaptureAimOcclusion()
        {
            Directory.CreateDirectory(OutputFolder);
            OpenStage("Stage_Athletic");
            var boxMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            boxMaterial.SetColor("_BaseColor", new Color(0.55f, 0.58f, 0.62f));
            Material[] materials =
            {
                SandboxWireSceneBuilder.LoadOrCreateAimMaterial(),
                AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"),
            };
            var views = new List<AimIndicatorView>();
            WithCamera(camera =>
            {
                camera.fieldOfView = 40f;
                camera.transform.position = new Vector3(3f, 30f, -18f);
                for (int i = 0; i < materials.Length; i++)
                {
                    float y = 33f - i * 6f;
                    // 手前（z = -3）まで張り出した箱。照準は z = -0.8 なので、箱の前の面に隠れる。
                    GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    box.transform.position = new Vector3(6f, y, 0f);
                    box.transform.localScale = new Vector3(4f, 3f, 6f);
                    box.GetComponent<MeshRenderer>().sharedMaterial = boxMaterial;

                    var go = new GameObject($"Aim{i}");
                    go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>().sharedMaterial = materials[i];
                    var view = go.AddComponent<AimIndicatorView>();
                    typeof(AimIndicatorView).GetField("_camera", Private).SetValue(view, camera);
                    CallAwake(view);
                    views.Add(view);
                    var origin = new Vector3(-1f, y, 0f);
                    var end = new Vector3(6.5f, y, 0f);
                    var aim = new Airerage.Core.Wire.WireAim(System.Numerics.Vector3.UnitX, false, default);
                    var preview = new Airerage.Core.Wire.WireShotPreview(aim, Airerage.Core.Wire.WireShotResult.OutOfRange, end.ToNumerics());
                    var wire = new Airerage.Core.Wire.WireState();
                    view.Render(origin, wire, preview, 7.5f, false, true, new Vector3(9.5f, y, 0f));
                }
                RenderCamera(camera, new Vector2Int(1200, 700), $"{OutputFolder}/AimOcclusion.png");
            });
            foreach (AimIndicatorView view in views)
            {
                Object.DestroyImmediate(view.gameObject);
            }
            Object.DestroyImmediate(boxMaterial);
        }

        /// <summary>
        /// 秋の森の動物の 3D モデル（docs/16 6.33）を、作ったときの姿勢と動きの途中の姿勢で撮る（プレハブも作り直す）。環境変数 AIRERAGE_SNAPSHOT_SET が
        /// stage なら、作ってある秋の森のシーンの中で、出番の始まりから終わりまでを並べて撮る。
        /// </summary>
        public static void CaptureAnimals()
        {
            Directory.CreateDirectory(OutputFolder);
            if (Environment.GetEnvironmentVariable("AIRERAGE_SNAPSHOT_SET") != "stage")
            {
                Characters.AnimalModelBuilder.Build();
            }
            OpenStage("Stage_Forest");
            if (Environment.GetEnvironmentVariable("AIRERAGE_SNAPSHOT_SET") == "stage")
            {
                WithCamera(CaptureAnimalsOnStage);
                return;
            }
            WithCamera(camera =>
            {
                camera.fieldOfView = 20f;
                var center = new Vector3(0f, 24f, 0f);
                foreach ((string name, Vector3 at, float scale, float distance) in new[]
                {
                    ("Deer", new Vector3(-0.1f, 0.85f, 0f), 1.85f, 10.5f), ("Otter", new Vector3(-0.15f, 0.14f, 0f), 1.75f, 6.4f),
                    ("Heron", new Vector3(0.05f, 0f, 0f), 2.25f, 12f), ("Nut", Vector3.zero, 8.6f, 1.8f),
                })
                {
                    GameObject go = Characters.AnimalModelBuilder.Place(name, null, center, scale);
                    Vector3 look = center + at * scale;
                    foreach ((string view, Vector3 from) in new[]
                    {
                        ("Side", new Vector3(0f, 0.12f, -1f)), ("Front", new Vector3(0.75f, 0.16f, -0.66f)), ("Back", new Vector3(-0.72f, 0.3f, -0.7f)),
                    })
                    {
                        camera.transform.position = look + from.normalized * distance;
                        camera.transform.LookAt(look);
                        RenderCamera(camera, new Vector2Int(1100, 760), $"{OutputFolder}/Animal_{name}_{view}.png");
                    }
                    Object.DestroyImmediate(go);
                }
            });
        }

        // 出番の間を、同じ間隔で並べて撮る（カメラは動物を追う）。環境変数 AIRERAGE_SNAPSHOT_ANIMAL=Otter なら、その動物だけ。
        private static void CaptureAnimalsOnStage(Camera camera)
        {
            camera.fieldOfView = 24f;
            string only = System.Environment.GetEnvironmentVariable("AIRERAGE_SNAPSHOT_ANIMAL");
            foreach (AnimalViewBase view in Object.FindObjectsByType<AnimalViewBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!string.IsNullOrEmpty(only) && !view.GetType().Name.StartsWith(only))
                {
                    continue;
                }
                view.gameObject.SetActive(true);
                if (!view.PreviewAtEvent())
                {
                    Debug.LogError($"出番が見つからない: {view.name}");
                    continue;
                }
                foreach (SkinnedMeshRenderer skin in view.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    // エディタでは 1 フレームに何枚も撮るので、撮るたびに骨の位置から形を計算し直す。
                    skin.forceMatrixRecalculationPerRender = true;
                }
                int start = view.ForcedTick - 400;
                for (int i = 0, shot = 0; i < 2400 && shot < 60; i += 6)
                {
                    view.PreviewAt(start + i);
                    Transform body = view.Body;
                    if (body == null || !body.gameObject.activeInHierarchy)
                    {
                        continue;
                    }
                    camera.transform.position = new Vector3(body.position.x, body.position.y + 0.6f, Mathf.Min(body.position.z, 2f) - (view is OtterView ? 9f : 15f));
                    camera.transform.LookAt(body.position);
                    RenderCamera(camera, new Vector2Int(720, 480), $"{OutputFolder}/AnimalStage_{view.name}_{shot++:00}.png");
                }
            }
        }

        /// <summary>
        /// JUGGERNAUT が技で使う物（docs/13 3.42）のプレハブを作り直して、ステージに置いて撮る: 砲弾 2 つ、地雷（飛んでいる形と、地面・壁に張り付いた形）、
        /// 戦車を吊ったヘリコプター（止まっている・加速・減速・左向き・ほかの色・試合の大きさ）。Logs/Snapshots/Arms_*.png。
        /// </summary>
        public static void CaptureArms()
        {
            Directory.CreateDirectory(OutputFolder);
            Characters.JuggernautArmsBuilder.Build();
            OpenStage("Stage_Athletic");
            var root = new GameObject("Arms");
            GameObject Put(string path, Vector3 at, int palette, Color owner)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), root.transform);
                go.transform.position = at;
                var block = new MaterialPropertyBlock();
                JuggernautColors.Fill(block, palette, owner);
                foreach (MeshRenderer part in go.GetComponentsInChildren<MeshRenderer>())
                {
                    part.SetPropertyBlock(block);
                }
                return go;
            }
            var cyan = new Color(0.25f, 0.75f, 1f);
            var orange = new Color(1f, 0.55f, 0.15f);
            var center = new Vector3(0f, 30f, 0f);
            Put(Characters.JuggernautArmsBuilder.ShellPath, center + new Vector3(-0.9f, 0.55f, 0f), 0, cyan).transform.rotation = Quaternion.Euler(40f, 0f, 0f);
            Put(Characters.JuggernautArmsBuilder.FlakPath, center + new Vector3(0.9f, 0.55f, 0f), 0, orange).transform.rotation = Quaternion.Euler(0f, 0f, 24f) * Quaternion.Euler(70f, 0f, 0f);
            Put(Characters.JuggernautArmsBuilder.MinePath, Vector3.zero, 0, cyan).GetComponent<LimpetMineView>().Render(center + new Vector3(-1.1f, -0.5f, 0f), new Vector3(0.3f, 1f, -0.22f), false);
            LimpetMineView ground = Put(Characters.JuggernautArmsBuilder.MinePath, Vector3.zero, 0, cyan).GetComponent<LimpetMineView>();
            LimpetMineView wall = Put(Characters.JuggernautArmsBuilder.MinePath, Vector3.zero, 2, orange).GetComponent<LimpetMineView>();
            ground.PreviewSet(center + new Vector3(0f, -0.5f, 0f), new Vector3(0f, 1f, -0.22f));
            wall.PreviewSet(center + new Vector3(1.1f, -0.5f, 0f), new Vector3(-1f, 0f, -0.22f));
            WithCamera(camera =>
            {
                void Shot(string name, Vector3 from, Vector3 at, float fov, int width, int height)
                {
                    camera.fieldOfView = fov;
                    camera.transform.position = from;
                    camera.transform.LookAt(at);
                    RenderCamera(camera, new Vector2Int(width, height), $"{OutputFolder}/Arms_{name}.png");
                }
                Shot("Shells", center + new Vector3(0f, 0.4f, -8f), center, 21f, 1600, 1000);
                Shot("Small", center + new Vector3(0f, 1.5f, -30f), center, 20f, 960, 540);
                Object.DestroyImmediate(root);

                root = new GameObject("Carrier");
                var tank = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Characters.JuggernautModelBuilder.PrefabPath), root.transform);
                tank.transform.position = center;
                Transform pose = tank.transform.Find("Pose");
                var tankView = tank.GetComponent<JuggernautModelView>();
                var carrier = Put(Characters.JuggernautArmsBuilder.HelicopterPath, Vector3.zero, 0, cyan).GetComponent<CarrierHelicopterView>();
                Vector3 top = center + new Vector3(0f, 1.2f, 0f);
                void Fly(float speed, float push, int facing, bool loaded, int palette, Color owner)
                {
                    tankView.SetOwnerColor(owner);
                    tankView.Paint(palette);
                    tank.SetActive(loaded);
                    pose.localRotation = Quaternion.Euler(0f, facing > 0 ? 13f : 167f, 0f);
                    carrier.Paint(palette, owner);
                    carrier.Load = pose;
                    carrier.Restart();
                    const float dt = 1f / 60f;
                    for (int i = 30; i >= 0; i--)
                    {
                        float t = i * dt;
                        carrier.Render(top - new Vector3(speed * t - 0.5f * push * t * t, 0f, 0f), facing, loaded, i == 30 ? 0f : dt);
                    }
                }
                Vector3 mid = center + new Vector3(0f, 2f, 0f);
                Fly(0f, 0f, 1, true, 0, cyan);
                Shot("HeliHover", mid + new Vector3(0f, 1f, -18f), mid, 26f, 1600, 1200);
                Shot("HeliAbove", mid + new Vector3(5f, 5f, -13f), mid, 32f, 1600, 1200);
                Shot("HeliGame", center + new Vector3(0f, 1.5f, -30f), center, 40f, 1920, 1080);
                Fly(20f, 50f, 1, true, 0, cyan);
                Shot("HeliSpeedUp", mid + new Vector3(0f, 1f, -18f), mid, 26f, 1200, 900);
                Fly(14f, -60f, -1, true, 3, orange);
                Shot("HeliBrakeLeft", mid + new Vector3(0f, 1f, -18f), mid, 26f, 1200, 900);
                Fly(16f, 0f, 1, false, 0, new Color(1f, 0.3f, 0.35f));
                Shot("HeliEmpty", mid + new Vector3(0f, 1f, -18f), mid, 26f, 1200, 900);
            });
            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// JUGGERNAUT の戦車のモデル（docs/13 3.37）を作り直して、明るい・暗いステージに置いて撮る: 横・斜め前・斜め後ろ・ハッチを開けた上から・
        /// 履帯を 1 枚分ずつ進めた足回り・砲を上げて砲塔を回した姿・ほかの色とプレイヤーの色。Logs/Snapshots/Tank_*.png。
        /// </summary>
        public static void CaptureTank()
        {
            Directory.CreateDirectory(OutputFolder);
            GameObject prefab = Characters.JuggernautModelBuilder.Build();
            foreach (string scene in new[] { "Stage_Athletic", "Stage_CityNight" })
            {
                OpenStage(scene);
                bool main = scene == "Stage_Athletic";
                var tank = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                tank.transform.position = main ? new Vector3(0f, 30f, 0f) : new Vector3(0f, 24f, 0f);
                var view = tank.GetComponent<JuggernautModelView>();
                view.Paint(0);
                Transform pose = tank.transform.Find("Pose");
                Dictionary<string, Transform> parts = pose.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                Vector3 center = tank.transform.position;
                WithCamera(camera =>
                {
                    void Shot(string name, float yaw, Vector3 from, Vector3 at, float fov, int width = 1000, int height = 800)
                    {
                        pose.localRotation = Quaternion.Euler(0f, yaw, 0f);
                        camera.fieldOfView = fov;
                        camera.transform.position = center + from;
                        camera.transform.LookAt(center + at);
                        RenderCamera(camera, new Vector2Int(width, height), $"{OutputFolder}/Tank_{(main ? "Day" : "Night")}_{name}.png");
                    }
                    Shot("Side", 13f, new Vector3(0f, 0.6f, -12f), new Vector3(0.2f, 0f, 0f), 16f);
                    Shot("Front", 40f, new Vector3(1.5f, 2.2f, -9f), new Vector3(0.2f, 0f, 0f), 20f);
                    if (!main)
                    {
                        return;
                    }
                    Shot("Left", 167f, new Vector3(0f, 0.6f, -12f), new Vector3(-0.2f, 0f, 0f), 16f);
                    Shot("Rear", 215f, new Vector3(1.5f, 2.6f, -9f), Vector3.zero, 20f);
                    for (int i = 0; i < 3; i++)
                    {
                        var block = new MaterialPropertyBlock();
                        parts["Gear_R"].GetComponent<Renderer>().GetPropertyBlock(block);
                        block.SetFloat("_Roll", i * 0.03f);
                        parts["Gear_R"].GetComponent<Renderer>().SetPropertyBlock(block);
                        Shot("Roll" + i, 0f, new Vector3(0f, -0.4f, -6f), new Vector3(0f, -0.55f, 0f), 17f, 1200, 640);
                    }
                    parts["Turret"].localRotation = Quaternion.Euler(0f, 30f, 0f);
                    parts["Gun"].localRotation = Quaternion.Euler(0f, 0f, 45f);
                    parts["Hatch"].localRotation = Quaternion.Euler(0f, 0f, 108f);
                    parts["Cabin"].gameObject.SetActive(true);
                    Shot("Open", 13f, new Vector3(1f, 5f, -8f), new Vector3(0f, 0.3f, 0f), 20f);
                    parts["Turret"].localRotation = parts["Gun"].localRotation = parts["Hatch"].localRotation = Quaternion.identity;
                    parts["Cabin"].gameObject.SetActive(false);
                    for (int palette = 1; palette < CharacterPalettes.Count; palette++)
                    {
                        view.SetOwnerColor(Color.HSVToRGB(palette / 6f, 0.75f, 1f));
                        view.Paint(palette);
                        Shot("Palette" + palette, 25f, new Vector3(1f, 1.4f, -9.5f), new Vector3(0.2f, 0f, 0f), 18f, 700, 560);
                    }
                    // 試合の画面の大きさ（カメラの距離 30 m）。
                    view.SetOwnerColor(new Color(0.25f, 0.75f, 1f));
                    view.Paint(0);
                    Shot("Game", 13f, new Vector3(0f, 1.5f, -30f), Vector3.zero, 40f, 1920, 1080);
                });
                Object.DestroyImmediate(tank);
            }
        }

        // コインの見本（1 枚・3 枚・赤・虹色）を、火口（赤い光）と雪原（明るい光）に並べて撮る（光で色が変わらないか。2026-10-21）。
        private static void CaptureCoins()
        {
            foreach (string scene in new[] { "Stage_Volcano", "Stage_SnowSea" })
            {
                OpenStage(scene);
                EditorSceneManager.OpenScene(FlowSceneBuilder.TrainingScenePath, OpenSceneMode.Additive);
                var view = Object.FindFirstObjectByType<CoinView>(FindObjectsInactive.Include);
                string[] templates = { "CoinSingle", "CoinTriple", "CoinRed", "CoinRainbow" };
                for (int i = 0; i < templates.Length; i++)
                {
                    GameObject copy = Object.Instantiate(view.transform.Find(templates[i]).gameObject);
                    copy.SetActive(true);
                    copy.transform.position = new Vector3(-4.5f + i * 3f, 8f, 0f);
                    copy.transform.localScale = Vector3.one * 1.6f;
                }
                WithCamera(camera =>
                {
                    camera.fieldOfView = 30f;
                    camera.transform.position = new Vector3(0f, 8f, -16f);
                    RenderCamera(camera, new Vector2Int(1200, 600), $"{OutputFolder}/Coins_{scene}.png");
                });
            }
        }

        private static void CaptureCostumes()
        {
            EditorSceneManager.OpenScene(SandboxCombatSceneBuilder.ScenePath, OpenSceneMode.Single);
            CostumeView costume = Object.FindObjectsByType<CostumeView>(FindObjectsSortMode.None).First(c => c.name == "Character");
            CallAwake(costume);
            // 箱は実行中に体の大きさ（MovementTuning の初期値）へ伸ばすので、撮る前に同じにする。
            System.Numerics.Vector3 half = new Airerage.Core.Movement.MovementTuning().HalfExtents;
            costume.transform.localScale = new Vector3(half.X * 2f, half.Y * 2f, half.Z * 2f);
            costume.transform.position += Vector3.up * (half.Y * 2f - 1f) * 0.5f;
            WithCamera(camera =>
            {
                Vector3 body = costume.transform.position + Vector3.up * 0.2f;
                foreach (CharacterCostume look in Enum.GetValues(typeof(CharacterCostume)))
                {
                    // 体の大きさはキャラクターごと（JUGGERNAUT は戦車の大きさ）。ゲームの中では CharacterView が伸ばす。
                    System.Numerics.Vector3 size = (look == CharacterCostume.Juggernaut ? Airerage.Core.Simulation.CharacterPresets.Juggernaut().Movement : new Airerage.Core.Movement.MovementTuning()).HalfExtents;
                    costume.transform.localScale = new Vector3(size.X * 2f, size.Y * 2f, size.Z * 2f);
                    costume.Show(look, force: true);
                    camera.fieldOfView = 30f;
                    camera.transform.position = body + new Vector3(0f, 0.4f, -6f);
                    camera.transform.LookAt(body);
                    RenderCamera(camera, new Vector2Int(800, 800), $"{OutputFolder}/Costume_{look}_Front.png");
                    camera.transform.position = body + new Vector3(4f, 2f, -4.5f);
                    camera.transform.LookAt(body);
                    RenderCamera(camera, new Vector2Int(800, 800), $"{OutputFolder}/Costume_{look}_Angle.png");
                }
            });
        }

        private static void CaptureQuitDialog()
        {
            MenuScreens screens = OpenMenu();
            ShowOnly(screens, screens.transform.Find("Title"));
            screens.QuitDialog.gameObject.SetActive(true);
            CallAwake(screens.QuitDialog);
            CaptureAll(screens, "QuitDialog");
        }

        private static void CaptureWarnings()
        {
            OpenStage("Stage_Volcano");
            StageZoneView lava = WarningView("LavaFlowWest");
            lava.Warning.Show(new[] { new Rect(-26f, -20f, 6f, 33f) }, new[] { new Vector2(-23f, -3.5f) }, 1f);
            foreach (string name in new[] { "GeyserHighWest", "GeyserLowWest" })
            {
                StageZoneView geyser = WarningView(name);
                Vector3 center = geyser.transform.position;
                geyser.Warning.Show(new[] { new Rect(center.x - 2.5f, center.y - 2.5f, 5f, 5f) }, new[] { new Vector2(center.x, center.y) }, 1f);
            }
            WithCamera(camera =>
            {
                camera.fieldOfView = 40f;
                camera.transform.position = new Vector3(-26f, 2f, -42f);
                RenderCamera(camera, new Vector2Int(1600, 900), $"{OutputFolder}/Warning_Volcano.png");
            });

            OpenStage("Stage_SnowSea");
            StageZoneView blizzard = Object.FindObjectsByType<StageZoneView>(FindObjectsSortMode.None)
                .First(v => v.GetComponent<Airerage.Runtime.Simulation.StageZoneAuthoring>().Kind == Airerage.Core.Simulation.StageZoneKind.Blizzard);
            CallAwake(blizzard);
            IReadOnlyList<Rect> areas = blizzard.ExposedAreas;
            var icons = (List<Vector2>)typeof(StageZoneView).GetField("_exposedIcons", Private).GetValue(blizzard);
            blizzard.Warning.Show(areas, icons, 1f);
            WithCamera(camera =>
            {
                camera.fieldOfView = 50f;
                camera.transform.position = new Vector3(0f, 14f, -78f);
                RenderCamera(camera, new Vector2Int(1600, 900), $"{OutputFolder}/Warning_SnowSea_Blizzard.png");
                camera.fieldOfView = 40f;
                camera.transform.position = new Vector3(-30f, 2f, -32f);
                RenderCamera(camera, new Vector2Int(1600, 900), $"{OutputFolder}/Warning_SnowSea_Cave.png");
            });
            blizzard.Warning.Hide();
            StageZoneView icicles = WarningView("Icicles");
            icicles.Warning.Show(new[] { new Rect(-37f, -3f, 1.6f, 5f) }, new[] { new Vector2(-36.2f, -0.5f) }, 1f);
            WithCamera(camera =>
            {
                camera.fieldOfView = 40f;
                camera.transform.position = new Vector3(-34f, 0f, -24f);
                RenderCamera(camera, new Vector2Int(1600, 900), $"{OutputFolder}/Warning_SnowSea_Icicles.png");
            });
        }

        /// <summary>ストックホルダー（docs/25）のプレハブを作り直し、昼と夜のステージの光の中で撮る（前・斜め・裏・色違い・門）。</summary>
        public static void CaptureStockHolder()
        {
            Directory.CreateDirectory(OutputFolder);
            GameObject prefab = Characters.StockHolderBuilder.Build();
            foreach (string scene in new[] { "Stage_Athletic", "Stage_CityNight" })
            {
                OpenStage(scene);
                string time = scene == "Stage_Athletic" ? "Day" : "Night";
                var holder = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Vector3 center = scene == "Stage_Athletic" ? new Vector3(0f, 30f, 0f) : new Vector3(0f, 46f, 0f);
                // 10 倍に拡大して撮る（近くを撮ると、ステージ用のカメラの設定で欠けるため）。正面をカメラ（−Z の側）へ向ける。
                holder.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, 180f, 0f));
                holder.transform.localScale = Vector3.one * 10f;
                var view = holder.GetComponent<StockHolderView>();
                WithCamera(camera =>
                {
                    camera.fieldOfView = 20f;
                    void Shot(string name, Vector3 from, float distance = 3f)
                    {
                        camera.transform.position = center + from.normalized * distance;
                        camera.transform.LookAt(center);
                        RenderCamera(camera, new Vector2Int(900, 900), $"{OutputFolder}/StockHolder_{time}_{name}.png");
                    }
                    var quarter = new Vector3(-0.62f, 0.34f, -1f);
                    Shot("Front", Vector3.back);
                    Shot("Quarter", quarter);
                    Shot("Back", new Vector3(0.7f, 0.35f, 1f));
                    Shot("Far", quarter, 9f);
                    view.GateOpen = 1f;
                    view.Resonance = new Color(0.96f, 0.22f, 0.12f);
                    Shot("RedOpen", quarter);
                    view.GateOpen = 0f;
                    view.Resonance = new Color(0.94f, 0.78f, 0.12f);
                    Shot("Yellow", quarter);
                });
            }
        }

        // 人型のモデルの確認用の姿勢（人の筋肉の値。HumanTrait.MuscleName の名前と −1〜1。ももは − が前）。
        private static readonly (string Name, (string Muscle, float Value)[] Values)[] HumanoidPoses =
        {
            ("Run", new[]
            {
                ("Spine Front-Back", 0.12f), ("Left Upper Leg Front-Back", -0.35f), ("Left Lower Leg Stretch", -0.25f), ("Right Upper Leg Front-Back", 0.95f),
                ("Right Lower Leg Stretch", -0.1f), ("Left Arm Down-Up", -0.55f), ("Right Arm Down-Up", -0.55f), ("Left Arm Front-Back", -0.55f),
                ("Right Arm Front-Back", 0.55f), ("Left Forearm Stretch", -0.1f), ("Right Forearm Stretch", -0.1f),
            }),
            ("Crouch", new[]
            {
                ("Spine Front-Back", 0.25f), ("Left Upper Leg Front-Back", -0.7f), ("Right Upper Leg Front-Back", -0.7f), ("Left Lower Leg Stretch", -0.7f),
                ("Right Lower Leg Stretch", -0.7f), ("Left Arm Down-Up", -0.4f), ("Right Arm Down-Up", -0.4f),
            }),
            ("ArmsUp", new[]
            {
                ("Left Arm Down-Up", 0.95f), ("Right Arm Down-Up", 0.95f), ("Left Shoulder Down-Up", 0.7f), ("Right Shoulder Down-Up", 0.7f),
                ("Left Forearm Stretch", 0.75f), ("Right Forearm Stretch", 0.75f),
            }),
            // 視線（目の骨）。凹んだ虹彩だけが動き、まぶたと角膜は動かない。
            ("Look", new[] { ("Left Eye In-Out", 0.9f), ("Right Eye In-Out", -0.9f) }),
        };

        /// <summary>STORM RUNNER のモデル（docs/26）のプレハブを作り直して撮る。</summary>
        public static void CaptureStormRunner()
        {
            CaptureHumanoid(Characters.StormRunnerModelBuilder.Build(), 0.84f, 1.42f);
        }

        /// <summary>SPACE TRAVELER のモデル（docs/30）のプレハブを作り直して撮る。</summary>
        public static void CaptureSpaceTraveler()
        {
            CaptureHumanoid(Characters.SpaceTravelerModelBuilder.Build(), 0.89f, 1.52f);
        }

        /// <summary>人型のモデルを、昼と夜のステージの光の中で撮る（4 方向・顔・人の筋肉の値で付けた姿勢・試合の距離）。middle と face は、体の真ん中と顔の高さ（m）。</summary>
        private static void CaptureHumanoid(GameObject prefab, float middle, float face)
        {
            Directory.CreateDirectory(OutputFolder);
            foreach (string scene in new[] { "Stage_Athletic", "Stage_CityNight" })
            {
                OpenStage(scene);
                string time = scene == "Stage_Athletic" ? "Day" : "Night";
                // 撃破の線の内側（線の上では、膜が体に重なって写る）。
                Vector3 feet = scene == "Stage_Athletic" ? new Vector3(0f, 30f, 0f) : new Vector3(0f, 40f, 0f);
                // 正面をカメラ（−Z の側）へ向ける。
                GameObject Place()
                {
                    var made = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    made.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, 180f, 0f));
                    Express(made, "Mouth_Smile"); // 立ち絵の表情
                    return made;
                }
                // 一度描いた皮は同じフレームの中では作り直されないので、表情を変えるときはモデルを新しく置く。
                static void Express(GameObject target, params string[] shapes)
                {
                    foreach (SkinnedMeshRenderer part in target.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        for (int i = 0; i < part.sharedMesh.blendShapeCount; i++)
                        {
                            part.SetBlendShapeWeight(i, System.Array.IndexOf(shapes, part.sharedMesh.GetBlendShapeName(i)) >= 0 ? 100f : 0f);
                        }
                    }
                }
                WithCamera(camera =>
                {
                    camera.nearClipPlane = 0.05f;
                    camera.fieldOfView = 26f;
                    void Shot(string name, Vector3 from, float height, float distance, Vector2Int size)
                    {
                        Vector3 center = feet + Vector3.up * height;
                        camera.transform.position = center + from.normalized * distance;
                        camera.transform.LookAt(center);
                        RenderCamera(camera, size, $"{OutputFolder}/{prefab.name}_{time}_{name}.png");
                    }
                    var tall = new Vector2Int(800, 1200);
                    var quarter = new Vector3(-0.7f, 0.05f, -1f);
                    GameObject model = Place();
                    Shot("Front", Vector3.back, middle, 4f, tall);
                    Shot("Quarter", quarter, middle, 4f, tall);
                    Shot("Side", Vector3.right, middle, 4f, tall);
                    Shot("Back", Vector3.forward, middle, 4f, tall);
                    Shot("Face", Vector3.back, face, 1.1f, new Vector2Int(900, 900));
                    Shot("FaceQuarter", quarter, face, 1.1f, new Vector2Int(900, 900));
                    Shot("FaceSide", Vector3.right, face, 1.1f, new Vector2Int(900, 900));
                    foreach ((string name, string[] shapes) in new[]
                    {
                        ("Joy", new[] { "EyeJoy_L", "EyeJoy_R", "Mouth_Joy" }), ("Angry", new[] { "EyeAngry", "BrowAngry", "Mouth_Angry" }),
                        ("Sad", new[] { "EyeSad", "BrowSad", "Mouth_Sad" }), ("Talk", new[] { "Mouth_A" }),
                    })
                    {
                        Object.DestroyImmediate(model);
                        model = Place();
                        Express(model, shapes);
                        Shot(name, Vector3.back, face, 1.1f, new Vector2Int(900, 900));
                    }
                    camera.fieldOfView = 50f;
                    Shot("Match", Vector3.back, middle, 22f, new Vector2Int(1600, 900));
                    camera.fieldOfView = 26f;
                    Object.DestroyImmediate(model);
                    foreach ((string name, (string Muscle, float Value)[] values) in HumanoidPoses)
                    {
                        model = Place();
                        // 体の位置は世界の座標で読み、本人からの相対で書くので、原点で姿勢を作ってから置く。
                        model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        var handler = new HumanPoseHandler(model.GetComponent<Animator>().avatar, model.transform);
                        var pose = new HumanPose();
                        handler.GetHumanPose(ref pose);
                        for (int i = 0; i < HumanTrait.MuscleCount; i++)
                        {
                            if (HumanTrait.MuscleName[i].EndsWith("Stretched", StringComparison.Ordinal))
                            {
                                pose.muscles[i] = 0.3f; // 指（基準の姿勢ではまっすぐ伸びている）をゆるく曲げる
                            }
                        }
                        foreach ((string muscle, float value) in values)
                        {
                            int index = Array.IndexOf(HumanTrait.MuscleName, muscle);
                            if (index < 0)
                            {
                                throw new InvalidOperationException($"人の筋肉の名前が違う: {muscle}");
                            }
                            pose.muscles[index] = value;
                        }
                        handler.SetHumanPose(ref pose);
                        handler.Dispose();
                        model.GetComponent<HelperBoneFollow>().Apply();
                        model.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, 180f, 0f));
                        if (name == "Look")
                        {
                            Shot(name, Vector3.back, face, 1.1f, new Vector2Int(900, 900));
                        }
                        else
                        {
                            Shot(name, quarter, name == "ArmsUp" ? 1f : middle, 4f, tall);
                        }
                        Shot(name + "Side", Vector3.right, middle, 4f, tall);
                        Object.DestroyImmediate(model);
                    }
                });
            }
        }

        /// <summary>
        /// キャラクター選択の大きな 3D モデル（docs/15 6.78）: 一覧の STORM RUNNER にカーソルを合わせて seconds 秒たった画面と、決めてからの画面を写す。
        /// </summary>
        public static void CaptureSelectModel()
        {
            Directory.CreateDirectory(OutputFolder);
            MenuScreens screens = OpenMenu();
            CharacterSelectScreen select = PrepareSelect(screens);
            select.SetAccent(MenuAccents.Training);
            Type slotType = typeof(CharacterSelectScreen).GetNestedType("Slot", BindingFlags.NonPublic);
            void Show(string character, int palette, bool ready)
            {
                int index = 0;
                while (select.CharacterAt(index).DisplayName != character)
                {
                    index++;
                }
                select.ShowSingle(index);
                var slots = (Array)typeof(CharacterSelectScreen).GetField("_slots", Private).GetValue(select);
                slotType.GetField("Ready").SetValue(slots.GetValue(0), ready);
                slotType.GetField("Palette").SetValue(slots.GetValue(0), palette);
                typeof(CharacterSelectScreen).GetMethod("Refresh", Private).Invoke(select, null);
            }
            void Shot(string name) => Capture(screens.GetComponent<Canvas>(), new Vector2Int(1920, 1080), $"{OutputFolder}/SelectModel_{name}.png");
            void Run(float seconds)
            {
                for (float t = 0f; t < seconds; t += 1f / 30f)
                {
                    select.ModelStage.Advance(1f / 30f);
                }
            }
            Show("STORM RUNNER", 0, false);
            foreach ((string name, float seconds) in new[] { ("Hover1", 1.4f), ("Hover2", 14f), ("Hover3", 13.6f) })
            {
                Run(seconds);
                Shot(name);
            }
            Show("STORM RUNNER", 0, true);
            foreach ((string name, float seconds) in new[] { ("Decide1", 0.2f), ("Decide2", 0.45f), ("Decide3", 0.35f), ("Decide4", 1.2f) })
            {
                Run(seconds);
                Shot(name);
            }
            Show("STORM RUNNER", 5, false);
            Run(0.5f);
            Shot("Color");
            Show("JUGGERNAUT", 0, false);
            Run(0.5f);
            Shot("Juggernaut");
            Show("THIEF", 0, false);
            Shot("NoModel");
        }

        /// <summary>
        /// 動きの 1 コマを、舞台のカメラで写す（HeroPose_*.png）。AIRERAGE_HERO_POSES に「名前:コマ:向き」をコンマで並べる。
        /// 拡大するときは「:写す高さ（m）:足もとの高さ（割合）:右へ寄せる長さ（m）」を続ける。
        /// </summary>
        public static void CaptureHeroPoses()
        {
            Directory.CreateDirectory(OutputFolder);
            MenuScreens screens = OpenMenu();
            CharacterSelectScreen select = PrepareSelect(screens);
            select.SetAccent(MenuAccents.Training);
            int index = 0;
            while (select.CharacterAt(index).DisplayName != "STORM RUNNER")
            {
                index++;
            }
            select.ShowSingle(index);
            SelectModelStage stage = select.ModelStage;
            foreach (string pose in (Environment.GetEnvironmentVariable("AIRERAGE_HERO_POSES") ?? "run:6:40,run:20:40,guard:12:50,aim:8:40,hang:8:40,cast:24:50,item:10:50,decided:60:90,idle:0:60,idle:0:-50,rest3:200:50,rest2:260:50").Split(','))
            {
                string[] part = pose.Split(':');
                float Part(int at, float otherwise) => part.Length > at ? float.Parse(part[at], System.Globalization.CultureInfo.InvariantCulture) : otherwise;
                stage.Hide();
                stage.Pose(select.CharacterAt(index), 0, new MenuPose(part[0], Part(2, 0f), Part(3, 2.4f), Part(4, 0.1f), Part(5, 0f)));
                for (int i = 0; i <= int.Parse(part[1], System.Globalization.CultureInfo.InvariantCulture); i++)
                {
                    stage.Advance(1f / 60f);
                }
                RenderStage(stage);
                SaveTexture(stage.Texture, $"{OutputFolder}/HeroPose_{part[0]}_{part[1]}_{part[2]}{(part.Length > 3 ? "_" + part[3] : string.Empty)}.png");
            }
        }

        // 舞台のモデルを今すぐ写す。続けて写すときは、体の網の骨を写すたびに計算し直さないと、前の姿勢の体に今の小物が付く（実行中のカメラでは起きない）。
        private static void RenderStage(SelectModelStage stage)
        {
            Transform shown = stage.ShowsLook ? stage.Look.transform : stage.Current.transform;
            foreach (SkinnedMeshRenderer skin in shown.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.forceMatrixRecalculationPerRender = true;
            }
            stage.RenderNow();
        }

        // 描き先の絵を、灰色の地に重ねて PNG に保存する。
        private static void SaveTexture(RenderTexture source, string path)
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = source;
            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0);
            texture.Apply();
            RenderTexture.active = before;
            Color[] pixels = texture.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                // 舞台の絵は、不透明度を掛け済み。
                Color c = pixels[i];
                pixels[i] = new Color(c.r + 0.6f * (1f - c.a), c.g + 0.64f * (1f - c.a), c.b + 0.7f * (1f - c.a), 1f);
            }
            texture.SetPixels(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        /// <summary>STORM RUNNER の 20 色（全身と顔）を、試合用のプレハブで写す。</summary>
        public static void CaptureStormRunnerColors()
        {
            Directory.CreateDirectory(OutputFolder);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Characters.StormRunnerModelBuilder.MatchPrefabPath);
            OpenStage("Stage_Athletic");
            var center = new Vector3(0f, 30f, 0f);
            CharacterConfigAsset character = AssetDatabase.LoadAssetAtPath<CharacterConfigAsset>("Assets/_Project/Data/Characters/StormRunner.asset");
            WithCamera(camera =>
            {
                camera.nearClipPlane = 0.05f;
                camera.fieldOfView = 26f;
                for (int palette = 0; palette < CharacterPalettes.Count; palette++)
                {
                    GameObject made = Object.Instantiate(prefab, center, Quaternion.identity);
                    var view = made.GetComponent<HumanoidModelView>();
                    view.Paint(palette);
                    var state = new Airerage.Core.Simulation.CharacterState { Facing = 1, Grounded = true };
                    view.Render(state, character.Config.Combat, character.Config.Skills, 0f, Color.clear);
                    view.Model.localRotation = Quaternion.Euler(0f, 158f, 0f);
                    float feet = view.Model.position.y;
                    float tall = view.Model.lossyScale.y;
                    foreach ((string name, float height, float distance, Vector2Int size) in new[]
                    {
                        ("Body", 0.82f, 4.1f, new Vector2Int(420, 840)), ("Face", 1.40f, 1.0f, new Vector2Int(420, 420)), ("Ankle", 0.13f, 0.75f, new Vector2Int(420, 420)),
                    })
                    {
                        Vector3 at = new Vector3(center.x, feet + height * tall, center.z);
                        camera.transform.position = at + (name == "Ankle" ? new Vector3(0.85f, 0.1f, -0.52f) : Vector3.back) * distance * tall;
                        camera.transform.LookAt(at);
                        RenderCamera(camera, size, $"{OutputFolder}/SR_Color_{palette:00}_{name}.png");
                    }
                    Object.DestroyImmediate(made);
                }
            });
        }

        private static void OpenStage(string scene)
        {
            string[] found = AssetDatabase.FindAssets($"{scene} t:Scene");
            if (found.Length == 0)
            {
                throw new InvalidOperationException($"ステージのシーンがない: {scene}");
            }
            EditorSceneManager.OpenScene(AssetDatabase.GUIDToAssetPath(found[0]), OpenSceneMode.Single);
        }

        // 名前が name のギミックの見た目を起動して返す（予告の表示を作る）。
        private static StageZoneView WarningView(string name)
        {
            GameObject go = GameObject.Find(name);
            if (go == null)
            {
                throw new InvalidOperationException($"ギミックがない: {name}");
            }
            var view = go.GetComponent<StageZoneView>();
            CallAwake(view);
            if (view.Warning == null)
            {
                throw new InvalidOperationException($"{name} に予告の表示がない");
            }
            return view;
        }

        // 実行中にだけ呼ばれる起動の処理を呼ぶ（エディタで撮るため）。
        private static void CallAwake(MonoBehaviour behaviour)
        {
            behaviour.GetType().GetMethod("Awake", Private).Invoke(behaviour, null);
        }

        // 撮る間だけカメラを置く。
        private static void WithCamera(Action<Camera> render)
        {
            var go = new GameObject("SnapshotCamera");
            Camera camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.farClipPlane = 1000f;
            try
            {
                render(camera);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ステージの見どころ（ステージのシーンの名前と、撮る所の中心）。
        private static readonly (string Scene, string Name, Vector2 Center)[] StageDetails =
        {
            ("Stage_CityDay", "Hollow", new Vector2(0f, -6f)),
            ("Stage_CityNight", "Bumpers", new Vector2(-40f, 8f)),
            ("Stage_Volcano", "GeyserWest", new Vector2(-36f, 4f)),
            ("Stage_SnowSea", "Cave", new Vector2(-34f, 0f)),
            ("Stage_SnowSea", "Ship", new Vector2(40f, 2f)),
            ("Stage_SpaceStation", "ShipWest", new Vector2(-29f, 26f)),
            ("Stage_SpaceStation", "RescueGate", new Vector2(-30f, -14f)),
        };

        /// <summary>
        /// ステージの見どころを近くから撮る（ユーザーの要望、2026-10-19 の変更の確認）。効いている間・予告の間だけ出す見た目
        /// （間欠泉の噴き出し、溶岩流の柱、吹雪の幕など）も出して撮る。
        /// </summary>
        public static void CaptureStageDetails()
        {
            Directory.CreateDirectory(OutputFolder);
            foreach (var detail in StageDetails)
            {
                string[] found = AssetDatabase.FindAssets($"{detail.Scene} t:Scene");
                if (found.Length == 0)
                {
                    throw new InvalidOperationException($"ステージのシーンがない: {detail.Scene}");
                }
                EditorSceneManager.OpenScene(AssetDatabase.GUIDToAssetPath(found[0]), OpenSceneMode.Single);
                GameObject gimmicks = GameObject.Find("Gimmicks");
                if (gimmicks != null)
                {
                    foreach (Transform child in gimmicks.GetComponentsInChildren<Transform>(true))
                    {
                        if (child.name != "Warning" && child.name != "Storm")
                        {
                            child.gameObject.SetActive(true);
                        }
                    }
                }
                var go = new GameObject("SnapshotCamera");
                Camera camera = go.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.Skybox;
                camera.farClipPlane = 1000f;
                try
                {
                    camera.fieldOfView = 40f;
                    go.transform.position = new Vector3(detail.Center.x, detail.Center.y, -30f);
                    RenderCamera(camera, new Vector2Int(1600, 900), $"{OutputFolder}/Detail_{detail.Scene}_{detail.Name}.png");
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        }

        /// <summary>
        /// 結果の画面の項目（docs/15 T6-8）。ステージとローカル対戦の試合のシーンを開き、項目を出して撮る（順位の表は IMGUI なので写らない）。
        /// ネットワーク対戦のホストでない人の例（REMATCH と CHARACTER SELECT は押せず、ホストを待つ）。
        /// </summary>
        public static void CaptureResults()
        {
            // ネットワーク対戦の結果の画面（3 つ目は BACK ROOM、右上に EXIT。EXIT の印は実行中にコードで描くので、ここで付ける）。
            EditorSceneManager.OpenScene(StageScenePath, OpenSceneMode.Single);
            EditorSceneManager.OpenScene(FlowSceneBuilder.OnlineMatchScenePath, OpenSceneMode.Additive);
            var results = Object.FindFirstObjectByType<ResultsMenu>(FindObjectsInactive.Include);
            Transform panel = results.transform.Find("Panel");
            panel.gameObject.SetActive(true);
            results.Rematch.SetAvailable(false);
            results.CharacterSelect.SetAvailable(false);
            results.BackRoom.SetLabel("BACK ROOM");
            Texture2D exitIcon = GuideIcons.Exit(96, Color.white);
            results.Exit.gameObject.SetActive(true);
            results.Exit.GetComponentInChildren<RawImage>(true).texture = exitIcon;
            panel.Find("Note").GetComponent<Text>().text = "EVERYONE ELSE LEFT. CHOOSE BACK ROOM TO WAIT FOR PLAYERS";
            Directory.CreateDirectory(OutputFolder);
            foreach (Vector2Int size in Sizes)
            {
                string path = $"{OutputFolder}/Results_{size.x}x{size.y}.png";
                Capture(results.GetComponent<Canvas>(), size, path);
                Debug.Log($"[UiSnapshot] {path}");
            }
            Object.DestroyImmediate(exitIcon);
        }

        private static void RenderCamera(Camera camera, Vector2Int size, string path)
        {
            var texture = new RenderTexture(size.x, size.y, 24);
            try
            {
                camera.targetTexture = texture;
                camera.Render();
                RenderTexture.active = texture;
                var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                Object.DestroyImmediate(image);
                Debug.Log($"[UiSnapshot] {path}");
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                Object.DestroyImmediate(texture);
            }
        }

        /// <summary>ネットワーク対戦の接続の画面と待機所（待機所の文字は、2 人がつながって 1 人が READY の例を直接入れる）。</summary>
        public static void CaptureOnline()
        {
            MenuScreens screens = OpenMenu();
            Transform connect = screens.transform.Find("OnlineConnect");
            ShowOnly(screens, connect);
            connect.Find("Name/Field").GetComponent<UnityEngine.UI.InputField>().text = "DEGU";
            connect.Find("Address/Field").GetComponent<UnityEngine.UI.InputField>().text = "192.168.0.12";
            connect.Find("Port/Field").GetComponent<UnityEngine.UI.InputField>().text = "7777";
            ShowItem(connect, connect.GetComponent<MainMenuBackdrop>().Items, 0);
            CaptureAll(screens, "OnlineConnect");
            // 知らせ（つなげなかったとき）は、説明の札に出る。
            connect.GetComponent<MainMenuBackdrop>().SetNotice("ZZ99XY に参加できませんでした: join code not found", new Color(1f, 0.55f, 0.12f));
            ShowItem(connect, connect.GetComponent<MainMenuBackdrop>().Items, 1);
            CaptureAll(screens, "OnlineConnect_Notice");

            Transform waiting = screens.transform.Find("OnlineWaiting");
            ShowOnly(screens, waiting);
            waiting.Find("Info").GetComponent<UnityEngine.UI.Text>().text = "HOSTING ON PORT 7777. FRIENDS JOIN WITH YOUR ADDRESS.";
            waiting.Find("Message").GetComponent<UnityEngine.UI.Text>().text = "STARTS WHEN EVERYONE IS READY";
            string[] names = { "DEGU", "FRIEND", "WAITING...", "WAITING..." };
            string[] states = { "READY!", "NOT READY", string.Empty, string.Empty };
            // 札はスクロールの中身にある（実行中は OnlineMenu が並べるので、ここでは上から順に置く）。
            Transform[] slots = waiting.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Slot") && t.name.EndsWith("P")).ToArray();
            for (int p = 0; p < slots.Length; p++)
            {
                Transform slot = slots[p];
                bool shown = p < names.Length;
                slot.gameObject.SetActive(shown);
                if (!shown)
                {
                    continue;
                }
                var rect = (RectTransform)slot;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(0f, -56f - p * 66f);
                rect.sizeDelta = new Vector2(780f, 58f);
                slot.Find("Name").GetComponent<UnityEngine.UI.Text>().text = names[p];
                if (p >= 2)
                {
                    // 空いている席（実行中は OnlineMenu が塗る）。
                    var plate = slot.GetComponent<SlantedPlate>();
                    plate.color = Airerage.Runtime.UI.Shapes.Skin.PaperDim;
                    plate.SpineColor = new Color(0.66f, 0.7f, 0.79f);
                    slot.Find("Name").GetComponent<UnityEngine.UI.Text>().color = MenuUiBuilder.InkSoft;
                }
                slot.Find("State").GetComponent<UnityEngine.UI.Text>().text = states[p];
            }
            // 1P はホストで自分（名前の前に王冠と人の形の印。実行中は OnlineMenu が付ける）。
            Transform first = slots.First(t => t.name == "Slot1P");
            Texture2D crown = Airerage.Runtime.Presentation.GuideIcons.Crown(64);
            Texture2D person = Airerage.Runtime.Presentation.GuideIcons.Person(64, new Color(0.35f, 0.85f, 1f));
            var nameRect = (RectTransform)first.Find("Name");
            float x = nameRect.anchoredPosition.x;
            foreach ((string mark, Texture2D texture) in new[] { ("HostIcon", crown), ("YouIcon", person) })
            {
                Transform icon = first.Find(mark);
                icon.gameObject.SetActive(true);
                icon.GetComponent<UnityEngine.UI.RawImage>().texture = texture;
                ((RectTransform)icon).anchoredPosition = new Vector2(x, nameRect.anchoredPosition.y);
                ((RectTransform)icon).sizeDelta = new Vector2(32f, 32f);
                x += 38f;
            }
            nameRect.anchoredPosition = new Vector2(x, nameRect.anchoredPosition.y);
            CaptureAll(screens, "OnlineWaiting");
            Object.DestroyImmediate(crown);
            Object.DestroyImmediate(person);
        }

        /// <summary>トレーニングのキャラクター選択（1P のカーソルをキャラクターごとに。最後のキャラクターでは技の説明も開く）。</summary>
        public static void CaptureCharacterSelect()
        {
            MenuScreens screens = OpenMenu();
            CharacterSelectScreen screen = PrepareSelect(screens);
            // TRAINING から入ったときの色（2026-11-08）。
            screen.SetAccent(MenuAccents.Training);
            for (int index = 0; index < screen.Count; index++)
            {
                screen.ShowSingle(index);
                CaptureAll(screens, $"CharacterSelect_{index}");
            }
            OpenDetails(screen, 0);
            CaptureAll(screens, "CharacterSelect_Details");
            // 技の説明が枠に収まっているか、キャラクターごとに見る。
            for (int index = 1; index < screen.Count; index++)
            {
                screen.ShowSingle(index);
                OpenDetails(screen, 0);
                CaptureAll(screens, $"CharacterSelect_Details_{index}");
            }
        }

        /// <summary>
        /// ローカル対戦のキャラクター選択（1P がキーボードで READY、2P・3P がゲームパッドで選んでいる途中、4P は空き）。参加は機器の操作で
        /// しか起きないので、中の枠に直接入れる。
        /// </summary>
        public static void CaptureLocalSelect()
        {
            MenuScreens screens = OpenMenu();
            CharacterSelectScreen screen = PrepareSelect(screens);
            screen.ShowLocal(true);
            Type slotType = typeof(CharacterSelectScreen).GetNestedType("Slot", BindingFlags.NonPublic);
            var slots = (Array)typeof(CharacterSelectScreen).GetField("_slots", Private).GetValue(screen);
            slots.SetValue(PreviewSlot(slotType, "KEYBOARD", 0, true), 0);
            slots.SetValue(PreviewSlot(slotType, "GAMEPAD 1", 2, false), 1);
            slots.SetValue(PreviewSlot(slotType, "GAMEPAD 2", 2, false), 2);
            typeof(CharacterSelectScreen).GetMethod("Refresh", Private).Invoke(screen, null);
            CaptureAll(screens, "LocalSelect");
        }

        /// <summary>
        /// カーソル（プレイヤーの印）の並び（2026-11-16）: ネットワーク対戦の 8 人で、1P〜6P が同じキャラクター（2 列）、7P・8P が別の
        /// キャラクター（縦に 2 つ）。決めた人の印は白い縁。
        /// </summary>
        public static void CaptureCursorBadges()
        {
            MenuScreens screens = OpenMenu();
            CharacterSelectScreen screen = PrepareSelect(screens);
            screen.ShowNetwork(0, 0);
            for (int p = 1; p < CharacterSelectScreen.MaxPlayers; p++)
            {
                screen.SetRemote(p, true, $"PLAYER {p + 1}", p < 6 ? 0 : 2, p % 3 == 0);
            }
            typeof(CharacterSelectScreen).GetMethod("Refresh", Private).Invoke(screen, null);
            CaptureAll(screens, "CursorBadges");
        }

        // メニューを開いてキャラクター選択だけを出す（再生していないので Awake は呼ばれない。日本語の字体を直接用意する）。
        private static CharacterSelectScreen PrepareSelect(MenuScreens screens)
        {
            var screen = Object.FindFirstObjectByType<CharacterSelectScreen>(FindObjectsInactive.Include);
            if (screen == null)
            {
                throw new InvalidOperationException("メニューのシーンにキャラクター選択の画面がない");
            }
            ShowOnly(screens, screen.transform);
            typeof(CharacterSelectScreen).GetMethod("UseJapaneseFont", Private).Invoke(screen, null);
            return screen;
        }

        // 技の説明をせり出しきった状態にする（効果音を鳴らさずに）。
        private static void OpenDetails(CharacterSelectScreen screen, int slot)
        {
            typeof(CharacterSelectScreen).GetField("_detailsSlot", Private).SetValue(screen, slot);
            typeof(CharacterSelectScreen).GetField("_detailsOpen", Private).SetValue(screen, 1f);
            typeof(CharacterSelectScreen).GetMethod("UpdateDetailsSlide", Private).Invoke(screen, null);
        }

        private static object PreviewSlot(Type slotType, string device, int character, bool ready)
        {
            object slot = Activator.CreateInstance(slotType, true);
            slotType.GetField("Joined").SetValue(slot, true);
            slotType.GetField("DeviceName").SetValue(slot, device);
            slotType.GetField("Character").SetValue(slot, character);
            slotType.GetField("Ready").SetValue(slot, ready);
            return slot;
        }

        private static void CaptureAll(MenuScreens screens, string name)
        {
            Directory.CreateDirectory(OutputFolder);
            bool fast = Environment.GetEnvironmentVariable("AIRERAGE_SNAPSHOT_FAST") == "1";
            foreach (Vector2Int size in fast ? Sizes.Take(1) : Sizes)
            {
                string path = $"{OutputFolder}/{name}_{size.x}x{size.y}.png";
                Capture(screens.GetComponent<Canvas>(), size, path);
                Debug.Log($"[UiSnapshot] {path}");
            }
        }

        private static MenuScreens OpenMenu()
        {
            EditorSceneManager.OpenScene(StageScenePath, OpenSceneMode.Single);
            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Additive);
            var screens = Object.FindFirstObjectByType<MenuScreens>(FindObjectsInactive.Include);
            if (screens == null)
            {
                throw new InvalidOperationException("メニューのシーンに MenuScreens がない");
            }
            return screens;
        }

        // 画面 shown だけを出す（主役はどの画面の物でもない。MenuScreens.RefreshWorld がしまう）。
        private static void ShowOnly(MenuScreens screens, Transform shown)
        {
            foreach (Transform child in screens.transform)
            {
                child.gameObject.SetActive(child == shown || child.GetComponent<MenuHero>() != null);
            }
        }

        // Canvas をカメラの前に置き、CanvasScaler と同じ倍率（1920×1080 を基準に、幅と高さの中間）で描いて保存する。
        private static void Capture(Canvas canvas, Vector2Int size, string path)
        {
            Camera camera = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.GetComponentInParent<SelectModelStage>() == null);
            var texture = new RenderTexture(size.x, size.y, 24);
            var world = new RenderTexture(size.x, size.y, 24);
            RenderMode mode = canvas.renderMode;
            var scaler = canvas.GetComponent<CanvasScaler>();
            // 実行中の UI は、カメラの画面処理（色・ブルーム）の後に重ねて描かれる。同じになるように、後ろの世界を先に写し、その絵の上に、離れた所の別のカメラで UI を描く。
            var over = new GameObject("SnapshotUiCamera").AddComponent<Camera>();
            var behind = new GameObject("SnapshotWorld", typeof(RectTransform)).AddComponent<RawImage>();
            try
            {
                if (canvas.GetComponent<MenuScreens>() is MenuScreens menu)
                {
                    menu.RefreshWorld();
                }
                camera.targetTexture = world;
                over.transform.position = new Vector3(0f, -4000f, 0f);
                over.clearFlags = CameraClearFlags.SolidColor;
                over.backgroundColor = Color.black;
                over.farClipPlane = 5f;
                over.targetTexture = texture;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = over;
                canvas.planeDistance = over.nearClipPlane + 0.5f;
                behind.transform.SetParent(canvas.transform, false);
                behind.transform.SetAsFirstSibling();
                behind.rectTransform.anchorMin = Vector2.zero;
                behind.rectTransform.anchorMax = Vector2.one;
                behind.rectTransform.offsetMin = behind.rectTransform.offsetMax = Vector2.zero;
                behind.texture = world;
                if (scaler != null)
                {
                    scaler.enabled = false;
                    Vector2 reference = scaler.referenceResolution;
                    float log = Mathf.Lerp(Mathf.Log(size.x / reference.x, 2f), Mathf.Log(size.y / reference.y, 2f), scaler.matchWidthOrHeight);
                    canvas.scaleFactor = Mathf.Pow(2f, log);
                }
                Canvas.ForceUpdateCanvases();
                // 折り返しの決まりの改行を、この画面の大きさで入れ直す（実行中なら枠の大きさが変わったときに自分で入れ直す）。
                foreach (LineBreakText text in canvas.GetComponentsInChildren<LineBreakText>(true))
                {
                    text.Refresh();
                }
                foreach (DescriptionPlate plate in canvas.GetComponentsInChildren<DescriptionPlate>(true))
                {
                    plate.Refit();
                }
                foreach (HintBar bar in canvas.GetComponentsInChildren<HintBar>())
                {
                    bar.Arrange();
                }
                // カーソルのワイヤーは、選んでいる札を指した形で写す。
                foreach (WireCursor wire in canvas.GetComponentsInChildren<WireCursor>())
                {
                    MenuOption on = wire.transform.parent.GetComponentsInChildren<MenuOption>().FirstOrDefault(o => o.IsSelected && !o.External);
                    wire.PointNow(wire.Target != null ? wire.Target : on != null ? (RectTransform)on.transform : null);
                }
                foreach (var group in canvas.GetComponentsInChildren<LayoutGroup>(true))
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)group.transform);
                }
                Canvas.ForceUpdateCanvases();
                // 大きな字（キャラクター選択の右の名前など）が字体の絵（文字の表）を広げると、その前に作った文字の網が古い位置を指したまま
                // になる（白い四角に写る）。もう一度作り直してから撮る（実行中は次のフレームで作り直される）。
                Canvas.ForceUpdateCanvases();
                foreach (SelectModelStage stage in Object.FindObjectsByType<SelectModelStage>(FindObjectsSortMode.None))
                {
                    if (stage.Shown)
                    {
                        // 絵の大きさをこの画面に合わせてから写す。
                        stage.Advance(0f);
                        RenderStage(stage);
                    }
                }
                camera.Render();
                over.Render();
                RenderTexture.active = texture;
                var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                canvas.renderMode = mode;
                if (scaler != null)
                {
                    scaler.enabled = true;
                }
                Object.DestroyImmediate(behind.gameObject);
                Object.DestroyImmediate(over.gameObject);
                Object.DestroyImmediate(world);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
