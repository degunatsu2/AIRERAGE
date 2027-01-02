using System;
using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 陸上競技場（STORM STADIUM）の足場と小物の模型（2026-12-09。古いステージの足場と小物を秋の森とからくり屋敷の質感に上げる第 7 弾。
    /// docs/16 6.27 に調べたことと出典）。地形の箱の見た目は外し（当たりとオレンジの縁は残る）、競技場の実物の作りから作る:
    /// - トラック: 全天候型の舗装（赤い樹脂の表層）と、正面の断面の層（表層・アスファルト・砕石の路盤・路床の土と粘土と石）。
    ///   レーンの幅 1.22m・白い線 5cm（見やすさのため 6cm）、内側の縁石、スタートとフィニッシュの線、ハードルを置く所の印。
    /// - ハードル: 4 つの位置に 4 レーンずつ。上の横木（高さ 1.067m 用。白と黒の縞で両端は白）、高さを変える 2 本の支柱（外の管と内の管と
    ///   留め具）、走ってくる側へ伸びる L 形の脚と重り、下の横棒。
    /// - 表彰台: 1 位が真ん中で高く、2 位は勝者の右（見る人の左）、3 位は左。白い台・青い敷物・アルミの縁・順位の色の帯・
    ///   順位の色の大きな数字と月桂樹。
    /// - 両端のスタンド: 打放しコンクリートの妻壁（パネルの目地と P コンの穴）・段の縁の笠木とアルミの角・黄色の段鼻・
    ///   段の正面の LED のリボンボード、妻壁のゲートのシャッターと番号の札・消火栓の箱・換気のガラリ・区画の大きな字。
    ///   遊ぶ面の奥（z が 2.4 より奥）は客席が続く（段の上の 2 列の座席と観客・手すり）。片持ちの屋根（丸い鋼管の柱・I 形の梁と
    ///   スチフナー・母屋・折板の屋根と立ち上がりの線・妻の水切り・軒の樋・屋根の下の照明、奥は屋根の上の柱と吊りの棒と控えの棒）。
    /// - 照明塔: 先細りの鋼管の柱（継ぎ目の輪・台座とボルト・点検口・正面のはしごと安全の縦の綱）、上のグレーチングの作業床と溝形鋼の
    ///   縁、奥（z が 2.4 より奥）の灯具の枠と 15 台の投光器（下へ向けた光る面）、作業床の奥の手すりと幅木。
    /// - 得点板: 縁の枠と LED の面（大会の名前・種目・順位と国と記録の表・中継の画面と LIVE の札。点の字は 5×7 の LED の字）、
    ///   奥は裏の扉と点検の通路と、芝生から立つ 2 本の格子の支柱とつなぎのトラス。
    /// 模型は遊ぶ面の当たり（x・y）の外に出さない（正面は z −2.0 付近、上の面は当たりの上の面）。遊ぶ面の奥は背景として当たりの外へ
    /// 出てよい（ハードルの脚の先と支柱の下は床の上の細い物なので、当たりの下の外に出している）。
    /// </summary>
    internal static class StadiumDecor
    {
        private const string Stage = "StormStadium";

        // 部分（材質）の番号。どの網も同じ並びの材質を持つ（使わない部分は空）。
        private const int TrackRed = 0;
        private const int Line = 1;
        private const int Asphalt = 2;
        private const int Aggregate = 3;
        private const int Soil = 4;
        private const int Clay = 5;
        private const int Concrete = 6;
        private const int ConcreteDark = 7;
        private const int Steel = 8;
        private const int SteelGrey = 9;
        private const int White = 10;
        private const int Black = 11;
        private const int Gold = 12;
        private const int Silver = 13;
        private const int Bronze = 14;
        private const int Carpet = 15;
        private const int Aluminium = 16;
        private const int SeatBlue = 17;
        private const int SeatSky = 18;
        private const int Yellow = 19;
        private const int Grating = 20;
        private const int LedDark = 21;
        private const int Lamp = 22;
        private const int FireRed = 23;
        private const int HurdleMark = 24;
        private const int Rubber = 25;
        private const int RoofDeck = 26;
        private const int LedAmber = 27;
        private const int LedWhite = 28;
        private const int LedCyan = 29;
        private const int LedGold = 30;
        private const int LedSilver = 31;
        private const int LedBronze = 32;
        private const int LedSky = 33;
        private const int LedGrass = 34;
        private const int LedTrack = 35;
        private const int LedRed = 36;
        private const int LedCrowd = 37;
        private const int LedBlueDim = 38;
        private const int SignBlue = 39;
        private const int PartCount = 40;

        // トラックの長さ（左右の撃破の線の外まで）と、レーンの線（外から内へ 1.22m おき）と内側の縁石。
        private const float TrackHalf = 76f;
        private static readonly float[] LaneLines = { -1.92f, -0.70f, 0.52f, 1.74f };
        private const float LaneWidth = 1.22f;
        private const float InnerKerb = 2.96f;

        // スタンド（西。東は鏡）: 外の端、奥の端（遊ぶ面の奥へ客席が続く）、屋根の奥の端。
        private const float StandOuter = -50f;
        private const float StandBack = 14f;
        private const float RoofBack = 14.5f;

        // 照明塔の柱の中心（西。東は鏡）。
        private const float MastX = -32.7f;

        /// <summary>スタンドの観客（奥のスタンドの観客と一緒に 1 つの CrowdView で描く。網の番号は StadiumStage の焼き込みの順）。</summary>
        internal struct Fan
        {
            public Vector4 Place;
            public int Mesh;
            public float Cheer;
        }

        public static List<Fan> Dress(StageDecor decor)
        {
            HideTerrain(decor);
            var root = new GameObject("StadiumModels").transform;
            root.SetParent(decor.Root, false);
            Material[] parts = Parts(decor);
            // 観客の並びは飾りの乱数と分ける（奥のスタンドの観客の並びを変えない）。
            var random = new System.Random(20261209);
            var fans = new List<Fan>();

            var track = new TerrainSculpt.BoxBatch(PartCount);
            var hurdles = new TerrainSculpt.BoxBatch(PartCount);
            var podium = new TerrainSculpt.BoxBatch(PartCount);
            var stands = new TerrainSculpt.BoxBatch(PartCount);
            var steel = new TerrainSculpt.BoxBatch(PartCount);
            var board = new TerrainSculpt.BoxBatch(PartCount);
            var round = new ForestMeshes(PartCount);

            Track(track, round);
            Hurdles(hurdles);
            Podium(podium, round);
            foreach (float s in new[] { 1f, -1f })
            {
                Stand(stands, round, s, random, fans);
                Floodlight(steel, round, s);
            }
            Scoreboard(board, steel);

            Place(track, decor, root, "StadiumTrack", parts);
            Place(hurdles, decor, root, "StadiumHurdles", parts);
            Place(podium, decor, root, "StadiumPodium", parts);
            Place(stands, decor, root, "StadiumStands", parts);
            Place(steel, decor, root, "StadiumSteelwork", parts);
            Place(board, decor, root, "StadiumScoreboard", parts);
            round.Place(Stage, "StadiumRoundParts", root, parts);
            ScoreboardPanel(decor, root);
            return fans;
        }

        // 地形の箱の見た目をすべて外す（当たりとオレンジの縁は残る）。模型の印として、名前 + "Model" の空の物体を置く（StageDressing は
        // ブロックを作らない。ほかの作り直したステージと同じ決まり）。
        private static void HideTerrain(StageDecor decor)
        {
            GameObject terrain = GameObject.Find("Terrain");
            if (terrain == null)
            {
                throw new InvalidOperationException("陸上競技場の地形（Terrain）が見つからない");
            }
            foreach (Transform box in terrain.transform)
            {
                Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(box.GetComponent<MeshFilter>());
                var model = new GameObject(box.name + "Model").transform;
                model.SetParent(decor.Root, false);
            }
        }

        private static void Place(TerrainSculpt.BoxBatch batch, StageDecor decor, Transform root, string name, Material[] parts)
        {
            GameObject go = batch.Place(decor, Stage, name, parts);
            go.transform.SetParent(root, false);
        }

        // ---- トラック ----

        // 全天候型の舗装: 赤い樹脂の表層（遊ぶ面の奥の内側の縁石まで）と、正面の断面の層。上はレーンの線・縁石・スタートとフィニッシュの線・
        // ハードルの印。
        private static void Track(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            const float L = TrackHalf;
            // 表層（実物は 13mm ほど。断面で見えるように厚めに）と、断面の層（上の面は表層の下に隠れるので、正面の板だけ）。
            Box(b, -L, L, -0.06f, 0f, -2f, InnerKerb, TrackRed);
            Box(b, -L, L, -0.3f, -0.06f, -2f, -1.4f, Asphalt);
            Box(b, -L, L, -0.31f, -0.3f, -2.004f, -1.4f, ConcreteDark);
            Box(b, -L, L, -0.78f, -0.31f, -2f, -1.4f, Aggregate);
            Box(b, -L, L, -0.8f, -0.78f, -2.004f, -1.4f, Line);
            Box(b, -L, L, -3.3f, -0.8f, -2f, -1.4f, Soil);
            Box(b, -L, L, -6f, -3.3f, -2f, -1.4f, Clay);
            // 路床の中の石（断面から少し出る。見た目だけ）。
            var random = new System.Random(76);
            for (int i = 0; i < 70; i++)
            {
                float x = Range(random, -L + 2f, L - 2f);
                float y = Range(random, -5.6f, -1.1f);
                float r = Range(random, 0.08f, 0.3f);
                m.Boulder(Aggregate, new Vector3(x, y, -1.98f), new Vector3(r * 1.3f, r, 0.12f), 300 + i, 0.25f, float.PositiveInfinity, 1);
            }

            // レーンの線（白 5cm。見やすさのため 6cm）と内側の縁石（アルミの白い縁）。
            foreach (float z in LaneLines)
            {
                Box(b, -L, L, 0f, 0.004f, z - 0.03f, z + 0.03f, Line);
            }
            Box(b, -L, L, 0f, 0.055f, InnerKerb, InnerKerb + 0.06f, Aluminium);
            // スタートの線（左右の端の近く）とフィニッシュの線（表彰台の手前）。レーンを横切る。
            foreach (float x in new[] { -36.5f, 36.5f, -9.5f, 9.5f })
            {
                Box(b, x - 0.03f, x + 0.03f, 0f, 0.004f, LaneLines[0], InnerKerb, Line);
            }
            // ハードルを置く所の印（レーンの線の上の小さな色の印）。
            foreach (float x in new[] { -25.8f, -17.8f, 17.8f, 25.8f })
            {
                foreach (float z in LaneLines)
                {
                    Box(b, x - 0.06f, x + 0.06f, 0.004f, 0.006f, z - 0.045f, z + 0.045f, HurdleMark);
                }
            }
        }

        // ---- ハードル ----

        // 4 つの位置（当たり x 0.4m・y 0.6〜1.1）に 4 レーンずつ。脚は走ってくる側（真ん中から遠い側）へ伸びる。
        private static void Hurdles(TerrainSculpt.BoxBatch b)
        {
            (float x0, float x1)[] spots = { (-26f, -25.6f), (-18f, -17.6f), (17.6f, 18f), (25.6f, 26f) };
            foreach ((float x0, float x1) in spots)
            {
                float xb = (x0 + x1) * 0.5f;
                // 走ってくる向きの逆（脚の伸びる向き）: 西のハードルは -x へ、東は +x へ。
                float a = xb < 0f ? -1f : 1f;
                for (int lane = 0; lane < LaneLines.Length; lane++)
                {
                    float c = LaneLines[lane] + LaneWidth * 0.5f;
                    Hurdle(b, xb, a, c);
                }
            }
        }

        private static void Hurdle(TerrainSculpt.BoxBatch b, float xb, float a, float c)
        {
            const float Half = 0.595f;
            // 上の横木（白。縞は黒で、両端の白は 22.5cm 以上）。縞の箱は横木を少し包む。
            Box(b, xb - 0.012f, xb + 0.012f, 1.03f, 1.1f, c - Half, c + Half, White);
            float[] stripes = { 0.25f, 0.19f, 0.31f, 0.19f, 0.25f };
            float z = c - Half;
            for (int i = 0; i < stripes.Length; i++)
            {
                if (i % 2 == 1)
                {
                    Box(b, xb - 0.0135f, xb + 0.0135f, 1.0293f, 1.1003f, z, z + stripes[i], Black);
                }
                z += stripes[i];
            }
            foreach (float e in new[] { -1f, 1f })
            {
                float zu = c + e * 0.555f;
                // 支柱: 外の管・内の管（高さを変える）・留め具の輪。
                Box(b, xb - 0.02f, xb + 0.02f, 0.04f, 0.62f, zu - 0.02f, zu + 0.02f, Steel);
                Box(b, xb - 0.015f, xb + 0.015f, 0.62f, 1.03f, zu - 0.015f, zu + 0.015f, Steel);
                Box(b, xb - 0.023f, xb + 0.023f, 0.56f, 0.62f, zu - 0.023f, zu + 0.023f, Black);
                // L 形の脚（走ってくる側へ 0.62m）と先のゴム、脚の上の重り（倒れる力を合わせる）。
                Box(b, xb - a * 0.03f, xb + a * 0.6f, 0f, 0.04f, zu - 0.025f, zu + 0.025f, Black);
                Box(b, xb + a * 0.6f, xb + a * 0.64f, 0f, 0.045f, zu - 0.03f, zu + 0.03f, Rubber);
                Box(b, xb + a * 0.28f, xb + a * 0.42f, 0.04f, 0.1f, zu - 0.04f, zu + 0.04f, SteelGrey);
            }
            // 下の横棒（2 本の脚をつなぐ）。
            Box(b, xb - 0.02f, xb + 0.02f, 0.005f, 0.04f, c - 0.555f, c + 0.555f, Black);
        }

        // ---- 表彰台 ----

        private static void Podium(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            (float x0, float x1, float top, int rank, char digit)[] blocks =
            {
                (-1.5f, 1.5f, 2.4f, Gold, '1'), (-4.5f, -1.5f, 1.6f, Silver, '2'), (1.5f, 4.5f, 1f, Bronze, '3'),
            };
            foreach ((float x0, float x1, float top, int rank, char digit) in blocks)
            {
                // 台（白）と、下の蹴込みの暗い帯（少し引っ込む）。
                Box(b, x0, x1, 0.1f, top - 0.06f, -2f, 2f, White);
                Box(b, x0, x1, 0f, 0.1f, -1.96f, 2f, SteelGrey);
                // 上の敷物（青）とアルミの縁。
                Box(b, x0 + 0.05f, x1 - 0.05f, top - 0.06f, top - 0.004f, -1.95f, 1.95f, Carpet);
                Box(b, x0, x1, top - 0.07f, top, -2f, -1.95f, Aluminium);
                Box(b, x0, x1, top - 0.07f, top, 1.95f, 2f, Aluminium);
                Box(b, x0, x0 + 0.05f, top - 0.07f, top, -1.95f, 1.95f, Aluminium);
                Box(b, x1 - 0.05f, x1, top - 0.07f, top, -1.95f, 1.95f, Aluminium);
                // 正面の順位の色の帯。
                Box(b, x0, x1, top - 0.24f, top - 0.15f, -2.008f, -1.99f, rank);
                // 順位の数字と月桂樹（正面から少し出る）。
                float bottom = 0.18f;
                float height = Mathf.Min(1.2f, (top - 0.3f - bottom) * 0.78f);
                float baseY = bottom + ((top - 0.3f - bottom) - height) * 0.5f;
                float cx = (x0 + x1) * 0.5f;
                Glyph(m, rank, digit, new Vector2(cx, baseY), height, -2.035f, -1.998f);
                Laurel(b, m, rank, new Vector2(cx, baseY + height * 0.5f), height);
            }
        }

        // 数字の左右の月桂樹（弧の枝と、枝に沿う葉）。
        private static void Laurel(TerrainSculpt.BoxBatch b, ForestMeshes m, int part, Vector2 center, float height)
        {
            float radius = height * 0.66f;
            foreach (float side in new[] { -1f, 1f })
            {
                var stem = new List<Vector2>();
                for (int i = 0; i <= 8; i++)
                {
                    float angle = Mathf.Deg2Rad * (-60f + i * 15f);
                    stem.Add(new Vector2(side * Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius));
                }
                Stroke(m, part, center, 1f, stem, height * 0.025f, -2.012f, -1.998f);
                for (int i = 1; i <= 7; i++)
                {
                    float angle = Mathf.Deg2Rad * (-60f + i * 15f);
                    var p = new Vector2(side * Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
                    // 枝の接線から外へ 35 度開いた葉（上へ向かって並ぶ）。
                    float tangent = Mathf.Rad2Deg * Mathf.Atan2(Mathf.Cos(angle), side * -Mathf.Sin(angle));
                    foreach (float spread in new[] { 35f, -35f })
                    {
                        float leaf = tangent + spread * side;
                        Vector2 dir = new Vector2(Mathf.Cos(leaf * Mathf.Deg2Rad), Mathf.Sin(leaf * Mathf.Deg2Rad));
                        Vector2 at = center + p + dir * height * 0.06f;
                        b.Add(new Vector3(at.x, at.y, -2.005f), new Vector3(height * 0.13f, height * 0.045f, 0.012f), part,
                            Quaternion.Euler(0f, 0f, leaf), true, false);
                    }
                }
            }
        }

        // ---- スタンド ----

        // 端のスタンド（s = 1 で西、-1 で東）: 3 つの段（当たり）の妻壁と、遊ぶ面の奥へ続く客席と屋根。
        private static void Stand(TerrainSculpt.BoxBatch b, ForestMeshes m, float s, System.Random random, List<Fan> fans)
        {
            // 段: 正面の端（真ん中の側）・下・上。
            (float edge, float y0, float y1)[] tiers = { (-42f, 0f, 2.5f), (-45f, 2.5f, 5f), (-47.5f, 5f, 7.5f) };
            for (int t = 0; t < tiers.Length; t++)
            {
                (float edge, float y0, float y1) = tiers[t];
                float under = t + 1 < tiers.Length ? tiers[t + 1].edge : StandOuter;
                // 段の本体（妻壁が遊ぶ面の正面、奥へ客席が続く）。
                B(b, s, StandOuter, edge, y0, y1, -2f, StandBack, Concrete);
                // 妻壁の上の笠木（アルミ）・段の角のアルミの角・段の縁の黄色の段鼻。
                B(b, s, under, edge, y1 - 0.07f, y1, -2.025f, -1.9f, Aluminium);
                B(b, s, edge - 0.06f, edge, y0, y1 - 0.07f, -2.02f, -1.96f, Aluminium);
                B(b, s, edge - 0.12f, edge, y1, y1 + 0.004f, -1.9f, StandBack, Yellow);
                // 段の正面の LED のリボンボード（下にアルミの見切り）。
                Ribbon(b, s, edge, y1 - 0.85f, y1 - 0.15f, t);
                // 奥の客席（遊ぶ面の奥。2 列。後ろの列は一段上）と、段の縁の手すり。
                Seating(b, s, t, edge, under, y1, random, fans);
                Railing(b, s, edge, y1);
            }
            EndWall(b, m, s);
            Roof(b, m, s);
        }

        // 妻壁（打放しコンクリート）: パネルの目地・P コンの穴・ゲートのシャッター・番号の札・消火栓の箱・ガラリ・区画の大きな字。
        private static void EndWall(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            const float Front = -2f;
            // パネルの目地（段の境と縦の目地）。
            B(b, s, StandOuter, -45f, 2.49f, 2.51f, Front - 0.004f, Front + 0.01f, ConcreteDark);
            B(b, s, StandOuter, -47.5f, 4.99f, 5.01f, Front - 0.004f, Front + 0.01f, ConcreteDark);
            foreach ((float x, float top) in new[] { (-45f, 2.5f), (-47.5f, 5f), (-48.75f, 7.5f) })
            {
                B(b, s, x - 0.01f, x + 0.01f, 0f, top, Front - 0.004f, Front + 0.01f, ConcreteDark);
            }
            // P コン（型枠の留め具の穴。600 × 450 の格子）。ゲート・札・箱・ガラリ・字の所は空ける。
            (float x0, float x1, float y0, float y1)[] keepOut =
            {
                (-47.5f, -44.0f, 0f, 2.45f), (-43.6f, -42.7f, 0.6f, 1.65f), (-49.4f, -47.8f, 2.9f, 4.5f), (-49.8f, -47.6f, 5.2f, 7.3f),
            };
            (float edge, float y0, float y1)[] panels = { (-42f, 0f, 2.5f), (-45f, 2.5f, 5f), (-47.5f, 5f, 7.5f) };
            foreach ((float edge, float y0, float y1) in panels)
            {
                for (float y = y0 + 0.36f; y < y1 - 0.2f; y += 0.45f)
                {
                    for (float x = StandOuter + 0.3f; x < edge - 0.2f; x += 0.6f)
                    {
                        bool blocked = false;
                        foreach ((float kx0, float kx1, float ky0, float ky1) in keepOut)
                        {
                            blocked |= x > kx0 && x < kx1 && y > ky0 && y < ky1;
                        }
                        if (!blocked)
                        {
                            B(b, s, x - 0.018f, x + 0.018f, y - 0.018f, y + 0.018f, Front - 0.005f, Front + 0.01f, ConcreteDark);
                        }
                    }
                }
            }
            // ゲート: 枠・シャッター（横の継ぎ目）・上の巻き取りの箱。
            B(b, s, -47.4f, -44.8f, 0f, 2.25f, Front - 0.03f, Front + 0.01f, SteelGrey);
            B(b, s, -47.3f, -44.9f, 0f, 2.15f, Front - 0.04f, Front - 0.03f, Steel);
            for (float y = 0.09f; y < 2.12f; y += 0.09f)
            {
                B(b, s, -47.3f, -44.9f, y - 0.006f, y + 0.006f, Front - 0.045f, Front - 0.04f, SteelGrey);
            }
            B(b, s, -47.45f, -44.75f, 2.15f, 2.42f, Front - 0.12f, Front + 0.01f, SteelGrey);
            // ゲートの番号の札（青に白い数字）。
            B(b, s, -44.65f, -44.05f, 1.45f, 2.05f, Front - 0.03f, Front + 0.01f, SignBlue);
            Glyph(m, White, s > 0f ? '1' : '2', new Vector2(s * -44.35f, 1.54f), 0.42f, Front - 0.042f, Front - 0.028f);
            // 消火栓の箱（赤。白い縁と小窓）。
            B(b, s, -43.5f, -42.8f, 0.7f, 1.55f, Front - 0.08f, Front + 0.01f, FireRed);
            B(b, s, -43.42f, -42.88f, 1.15f, 1.45f, Front - 0.085f, Front - 0.08f, White);
            // 換気のガラリ（2 段目の妻壁）。
            B(b, s, -49.3f, -47.9f, 3f, 4.4f, Front - 0.04f, Front + 0.01f, SteelGrey);
            for (float y = 3.06f; y < 4.36f; y += 0.1f)
            {
                B(b, s, -49.25f, -47.95f, y, y + 0.05f, Front - 0.07f, Front - 0.04f, Steel);
            }
            // 区画の大きな字（西は W、東は E。字の形は鏡に映さない）。
            Glyph(m, SignBlue, s > 0f ? 'W' : 'E', new Vector2(s * -48.75f, 5.5f), 1.5f, Front - 0.012f, Front + 0.002f);
        }

        // 段の正面のリボンボード（真ん中を向く面。遊ぶ面の正面から奥の端まで）と、流れる文字（5×7 の点の字）。
        private static void Ribbon(TerrainSculpt.BoxBatch b, float s, float edge, float y0, float y1, int phase)
        {
            const float Z0 = -1.95f;
            const float Z1 = StandBack - 0.05f;
            B(b, s, edge - 0.1f, edge + 0.005f, y0, y1, Z0, Z1, LedDark);
            B(b, s, edge - 0.1f, edge + 0.008f, y0 - 0.03f, y0, Z0, Z1, Aluminium);
            B(b, s, edge - 0.1f, edge + 0.008f, y1, y1 + 0.03f, Z0, Z1, Aluminium);
            // 文字は真ん中から見て左から右へ読める向き（西は +z、東は -z へ進む）。
            var outward = new Vector3(s, 0f, 0f);
            var right = new Vector3(0f, 0f, s);
            float face = s * (edge + 0.005f);
            (string text, int part)[] items = { ("AIRERAGE", LedCyan), ("STORM STADIUM", LedAmber), ("110M HURDLES", LedWhite) };
            const float Pitch = 0.06f;
            float u = 0.4f;
            int k = phase;
            float length = Z1 - Z0;
            while (true)
            {
                (string text, int part) = items[k % items.Length];
                float width = (text.Length * 6 - 1) * Pitch;
                if (u + width > length - 0.2f)
                {
                    break;
                }
                float start = s > 0f ? Z0 + u : Z1 - u;
                DotText(b, part, new Vector3(face, y0 + (y1 - y0 - 7f * Pitch) * 0.5f, start), right, outward, Pitch, text);
                // 区切りの光る四角。
                float sep = start + right.z * (width + 0.4f);
                b.Add(new Vector3(face + s * 0.004f, (y0 + y1) * 0.5f, sep), new Vector3(0.012f, 0.16f, 0.16f), part);
                u += width + 0.8f;
                k++;
            }
        }

        // 奥の客席（z が 2.4 より奥）: 段の上に 2 列。後ろの列は一段上。座席（座面・背・脚）と、座る観客・立って応援する観客。
        private static void Seating(TerrainSculpt.BoxBatch b, float s, int tier, float edge, float under, float floor, System.Random random, List<Fan> fans)
        {
            const float Rise = 0.42f;
            // 座席の間隔（人形は頭が大きいので、奥のスタンドの並ぶ間隔 0.92m に合わせる）。
            const float SeatPitch = 0.9f;
            float row1 = edge - 0.3f;
            float row2 = edge - 1.55f;
            int seat = tier == 1 ? SeatSky : SeatBlue;
            // 後ろの列の段（遊ぶ面の奥だけ）。
            B(b, s, under, row2 + 0.15f, floor, floor + Rise, 2.45f, StandBack, Concrete);
            B(b, s, row2 + 0.03f, row2 + 0.15f, floor + Rise, floor + Rise + 0.004f, 2.45f, StandBack, Yellow);
            float yaw = s > 0f ? 90f : 270f;
            foreach ((float xr, float f) in new[] { (row1, floor), (row2, floor + Rise) })
            {
                for (float z = 2.95f; z < StandBack - 0.4f; z += SeatPitch)
                {
                    // 通路（座席の切れ目）と、いちばん上の段の後ろの列の屋根の柱の所は空ける。
                    if ((z > 7.6f && z < 9.2f) || (tier == 2 && xr == row2 && (Mathf.Abs(z - 6f) < 0.5f || Mathf.Abs(z - 13f) < 0.5f)))
                    {
                        continue;
                    }
                    B(b, s, xr - 0.8f, xr - 0.3f, f + 0.16f, f + 0.28f, z - 0.3f, z + 0.3f, seat);
                    B(b, s, xr - 0.9f, xr - 0.8f, f + 0.2f, f + 0.72f, z - 0.3f, z + 0.3f, seat);
                    B(b, s, xr - 0.6f, xr - 0.5f, f, f + 0.16f, z - 0.04f, z + 0.04f, SteelGrey);
                    if (random.NextDouble() > 0.62)
                    {
                        continue;
                    }
                    int person = random.Next(CrowdBaker.People.Length);
                    float turn = yaw + Range(random, -14f, 14f);
                    if (random.NextDouble() < 0.08)
                    {
                        // 立って応援する人（座席の前の床に立つ）。
                        fans.Add(new Fan
                        {
                            Place = new Vector4(s * (xr - 0.25f), f, z, turn),
                            Mesh = CrowdBaker.People.Length * (1 + random.Next(2)) + person,
                            Cheer = Range(random, 0.15f, 0.32f),
                        });
                    }
                    else
                    {
                        fans.Add(new Fan { Place = new Vector4(s * (xr - 0.5f), f + 0.12f, z, turn), Mesh = person, Cheer = 0f });
                    }
                }
            }
        }

        // 段の縁の手すり（遊ぶ面の奥だけ。遊ぶ面の段の上には立てない）。
        private static void Railing(TerrainSculpt.BoxBatch b, float s, float edge, float floor)
        {
            for (float z = 2.6f; z < StandBack; z += 1.6f)
            {
                B(b, s, edge - 0.1f, edge - 0.05f, floor, floor + 1f, z - 0.025f, z + 0.025f, Steel);
            }
            B(b, s, edge - 0.11f, edge - 0.04f, floor + 0.97f, floor + 1.03f, 2.45f, StandBack, Steel);
            B(b, s, edge - 0.095f, edge - 0.055f, floor + 0.5f, floor + 0.53f, 2.45f, StandBack, Steel);
        }

        // 片持ちの屋根: 丸い鋼管の柱、I 形の梁（スチフナー）、母屋、折板の屋根、妻の水切り、軒の樋、屋根の下の照明。
        // 奥の 2 本の柱は屋根の上へ伸び、吊りの棒で屋根の先を吊り、控えの棒で外の地面へ留める。
        private static void Roof(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            const float Tip = -40f;
            const float Bottom = 16f;
            const float Top = 16.6f;
            float[] frames = { -1.6f, 6f, 13f };
            // 屋根の板（下からも見える）と、上の立ち上がりの線。
            B(b, s, StandOuter, Tip, Top - 0.08f, Top, -2f, RoofBack, RoofDeck, true);
            for (float z = -1.75f; z < RoofBack; z += 0.5f)
            {
                B(b, s, StandOuter, Tip - 0.05f, Top, Top + 0.004f, z - 0.015f, z + 0.015f, Aluminium);
            }
            // 母屋（梁の上で奥へ通る。正面に切り口が見える）。
            for (float x = -49.2f; x < Tip; x += 1.5f)
            {
                B(b, s, x - 0.05f, x + 0.05f, Bottom + 0.34f, Top - 0.08f, -1.98f, RoofBack, SteelGrey, true);
            }
            foreach (float zc in frames)
            {
                // 梁（ウェブ・上下のフランジ・スチフナー）。
                B(b, s, StandOuter + 0.05f, Tip - 0.25f, Bottom + 0.06f, Bottom + 0.3f, zc - 0.008f, zc + 0.008f, SteelGrey);
                B(b, s, StandOuter + 0.05f, Tip - 0.25f, Bottom + 0.3f, Bottom + 0.34f, zc - 0.1f, zc + 0.1f, SteelGrey, true);
                B(b, s, StandOuter + 0.05f, Tip - 0.25f, Bottom, Bottom + 0.06f, zc - 0.1f, zc + 0.1f, SteelGrey, true);
                for (float x = -48.8f; x < Tip - 0.4f; x += 1.2f)
                {
                    B(b, s, x - 0.01f, x + 0.01f, Bottom + 0.06f, Bottom + 0.3f, zc - 0.095f, zc + 0.095f, SteelGrey);
                }
                // 柱（丸い鋼管）と台座・上の受け。
                var foot = new Vector3(s * -49.8f, 7.5f, zc);
                m.Tube(SteelGrey, new[] { foot, foot + new Vector3(0f, Bottom - 7.5f, 0f) }, new[] { 0.19f, 0.19f }, 18, false);
                B(b, s, -50f, -49.6f, 7.5f, 7.56f, zc - 0.24f, zc + 0.24f, SteelGrey);
                foreach (float bz in new[] { -0.17f, 0.17f })
                {
                    B(b, s, -49.97f, -49.93f, 7.56f, 7.6f, zc + bz - 0.02f, zc + bz + 0.02f, Steel);
                    B(b, s, -49.67f, -49.63f, 7.56f, 7.6f, zc + bz - 0.02f, zc + bz + 0.02f, Steel);
                }
                if (zc < 2.4f)
                {
                    continue;
                }
                // 奥の柱: 屋根の上の柱・吊りの棒・控えの棒と外の地面の重り。
                var mastFoot = new Vector3(s * -49.8f, Top, zc);
                var head = new Vector3(s * -49.8f, 21.4f, zc);
                m.Tube(SteelGrey, new[] { mastFoot, head + new Vector3(0f, 0.2f, 0f) }, new[] { 0.14f, 0.12f }, 14, true);
                b.Strut(head, new Vector3(s * -42.2f, Top + 0.02f, zc), 0.05f, 0.05f, Steel);
                b.Strut(head, new Vector3(s * -45.6f, Top + 0.02f, zc), 0.05f, 0.05f, Steel);
                b.Strut(head, new Vector3(s * -52.4f, 0.6f, zc), 0.06f, 0.06f, Steel);
                B(b, s, -53f, -51.8f, 0f, 0.6f, zc - 0.5f, zc + 0.5f, Concrete);
            }
            // 妻の水切り（正面）と軒の樋（屋根の先）。
            B(b, s, StandOuter, Tip, Bottom + 0.34f, Top, -2.025f, -1.985f, Aluminium);
            B(b, s, Tip - 0.25f, Tip, Bottom + 0.26f, Top, -2f, RoofBack, Aluminium, true);
            // 屋根の下の照明（遊ぶ面の奥だけ）。
            for (float z = 3.5f; z < RoofBack - 0.5f; z += 3f)
            {
                foreach (float x in new[] { -47.7f, -44.7f, -41.7f })
                {
                    B(b, s, x - 0.3f, x + 0.3f, Bottom + 0.28f, Bottom + 0.34f, z - 0.12f, z + 0.12f, Lamp, true);
                }
            }
        }

        // ---- 照明塔 ----

        // 先細りの鋼管の柱（継ぎ目の輪・台座・点検口・正面のはしご）、上のグレーチングの作業床、奥の灯具の枠と投光器。
        private static void Floodlight(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            float xc = s * MastX;
            m.Tube(Steel, new[]
            {
                new Vector3(xc, 0f, 0f), new Vector3(xc, 0.4f, 0f), new Vector3(xc, 8f, 0f), new Vector3(xc, 16f, 0f), new Vector3(xc, 23.85f, 0f),
            }, new[] { 0.3f, 0.3f, 0.28f, 0.25f, 0.22f }, 24, false);
            foreach ((float y, float r) in new[] { (8f, 0.293f), (16f, 0.265f) })
            {
                m.Tube(SteelGrey, new[] { new Vector3(xc, y - 0.07f, 0f), new Vector3(xc, y + 0.07f, 0f) }, new[] { r, r }, 24, true);
            }
            // 台座とボルト、点検口。
            B(b, s, -33f, -32.4f, 0f, 0.05f, -0.3f, 0.3f, Steel);
            foreach (float bx in new[] { -32.95f, -32.45f })
            {
                foreach (float bz in new[] { -0.25f, 0.25f })
                {
                    B(b, s, bx - 0.025f, bx + 0.025f, 0.05f, 0.09f, bz - 0.025f, bz + 0.025f, SteelGrey);
                }
            }
            B(b, s, -32.84f, -32.56f, 0.55f, 1.45f, -0.315f, -0.28f, SteelGrey);
            // 正面のはしご（2 本の縦の材・踏みざん・柱へのつなぎ）と、真ん中の安全の縦の綱。
            B(b, s, -32.95f, -32.91f, 1.6f, 23.95f, -0.5f, -0.46f, Steel);
            B(b, s, -32.49f, -32.45f, 1.6f, 23.95f, -0.5f, -0.46f, Steel);
            for (float y = 1.9f; y < 23.9f; y += 0.3f)
            {
                B(b, s, -32.91f, -32.49f, y, y + 0.025f, -0.49f, -0.465f, Steel);
            }
            for (float y = 2.4f; y < 23.9f; y += 2.4f)
            {
                B(b, s, -32.95f, -32.91f, y, y + 0.05f, -0.46f, -0.22f, Steel);
                B(b, s, -32.49f, -32.45f, y, y + 0.05f, -0.46f, -0.22f, Steel);
            }
            B(b, s, -32.715f, -32.685f, 1.6f, 23.95f, -0.53f, -0.5f, Yellow);
            // 柱の頭の受け。
            B(b, s, -33f, -32.4f, 23.85f, 24f, -0.32f, 0.32f, SteelGrey);
            // 作業床: 溝形鋼の縁・下の梁・グレーチング（上に格子の線）。奥（z が 2.4 より奥）へ灯具の枠の所まで続く。
            const float Back = 3.6f;
            B(b, s, -35.4f, -30.1f, 24.3f, 24.5f, -1.9f, Back - 0.1f, Grating, true);
            for (float z = -1.7f; z < Back - 0.1f; z += 0.3f)
            {
                B(b, s, -35.4f, -30.1f, 24.5f, 24.503f, z - 0.008f, z + 0.008f, SteelGrey);
            }
            B(b, s, -35.5f, -30f, 24f, 24.5f, -2f, -1.9f, SteelGrey, true);
            B(b, s, -35.5f, -35.4f, 24f, 24.5f, -1.9f, Back, SteelGrey, true);
            B(b, s, -30.1f, -30f, 24f, 24.5f, -1.9f, Back, SteelGrey, true);
            B(b, s, -35.5f, -30f, 24f, 24.5f, Back - 0.1f, Back, SteelGrey, true);
            foreach (float x in new[] { -34.4f, -33.3f, -32.2f, -31.1f })
            {
                B(b, s, x - 0.05f, x + 0.05f, 24f, 24.3f, -1.9f, Back - 0.1f, SteelGrey, true);
            }
            // 作業床の奥の幅木と手すり（黄色）。
            B(b, s, -35.5f, -30f, 24.5f, 24.65f, Back - 0.1f, Back, Yellow);
            foreach (float x in new[] { -35.45f, -32.75f, -30.05f })
            {
                B(b, s, x - 0.03f, x + 0.03f, 24.5f, 25.6f, Back - 0.08f, Back - 0.02f, Yellow);
            }
            B(b, s, -35.5f, -30f, 25.55f, 25.6f, Back - 0.08f, Back - 0.02f, Yellow);
            B(b, s, -35.5f, -30f, 25.05f, 25.09f, Back - 0.08f, Back - 0.02f, Yellow);
            // 灯具の枠（2 本の柱・腕木・斜めの材）。
            const float FrameZ0 = 2.95f;
            const float FrameZ1 = 3.1f;
            B(b, s, -35.25f, -35.1f, 24.5f, 28.95f, FrameZ0, FrameZ1, SteelGrey);
            B(b, s, -30.4f, -30.25f, 24.5f, 28.95f, FrameZ0, FrameZ1, SteelGrey);
            float[] arms = { 25.25f, 26.45f, 27.65f, 28.85f };
            foreach (float y in arms)
            {
                B(b, s, -35.3f, -30.2f, y, y + 0.1f, FrameZ0, FrameZ1, SteelGrey);
            }
            b.Strut(new Vector3(s * -35.17f, 24.55f, 3.02f), new Vector3(s * -32.75f, 25.25f, 3.02f), 0.06f, 0.06f, SteelGrey);
            b.Strut(new Vector3(s * -30.33f, 24.55f, 3.02f), new Vector3(s * -32.75f, 25.25f, 3.02f), 0.06f, 0.06f, SteelGrey);
            // 投光器（3 段 × 5 台。下の真ん中へ向けて傾けた箱と光る面、横の取り付けの板）。
            Quaternion tilt = Quaternion.Euler(-32f, 0f, 0f);
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 5; col++)
                {
                    var center = new Vector3(s * (-34.65f + col * 0.95f), arms[row] + 0.5f, 2.78f);
                    b.Add(center, new Vector3(0.84f, 0.62f, 0.26f), SteelGrey, tilt, true, true);
                    b.Add(center + tilt * new Vector3(0f, 0f, -0.135f), new Vector3(0.74f, 0.52f, 0.015f), Lamp, tilt, false, false);
                    foreach (float side in new[] { -0.45f, 0.45f })
                    {
                        b.Add(new Vector3(center.x + side, arms[row] + 0.3f, 2.95f), new Vector3(0.03f, 0.5f, 0.12f), SteelGrey);
                    }
                }
            }
        }

        // ---- 得点板 ----

        // 縁の枠と LED の面（大会の名前・種目・順位の表・中継の画面）、裏の扉と点検の通路、芝生から立つ 2 本の格子の支柱。
        private static void Scoreboard(TerrainSculpt.BoxBatch b, TerrainSculpt.BoxBatch steel)
        {
            const float X0 = -8f;
            const float X1 = 8f;
            const float Y0 = 28f;
            const float Y1 = 33f;
            const float Frame = 0.28f;
            // 箱（側面と上）と、正面の縁の枠、少し奥の LED の面。
            Box(b, X0, X1, Y0, Y1, -1.9f, 1.6f, SteelGrey, true);
            Box(b, X0, X1, Y1 - Frame, Y1, -2f, -1.9f, SteelGrey, true);
            Box(b, X0, X1, Y0, Y0 + Frame, -2f, -1.9f, SteelGrey, true);
            Box(b, X0, X0 + Frame, Y0 + Frame, Y1 - Frame, -2f, -1.9f, SteelGrey);
            Box(b, X1 - Frame, X1, Y0 + Frame, Y1 - Frame, -2f, -1.9f, SteelGrey);
            Box(b, X0 + Frame, X1 - Frame, Y0 + Frame, Y1 - Frame, -1.97f, -1.9f, LedDark);
            Box(b, X0, X1, Y1 - 0.03f, Y1, -2.01f, -1.9f, Aluminium);
            const float Face = -1.97f;
            var right = Vector3.right;
            var outward = Vector3.back;
            // 大会の名前（黄色）と区切りの線。
            DotText(b, LedAmber, new Vector3(-((13 * 6 - 1) * 0.075f) * 0.5f, 32.0f, Face), right, outward, 0.075f, "STORM STADIUM");
            Box(b, -7.5f, 7.5f, 31.86f, 31.9f, Face - 0.008f, Face, LedCyan);
            // 左: 順位の表は LED の面（ScoreboardPanel。試合中は各プレイヤーの順位と確定コイン、試合がないときは大会の記録の表）。
            // 右: 中継の画面（空・観客席・芝生・トラックとレーンの線・ハードルを越える選手）と LIVE の札。
            const float VX0 = 0.4f;
            const float VX1 = 7.45f;
            Box(b, VX0 - 0.03f, VX1 + 0.03f, 28.5f, 31.65f, Face - 0.003f, Face, LedWhite);
            Box(b, VX0, VX1, 30.75f, 31.62f, Face - 0.006f, Face, LedSky);
            Box(b, VX0, VX1, 30.15f, 30.75f, Face - 0.006f, Face, LedCrowd);
            Box(b, VX0, VX1, 29.75f, 30.15f, Face - 0.006f, Face, LedGrass);
            Box(b, VX0, VX1, 28.53f, 29.75f, Face - 0.006f, Face, LedTrack);
            var random = new System.Random(110);
            int[] crowd = { LedWhite, LedRed, LedCyan, LedAmber, LedSky };
            for (int i = 0; i < 140; i++)
            {
                float x = Range(random, VX0 + 0.06f, VX1 - 0.06f);
                float y = Range(random, 30.2f, 30.7f);
                Box(b, x - 0.035f, x + 0.035f, y - 0.035f, y + 0.035f, Face - 0.009f, Face - 0.006f, crowd[random.Next(crowd.Length)]);
            }
            foreach (float y in new[] { 29.42f, 29.06f, 28.7f })
            {
                Box(b, VX0, VX1, y - 0.012f, y + 0.012f, Face - 0.008f, Face - 0.006f, LedWhite);
            }
            foreach (float x in new[] { 1.9f, 4.3f, 6.7f })
            {
                Box(b, x - 0.28f, x + 0.28f, 29.5f, 29.56f, Face - 0.009f, Face - 0.006f, LedWhite);
                Box(b, x - 0.26f, x - 0.23f, 29.2f, 29.5f, Face - 0.009f, Face - 0.006f, LedWhite);
                Box(b, x + 0.23f, x + 0.26f, 29.2f, 29.5f, Face - 0.009f, Face - 0.006f, LedWhite);
            }
            // ハードルを越える選手の影（前の脚を伸ばし、後ろの脚を横にたたむ）。
            float rz = Face - 0.01f;
            b.Strut(new Vector3(4.18f, 29.66f, rz), new Vector3(4.42f, 30.0f, rz), 0.09f, 0.004f, LedDark);
            b.Add(new Vector3(4.5f, 30.1f, rz), new Vector3(0.12f, 0.12f, 0.004f), LedDark);
            b.Strut(new Vector3(4.22f, 29.68f, rz), new Vector3(4.78f, 29.7f, rz), 0.06f, 0.004f, LedDark);
            b.Strut(new Vector3(4.2f, 29.66f, rz), new Vector3(3.95f, 29.78f, rz), 0.06f, 0.004f, LedDark);
            b.Strut(new Vector3(3.95f, 29.78f, rz), new Vector3(3.78f, 29.62f, rz), 0.05f, 0.004f, LedDark);
            b.Strut(new Vector3(4.38f, 29.95f, rz), new Vector3(4.7f, 29.86f, rz), 0.04f, 0.004f, LedDark);
            b.Strut(new Vector3(4.34f, 29.94f, rz), new Vector3(4.08f, 30.05f, rz), 0.04f, 0.004f, LedDark);
            Box(b, VX0 + 0.12f, VX0 + 1.12f, 31.28f, 31.56f, Face - 0.012f, Face - 0.006f, LedRed);
            DotText(b, LedWhite, new Vector3(VX0 + 0.22f, 31.3f, Face - 0.012f), right, outward, 0.035f, "LIVE");

            // 裏の扉の枠（遊ぶ面の当たりの中）と、点検の通路・手すり（奥）。
            Box(b, X0 + 0.2f, X1 - 0.2f, Y0 + 0.2f, Y1 - 0.2f, 1.6f, 2.6f, SteelGrey, true);
            Box(steel, X0 + 0.4f, X1 - 0.4f, 27.9f, 28f, 2.6f, 3.6f, Grating, true);
            for (float x = X0 + 0.45f; x < X1 - 0.3f; x += 1.5f)
            {
                Box(steel, x - 0.03f, x + 0.03f, 28f, 29.1f, 3.52f, 3.58f, Yellow);
            }
            Box(steel, X0 + 0.4f, X1 - 0.4f, 29.05f, 29.1f, 3.52f, 3.58f, Yellow);
            Box(steel, X0 + 0.4f, X1 - 0.4f, 28.55f, 28.59f, 3.52f, 3.58f, Yellow);
            // 支柱（芝生の上の 2 本の格子の塔）・塔の頭から裏へ渡す梁・塔の間のトラス。
            foreach (float x in new[] { -6.5f, 6.5f })
            {
                LatticeTower(steel, x, 5f, 0.5f, 27.55f);
                Box(steel, x - 0.7f, x + 0.7f, 0f, 0.5f, 4.3f, 5.7f, Concrete);
                Box(steel, x - 0.2f, x + 0.2f, 27.55f, 28f, 2.45f, 5.4f, SteelGrey, true);
            }
            Box(steel, -6.15f, 6.15f, 27.6f, 27.9f, 4.85f, 5.15f, SteelGrey, true);
            Box(steel, -6.15f, 6.15f, 26.2f, 26.4f, 4.85f, 5.15f, SteelGrey, true);
            for (int i = 0; i < 8; i++)
            {
                float xa = -6.15f + i * (12.3f / 8f);
                float xb = xa + 12.3f / 8f;
                bool up = i % 2 == 0;
                steel.Strut(new Vector3(xa, up ? 26.4f : 27.6f, 5f), new Vector3(xb, up ? 27.6f : 26.4f, 5f), 0.07f, 0.07f, SteelGrey);
            }
        }

        // 得点板の左の LED の表（2026-12-14 のユーザーの要望: 電光掲示板に各プレイヤーの今の順位とバンクコインの今の数）。面は
        // Airerage/LedMatrix の板（LED 1 つ = 絵の 1 画素）で、試合中は StadiumScoreboardView が試合の状態から描き直す。試合がない
        // ときの大会の記録の表は絵に焼いて材質に入れておく（メニューの背景と、エディタの撮影でも見える）。前の焼き込みの表
        // （「110M HURDLES FINAL」と 4 行の国と記録）の場所に置く。
        private const float LedPanelLeft = -7.65f;
        private const float LedPanelBottom = 28.36f;
        private const float LedPitch = 0.039f;
        private const string LedAttractPath = "Assets/_Project/Textures/Procedural/StadiumScoreboardAttract.png";

        private static void ScoreboardPanel(StageDecor decor, Transform root)
        {
            Texture2D attract = WriteLedImage(LedAttractPath, StadiumScoreboardView.RenderAttract());
            Material material = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial("StadiumScoreboardLed", "Airerage/LedMatrix", m =>
            {
                m.SetTexture("_MainTex", attract);
                m.SetVector("_Grid", new Vector4(StadiumScoreboardView.Columns, StadiumScoreboardView.Rows, 0f, 0f));
                m.SetFloat("_Intensity", 2.4f);
                m.SetFloat("_DotSize", 0.78f);
            }, decor.Folder);
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(panel.GetComponent<Collider>());
            panel.name = "ScoreboardLedPanel";
            panel.transform.SetParent(root, false);
            float width = StadiumScoreboardView.Columns * LedPitch;
            float height = StadiumScoreboardView.Rows * LedPitch;
            panel.transform.position = new Vector3(LedPanelLeft + width * 0.5f, LedPanelBottom + height * 0.5f, -1.974f);
            panel.transform.localScale = new Vector3(width, height, 1f);
            var renderer = panel.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            panel.AddComponent<StadiumScoreboardView>().Configure(renderer);
        }

        // LED の色の絵を PNG に書いて取り込む（点で拾う・縮小しない・圧縮しない）。中身が同じなら書き直さない。
        private static Texture2D WriteLedImage(string path, Color32[] pixels)
        {
            var image = new Texture2D(StadiumScoreboardView.Columns, StadiumScoreboardView.Rows, TextureFormat.RGBA32, false);
            byte[] png;
            try
            {
                image.SetPixels32(pixels);
                image.Apply(false);
                png = image.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(image);
            }
            if (!System.IO.File.Exists(path) || !System.Linq.Enumerable.SequenceEqual(System.IO.File.ReadAllBytes(path), png))
            {
                System.IO.File.WriteAllBytes(path, png);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                throw new InvalidOperationException($"得点板の LED の絵を取り込めない: {path}");
            }
            if (importer.filterMode != FilterMode.Point || importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed
                || importer.npotScale != TextureImporterNPOTScale.None || importer.wrapMode != TextureWrapMode.Clamp || !importer.sRGBTexture)
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // 4 本の主材と水平材・斜めの材の格子の塔（0.8m 角）。
        private static void LatticeTower(TerrainSculpt.BoxBatch b, float x, float z, float y0, float y1)
        {
            const float H = 0.35f;
            foreach (float dx in new[] { -H, H })
            {
                foreach (float dz in new[] { -H, H })
                {
                    Box(b, x + dx - 0.045f, x + dx + 0.045f, y0, y1, z + dz - 0.045f, z + dz + 0.045f, Steel);
                }
            }
            const float Step = 2.25f;
            int levels = Mathf.FloorToInt((y1 - y0) / Step);
            for (int i = 0; i <= levels; i++)
            {
                float y = Mathf.Min(y0 + i * Step, y1 - 0.05f);
                Box(b, x - H, x + H, y, y + 0.05f, z - H - 0.02f, z - H + 0.02f, Steel);
                Box(b, x - H, x + H, y, y + 0.05f, z + H - 0.02f, z + H + 0.02f, Steel);
                Box(b, x - H - 0.02f, x - H + 0.02f, y, y + 0.05f, z - H, z + H, Steel);
                Box(b, x + H - 0.02f, x + H + 0.02f, y, y + 0.05f, z - H, z + H, Steel);
                if (i == levels)
                {
                    break;
                }
                float ya = y0 + i * Step;
                float yb = Mathf.Min(ya + Step, y1);
                bool flip = i % 2 == 0;
                b.Strut(new Vector3(x - H, flip ? ya : yb, z - H), new Vector3(x + H, flip ? yb : ya, z - H), 0.04f, 0.04f, Steel);
                b.Strut(new Vector3(x - H, flip ? yb : ya, z + H), new Vector3(x + H, flip ? ya : yb, z + H), 0.04f, 0.04f, Steel);
                b.Strut(new Vector3(x - H, flip ? ya : yb, z - H), new Vector3(x - H, flip ? yb : ya, z + H), 0.04f, 0.04f, Steel);
                b.Strut(new Vector3(x + H, flip ? yb : ya, z - H), new Vector3(x + H, flip ? ya : yb, z + H), 0.04f, 0.04f, Steel);
            }
        }

        // ---- 字 ----

        // 5×7 の LED の点の字は LedFont（試合中に描き直す得点板 StadiumScoreboardView と同じ字）。

        // 点の字を面に並べる（origin は 1 文字目の左下、right は読む向き、outward は面の外。点は面から少し出る）。
        private static void DotText(TerrainSculpt.BoxBatch b, int part, Vector3 origin, Vector3 right, Vector3 outward, float pitch, string text)
        {
            Quaternion rotation = Quaternion.LookRotation(-outward, Vector3.up);
            float dot = pitch * 0.78f;
            for (int i = 0; i < text.Length; i++)
            {
                if (!LedFont.TryGet(text[i], out string[] glyph))
                {
                    if (text[i] != ' ')
                    {
                        throw new ArgumentException($"点の字に '{text[i]}' がない");
                    }
                    continue;
                }
                for (int row = 0; row < 7; row++)
                {
                    for (int col = 0; col < 5; col++)
                    {
                        if (glyph[row][col] != '#')
                        {
                            continue;
                        }
                        Vector3 p = origin + right * ((i * 6 + col + 0.5f) * pitch) + Vector3.up * ((6 - row + 0.5f) * pitch) + outward * 0.006f;
                        b.Add(p, new Vector3(dot, dot, 0.012f), part, rotation, false, false);
                    }
                }
            }
        }

        // 太い線の字（表彰台の数字・ゲートの番号・区画の字）。高さ 1 の線の並びを height 倍して置く（左右の真ん中が origin.x、下が origin.y）。
        private static void Glyph(ForestMeshes m, int part, char glyph, Vector2 origin, float height, float zFront, float zBack)
        {
            const float W = 0.16f;
            var strokes = new List<List<Vector2>>();
            switch (glyph)
            {
                case '1':
                    strokes.Add(new List<Vector2> { new Vector2(0.05f, 0.08f), new Vector2(0.05f, 0.92f) });
                    strokes.Add(new List<Vector2> { new Vector2(0.05f, 0.92f), new Vector2(-0.2f, 0.74f) });
                    strokes.Add(new List<Vector2> { new Vector2(-0.2f, 0.08f), new Vector2(0.3f, 0.08f) });
                    break;
                case '2':
                {
                    var arc = Arc(new Vector2(0f, 0.68f), 0.22f, 165f, -30f);
                    arc.Add(new Vector2(-0.24f, 0.11f));
                    strokes.Add(arc);
                    strokes.Add(new List<Vector2> { new Vector2(-0.3f, 0.08f), new Vector2(0.3f, 0.08f) });
                    break;
                }
                case '3':
                    strokes.Add(Arc(new Vector2(0f, 0.705f), 0.195f, 155f, -90f));
                    strokes.Add(Arc(new Vector2(0f, 0.29f), 0.21f, 90f, -155f));
                    break;
                case 'W':
                    // 鋭い角は留め継ぎにせず、4 本の線を重ねる。
                    strokes.Add(new List<Vector2> { new Vector2(-0.36f, 0.92f), new Vector2(-0.19f, 0.05f) });
                    strokes.Add(new List<Vector2> { new Vector2(-0.2f, 0.05f), new Vector2(0f, 0.62f) });
                    strokes.Add(new List<Vector2> { new Vector2(0f, 0.62f), new Vector2(0.2f, 0.05f) });
                    strokes.Add(new List<Vector2> { new Vector2(0.19f, 0.05f), new Vector2(0.36f, 0.92f) });
                    break;
                case 'E':
                    strokes.Add(new List<Vector2> { new Vector2(-0.22f, 0.08f), new Vector2(-0.22f, 0.92f) });
                    strokes.Add(new List<Vector2> { new Vector2(-0.3f, 0.92f), new Vector2(0.26f, 0.92f) });
                    strokes.Add(new List<Vector2> { new Vector2(-0.3f, 0.5f), new Vector2(0.18f, 0.5f) });
                    strokes.Add(new List<Vector2> { new Vector2(-0.3f, 0.08f), new Vector2(0.26f, 0.08f) });
                    break;
                default:
                    throw new ArgumentException($"線の字に '{glyph}' がない");
            }
            foreach (List<Vector2> stroke in strokes)
            {
                Stroke(m, part, origin, height, stroke, W, zFront, zBack);
            }
        }

        // 円弧の点（中心・半径、from から to へ 15 度おき。度）。
        private static List<Vector2> Arc(Vector2 center, float radius, float from, float to)
        {
            var points = new List<Vector2>();
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) / 15f));
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.Deg2Rad * Mathf.Lerp(from, to, i / (float)steps);
                points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
            return points;
        }

        // 太さ width の折れ線（角は留め継ぎ）を、正面 zFront から zBack まで厚みのある板にする（正面・両側・両端）。
        private static void Stroke(ForestMeshes m, int part, Vector2 origin, float scale, IList<Vector2> points, float width, float zFront, float zBack)
        {
            int n = points.Count;
            var left = new Vector3[n];
            var right = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 p = origin + points[i] * scale;
                Vector2 din = (i > 0 ? points[i] - points[i - 1] : points[1] - points[0]).normalized;
                Vector2 dout = (i < n - 1 ? points[i + 1] - points[i] : din).normalized;
                Vector2 tangent = din + dout;
                tangent = tangent.sqrMagnitude < 1e-6f ? din : tangent.normalized;
                var normal = new Vector2(-tangent.y, tangent.x);
                float k = Vector2.Dot(normal, new Vector2(-din.y, din.x));
                float half = width * scale * 0.5f / Mathf.Max(0.5f, k);
                left[i] = new Vector3(p.x + normal.x * half, p.y + normal.y * half, zFront);
                right[i] = new Vector3(p.x - normal.x * half, p.y - normal.y * half, zFront);
            }
            var depth = new Vector3(0f, 0f, zBack - zFront);
            for (int i = 0; i + 1 < n; i++)
            {
                m.Face(part, new[] { left[i], left[i + 1], right[i + 1], right[i] }, Vector3.back);
                Vector3 side = left[i] + left[i + 1] - right[i] - right[i + 1];
                side.z = 0f;
                m.Face(part, new[] { left[i], left[i + 1], left[i + 1] + depth, left[i] + depth }, side);
                m.Face(part, new[] { right[i], right[i + 1], right[i + 1] + depth, right[i] + depth }, -side);
            }
            Vector3 startOut = (left[0] + right[0] - left[1] - right[1]);
            startOut.z = 0f;
            m.Face(part, new[] { left[0], right[0], right[0] + depth, left[0] + depth }, startOut);
            Vector3 endOut = (left[n - 1] + right[n - 1] - left[n - 2] - right[n - 2]);
            endOut.z = 0f;
            m.Face(part, new[] { left[n - 1], right[n - 1], right[n - 1] + depth, left[n - 1] + depth }, endOut);
        }

        // ---- 箱の手伝い ----

        // 西の座標の箱（x は s で鏡に映す。範囲の向きは問わない）。
        private static void B(TerrainSculpt.BoxBatch b, float s, float xa, float xb, float y0, float y1, float z0, float z1, int part,
            bool under = false)
        {
            Box(b, Mathf.Min(s * xa, s * xb), Mathf.Max(s * xa, s * xb), y0, y1, z0, z1, part, under);
        }

        // 世界の座標の箱（範囲の向きは問わない）。
        private static void Box(TerrainSculpt.BoxBatch b, float x0, float x1, float y0, float y1, float z0, float z1, int part, bool under = false)
        {
            float xa = Mathf.Min(x0, x1);
            float xb = Mathf.Max(x0, x1);
            float ya = Mathf.Min(y0, y1);
            float yb = Mathf.Max(y0, y1);
            float za = Mathf.Min(z0, z1);
            float zb = Mathf.Max(z0, z1);
            b.Add(new Vector3((xa + xb) * 0.5f, (ya + yb) * 0.5f, (za + zb) * 0.5f), new Vector3(xb - xa, yb - ya, zb - za), part, 0f, under);
        }

        private static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }

        // ---- 材質（光るもののほかは Airerage/TerrainRock。写真の絵は世界の位置から投影する） ----

        private static Material[] Parts(StageDecor decor)
        {
            var parts = new Material[PartCount];
            // トラックの表層（赤茶の樹脂のゴムの粒）・白線・アスファルト・砕石・路床の土と粘土。
            parts[TrackRed] = Surface(decor, "StadiumTrackSurface", new Color(0.66f, 0.27f, 0.2f), new Color(0.52f, 0.2f, 0.15f),
                new Color(0.7f, 0.3f, 0.22f), TerrainSculpt.Photos.Concrete, 0.25f, 0.45f, 0.08f);
            parts[Line] = Surface(decor, "StadiumLinePaint", new Color(0.93f, 0.93f, 0.92f), new Color(0.82f, 0.82f, 0.8f),
                new Color(0.96f, 0.96f, 0.95f), TerrainSculpt.Photos.Concrete, 0.3f, 0.15f, 0.1f);
            parts[Asphalt] = Surface(decor, "StadiumAsphalt", new Color(0.15f, 0.15f, 0.16f), new Color(0.1f, 0.1f, 0.11f),
                new Color(0.18f, 0.18f, 0.19f), TerrainSculpt.Photos.Concrete, 0.4f, 0.6f, 0.05f);
            parts[Aggregate] = Surface(decor, "StadiumAggregate", new Color(0.52f, 0.5f, 0.47f), new Color(0.36f, 0.35f, 0.33f),
                new Color(0.56f, 0.54f, 0.5f), TerrainSculpt.Photos.RiverPebbles, 0.35f, 0.8f, 0.05f);
            parts[Soil] = Surface(decor, "StadiumSubgrade", new Color(0.4f, 0.29f, 0.2f), new Color(0.28f, 0.2f, 0.14f),
                new Color(0.44f, 0.32f, 0.22f), TerrainSculpt.Photos.Soil, 0.6f, 0.6f, 0.03f);
            parts[Clay] = Surface(decor, "StadiumClay", new Color(0.55f, 0.38f, 0.24f), new Color(0.42f, 0.28f, 0.17f),
                new Color(0.58f, 0.41f, 0.26f), TerrainSculpt.Photos.Rock, 0.8f, 0.4f, 0.03f);
            // 打放しコンクリートと、目地・P コンの暗い所。
            parts[Concrete] = Surface(decor, "StadiumConcrete", new Color(0.64f, 0.64f, 0.63f), new Color(0.5f, 0.5f, 0.5f),
                new Color(0.68f, 0.68f, 0.67f), TerrainSculpt.Photos.Concrete, 1f, 0.45f, 0.05f);
            parts[ConcreteDark] = Surface(decor, "StadiumConcreteJoint", new Color(0.3f, 0.3f, 0.3f), new Color(0.22f, 0.22f, 0.22f),
                new Color(0.32f, 0.32f, 0.32f), TerrainSculpt.Photos.Concrete, 1f, 0.3f, 0.05f);
            // 鋼（亜鉛めっき・塗装の灰色）、白と黒の塗装、順位の色（金・銀・銅）。
            parts[Steel] = Surface(decor, "StadiumGalvanized", new Color(0.6f, 0.62f, 0.64f), new Color(0.46f, 0.48f, 0.5f),
                new Color(0.66f, 0.68f, 0.7f), TerrainSculpt.Photos.MetalPlate, 0.5f, 0.25f, 0.4f);
            parts[SteelGrey] = Surface(decor, "StadiumSteelPaint", new Color(0.34f, 0.36f, 0.4f), new Color(0.25f, 0.27f, 0.3f),
                new Color(0.38f, 0.4f, 0.44f), TerrainSculpt.Photos.RustyPaintedMetal, 0.5f, 0.12f, 0.35f);
            parts[White] = Surface(decor, "StadiumPaintWhite", new Color(0.92f, 0.93f, 0.93f), new Color(0.8f, 0.81f, 0.81f),
                new Color(0.95f, 0.96f, 0.96f), TerrainSculpt.Photos.Concrete, 1f, 0.06f, 0.35f);
            parts[Black] = Surface(decor, "StadiumPaintBlack", new Color(0.07f, 0.07f, 0.08f), new Color(0.05f, 0.05f, 0.06f),
                new Color(0.09f, 0.09f, 0.1f), TerrainSculpt.Photos.MetalPlate, 0.6f, 0.15f, 0.35f);
            parts[Gold] = Metal(decor, "StadiumGold", new Color(0.86f, 0.66f, 0.2f));
            parts[Silver] = Metal(decor, "StadiumSilver", new Color(0.74f, 0.76f, 0.8f));
            parts[Bronze] = Metal(decor, "StadiumBronze", new Color(0.66f, 0.38f, 0.2f));
            // 表彰台の敷物（青）・アルミ・座席（青・水色）・黄色の塗装・グレーチング。
            parts[Carpet] = Surface(decor, "StadiumCarpet", new Color(0.12f, 0.24f, 0.56f), new Color(0.08f, 0.17f, 0.42f),
                new Color(0.14f, 0.27f, 0.6f), TerrainSculpt.Photos.Concrete, 0.3f, 0.35f, 0.02f);
            parts[Aluminium] = Surface(decor, "StadiumAluminium", new Color(0.78f, 0.8f, 0.82f), new Color(0.64f, 0.66f, 0.68f),
                new Color(0.84f, 0.86f, 0.88f), TerrainSculpt.Photos.MetalPlate, 0.5f, 0.12f, 0.6f);
            parts[SeatBlue] = Surface(decor, "StadiumSeatBlue", new Color(0.12f, 0.28f, 0.68f), new Color(0.08f, 0.2f, 0.52f),
                new Color(0.16f, 0.33f, 0.74f), TerrainSculpt.Photos.Concrete, 1f, 0.05f, 0.5f);
            parts[SeatSky] = Surface(decor, "StadiumSeatSky", new Color(0.3f, 0.56f, 0.86f), new Color(0.22f, 0.44f, 0.7f),
                new Color(0.34f, 0.6f, 0.9f), TerrainSculpt.Photos.Concrete, 1f, 0.05f, 0.5f);
            parts[Yellow] = Surface(decor, "StadiumSafetyYellow", new Color(0.95f, 0.75f, 0.1f), new Color(0.78f, 0.58f, 0.07f),
                new Color(0.98f, 0.8f, 0.18f), TerrainSculpt.Photos.RustyPaintedMetal, 0.6f, 0.1f, 0.3f);
            parts[Grating] = Surface(decor, "StadiumGrating", new Color(0.3f, 0.32f, 0.34f), new Color(0.2f, 0.21f, 0.23f),
                new Color(0.36f, 0.38f, 0.4f), TerrainSculpt.Photos.MetalPlate, 0.25f, 0.7f, 0.35f);
            // LED の消えた面（黒）。
            parts[LedDark] = Surface(decor, "StadiumLedFace", new Color(0.035f, 0.04f, 0.05f), new Color(0.025f, 0.03f, 0.04f),
                new Color(0.045f, 0.05f, 0.06f), TerrainSculpt.Photos.MetalPlate, 0.2f, 0.2f, 0.6f);
            // 光るもの（投光器・屋根の下の照明・LED の色）。
            parts[Lamp] = Emissive("StadiumLamp", new Color(1f, 0.97f, 0.88f), 2.2f, decor.Folder);
            parts[FireRed] = Surface(decor, "StadiumFireRed", new Color(0.78f, 0.1f, 0.08f), new Color(0.6f, 0.07f, 0.06f),
                new Color(0.84f, 0.14f, 0.1f), TerrainSculpt.Photos.RustyPaintedMetal, 0.5f, 0.1f, 0.4f);
            parts[HurdleMark] = Surface(decor, "StadiumMarkBlue", new Color(0.1f, 0.35f, 0.85f), new Color(0.08f, 0.26f, 0.66f),
                new Color(0.14f, 0.4f, 0.9f), TerrainSculpt.Photos.Concrete, 0.3f, 0.1f, 0.1f);
            parts[Rubber] = Surface(decor, "StadiumRubber", new Color(0.06f, 0.06f, 0.065f), new Color(0.04f, 0.04f, 0.045f),
                new Color(0.08f, 0.08f, 0.085f), TerrainSculpt.Photos.Concrete, 2f, 0.25f, 0.1f);
            parts[RoofDeck] = Surface(decor, "StadiumRoofDeck", new Color(0.42f, 0.45f, 0.5f), new Color(0.3f, 0.33f, 0.37f),
                new Color(0.5f, 0.53f, 0.58f), TerrainSculpt.Photos.MetalPlate, 0.4f, 0.3f, 0.45f);
            parts[LedAmber] = Emissive("StadiumLedAmber", new Color(1f, 0.62f, 0.12f), 1.6f, decor.Folder);
            parts[LedWhite] = Emissive("StadiumLedWhite", new Color(1f, 1f, 0.97f), 1.3f, decor.Folder);
            parts[LedCyan] = Emissive("StadiumLedCyan", new Color(0.2f, 0.8f, 1f), 1.5f, decor.Folder);
            parts[LedGold] = Emissive("StadiumLedGold", new Color(1f, 0.8f, 0.22f), 1.6f, decor.Folder);
            parts[LedSilver] = Emissive("StadiumLedSilver", new Color(0.82f, 0.86f, 0.95f), 1.3f, decor.Folder);
            parts[LedBronze] = Emissive("StadiumLedBronze", new Color(0.92f, 0.5f, 0.25f), 1.5f, decor.Folder);
            parts[LedSky] = Emissive("StadiumLedSky", new Color(0.35f, 0.6f, 1f), 0.85f, decor.Folder);
            parts[LedGrass] = Emissive("StadiumLedGrass", new Color(0.15f, 0.72f, 0.25f), 0.85f, decor.Folder);
            parts[LedTrack] = Emissive("StadiumLedTrack", new Color(0.85f, 0.3f, 0.18f), 0.85f, decor.Folder);
            parts[LedRed] = Emissive("StadiumLedRed", new Color(1f, 0.15f, 0.1f), 1.6f, decor.Folder);
            parts[LedCrowd] = Emissive("StadiumLedCrowd", new Color(0.55f, 0.42f, 0.4f), 0.7f, decor.Folder);
            parts[LedBlueDim] = Emissive("StadiumLedBlueDim", new Color(0.08f, 0.2f, 0.55f), 0.8f, decor.Folder);
            parts[SignBlue] = Surface(decor, "StadiumSignBlue", new Color(0.1f, 0.22f, 0.52f), new Color(0.07f, 0.16f, 0.4f),
                new Color(0.12f, 0.25f, 0.56f), TerrainSculpt.Photos.Concrete, 1f, 0.08f, 0.3f);
            return parts;
        }

        // 順位の色の金属（つやのある塗装）。
        private static Material Metal(StageDecor decor, string name, Color color)
        {
            return Surface(decor, name, color, color * 0.72f, Color.Lerp(color, Color.white, 0.15f), TerrainSculpt.Photos.MetalPlate, 0.5f, 0.12f, 0.85f);
        }

        private static Material Surface(StageDecor decor, string name, Color color, Color dark, Color top, string photo, float scale, float strength,
            float gloss)
        {
            return TerrainSculpt.RockMaterial(decor, name, m =>
            {
                m.SetColor("_RockColor", color);
                m.SetColor("_RockDark", dark);
                m.SetColor("_TopColor", top);
                m.SetFloat("_TopSlope", 0.6f);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 1f);
                m.SetFloat("_Strata", 0f);
                m.SetFloat("_NoiseScale", 0.4f);
                m.SetColor("_GlowColor", Color.black);
                m.SetFloat("_GlowHeight", -1000f);
                m.SetFloat("_GlowFade", 1f);
                m.SetFloat("_Cracks", 0f);
                m.SetFloat("_Ambient", 1f);
                TerrainSculpt.ApplyPhotos(m, photo, photo, scale, strength, strength);
                m.SetFloat("_PhotoColor", 0f);
                m.SetFloat("_DirectLight", 1f);
                m.SetFloat("_PointLights", 0f);
                m.SetFloat("_Gloss", gloss);
                m.SetFloat("_WetHeight", -10000f);
                m.SetColor("_WetTint", Color.white);
                m.SetVector("_DepthShade", new Vector4(0f, 1f, 0f, 0f));
            });
        }

        private static Material Emissive(string name, Color color, float intensity, string folder)
        {
            return SandboxWireSceneBuilder.LoadOrCreateShaderMaterial(name, "Airerage/Emissive", m =>
            {
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Intensity", intensity);
            }, folder);
        }
    }
}
