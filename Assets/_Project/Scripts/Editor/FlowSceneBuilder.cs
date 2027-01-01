using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Airerage.Editor.Stages;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.DebugTools;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.Tutorial;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Airerage.Editor
{
    /// <summary>
    /// ゲームの流れのシーン（docs/15 T6-1、T6-2、T6-6。D-66）を作る:
    /// - App: いつも読み込んでおくシーン（GameFlow、EventSystem、メニューの効果音 UiSounds、メニューの BGM MusicPlayer）。ビルドの最初のシーン。
    /// - Menu: タイトル、メインメニュー、キャラクター選択、ステージ選択（uGUI）。背景にステージを映すカメラ。
    /// - Stage_Athletic: アスレチックステージ（地形、ギミック、撃破の範囲、コインの出現地点、拠点の候補、出現位置、光）。
    ///   Sandbox_Online と同じ配置（値は SandboxOnlineSceneBuilder の 1 か所）。
    /// - Stage_CityDay・Stage_CityNight・Stage_Volcano・Stage_SnowSea・Stage_SpaceStation: 追加のステージ（StageSceneBuilder。docs/15 6.11）。
    /// - Match_Training: トレーニングの試合の仕組み（自分＋ダミー 3 体、表示、HUD、カメラ、一時停止）。ステージのシーンに重ねる。
    /// - Match_Local: ローカル対戦の試合の仕組み（4 人分の表示、全員が入るカメラ、人ごとの技の札、HUD、一時停止、結果の項目。T6-5、T6-8）。
    ///   ステージのシーンに重ねる。
    /// - Match_Online: ネットワーク対戦の試合の仕組み（App の接続を使う OnlineRunner、結果の項目。T6-7、T6-8）。ステージのシーンに重ねる。
    /// - Match_Replay: リプレイの再生の仕組み（ReplayRunner、8 人分の表示、ステージ全体か 1 人を追うカメラ、HUD、タイムラインの表示、
    ///   一時停止、結果の項目。docs/23 T10-10）。ステージのシーンに重ねる。
    /// - Match_Tutorial: チュートリアルの仕組み（トレーニングと同じ実行で STANDARD・的 1 体・アイテムなし、TutorialDirector、一時停止。
    ///   docs/23 T10-19）。最初のステージ（ATHLETIC）に重ねる。
    /// ステージの設定（StageDefinition）と一覧（StageCatalog）も作る。
    /// </summary>
    public static class FlowSceneBuilder
    {
        public const string AppScenePath = "Assets/_Project/Scenes/App.unity";
        public const string MenuScenePath = "Assets/_Project/Scenes/Menu.unity";
        public const string AthleticStagePath = "Assets/_Project/Scenes/Stages/Stage_Athletic.unity";
        public const string TrainingScenePath = "Assets/_Project/Scenes/Modes/Match_Training.unity";
        public const string LocalScenePath = "Assets/_Project/Scenes/Modes/Match_Local.unity";
        public const string OnlineMatchScenePath = "Assets/_Project/Scenes/Modes/Match_Online.unity";
        public const string ReplayScenePath = "Assets/_Project/Scenes/Modes/Match_Replay.unity";
        public const string TutorialScenePath = "Assets/_Project/Scenes/Modes/Match_Tutorial.unity";
        public const string StageFolder = "Assets/_Project/Data/Stages";
        public const string AthleticStageAssetPath = StageFolder + "/Athletic.asset";
        public const string StageCatalogPath = StageFolder + "/StageCatalog.asset";
        // タイトルロゴのワイヤーとアンカーの中の菱形の色（案のページのシアン。D-96）。
        private static readonly Color TitleLogoCyan = new Color(0.22f, 0.784f, 1f, 1f);

        // トレーニングのダミーの数（ステージの 2〜4 番目の出現位置に出す）。
        private const int TrainingDummies = 3;

        // ビルドの設定のシーンの順（最初が起動するシーン）。ほかのシーンは後ろに並べる。テンプレートの SampleScene は外す。
        private static readonly string[] BuildOrder = CreateBuildOrder();

        private static string[] CreateBuildOrder()
        {
            var order = new List<string> { AppScenePath, MenuScenePath, AthleticStagePath };
            foreach (StageLayout layout in StageSceneBuilder.Layouts)
            {
                order.Add(StageSceneBuilder.ScenePathOf(layout));
            }
            order.Add(StageSceneBuilder.ScenePathOf(StageSceneBuilder.Tutorial));
            order.AddRange(new[] { TrainingScenePath, LocalScenePath, OnlineMatchScenePath, ReplayScenePath, TutorialScenePath });
            return order.ToArray();
        }

        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

        [MenuItem("Airerage/ゲームの流れのシーンを作り直す")]
        private static void BuildFromMenu()
        {
            if (!EditorUtility.DisplayDialog("ゲームの流れ", "App・Menu・ステージ・Match_Training・Match_Local・Match_Online・Match_Replay・Match_Tutorial を作り直します。シーンを手で編集した内容は消えます。",
                    "作り直す", "やめる"))
            {
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            Build();
        }

        /// <summary>シーンとステージの設定を作り直して保存し、ビルドの設定の順を整える。</summary>
        public static void Build()
        {
            // 画面全体の処理（FATAL の衝撃波）を描き方の設定に足す（2026-11-24）。
            ScreenEffectsSetup.EnsureShockwavePass();
            BuildAthleticStage();
            StageSceneBuilder.BuildAll();
            BuildTraining();
            BuildLocal();
            BuildOnlineMatch();
            BuildReplay();
            BuildTutorial();
            BuildMenu();
            BuildApp();
            ArrangeBuildSettings();
            Debug.Log("FlowSceneBuilder: App、Menu、ステージ、Match_Training、Match_Local、Match_Online、Match_Replay、Match_Tutorial を作った");
        }

        /// <summary>いつも読み込むシーン（App。ゲート・ロード中のヒント・音・接続）だけを作り直す（近道。docs/23 T10-20）。</summary>
        public static void BuildAppOnly()
        {
            BuildApp();
            Debug.Log("FlowSceneBuilder: App を作った");
        }

        /// <summary>チュートリアルのステージと試合の仕組み、それを指す App のシーンだけを作り直す（近道。docs/23 6.30）。</summary>
        public static void BuildTutorialOnly()
        {
            StageSceneBuilder.Build(StageSceneBuilder.Tutorial);
            BuildTutorial();
            BuildApp();
            ArrangeBuildSettings();
            Debug.Log("FlowSceneBuilder: Stage_Tutorial、Match_Tutorial、App を作った");
        }

        /// <summary>メニューのシーン（Menu）だけを作り直す（メニューの画面を直したときの近道。ステージと試合のシーンは作らない。docs/23）。</summary>
        public static void BuildMenuOnly()
        {
            BuildMenu();
            Debug.Log("FlowSceneBuilder: Menu を作った");
        }

        /// <summary>
        /// すべてのステージ（と Sandbox_Online）のコインの出現地点だけを StageCoins の表に差し替える（tools/coins/build.sh の後の近道。docs/16 6.32）。
        /// </summary>
        public static void RefreshCoins()
        {
            RefreshCoins(AthleticStagePath, SandboxOnlineSceneBuilder.CoinSpawns, SandboxOnlineSceneBuilder.JackpotSpots);
            RefreshCoins(SandboxOnlineSceneBuilder.ScenePath, SandboxOnlineSceneBuilder.CoinSpawns, SandboxOnlineSceneBuilder.JackpotSpots);
            foreach (StageLayout layout in StageSceneBuilder.Layouts)
            {
                RefreshCoins(StageSceneBuilder.ScenePathOf(layout), layout.Coins, layout.Jackpots);
            }
        }

        private static void RefreshCoins(string path, (Vector2 Position, int Value)[] coins, Vector2[] jackpots)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            GameObject old = System.Array.Find(scene.GetRootGameObjects(), root => root.name == "CoinSpawns");
            if (old == null)
            {
                throw new System.InvalidOperationException($"コインの出現地点がない: {path}");
            }
            int index = old.transform.GetSiblingIndex();
            Object.DestroyImmediate(old);
            SandboxWireSceneBuilder.CreateCoinSpawns(coins, jackpots);
            GameObject.Find("CoinSpawns").transform.SetSiblingIndex(index);
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                throw new System.InvalidOperationException($"シーンを保存できなかった: {path}");
            }
            Debug.Log($"FlowSceneBuilder: {path} のコインを差し替えた（{coins.Length} 個）");
        }

        /// <summary>
        /// 試合のシーン（Match_Training・Match_Local・Match_Online・Match_Replay・Match_Tutorial）とメニュー（Menu）だけを作り直す（一時停止と結果の画面・
        /// 試合の表示を直したときの近道。ステージは作らない。docs/23）。ビルドの設定の順も整える。
        /// </summary>
        public static void BuildMatchesAndMenu()
        {
            ScreenEffectsSetup.EnsureShockwavePass();
            BuildTraining();
            BuildLocal();
            BuildOnlineMatch();
            BuildReplay();
            BuildTutorial();
            BuildMenu();
            ArrangeBuildSettings();
            Debug.Log("FlowSceneBuilder: Match_Training、Match_Local、Match_Online、Match_Replay、Match_Tutorial、Menu を作った");
        }

        /// <summary>
        /// キャラクターの見た目（箱・衣装・3D モデル）を持つシーンだけを作り直す: 戦車のプレハブ、試合の仕組みとメニュー、検証用の 3 つのシーン
        /// （キャラクターの 3D モデルを足した・親子を変えたときの近道。形と絵だけを差し替えたときは、JuggernautModelBuilder だけでよい）。
        /// </summary>
        public static void BuildCharacterScenes()
        {
            Characters.JuggernautModelBuilder.Build();
            Characters.JuggernautArmsBuilder.Build();
            Characters.StormRunnerModelBuilder.Build();
            SandboxWireSceneBuilder.Build();
            SandboxCombatSceneBuilder.Build();
            SandboxOnlineSceneBuilder.Build();
            BuildMatchesAndMenu();
        }

        private static void BuildAthleticStage()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            // 光はステージのものを使う（D-66）。カメラは試合の仕組み・メニューのシーンにある。
            Object.DestroyImmediate(Object.FindFirstObjectByType<Camera>().gameObject);

            Material terrainMaterial = SandboxWireSceneBuilder.LoadOrCreateMaterial("Terrain", new Color(0.55f, 0.55f, 0.58f));
            Material attachableMaterial = SandboxWireSceneBuilder.LoadOrCreateMaterial("TerrainAttachable", new Color(0.25f, 0.6f, 0.75f));
            Material anchorMaterial = SandboxWireSceneBuilder.LoadOrCreateMaterial("Anchor", new Color(0.95f, 0.85f, 0.2f));
            SandboxWireSceneBuilder.CreateTerrain(SandboxOnlineSceneBuilder.Terrain, SandboxOnlineSceneBuilder.AnchorPoints,
                terrainMaterial, attachableMaterial, anchorMaterial);
            SandboxOnlineSceneBuilder.CreateZones();
            SandboxCombatSceneBuilder.CreateBounds(SandboxOnlineSceneBuilder.BoundsMin, SandboxOnlineSceneBuilder.BoundsMax);
            SandboxWireSceneBuilder.CreateCoinSpawns(SandboxOnlineSceneBuilder.CoinSpawns, SandboxOnlineSceneBuilder.JackpotSpots);
            SandboxWireSceneBuilder.CreateBankSpots(SandboxOnlineSceneBuilder.BankSpots);

            var spawns = new GameObject("SpawnPoints").transform;
            for (int p = 0; p < SandboxOnlineSceneBuilder.SpawnPositions.Length; p++)
            {
                var point = new GameObject($"Spawn{p + 1}");
                point.transform.SetParent(spawns, false);
                point.transform.position = SandboxOnlineSceneBuilder.SpawnPositions[p];
                point.AddComponent<SpawnPointAuthoring>().Configure(p);
            }
            // 背景とオブジェクトのクオリティアップ（D-97。ATHLETIC で試作）。
            StageDressing.Apply(StageLook.Athletic(), SandboxOnlineSceneBuilder.BoundsMin, SandboxOnlineSceneBuilder.BoundsMax);
            Save(scene, AthleticStagePath);
        }

        private static void BuildTraining()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Object.DestroyImmediate(Object.FindFirstObjectByType<Light>().gameObject);

            var character = SandboxWireSceneBuilder.LoadOrCreateCharacterConfig();
            InputActionAsset inputActions = LoadInputActions();
            Material characterMaterial = SandboxWireSceneBuilder.LoadOrCreateMaterial("Character", new Color(0.95f, 0.55f, 0.2f));
            Material dummyMaterial = SandboxWireSceneBuilder.LoadDummyMaterial();

            // 位置は実行がステージの出現位置に合わせる。
            CharacterView characterView = SandboxWireSceneBuilder.CreateCharacterView("Character", characterMaterial, Vector3.zero);
            var dummyViews = new Object[TrainingDummies];
            for (int i = 0; i < TrainingDummies; i++)
            {
                dummyViews[i] = SandboxWireSceneBuilder.CreateCharacterView($"Dummy{i + 1}", dummyMaterial, Vector3.zero);
            }
            WireView wireView = SandboxWireSceneBuilder.CreateWireView("Wire", null);
            CinemachineCamera follow = SandboxWireSceneBuilder.CreateFollowCamera(characterView.transform, inputActions);
            AimIndicatorView aimIndicator = SandboxWireSceneBuilder.CreateAimIndicator();
            Camera camera = Object.FindFirstObjectByType<Camera>();
            EnablePostProcessing(camera);

            var runner = new GameObject("Simulation").AddComponent<SimulationRunner>();
            SandboxWireSceneBuilder.SetReference(runner, "_character", character);
            SandboxWireSceneBuilder.SetReference(runner, "_roster", SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(character));
            SandboxWireSceneBuilder.SetBool(runner, "_rememberCharacter", true);
            SandboxWireSceneBuilder.SetReference(runner, "_inputActions", inputActions);
            SandboxWireSceneBuilder.SetReference(runner, "_characterView", characterView);
            SandboxWireSceneBuilder.SetReference(runner, "_wireView", wireView);
            SandboxWireSceneBuilder.SetReference(runner, "_aimIndicator", aimIndicator);
            SandboxWireSceneBuilder.SetReference(runner, "_camera", camera);
            SandboxWireSceneBuilder.SetReferenceArray(runner, "_dummyViews", dummyViews);

            SandboxWireSceneBuilder.CreateMissIndicator(runner, camera);
            GameAudio audio = SandboxWireSceneBuilder.CreateAudio(runner);
            DebugHud debugHud = SandboxWireSceneBuilder.CreateDebugTools(runner, inputActions, audio);
            CreateTrainingTools(runner, follow, dummyViews, debugHud);
            SandboxWireSceneBuilder.CreateComboHud(runner);
            SandboxWireSceneBuilder.CreateSkillHud(runner, audio);
            SandboxWireSceneBuilder.CreateMatchHud(runner, audio);
            SandboxWireSceneBuilder.CreateNoticeHud(runner);
            EdgeGuideLayer guides = SandboxWireSceneBuilder.CreateEdgeGuides();
            SandboxWireSceneBuilder.CreateCoinViews(runner, guides);
            SandboxWireSceneBuilder.CreateBankView(runner, audio, guides);
            CreateSurfaceImpacts(runner, camera, audio);
            SandboxWireSceneBuilder.CreatePlayerGuides(runner, guides);
            SandboxWireSceneBuilder.CreateScoreboard(runner, audio);
            SandboxWireSceneBuilder.CreateAtmosphere(runner, audio);
            MenuUiBuilder.CreatePauseMenu(runner, inputActions);
            Save(scene, TrainingScenePath);
        }

        // チュートリアルの仕組み（A-1。docs/23 T10-19）: トレーニングと同じ実行（SimulationRunner）を、前に選んだキャラクターを使わない設定で置く
        // （STANDARD・アイテムなし・時間の制限なし・決まった乱数の種）。的は 1 体（ステージの 2 番目の出現位置 (5, 1)）。デバッグ表示・練習場の機能・
        // 告知（タイマーの右。チュートリアルの札と重なる）は置かない。
        private static void BuildTutorial()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Object.DestroyImmediate(Object.FindFirstObjectByType<Light>().gameObject);

            var character = SandboxWireSceneBuilder.LoadOrCreateCharacterConfig();
            InputActionAsset inputActions = LoadInputActions();
            Material characterMaterial = SandboxWireSceneBuilder.LoadOrCreateMaterial("Character", new Color(0.95f, 0.55f, 0.2f));
            Material dummyMaterial = SandboxWireSceneBuilder.LoadDummyMaterial();

            CharacterView characterView = SandboxWireSceneBuilder.CreateCharacterView("Character", characterMaterial, Vector3.zero);
            var dummyViews = new Object[] { SandboxWireSceneBuilder.CreateCharacterView("Dummy1", dummyMaterial, Vector3.zero) };
            WireView wireView = SandboxWireSceneBuilder.CreateWireView("Wire", null);
            SandboxWireSceneBuilder.CreateFollowCamera(characterView.transform, inputActions);
            AimIndicatorView aimIndicator = SandboxWireSceneBuilder.CreateAimIndicator();
            Camera camera = Object.FindFirstObjectByType<Camera>();
            EnablePostProcessing(camera);

            var runner = new GameObject("Simulation").AddComponent<SimulationRunner>();
            SandboxWireSceneBuilder.SetReference(runner, "_character", character);
            SandboxWireSceneBuilder.SetReference(runner, "_roster", SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(character));
            SandboxWireSceneBuilder.SetBool(runner, "_rememberCharacter", false);
            // 落ちても的を吹き飛ばしても、すぐやり直せるように短く（2026-12-22）。
            SandboxWireSceneBuilder.SetFloat(runner, "_respawnDelaySeconds", 1f);
            SandboxWireSceneBuilder.SetReference(runner, "_inputActions", inputActions);
            SandboxWireSceneBuilder.SetReference(runner, "_characterView", characterView);
            SandboxWireSceneBuilder.SetReference(runner, "_wireView", wireView);
            SandboxWireSceneBuilder.SetReference(runner, "_aimIndicator", aimIndicator);
            SandboxWireSceneBuilder.SetReference(runner, "_camera", camera);
            SandboxWireSceneBuilder.SetReferenceArray(runner, "_dummyViews", dummyViews);

            SandboxWireSceneBuilder.CreateMissIndicator(runner, camera);
            GameAudio audio = SandboxWireSceneBuilder.CreateAudio(runner);
            SandboxWireSceneBuilder.CreateComboHud(runner);
            SandboxWireSceneBuilder.CreateSkillHud(runner, audio);
            SandboxWireSceneBuilder.CreateMatchHud(runner, audio);
            EdgeGuideLayer guides = SandboxWireSceneBuilder.CreateEdgeGuides();
            SandboxWireSceneBuilder.CreateCoinViews(runner, guides);
            SandboxWireSceneBuilder.CreateBankView(runner, audio, guides);
            CreateSurfaceImpacts(runner, camera, audio);
            SandboxWireSceneBuilder.CreateScoreboard(runner, audio);
            SandboxWireSceneBuilder.CreateAtmosphere(runner, audio);

            var director = new GameObject("Tutorial").AddComponent<TutorialDirector>();
            SandboxWireSceneBuilder.SetReference(director, "_runner", runner);
            SandboxWireSceneBuilder.SetReference(director, "_inputActions", inputActions);
            SandboxWireSceneBuilder.SetReference(director, "_audio", audio);
            SandboxWireSceneBuilder.SetReference(director, "_guides", guides);
            SandboxWireSceneBuilder.SetReference(director, "_lineMaterial", AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"));
            // 教える手順まで隠しておく表示（docs/23 6.30）。
            SandboxWireSceneBuilder.SetReferenceArray(director, "_skillHuds", Object.FindObjectsByType<SkillHud>(FindObjectsSortMode.None));
            SandboxWireSceneBuilder.SetReferenceArray(director, "_coinHuds", new Object[] { Object.FindFirstObjectByType<ScoreboardHud>(), Object.FindFirstObjectByType<CoinHud>() });
            SandboxWireSceneBuilder.SetReferenceArray(director, "_bankHuds", Object.FindObjectsByType<MinimapHud>(FindObjectsSortMode.None));
            MenuUiBuilder.CreatePauseMenu(runner, inputActions);
            Save(scene, TutorialScenePath);
        }

        // 練習場の機能（A-3。docs/23 T10-18）: 位置の保存と呼び出し・ダミーの行動の録画と再生・吹っ飛びの予測線・当たり判定（TrainingOverlay）。
        // トレーニングだけに置く。
        private static void CreateTrainingTools(SimulationRunner runner, CinemachineCamera follow, Object[] dummyViews, DebugHud hud)
        {
            var root = new GameObject("TrainingTools");
            var overlay = root.AddComponent<TrainingOverlay>();
            SandboxWireSceneBuilder.SetReference(overlay, "_source", runner);
            SandboxWireSceneBuilder.SetReference(overlay, "_lineMaterial", AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"));
            var tools = root.AddComponent<TrainingTools>();
            SandboxWireSceneBuilder.SetReference(tools, "_runner", runner);
            SandboxWireSceneBuilder.SetReference(tools, "_followCamera", follow);
            SandboxWireSceneBuilder.SetReference(tools, "_overlay", overlay);
            SandboxWireSceneBuilder.SetReference(tools, "_hud", hud);
            var targets = new Object[dummyViews.Length];
            for (int i = 0; i < dummyViews.Length; i++)
            {
                targets[i] = ((Component)dummyViews[i]).transform;
            }
            SandboxWireSceneBuilder.SetReferenceArray(tools, "_dummyViews", targets);
        }

        // ローカル対戦の試合の仕組み（docs/15 T6-5）: 8 人分の表示（オンラインと同じ色。人は 4 人まで、残りは CPU。T9-6）、全員が入るカメラ、
        // 人ごとの技の札、HUD、一時停止。
        private static void BuildLocal()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Object.DestroyImmediate(Object.FindFirstObjectByType<Light>().gameObject);

            CharacterRoster roster = SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig());
            InputActionAsset inputActions = LoadInputActions();
            int count = LocalMatchRunner.MaxPlayers;
            CreatePlayerViews(count, true, out Object[] characterViews, out Object[] wireViews, out Object[] aimIndicators, out Color[] colors);

            // ステージ全体が入るカメラ: Cinemachine が追う点を SharedCamera がステージの中心に置き、距離を合わせる。ホイールのズームは止めて
            // 置き、タイムアタックのときだけ SharedCamera が動かして 1 人目を追う（2026-12-22）。
            var cameraTarget = new GameObject("CameraTarget").transform;
            CinemachineCamera follow = SandboxWireSceneBuilder.CreateFollowCamera(cameraTarget, inputActions);
            var zoom = follow.GetComponent<CameraZoom>();
            zoom.enabled = false;
            Camera camera = Object.FindFirstObjectByType<Camera>();
            EnablePostProcessing(camera);

            var runner = new GameObject("LocalMatch").AddComponent<LocalMatchRunner>();
            SandboxWireSceneBuilder.SetReference(runner, "_roster", roster);
            SandboxWireSceneBuilder.SetReference(runner, "_inputActions", inputActions);
            SandboxWireSceneBuilder.SetReference(runner, "_camera", camera);
            SandboxWireSceneBuilder.SetReferenceArray(runner, "_characterViews", characterViews);
            SandboxWireSceneBuilder.SetReferenceArray(runner, "_wireViews", wireViews);
            SandboxWireSceneBuilder.SetReferenceArray(runner, "_aimIndicators", aimIndicators);
            SandboxOnlineSceneBuilder.SetColors(runner, "_playerColors", colors);

            var shared = new GameObject("SharedCamera").AddComponent<SharedCamera>();
            SandboxWireSceneBuilder.SetReference(shared, "_source", runner);
            SandboxWireSceneBuilder.SetReference(shared, "_composer", follow.GetComponent<CinemachinePositionComposer>());
            SandboxWireSceneBuilder.SetReference(shared, "_target", cameraTarget);
            SandboxWireSceneBuilder.SetReference(shared, "_camera", camera);
            SandboxWireSceneBuilder.SetReference(shared, "_follow", follow);
            SandboxWireSceneBuilder.SetReference(shared, "_followTarget", ((Component)characterViews[0]).transform);
            SandboxWireSceneBuilder.SetReference(shared, "_zoom", zoom);

            GameAudio audio = SandboxWireSceneBuilder.CreateAudio(runner);
            SandboxWireSceneBuilder.CreateComboHud(runner, everyone: true);
            // 技の札は人の分だけ（人は 4 人まで。CPU には出さない）。
            SandboxWireSceneBuilder.CreateSkillHud(runner, audio, CharacterSelectScreen.MaxLocalPlayers);
            // 頭上のプレイヤーの番号の札（ローカル対戦だけ。全員が入るカメラで自分を見失わないように。2026-10-22）。
            var tags = new GameObject("PlayerTagHud").AddComponent<PlayerTagHud>();
            SandboxWireSceneBuilder.SetReference(tags, "_source", runner);
            SandboxWireSceneBuilder.SetReferenceArray(tags, "_views", characterViews);
            SandboxWireSceneBuilder.SetReference(tags, "_camera", camera);
            MatchHud matchHud = SandboxWireSceneBuilder.CreateMatchHud(runner, audio);
            SandboxWireSceneBuilder.CreateNoticeHud(runner);
            EdgeGuideLayer guides = SandboxWireSceneBuilder.CreateEdgeGuides();
            SandboxWireSceneBuilder.CreateCoinViews(runner, guides);
            SandboxWireSceneBuilder.CreateBankView(runner, audio, guides);
            CreateSurfaceImpacts(runner, camera, audio);
            SandboxWireSceneBuilder.CreatePlayerGuides(runner, guides);
            SandboxWireSceneBuilder.CreateScoreboard(runner, audio);
            SandboxWireSceneBuilder.CreateAtmosphere(runner, audio);
            // タイムアタック（M-4。docs/23 T10-8）の表示（タイムアタックのときだけ描く）。
            var timeAttack = new GameObject("TimeAttackHud").AddComponent<TimeAttackHud>();
            SandboxWireSceneBuilder.SetReference(timeAttack, "_source", runner);
            SandboxWireSceneBuilder.SetReference(timeAttack, "_matchHud", matchHud);
            SandboxWireSceneBuilder.SetReference(timeAttack, "_guides", guides);
            SandboxWireSceneBuilder.SetReference(timeAttack, "_audio", audio);
            // 試合の後のリプレイ（docs/23 T10-11。決着の場面のスローとハイライト。タイムアタックは出さない）。
            SandboxWireSceneBuilder.CreateInstantReplayView(runner, audio);
            CreateCareerRecorder(runner, matchHud);
            MenuUiBuilder.CreatePauseMenu(runner, inputActions);
            MenuUiBuilder.CreateResultsMenu(runner, matchHud, inputActions);
            Save(scene, LocalScenePath);
        }

        // リプレイの再生の仕組み（docs/23 T10-10）: ReplayRunner が記録の設定からワールドを作り、記録した入力で進める。表示は 8 人分
        // （照準は出さない）。カメラは ReplayCamera（初めはステージ全体、Tab ／ Y と 1〜8 で 1 人を追う）。ローカル対戦と同じ HUD に、
        // タイムラインと操作の表示 ReplayHud を足す。技の札は出さない（だれの札を出すか決まらないので。O-5 の観戦の表示で作る）。
        private static void BuildReplay()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Object.DestroyImmediate(Object.FindFirstObjectByType<Light>().gameObject);

            CharacterRoster roster = SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig());
            InputActionAsset inputActions = LoadInputActions();
            CreatePlayerViews(ReplayRunner.MaxPlayers, false, out Object[] characterViews, out Object[] wireViews, out _, out Color[] colors);

            var cameraTarget = new GameObject("CameraTarget").transform;
            CinemachineCamera follow = SandboxWireSceneBuilder.CreateFollowCamera(cameraTarget, inputActions);
            // 距離は ReplayCamera が決める（ホイールは ReplayCamera が読む）。
            Object.DestroyImmediate(follow.GetComponent<CameraZoom>());
            Camera camera = Object.FindFirstObjectByType<Camera>();
            EnablePostProcessing(camera);

            var runner = new GameObject("Replay").AddComponent<ReplayRunner>();
            SandboxWireSceneBuilder.SetReference(runner, "_roster", roster);
            SandboxWireSceneBuilder.SetReferenceArray(runner, "_characterViews", characterViews);
            SandboxWireSceneBuilder.SetReferenceArray(runner, "_wireViews", wireViews);
            SandboxOnlineSceneBuilder.SetColors(runner, "_playerColors", colors);

            var replayCamera = new GameObject("ReplayCamera").AddComponent<ReplayCamera>();
            SandboxWireSceneBuilder.SetReference(replayCamera, "_source", runner);
            SandboxWireSceneBuilder.SetReference(replayCamera, "_composer", follow.GetComponent<CinemachinePositionComposer>());
            SandboxWireSceneBuilder.SetReference(replayCamera, "_target", cameraTarget);
            SandboxWireSceneBuilder.SetReference(replayCamera, "_camera", camera);

            GameAudio audio = SandboxWireSceneBuilder.CreateAudio(runner);
            SandboxWireSceneBuilder.CreateComboHud(runner, everyone: true);
            var tags = new GameObject("PlayerTagHud").AddComponent<PlayerTagHud>();
            SandboxWireSceneBuilder.SetReference(tags, "_source", runner);
            SandboxWireSceneBuilder.SetReferenceArray(tags, "_views", characterViews);
            SandboxWireSceneBuilder.SetReference(tags, "_camera", camera);
            MatchHud matchHud = SandboxWireSceneBuilder.CreateMatchHud(runner, audio);
            SandboxWireSceneBuilder.CreateNoticeHud(runner);
            EdgeGuideLayer guides = SandboxWireSceneBuilder.CreateEdgeGuides();
            SandboxWireSceneBuilder.CreateCoinViews(runner, guides);
            SandboxWireSceneBuilder.CreateBankView(runner, audio, guides);
            CreateSurfaceImpacts(runner, camera, audio);
            // 置かれた物・投射物・ためる炎・技の効果・アイテムは、試合と同じように映す（2026-12-31 まで抜けていた）。
            SandboxWireSceneBuilder.CreateSkillEffects(runner, audio, holdDeposit: false, items: true);
            SandboxWireSceneBuilder.CreatePlayerGuides(runner, guides);
            SandboxWireSceneBuilder.CreateScoreboard(runner, audio);
            SandboxWireSceneBuilder.CreateAtmosphere(runner, audio);
            var timeAttack = new GameObject("TimeAttackHud").AddComponent<TimeAttackHud>();
            SandboxWireSceneBuilder.SetReference(timeAttack, "_source", runner);
            SandboxWireSceneBuilder.SetReference(timeAttack, "_matchHud", matchHud);
            SandboxWireSceneBuilder.SetReference(timeAttack, "_guides", guides);
            SandboxWireSceneBuilder.SetReference(timeAttack, "_audio", audio);
            var replayHud = new GameObject("ReplayHud").AddComponent<ReplayHud>();
            SandboxWireSceneBuilder.SetReference(replayHud, "_source", runner);
            MenuUiBuilder.CreatePauseMenu(runner, inputActions);
            MenuUiBuilder.CreateResultsMenu(runner, matchHud, inputActions);
            Save(scene, ReplayScenePath);
        }

        // プレイヤー count 人分の表示（オンラインと同じ色の箱、向きの印、判定の線、ためる光、戦闘の表示、ワイヤー）。withAim なら人ごとの照準も。
        private static void CreatePlayerViews(int count, bool withAim, out Object[] characterViews, out Object[] wireViews,
            out Object[] aimIndicators, out Color[] colors)
        {
            characterViews = new Object[count];
            wireViews = new Object[count];
            aimIndicators = new Object[withAim ? count : 0];
            colors = new Color[count];
            var playersRoot = new GameObject("Players").transform;
            for (int p = 0; p < count; p++)
            {
                var (materialName, color) = SandboxOnlineSceneBuilder.PlayerColors[p];
                colors[p] = color;
                Material material = SandboxWireSceneBuilder.LoadOrCreateMaterial(materialName, color);
                GameObject characterGo = SandboxWireSceneBuilder.CreateVisual(PrimitiveType.Cube, $"Player{p + 1}", material, Vector3.one);
                characterGo.transform.SetParent(playersRoot, false);
                var view = characterGo.AddComponent<CharacterView>();
                SandboxWireSceneBuilder.AddFacingMarker(view);
                SandboxWireSceneBuilder.SetReference(view, "_chargeEffect", SandboxWireSceneBuilder.CreateChargeEffect($"Player{p + 1}Charge"));
                SandboxWireSceneBuilder.AddCombatIndicators(view, $"Player{p + 1}", playersRoot, color);
                characterViews[p] = view;
                wireViews[p] = SandboxWireSceneBuilder.CreateWireView($"Player{p + 1}Wire", playersRoot);
                if (withAim)
                {
                    // ローカル対戦の照準は、射程の弧と導線の根元をプレイヤーの色にする（4 人の照準を見分ける）。
                    AimIndicatorView aim = SandboxWireSceneBuilder.CreateAimIndicator(color);
                    aim.name = $"Player{p + 1}Aim";
                    aimIndicators[p] = aim;
                }
            }
        }

        // ネットワーク対戦の試合の仕組み（docs/15 T6-7）: App の接続を使う OnlineRunner、4 人分の表示、自分を追うカメラ、HUD。
        // ステージのシーンに重ねる（ロビーはメニューで済んでいる）。
        private static void BuildOnlineMatch()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Object.DestroyImmediate(Object.FindFirstObjectByType<Light>().gameObject);

            CharacterConfigAsset character = SandboxWireSceneBuilder.LoadOrCreateCharacterConfig();
            CharacterRoster roster = SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(character);
            InputActionAsset inputActions = LoadInputActions();
            CreatePlayerViews(Airerage.Net.OnlineSession.MaxPlayers, false, out Object[] characterViews, out Object[] wireViews, out _,
                out Color[] colors);
            CinemachineCamera follow = SandboxWireSceneBuilder.CreateFollowCamera(null, inputActions);
            AimIndicatorView aimIndicator = SandboxWireSceneBuilder.CreateAimIndicator();
            Camera camera = Object.FindFirstObjectByType<Camera>();
            EnablePostProcessing(camera);

            var runner = new GameObject("Online").AddComponent<Airerage.Net.OnlineRunner>();
            SandboxWireSceneBuilder.SetReference(runner, "_character", character);
            SandboxWireSceneBuilder.SetReference(runner, "_roster", roster);
            SandboxWireSceneBuilder.SetReference(runner, "_inputActions", inputActions);
            SandboxWireSceneBuilder.SetReference(runner, "_camera", camera);
            SandboxWireSceneBuilder.SetReference(runner, "_followCamera", follow);
            SandboxWireSceneBuilder.SetReference(runner, "_aimIndicator", aimIndicator);
            SandboxWireSceneBuilder.SetReferenceArray(runner, "_characterViews", characterViews);
            SandboxWireSceneBuilder.SetReferenceArray(runner, "_wireViews", wireViews);
            SandboxOnlineSceneBuilder.SetColors(runner, "_playerColors", colors);
            SandboxWireSceneBuilder.SetBool(runner, "_useConnection", true);

            GameAudio audio = SandboxWireSceneBuilder.CreateAudio(runner);
            SandboxWireSceneBuilder.SetReference(runner, "_audio", audio);
            SandboxWireSceneBuilder.CreateComboHud(runner);
            SandboxWireSceneBuilder.CreateMissIndicator(runner, camera);
            SandboxWireSceneBuilder.CreateSkillHud(runner, audio);
            // チーム対戦の間だけ、頭上にチームの色の名前の札（敵と味方を見分ける。T9-6）。
            var tags = new GameObject("PlayerTagHud").AddComponent<PlayerTagHud>();
            SandboxWireSceneBuilder.SetReference(tags, "_source", runner);
            SandboxWireSceneBuilder.SetReferenceArray(tags, "_views", characterViews);
            SandboxWireSceneBuilder.SetReference(tags, "_camera", camera);
            SandboxWireSceneBuilder.SetBool(tags, "_teamMatchesOnly", true);
            MatchHud matchHud = SandboxWireSceneBuilder.CreateMatchHud(runner, audio);
            SandboxWireSceneBuilder.CreateNoticeHud(runner);
            EdgeGuideLayer guides = SandboxWireSceneBuilder.CreateEdgeGuides();
            SandboxWireSceneBuilder.CreateCoinViews(runner, guides);
            SandboxWireSceneBuilder.CreateBankView(runner, audio, guides);
            CreateSurfaceImpacts(runner, camera, audio);
            SandboxWireSceneBuilder.CreatePlayerGuides(runner, guides);
            SandboxWireSceneBuilder.CreateScoreboard(runner, audio);
            // 観戦の人に、技の札の位置へ全員の札の帯（docs/23 T10-22。O-5。結果の表の前に作るので、結果の画面では隠れる）。
            var board = new GameObject("SpectatorBoard").AddComponent<SpectatorBoardHud>();
            SandboxWireSceneBuilder.SetReference(board, "_source", runner);
            SandboxWireSceneBuilder.CreateAtmosphere(runner, audio);
            // 試合の後のリプレイ（docs/23 T10-11。確定した入力だけで作るので、観戦の人も同じ場面を見る）。
            SandboxWireSceneBuilder.CreateInstantReplayView(runner, audio);
            CreateCareerRecorder(runner, matchHud);
            MenuUiBuilder.CreateResultsMenu(runner, matchHud, inputActions);
            Save(scene, OnlineMatchScenePath);
        }

        // 自分の戦績（U-4。docs/23 T10-15）を、結果の画面が出たときにプロフィールへ足す。ゲームの流れの試合のシーン（ローカル・ネットワーク）
        // だけに置く（検証用のシーンとリプレイの再生では数えない）。
        private static void CreateCareerRecorder(MonoBehaviour runner, MatchHud matchHud)
        {
            var recorder = new GameObject("CareerRecorder").AddComponent<Airerage.Runtime.Profile.CareerRecorder>();
            SandboxWireSceneBuilder.SetReference(recorder, "_source", runner);
            SandboxWireSceneBuilder.SetReference(recorder, "_hud", matchHud);
        }

        // ステージの仕上げの画面処理（D-97 の V13。ステージの Volume）をカメラに効かせる。後処理の既定の設定（URP の設定のアセット）は空にして
        // あるので、Volume のないステージの見た目は変わらない。
        private static void EnablePostProcessing(Camera camera)
        {
            camera.allowHDR = true;
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(camera).renderPostProcessing = true;
        }

        // 足場の光の輪（着地・ワイヤーの接続）と撃破の線の膜に、キャラクターの動きを渡す（D-97 の V19・V22）。
        // 当たった場所の反応（V-10）と、画面の縁の演出（V-8 撃破の線が近い・V-9 速さ。docs/23 T10-16）、ミニマップ（U-7。T10-17）も一緒に置く。
        // （結果の表の前に作るので、結果の画面ではほかの試合中の表示と一緒に止まる。MenuUiBuilder.CreateResultsMenu）
        private static void CreateSurfaceImpacts(MonoBehaviour runner, Camera camera, GameAudio audio)
        {
            var feed = new GameObject("SurfaceImpacts").AddComponent<SurfaceImpactFeed>();
            SandboxWireSceneBuilder.SetReference(feed, "_source", runner);

            var reactions = new GameObject("ImpactReactions").AddComponent<ImpactReactionView>();
            SandboxWireSceneBuilder.SetReference(reactions, "_source", runner);
            var sprite = new GameObject("ImpactSpriteTemplate").AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(reactions.transform, false);
            sprite.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            sprite.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sprite.receiveShadows = false;
            sprite.gameObject.SetActive(false);
            SandboxWireSceneBuilder.SetReference(reactions, "_spriteTemplate", sprite);

            var screenFx = new GameObject("MatchScreenFx").AddComponent<MatchScreenFx>();
            SandboxWireSceneBuilder.SetReference(screenFx, "_source", runner);
            SandboxWireSceneBuilder.SetReference(screenFx, "_camera", camera);
            SandboxWireSceneBuilder.SetReference(screenFx, "_audio", audio);

            // リプレイの再生には置かない（左上は再生の見出しとずれの知らせの場所。ステージ全体を映すカメラもある）。
            if (!(runner is ReplayRunner))
            {
                var minimap = new GameObject("Minimap").AddComponent<MinimapHud>();
                SandboxWireSceneBuilder.SetReference(minimap, "_source", runner);
                SandboxWireSceneBuilder.SetReference(minimap, "_camera", camera);
            }
        }

        private static void BuildMenu()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Object.DestroyImmediate(Object.FindFirstObjectByType<Light>().gameObject);
            Camera camera = Object.FindFirstObjectByType<Camera>();
            camera.fieldOfView = 40f;
            camera.gameObject.AddComponent<MenuCameraDrift>();
            // メニューの背景のステージにも、ステージの仕上げの画面処理（D-97 の V13）を効かせる。
            EnablePostProcessing(camera);

            Canvas canvas = MenuUiBuilder.CreateCanvas("Menu", 0);
            var white = Color.white;

            // メインメニューの主役（右の大きな名前とキャラクター。docs/15 6.84）: どのページの物でもなく、いちばん奥に置く。
            CharacterRoster roster = SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig());
            MenuHero hero = CreateHero(canvas.transform, roster);

            // タイトル: 後ろの舞台（起動したときの演出・ロゴの後ろの帯・「PRESS ANY BUTTON」。docs/15 6.80）と、タイトルロゴ（D-96）。
            RectTransform title = MenuUiBuilder.CreateFull(canvas.transform, "Title");
            TitleStage titleStage = MenuUiBuilder.CreateFull(title, "Stage").gameObject.AddComponent<TitleStage>();
            // ロゴは図形のメッシュで描く（文字とアンカーの枠は白、ワイヤーと中の菱形はシアン。2026-11-16 のユーザーの決定）。
            var logoGo = new GameObject("Logo", typeof(RectTransform));
            logoGo.transform.SetParent(title, false);
            var logoRect = (RectTransform)logoGo.transform;
            logoRect.anchorMin = logoRect.anchorMax = new Vector2(0.5f, 0.6f);
            logoRect.pivot = new Vector2(0.5f, 0.5f);
            logoRect.anchoredPosition = Vector2.zero;
            logoRect.sizeDelta = new Vector2(1180f, 200f);
            TitleLogo titleLogo = logoGo.AddComponent<TitleLogo>();
            titleLogo.Configure(white, TitleLogoCyan);
            titleStage.Configure(titleLogo, camera.GetComponent<MenuCameraDrift>());

            // メインメニュー: 左に縦に並んだ斜めの札。
            RectTransform main = MenuUiBuilder.CreateFull(canvas.transform, "Main");
            // 左の背景は、白地に選んでいる項目の色の斜めの帯（D-91 の M2 を白地に。2026-11-08）。
            MainMenuPanel panel = MenuUiBuilder.CreateWhitePanel(main, "Side", Vector2.zero, new Vector2(0.42f, 1f), "SINGLE", MenuAccents.Single);
            // 見出しは「MAIN MENU」（ゲームの名前から変えた。ほかの画面の見出しと同じ字。2026-11-12 のユーザーの要望）。白に項目の色の縁取りと
            // 前の菱形（D-92 の T2・T7。縁の色は選んだ項目の色に移る）。
            UnityEngine.UI.Text logo = MenuUiBuilder.CreateText(main, "Logo", "MAIN MENU", 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -60f), new Vector2(700f, 90f), MenuUiBuilder.Ink, false);
            MenuUiBuilder.StyleTitle(logo, MenuAccents.Single);
            var anchor = new Vector2(0f, 1f);
            var size = new Vector2(560f, 72f);
            // LOCAL VS ・ NETWORK VS は、右の大きな名前が札にかかるので短くした（ユーザーの要望、2026-11-07）。
            string[] labels = { "SINGLE", "LOCAL", "NETWORK", "TRAINING", "OPTIONS", "QUIT" };
            // 項目の色（札の縁・裏の札・残像・縁を回る光・左の絵・右の大きな名前。2026-11-07）。
            Color[] accents = MenuUiBuilder.MainAccents;
            var items = new MenuOption[labels.Length];
            // 項目の左の小さな絵（D-88 の B12）と、選んでいない項目を暗く下げる（B13）。
            MenuIcon.Shape[] shapes =
            {
                MenuIcon.Shape.Person, MenuIcon.Shape.Pads, MenuIcon.Shape.Globe, MenuIcon.Shape.Target, MenuIcon.Shape.Gear, MenuIcon.Shape.Door,
            };
            // 札の右にすべり出る小さな説明（W16。D-90。2026-11-08）。
            string[] subsJapanese = { "CPUと対戦", "1台で最大4人", "通信対戦", "練習", "設定", "終了" };
            string[] subsEnglish = { "VS CPU", "UP TO 4 ON 1 PC", "ONLINE", "PRACTICE", "SETTINGS", "EXIT GAME" };
            for (int i = 0; i < labels.Length; i++)
            {
                items[i] = MenuUiBuilder.CreateMenuItem(main, labels[i].Replace(" ", string.Empty), labels[i], anchor,
                    new Vector2(110f, -230f - i * 88f), size);
                MenuUiBuilder.AddMenuIcon(items[i], shapes[i]);
                // 白い背景の上なので、下げても濃いめに（0.5 では札が灰色になって名前が読みにくい。2026-11-08）。
                items[i].SetRecede(true, 0.82f);
                items[i].SetAccent(accents[i], true);
                MenuUiBuilder.AddTextMotion(items[i], true, subsEnglish[i], subsJapanese[i]);
                MenuUiBuilder.FitSubBesideName(items[i]);
            }
            MenuUiBuilder.CreateHint(main, "↑↓: select     Enter / A: OK     Esc / B: back", "↑↓:選択　　Enter ／ A: 決定　　Esc ／ B: 戻る");
            CreateMainBackdrop(main, items, panel, MenuUiBuilder.SlabOf(logo), hero);
            main.gameObject.SetActive(false);

            // 技の説明（F1）の技の見本（docs/23 T10-13）: 画面の外の部屋で、試合と同じ表示を絵に写す。的は STANDARD。
            SkillPreview skillPreview = SkillPreviewBuilder.Create(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig());
            CharacterSelectScreen characterSelect = CharacterSelectUiBuilder.Create(canvas.transform, skillPreview);
            StageSelectScreen stageSelect = CreateStageSelect(canvas.transform);
            OptionsScreen options = OptionsUiBuilder.Create(canvas.transform, LoadInputActions());
            ItemSelectScreen itemSelect = ItemSelectUiBuilder.Create(canvas.transform, LoadInputActions());

            CpuLevelScreen cpuLevel = CreateCpuLevel(canvas.transform, hero);
            // SINGLE・NETWORK の下のページ（docs/23 T10-2。項目が 2 つ以上になったら、メインメニューから出す）。
            SubMenuScreen singleMenu = CreateSubMenu(canvas.transform, "SingleMenu", "SINGLE", MenuAccents.Single, SingleEntries, hero);
            SubMenuScreen networkMenu = CreateSubMenu(canvas.transform, "NetworkMenu", "NETWORK", MenuAccents.Network, NetworkEntries, hero);
            // リプレイの一覧（docs/23 T10-10。SINGLE の下の REPLAYS から）。
            ReplayListScreen replays = ReplayUiBuilder.Create(canvas.transform,
                SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig()));

            var screens = canvas.gameObject.AddComponent<MenuScreens>();
            SandboxWireSceneBuilder.SetReference(screens, "_hero", hero);
            SandboxWireSceneBuilder.SetReference(screens, "_grade", CreateMenuGrade());
            SandboxWireSceneBuilder.SetReference(screens, "_cpuLevel", cpuLevel);
            SandboxWireSceneBuilder.SetReference(screens, "_singleMenu", singleMenu);
            SandboxWireSceneBuilder.SetReference(screens, "_networkMenu", networkMenu);
            SandboxWireSceneBuilder.SetReference(screens, "_replays", replays);
            SandboxWireSceneBuilder.SetReference(screens, "_characterSelect", characterSelect);
            SandboxWireSceneBuilder.SetReference(screens, "_stageSelect", stageSelect);
            SandboxWireSceneBuilder.SetReference(screens, "_optionsScreen", options);
            SandboxWireSceneBuilder.SetReference(screens, "_itemSelect", itemSelect);
            Airerage.Net.OnlineMenu online = OnlineMenuUiBuilder.Create(canvas.transform, screens, characterSelect, stageSelect, LoadOrCreateStages(),
                itemSelect, hero);
            SandboxWireSceneBuilder.SetReference(screens, "_online", online);
            // リプレイの共有（docs/23 T10-12。NETWORK の下の REPLAY SHARE）。
            Airerage.Net.ReplayShareScreen share = ReplayShareUiBuilder.Create(canvas.transform);
            SandboxWireSceneBuilder.SetReference(screens, "_replayShare", share);
            // 自分の戦績（docs/23 T10-15。NETWORK の下の PROFILE）。
            ProfileScreen profile = ProfileUiBuilder.Create(canvas.transform,
                SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig()));
            SandboxWireSceneBuilder.SetReference(screens, "_profile", profile);
            // 日替わりのミッションとショップ（docs/23 T10-28。NETWORK の下の MISSIONS & SHOP）。
            MissionShopScreen shop = MissionShopUiBuilder.Create(canvas.transform,
                SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig()));
            SandboxWireSceneBuilder.SetReference(screens, "_shop", shop);
            // ネットワークのランキング（docs/23 T10-25。NETWORK の下の RANKING）。
            RankingScreen ranking = RankingUiBuilder.Create(canvas.transform,
                SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig()), LoadOrCreateStages());
            SandboxWireSceneBuilder.SetReference(screens, "_ranking", ranking);
            // サウンドテスト（docs/23 T10-29。オプションの GENERAL の SOUND TEST）。
            SoundTestScreen soundTest = SoundTestUiBuilder.Create(canvas.transform,
                MusicAssets.LoadOrCreateCue(MusicAssets.TitleMusicPath, MusicAssets.TitleCuePath, 1f),
                MusicAssets.LoadOrCreateCue(MusicAssets.SelectMusicPath, MusicAssets.SelectCuePath, 1f),
                LoadOrCreateStages());
            SandboxWireSceneBuilder.SetReference(screens, "_soundTest", soundTest);
            // 公開の部屋の一覧と QUICK MATCH（docs/23 T10-24。NETWORK の下の QUICK MATCH・ROOM LIST）。部屋に入れたら待機所へ引き継ぐ。
            Airerage.Net.RoomListScreen roomList = RoomListUiBuilder.Create(canvas.transform);
            SandboxWireSceneBuilder.SetReference(screens, "_roomList", roomList);
            SandboxWireSceneBuilder.SetReference(roomList, "_online", online);
            // 終了の確認（いちばん手前に出すため、ほかの画面の後に作る）。
            ConfirmDialog quitDialog = MenuUiBuilder.CreateConfirmDialog(canvas.transform, "QuitConfirm", MenuAccents.Quit);
            SandboxWireSceneBuilder.SetReference(screens, "_quitDialog", quitDialog);
            // メインメニューのボタンの演出（W16 の小さな説明と B12 の項目ごとの絵を除く）を、ほかの画面のボタンにも付ける（2026-11-12 の
            // ユーザーの要望）。すでに付いているものは付け直さない。白い背景の上なので、下げても濃いめ。
            foreach (MenuOption option in canvas.GetComponentsInChildren<MenuOption>(true))
            {
                MenuUiBuilder.ApplyMainMenuEffects(option, 0.82f);
            }
            // 画面の切り替えの演出（D-87。いちばん最後の子。画面の写しはこの直前に置く）。
            RectTransform transitionLayer = MenuUiBuilder.CreateFull(canvas.transform, "Transition");
            var transition = transitionLayer.gameObject.AddComponent<ScreenTransition>();
            transition.Configure((RectTransform)canvas.transform, new[] { quitDialog.gameObject }, camera.GetComponent<MenuCameraDrift>());
            SandboxWireSceneBuilder.SetReference(screens, "_transition", transition);
            SandboxWireSceneBuilder.SetReference(online, "_transition", transition);
            SandboxWireSceneBuilder.SetReference(roomList, "_transition", transition);
            // クリックした所の火花（2026-11-07）: 画面の切り替えの写しより手前。
            MenuUiBuilder.CreateClickSparks(canvas.transform);
            SandboxWireSceneBuilder.SetReference(screens, "_title", title.gameObject);
            SandboxWireSceneBuilder.SetReference(screens, "_titleLogo", titleLogo);
            SandboxWireSceneBuilder.SetReference(screens, "_titleStage", titleStage);
            SandboxWireSceneBuilder.SetReference(screens, "_main", main.gameObject);
            string[] fields = { "_single", "_local", "_network", "_training", "_options", "_quit" };
            for (int i = 0; i < fields.Length; i++)
            {
                SandboxWireSceneBuilder.SetReference(screens, fields[i], items[i]);
            }
            Save(scene, MenuScenePath);
        }

        // 下のページの項目（鍵・名前・左の絵・札の右の小さな説明・右の説明。docs/23 T10-2）。作った機能の項目だけを並べる。
        private struct SubMenuEntry
        {
            public string Key;
            public string Label;
            public MenuIcon.Shape Icon;
            public string SubEnglish;
            public string SubJapanese;
            public string English;
            public string Japanese;
            public MenuPose Pose;

            public SubMenuEntry(string key, string label, MenuIcon.Shape icon, MenuPose pose, string subEnglish, string subJapanese, string english, string japanese)
            {
                Pose = pose;
                Key = key;
                Label = label;
                Icon = icon;
                SubEnglish = subEnglish;
                SubJapanese = subJapanese;
                English = english;
                Japanese = japanese;
            }
        }

        // メインメニューの主役の姿（docs/15 6.84）: 動きの名前・体の向き（度）・写す高さ（m）・足もとの高さ（絵の下から。割合）・右へ寄せる長さ（m）・速さ・始めるコマ。
        private static readonly MenuPose PoseRun = new MenuPose("run", 38f, 1.9f, 0.05f, 0f, 0.42f);
        private static readonly MenuPose PoseSprint = new MenuPose("run", 24f, 2.0f, 0.07f, 0.05f, 0.8f);
        private static readonly MenuPose PosePeace = new MenuPose("decided", 82f, 1.62f, -0.12f);
        private static readonly MenuPose PoseWire = new MenuPose("menu_wire", 34f, 1.85f, 0.03f);
        private static readonly MenuPose PoseFight = new MenuPose("menu_fight", 46f, 1.78f, 0.0f);
        private static readonly MenuPose PoseWatch = new MenuPose("menu_watch", 62f, 1.4f, -0.27f);
        private static readonly MenuPose PoseBye = new MenuPose("menu_bye", -34f, 1.62f, -0.12f, 0.24f);
        private static readonly MenuPose PosePoint = new MenuPose("menu_point", 82f, 1.6f, -0.12f, 0.12f);
        private static readonly MenuPose PoseWin = new MenuPose("menu_win", 66f, 1.85f, 0.0f);
        private static readonly MenuPose PoseProud = new MenuPose("menu_proud", 74f, 1.55f, -0.16f);

        /// <summary>ネットワーク対戦の接続の画面（HOST ONLINE・JOIN WITH CODE・HOST (LAN)・JOIN (LAN)・BACK）の姿。</summary>
        internal static readonly MenuPose[] ConnectPoses = { PosePoint, PosePeace, PoseProud, PoseWin, PoseBye };

        private static readonly SubMenuEntry[] SingleEntries =
        {
            new SubMenuEntry(SubMenuScreen.Tutorial, "TUTORIAL", MenuIcon.Shape.Flag, PosePoint, "BASICS", "基本操作",
                "Learn the basic controls and rules. About 3 minutes.",
                "基本操作とルールを学ぶ。所要時間は約3分。"),
            new SubMenuEntry(SubMenuScreen.VsCpu, "VS CPU", MenuIcon.Shape.Robot, PoseFight, "VS 3 CPUs", "CPU3体と対戦",
                "Fight 3 CPUs. Four levels.", "CPU3体と対戦する。強さは4段階。"),
            new SubMenuEntry(SubMenuScreen.TimeAttack, "TIME ATTACK", MenuIcon.Shape.Stopwatch, PoseSprint, "COLLECT ALL COINS", "コイン回収",
                "Collect every coin on the stage as fast as possible.",
                "ステージ上のコインをすべて集めるまでの時間を競う。"),
            new SubMenuEntry(SubMenuScreen.Replays, "REPLAYS", MenuIcon.Shape.Film, PoseProud, "WATCH / CLIP", "再生・編集",
                "Watch recent matches and best runs, and save clips.",
                "最近の試合と自己ベストの再生、クリップの保存。"),
        };

        private static readonly SubMenuEntry[] NetworkEntries =
        {
            new SubMenuEntry(SubMenuScreen.QuickMatch, "QUICK MATCH", MenuIcon.Shape.Bolt, PoseFight, "AUTO MATCH", "自動マッチング",
                "Join a public room automatically, or open one if none is available.",
                "公開ルームに自動で参加する。なければ作成する。"),
            new SubMenuEntry(SubMenuScreen.RoomList, "ROOM LIST", MenuIcon.Shape.List, PosePoint, "PUBLIC ROOMS", "公開ルーム",
                "Browse and join public rooms, or open your own.",
                "公開ルームを一覧から選んで参加する。作成もできる。"),
            new SubMenuEntry(SubMenuScreen.OnlineMatch, "ONLINE MATCH", MenuIcon.Shape.Signal, PosePeace, "JOIN CODE / LAN", "参加コード・LAN",
                "Play with friends using a join code or LAN. Up to 8 players.", "参加コードかLANでフレンドと対戦する。最大8人。"),
            new SubMenuEntry(SubMenuScreen.Ranking, "RANKING", MenuIcon.Shape.Podium, PoseWin, "TIMES / RANKED", "記録・ランク",
                "Time Attack records and ranked standings.",
                "タイムアタックの記録と、ランク戦の順位を見る。"),
            new SubMenuEntry(SubMenuScreen.ReplayShare, "REPLAY SHARE", MenuIcon.Shape.Share, PoseWatch, "SEND / RECEIVE", "送信・受信",
                "Send and receive replays with a share code.",
                "共有コードを使って、フレンドとリプレイを送受信する。"),
            new SubMenuEntry(SubMenuScreen.Profile, "PROFILE", MenuIcon.Shape.Person, PoseProud, "CAREER STATS", "戦績",
                "View your stats, achievements and player card.",
                "戦績と実績の確認、プレイヤーカードの設定。"),
            new SubMenuEntry(SubMenuScreen.Shop, "MISSIONS & SHOP", MenuIcon.Shape.Bag, PosePeace, "DAILY / SHOP", "デイリー・交換",
                "Earn points from daily missions and spend them on card designs, titles, colors and music.",
                "ミッションのポイントを、カードの背景や曲と交換する。"),
        };

        // メインメニューの下のページ（docs/23 T10-2）: メインメニューと同じ白い背景・左上の見出し・斜めの札（››› と札の右の小さな説明・左の絵・
        // 選んでいない札は暗く下げる）と、右の主役（大きな名前とキャラクター）と説明の札（MainMenuBackdrop）。札の色はすべて親の項目の色。
        private static SubMenuScreen CreateSubMenu(Transform canvas, string name, string title, Color accent, SubMenuEntry[] entries, MenuHero hero)
        {
            RectTransform page = MenuUiBuilder.CreateFull(canvas, name);
            MainMenuPanel panel = MenuUiBuilder.CreateWhitePanel(page, "Side", Vector2.zero, new Vector2(0.42f, 1f), title, accent);
            UnityEngine.UI.Text heading = MenuUiBuilder.CreateText(page, "Title", title, 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -60f), new Vector2(700f, 90f), MenuUiBuilder.Ink, false);
            MenuUiBuilder.StyleTitle(heading, accent);
            var options = new MenuOption[entries.Length];
            var keys = new string[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                keys[i] = entries[i].Key;
                options[i] = MenuUiBuilder.CreateMenuItem(page, entries[i].Label.Replace(" ", string.Empty), entries[i].Label, new Vector2(0f, 1f),
                    new Vector2(110f, -230f - i * 88f), new Vector2(560f, 72f));
                MenuUiBuilder.AddMenuIcon(options[i], entries[i].Icon);
                options[i].SetRecede(true, 0.82f);
                options[i].SetAccent(accent, true);
                MenuUiBuilder.AddTextMotion(options[i], true, entries[i].SubEnglish, entries[i].SubJapanese);
                MenuUiBuilder.FitSubBesideName(options[i]);
            }
            MenuUiBuilder.CreateHint(page, "↑↓: select     Enter / A: OK     Esc / B: back", "↑↓:選択　　Enter ／ A: 決定　　Esc ／ B: 戻る");
            CreateMenuBackdrop(page, options, panel, MenuUiBuilder.SlabOf(heading), Array.ConvertAll(entries, e => e.English),
                Array.ConvertAll(entries, e => e.Japanese), hero, Array.ConvertAll(entries, e => e.Pose));
            var screen = page.gameObject.AddComponent<SubMenuScreen>();
            screen.Configure(keys, options);
            page.gameObject.SetActive(false);
            return screen;
        }

        /// <summary>
        /// メインメニューの大きな名前の前に、キャラクターの 3D モデルを立たせるか。今はしない: 3D モデルが STORM RUNNER だけの間は、1 人だけが目立ちすぎる
        /// （ユーザーの指示、2026-12-31。docs/15 6.86）。戻すときは true にして、Menu のシーンを組み立て直す。
        /// </summary>
        public static readonly bool ShowsHeroModel = false;

        // メインメニューの主役（docs/15 6.84）: 右いっぱいの大きな名前の前に、キャラクターの 3D モデル。モデルの形を墨で塗った影を、左下へずらして敷く（切り絵）。
        private static MenuHero CreateHero(Transform canvas, CharacterRoster roster)
        {
            RectTransform root = MenuUiBuilder.CreateFull(canvas, "Hero");
            var word = MenuUiBuilder.CreateFull(root, "Word").gameObject.AddComponent<MenuHeroWord>();
            word.raycastTarget = false;
            word.Configure(0.42f);
            SelectModelStage stage = null;
            if (ShowsHeroModel)
            {
                UnityEngine.UI.RawImage shadow = CreateHeroPicture(root, "Silhouette", new Vector2(-16f, -12f), Skin.Ink);
                UnityEngine.UI.RawImage picture = CreateHeroPicture(root, "Model", Vector2.zero, Color.white);
                stage = SelectModelStageBuilder.CreateHero(picture, shadow);
            }
            CharacterConfigAsset standIn = roster.Characters.First(c => c.Costume == CharacterCostume.StormRunner);
            var hero = root.gameObject.AddComponent<MenuHero>();
            hero.Configure(word, stage, roster, standIn);
            return hero;
        }

        // モデルを写した絵（画面の高さいっぱい。真ん中は画面の右から 3 割）。
        private static UnityEngine.UI.RawImage CreateHeroPicture(Transform parent, string name, Vector2 offset, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(1240f, 0f);
            rect.anchoredPosition = new Vector2(-575f, 0f) + offset;
            var image = go.AddComponent<UnityEngine.UI.RawImage>();
            image.color = color;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        // 後ろのステージを画面の色 1 色で写す処理（MenuGrade）。ステージの仕上げの画面処理（D-97 の V13）より後に重ねる。
        private static MenuGrade CreateMenuGrade()
        {
            var go = new GameObject("MenuGrade");
            var volume = go.AddComponent<UnityEngine.Rendering.Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.weight = 0f;
            return go.AddComponent<MenuGrade>();
        }

        // メインメニューの背景の連動（D-88 の B7。ユーザーの選択、2026-11-07）: 右側に、選んでいる項目の大きな名前とキャラクター（MenuHero。2026-12-26 からは
        // 見出しの札の代わり）と説明の札。左の面の後ろ（ロゴと項目より奥）に置く。
        private static void CreateMainBackdrop(RectTransform main, MenuOption[] items, MainMenuPanel panel, HeadingSlab logo, MenuHero hero)
        {
            string[] english =
            {
                "Tutorial, CPU battles, Time Attack and replays.",
                "Play on one PC. Up to 4 players, or 8 with CPUs.",
                "Play online or over LAN. Up to 8 players.",
                "Practice freely with any character and stage.",
                "Change sound, display, controls and rules.",
                "Exit the game.",
            };
            string[] japanese =
            {
                "チュートリアル、CPU戦、タイムアタック、リプレイ。",
                "1台のPCで対戦する。最大4人、CPUを含めて8人まで。",
                "オンラインかLANで対戦する。最大8人。",
                "キャラクターとステージを選んで、自由に練習する。",
                "サウンド、画面、操作、ルールの設定。",
                "ゲームを終了する。",
            };
            CreateMenuBackdrop(main, items, panel, logo, english, japanese, hero, new[] { PoseRun, PosePeace, PoseWire, PoseFight, PoseWatch, PoseBye });
        }

        // メインメニューと下のページの右側（選んでいる項目の大きな名前・キャラクターの姿と、右下の説明の札。MainMenuBackdrop）。
        internal static void CreateMenuBackdrop(RectTransform page, MenuOption[] items, MainMenuPanel panel, HeadingSlab logo, string[] english,
            string[] japanese, MenuHero hero, MenuPose[] poses)
        {
            RectTransform root = MenuUiBuilder.CreateFull(page, "Backdrop");
            root.SetSiblingIndex(1);
            // 説明は右下の説明の札（白地に黒の文字。裏の札は項目の色。2026-11-08。主役の足もとに重ねる。2026-12-26）。
            DescriptionPlate description = MenuUiBuilder.CreateDescriptionPlate(root, "DescriptionPlate", new Vector2(1f, 0f),
                new Vector2(-84f, 196f), 900f, 28);
            var backdrop = page.gameObject.AddComponent<MainMenuBackdrop>();
            backdrop.Configure(items, english, japanese, null, description, panel, logo, page.GetComponentInChildren<HintBar>(true), hero, poses);
        }

        // シングルモードの CPU の強さ（docs/16 T7-2）: 左に EASY・NORMAL・HARD・HELL の札（CpuLevel の順）、右に主役（強いほど近くに写す）と説明。
        private static CpuLevelScreen CreateCpuLevel(Transform canvas, MenuHero hero)
        {
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "CpuLevel");
            // 左はメインメニューと同じ白い背景（帯は SINGLE の色）、見出しは黒（2026-11-08）。
            MainMenuPanel side = MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, new Vector2(0.42f, 1f), "CPU LEVEL", MenuAccents.Single);
            UnityEngine.UI.Text title = MenuUiBuilder.CreateText(panel, "Title", "CPU LEVEL", 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -60f), new Vector2(1200f, 90f), MenuUiBuilder.Ink, false);
            MenuUiBuilder.StyleTitle(title, MenuAccents.Single);
            string[] labels = System.Array.ConvertAll(System.Enum.GetNames(typeof(Airerage.Core.Ai.CpuLevel)), n => n.ToUpperInvariant());
            var options = new MenuOption[labels.Length];
            var poses = new MenuPose[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                poses[i] = PoseFight;
                poses[i].View = Mathf.Lerp(1.95f, 1.2f, i / (labels.Length - 1f));
                poses[i].Foot = Mathf.Lerp(0.06f, -0.4f, i / (labels.Length - 1f));
                MenuOption option = MenuUiBuilder.CreateMenuItem(panel, $"Level{labels[i]}", labels[i], new Vector2(0f, 1f),
                    new Vector2(110f, -230f - i * 88f), new Vector2(560f, 72f));
                // 選んでいない項目は暗く下げる（D-88 の B13。白い背景の上なので濃いめに）。名前の前の「›››」（W17）。
                option.SetRecede(true, 0.82f);
                option.SetAccent(MenuAccents.Single, true);
                MenuUiBuilder.AddTextMotion(option, true);
                options[i] = option;
            }
            MenuUiBuilder.CreateHint(panel, "↑↓: select     Enter / A: OK     Esc / B: back", "↑↓:選択　　Enter ／ A: 決定　　Esc ／ B: 戻る");
            // 説明はどの強さでも同じ。
            CreateMenuBackdrop(panel, options, side, MenuUiBuilder.SlabOf(title),
                Array.ConvertAll(labels, l => "Fight 3 CPUs. Their characters are random."),
                Array.ConvertAll(labels, l => "CPU3体と対戦する。CPUのキャラクターはランダム。"), hero, poses);
            var screen = panel.gameObject.AddComponent<CpuLevelScreen>();
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_options", options);
            panel.gameObject.SetActive(false);
            return screen;
        }

        // ステージ選択（docs/15 T6-4）: 左にステージの札を 2 列に並べ（ステージが増えたので。2026-10-26）、右にカーソルのあるステージの
        // 名前と説明（ステージの色の帯）。札の左端に、RANDOM で選ぶかのチェック（オプションの RANDOM STAGES のときだけ出す）。
        private const float StagePanel = 0.58f;

        private static StageSelectScreen CreateStageSelect(Transform canvas)
        {
            StageCatalog catalog = LoadOrCreateStages();
            RectTransform panel = MenuUiBuilder.CreateFull(canvas, "StageSelect");
            // 左はメインメニューと同じ白い背景（帯はカーソルのステージの色）、見出しは黒（2026-11-08）。
            MainMenuPanel side = MenuUiBuilder.CreateWhitePanel(panel, "Side", Vector2.zero, new Vector2(StagePanel, 1f), "STAGE SELECT", MenuAccents.Random);
            MenuUiBuilder.StyleTitle(MenuUiBuilder.CreateText(panel, "Title", "STAGE SELECT", 64, FontStyle.BoldAndItalic, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(90f, -60f), new Vector2(1200f, 90f), MenuUiBuilder.Ink, false), MenuAccents.Random);
            // 札はスクロールの中身に入れる（並びは実行中に StageSelectScreen.Layout が決める。カーソルの札が見える所まで動く。2026-11-06）。
            // 札の左の縁を見出しの 1 文字目の線にそろえるため、スクロールの左端は 64（チェックの箱が切れないように。2026-11-08）。
            var scrollPosition = new Vector2(64f, -190f);
            var scrollSize = new Vector2(900f, 690f);
            RectTransform content = OnlineMenuUiBuilder.CreateScrollArea(panel, scrollPosition, scrollSize, out UnityEngine.UI.ScrollRect scroll, -1f, StagePanel);
            scroll.name = "StageScroll";
            scroll.gameObject.AddComponent<ScrollToSelection>();
            // 画面の切り替えで、札を 1 枚ずつ動かす（D-87）。
            scroll.gameObject.AddComponent<TransitionGroup>();
            content.gameObject.AddComponent<TransitionGroup>();
            // RANDOM STAGES の、すべてにチェック ／ すべて外す（いちばん上）と DONE（スクロールの下）。
            MenuOption checkAll = CreateStagePlate(content, "CheckAll", "CHECK ALL");
            MenuOption uncheckAll = CreateStagePlate(content, "UncheckAll", "UNCHECK ALL");
            var options = new Object[catalog.Count];
            var stages = new Object[catalog.Count];
            var checkBoxes = new Object[catalog.Count];
            var checkMarks = new Object[catalog.Count];
            for (int i = 0; i < catalog.Count; i++)
            {
                StageDefinition stage = catalog.Get(i);
                stages[i] = stage;
                MenuOption option = CreateStagePlate(content, $"Stage{i + 1}", stage.DisplayName);
                // 札の縁と裏の札は、ステージのイメージカラー（2026-11-08）。
                option.SetAccent(new Color(stage.Color.r, stage.Color.g, stage.Color.b, 1f), true);
                options[i] = option;
                CreateStageCheck(option.transform, out GameObject box, out GameObject mark);
                // 選んで札が右へ動いても、チェックの箱は動かさない（押しやすいように）。
                option.SetPinned((RectTransform)box.transform);
                checkBoxes[i] = box;
                checkMarks[i] = mark;
            }
            // 最後に RANDOM（ユーザーの要望、2026-10-19）。
            MenuOption random = CreateStagePlate(content, "Random", "RANDOM");
            random.SetAccent(MenuAccents.Random, true);
            MenuOption done = CreateStagePlate(panel, "Done", "DONE");
            // 札の左端（見出しの 1 文字目の線。StageSelectScreen の札の並びと同じ）にそろえる（2026-11-08）。
            ((RectTransform)done.transform).anchoredPosition = new Vector2(scrollPosition.x + StageSelectScreen.PlateLeft, scrollPosition.y - scrollSize.y - 16f);
            // 名前は右の見出しの札（白地に黒の文字、縁と裏の札はステージのイメージカラー。帯はやめた。2026-11-08）。説明は出さない
            // （2026-11-26 の要望: 右の説明を消してステージの名前だけに）。左の面が細くなる、画面の右の下に置く。
            HeadingPlate heading = MenuUiBuilder.CreateHeadingPlate(panel, "Heading", 0f, 176f, 148f, 84, 1020f, 54f);
            // 案内は、見出しとスクロールの上の端の間（アイテムを選ぶ画面と同じ。2026-11-06）。
            UnityEngine.UI.Text note = AccentTint.MarkOnWhite(MenuUiBuilder.CreateText(panel, "Note", string.Empty, 24, FontStyle.BoldAndItalic,
                TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(MenuUiBuilder.TitleLeft, -148f), new Vector2(900f, 38f), MenuUiBuilder.Accent, false));
            note.font = GameFonts.JapaneseBold;
            MenuUiBuilder.CreateHint(panel, "↑↓←→: select     Enter / A: OK     Esc / B: back", "↑↓←→:選択　　Enter ／ A: 決定　　Esc ／ B: 戻る");

            var screen = panel.gameObject.AddComponent<StageSelectScreen>();
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_options", options);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_stages", stages);
            SandboxWireSceneBuilder.SetReference(screen, "_heading", heading);
            SandboxWireSceneBuilder.SetReference(screen, "_panel", side);
            SandboxWireSceneBuilder.SetReference(screen, "_note", note);
            SandboxWireSceneBuilder.SetReference(screen, "_random", random);
            SandboxWireSceneBuilder.SetReference(screen, "_content", content);
            SandboxWireSceneBuilder.SetReference(screen, "_checkAll", checkAll);
            SandboxWireSceneBuilder.SetReference(screen, "_uncheckAll", uncheckAll);
            SandboxWireSceneBuilder.SetReference(screen, "_done", done);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_checkBoxes", checkBoxes);
            SandboxWireSceneBuilder.SetReferenceArray(screen, "_checkMarks", checkMarks);
            panel.gameObject.SetActive(false);
            return screen;
        }

        // ステージの札（2 列。位置は実行中に StageSelectScreen.Layout が決める）。上下左右の移動は、並びから決める（Automatic）。
        private static MenuOption CreateStagePlate(RectTransform parent, string name, string label)
        {
            MenuOption option = MenuUiBuilder.CreateMenuItem(parent, name, label, new Vector2(0f, 1f), Vector2.zero, new Vector2(360f, 64f));
            option.LabelText.fontSize = 28;
            UnityEngine.UI.Button button = option.Button;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Automatic };
            return option;
        }

        // 札の左端のチェック（白い枠の箱と、付いているときの印。印は画面のイメージカラー）。
        internal static void CreateStageCheck(Transform plate, out GameObject box, out GameObject mark)
        {
            box = new GameObject("Check", typeof(RectTransform));
            box.transform.SetParent(plate, false);
            var rect = (RectTransform)box.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-2f, 0f);
            rect.sizeDelta = new Vector2(38f, 36f);
            // 白い札の後ろに墨の縁、付いているときは画面の色の面にチェックの印（docs/15 6.84）。
            var frame = box.AddComponent<SlantedPlate>();
            frame.Configure(Skin.Lean, 4f, Color.white, Skin.Ink);
            RectTransform inner = MenuUiBuilder.CreateFull(rect, "Mark");
            var check = inner.gameObject.AddComponent<CheckTick>();
            check.raycastTarget = false;
            check.color = MenuUiBuilder.Accent;
            AccentTint.Mark(check);
            mark = check.gameObject;
            box.SetActive(false);
        }

        // 試合へ入るときの黒い帯（D-87 の T10。いつも読み込む App のシーンに置き、ほかの画面より手前に出す）。
        private static ScreenCurtain CreateCurtain(GameFlow flow)
        {
            Canvas canvas = MenuUiBuilder.CreateCanvas("Curtain", 900);
            Object.DestroyImmediate(canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>());
            RectTransform root = MenuUiBuilder.CreateFull(canvas.transform, "Bars");
            var bars = root.gameObject.AddComponent<CurtainGraphic>();
            // ゲートの合わせ目の札の文字（ステージの名前と日本語の名前。D-99 の T12）。
            UnityEngine.UI.Text label = MenuUiBuilder.CreateText(root, "Label", string.Empty, 66, FontStyle.Normal, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(720f, 90f), MenuUiBuilder.Ink, false);
            label.font = GameFonts.LatinBlack;
            // 長い名前（ORBITAL STATION など）も札に収める。
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 30;
            label.resizeTextMaxSize = 66;
            UnityEngine.UI.Text sub = MenuUiBuilder.CreateText(root, "Sub", string.Empty, 28, FontStyle.Bold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(720f, 44f), MenuUiBuilder.InkSoft, false);
            sub.font = GameFonts.JapaneseBold;
            var curtain = canvas.gameObject.AddComponent<ScreenCurtain>();
            curtain.Configure(root.gameObject, bars, label, sub);
            CreateLoadingTip(root, curtain, bars, flow);
            root.gameObject.SetActive(false);
            return curtain;
        }

        // ロード中のヒント（docs/23 T10-20。A-8）: ゲートの札の下の墨の札（左と下の縁がステージの色）に、「TIP // 何の話か」と 2 行までの文。
        private static void CreateLoadingTip(RectTransform root, ScreenCurtain curtain, CurtainGraphic bars, GameFlow flow)
        {
            var center = new Vector2(0.5f, 0.5f);
            var topLeft = new Vector2(0f, 1f);
            var panelObject = new GameObject("LoadingTip", typeof(RectTransform));
            panelObject.transform.SetParent(root, false);
            var panel = (RectTransform)panelObject.transform;
            panel.anchorMin = center;
            panel.anchorMax = center;
            panel.pivot = center;
            panel.anchoredPosition = new Vector2(0f, -224f);
            panel.sizeDelta = new Vector2(1180f, 126f);
            var group = panelObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            // 左の端から伸びる墨の札（大きさは panel と同じ。伸ばすので、支点は左の端）。
            RectTransform plateRect = MenuUiBuilder.CreateFull(panel, "Plate");
            plateRect.pivot = new Vector2(0f, 0.5f);
            var plate = plateRect.gameObject.AddComponent<SlantedPlate>();
            plate.raycastTarget = false;
            plate.Configure(Skin.Lean, 0f, Skin.Ink, Color.clear);
            plate.ConfigureBack(0f, new Vector2(-9f, -9f));
            plate.ConfigureItem(0f, Vector2.zero, "TIP");
            plate.BackColor = MenuUiBuilder.Accent;
            UnityEngine.UI.Text tag = MenuUiBuilder.CreateText(panel, "Tag", "TIP", 22, FontStyle.Bold, TextAnchor.MiddleLeft, topLeft,
                new Vector2(74f, -12f), new Vector2(1000f, 30f), MenuUiBuilder.Accent, false);
            tag.font = GameFonts.LatinBold;
            UnityEngine.UI.Text body = MenuUiBuilder.CreateText(panel, "Body", string.Empty, 28, FontStyle.Normal, TextAnchor.UpperLeft, topLeft,
                new Vector2(66f, -46f), new Vector2(1040f, 72f), Color.white, false);
            body.font = GameFonts.Japanese;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 0.95f;
            // 句読点を行の頭に置かずに折り返す。
            body.gameObject.AddComponent<LineBreakText>();
            var view = panelObject.AddComponent<LoadingTipView>();
            view.Configure(curtain, bars, flow, SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig()),
                group, panel, plate, tag, body);
        }

        private static void BuildApp()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StageCatalog catalog = LoadOrCreateStages();
            var flow = new GameObject("GameFlow").AddComponent<GameFlow>();
            SandboxWireSceneBuilder.SetReference(flow, "_stages", catalog);
            SandboxWireSceneBuilder.SetReference(flow, "_tutorialStage", LoadOrCreateTutorialStage());
            SandboxWireSceneBuilder.SetReference(flow, "_curtain", CreateCurtain(flow));
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            // 画面の切り替えと試合へ入る黒い帯の間、選択と決定を止める仕組み（D-87）。
            events.AddComponent<NavigationGate>();
            var module = events.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
            // 背景を押しても選んでいる項目を外さない（外れると Esc ／ B の「戻る」が効かない。2026-11-06）。外れたときは選び直す。
            module.deselectOnBackgroundClick = false;
            events.AddComponent<SelectionKeeper>();
            // 日本語入力（IME）は文字の入力欄に入力している間だけ有効にする（左上に IME の窓が出ないように。2026-11-16）。
            events.AddComponent<ImeGuard>();
            // 字体の絵が作り直されたら、出ているすべての文字を描き直させる（文字が白い四角になる不具合の守り。2026-11-17）。
            events.AddComponent<FontRebuildGuard>();
            // 止まったときの見張り（どの段階で止まったかをログに書く。2026-11-17 の指摘: ウインドウを戻すと同時に Esc を押すと止まる）。
            events.AddComponent<Airerage.Runtime.DebugTools.HangWatchdog>();
            // メニューの効果音（決定した直後に画面のシーンを外しても途切れないよう、いつも読み込むシーンに置く）。
            // タイトルとキャラクターの決定は音声ファイル（docs/18 4.3）。
            var sounds = new GameObject("UiSounds").AddComponent<UiSounds>();
            SandboxWireSceneBuilder.SetReference(sounds, "_titleStartOverride", MusicAssets.LoadSe(MusicAssets.TitleStartSePath));
            SandboxWireSceneBuilder.SetReference(sounds, "_characterDecideOverride", MusicAssets.LoadSe(MusicAssets.CharacterDecideSePath));
            // カーソル（ダイヤルのカチッ）とボタンの決定も音声ファイル（2026-11-07。docs/18 4.18）。
            SandboxWireSceneBuilder.SetReference(sounds, "_moveOverride", MusicAssets.LoadSe(MusicAssets.UiCursorSePath));
            SandboxWireSceneBuilder.SetReference(sounds, "_confirmOverride", MusicAssets.LoadSe(MusicAssets.UiConfirmSePath));
            // 画面を進む風と戻る風（2026-11-07。docs/18 4.19）。
            SandboxWireSceneBuilder.SetReference(sounds, "_whooshOverride", MusicAssets.LoadSe(MusicAssets.UiWhooshSePath));
            SandboxWireSceneBuilder.SetReference(sounds, "_whooshBackOverride", MusicAssets.LoadSe(MusicAssets.UiWhooshBackSePath));
            // メニューの BGM（タイトルの曲と、キャラクター・ステージの選択の曲。ループの位置は曲のファイルのタグから。docs/18 6 章）。
            // 2 曲のラウドネスはそろっている（-16 LUFS ほど）ので、曲ごとの音量はどちらも 1。
            var music = new GameObject("MusicPlayer").AddComponent<MusicPlayer>();
            SandboxWireSceneBuilder.SetReference(music, "_menuMusic",
                MusicAssets.LoadOrCreateCue(MusicAssets.TitleMusicPath, MusicAssets.TitleCuePath, 1f));
            SandboxWireSceneBuilder.SetReference(music, "_selectMusic",
                MusicAssets.LoadOrCreateCue(MusicAssets.SelectMusicPath, MusicAssets.SelectCuePath, 1f));
            // ネットワーク対戦の接続（メニューと試合のシーンをまたいで保つ。T6-7）。
            var connection = new GameObject("OnlineConnection").AddComponent<Airerage.Net.OnlineConnection>();
            SandboxWireSceneBuilder.SetReference(connection, "_roster",
                SandboxWireSceneBuilder.LoadOrCreateCharacterRoster(SandboxWireSceneBuilder.LoadOrCreateCharacterConfig()));
            // ネットワークのランキング（タイムアタックの結果・RANKING の画面・ランク戦が使う。docs/23 T10-25）。
            new GameObject("RankingService").AddComponent<Airerage.Net.RankingService>();
            Save(scene, AppScenePath);
        }

        /// <summary>ステージの設定と一覧（アスレチック、追加のステージの順）。値はビルドのたびにここの値で作り直す。</summary>
        internal static StageCatalog LoadOrCreateStages()
        {
            SandboxWireSceneBuilder.EnsureFolder(StageFolder);
            var stages = new List<StageDefinition>
            {
                LoadOrCreateStage(AthleticStageAssetPath, "ATHLETIC", Path.GetFileNameWithoutExtension(AthleticStagePath),
                    "A sky course with jump pads, updrafts and boost rings.", "ジャンプ台、上昇気流、加速リングのある空中コース。", new Color(0.35f, 0.85f, 1f)),
            };
            stages[0].SetNameJa(StageNameJa("Athletic"));
            foreach (StageLayout layout in StageSceneBuilder.Layouts)
            {
                StageDefinition stage = LoadOrCreateStage($"{StageFolder}/{layout.Id}.asset", layout.DisplayName, layout.SceneName,
                    layout.Description, layout.DescriptionJa, layout.Color);
                stage.SetNameJa(StageNameJa(layout.Id));
                // ステージの曲（ループの位置は曲のファイルのタグから。docs/18 6 章）。曲ごとの音量は 1（ファイルの大きさのまま）。
                stage.SetMusic(string.IsNullOrEmpty(layout.Music)
                    ? null
                    : MusicAssets.LoadOrCreateCue(MusicAssets.StageMusicPath(layout.Music), MusicAssets.StageCuePath(layout.Music), 1f));
                stages.Add(stage);
            }

            var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>(StageCatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<StageCatalog>();
                AssetDatabase.CreateAsset(catalog, StageCatalogPath);
            }
            catalog.Configure(stages.ToArray());
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        // チュートリアル専用のステージの設定（一覧 StageCatalog には入れない。docs/23 6.30）。
        private static StageDefinition LoadOrCreateTutorialStage()
        {
            StageLayout layout = StageSceneBuilder.Tutorial;
            StageDefinition stage = LoadOrCreateStage($"{StageFolder}/{layout.Id}.asset", layout.DisplayName, layout.SceneName, layout.Description,
                layout.DescriptionJa, layout.Color);
            stage.SetNameJa(StageNameJa(layout.Id));
            EditorUtility.SetDirty(stage);
            return stage;
        }

        // 試合の始まりの演出で、ステージの名前の下に小さく出す日本語の名前（D-98。2026-11-17）。
        private static string StageNameJa(string id)
        {
            switch (id)
            {
                case "Athletic": return "空のアスレチック";
                case "CityDay": return "昼のビル街";
                case "CityNight": return "夜のビル街";
                case "Volcano": return "火口";
                case "SnowSea": return "雪原と海";
                case "SpaceStation": return "宇宙ステーション";
                case "Lab": return "秘密の研究所";
                case "Kitchen": return "お菓子のキッチン";
                case "Manor": return "吸血鬼の館";
                case "Stadium": return "嵐の陸上競技場";
                case "Wharf": return "凍てつく埠頭";
                case "Alley": return "路地裏と下水道";
                case "Forest": return "秋の森";
                case "Aquarium": return "夜の水族館";
                case "Yashiki": return "からくり屋敷";
                case "Tutorial": return "チュートリアル";
                default: return string.Empty;
            }
        }

        private static StageDefinition LoadOrCreateStage(string path, string displayName, string sceneName, string description, string descriptionJa,
            Color color)
        {
            var stage = AssetDatabase.LoadAssetAtPath<StageDefinition>(path);
            if (stage == null)
            {
                stage = ScriptableObject.CreateInstance<StageDefinition>();
                AssetDatabase.CreateAsset(stage, path);
            }
            stage.Configure(displayName, sceneName, description, descriptionJa, color);
            EditorUtility.SetDirty(stage);
            return stage;
        }

        // ビルドの設定のシーンの順を整える（App を最初に。テンプレートの SampleScene は外す。ファイルは消さない）。
        private static void ArrangeBuildSettings()
        {
            var ordered = new List<EditorBuildSettingsScene>();
            foreach (string path in BuildOrder)
            {
                ordered.Add(new EditorBuildSettingsScene(path, true));
            }
            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing.path != SampleScenePath && Array.IndexOf(BuildOrder, existing.path) < 0)
                {
                    ordered.Add(existing);
                }
            }
            EditorBuildSettings.scenes = ordered.ToArray();
        }

        private static InputActionAsset LoadInputActions()
        {
            var inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(SandboxWireSceneBuilder.InputActionsPath);
            if (inputActions == null)
            {
                throw new InvalidOperationException($"入力アクションのアセットがない: {SandboxWireSceneBuilder.InputActionsPath}");
            }
            return inputActions;
        }

        private static void Save(Scene scene, string path)
        {
            SandboxWireSceneBuilder.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                throw new InvalidOperationException($"シーンを保存できなかった: {path}");
            }
            SandboxWireSceneBuilder.AddToBuildSettings(path);
        }
    }
}
