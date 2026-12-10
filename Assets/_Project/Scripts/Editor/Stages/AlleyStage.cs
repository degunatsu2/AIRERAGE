using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using UnityEngine;
using TerrainBox = Airerage.Editor.SandboxWireSceneBuilder.TerrainBox;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 路地裏と下水道（BACK ALLEY。2026-11-30 のユーザーの案）。上は夜の昭和の路地（飲み屋の灯、電柱と絡まる電線、室外機、自販機）、
    /// 下は路地の下の下水道（真ん中に水路、天井の配管、奥に地下神殿のような柱の並ぶ調圧水槽）。マンホールに掛かった梯子で行き来する
    /// （梯子に重なって上下を押すと高速で上り下りできる。StageZoneKind.Ladder）。
    /// 追加のギミック（docs/16 6.10・6.11）: 下水道を時々満たす放流（周期で満ちる濁流と水の中の流れ。吹雪と同じ予告）、放流のときに通りの
    /// マンホールの蓋が空気に押されて噴き上がる（周期のある発射台。豪雨で下水管の空気が押されて蓋が飛ぶ現象が手本）、室外機の温風（いつも
    /// 吹く弱い横の風）、飲み屋の看板（跳ね返す物）、建物の非常はしご（梯子）、水路（水）。
    /// </summary>
    internal static class AlleyStage
    {
        private const float StreetTop = 0f;
        private const float StreetBottom = -2.5f;
        private const float SewerFloor = -10f;
        private const float WaterSurface = -11.5f;
        private const float KnockoutBottom = -18f;
        // マンホールの穴の真ん中（x）と穴の幅（真ん中の昇降口は、下の点検通路と一緒になくした。2026-12-01 の要望）。
        private static readonly float[] Manholes = { -30f, 30f };
        private const float HoleWidth = 1.6f;
        // 通りと下水道は、左右の撃破の線（±60）の外まで地続き（2026-12-01 の要望。放流でステージの外まで流されると撃破される）。
        private const float GroundReach = 80f;
        // 放流: 40 秒ごとに 8 秒（始まりは試合の 30 秒目）、水位 5m、流れ 30 m/s（2026-12-01 の 2 回目の要望）。5 秒前から吹雪と同じ予告
        // （画面の上の帯・斜線・サイレン）。満ちる水の水面は下水道の床の 5m 上。
        private const float FloodPeriod = 40f;
        private const float FloodActive = 8f;
        private const float FloodPhase = 10f;
        private const float FloodWarning = 5f;
        private const float FloodTop = SewerFloor + 5f;
        private const float FloodSpeed = 30f;
        // 激流（ワイヤーと梯子でこらえられるのが 0.5 秒まで）の上の端: 水面の 1m 上まで（水面に浮いている人の体が入る）。梯子をすぐ上れば
        // 0.5 秒のうちに抜けられる。
        private const float TorrentTop = FloodTop + 1f;

        public static StageLayout Create()
        {
            var theme = new StageTheme
            {
                Terrain = new Color(0.36f, 0.35f, 0.38f),
                Attachable = new Color(0.32f, 0.36f, 0.44f),
                Anchor = new Color(1f, 0.82f, 0.3f),
                SkyTint = new Color(0.32f, 0.22f, 0.48f),
                Ground = new Color(0.12f, 0.1f, 0.14f),
                Exposure = 0.55f,
                AtmosphereThickness = 0.6f,
                Light = new Color(0.62f, 0.66f, 0.95f),
                LightIntensity = 0.55f,
                LightEuler = new Vector3(48f, -30f, 0f),
                AmbientSky = new Color(0.26f, 0.22f, 0.36f),
                AmbientEquator = new Color(0.22f, 0.18f, 0.24f),
                AmbientGround = new Color(0.1f, 0.09f, 0.12f),
                FogColor = new Color(0.16f, 0.12f, 0.22f),
                FogStart = 50f,
                FogEnd = 220f,
            };
            theme.ZoneColors[StageZoneKind.Water] = new Color(0.12f, 0.2f, 0.16f);
            theme.ZoneColors[StageZoneKind.Gust] = new Color(0.55f, 0.75f, 0.7f);
            theme.ZoneColors[StageZoneKind.Bumper] = new Color(1f, 0.3f, 0.55f);
            theme.ZoneColors[StageZoneKind.Ladder] = new Color(0.7f, 0.7f, 0.72f);

            var zones = new System.Collections.Generic.List<ZoneSpec>
            {
                // 水路（下水道の真ん中）: 5 秒浮いていられる。底は撃破の線。手前は通路と一緒に手前へ、奥は奥の壁まで（AlleyDecor）。
                new ZoneSpec("Channel", StageZoneKind.Water, new Vector2(0f, (KnockoutBottom + WaterSurface) * 0.5f),
                    new Vector2(28f, WaterSurface - KnockoutBottom), Vector2.zero, 5f, 24f).Spanning(ChannelFront, BackWall),
                // 放流（2026-12-01 の要望で作り直した）: 40 秒ごとに 8 秒、左のステージの外から濁流が一気に流れ込み、下水道が水位 5m まで
                // 満ちる（水の中。泳げて、溺れるまで数える）。流れ（下の風。水の中では泳ぐ人を 30 m/s で運ぶ）で右のステージの外まで
                // 流されると撃破される。流れは激流で、梯子につかまってもワイヤーをつないでも 0.5 秒しかこらえられない（StageZone.Torrent）。
                // マンホールの梯子をすぐ上って水から出るか、放流の前に通りへ逃げる。5 秒前から吹雪と同じ予告。
                new ZoneSpec("FloodWater", StageZoneKind.Water, new Vector2(0f, (KnockoutBottom + FloodTop) * 0.5f),
                    new Vector2(GroundReach * 2f + 40f, FloodTop - KnockoutBottom), Vector2.zero, 5f, 24f)
                    .Every(FloodPeriod, FloodActive, FloodPhase, 0f, FloodWarning).Styled(StageZoneView.ZoneLook.Flood).Spanning(ChannelFront, BackWall)
                    .FloodsFrom(SewerFloor, new Vector2(-GroundReach - 20f, GroundReach + 20f), FloodSpeed, StreetBottom).Tinted(new Color(0.36f, 0.32f, 0.22f)),
                new ZoneSpec("FloodSurge", StageZoneKind.Gust, new Vector2(0f, (KnockoutBottom + TorrentTop) * 0.5f),
                    new Vector2(GroundReach * 2f + 40f, TorrentTop - KnockoutBottom), Vector2.right, 90f, FloodSpeed)
                    .Every(FloodPeriod, FloodActive, FloodPhase, 0f, FloodWarning).Styled(StageZoneView.ZoneLook.Flood).Torrential()
                    .Alarm("FLOOD IN {0} — GET OUT OF THE SEWER!").Tinted(new Color(0.55f, 0.78f, 0.72f)),
                // 放流のとき、通りのマンホールの蓋が空気と水に押されて噴き上がる（放流の始まりから 1.5 秒後に 0.5 秒）。口は閉じた
                // マンホールの蓋（AlleyDecor.BlowoutManhole。火口の噴気孔の口は作らない）。
                ZoneSpec.OnFloor("ManholeBlowout", StageZoneKind.Launcher, BlowoutX - 0.8f, BlowoutX + 0.8f, StreetTop, Vector2.up, 24f)
                    .Every(FloodPeriod, 0.5f, FloodPhase - 1.5f, 0f, 1.5f).Styled(StageZoneView.ZoneLook.Steam).MouthByDecor(),
                // 室外機の温風（いつも吹く弱い横の風。左の店の壁から右へ、右のアパートの壁から左へ）。
                new ZoneSpec("AirConWest", StageZoneKind.Gust, new Vector2(-35f, 3.2f), new Vector2(6f, 2.2f), Vector2.right, 30f, 7f),
                new ZoneSpec("AirConEast", StageZoneKind.Gust, new Vector2(35f, 4.4f), new Vector2(6f, 2.2f), Vector2.left, 30f, 7f),
                // 飲み屋の縦の看板（跳ね返す物。渡り廊下から鎖で吊る。下のジャンプ台・マンホールの噴き上がりの真上は避ける）。
                // 2026-12-02 の要望で文字を消し、真ん中をはさんで左右対称に 2 枚。
                new ZoneSpec("SnackSignWest", StageZoneKind.Bumper, new Vector2(-SnackSignX, 11.4f), new Vector2(1.4f, 3.2f), Vector2.zero, 16f),
                new ZoneSpec("SnackSignEast", StageZoneKind.Bumper, new Vector2(SnackSignX, 11.4f), new Vector2(1.4f, 3.2f), Vector2.zero, 16f),
                // 通りのジャンプ台（ビールケースの山の上の板）と、真ん中の上の加速リング。
                ZoneSpec.OnFloor("CratePad", StageZoneKind.JumpPad, -7f, -5f, StreetTop, Vector2.up, 24f, 0.4f),
                new ZoneSpec("AlleyRing", StageZoneKind.BoostRing, new Vector2(0f, 20f), new Vector2(2.4f, 3f), Vector2.right, 18f),
                // 建物の非常はしご（左の店の右の壁、右のアパートの左の壁。屋上の 1m 上まで）。
                Ladder("FireLadderWest", -37.4f, StreetTop, 11f),
                Ladder("FireLadderEast", 37.4f, StreetTop, 15f),
            };
            // マンホールの梯子（下水道の床から、通りの 1m 上まで）。
            foreach (float x in Manholes)
            {
                zones.Add(Ladder(x < 0f ? "ManholeLadderWest" : "ManholeLadderEast", x, SewerFloor, StreetTop + 1f));
            }

            return new StageLayout
            {
                Id = "Alley",
                DisplayName = "BACK ALLEY",
                Description = "A neon back alley over a sewer. Climb the manhole ladders fast, and get out of the sewer before the flood surge.",
                DescriptionJa = "ネオンの路地裏と、その下の下水道。マンホールの梯子を一気に上り下りし、放流の前に下水道から逃げろ。",
                Color = new Color(0.95f, 0.35f, 0.6f),
                Terrain = new[]
                {
                    // 通り（マンホールの穴のところで分ける。左右の撃破の線の外まで地続き）。下の面は下水道の天井で、ワイヤーがつながる
                    // （2026-12-01 の要望）。
                    new TerrainBox("StreetWest", -GroundReach, StreetBottom, -30f - HoleWidth * 0.5f, StreetTop, attachable: true),
                    new TerrainBox("StreetMid", -30f + HoleWidth * 0.5f, StreetBottom, 30f - HoleWidth * 0.5f, StreetTop, attachable: true),
                    new TerrainBox("StreetEast", 30f + HoleWidth * 0.5f, StreetBottom, GroundReach, StreetTop, attachable: true),
                    // 下水道: 両側の通路（左右の撃破の線の外まで続くトンネル。端の壁・天井の配管・中段の足場はなくした）。
                    new TerrainBox("SewerWalkWest", -GroundReach, KnockoutBottom, -14f, SewerFloor),
                    new TerrainBox("SewerWalkEast", 14f, KnockoutBottom, GroundReach, SewerFloor),
                    // 路地: 左の 2 階建ての飲み屋（屋上に給水塔）、右のアパート（屋上にアンテナ）。
                    new TerrainBox("BarWest", -50f, StreetTop, -38f, 10f),
                    new TerrainBox("WaterTank", -49f, 10f, -46f, 13f, attachable: true),
                    new TerrainBox("AwningWest", -36.6f, 6.2f, -32.6f, 6.5f),
                    new TerrainBox("ApartmentEast", 38f, StreetTop, 50f, 14f),
                    new TerrainBox("Antenna", 45f, 14f, 45.4f, 20f, attachable: true),
                    new TerrainBox("BalconyEast", 32.4f, 8f, 36.4f, 8.4f, attachable: true),
                    // 自販機の並び、たばこ屋のような小さな売店（トタンの屋根）。
                    new TerrainBox("VendingMachines", -22f, StreetTop, -18f, 2.4f),
                    new TerrainBox("Kiosk", 17f, StreetTop, 23f, 3.2f),
                    // 電柱（鉄。ワイヤーがつながる）と腕木（2026-12-02 の要望で 2m 低くした）。
                    new TerrainBox("PoleWest", -12.2f, StreetTop, -11.8f, PoleTop, attachable: true),
                    new TerrainBox("PoleEast", 11.8f, StreetTop, 12.2f, PoleTop, attachable: true),
                    new TerrainBox("CrossarmWest", -13.5f, CrossarmBottom, -10.5f, CrossarmBottom + 0.3f, attachable: true),
                    new TerrainBox("CrossarmEast", 10.5f, CrossarmBottom, 13.5f, CrossarmBottom + 0.3f, attachable: true),
                    // 路地の上の渡り廊下と、屋上の大きな看板。
                    new TerrainBox("Skybridge", -8f, 14.5f, 8f, 15f, attachable: true),
                    new TerrainBox("Billboard", -6f, 25f, 6f, 25.6f, attachable: true),
                },
                Anchors = new[]
                {
                    // 電柱の真上（2026-12-02 の要望で約 2 人分高く、次の要望でもう少し高く）と、いちばん上の看板の上（同じく 2 回上げた）。
                    new Vector2(-12f, 18.6f), new Vector2(12f, 18.6f), new Vector2(0f, 31.2f), new Vector2(-45f, 15.5f), new Vector2(45.2f, 21f),
                    new Vector2(-24f, 22f), new Vector2(24f, 22f), new Vector2(-30f, 16f), new Vector2(30f, 18f),
                },
                BoundsMin = new Vector2(-60f, KnockoutBottom),
                BoundsMax = new Vector2(60f, 46f),
                Theme = theme,
                Zones = zones.ToArray(),
                // コイン（2026-12-01 の 2 回目の要望: 路地裏はローリスク・ローリターン、下水道はハイリスク・ハイリターン。2026-12-02 の要望で
                // 路地裏 4 : 下水道 6 に。同じ日の 2 回目の要望で、赤い 20 枚が下水道の真ん中に偏らないように、水の中の左右の 2 つを路地裏の
                // 左右の端へ移した（下水道は狭いので枚数の割合は逆転してよい）。路地裏 182 枚〈赤い 20 枚は 5 つ〉・下水道 164 枚〈赤い 20 枚は 4 つ〉）。
                Coins = new (Vector2, int)[]
                {
                    // 路地裏: 通り。
                    (new Vector2(-34f, 1.5f), 3), (new Vector2(-26f, 1.5f), 3), (new Vector2(-14f, 1.5f), 3), (new Vector2(-3f, 1.5f), 3),
                    (new Vector2(3f, 1.5f), 3), (new Vector2(14f, 1.5f), 3), (new Vector2(26f, 1.5f), 3), (new Vector2(34f, 1.5f), 3),
                    // 自販機・売店・庇・バルコニーの上。
                    (new Vector2(-20f, 4f), 3), (new Vector2(20f, 5f), 3), (new Vector2(-35f, 8f), 3), (new Vector2(35.5f, 10f), 3),
                    // 屋上（飲み屋と給水塔、アパート）。
                    (new Vector2(-42f, 11.5f), 3), (new Vector2(-47.5f, 14.5f), 3), (new Vector2(42f, 15.5f), 3),
                    // 電柱・渡り廊下・加速リング・看板（いちばん上は赤い 20 枚）。
                    (new Vector2(-12f, 13f), 3), (new Vector2(12f, 13f), 3), (new Vector2(-5f, 16.5f), 1), (new Vector2(5f, 16.5f), 1),
                    (new Vector2(0f, 17.2f), 3), (new Vector2(-4f, 20f), 1), (new Vector2(4f, 20f), 1), (new Vector2(-3f, 27.4f), 3),
                    (new Vector2(3f, 27.4f), 3), (new Vector2(0f, 33f), 20),
                    // 高い所と左右の端（いちばん高い左右の 2 つは赤い 20 枚）。
                    (new Vector2(-24f, 24f), 3), (new Vector2(24f, 24f), 3), (new Vector2(-36f, 26.5f), 20), (new Vector2(36f, 26.5f), 20),
                    (new Vector2(-18f, 9f), 3), (new Vector2(18f, 10f), 3), (new Vector2(-53f, 6f), 3), (new Vector2(53f, 8f), 3),
                    // 路地裏の左右の端（撃破の線の近くの通り。赤い 20 枚）。
                    (new Vector2(-53.5f, 2f), 20), (new Vector2(53.5f, 2f), 20),
                    // 下水道: 通路の高さ。
                    (new Vector2(-52f, -8.5f), 3), (new Vector2(-46f, -8.5f), 3), (new Vector2(-34f, -8.5f), 3), (new Vector2(-24f, -8.5f), 3),
                    (new Vector2(-18f, -8.5f), 20), (new Vector2(18f, -8.5f), 20), (new Vector2(24f, -8.5f), 3), (new Vector2(34f, -8.5f), 3),
                    (new Vector2(46f, -8.5f), 3), (new Vector2(52f, -8.5f), 3),
                    // 跳んだ高さ。
                    (new Vector2(-50f, -5.5f), 3), (new Vector2(-43f, -5.5f), 3), (new Vector2(-36f, -5.5f), 3), (new Vector2(-26f, -5.5f), 3),
                    (new Vector2(-20f, -5.5f), 3), (new Vector2(20f, -5.5f), 3), (new Vector2(26f, -5.5f), 3), (new Vector2(36f, -5.5f), 3),
                    (new Vector2(43f, -5.5f), 3), (new Vector2(50f, -5.5f), 3),
                    // 天井の近く。
                    (new Vector2(-47f, -3.8f), 3), (new Vector2(-41f, -3.8f), 3), (new Vector2(-33f, -3.8f), 3), (new Vector2(-27f, -3.8f), 3),
                    (new Vector2(27f, -3.8f), 3), (new Vector2(33f, -3.8f), 3), (new Vector2(41f, -3.8f), 3), (new Vector2(47f, -3.8f), 3),
                    // 水路の上と、水路の中（潜る。いちばん深い 20 枚は撃破の線の近く）。
                    (new Vector2(0f, -9.3f), 20), (new Vector2(-6f, -9.6f), 3), (new Vector2(6f, -9.6f), 3), (new Vector2(0f, -15.5f), 20),
                },
                Jackpots = new[]
                {
                    new Vector2(-24f, 16f), new Vector2(24f, 16f), new Vector2(0f, 36f), new Vector2(-28f, -6.5f), new Vector2(28f, -6.5f),
                    new Vector2(0f, 8f),
                },
                Banks = new[]
                {
                    new Vector2(-8f, 1.4f), new Vector2(9f, 1.4f), new Vector2(-44.5f, 11.8f), new Vector2(44f, 15.8f), new Vector2(-40f, -8.5f),
                    new Vector2(40f, -8.5f), new Vector2(0f, 27.2f), new Vector2(0f, -5.6f),
                },
                Spawns = new[]
                {
                    new Vector3(-26f, StreetTop + 1f, 0f), new Vector3(26f, StreetTop + 1f, 0f), new Vector3(-14f, StreetTop + 1f, 0f),
                    new Vector3(14f, StreetTop + 1f, 0f),
                    // 5〜8 人目（チーム対戦。docs/19 T9-4。散らして置く D-84）。
                    new Vector3(-44f, 11f, 0f), new Vector3(43f, 15f, 0f), new Vector3(-26f, SewerFloor + 1f, 0f), new Vector3(26f, SewerFloor + 1f, 0f),
                },
                Decorate = AlleyDecor.Decorate,
                Look = AlleyLook(theme),
            };
        }

        // 水路と放流の水の手前と奥（手前へ続く通路の手前の端と、下水道の奥の壁）。
        internal const float ChannelFront = -9f;
        internal const float BackWall = 2.4f;

        /// <summary>渡り廊下から鎖で吊ったスナックの看板（跳ね返す物）の真ん中の x（右の看板。左はこの負の値）。</summary>
        internal const float SnackSignX = 3f;

        // 放流で蓋が噴き上がる通りのマンホールの真ん中（梯子のない閉じたマンホール）。
        internal const float BlowoutX = 6f;

        /// <summary>電柱のてっぺんの高さと、腕木の下の面の高さ（2026-12-02 の要望で 2m 低くした）。</summary>
        internal const float PoleTop = 11f;
        internal const float CrossarmBottom = PoleTop - 1f;

        // 夜の路地の見た目。路地の向こうに、実在の西新宿の高層ビル群（PLATEAU。夜は窓の明かり。新宿の思い出横丁から見上げるように）を
        // 置いて、街の密度を上げる（2026-12-01 の要望）。地面は通りと同じ高さ。霧の濃い夜でも見えるよう、霧は弱めにかける。
        private static StageLook AlleyLook(StageTheme theme)
        {
            StageLook look = StageLook.FromTheme("Alley", theme, StageMood.Night);
            look.Skyline = true;
            look.PlateauGround = -6f;
            look.PlateauStreets = false;
            look.PlateauDistricts = false;
            look.CityFogAmount = 0.45f;
            // 通りより下は地面で埋めるので、光の格子は地面の奥深く（手前の何もない所に格子の床が見えないように。2026-12-01 の要望）。
            look.GridDepth = 60f;
            return look;
        }

        // 梯子（x の所に幅 1.2m、bottom から top まで。上り下りの速さ 14 m/s）。
        private static ZoneSpec Ladder(string name, float x, float bottom, float top)
        {
            return new ZoneSpec(name, StageZoneKind.Ladder, new Vector2(x, (bottom + top) * 0.5f), new Vector2(1.2f, top - bottom), Vector2.zero, 14f, 8f);
        }

        internal static float[] ManholeXs => Manholes;
        internal static float Hole => HoleWidth;
        internal static float Street => StreetTop;
        internal static float StreetUnder => StreetBottom;
        internal static float Floor => SewerFloor;
        internal static float Surface => WaterSurface;
        internal static float Bottom => KnockoutBottom;
        internal static float Reach => GroundReach;
        internal static float FloodLevel => FloodTop;
        internal static float FloodFlow => FloodSpeed;
    }
}
