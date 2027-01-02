using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 恐怖の館（MANOR）の足場と小物の模型（2026-12-09。古いステージの足場と小物を秋の森とからくり屋敷の質感に上げる第 9 弾。
    /// docs/16 6.29 に調べたことと出典）。地形の箱の見た目は外し（当たりとオレンジの縁は残る）、実物の作りから作る:
    /// - 墓場の丘: 芝の根の層（上の面と正面の縁の垂れた草）、腐植の黒い土、下の岩。納骨堂の床は敷石、縦穴（洞窟への口）の壁は切石。
    ///   丘の下（洞窟の床と崖）は土と岩。
    /// - 墓: 箱形の墓（チェスト・トゥーム。台石・角の付け柱・端の面の彫りの枠と碑文の溝・上の平石〈レッジャー〉）を端から見る。
    ///   頭の側（遊ぶ面の奥）に墓石（丸い頭と、ゴシックの尖頭）。地衣類のしみ。
    /// - 納骨堂: 神殿の正面の形（両側の壁の端の付け柱〈台・溝彫りの柱身・柱頭〉と、上の梁〈アーキトレーブ・フリーズの碑文の板・歯飾り・
    ///   コーニス〉）。奥の部屋は切石の壁と半円のアーチの入口に鋳鉄の格子の扉、上にペディメントと十字。床の真ん中の縦穴から洞窟へ。
    /// - 枯れ木: 奥の幹（根の張り出し・上へ伸びる枝）から、手前へ 3 本の太い枝が同じ高さに張り出す（手前の 1 本にオレンジの縁）。
    /// - 館の前のテラス: 苔むした切石の擁壁と、丸い縁の笠石、角の隅石（長短を交互）、下の台の帯、さらに下は岩。上は敷石。
    /// - バルコニーと屋根: 石の床版の縁の繰形、屋根はコーニス（波形の繰形・張り出し〈コロナ〉・持送り〈モディリオン〉）と鉛葺きの継ぎ目。
    /// - 鐘楼: 黒ずんだレンガに石の隅石と帯、紫に光る時計（文字盤の目盛りと針）、尖頭アーチの鐘の開口と鎧戸（ルーバー〈アバソン〉）と
    ///   奥の鐘、上の笠のコーニスと持送り。
    /// - 煙突: レンガの持ち出し（コーベル）の段と笠石、奥に素焼きの煙突の筒とモルタルの盛り（フラウンチング）。
    /// - 農園: 畑の前の踏み固めた道（わだち）と草の縁、正面は土の層（根の層・黒い表土・赤茶の下層土・岩）と石。
    /// - カカシ: 荒く削った角材の十字（腕の当たりの上に麻縄で縛った横木）。服と頭は ManorStage.Scarecrow（十字を外して持ち上げる）。
    /// - 納屋: 赤い縦板張りに押縁（バテン）、ギャンブレル屋根（下が急、上が緩い 2 段の勾配）、干し草の扉と上の張り出し（ヘイフード）と
    ///   滑車、下の引き戸の X の筋交い、屋根の上の換気塔（キューポラ）と風見。当たりの板は干し草の扉の前の荷下ろしの床（板と根太）。
    /// - 空の牢屋: 切石の床と天井の版を鉄のアングルと鋲で締め、奥に鉄格子の窓の壁と手かせ、わらと骨。屋根の奥の角から空へ鎖。
    /// 模型は遊ぶ面の当たり（x・y）の外に出さない（正面は z −2.0 付近、上の面は当たりの上の面）。遊ぶ面の奥（z が 2.4 より奥）は背景として
    /// 当たりの外へ出てよい。雑音は場所から決まる（decor.Random を使わない。ほかの飾りの並びを変えない）。
    /// </summary>
    internal static class ManorDecor
    {
        private const string Stage = "VampireManor";

        // 部分（材質）の番号。どの網も同じ並びの材質を持つ（使わない部分は空）。
        private const int Turf = 0;
        private const int Soil = 1;
        private const int Clay = 2;
        private const int Rock = 3;
        private const int Ashlar = 4;
        private const int Dressing = 5;
        private const int Lichen = 6;
        private const int Brick = 7;
        private const int Lead = 8;
        private const int Slate = 9;
        private const int Planks = 10;
        private const int BarnRed = 11;
        private const int Trim = 12;
        private const int Iron = 13;
        private const int Bark = 14;
        private const int Brass = 15;
        private const int Hay = 16;
        private const int Void = 17;
        private const int Glow = 18;
        private const int Mahogany = 19;
        private const int Velvet = 20;
        private const int Rope = 21;
        private const int Mortar = 22;
        private const int Bone = 23;
        private const int Terracotta = 24;
        private const int Bronze = 25;
        private const int Rim = 26;
        private const int PartCount = 27;

        // 納骨堂の柱（両側の壁）と梁、奥の部屋の奥行き。
        private const float CryptBack = 6.8f;

        // 牢屋の真ん中の x。
        private static readonly float[] PrisonCenters = { -40f, 40f };

        public static void Dress(StageDecor decor)
        {
            HideTerrain(decor);
            var root = new GameObject("ManorModels").transform;
            root.SetParent(decor.Root, false);
            Material[] parts = Parts(decor);

            var ground = new ForestMeshes(PartCount);
            var masonry = new TerrainSculpt.BoxBatch(PartCount);
            var round = new ForestMeshes(PartCount);
            var barn = new TerrainSculpt.BoxBatch(PartCount);
            var barnFaces = new ForestMeshes(PartCount);
            var chains = new ForestMeshes(PartCount);

            GraveHill(ground);
            Tomb(masonry, round, -44.5f, -43.5f, 1.6f, false, 3);
            Tomb(masonry, round, -39f, -38f, 2f, true, 7);
            Crypt(masonry, round);
            DeadTree(round);
            Terrace(ground, masonry);
            Balcony(ground);
            Roofs(ground, masonry);
            BellTower(masonry, round);
            Chimney(masonry, round);
            Farm(ground);
            ScarecrowFrames(masonry, round);
            Barn(barn, barnFaces);
            foreach (float cx in PrisonCenters)
            {
                Prison(masonry, round, chains, cx);
            }

            ground.Place(Stage, "ManorGround", root, parts);
            Place(masonry, decor, root, "ManorMasonry", parts);
            round.Place(Stage, "ManorRoundParts", root, parts);
            Place(barn, decor, root, "ManorBarn", parts);
            barnFaces.Place(Stage, "ManorBarnFaces", root, parts);
            chains.Place(Stage, "ManorChains", root, parts);
        }

        // 地形の箱の見た目を外す（当たりとオレンジの縁は残る）。模型の印として、名前 + "Model" の空の物体を置く（StageDressing は
        // ブロックを作らない。ほかの作り直したステージと同じ決まり）。
        private static void HideTerrain(StageDecor decor)
        {
            GameObject terrain = GameObject.Find("Terrain");
            if (terrain == null)
            {
                throw new InvalidOperationException("恐怖の館の地形（Terrain）が見つからない");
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

        // ---- 墓場の丘 ----

        // 丘の皮（縦穴の左右）と、丘の下（洞窟の床と崖）。納骨堂の床（x −33.4〜−28.6）は敷石。
        private static void GraveHill(ForestMeshes m)
        {
            Crust(m, -48f, -31.8f, true);
            Crust(m, -30.2f, -24f, false);
            // 丘の下: 洞窟の床（踏み固めた土）と、正面の崖（上は土、下は岩）、両端の岩の面。
            Top(m, -48f, -24f, -2f, 2f, -5.4f, (x, z) => -0.04f * TerrainSculpt.Fbm(x * 0.9f, z * 0.9f, 41, 3), (x, z) => Soil);
            Front(m, -48f, -24f, -30f, -5.4f, 60, 56, (x, y) => -2f + 0.18f * TerrainSculpt.Ridged(x * 0.35f, y * 0.35f, 43, 4) * Mathf.Clamp01((-5.4f - y) * 4f),
                (x, y) => y > -6.2f + 0.3f * TerrainSculpt.Noise(x * 0.6f, 0f, 44) ? Soil : Rock);
            Side(m, -48f, -30f, -5.4f, -2f, 2f, false, Rock);
            Side(m, -24f, -30f, -5.4f, -2f, 2f, true, Rock);
        }

        // 丘の皮 1 枚（y −1.6〜0）。上の面は芝（納骨堂の床の所は敷石）、正面は芝の根の層・黒い土・下の岩、下の面（洞窟の天井）は岩。
        // 縦穴の側の端は切石の壁（westPiece なら右の端、そうでなければ左の端）。
        private static void Crust(ForestMeshes m, float x0, float x1, bool westPiece)
        {
            const float floorWest = -33.4f;
            const float floorEast = -28.6f;
            float turf0 = westPiece ? x0 : floorEast;
            float turf1 = westPiece ? floorWest : x1;
            float flag0 = westPiece ? floorWest : x0;
            float flag1 = westPiece ? x1 : floorEast;
            Top(m, turf0, turf1, -2f, 2f, 0f, (x, z) => -0.035f * TerrainSculpt.Fbm(x * 1.3f, z * 1.3f, 11, 3), (x, z) => Turf);
            Top(m, flag0, flag1, -2f, 2f, 0f, (x, z) => 0f, (x, z) => Ashlar);
            // 正面: 芝の根の層（上の 0.2m）、黒い腐植の土、下の 0.3m は岩。敷石の床の所は、切石の踏み段。
            Front(m, turf0, turf1, -1.6f, 0f, Mathf.CeilToInt((turf1 - turf0) / 0.3f), 8,
                (x, y) => -2f + (y > -0.04f ? 0f : 0.1f * TerrainSculpt.Fbm(x * 1.1f, y * 2.2f, 12, 3)),
                (x, y) => y > -0.22f ? Turf : y < -1.3f + 0.15f * TerrainSculpt.Noise(x * 0.8f, 0f, 13) ? Rock : Soil);
            Front(m, flag0, flag1, -1.6f, 0f, 1, 1, (x, y) => -2f, (x, y) => Dressing);
            // 下の面（洞窟の天井。上へだけ凹む）。
            Bottom(m, x0, x1, -2f, 2f, -1.6f, (x, z) => 0.12f * TerrainSculpt.Fbm(x * 0.8f, z * 0.8f, 14, 3), Rock);
            // 端: 縦穴の側は切石、外の側は土と岩。
            float shaftSide = westPiece ? x1 : x0;
            float outerSide = westPiece ? x0 : x1;
            Side(m, shaftSide, -1.6f, 0f, -2f, 2f, westPiece, Ashlar);
            Side(m, outerSide, -1.6f, 0f, -2f, 2f, !westPiece, Soil);
            // 正面の縁から垂れる草（芝の所だけ。当たりの中: 下へ 0.25m まで）。
            Grass(m, turf0, turf1, 0f, 15);
        }

        // 縁から垂れる草の葉（y top の正面の縁から下へ）。
        private static void Grass(ForestMeshes m, float x0, float x1, float top, int seed)
        {
            int count = Mathf.FloorToInt((x1 - x0) / 0.16f);
            for (int i = 0; i < count; i++)
            {
                float x = x0 + 0.08f + i * 0.16f + (Rand(seed, i) - 0.5f) * 0.1f;
                float length = 0.12f + 0.16f * Rand(seed + 1, i);
                float lean = (Rand(seed + 2, i) - 0.5f) * 0.12f;
                var path = new List<Vector3>
                {
                    new Vector3(x, top - 0.01f, -1.97f), new Vector3(x + lean * 0.5f, top - length * 0.45f, -2.04f),
                    new Vector3(x + lean, top - length, -2.03f),
                };
                m.Tube(Turf, path, new[] { 0.018f, 0.014f, 0.006f }, 3, false);
            }
        }

        // ---- 墓（チェスト・トゥームを端から見る）と、頭の側の墓石 ----

        private static void Tomb(TerrainSculpt.BoxBatch b, ForestMeshes m, float x0, float x1, float top, bool gothic, int seed)
        {
            float cx = (x0 + x1) * 0.5f;
            // 台石、胴、角の付け柱、上の平石（レッジャー）と下の帯。
            Box(b, x0, x1, 0f, 0.2f, -2f, 2f, Dressing);
            Box(b, x0 + 0.08f, x1 - 0.08f, 0.2f, top - 0.22f, -1.92f, 1.92f, Dressing);
            foreach (float px in new[] { x0 + 0.05f, x1 - 0.19f })
            {
                foreach (float pz in new[] { -1.95f, 1.81f })
                {
                    Box(b, px, px + 0.14f, 0.2f, top - 0.22f, pz, pz + 0.14f, Dressing);
                }
            }
            Box(b, x0 + 0.04f, x1 - 0.04f, top - 0.22f, top - 0.14f, -1.96f, 1.96f, Dressing);
            Box(b, x0, x1, top - 0.14f, top, -2f, 2f, Dressing);
            // 端の面の彫り: 少し出た枠の中に、四角か尖頭の窪み（暗い）と、碑文の溝 3 本。
            float panelBottom = 0.38f;
            float panelTop = top - 0.36f;
            Box(b, cx - 0.31f, cx + 0.31f, panelBottom, panelTop, -1.95f, -1.92f, Ashlar);
            if (gothic)
            {
                var arch = new List<Vector3> { new Vector3(cx, (panelBottom + panelTop) * 0.5f, -1.952f) };
                const float halfW = 0.22f;
                float spring = panelTop - 0.38f;
                arch.Add(new Vector3(cx - halfW, panelBottom + 0.1f, -1.952f));
                arch.Add(new Vector3(cx + halfW, panelBottom + 0.1f, -1.952f));
                for (int i = 0; i <= 6; i++)
                {
                    float t = i / 6f;
                    // 右の弧（左の起点を中心にした半径 2 × halfW の円）から頂へ、続けて左の弧。
                    float ax = Mathf.Lerp(halfW, 0f, t);
                    float ay = Mathf.Sqrt(Mathf.Max(0f, 4f * halfW * halfW - (ax + halfW) * (ax + halfW)));
                    arch.Add(new Vector3(cx + ax, spring + ay, -1.952f));
                }
                for (int i = 1; i <= 6; i++)
                {
                    float t = i / 6f;
                    float ax = Mathf.Lerp(0f, -halfW, t);
                    float ay = Mathf.Sqrt(Mathf.Max(0f, 4f * halfW * halfW - (ax - halfW) * (ax - halfW)));
                    arch.Add(new Vector3(cx + ax, spring + ay, -1.952f));
                }
                arch.Add(new Vector3(cx - halfW, spring, -1.952f));
                arch.Add(arch[1]);
                m.Face(Void, arch, Vector3.back);
                // 四つ葉の飾り（尖頭の中の上）。
                for (int k = 0; k < 4; k++)
                {
                    float a = k * Mathf.PI * 0.5f;
                    Disc(m, Dressing, new Vector3(cx + Mathf.Cos(a) * 0.07f, spring + 0.1f + Mathf.Sin(a) * 0.07f, -1.956f), 0.055f, 10);
                }
            }
            else
            {
                Box(b, cx - 0.22f, cx + 0.22f, panelBottom + 0.1f, panelTop - 0.1f, -1.955f, -1.95f, Void);
                // 楕円の飾り板（カルトゥーシュ）と、碑文の溝。
                Disc(m, Dressing, new Vector3(cx, panelTop - 0.32f, -1.958f), 0.16f, 16, 0.75f);
                for (int i = 0; i < 3; i++)
                {
                    Box(b, cx - 0.16f + i * 0.02f, cx + 0.16f - i * 0.02f, panelBottom + 0.2f + i * 0.12f, panelBottom + 0.23f + i * 0.12f, -1.962f, -1.955f, Dressing);
                }
            }
            // 地衣類のしみ（正面の平石と台石、上の面）。
            for (int i = 0; i < 4; i++)
            {
                float px = Mathf.Lerp(x0 + 0.15f, x1 - 0.15f, Rand(seed, i));
                bool onTop = i % 2 == 0;
                if (onTop)
                {
                    Splotch(m, new Vector3(px, top + 0.004f, Mathf.Lerp(-1.6f, 1.6f, Rand(seed + 1, i))), Vector3.up, 0.12f + 0.1f * Rand(seed + 2, i), seed * 17 + i);
                }
                else
                {
                    float py = i == 1 ? top - 0.07f : 0.1f;
                    Splotch(m, new Vector3(px, py, -2.004f), Vector3.back, 0.06f, seed * 17 + i);
                }
            }
            // 頭の側の墓石（遊ぶ面の奥）。丸い頭か尖頭。
            var outline = new List<Vector2>();
            float w = gothic ? 0.42f : 0.46f;
            float h = gothic ? 3.3f : 2.7f;
            outline.Add(new Vector2(cx - w, 0f));
            outline.Add(new Vector2(cx + w, 0f));
            if (gothic)
            {
                float spring = h - w * 1.73f;
                for (int i = 0; i <= 6; i++)
                {
                    float ax = Mathf.Lerp(w, 0f, i / 6f);
                    float ay = Mathf.Sqrt(Mathf.Max(0f, 4f * w * w - (ax + w) * (ax + w)));
                    outline.Add(new Vector2(cx + ax, spring + ay));
                }
                for (int i = 1; i <= 6; i++)
                {
                    float ax = Mathf.Lerp(0f, -w, i / 6f);
                    float ay = Mathf.Sqrt(Mathf.Max(0f, 4f * w * w - (ax - w) * (ax - w)));
                    outline.Add(new Vector2(cx + ax, spring + ay));
                }
            }
            else
            {
                float spring = h - w;
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.Lerp(0f, Mathf.PI, i / 10f);
                    outline.Add(new Vector2(cx + Mathf.Cos(a) * w, spring + Mathf.Sin(a) * w));
                }
            }
            Plate(m, Dressing, outline, 2.45f, 2.62f);
        }

        // 地衣類のしみ（平たい不規則な円。normal の向きの面に貼る）。
        private static void Splotch(ForestMeshes m, Vector3 center, Vector3 normal, float radius, int seed)
        {
            Vector3 u = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.right;
            Vector3 v = Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up;
            var loop = new List<Vector3> { center };
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f;
                float r = radius * (0.55f + 0.45f * Rand(seed, i));
                loop.Add(center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r);
            }
            loop.Add(loop[1]);
            m.Face(Lichen, loop, normal);
        }

        // ---- 納骨堂 ----

        private static void Crypt(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            // 両側の壁（端は付け柱: 台・溝彫りの柱身・玉縁・柱頭）。奥の部屋の側の壁まで続く。
            foreach ((float a, float c) in new[] { (-34f, -33.4f), (-28.6f, -28f) })
            {
                Box(b, a + 0.05f, c - 0.05f, 0.45f, 4.45f, -1.95f, CryptBack, Ashlar);
                Box(b, a, c, 0f, 0.45f, -2f, CryptBack, Dressing);
                Box(b, a + 0.02f, c - 0.02f, 4.45f, 4.55f, -1.98f, CryptBack, Dressing);
                Box(b, a, c, 4.55f, 5f, -2f, CryptBack, Dressing);
                for (int k = 0; k < 3; k++)
                {
                    float gx = (a + c) * 0.5f + (k - 1) * 0.13f;
                    Box(b, gx - 0.025f, gx + 0.025f, 0.62f, 4.3f, -1.956f, -1.95f, Void);
                }
            }
            // 上の梁（アーキトレーブ・フリーズ・歯飾り・コーニス）。奥の部屋の上まで。
            var profile = new List<Vector2>
            {
                new Vector2(CryptBack, 5.6f), new Vector2(-1.9f, 5.6f), new Vector2(-1.97f, 5.58f), new Vector2(-2f, 5.53f), new Vector2(-2f, 5.43f),
                new Vector2(-1.9f, 5.43f), new Vector2(-1.9f, 5.2f), new Vector2(-1.96f, 5.2f), new Vector2(-1.96f, 5f), new Vector2(CryptBack, 5f),
            };
            Extrude(m, profile, -34.5f, -27.5f, s => s == 0 ? Ashlar : Dressing);
            for (float x = -34.38f; x < -27.6f; x += 0.18f)
            {
                Box(b, x, x + 0.09f, 5.34f, 5.43f, -1.99f, -1.9f, Dressing);
            }
            // フリーズの碑文の板と溝。
            Box(b, -32.3f, -29.7f, 5.23f, 5.39f, -1.93f, -1.9f, Dressing);
            Box(b, -31.9f, -30.1f, 5.33f, 5.35f, -1.935f, -1.93f, Void);
            Box(b, -31.6f, -30.4f, 5.27f, 5.29f, -1.935f, -1.93f, Void);

            // 奥の部屋の正面の壁（z 2.4〜2.9）と半円のアーチの入口（x −32.2〜−29.8、y 0〜3.4 + 半径 1.2）。
            const float doorLeft = -32.2f;
            const float doorRight = -29.8f;
            const float spring = 3.4f;
            const float radius = 1.2f;
            const float wallFront = 2.4f;
            const float wallBack = 2.9f;
            float centerX = (doorLeft + doorRight) * 0.5f;
            Box(b, -33.4f, doorLeft, 0f, 5f, wallFront, wallBack, Ashlar);
            Box(b, doorRight, -28.6f, 0f, 5f, wallFront, wallBack, Ashlar);
            Func<float, float> archY = x => spring + Mathf.Sqrt(Mathf.Max(0f, radius * radius - (x - centerX) * (x - centerX)));
            m.Grid(Ashlar, 24, 2, (u, v) =>
            {
                float x = Mathf.Lerp(doorLeft, doorRight, u);
                return new Vector3(x, Mathf.Lerp(archY(x), 5f, v), wallFront);
            }, false);
            m.Grid(Ashlar, 24, 1, (u, v) =>
            {
                float a = Mathf.Lerp(0f, Mathf.PI, u);
                return new Vector3(centerX + Mathf.Cos(a) * radius, spring + Mathf.Sin(a) * radius, Mathf.Lerp(wallFront, wallBack, v));
            }, false);
            // アーチの縁石（アーキボルト）と要石。
            var arc = new List<Vector3>();
            for (int i = 0; i <= 24; i++)
            {
                float a = Mathf.Lerp(0f, Mathf.PI, i / 24f);
                arc.Add(new Vector3(centerX + Mathf.Cos(a) * (radius + 0.1f), spring + Mathf.Sin(a) * (radius + 0.1f), wallFront - 0.03f));
            }
            m.Tube(Dressing, arc, new[] { 0.08f }, 6, true);
            Box(b, centerX - 0.13f, centerX + 0.13f, spring + radius - 0.05f, spring + radius + 0.4f, wallFront - 0.08f, wallFront, Dressing);
            // 入口の奥の暗がりと、鋳鉄の格子の扉（縦の棒・横木・アーチの上の枠・渦巻き）。
            Box(b, doorLeft, doorRight, 0f, spring + radius, 3.6f, 3.7f, Void);
            const float gateZ = 2.62f;
            for (float x = doorLeft + 0.12f; x < doorRight - 0.05f; x += 0.18f)
            {
                Box(b, x - 0.025f, x + 0.025f, 0.05f, archY(x) - 0.06f, gateZ - 0.025f, gateZ + 0.025f, Iron);
            }
            foreach (float y in new[] { 0.3f, 1.7f, 3.2f })
            {
                Box(b, doorLeft, doorRight, y, y + 0.07f, gateZ - 0.04f, gateZ + 0.04f, Iron);
            }
            Box(b, centerX - 0.05f, centerX + 0.05f, 0.05f, spring + radius - 0.06f, gateZ - 0.05f, gateZ + 0.05f, Iron);
            var gateArc = new List<Vector3>();
            for (int i = 0; i <= 20; i++)
            {
                float a = Mathf.Lerp(0f, Mathf.PI, i / 20f);
                gateArc.Add(new Vector3(centerX + Mathf.Cos(a) * (radius - 0.08f), spring + Mathf.Sin(a) * (radius - 0.08f), gateZ));
            }
            m.Tube(Iron, gateArc, new[] { 0.035f }, 5, true);
            foreach (float s in new[] { -1f, 1f })
            {
                for (int k = 0; k < 2; k++)
                {
                    var scroll = new List<Vector3>();
                    float sx = centerX + s * (0.35f + k * 0.55f);
                    for (int i = 0; i <= 12; i++)
                    {
                        float t = i / 12f;
                        float a = t * Mathf.PI * 1.6f;
                        float r = 0.25f * (1f - 0.55f * t);
                        scroll.Add(new Vector3(sx + s * Mathf.Sin(a) * r, 2.45f + Mathf.Cos(a) * r * 2.2f, gateZ));
                    }
                    m.Tube(Iron, scroll, new[] { 0.022f }, 4, false);
                }
            }
            // 奥の壁と、上の破風（ペディメント）・傾いたコーニス・屋根・頂の十字。
            Box(b, -33.4f, -28.6f, 0f, 5f, CryptBack - 0.5f, CryptBack, Ashlar);
            const float apex = 7.1f;
            const float pedZ = 2.6f;
            m.Face(Ashlar, new List<Vector3> { new Vector3(-34.3f, 5.6f, pedZ), new Vector3(-27.7f, 5.6f, pedZ), new Vector3(-31f, apex - 0.1f, pedZ) }, Vector3.back);
            m.Face(Ashlar, new List<Vector3> { new Vector3(-34.3f, 5.6f, CryptBack), new Vector3(-27.7f, 5.6f, CryptBack), new Vector3(-31f, apex - 0.1f, CryptBack) },
                Vector3.forward);
            b.Strut(new Vector3(-34.6f, 5.6f, pedZ - 0.1f), new Vector3(-31f, apex + 0.05f, pedZ - 0.1f), 0.22f, 0.3f, Dressing);
            b.Strut(new Vector3(-27.4f, 5.6f, pedZ - 0.1f), new Vector3(-31f, apex + 0.05f, pedZ - 0.1f), 0.22f, 0.3f, Dressing);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 eave = new Vector3(-31f + s * 3.6f, 5.62f, 0f);
                Vector3 ridge = new Vector3(-31f, apex + 0.12f, 0f);
                m.Face(Dressing, new List<Vector3>
                {
                    eave + Vector3.forward * (pedZ - 0.25f), ridge + Vector3.forward * (pedZ - 0.25f), ridge + Vector3.forward * (CryptBack + 0.1f),
                    eave + Vector3.forward * (CryptBack + 0.1f),
                }, new Vector3(s * 0.4f, 1f, 0f));
            }
            Box(b, -31.09f, -30.91f, apex, apex + 1.25f, pedZ - 0.2f, pedZ - 0.02f, Dressing);
            Box(b, -31.42f, -30.58f, apex + 0.72f, apex + 0.9f, pedZ - 0.2f, pedZ - 0.02f, Dressing);
            Disc(m, Dressing, new Vector3(-31f, 6.2f, pedZ - 0.02f), 0.36f, 18);
            Disc(m, Void, new Vector3(-31f, 6.2f, pedZ - 0.03f), 0.24f, 18);
        }

        // ---- 枯れ木 ----

        // 奥の幹（x −46.6、z 3.6）から手前へ 3 本の枝が当たりの高さ（y 12〜12.5）に張り出す。手前の 1 本の正面に縁の光が来る。
        // 上へ伸びる枝と根の張り出しは遊ぶ面の奥。
        private static void DeadTree(ForestMeshes m)
        {
            var trunk = new List<Vector3>
            {
                new Vector3(-46.7f, -0.3f, 3.7f), new Vector3(-46.5f, 3f, 3.6f), new Vector3(-46.8f, 6.5f, 3.5f), new Vector3(-46.5f, 9.5f, 3.55f),
                new Vector3(-46.6f, 12.2f, 3.6f), new Vector3(-46.9f, 14.6f, 3.8f), new Vector3(-47.5f, 16.8f, 4.2f), new Vector3(-48f, 18.2f, 4.4f),
            };
            m.Tube(Bark, trunk, new[] { 0.85f, 0.62f, 0.56f, 0.5f, 0.46f, 0.32f, 0.18f, 0.06f }, 12, true, (i, k) => 0.05f * Mathf.Sin(k * 2.1f + i * 1.3f));
            // 根の張り出し（地面を這う）。
            (Vector3 To, float R)[] roots =
            {
                (new Vector3(-48.6f, -0.1f, 3.1f), 0.32f), (new Vector3(-44.9f, -0.1f, 4.6f), 0.3f), (new Vector3(-47.2f, -0.1f, 5.8f), 0.28f),
                (new Vector3(-45.6f, -0.1f, 2.7f), 0.22f),
            };
            foreach ((Vector3 to, float r) in roots)
            {
                Vector3 from = new Vector3(-46.65f, 0.6f, 3.65f);
                m.Tube(Bark, new List<Vector3> { from, Vector3.Lerp(from, to, 0.45f) + Vector3.up * 0.05f, to }, new[] { r, r * 0.6f, 0.04f }, 8, false);
            }
            // 手前へ張り出す 3 本の枝（当たりの y 12〜12.5 に収める）。
            m.Tube(Bark, new List<Vector3>
            {
                new Vector3(-46.5f, 12.15f, 3.4f), new Vector3(-45.6f, 12.24f, 2.1f), new Vector3(-44.4f, 12.27f, -0.6f), new Vector3(-43f, 12.25f, -1.72f),
                new Vector3(-41.5f, 12.24f, -1.76f), new Vector3(-40.06f, 12.27f, -1.72f),
            }, new[] { 0.3f, 0.23f, 0.2f, 0.18f, 0.15f, 0.08f }, 9, true, (i, k) => 0.02f * Mathf.Sin(k * 2.7f + i));
            m.Tube(Bark, new List<Vector3>
            {
                new Vector3(-46.5f, 12.05f, 3.6f), new Vector3(-45.66f, 12.2f, 1.6f), new Vector3(-44f, 12.27f, 0.3f), new Vector3(-42.2f, 12.25f, -0.1f),
                new Vector3(-40.15f, 12.3f, 0.25f),
            }, new[] { 0.28f, 0.22f, 0.2f, 0.16f, 0.07f }, 9, true, (i, k) => 0.02f * Mathf.Sin(k * 2.3f + i * 0.7f));
            m.Tube(Bark, new List<Vector3>
            {
                new Vector3(-46.5f, 12.3f, 3.7f), new Vector3(-45.2f, 12.3f, 2.6f), new Vector3(-43.5f, 12.28f, 1.7f), new Vector3(-41.1f, 12.3f, 1.35f),
            }, new[] { 0.24f, 0.19f, 0.15f, 0.06f }, 8, true);
            // 枝先の小枝（横と奥へ。当たりの高さの中）。
            (Vector3 From, Vector3 To)[] twigs =
            {
                (new Vector3(-41.6f, 12.25f, -1.74f), new Vector3(-40.6f, 12.3f, -0.9f)), (new Vector3(-42.6f, 12.25f, -0.05f), new Vector3(-41.7f, 12.22f, 1f)),
                (new Vector3(-44.8f, 12.26f, -0.2f), new Vector3(-43.9f, 12.3f, -1.1f)), (new Vector3(-42f, 12.29f, 1.45f), new Vector3(-41.2f, 12.25f, 2.1f)),
            };
            foreach ((Vector3 from, Vector3 to) in twigs)
            {
                m.Tube(Bark, new List<Vector3> { from, Vector3.Lerp(from, to, 0.5f) + new Vector3(0f, 0.02f, 0.1f), to }, new[] { 0.06f, 0.04f, 0.015f }, 5, false);
            }
            // 上へ伸びる枝（遊ぶ面の奥）。
            (Vector3[] Path, float R)[] limbs =
            {
                (new[] { new Vector3(-46.7f, 13.4f, 3.7f), new Vector3(-48.4f, 15.8f, 4.4f), new Vector3(-49.8f, 18.6f, 5f), new Vector3(-50.2f, 19.8f, 5.2f) }, 0.26f),
                (new[] { new Vector3(-46.5f, 14.2f, 3.9f), new Vector3(-45.1f, 16.8f, 4.6f), new Vector3(-44.5f, 19.2f, 5.1f), new Vector3(-44.8f, 20.4f, 5.3f) }, 0.22f),
                (new[] { new Vector3(-46.8f, 8.8f, 3.5f), new Vector3(-48.8f, 10.4f, 3.3f), new Vector3(-50.6f, 12.8f, 3.5f), new Vector3(-51.2f, 14.2f, 3.6f) }, 0.24f),
                (new[] { new Vector3(-47.6f, 16.9f, 4.2f), new Vector3(-46.9f, 19.5f, 4.9f), new Vector3(-47.4f, 21.2f, 5.4f) }, 0.12f),
            };
            foreach ((Vector3[] path, float r) in limbs)
            {
                var radii = new float[path.Length];
                for (int i = 0; i < path.Length; i++)
                {
                    radii[i] = Mathf.Lerp(r, 0.02f, i / (float)(path.Length - 1));
                }
                m.Tube(Bark, path, radii, 7, true);
            }
        }

        // ---- 館の前のテラス（擁壁と笠石・隅石・敷石） ----

        private static void Terrace(ForestMeshes m, TerrainSculpt.BoxBatch b)
        {
            const float half = 14f;
            Top(m, -half, half, -1.2f, 2f, 2f, (x, z) => 0f, (x, z) => Ashlar);
            Slab(m, Dressing, -half, half, 1.62f, 2f, -2f, -1.2f, 0.09f);
            // 擁壁（切石）と、下の台の帯、さらに下の岩。
            m.Face(Ashlar, new List<Vector3> { new Vector3(-half, -9.55f, -1.92f), new Vector3(half, -9.55f, -1.92f), new Vector3(half, 1.62f, -1.92f),
                new Vector3(-half, 1.62f, -1.92f) }, Vector3.back);
            Box(b, -half, half, -10.1f, -9.55f, -2f, 4.4f, Dressing);
            Front(m, -half, half, -30f, -10.1f, 56, 40, (x, y) => -2f + 0.16f * TerrainSculpt.Ridged(x * 0.3f, y * 0.3f, 21, 4) * Mathf.Clamp01((-10.1f - y) * 3f),
                (x, y) => Rock);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * half;
                // 谷の側の面（切石と岩）。
                Side(m, x, -9.55f, 1.62f, -1.92f, 4.4f, s > 0f, Ashlar);
                Side(m, x, -30f, -10.1f, -2f, 4.4f, s > 0f, Rock);
                // 隅石（長短を交互に）。
                int row = 0;
                for (float y = -9.5f; y < 1.6f; y += 0.56f, row++)
                {
                    float along = row % 2 == 0 ? 0.95f : 0.55f;
                    float back = row % 2 == 0 ? 0.55f : 0.95f;
                    float top = Mathf.Min(y + 0.52f, 1.62f);
                    float xa = s < 0f ? -half : half - along;
                    float xb = s < 0f ? -half + along : half;
                    Box(b, xa, xb, y, top, -2f, -1.9f + back, Dressing);
                }
            }
        }

        // ---- バルコニーの床版（縁の繰形） ----

        private static void Balcony(ForestMeshes m)
        {
            var profile = new List<Vector2>
            {
                new Vector2(2f, 10.6f), new Vector2(-1.86f, 10.6f), new Vector2(-1.95f, 10.58f), new Vector2(-2f, 10.52f), new Vector2(-2f, 10.44f),
                new Vector2(-1.95f, 10.39f), new Vector2(-1.88f, 10.37f), new Vector2(-1.88f, 10.18f), new Vector2(-1.84f, 10.12f), new Vector2(-1.78f, 10.06f),
                new Vector2(-1.7f, 10.02f), new Vector2(-1.6f, 10f), new Vector2(2f, 10f),
            };
            Extrude(m, profile, -7f, 7f, s => s == 0 ? Ashlar : Dressing);
        }

        // ---- 左右の屋根（コーニスと鉛葺き） ----

        private static void Roofs(ForestMeshes m, TerrainSculpt.BoxBatch b)
        {
            var profile = new List<Vector2>
            {
                new Vector2(2f, 20.8f), new Vector2(-1.86f, 20.8f), new Vector2(-1.94f, 20.77f), new Vector2(-1.99f, 20.71f), new Vector2(-2f, 20.64f),
                new Vector2(-2f, 20.44f), new Vector2(-1.82f, 20.44f), new Vector2(-1.8f, 20.4f), new Vector2(-1.76f, 20.34f), new Vector2(-1.72f, 20.3f),
                new Vector2(-1.72f, 20.08f), new Vector2(-1.78f, 20.08f), new Vector2(-1.78f, 20f), new Vector2(2f, 20f),
            };
            foreach ((float x0, float x1) in new[] { (-14f, -2f), (2f, 14f) })
            {
                Extrude(m, profile, x0, x1, s => s == 0 ? Lead : Dressing);
                // 持送り（モディリオン）と、鉛葺きの継ぎ目（木の芯の巻き）。
                for (float x = x0 + 0.35f; x < x1 - 0.2f; x += 0.7f)
                {
                    Box(b, x - 0.08f, x + 0.08f, 20.3f, 20.44f, -1.97f, -1.72f, Dressing);
                }
                for (float x = x0 + 0.6f; x < x1 - 0.3f; x += 0.9f)
                {
                    Box(b, x - 0.035f, x + 0.035f, 20.8f, 20.83f, -1.86f, 2f, Lead);
                }
            }
        }

        // ---- 鐘楼 ----

        private static void BellTower(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            const float face = -1.92f;
            const float sill = 27.3f;
            const float spring = 29.9f;
            const float halfOpening = 0.8f;
            const float apex = 31.3f;
            // 台石、レンガの壁（鐘の開口の左右・下・上）、石の帯。
            Box(b, -2f, 2f, 20f, 20.9f, -2f, 2f, Dressing);
            Box(b, -1.92f, -halfOpening, 20.9f, 31.55f, face, 2f, Brick);
            Box(b, halfOpening, 1.92f, 20.9f, 31.55f, face, 2f, Brick);
            Box(b, -halfOpening, halfOpening, 20.9f, sill, face, 2f, Brick);
            Box(b, -halfOpening, halfOpening, apex, 31.55f, face, 2f, Brick);
            Box(b, -1.92f, 1.92f, 31.8f, 32f, face, 2f, Brick);
            foreach (float y in new[] { 23.05f, 26.75f, 31.55f })
            {
                Box(b, -2f, 2f, y, y + 0.25f, -2f, 2f, Dressing);
            }
            // 上の笠の下の持送り。
            for (int k = 0; k < 8; k++)
            {
                float x = -1.75f + k * 0.5f;
                Box(b, x - 0.1f, x + 0.1f, 31.8f, 32f, -1.99f, face, Dressing);
            }
            // 隅石（正面と横に長短を交互に）。
            int row = 0;
            for (float y = 20.9f; y < 31.5f; y += 0.45f, row++)
            {
                float along = row % 2 == 0 ? 0.62f : 0.36f;
                float back = row % 2 == 0 ? 0.36f : 0.62f;
                float top = Mathf.Min(y + 0.42f, 31.55f);
                Box(b, -2f, -2f + along, y, top, -2f, -2f + back, Dressing);
                Box(b, 2f - along, 2f, y, top, -2f, -2f + back, Dressing);
            }
            // 尖頭アーチ（正三角形のアーチ: 左右の起点を中心にした半径 1.6 の弧）。
            Func<float, float> archY = x =>
            {
                float c = x <= 0f ? halfOpening : -halfOpening;
                return spring + Mathf.Sqrt(Mathf.Max(0f, 4f * halfOpening * halfOpening - (x - c) * (x - c)));
            };
            m.Grid(Brick, 20, 2, (u, v) =>
            {
                float x = Mathf.Lerp(-halfOpening, halfOpening, u);
                return new Vector3(x, Mathf.Lerp(archY(x), apex, v), face);
            }, false);
            m.Grid(Brick, 20, 1, (u, v) =>
            {
                float x = Mathf.Lerp(-halfOpening, halfOpening, u);
                return new Vector3(x, archY(x), Mathf.Lerp(face, 0.3f, v));
            }, true);
            // 窓台、アーチの上の雨よけの縁（フードモールド）と端の止め。
            Box(b, -0.95f, 0.95f, sill - 0.15f, sill + 0.05f, -2f, -1.2f, Dressing);
            var hood = new List<Vector3>();
            for (int i = 0; i <= 16; i++)
            {
                float x = Mathf.Lerp(-halfOpening - 0.12f, halfOpening + 0.12f, i / 16f);
                float c = x <= 0f ? halfOpening : -halfOpening;
                float r = 2f * halfOpening + 0.12f;
                hood.Add(new Vector3(x, spring + Mathf.Sqrt(Mathf.Max(0f, r * r - (x - c) * (x - c))), -1.97f));
            }
            m.Tube(Dressing, hood, new[] { 0.07f }, 6, true);
            foreach (float s in new[] { -1f, 1f })
            {
                Box(b, s * 0.92f - 0.07f, s * 0.92f + 0.07f, spring - 0.25f, spring + 0.05f, -2.02f, -1.9f, Dressing);
            }
            // 奥の暗がり、鐘と吊りの梁、鎧戸（外へ下がる板）。
            Box(b, -halfOpening, halfOpening, sill, apex, 0.3f, 0.4f, Void);
            Box(b, -halfOpening, halfOpening, 29.95f, 30.15f, -0.65f, -0.15f, Planks);
            Lathe(m, Bronze, new Vector3(0f, 28.85f, -0.4f), new List<Vector2>
            {
                new Vector2(0f, 0.06f), new Vector2(0.52f, 0.06f), new Vector2(0.62f, 0f), new Vector2(0.6f, 0.1f), new Vector2(0.48f, 0.3f),
                new Vector2(0.41f, 0.6f), new Vector2(0.39f, 0.85f), new Vector2(0.3f, 1f), new Vector2(0f, 1.06f),
            }, 24);
            Vector3 slatDepth = new Vector3(0f, Mathf.Sin(40f * Mathf.Deg2Rad), Mathf.Cos(40f * Mathf.Deg2Rad));
            Quaternion slatTilt = Quaternion.LookRotation(slatDepth, Vector3.Cross(slatDepth, Vector3.right));
            for (int i = 0; i < 8; i++)
            {
                float y = sill + 0.3f + i * 0.4f;
                float width = 2f * halfOpening;
                if (y > spring)
                {
                    float dy = y - spring;
                    width = 2f * Mathf.Max(0.05f, Mathf.Sqrt(Mathf.Max(0f, 4f * halfOpening * halfOpening - dy * dy)) - halfOpening);
                }
                if (width < 0.2f)
                {
                    continue;
                }
                b.Add(new Vector3(0f, y, -1.45f), new Vector3(width - 0.04f, 0.05f, 0.5f), Lead, slatTilt, true, true);
            }

            // 時計（石の枠・紫に光る文字盤・縁の鉄の輪・目盛り・針）。
            var dialCenter = new Vector3(0f, 24.95f, -1.99f);
            Box(b, -1.5f, 1.5f, 23.4f, 26.5f, -1.97f, face, Dressing);
            Disc(m, Glow, dialCenter, 1.2f, 48);
            var bezel = new List<Vector3>();
            var chapter = new List<Vector3>();
            for (int i = 0; i <= 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                bezel.Add(dialCenter + new Vector3(Mathf.Cos(a) * 1.22f, Mathf.Sin(a) * 1.22f, -0.01f));
                chapter.Add(dialCenter + new Vector3(Mathf.Cos(a) * 0.82f, Mathf.Sin(a) * 0.82f, -0.012f));
            }
            m.Tube(Iron, bezel, new[] { 0.07f }, 6, false);
            m.Tube(Iron, chapter, new[] { 0.014f }, 4, false);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f;
                bool quarter = i % 3 == 0;
                Vector3 dir = Quaternion.Euler(0f, 0f, -a) * Vector3.up;
                b.Add(dialCenter + dir * 1.0f + Vector3.back * 0.015f, new Vector3(quarter ? 0.09f : 0.06f, quarter ? 0.28f : 0.18f, 0.02f), Iron,
                    Quaternion.Euler(0f, 0f, -a), false, false);
            }
            // 11 時 47 分。
            float minute = 47f * 6f;
            float hour = (11f + 47f / 60f) * 30f;
            b.Add(dialCenter + Quaternion.Euler(0f, 0f, -hour) * Vector3.up * 0.28f + Vector3.back * 0.03f, new Vector3(0.09f, 0.62f, 0.02f), Iron,
                Quaternion.Euler(0f, 0f, -hour), false, false);
            b.Add(dialCenter + Quaternion.Euler(0f, 0f, -minute) * Vector3.up * 0.42f + Vector3.back * 0.04f, new Vector3(0.06f, 0.92f, 0.02f), Iron,
                Quaternion.Euler(0f, 0f, -minute), false, false);
            Lathe(m, Iron, dialCenter + Vector3.back * 0.02f, Ball(0.08f), 10);

            // 上の笠（BellTowerTop）のコーニスと鉛の上の面（奥の塔の蛇腹 z 2.9 までつなぐ）。
            var cap = new List<Vector2>
            {
                new Vector2(2.9f, 32.6f), new Vector2(-1.88f, 32.6f), new Vector2(-1.96f, 32.57f), new Vector2(-2f, 32.5f), new Vector2(-2f, 32.3f),
                new Vector2(-1.86f, 32.3f), new Vector2(-1.84f, 32.24f), new Vector2(-1.8f, 32.16f), new Vector2(-1.78f, 32.08f), new Vector2(-1.78f, 32f),
                new Vector2(2.9f, 32f),
            };
            Extrude(m, cap, -3f, 3f, s => s == 0 ? Lead : Dressing);
        }

        // ---- 煙突 ----

        private static void Chimney(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            const float back = 5f;
            Box(b, 9.08f, 10.92f, 20.8f, 23.2f, -1.92f, back, Brick);
            Box(b, 9f, 11f, 20.8f, 21.05f, -1.96f, back + 0.04f, Lead);
            Box(b, 9.03f, 10.97f, 23.2f, 23.42f, -1.97f, back + 0.05f, Brick);
            Box(b, 9f, 11f, 23.42f, 23.7f, -2f, back + 0.08f, Brick);
            Box(b, 9f, 11f, 23.7f, 24f, -2f, back + 0.08f, Dressing);
            // 奥の 2 本の煙突の筒と、まわりのモルタルの盛り。
            foreach (float z in new[] { 3.1f, 4.3f })
            {
                var at = new Vector3(10f, 24f, z);
                Lathe(m, Mortar, at, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.55f, 0f), new Vector2(0.34f, 0.18f), new Vector2(0f, 0.18f) }, 16);
                Lathe(m, Terracotta, at, new List<Vector2>
                {
                    new Vector2(0f, 0.1f), new Vector2(0.3f, 0.1f), new Vector2(0.28f, 0.3f), new Vector2(0.23f, 0.75f), new Vector2(0.27f, 0.85f),
                    new Vector2(0.27f, 0.95f), new Vector2(0.2f, 1f), new Vector2(0.16f, 0.96f), new Vector2(0f, 0.9f),
                }, 16);
            }
        }

        // ---- 農園の畑（前の道とわだち、正面の土の層） ----

        private static void Farm(ForestMeshes m)
        {
            const float x0 = 24f;
            const float x1 = 48f;
            Func<float, float, float> height = (x, z) =>
            {
                float rut = 0f;
                foreach (float rz in new[] { -0.9f, 0.9f })
                {
                    float d = Mathf.Abs(z - rz) / 0.22f;
                    rut = Mathf.Max(rut, Mathf.Clamp01(1f - d * d));
                }
                float edge = Mathf.Clamp01((z + 1.96f) * 25f);
                return -edge * (0.05f * rut + 0.025f * TerrainSculpt.Fbm(x * 1.4f, z * 1.4f, 31, 3));
            };
            Top(m, x0, x1, -2f, 2f, 0f, height, (x, z) => z < -1.55f + 0.2f * TerrainSculpt.Noise(x * 0.9f, 0f, 32) ? Turf : Soil);
            Front(m, x0, x1, -30f, 0f, 80, 70,
                (x, y) => -2f + (y > -0.03f ? 0f : 0.14f * TerrainSculpt.Fbm(x * 0.7f, y * 0.9f, 33, 4) * Mathf.Clamp01(-y * 3f)),
                (x, y) =>
                {
                    float wobble = 0.15f * TerrainSculpt.Noise(x * 0.5f, y * 0.2f, 34);
                    if (y > -0.22f)
                    {
                        return Turf;
                    }
                    if (y > -1.4f + wobble)
                    {
                        return Soil;
                    }
                    return y > -3.4f + wobble * 2f ? Clay : Rock;
                });
            Side(m, x0, -30f, 0f, -2f, 2f, false, Soil);
            Side(m, x1, -30f, 0f, -2f, 2f, true, Soil);
            Grass(m, x0, x1, 0f, 35);
            // 土に埋まった石。
            for (int i = 0; i < 12; i++)
            {
                float x = Mathf.Lerp(x0 + 0.8f, x1 - 0.8f, (i + Rand(36, i)) / 12f);
                float y = Mathf.Lerp(-3.2f, -0.6f, Rand(37, i));
                float r = 0.12f + 0.16f * Rand(38, i);
                m.Boulder(Rock, new Vector3(x, y, -1.95f + r * 0.4f), new Vector3(r * 1.3f, r, r), 40 + i, 0.4f);
            }
        }

        // ---- カカシの十字（服と頭は ManorStage.Scarecrow） ----

        private static void ScarecrowFrames(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            const float z = 0.9f;
            foreach (float x in new[] { 31f, 41f })
            {
                // 荒く削った柱（少しねじれた角材）と、腕の当たり（y 4.6〜5）の上に縛った横木。
                b.Add(new Vector3(x, 3.02f, z), new Vector3(0.34f, 6.04f, 0.32f), Planks, Quaternion.Euler(0f, 4f, 0.6f), false, true);
                b.Add(new Vector3(x, 4.8f, z), new Vector3(4f, 0.36f, 0.28f), Planks, Quaternion.Euler(0f, 0f, 0.4f), true, true);
                // 麻縄の縛り（十字に巻いた輪と、斜めの巻き）。
                foreach (float s in new[] { -1f, 1f })
                {
                    for (int k = 0; k < 3; k++)
                    {
                        var ring = new List<Vector3>();
                        float rx = x + s * (0.22f + k * 0.07f);
                        for (int i = 0; i <= 12; i++)
                        {
                            float a = i * Mathf.PI * 2f / 12f;
                            ring.Add(new Vector3(rx, 4.8f + Mathf.Sin(a) * 0.2f, z + Mathf.Cos(a) * 0.17f));
                        }
                        m.Tube(Rope, ring, new[] { 0.028f }, 5, false);
                    }
                    m.Tube(Rope, new List<Vector3> { new Vector3(x - 0.21f, 4.6f, z - 0.17f), new Vector3(x + 0.21f, 5f, z - 0.17f) }, new[] { 0.026f }, 5, false);
                    m.Tube(Rope, new List<Vector3> { new Vector3(x + 0.21f, 4.6f, z - 0.17f), new Vector3(x - 0.21f, 5f, z - 0.17f) }, new[] { 0.026f }, 5, false);
                }
            }
        }

        // ---- 納屋（遊ぶ面の奥）と、干し草の扉の前の床（BarnRoof の当たり） ----

        private const float BarnLeft = 41.5f;
        private const float BarnRight = 48.5f;
        private const float BarnFront = 3f;
        private const float BarnBack = 9.6f;
        private const float BarnEave = 10f;
        private const float BarnKnee = 14.2f;
        private const float BarnPeak = 16.4f;
        private const float BarnKneeIn = 1.5f;

        // ギャンブレルの妻の上の端の高さ。
        private static float GableTop(float x)
        {
            float cx = (BarnLeft + BarnRight) * 0.5f;
            float d = Mathf.Abs(x - cx);
            float half = (BarnRight - BarnLeft) * 0.5f;
            float kneeD = half - BarnKneeIn;
            if (d >= kneeD)
            {
                return BarnEave + (half - d) / BarnKneeIn * (BarnKnee - BarnEave);
            }
            return BarnKnee + (kneeD - d) / kneeD * (BarnPeak - BarnKnee);
        }

        private static void Barn(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            float cx = (BarnLeft + BarnRight) * 0.5f;
            const float doorLeft = 44.3f;
            const float doorRight = 45.7f;
            const float doorBottom = 12.6f;
            const float doorTop = 14.8f;
            // 妻の壁（干し草の扉の穴をあけて 4 枚の多角形）。
            float lowY = doorBottom;
            float lowLeft = BarnLeft + (lowY - BarnEave) / (BarnKnee - BarnEave) * BarnKneeIn;
            float lowRight = BarnRight - (lowY - BarnEave) / (BarnKnee - BarnEave) * BarnKneeIn;
            Vector3 P(float x, float y) => new Vector3(x, y, BarnFront);
            m.Face(BarnRed, new List<Vector3> { P(BarnLeft, 0f), P(BarnRight, 0f), P(BarnRight, BarnEave), P(lowRight, lowY), P(lowLeft, lowY), P(BarnLeft, BarnEave) },
                Vector3.back);
            m.Face(BarnRed, new List<Vector3> { P(lowLeft, lowY), P(doorLeft, lowY), P(doorLeft, GableTop(doorLeft)), P(BarnLeft + BarnKneeIn, BarnKnee) }, Vector3.back);
            m.Face(BarnRed, new List<Vector3> { P(doorRight, lowY), P(lowRight, lowY), P(BarnRight - BarnKneeIn, BarnKnee), P(doorRight, GableTop(doorRight)) },
                Vector3.back);
            m.Face(BarnRed, new List<Vector3> { P(doorLeft, doorTop), P(doorRight, doorTop), P(doorRight, GableTop(doorRight)), P(cx, BarnPeak),
                P(doorLeft, GableTop(doorLeft)) }, Vector3.back);
            // 横の壁。
            m.Face(BarnRed, new List<Vector3> { new Vector3(BarnLeft, 0f, BarnFront), new Vector3(BarnLeft, BarnEave, BarnFront), new Vector3(BarnLeft, BarnEave, BarnBack),
                new Vector3(BarnLeft, 0f, BarnBack) }, Vector3.left);
            m.Face(BarnRed, new List<Vector3> { new Vector3(BarnRight, 0f, BarnFront), new Vector3(BarnRight, BarnEave, BarnFront), new Vector3(BarnRight, BarnEave, BarnBack),
                new Vector3(BarnRight, 0f, BarnBack) }, Vector3.right);
            // 押縁（縦の細い板。扉と窓の所は外す）と角の板。
            for (float x = BarnLeft + 0.3f; x < BarnRight - 0.25f; x += 0.55f)
            {
                float top = GableTop(x) - 0.1f;
                bool hayDoor = x > doorLeft - 0.15f && x < doorRight + 0.15f;
                bool bigDoor = x > 42.85f && x < 47.15f;
                float from = bigDoor ? 5.75f : 0.05f;
                float to = hayDoor ? doorBottom - 0.05f : top;
                if (hayDoor)
                {
                    Box(b, x - 0.04f, x + 0.04f, doorTop + 0.2f, top, BarnFront - 0.06f, BarnFront, BarnRed);
                }
                if (to > from)
                {
                    Box(b, x - 0.04f, x + 0.04f, from, to, BarnFront - 0.06f, BarnFront, BarnRed);
                }
            }
            Box(b, BarnLeft - 0.02f, BarnLeft + 0.22f, 0f, BarnEave, BarnFront - 0.08f, BarnFront + 0.02f, Trim);
            Box(b, BarnRight - 0.22f, BarnRight + 0.02f, 0f, BarnEave, BarnFront - 0.08f, BarnFront + 0.02f, Trim);
            // 屋根（4 枚の面。前は妻から 0.6m 張り出す）と、破風の板・棟の板。
            const float roofFront = 2.4f;
            const float roofBack = 10.2f;
            const float overhang = 0.3f;
            Vector2[] ridgeLine =
            {
                new Vector2(BarnLeft - overhang, BarnEave - overhang * (BarnKnee - BarnEave) / BarnKneeIn + 0.15f),
                new Vector2(BarnLeft + BarnKneeIn, BarnKnee + 0.15f), new Vector2(cx, BarnPeak + 0.15f),
                new Vector2(BarnRight - BarnKneeIn, BarnKnee + 0.15f),
                new Vector2(BarnRight + overhang, BarnEave - overhang * (BarnKnee - BarnEave) / BarnKneeIn + 0.15f),
            };
            for (int i = 0; i < ridgeLine.Length - 1; i++)
            {
                Vector2 a = ridgeLine[i];
                Vector2 c = ridgeLine[i + 1];
                Vector2 along = (c - a).normalized;
                var normal = new Vector3(-along.y, along.x, 0f);
                m.Face(Slate, new List<Vector3> { new Vector3(a.x, a.y, roofFront), new Vector3(c.x, c.y, roofFront), new Vector3(c.x, c.y, roofBack),
                    new Vector3(a.x, a.y, roofBack) }, normal);
                Vector3 drop = -normal * 0.16f;
                m.Face(Planks, new List<Vector3> { new Vector3(a.x, a.y, roofFront) + drop, new Vector3(c.x, c.y, roofFront) + drop,
                    new Vector3(c.x, c.y, roofBack) + drop, new Vector3(a.x, a.y, roofBack) + drop }, -normal);
                m.Face(Trim, new List<Vector3> { new Vector3(a.x, a.y, roofFront), new Vector3(c.x, c.y, roofFront), new Vector3(c.x, c.y, roofFront) + drop * 1.6f,
                    new Vector3(a.x, a.y, roofFront) + drop * 1.6f }, Vector3.back);
            }
            b.Strut(new Vector3(cx, BarnPeak + 0.2f, roofFront), new Vector3(cx, BarnPeak + 0.2f, roofBack), 0.24f, 0.2f, Lead);
            // 干し草の扉の枠と、90° に開いた 2 枚の扉（遊ぶ面の奥）。
            Box(b, doorLeft - 0.14f, doorRight + 0.14f, doorTop, doorTop + 0.14f, BarnFront - 0.08f, BarnFront + 0.02f, Trim);
            Box(b, doorLeft - 0.14f, doorLeft, doorBottom, doorTop, BarnFront - 0.08f, BarnFront + 0.02f, Trim);
            Box(b, doorRight, doorRight + 0.14f, doorBottom, doorTop, BarnFront - 0.08f, BarnFront + 0.02f, Trim);
            foreach (float x in new[] { doorLeft - 0.1f, doorRight + 0.1f })
            {
                Box(b, x - 0.03f, x + 0.03f, doorBottom + 0.03f, doorTop - 0.03f, 2.42f, BarnFront - 0.08f, BarnRed);
                b.Strut(new Vector3(x, doorBottom + 0.15f, 2.5f), new Vector3(x, doorTop - 0.15f, BarnFront - 0.15f), 0.08f, 0.1f, Trim);
            }
            // 扉の奥の干し草置き場（暗がりと、干し草の束）。
            Box(b, doorLeft, doorRight, doorBottom, doorTop, 5.2f, 5.3f, Void);
            for (int i = 0; i < 3; i++)
            {
                float bx = doorLeft + 0.1f + i * 0.45f;
                Box(b, bx, bx + 0.42f, doorBottom, doorBottom + 0.5f + (i == 1 ? 0.5f : 0f), 3.4f, 4.4f, Hay);
            }
            // 頂の張り出し（ヘイフード）と滑車・吊り具。
            float hoodLow = GableTop(doorLeft - 0.3f) - 0.2f;
            foreach (float s in new[] { -1f, 1f })
            {
                var eave = new Vector3(cx + s * (doorRight - cx + 0.5f), hoodLow, 0f);
                var top = new Vector3(cx, BarnPeak + 0.3f, 0f);
                Vector3 along = (top - eave).normalized;
                var normal = new Vector3(-along.y * s, along.x * s, 0f);
                if (normal.y < 0f)
                {
                    normal = -normal;
                }
                m.Face(Slate, new List<Vector3> { eave + Vector3.forward * roofFront, top + Vector3.forward * roofFront, top + Vector3.forward * BarnFront,
                    eave + Vector3.forward * BarnFront }, normal);
            }
            b.Strut(new Vector3(cx, BarnPeak - 0.3f, roofFront), new Vector3(cx, BarnPeak - 0.3f, BarnFront), 0.14f, 0.14f, Planks);
            Lathe(m, Iron, new Vector3(cx, BarnPeak - 0.62f, 2.55f), Ball(0.14f), 10);
            m.Tube(Rope, new List<Vector3> { new Vector3(cx, BarnPeak - 0.62f, 2.55f), new Vector3(cx, 15.2f, 2.55f) }, new[] { 0.025f }, 5, false);
            var hook = new List<Vector3>();
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.Lerp(0f, Mathf.PI * 1.3f, i / 10f);
                hook.Add(new Vector3(cx + Mathf.Sin(a) * 0.12f, 15.08f - (1f - Mathf.Cos(a)) * 0.12f, 2.55f));
            }
            m.Tube(Iron, hook, new[] { 0.03f }, 5, false);
            // 下の引き戸（X の筋交いと枠）、上のレールと雨よけ。
            foreach ((float l, float r) in new[] { (43f, 45f), (45f, 47f) })
            {
                Box(b, l, r, 0.05f, 5.2f, 2.9f, 2.96f, BarnRed);
                Box(b, l, r, 0.05f, 0.25f, 2.85f, 2.9f, Trim);
                Box(b, l, r, 5f, 5.2f, 2.85f, 2.9f, Trim);
                Box(b, l, l + 0.2f, 0.05f, 5.2f, 2.85f, 2.9f, Trim);
                Box(b, r - 0.2f, r, 0.05f, 5.2f, 2.85f, 2.9f, Trim);
                Box(b, l, r, 2.55f, 2.7f, 2.85f, 2.9f, Trim);
                b.Strut(new Vector3(l + 0.15f, 0.3f, 2.86f), new Vector3(r - 0.15f, 2.5f, 2.86f), 0.14f, 0.05f, Trim);
                b.Strut(new Vector3(r - 0.15f, 0.3f, 2.86f), new Vector3(l + 0.15f, 2.5f, 2.86f), 0.14f, 0.05f, Trim);
                b.Strut(new Vector3(l + 0.15f, 2.75f, 2.86f), new Vector3(r - 0.15f, 4.95f, 2.86f), 0.14f, 0.05f, Trim);
                b.Strut(new Vector3(r - 0.15f, 2.75f, 2.86f), new Vector3(l + 0.15f, 4.95f, 2.86f), 0.14f, 0.05f, Trim);
            }
            Box(b, 42.5f, 47.5f, 5.25f, 5.42f, 2.84f, 2.92f, Iron);
            Box(b, 42.4f, 47.6f, 5.42f, 5.72f, 2.7f, 2.95f, Trim);
            // 小さな 4 枚の窓。
            foreach (float wx in new[] { 42.7f, 47.3f })
            {
                Box(b, wx - 0.5f, wx + 0.5f, 7f, 8.4f, 2.95f, 2.97f, Void);
                Box(b, wx - 0.6f, wx + 0.6f, 6.9f, 7f, 2.88f, 2.97f, Trim);
                Box(b, wx - 0.6f, wx + 0.6f, 8.4f, 8.5f, 2.88f, 2.97f, Trim);
                Box(b, wx - 0.6f, wx - 0.5f, 7f, 8.4f, 2.88f, 2.97f, Trim);
                Box(b, wx + 0.5f, wx + 0.6f, 7f, 8.4f, 2.88f, 2.97f, Trim);
                Box(b, wx - 0.03f, wx + 0.03f, 7f, 8.4f, 2.9f, 2.95f, Trim);
                Box(b, wx - 0.5f, wx + 0.5f, 7.67f, 7.73f, 2.9f, 2.95f, Trim);
            }
            // 棟の上の換気塔（キューポラ。鎧戸の壁と四角すいの屋根）と風見。
            const float cupolaZ = 6.3f;
            Box(b, cx - 0.6f, cx + 0.6f, BarnPeak - 0.2f, BarnPeak + 1.2f, cupolaZ - 0.6f, cupolaZ + 0.6f, Trim);
            for (int i = 0; i < 4; i++)
            {
                Box(b, cx - 0.45f, cx + 0.45f, BarnPeak + 0.15f + i * 0.24f, BarnPeak + 0.21f + i * 0.24f, cupolaZ - 0.63f, cupolaZ - 0.6f, Void);
            }
            var apexPoint = new Vector3(cx, BarnPeak + 2.2f, cupolaZ);
            Vector3[] corners =
            {
                new Vector3(cx - 0.8f, BarnPeak + 1.2f, cupolaZ - 0.8f), new Vector3(cx + 0.8f, BarnPeak + 1.2f, cupolaZ - 0.8f),
                new Vector3(cx + 0.8f, BarnPeak + 1.2f, cupolaZ + 0.8f), new Vector3(cx - 0.8f, BarnPeak + 1.2f, cupolaZ + 0.8f),
            };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = corners[i];
                Vector3 c = corners[(i + 1) % 4];
                Vector3 mid = (a + c) * 0.5f;
                var outward = new Vector3(mid.x - cx, 0.6f, mid.z - cupolaZ);
                m.Face(Slate, new List<Vector3> { a, c, apexPoint }, outward);
            }
            m.Tube(Iron, new List<Vector3> { apexPoint, apexPoint + Vector3.up * 1.4f }, new[] { 0.03f }, 5, false);
            Box(b, cx - 0.5f, cx + 0.45f, BarnPeak + 3.1f, BarnPeak + 3.14f, cupolaZ - 0.02f, cupolaZ + 0.02f, Iron);
            m.Face(Iron, new List<Vector3> { new Vector3(cx + 0.45f, BarnPeak + 3.02f, cupolaZ), new Vector3(cx + 0.65f, BarnPeak + 3.12f, cupolaZ),
                new Vector3(cx + 0.45f, BarnPeak + 3.22f, cupolaZ) }, Vector3.back);
            m.Face(Iron, new List<Vector3> { new Vector3(cx - 0.5f, BarnPeak + 3f, cupolaZ), new Vector3(cx - 0.3f, BarnPeak + 3.12f, cupolaZ),
                new Vector3(cx - 0.5f, BarnPeak + 3.26f, cupolaZ), new Vector3(cx - 0.62f, BarnPeak + 3.12f, cupolaZ) }, Vector3.back);

            // 荷下ろしの床（当たり x 42〜48、y 12〜12.6）: 横に張った板、奥へ伸びる根太、正面の鼻隠し、下の方杖（奥）。
            for (float z = -2f; z < 5f; z += 0.32f)
            {
                Box(b, 42f, 48f, 12.42f, 12.6f, z, Mathf.Min(z + 0.29f, 5f), Planks, true);
            }
            foreach (float x in new[] { 42.15f, 43.6f, 45f, 46.4f, 47.85f })
            {
                Box(b, x - 0.12f, x + 0.12f, 12f, 12.42f, -1.95f, 5f, Planks, true);
            }
            Box(b, 42f, 48f, 12f, 12.42f, -2f, -1.9f, Planks, true);
            foreach (float x in new[] { 42.15f, 47.85f })
            {
                b.Strut(new Vector3(x, 10.4f, BarnFront - 0.02f), new Vector3(x, 12f, 2.44f), 0.14f, 0.14f, Planks);
            }
            // 床の上にこぼれた干し草。
            for (int i = 0; i < 36; i++)
            {
                float x = Mathf.Lerp(43.2f, 46.8f, Rand(61, i));
                float z = Mathf.Lerp(0.4f, 2.9f, Rand(62, i));
                b.Add(new Vector3(x, 12.605f, z), new Vector3(0.025f, 0.012f, 0.35f + 0.25f * Rand(63, i)), Hay, Rand(64, i) * 180f);
            }
        }

        // ---- 空の牢屋 ----

        private static void Prison(TerrainSculpt.BoxBatch b, ForestMeshes m, ForestMeshes chains, float cx)
        {
            // 床と天井の切石の版、鉄のアングルと鋲、端の帯。
            Box(b, cx - 5f, cx + 5f, 27f, 27.6f, -1.96f, 3f, Ashlar, true);
            Box(b, cx - 4.4f, cx + 4.4f, 32.6f, 33.16f, -1.96f, 3f, Ashlar, true);
            Box(b, cx - 4.4f, cx + 4.4f, 33.16f, 33.2f, -1.9f, 3f, Lead);
            foreach ((float l, float r, float y0, float y1) in new[] { (cx - 5f, cx + 5f, 27f, 27.6f), (cx - 4.4f, cx + 4.4f, 32.6f, 33.2f) })
            {
                Box(b, l, r, y1 - 0.13f, y1, -2f, -1.94f, Iron);
                Box(b, l, r, y0, y0 + 0.13f, -2f, -1.94f, Iron);
                Box(b, l, l + 0.06f, y0, y1, -2f, 3.02f, Iron);
                Box(b, r - 0.06f, r, y0, y1, -2f, 3.02f, Iron);
                for (float x = l + 0.25f; x < r - 0.2f; x += 0.45f)
                {
                    Box(b, x - 0.035f, x + 0.035f, y1 - 0.1f, y1 - 0.03f, -2.03f, -2f, Iron);
                    Box(b, x - 0.035f, x + 0.035f, y0 + 0.03f, y0 + 0.1f, -2.03f, -2f, Iron);
                }
            }
            // 奥の壁（鉄格子の窓の穴をあける）。
            const float wallFront = 2.4f;
            const float wallBack = 3f;
            Box(b, cx - 5f, cx - 0.8f, 27.6f, 32.6f, wallFront, wallBack, Ashlar);
            Box(b, cx + 0.8f, cx + 5f, 27.6f, 32.6f, wallFront, wallBack, Ashlar);
            Box(b, cx - 0.8f, cx + 0.8f, 27.6f, 29.9f, wallFront, wallBack, Ashlar);
            Box(b, cx - 0.8f, cx + 0.8f, 31.5f, 32.6f, wallFront, wallBack, Ashlar);
            foreach (float x in new[] { -0.4f, 0f, 0.4f })
            {
                Box(b, cx + x - 0.035f, cx + x + 0.035f, 29.9f, 31.5f, 2.66f, 2.73f, Iron);
            }
            Box(b, cx - 0.8f, cx + 0.8f, 30.66f, 30.74f, 2.64f, 2.75f, Iron);
            // 手かせ（壁の輪の金具・鎖・輪）。
            foreach (float s in new[] { -1f, 1f })
            {
                float x = cx + s * 2.8f;
                Box(b, x - 0.12f, x + 0.12f, 30.05f, 30.29f, 2.36f, wallFront, Iron);
                for (int i = 0; i < 3; i++)
                {
                    LinkAt(m, new Vector3(x, 29.95f - i * 0.2f, 2.33f), i % 2 == 0, 0.45f);
                }
                var cuff = new List<Vector3>();
                for (int i = 0; i <= 14; i++)
                {
                    float a = i * Mathf.PI * 2f / 14f;
                    cuff.Add(new Vector3(x + Mathf.Cos(a) * 0.12f, 29.3f, 2.3f + Mathf.Sin(a) * 0.08f));
                }
                m.Tube(Iron, cuff, new[] { 0.03f }, 5, false);
            }
            // 床のわらと、隅の骨。
            for (int i = 0; i < 40; i++)
            {
                float x = Mathf.Lerp(cx - 4.2f, cx + 4.2f, Rand(71 + (int)cx, i));
                float z = Mathf.Lerp(1.4f, 2.38f, Rand(72 + (int)cx, i));
                b.Add(new Vector3(x, 27.607f, z), new Vector3(0.022f, 0.012f, 0.4f + 0.3f * Rand(73, i)), Hay, Rand(74 + (int)cx, i) * 180f);
            }
            float bx = cx + (cx < 0f ? 3.3f : -3.3f);
            Lathe(m, Bone, new Vector3(bx, 27.6f, 2.1f), new List<Vector2>
            {
                new Vector2(0f, 0f), new Vector2(0.1f, 0f), new Vector2(0.15f, 0.08f), new Vector2(0.17f, 0.2f), new Vector2(0.14f, 0.32f), new Vector2(0f, 0.36f),
            }, 12);
            Disc(m, Void, new Vector3(bx - 0.06f, 27.82f, 1.96f), 0.04f, 8);
            Disc(m, Void, new Vector3(bx + 0.06f, 27.82f, 1.96f), 0.04f, 8);
            foreach ((Vector3 a, Vector3 c) in new[] { (new Vector3(bx - 0.9f, 27.64f, 2.0f), new Vector3(bx - 0.25f, 27.64f, 2.25f)),
                (new Vector3(bx + 0.3f, 27.64f, 2.3f), new Vector3(bx + 0.85f, 27.64f, 1.95f)) })
            {
                m.Tube(Bone, new List<Vector3> { a, c }, new[] { 0.04f }, 6, false);
                Lathe(m, Bone, a - Vector3.up * 0.04f, Ball(0.06f), 8);
                Lathe(m, Bone, c - Vector3.up * 0.04f, Ball(0.06f), 8);
            }
            // 屋根の奥の角の輪の金具から空へ続く鎖。
            foreach (float s in new[] { -1f, 1f })
            {
                float x = cx + s * 4f;
                Lathe(m, Iron, new Vector3(x, 33.2f, 2.7f), new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.18f, 0f), new Vector2(0.14f, 0.12f), new Vector2(0f, 0.14f) }, 10);
                for (int i = 0; i < 30; i++)
                {
                    LinkAt(chains, new Vector3(x, 33.6f + i * 0.62f, 2.7f), i % 2 == 0, 1f);
                }
            }
        }

        // 鎖の輪 1 つ（縦に長い輪。face なら正面を向き、そうでなければ横を向く。scale は大きさ）。
        private static void LinkAt(ForestMeshes m, Vector3 center, bool face, float scale)
        {
            var path = new List<Vector3>();
            for (int i = 0; i <= 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                float x = Mathf.Cos(a) * 0.18f * scale;
                float y = (Mathf.Sin(a) * 0.18f + (Mathf.Sin(a) >= 0f ? 0.2f : -0.2f)) * scale;
                path.Add(center + (face ? new Vector3(x, y, 0f) : new Vector3(0f, y, x)));
            }
            m.Tube(Iron, path, new[] { 0.055f * scale }, 5, false);
        }

        // ---- 動く足場の見た目 ----

        /// <summary>
        /// 空飛ぶ棺のふた（六角形の棺〈肩の所がいちばん広い〉のふた。マホガニーの板・面取りの段・盛り上がった板・真鍮の十字と取っ手と鋲。
        /// 下の面は深紅のビロードの内張り）。縁の光（刺さる足場の印）はふたの形に合わせて回す。原点は足場の中心（4 × 0.5）。
        /// </summary>
        public static void CoffinLooks(StageDecor decor, Transform visual, PlatformSpec spec)
        {
            var m = new ForestMeshes(PartCount);
            float half = spec.Size.x * 0.5f;
            float bottom = -spec.Size.y * 0.5f;
            float top = spec.Size.y * 0.5f;
            // 頭の側（−x）・肩・足の側（+x）の半分の幅。
            List<Vector3> Hexagon(float inset, float y)
            {
                float head = -half + inset;
                float foot = half - inset;
                float shoulder = -half + 0.8f;
                return new List<Vector3>
                {
                    new Vector3(head, y, -(0.52f - inset)), new Vector3(shoulder, y, -(0.8f - inset)), new Vector3(foot, y, -(0.4f - inset)),
                    new Vector3(foot, y, 0.4f - inset), new Vector3(shoulder, y, 0.8f - inset), new Vector3(head, y, 0.52f - inset),
                };
            }
            void Band(List<Vector3> lower, List<Vector3> upper, int part)
            {
                for (int i = 0; i < lower.Count; i++)
                {
                    int j = (i + 1) % lower.Count;
                    Vector3 mid = (lower[i] + lower[j]) * 0.5f;
                    var outward = new Vector3(mid.x, 0f, mid.z);
                    m.Face(part, new List<Vector3> { lower[i], lower[j], upper[j], upper[i] }, outward);
                }
            }
            float slabTop = bottom + 0.3f;
            List<Vector3> baseLow = Hexagon(0f, bottom);
            List<Vector3> baseHigh = Hexagon(0f, slabTop);
            Band(baseLow, Hexagon(0f, bottom + 0.07f), Rim);
            Band(Hexagon(0f, bottom + 0.07f), Hexagon(0f, slabTop - 0.06f), Mahogany);
            Band(Hexagon(0f, slabTop - 0.06f), baseHigh, Rim);
            var under = new List<Vector3>(Hexagon(0.05f, bottom - 0.002f));
            m.Face(Velvet, under, Vector3.down);
            // 面取りの段と、盛り上がった板。
            Band(baseHigh, Hexagon(0.09f, slabTop + 0.07f), Mahogany);
            m.Face(Mahogany, Hexagon(0.09f, slabTop + 0.07f), Vector3.up);
            Band(Hexagon(0.15f, slabTop + 0.07f), Hexagon(0.2f, top), Mahogany);
            m.Face(Mahogany, Hexagon(0.2f, top), Vector3.up);
            // 真鍮の十字（頭の側寄り）と取っ手、縁の鋲。
            Cuboid(m, Brass, -1.5f, 0.9f, top, top + 0.02f, -0.07f, 0.07f);
            Cuboid(m, Brass, -1.07f, -0.83f, top, top + 0.02f, -0.36f, 0.36f);
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in new[] { -0.7f, 0.5f })
                {
                    float edge = Mathf.Lerp(0.8f, 0.4f, (x + half - 0.8f) / (2f * half - 0.8f));
                    Cuboid(m, Brass, x - 0.28f, x + 0.28f, bottom + 0.11f, bottom + 0.16f, s * (edge + 0.05f) - 0.025f, s * (edge + 0.05f) + 0.025f);
                }
            }
            foreach (Vector3 p in baseHigh)
            {
                Lathe(m, Brass, p + new Vector3(0f, -0.15f, 0f) + new Vector3(-p.x, 0f, -p.z).normalized * 0.01f, Ball(0.03f), 6);
            }
            GameObject go = m.Place(Stage, "ManorCoffin", visual, Parts(decor));
            go.transform.localPosition = Vector3.zero;
        }

        /// <summary>
        /// 鎖の昇降台（古い板を前後に張った床、下の 2 本の根太、正面の鼻隠しと鉄のアングル、上の鉄の帯とボルト、角の金具）。
        /// 原点は足場の中心（3.4 × 0.5）。
        /// </summary>
        public static void ChainLiftLooks(StageDecor decor, Transform visual, PlatformSpec spec)
        {
            var m = new ForestMeshes(PartCount);
            float hx = spec.Size.x * 0.5f;
            float hy = spec.Size.y * 0.5f;
            const int boards = 8;
            float width = spec.Size.x / boards;
            for (int i = 0; i < boards; i++)
            {
                float x0 = -hx + i * width + 0.012f;
                float lift = (Rand(81, i) - 0.5f) * 0.02f;
                Cuboid(m, Planks, x0, x0 + width - 0.024f, 0f, hy + lift - 0.01f, -1.98f, 1.98f);
            }
            foreach (float z in new[] { -1.4f, 1.4f })
            {
                Cuboid(m, Planks, -hx + 0.05f, hx - 0.05f, -hy, 0f, z - 0.16f, z + 0.16f);
                Cuboid(m, Iron, -hx + 0.02f, hx - 0.02f, hy - 0.01f, hy + 0.01f, z - 0.07f, z + 0.07f);
                for (float x = -hx + 0.25f; x < hx - 0.1f; x += 0.43f)
                {
                    Lathe(m, Iron, new Vector3(x, hy + 0.005f, z), Ball(0.035f), 6);
                }
            }
            Cuboid(m, Planks, -hx, hx, -hy, 0f, -2f, -1.86f);
            Cuboid(m, Iron, -hx, hx, -0.06f, 0f, -2.01f, -1.9f);
            foreach (float x in new[] { -hx, hx - 0.12f })
            {
                Cuboid(m, Iron, x, x + 0.12f, -hy, hy - 0.02f, -2.01f, -1.88f);
            }
            GameObject go = m.Place(Stage, "ManorChainLift", visual, Parts(decor));
            go.transform.localPosition = Vector3.zero;
        }

        /// <summary>
        /// 牢屋の格子（上へ開く落とし格子〈ポートカリス〉: 鍛鉄の角の縦棒、鋲で留めた平らな横の帯、下の端のとがった先）。正面からは
        /// 横の面を見る（奥行きの向きに並ぶ）。原点は足場の中心（0.6 × 5）。
        /// </summary>
        public static void PortcullisLooks(StageDecor decor, Transform visual, PlatformSpec spec)
        {
            var m = new ForestMeshes(PartCount);
            float hy = spec.Size.y * 0.5f;
            for (float z = -1.75f; z <= 1.76f; z += 0.5f)
            {
                Cuboid(m, Iron, -0.06f, 0.06f, -hy + 0.25f, hy, z - 0.06f, z + 0.06f);
                Lathe(m, Iron, new Vector3(0f, -hy, z), new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.085f, 0.25f), new Vector2(0f, 0.25f) }, 4);
            }
            foreach (float y in new[] { -hy + 0.7f, -0.1f, hy - 0.9f, hy - 0.12f })
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Cuboid(m, Iron, s * 0.06f - (s < 0f ? 0.05f : 0f), s * 0.06f + (s > 0f ? 0.05f : 0f), y - 0.1f, y + 0.1f, -1.9f, 1.9f);
                }
                for (float z = -1.75f; z <= 1.76f; z += 0.5f)
                {
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Lathe(m, Iron, new Vector3(s * 0.12f, y, z), Ball(0.035f), 6);
                    }
                }
            }
            GameObject go = m.Place(Stage, "ManorPortcullis", visual, Parts(decor));
            go.transform.localPosition = Vector3.zero;
        }

        // ---- 形の道具 ----

        // 上の面（x0〜x1・z0〜z1、高さ y + height）。
        private static void Top(ForestMeshes m, float x0, float x1, float z0, float z1, float y, Func<float, float, float> height, Func<float, float, int> part)
        {
            int nu = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 0.4f));
            int nv = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / 0.4f));
            m.Grid(nu, nv, (u, v) =>
            {
                float x = Mathf.Lerp(x0, x1, u);
                float z = Mathf.Lerp(z0, z1, v);
                return new Vector3(x, y + height(x, z), z);
            }, false, (u, v) => part(Mathf.Lerp(x0, x1, u), Mathf.Lerp(z0, z1, v)));
        }

        // 正面（x0〜x1・y0〜y1、奥行きは z(x, y)）。
        private static void Front(ForestMeshes m, float x0, float x1, float y0, float y1, int nu, int nv, Func<float, float, float> z, Func<float, float, int> part)
        {
            m.Grid(Mathf.Max(1, nu), Mathf.Max(1, nv), (u, v) =>
            {
                float x = Mathf.Lerp(x0, x1, u);
                float y = Mathf.Lerp(y0, y1, v);
                return new Vector3(x, y, z(x, y));
            }, false, (u, v) => part(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v)));
        }

        // 下の面（y + height。height は上へだけ）。
        private static void Bottom(ForestMeshes m, float x0, float x1, float z0, float z1, float y, Func<float, float, float> height, int part)
        {
            int nu = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 0.5f));
            int nv = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / 0.5f));
            m.Grid(part, nu, nv, (u, v) =>
            {
                float x = Mathf.Lerp(x0, x1, u);
                float z = Mathf.Lerp(z0, z1, v);
                return new Vector3(x, y + height(x, z), z);
            }, true);
        }

        // 横の面（x の位置、y0〜y1・z0〜z1。outwardPositive なら +x を向く）。
        private static void Side(ForestMeshes m, float x, float y0, float y1, float z0, float z1, bool outwardPositive, int part)
        {
            m.Face(part, new List<Vector3> { new Vector3(x, y0, z0), new Vector3(x, y1, z0), new Vector3(x, y1, z1), new Vector3(x, y0, z1) },
                outwardPositive ? Vector3.right : Vector3.left);
        }

        // 繰形の断面（profile は〈z, y〉。奥の上から手前を回って奥の下へ）を x0〜x1 へ押し出す。両端は断面の面。part は区間の番号から。
        private static void Extrude(ForestMeshes m, IList<Vector2> profile, float x0, float x1, Func<int, int> part)
        {
            int n = profile.Count - 1;
            m.Grid(n, 1, (u, v) =>
            {
                Vector2 p = profile[Mathf.RoundToInt(u * n)];
                return new Vector3(Mathf.Lerp(x0, x1, v), p.y, p.x);
            }, false, (u, v) => part(Mathf.Clamp(Mathf.FloorToInt(u * n), 0, n - 1)));
            Vector2 center = Vector2.zero;
            foreach (Vector2 p in profile)
            {
                center += p;
            }
            center /= profile.Count;
            foreach (float x in new[] { x0, x1 })
            {
                var loop = new List<Vector3> { new Vector3(x, center.y, center.x) };
                foreach (Vector2 p in profile)
                {
                    loop.Add(new Vector3(x, p.y, p.x));
                }
                loop.Add(loop[1]);
                m.Face(part(1), loop, x == x0 ? Vector3.left : Vector3.right);
            }
        }

        // 角の丸い前の縁の板（キッチンの天板と同じ作り）。
        private static void Slab(ForestMeshes m, int part, float x0, float x1, float y0, float y1, float zFront, float zBack, float r)
        {
            var profile = new List<Vector2> { new Vector2(zBack, y1), new Vector2(zFront + r, y1) };
            for (int i = 1; i <= 5; i++)
            {
                float a = Mathf.Lerp(90f, 180f, i / 5f) * Mathf.Deg2Rad;
                profile.Add(new Vector2(zFront + r + Mathf.Cos(a) * r, y1 - r + Mathf.Sin(a) * r));
            }
            profile.Add(new Vector2(zFront, y0));
            profile.Add(new Vector2(zBack, y0));
            Extrude(m, profile, x0, x1, s => part);
        }

        // 輪郭（x・y の凸の形）を z0〜z1 の厚さの板にする（墓石）。
        private static void Plate(ForestMeshes m, int part, List<Vector2> outline, float z0, float z1)
        {
            var front = new List<Vector3>();
            var back = new List<Vector3>();
            foreach (Vector2 p in outline)
            {
                front.Add(new Vector3(p.x, p.y, z0));
                back.Add(new Vector3(p.x, p.y, z1));
            }
            m.Face(part, front, Vector3.back);
            m.Face(part, back, Vector3.forward);
            Vector2 center = Vector2.zero;
            foreach (Vector2 p in outline)
            {
                center += p;
            }
            center /= outline.Count;
            for (int i = 0; i < outline.Count; i++)
            {
                int j = (i + 1) % outline.Count;
                Vector2 mid = (outline[i] + outline[j]) * 0.5f - center;
                m.Face(part, new List<Vector3> { front[i], front[j], back[j], back[i] }, new Vector3(mid.x, mid.y, 0f));
            }
        }

        // 正面を向いた円（楕円なら squash で縦を縮める）。
        private static void Disc(ForestMeshes m, int part, Vector3 center, float radius, int sides, float squash = 1f)
        {
            var loop = new List<Vector3>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                loop.Add(center + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * squash, 0f));
            }
            m.Face(part, loop, Vector3.back);
        }

        // 回転体（profile は〈半径, 高さ〉。下の真ん中から外を回って上の真ん中へ）。
        private static void Lathe(ForestMeshes m, int part, Vector3 center, IList<Vector2> profile, int sides)
        {
            int n = profile.Count - 1;
            m.Grid(part, sides, n, (u, v) =>
            {
                Vector2 p = profile[Mathf.RoundToInt(v * n)];
                float a = u * Mathf.PI * 2f;
                return center + new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x);
            }, false);
        }

        private static List<Vector2> Ball(float r)
        {
            var profile = new List<Vector2>();
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(-90f, 90f, i / 8f) * Mathf.Deg2Rad;
                profile.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            return profile;
        }

        // 小さな箱（網の 6 面）。
        private static void Cuboid(ForestMeshes m, int part, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            m.Face(part, new List<Vector3> { P(x0, y0, z0), P(x1, y0, z0), P(x1, y1, z0), P(x0, y1, z0) }, Vector3.back);
            m.Face(part, new List<Vector3> { P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1) }, Vector3.forward);
            m.Face(part, new List<Vector3> { P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1) }, Vector3.up);
            m.Face(part, new List<Vector3> { P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1) }, Vector3.down);
            m.Face(part, new List<Vector3> { P(x0, y0, z0), P(x0, y1, z0), P(x0, y1, z1), P(x0, y0, z1) }, Vector3.left);
            m.Face(part, new List<Vector3> { P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1) }, Vector3.right);
        }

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

        // 場所から決まる 0〜1 の数（decor.Random を使わない）。
        private static float Rand(int seed, int index)
        {
            unchecked
            {
                uint h = (uint)(seed * 73856093) ^ (uint)(index * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        // ---- 材質（光るもののほかは Airerage/TerrainRock。写真の絵は世界の位置から投影する） ----

        private static Material[] Parts(StageDecor decor)
        {
            var parts = new Material[PartCount];
            string soil = TerrainSculpt.Photos.Soil;
            string rock = TerrainSculpt.Photos.Rock;
            string grass = TerrainSculpt.Photos.Grass;
            string stone = TerrainSculpt.Photos.MossyStoneWall;
            string concrete = TerrainSculpt.Photos.Concrete;
            string planks = TerrainSculpt.Photos.OldPlanks;
            // 地面（芝・黒い土・赤茶の下層土・岩）。
            parts[Turf] = Surface(decor, "ManorTurf", new Color(0.2f, 0.25f, 0.15f), new Color(0.12f, 0.15f, 0.09f), new Color(0.22f, 0.27f, 0.16f), grass, 0.35f, 0.8f, 0.1f);
            parts[Soil] = Surface(decor, "ManorSoil", new Color(0.27f, 0.2f, 0.15f), new Color(0.17f, 0.12f, 0.09f), new Color(0.29f, 0.22f, 0.16f), soil, 0.3f, 0.8f, 0.05f);
            parts[Clay] = Surface(decor, "ManorSubsoil", new Color(0.4f, 0.27f, 0.17f), new Color(0.28f, 0.19f, 0.12f), new Color(0.42f, 0.29f, 0.18f), soil, 0.3f, 0.6f, 0.05f);
            parts[Rock] = Surface(decor, "ManorBedrock", new Color(0.32f, 0.3f, 0.32f), new Color(0.2f, 0.18f, 0.2f), new Color(0.34f, 0.32f, 0.33f), rock, 0.2f, 0.85f, 0.1f);
            // 石（苔むした切石・明るい切石の隅石と繰形・地衣類）。
            parts[Ashlar] = Surface(decor, "ManorAshlar", new Color(0.44f, 0.44f, 0.42f), new Color(0.3f, 0.31f, 0.28f), new Color(0.46f, 0.46f, 0.43f), stone, 0.33f, 0.85f, 0.15f);
            parts[Dressing] = Surface(decor, "ManorDressedStone", new Color(0.56f, 0.55f, 0.52f), new Color(0.42f, 0.41f, 0.38f), new Color(0.58f, 0.57f, 0.53f), stone, 0.6f, 0.45f, 0.2f);
            parts[Lichen] = Surface(decor, "ManorLichen", new Color(0.58f, 0.62f, 0.44f), new Color(0.46f, 0.5f, 0.34f), new Color(0.6f, 0.64f, 0.45f), concrete, 2f, 0.3f, 0.05f);
            parts[Brick] = Surface(decor, "ManorBrick", new Color(0.44f, 0.31f, 0.28f), new Color(0.3f, 0.2f, 0.18f), new Color(0.46f, 0.33f, 0.29f), TerrainSculpt.Photos.DarkBrick, 0.45f, 0.85f, 0.15f);
            parts[Lead] = Surface(decor, "ManorLead", new Color(0.3f, 0.32f, 0.36f), new Color(0.24f, 0.25f, 0.29f), new Color(0.33f, 0.35f, 0.39f), concrete, 0.6f, 0.3f, 0.5f);
            parts[Slate] = Surface(decor, "ManorRoofSlate", new Color(0.3f, 0.3f, 0.34f), new Color(0.2f, 0.2f, 0.24f), new Color(0.32f, 0.32f, 0.36f), TerrainSculpt.Photos.RoofSlates, 0.4f, 0.8f, 0.3f);
            // 木（古い板・赤い納屋の板・白っぽい縁の板・枯れ木の幹）。
            parts[Planks] = Surface(decor, "ManorOldPlanks", new Color(0.42f, 0.36f, 0.3f), new Color(0.3f, 0.25f, 0.2f), new Color(0.45f, 0.38f, 0.31f), planks, 0.4f, 0.85f, 0.1f);
            parts[BarnRed] = Surface(decor, "ManorBarnRed", new Color(0.52f, 0.17f, 0.12f), new Color(0.36f, 0.11f, 0.08f), new Color(0.54f, 0.18f, 0.13f), planks, 0.4f, 0.8f, 0.1f);
            parts[Trim] = Surface(decor, "ManorBarnTrim", new Color(0.6f, 0.58f, 0.54f), new Color(0.45f, 0.43f, 0.4f), new Color(0.62f, 0.6f, 0.56f), planks, 0.4f, 0.6f, 0.1f);
            parts[Bark] = Surface(decor, "ManorDeadBark", new Color(0.38f, 0.35f, 0.34f), new Color(0.22f, 0.2f, 0.2f), new Color(0.4f, 0.37f, 0.35f), TerrainSculpt.Photos.MapleBark, 0.6f, 0.9f, 0.1f);
            parts[Mahogany] = Surface(decor, "ManorCoffinWood", new Color(0.34f, 0.14f, 0.1f), new Color(0.22f, 0.08f, 0.06f), new Color(0.36f, 0.15f, 0.1f), planks, 0.5f, 0.6f, 0.55f);
            // 金属（鍛鉄・真鍮・鐘の青銅）。
            parts[Iron] = Surface(decor, "ManorIron", new Color(0.15f, 0.15f, 0.16f), new Color(0.09f, 0.09f, 0.1f), new Color(0.17f, 0.17f, 0.18f), concrete, 1f, 0.25f, 0.6f);
            parts[Brass] = Surface(decor, "ManorBrass", new Color(0.66f, 0.5f, 0.25f), new Color(0.48f, 0.35f, 0.15f), new Color(0.7f, 0.54f, 0.28f), concrete, 1f, 0.1f, 0.9f);
            parts[Bronze] = Surface(decor, "ManorBellBronze", new Color(0.42f, 0.32f, 0.18f), new Color(0.3f, 0.22f, 0.12f), new Color(0.45f, 0.34f, 0.2f), concrete, 1f, 0.2f, 0.8f);
            // ほか（干し草・暗がり・ビロード・麻縄・モルタル・骨・素焼き）。
            parts[Hay] = Surface(decor, "ManorHay", new Color(0.66f, 0.55f, 0.3f), new Color(0.5f, 0.41f, 0.2f), new Color(0.7f, 0.58f, 0.32f), concrete, 2f, 0.3f, 0.1f);
            parts[Void] = Surface(decor, "ManorDarkRecess", new Color(0.03f, 0.025f, 0.04f), new Color(0.03f, 0.025f, 0.04f), new Color(0.03f, 0.025f, 0.04f), concrete, 1f, 0f, 0f);
            parts[Velvet] = Surface(decor, "ManorVelvet", new Color(0.42f, 0.05f, 0.09f), new Color(0.28f, 0.03f, 0.06f), new Color(0.44f, 0.06f, 0.1f), concrete, 1.5f, 0.2f, 0.2f);
            parts[Rope] = Surface(decor, "ManorRope", new Color(0.52f, 0.43f, 0.3f), new Color(0.38f, 0.3f, 0.2f), new Color(0.54f, 0.45f, 0.32f), planks, 2f, 0.6f, 0.05f);
            parts[Mortar] = Surface(decor, "ManorMortar", new Color(0.36f, 0.35f, 0.34f), new Color(0.26f, 0.25f, 0.24f), new Color(0.38f, 0.37f, 0.36f), concrete, 1f, 0.4f, 0.1f);
            parts[Bone] = Surface(decor, "ManorBone", new Color(0.74f, 0.7f, 0.6f), new Color(0.6f, 0.56f, 0.46f), new Color(0.76f, 0.72f, 0.62f), concrete, 2f, 0.25f, 0.3f);
            parts[Terracotta] = Surface(decor, "ManorChimneyPot", new Color(0.52f, 0.28f, 0.18f), new Color(0.38f, 0.19f, 0.12f), new Color(0.54f, 0.3f, 0.2f), concrete, 1f, 0.4f, 0.15f);
            // 光る物（時計の文字盤は館の窓と同じ紫）と、刺さる足場の縁の光（ふたの形に回す）。
            parts[Glow] = Emissive("ManorClockGlow", new Color(0.68f, 0.23f, 1f), 2.2f, decor.Folder);
            parts[Rim] = decor.Unlit("PlatformRim", SandboxWireSceneBuilder.AttachableGlowColor);
            return parts;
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
