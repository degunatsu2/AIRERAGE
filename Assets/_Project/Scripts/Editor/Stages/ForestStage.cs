using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using UnityEngine;
using TerrainBox = Airerage.Editor.SandboxWireSceneBuilder.TerrainBox;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 秋の森（AUTUMN WOODS。2026-11-30 のユーザーの案）。夕方の金色の光の紅葉の森。左は栗の大木の立つ丘、真ん中は川（水）、右は滝の
    /// 落ちる崖で、滝の裏に洞窟（隠れ家）。
    /// ギミック（docs/16 6.10）: 舞い落ちる大きな落ち葉（左右に揺れながらゆっくり落ちる動く足場。川に落ちて流れて消える）、木枯らし
    /// （28 秒ごとに 4 秒、左上から吹く強い風。気象庁の木枯らし 1 号の定義〈西北西〜北の風速 8m/s 以上〉が手本）、いがぐり（栗の木の下に
    /// 落ちてくる危険。つららと同じ落ち方）、滝（いつも下へ流れる強い流れ。裏の洞窟に入るには突っ切る）、落ち葉の山（ジャンプ台）、
    /// 倒木のトンネル、川の飛び石、加速リング。
    /// </summary>
    internal static class ForestStage
    {
        private const float WaterSurface = -2.5f;
        private const float KnockoutBottom = -10f;
        // 木枯らし: 28 秒ごとに 4 秒（始まりは試合の 14 秒目。3 秒前から予告）。
        private const float WindPeriod = 28f;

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
            theme.ZoneColors[StageZoneKind.Gust] = new Color(1f, 0.72f, 0.4f);
            theme.ZoneColors[StageZoneKind.JumpPad] = new Color(0.95f, 0.55f, 0.2f);
            theme.ZoneColors[StageZoneKind.Hazard] = new Color(0.65f, 0.6f, 0.25f);
            var orange = new Color(0.95f, 0.42f, 0.12f);
            var red = new Color(0.82f, 0.16f, 0.1f);
            var yellow = new Color(0.95f, 0.72f, 0.18f);

            return new StageLayout
            {
                Id = "Forest",
                DisplayName = "AUTUMN WOODS",
                Description = "Ride the falling leaves across the river, dodge the chestnut burs, and slip behind the waterfall before the cold wind blows.",
                DescriptionJa = "舞い落ちる落ち葉に乗って川を渡り、いがぐりをかわし、木枯らしが吹く前に滝の裏へ。",
                Color = new Color(0.95f, 0.5f, 0.18f),
                Terrain = new[]
                {
                    // 左の丘（栗の大木）・ゆるい斜面の段・川岸。
                    new TerrainBox("HillWest", -50f, -14f, -30f, 4f),
                    new TerrainBox("SlopeWest", -30f, -14f, -22f, 2f),
                    new TerrainBox("BankWest", -22f, -14f, -10f, 0f),
                    // 川の飛び石。
                    new TerrainBox("SteppingStoneWest", -5f, -3.4f, -3f, -1.8f),
                    new TerrainBox("SteppingStoneEast", 3f, -3.4f, 5f, -1.8f),
                    // 右の川岸と、滝の落ちる崖（崖の下に滝の裏の洞窟。床 y 0、天井 y 5）。
                    new TerrainBox("BankEast", 10f, -14f, 40f, 0f),
                    new TerrainBox("CliffBack", 40f, 0f, 50f, 16f),
                    new TerrainBox("CliffRoof", 31f, 5f, 40f, 16f),
                    new TerrainBox("CliffEnd", 40f, -14f, 50f, 0f),
                    // 栗の大木（幹と 2 本の枝。木の皮にワイヤーがつながる）。
                    new TerrainBox("ChestnutTrunk", -40f, 4f, -38.6f, 18f, attachable: true),
                    new TerrainBox("ChestnutBranchWest", -46f, 13f, -40f, 13.5f, attachable: true),
                    new TerrainBox("ChestnutBranchEast", -38.6f, 16f, -31f, 16.5f, attachable: true),
                    // 倒木のトンネル（斜面の上に横たわる、中が空洞の丸太。屋根に乗れる）。
                    new TerrainBox("HollowLog", -29.5f, 5f, -22.5f, 5.6f, attachable: true),
                    // 紅葉の木（左の川岸）と、白樺（右の川岸）の幹と枝。
                    new TerrainBox("MapleTrunk", -16f, 0f, -14.6f, 20f, attachable: true),
                    new TerrainBox("MapleBranchWest", -24f, 12f, -16f, 12.4f, attachable: true),
                    new TerrainBox("MapleBranchEast", -14.6f, 17f, -10f, 17.4f, attachable: true),
                    new TerrainBox("BirchTrunk", 18f, 0f, 19f, 22f, attachable: true),
                    new TerrainBox("BirchBranch", 19f, 14f, 27f, 14.4f, attachable: true),
                },
                Anchors = new[]
                {
                    new Vector2(-43f, 20f), new Vector2(-34f, 22f), new Vector2(-20f, 24f), new Vector2(0f, 30f), new Vector2(14f, 26f),
                    new Vector2(26f, 20f), new Vector2(36f, 22f), new Vector2(0f, 8f), new Vector2(-8f, 22f), new Vector2(45f, 24f),
                },
                BoundsMin = new Vector2(-60f, KnockoutBottom),
                BoundsMax = new Vector2(60f, 46f),
                Theme = theme,
                Zones = new[]
                {
                    // 川: 5 秒浮いていられる。底は撃破の線。
                    new ZoneSpec("River", StageZoneKind.Water, new Vector2(0f, (KnockoutBottom + WaterSurface) * 0.5f), new Vector2(20f, WaterSurface - KnockoutBottom),
                        Vector2.zero, 5f, 24f),
                    // 滝（崖の口から川岸へ。いつも下へ流れる強い流れ。裏の洞窟へは突っ切る）。
                    new ZoneSpec("Waterfall", StageZoneKind.Gust, new Vector2(29.6f, 8f), new Vector2(2.6f, 16f), Vector2.down, 80f, 16f)
                        .Styled(StageZoneView.ZoneLook.Flow).Tinted(new Color(0.75f, 0.9f, 1f)),
                    // 木枯らし（左上から右下へ。舞い上がる落ち葉）。
                    new ZoneSpec("Kogarashi", StageZoneKind.Gust, new Vector2(0f, 24f), new Vector2(110f, 32f), new Vector2(1f, -0.2f), 55f, 13f)
                        .Every(WindPeriod, 4f, 14f, 0f, 3f).Tinted(orange),
                    // いがぐり（栗の木の枝の下。幹の左右で別々に落ちる。落ちてくるいがぐりの所だけ当たる）。
                    new ZoneSpec("ChestnutsWest", StageZoneKind.Hazard, new Vector2(-43.3f, 8.4f), new Vector2(5.4f, 8.8f), Vector2.down, 10f, 12f)
                        .Every(4.5f, 0.8f, 0.6f, 1.5f, 1f).Column(1.4f).Silent().Styled(StageZoneView.ZoneLook.Chestnut).Falling(1f),
                    new ZoneSpec("ChestnutsEast", StageZoneKind.Hazard, new Vector2(-35f, 8.4f), new Vector2(5.6f, 8.8f), Vector2.down, 10f, 12f)
                        .Every(4.5f, 0.8f, 2.8f, 1.5f, 1f).Column(1.4f).Silent().Styled(StageZoneView.ZoneLook.Chestnut).Falling(1f),
                    // 落ち葉の山（ジャンプ台）と、川の上の加速リング。
                    ZoneSpec.OnFloor("LeafPile", StageZoneKind.JumpPad, -20f, -18f, 0f, Vector2.up, 24f, 0.4f).Tinted(orange),
                    new ZoneSpec("RiverRing", StageZoneKind.BoostRing, new Vector2(0f, 12f), new Vector2(2.4f, 3f), Vector2.right, 18f),
                },
                Platforms = new[]
                {
                    // 舞い落ちる大きな落ち葉（左右に揺れながら、およそ 2m/s で落ちる。川に落ちて流され、水に沈んで消える。また上から）。
                    FallingLeaf("LeafRed", -6f, 0f, red),
                    FallingLeaf("LeafOrange", 2f, 9f, orange),
                    FallingLeaf("LeafYellow", -1f, 18f, yellow),
                },
                Coins = new (Vector2, int)[]
                {
                    // 丘・斜面・川岸。
                    (new Vector2(-48f, 5.5f), 1), (new Vector2(-34f, 5.5f), 1), (new Vector2(-28.5f, 3.2f), 1),
                    (new Vector2(-12f, 1.5f), 1), (new Vector2(13f, 1.5f), 1), (new Vector2(22f, 1.5f), 1), (new Vector2(26f, 1.5f), 1),
                    // 倒木のトンネルの中と上。
                    (new Vector2(-26f, 4f), 3), (new Vector2(-23.5f, 7.8f), 1),
                    // 栗の木の枝と幹の上。
                    (new Vector2(-45f, 15.2f), 3), (new Vector2(-35f, 18f), 3), (new Vector2(-39.3f, 19.5f), 1),
                    // 紅葉の木と白樺の枝。
                    (new Vector2(-20f, 14f), 1), (new Vector2(-11f, 19f), 3), (new Vector2(-15.3f, 21.5f), 1), (new Vector2(23f, 16f), 3),
                    (new Vector2(18.5f, 23.5f), 1),
                    // 川の上（落ち葉で渡る）と飛び石。
                    (new Vector2(-4f, -0.6f), 1), (new Vector2(4f, -0.6f), 1), (new Vector2(0f, 2f), 3), (new Vector2(-6f, 6f), 1),
                    (new Vector2(6f, 6f), 1), (new Vector2(-3f, 12f), 1), (new Vector2(3f, 12f), 1),
                    // 川の中（潜る）。
                    (new Vector2(-6f, -5.5f), 20), (new Vector2(6f, -5.5f), 20),
                    // 滝の裏の洞窟（隠れ家）と崖の上。
                    (new Vector2(34f, 3f), 20), (new Vector2(38.2f, 3f), 20), (new Vector2(35.5f, 17.5f), 3), (new Vector2(42f, 17.5f), 3),
                    (new Vector2(48f, 19f), 1),
                    // 高い所と左右の端。
                    (new Vector2(-28f, 26f), 20), (new Vector2(28f, 28f), 20), (new Vector2(0f, 36f), 20), (new Vector2(-48f, 26f), 20),
                    (new Vector2(46f, 32f), 20), (new Vector2(-53f, 8f), 20), (new Vector2(53f, 20f), 20), (new Vector2(-8f, 26f), 3),
                    (new Vector2(10f, 22f), 3), (new Vector2(-30f, 12f), 3), (new Vector2(30f, 10f), 1), (new Vector2(-36f, 34f), 20),
                    (new Vector2(36f, 38f), 20), (new Vector2(-18f, 30f), 20), (new Vector2(-44f, 9f), 3), (new Vector2(16f, 8f), 3),
                    (new Vector2(-17.5f, 8f), 3),
                },
                Jackpots = new[]
                {
                    new Vector2(-26f, 18f), new Vector2(8f, 16f), new Vector2(0f, 26f), new Vector2(-46f, 30f), new Vector2(42f, 30f),
                    new Vector2(26f, 6f),
                },
                Banks = new[]
                {
                    new Vector2(-44.5f, 5.4f), new Vector2(-21f, 1.4f), new Vector2(15f, 1.4f), new Vector2(36f, 1.4f), new Vector2(45f, 17.4f),
                    new Vector2(-26f, 6.9f), new Vector2(-42f, 14.8f), new Vector2(0f, 20f),
                },
                Spawns = new[]
                {
                    new Vector3(-26f, 3f, 0f), new Vector3(14f, 1f, 0f), new Vector3(-12.5f, 1f, 0f), new Vector3(22f, 1f, 0f),
                    // 5〜8 人目（チーム対戦。docs/19 T9-4。散らして置く D-84）。
                    new Vector3(-48.4f, 5f, 0f), new Vector3(34f, 17f, 0f), new Vector3(35.5f, 1f, 0f), new Vector3(44.5f, 17f, 0f),
                },
                Decorate = ForestDecor.Decorate,
                Look = StageLook.FromTheme("Forest", theme, StageMood.Day),
            };
        }

        // 舞い落ちる落ち葉（x の所の上空〈画面の外〉から、左右に揺れながら川へ落ち、流されて沈む。周期 30 秒のうち 26 秒）。
        private static PlatformSpec FallingLeaf(string name, float x, float phase, Color color)
        {
            const float Top = 50f;
            const float Fall = 24f;
            var keys = new System.Collections.Generic.List<(float, Vector2)>();
            // 1.5 秒ごとに左右へ折り返す（flutter）。高さは一定の速さで下がる。
            int steps = 16;
            for (int i = 0; i <= steps; i++)
            {
                float t = i * 1.5f;
                float y = Mathf.Lerp(Top, WaterSurface + 0.3f, Mathf.Min(1f, t / Fall));
                float sway = i == 0 ? 0f : (i % 2 == 0 ? -2.2f : 2.2f) * (i == steps ? 0.3f : 1f);
                keys.Add((t, new Vector2(sway, y - Top)));
            }
            // 川に着いたら流され（右へ）、沈んで消える。
            keys.Add((Fall + 0.8f, new Vector2(2.6f, WaterSurface + 0.1f - Top)));
            keys.Add((Fall + 1.8f, new Vector2(4.4f, WaterSurface - 1.2f - Top)));
            var spec = new PlatformSpec(name, new Vector2(x, Top), new Vector2(3.4f, 0.4f), false)
            {
                PeriodSeconds = 30f,
                PhaseSeconds = phase,
                ActiveFromSeconds = 0f,
                ActiveToSeconds = Fall + 1.8f,
                Keys = keys.ConvertAll(k => new Runtime.Simulation.StagePlatformAuthoring.Key(k.Item1, k.Item2)).ToArray(),
                Visual = (decor, visual, s) => ForestDecor.Leaf(decor, visual, s, color),
            };
            return spec;
        }
    }
}
