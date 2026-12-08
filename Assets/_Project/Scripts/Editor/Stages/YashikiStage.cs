using System.Collections.Generic;
using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using UnityEngine;
using TerrainBox = Airerage.Editor.SandboxWireSceneBuilder.TerrainBox;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// からくり屋敷（KARAKURI HOUSE。2026-11-30 のユーザーの案「和風屋敷」。2026-12-08 の要望で作り直した。docs/16 6.19）。夕暮れの大名屋敷:
    /// 真ん中は書院造の屋敷の縁側（遊ぶ面）、左は池泉回遊式の日本庭園（ししおどし・鯉の池と太鼓橋）、右は木人が 3 体並ぶ訓練場。
    /// 足場は地面・縁側・太鼓橋だけ（屋敷の中の階・屋根・竹・松の地形と、どんでん返し・隠し梯子・落とし穴・ジャンプ台・加速リングは消した）。
    /// ギミック: ししおどし（7 秒ごとに跳ね戻る瞬間、口の上の人を打ち上げる。強さは前の 2 倍）、跳ねる鯉（20〜40 秒ごと、予告の後に池の
    /// 手前から太鼓橋を越えて奥へ跳ね、橋の上の人に当たる。StageTrapKind.Koi）、木人（揺れて触れた人を弾き、強い攻撃で根元から折れて飛び、
    /// 10 秒で直る。StageTrapKind.WoodenDummy）、鯉の池（水）。
    /// </summary>
    internal static class YashikiStage
    {
        private const float GroundTop = 0f;
        private const float EngawaTop = 0.75f;
        private const float StepTop = 0.35f;
        private const float PondSurface = -0.8f;
        private const float KnockoutBottom = -12f;

        // 池（水）と太鼓橋（池の上の丸い橋。両端は岸の地面に下りる）。
        private const float PondWest = -31f;
        private const float PondEast = -19f;
        private const float BridgeWest = -32.5f;
        private const float BridgeEast = -17.5f;
        private const float BridgeRise = 2.4f;
        private const float BridgeStep = 0.5f;
        private const float BridgeThickness = 0.4f;

        // 縁側（屋敷の前の板張り。両端に沓脱石の段）と、右の訓練場。
        private const float EngawaWest = -15f;
        private const float EngawaEast = 23f;
        private const float StepWidth = 1.2f;

        public static StageLayout Create()
        {
            var theme = new StageTheme
            {
                Terrain = new Color(0.4f, 0.28f, 0.2f),
                Attachable = new Color(0.36f, 0.3f, 0.24f),
                Anchor = new Color(1f, 0.6f, 0.3f),
                SkyTint = new Color(0.9f, 0.5f, 0.45f),
                Ground = new Color(0.3f, 0.26f, 0.24f),
                Exposure = 1f,
                AtmosphereThickness = 1.5f,
                Light = new Color(1f, 0.66f, 0.45f),
                LightIntensity = 0.95f,
                LightEuler = new Vector3(14f, 55f, 0f),
                AmbientSky = new Color(0.55f, 0.46f, 0.6f),
                AmbientEquator = new Color(0.5f, 0.38f, 0.36f),
                AmbientGround = new Color(0.26f, 0.2f, 0.2f),
                FogColor = new Color(0.85f, 0.55f, 0.5f),
                FogStart = 50f,
                FogEnd = 220f,
            };
            theme.ZoneColors[StageZoneKind.Water] = new Color(0.14f, 0.32f, 0.3f);
            theme.ZoneColors[StageZoneKind.Launcher] = new Color(0.62f, 0.7f, 0.35f);

            var terrain = new List<TerrainBox>
            {
                // 庭（左）・池の東の岸・縁側（屋敷の前。段を上がれる）・訓練場（右）。下は撃破の線の下まで埋める。
                new TerrainBox("GardenWest", -50f, KnockoutBottom - 2f, PondWest, GroundTop),
                new TerrainBox("PondEastBank", PondEast, KnockoutBottom - 2f, EngawaWest, GroundTop),
                new TerrainBox("Engawa", EngawaWest, KnockoutBottom - 2f, EngawaEast, EngawaTop, step: true),
                new TerrainBox("TrainingYard", EngawaEast, KnockoutBottom - 2f, 50f, GroundTop),
                // 縁側の両端の沓脱石（地面から縁側へ歩いて上がる段）。
                new TerrainBox("KutsunugiWest", EngawaWest - StepWidth, GroundTop, EngawaWest, StepTop, step: true),
                new TerrainBox("KutsunugiEast", EngawaEast, GroundTop, EngawaEast + StepWidth, StepTop, step: true),
            };
            // 太鼓橋の床（幅 0.5m の段の並び。歩いて上り下りできる。見た目は YashikiDecor の朱塗りの橋）。
            for (int i = 0; i < BridgeSteps; i++)
            {
                float x = BridgeWest + i * BridgeStep;
                float top = BridgeDeck(x + BridgeStep * 0.5f);
                terrain.Add(new TerrainBox($"Taikobashi{i:00}", x, top - BridgeThickness, x + BridgeStep, top, step: true));
            }

            return new StageLayout
            {
                Id = "Yashiki",
                DisplayName = "KARAKURI HOUSE",
                Description = "A daimyo's mansion at dusk: test your strikes on the wooden dummies in the training yard, cross the arched bridge over the koi pond, and mind the giant shishi-odoshi.",
                DescriptionJa = "夕暮れの大名屋敷。訓練場の木人、鯉の跳ねる池の太鼓橋、庭の大きなししおどし。",
                Color = new Color(0.85f, 0.35f, 0.3f),
                Terrain = terrain.ToArray(),
                Anchors = new[]
                {
                    new Vector2(-44f, 9f), new Vector2(-36f, 13f), new Vector2(-25f, 10f), new Vector2(-17f, 15f), new Vector2(-8f, 12f),
                    new Vector2(4f, 16f), new Vector2(15f, 11f), new Vector2(27f, 10f), new Vector2(36f, 14f), new Vector2(45f, 9f),
                    new Vector2(-30f, 24f), new Vector2(0f, 26f), new Vector2(30f, 24f),
                },
                BoundsMin = new Vector2(-60f, KnockoutBottom),
                BoundsMax = new Vector2(60f, 46f),
                Theme = theme,
                Zones = new[]
                {
                    // 鯉の池（5 秒浮いていられる。底は撃破の線）。水面は手前 z −6 から奥 z 9 まで（太鼓橋の下を鯉が手前から奥へ跳ねる）。
                    new ZoneSpec("KoiPond", StageZoneKind.Water, new Vector2((PondWest + PondEast) * 0.5f, (KnockoutBottom + PondSurface) * 0.5f),
                        new Vector2(PondEast - PondWest, PondSurface - KnockoutBottom), Vector2.zero, 5f, 24f).Spanning(PondFront, PondBack),
                    // ししおどし（7 秒ごと。跳ね戻る瞬間の 0.25 秒、竹の口の上の人を左上へ打ち上げる。2026-12-08 の要望で強さを 22 → 44 m/s に）。
                    new ZoneSpec("ShishiOdoshi", StageZoneKind.Launcher, ShishiOdoshiCenter, new Vector2(2.4f, 2f), new Vector2(-0.22f, 1f), 44f)
                        .Every(7f, 0.25f, 0f, 0f, 0.8f).Styled(StageZoneView.ZoneLook.ShishiOdoshi),
                },
                Traps = new[]
                {
                    // 訓練場の木人 3 体（吹き飛び 22 m/s 以上の攻撃で根元から折れ、10 秒で直る【仮】）。向きは少しずつ違える。
                    TrapSpec.WoodenDummy("WoodenDummyA", new Vector2(31f, GroundTop), DummyBody, 22f, 10f, 30f),
                    TrapSpec.WoodenDummy("WoodenDummyB", new Vector2(37f, GroundTop), DummyBody, 22f, 10f, 150f),
                    TrapSpec.WoodenDummy("WoodenDummyC", new Vector2(43f, GroundTop), DummyBody, 22f, 10f, -20f),
                    // 跳ねる鯉（20〜40 秒ごとのランダム。1.5 秒の予告の後、1.1 秒で水面から 5.2m 上まで跳ねる。当たったら 8 枚と 20 m/s）。
                    TrapSpec.Koi("Koi", new Vector2(PondWest + 1f, PondSurface), new Vector2(PondEast - 1f, PondSurface), 5.2f, new Vector2(1.5f, 0.55f), 0f, 20f, 40f,
                        1.5f, 1.1f, 8, 20f),
                },
                Coins = new (Vector2, int)[]
                {
                    // 庭（ししおどしの上・松の上）。
                    (new Vector2(-48.5f, 1.5f), 1), (new Vector2(-45.5f, 1.5f), 1), (new Vector2(-33f, 1.5f), 1), (new Vector2(-37f, 11f), 1),
                    (new Vector2(-37f, 6f), 3), (new Vector2(-46f, 8f), 3), (new Vector2(-40f, 16f), 3),
                    // 池と太鼓橋（池の底に赤いコイン）。
                    (new Vector2(-28.5f, 3.2f), 1), (new Vector2(-25f, 3.8f), 1), (new Vector2(-21.5f, 3.2f), 1), (new Vector2(-17f, 1.5f), 1),
                    (new Vector2(-20.5f, -3f), 3), (new Vector2(-25f, 8f), 3), (new Vector2(-25f, -5f), 20),
                    // 縁側。
                    (new Vector2(-12f, 2f), 1), (new Vector2(-6f, 2f), 1), (new Vector2(0f, 2f), 1), (new Vector2(6f, 2f), 1), (new Vector2(12f, 2f), 1),
                    (new Vector2(18f, 2f), 1), (new Vector2(3f, 5.5f), 3), (new Vector2(-9f, 6f), 3), (new Vector2(15f, 6f), 3),
                    // 訓練場（木人の上）。
                    (new Vector2(26.5f, 1.5f), 1), (new Vector2(34f, 1.5f), 1), (new Vector2(40f, 1.5f), 1), (new Vector2(47f, 1.5f), 1),
                    (new Vector2(31f, 4.2f), 3), (new Vector2(37f, 4.2f), 3), (new Vector2(43f, 4.2f), 3), (new Vector2(40f, 16f), 3),
                    // 空中。
                    (new Vector2(-20f, 12f), 1), (new Vector2(-8f, 10f), 1), (new Vector2(8f, 10f), 1), (new Vector2(22f, 12f), 1), (new Vector2(28f, 9f), 1),
                    (new Vector2(46f, 10f), 1),
                    // 高い所と左右の端。
                    (new Vector2(-44f, 18f), 20), (new Vector2(-30f, 22f), 20), (new Vector2(-16f, 20f), 20), (new Vector2(0f, 30f), 20),
                    (new Vector2(16f, 20f), 20), (new Vector2(30f, 22f), 20), (new Vector2(44f, 18f), 20), (new Vector2(-53f, 6f), 20),
                    (new Vector2(53f, 8f), 20), (new Vector2(-36f, 30f), 20), (new Vector2(36f, 30f), 20), (new Vector2(0f, 14f), 20),
                    (new Vector2(8f, 40f), 20),
                },
                Jackpots = new[]
                {
                    new Vector2(-40f, 20f), new Vector2(-22f, 14f), new Vector2(2f, 22f), new Vector2(20f, 14f), new Vector2(38f, 20f),
                    new Vector2(-4f, 34f),
                },
                Banks = new[]
                {
                    new Vector2(-44f, 1.4f), new Vector2(-25f, BridgeRise + 3.4f), new Vector2(-10f, EngawaTop + 1.4f), new Vector2(8f, EngawaTop + 1.4f),
                    new Vector2(27f, 1.4f), new Vector2(46f, 1.4f), new Vector2(-30f, 16f), new Vector2(30f, 16f),
                },
                Spawns = new[]
                {
                    new Vector3(-10f, EngawaTop + 1f, 0f), new Vector3(14f, EngawaTop + 1f, 0f), new Vector3(2f, EngawaTop + 1f, 0f), new Vector3(27f, GroundTop + 1f, 0f),
                    // 5〜8 人目（チーム対戦。docs/19 T9-4。散らして置く D-84）。
                    new Vector3(-46f, GroundTop + 1f, 0f), new Vector3(47f, GroundTop + 1f, 0f), new Vector3(-17f, GroundTop + 1f, 0f), new Vector3(40f, GroundTop + 1f, 0f),
                },
                Decorate = YashikiDecor.Decorate,
                Look = StageLook.FromTheme("Yashiki", theme, StageMood.Day),
            };
        }

        /// <summary>太鼓橋の段の数（西の端から東の端まで 0.5m ずつ）。</summary>
        internal const int BridgeSteps = (int)((BridgeEast - BridgeWest) / BridgeStep + 0.5f);

        /// <summary>太鼓橋の床の高さ（x の所。両端は地面、真ん中が BridgeRise の放物線）。</summary>
        internal static float BridgeDeck(float x)
        {
            float half = (BridgeEast - BridgeWest) * 0.5f;
            float u = (x - (BridgeWest + BridgeEast) * 0.5f) / half;
            return GroundTop + BridgeRise * (1f - u * u);
        }

        /// <summary>ししおどしの発射台の範囲の真ん中（竹の口の上）。</summary>
        internal static readonly Vector2 ShishiOdoshiCenter = new Vector2(-37f, 1f);

        /// <summary>木人の体（胴と腕）の大きさ（m）。</summary>
        internal static readonly Vector2 DummyBody = new Vector2(0.9f, 1.7f);

        /// <summary>池の水面の手前と奥（z）。</summary>
        internal const float PondFront = -6f;
        internal const float PondBack = 9f;

        internal const float Ground = GroundTop;
        internal const float Engawa = EngawaTop;
        internal const float Step = StepTop;
        internal const float Pond = PondSurface;
        internal const float PondMinX = PondWest;
        internal const float PondMaxX = PondEast;
        internal const float BridgeMinX = BridgeWest;
        internal const float BridgeMaxX = BridgeEast;
        internal const float BridgeHeight = BridgeRise;
        internal const float EngawaMinX = EngawaWest;
        internal const float EngawaMaxX = EngawaEast;
        internal const float StepSize = StepWidth;
        internal const float Bottom = KnockoutBottom;
    }
}
