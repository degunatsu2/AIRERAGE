using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using UnityEngine;
using TerrainBox = Airerage.Editor.SandboxWireSceneBuilder.TerrainBox;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 秋の森（AUTUMN WOODS。2026-11-30 のユーザーの案、2026-12-02 の要望で作り直した）。夕方の金色の光の紅葉の森。真ん中に川（水）。
    /// - 川のほかのギミックと、地面のほかの足場はすべて消した。
    /// - 左に中をくりぬいた巨大な木のアスレチック（下の両端・中ほどの左・上の右に穴。中ほどと上は枝がバルコニーのような足場。中には
    ///   登るための節〈こぶ〉の足場）。木の皮にはワイヤーがつながる。
    /// - 木の上の右のバルコニーから、ステージの右の地面へ斜めに下りるゲートウェイ（吊り橋の渡り板。当たりは歩いて上り下りできる段
    ///   〈StairStep〉。コインはゲートウェイの道筋に沿って）。
    /// - 地面はステージの外まで、下も深くまで続く（底が見えない）。
    /// - 森の動物（不定期に 1 匹ずつ。StageTrapKind.Otter・Deer・Bird）: 川から跳び出して川の中の石で木の実を投げるカワウソ、奥の森から
    ///   出てきて跳ね回る鹿（当たると吹き飛ぶ）、ステージの外から外へ横切るアオサギ（足から下げたアクセサリがアンカー）。
    /// </summary>
    internal static class ForestStage
    {
        private const float WaterSurface = -2.5f;
        private const float KnockoutBottom = -10f;
        private const float GroundReach = 80f;

        // 巨大な木（外の幅 x −44〜−26、壁の厚さ 2.4m。下の両端の穴は高さ 4.2m、中ほどの左の穴は y 12〜16.2、上の右の穴は y 21〜25.2）。
        internal const float TreeLeft = -44f;
        internal const float TreeRight = -26f;
        internal const float Wall = 2.4f;
        internal const float TreeTop = 30f;
        internal const float CapTop = 32.6f;
        internal const float BottomHole = 4.2f;
        internal const float MidFloor = 12f;
        internal const float MidHoleTop = 16.2f;
        internal const float TopFloor = 21f;
        internal const float TopHoleTop = 25.2f;

        // ゲートウェイ（木の上の右のバルコニーの端 x −19.5・高さ 21 から、右の地面 x 30 まで。段の高さ 0.25m）。
        internal const float GatewayFromX = -19.5f;
        internal const float GatewayToX = 30f;
        internal const float StepRise = 0.25f;
        internal const int GatewaySteps = 83;
        internal static float StepRun => (GatewayToX - GatewayFromX) / (GatewaySteps + 1);

        /// <summary>ゲートウェイの x の所の床の高さ（段の上の面のならした高さ）。</summary>
        internal static float GatewayDeck(float x) => TopFloor - (x - GatewayFromX) / StepRun * StepRise;

        // 川の中の石（カワウソが座る）。
        private const float RockTop = -1.8f;

        // 鹿の体の中心の高さ（地面の上）。
        private const float DeerY = 1.35f;

        public static StageLayout Create()
        {
            var theme = new StageTheme
            {
                Terrain = new Color(0.46f, 0.34f, 0.22f),
                Attachable = new Color(0.4f, 0.3f, 0.22f),
                Anchor = new Color(1f, 0.78f, 0.3f),
                SkyTint = new Color(0.95f, 0.66f, 0.42f),
                Ground = new Color(0.42f, 0.32f, 0.22f),
                Exposure = 1.25f,
                AtmosphereThickness = 1.2f,
                Light = new Color(1f, 0.82f, 0.6f),
                LightIntensity = 1.15f,
                LightEuler = new Vector3(24f, 40f, 0f),
                AmbientSky = new Color(0.72f, 0.6f, 0.5f),
                AmbientEquator = new Color(0.6f, 0.46f, 0.34f),
                AmbientGround = new Color(0.32f, 0.24f, 0.16f),
                FogColor = new Color(0.9f, 0.72f, 0.55f),
                FogStart = 50f,
                FogEnd = 240f,
            };
            theme.ZoneColors[StageZoneKind.Water] = new Color(0.2f, 0.42f, 0.4f);

            var terrain = new System.Collections.Generic.List<TerrainBox>
            {
                // 地面（川の両岸。ステージの外まで、下も深く続く）。
                new TerrainBox("GroundWest", -GroundReach, -40f, -10f, 0f),
                new TerrainBox("GroundEast", 10f, -40f, GroundReach, 0f),
                // 川の中の石（カワウソが座る）。
                new TerrainBox("OtterRock", -1.6f, -3.4f, 1.6f, RockTop),
                // 巨大な木: 左右の壁（穴のところで分ける）と、てっぺんのふた。木の皮にワイヤーがつながる。
                new TerrainBox("TrunkWestLow", TreeLeft, BottomHole, TreeLeft + Wall, MidFloor, attachable: true),
                new TerrainBox("TrunkWestHigh", TreeLeft, MidHoleTop, TreeLeft + Wall, TreeTop, attachable: true),
                new TerrainBox("TrunkEastLow", TreeRight - Wall, BottomHole, TreeRight, TopFloor, attachable: true),
                new TerrainBox("TrunkEastHigh", TreeRight - Wall, TopHoleTop, TreeRight, TreeTop, attachable: true),
                new TerrainBox("TreeCap", TreeLeft - 1f, TreeTop, TreeRight + 1f, CapTop, attachable: true),
                // 中の足場: 登るための節（こぶ）と、中ほどの床（左の穴へ続く）・上の床（右の穴へ続く）。
                new TerrainBox("KnotEast", TreeRight - Wall - 3f, 3.5f, TreeRight - Wall, 4f, attachable: true),
                new TerrainBox("KnotWest", TreeLeft + Wall, 7.5f, TreeLeft + Wall + 3.2f, 8f, attachable: true),
                new TerrainBox("MidFloor", TreeLeft + Wall, MidFloor - 0.7f, -34f, MidFloor, attachable: true),
                new TerrainBox("KnotWestHigh", TreeLeft + Wall, 16f, TreeLeft + Wall + 3.2f, 16.5f, attachable: true),
                new TerrainBox("TopFloor", -36f, TopFloor - 0.7f, TreeRight - Wall, TopFloor, attachable: true),
                // 枝のバルコニー（中ほどの左、上の右）。右のバルコニーはゲートウェイの段とつながる（段として歩いて上がれる）。
                new TerrainBox("BranchWest", -49.8f, MidFloor - 0.6f, TreeLeft, MidFloor, attachable: true),
                new TerrainBox("BranchEast", TreeRight, TopFloor - 0.6f, GatewayFromX, TopFloor, attachable: true, step: true),
            };
            // ゲートウェイの段（83 段。上の面は 20.75 から 0.25 まで 0.25m ずつ下がる）。
            for (int i = 0; i < GatewaySteps; i++)
            {
                float top = TopFloor - (i + 1) * StepRise;
                float x0 = GatewayFromX + i * StepRun;
                terrain.Add(new TerrainBox($"Gateway{i:00}", x0, top - 0.35f, x0 + StepRun, top, step: true));
            }

            return new StageLayout
            {
                Id = "Forest",
                DisplayName = "AUTUMN WOODS",
                Description = "Climb the great hollow tree, cross the gateway over the river, and watch out for the forest animals.",
                DescriptionJa = "くりぬかれた巨大な木を登り、川の上のゲートウェイを渡れ。森の動物たちに気をつけて。",
                Color = new Color(0.95f, 0.5f, 0.18f),
                Terrain = terrain.ToArray(),
                Anchors = new[]
                {
                    new Vector2(-52f, 20f), new Vector2(-14f, 30f), new Vector2(0f, 26f), new Vector2(14f, 26f), new Vector2(28f, 24f),
                    new Vector2(44f, 22f), new Vector2(-2f, 9f), new Vector2(36f, 10f),
                },
                BoundsMin = new Vector2(-60f, KnockoutBottom),
                BoundsMax = new Vector2(60f, 46f),
                Theme = theme,
                Zones = new[]
                {
                    // 川: 5 秒浮いていられる。底は撃破の線。
                    new ZoneSpec("River", StageZoneKind.Water, new Vector2(0f, (KnockoutBottom + WaterSurface) * 0.5f), new Vector2(20f, WaterSurface - KnockoutBottom),
                        Vector2.zero, 5f, 24f),
                },
                Traps = Animals(),
                Coins = Coins(),
                Jackpots = new[]
                {
                    new Vector2(0f, 6f), new Vector2(24f, 14f), new Vector2(-12f, 28f), new Vector2(-35f, 39f), new Vector2(46f, 24f), new Vector2(-52f, 30f),
                },
                Banks = new[]
                {
                    new Vector2(-38f, 1.4f), new Vector2(-46.5f, MidFloor + 1.4f), new Vector2(-31.5f, TopFloor + 1.4f), new Vector2(-15f, 1.4f),
                    new Vector2(0f, RockTop + 1.4f), new Vector2(14f, 1.4f), new Vector2(38f, 1.4f), new Vector2(-38f, CapTop + 1.6f),
                },
                Spawns = new[]
                {
                    new Vector3(-22f, 1f, 0f), new Vector3(16f, 1f, 0f), new Vector3(-14f, 1f, 0f), new Vector3(34f, 1f, 0f),
                    // 5〜8 人目（チーム対戦。docs/19 T9-4。散らして置く D-84）。
                    new Vector3(-35f, 1f, 0f), new Vector3(46f, 1f, 0f), new Vector3(-37f, MidFloor + 1f, 0f), new Vector3(-31f, TopFloor + 1f, 0f),
                },
                Decorate = ForestDecor.Decorate,
                Look = StageLook.FromTheme("Forest", theme, StageMood.Day),
            };
        }

        // コイン（合計 345 枚。ゲートウェイの道筋に 3 枚を 8 つ、木の中と枝、川の中、高い所に赤い 20 枚）。
        private static (Vector2, int)[] Coins()
        {
            var coins = new System.Collections.Generic.List<(Vector2, int)>();
            // ゲートウェイの道筋（床の 1.6m 上）。
            foreach (float x in new[] { -15f, -9f, -3f, 3f, 9f, 15f, 21f, 27f })
            {
                coins.Add((new Vector2(x, GatewayDeck(x) + 1.6f), 3));
            }
            coins.AddRange(new (Vector2, int)[]
            {
                // 巨大な木の中（下の床・節・中ほどの床・上の床）と、枝のバルコニー・てっぺん。
                (new Vector2(-35f, 1.5f), 3), (new Vector2(-30f, 5.6f), 3), (new Vector2(-40f, 9.6f), 3), (new Vector2(-37f, MidFloor + 1.5f), 3),
                (new Vector2(-40f, 18f), 3), (new Vector2(-35f, TopFloor + 1.6f), 3), (new Vector2(-22.5f, TopFloor + 1.6f), 3),
                (new Vector2(-49f, MidFloor + 1.6f), 20), (new Vector2(-38f, 26f), 20),
                (new Vector2(-35f, CapTop + 1.6f), 20), (new Vector2(-42f, CapTop + 1.4f), 3), (new Vector2(-28f, CapTop + 1.4f), 3),
                // 地面。
                (new Vector2(-53f, 1.5f), 3), (new Vector2(-17f, 1.5f), 3), (new Vector2(-12f, 1.5f), 1), (new Vector2(11f, 1.5f), 1),
                (new Vector2(34f, 1.5f), 3), (new Vector2(42f, 1.5f), 3), (new Vector2(50f, 1.5f), 3), (new Vector2(-54f, 8f), 3),
                // 川（石の上と、潜る川の中）。
                (new Vector2(0f, 2.6f), 3), (new Vector2(-6f, -5.5f), 20), (new Vector2(6f, -5.5f), 20),
                // 高い所。
                (new Vector2(0f, 24f), 20), (new Vector2(-52f, 22f), 20), (new Vector2(52f, 22f), 20), (new Vector2(36f, 30f), 20),
                (new Vector2(-46f, 40f), 20), (new Vector2(20f, 38f), 20), (new Vector2(-20f, 40f), 20),
                (new Vector2(-12f, 32f), 3), (new Vector2(14f, 30f), 3), (new Vector2(30f, 12f), 3), (new Vector2(44f, 12f), 3),
                (new Vector2(8f, 20f), 3), (new Vector2(-6f, 28f), 3), (new Vector2(24f, 24f), 3), (new Vector2(40f, 22f), 3),
                (new Vector2(-48f, 28f), 3), (new Vector2(30f, 34f), 3),
            });
            return coins.ToArray();
        }

        // 森の動物（不定期に 1 匹ずつ。24 秒ごとの出番に、0〜6 秒の遅れ。どれが出るかは 3 回ずつの組ごとに試合の種で並べ替える）。
        private static TrapSpec[] Animals()
        {
            const float Period = 24f;
            const float Jitter = 6f;
            const float Phase = 10f;
            // カワウソ: 川の中の石に座る（体の中心）。木の実の初速の候補（左右へ、近くから遠くまで）。
            var otter = TrapSpec.Otter("Otter", new Vector2(0f, RockTop + 0.6f), new Vector2(-3.2f, -3.6f),
                new[]
                {
                    new Vector2(-10f, 16f), new Vector2(10f, 16f), new Vector2(-14f, 14f), new Vector2(14f, 14f), new Vector2(-18f, 12f), new Vector2(18f, 12f),
                    new Vector2(-7f, 19f), new Vector2(7f, 19f), new Vector2(-22f, 14f), new Vector2(22f, 14f), new Vector2(-26f, 12f), new Vector2(26f, 12f),
                },
                1f, 1.6f, 0.75f, 12, 1f, 0.35f, 3, 12f).Scheduled(Period, Jitter, Phase, 0, 3);
            // 鹿: 右の地面（ゲートウェイの下りきった先）と、左の地面（巨大な木の下の穴をくぐる。木の中の節に当たらない低い跳ね）。
            var deer = TrapSpec.Deer("Deer", new[]
            {
                new DonutCourseSpec("RightLoop", 1.8f, D(54f), D(49.5f), D(45f), D(40.5f), D(36f), D(36f), D(36f), D(40.5f), D(45f), D(49.5f), D(54f), D(54f)),
                new DonutCourseSpec("RightOut", 1.6f, D(36f), D(40.5f), D(45f), D(49.5f), D(54f), D(54f), D(49.5f), D(45f), D(40.5f), D(36f), D(36f)),
                new DonutCourseSpec("ThroughTree", 1.1f, D(-13f), D(-17.5f), D(-22f), D(-26.5f), D(-31f), D(-35.5f), D(-40f), D(-44.5f), D(-49f), D(-53.5f),
                    D(-53.5f), D(-49f)),
                new DonutCourseSpec("TreeBack", 1.1f, D(-53.5f), D(-49f), D(-44.5f), D(-40f), D(-35.5f), D(-31f), D(-26.5f), D(-22f), D(-17.5f), D(-13f),
                    D(-13f)),
            }, 1.5f, 1.5f, new Vector2(2f, 1.8f), 6, 18f).Scheduled(Period, Jitter, Phase, 1, 3);
            // アオサギ: 3 つの高さのどれか。巨大な木の上は越えて飛ぶ。
            var bird = TrapSpec.Bird("Heron", new[] { 24f, 28f, 32f }, 76f, 10f, 1f, new Vector2(TreeLeft - 1f, TreeRight + 1f), 41f)
                .Scheduled(Period, Jitter, Phase, 2, 3);
            return new[] { otter, deer, bird };
        }

        private static Vector2 D(float x) => new Vector2(x, DeerY);
    }
}
