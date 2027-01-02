using System.Collections.Generic;
using System.Linq;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Movement;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// ステージのシーン（docs/15 T6-2、6.11）の配置を検査する。ステージを作り直したときに、置き方の誤り（地形に埋まった出現位置や
    /// コイン、床から浮いたジャンプ台、拠点の中のコイン、どこにも降りられない発射台）を見つけるため。遊び心地は確かめられない。
    /// </summary>
    public sealed class StageLayoutTests
    {
        private const string CatalogPath = "Assets/_Project/Data/Stages/StageCatalog.asset";

        // ステージ選択に並ぶ順（StageCatalog と同じ）。
        private static readonly string[] Stages =
        {
            "Stage_Athletic", "Stage_CityDay", "Stage_CityNight", "Stage_Volcano", "Stage_SnowSea", "Stage_SpaceStation",
            "Stage_Lab", "Stage_Kitchen", "Stage_Manor", "Stage_Stadium", "Stage_Wharf",
            // 2026-11-30 に加えたステージ（ユーザーの案）。
            "Stage_Alley", "Stage_Forest", "Stage_Aquarium", "Stage_Yashiki",
        };

        // コインの総量（出現地点の価値の合計）の下限。2026-10-21 に総量を 2 倍にした（ユーザーの要望。その前の総量の 2 倍）。
        private static readonly Dictionary<string, int> MinimumCoinTotals = new Dictionary<string, int>
        {
            { "Stage_Athletic", 366 }, { "Stage_CityDay", 356 }, { "Stage_CityNight", 354 }, { "Stage_Volcano", 360 }, { "Stage_SnowSea", 362 },
            { "Stage_SpaceStation", 278 },
            // 2026-10-26 に加えたステージ（ユーザーの案）。ほかのステージと同じくらい。
            { "Stage_Lab", 340 }, { "Stage_Kitchen", 340 }, { "Stage_Manor", 340 }, { "Stage_Stadium", 340 }, { "Stage_Wharf", 340 },
            { "Stage_Alley", 340 }, { "Stage_Forest", 340 }, { "Stage_Aquarium", 340 }, { "Stage_Yashiki", 340 },
        };

        // ステージ固有のギミック（どのステージにもあるジャンプ台・上昇気流・加速リング以外）。
        private static readonly Dictionary<string, StageZoneKind[]> UniqueGimmicks = new Dictionary<string, StageZoneKind[]>
        {
            { "Stage_CityDay", new[] { StageZoneKind.SpeedLane, StageZoneKind.Launcher, StageZoneKind.Gust } },
            { "Stage_CityNight", new[] { StageZoneKind.Bumper, StageZoneKind.Gust } },
            // 2026-11-20: 火山の浮かぶ噴石（バンパー）は転がる噴石（危険）に、噴火口（発射台）は噴気孔の強い風に。研究所のプラズマ球
            // （バンパー）は柱の上の電気の危険に（見た目に合わせて効果と配置も変える）。
            { "Stage_Volcano", new[] { StageZoneKind.Hazard, StageZoneKind.Launcher, StageZoneKind.Gust } },
            { "Stage_SnowSea", new[] { StageZoneKind.Ice, StageZoneKind.SpeedLane, StageZoneKind.Launcher, StageZoneKind.Hazard, StageZoneKind.Blizzard, StageZoneKind.Water } },
            { "Stage_SpaceStation", new[] { StageZoneKind.LowGravity, StageZoneKind.Warp, StageZoneKind.Launcher } },
            // 2026-10-26 のユーザーの要望で消したもの: 研究所のワープ・低重力・水、恐怖の館の水・風・ワープ・バンパー・低重力、競技場の風と
            // バンパー、埠頭の風。
            { "Stage_Lab", new[] { StageZoneKind.Gust, StageZoneKind.Hazard, StageZoneKind.SpeedLane } },
            { "Stage_Kitchen", new[] { StageZoneKind.Hazard, StageZoneKind.Launcher, StageZoneKind.Water, StageZoneKind.Ice, StageZoneKind.SpeedLane, StageZoneKind.Gust } },
            { "Stage_Manor", new[] { StageZoneKind.Hazard, StageZoneKind.Grab, StageZoneKind.Launcher } },
            { "Stage_Stadium", new[] { StageZoneKind.SpeedLane, StageZoneKind.Launcher } },
            // 2026-11-21: 埠頭の荷役の網（バンパー）は、ワイヤーで下がる動く足場（StagePlatformKind.Hoist）に。
            { "Stage_Wharf", new[] { StageZoneKind.Water, StageZoneKind.SpeedLane } },
            // 2026-11-30 の要望で作った 4 つのステージ（docs/16 6.10）。
            { "Stage_Alley", new[] { StageZoneKind.Ladder, StageZoneKind.Water, StageZoneKind.Gust, StageZoneKind.Launcher, StageZoneKind.Bumper } },
            // 2026-12-02 の要望で、秋の森は川のほかのギミックを消した（森の動物は仕掛け StageTrap）。
            { "Stage_Forest", new[] { StageZoneKind.Water } },
            // 2026-12-02 の要望で、水族館の噴き出す装置（発射台）を消し、歩くペンギンとアシカのビーチボールを仕掛け（StageTrap）にした。
            { "Stage_Aquarium", new[] { StageZoneKind.Water, StageZoneKind.Bumper, StageZoneKind.Ice, StageZoneKind.Gust } },
            { "Stage_Yashiki", new[] { StageZoneKind.Launcher, StageZoneKind.Water } },
        };

        // ユーザーの要望で消したギミック（2026-10-26）。残っていたら失敗する。
        private static readonly Dictionary<string, StageZoneKind[]> RemovedGimmicks = new Dictionary<string, StageZoneKind[]>
        {
            { "Stage_Lab", new[] { StageZoneKind.Warp, StageZoneKind.LowGravity, StageZoneKind.Water, StageZoneKind.Bumper } },
            { "Stage_Volcano", new[] { StageZoneKind.Bumper } },
            { "Stage_Forest", new[] { StageZoneKind.Gust, StageZoneKind.Hazard, StageZoneKind.JumpPad, StageZoneKind.BoostRing } },
            { "Stage_Manor", new[] { StageZoneKind.Warp, StageZoneKind.Water, StageZoneKind.LowGravity, StageZoneKind.Bumper, StageZoneKind.Gust } },
            { "Stage_Stadium", new[] { StageZoneKind.Gust, StageZoneKind.Bumper } },
            { "Stage_Wharf", new[] { StageZoneKind.Gust, StageZoneKind.Bumper } },
            { "Stage_Aquarium", new[] { StageZoneKind.Launcher } },
            { "Stage_Yashiki", new[] { StageZoneKind.Ladder, StageZoneKind.Warp, StageZoneKind.JumpPad, StageZoneKind.BoostRing } },
        };

        private static readonly NVector3 CharacterHalf = new NVector3(0.4f, 0.9f, 0.4f);
        private static readonly NVector3 CoinHalf = new NVector3(0.3f, 0.3f, 0.3f);

        private Scene _scene;
        private BoxTerrain _terrain;
        private StageBounds _bounds;
        private List<StageZone> _zones;
        private List<CoinSpawnPoint> _coins;
        private List<BankSpot> _banks;
        private List<NVector3> _spawns;
        private List<StagePlatform> _platforms;
        private List<StageTrap> _traps;
        private List<string> _errors;

        private void Open(string stage)
        {
            string[] found = AssetDatabase.FindAssets($"{stage} t:Scene");
            Assert.That(found.Length, Is.EqualTo(1), $"{stage} のシーンがない");
            _scene = EditorSceneManager.OpenScene(AssetDatabase.GUIDToAssetPath(found[0]), OpenSceneMode.Additive);
            Physics.SyncTransforms();
            _errors = new List<string>();
            _terrain = SceneTerrainBuilder.Build(1 << 0, _errors);
            StageBounds? bounds = KnockoutBounds.Find(_errors);
            Assert.That(bounds.HasValue, Is.True, "撃破の範囲がない");
            _bounds = bounds.Value;
            _zones = StageZoneAuthoring.Collect(_errors);
            _coins = CoinSpawnAuthoring.Collect(_errors);
            _banks = BankSpotAuthoring.Collect(_errors);
            _spawns = SpawnPointAuthoring.Collect().Select(p => p.ToNumerics()).ToList();
            _platforms = StagePlatformAuthoring.Collect(_errors);
            _traps = StageTrapAuthoring.Collect(_errors);
            Assert.That(_errors, Is.Empty, "ステージの読み込みで除いたものがある");
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
            {
                EditorSceneManager.CloseScene(_scene, true);
            }
        }

        [Test]
        public void Catalog_ListsEveryStage_InOrder()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>(CatalogPath);
            Assert.That(catalog.Stages.Select(s => s.SceneName).ToArray(), Is.EqualTo(Stages), "ステージの一覧とこのテストの一覧が違う");
        }

        [Test]
        public void EveryStage_HasADescription_InEnglishAndJapanese()
        {
            // ステージ選択の説明は、オプションの LANGUAGE で日本語と英語を切り替える（ユーザーの要望、2026-10-27）。
            var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>(CatalogPath);
            foreach (StageDefinition stage in catalog.Stages)
            {
                Assert.That(stage.Description, Is.Not.Empty, $"{stage.DisplayName} に英語の説明がない");
                Assert.That(stage.DescriptionJa.Any(c => c >= '\u3040' && c <= '\u30ff'), Is.True, $"{stage.DisplayName} に日本語の説明がない");
                // 半角の空白があると uGUI はそこで改行する（「40 秒」の間で行が変わった。2026-10-27）。
                Assert.That(stage.DescriptionJa, Does.Not.Contain(" "), $"{stage.DisplayName} の日本語の説明に半角の空白");
                Assert.That(stage.DescriptionIn(GameLanguage.English), Is.EqualTo(stage.Description));
                Assert.That(stage.DescriptionIn(GameLanguage.Japanese), Is.EqualTo(stage.DescriptionJa));
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void Spawns_AreInsideTheStage_StandingOnTheGround_AwayFromMovingGimmicks(string stage)
        {
            Open(stage);
            // チーム対戦は 8 人まで（docs/19 T9-4）。出現位置は散らして置く（D-84）。4 人までは最初の 4 つを使う。
            Assert.That(_spawns.Count, Is.EqualTo(8), "出現位置が 8 人分ない");
            for (int i = 0; i < _spawns.Count; i++)
            {
                for (int j = i + 1; j < _spawns.Count; j++)
                {
                    Assert.That(NVector3.Distance(_spawns[i], _spawns[j]), Is.GreaterThanOrEqualTo(3.5f),
                        $"出現位置 {i + 1} と {j + 1} が近すぎる（{_spawns[i]}、{_spawns[j]}）");
                }
            }
            foreach (NVector3 spawn in _spawns)
            {
                Assert.That(_bounds.Contains(spawn), Is.True, $"出現位置 {spawn} がステージの外");
                Assert.That(_terrain.IsOverlapping(spawn, CharacterHalf), Is.False, $"出現位置 {spawn} が地形に埋まっている");
                Assert.That(_terrain.Raycast(spawn, -NVector3.UnitY, CharacterHalf.Y + 0.5f, out _), Is.True, $"出現位置 {spawn} の下に地面がない");
                foreach (StageZone zone in _zones)
                {
                    bool moves = zone.Kind == StageZoneKind.JumpPad || zone.Kind == StageZoneKind.Launcher || zone.Kind == StageZoneKind.SpeedLane
                        || zone.Kind == StageZoneKind.Bumper || zone.Kind == StageZoneKind.Warp;
                    Assert.That(moves && zone.Overlaps(spawn, new NVector2(CharacterHalf.X, CharacterHalf.Y + 0.2f)), Is.False,
                        $"出現位置 {spawn} が {zone} の上（始まってすぐ動いてしまう）");
                }
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void CoinsJackpotsAndBanks_AreInsideTheStage_AndNoCoinIsInsideABank(string stage)
        {
            Open(stage);
            Assert.That(_coins.Count(c => c.Kind == CoinSpawnKind.Regular), Is.GreaterThanOrEqualTo(20), "コインの出現地点が少ない");
            Assert.That(_coins.Count(c => c.Kind == CoinSpawnKind.Jackpot), Is.GreaterThanOrEqualTo(3), "100 枚のコインの候補が少ない");
            Assert.That(_banks.Count, Is.GreaterThanOrEqualTo(5), "拠点の候補が少ない");
            foreach (CoinSpawnPoint coin in _coins)
            {
                var position = new NVector3(coin.Position.X, coin.Position.Y, 0f);
                Assert.That(_bounds.Contains(position), Is.True, $"コイン {coin.Position} がステージの外");
                Assert.That(_terrain.IsOverlapping(position, CoinHalf), Is.False, $"コイン {coin.Position} が地形に埋まっている");
            }
            float radius = new Airerage.Core.Match.MatchRules().BankRadius;
            foreach (BankSpot bank in _banks)
            {
                Assert.That(_bounds.Contains(new NVector3(bank.Position.X, bank.Position.Y, 0f)), Is.True, $"拠点 {bank.Position} がステージの外");
                foreach (CoinSpawnPoint coin in _coins)
                {
                    Assert.That(NVector2.Distance(coin.Position, bank.Position), Is.GreaterThan(radius),
                        $"コイン {coin.Position} が拠点 {bank.Position} の中（拾うとすぐ確定してしまう）");
                }
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void HotAreas_AroundEveryJackpotSpot_StayInTheOpen_InsideTheStage(string stage)
        {
            // ホットエリア（2026-11-02。HotAreaRules）: 100 枚のコインの候補の地点の周りの 2 つの輪に 30 個のコインを並べる。範囲の外や地形に
            // かかるコインは中心へ寄せるので、置く位置はどれもステージの中で地形に埋まらない。寄せるのは 4 分の 3 まで（ほとんどの地点は 11 個
            // 以下。FROST COAST の氷の下の洞窟の 4 地点だけが狭く、15〜22 個を寄せる。2026-11-02 に数えた）。
            Open(stage);
            var rules = new Airerage.Core.Match.MatchRules();
            foreach (CoinSpawnPoint spot in _coins.Where(c => c.Kind == CoinSpawnKind.Jackpot))
            {
                int moved = 0;
                for (int i = 0; i < rules.HotAreaCoins; i++)
                {
                    NVector2 ring = spot.Position + HotAreaRules.CoinOffset(rules, i);
                    NVector2 p = HotAreaRules.CoinPosition(rules, _terrain, _bounds, spot.Position, i);
                    var position = new NVector3(p.X, p.Y, 0f);
                    Assert.That(_bounds.Contains(position), Is.True, $"{spot.Position} のホットエリアのコイン {p} がステージの外");
                    Assert.That(_terrain.IsOverlapping(position, CoinHalf), Is.False, $"{spot.Position} のホットエリアのコイン {p} が地形に埋まる");
                    moved += NVector2.Distance(ring, p) > 0.01f ? 1 : 0;
                }
                Assert.That(moved, Is.LessThanOrEqualTo(rules.HotAreaCoins * 3 / 4), $"{spot.Position} のホットエリアのコインの {moved} 個を寄せた");
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void FloorGimmicks_SitOnTheFloor_AndWarpExitsAreOpen(string stage)
        {
            Open(stage);
            foreach (StageZone zone in _zones)
            {
                var center = new NVector3((zone.MinX + zone.MaxX) * 0.5f, zone.MinY, 0f);
                // 周期のある発射台（壁の間欠泉）は床の上に置かない。
                if (zone.Kind == StageZoneKind.JumpPad || zone.Kind == StageZoneKind.SpeedLane || (zone.Kind == StageZoneKind.Launcher && zone.Period == 0)
                    || zone.Kind == StageZoneKind.Ice)
                {
                    Assert.That(_terrain.Raycast(center + new NVector3(0f, 0.05f, 0f), -NVector3.UnitY, 0.1f, out _), Is.True,
                        $"{zone} の下に床がない");
                    Assert.That(_terrain.IsOverlapping(new NVector3(center.X, zone.MinY + 0.1f, 0f), new NVector3((zone.MaxX - zone.MinX) * 0.5f - 0.01f, 0.05f, 0.1f)),
                        Is.False, $"{zone} が地形に埋まっている");
                }
                if (zone.Kind == StageZoneKind.Warp)
                {
                    var exit = new NVector3(zone.Target.X, zone.Target.Y, 0f);
                    Assert.That(_bounds.Contains(exit), Is.True, $"ワープゲートの出口 {zone.Target} がステージの外");
                    Assert.That(_terrain.IsOverlapping(exit, CharacterHalf), Is.False, $"ワープゲートの出口 {zone.Target} が地形に埋まっている");
                }
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void Players_StandStill_AtTheSpawns_ForThreeSeconds(string stage)
        {
            Open(stage);
            SimWorld world = World(_spawns.ToArray());
            Step(world, 180, default);
            for (int i = 0; i < world.CharacterCount; i++)
            {
                CharacterState state = world.GetState(i);
                Assert.That(state.Combat.Falls, Is.EqualTo(0), $"{i + 1} 人目が出現位置から落ちた");
                Assert.That(state.Grounded, Is.True, $"{i + 1} 人目が出現位置に立っていない（{state.Position}）");
                Assert.That(state.Velocity.Length(), Is.LessThan(0.5f), $"{i + 1} 人目が出現位置で動き続けている");
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void PadsLaunchersAndBumpers_SendThePlayerFlying(string stage)
        {
            Open(stage);
            foreach (StageZone zone in _zones.Where(z => z.Kind == StageZoneKind.JumpPad || (z.Kind == StageZoneKind.Launcher && z.Period == 0)
                || z.Kind == StageZoneKind.Bumper))
            {
                NVector3 start = zone.Kind == StageZoneKind.Bumper
                    ? new NVector3(zone.Center.X, zone.Center.Y, 0f)
                    : new NVector3(zone.Center.X, zone.MinY + CharacterHalf.Y + 0.01f, 0f);
                SimWorld world = World(start);
                Step(world, 1, default);
                Assert.That(world.GetState(0).JumpPadCount, Is.EqualTo(1), $"{zone} で飛ばない");
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void EveryLauncher_LandsThePlayerOnTheStage(string stage)
        {
            Open(stage);
            foreach (StageZone zone in _zones.Where(z => z.Kind == StageZoneKind.Launcher && z.Period == 0))
            {
                AssertLaunchLandsOnTheStage(zone);
            }
        }

        [Test]
        public void Manor_Catapult_FlingsOntoTheStage_WhenItSwings()
        {
            // 投石機（2026-11-21。周期のある発射台にした）: 腕が跳ね上がる瞬間（試合の始まりのティック 0 から効く）にかごにいると放られ、
            // ステージの上に降りる。
            Open("Stage_Manor");
            StageZone catapult = _zones.Single(z => z.Kind == StageZoneKind.Launcher && z.Period > 0 && z.Center.X > 20f);
            Assert.That(catapult.IsActive(0) && catapult.IsActive(1), Is.True, "前提: 試合の始まりに腕が跳ね上がる");
            AssertLaunchLandsOnTheStage(catapult);
        }

        // 飛ぶ向きへ入れ続ける（プレイヤーがふつうにすること）。床に降りるか、床の上のジャンプ台に乗ったら（続けて飛ぶ）降りたとみなす。
        // 危険（溶岩流など）は時刻とランダムな場所で当たるかが変わるので除き、飛ぶ道だけを見る。試合の始まり（ティック 0）から飛ぶ。
        private void AssertLaunchLandsOnTheStage(StageZone zone)
        {
            SimWorld world = World(_zones.Where(z => z.Kind != StageZoneKind.Hazard).ToList(),
                new NVector3(zone.Center.X, zone.MinY + CharacterHalf.Y + 0.01f, 0f));
            PlayerInput input = PlayerInput.FromAxes(zone.Direction.X > 0f ? 1f : -1f, 0f, InputButtons.None);
            Step(world, 1, input);
            Assert.That(world.GetState(0).Grounded, Is.False, $"前提: {zone} で飛んだ");
            var path = new System.Text.StringBuilder();
            for (int i = 0; i < 240 && !Landed(world.GetState(0)); i++)
            {
                Step(world, 1, input);
                if (i % 10 == 0)
                {
                    NVector3 p = world.GetState(0).Position;
                    path.Append($" ({p.X:F1}, {p.Y:F1})");
                }
            }
            CharacterState state = world.GetState(0);
            Assert.That(state.Combat.Falls, Is.EqualTo(0), $"{zone} で飛ぶと撃破される:{path}");
            Assert.That(Landed(state), Is.True, $"{zone} で飛んだ先に降りる所がない:{path}");
            Assert.That(NVector3.Distance(state.Position, new NVector3(zone.Center.X, zone.Center.Y, 0f)), Is.GreaterThan(6f),
                $"{zone} で飛んでも、ほとんど同じ所に戻る（{state.Position}）");
        }

        [TestCaseSource(nameof(Stages))]
        public void PeriodicLaunchers_FireOnlyWhileActive(string stage)
        {
            Open(stage);
            foreach (StageZone zone in _zones.Where(z => z.Kind == StageZoneKind.Launcher && z.Period > 0))
            {
                int active = Enumerable.Range(0, zone.Period * 2).First(t => zone.IsActive(t));
                int quiet = Enumerable.Range(0, zone.Period * 2).First(t => !zone.IsActive(t));
                Assert.That(Fire(zone, active).JumpPadCount, Is.EqualTo(1), $"{zone} が噴いている間に飛ばない");
                Assert.That(Fire(zone, quiet).JumpPadCount, Is.EqualTo(0), $"{zone} が止んでいる間に飛ぶ");
                Assert.That(zone.Timing.WarningTicks, Is.GreaterThan(0), $"{zone} に予告がない");
            }
        }

        // 範囲の真ん中にいる人に、ティック tick の発射台を効かせる。
        private static CharacterState Fire(StageZone zone, int tick)
        {
            var state = new CharacterState { Position = new NVector3(zone.Center.X, zone.Center.Y, 0f) };
            StageZones.Apply(ref state, state.Position, new CharacterConfig(), new[] { zone }, tick);
            return state;
        }

        [TestCaseSource(nameof(Stages))]
        public void HazardsAndBlizzards_WarnBeforeTheyStrike(string stage)
        {
            Open(stage);
            // いつも効いている危険（周期と効く長さが同じ。研究所のプラズマ球）は、いつも見えているので予告しない。
            foreach (StageZone zone in _zones.Where(z => (z.Kind == StageZoneKind.Hazard || z.Kind == StageZoneKind.Blizzard) && z.ActiveTicks < z.Period))
            {
                Assert.That(zone.Timing.WarningTicks, Is.GreaterThanOrEqualTo(zone.Kind == StageZoneKind.Blizzard ? 5 * 60 : 60),
                    $"{zone} の予告が短い");
                Assert.That(_bounds.Contains(new NVector3(zone.Center.X, zone.Center.Y, 0f)), Is.True, $"{zone} がステージの外");
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void SideKnockoutLines_AreWellOutsideTheTerrain_AndTheCoins(string stage)
        {
            Open(stage);
            // 左右の撃破の線は、いちばん外の地形から 10m 以上、コインから 6m 以上離す（ユーザーの要望、2026-10-19）。
            // 陸上競技場のトラックは、撃破の線の外まで地続き（下へ落ちず、左右へ押し出して撃破する。ユーザーの案、2026-10-26）。
            // 路地裏の通りと下水道も、撃破の線の外まで地続き（放流で流されると撃破される。2026-12-01 の要望）。
            string[] alleyRuns = { "StreetWest", "StreetEast", "SewerWalkWest", "SewerWalkEast" };
            // からくり屋敷の洞窟の左右の口の床は、崖の下の犬走りとして撃破の線の外まで地続き（地面の高さより 8m 下。2026-12-08 の要望）。
            string[] yashikiMouths = { "CaveFloorWest", "CaveHallEast" };
            var boxes = Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None)
                .Where(b => !(stage == "Stage_Stadium" && b.name == "Track"))
                .Where(b => !(stage == "Stage_Alley" && alleyRuns.Contains(b.name)))
                .Where(b => !(stage == "Stage_Yashiki" && yashikiMouths.Contains(b.name))).ToArray();
            float left = boxes.Min(b => b.bounds.min.x);
            float right = boxes.Max(b => b.bounds.max.x);
            Assert.That(left - _bounds.MinX, Is.GreaterThanOrEqualTo(10f), "左の撃破の線が地形に近い");
            Assert.That(_bounds.MaxX - right, Is.GreaterThanOrEqualTo(10f), "右の撃破の線が地形に近い");
            foreach (CoinSpawnPoint coin in _coins)
            {
                Assert.That(coin.Position.X - _bounds.MinX, Is.GreaterThanOrEqualTo(6f), $"コイン {coin.Position} が左の撃破の線に近い");
                Assert.That(_bounds.MaxX - coin.Position.X, Is.GreaterThanOrEqualTo(6f), $"コイン {coin.Position} が右の撃破の線に近い");
            }
        }

        [Test]
        public void Volcano_LavaFlowsReachTheObsidianTier_AndGeysersEruptTogether()
        {
            Open("Stage_Volcano");
            // 溶岩流は 25 秒ごとに 3 秒、幅 6m で黒曜石の段（y = 13）まで噴く（ユーザーの要望、2026-10-20）。
            // 転がる噴石（ばらつきのある周期の危険。2026-11-20）は除く。
            StageZone[] lava = _zones.Where(z => z.Kind == StageZoneKind.Hazard && z.Timing.JitterTicks == 0).ToArray();
            Assert.That(lava.Length, Is.EqualTo(2), "溶岩流が左右にない");
            foreach (StageZone zone in lava)
            {
                Assert.That(zone.MaxY, Is.GreaterThanOrEqualTo(13f), $"{zone} が黒曜石の段まで届かない");
                Assert.That(zone.Width, Is.EqualTo(6f), $"{zone} の太さが違う");
                Assert.That(zone.Period, Is.EqualTo(25 * SimTime.TicksPerSecond), $"{zone} の間隔が違う");
                Assert.That(zone.Timing.ActiveTicks, Is.EqualTo(3 * SimTime.TicksPerSecond), $"{zone} の長さが違う");
            }
            // 壁の間欠泉は 4 つが一斉に、20 秒ごとに 3.6 秒噴く。
            StageZone[] geysers = _zones.Where(z => z.Kind == StageZoneKind.Launcher && z.Period > 0).ToArray();
            Assert.That(geysers.Length, Is.EqualTo(4), "壁の間欠泉が 4 つない");
            Assert.That(geysers.All(g => g.Period == 20 * SimTime.TicksPerSecond && g.Timing.ActiveTicks == 216), Is.True, "間欠泉の間隔か長さが違う");
            for (int tick = 0; tick < geysers[0].Period * 3; tick += 7)
            {
                Assert.That(geysers.Select(g => g.IsActive(tick, 1234)).Distinct().Count(), Is.EqualTo(1), $"ティック {tick} で一斉に噴いていない");
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void CoinTotals_AreDoubled_AndCoinsDoNotStack(string stage)
        {
            Open(stage);
            CoinSpawnPoint[] regular = _coins.Where(c => c.Kind == CoinSpawnKind.Regular).ToArray();
            Assert.That(regular.Sum(c => c.Value), Is.GreaterThanOrEqualTo(MinimumCoinTotals[stage]), "コインの総量が 2 倍になっていない");
            for (int i = 0; i < regular.Length; i++)
            {
                for (int j = i + 1; j < regular.Length; j++)
                {
                    Assert.That(NVector2.Distance(regular[i].Position, regular[j].Position), Is.GreaterThanOrEqualTo(1.4f),
                        $"コイン {regular[i].Position} と {regular[j].Position} が重なっている");
                }
            }
        }

        [TestCaseSource(nameof(Stages))]
        public void Coins_FormLinesToFollow(string stage)
        {
            Open(stage);
            // コインは導線の上に並べる（1 つ拾うと次が 4m 以内に見える。ユーザーの要望、2026-12-22。docs/16 6.32）。昇降台で運ばれながら拾う所などの
            // 離れたコインは 4 つまで。
            NVector2[] coins = _coins.Where(c => c.Kind == CoinSpawnKind.Regular).Select(c => c.Position).ToArray();
            NVector2[] alone = coins.Where((c, i) => !coins.Where((other, j) => j != i && NVector2.Distance(c, other) <= 4f).Any()).ToArray();
            Assert.That(alone.Length, Is.LessThanOrEqualTo(4), "導線から離れたコイン: " + string.Join(" ", alone));
            // 赤い 20 枚は導線の山場に置く目標なので、多すぎず少なすぎず。
            Assert.That(_coins.Count(c => c.Kind == CoinSpawnKind.Regular && c.Value == 20), Is.InRange(6, 14), "赤い 20 枚の数");
        }

        [Test]
        public void Hideouts_HaveMoreCoins()
        {
            // 隠れ家にしやすい所（雪原の下の洞窟、ビル街の真ん中のビルの下）には、20 枚 2 つを含めて多めに置く（ユーザーの要望、2026-10-21）。
            (string Stage, Rect Area)[] hideouts =
            {
                ("Stage_SnowSea", Rect.MinMaxRect(-46.5f, -3f, -24f, 2f)),
                ("Stage_CityDay", Rect.MinMaxRect(-9f, -10f, 9f, -4f)),
                ("Stage_CityNight", Rect.MinMaxRect(-9f, -10f, 9f, -4f)),
            };
            foreach (var hideout in hideouts)
            {
                Open(hideout.Stage);
                CoinSpawnPoint[] inside = _coins.Where(c => c.Kind == CoinSpawnKind.Regular
                    && hideout.Area.Contains(new Vector2(c.Position.X, c.Position.Y))).ToArray();
                Assert.That(inside.Count(c => c.Value >= 20), Is.GreaterThanOrEqualTo(2), $"{hideout.Stage} の隠れ家の 20 枚が少ない");
                Assert.That(inside.Sum(c => c.Value), Is.GreaterThanOrEqualTo(50), $"{hideout.Stage} の隠れ家のコインが少ない");
                EditorSceneManager.CloseScene(_scene, true);
                _scene = default;
            }
        }

        [Test]
        public void SnowSea_ShipBow_IsAFloor()
        {
            Open("Stage_SnowSea");
            // 船の中の床の左の端（船首）にも立てる（見た目だけで判定がなかった。ユーザーの指摘、2026-10-21）。
            Assert.That(_terrain.IsOverlapping(new NVector3(36f, -1.6f, 0f), new NVector3(0.4f, 0.05f, 0.4f)), Is.True, "船首に足場の判定がない");
            SimWorld world = World(new NVector3(36f, -1.5f + CharacterHalf.Y + 0.01f, 0f));
            Step(world, 60, default);
            Assert.That(world.GetState(0).Grounded, Is.True, "船首に立てない");
            Assert.That(world.GetState(0).Position.Y, Is.GreaterThan(-1.5f), "船首から落ちた");
        }

        [TestCaseSource(nameof(Stages))]
        public void Decor_DoesNotShareAVisibleFaceWithTheTerrain(string stage)
        {
            Open(stage);
            // 地形の箱と同じ向きの面が同じ位置にある飾りの箱は、カメラが動くとちらつく（z-fighting。雪原の船の白い部分。2026-10-21）。
            // 自前の模型で見せる地形（見た目のない当たり。キッチンのトースター。名前 + "Model" の飾り）は、面が見えないので数えない。
            var models = new HashSet<string>(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.EndsWith("Model"))
                .Select(t => t.name.Substring(0, t.name.Length - "Model".Length)));
            Bounds[] terrain = Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(b => !models.Contains(b.name))
                .Select(b => b.bounds).ToArray();
            var problems = new List<string>();
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (renderer.GetComponent<Collider>() != null || filter == null || filter.sharedMesh == null || filter.sharedMesh.name != "Cube"
                    || renderer.transform.rotation != Quaternion.identity || !renderer.enabled)
                {
                    continue;
                }
                Bounds decor = renderer.bounds;
                foreach (Bounds box in terrain)
                {
                    if (SharesFace(decor, box))
                    {
                        problems.Add($"{renderer.name} {decor.center}");
                        break;
                    }
                }
            }
            Assert.That(problems, Is.Empty, "地形と同じ位置に同じ向きの面がある飾り（ちらつく）");
        }

        // a と b に、同じ向きで同じ位置の面があり、その面が見える大きさで重なっているか（数 cm の細い重なりは見えないので数えない）。
        // カメラは手前（-Z の側）にいるので、奥向き（+Z）の面は見えない。
        private static bool SharesFace(Bounds a, Bounds b)
        {
            const float tolerance = 0.002f;
            const float visibleOverlap = 0.05f;
            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3;
                int v = (axis + 2) % 3;
                float overlapU = Mathf.Min(a.max[u], b.max[u]) - Mathf.Max(a.min[u], b.min[u]);
                float overlapV = Mathf.Min(a.max[v], b.max[v]) - Mathf.Max(a.min[v], b.min[v]);
                if (overlapU <= visibleOverlap || overlapV <= visibleOverlap)
                {
                    continue;
                }
                bool sameMax = axis != 2 && Mathf.Abs(a.max[axis] - b.max[axis]) < tolerance;
                if (sameMax || Mathf.Abs(a.min[axis] - b.min[axis]) < tolerance)
                {
                    return true;
                }
            }
            return false;
        }

        [Test]
        public void SnowSea_Blizzard_HasShelters_InTheCaveAndTheShip()
        {
            Open("Stage_SnowSea");
            StageZone blizzard = _zones.Single(z => z.Kind == StageZoneKind.Blizzard);
            bool Sheltered(float x, float y) => StageZones.Sheltered(new NVector3(x, y, 0f), blizzard.Direction, _terrain, blizzard.Limit);
            Assert.That(Sheltered(-36f, -2.1f), Is.True, "洞窟の中が吹雪の影にならない");
            Assert.That(Sheltered(-26f, -2.1f), Is.True, "洞窟の入り口が吹雪の影にならない");
            Assert.That(Sheltered(45f, -0.6f), Is.True, "船の中が吹雪の影にならない");
            Assert.That(Sheltered(0f, 1.9f), Is.False, "真ん中の氷の上が吹雪の影になる（隠れなくてよくなる）");
            Assert.That(Sheltered(-43f, 12.9f), Is.False, "尾根の上が吹雪の影になる");
            // 洞窟の中の拠点の候補と、船の中を通り抜けられる。
            Assert.That(_banks.Any(b => b.Position.X < -24f && b.Position.Y < 2f), Is.True, "洞窟の中に拠点の候補がない");
            Assert.That(_terrain.IsOverlapping(new NVector3(42f, 0.2f, 0f), CharacterHalf), Is.False, "船の中を通れない");
            Assert.That(_terrain.IsOverlapping(new NVector3(-40f, -2f, 0f), CharacterHalf), Is.False, "洞窟の中を通れない");
            Assert.That(_terrain.IsOverlapping(new NVector3(-47.4f, -1f, 0f), new NVector3(0.2f, 0.5f, 0.2f)), Is.True, "洞窟が左の端を貫いている");
        }

        [Test]
        public void Cities_HaveTheHollowWithABank_UnderTheCenterBuilding()
        {
            foreach (string stage in new[] { "Stage_CityDay", "Stage_CityNight" })
            {
                Open(stage);
                Assert.That(_terrain.IsOverlapping(new NVector3(0f, -9.05f, 0f), CharacterHalf), Is.False, $"{stage}: 真ん中のビルの中に立てない");
                Assert.That(_terrain.Raycast(new NVector3(0f, -9.05f, 0f), -NVector3.UnitY, 1f, out _), Is.True, $"{stage}: くりぬいた中に床がない");
                Assert.That(_terrain.IsOverlapping(new NVector3(-9.5f, -8f, 0f), CharacterHalf), Is.False, $"{stage}: くりぬいた中から左の谷へ出られない");
                Assert.That(_terrain.IsOverlapping(new NVector3(9.5f, -8f, 0f), CharacterHalf), Is.False, $"{stage}: くりぬいた中から右の谷へ出られない");
                Assert.That(_banks.Any(b => NVector2.Distance(b.Position, new NVector2(0f, -7.5f)) < 0.5f), Is.True, $"{stage}: くりぬいた中に拠点の候補がない");
                EditorSceneManager.CloseScene(_scene, true);
                _scene = default;
            }
        }

        // 床に立っているか、床の上のジャンプ台に乗った。
        private bool Landed(CharacterState state)
        {
            var half = new NVector2(CharacterHalf.X, CharacterHalf.Y);
            return state.Grounded || _zones.Any(z => z.Kind == StageZoneKind.JumpPad && z.Overlaps(state.Position, half));
        }

        [TestCaseSource(nameof(NewStages))]
        public void NewStage_HasItsOwnGimmicks_AndTheCommonOnes(string stage)
        {
            Open(stage);
            foreach (StageZoneKind kind in UniqueGimmicks[stage])
            {
                Assert.That(_zones.Any(z => z.Kind == kind), Is.True, $"{stage} に固有のギミック {kind} がない");
            }
            if (RemovedGimmicks.TryGetValue(stage, out StageZoneKind[] removed))
            {
                foreach (StageZoneKind kind in removed)
                {
                    Assert.That(_zones.Any(z => z.Kind == kind), Is.False, $"{stage} に消したはずのギミック {kind} がある");
                }
            }
            if (stage == "Stage_Forest" || stage == "Stage_Yashiki")
            {
                // 秋の森は、川のほかのギミックを消し、巨大な木とロープウェイと森の動物にした（2026-12-02 の要望。Forest_* のテスト）。
                // からくり屋敷は、鹿威しのほかのギミックと地面のほかの足場を消し、木人・鯉・太鼓橋・縁側にした（2026-12-08 の要望。Yashiki_* のテスト）。
                Assert.That(Object.FindObjectsByType<Airerage.Runtime.Presentation.StageZoneView>(FindObjectsSortMode.None).Length, Is.EqualTo(_zones.Count),
                    "見た目のないギミックがある");
                return;
            }
            Assert.That(_zones.Any(z => z.Kind == StageZoneKind.JumpPad), Is.True, "ジャンプ台がない");
            // 恐怖の館は、加速リングを鬼火の輪の仕掛け（くぐるとコイン。StageTrapKind.WispRing）に作り直した（2026-11-21 の要望）。
            // 宇宙ステーションは、加速リングをコイルガン（StageZoneKind.CoilGun。2026-11-24 の要望）に作り直した。
            Assert.That(_zones.Any(z => z.Kind == StageZoneKind.BoostRing || z.Kind == StageZoneKind.CoilGun)
                || _traps.Any(t => t.Kind == StageTrapKind.WispRing), Is.True, "加速リング（か鬼火の輪・コイルガン）がない");
            Assert.That(Object.FindObjectsByType<Airerage.Runtime.Presentation.StageZoneView>(FindObjectsSortMode.None).Length, Is.EqualTo(_zones.Count),
                "見た目のないギミックがある");
        }

        private static IEnumerable<string> NewStages()
        {
            return UniqueGimmicks.Keys;
        }

        [Test]
        public void SnowSeaAndWharf_HaveASeaToFloatIn_DownToTheKnockoutLine()
        {
            // 海の判定（ユーザーの要望、2026-10-26）: 落ちた海で浮けて、底が撃破の線。
            foreach (string stage in new[] { "Stage_SnowSea", "Stage_Wharf" })
            {
                Open(stage);
                StageZone sea = _zones.Single(z => z.Kind == StageZoneKind.Water);
                Assert.That(sea.MinY, Is.EqualTo(_bounds.MinY).Within(1e-3f), $"{stage} の海の底が撃破の線でない");
                Assert.That(sea.MinX, Is.LessThanOrEqualTo(_bounds.MinX + 1f), $"{stage} の海が左の端まで続かない");
                Assert.That(sea.MaxX, Is.GreaterThanOrEqualTo(_bounds.MaxX - 1f), $"{stage} の海が右の端まで続かない");
                // 海の上から落ちると、浮いている（すぐには撃破されない）。
                SimWorld world = World(new NVector3(_bounds.MaxX - 4f, sea.MaxY + 3f, 0f));
                Step(world, 150, default);
                Assert.That(world.GetState(0).Combat.Falls, Is.EqualTo(0), $"{stage} の海に落ちてすぐ撃破された");
                Assert.That(world.GetState(0).Combat.WaterTicksLeft, Is.GreaterThan(0), $"{stage} の海に浮かない");
                EditorSceneManager.CloseScene(_scene, true);
                _scene = default;
            }
        }

        [Test]
        public void Lab_Doors_OpenOnlyWithTheirButtons_AndLeadIntoTheVaults()
        {
            Open("Stage_Lab");
            StagePlatform[] doors = _platforms.Where(p => p.IsDoor).ToArray();
            Assert.That(doors.Length, Is.EqualTo(2), "実験室の扉が 2 つない");
            Assert.That(doors.All(d => !d.Attachable && d.Group > 0), Is.True, "扉にワイヤーがつながるか、ボタンの組がない");
            Assert.That(doors.All(d => d.CloseTicks >= 3 * SimTime.TicksPerSecond), Is.True, "扉の閉じる速さが前の 1/3 になっていない");
            StagePlatform door = doors.OrderBy(d => d.Origin.X).First();
            StagePlatform[] buttons = _platforms.Where(p => p.IsButton && p.Group == door.Group).ToArray();
            Assert.That(buttons.Length, Is.EqualTo(2), "扉の内側と外側にボタンがない");
            Assert.That(buttons.Count(b => b.Origin.X < door.Origin.X) == 1 && buttons.Count(b => b.Origin.X > door.Origin.X) == 1, Is.True,
                "ボタンが扉の内側と外側に 1 つずつない");
            Assert.That(buttons.All(b => b.Origin.Y > door.Origin.Y + door.HalfSize.Y), Is.True, "ボタンが扉の上にない");

            // 扉の外から、扉そのものを狙っても開かない。外側のボタンにつなぐと開く。
            StagePlatform outside = buttons.Single(b => b.Origin.X > door.Origin.X);
            var start = new NVector3(door.Origin.X + 5f, CharacterHalf.Y + 0.01f, 0f);
            SimWorld world = World(start);
            int index = world.Platforms.ToList().FindIndex(p => p.SameAs(door));
            var toDoor = NVector2.Normalize(new NVector2(-5f, door.Origin.Y - start.Y));
            for (int t = 0; t < 40; t++)
            {
                Step(world, 1, PlayerInput.FromAxes(0f, 0f, InputButtons.Wire).WithAim(toDoor));
            }
            Assert.That(world.Stage.OpenOf(index), Is.Zero, "扉そのものを狙って開いた");
            Step(world, 40, default);
            NVector3 p0 = world.GetState(0).Position;
            var toButton = NVector2.Normalize(new NVector2(outside.Origin.X - p0.X, outside.Origin.Y - p0.Y));
            for (int t = 0; t < 70; t++)
            {
                Step(world, 1, PlayerInput.FromAxes(0f, 0f, InputButtons.Wire).WithAim(toButton));
            }
            Assert.That(world.Stage.OpenOf(index), Is.EqualTo(StagePlatform.DoorScale), "外側のボタンにつないでも扉が開ききらない");
            // 扉の中（実験室）に、20 枚のコインと拠点の候補がある。
            Assert.That(_coins.Count(c => c.Value == 20 && c.Position.X < door.Origin.X && c.Position.X > door.Origin.X - 16f && c.Position.Y < 7f),
                Is.GreaterThanOrEqualTo(2), "実験室の中に 20 枚のコインが少ない");
            Assert.That(_banks.Any(b => b.Position.X < door.Origin.X && b.Position.X > door.Origin.X - 16f && b.Position.Y < 7f), Is.True,
                "実験室の中に拠点の候補がない");
        }

        [Test]
        public void Lab_InfraredBeams_RunWallToWall_AndFireAMissileAlongThemselves()
        {
            Open("Stage_Lab");
            StageTrap[] beams = _traps.Where(t => t.Kind == StageTrapKind.Tripwire).ToArray();
            Assert.That(beams.Length, Is.EqualTo(3), "赤外線が 3 本ない");
            foreach (StageTrap beam in beams)
            {
                Assert.That(beam.Power, Is.EqualTo(60), "ミサイルの威力が 60 でない");
                Assert.That(beam.ArmTicks, Is.GreaterThan(0), "撃つ前の予告がない");
                // 発射口から飛ぶ先は壁（赤外線の端の先に地形がある）。
                var end = new NVector3(beam.Muzzle.X + beam.Direction.X * beam.Range, beam.Muzzle.Y + beam.Direction.Y * beam.Range, 0f);
                Assert.That(_terrain.Raycast(end - new NVector3(beam.Direction.X, beam.Direction.Y, 0f) * 0.2f,
                    new NVector3(beam.Direction.X, beam.Direction.Y, 0f), 1f, out _), Is.True, $"{beam} の先に壁がない");
            }
            // 屋根の上に立つと触れ、ミサイルがとても吹き飛ばす。
            StageTrap west = beams.OrderBy(b => b.Muzzle.X).First();
            SimWorld world = World(new NVector3(west.Muzzle.X + west.Range * 0.5f, 7.6f + CharacterHalf.Y + 0.01f, 0f));
            for (int t = 0; t < 120 && world.GetState(0).Combat.HazardHitCount == 0; t++)
            {
                Step(world, 1, default);
            }
            Assert.That(world.GetState(0).Combat.HazardHitCount, Is.EqualTo(1), "実験室の屋根の上でミサイルが当たらない");
            Assert.That(world.GetState(0).Velocity.Length(), Is.GreaterThan(30f), "ミサイルでとても吹き飛ばない");
        }

        [Test]
        public void Manor_DemonHands_SendYouToTheirSidesPrison_WhichOpensEveryTenSeconds()
        {
            Open("Stage_Manor");
            StageZone[] hands = _zones.Where(z => z.Kind == StageZoneKind.Grab).ToArray();
            Assert.That(hands.Length, Is.EqualTo(2), "悪魔の手が 2 つない");
            StagePlatform[] bars = _platforms.Where(p => p.IsDoor && p.OpenPeriod > 0).ToArray();
            Assert.That(bars.Length, Is.EqualTo(4), "牢屋の左右の格子がない");
            Assert.That(bars.All(b => b.OpenPeriod == 10 * SimTime.TicksPerSecond), Is.True, "格子が 10 秒に 1 回開かない");
            foreach (StageZone hand in hands)
            {
                Assert.That(hand.Moves, Is.True, "悪魔の手が動き回らない");
                var prison = new NVector3(hand.Target.X, hand.Target.Y, 0f);
                Assert.That(System.MathF.Sign(prison.X), Is.EqualTo(System.MathF.Sign(hand.Center.X)), "悪魔の手がその側の牢屋へ送らない");
                Assert.That(prison.Y, Is.GreaterThan(20f), "牢屋が上空にない");
                Assert.That(_terrain.IsOverlapping(prison, CharacterHalf), Is.False, "牢屋の中が地形に埋まっている");
                // 牢屋の中は、床と天井と左右の格子（閉じている）で閉じている。
                Assert.That(_terrain.Raycast(prison, -NVector3.UnitY, 3f, out _), Is.True, "牢屋に床がない");
                Assert.That(_terrain.Raycast(prison, NVector3.UnitY, 5f, out _), Is.True, "牢屋に天井がない");
                Assert.That(bars.Count(b => System.MathF.Abs(b.Origin.Y - prison.Y) < 3f && System.MathF.Abs(b.Origin.X - prison.X) < 6f), Is.EqualTo(2),
                    "牢屋の左右に格子がない");
            }
            // 墓場の地面に立っている人を、手が握って牢屋へ送る。
            StageZone west = hands.OrderBy(h => h.Center.X).First();
            SimWorld world = World(new NVector3(-41f, CharacterHalf.Y + 0.01f, 0f));
            bool jailed = false;
            for (int t = 0; t < 16 * SimTime.TicksPerSecond && !jailed; t++)
            {
                Step(world, 1, default);
                CharacterState state = world.GetState(0);
                jailed = state.Combat.CaptureCount > 0 && !state.Combat.IsCaptured;
            }
            Assert.That(jailed, Is.True, "墓場で悪魔の手に捕まらない");
            Assert.That(NVector2.Distance(new NVector2(world.GetState(0).Position.X, world.GetState(0).Position.Y), west.Target), Is.LessThan(1f),
                "左の牢屋に移らない");
            // 丘の下の洞窟を通れて、納骨堂の中へ上がれる（ユーザーの要望、2026-10-26）。
            Assert.That(_terrain.IsOverlapping(new NVector3(-40f, -4.4f, 0f), CharacterHalf), Is.False, "丘の下の洞窟を通れない");
            Assert.That(_terrain.IsOverlapping(new NVector3(-31f, -0.8f, 0f), new NVector3(0.4f, 0.7f, 0.4f)), Is.False, "洞窟から納骨堂へ上がれない");
            Assert.That(_coins.Count(c => c.Position.X > -33.4f && c.Position.X < -28.6f && c.Position.Y > 0f && c.Position.Y < 5f && c.Value >= 3),
                Is.GreaterThanOrEqualTo(2), "納骨堂の中のコインがない");
        }

        [Test]
        public void Manor_ThePorchPadsHaveRoomAbove_TheCryptHasAPad_AndALiftRunsUpTheRightEdge()
        {
            Open("Stage_Manor");
            // ポーチのジャンプ台の上は、跳んだ高さまで空いている（バルコニーは真ん中に 1 つ。ユーザーの要望、2026-10-26）。
            StageZone[] pads = _zones.Where(z => z.Kind == StageZoneKind.JumpPad).ToArray();
            foreach (StageZone pad in pads.Where(p => p.MinY < 3f))
            {
                float x = (pad.MinX + pad.MaxX) * 0.5f;
                float rise = pad.Power * pad.Power / (2f * new MovementTuning().Gravity);
                Assert.That(_terrain.Raycast(new NVector3(x, pad.MinY + CharacterHalf.Y * 2f, 0f), NVector3.UnitY, rise, out _), Is.False,
                    $"ジャンプ台 {pad} の上で頭がぶつかる");
            }
            Assert.That(_terrain.Boxes.Count(b => b.Attachable && b.Min.Y > 9f && b.Max.Y < 11f && b.Min.X < 0f && b.Max.X > 0f), Is.EqualTo(1),
                "真ん中のバルコニーがない");
            // 納骨堂の屋根の上のジャンプ台。
            Assert.That(pads.Any(p => p.MinX > -34.5f && p.MaxX < -27.5f && System.MathF.Abs(p.MinY - 5.6f) < 0.01f), Is.True, "納骨堂の上にジャンプ台がない");
            // 右の端の昇降台: 地面の高さから牢屋の高さまで上下し、端の赤いコインと 3 枚のコインを通る。
            StagePlatform lift = _platforms.Single(p => !p.IsDoor && p.Origin.X > 45f);
            float low = float.MaxValue;
            float high = float.MinValue;
            for (int t = 0; t < lift.Period; t++)
            {
                lift.TryGetCenter(t, 0, out NVector2 c);
                low = System.MathF.Min(low, c.Y);
                high = System.MathF.Max(high, c.Y);
            }
            Assert.That(low, Is.LessThan(1f), "昇降台が地面の高さまで下りない");
            Assert.That(high, Is.GreaterThan(27f), "昇降台が牢屋の高さまで上がらない");
            foreach (CoinSpawnPoint coin in _coins.Where(c => c.Position.X > 50f))
            {
                Assert.That(coin.Position.X, Is.InRange(lift.Origin.X - lift.HalfSize.X, lift.Origin.X + lift.HalfSize.X), $"昇降台がコイン {coin.Position} を通らない");
                Assert.That(coin.Position.Y, Is.InRange(low, high + 3f), $"昇降台がコイン {coin.Position} の高さを通らない");
            }
            Assert.That(_coins.Count(c => c.Position.X > 50f && c.Value == 20) + _coins.Count(c => c.Position.X > 50f && c.Value == 3), Is.EqualTo(2));
        }

        [Test]
        public void Kitchen_TheDrain_FlushesYouFromTheSinkUpToTheShelf()
        {
            Open("Stage_Kitchen");
            // シンクの右の端に浮いている人は、排水溝の水流で右の棚の上まで流される（ユーザーの要望、2026-10-26）。
            SimWorld world = World(new NVector3(41.4f, -0.4f, 0f));
            bool shelf = false;
            for (int t = 0; t < 8 * SimTime.TicksPerSecond && !shelf; t++)
            {
                Step(world, 1, default);
                CharacterState state = world.GetState(0);
                shelf = state.Grounded && state.Position.Y > 14.5f && state.Position.X > 37f && state.Position.X < 46.4f;
            }
            CharacterState end = world.GetState(0);
            Assert.That(end.Combat.Falls, Is.EqualTo(0), "排水溝で撃破された");
            Assert.That(shelf, Is.True, $"排水溝から棚の上に出ない（{end.Position}）");
            Assert.That(_coins.Any(c => c.Value == 20 && c.Position.X > 46.4f && c.Position.X < 49.4f), Is.True, "排水溝の中に赤いコインがない");
            // 棚は湯気の柱の上にない。プリンのバンパーと調理台の端のジャンプ台はない。
            StageZone steam = _zones.Single(z => z.Kind == StageZoneKind.Gust && z.Direction.Y > 0.5f && z.MaxY < 13f);
            Assert.That(_terrain.Raycast(new NVector3(steam.MaxX + 0.4f, 13f, 0f), NVector3.UnitY, 3f, out _), Is.False, "湯気の柱の上に棚がある");
            Assert.That(_zones.Any(z => z.Kind == StageZoneKind.Bumper), Is.False, "プリンのバンパーが残っている");
            Assert.That(_zones.Count(z => z.Kind == StageZoneKind.JumpPad), Is.EqualTo(2), "調理台の端のゼリーのジャンプ台が残っている");
        }

        [Test]
        public void Kitchen_RollCakes_CrossTheStage_FromOutsideToOutside()
        {
            Open("Stage_Kitchen");
            StagePlatform[] cakes = _platforms.Where(p => !p.IsDoor).ToArray();
            Assert.That(cakes.Length, Is.EqualTo(2), "ロールケーキが 2 つない");
            foreach (StagePlatform cake in cakes)
            {
                Assert.That(cake.Attachable, Is.True, "ロールケーキにワイヤーがつながらない");
                Assert.That(cake.TryGetCenter(0, 0, out NVector2 from), Is.True);
                Assert.That(cake.TryGetCenter(cake.ActiveTo - 1, 0, out NVector2 to), Is.True);
                Assert.That(System.MathF.Abs(from.X), Is.GreaterThan(_bounds.MaxX), "ロールケーキがステージの外から出ない");
                Assert.That(System.MathF.Abs(to.X), Is.GreaterThan(_bounds.MaxX), "ロールケーキがステージの外へ去らない");
                Assert.That(System.MathF.Sign(from.X), Is.Not.EqualTo(System.MathF.Sign(to.X)), "ロールケーキが反対の外へ去らない");
                Assert.That(cake.TryGetCenter(cake.ActiveTo + 10, 0, out _), Is.False, "去った後もロールケーキがある");
            }
            // どちらも山なりの弧: 渡る途中の真ん中は、画面の端より 8m 以上高い（ユーザーの要望、2026-10-26）。
            foreach (StagePlatform cake in cakes)
            {
                cake.TryGetCenter(cake.ActiveTo / 2, 0, out NVector2 middle);
                int edge = Enumerable.Range(0, cake.ActiveTo).First(t => { cake.TryGetCenter(t, 0, out NVector2 c); return System.MathF.Abs(c.X) <= _bounds.MaxX; });
                cake.TryGetCenter(edge, 0, out NVector2 enter);
                Assert.That(middle.Y - enter.Y, Is.GreaterThan(8f), $"ロールケーキが弧を描かない（端 {enter}、真ん中 {middle}）");
            }
            // 2 つは反対の側から同時に出る（交差する）。
            cakes[0].TryGetCenter(0, 0, out NVector2 a);
            cakes[1].TryGetCenter(0, 0, out NVector2 b);
            Assert.That(System.MathF.Sign(a.X), Is.Not.EqualTo(System.MathF.Sign(b.X)), "ロールケーキが左右から 1 つずつ出ない");
            // オーブンの火柱は 40 秒ごと。
            StageZone fire = _zones.Single(z => z.Kind == StageZoneKind.Hazard);
            Assert.That(fire.Period, Is.EqualTo(40 * Airerage.Core.Common.SimTime.TicksPerSecond), "火柱が 40 秒ごとでない");
        }

        [Test]
        public void Wharf_Container_IsHollow_AndMovesEveryTwentySeconds()
        {
            Open("Stage_Wharf");
            StagePlatform[] plates = _platforms.Where(p => p.Period == 60 * Airerage.Core.Common.SimTime.TicksPerSecond).ToArray();
            Assert.That(plates.Length, Is.EqualTo(2), "コンテナの屋根と床がない");
            plates[0].TryGetCenter(0, 0, out NVector2 roof);
            plates[1].TryGetCenter(0, 0, out NVector2 floor);
            float inside = System.MathF.Abs(roof.Y - floor.Y) - plates[0].HalfSize.Y - plates[1].HalfSize.Y;
            Assert.That(inside, Is.GreaterThan(CharacterHalf.Y * 2f + 0.2f), "コンテナの中に入れない");
            // 20 秒ごとに別の場所へ運ばれる。
            int ticks = 20 * Airerage.Core.Common.SimTime.TicksPerSecond;
            plates[1].TryGetCenter(ticks - 1, 0, out NVector2 first);
            plates[1].TryGetCenter(ticks * 2 - 1, 0, out NVector2 second);
            plates[1].TryGetCenter(ticks * 3 - 1, 0, out NVector2 third);
            Assert.That(NVector2.Distance(first, second), Is.GreaterThan(5f), "20 秒で運ばれない");
            Assert.That(NVector2.Distance(second, third), Is.GreaterThan(5f), "20 秒で運ばれない");
            // ボラードがアンカーポイント（岸壁の上の低い所）。
            Assert.That(_terrain.AnchorPoints.Count(p => p.Y < 3f), Is.GreaterThanOrEqualTo(4), "ボラードのアンカーポイントが少ない");
        }

        [Test]
        public void Stadium_HasNoBottomToFallFrom_OnlyTheSidesAndTheTop()
        {
            Open("Stage_Stadium");
            // トラックは左右の撃破の線の外まで続き、下の撃破の線には落ちない（ユーザーの案）。
            Assert.That(_terrain.Raycast(new NVector3(_bounds.MinX + 0.5f, 2f, 0f), -NVector3.UnitY, 5f, out _), Is.True, "左の撃破の線の手前に床がない");
            Assert.That(_terrain.Raycast(new NVector3(_bounds.MaxX - 0.5f, 2f, 0f), -NVector3.UnitY, 5f, out _), Is.True, "右の撃破の線の手前に床がない");
            // トラックを歩いて右の撃破の線を越えると撃破される。
            SimWorld world = World(new List<StageZone>(), new NVector3(_bounds.MaxX - 3f, CharacterHalf.Y + 0.01f, 0f));
            Step(world, 90, PlayerInput.FromAxes(1f, 0f, InputButtons.None));
            Assert.That(world.GetState(0).Combat.Falls, Is.EqualTo(1), "右の撃破の線を越えても撃破されない");
        }

        [Test]
        public void Alley_GroundRunsPastTheSides_AndTheFloodCarriesYouOut()
        {
            Open("Stage_Alley");
            // 通りと下水道の床は、左右の撃破の線の外まで地続き（2026-12-01 の要望）。下水道の天井（通りの下の面）にワイヤーがつながる。
            foreach (float y in new[] { 2f, -8f })
            {
                Assert.That(_terrain.Raycast(new NVector3(_bounds.MinX - 2f, y, 0f), -NVector3.UnitY, 5f, out _), Is.True, $"左の撃破の線の外に床がない（y {y}）");
                Assert.That(_terrain.Raycast(new NVector3(_bounds.MaxX + 2f, y, 0f), -NVector3.UnitY, 5f, out _), Is.True, $"右の撃破の線の外に床がない（y {y}）");
            }
            Assert.That(_terrain.Boxes.Where(b => b.Max.Y > -0.1f && b.Min.Y < -2f && b.Max.Y < 0.5f).All(b => b.Attachable), Is.True, "下水道の天井にワイヤーがつながらない");
            // 下水道の中段の足場はない（天井と床と水路だけ）。
            Assert.That(_terrain.Boxes.Count(b => b.Min.Y > -9.5f && b.Max.Y < -3f), Is.EqualTo(0), "下水道の中段に足場がある");
            // 放流: 周期で満ちる水と、同じ周期の右向きの流れ。満ちている間、下水道の床に立っている人は水の中になり、右の撃破の線の外まで流される。
            StageZone flood = _zones.Single(z => z.Kind == StageZoneKind.Water && z.Timing.Period > 0);
            Assert.That(_zones.Any(z => z.Kind == StageZoneKind.Gust && z.Timing.Equals(flood.Timing) && z.Direction.X > 0.9f), Is.True, "放流の流れがない");
            Assert.That(flood.Timing.WarningTicks, Is.GreaterThanOrEqualTo(5 * 60), "放流の予告が吹雪より短い");
            flood.Cycle(0, 0, out _, out _, out int start);
            SimWorld world = World(new NVector3(20f, -10f + CharacterHalf.Y + 0.01f, 0f));
            int knockouts = 0;
            for (int t = 0; t < start + flood.Timing.ActiveTicks + 30; t++)
            {
                world.Step(new[] { default(PlayerInput) });
                knockouts = world.GetState(0).Combat.Falls;
                if (knockouts > 0)
                {
                    break;
                }
            }
            Assert.That(knockouts, Is.EqualTo(1), "放流で右の撃破の線の外まで流されない");
        }

        [Test]
        public void Alley_HoldingTheManholeLadder_InTheFlood_OnlyLastsHalfASecond()
        {
            Open("Stage_Alley");
            // 放流は 40 秒ごとに 8 秒、水位 5m、流れ 30 m/s（2026-12-01 の 2 回目の要望）。流れは激流で、梯子につかまっていても 0.5 秒で流される。
            StageZone flood = _zones.Single(z => z.Kind == StageZoneKind.Water && z.Timing.Period > 0);
            StageZone surge = _zones.Single(z => z.Kind == StageZoneKind.Gust && z.Timing.Equals(flood.Timing));
            Assert.That(flood.Timing.Period, Is.EqualTo(40 * SimTime.TicksPerSecond));
            Assert.That(flood.Timing.ActiveTicks, Is.EqualTo(8 * SimTime.TicksPerSecond));
            Assert.That(surge.Torrent, Is.True, "放流の流れが激流でない");
            Assert.That(surge.Limit, Is.EqualTo(30f).Within(1e-3f), "放流の流れが 30 m/s でない");
            float floor = -10f;
            Assert.That(flood.MaxY - floor, Is.EqualTo(5f).Within(1e-3f), "放流の水位が 5m でない");
            StageZone ladder = _zones.First(z => z.Kind == StageZoneKind.Ladder && z.MinY < -9f && z.MinX > 0f);
            flood.Cycle(0, 0, out _, out _, out int start);
            float x = (ladder.MinX + ladder.MaxX) * 0.5f;
            SimWorld world = World(new NVector3(x, floor + CharacterHalf.Y + 0.01f, 0f));
            // 放流の前に梯子を少し上ってつかまり、放流の間は何もしない。
            Step(world, start - 20, default);
            Step(world, 8, PlayerInput.FromAxes(0f, 1f, InputButtons.None));
            Assert.That(world.GetState(0).OnLadder, Is.True, "放流の前に梯子につかまれない");
            // 放流が始まるまで 12 ティック。始まってから 0.5 秒の少し前までは梯子につかまっている。
            Step(world, 12 + StageZone.TorrentHoldTicks - 3, default);
            Assert.That(world.GetState(0).OnLadder, Is.True, "激流の中で 0.5 秒もたずに梯子から離れた");
            Assert.That(world.GetState(0).TorrentHoldTicks, Is.GreaterThan(0), "激流の中でこらえた長さを数えていない");
            Step(world, 6, default);
            Assert.That(world.GetState(0).OnLadder, Is.False, "激流の中で 0.5 秒たっても梯子から離れない");
            // 離れたら、右の撃破の線の外まで流される（撃破された後は出現位置〈下水道の床〉に戻るので、最初の撃破まで）。
            int falls = 0;
            for (int t = 0; t < flood.Timing.ActiveTicks && falls == 0; t++)
            {
                Step(world, 1, default);
                falls = world.GetState(0).Combat.Falls;
            }
            Assert.That(falls, Is.EqualTo(1), "梯子から離れた後、右の撃破の線の外まで流されない");
        }

        [Test]
        public void Alley_ClimbingTheManholeLadder_RightAway_EscapesTheFlood()
        {
            Open("Stage_Alley");
            // 放流が来たらすぐ梯子を上れば、0.5 秒のうちに激流から抜けて通りへ逃げられる。
            StageZone flood = _zones.Single(z => z.Kind == StageZoneKind.Water && z.Timing.Period > 0);
            StageZone ladder = _zones.First(z => z.Kind == StageZoneKind.Ladder && z.MinY < -9f && z.MinX > 0f);
            flood.Cycle(0, 0, out _, out _, out int start);
            float x = (ladder.MinX + ladder.MaxX) * 0.5f;
            SimWorld world = World(new NVector3(x, -10f + CharacterHalf.Y + 0.01f, 0f));
            StageZone surge = _zones.Single(z => z.Kind == StageZoneKind.Gust && z.Torrent);
            Step(world, start, default);
            // 0.5 秒のうちに激流の上の端より上へ上り、つかまったまま。
            Step(world, StageZone.TorrentHoldTicks + 2, PlayerInput.FromAxes(0f, 1f, InputButtons.None));
            CharacterState climbing = world.GetState(0);
            Assert.That(climbing.OnLadder, Is.True, "すぐ梯子を上っても、激流で梯子から離れた");
            Assert.That(climbing.Position.Y - CharacterHalf.Y, Is.GreaterThan(surge.MaxY), "0.5 秒のうちに激流から抜けられない");
            // 上りきってマンホールから出たら、横へ動いて通りに降りる（穴の真上に落ちると下水道へ戻る）。
            Step(world, 30, PlayerInput.FromAxes(0f, 1f, InputButtons.None));
            Step(world, 60, PlayerInput.FromAxes(1f, 0f, InputButtons.None));
            Step(world, flood.Timing.ActiveTicks, default);
            CharacterState state = world.GetState(0);
            Assert.That(state.Combat.Falls, Is.EqualTo(0), "すぐ梯子を上っても流された");
            Assert.That(state.Position.Y, Is.GreaterThan(-1f), "梯子を上って通りへ出られない");
        }

        [Test]
        public void Forest_HasTheAnimals_TwoOppositeRopeways_ASolidCrown_AndCliffs()
        {
            Open("Stage_Forest");
            // 森の動物（カワウソ・鹿・鳥）が 1 匹ずつ、同じ予定で出る。
            foreach (StageTrapKind kind in new[] { StageTrapKind.Otter, StageTrapKind.Deer, StageTrapKind.Bird })
            {
                Assert.That(_traps.Count(t => t.Kind == kind), Is.EqualTo(1), $"{kind} がいない");
            }
            Assert.That(_traps.Where(t => t.IsAnimal).Select(t => t.Schedule.Slot).Distinct().Count(), Is.EqualTo(3), "動物の出番の番号が重なる");
            // ロープウェイ（2026-12-02 の 2 回目の要望: 吊り橋の代わり）: アンカーのある搬器が 2 基。木の上の右と右の地面の上を往復し、
            // 上りと下りが逆（片方が上の端にいるとき、もう片方は下の端）。
            StagePlatform[] ropeways = _platforms.Where(p => p.HasAnchor).ToArray();
            Assert.That(ropeways.Length, Is.EqualTo(2), "ロープウェイの搬器が 2 基ない");
            Assert.That(ropeways[1].Period, Is.EqualTo(ropeways[0].Period));
            int period = ropeways[0].Period;
            int top = 0;
            float highest = float.MinValue;
            for (int tick = 0; tick < period; tick++)
            {
                Assert.That(ropeways[0].TryGetCenter(tick, 0, out System.Numerics.Vector2 a), Is.True);
                if (a.Y > highest)
                {
                    highest = a.Y;
                    top = tick;
                }
            }
            ropeways[0].TryGetCenter(top, 0, out System.Numerics.Vector2 upper);
            ropeways[1].TryGetCenter(top, 0, out System.Numerics.Vector2 lower);
            Assert.That(upper.X, Is.LessThan(-15f), "上の端が巨大な木の右にない");
            Assert.That(upper.Y, Is.GreaterThan(23f), "上の端が木の上の床より上にない");
            Assert.That(lower.X, Is.GreaterThan(30f), "片方が上の端にいるとき、もう片方が下の端にいない（上りと下りが逆でない）");
            Assert.That(lower.Y, Is.LessThan(10f), "下の端が右の地面に近くない");
            // 樹冠は通れない（当たりがある）。
            Assert.That(_terrain.IsOverlapping(new NVector3(-35f, 33f, 0f), CharacterHalf), Is.True, "樹冠の真ん中を通れる");
            Assert.That(_terrain.IsOverlapping(new NVector3(-47f, 33f, 0f), CharacterHalf), Is.True, "樹冠の左を通れる");
            Assert.That(_terrain.IsOverlapping(new NVector3(-19f, 33f, 0f), CharacterHalf), Is.True, "樹冠の右を通れる");
            // 地面は左右ともステージの中の崖で終わり、下へ深く続く（下を通れない。2026-12-02 の 2 回目の要望）。
            Assert.That(_terrain.IsOverlapping(new NVector3(-30f, -9f, 0f), CharacterHalf), Is.True, "左の地面の下を通れる");
            Assert.That(_terrain.IsOverlapping(new NVector3(30f, -9f, 0f), CharacterHalf), Is.True, "右の地面の下を通れる");
            Assert.That(_terrain.IsOverlapping(new NVector3(-55f, -3f, 0f), CharacterHalf), Is.False, "左の崖の外に地面がある");
            Assert.That(_terrain.IsOverlapping(new NVector3(55f, -3f, 0f), CharacterHalf), Is.False, "右の崖の外に地面がある");
        }

        [Test]
        public void Yashiki_HasTheDummies_TheKoi_TheStrongShishiOdoshi_AndNoOtherFootholds()
        {
            // 2026-12-08 の要望: 鹿威しのほかのギミック・物と、地面のほかの足場を消し、右に木人 3 つの訓練場、左の池に太鼓橋と跳ねる鯉、
            // 真ん中に屋敷の縁側。鹿威しの跳ね飛ばしは 2 倍。
            Open("Stage_Yashiki");
            StageTrap[] dummies = _traps.Where(t => t.Kind == StageTrapKind.WoodenDummy).OrderBy(t => t.Muzzle.X).ToArray();
            Assert.That(dummies.Length, Is.EqualTo(3), "木人が 3 つない");
            Assert.That(dummies.All(d => d.Muzzle.X > 23f), Is.True, "木人が右の訓練場にない");
            Assert.That(_traps.Count(t => t.Kind == StageTrapKind.Koi), Is.EqualTo(1), "跳ねる鯉がいない");
            Assert.That(_traps.Count, Is.EqualTo(4), "木人と鯉のほかの仕掛けがある");
            StageZone shishi = _zones.Single(z => z.Kind == StageZoneKind.Launcher);
            Assert.That(shishi.Power, Is.EqualTo(44f), "鹿威しの跳ね飛ばしが 2 倍（44）でない");
            Assert.That(_zones.Select(z => z.Kind).Distinct().OrderBy(k => k).ToArray(), Is.EqualTo(new[] { StageZoneKind.Water, StageZoneKind.Launcher }.OrderBy(k => k).ToArray()),
                "鹿威しと池のほかのギミックがある");
            Assert.That(_platforms, Is.Empty, "動く足場が残っている");
            // 空中の足場はない（地面・縁側・沓脱石・太鼓橋の段だけ。どれも高さ 3m 以下）。
            Assert.That(_terrain.Boxes.Where(b => b.Max.Y > 3f && b.Max.X - b.Min.X > 1.5f), Is.Empty, "地面のほかの高い足場が残っている");
        }

        [Test]
        public void Yashiki_WalkingRight_CrossesTheTaikobashi_AndStepsUpOntoTheEngawa()
        {
            // 太鼓橋は段（乗り越えられる段）を並べた丸い橋。池の左の岸から右へ歩くと、橋を越えて沓脱石から縁側へ上がる（池に落ちない）。
            Open("Stage_Yashiki");
            SimWorld world = World(new List<StageZone>(), new NVector3(-33.5f, CharacterHalf.Y + 0.01f, 0f));
            float highest = float.MinValue;
            float lowest = float.MaxValue;
            for (int i = 0; i < 240; i++)
            {
                Step(world, 1, PlayerInput.FromAxes(1f, 0f, InputButtons.None));
                CharacterState state = world.GetState(0);
                if (state.Position.X > -32f && state.Position.X < -18f)
                {
                    highest = Mathf.Max(highest, state.Position.Y - CharacterHalf.Y);
                    lowest = Mathf.Min(lowest, state.Position.Y - CharacterHalf.Y);
                }
            }
            CharacterState end = world.GetState(0);
            Assert.That(highest, Is.GreaterThan(1.8f), "太鼓橋の上を通らなかった");
            Assert.That(lowest, Is.GreaterThan(-0.3f), "池に落ちた（橋を渡れない）");
            Assert.That(end.Position.X, Is.GreaterThan(-10f), "縁側まで歩けない（橋か沓脱石で止まった）");
            Assert.That(end.Grounded, Is.True);
            Assert.That(end.Position.Y - CharacterHalf.Y, Is.EqualTo(0.75f).Within(0.05f), "縁側の上にいない");
            Assert.That(end.Combat.Falls, Is.EqualTo(0));
        }

        [Test]
        public void Yashiki_IsHalfAsTall_AndTheCaveRunsFromUnderTheLeftCliff_ThroughThePond_ToTheRightEnd()
        {
            // 2026-12-08 の要望: ステージの高さを半分に。左の崖の下に洞窟の口があり、池（水場）を通って右の端の崖の口まで抜けられる。
            Open("Stage_Yashiki");
            Assert.That(_bounds.MaxY, Is.LessThanOrEqualTo(17.01f), "ステージの高さが半分（上の撃破の線 17）になっていない");
            // 左右の崖の口は開いている（崖の外から入れる）。
            foreach (float x in new[] { -50.6f, -49.5f, 49.5f, 50.6f })
            {
                Assert.That(_terrain.IsOverlapping(new NVector3(x, -8.2f + CharacterHalf.Y + 0.05f, 0f), CharacterHalf), Is.False, $"洞窟の口 x {x} が塞がっている");
            }
            StageZone pond = _zones.Single(z => z.Kind == StageZoneKind.Water);
            // 口から口まで、どの位置にも立てる床があり（池は底）、床の段差は歩いて越えられる（池の岸と水の中を除く）。洞窟の上は地面に覆われている。
            float previous = float.NaN;
            for (float x = -49.5f; x <= 49.5f; x += 0.25f)
            {
                float floor = CaveFloor(x);
                Assert.That(float.IsNaN(floor), Is.False, $"洞窟の x {x} に人が立てる所がない");
                bool inPond = x > pond.MinX - 0.5f && x < pond.MaxX + 0.5f;
                if (!inPond)
                {
                    Assert.That(floor, Is.LessThan(-3f), $"洞窟の x {x} の床が地上にある");
                    Assert.That(_terrain.IsOverlapping(new NVector3(x, -0.3f, 0f), new NVector3(0.05f, 0.05f, 0.05f)), Is.True, $"洞窟の x {x} の上が地面に覆われていない");
                    if (!float.IsNaN(previous))
                    {
                        Assert.That(floor - previous, Is.LessThanOrEqualTo(KinematicMotor.StepUpHeight), $"洞窟の x {x} の段が高すぎて歩いて越えられない");
                    }
                }
                previous = floor;
            }
            // 池の底は水面の下。洞窟の岸は水面の少し上（泳いで上がれる）。
            Assert.That(CaveFloor((pond.MinX + pond.MaxX) * 0.5f), Is.EqualTo(pond.MinY).Within(0.05f), "池の底が水の下の端にない");
            Assert.That(CaveFloor(pond.MinX - 1f) - pond.MaxY, Is.InRange(0f, 0.45f), "西の岸が水面から上がれる高さでない");
            Assert.That(CaveFloor(pond.MaxX + 1f) - pond.MaxY, Is.InRange(0f, 0.45f), "東の岸が水面から上がれる高さでない");
        }

        [Test]
        public void Yashiki_WalkingThroughTheCave_FromTheLeftMouthToThePond_AndFromThePondToTheRightMouth()
        {
            // 洞窟の床を右へ歩くと、畦石池の段を越えて池の岸まで行ける。池の東の岸から右へ歩くと、広間の百枚皿を越えて右の口まで行ける。
            Open("Stage_Yashiki");
            StageZone pond = _zones.Single(z => z.Kind == StageZoneKind.Water);
            WalkRight(-49f, pond.MinX - 0.5f, 60 * 8, "左の口から池の岸まで");
            // 着いたら止める（歩き続けると右の口から崖の外へ落ちて、出た所へ戻される）。
            WalkRight(pond.MaxX + 0.6f, 49.5f, 60 * 12, "池の東の岸から右の口まで");
        }

        // x0 の洞窟の床から右へ歩いて、落ちずに x1 を越えるまで（最大 maxTicks）。
        private void WalkRight(float x0, float x1, int maxTicks, string route)
        {
            SimWorld world = World(new List<StageZone>(), new NVector3(x0, CaveFloor(x0) + CharacterHalf.Y + 0.01f, 0f));
            var input = PlayerInput.FromAxes(1f, 0f, InputButtons.None);
            for (int tick = 0; tick < maxTicks && world.GetState(0).Position.X <= x1; tick++)
            {
                Step(world, 1, input);
            }
            Assert.That(world.GetState(0).Combat.Falls, Is.EqualTo(0), $"{route}の途中で落ちた");
            Assert.That(world.GetState(0).Position.X, Is.GreaterThan(x1), $"{route}歩けない（{world.GetState(0).Position}）");
        }

        [Test]
        public void Yashiki_ThePondHasABed_UnderTheBridgePiers()
        {
            // 2026-12-08 の要望: 橋の脚が水の中に浮かないように、池の底の地面を置く（橋脚の礎石が載る）。
            Open("Stage_Yashiki");
            StageZone pond = _zones.Single(z => z.Kind == StageZoneKind.Water);
            for (float x = pond.MinX + 0.25f; x < pond.MaxX; x += 0.5f)
            {
                Assert.That(_terrain.IsOverlapping(new NVector3(x, pond.MinY - 0.2f, 0f), new NVector3(0.05f, 0.05f, 0.05f)), Is.True, $"池の x {x} に底がない");
                Assert.That(_terrain.IsOverlapping(new NVector3(x, pond.MinY + 0.2f, 0f), new NVector3(0.05f, 0.05f, 0.05f)), Is.False, $"池の x {x} の底が水の中にある");
            }
            Assert.That(pond.MinY, Is.GreaterThan(_bounds.MinY + 3f), "池の底が撃破の線に近い");
        }

        [Test]
        public void Yashiki_EveryFoothold_TheBridge_AndTheDummies_TakeTheWire_ButNotTheRoof()
        {
            // 2026-12-08 の要望: 屋敷の足場・橋・木人にもワイヤーが接続できる。地形はどれも刺さる（オレンジの縁は付けない）。
            // 屋根はつながらない（ぱっと見何もない所につながって違和感があるため。同じ日の 2 回目の要望）。
            Open("Stage_Yashiki");
            Assert.That(_terrain.Boxes.All(b => b.Attachable), Is.True, "ワイヤーが刺さらない地形がある");
            // 屋根（正面から見て x −17〜25、y 4.2〜9.8）の上から真下へ撃っても、屋根を抜けて縁側か地面に当たる。
            for (float x = -16f; x <= 24f; x += 2f)
            {
                Assert.That(_terrain.Raycast(new NVector3(x, 14f, 0f), -NVector3.UnitY, 30f, out CastHit hit), Is.True, $"x {x} の下に地形がない");
                Assert.That(hit.Point.Y, Is.LessThan(4f), $"屋根の x {x} にワイヤーが掛かる（{hit.Point}）");
            }
        }

        [Test]
        public void Yashiki_TheBermUnderTheCliffs_RunsPastTheKnockoutLines()
        {
            // 2026-12-08 の 2 回目の要望: 崖の外の堀と土手は見た目だけで当たりがなかった。崖の下に洞窟の床と同じ高さの犬走りを撃破の線の外まで
            // 続け、堀と土手は撃破の線の外へ出した。口から出て犬走りを歩くと、落ちずに左右の撃破の線を越える。
            Open("Stage_Yashiki");
            float floor = CaveFloor(-49f);
            foreach (float side in new[] { -1f, 1f })
            {
                for (float ax = 51f; ax <= Mathf.Abs(_bounds.MinX) + 2f; ax += 1f)
                {
                    var from = new NVector3(side * ax, 0f, 0f);
                    Assert.That(_terrain.Raycast(from, -NVector3.UnitY, 20f, out CastHit hit), Is.True, $"犬走りの x {side * ax} に地面がない");
                    Assert.That(from.Y - hit.Distance, Is.EqualTo(floor).Within(0.02f), $"犬走りの x {side * ax} の高さが洞窟の床と違う");
                }
            }
            SimWorld world = World(new List<StageZone>(), new NVector3(-49f, floor + CharacterHalf.Y + 0.01f, 0f));
            var left = PlayerInput.FromAxes(-1f, 0f, InputButtons.None);
            for (int tick = 0; tick < 60 * 8 && world.GetState(0).Combat.Falls == 0; tick++)
            {
                Step(world, 1, left);
            }
            Assert.That(world.GetState(0).Combat.Falls, Is.EqualTo(1), "犬走りを左へ歩いても撃破の線を越えない");
        }

        /// <summary>x の所の洞窟の床の高さ（下から上へ探して、人が初めて収まる所の足もと）。見つからなければ NaN。</summary>
        private float CaveFloor(float x)
        {
            for (float y = -9.5f; y < -0.5f; y += 0.02f)
            {
                if (!_terrain.IsOverlapping(new NVector3(x, y + CharacterHalf.Y, 0f), CharacterHalf))
                {
                    return y;
                }
            }
            return float.NaN;
        }

        [Test]
        public void Aquarium_HasTheTunnel_TheJellyfishTankOnTheLeft_ThePenguins_AndTheSeaLion()
        {
            // 2026-12-02 の要望: 縦に長い仕切りの足場と噴き出す装置を消し、クラゲの水槽を左へ、中央を左右へ通り抜ける水中トンネルに。
            // 右は屋外の氷で、歩くペンギン 2 羽と、奥のアシカのビーチボール。天井は見えるのに当たりがない違和感をなくす（撃破の線より上へ）。
            Open("Stage_Aquarium");
            Assert.That(_traps.Count(t => t.Kind == StageTrapKind.Penguin), Is.EqualTo(2), "歩くペンギンが 2 羽いない");
            Assert.That(_traps.Count(t => t.Kind == StageTrapKind.BeachBall), Is.EqualTo(1), "アシカのビーチボールがない");
            foreach (StageTrap penguin in _traps.Where(t => t.Kind == StageTrapKind.Penguin))
            {
                penguin.GetPenguin(0, 0, out System.Numerics.Vector2 at, out _, out _, out _, out _);
                Assert.That(_zones.Any(z => z.Kind == StageZoneKind.Ice && z.MinX <= at.X && at.X <= z.MaxX), Is.True, $"{penguin} が氷の上にいない");
            }
            // 2026-12-03 の要望: 2 羽の持ち場は氷の左半分と右半分（どの種でも、体が氷の真ん中を越えない）。
            StageZone ice = _zones.Single(z => z.Kind == StageZoneKind.Ice);
            float middle = (ice.MinX + ice.MaxX) * 0.5f;
            StageTrap[] penguins = _traps.Where(t => t.Kind == StageTrapKind.Penguin).OrderBy(t => t.Muzzle.X).ToArray();
            for (int seed = 0; seed < 4; seed++)
            {
                for (int tick = 0; tick < 60 * 180; tick += 7)
                {
                    penguins[0].GetPenguin(tick, seed, out System.Numerics.Vector2 west, out _, out _, out _, out _);
                    penguins[1].GetPenguin(tick, seed, out System.Numerics.Vector2 east, out _, out _, out _, out _);
                    Assert.That(west.X + penguins[0].HalfSize.X, Is.LessThanOrEqualTo(middle), $"左のペンギンが右半分に入った（種 {seed}・ティック {tick}）");
                    Assert.That(east.X - penguins[1].HalfSize.X, Is.GreaterThanOrEqualTo(middle), $"右のペンギンが左半分に入った（種 {seed}・ティック {tick}）");
                    Assert.That(west.X - penguins[0].HalfSize.X, Is.GreaterThanOrEqualTo(ice.MinX), $"左のペンギンが氷の外に出た（種 {seed}・ティック {tick}）");
                    Assert.That(east.X + penguins[1].HalfSize.X, Is.LessThanOrEqualTo(ice.MaxX), $"右のペンギンが氷の外に出た（種 {seed}・ティック {tick}）");
                }
            }
            // 水中トンネルは床の高さで左右へ通り抜けられ、上の大水槽は入れない。
            for (float x = -17f; x <= 17f; x += 1f)
            {
                Assert.That(_terrain.IsOverlapping(new NVector3(x, 1.2f, 0f), CharacterHalf), Is.False, $"水中トンネルの x {x} を通れない");
            }
            Assert.That(_terrain.IsOverlapping(new NVector3(0f, 15f, 0f), CharacterHalf), Is.True, "トンネルの上の大水槽に入れる");
            // クラゲの水槽は左（泳げる水）。
            StageZone tank = _zones.Single(z => z.Kind == StageZoneKind.Water);
            Assert.That(tank.MaxX, Is.LessThan(-20f), "クラゲの水槽が左にない");
            // 床は左の端から右の端まで歩ける（クラゲの水槽は泳いで渡る）、縦に長い仕切りはない。
            for (float x = -48f; x <= 46f; x += 2f)
            {
                if (x > tank.MinX - 0.5f && x < tank.MaxX + 0.5f)
                {
                    continue;
                }
                Assert.That(_terrain.IsOverlapping(new NVector3(x, 1.2f, 0f), CharacterHalf), Is.False, $"床の x {x} に仕切りがある");
            }
            // 天井（見た目）は撃破の線より上。
            Transform decor = _scene.GetRootGameObjects().Single(g => g.name == "Decor").transform;
            Renderer roof = decor.GetComponentsInChildren<Renderer>().Single(r => r.name == "HallRoof");
            Assert.That(roof.bounds.min.y, Is.GreaterThan(_bounds.MaxY), "天井が撃破の線より下にある（当たりのない天井に見える）");
        }

        [Test]
        public void Stadium_IsForSwingingBetweenAnchors_AndPitchesBaseballs()
        {
            Open("Stage_Stadium");
            Assert.That(_terrain.AnchorPoints.Count, Is.GreaterThanOrEqualTo(25), "空中のアンカーが少ない");
            Assert.That(_terrain.AnchorRadii.Count(r => r >= 2f), Is.GreaterThanOrEqualTo(3), "大きいアンカーが少ない");
            // 棒高跳びは左右対称。
            StageZone[] vaults = _zones.Where(z => z.Kind == StageZoneKind.Launcher && System.MathF.Abs(z.Center.X) < 25f).ToArray();
            Assert.That(vaults.Length, Is.EqualTo(2));
            Assert.That(vaults[0].Center.X, Is.EqualTo(-vaults[1].Center.X).Within(1e-3f), "棒高跳びが左右対称の位置にない");
            Assert.That(vaults[0].Direction.X, Is.EqualTo(-vaults[1].Direction.X).Within(1e-3f), "棒高跳びの飛ぶ向きが左右対称でない");
            Assert.That(vaults[0].Direction.Y, Is.EqualTo(vaults[1].Direction.Y).Within(1e-3f));
            // ピッチャーマシンは 20 秒ごとに打ち出し、ボールは止まって点滅してから消える。
            StageTrap[] pitchers = _traps.Where(t => t.Kind == StageTrapKind.Pitcher).ToArray();
            Assert.That(pitchers.Length, Is.EqualTo(2), "ピッチャーマシンが 2 つない");
            foreach (StageTrap pitcher in pitchers)
            {
                pitcher.Prepare(_terrain);
                Assert.That(pitcher.Period, Is.EqualTo(20 * SimTime.TicksPerSecond));
                Assert.That(pitcher.StopTick, Is.LessThan(pitcher.Period - pitcher.BlinkTicks), $"{pitcher} のボールが次を打つまでに止まらない");
                Assert.That(pitcher.Path.Count, Is.GreaterThan(pitcher.StopTick + 1), $"{pitcher} のボールが止まった後に点滅しない");
                float highest = pitcher.Path.Max(p => p.Y);
                Assert.That(highest, Is.GreaterThan(pitcher.Muzzle.Y), $"{pitcher} のボールが空中へ打ち出されない");
                // 大きなボールを強く打ち出す（ユーザーの要望、2026-10-26）。
                Assert.That(pitcher.HalfSize.X, Is.GreaterThanOrEqualTo(0.8f), $"{pitcher} のボールが大きくない");
                Assert.That(pitcher.LaunchVelocity.Length(), Is.GreaterThan(28f), $"{pitcher} の打ち出しが強くない");
            }
            // つむじ風は前の 2 倍ほどの大きさ（幅 6m）。
            StageZone devil = _zones.Single(z => z.Kind == StageZoneKind.Updraft);
            Assert.That(devil.MaxX - devil.MinX, Is.GreaterThanOrEqualTo(6f), "つむじ風が大きくない");
            Assert.That(devil.MaxY - devil.MinY, Is.GreaterThanOrEqualTo(24f), "つむじ風が高くない");
        }

        [Test]
        public void Wharf_ConnectsTheMiddleAndTheOutside_ThroughTheBeamAndUnderThePiers()
        {
            Open("Stage_Wharf");
            // 梁の真ん中の穴と、その上のアンカー（梁は左の荷台のいちばん上〈24.5m〉まで下げた。2026-11-20 の要望）。
            BoxTerrain.Box beam = _terrain.Boxes.Where(b => b.Min.X > 2f && b.Max.X < 28f && b.Max.Y - b.Min.Y < 2f && b.Max.X - b.Min.X > 20f).Single();
            Assert.That(beam.Min.Y, Is.EqualTo(24.5f).Within(0.01f), "梁が荷台のいちばん上の高さにない");
            Assert.That(_terrain.IsOverlapping(new NVector3(0f, (beam.Min.Y + beam.Max.Y) * 0.5f, 0f), CharacterHalf), Is.False, "クレーンの梁の真ん中に穴がない");
            Assert.That(_terrain.AnchorPoints.Any(a => System.MathF.Abs(a.X) < 1f && a.Y > beam.Max.Y), Is.True, "梁の穴の上にアンカーがない");
            // 梁の上に積んだコンテナと、そのいちばん上の赤いコイン（2026-11-20 の要望）。
            foreach (float side in new[] { -1f, 1f })
            {
                BoxTerrain.Box[] onBeam = _terrain.Boxes.Where(b => System.MathF.Sign(b.Min.X + b.Max.X) == side && b.Min.Y >= beam.Max.Y - 0.01f
                    && System.MathF.Abs(b.Min.X) < 28f && System.MathF.Abs(b.Max.X) < 28f).ToArray();
                Assert.That(onBeam.Length, Is.GreaterThanOrEqualTo(3), "梁の上のコンテナが少ない");
                float top = onBeam.Max(b => b.Max.Y);
                Assert.That(_coins.Any(c => c.Value >= 20 && System.MathF.Sign(c.Position.X) == side && c.Position.Y > top), Is.True,
                    "梁の上のコンテナの上に赤いコインがない");
            }
            // 岸壁の下を海が続き、休める浮かぶコンテナ（ワイヤーはつながらない）が左右に 1 つずつある（ユーザーの要望、2026-10-26）。
            StageZone sea = _zones.Single(z => z.Kind == StageZoneKind.Water);
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float x in new[] { 27.5f, 41f })
                {
                    Assert.That(_terrain.IsOverlapping(new NVector3(side * x, sea.MaxY - 0.4f, 0f), CharacterHalf), Is.False, "岸壁の下を泳げない");
                }
                Assert.That(_terrain.Boxes.Count(b => !b.Attachable && b.Max.Y > sea.MaxY && b.Min.Y < sea.MaxY && System.MathF.Sign(b.Min.X) == side),
                    Is.EqualTo(1), "岸壁の下に浮かぶコンテナが 1 つでない");
            }
        }

        [Test]
        public void Wharf_TheBollardAtTheRightEndOfTheQuay_CanBeHookedFromTheSea()
        {
            Open("Stage_Wharf");
            // 右の岸壁の右端のボラードは、岸壁の端ぎりぎりにあり、右の海に浮いたまま（岸壁の角に遮られずに）つなげる（ユーザーの要望、2026-10-27）。
            BoxTerrain.Box quay = _terrain.Boxes.Where(b => b.Min.X > 15f && b.Max.Y > 0.5f && b.Max.Y < 1.5f).OrderByDescending(b => b.Max.X).First();
            NVector3 bollard = _terrain.AnchorPoints.Where(a => a.X > 0f && a.Y > quay.Max.Y && a.Y < 3f).OrderByDescending(a => a.X).First();
            Assert.That(quay.Max.X - bollard.X, Is.InRange(0f, 0.3f), "右端のボラードが岸壁の端ぎりぎりにない");
            StageZone sea = _zones.Single(z => z.Kind == StageZoneKind.Water);
            var wire = new WireTuning();
            foreach (float away in new[] { 1.5f, 3f, 6f })
            {
                var floating = new NVector3(quay.Max.X + away, sea.MaxY + 0.4f, 0f);
                NVector3 toward = NVector3.Normalize(bollard - floating);
                Assert.That(WireTargeting.TryFindAssistTarget(floating, toward, wire, _terrain, out NVector3 target), Is.True,
                    $"海に浮いた {floating} から右端のボラードにつなげない");
                Assert.That(target, Is.EqualTo(bollard));
            }
        }

        [Test]
        public void Wharf_MovingBollards_CarryYouUpTheCraneLeg_AndThePalletRisesAboveTheLighthouse()
        {
            Open("Stage_Wharf");
            // 右のクレーンの脚（右の外と真ん中の仕切り）の両側に、岸壁の上から脚の上まで動く、アンカー付きのボラード（ユーザーの要望、2026-10-26）。
            BoxTerrain.Box leg = _terrain.Boxes.Where(b => b.Min.X > 20f && b.Min.X < 30f && b.Max.Y - b.Min.Y > 20f).Single();
            // 荷役の網（StagePlatformKind.Hoist）も真ん中にアンカーがあるので除く。
            StagePlatform[] bollards = _platforms.Where(p => p.HasAnchor && !p.IsHoist).ToArray();
            Assert.That(bollards.Length, Is.EqualTo(2), "動くボラードが 2 つない");
            Assert.That(bollards.Count(b => b.Origin.X < leg.Min.X), Is.EqualTo(1), "脚の内側にボラードがない");
            Assert.That(bollards.Count(b => b.Origin.X > leg.Max.X), Is.EqualTo(1), "脚の外側にボラードがない");
            foreach (StagePlatform bollard in bollards)
            {
                // 脚の面からボラードの箱までの隙間（外側は梁の端の張り出しをよけるので少し離れる）。
                float gap = bollard.Origin.X < leg.Min.X ? leg.Min.X - (bollard.Origin.X + bollard.HalfSize.X) : bollard.Origin.X - bollard.HalfSize.X - leg.Max.X;
                Assert.That(gap, Is.InRange(0f, 1.2f), "ボラードが脚の横にない");
                float lowest = float.MaxValue;
                float highest = float.MinValue;
                int fastest = 0;
                NVector2 previous = default;
                for (int t = 0; t < bollard.Period; t++)
                {
                    bollard.TryGetCenter(t, 0, out NVector2 center);
                    lowest = System.MathF.Min(lowest, center.Y);
                    highest = System.MathF.Max(highest, center.Y);
                    if (t > 0 && System.MathF.Abs(center.Y - previous.Y) * SimTime.TicksPerSecond > 15f)
                    {
                        fastest++;
                    }
                    previous = center;
                }
                Assert.That(lowest, Is.LessThan(3f), "ボラードが岸壁の上まで下りない");
                Assert.That(highest, Is.GreaterThan(leg.Max.Y - 3f), "ボラードが脚の上の方まで上がらない");
                Assert.That(fastest, Is.GreaterThan(0), "ボラードが速く動かない");
                Assert.That(bollard.Period, Is.LessThanOrEqualTo(10 * SimTime.TicksPerSecond), "ボラードが定期的に動かない");
            }
            // 乗って運ばれても、梁に頭がぶつからない（内側は梁の下まで）。
            StagePlatform inner = bollards.OrderBy(b => b.Origin.X).First();
            float innerTop = Enumerable.Range(0, inner.Period).Max(t => { inner.TryGetCenter(t, 0, out NVector2 c); return c.Y; }) + inner.HalfSize.Y;
            Assert.That(_terrain.IsOverlapping(new NVector3(inner.Origin.X, innerTop + CharacterHalf.Y + 0.02f, 0f), CharacterHalf), Is.False,
                "内側のボラードに乗って上がると梁にぶつかる");
            // フォークリフトの荷台（灯台の右）と灯台の左の昇降台は、灯台のてっぺんより少し上まで上がり、周期が逆（2026-11-20 の要望）。
            BoxTerrain.Box lighthouseTop = _terrain.Boxes.Where(b => b.Max.X < -40f && b.Min.Y > 15f).OrderByDescending(b => b.Max.Y).First();
            StagePlatform[] pallets = _platforms.Where(p => !p.HasAnchor && p.Period != 60 * SimTime.TicksPerSecond && p.Origin.X < 0f).OrderBy(p => p.Origin.X).ToArray();
            Assert.That(pallets.Length, Is.EqualTo(2), "灯台の左右に上下する足場がない");
            Assert.That(pallets[0].Origin.X, Is.LessThan(lighthouseTop.Min.X), "灯台の左に上下する足場がない");
            foreach (StagePlatform pallet in pallets)
            {
                float palletTop = Enumerable.Range(0, pallet.Period).Max(t => { pallet.TryGetCenter(t, 0, out NVector2 c); return c.Y; }) + pallet.HalfSize.Y;
                Assert.That(palletTop, Is.GreaterThan(lighthouseTop.Max.Y).And.LessThan(lighthouseTop.Max.Y + 4f), "荷台が灯台のてっぺんの少し上まで上がらない");
            }
            pallets[0].TryGetCenter(0, 0, out NVector2 westAtStart);
            pallets[1].TryGetCenter(0, 0, out NVector2 eastAtStart);
            int halfway = pallets[0].Period / 2;
            pallets[0].TryGetCenter(halfway, 0, out NVector2 westHalfway);
            pallets[1].TryGetCenter(halfway, 0, out NVector2 eastHalfway);
            Assert.That((westAtStart.Y - pallets[0].Origin.Y) * (eastAtStart.Y - pallets[1].Origin.Y) < 1f
                && System.MathF.Abs((westHalfway.Y - pallets[0].Origin.Y) - (eastHalfway.Y - pallets[1].Origin.Y)) > 10f, Is.True,
                "左右の荷台の周期が逆でない");
            // 左右の高い所の赤いコインの下に、アンカー（積み上げたコンテナの上から届く）。
            foreach (float side in new[] { -1f, 1f })
            {
                Assert.That(_terrain.AnchorPoints.Any(a => System.MathF.Sign(a.X) == side && System.MathF.Abs(a.X) > 32f && System.MathF.Abs(a.X) < 42f
                    && a.Y > 12f && a.Y < 20f), Is.True, "高い所の赤いコインの下にアンカーがない");
            }
        }

        [Test]
        public void Kitchen_Donuts_BounceOnTheCounters_WithoutGoingThroughAnything_AndLeaveOnTheRight()
        {
            // 2026-11-24 の要望: 左の冷蔵庫の上のフライヤーから出て、地面を弾みながら右のステージの外へ消える。5 つの跳ね方から毎回選ぶ
            // （穴に落ちてもよい: 右の外へ出るか、ステージの下へ落ちるか、シンクの水の中で消える）。
            Open("Stage_Kitchen");
            StageTrap fryer = _traps.Single(t => t.Kind == StageTrapKind.DonutFryer);
            float radius = fryer.HalfSize.X;
            Assert.That(fryer.Muzzle.X, Is.LessThan(-58f), "フライヤーの出口が左の冷蔵庫の上（ステージの左の端）にない");
            Assert.That(fryer.CourseCount, Is.EqualTo(5), "跳ね方が 5 つない");
            Assert.That(fryer.Period, Is.EqualTo(10 * SimTime.TicksPerSecond), "間隔が 10 秒でない");
            // シンク（水のうちいちばん低い所。排水溝の管の中の水もある）。
            StageZone sink = _zones.Where(z => z.Kind == StageZoneKind.Water).OrderBy(z => z.MinY).First();
            var ends = new HashSet<string>();
            for (int course = 0; course < fryer.CourseCount; course++)
            {
                IReadOnlyList<NVector2> path = fryer.CoursePath(course);
                IReadOnlyList<int> landings = fryer.LandingTicks(course);
                // 最後の点のほかは、着地点の真下に足場がある（足場の上で弾む）。
                for (int i = 0; i < landings.Count - 1; i++)
                {
                    NVector2 at = path[landings[i]];
                    Assert.That(_terrain.Raycast(new NVector3(at.X, at.Y, 0f), -NVector3.UnitY, radius + 0.3f, out _), Is.True,
                        $"コース {course} の {i} 番目の着地点 {at} の下に足場がない");
                }
                // 道のりのどこでも、ドーナツが地形に埋まらない。
                for (int age = 0; age < path.Count; age++)
                {
                    NVector2 at = path[age];
                    Assert.That(_terrain.IsOverlapping(new NVector3(at.X, at.Y, 0f), new NVector3(radius * 0.7f, radius * 0.7f, 0.1f)), Is.False,
                        $"コース {course} のドーナツが {age} ティック目に地形に埋まる（{at}）");
                }
                Assert.That(path.Count, Is.GreaterThan(240), $"コース {course} のドーナツがすぐ消える");
                // 消える所: ステージの外（右の外・下）か、シンクの水の中。
                NVector2 last = path[path.Count - 1];
                bool outside = !_bounds.Contains(new NVector3(last.X, last.Y, 0f));
                bool inWater = sink.Contains(new NVector3(last.X, last.Y, 0f));
                Assert.That(outside || inWater, Is.True, $"コース {course} のドーナツがステージの中で消える（{last}）");
                ends.Add(inWater ? "sink" : last.Y < _bounds.MinY ? "fall" : "right");
            }
            Assert.That(ends, Is.EquivalentTo(new[] { "right", "fall", "sink" }), "右の外へ出る・すき間に落ちる・シンクに落ちるコースがそろっていない");
            // 出るたびに選ぶコースは、試合の種で変わり、どのコースも選ばれる。
            var chosen = new HashSet<int>();
            for (int n = 1; n <= 40; n++)
            {
                chosen.Add(fryer.CourseOf(n, 4242));
            }
            Assert.That(chosen.Count, Is.EqualTo(5), "選ばれないコースがある");
        }

        [Test]
        public void Kitchen_MixerWhirl_CarriesYouAsHighAsItsDustRises()
        {
            // 2026-11-24 の指摘: 見た目（昇る塵の柱）のわりに飛ぶ高さが低い → 高く運ぶ。棚の上から 20m ほど上まで飛ぶ。
            Open("Stage_Kitchen");
            StageZone whirl = _zones.Single(z => z.Kind == StageZoneKind.Updraft);
            SimWorld world = World(new NVector3(-42f, 14.6f + CharacterHalf.Y, 0f));
            float highest = 0f;
            for (int t = 0; t < 240; t++)
            {
                Step(world, 1, default);
                highest = Mathf.Max(highest, world.GetState(0).Position.Y);
            }
            Assert.That(highest, Is.GreaterThan(whirl.MaxY + 3f), "渦の上の端から飛び出さない");
            Assert.That(highest - 14.6f, Is.InRange(17f, 24f), $"棚から 20m ほど上まで飛ばない（{highest}）");
        }

        private SimWorld World(params NVector3[] positions)
        {
            return World(_zones, positions);
        }

        private SimWorld World(IReadOnlyList<StageZone> zones, params NVector3[] positions)
        {
            var world = new SimWorld(_terrain, _bounds, zones, null, null, null, _platforms, _traps);
            foreach (NVector3 position in positions)
            {
                world.AddCharacter(new CharacterConfig(), position, 1);
            }
            return world;
        }

        private static void Step(SimWorld world, int ticks, PlayerInput input)
        {
            var inputs = Enumerable.Repeat(input, world.CharacterCount).ToArray();
            for (int i = 0; i < ticks; i++)
            {
                world.Step(inputs);
            }
        }
    }
}
