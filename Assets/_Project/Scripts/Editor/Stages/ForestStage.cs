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
    /// - 木の上の右のバルコニーとステージの右を斜めに結ぶロープウェイ（2026-12-02 の 2 回目の要望で吊り橋から変えた）: 2 本の綱を、
    ///   アンカーの付いた搬器が上り下りする（埠頭の動くボラードと同じ動く足場のアンカー。2 基は上りと下りが逆の周期）。コインは綱の下に沿って。
    /// - 樹冠は幹に釣り合う大きさで、当たりがある（通れない。ワイヤーがつながる）。
    /// - 地面は左右ともステージの中の崖で終わり、下へ深く続く（下を通れない。2026-12-02 の 2 回目の要望）。
    /// - 森の動物（不定期に 1 匹ずつ。StageTrapKind.Otter・Deer・Bird）: 川から跳び出して川の中の石で木の実を投げるカワウソ、奥の森から
    ///   出てきて跳ね回る鹿（当たると吹き飛ぶ）、ステージの外から外へ横切るアオサギ（足から下げたアクセサリがアンカー）。
    /// </summary>
    internal static class ForestStage
    {
        private const float WaterSurface = -2.5f;
        private const float KnockoutBottom = -10f;
        // 地面の外の端（崖）と、下の深さ。
        private const float GroundEdge = 50f;
        private const float GroundDepth = -60f;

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

        // 右のバルコニーの右の端。
        internal const float BalconyEnd = -19.5f;

        // 樹冠（幹の上の、広がった葉の塊。当たりの箱は 2 段: 下の段 x −50〜−16・y 30〜36.5、上の段 x −42〜−24・y 36.5〜38.5。上の撃破の線
        // 〈y 46〉に近づきすぎないよう、上に立って 2 段跳びしても頭が出ない高さに抑えた）。
        internal const float CrownLeft = -50f;
        internal const float CrownRight = -16f;
        internal const float CrownBottom = 30f;
        internal const float CrownMid = 36.5f;
        internal const float CrownTopLeft = -42f;
        internal const float CrownTopRight = -24f;
        internal const float CrownTop = 38.5f;

        // ロープウェイ（上の端の搬器のアンカー → 下の端。A の綱は B の綱の 2.5m 上。上り下りは 20 秒で 1 往復、両端で 2 秒止まる）。
        internal static readonly Vector2 RopewayTopA = new Vector2(-17f, 26.5f);
        internal static readonly Vector2 RopewayBottomA = new Vector2(38f, 9.5f);
        internal static readonly Vector2 RopewayDrop = new Vector2(0f, -2.5f);
        internal const float RopewayPeriod = 20f;

        /// <summary>ロープウェイの A の綱の x の所のアンカーの高さ。</summary>
        internal static float RopewayA(float x) => Mathf.Lerp(RopewayTopA.y, RopewayBottomA.y, (x - RopewayTopA.x) / (RopewayBottomA.x - RopewayTopA.x));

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
                // 地面（川の両岸。左右はステージの中の崖で終わり、下へ深く続く。下を通れない）。
                new TerrainBox("GroundWest", -GroundEdge, GroundDepth, -10f, 0f),
                new TerrainBox("GroundEast", 10f, GroundDepth, GroundEdge, 0f),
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
                new TerrainBox("BranchEast", TreeRight, TopFloor - 0.6f, BalconyEnd, TopFloor, attachable: true),
                // 樹冠（葉と枝の塊。当たりがあり、ワイヤーがつながる）。
                new TerrainBox("CrownLower", CrownLeft, CrownBottom, CrownRight, CrownMid, attachable: true),
                new TerrainBox("CrownUpper", CrownTopLeft, CrownMid, CrownTopRight, CrownTop, attachable: true),
            };

            return new StageLayout
            {
                Id = "Forest",
                DisplayName = "AUTUMN WOODS",
                Description = "Climb the great hollow tree, ride the ropeway over the river, and watch out for the forest animals.",
                DescriptionJa = "くりぬかれた巨大な木を登り、川の上のロープウェイに乗れ。森の動物たちに気をつけて。",
                Color = new Color(0.95f, 0.5f, 0.18f),
                Terrain = terrain.ToArray(),
                Anchors = new[]
                {
                    new Vector2(-52f, 20f), new Vector2(-14f, 30f), new Vector2(0f, 26f), new Vector2(14f, 26f), new Vector2(28f, 24f),
                    new Vector2(44f, 22f), new Vector2(-2f, 9f),
                    // 川の右の地面の 8m 上（ロープウェイの降り口の近くの (36, 10) にあると、搬器のアンカーを狙うときにエイムアシストで
                    // 吸われた。2026-12-02 の指摘で移した）。
                    new Vector2(14f, 8f),
                },
                BoundsMin = new Vector2(-60f, KnockoutBottom),
                BoundsMax = new Vector2(60f, 46f),
                Theme = theme,
                Zones = new[]
                {
                    // 川: 5 秒浮いていられる。底は撃破の線。水面は地形の手前の端（z −2）から奥の端（z 2）まで（その奥は ForestDecor の
                    // 川の水面。手前へ水面を張り出すと、岸の崖の手前に薄い板が飛び出して見えた。2026-12-02）。
                    new ZoneSpec("River", StageZoneKind.Water, new Vector2(0f, (KnockoutBottom + WaterSurface) * 0.5f), new Vector2(20f, WaterSurface - KnockoutBottom),
                        Vector2.zero, 5f, 24f).Spanning(-2f, 2f),
                },
                Traps = Animals(),
                Platforms = new[] { Ropeway("RopewayA", Vector2.zero, 0f), Ropeway("RopewayB", RopewayDrop, RopewayPeriod * 0.5f) },
                Coins = Coins(),
                Jackpots = new[]
                {
                    new Vector2(0f, 6f), new Vector2(24f, 14f), new Vector2(-12f, 28f), new Vector2(-33f, 43f), new Vector2(46f, 24f), new Vector2(-54f, 26f),
                },
                Banks = new[]
                {
                    new Vector2(-38f, 1.4f), new Vector2(-46.5f, MidFloor + 1.4f), new Vector2(-31.5f, TopFloor + 1.4f), new Vector2(-15f, 1.4f),
                    new Vector2(0f, RockTop + 1.4f), new Vector2(14f, 1.4f), new Vector2(38f, 1.4f), new Vector2(-37f, CrownTop + 1.4f),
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

        // コイン（ロープウェイの綱の下に沿って 3 枚を 8 つ、木の中と枝と樹冠の上、川の中、高い所に赤い 20 枚）。
        private static (Vector2, int)[] Coins()
        {
            var coins = new System.Collections.Generic.List<(Vector2, int)>();
            // ロープウェイの道筋（A の綱のアンカーの 4.5m 下。搬器にぶら下がって通る所）。
            foreach (float x in new[] { -12f, -5f, 2f, 9f, 16f, 23f, 30f, 36f })
            {
                coins.Add((new Vector2(x, RopewayA(x) - 4.5f), 3));
            }
            coins.AddRange(new (Vector2, int)[]
            {
                // 巨大な木の中（下の床・節・中ほどの床・上の床）と、枝のバルコニー・てっぺん。
                (new Vector2(-35f, 1.5f), 3), (new Vector2(-30f, 5.6f), 3), (new Vector2(-40f, 9.6f), 3), (new Vector2(-37f, MidFloor + 1.5f), 3),
                (new Vector2(-40f, 18f), 3), (new Vector2(-35f, TopFloor + 1.6f), 3), (new Vector2(-22.5f, TopFloor + 1.6f), 3),
                (new Vector2(-49f, MidFloor + 1.6f), 20), (new Vector2(-38f, 26f), 20),
                // 樹冠の上（上の段の上と、下の段の両肩）。
                (new Vector2(-31f, CrownTop + 1.4f), 20), (new Vector2(-46f, CrownMid + 1.4f), 3), (new Vector2(-20f, CrownMid + 1.4f), 3),
                // 地面。
                (new Vector2(-53f, 1.5f), 3), (new Vector2(-17f, 1.5f), 3), (new Vector2(-12f, 1.5f), 1), (new Vector2(11f, 1.5f), 1),
                (new Vector2(34f, 1.5f), 3), (new Vector2(42f, 1.5f), 3), (new Vector2(50f, 1.5f), 3), (new Vector2(-54f, 8f), 3),
                // 川（石の上と、潜る川の中）。
                (new Vector2(0f, 2.6f), 3), (new Vector2(-6f, -5.5f), 20), (new Vector2(6f, -5.5f), 20),
                // 高い所。
                (new Vector2(0f, 24f), 20), (new Vector2(-52f, 22f), 20), (new Vector2(52f, 22f), 20), (new Vector2(36f, 30f), 20),
                (new Vector2(-46f, 41f), 20), (new Vector2(20f, 38f), 20), (new Vector2(-10f, 40f), 20),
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
                new DonutCourseSpec("RightLoop", 1.8f, D(46f), D(41.5f), D(37f), D(32.5f), D(28f), D(28f), D(28f), D(32.5f), D(37f), D(41.5f), D(46f), D(46f)),
                new DonutCourseSpec("RightOut", 1.6f, D(14f), D(18.5f), D(23f), D(27.5f), D(32f), D(36.5f), D(41f), D(45.5f), D(45.5f), D(41f), D(36.5f)),
                new DonutCourseSpec("ThroughTree", 1.1f, D(-13f), D(-17.5f), D(-22f), D(-26.5f), D(-31f), D(-35.5f), D(-40f), D(-44.5f), D(-48f),
                    D(-48f), D(-44.5f)),
                new DonutCourseSpec("TreeBack", 1.1f, D(-48f), D(-44.5f), D(-40f), D(-35.5f), D(-31f), D(-26.5f), D(-22f), D(-17.5f), D(-13f),
                    D(-13f)),
            }, 1.5f, 1.5f, new Vector2(2f, 1.8f), 6, 18f).Scheduled(Period, Jitter, Phase, 1, 3);
            // アオサギ: 3 つの高さのどれか。巨大な木の樹冠の上は越えて飛ぶ（アクセサリが樹冠の上の段より 0.7m 上）。
            var bird = TrapSpec.Bird("Heron", new[] { 24f, 28f, 32f }, 76f, 10f, 1f, new Vector2(CrownLeft, CrownRight), CrownTop + 2f)
                .Scheduled(Period, Jitter, Phase, 2, 3);
            return new[] { otter, deer, bird };
        }

        private static Vector2 D(float x) => new Vector2(x, DeerY);

        // ロープウェイの搬器（上の端から下の端へ 8 秒で下り、2 秒止まり、8 秒で上り、2 秒止まる。drop は綱のずれ、phase は周期のずれ秒）。
        // 搬器の真ん中がアンカー（埠頭の動くボラードと同じ。ワイヤーがつながり、一緒に運ばれる）。見た目は ForestDecor.RopewayCarrier。
        private static PlatformSpec Ropeway(string name, Vector2 drop, float phase)
        {
            Vector2 span = RopewayBottomA - RopewayTopA;
            return new PlatformSpec(name, RopewayTopA + drop, new Vector2(0.9f, 0.9f), true)
                .Path(RopewayPeriod, (0f, Vector2.zero), (2f, Vector2.zero), (10f, span), (12f, span), (RopewayPeriod, Vector2.zero))
                .Eased().Phase(phase).Anchor()
                .Looks(ForestDecor.RopewayCarrier);
        }
    }
}
