using System;
using System.Collections.Generic;
using System.IO;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.DebugTools;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Airerage.Editor
{
    /// <summary>
    /// ワイヤー移動の検証用シーン（Sandbox_Wire）を作る。地形の配置はこのコードで決め、シーンは生成物として扱う。
    /// 調整値のアセットとマテリアルは、すでにあれば作り直さない（調整した値を消さないため）。
    ///
    /// バッチモードでの実行:
    ///   Unity -batchmode -nographics -quit -projectPath . -executeMethod Airerage.Editor.SandboxWireSceneBuilder.Build
    /// </summary>
    public static class SandboxWireSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Sandbox_Wire.unity";
        public const string CharacterConfigPath = "Assets/_Project/Data/Characters/DefaultCharacter.asset";
        public const string CharacterRosterPath = "Assets/_Project/Data/Characters/CharacterRoster.asset";
        public const string RiskTakerPath = "Assets/_Project/Data/Characters/RiskTaker.asset";
        public const string StormRunnerPath = "Assets/_Project/Data/Characters/StormRunner.asset";
        public const string SpaceTravelerPath = "Assets/_Project/Data/Characters/SpaceTraveler.asset";
        public const string PastryChefPath = "Assets/_Project/Data/Characters/PastryChef.asset";
        public const string SoldererPath = "Assets/_Project/Data/Characters/Solderer.asset";
        public const string ThiefPath = "Assets/_Project/Data/Characters/Thief.asset";
        public const string JuggernautPath = "Assets/_Project/Data/Characters/Juggernaut.asset";
        public const string InputActionsPath = "Assets/_Project/Input/AirerageControls.inputactions";
        private const string MaterialFolder = "Assets/_Project/Materials";
        internal const string AimShaderName = "Airerage/AimIndicatorOverlay";
        private const string AimMaterialName = "AimIndicatorOverlay";

        // 地形の奥行き（見た目のため）。キャラクターの奥行きより大きければよい。
        private const float TerrainDepth = 4f;

        internal readonly struct TerrainBox
        {
            public readonly string Name;
            public readonly Vector2 Min;
            public readonly Vector2 Max;
            public readonly bool Attachable;

            /// <summary>階段の 1 段（StairStep。歩いて乗り越える）。</summary>
            public readonly bool Step;

            /// <summary>
            /// ワイヤーが刺さる箱の正面にオレンジの縁（AttachableGlow）を付けるか。箱の見た目を外して形の違う飾りで描くステージ（からくり屋敷）は
            /// 付けない（縁が飾りの形と合わず宙に浮く。刺さるかは照準の LOCK で分かる）。
            /// </summary>
            public readonly bool Glow;

            public TerrainBox(string name, float minX, float minY, float maxX, float maxY, bool attachable = false, bool step = false, bool glow = true)
            {
                Name = name;
                Min = new Vector2(minX, minY);
                Max = new Vector2(maxX, maxY);
                Attachable = attachable;
                Step = step;
                Glow = glow;
            }
        }

        // 検証用アリーナ（docs/06_prototype_plan.md T1-8）。横 120m（x = -60〜60）、高さ 30m。
        // 中央のスタートから、左（足場渡り）・右（細い壁越え）・上（空中）の3コースに分かれる。左端は天井の低い通路。
        // 配置は現在の移動とワイヤーの仮の値（ジャンプ 2.4m＋空中ジャンプ、ワイヤーの最大長 12m）で届くように決めた。
        private static readonly TerrainBox[] Terrain =
        {
            // 外枠（天井は接続できる）
            new TerrainBox("Ground", -60f, -1f, 60f, 0f),
            new TerrainBox("Ceiling", -60f, 30f, 60f, 31f, attachable: true),
            new TerrainBox("WallLeft", -61f, -1f, -60f, 31f),
            new TerrainBox("WallRight", 60f, -1f, 61f, 31f),

            // 左「Platforms」: 幅 1〜2m の足場の連なり（接続できる）。下を歩けるよう、いちばん低い足場の下面は 2.2m。
            new TerrainBox("Platform1", -7.5f, 2.2f, -5.5f, 2.6f, attachable: true),
            new TerrainBox("Platform2", -12f, 3.6f, -10.5f, 4f, attachable: true),
            new TerrainBox("Platform3", -16.5f, 5f, -15.5f, 5.4f, attachable: true),
            new TerrainBox("Platform4", -21f, 6.2f, -19.5f, 6.6f, attachable: true),
            new TerrainBox("Platform5", -26f, 7.6f, -25f, 8f, attachable: true),
            new TerrainBox("Platform6", -31f, 9f, -29.5f, 9.4f, attachable: true),
            new TerrainBox("PlatformGoal", -36f, 10.4f, -33f, 10.8f, attachable: true),

            // 右「Walls」: 厚さ 0.2〜0.5m・高さ 8m の細い壁（接続できない）と、上の梁（接続できる）。
            new TerrainBox("WallsBeam", 6f, 12f, 32f, 13f, attachable: true),
            new TerrainBox("ThinWall1", 10f, 0f, 10.2f, 8f),
            new TerrainBox("ThinWall2", 16f, 0f, 16.3f, 8f),
            new TerrainBox("ThinWall3", 22f, 0f, 22.5f, 8f),
            new TerrainBox("ThinWall4", 28f, 0f, 28.2f, 8f),

            // 上「Air」: 空中の障害物（接続できる）と、高さ 24m のゴールの足場。
            new TerrainBox("AirBlock1", 3f, 8f, 5f, 8.5f, attachable: true),
            new TerrainBox("AirBlock2", -6f, 13f, -4f, 13.5f, attachable: true),
            new TerrainBox("AirBlock3", 2f, 18f, 4f, 18.5f, attachable: true),
            new TerrainBox("AirGoal", -2f, 24f, 2f, 24.5f, attachable: true),

            // 左端: 天井の低い通路（引っかかりの確認用。計測はしない）。すき間は 0.2m と 0.1m（キャラクターの高さは 1.8m）。
            new TerrainBox("CorridorCeilingHigh", -58f, 2f, -50f, 3f),
            new TerrainBox("CorridorCeilingLow", -50f, 1.9f, -44f, 3f),
        };

        private static readonly Vector2[] AnchorPoints =
        {
            new Vector2(-2f, 10f),
            new Vector2(4.5f, 14f),
            new Vector2(-3f, 20f),
            new Vector2(7f, 9f),
        };

        internal static readonly Vector3 SpawnPosition = new Vector3(0f, 1f, 0f);

        // 攻撃を当てて試すダミーの出現位置（docs/11_combat_plan.md T3-2）。出現位置の右、計測のスタートの範囲の外。
        private static readonly Vector3 DummySpawnPosition = new Vector3(4f, 1f, 0f);

        private readonly struct Zone
        {
            public readonly CourseZone.ZoneKind Kind;
            public readonly string Course;
            public readonly Vector2 Min;
            public readonly Vector2 Max;

            public Zone(CourseZone.ZoneKind kind, string course, float minX, float minY, float maxX, float maxY)
            {
                Kind = kind;
                Course = course;
                Min = new Vector2(minX, minY);
                Max = new Vector2(maxX, maxY);
            }
        }

        // タイム計測コースのスタートとゴール（キャラクターの箱が範囲に重なったら入ったとみなす）。
        private static readonly Zone[] Zones =
        {
            new Zone(CourseZone.ZoneKind.Start, "", -2f, 0f, 2f, 2.5f),
            new Zone(CourseZone.ZoneKind.Goal, "Platforms", -36f, 10.8f, -33f, 13.3f),
            new Zone(CourseZone.ZoneKind.Goal, "Walls", 33f, 0f, 37f, 3f),
            new Zone(CourseZone.ZoneKind.Goal, "Air", -2f, 24.5f, 2f, 27f),
        };

        // 範囲の枠の太さと、奥行きの位置（キャラクターより奥に置く）。
        private const float ZoneFrameWidth = 0.08f;
        private const float ZoneFrameZ = 0.6f;

        // 追従カメラの初期値【仮】（D-13。プレイして調整する）。シーンの CinemachineCamera で編集できる。
        // 視野角 40°・距離 22m で、縦 約16m × 横 約28m（16:9）が映る（ワイヤーの最大長 12m が収まる）。
        // デッドゾーンは使わない（止まったときのキャラクターの画面上の位置が、毎回同じ中央になるように）。
        private const float CameraFieldOfView = 40f;
        // 初期のカメラの距離（m）。近すぎて毎回ズームアウトしていたので 22 から遠くした（ユーザーの要望、2026-10-15）。
        private const float CameraDistance = 30f;
        private const float CameraDamping = 0.3f;    // 秒

        [MenuItem("Airerage/Sandbox_Wire シーンを作り直す")]
        private static void BuildFromMenu()
        {
            if (File.Exists(ScenePath)
                && !EditorUtility.DisplayDialog("Sandbox_Wire", $"{ScenePath} を作り直します。シーンを手で編集した内容は消えます。", "作り直す", "やめる"))
            {
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            Build();
        }

        /// <summary>シーンを作り直して保存する。</summary>
        public static void Build()
        {
            // 先に新しいシーンを作る（シーンを作り直すと、それまでに読み込んだアセットが解放され、参照が切れるため）。
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var character = LoadOrCreateCharacterConfig();
            var inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputActions == null)
            {
                throw new InvalidOperationException($"入力アクションのアセットがない: {InputActionsPath}");
            }

            Material terrainMaterial = LoadOrCreateMaterial("Terrain", new Color(0.55f, 0.55f, 0.58f));
            Material attachableMaterial = LoadOrCreateMaterial("TerrainAttachable", new Color(0.25f, 0.6f, 0.75f));
            Material characterMaterial = LoadOrCreateMaterial("Character", new Color(0.95f, 0.55f, 0.2f));
            Material anchorMaterial = LoadOrCreateMaterial("Anchor", new Color(0.95f, 0.85f, 0.2f));
            // ワイヤーの色は仮（背景の明るい空と区別できるように、線は紫、接続点の印は橙）。
            Material wireMaterial = LoadOrCreateMaterial("Wire", new Color(0.6f, 0.2f, 0.85f), unlit: true);
            Material attachedAnchorMaterial = LoadOrCreateMaterial("WireAnchor", new Color(1f, 0.5f, 0f), unlit: true);
            Material startZoneMaterial = LoadOrCreateMaterial("ZoneStart", new Color(0.2f, 0.8f, 0.3f), unlit: true);
            Material goalZoneMaterial = LoadOrCreateMaterial("ZoneGoal", new Color(0.9f, 0.25f, 0.25f), unlit: true);

            CreateArena(terrainMaterial, attachableMaterial, anchorMaterial);

            var zoneRoot = new GameObject("CourseZones").transform;
            foreach (Zone zone in Zones)
            {
                bool isStart = zone.Kind == CourseZone.ZoneKind.Start;
                CreateZone(zoneRoot, zone, isStart ? startZoneMaterial : goalZoneMaterial);
            }

            var spawn = new GameObject("SpawnPoint").transform;
            spawn.position = SpawnPosition;

            CharacterView characterView = CreateCharacterView("Character", characterMaterial, SpawnPosition);

            var dummySpawn = new GameObject("DummySpawn").transform;
            dummySpawn.position = DummySpawnPosition;
            CharacterView dummyView = CreateCharacterView("Dummy", LoadDummyMaterial(), DummySpawnPosition);

            WireView wireView = CreateWireView("Wire", null, wireMaterial, attachedAnchorMaterial);

            CreateFollowCamera(characterView.transform, inputActions);
            AimIndicatorView aimIndicator = CreateAimIndicator();

            var runner = new GameObject("Simulation").AddComponent<SimulationRunner>();
            SetReference(runner, "_character", character);
            SetReference(runner, "_roster", LoadOrCreateCharacterRoster(character));
            SetReference(runner, "_inputActions", inputActions);
            SetReference(runner, "_spawnPoint", spawn);
            SetReference(runner, "_characterView", characterView);
            SetReference(runner, "_wireView", wireView);
            SetReference(runner, "_aimIndicator", aimIndicator);
            SetReference(runner, "_camera", Object.FindFirstObjectByType<Camera>());
            SetReferenceArray(runner, "_dummySpawns", new Object[] { dummySpawn });
            SetReferenceArray(runner, "_dummyViews", new Object[] { dummyView });

            CreateMissIndicator(runner, Object.FindFirstObjectByType<Camera>());

            var courseTimer = new GameObject("CourseTimer").AddComponent<CourseTimerHud>();
            SetReference(courseTimer, "_runner", runner);

            GameAudio audio = CreateAudio(runner);
            CreateDebugTools(runner, inputActions, audio);
            MenuUiBuilder.CreatePauseMenu(runner, inputActions);
            CreateComboHud(runner);
            CreateSkillHud(runner, audio);
            CreateMatchHud(runner, audio);

            EnsureFolder(Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException($"シーンを保存できなかった: {ScenePath}");
            }
            AddToBuildSettings(ScenePath);
            Debug.Log($"SandboxWireSceneBuilder: {ScenePath} を作った");
        }

        /// <summary>検証用アリーナの地形（BoxCollider）とアンカーポイントを作る。オンライン用のシーンでも使う。</summary>
        internal static void CreateArena(Material terrainMaterial, Material attachableMaterial, Material anchorMaterial)
        {
            CreateTerrain(Terrain, AnchorPoints, terrainMaterial, attachableMaterial, anchorMaterial);
        }

        /// <summary>地形（BoxCollider）とアンカーポイントを作る。</summary>
        internal static void CreateTerrain(
            TerrainBox[] boxes, Vector2[] anchorPoints, Material terrainMaterial, Material attachableMaterial, Material anchorMaterial)
        {
            var terrainRoot = new GameObject("Terrain").transform;
            foreach (TerrainBox box in boxes)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = box.Name;
                go.transform.SetParent(terrainRoot, false);
                Vector2 center = (box.Min + box.Max) * 0.5f;
                Vector2 size = box.Max - box.Min;
                go.transform.localPosition = new Vector3(center.x, center.y, 0f);
                go.transform.localScale = new Vector3(size.x, size.y, TerrainDepth);
                go.GetComponent<MeshRenderer>().sharedMaterial = box.Attachable ? attachableMaterial : terrainMaterial;
                if (box.Attachable)
                {
                    go.AddComponent<WireAttachable>();
                }
                if (box.Step)
                {
                    go.AddComponent<StairStep>();
                }
            }
            CreateAttachableGlow(boxes);

            var anchorRoot = new GameObject("AnchorPoints").transform;
            foreach (Vector2 point in anchorPoints)
            {
                // 菱形（立方体を 45° 回す。丸だとコインと見分けにくかった。ユーザーの要望、2026-10-15）。対角線は約 0.85m。
                // 判定は WireTuning.AimAssistRadius。
                GameObject go = CreateVisual(PrimitiveType.Cube, "AnchorPoint", anchorMaterial, new Vector3(0.6f, 0.6f, 0.3f));
                go.transform.SetParent(anchorRoot, false);
                go.transform.localPosition = new Vector3(point.x, point.y, 0f);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                go.AddComponent<WireAnchorPoint>();
            }
        }

        /// <summary>ワイヤーが刺さる足場の光（色）。</summary>
        internal static readonly Color AttachableGlowColor = new Color(1f, 0.5f, 0.08f);

        // ワイヤーが刺さる足場の正面に、オレンジの縁の枠と薄い面の光、縁を回る光の粒を付ける（AttachableGlow。ユーザーの要望、2026-10-19）。
        // 見た目だけ（コライダーを外すので、地形として読み込まれない）。地形の箱の子にしない（箱の大きさで伸びないように）。
        private static void CreateAttachableGlow(TerrainBox[] boxes)
        {
            const float rimWidth = 0.14f;
            float front = -TerrainDepth * 0.5f - 0.03f;
            Material rimMaterial = LoadOrCreateMaterial("AttachableGlowRim", AttachableGlowColor, unlit: true);
            Material surfaceMaterial = LoadOrCreateTransparentMaterial("AttachableGlowSurface", new Color(1f, 0.55f, 0.1f, 0.1f));
            var lineMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            var root = new GameObject("AttachableGlow");
            var rims = new List<Renderer>();
            var sparks = new List<LineRenderer>();
            var rects = new List<Vector4>();
            foreach (TerrainBox box in boxes)
            {
                if (!box.Attachable || !box.Glow)
                {
                    continue;
                }
                var glow = new GameObject(box.Name + "Glow").transform;
                glow.SetParent(root.transform, false);
                Vector2 center = (box.Min + box.Max) * 0.5f;
                Vector2 size = box.Max - box.Min;
                float w = Mathf.Min(rimWidth, size.x * 0.5f, size.y * 0.5f);
                (Vector3 Center, Vector3 Size)[] edges =
                {
                    (new Vector3(center.x, box.Max.y - w * 0.5f, front), new Vector3(size.x, w, 0.02f)),
                    (new Vector3(center.x, box.Min.y + w * 0.5f, front), new Vector3(size.x, w, 0.02f)),
                    (new Vector3(box.Min.x + w * 0.5f, center.y, front), new Vector3(w, size.y, 0.02f)),
                    (new Vector3(box.Max.x - w * 0.5f, center.y, front), new Vector3(w, size.y, 0.02f)),
                };
                foreach (var edge in edges)
                {
                    GameObject rim = CreateVisual(PrimitiveType.Cube, "Rim", rimMaterial, edge.Size);
                    rim.transform.SetParent(glow, false);
                    rim.transform.localPosition = edge.Center;
                    var renderer = rim.GetComponent<MeshRenderer>();
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rims.Add(renderer);
                }
                // 上の面（足を乗せる面）の縁も光らせる（カメラの高さによっては見える）。
                GameObject top = CreateVisual(PrimitiveType.Cube, "TopRim", rimMaterial, new Vector3(size.x, 0.03f, TerrainDepth * 0.98f));
                top.transform.SetParent(glow, false);
                top.transform.localPosition = new Vector3(center.x, box.Max.y + 0.005f, 0f);
                top.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rims.Add(top.GetComponent<MeshRenderer>());
                GameObject surface = CreateVisual(PrimitiveType.Quad, "Surface", surfaceMaterial, new Vector3(size.x, size.y, 1f));
                surface.transform.SetParent(glow, false);
                surface.transform.localPosition = new Vector3(center.x, center.y, front + 0.01f);
                surface.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var spark = new GameObject("Spark").AddComponent<LineRenderer>();
                spark.transform.SetParent(glow, false);
                spark.sharedMaterial = lineMaterial;
                spark.useWorldSpace = true;
                spark.positionCount = 3;
                spark.startWidth = 0.22f;
                spark.endWidth = 0.22f;
                spark.numCapVertices = 3;
                spark.startColor = new Color(1f, 0.75f, 0.3f, 0f);
                spark.endColor = new Color(1f, 0.95f, 0.75f, 1f);
                spark.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                spark.receiveShadows = false;
                sparks.Add(spark);
                rects.Add(new Vector4(box.Min.x, box.Min.y, box.Max.x, box.Max.y));
            }
            root.AddComponent<AttachableGlow>().Configure(rims.ToArray(), sparks.ToArray(), rects.ToArray(), AttachableGlowColor, front - 0.01f);
        }

        // 半透明の材質（Sprites/Default。色は作るたびに決める）。
        internal static Material LoadOrCreateTransparentMaterial(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null)
                {
                    throw new InvalidOperationException("シェーダーが見つからない: Sprites/Default");
                }
                EnsureFolder(MaterialFolder);
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_Color", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>キャラクターの箱の表示と、攻撃の判定を描く線、撃破技のチャージのエフェクトを作る。</summary>
        internal static CharacterView CreateCharacterView(string name, Material material, Vector3 position)
        {
            GameObject go = CreateVisual(PrimitiveType.Cube, name, material, Vector3.one);
            go.transform.position = position;
            var view = go.AddComponent<CharacterView>();
            AddFacingMarker(view);
            SetReference(view, "_hitboxLine", CreateHitboxLine(name + "Hitbox"));
            SetReference(view, "_chargeEffect", CreateChargeEffect(name + "Charge"));
            AddCombatIndicators(view, name, null, material.GetColor("_BaseColor"));
            return view;
        }

        /// <summary>
        /// キャラクターの箱に、向いている方向の印を付ける（ユーザーの要望、2026-10-16）: 前の面の上のほうの、向いている側に寄せた白い目の帯と、
        /// 向いている側の横へ突き出た印。箱（大きさ 1 の立方体を体の大きさに伸ばしたもの）の子なので、大きさは箱に対する割合で書く。
        /// 右向きで作る（左を向いたら CharacterView が左右を反転する）。オンライン用のシーンでも使う。
        /// </summary>
        internal static void AddFacingMarker(CharacterView view)
        {
            Material material = LoadOrCreateMaterial("FacingMarker", Color.white, unlit: true);
            var root = new GameObject("Facing").transform;
            root.SetParent(view.transform, false);
            GameObject visor = CreateVisual(PrimitiveType.Cube, "Visor", material, new Vector3(0.62f, 0.09f, 0.04f));
            visor.transform.SetParent(root, false);
            visor.transform.localPosition = new Vector3(0.19f, 0.28f, -0.52f);
            GameObject nose = CreateVisual(PrimitiveType.Cube, "Nose", material, new Vector3(0.28f, 0.1f, 0.5f));
            nose.transform.SetParent(root, false);
            nose.transform.localPosition = new Vector3(0.64f, 0.28f, 0f);
            SetReference(view, "_facingMarker", root);
            // キャラクターごとの仮の見た目（衣装。ユーザーの要望、2026-10-20）。
            CostumeBuilder.Add(view, root);
        }

        // ガードのクールタイムのゲージの色（ワイヤーキャンセルの紫と区別する）。
        private static readonly Color GuardGaugeColor = new Color(0.3f, 0.8f, 1f, 0.55f);

        /// <summary>
        /// キャラクターの表示に、戦闘の表示を付ける: ワイヤーキャンセルとガードのクールタイムのゲージ、ガードとジャストガードの表示
        /// （playerColor でガードの光を出す）。オンライン用のシーンでも使う。
        /// </summary>
        internal static void AddCombatIndicators(CharacterView view, string name, Transform parent, Color playerColor)
        {
            SetReference(view, "_wireCancelGauge", CreateRingGauge(name + "WireCancelGauge", parent, "WIRE CANCEL", 1.3f));
            SetReference(view, "_guardGauge", CreateRingGauge(name + "GuardGauge", parent, "GUARD", 1.6f, GuardGaugeColor));
            SetReference(view, "_guardEffect", CreateGuardEffect(name + "GuardEffect", parent, playerColor));

            // 命中の火花（白っぽい黄色。短い）。
            BurstEffectView spark = CreateBurst(name + "HitSpark", parent);
            spark.Configure(new Color(1f, 0.95f, 0.6f, 1f), false, 0.2f, 0.2f, 1.1f, 6, 0.9f, 0.1f, string.Empty, 0, 0f);
            SetReference(view, "_hitSpark", spark);
            // FATAL（「FATAL!」。ユーザーの要望、2026-10-13）: 2026-11-24 の決定（D-101 の F6）で、虹色の輪と光の筋・画面の閃光をやめ、
            // 当たった所から背景をゆがませる透明な空気の塊（衝撃波）と、輪の内側の虹色の色収差（ScreenShockwaves）にした。
            BurstEffectView fatal = CreateBurst(name + "FatalBurst", parent);
            fatal.Configure(Color.white, true, 1.1f, 0.4f, 5f, 0, 0f, 0.28f, "FATAL!", 64, 0f);
            fatal.ConfigureRings(false);
            fatal.ConfigureShockwave(true, 1f);
            SetReference(view, "_fatalBurst", fatal);
            // ワイヤーキャンセル（紫。クールタイムのゲージと同じ色）: 2026-11-25 の要望で、回る星（S5）をやめて元の輪と星形の筋に戻し、
            // 細部（光の線・とがる筋・追いかける輪・逆に回る星形・先のきらめき・芯の閃光）を足した。
            BurstEffectView wireCancel = CreateDetailedBurst(name + "WireCancelBurst", parent);
            wireCancel.Configure(new Color(0.75f, 0.45f, 1f, 1f), false, 0.35f, 0.4f, 1.9f, 10, 1.2f, 0.12f, string.Empty, 0, 0f);
            SetReference(view, "_wireCancelBurst", wireCancel);
            // のけぞり中に地形で跳ね返った（白っぽい水色。土ぼこりのような短い光）。
            BurstEffectView bounce = CreateBurst(name + "BounceBurst", parent);
            bounce.Configure(new Color(0.85f, 0.95f, 1f, 1f), false, 0.3f, 0.5f, 2f, 8, 0.8f, 0.14f, string.Empty, 0, 0f);
            SetReference(view, "_bounceBurst", bounce);
            // ジャンプ台・加速リングが効いた（明るい緑。短い）。
            BurstEffectView gimmick = CreateBurst(name + "GimmickBurst", parent);
            gimmick.Configure(new Color(0.55f, 1f, 0.6f, 1f), false, 0.3f, 0.4f, 1.6f, 8, 0.7f, 0.1f, string.Empty, 0, 0f);
            SetReference(view, "_gimmickBurst", gimmick);
            // 特殊攻撃を出した（プレイヤーの色の、鋭い光。docs/13 T5-4）。
            // 2026-11-25 の要望で元の輪と星形の筋に戻し、細部を足した（ワイヤーキャンセルと同じ）。
            BurstEffectView special = CreateDetailedBurst(name + "SpecialBurst", parent);
            special.Configure(Color.Lerp(playerColor, Color.white, 0.35f), false, 0.3f, 0.3f, 2.2f, 12, 1.4f, 0.13f, string.Empty, 0, 0f);
            SetReference(view, "_specialBurst", special);
            // 必殺技を出した（虹色の大きな光と「SUPER!」。画面の暗転は SuperFlashHud）。2026-11-25 の要望で元の輪と星形の筋に戻し、細部を足した。
            BurstEffectView super = CreateDetailedBurst(name + "SuperBurst", parent);
            super.Configure(Color.white, true, 0.8f, 0.5f, 4.5f, 16, 2.6f, 0.22f, "SUPER!", 56, 0f);
            SetReference(view, "_superBurst", super);
            // ルーレットの最大・ALL IN の虹（JACKPOT。RISK TAKER）を受けた: 2026-11-24 の決定（D-101 の J7）で、赤・緑・青の 3 枚が重なって
            // 虹色に流れる「JACKPOT!」と、虹色に光るにじみの影（J9 の発光）。輪と光の筋・光の帯は出さない。
            BurstEffectView jackpot = CreateBurst(name + "JackpotBurst", parent);
            jackpot.Configure(Color.white, true, 1.8f, 0.4f, 4.5f, 0, 0f, 0.24f, "JACKPOT!", 64, 0f);
            jackpot.ConfigureRings(false);
            jackpot.ConfigureLabel(BurstEffectView.LabelLook.Prism, 1.8f);
            SetReference(view, "_jackpotBurst", jackpot);
            // コインの効率が上がっている残り（フィーバータイム。金色）。
            SetReference(view, "_feverGauge", CreateRingGauge(name + "FeverGauge", parent, "FEVER", 1.9f, new Color(1f, 0.8f, 0.2f, 0.75f)));
            // 雷の波動を次に出せるまで（SOLDERER のインバータ。電気の水色。ユーザーの要望、2026-10-22）。
            SetReference(view, "_waveGauge", CreateRingGauge(name + "WaveGauge", parent, "WAVE", 2.2f, new Color(0.35f, 0.8f, 1f, 0.8f)));
            // 水の中で溺れるまでの残り（水色。ユーザーの要望、2026-10-26）。飛び込んだ瞬間の水しぶき（水色のギザギザした星のような
            // 火花）は消した（2026-11-18 の要望）。
            SetReference(view, "_waterGauge", CreateRingGauge(name + "WaterGauge", parent, "WATER", 1.6f, new Color(0.3f, 0.65f, 1f, 0.85f)));
            // 激流（下水道の放流）の中で梯子につかまっていられる残り（ワイヤーの接続のゲージと同じ小さな輪。2026-12-01 の要望）。
            SetReference(view, "_ladderGauge", CreateRingGauge(name + "LadderGauge", parent, string.Empty, 0.55f));
            // 悪魔の手に握られた見た目（黒い指と紫の渦。ユーザーの要望、2026-10-26）。
            var capture = new GameObject(name + "CaptureEffect");
            capture.transform.SetParent(parent, false);
            CaptureEffectView captureView = capture.AddComponent<CaptureEffectView>();
            captureView.Configure(AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"), new Color(0.7f, 0.3f, 1f, 0.9f));
            SetReference(view, "_captureEffect", captureView);
            // 押し続けている間は続く技（JUGGERNAUT の地上技）を続けられる限界までの残り（オレンジ。回る砲塔の外。ユーザーの要望、2026-10-29）。
            SetReference(view, "_sustainGauge", CreateRingGauge(name + "SustainGauge", parent, "SPIN", 2.1f, new Color(1f, 0.6f, 0.2f, 0.85f)));
            // 壁に張り付いていられる残り（紫。ユーザーの要望、2026-10-20）。
            SetReference(view, "_wallClingGauge", CreateRingGauge(name + "WallClingGauge", parent, "WALL", 1.15f, new Color(0.72f, 0.4f, 1f, 0.8f)));
            // ウインドクローク・キャッスルインジエアー（STORM RUNNER の Q・R）の残り（黄緑・空色。文字なし。周りの風は BoostAuraView）。
            RingGaugeView cloak = CreateRingGauge(name + "CloakGauge", parent, string.Empty, 1.85f);
            cloak.Configure(string.Empty, 1.85f, new Color(BoostAuraView.CloakColor.r, BoostAuraView.CloakColor.g, BoostAuraView.CloakColor.b, 0.95f), 0.16f);
            SetReference(view, "_cloakGauge", cloak);
            RingGaugeView sky = CreateRingGauge(name + "SkyGauge", parent, string.Empty, 2.45f);
            sky.Configure(string.Empty, 2.45f, new Color(BoostAuraView.CastleColor.r, BoostAuraView.CastleColor.g, BoostAuraView.CastleColor.b, 0.95f), 0.16f);
            SetReference(view, "_skyGauge", sky);
            // 復帰までの残り（出現位置の周りに大きく。クールタイムのゲージの大きい版。ユーザーの要望、2026-10-13）。
            RingGaugeView respawn = CreateRingGauge(name + "RespawnGauge", parent, "RESPAWN", 2.6f,
                new Color(playerColor.r, playerColor.g, playerColor.b, 0.7f));
            respawn.Configure("RESPAWN", 2.6f, new Color(playerColor.r, playerColor.g, playerColor.b, 0.7f), 0.32f, 28);
            SetReference(view, "_respawnGauge", respawn);
        }

        /// <summary>星の先のきらめきの板の数（いちばん多い筋の数。必殺技の 16 本）。</summary>
        internal const int BurstSparkleCount = 16;

        /// <summary>
        /// 細部のある一瞬の光（ワイヤーキャンセル・技・必殺技。2026-11-25 の要望）: 元の輪 2 つと星形の筋を光の線（Airerage/GlowLine）で描き、
        /// 追いかける輪・逆に回る星形の線、芯の閃光（丸い光の板）、星の先のきらめき（4 点の光の板）を足す。動きは BurstEffectView が決める。
        /// </summary>
        internal static BurstEffectView CreateDetailedBurst(string name, Transform parent)
        {
            Material line = LoadOrCreateShaderMaterial("BurstGlowLine", "Airerage/GlowLine", m =>
            {
                m.SetFloat("_Intensity", 1.6f);
                m.SetFloat("_Core", 0.9f);
            });
            Material core = LoadOrCreateShaderMaterial("BurstCore", "Airerage/GlowStar", m =>
            {
                m.SetFloat("_Points", 0f);
                m.SetFloat("_Inner", 0.3f);
                m.SetFloat("_Sharp", 2f);
                m.SetFloat("_Halo", 1f);
                m.SetFloat("_Core", 1.1f);
                m.SetFloat("_Intensity", 1.8f);
            });
            Material sparkle = LoadOrCreateShaderMaterial("BurstSparkle", "Airerage/GlowStar", m =>
            {
                m.SetFloat("_Points", 4f);
                m.SetFloat("_Inner", 0.12f);
                m.SetFloat("_Sharp", 2.8f);
                m.SetFloat("_Halo", 0.5f);
                m.SetFloat("_Core", 1f);
                m.SetFloat("_Intensity", 2.2f);
            });
            BurstEffectView view = CreateBurst(name, parent, line);
            SetReference(view, "_echoRing", CreateIndicatorLine(view.transform, "EchoRing", line, 0.05f));
            SetReference(view, "_counterRays", CreateIndicatorLine(view.transform, "CounterRays", line, 0.08f));
            SetReference(view, "_core", CreateGlowQuad(view.transform, "Core", core));
            var sparkles = new Object[BurstSparkleCount];
            for (int i = 0; i < sparkles.Length; i++)
            {
                sparkles[i] = CreateGlowQuad(view.transform, $"Sparkle{i}", sparkle);
            }
            SetReferenceArray(view, "_sparkles", sparkles);
            return view;
        }

        // 光の板（影を落とさない。BurstEffectView が出すときに表示する）。
        private static MeshRenderer CreateGlowQuad(Transform parent, string name, Material material)
        {
            GameObject quad = CreateVisual(PrimitiveType.Quad, name, material, Vector3.one);
            quad.transform.SetParent(parent, false);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        /// <summary>一瞬の光（輪 2 つと光の筋。文字はシーンのカメラで画面に写す）。値は呼んだ側が Configure で決める。</summary>
        internal static BurstEffectView CreateBurst(string name, Transform parent, Material lineMaterial = null)
        {
            Material material = lineMaterial != null ? lineMaterial : AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<BurstEffectView>();
            SetReference(view, "_ring", CreateIndicatorLine(root.transform, "Ring", material, 0.12f));
            SetReference(view, "_innerRing", CreateIndicatorLine(root.transform, "InnerRing", material, 0.1f));
            SetReference(view, "_rays", CreateIndicatorLine(root.transform, "Rays", material, 0.1f));
            SetReference(view, "_camera", Object.FindFirstObjectByType<Camera>());
            return view;
        }

        /// <summary>操作するキャラクターのコンボの表示（T3-7）。source は SimulationRunner か OnlineRunner（ISimulationFeed）。</summary>
        internal static void CreateComboHud(MonoBehaviour source, bool everyone = false)
        {
            var hud = new GameObject("ComboHud").AddComponent<ComboHud>();
            SetReference(hud, "_source", source);
            if (everyone)
            {
                // ローカル対戦: だれのコンボでも出す（docs/15 T6-5）。
                SetBool(hud, "_everyone", true);
            }
        }

        /// <summary>
        /// 技の表示: 自分の特殊攻撃と必殺技の札（画面の下の中央）、必殺技の暗転（docs/13 T5-4）、置かれた物と投射物、長押しで預ける
        /// 枚数（T5-6）。source は ISimulationFeed。players が 1 以上なら、技の札を人ごとに players 個（ローカル対戦。docs/15 T6-5）。
        /// </summary>
        internal static void CreateSkillHud(MonoBehaviour source, GameAudio audio, int players = 0)
        {
            CreateSkillEffects(source, audio, holdDeposit: true, items: true);
            var root = new GameObject("SkillHud");
            var hud = root.AddComponent<SkillHud>();
            SetReference(hud, "_source", source);
            SetReference(hud, "_audio", audio);
            SetReference(hud, "_camera", Object.FindFirstObjectByType<Camera>());
            var flash = root.AddComponent<SuperFlashHud>();
            SetReference(flash, "_source", source);
            SetReference(flash, "_camera", Object.FindFirstObjectByType<Camera>());
            for (int player = 0; player < players; player++)
            {
                SkillHud playerHud = player == 0 ? hud : new GameObject($"SkillHudP{player + 1}").AddComponent<SkillHud>();
                SetReference(playerHud, "_source", source);
                SetReference(playerHud, "_audio", audio);
                SetReference(playerHud, "_camera", Object.FindFirstObjectByType<Camera>());
                SetInt(playerHud, "_player", player);
            }
        }

        /// <summary>
        /// 技の効果の表示（画面の札・暗転のほか）: 置かれた物と投射物、ためる技のオーラ、SPACE TRAVELER・PASTRY CHEF・SOLDERER・THIEF・
        /// JUGGERNAUT の技、照準の矢印、行動の速さのオーラ、ルーレット。holdDeposit なら長押しで預ける枚数、items ならアイテムの表示も。
        /// キャラクター選択の技の見本（SkillPreviewBuilder。docs/23 T10-13）も、試合と同じこの部品を使う。
        /// </summary>
        internal static void CreateSkillEffects(MonoBehaviour source, GameAudio audio, bool holdDeposit, bool items)
        {
            CreateWorldObjectsView(source, audio);
            if (holdDeposit)
            {
                var hold = new GameObject("HoldDepositHud").AddComponent<HoldDepositHud>();
                SetReference(hold, "_source", source);
                SetReference(hold, "_camera", Object.FindFirstObjectByType<Camera>());
            }
            CreateChargeAura(source, audio);

            var space = new GameObject("SpaceEffects").AddComponent<SpaceEffectsView>();
            LineRenderer spaceLine = CreateIndicatorLine(space.transform, "SpaceLineTemplate", AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"), 0.08f);
            spaceLine.gameObject.SetActive(false);
            BurstEffectView warp = CreateBurst("WarpBurstTemplate", space.transform);
            warp.Configure(new Color(0.75f, 0.5f, 1f), false, 0.35f, 0.2f, 1.8f, 10, 1.4f, 0.14f, string.Empty, 0, 0f);
            warp.gameObject.SetActive(false);
            SetReference(space, "_source", source);
            SetReference(space, "_lineTemplate", spaceLine);
            SetReference(space, "_burstTemplate", warp);
            var pastry = new GameObject("PastryEffects").AddComponent<PastryEffectsView>();
            LineRenderer pastryLine = CreateIndicatorLine(pastry.transform, "PastryLineTemplate", AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"), 0.08f);
            pastryLine.gameObject.SetActive(false);
            // ボウルで上からの投射物を防いだ（弾く水色の光と「GUARD」。ユーザーの要望、2026-10-21）。
            BurstEffectView shieldGuard = CreateBurst("ShieldGuardTemplate", pastry.transform);
            shieldGuard.Configure(new Color(0.6f, 0.88f, 1f), false, 0.55f, 0.3f, 2f, 10, 1.3f, 0.14f, "GUARD", 40, 0f);
            shieldGuard.gameObject.SetActive(false);
            SetReference(pastry, "_source", source);
            SetReference(pastry, "_lineTemplate", pastryLine);
            SetReference(pastry, "_guardTemplate", shieldGuard);
            var electric = new GameObject("ElectricEffects").AddComponent<ElectricEffectsView>();
            LineRenderer electricLine = CreateIndicatorLine(electric.transform, "ElectricLineTemplate", AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"), 0.08f);
            electricLine.gameObject.SetActive(false);
            SetReference(electric, "_source", source);
            SetReference(electric, "_lineTemplate", electricLine);
            CreateThiefEffects(source, audio);
            CreateJuggernautEffects(source, audio);
            if (items)
            {
                // アイテム（落ちているアイテム・光弾・砂岩ボール・刀・風・羽・詠唱のゲージ。docs/20_item_plan.md）。
                var itemView = new GameObject("ItemEffects").AddComponent<ItemEffectsView>();
                LineRenderer itemLine = CreateIndicatorLine(itemView.transform, "ItemLineTemplate", AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"), 0.08f);
                itemLine.gameObject.SetActive(false);
                SetReference(itemView, "_source", source);
                SetReference(itemView, "_camera", Object.FindFirstObjectByType<Camera>());
                SetReference(itemView, "_lineTemplate", itemLine);
                if (audio != null)
                {
                    SetReference(itemView, "_audio", audio);
                }
            }
            // 照準の方向の技を長押しで狙っている間の矢印（水色。ユーザーの要望、2026-10-29）。
            var aimArrow = new GameObject("SkillAim").AddComponent<SkillAimView>();
            LineRenderer aimLine = CreateIndicatorLine(aimArrow.transform, "AimLineTemplate", AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"), 0.08f);
            aimLine.gameObject.SetActive(false);
            SetReference(aimArrow, "_source", source);
            SetReference(aimArrow, "_lineTemplate", aimLine);
            SetReference(aimArrow, "_camera", Object.FindFirstObjectByType<Camera>());
            var boost = new GameObject("BoostAura").AddComponent<BoostAuraView>();
            LineRenderer boostLine = CreateIndicatorLine(boost.transform, "BoostLineTemplate", AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat"), 0.08f);
            boostLine.gameObject.SetActive(false);
            SetReference(boost, "_source", source);
            SetReference(boost, "_lineTemplate", boostLine);
            var roulette = new GameObject("RouletteView").AddComponent<RouletteView>();
            SetReference(roulette, "_source", source);
            SetReference(roulette, "_camera", Object.FindFirstObjectByType<Camera>());
            if (audio != null)
            {
                SetReference(roulette, "_audio", audio);
            }
        }

        /// <summary>
        /// THIEF の技の表示（ThiefEffectsView。docs/14 1.6）: 煙球と煙、タレントスナッチの弾、置いたギミックと仕掛け、透明の影、
        /// STEAL! の光。見本は隠しておく。
        /// </summary>
        internal static void CreateThiefEffects(MonoBehaviour source, GameAudio audio)
        {
            var view = new GameObject("ThiefEffects").AddComponent<ThiefEffectsView>();
            var lineMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            LineRenderer line = CreateIndicatorLine(view.transform, "ThiefLineTemplate", lineMaterial, 0.08f);
            GameObject Template(PrimitiveType type, string templateName, Material material, Vector3 scale)
            {
                GameObject go = CreateVisual(type, templateName, material, scale);
                go.transform.SetParent(view.transform, false);
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go;
            }
            // 煙のひとかたまり（板の絵は ThiefEffectsView が起動時に描く。ふちのやわらかい半透明。ユーザーの要望、2026-10-29）。
            var puff = new GameObject("SmokePuffTemplate").AddComponent<SpriteRenderer>();
            puff.transform.SetParent(view.transform, false);
            puff.sharedMaterial = lineMaterial;
            puff.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObject ball = Template(PrimitiveType.Sphere, "SmokeBallTemplate", LoadOrCreateMaterial("ThiefSmokeBall", new Color(0.22f, 0.22f, 0.25f)), Vector3.one);
            GameObject shot = Template(PrimitiveType.Sphere, "SnatchShotTemplate",
                LoadOrCreateMaterial("ThiefSnatchShot", new Color(0.36f, 0.2f, 0.1f), unlit: true), Vector3.one);
            GameObject shadow = Template(PrimitiveType.Sphere, "InvisibleShadowTemplate",
                LoadOrCreateTransparentMaterial("ThiefShadow", new Color(0f, 0f, 0f, ThiefEffectsView.ShadowOpacity)), Vector3.one);
            // 奪った瞬間（こげ茶の光と STEAL!）。置いたギミック・仕掛けは、ステージの本物の見た目を写す（見本はいらない）。
            BurstEffectView steal = CreateBurst("StealBurstTemplate", view.transform);
            steal.Configure(ThiefEffectsView.StealBurstColor, false, 0.5f, 0.3f, 1.8f, 10, 1.1f, 0.12f, "STEAL!", 36, 0f);
            foreach (GameObject template in new[] { line.gameObject, puff.gameObject, ball, shot, shadow, steal.gameObject })
            {
                template.SetActive(false);
            }
            SetReference(view, "_source", source);
            SetReference(view, "_camera", Object.FindFirstObjectByType<Camera>());
            SetReference(view, "_lineTemplate", line);
            SetReference(view, "_puffTemplate", puff);
            SetReference(view, "_ballTemplate", ball);
            SetReference(view, "_shotTemplate", shot);
            SetReference(view, "_shadowTemplate", shadow);
            SetReference(view, "_stealTemplate", steal);
            if (audio != null)
            {
                SetReference(view, "_audio", audio);
            }
        }

        /// <summary>
        /// JUGGERNAUT の技の表示（JuggernautEffectsView。docs/14 1.7）: 砲弾・爆発・地雷、フラックの弾道の段階と予測線、メーデーのジェット機と
        /// 場所のカーソル・N/A。全体を見せるのは、シーンの追従カメラのズーム（あれば。ローカル対戦は SharedCamera）。見本は隠しておく。
        /// </summary>
        internal static void CreateJuggernautEffects(MonoBehaviour source, GameAudio audio)
        {
            var view = new GameObject("JuggernautEffects").AddComponent<JuggernautEffectsView>();
            var lineMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            LineRenderer line = CreateIndicatorLine(view.transform, "JuggernautLineTemplate", lineMaterial, 0.1f);
            GameObject Template(PrimitiveType type, string templateName, Material material, Vector3 scale)
            {
                GameObject go = CreateVisual(type, templateName, material, scale);
                go.transform.SetParent(view.transform, false);
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go;
            }
            var tuning = new Airerage.Core.Skills.JuggernautTuning();
            GameObject shell = Template(PrimitiveType.Sphere, "CannonShellTemplate", LoadOrCreateMaterial("JuggernautShell", new Color(0.2f, 0.2f, 0.22f)),
                Vector3.one * tuning.CannonRadius * 2f);
            GameObject flak = Template(PrimitiveType.Sphere, "FlakShellTemplate", LoadOrCreateMaterial("JuggernautFlak", new Color(0.36f, 0.45f, 0.2f)),
                Vector3.one * tuning.FlakRadius * 2.4f);
            // 爆発（閃光・炎・煙を重ねる。板の絵は起動時に描く。ユーザーの要望、2026-10-29）。
            var explosions = new GameObject("Explosions").AddComponent<LayeredExplosionView>();
            explosions.transform.SetParent(view.transform, false);
            var explosionSprite = new GameObject("ExplosionSpriteTemplate").AddComponent<SpriteRenderer>();
            explosionSprite.transform.SetParent(explosions.transform, false);
            explosionSprite.sharedMaterial = lineMaterial;
            explosionSprite.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LineRenderer explosionLine = CreateIndicatorLine(explosions.transform, "ExplosionRayTemplate", lineMaterial, 0.1f);
            explosionSprite.gameObject.SetActive(false);
            explosionLine.gameObject.SetActive(false);
            SetReference(explosions, "_spriteTemplate", explosionSprite);
            SetReference(explosions, "_lineTemplate", explosionLine);
            // 地雷（横から見ても見えるように、低い丸屋根と帯と、てっぺんの赤い灯。張り付いた面の外へ向ける）。
            var mine = new GameObject("MineTemplate");
            mine.transform.SetParent(view.transform, false);
            float mineSize = tuning.MineRadius * 2f;
            void MinePart(PrimitiveType type, string partName, Material material, Vector3 position, Vector3 scale)
            {
                GameObject go = CreateVisual(type, partName, material, scale);
                go.transform.SetParent(mine.transform, false);
                go.transform.localPosition = position;
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            MinePart(PrimitiveType.Sphere, "Body", LoadOrCreateMaterial("JuggernautMine", new Color(0.16f, 0.17f, 0.15f)), Vector3.zero,
                new Vector3(mineSize * 1.1f, mineSize * 0.7f, mineSize * 1.1f));
            MinePart(PrimitiveType.Cylinder, "Band", LoadOrCreateMaterial("JuggernautMineBand", new Color(0.42f, 0.5f, 0.24f)), new Vector3(0f, 0.02f, 0f),
                new Vector3(mineSize * 1.2f, 0.03f, mineSize * 1.2f));
            MinePart(PrimitiveType.Sphere, "Lamp", LoadOrCreateMaterial("JuggernautMineLamp", new Color(1f, 0.15f, 0.1f), unlit: true),
                new Vector3(0f, mineSize * 0.35f, 0f), Vector3.one * mineSize * 0.4f);
            GameObject jet = CreateJet(view.transform);
            var text = new GameObject("JuggernautTextTemplate").AddComponent<TextMesh>();
            text.transform.SetParent(view.transform, false);
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 64;
            // 弾道の強さ（弱・中・強・弩）は日本語の太字（M PLUS 1 ExtraBold）。
            Font font = GameFonts.JapaneseBold;
            text.font = font;
            text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            foreach (GameObject template in new[] { line.gameObject, shell, flak, mine, jet, text.gameObject })
            {
                template.SetActive(false);
            }
            SetReference(view, "_source", source);
            SetReference(view, "_camera", Object.FindFirstObjectByType<Camera>());
            CameraZoom zoom = Object.FindFirstObjectByType<CameraZoom>();
            if (zoom != null)
            {
                SetReference(view, "_zoom", zoom);
            }
            SetReference(view, "_lineTemplate", line);
            SetReference(view, "_shellTemplate", shell);
            SetReference(view, "_flakTemplate", flak);
            SetReference(view, "_explosions", explosions);
            SetReference(view, "_mineTemplate", mine);
            SetReference(view, "_jetTemplate", jet);
            SetReference(view, "_textTemplate", text);
            if (audio != null)
            {
                SetReference(view, "_audio", audio);
            }
        }

        // メーデーのジェット機（右向き。胴体・主翼・尾翼・操縦席と、下に吊るケーブル）。
        private static GameObject CreateJet(Transform parent)
        {
            var root = new GameObject("JetTemplate");
            root.transform.SetParent(parent, false);
            Material hull = LoadOrCreateMaterial("JuggernautJet", new Color(0.42f, 0.46f, 0.5f));
            Material dark = LoadOrCreateMaterial("JuggernautJetDark", new Color(0.22f, 0.25f, 0.28f));
            Material glass = LoadOrCreateMaterial("JuggernautJetGlass", new Color(0.45f, 0.8f, 1f), unlit: true);
            Material cable = LoadOrCreateMaterial("JuggernautJetCable", new Color(0.1f, 0.1f, 0.1f));
            void Part(PrimitiveType type, string partName, Material material, Vector3 position, Vector3 scale)
            {
                GameObject go = CreateVisual(type, partName, material, scale);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = position;
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Part(PrimitiveType.Cube, "Fuselage", hull, new Vector3(0f, 1.1f, 0f), new Vector3(4.2f, 0.7f, 0.8f));
            Part(PrimitiveType.Cube, "Nose", dark, new Vector3(2.35f, 1.05f, 0f), new Vector3(0.6f, 0.45f, 0.6f));
            Part(PrimitiveType.Cube, "Cockpit", glass, new Vector3(1.4f, 1.5f, 0f), new Vector3(0.9f, 0.3f, 0.5f));
            Part(PrimitiveType.Cube, "Wing", dark, new Vector3(-0.2f, 1.05f, 0f), new Vector3(1.4f, 0.12f, 3.6f));
            Part(PrimitiveType.Cube, "Tail", dark, new Vector3(-1.9f, 1.75f, 0f), new Vector3(0.7f, 0.9f, 0.12f));
            Part(PrimitiveType.Cube, "TailWing", dark, new Vector3(-1.9f, 1.25f, 0f), new Vector3(0.6f, 0.1f, 1.6f));
            Part(PrimitiveType.Cube, "CableLeft", cable, new Vector3(-0.5f, 0.35f, 0f), new Vector3(0.05f, 1.2f, 0.05f));
            Part(PrimitiveType.Cube, "CableRight", cable, new Vector3(0.5f, 0.35f, 0f), new Vector3(0.05f, 1.2f, 0.05f));
            return root;
        }

        /// <summary>ためる技のオーラ（ChargeAuraView。見本の線と光は隠しておく）。</summary>
        internal static void CreateChargeAura(MonoBehaviour source, GameAudio audio)
        {
            var view = new GameObject("ChargeAura").AddComponent<ChargeAuraView>();
            var lineMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            LineRenderer line = CreateIndicatorLine(view.transform, "AuraLineTemplate", lineMaterial, 0.1f);
            line.loop = true;
            BurstEffectView burst = CreateBurst("AuraBurstTemplate", view.transform);
            line.gameObject.SetActive(false);
            burst.gameObject.SetActive(false);
            SetReference(view, "_source", source);
            SetReference(view, "_lineTemplate", line);
            SetReference(view, "_burstTemplate", burst);
            if (audio != null)
            {
                SetReference(view, "_audio", audio);
            }
        }

        /// <summary>
        /// 置かれた物と投射物の表示（WorldObjectsView。見本はミラーボール、セーフティボックス、投射物、突風、風の帯、ワープポータル、
        /// ミサイル、ビームの順）。
        /// </summary>
        internal static void CreateWorldObjectsView(MonoBehaviour source, GameAudio audio)
        {
            var view = new GameObject("WorldObjects").AddComponent<WorldObjectsView>();
            var lineMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");

            // ミラーボールは 2026-10-16 の要望で大きくした（直径 0.9m → 1.5m）。
            GameObject ball = CreateVisual(PrimitiveType.Sphere, "MirrorBallTemplate", LoadOrCreateMaterial("MirrorBall", new Color(0.85f, 0.88f, 0.95f)),
                Vector3.one * 1.5f);
            ball.transform.SetParent(view.transform, false);
            CreateIndicatorLine(ball.transform, "Rays", lineMaterial, 0.06f);

            GameObject safe = CreateVisual(PrimitiveType.Cube, "SafeTemplate", LoadOrCreateMaterial("Safe", new Color(0.32f, 0.34f, 0.38f)),
                new Vector3(1.4f, 1.4f, 1f));
            safe.transform.SetParent(view.transform, false);
            GameObject dial = CreateVisual(PrimitiveType.Cylinder, "Dial", LoadOrCreateMaterial("Coin", new Color(1f, 0.78f, 0.15f)),
                new Vector3(0.35f, 0.05f, 0.35f));
            dial.transform.SetParent(safe.transform, false);
            dial.transform.localPosition = new Vector3(0.15f, 0f, -0.52f);
            dial.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // 次のチャージまでの円形のゲージ（描くのは WorldObjectsView の SlantedRingGauge。この線は材質を渡すだけ）。
            LineRenderer ring = CreateIndicatorLine(safe.transform, "ChargeRing", lineMaterial, 0.12f);
            ring.startColor = ring.endColor = new Color(1f, 0.82f, 0.2f, 0.95f);

            GameObject coin = CreateVisual(PrimitiveType.Cylinder, "ProjectileTemplate",
                LoadOrCreateMaterial("CoinGoldUnlit", new Color(1f, 0.8f, 0.18f), unlit: true), new Vector3(0.55f, 0.06f, 0.55f));
            coin.transform.SetParent(view.transform, false);

            // 突風（弧の形の風の線 3 本）と風の帯（枠と流れる線 6 本）。線だけで作る。
            var gust = new GameObject("GustTemplate");
            gust.transform.SetParent(view.transform, false);
            for (int i = 0; i < 3; i++)
            {
                CreateIndicatorLine(gust.transform, "Streak" + i, lineMaterial, 0.12f - 0.02f * i);
            }
            var windZone = new GameObject("WindZoneTemplate");
            windZone.transform.SetParent(view.transform, false);
            LineRenderer outline = CreateIndicatorLine(windZone.transform, "Outline", lineMaterial, 0.06f);
            outline.startColor = outline.endColor = new Color(0.6f, 1f, 0.45f, 0.35f);
            for (int i = 0; i < 6; i++)
            {
                LineRenderer streak = CreateIndicatorLine(windZone.transform, "Streak" + i, lineMaterial, 0.08f);
                streak.startColor = new Color(0.85f, 1f, 0.75f, 0f);
                streak.endColor = new Color(0.7f, 1f, 0.5f, 0.75f);
            }

            // ワープポータル（輪、らせん、つながりの線）、ミサイル（弾と軌跡）、ビーム（光と芯）。
            var portal = new GameObject("PortalTemplate");
            portal.transform.SetParent(view.transform, false);
            CreateIndicatorLine(portal.transform, "Ring", lineMaterial, 0.14f);
            CreateIndicatorLine(portal.transform, "Swirl", lineMaterial, 0.07f);
            CreateIndicatorLine(portal.transform, "Link", lineMaterial, 0.05f);
            GameObject missile = CreateVisual(PrimitiveType.Cube, "MissileTemplate", LoadOrCreateMaterial("Missile", new Color(0.85f, 0.7f, 1f), unlit: true),
                new Vector3(0.8f, 0.28f, 0.28f));
            missile.transform.SetParent(view.transform, false);
            CreateIndicatorLine(missile.transform, "Trail", lineMaterial, 0.18f);
            var beam = new GameObject("BeamTemplate");
            beam.transform.SetParent(view.transform, false);
            CreateIndicatorLine(beam.transform, "Glow", lineMaterial, 1.5f);
            CreateIndicatorLine(beam.transform, "Core", lineMaterial, 0.4f);

            // PASTRY CHEF: わたがしの足場（横長に並んだ雲の玉）、飛ぶクリーム（玉）、張り付いたクリーム（大きさ 1 の板）、マカロン。
            var candy = new GameObject("CottonCandyTemplate");
            candy.transform.SetParent(view.transform, false);
            Material candyPink = LoadOrCreateMaterial("CottonCandyPink", new Color(1f, 0.72f, 0.88f));
            Material candyWhite = LoadOrCreateMaterial("CottonCandyWhite", new Color(1f, 0.9f, 0.96f));
            for (int i = 0; i < 5; i++)
            {
                GameObject puff = CreateVisual(PrimitiveType.Sphere, "Puff" + i, i % 2 == 0 ? candyPink : candyWhite,
                    new Vector3(1.2f, 0.85f - 0.1f * Mathf.Abs(i - 2), 0.9f));
                puff.transform.SetParent(candy.transform, false);
                puff.transform.localPosition = new Vector3(-1.4f + 0.7f * i, 0f, 0f);
            }
            for (int i = 0; i < 2; i++)
            {
                GameObject top = CreateVisual(PrimitiveType.Sphere, "TopPuff" + i, candyWhite, new Vector3(1f, 0.6f, 0.8f));
                top.transform.SetParent(candy.transform, false);
                top.transform.localPosition = new Vector3(-0.6f + 1.2f * i, 0.22f, 0f);
            }
            var creamShot = new GameObject("CreamShotTemplate");
            creamShot.transform.SetParent(view.transform, false);
            Material cream = LoadOrCreateMaterial("CreamUnlit", Color.white, unlit: true);
            CreateVisual(PrimitiveType.Sphere, "Drop", cream, new Vector3(0.32f, 0.32f, 0.32f)).transform.SetParent(creamShot.transform, false);
            var creamPatch = new GameObject("CreamPatchTemplate");
            creamPatch.transform.SetParent(view.transform, false);
            CreateVisual(PrimitiveType.Cube, "Patch", cream, Vector3.one).transform.SetParent(creamPatch.transform, false);
            var macaron = new GameObject("MacaronTemplate");
            macaron.transform.SetParent(view.transform, false);
            Material macaronShell = LoadOrCreateMaterial("MacaronShellUnlit", Color.white, unlit: true);
            // マカロンは半径 0.9m（TeaPartyTuning.Radius の初期値。ユーザーの要望で 3 倍にした、2026-10-21）。
            GameObject shellTop = CreateVisual(PrimitiveType.Cylinder, "ShellTop", macaronShell, new Vector3(1.8f, 0.21f, 1.8f));
            shellTop.transform.SetParent(macaron.transform, false);
            shellTop.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            GameObject shellBottom = CreateVisual(PrimitiveType.Cylinder, "ShellBottom", macaronShell, new Vector3(1.8f, 0.21f, 1.8f));
            shellBottom.transform.SetParent(macaron.transform, false);
            shellBottom.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            CreateVisual(PrimitiveType.Cylinder, "Filling", LoadOrCreateMaterial("MacaronFilling", new Color(1f, 0.96f, 0.88f), unlit: true),
                new Vector3(1.5f, 0.12f, 1.5f)).transform.SetParent(macaron.transform, false);

            // デジタルスケール（量りとボウル）、雷の波動（線だけ）、ボールライトニング（光る球と周りのジグザグ）。
            var scale = new GameObject("ScaleTemplate");
            scale.transform.SetParent(view.transform, false);
            CreateVisual(PrimitiveType.Cube, "ScaleBody", LoadOrCreateMaterial("ScaleBody", new Color(0.72f, 0.74f, 0.78f)), new Vector3(1.2f, 0.25f, 1f))
                .transform.SetParent(scale.transform, false);
            GameObject display = CreateVisual(PrimitiveType.Cube, "ScaleDisplay", LoadOrCreateMaterial("ScaleDisplay", new Color(0.2f, 0.9f, 0.4f), unlit: true),
                new Vector3(0.5f, 0.12f, 0.05f));
            display.transform.SetParent(scale.transform, false);
            display.transform.localPosition = new Vector3(0f, 0f, -0.5f);
            GameObject bowl = CreateVisual(PrimitiveType.Sphere, "ScaleBowl", LoadOrCreateMaterial("ScaleBowl", new Color(0.92f, 0.94f, 0.97f)), new Vector3(1.1f, 0.55f, 1.1f));
            bowl.transform.SetParent(scale.transform, false);
            bowl.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            var shockWave = new GameObject("ShockWaveTemplate");
            shockWave.transform.SetParent(view.transform, false);
            CreateIndicatorLine(shockWave.transform, "Spark", lineMaterial, 0.16f);
            var ballLightning = new GameObject("BallLightningTemplate");
            ballLightning.transform.SetParent(view.transform, false);
            CreateVisual(PrimitiveType.Sphere, "Core", LoadOrCreateMaterial("BallLightningUnlit", Color.white, unlit: true), new Vector3(1f, 1f, 1f))
                .transform.SetParent(ballLightning.transform, false);
            CreateIndicatorLine(ballLightning.transform, "Spark", lineMaterial, 0.07f);

            foreach (GameObject template in new[] { ball, safe, coin, gust, windZone, portal, missile, beam, candy, creamShot, creamPatch, macaron, scale, shockWave, ballLightning })
            {
                foreach (Collider collider in template.GetComponentsInChildren<Collider>())
                {
                    Object.DestroyImmediate(collider);
                }
                template.SetActive(false);
            }
            SetReference(view, "_source", source);
            SetReferenceArray(view, "_templates", new Object[] { ball, safe, coin, gust, windZone, portal, missile, beam, candy, creamShot, creamPatch, macaron, scale, shockWave, ballLightning });
            BurstEffectView explosion = CreateBurst("ExplosionTemplate", view.transform);
            explosion.Configure(new Color(0.85f, 0.6f, 1f), false, 0.45f, 0.3f, 2.6f, 12, 2.4f, 0.22f, string.Empty, 0, 0.12f);
            explosion.gameObject.SetActive(false);
            SetReference(view, "_explosionTemplate", explosion);
            SetReference(view, "_camera", Object.FindFirstObjectByType<Camera>());
            if (audio != null)
            {
                SetReference(view, "_audio", audio);
            }
        }

        /// <summary>
        /// 試合の表示（始まる前の演出、残り時間、結果。docs/12）。source は ISimulationFeed、controls は結果の IMGUI のボタン（IMatchControls。
        /// ゲームの流れの試合のシーンでは、ボタンの代わりに ResultsMenu を置く）。
        /// </summary>
        internal static MatchHud CreateMatchHud(MonoBehaviour source, GameAudio audio, MonoBehaviour controls = null)
        {
            var hud = new GameObject("MatchHud").AddComponent<MatchHud>();
            SetReference(hud, "_source", source);
            SetReference(hud, "_audio", audio);
            if (controls != null)
            {
                SetReference(hud, "_controls", controls);
            }
            // 試合の始まりの空撮のカメラ（D-98 の I2。カウントダウンの間だけ Cinemachine を止めてカメラを動かす）。
            Camera mainCamera = Object.FindFirstObjectByType<Camera>();
            var intro = new GameObject("MatchIntroCamera").AddComponent<MatchIntroCamera>();
            SetReference(intro, "_source", source);
            SetReference(intro, "_camera", mainCamera);
            if (mainCamera != null && mainCamera.TryGetComponent(out CinemachineBrain brain))
            {
                SetReference(intro, "_brain", brain);
            }
            // ミッションサバイバル（M-10。docs/23 T10-7）の表示（ミッションの試合のときだけ描く）。
            var missions = new GameObject("MissionHud").AddComponent<MissionHud>();
            SetReference(missions, "_source", source);
            SetReference(missions, "_audio", audio);
            // キャラクターと重なった HUD を透かす仕組み（試合の HUD のあるシーンに 1 つ。ユーザーの要望、2026-10-30）。
            var occlusion = new GameObject("HudOcclusion").AddComponent<HudOcclusion>();
            SetReference(occlusion, "_source", source);
            SetReference(occlusion, "_camera", Object.FindFirstObjectByType<Camera>());
            return hud;
        }

        /// <summary>
        /// 試合の後のリプレイの見せ方（docs/23 T10-11。V-1 決着の場面のスロー・V-2 ハイライト）。source は ISimulationFeed と
        /// IInstantReplaySource（LocalMatchRunner・OnlineRunner）。見せている間だけ Cinemachine を止めてカメラを動かす。
        /// </summary>
        internal static InstantReplayView CreateInstantReplayView(MonoBehaviour source, GameAudio audio)
        {
            Camera mainCamera = Object.FindFirstObjectByType<Camera>();
            var view = new GameObject("InstantReplayView").AddComponent<InstantReplayView>();
            SetReference(view, "_source", source);
            SetReference(view, "_camera", mainCamera);
            SetReference(view, "_audio", audio);
            if (mainCamera != null && mainCamera.TryGetComponent(out CinemachineBrain brain))
            {
                SetReference(view, "_brain", brain);
            }
            return view;
        }

        /// <summary>試合中のお知らせ（タイマーの下の札と、画面を横切る帯。ユーザーの選択、2026-10-14）。source は ISimulationFeed。</summary>
        internal static void CreateNoticeHud(MonoBehaviour source)
        {
            var hud = new GameObject("NoticeHud").AddComponent<NoticeHud>();
            SetReference(hud, "_source", source);
        }

        // 100 枚のコインの枚数（ユーザーの要望、2026-10-13）。
        internal const int JackpotValue = 100;

        /// <summary>
        /// コインの出現地点（docs/12 T4-4）と、コインの表示（回る金色のコイン）、所持コインと「+n」の表示を作る。
        /// source は ISimulationFeed。
        /// </summary>
        internal static void CreateCoins((Vector2 Position, int Value)[] spawns, Vector2[] jackpotSpots, MonoBehaviour source, EdgeGuideLayer guides)
        {
            CreateCoinSpawns(spawns, jackpotSpots);
            CreateCoinViews(source, guides);
        }

        /// <summary>コインの出現地点と 100 枚のコインの候補の地点（CoinSpawnAuthoring。ステージのシーンに置く。docs/15 T6-2）。</summary>
        internal static void CreateCoinSpawns((Vector2 Position, int Value)[] spawns, Vector2[] jackpotSpots)
        {
            var root = new GameObject("CoinSpawns").transform;
            for (int i = 0; i < spawns.Length; i++)
            {
                var point = new GameObject($"CoinSpawn{i + 1}_{spawns[i].Value}");
                point.transform.SetParent(root, false);
                point.transform.position = new Vector3(spawns[i].Position.x, spawns[i].Position.y, 0f);
                point.AddComponent<CoinSpawnAuthoring>().Configure(spawns[i].Value);
            }
            // 100 枚のコインの候補の地点（残り 1 分に、この中の1つに出る）。
            for (int i = 0; i < jackpotSpots.Length; i++)
            {
                var point = new GameObject($"JackpotSpot{i + 1}");
                point.transform.SetParent(root, false);
                point.transform.position = new Vector3(jackpotSpots[i].x, jackpotSpots[i].y, 0f);
                point.AddComponent<CoinSpawnAuthoring>().Configure(JackpotValue, Airerage.Core.Economy.CoinSpawnKind.Jackpot);
            }
        }

        /// <summary>コインの表示（CoinView、CoinHud。試合の仕組みのシーンに置く。出現地点は実行が読み込んだシーンから集める）。</summary>
        internal static void CreateCoinViews(MonoBehaviour source, EdgeGuideLayer guides)
        {
            // 見た目の見本（CoinLook の順: 1 枚は金色、3 枚は金色のピラミッド、5 枚は赤、100 枚は虹色に光る）。どれも光の影響を受けない
            // 材質（火口の赤い光などで色が変わらないように。ユーザーの要望、2026-10-21）で、真ん中に少し暗い円（陰がなくても 1 枚ずつ見分ける）。
            Material gold = LoadOrCreateMaterial("CoinGoldUnlit", new Color(1f, 0.8f, 0.18f), unlit: true);
            Material goldInner = LoadOrCreateMaterial("CoinGoldInnerUnlit", new Color(0.86f, 0.6f, 0.08f), unlit: true);
            Material red = LoadOrCreateMaterial("CoinRedUnlit", new Color(0.95f, 0.16f, 0.12f), unlit: true);
            Material redInner = LoadOrCreateMaterial("CoinRedInnerUnlit", new Color(0.66f, 0.07f, 0.05f), unlit: true);
            Material rainbow = LoadOrCreateMaterial("CoinRainbow", Color.white, unlit: true);
            var view = new GameObject("Coins").AddComponent<CoinView>();
            GameObject single = CreateCoinTemplate("CoinSingle", view.transform, gold, goldInner, 0.7f, new[] { Vector2.zero });
            GameObject triple = CreateCoinTemplate("CoinTriple", view.transform, gold, goldInner, 0.6f,
                new[] { new Vector2(0f, 0.29f), new Vector2(-0.33f, -0.28f), new Vector2(0.33f, -0.28f) });
            GameObject redCoin = CreateCoinTemplate("CoinRed", view.transform, red, redInner, 0.75f, new[] { Vector2.zero });
            GameObject jackpot = CreateCoinTemplate("CoinRainbow", view.transform, rainbow, null, 1.1f, new[] { Vector2.zero });
            var lineMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            jackpot.AddComponent<RainbowCoinGlow>().Configure(
                jackpot.GetComponentsInChildren<MeshRenderer>(),
                CreateIndicatorLine(jackpot.transform, "Halo", lineMaterial, 0.14f),
                CreateIndicatorLine(jackpot.transform, "Wave", lineMaterial, 0.08f));
            SetReference(view, "_source", source);
            SetReferenceArray(view, "_templates", new Object[] { single, triple, redCoin, jackpot });
            // 赤いコインの出現地点の、次に出るまでのゲージの見本（文字なし。CoinView が地点ごとに複製する）。
            RingGaugeView gauge = CreateRingGauge("RespawnGaugeTemplate", view.transform, string.Empty, 0.75f, new Color(1f, 0.3f, 0.25f, 0.8f));
            SetReference(view, "_respawnGauge", gauge);

            var hud = new GameObject("CoinHud").AddComponent<CoinHud>();
            SetReference(hud, "_source", source);
            SetReference(hud, "_camera", Object.FindFirstObjectByType<Camera>());
            // 頭上の番号の札がある試合（ローカル・チーム対戦・リプレイ）では、所持コインを札の隣に並べる。
            PlayerTagHud tags = Object.FindFirstObjectByType<PlayerTagHud>();
            if (tags != null)
            {
                SetReference(hud, "_tags", tags);
            }
            SetReference(hud, "_guides", guides);
        }

        /// <summary>画面の外の物の誘導表示（矢印と札）をまとめて描く層（EdgeGuideLayer）。</summary>
        internal static EdgeGuideLayer CreateEdgeGuides()
        {
            var layer = new GameObject("EdgeGuides").AddComponent<EdgeGuideLayer>();
            SetReference(layer, "_camera", Object.FindFirstObjectByType<Camera>());
            return layer;
        }

        /// <summary>ほかのプレイヤーが画面の外にいるときの誘導表示（PlayerGuides）。</summary>
        internal static void CreatePlayerGuides(MonoBehaviour source, EdgeGuideLayer guides)
        {
            var view = new GameObject("PlayerGuides").AddComponent<PlayerGuides>();
            SetReference(view, "_source", source);
            SetReference(view, "_guides", guides);
        }

        /// <summary>
        /// 拠点の候補の地点（BankSpotAuthoring。spots[0] が試合の始まりの拠点）と、拠点の表示（BankView。輪、回る弧、光の柱、
        /// 次の地点の輪）を作る（docs/12 T4-7）。
        /// </summary>
        internal static void CreateBank(Vector2[] spots, MonoBehaviour source, GameAudio audio, EdgeGuideLayer guides)
        {
            CreateBankSpots(spots);
            CreateBankView(source, audio, guides);
        }

        /// <summary>拠点の候補の地点（BankSpotAuthoring。ステージのシーンに置く。docs/15 T6-2）。</summary>
        internal static void CreateBankSpots(Vector2[] spots)
        {
            var root = new GameObject("BankSpots").transform;
            for (int i = 0; i < spots.Length; i++)
            {
                var point = new GameObject(i == 0 ? "BankSpot1_First" : $"BankSpot{i + 1}");
                point.transform.SetParent(root, false);
                point.transform.position = new Vector3(spots[i].x, spots[i].y, 0f);
                point.AddComponent<BankSpotAuthoring>().Configure(i == 0);
            }
        }

        /// <summary>拠点の表示（BankView。試合の仕組みのシーンに置く）。</summary>
        internal static void CreateBankView(MonoBehaviour source, GameAudio audio, EdgeGuideLayer guides)
        {
            // 輪・弧・柱の線は光る線（幅の真ん中ほど明るく、にじむ。D-97。2026-11-17 の要望: BANK も足場と同じ質感に）。
            Material material = LoadOrCreateShaderMaterial("GlowLine", "Airerage/GlowLine", m =>
            {
                m.SetFloat("_Intensity", 2f);
                m.SetFloat("_Core", 0.6f);
            });
            var view = new GameObject("Bank").AddComponent<BankView>();
            SetReference(view, "_source", source);
            SetReference(view, "_camera", Object.FindFirstObjectByType<Camera>());
            SetReference(view, "_ring", CreateIndicatorLine(view.transform, "Ring", material, 0.22f));
            SetReference(view, "_sweep", CreateIndicatorLine(view.transform, "Sweep", material, 0.14f));
            SetReference(view, "_beam", CreateIndicatorLine(view.transform, "Beam", material, 1.6f));
            SetReference(view, "_next", CreateIndicatorLine(view.transform, "Next", material, 0.14f));
            SetReference(view, "_audio", audio);
            SetReference(view, "_guides", guides);
            // 遠くからも見える高い光の柱（D-97 の V12。今の拠点と、予告中の次の地点）。色と濃さは BankView が描くときに塗る。
            Material pillar = LoadOrCreateShaderMaterial("BankPillar", "Airerage/LightPillar", m => m.SetFloat("_StreakSpeed", 0.6f));
            SetReference(view, "_pillar", CreatePillar(view.transform, "Pillar", pillar));
            SetReference(view, "_nextPillar", CreatePillar(view.transform, "NextPillar", pillar));
            // ホットエリア（30 秒ごとのフルーツとコイン。拠点と同じく試合の仕組みのシーンに置く。2026-11-02）。
            CreateHotAreaView(source, audio, guides);
        }

        /// <summary>
        /// ホットエリアの表示（HotAreaView。ユーザーの要望、2026-11-02）: フルーツの見た目（光の影響を受けない橙色の実、茶色のへた、緑の葉）、
        /// 予告の輪、取ったときの光と「+30%」。
        /// </summary>
        internal static void CreateHotAreaView(MonoBehaviour source, GameAudio audio, EdgeGuideLayer guides)
        {
            var material = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            var view = new GameObject("HotArea").AddComponent<HotAreaView>();
            var fruit = new GameObject("Fruit");
            fruit.transform.SetParent(view.transform, false);
            CreateVisual(PrimitiveType.Sphere, "Body", LoadOrCreateMaterial("HotFruitUnlit", new Color(1f, 0.5f, 0.12f), unlit: true),
                new Vector3(0.95f, 0.9f, 0.95f)).transform.SetParent(fruit.transform, false);
            GameObject stem = CreateVisual(PrimitiveType.Cylinder, "Stem", LoadOrCreateMaterial("HotFruitStemUnlit", new Color(0.42f, 0.26f, 0.12f), unlit: true),
                new Vector3(0.07f, 0.14f, 0.07f));
            stem.transform.SetParent(fruit.transform, false);
            stem.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            GameObject leaf = CreateVisual(PrimitiveType.Sphere, "Leaf", LoadOrCreateMaterial("HotFruitLeafUnlit", new Color(0.35f, 0.85f, 0.3f), unlit: true),
                new Vector3(0.42f, 0.08f, 0.2f));
            leaf.transform.SetParent(fruit.transform, false);
            leaf.transform.localPosition = new Vector3(0.2f, 0.55f, 0f);
            leaf.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
            fruit.SetActive(false);
            BurstEffectView burst = CreateBurst("HotFruitBurst", view.transform);
            burst.Configure(new Color(1f, 0.7f, 0.25f, 1f), false, 0.6f, 0.4f, 3f, 10, 1.6f, 0.14f, "+30%", 40, 0f);
            SetReference(view, "_source", source);
            SetReference(view, "_camera", Object.FindFirstObjectByType<Camera>());
            SetReference(view, "_fruit", fruit.transform);
            SetReference(view, "_ring", CreateIndicatorLine(view.transform, "Ring", material, 0.12f));
            SetReference(view, "_burst", burst);
            SetReference(view, "_audio", audio);
            SetReference(view, "_guides", guides);
        }

        /// <summary>右上の全員の情報（ScoreboardHud。順位の順に並ぶ札）。</summary>
        internal static void CreateScoreboard(MonoBehaviour source, GameAudio audio)
        {
            var hud = new GameObject("Scoreboard").AddComponent<ScoreboardHud>();
            SetReference(hud, "_source", source);
            SetReference(hud, "_audio", audio);
        }

        /// <summary>試合の終盤の雰囲気（MatchAtmosphere。100 枚のコインの予告から、緊張感のある BGM と赤い空）。</summary>
        internal static void CreateAtmosphere(MonoBehaviour source, GameAudio audio)
        {
            var atmosphere = new GameObject("Atmosphere").AddComponent<MatchAtmosphere>();
            SetReference(atmosphere, "_source", source);
            SetReference(atmosphere, "_audio", audio);
        }

        // コインの見た目の見本: 空の親の下に、面をカメラに向けたコイン（円柱）を faces の位置に置く。
        // inner は、面の真ん中の少し暗い円の材質（なければ作らない）。面より少し厚くして、両側から見える。
        private static GameObject CreateCoinTemplate(string name, Transform parent, Material material, Material inner, float diameter, Vector2[] faces)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            for (int i = 0; i < faces.Length; i++)
            {
                GameObject face = CreateVisual(PrimitiveType.Cylinder, $"Face{i + 1}", material, new Vector3(diameter, 0.05f, diameter));
                face.transform.SetParent(root.transform, false);
                face.transform.localPosition = new Vector3(faces[i].x, faces[i].y, 0f);
                face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                face.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (inner != null)
                {
                    GameObject center = CreateVisual(PrimitiveType.Cylinder, "Inner", inner, new Vector3(0.68f, 1.25f, 0.68f));
                    center.transform.SetParent(face.transform, false);
                    center.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            return root;
        }

        /// <summary>ガードとジャストガードの表示（光る輪、広がる輪、光の筋。文字はシーンのカメラで画面に写す）。</summary>
        internal static GuardEffectView CreateGuardEffect(string name, Transform parent, Color playerColor)
        {
            var material = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<GuardEffectView>();
            view.Configure(playerColor);
            SetReference(view, "_glow", CreateIndicatorLine(root.transform, "Glow", material, 0.14f));
            SetReference(view, "_burst", CreateIndicatorLine(root.transform, "Burst", material, 0.3f));
            SetReference(view, "_rays", CreateIndicatorLine(root.transform, "Rays", material, 0.1f));
            SetReference(view, "_camera", Object.FindFirstObjectByType<Camera>());
            return view;
        }

        /// <summary>
        /// 円形のゲージ（斜めの区切りの輪に光る先端の導火線。見た目は SlantedRingGauge。D-76）。label が空でなければ、シーンのカメラで
        /// 画面に写して右上の斜めの札に出す（sceneCamera が false なら、カメラのないステージのシーン用に参照を付けず、試合のシーンの
        /// メインカメラを使う）。大きさの影響を受けないように、キャラクターの子にしない。
        /// </summary>
        internal static RingGaugeView CreateRingGauge(string name, Transform parent, string label, float radius, Color? color = null,
            bool sceneCamera = true)
        {
            var material = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<RingGaugeView>();
            view.Configure(label, radius, color);
            SetReference(view, "_material", material);
            if (sceneCamera)
            {
                SetReference(view, "_camera", Object.FindFirstObjectByType<Camera>());
            }
            return view;
        }

        /// <summary>
        /// 撃破技のチャージのエフェクト（輪2つと光の筋。キャラクターの子にしない。大きさの影響を受けないように）。
        /// 「CHARGE!」の文字はシーンのカメラで画面に写す。
        /// </summary>
        internal static ChargeEffectView CreateChargeEffect(string name)
        {
            var material = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            var root = new GameObject(name);
            var view = root.AddComponent<ChargeEffectView>();
            SetReference(view, "_ring", CreateIndicatorLine(root.transform, "Ring", material, 0.1f));
            SetReference(view, "_pulse", CreateIndicatorLine(root.transform, "Pulse", material, 0.08f));
            SetReference(view, "_rays", CreateIndicatorLine(root.transform, "Rays", material, 0.06f));
            SetReference(view, "_camera", Object.FindFirstObjectByType<Camera>());
            return view;
        }

        /// <summary>ダミー（攻撃を当てて試す相手）の色。</summary>
        internal static Material LoadDummyMaterial()
        {
            return LoadOrCreateMaterial("Dummy", new Color(0.55f, 0.5f, 0.6f));
        }

        /// <summary>ワイヤーの線と、接続点の印、接続を保てる残り時間のゲージ（接続点の周り）。</summary>
        internal static WireView CreateWireView(string name, Transform parent, Material wireMaterial, Material attachedAnchorMaterial)
        {
            var wireGo = new GameObject(name);
            wireGo.transform.SetParent(parent, false);
            var line = wireGo.AddComponent<LineRenderer>();
            line.sharedMaterial = wireMaterial;
            line.widthMultiplier = 0.06f;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            GameObject anchorMarker = CreateVisual(PrimitiveType.Sphere, "AttachedAnchor", attachedAnchorMaterial, Vector3.one * 0.3f);
            anchorMarker.transform.SetParent(wireGo.transform, false);
            var wireView = wireGo.AddComponent<WireView>();
            SetReference(wireView, "_anchorMarker", anchorMarker.transform);
            SetReference(wireView, "_attachGauge", CreateRingGauge(name + "AttachGauge", wireGo.transform, string.Empty, 0.55f));
            return wireView;
        }

        /// <summary>ビルド設定のシーン一覧に加える（PlayMode テストで名前から読み込むため）。</summary>
        internal static void AddToBuildSettings(string path)
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            foreach (EditorBuildSettingsScene existing in scenes)
            {
                if (existing.path == path)
                {
                    return;
                }
            }
            var updated = new EditorBuildSettingsScene[scenes.Length + 1];
            scenes.CopyTo(updated, 0);
            updated[scenes.Length] = new EditorBuildSettingsScene(path, true);
            EditorBuildSettings.scenes = updated;
        }

        /// <summary>計測コースの範囲（トリガーの BoxCollider）と、その枠の表示を作る。</summary>
        private static void CreateZone(Transform parent, Zone zone, Material frameMaterial)
        {
            string name = zone.Kind == CourseZone.ZoneKind.Start ? "Start" : $"Goal_{zone.Course}";
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector2 center = (zone.Min + zone.Max) * 0.5f;
            Vector2 size = zone.Max - zone.Min;
            go.transform.localPosition = new Vector3(center.x, center.y, 0f);
            var collider = go.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(size.x, size.y, 1f);
            go.AddComponent<CourseZone>().Configure(zone.Kind, zone.Course);

            // 枠（上下左右の4本の棒）
            float w = ZoneFrameWidth;
            CreateFrameBar(go.transform, frameMaterial, new Vector3(0f, size.y * 0.5f, ZoneFrameZ), new Vector3(size.x, w, w));
            CreateFrameBar(go.transform, frameMaterial, new Vector3(0f, -size.y * 0.5f, ZoneFrameZ), new Vector3(size.x, w, w));
            CreateFrameBar(go.transform, frameMaterial, new Vector3(-size.x * 0.5f, 0f, ZoneFrameZ), new Vector3(w, size.y, w));
            CreateFrameBar(go.transform, frameMaterial, new Vector3(size.x * 0.5f, 0f, ZoneFrameZ), new Vector3(w, size.y, w));
        }

        private static void CreateFrameBar(Transform parent, Material material, Vector3 localPosition, Vector3 scale)
        {
            GameObject bar = CreateVisual(PrimitiveType.Cube, "Frame", material, scale);
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = localPosition;
            bar.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// 仮の BGM と効果音（音はその場で合成する。ユーザーの要望、2026-10-13）。状態の変化から効果音を鳴らす部品も付ける
        /// （source は SimulationRunner か OnlineRunner。ISimulationFeed）。
        /// </summary>
        internal static GameAudio CreateAudio(MonoBehaviour source)
        {
            var go = new GameObject("Audio");
            var audio = go.AddComponent<GameAudio>();
            var events = go.AddComponent<CombatSoundEvents>();
            SetReference(events, "_source", source);
            SetReference(events, "_audio", audio);
            return audio;
        }

        /// <summary>デバッグ機能（操作、表示、入力の記録と再生、軌跡）。docs/06_prototype_plan.md T1-9。</summary>
        internal static DebugHud CreateDebugTools(SimulationRunner runner, InputActionAsset inputActions, GameAudio audio)
        {
            var root = new GameObject("DebugTools");
            var controls = root.AddComponent<DebugControls>();
            SetReference(controls, "_runner", runner);
            SetReference(controls, "_inputActions", inputActions);
            SetReference(controls, "_audio", audio);
            // 右下のトレーニングの表示（F4 で出す・隠す。ユーザーの要望、2026-10-30）。
            var hud = root.AddComponent<DebugHud>();
            SetReference(hud, "_runner", runner);
            SetReference(controls, "_hud", hud);
            var replay = root.AddComponent<ReplayControls>();
            SetReference(replay, "_runner", runner);
            SetReference(replay, "_inputActions", inputActions);
            // F3 でキャラクターを切り替えたときの、ロゴと名前（docs/13 T5-8）。
            var banner = root.AddComponent<CharacterSwitchBanner>();
            SetReference(banner, "_runner", runner);

            var material = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            LineRenderer trailLine = CreateIndicatorLine(root.transform, "Trail", material, 0.05f);
            var trail = trailLine.gameObject.AddComponent<TrailView>();
            SetReference(trail, "_runner", runner);
            return hud;
        }

        /// <summary>
        /// 照準のインジケーター（四角い点線の導線、照準器と結果の文字、波紋、射程の弧。ユーザーの選択、2026-11-02）。毎フレーム作り直す
        /// 頂点の色つきのメッシュで描く。材質は AimIndicatorOverlay（Sprites-Default と同じ色の半透明で、奥行きはキャラクターと同じまま、
        /// 手前の物に隠れる所も薄く重ねて見せる。2026-11-12）。baseColor は射程の弧と導線の根元の色（ローカル対戦はプレイヤーの色。
        /// なければワイヤーの紫）。
        /// </summary>
        internal static AimIndicatorView CreateAimIndicator(Color? baseColor = null)
        {
            Material material = LoadOrCreateAimMaterial();

            var root = new GameObject("AimIndicator");
            root.AddComponent<MeshFilter>();
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var view = root.AddComponent<AimIndicatorView>();
            SetReference(view, "_camera", Object.FindFirstObjectByType<Camera>());
            if (baseColor.HasValue)
            {
                Color color = baseColor.Value;
                color.a = 0.95f;
                var serialized = new SerializedObject(view);
                serialized.FindProperty("_baseColor").colorValue = color;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return view;
        }

        /// <summary>照準のインジケーターの材質（Assets/_Project/Materials/AimIndicatorOverlay.mat。なければシェーダーから作る）。</summary>
        internal static Material LoadOrCreateAimMaterial()
        {
            string path = $"{MaterialFolder}/{AimMaterialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }
            Shader shader = Shader.Find(AimShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"シェーダーが見つからない: {AimShaderName}（Assets/_Project/Shaders/AimIndicatorOverlay.shader）");
            }
            EnsureFolder(MaterialFolder);
            material = new Material(shader) { name = AimMaterialName };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>
        /// ワイヤーが外れたときの表示（×印と MISS、青い火花と BLOCK!）。source は自分のキャラクターを読む ISimulationFeed
        /// （SimulationRunner か OnlineRunner）。半透明にするため Sprites-Default を使う。
        /// </summary>
        internal static void CreateMissIndicator(MonoBehaviour source, Camera camera)
        {
            var material = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            var root = new GameObject("MissIndicator");
            LineRenderer cross = CreateIndicatorLine(root.transform, "Cross", material, 0.1f);
            var view = cross.gameObject.AddComponent<MissIndicatorView>();
            SetReference(view, "_source", source);
            SetReference(view, "_camera", camera);
        }

        /// <summary>攻撃の判定を描く線（キャラクターの子にしない。大きさの影響を受けないように）。</summary>
        internal static LineRenderer CreateHitboxLine(string name)
        {
            var material = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            LineRenderer line = CreateIndicatorLine(null, name, material, 0.05f);
            line.startColor = line.endColor = new Color(1f, 0.2f, 0.2f, 0.9f);
            line.loop = true;
            line.enabled = false;
            return line;
        }

        internal static LineRenderer CreateIndicatorLine(Transform parent, string name, Material material, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.widthMultiplier = width;
            line.numCapVertices = 4;
            line.useWorldSpace = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        /// <summary>
        /// キャラクターを横から追従するカメラ（Cinemachine 3）。回転はせず、位置だけを合わせる。
        /// マウスホイールと十字キーの上下で距離を変えられる（CameraZoom）。
        /// </summary>
        internal static CinemachineCamera CreateFollowCamera(Transform target, InputActionAsset inputActions)
        {
            // カメラの位置は Cinemachine が決める（再生時にキャラクターへ合わせる）ので、ここでは置かない。
            Camera camera = Object.FindFirstObjectByType<Camera>();
            camera.gameObject.AddComponent<CinemachineBrain>();

            var go = new GameObject("FollowCamera");
            var virtualCamera = go.AddComponent<CinemachineCamera>();
            virtualCamera.Follow = target;
            LensSettings lens = LensSettings.Default;
            lens.FieldOfView = CameraFieldOfView;
            virtualCamera.Lens = lens;

            var composer = go.AddComponent<CinemachinePositionComposer>();
            composer.CameraDistance = CameraDistance;
            composer.Damping = new Vector3(CameraDamping, CameraDamping, 0f);
            composer.Composition = ScreenComposerSettings.Default; // デッドゾーンなし（画面の中央に合わせる）

            var zoom = go.AddComponent<CameraZoom>();
            SetReference(zoom, "_composer", composer);
            SetReference(zoom, "_inputActions", inputActions);
            return virtualCamera;
        }

        /// <summary>
        /// 基準のキャラクター（STANDARD）のアセット。ほかのキャラクターと同じく、ビルドのたびに CharacterPresets の値で作り直す
        /// （値はコードの 1 か所で決める。ロゴを設定するとアセットの全部の項目が書き出され、コードの初期値を変えても反映されなく
        /// なるため。docs/13 T5-8）。
        /// </summary>
        internal static CharacterConfigAsset LoadOrCreateCharacterConfig()
        {
            return WritePresetCharacter(CharacterConfigPath, CharacterPresets.Standard(), CharacterPresets.StandardName);
        }

        /// <summary>
        /// 選べるキャラクターの一覧（docs/13 T5-5、T5-6）を作り直す: character（STANDARD）と、CharacterPresets から作るキャラクター
        /// （RISK TAKER、STORM RUNNER、SPACE TRAVELER、PASTRY CHEF、SOLDERER、THIEF、JUGGERNAUT）。キャラクターのアセットは、ビルドのたびに CharacterPresets の値で作り直す
        /// （値はコードの 1 か所で決める）。仮のロゴ（CharacterLogoPainter）も描き直して設定する（docs/13 T5-8）。
        /// </summary>
        internal static CharacterRoster LoadOrCreateCharacterRoster(CharacterConfigAsset character)
        {
            CharacterConfigAsset riskTaker = WritePresetCharacter(RiskTakerPath, CharacterPresets.RiskTaker(), CharacterPresets.RiskTakerName);
            CharacterConfigAsset stormRunner = WritePresetCharacter(StormRunnerPath, CharacterPresets.StormRunner(), CharacterPresets.StormRunnerName);
            CharacterConfigAsset spaceTraveler = WritePresetCharacter(SpaceTravelerPath, CharacterPresets.SpaceTraveler(), CharacterPresets.SpaceTravelerName);
            AssignLogo(character, "Standard", CharacterLogoPainter.Standard());
            AssignLogo(riskTaker, "RiskTaker", CharacterLogoPainter.RiskTaker());
            AssignLogo(stormRunner, "StormRunner", CharacterLogoPainter.StormRunner());
            stormRunner.SetFace(Characters.CharacterFaceBaker.Load("StormRunner"));
            EditorUtility.SetDirty(stormRunner);
            AssignLogo(spaceTraveler, "SpaceTraveler", CharacterLogoPainter.SpaceTraveler());
            CharacterConfigAsset pastryChef = WritePresetCharacter(PastryChefPath, CharacterPresets.PastryChef(), CharacterPresets.PastryChefName);
            AssignLogo(pastryChef, "PastryChef", CharacterLogoPainter.PastryChef());
            CharacterConfigAsset solderer = WritePresetCharacter(SoldererPath, CharacterPresets.Solderer(), CharacterPresets.SoldererName);
            AssignLogo(solderer, "Solderer", CharacterLogoPainter.Solderer());
            CharacterConfigAsset thief = WritePresetCharacter(ThiefPath, CharacterPresets.Thief(), CharacterPresets.ThiefName);
            AssignLogo(thief, "Thief", CharacterLogoPainter.Thief());
            CharacterConfigAsset juggernaut = WritePresetCharacter(JuggernautPath, CharacterPresets.Juggernaut(), CharacterPresets.JuggernautName);
            AssignLogo(juggernaut, "Juggernaut", CharacterLogoPainter.Juggernaut());
            var roster = AssetDatabase.LoadAssetAtPath<CharacterRoster>(CharacterRosterPath);
            if (roster == null)
            {
                EnsureFolder(Path.GetDirectoryName(CharacterRosterPath));
                roster = ScriptableObject.CreateInstance<CharacterRoster>();
                AssetDatabase.CreateAsset(roster, CharacterRosterPath);
            }
            roster.Configure(new[] { character, riskTaker, stormRunner, spaceTraveler, pastryChef, solderer, thief, juggernaut });
            EditorUtility.SetDirty(roster);
            AssetDatabase.SaveAssets();
            return roster;
        }

        // 仮のロゴ（CharacterLogoPainter）を描き直して、キャラクターに設定する。ほかの絵（本番の絵）が設定されていれば、そのままにする。
        private static void AssignLogo(CharacterConfigAsset character, string fileName, Color[] pixels)
        {
            // ロゴは 1024 ピクセルの PNG（2026-11-14。前の 96 ピクセルの .asset は 2026-11-16 にユーザーの確認を得て消した）。
            string path = $"{CharacterLogoPainter.Folder}/{fileName}Logo.png";
            Texture2D logo = CharacterLogoPainter.Write(path, pixels);
            string current = character.Logo != null ? AssetDatabase.GetAssetPath(character.Logo) : null;
            if (string.IsNullOrEmpty(current) || current == path)
            {
                character.SetLogo(logo);
                EditorUtility.SetDirty(character);
            }
        }

        private static CharacterConfigAsset WritePresetCharacter(string path, Airerage.Core.Simulation.CharacterConfig config, string displayName)
        {
            var asset = AssetDatabase.LoadAssetAtPath<CharacterConfigAsset>(path);
            if (asset == null)
            {
                EnsureFolder(Path.GetDirectoryName(path));
                asset = ScriptableObject.CreateInstance<CharacterConfigAsset>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.Configure(config, displayName);
            CharacterProfiles.Apply(asset, displayName);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        internal static Material LoadOrCreateMaterial(string name, Color color, bool unlit = false)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }
            string shaderName = unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit";
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"シェーダーが見つからない: {shaderName}");
            }
            EnsureFolder(MaterialFolder);
            material = new Material(shader);
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // 拠点の光の柱の板（影を落とさない・受けない）。
        private static Renderer CreatePillar(Transform parent, string name, Material material)
        {
            GameObject go = CreateVisual(PrimitiveType.Quad, name, material, Vector3.one);
            go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        /// <summary>
        /// 自前のシェーダーの材質を作る（なければ作り、あれば同じアセットのまま値だけ当て直す。GUID を変えないので、シーンの参照が変わらない）。
        /// folder を省くと Assets/_Project/Materials。
        /// </summary>
        internal static Material LoadOrCreateShaderMaterial(string name, string shaderName, Action<Material> setup, string folder = null)
        {
            folder ??= MaterialFolder;
            string path = $"{folder}/{name}.mat";
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"シェーダーが見つからない: {shaderName}");
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                EnsureFolder(folder);
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            setup?.Invoke(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>見た目だけの物を作る（コライダーを外す。地形として読み込まれないように）。</summary>
        internal static GameObject CreateVisual(PrimitiveType type, string name, Material material, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        internal static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                throw new InvalidOperationException($"{target.GetType().Name} に {field} がない");
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (property.objectReferenceValue == null)
            {
                throw new InvalidOperationException($"{target.GetType().Name}.{field} に参照を設定できなかった");
            }
        }

        internal static void SetInt(Object target, string field, int value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                throw new InvalidOperationException($"{target.GetType().Name} に {field} がない");
            }
            property.intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetFloat(Object target, string field, float value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                throw new InvalidOperationException($"{target.GetType().Name} に {field} がない");
            }
            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetBool(Object target, string field, bool value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                throw new InvalidOperationException($"{target.GetType().Name} に {field} がない");
            }
            property.boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetReferenceArray(Object target, string field, Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null || !property.isArray)
            {
                throw new InvalidOperationException($"{target.GetType().Name} に配列 {field} がない");
            }
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void EnsureFolder(string folder)
        {
            folder = folder.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
