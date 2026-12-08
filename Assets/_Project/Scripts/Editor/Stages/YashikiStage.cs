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
    /// 2026-12-08 の 2 回目の要望: ステージの高さを半分に（上の撃破の線 46 → 17）、左の崖の下から池を通って右の端まで抜ける鍾乳洞
    /// （畦石池の段は歩いて上り下りできる。あぶれた高い所のコインは洞窟へ）、池の底（橋脚が立つ）。屋根・足場・橋・木人にワイヤーがつながる
    /// （箱はすべて接続でき、屋根は奥にあるので当たりのないフックだけの輪郭 HookOutlines。木人は動くアンカー）。
    /// </summary>
    internal static class YashikiStage
    {
        private const float GroundTop = 0f;
        private const float EngawaTop = 0.75f;
        private const float StepTop = 0.35f;
        private const float PondSurface = -3.7f;
        private const float PondBedTop = -6f;
        private const float KnockoutBottom = -12f;
        private const float StageTop = 17f;
        private const float FillBottom = KnockoutBottom - 2f;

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

        // 鍾乳洞（左の崖の口 → 畦石池の段 → 池の西の岸 → 池 → 東の岸 → 畦石池の段 → 屋敷と訓練場の下の広間 → 右の崖の口）。
        private const float CaveFloor = -8.2f;
        private const float MouthTop = -4.2f;
        private const float GrottoShore = -3.45f;
        private const float GrottoTop = -1f;
        private const float HallTop = -2f;
        private const float CascadeWidth = 0.6f;
        private const int CascadeSteps = 11;
        private const float CascadeRise = (GrottoShore - CaveFloor) / (CascadeSteps + 1);
        private const float WestCascade = PondWest - 1.4f - CascadeSteps * CascadeWidth;
        private const float EastCascade = PondEast + 1.4f + CascadeSteps * CascadeWidth;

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

            // 箱はすべてワイヤーがつながる（屋根・足場・橋。2026-12-08 の要望）。見た目は YashikiDecor の模型なので、正面のオレンジの縁は付けない。
            var terrain = new List<TerrainBox>();
            void Box(string name, float x0, float y0, float x1, float y1, bool step = false) =>
                terrain.Add(new TerrainBox(name, x0, y0, x1, y1, attachable: true, step: step, glow: false));
            // 地面（庭・池の東の岸・縁側・訓練場）。下は洞窟の天井（崖の口の上は厚い岩盤、池の近くは薄い）。
            foreach (Span ceiling in CeilingSpans)
            {
                Box(ceiling.Name, ceiling.X0, ceiling.Y, ceiling.X1, ceiling.Name == "Engawa" ? EngawaTop : GroundTop, ceiling.Name == "Engawa");
            }
            // 洞窟の床（左右の崖の口と広間・畦石池の段・池の岸）と池の底。下は撃破の線の下まで埋める。
            foreach (Span floor in FloorSpans)
            {
                Box(floor.Name, floor.X0, FillBottom, floor.X1, floor.Y, floor.Step);
            }
            Box("PondBed", PondWest, FillBottom, PondEast, PondBedTop);
            // 天井から垂れる幕状の鍾乳石（カーテン）。下をくぐれる。
            foreach (Span curtain in CurtainSpans)
            {
                Box(curtain.Name, curtain.X0, curtain.Y, curtain.X1, HallTop);
            }
            // 縁側の両端の沓脱石（地面から縁側へ歩いて上がる段）。
            Box("KutsunugiWest", EngawaWest - StepWidth, GroundTop, EngawaWest, StepTop, true);
            Box("KutsunugiEast", EngawaEast, GroundTop, EngawaEast + StepWidth, StepTop, true);
            // 太鼓橋の床（幅 0.5m の段の並び。歩いて上り下りできる。見た目は YashikiDecor の朱塗りの橋）。
            for (int i = 0; i < BridgeSteps; i++)
            {
                float x = BridgeWest + i * BridgeStep;
                float top = BridgeDeck(x + BridgeStep * 0.5f);
                Box($"Taikobashi{i:00}", x, top - BridgeThickness, x + BridgeStep, top, true);
            }

            return new StageLayout
            {
                Id = "Yashiki",
                DisplayName = "KARAKURI HOUSE",
                Description = "A daimyo's mansion at dusk: test your strikes on the wooden dummies, cross the arched bridge over the koi pond, and run the limestone cave beneath the cliffs.",
                DescriptionJa = "夕暮れの大名屋敷。訓練場の木人、鯉の跳ねる池の太鼓橋、崖の下から池をくぐって抜ける鍾乳洞。",
                Color = new Color(0.85f, 0.35f, 0.3f),
                Terrain = terrain.ToArray(),
                Anchors = new[]
                {
                    // 高さを半分にしたので、高い所の 3 つを消して残りを少し下げた。洞窟の中は天井にワイヤーがつながる。
                    new Vector2(-44f, 9f), new Vector2(-36f, 13f), new Vector2(-25f, 10f), new Vector2(-17f, 13.5f), new Vector2(-8f, 12f),
                    new Vector2(4f, 14f), new Vector2(15f, 11f), new Vector2(27f, 10f), new Vector2(36f, 13f), new Vector2(45f, 9f),
                },
                BoundsMin = new Vector2(-60f, KnockoutBottom),
                BoundsMax = new Vector2(60f, StageTop),
                Theme = theme,
                Zones = new[]
                {
                    // 鯉の池（5 秒浮いていられる。底は池の底の地面〈橋脚が立つ〉。溺れると底を抜けて沈む）。水面は手前 z −6 から奥 z 9 まで
                    // （太鼓橋の下を鯉が手前から奥へ跳ねる）。水面は洞窟の岸の少し下（左右の岩屋から歩いて入れる）。
                    new ZoneSpec("KoiPond", StageZoneKind.Water, new Vector2((PondWest + PondEast) * 0.5f, (PondBedTop + PondSurface) * 0.5f),
                        new Vector2(PondEast - PondWest, PondSurface - PondBedTop), Vector2.zero, 5f, 24f).Spanning(PondFront, PondBack).Bottomed(),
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
                    // 跳ねる鯉（20〜40 秒ごとのランダム。1.5 秒の予告の後、1.4 秒で水面から 8.1m 上〈地面から 4.4m。前と同じ高さ〉まで跳ねる。
                    // 水面を下げたので、同じ重さで跳ねる時間を √(8.1 / 5.2) 倍にした。当たったら 8 枚と 20 m/s）。
                    TrapSpec.Koi("Koi", new Vector2(PondWest + 1f, PondSurface), new Vector2(PondEast - 1f, PondSurface), 8.1f, new Vector2(1.5f, 0.55f), 0f, 20f, 40f,
                        1.5f, 1.4f, 8, 20f),
                },
                Coins = new (Vector2, int)[]
                {
                    // 庭（ししおどしの上・松の上）。
                    (new Vector2(-48.5f, 1.5f), 1), (new Vector2(-41f, 1.5f), 1), (new Vector2(-33f, 1.5f), 1), (new Vector2(-37f, 11f), 1),
                    (new Vector2(-37f, 6f), 3), (new Vector2(-46f, 8f), 3),
                    // 池と太鼓橋（橋の下の赤いコインは、水に浮いたまま取れる高さ。2026-12-08 の要望）。
                    (new Vector2(-28.5f, 3.2f), 1), (new Vector2(-25f, 3.8f), 1), (new Vector2(-21.5f, 3.2f), 1), (new Vector2(-17f, 1.5f), 1),
                    (new Vector2(-21.5f, -2.9f), 3), (new Vector2(-25f, 8f), 3), (new Vector2(-25f, -2.9f), 20),
                    // 縁側。
                    (new Vector2(-12f, 2f), 1), (new Vector2(-6f, 2f), 1), (new Vector2(0f, 2f), 1), (new Vector2(6f, 2f), 1), (new Vector2(12f, 2f), 1),
                    (new Vector2(18f, 2f), 1), (new Vector2(3f, 5.5f), 3), (new Vector2(-9f, 6f), 3), (new Vector2(15f, 6f), 3),
                    // 訓練場（木人の上）。
                    (new Vector2(24.5f, 1.5f), 1), (new Vector2(34f, 1.5f), 1), (new Vector2(40f, 1.5f), 1), (new Vector2(49.5f, 1.5f), 1),
                    (new Vector2(31f, 4.2f), 3), (new Vector2(37f, 4.2f), 3), (new Vector2(43f, 4.2f), 3),
                    // 空中と左右の端。
                    (new Vector2(-20f, 12f), 1), (new Vector2(-8f, 10f), 1), (new Vector2(8f, 10f), 1), (new Vector2(22f, 12f), 1), (new Vector2(28f, 9f), 1),
                    (new Vector2(46f, 10f), 1), (new Vector2(0f, 13.5f), 20), (new Vector2(-53f, 6f), 20), (new Vector2(53f, 8f), 20),
                    // 鍾乳洞（高さを半分にしてあぶれた高い所の赤いコイン 10 個と 3 枚のコイン 2 個。2026-12-08 の要望）。
                    (new Vector2(-47.6f, -6.3f), 20), (new Vector2(-42f, -5f), 3), (new Vector2(-33.5f, -2.2f), 20),
                    (new Vector2(-15.5f, -3.6f), 20), (new Vector2(-7f, -6.4f), 20), (new Vector2(0f, -5.2f), 20), (new Vector2(9.25f, -6.4f), 20),
                    (new Vector2(17f, -4.4f), 3), (new Vector2(22f, -6.4f), 20), (new Vector2(32f, -6.4f), 20), (new Vector2(39.5f, -5f), 20),
                    (new Vector2(47.6f, -6.3f), 20),
                },
                Jackpots = new[]
                {
                    new Vector2(-40f, 12f), new Vector2(-22f, 11.5f), new Vector2(2f, 12.5f), new Vector2(20f, 11.5f), new Vector2(38f, 12f),
                    new Vector2(5f, -5.1f),
                },
                Banks = new[]
                {
                    new Vector2(-44f, 1.4f), new Vector2(-25f, BridgeRise + 3.4f), new Vector2(-10f, EngawaTop + 1.4f), new Vector2(8f, EngawaTop + 1.4f),
                    new Vector2(27f, 1.4f), new Vector2(46f, 1.4f), new Vector2(-30f, 11.5f), new Vector2(13f, -6.5f),
                },
                Spawns = new[]
                {
                    new Vector3(-10f, EngawaTop + 1f, 0f), new Vector3(14f, EngawaTop + 1f, 0f), new Vector3(2f, EngawaTop + 1f, 0f), new Vector3(27f, GroundTop + 1f, 0f),
                    // 5〜8 人目（チーム対戦。docs/19 T9-4。散らして置く D-84）。
                    new Vector3(-45f, GroundTop + 1f, 0f), new Vector3(47f, GroundTop + 1f, 0f), new Vector3(-17f, GroundTop + 1f, 0f), new Vector3(40f, GroundTop + 1f, 0f),
                },
                // 屋根（入母屋。屋敷の奥にあるので地形の当たりはない）は、正面から見た輪郭の線にフックだけが掛かる（人とロープは通り抜ける）。
                HookOutlines = new[] { RoofOutline },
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

        /// <summary>地形の区間（x0〜x1 の高さ y。天井なら下の面、床なら上の面）。</summary>
        internal readonly struct Span
        {
            public readonly string Name;
            public readonly float X0;
            public readonly float X1;
            public readonly float Y;

            /// <summary>歩いて上り下りできる段（畦石池の段・池の岸）。</summary>
            public readonly bool Step;

            public Span(string name, float x0, float x1, float y, bool step = false)
            {
                Name = name;
                X0 = x0;
                X1 = x1;
                Y = y;
                Step = step;
            }
        }

        /// <summary>
        /// 地面の箱（名前と、下の面〈洞窟の天井〉の高さ）。崖の口の上は厚い岩盤（下の面 −4.2）、池の近くは薄い（−1）、屋敷と訓練場の下は −2。
        /// </summary>
        internal static readonly Span[] CeilingSpans =
        {
            new Span("GardenCliffWest", -50f, -46f, MouthTop),
            new Span("GardenWest", -46f, WestCascade, HallTop),
            new Span("GardenPondside", WestCascade, PondWest, GrottoTop),
            new Span("PondEastBank", PondEast, EngawaWest, GrottoTop),
            new Span("Engawa", EngawaWest, EngawaEast, HallTop),
            new Span("TrainingYard", EngawaEast, 46f, HallTop),
            new Span("TrainingYardCliff", 46f, 50f, MouthTop),
        };

        /// <summary>広間の天井から垂れる幕状の鍾乳石（カーテン。下の面の高さ。上は天井 −2 まで）。</summary>
        internal static readonly Span[] CurtainSpans =
        {
            new Span("CurtainA", 8f, 10.5f, -4.6f),
            new Span("CurtainB", 31f, 33f, -4.4f),
        };

        // 広間の真ん中の百枚皿（畦石池が段々に重なった小さな丘。0.4m の段で歩いて越えられる）。FloorSpans より前に書く（静的な値は書いた順に作る）。
        private static readonly float[] MoundEdges = { -4f, -2.8f, -1.6f, 1.6f, 2.8f, 4f };
        private static readonly float[] MoundTops = { -7.8f, -7.4f, -7f, -7.4f, -7.8f };

        /// <summary>洞窟の床（左の崖の口 → 西の畦石池の段 → 池の西の岸 ‖ 池の東の岸 → 東の段 → 広間〈真ん中に百枚皿の丘〉→ 右の崖の口）。</summary>
        internal static readonly Span[] FloorSpans = BuildFloors();

        private static Span[] BuildFloors()
        {
            // 左右の崖の口の床は、石垣の下の岩の張り出し（扇の勾配）の所まで 1m 外へ延ばす（見た目の床の端と合わせる）。
            var floors = new List<Span> { new Span("CaveFloorWest", -51f, WestCascade, CaveFloor) };
            for (int i = 0; i < CascadeSteps; i++)
            {
                floors.Add(new Span($"RimstoneWest{i:00}", WestCascade + i * CascadeWidth, WestCascade + (i + 1) * CascadeWidth, CaveFloor + (i + 1) * CascadeRise, true));
            }
            floors.Add(new Span("GrottoShoreWest", WestCascade + CascadeSteps * CascadeWidth, PondWest, GrottoShore, true));
            floors.Add(new Span("GrottoShoreEast", PondEast, EastCascade - CascadeSteps * CascadeWidth, GrottoShore, true));
            for (int i = 0; i < CascadeSteps; i++)
            {
                float x0 = EastCascade - (CascadeSteps - i) * CascadeWidth;
                floors.Add(new Span($"RimstoneEast{i:00}", x0, x0 + CascadeWidth, GrottoShore - (i + 1) * CascadeRise, true));
            }
            floors.Add(new Span("CaveHallWest", EastCascade, MoundEdges[0], CaveFloor));
            for (int i = 0; i < MoundTops.Length; i++)
            {
                floors.Add(new Span($"HyakumaizaraStep{i}", MoundEdges[i], MoundEdges[i + 1], MoundTops[i], true));
            }
            floors.Add(new Span("CaveHallEast", MoundEdges[MoundEdges.Length - 1], 51f, CaveFloor));
            return floors.ToArray();
        }

        /// <summary>屋根を正面から見た輪郭（軒 → 寄棟の角 → 棟 → 反対の角 → 軒。閉じた形。フックだけが掛かる線）。</summary>
        internal static readonly Vector2[] RoofOutline =
        {
            new Vector2(-17.3f, 4.15f), new Vector2(-14.3f, 6f), new Vector2(-14.3f, 9.8f), new Vector2(22.3f, 9.8f), new Vector2(22.3f, 6f),
            new Vector2(25.3f, 4.15f),
        };

        /// <summary>洞窟の床の高さ（x の所。池の範囲は池の底）。</summary>
        internal static float CaveFloorAt(float x)
        {
            if (x > PondWest && x < PondEast)
            {
                return PondBedTop;
            }
            return Find(FloorSpans, x).Y;
        }

        /// <summary>洞窟の天井の高さ（x の所。カーテンの下の面を含む。池の範囲は地面）。</summary>
        internal static float CaveCeilingAt(float x)
        {
            if (x > PondWest && x < PondEast)
            {
                return GroundTop;
            }
            foreach (Span curtain in CurtainSpans)
            {
                if (x >= curtain.X0 && x <= curtain.X1)
                {
                    return curtain.Y;
                }
            }
            return Find(CeilingSpans, x).Y;
        }

        private static Span Find(Span[] spans, float x)
        {
            Span best = spans[0];
            foreach (Span span in spans)
            {
                if (x >= span.X0 && x <= span.X1)
                {
                    return span;
                }
                if (x > span.X1)
                {
                    best = span;
                }
            }
            return best;
        }

        internal const float PondBed = PondBedTop;
        internal const float CaveFloorY = CaveFloor;
        internal const float CaveMouthTop = MouthTop;
        internal const float GrottoShoreY = GrottoShore;
        internal const float GrottoTopY = GrottoTop;
        internal const float CaveHallTop = HallTop;
        internal const float WestCascadeX = WestCascade;
        internal const float EastCascadeX = EastCascade;
        internal const float CascadeStepWidth = CascadeWidth;
        internal const float CascadeStepRise = CascadeRise;
        internal const float Top = StageTop;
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
