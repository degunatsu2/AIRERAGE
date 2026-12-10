using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 路地裏と下水道（BACK ALLEY）の足場と小物の模型（2026-12-10。古いステージの足場と小物を秋の森とからくり屋敷の質感に上げる
    /// 第 10 弾。docs/16 6.30 に調べたことと出典）。地形の箱の見た目は外し（当たりとオレンジの縁は残る）、実物の作りから作る:
    /// - 通り: 生活道路の舗装の構成（表層 5cm・基層・粒度調整砕石の上層路盤とクラッシャランの下層路盤・路床の土）を手前の断面に見せ、
    ///   その下は下水道の箱形の暗渠（鉄筋コンクリートの頂版。下の面は型枠の目地と白華〈エフロレッセンス〉、コンクリートのつらら）。
    ///   断面の土には家へ引き込む給水管（青）とガス管（黄）の切り口。路面はアスファルトの写真の絵に、掘り返した跡の継ぎはぎ、
    ///   路側帯の白線、消火栓の蓋と黄色の枠、仕切弁の蓋。奥は U 字溝の蓋の帯とコンクリート平板の土間。
    /// - 下水道の通路: 濡れたコンクリートの床と伸縮目地。
    /// - 左の居酒屋: 1 階は柱と下見板張り、出格子の窓、格子の引き戸と暖簾、赤ちょうちん、お品書きの行灯、置き看板とビールケース、
    ///   電気とガスのメーター。トタンの波板の庇（方杖・軒樋・竪樋）。2・3 階はモルタルの壁にアルミサッシの窓（水切り・面格子・カーテン）、
    ///   袖看板、屋上の笠木。右の壁の奥に室外機（左の路地の風 AirConWest の吹き出し）。
    /// - 給水タンク: FRP のパネルタンク（1m の枠の膨らんだ板・フランジとボルト）を H 形鋼の架台に載せる。
    /// - テントの庇: 赤白の縞の帆布、正面のスカラップの垂れ、下の折りたたみの腕、奥の壁の巻き取りの箱。
    /// - 右のアパート: 二丁掛タイルの壁、各階のスラブの小口の帯、アルミサッシの窓、1 階の面格子と玄関（ガラスの扉・庇・集合ポスト）、
    ///   壁掛けの室外機、屋上の笠木・塔屋・BS アンテナ。左の壁の奥に室外機（右の路地の風 AirConEast の吹き出し）。
    /// - 鉄の踊り場: 縞鋼板の床、溝形鋼の縁、奥の手すりと、奥へ上る鉄骨の外階段。
    /// - 渡り廊下: プレートガーダー（ウェブ・上下のフランジ・補剛材・添え板とボルト）、奥の柱と手すり、下の灯り。
    /// - 屋上の広告塔: グレーチングの点検通路、投光器、奥の看板の面（文字のない模様）と鉄骨の骨組み。
    /// - 電柱: コンクリート柱（先細り）、足場ボルト、腕金と高圧のピン碍子、低圧のラックとがいし、防犯灯、番号札、巻き看板、支線と
    ///   黄色の支線ガード。柱上変圧器は奥の電柱（遊ぶ面の外へ張り出すため）。
    /// - 屋上のアンテナ: 地デジの八木アンテナ 2 段（ブームを奥行きの向きにして素子を当たりの幅に収める）、マスト、支線。
    /// - 自販機コーナー: 自販機 3 台（照明の看板・見本の缶とペットボトル・値段の表示とボタン・硬貨と紙幣の口・取り出し口）と、
    ///   上の折板の屋根（当たりの上の面）と柱。
    /// - たばこ屋: 下見板の壁、カウンターとガラスの引き違い窓、明るい陳列（たばこの箱）、赤電話、ガラス戸、シャッターボックス、
    ///   錆びたトタンの屋根と垂木・鼻隠しの琺瑯の看板、丸型の郵便ポスト。
    /// 模型は遊ぶ面の当たり（x・y）の外に出さない（正面は z −2.0 付近、上の面は当たりの上の面。手前〈z が −2 より手前〉へは出てよい）。
    /// 遊ぶ面の奥（z が 2.4 より奥）は背景として当たりの外へ出てよい。雑音は場所から決まる（decor.Random を使わない。ほかの飾りの
    /// 並びを変えない）。
    /// </summary>
    internal static class AlleyStructures
    {
        private const string Stage = "Alley";

        // 部分（材質）の番号。どの網も同じ並びの材質を持つ（使わない部分は空）。
        private const int Asphalt = 0;
        private const int Patch = 1;
        private const int Paint = 2;
        private const int Curb = 3;
        private const int Pavers = 4;
        private const int Gravel = 5;
        private const int Earth = 6;
        private const int Culvert = 7;
        private const int SewerConcrete = 8;
        private const int Lime = 9;
        private const int GasPipe = 10;
        private const int WaterPipe = 11;
        private const int Mortar = 12;
        private const int Clapboard = 13;
        private const int Timber = 14;
        private const int Aluminum = 15;
        private const int Glass = 16;
        private const int Galvanized = 17;
        private const int Rusty = 18;
        private const int Tile = 19;
        private const int SlabEdge = 20;
        private const int Steel = 21;
        private const int Checker = 22;
        private const int Frp = 23;
        private const int CanvasRed = 24;
        private const int CanvasWhite = 25;
        private const int PoleConcrete = 26;
        private const int Porcelain = 27;
        private const int Yellow = 28;
        private const int Black = 29;
        private const int VendRed = 30;
        private const int VendWhite = 31;
        private const int VendBlue = 32;
        private const int Void = 33;
        private const int Noren = 34;
        private const int WindowGlow = 35;
        private const int ShopGlow = 36;
        private const int LanternGlow = 37;
        private const int SignGlow = 38;
        private const int VendGlow = 39;
        private const int LedGlow = 40;
        private const int BoardMagenta = 41;
        private const int BoardCyan = 42;
        private const int FloodGlow = 43;
        private const int PartCount = 44;

        // 地形の正面（遊ぶ面の手前の面）と、通りと下水道を見せる横の範囲（撃破の線の外まで地続き）。
        private const float Face = -2f;
        private const float Reach = 152f;
        // 通りの奥行き: アスファルト、U 字溝の蓋の帯、店の前の土間（奥の店の並びの正面 z 3.5 の下まで）。
        private const float AsphaltBack = 2.3f;
        private const float GutterBack = 2.95f;
        private const float FrontageBack = 3.6f;
        // 遊ぶ面の建物の奥（奥の店の並びの正面）。
        private const float BuildingBack = 3.5f;

        // 電柱の芯の奥行きと、碍子の上（電線の掛かる所。AlleyDecor.Wires が使う）と、碍子の横の位置（柱の芯から）。
        private const float PoleZ = -1.75f;
        internal const float InsulatorTop = 10.29f;
        internal const float InsulatorZ = -1.955f;
        internal static readonly float[] InsulatorOffsets = { -1.3f, -0.45f, 0.45f, 1.3f };
        // 低圧のラックの真ん中のがいし（店へ引き込む線の掛かる所）。
        internal const float RackY = 8.97f;
        internal const float RackZ = -2.04f;

        // 通りの手前の断面の層（上・下・部分・へこみの深さ）。
        private static readonly (float Top, float Bottom, int Part, float Recess)[] Layers =
        {
            (0f, -0.05f, Asphalt, 0f),
            (-0.05f, -0.12f, Patch, 0f),
            (-0.12f, -0.55f, Gravel, 0.025f),
            (-0.55f, -1.75f, Earth, 0.035f),
            (-1.75f, -2.5f, Culvert, 0f),
        };

        public static void Dress(StageDecor decor)
        {
            HideTerrain(decor);
            var root = new GameObject("AlleyModels").transform;
            root.SetParent(decor.Root, false);
            Material[] parts = Parts(decor);

            var ground = new ForestMeshes(PartCount);
            var groundBits = new TerrainSculpt.BoxBatch(PartCount);
            var buildings = new TerrainSculpt.BoxBatch(PartCount);
            var faces = new ForestMeshes(PartCount);
            var fittings = new TerrainSculpt.BoxBatch(PartCount);
            var round = new ForestMeshes(PartCount);

            Street(ground, groundBits);
            SewerWalkway(ground, groundBits);
            Bar(buildings, faces, fittings, round);
            WaterTank(buildings, faces, fittings, round);
            Awning(faces, fittings);
            Apartment(buildings, faces, fittings, round);
            Landing(buildings, ground, fittings);
            Skybridge(buildings, ground, fittings);
            Billboard(buildings, faces, fittings);
            foreach (float x in new[] { -12f, 12f })
            {
                Pole(fittings, round, x);
            }
            foreach (float x in new[] { -18f, 18f })
            {
                Transformer(fittings, round, x);
            }
            Antenna(fittings, round);
            Vending(buildings, faces, fittings, round);
            Kiosk(buildings, faces, fittings, round);

            ground.Place(Stage, "AlleyModelGround", root, parts);
            Place(groundBits, decor, root, "AlleyModelGroundBits", parts);
            Place(buildings, decor, root, "AlleyModelBuildings", parts);
            faces.Place(Stage, "AlleyModelFaces", root, parts);
            Place(fittings, decor, root, "AlleyModelFittings", parts);
            round.Place(Stage, "AlleyModelRoundParts", root, parts);
        }

        // 地形の箱の見た目を外す（当たりとオレンジの縁は残る）。模型の印として、名前 + "Model" の空の物体を置く（StageDressing は
        // ブロックを作らない。ほかの作り直したステージと同じ決まり）。
        private static void HideTerrain(StageDecor decor)
        {
            GameObject terrain = GameObject.Find("Terrain");
            if (terrain == null)
            {
                throw new InvalidOperationException("路地裏の地形（Terrain）が見つからない");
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

        // ---- 通り（舗装・断面・下水道の天井） ----

        private static void Street(ForestMeshes m, TerrainSculpt.BoxBatch b)
        {
            float half = AlleyStage.Hole * 0.5f;
            var holes = new List<float>(AlleyStage.ManholeXs);
            holes.Sort();
            // 通りの区間（マンホールの溝のほかの所）。
            var spans = new List<(float X0, float X1)>();
            float start = -Reach;
            foreach (float h in holes)
            {
                spans.Add((start, h - half));
                start = h + half;
            }
            spans.Add((start, Reach));
            float top = AlleyStage.Street;
            float under = AlleyStage.StreetUnder;
            float back = AlleyStage.BackWall;
            foreach ((float x0, float x1) in spans)
            {
                Flat(m, Asphalt, x0, x1, Face, AsphaltBack, top);
                foreach (var layer in Layers)
                {
                    float y0 = layer.Bottom, y1 = layer.Top, recess = layer.Recess;
                    int nu = Mathf.CeilToInt((x1 - x0) / 0.5f);
                    int nv = Mathf.Max(1, Mathf.CeilToInt((y1 - y0) / 0.15f));
                    Front(m, x0, x1, y0, y1, nu, nv,
                        (x, y) => Face + recess * TerrainSculpt.Fbm(x * 1.6f, y * 1.6f, 7, 3) * Mathf.Sin(Mathf.PI * (y - y0) / (y1 - y0)),
                        (x, y) => layer.Part);
                }
                Bottom(m, x0, x1, Face, back, under, (x, z) => 0f, SewerConcrete);
            }
            // マンホールの溝: 丸い穴の手前と奥の路面（受け枠が角を隠す）、溝の左右と奥の断面、下水道の天井。
            float lid = half - 0.02f;
            foreach (float h in holes)
            {
                float x0 = h - half, x1 = h + half;
                Flat(m, Asphalt, x0, x1, Face, -lid, top);
                Flat(m, Asphalt, x0, x1, lid, AsphaltBack, top);
                // 穴の手前の路面の板の厚み（表層と基層の小口と、その下の面）。
                Front(m, x0, x1, Layers[1].Bottom, top, 4, 2, (x, y) => Face, (x, y) => y > Layers[0].Bottom ? Asphalt : Patch);
                Bottom(m, x0, x1, Face, -lid, Layers[1].Bottom, (x, z) => 0f, Patch);
                Bottom(m, x0, x1, Face, -lid, under, (x, z) => 0f, SewerConcrete);
                Bottom(m, x0, x1, lid, back, under, (x, z) => 0f, SewerConcrete);
                foreach (var layer in Layers)
                {
                    Side(m, x0, layer.Bottom, layer.Top, Face, 2f, true, layer.Part);
                    Side(m, x1, layer.Bottom, layer.Top, Face, 2f, false, layer.Part);
                    Front(m, x0, x1, layer.Bottom, layer.Top, 2, 1, (x, y) => 2f, (x, y) => layer.Part);
                }
            }
            // U 字溝の蓋の帯（蓋は AlleyDecor.Street の Gutter）と、店の前のコンクリート平板の土間。
            Flat(m, Curb, -Reach, Reach, AsphaltBack, GutterBack, top);
            Flat(m, Pavers, -Reach, Reach, GutterBack, FrontageBack, top);
            // 路側帯の白線。
            Flat(m, Paint, -Reach, Reach, 1.55f, 1.7f, top + 0.003f);
            // 掘り返した跡の継ぎはぎ（水道やガスの工事で道を横切って掘り、埋め戻して舗装し直した帯）。
            int index = 0;
            for (float x = -Reach + 4f; x < Reach - 4f; index++)
            {
                float width = 0.7f + Rand(11, index) * 0.9f;
                bool nearHole = holes.Exists(h => Mathf.Abs(h - x) < 2.6f);
                if (!nearHole)
                {
                    bool across = Rand(13, index) < 0.55f;
                    float far = across ? AsphaltBack : Face + 1.2f + Rand(14, index) * 1.6f;
                    Flat(m, Patch, x - width * 0.5f, x + width * 0.5f, Face, far, top + 0.002f);
                }
                x += 6f + Rand(12, index) * 9f;
            }
            // 消火栓の蓋（鋳鉄の丸い蓋と、路面の黄色の枠）と、仕切弁の四角い小さな蓋。
            foreach (Vector2 p in new[] { new Vector2(-15.5f, -0.6f), new Vector2(25.5f, 0.9f), new Vector2(-58f, 0.4f), new Vector2(55f, -0.5f) })
            {
                DiscUp(m, Steel, new Vector3(p.x, top + 0.004f, p.y), 0.3f, 24);
                DiscUp(m, Galvanized, new Vector3(p.x, top + 0.005f, p.y), 0.2f, 20);
                DiscUp(m, Steel, new Vector3(p.x, top + 0.006f, p.y), 0.06f, 10);
                float hx = 0.65f, hz = 0.5f, t = 0.08f;
                Flat(m, Yellow, p.x - hx, p.x + hx, p.y - hz, p.y - hz + t, top + 0.003f);
                Flat(m, Yellow, p.x - hx, p.x + hx, p.y + hz - t, p.y + hz, top + 0.003f);
                Flat(m, Yellow, p.x - hx, p.x - hx + t, p.y - hz + t, p.y + hz - t, top + 0.003f);
                Flat(m, Yellow, p.x + hx - t, p.x + hx, p.y - hz + t, p.y + hz - t, top + 0.003f);
            }
            foreach (Vector2 p in new[] { new Vector2(8.5f, 1.1f), new Vector2(-34f, -1.2f), new Vector2(-70f, 0.9f), new Vector2(66f, 1.2f) })
            {
                Flat(m, Steel, p.x - 0.15f, p.x + 0.15f, p.y - 0.15f, p.y + 0.15f, top + 0.004f);
                Flat(m, Galvanized, p.x - 0.1f, p.x + 0.1f, p.y - 0.1f, p.y + 0.1f, top + 0.005f);
            }
            // 断面の土の中の、家へ引き込む給水管（青いポリエチレン管）とガス管（黄色のポリエチレン管）と、下水の取付管（灰色）の切り口。
            index = 0;
            for (float x = -78f; x < 78f; index++)
            {
                if (!holes.Exists(h => Mathf.Abs(h - x) < 1.6f))
                {
                    Pipe(m, WaterPipe, new Vector2(x, -0.95f), 0.045f);
                    Pipe(m, GasPipe, new Vector2(x + 0.4f + Rand(21, index) * 0.3f, -0.74f), 0.038f);
                    if (Rand(22, index) < 0.4f)
                    {
                        Pipe(m, Curb, new Vector2(x - 0.6f, -1.38f), 0.08f);
                    }
                }
                x += 5f + Rand(23, index) * 4f;
            }
            // 下水道の天井（暗渠の頂版の下の面）: 型枠の目地（板の幅 1.8m ごとと、奥行きの真ん中）、目地からにじむ白華、コンクリートのつらら。
            index = 0;
            for (float x = -Reach + 1.8f; x < Reach; x += 1.8f, index++)
            {
                if (holes.Exists(h => Mathf.Abs(h - x) < half + 0.1f))
                {
                    continue;
                }
                b.Add(new Vector3(x, under - 0.004f, (Face + back) * 0.5f), new Vector3(0.02f, 0.008f, back - Face), Black, 0f, true);
                if (Rand(31, index) < 0.45f)
                {
                    float length = 0.5f + Rand(32, index) * 1.8f;
                    float z = Mathf.Clamp(Face + 0.3f + Rand(33, index) * 3.5f, Face + length * 0.5f, back - length * 0.5f);
                    b.Add(new Vector3(x + 0.06f, under - 0.005f, z), new Vector3(0.1f + Rand(34, index) * 0.2f, 0.006f, length), Lime, 0f, true);
                }
                if (Mathf.Abs(x) < 64f && Rand(35, index) < 0.6f)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        float length = 0.04f + Rand(36, index * 3 + k) * 0.12f;
                        float z = Face + 0.4f + Rand(37, index * 3 + k) * 3.6f;
                        Lathe(m, Lime, new Vector3(x + (Rand(38, index * 3 + k) - 0.5f) * 0.05f, under, z), new[]
                        {
                            new Vector2(0f, -length), new Vector2(0.004f, -length + 0.008f), new Vector2(0.007f, -length * 0.5f), new Vector2(0.012f, -0.006f),
                            new Vector2(0.018f, 0f), new Vector2(0f, 0f),
                        }, 6);
                    }
                }
            }
            foreach ((float x0, float x1) in spans)
            {
                b.Add(new Vector3((x0 + x1) * 0.5f, under - 0.004f, 0.2f), new Vector3(x1 - x0, 0.008f, 0.02f), Black, 0f, true);
            }
        }

        // 断面の管の切り口（色の輪と、暗い中）。
        private static void Pipe(ForestMeshes m, int part, Vector2 center, float radius)
        {
            Disc(m, part, new Vector3(center.x, center.y, Face - 0.004f), radius, 14);
            Disc(m, Void, new Vector3(center.x, center.y, Face - 0.006f), radius * 0.7f, 12);
        }

        // ---- 下水道の通路の床 ----

        private static void SewerWalkway(ForestMeshes m, TerrainSculpt.BoxBatch b)
        {
            float floor = AlleyStage.Floor;
            float reach = AlleyStage.Reach;
            float inner = 14f;
            foreach (float side in new[] { -1f, 1f })
            {
                // 地形の奥の端（z 2）から奥の壁（z 2.4）の床は AlleyDecor.Sewer が ±80 まで作る。その外は奥の壁まで。
                (float a, float c) = Mirror(inner, reach, side);
                Flat(m, SewerConcrete, a, c, Face - 0.1f, 2f, floor);
                (a, c) = Mirror(reach, Reach, side);
                Flat(m, SewerConcrete, a, c, Face - 0.1f, AlleyStage.BackWall, floor);
                // 伸縮目地（3m ごと）と、奥の縁の排水の溝。
                for (float x = inner + 3f; x < Reach; x += 3f)
                {
                    b.Add(new Vector3(side * x, floor + 0.0015f, (Face - 0.1f + 2f) * 0.5f), new Vector3(0.025f, 0.003f, 4.1f), Black);
                }
                (a, c) = Mirror(inner + 0.3f, Reach, side);
                b.Add(new Vector3((a + c) * 0.5f, floor + 0.002f, 1.68f), new Vector3(c - a, 0.004f, 0.14f), Void);
            }
        }

        private static (float, float) Mirror(float x0, float x1, float side)
        {
            float a = side * x0, c = side * x1;
            return (Mathf.Min(a, c), Mathf.Max(a, c));
        }

        // ---- 左の居酒屋（BarWest: x −50〜−38、y 0〜10） ----

        private static void Bar(TerrainSculpt.BoxBatch b, ForestMeshes m, TerrainSculpt.BoxBatch f, ForestMeshes r)
        {
            const float L = -50f, R = -38f;
            const float wall = -1.85f;
            const float lintel = 3.05f;
            float back = BuildingBack;
            // 1 階: 柱（角の柱と、窓と戸の間の柱）。
            foreach ((float x0, float x1) in new[] { (L, L + 0.15f), (-48.8f, -48.65f), (-44.5f, -44.35f), (-43.45f, -43.3f), (-39.7f, -39.55f), (R - 0.15f, R) })
            {
                Box(b, x0, x1, 0f, 2.75f, -1.95f, back, Timber);
            }
            // 下見板張りの壁（板の下の縁が少し出る）。
            foreach ((float x0, float x1) in new[] { (L + 0.15f, -48.8f), (-44.35f, -43.45f), (-39.55f, R - 0.15f) })
            {
                Box(b, x0, x1, 0f, 2.75f, -1.8f, back, Clapboard);
                for (float y = 0.4f; y < 2.7f; y += 0.21f)
                {
                    Box(f, x0, x1, y - 0.025f, y, -1.83f, -1.8f, Clapboard);
                }
            }
            // 足もとの水切りのコンクリート。
            Box(b, L, R, 0f, 0.22f, -1.9f, back, Curb);
            // 出格子の窓（x −48.65〜−44.5）: 下の腰板、奥の明るい店の中、手前の縦の格子と上下の枠、上の板。
            Box(b, -48.65f, -44.5f, 0.22f, 0.9f, -1.8f, back, Clapboard);
            Box(b, -48.65f, -44.5f, 2.5f, 2.75f, -1.8f, back, Clapboard, true);
            Box(b, -48.65f, -44.5f, 0.9f, 2.5f, -1.6f, -1.55f, ShopGlow);
            Box(f, -48.65f, -44.5f, 0.86f, 0.94f, -2.0f, -1.6f, Timber);
            Box(f, -48.65f, -44.5f, 2.46f, 2.54f, -2.0f, -1.6f, Timber, true);
            for (float x = -48.6f; x < -44.52f; x += 0.09f)
            {
                Box(f, x, x + 0.03f, 0.94f, 2.46f, -1.98f, -1.92f, Timber);
            }
            // お品書きの行灯（細い壁）。
            Box(f, -44.15f, -43.65f, 1.1f, 1.9f, -1.95f, -1.8f, Timber);
            Box(f, -44.1f, -43.7f, 1.15f, 1.85f, -1.952f, -1.95f, SignGlow);
            // 入口（x −43.3〜−39.7）: 奥の明るい土間、2 枚の格子の引き戸（少しずらして重なる）、欄間と鴨居、敷居、沓脱ぎの石。
            Box(b, -43.3f, -39.7f, 2.3f, 2.75f, -1.8f, back, Clapboard, true);
            Box(b, -43.3f, -39.7f, 0.06f, 2.3f, -1.5f, -1.45f, ShopGlow);
            Box(f, -43.3f, -39.7f, 0f, 0.06f, -1.85f, -1.5f, Timber);
            foreach ((float x0, float x1, float z) in new[] { (-43.3f, -41.44f, -1.8f), (-41.56f, -39.7f, -1.74f) })
            {
                Box(f, x0, x0 + 0.06f, 0.06f, 2.3f, z, z + 0.05f, Timber);
                Box(f, x1 - 0.06f, x1, 0.06f, 2.3f, z, z + 0.05f, Timber);
                Box(f, x0, x1, 0.06f, 0.14f, z, z + 0.05f, Timber);
                Box(f, x0, x1, 2.22f, 2.3f, z, z + 0.05f, Timber);
                Box(f, x0, x1, 0.86f, 0.92f, z, z + 0.05f, Timber);
                Box(f, x0 + 0.06f, x1 - 0.06f, 0.14f, 0.86f, z + 0.03f, z + 0.05f, Clapboard);
                for (float x = x0 + 0.16f; x < x1 - 0.1f; x += 0.12f)
                {
                    Box(f, x, x + 0.025f, 0.92f, 2.22f, z + 0.005f, z + 0.045f, Timber);
                }
            }
            Box(f, -43.3f, -39.7f, 2.3f, 2.36f, -1.86f, -1.8f, Timber);
            for (float x = -43.2f; x < -39.75f; x += 0.15f)
            {
                Box(f, x, x + 0.02f, 2.36f, 2.6f, -1.85f, -1.81f, Timber);
            }
            Box(b, -43.3f, -39.7f, 2.36f, 2.6f, -1.6f, -1.55f, ShopGlow);
            Box(f, -42.6f, -40.4f, 0f, 0.12f, -2.3f, -1.85f, Curb);
            // 鴨居の上の幕板（全体の幅）。
            Box(b, L, R, 2.75f, lintel, -1.92f, back, Timber, true);
            // 暖簾（竿と、波打つ 3 枚の布）。
            Tube(m, Timber, new Vector3(-43.1f, 2.64f, -2.02f), new Vector3(-39.9f, 2.64f, -2.02f), 0.018f, 8);
            for (int i = 0; i < 3; i++)
            {
                float x0 = -42.83f + i * 0.9f;
                float x1 = x0 + 0.86f;
                Front(m, x0, x1, 1.72f, 2.62f, 8, 6, (x, y) => -2.03f + 0.018f * Mathf.Sin(x * 11f + y * 2.5f) * (2.62f - y), (x, y) => Noren);
            }
            // 赤ちょうちん（竹ひごの輪の筋、上下の黒い口輪、吊りの線）。
            foreach (float x in new[] { -43.9f, -38.85f })
            {
                Chochin(r, f, new Vector3(x, 2.3f, -2.42f));
            }
            // 置き看板（A 字の 2 枚の板、手前の面に明るいお品書き）と、積んだビールケース（瓶の口が見える）。
            foreach ((float tilt, float z) in new[] { (12f, -2.6f), (-12f, -2.42f) })
            {
                Quaternion rot = Quaternion.Euler(tilt, 0f, 0f);
                Vector3 c = new Vector3(-39.2f, 0.47f, z);
                f.Add(c, new Vector3(0.46f, 0.94f, 0.04f), Timber, rot, true, true);
                if (tilt > 0f)
                {
                    f.Add(c + rot * new Vector3(0f, 0.02f, -0.022f), new Vector3(0.36f, 0.72f, 0.005f), SignGlow, rot, false, false);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                float y = i * 0.31f;
                int color = i == 1 ? VendRed : Yellow;
                Box(f, -38.92f, -38.47f, y, y + 0.3f, -2.62f, -2.26f, color);
                Box(f, -38.86f, -38.76f, y + 0.18f, y + 0.25f, -2.625f, -2.62f, Void);
                Box(f, -38.63f, -38.53f, y + 0.18f, y + 0.25f, -2.625f, -2.62f, Void);
            }
            for (int i = 0; i < 4; i++)
            {
                for (int k = 0; k < 3; k++)
                {
                    Box(f, -38.88f + i * 0.11f, -38.84f + i * 0.11f, 0.93f, 0.99f, -2.58f + k * 0.11f, -2.54f + k * 0.11f, Glass);
                }
            }
            // 電気のメーターとガスのメーター（左の下見板の壁）、ガスの配管。
            Box(f, -49.45f, -49.15f, 1.55f, 1.95f, -1.96f, -1.83f, VendWhite);
            Box(f, -49.4f, -49.2f, 1.75f, 1.88f, -1.962f, -1.96f, Glass);
            Box(f, -49.55f, -49.15f, 0.5f, 0.92f, -1.98f, -1.83f, Galvanized);
            Box(f, -49.48f, -49.22f, 0.72f, 0.86f, -1.982f, -1.98f, VendWhite);
            Tube(m, Steel, new Vector3(-49.48f, 0.5f, -1.9f), new Vector3(-49.48f, 0.02f, -1.9f), 0.018f, 8);
            Tube(m, Steel, new Vector3(-49.22f, 0.92f, -1.9f), new Vector3(-49.22f, 1.2f, -1.9f), 0.018f, 8);

            // 2・3 階: モルタルの壁（窓の開口のまわりの壁の箱）と窓。
            var windows = new[] { -47.5f, -44f, -40.5f };
            const float ww = 1.7f, wh = 1.3f;
            float[] rows = { 5f, 8f };
            float ceiling = 9.92f;
            var openings = new List<(float X0, float X1, float Y0, float Y1)>();
            foreach (float cy in rows)
            {
                foreach (float cx in windows)
                {
                    openings.Add((cx - ww * 0.5f, cx + ww * 0.5f, cy - wh * 0.5f, cy + wh * 0.5f));
                }
            }
            WallWithOpenings(b, L, R, lintel, ceiling, wall, back, Mortar, openings);
            for (int row = 0; row < rows.Length; row++)
            {
                for (int i = 0; i < windows.Length; i++)
                {
                    int n = row * 3 + i;
                    bool lit = Rand(41, n) < 0.6f;
                    Window(f, windows[i], rows[row], ww, wh, wall, lit, lit && Rand(42, n) < 0.5f, row == 0 && i == 1 || row == 1 && i == 0);
                }
            }
            // 階の境の水切りの帯、屋上の笠木（アルミ）、屋上の面（遊ぶ面の上の面 y 10）、奥のパラペット。
            Box(f, L, R, 6.45f, 6.55f, -1.93f, wall, Mortar, true);
            Box(b, L, R, ceiling, 10f, -2f, -1.7f, Aluminum, true);
            Flat(m, Curb, L, R, -1.7f, back, 10f);
            Box(b, L, R, 10f, 10.8f, 3.2f, back, Mortar);
            // 袖看板（左の端。灯りの入った箱、両側の面と手前の縁が光る）。
            Box(f, -49.82f, -49.53f, 4.4f, 8.6f, -2.95f, -1.85f, Black, true);
            Box(f, -49.835f, -49.82f, 4.5f, 8.5f, -2.88f, -1.95f, SignGlow);
            Box(f, -49.53f, -49.515f, 4.5f, 8.5f, -2.88f, -1.95f, SignGlow);
            Box(f, -49.78f, -49.57f, 4.5f, 8.5f, -2.955f, -2.95f, BoardMagenta);
            // 1 階の庇（トタンの波板。奥の壁から手前へ下がる。方杖・軒樋・竪樋）。
            Corrugated(m, Galvanized, L, R, -2.75f, -1.92f, z => Mathf.Lerp(3.06f, 3.18f, Mathf.InverseLerp(-2.75f, -1.92f, z)), 0.13f, 0.012f, true);
            foreach (float x in new[] { L + 0.3f, -45.5f, -41.5f, R - 0.3f })
            {
                f.Strut(new Vector3(x, 2.78f, -1.92f), new Vector3(x, 3.08f, -2.68f), 0.04f, 0.04f, Steel);
            }
            Tube(m, Galvanized, new Vector3(L + 0.05f, 3.03f, -2.8f), new Vector3(R - 0.05f, 3.03f, -2.8f), 0.05f, 10);
            Tube(r, Galvanized, new List<Vector3> { new Vector3(-49.7f, 3.0f, -2.8f), new Vector3(-49.7f, 2.78f, -2.8f), new Vector3(-49.7f, 2.55f, -2.02f), new Vector3(-49.7f, 0.12f, -2.02f) },
                0.035f);
            // 右の壁の奥の室外機 2 台（右へ吹き出す。左の路地の風 AirConWest）と、屋上からの竪樋。
            ACUnit(f, m, R, 1f, 2.7f, 2.95f);
            ACUnit(f, m, R, 1f, 3.6f, 2.95f);
            Tube(r, Galvanized, new List<Vector3> { new Vector3(R + 0.06f, 10f, 2.6f), new Vector3(R + 0.06f, 0.1f, 2.6f) }, 0.04f);
        }

        // 赤ちょうちん（中心 center、高さ 0.8m）。
        private static void Chochin(ForestMeshes r, TerrainSculpt.BoxBatch f, Vector3 center)
        {
            const float rad = 0.27f, h = 0.36f;
            var body = new List<Vector2> { new Vector2(0f, -h) };
            for (int i = 0; i <= 10; i++)
            {
                float t = Mathf.Lerp(-1f, 1f, i / 10f);
                body.Add(new Vector2(0.12f + (rad - 0.12f) * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)), t * h));
            }
            body.Add(new Vector2(0f, h));
            Lathe(r, LanternGlow, center, body, 18);
            // 竹ひごの輪（少し外へ出した暗い細い帯）。
            for (int i = 1; i < 6; i++)
            {
                float y = Mathf.Lerp(-h, h, i / 6f);
                float t = y / h;
                float ring = 0.12f + (rad - 0.12f) * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)) + 0.003f;
                Lathe(r, Black, center + Vector3.up * y, new[] { new Vector2(0f, -0.006f), new Vector2(ring, -0.006f), new Vector2(ring, 0.006f), new Vector2(0f, 0.006f) }, 18);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Lathe(r, Black, center + Vector3.up * s * (h + 0.02f), new[] { new Vector2(0f, -0.03f), new Vector2(0.135f, -0.03f), new Vector2(0.135f, 0.03f), new Vector2(0f, 0.03f) }, 14);
            }
            f.Add(center + Vector3.up * 0.58f, new Vector3(0.008f, 0.4f, 0.008f), Black);
        }

        // ---- 屋上の給水タンク（WaterTank: x −49〜−46、y 10〜13） ----

        private static void WaterTank(TerrainSculpt.BoxBatch b, ForestMeshes m, TerrainSculpt.BoxBatch f, ForestMeshes r)
        {
            const float x0 = -49f, x1 = -46f, baseY = 10.5f, topY = 13f;
            const float body = -1.87f;
            const float rear = 3f;
            // 架台: コンクリートの基礎、H 形鋼の梁（手前と奥）、奥行きの梁。
            Box(b, x0 + 0.05f, x0 + 0.4f, 10f, 10.12f, -1.95f, rear, Curb);
            Box(b, x1 - 0.4f, x1 - 0.05f, 10f, 10.12f, -1.95f, rear, Curb);
            foreach (float z in new[] { -1.88f, rear - 0.15f })
            {
                Box(b, x0, x1, 10.17f, 10.42f, z, z + 0.08f, Steel, true);
                Box(f, x0, x1, 10.42f, 10.47f, z - 0.06f, z + 0.14f, Steel, true);
                Box(f, x0, x1, 10.12f, 10.17f, z - 0.06f, z + 0.14f, Steel, true);
            }
            foreach (float x in new[] { x0 + 0.22f, (x0 + x1) * 0.5f, x1 - 0.22f })
            {
                Box(b, x - 0.08f, x + 0.08f, 10.12f, 10.47f, -1.8f, rear - 0.15f, Steel, true);
            }
            Box(b, x0, x1, 10.47f, baseY, -1.92f, rear, Frp, true);
            // 本体（奥の箱）と、正面の 1m の膨らんだ板（上は半分の 0.5m の板）。
            Box(b, x0, x1, baseY, topY, -1.86f, rear, Frp);
            float[] rowsY = { baseY, 11.5f, 12.5f, topY };
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    float px0 = x0 + i, px1 = px0 + 1f, py0 = rowsY[j], py1 = rowsY[j + 1];
                    Front(m, px0 + 0.03f, px1 - 0.03f, py0 + 0.03f, py1 - 0.03f, 6, 6,
                        (x, y) => body - 0.035f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(px0, px1, x)) * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(py0, py1, y)), (x, y) => Frp);
                }
            }
            // フランジ（板のつなぎ目の縁）とボルト。
            foreach (float x in new[] { x0, x0 + 1f, x0 + 2f, x1 })
            {
                float a = Mathf.Max(x0, x - 0.03f), c = Mathf.Min(x1, x + 0.03f);
                Box(f, a, c, baseY, topY, -1.96f, body, Frp);
                for (float y = baseY + 0.1f; y < topY - 0.05f; y += 0.2f)
                {
                    Box(f, (a + c) * 0.5f - 0.012f, (a + c) * 0.5f + 0.012f, y, y + 0.024f, -1.975f, -1.96f, Galvanized);
                }
            }
            foreach (float y in rowsY)
            {
                float a = Mathf.Max(baseY, y - 0.03f), c = Mathf.Min(topY, y + 0.03f);
                Box(f, x0, x1, a, c, -1.96f, body, Frp);
                for (float x = x0 + 0.1f; x < x1 - 0.05f; x += 0.2f)
                {
                    Box(f, x, x + 0.024f, (a + c) * 0.5f - 0.012f, (a + c) * 0.5f + 0.012f, -1.975f, -1.96f, Galvanized);
                }
            }
            // 上の面の板のつなぎ目（低い）と、銘板。
            for (float z = -0.86f; z < rear; z += 1f)
            {
                Box(f, x0, x1, topY, topY + 0.01f, z - 0.03f, z + 0.03f, Frp);
            }
            Box(f, -47.8f, -47.2f, 11.85f, 12.12f, -1.915f, -1.9f, VendWhite);
            Box(f, -47.8f, -47.2f, 12.06f, 12.12f, -1.917f, -1.915f, WaterPipe);
            // 奥（遊ぶ面の外）: 点検口、通気管、はしご。
            Box(f, -48.3f, -47.7f, topY, topY + 0.12f, 2.5f, 2.95f, Frp);
            Tube(r, Galvanized, new List<Vector3> { new Vector3(-46.6f, topY, 2.8f), new Vector3(-46.6f, topY + 0.6f, 2.8f) }, 0.04f);
            Lathe(r, Galvanized, new Vector3(-46.6f, topY + 0.6f, 2.8f), new[] { new Vector2(0f, 0f), new Vector2(0.09f, 0f), new Vector2(0.09f, 0.04f), new Vector2(0.05f, 0.09f), new Vector2(0f, 0.1f) }, 12);
            for (float y = 10.6f; y < topY; y += 0.3f)
            {
                Box(f, -48.9f, -48.5f, y, y + 0.03f, rear + 0.08f, rear + 0.11f, Galvanized);
            }
            Box(f, -48.92f, -48.88f, 10.47f, topY + 0.6f, rear + 0.08f, rear + 0.12f, Galvanized);
            Box(f, -48.52f, -48.48f, 10.47f, topY + 0.6f, rear + 0.08f, rear + 0.12f, Galvanized);
        }

        // ---- テントの庇（AwningWest: x −36.6〜−32.6、y 6.2〜6.5） ----

        private static void Awning(ForestMeshes m, TerrainSculpt.BoxBatch f)
        {
            const float x0 = -36.6f, x1 = -32.6f, top = 6.5f, low = 6.2f;
            float back = BuildingBack;
            const int stripes = 10;
            float stripe = (x1 - x0) / stripes;
            int Part(float x) => Mathf.FloorToInt((x - x0) / stripe) % 2 == 0 ? CanvasRed : CanvasWhite;
            // 帆布の上の面（遊ぶ面の上の面）と下の面。縞は手前から奥へ。
            m.Grid(stripes * 2, 8, (u, v) => new Vector3(Mathf.Lerp(x0, x1, u), top, Mathf.Lerp(Face, back, v)), false,
                (u, v) => Part(Mathf.Lerp(x0, x1, u)));
            m.Grid(stripes * 2, 8, (u, v) => new Vector3(Mathf.Lerp(x0, x1, u), top - 0.012f, Mathf.Lerp(Face, back, v)), true,
                (u, v) => Part(Mathf.Lerp(x0, x1, u)));
            // 正面の垂れ（縞ごとに下の縁が丸いスカラップ）。
            for (int i = 0; i < stripes; i++)
            {
                float a = x0 + i * stripe, c = a + stripe;
                var loop = new List<Vector3> { new Vector3(a, top, Face - 0.006f), new Vector3(c, top, Face - 0.006f), new Vector3(c, low + 0.09f, Face - 0.006f) };
                for (int k = 1; k < 6; k++)
                {
                    float t = k / 6f;
                    loop.Add(new Vector3(Mathf.Lerp(c, a, t), low + 0.09f - 0.09f * Mathf.Sin(Mathf.PI * t), Face - 0.006f));
                }
                loop.Add(new Vector3(a, low + 0.09f, Face - 0.006f));
                m.Face(Part(a + stripe * 0.5f), loop, Vector3.back);
            }
            // 下の折りたたみの腕（帆布のすぐ下。肘の継ぎ手）と、奥の壁の受けと巻き取りの箱。
            foreach (float xs in new[] { x0 + 0.3f, x1 - 0.3f })
            {
                float xe = xs + (xs < (x0 + x1) * 0.5f ? 0.5f : -0.5f);
                f.Strut(new Vector3(xs, 6.26f, back - 0.05f), new Vector3(xe, 6.26f, 0.8f), 0.04f, 0.04f, Aluminum);
                f.Strut(new Vector3(xe, 6.26f, 0.8f), new Vector3(xs, 6.26f, Face + 0.05f), 0.04f, 0.04f, Aluminum);
                Box(f, xe - 0.05f, xe + 0.05f, 6.22f, 6.3f, 0.75f, 0.85f, Steel, true);
                Box(f, xs - 0.1f, xs + 0.1f, 5.9f, top, back - 0.08f, back, Steel, true);
            }
            Box(f, x0 + 0.03f, x1 - 0.03f, 6.22f, 6.29f, Face + 0.02f, Face + 0.1f, Aluminum, true);
            Box(f, x0, x1, top, 6.72f, 3.25f, back, Aluminum);
        }

        // ---- 右のアパート（ApartmentEast: x 38〜50、y 0〜14） ----

        private static void Apartment(TerrainSculpt.BoxBatch b, ForestMeshes m, TerrainSculpt.BoxBatch f, ForestMeshes r)
        {
            const float x0 = 38f, x1 = 50f, wall = -1.9f;
            float back = BuildingBack;
            float[] floors = { 3.3f, 6.6f, 9.9f, 13.2f };
            float[] xs = { 40.5f, 43.9f, 47.3f };
            const float ww = 1.6f, wh = 1.3f;
            // 1 階: 玄関（ガラスの扉と明るいホール）、面格子の窓 2 つ、足もとの水切り。
            var ground = new List<(float X0, float X1, float Y0, float Y1)>
            {
                (38.3f, 41f, 0.22f, 2.6f), (43.2f, 44.8f, 1.05f, 2.25f), (46.8f, 48.4f, 1.05f, 2.25f),
            };
            WallWithOpenings(b, x0, x1, 0.22f, 3.2f, wall, back, Tile, ground);
            Box(b, x0, x1, 0f, 0.22f, -1.97f, back, Curb);
            Box(b, 38.3f, 41f, 0.22f, 2.6f, -0.95f, -0.9f, WindowGlow);
            Box(f, 38.6f, 39.5f, 0.95f, 1.65f, -0.96f, -0.95f, Galvanized);
            for (int i = 0; i < 4; i++)
            {
                Box(f, 38.6f, 39.5f, 1.12f + i * 0.17f, 1.13f + i * 0.17f, -0.965f, -0.96f, Black);
            }
            foreach ((float a, float c) in new[] { (38.35f, 39.65f), (39.65f, 40.95f) })
            {
                Box(f, a, a + 0.05f, 0.22f, 2.55f, -1.32f, -1.27f, Aluminum);
                Box(f, c - 0.05f, c, 0.22f, 2.55f, -1.32f, -1.27f, Aluminum);
                Box(f, a, c, 2.5f, 2.55f, -1.32f, -1.27f, Aluminum);
                Box(f, a, c, 0.22f, 0.3f, -1.32f, -1.27f, Aluminum);
                Box(f, c - 0.12f, c - 0.1f, 0.9f, 1.4f, -1.34f, -1.32f, Aluminum);
            }
            Box(b, 38.2f, 41.1f, 2.6f, 2.75f, -2.75f, wall, SlabEdge, true);
            Box(f, 39.4f, 39.9f, 2.59f, 2.6f, -2.4f, -2.2f, VendGlow, true);
            Box(f, 38.4f, 40.9f, 0f, 0.15f, -2.35f, -1.9f, Curb);
            Box(f, 41.3f, 42.1f, 2.2f, 2.45f, -1.93f, wall, Aluminum);
            foreach (float cx in new[] { 44f, 47.6f })
            {
                Window(f, cx, 1.65f, 1.6f, 1.2f, wall, false, false, true);
            }
            // 2〜4 階: タイルの壁（窓のまわりの箱）、スラブの小口の帯、窓。
            for (int k = 0; k < 3; k++)
            {
                float fy = floors[k];
                float cy = fy + 1.65f;
                var openings = new List<(float X0, float X1, float Y0, float Y1)>();
                foreach (float cx in xs)
                {
                    openings.Add((cx - ww * 0.5f, cx + ww * 0.5f, cy - wh * 0.5f, cy + wh * 0.5f));
                }
                WallWithOpenings(b, x0, x1, fy + 0.15f, floors[k + 1] - 0.1f, wall, back, Tile, openings);
                for (int i = 0; i < xs.Length; i++)
                {
                    int n = k * 3 + i;
                    bool lit = Rand(51, n) < 0.55f;
                    Window(f, xs[i], cy, ww, wh, wall, lit, lit && Rand(52, n) < 0.6f, false);
                }
            }
            foreach (float fy in floors)
            {
                Box(b, x0, x1, fy - 0.1f, fy + 0.15f, -2f, back, SlabEdge, true);
            }
            // パラペットと笠木、屋上の面（遊ぶ面の上の面 y 14）、奥のパラペット。
            Box(b, x0, x1, 13.35f, 13.85f, wall, back, Tile);
            Box(b, x0, x1, 13.85f, 14f, -2f, -1.7f, Aluminum, true);
            Flat(m, Curb, x0, x1, -1.7f, back, 14f);
            Box(b, x0, x1, 14f, 14.9f, 3.15f, back, Tile);
            // 屋上の塔屋（階段の出口）と BS アンテナ（遊ぶ面の奥）。
            Box(b, 40.5f, 44f, 14f, 16.6f, 2.7f, 6f, Tile);
            Box(b, 40.4f, 44.1f, 16.6f, 16.75f, 2.6f, 6.1f, SlabEdge, true);
            Box(f, 42f, 42.9f, 14.05f, 16.05f, 2.68f, 2.7f, Steel);
            Box(f, 42.3f, 42.6f, 16.15f, 16.3f, 2.66f, 2.7f, WindowGlow);
            Tube(r, Galvanized, new List<Vector3> { new Vector3(47.6f, 14f, 3f), new Vector3(47.6f, 15f, 3f) }, 0.025f);
            Dish(r, new Vector3(47.6f, 15.05f, 2.95f), new Vector3(-0.35f, 0.5f, -0.8f).normalized, 0.24f);
            // 壁掛けの室外機（手前へ吹き出す）2 台。
            FacadeAC(f, m, 48.9f, 3.5f);
            FacadeAC(f, m, 39f, 6.85f);
            // 右の端の竪樋、左の壁の奥の室外機 2 台（左へ吹き出す。右の路地の風 AirConEast）と竪樋。
            Tube(r, Galvanized, new List<Vector3> { new Vector3(49.86f, 13.85f, -1.97f), new Vector3(49.86f, 0.15f, -1.97f) }, 0.045f);
            ACUnit(f, m, x0, -1f, 4f, 2.95f);
            ACUnit(f, m, x0, -1f, 4.9f, 2.95f);
            Tube(r, Galvanized, new List<Vector3> { new Vector3(x0 - 0.06f, 14f, 2.6f), new Vector3(x0 - 0.06f, 0.1f, 2.6f) }, 0.045f);
        }

        // ---- 鉄の踊り場（BalconyEast: x 32.4〜36.4、y 8〜8.4） ----

        private static void Landing(TerrainSculpt.BoxBatch b, ForestMeshes m, TerrainSculpt.BoxBatch f)
        {
            const float x0 = 32.4f, x1 = 36.4f, low = 8f, top = 8.4f, rear = 3.4f;
            // 縞鋼板の床、手前の溝形鋼（ウェブと上下のフランジ）、横の溝形鋼、下の梁と床の裏。
            Flat(m, Checker, x0, x1, -1.85f, rear, top);
            Box(b, x0, x1, low, top, Face, Face + 0.03f, Steel);
            Box(f, x0, x1, top - 0.03f, top, Face - 0.03f, -1.85f, Steel, true);
            Box(f, x0, x1, low, low + 0.03f, Face - 0.03f, -1.85f, Steel, true);
            Box(b, x0, x0 + 0.06f, low, top - 0.01f, Face + 0.03f, rear, Steel, true);
            Box(b, x1 - 0.06f, x1, low, top - 0.01f, Face + 0.03f, rear, Steel, true);
            foreach (float x in new[] { 34.4f })
            {
                Box(b, x - 0.06f, x + 0.06f, low + 0.05f, top - 0.04f, Face + 0.03f, rear, Steel, true);
            }
            Bottom(m, x0 + 0.06f, x1 - 0.06f, Face + 0.03f, rear, top - 0.04f, (x, z) => 0f, Steel);
            // 奥の手すり（支柱・笠木・中桟・縦の格子）と、下の柱。
            foreach (float x in new[] { x0 + 0.05f, (x0 + x1) * 0.5f, x1 - 0.05f })
            {
                Box(f, x - 0.03f, x + 0.03f, top, 9.5f, rear - 0.13f, rear - 0.07f, Steel);
                Box(b, x - 0.06f, x + 0.06f, 0f, low, rear - 0.16f, rear - 0.04f, Steel);
            }
            Box(f, x0, x1, 9.45f, 9.52f, rear - 0.14f, rear - 0.06f, Steel, true);
            Box(f, x0, x1, 8.95f, 8.99f, rear - 0.12f, rear - 0.08f, Steel, true);
            for (float x = x0 + 0.12f; x < x1 - 0.06f; x += 0.12f)
            {
                Box(f, x - 0.008f, x + 0.008f, top, 9.45f, rear - 0.105f, rear - 0.095f, Steel);
            }
            // 奥の鉄骨の外階段（通りから踊り場の奥へ。ささら桁と縞鋼板の踏み板、手前の側の手すり）。
            const float stairX = 23.1f;
            const int steps = 38;
            float run = (x0 - stairX) / steps, rise = top / steps;
            foreach (float z in new[] { 2.62f, 3.38f })
            {
                f.Strut(new Vector3(stairX, 0f, z), new Vector3(x0, top, z), 0.25f, 0.04f, Steel);
            }
            for (int i = 1; i < steps; i++)
            {
                float x = stairX + i * run, y = i * rise;
                Box(b, x, x + run + 0.02f, y - 0.03f, y, 2.64f, 3.36f, Checker, true);
            }
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                Vector3 p = new Vector3(Mathf.Lerp(stairX + 0.1f, x0 - 0.1f, t), Mathf.Lerp(0f, top, t), 2.55f);
                Box(f, p.x - 0.025f, p.x + 0.025f, p.y, p.y + 1f, 2.53f, 2.58f, Steel);
            }
            f.Strut(new Vector3(stairX + 0.1f, 1f, 2.555f), new Vector3(x0 - 0.1f, top + 1f, 2.555f), 0.05f, 0.05f, Steel);
        }

        // ---- 渡り廊下（Skybridge: x −8〜8、y 14.5〜15） ----

        private static void Skybridge(TerrainSculpt.BoxBatch b, ForestMeshes m, TerrainSculpt.BoxBatch f)
        {
            const float x0 = -8f, x1 = 8f, low = 14.5f, top = 15f, rear = 3.4f;
            // プレートガーダー: 上下のフランジ（手前へ少し出る）、ウェブ、補剛材、添え板とボルト。
            Box(b, x0, x1, low + 0.05f, top - 0.05f, -1.95f, rear, Steel);
            Box(f, x0, x1, top - 0.05f, top, -2.03f, -1.6f, Steel, true);
            Box(f, x0, x1, low, low + 0.05f, -2.03f, -1.6f, Steel, true);
            for (float x = -7.5f; x <= 7.51f; x += 1f)
            {
                Box(f, x - 0.02f, x + 0.02f, low + 0.05f, top - 0.05f, -2.02f, -1.95f, Steel);
            }
            foreach (float cx in new[] { -2.75f, 2.75f })
            {
                Box(f, cx - 0.3f, cx + 0.3f, low + 0.07f, top - 0.07f, -1.966f, -1.95f, Steel);
                for (int i = 0; i < 4; i++)
                {
                    float y = low + 0.12f + i * 0.085f;
                    foreach (float dx in new[] { -0.22f, -0.12f, 0.12f, 0.22f })
                    {
                        Box(f, cx + dx - 0.015f, cx + dx + 0.015f, y, y + 0.03f, -1.98f, -1.966f, Galvanized);
                    }
                }
            }
            // 床（滑り止めのコンクリート）と下の面。
            Flat(m, Curb, x0, x1, -1.6f, rear, top);
            Bottom(m, x0, x1, -1.6f, rear, low, (x, z) => 0f, Steel);
            // 奥（遊ぶ面の外）: 手すり、柱と受けの梁、下の灯り。
            for (float x = x0 + 0.2f; x <= x1 - 0.19f; x += 1.2f)
            {
                Box(f, x - 0.03f, x + 0.03f, top, 16.1f, 3.17f, 3.27f, Steel);
            }
            Box(f, x0, x1, 16.05f, 16.12f, 3.15f, 3.29f, Steel, true);
            for (float x = x0 + 0.1f; x < x1; x += 0.12f)
            {
                Box(f, x - 0.007f, x + 0.007f, top + 0.1f, 16.05f, 3.215f, 3.225f, Galvanized);
            }
            Box(f, x0, x1, top + 0.08f, top + 0.12f, 3.2f, 3.24f, Galvanized);
            foreach (float x in new[] { -7.6f, 7.6f })
            {
                Box(b, x - 0.18f, x + 0.18f, 0f, low - 0.3f, 2.82f, 3.18f, Steel);
                Box(f, x - 0.3f, x + 0.3f, 0f, 0.04f, 2.7f, 3.3f, Steel);
                Box(b, x - 0.25f, x + 0.25f, low - 0.3f, low, 2.6f, rear, Steel, true);
            }
            foreach (float x in new[] { -4.5f, 4.5f })
            {
                Box(f, x - 0.25f, x + 0.25f, low - 0.08f, low, 2.55f, 2.85f, Galvanized, true);
                Box(f, x - 0.2f, x + 0.2f, low - 0.09f, low - 0.08f, 2.58f, 2.82f, ShopGlow, true);
            }
        }

        // ---- 屋上の広告塔（Billboard: x −6〜6、y 25〜25.6） ----

        private static void Billboard(TerrainSculpt.BoxBatch b, ForestMeshes m, TerrainSculpt.BoxBatch f)
        {
            const float x0 = -6f, x1 = 6f, low = 25f, top = 25.6f;
            const float sign = 3.3f;
            // 点検通路: 手前の溝形鋼（幅木を兼ねる）、グレーチング（踏み面の棒と横の棒）、下の片持ちの梁。
            Box(b, x0, x1, low, top, Face, Face + 0.04f, Steel);
            Box(f, x0, x1, top - 0.03f, top, Face - 0.03f, -1.8f, Steel, true);
            Box(f, x0, x1, low, low + 0.03f, Face - 0.03f, -1.8f, Steel, true);
            Box(f, x0, x1, top - 0.05f, top - 0.04f, -1.8f, sign - 0.05f, Void);
            for (float x = x0 + 0.05f; x < x1; x += 0.1f)
            {
                Box(f, x - 0.012f, x + 0.012f, top - 0.04f, top, -1.8f, sign - 0.05f, Galvanized);
            }
            for (float z = -1.2f; z < sign; z += 0.6f)
            {
                Box(f, x0, x1, top - 0.02f, top, z - 0.008f, z + 0.008f, Galvanized);
            }
            foreach (float x in new[] { -5.7f, -2f, 2f, 5.7f })
            {
                Box(b, x - 0.06f, x + 0.06f, low + 0.03f, low + 0.35f, -1.96f, sign + 0.3f, Steel, true);
            }
            // 投光器（手前の腕の先。看板の面へ向けて上と奥を照らす）。
            foreach (float x in new[] { -4.5f, -1.5f, 1.5f, 4.5f })
            {
                Box(f, x - 0.03f, x + 0.03f, 25.2f, 25.26f, -2.6f, Face + 0.04f, Steel, true);
                Quaternion rot = Quaternion.Euler(-37f, 0f, 0f);
                var c = new Vector3(x, 25.34f, -2.62f);
                f.Add(c, new Vector3(0.36f, 0.14f, 0.28f), Galvanized, rot, true, true);
                f.Add(c + rot * new Vector3(0f, 0f, 0.145f), new Vector3(0.3f, 0.1f, 0.01f), FloodGlow, rot, false, true);
            }
            // 看板の面（遊ぶ面の奥。文字のない模様: 水色の地、桃色の丸と帯、黒い棒）、枠、板の継ぎ目。
            Box(b, x0, x1, 25.75f, 31.15f, sign + 0.05f, sign + 0.3f, Steel);
            Wall(m, BoardCyan, x0 + 0.12f, x1 - 0.12f, 25.87f, 31.03f, sign + 0.02f);
            Disc(m, BoardMagenta, new Vector3(-3.2f, 28.45f, sign + 0.01f), 1.55f, 40);
            Wall(m, BoardMagenta, x0 + 0.12f, x1 - 0.12f, 26.35f, 26.75f, sign + 0.015f);
            foreach ((float y, float w) in new[] { (29.6f, 5f), (28.6f, 3.8f), (27.6f, 2.6f) })
            {
                Wall(m, Black, 0.4f, 0.4f + w, y, y + 0.6f, sign + 0.01f);
            }
            foreach (float x in new[] { -3f, 0f, 3f })
            {
                Box(f, x - 0.01f, x + 0.01f, 25.87f, 31.03f, sign + 0.005f, sign + 0.01f, Black);
            }
            // 鉄骨の骨組み（柱・胴縁・筋交い。下は奥の店の屋上へ）。
            foreach (float x in new[] { -5.8f, -2f, 2f, 5.8f })
            {
                Box(b, x - 0.1f, x + 0.1f, 8f, 31.15f, 4.3f, 4.5f, Steel);
            }
            foreach (float y in new[] { 26f, 28.5f, 31f })
            {
                Box(f, x0, x1, y - 0.06f, y + 0.06f, sign + 0.3f, 4.3f, Steel);
            }
            float[] cols = { -5.8f, -2f, 2f, 5.8f };
            for (int i = 0; i + 1 < cols.Length; i++)
            {
                for (float y = 9f; y < 25f; y += 4f)
                {
                    f.Strut(new Vector3(cols[i], y, 4.4f), new Vector3(cols[i + 1], y + 4f, 4.4f), 0.06f, 0.06f, Steel);
                    f.Strut(new Vector3(cols[i + 1], y, 4.4f), new Vector3(cols[i], y + 4f, 4.4f), 0.06f, 0.06f, Steel);
                }
            }
        }

        // ---- 電柱（PoleWest・PoleEast と腕金 CrossarmWest・CrossarmEast） ----

        private static void Pole(TerrainSculpt.BoxBatch f, ForestMeshes r, float x)
        {
            float top = AlleyStage.PoleTop;
            float R(float y) => Mathf.Lerp(0.2f, 0.155f, y / top);
            // 先細りのコンクリート柱（頂部は丸い）。
            Lathe(r, PoleConcrete, new Vector3(x, 0f, PoleZ), new[]
            {
                new Vector2(0f, 0f), new Vector2(0.2f, 0f), new Vector2(R(top - 0.1f), top - 0.1f), new Vector2(0.13f, top - 0.03f),
                new Vector2(0.07f, top), new Vector2(0f, top),
            }, 18);
            // 番号札と巻き看板（黄色の地に青い帯。文字なし）。
            Box(f, x - 0.075f, x + 0.075f, 1.45f, 1.75f, -1.962f, PoleZ - R(1.6f) + 0.005f, VendWhite);
            Box(f, x - 0.075f, x + 0.075f, 1.68f, 1.74f, -1.965f, -1.962f, WaterPipe);
            Lathe(r, Yellow, new Vector3(x, 1.95f, PoleZ), new[] { new Vector2(0f, 0f), new Vector2(0.2f, 0f), new Vector2(0.2f, 0.9f), new Vector2(0f, 0.9f) }, 18);
            Lathe(r, WaterPipe, new Vector3(x, 2.68f, PoleZ), new[] { new Vector2(0f, 0f), new Vector2(0.202f, 0f), new Vector2(0.202f, 0.17f), new Vector2(0f, 0.17f) }, 18);
            // 足場ボルト（手前と奥へ交互に。横へは当たりの幅の中）。
            int k = 0;
            for (float y = 2.6f; y < 9.8f; y += 0.45f, k++)
            {
                float side = k % 2 == 0 ? -1f : 1f;
                float a = ((k / 2) % 2 == 0 ? 20f : -20f) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), 0f, side * Mathf.Cos(a));
                Vector3 c = new Vector3(x, y, PoleZ) + d * (R(y) + 0.12f);
                Quaternion rot = Quaternion.LookRotation(d, Vector3.up);
                f.Add(c, new Vector3(0.024f, 0.024f, 0.24f), Galvanized, rot, true, true);
                f.Add(c + d * 0.11f + Vector3.up * 0.02f, new Vector3(0.04f, 0.05f, 0.03f), Galvanized, rot, true, true);
            }
            // 腕金（亜鉛めっきの山形鋼）とアームバンド、高圧のピン碍子 4 つ（上は当たりの上の面）。
            Box(f, x - 1.5f, x + 1.5f, 10f, 10.09f, -2f, PoleZ - R(10f), Galvanized, true);
            Box(f, x - 1.5f, x + 1.5f, 10f, 10.012f, -2f, PoleZ - R(10f) + 0.06f, Galvanized, true);
            Lathe(r, Galvanized, new Vector3(x, 9.96f, PoleZ), new[] { new Vector2(0f, 0f), new Vector2(R(10f) + 0.012f, 0f), new Vector2(R(10f) + 0.012f, 0.16f), new Vector2(0f, 0.16f) }, 16);
            foreach (float dx in InsulatorOffsets)
            {
                Lathe(r, Porcelain, new Vector3(x + dx, 10.09f, InsulatorZ), new[]
                {
                    new Vector2(0f, 0f), new Vector2(0.03f, 0f), new Vector2(0.03f, 0.035f), new Vector2(0.078f, 0.055f), new Vector2(0.082f, 0.075f),
                    new Vector2(0.055f, 0.095f), new Vector2(0.07f, 0.115f), new Vector2(0.07f, 0.135f), new Vector2(0.048f, 0.155f), new Vector2(0.042f, 0.175f),
                    new Vector2(0.048f, 0.185f), new Vector2(0.03f, InsulatorTop - 10.09f), new Vector2(0f, InsulatorTop - 10.09f),
                }, 14);
            }
            // 低圧のラック（縦の金具と 3 つのがいし）。
            Box(f, x - 0.045f, x + 0.045f, 8.5f, 9.5f, -1.99f, PoleZ - R(9f) + 0.005f, Galvanized);
            for (int i = 0; i < 3; i++)
            {
                Lathe(r, Porcelain, new Vector3(x, 8.62f + i * 0.3f, -2.04f), new[]
                {
                    new Vector2(0f, 0f), new Vector2(0.05f, 0f), new Vector2(0.05f, 0.015f), new Vector2(0.034f, 0.03f), new Vector2(0.034f, 0.07f),
                    new Vector2(0.05f, 0.085f), new Vector2(0.05f, 0.1f), new Vector2(0f, 0.1f),
                }, 12);
            }
            Tube(r, Galvanized, new List<Vector3> { new Vector3(x, 8.55f, -2.04f), new Vector3(x, 9.45f, -2.04f) }, 0.008f);
            // 防犯灯（手前へ出した腕と LED の灯具。下の面が光る）。
            Tube(r, Galvanized, new List<Vector3> { new Vector3(x, 5.6f, PoleZ - R(5.6f) + 0.02f), new Vector3(x, 5.72f, -2.42f) }, 0.022f);
            f.Add(new Vector3(x, 5.72f, -2.56f), new Vector3(0.14f, 0.06f, 0.32f), Galvanized, Quaternion.identity, true, true);
            Box(f, x - 0.05f, x + 0.05f, 5.685f, 5.69f, -2.68f, -2.44f, VendGlow, true);
            // 支線（柱の上から奥の地面へ）と黄色の支線ガード。
            var upper = new Vector3(x, 9.6f, PoleZ + R(9.6f));
            var anchor = new Vector3(x, 0.02f, 3.3f);
            Tube(r, Black, new List<Vector3> { upper, anchor }, 0.009f);
            Tube(r, Yellow, new List<Vector3> { anchor, Vector3.Lerp(anchor, upper, 1.9f / 9.6f) }, 0.035f);
        }

        // 奥の電柱（z 3.2）の柱上変圧器（遊ぶ面の電柱では横へ張り出すので、奥の電柱の手前の側に掛ける。奥の店の正面 z 3.5 に埋まらない）。
        private static void Transformer(TerrainSculpt.BoxBatch f, ForestMeshes r, float x)
        {
            var c = new Vector3(x, 7.4f, 3.2f - 0.46f);
            Lathe(r, Galvanized, c, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.29f, 0f), new Vector2(0.31f, 0.04f), new Vector2(0.31f, 0.92f), new Vector2(0.29f, 0.96f), new Vector2(0f, 0.97f),
            }, 18);
            foreach (float dx in new[] { -0.15f, 0f, 0.15f })
            {
                Lathe(r, Porcelain, c + new Vector3(dx, 0.97f, 0f), new[]
                {
                    new Vector2(0f, 0f), new Vector2(0.035f, 0f), new Vector2(0.045f, 0.04f), new Vector2(0.03f, 0.06f), new Vector2(0.04f, 0.1f),
                    new Vector2(0.02f, 0.14f), new Vector2(0f, 0.15f),
                }, 10);
            }
            foreach (float y in new[] { 0.2f, 0.75f })
            {
                Lathe(r, Galvanized, c + Vector3.up * y, new[] { new Vector2(0f, 0f), new Vector2(0.322f, 0f), new Vector2(0.322f, 0.05f), new Vector2(0f, 0.05f) }, 18);
                Box(f, x - 0.04f, x + 0.04f, c.y + y, c.y + y + 0.05f, c.z + 0.3f, 3.2f, Galvanized);
            }
        }

        // ---- 屋上のアンテナ（Antenna: x 45〜45.4、y 14〜20） ----

        private static void Antenna(TerrainSculpt.BoxBatch f, ForestMeshes r)
        {
            const float x = 45.2f, mastZ = -1.65f;
            Box(f, 45f, 45.4f, 14f, 14.2f, -1.85f, -1.45f, Curb);
            Tube(r, Galvanized, new List<Vector3> { new Vector3(x, 14.2f, mastZ), new Vector3(x, 19.95f, mastZ) }, 0.025f);
            Tube(r, Black, new List<Vector3> { new Vector3(x + 0.03f, 14.2f, mastZ - 0.02f), new Vector3(x + 0.03f, 19.5f, mastZ - 0.02f) }, 0.006f);
            // 地デジの八木アンテナ 2 段（ブームは奥行きの向き。素子は横 0.22〜0.32m で当たりの幅の中）。
            foreach (float y in new[] { 18.6f, 19.6f })
            {
                Tube(r, Galvanized, new List<Vector3> { new Vector3(x, y, -2.45f), new Vector3(x, y, -0.95f) }, 0.012f);
                Box(f, x - 0.04f, x + 0.04f, y - 0.05f, y + 0.05f, mastZ - 0.05f, mastZ + 0.05f, Galvanized);
                for (int i = 0; i < 16; i++)
                {
                    float z = -2.42f + i * 0.09f;
                    float half = i == 15 ? 0.17f : 0.11f + 0.04f * (i / 15f);
                    Box(f, x - half, x + half, y - 0.004f, y + 0.004f, z - 0.004f, z + 0.004f, Galvanized);
                }
                Box(f, x - 0.05f, x + 0.05f, y - 0.07f, y - 0.01f, -1.2f, -1.12f, Black);
            }
            // 支線（手前と奥の屋上へ。横へは張らない）。
            Tube(r, Black, new List<Vector3> { new Vector3(x, 18.1f, mastZ), new Vector3(x, 14f, -1.97f) }, 0.004f);
            Tube(r, Black, new List<Vector3> { new Vector3(x, 18.1f, mastZ), new Vector3(x, 14f, 3f) }, 0.004f);
        }

        // ---- 自販機コーナー（VendingMachines: x −22〜−18、y 0〜2.4） ----

        private static void Vending(TerrainSculpt.BoxBatch b, ForestMeshes m, TerrainSculpt.BoxBatch f, ForestMeshes r)
        {
            const float zf = -1f, zb = -0.1f;
            int[] bodies = { VendRed, VendWhite, VendBlue };
            int[] samples = { VendRed, Yellow, WaterPipe, VendWhite, Noren, GasPipe, VendBlue, Timber, Black };
            for (int i = 0; i < 3; i++)
            {
                float cx = -22f + (i + 0.5f) * 4f / 3f;
                int body = bodies[i];
                Box(b, cx - 0.6f, cx + 0.6f, 0f, 0.1f, zf + 0.02f, zb, Black);
                Box(b, cx - 0.6f, cx + 0.6f, 0.1f, 1.85f, zf, zb, body);
                // 照明の看板と、その枠。
                Box(f, cx - 0.55f, cx + 0.55f, 1.6f, 1.8f, zf - 0.012f, zf, VendGlow);
                Box(f, cx - 0.58f, cx + 0.58f, 1.57f, 1.6f, zf - 0.02f, zf, body);
                // 見本の窓: 明るい奥の板、3 段の棚、缶とペットボトル、値段の表示とボタン、黒い枠。
                float dx0 = cx - 0.55f, dx1 = cx + 0.28f;
                Box(f, dx0, dx1, 0.95f, 1.54f, zf - 0.006f, zf, VendGlow);
                Box(f, dx0 - 0.03f, dx1 + 0.03f, 0.92f, 0.95f, zf - 0.11f, zf, Black);
                Box(f, dx0 - 0.03f, dx1 + 0.03f, 1.54f, 1.57f, zf - 0.11f, zf, Black, true);
                Box(f, dx0 - 0.03f, dx0, 0.95f, 1.54f, zf - 0.11f, zf, Black);
                Box(f, dx1, dx1 + 0.03f, 0.95f, 1.54f, zf - 0.11f, zf, Black);
                for (int row = 0; row < 3; row++)
                {
                    float ly = 0.98f + row * 0.19f;
                    Box(f, dx0, dx1, ly - 0.012f, ly, zf - 0.1f, zf - 0.006f, Galvanized);
                    for (int k = 0; k < 6; k++)
                    {
                        float sx = dx0 + (k + 0.5f) * (dx1 - dx0) / 6f;
                        int color = samples[(i * 7 + row * 3 + k) % samples.Length];
                        Vector2[] shape = (k + row + i) % 2 == 0
                            ? new[] { new Vector2(0f, 0f), new Vector2(0.03f, 0f), new Vector2(0.033f, 0.01f), new Vector2(0.033f, 0.11f), new Vector2(0.028f, 0.12f), new Vector2(0f, 0.12f) }
                            : new[] { new Vector2(0f, 0f), new Vector2(0.03f, 0f), new Vector2(0.032f, 0.01f), new Vector2(0.032f, 0.08f), new Vector2(0.016f, 0.11f), new Vector2(0.012f, 0.125f), new Vector2(0.012f, 0.135f), new Vector2(0f, 0.135f) };
                        Lathe(r, color, new Vector3(sx, ly, zf - 0.055f), shape, 10);
                        Box(f, sx - 0.035f, sx + 0.035f, ly - 0.03f, ly - 0.014f, zf - 0.102f, zf - 0.1f, LedGlow);
                        Box(f, sx - 0.028f, sx + 0.028f, ly - 0.058f, ly - 0.036f, zf - 0.106f, zf - 0.1f, Porcelain);
                    }
                }
                // 支払いの板（硬貨と紙幣の口、交通系 IC の読み取り、返却のレバー、おつりの口）。
                Box(f, cx + 0.33f, cx + 0.57f, 0.7f, 1.5f, zf - 0.015f, zf, Galvanized);
                Box(f, cx + 0.42f, cx + 0.48f, 1.3f, 1.37f, zf - 0.02f, zf - 0.015f, Black);
                Box(f, cx + 0.36f, cx + 0.54f, 1.13f, 1.16f, zf - 0.02f, zf - 0.015f, Black);
                Box(f, cx + 0.38f, cx + 0.52f, 0.9f, 1.04f, zf - 0.022f, zf - 0.015f, Black);
                Box(f, cx + 0.44f, cx + 0.46f, 0.96f, 0.98f, zf - 0.024f, zf - 0.022f, LedGlow);
                Box(f, cx + 0.4f, cx + 0.5f, 0.8f, 0.84f, zf - 0.03f, zf - 0.015f, Porcelain);
                Box(f, cx + 0.39f, cx + 0.51f, 0.3f, 0.42f, zf - 0.01f, zf, Void);
                // 取り出し口（暗い口と、上の黒いふた）と、商品名の帯。
                Box(f, cx - 0.53f, cx + 0.23f, 0.17f, 0.55f, zf - 0.004f, zf, Black);
                Box(f, cx - 0.5f, cx + 0.2f, 0.2f, 0.52f, zf - 0.008f, zf - 0.004f, Void);
                Box(f, cx - 0.48f, cx + 0.18f, 0.37f, 0.5f, zf - 0.03f, zf - 0.008f, Black);
                Box(f, cx - 0.55f, cx + 0.28f, 0.62f, 0.86f, zf - 0.004f, zf, i == 1 ? VendRed : VendWhite);
                Box(f, cx - 0.55f, cx + 0.28f, 0.72f, 0.75f, zf - 0.006f, zf - 0.004f, i == 1 ? VendWhite : body);
            }
            // 上の折板の屋根（遊ぶ面の上の面 y 2.4）と梁と 4 本の柱。
            foreach ((float x, float z) in new[] { (-21.95f, -1.62f), (-18.05f, -1.62f), (-21.95f, 0.35f), (-18.05f, 0.35f) })
            {
                Box(b, x - 0.05f, x + 0.05f, 0f, 2.25f, z - 0.05f, z + 0.05f, Galvanized);
            }
            Box(b, -22f, -18f, 2.15f, 2.25f, -1.7f, -1.58f, Galvanized, true);
            Box(b, -22f, -18f, 2.15f, 2.25f, 0.3f, 0.42f, Galvanized, true);
            Box(b, -22f, -18f, 2.25f, 2.33f, -1.75f, 0.55f, Galvanized, true);
            Corrugated(m, Galvanized, -22f, -18f, -1.75f, 0.55f, z => 2.37f, 0.2f, 0.03f, false);
            Wall(m, Galvanized, -22f, -18f, 2.33f, 2.4f, -1.752f);
        }

        // ---- たばこ屋（Kiosk: x 17〜23、y 0〜3.2） ----

        private static void Kiosk(TerrainSculpt.BoxBatch b, ForestMeshes m, TerrainSculpt.BoxBatch f, ForestMeshes r)
        {
            const float x0 = 17f, x1 = 23f, wall = -1.2f, eave = 2.95f;
            float back = BuildingBack;
            // 壁（下見板張り。窓と戸の開口）と角の柱。
            var openings = new List<(float X0, float X1, float Y0, float Y1)> { (17.95f, 21.25f, 0.95f, 1.95f), (21.45f, 22.75f, 0.05f, 2.15f) };
            WallWithOpenings(b, x0, x1, 0f, eave, wall, back, Clapboard, openings);
            Box(b, x0, x0 + 0.12f, 0f, eave, wall - 0.03f, back, Timber);
            Box(b, x1 - 0.12f, x1, 0f, eave, wall - 0.03f, back, Timber);
            for (float y = 0.25f; y < eave; y += 0.21f)
            {
                foreach ((float a, float c) in new[] { (x0 + 0.12f, 17.95f), (21.25f, 21.45f), (22.75f, x1 - 0.12f) })
                {
                    Box(f, a, c, y - 0.025f, y, wall - 0.03f, wall, Clapboard);
                }
                if (y < 0.95f)
                {
                    Box(f, 17.95f, 21.25f, y - 0.025f, y, wall - 0.03f, wall, Clapboard);
                }
            }
            // 陳列の窓: カウンター、引き違いのガラス戸の枠、奥の明るい棚とたばこの箱。
            Box(f, 17.95f, 21.25f, 0.88f, 0.95f, wall - 0.4f, wall + 0.1f, Timber, true);
            foreach ((float a, float c, float z) in new[] { (17.95f, 19.64f, wall - 0.03f), (19.56f, 21.25f, wall + 0.01f) })
            {
                Box(f, a, a + 0.05f, 0.95f, 1.95f, z, z + 0.03f, Aluminum);
                Box(f, c - 0.05f, c, 0.95f, 1.95f, z, z + 0.03f, Aluminum);
                Box(f, a, c, 0.95f, 1f, z, z + 0.03f, Aluminum);
                Box(f, a, c, 1.9f, 1.95f, z, z + 0.03f, Aluminum);
            }
            Box(b, 17.95f, 21.25f, 0.95f, 1.95f, wall + 0.45f, wall + 0.5f, ShopGlow);
            int[] packs = { VendRed, VendWhite, WaterPipe, Yellow, Black, VendBlue, Noren, GasPipe, Porcelain };
            int index = 0;
            foreach (float y in new[] { 1.13f, 1.43f, 1.73f })
            {
                Box(f, 17.95f, 21.25f, y - 0.02f, y, wall + 0.08f, wall + 0.44f, Timber);
                for (float x = 18.02f; x < 21.18f; x += 0.07f, index++)
                {
                    Box(f, x, x + 0.055f, y, y + 0.085f, wall + 0.1f, wall + 0.12f, packs[(index * 5 + (int)(y * 10f)) % packs.Length]);
                }
            }
            // 赤電話（カウンターの上。受話器・ダイヤル・コード）。
            Box(f, 20.55f, 20.8f, 0.95f, 1.15f, wall - 0.32f, wall - 0.06f, VendRed);
            Box(f, 20.53f, 20.82f, 1.15f, 1.2f, wall - 0.27f, wall - 0.19f, VendRed);
            Disc(m, Porcelain, new Vector3(20.675f, 1.05f, wall - 0.322f), 0.055f, 16);
            Disc(m, Black, new Vector3(20.675f, 1.05f, wall - 0.324f), 0.018f, 10);
            Box(f, 20.6f, 20.75f, 1.16f, 1.18f, wall - 0.322f, wall - 0.32f, Black);
            Tube(r, Black, new List<Vector3> { new Vector3(20.54f, 1.17f, wall - 0.23f), new Vector3(20.5f, 1.05f, wall - 0.25f), new Vector3(20.53f, 0.98f, wall - 0.2f) }, 0.006f);
            // ガラス戸（枠と暗いガラス）。
            Box(f, 21.45f, 22.75f, 0.05f, 2.15f, wall + 0.03f, wall + 0.05f, Glass);
            foreach ((float a, float c) in new[] { (21.45f, 21.52f), (22.68f, 22.75f), (22.06f, 22.12f) })
            {
                Box(f, a, c, 0.05f, 2.15f, wall, wall + 0.03f, Aluminum);
            }
            Box(f, 21.45f, 22.75f, 2.08f, 2.15f, wall, wall + 0.03f, Aluminum);
            Box(f, 21.45f, 22.75f, 0.05f, 0.15f, wall, wall + 0.03f, Aluminum);
            // シャッターボックス、軒の天井と垂木、鼻隠しと琺瑯の看板（文字なし）、錆びたトタンの波板の屋根（上の面 y 3.2）。
            Box(f, 17.95f, 22.75f, 2.2f, 2.5f, wall - 0.18f, wall, Galvanized, true);
            Bottom(m, x0, x1, Face, wall, eave, (x, z) => 0f, Timber);
            for (float x = 17.2f; x < 22.85f; x += 0.45f)
            {
                Box(f, x - 0.03f, x + 0.03f, eave - 0.07f, eave, Face + 0.03f, wall, Timber, true);
            }
            Box(f, x0, x1, eave - 0.03f, 3.15f, Face, Face + 0.04f, Timber, true);
            Box(f, 19f, 20.4f, 2.96f, 3.13f, Face - 0.01f, Face, VendWhite);
            Box(f, 19.04f, 20.36f, 2.985f, 3.105f, Face - 0.014f, Face - 0.01f, VendRed);
            Corrugated(m, Rusty, x0, x1, Face, FrontageBack, z => 3.185f, 0.13f, 0.015f, true);
            Front(m, x0, x1, 3.15f, 3.2f, 180, 1, (x, y) => Face - 0.001f, (x, y) => Rusty);
            // 丸型の郵便ポスト（左の前）と台。
            Lathe(r, VendRed, new Vector3(17.45f, 0.06f, -1.65f), new[]
            {
                new Vector2(0f, 0f), new Vector2(0.23f, 0f), new Vector2(0.23f, 1.02f), new Vector2(0.26f, 1.05f), new Vector2(0.26f, 1.08f),
                new Vector2(0.2f, 1.17f), new Vector2(0.12f, 1.23f), new Vector2(0f, 1.25f),
            }, 20);
            Box(f, 17.33f, 17.57f, 0.92f, 0.96f, -1.885f, -1.875f, Black);
            Box(f, 17.37f, 17.53f, 0.6f, 0.8f, -1.885f, -1.878f, VendWhite);
            Box(f, 17.15f, 17.75f, 0f, 0.06f, -1.95f, -1.35f, Curb);
        }

        // ---- 部品 ----

        // 壁（x0〜x1・y0〜y1、正面 zFront〜奥 zBack）を、開口（窓・戸）のまわりの箱で作る（開口の横の面は窓の奥行きの見込み）。
        private static void WallWithOpenings(TerrainSculpt.BoxBatch b, float x0, float x1, float y0, float y1, float zFront, float zBack, int part,
            List<(float X0, float X1, float Y0, float Y1)> openings)
        {
            var cuts = new List<float> { x0, x1 };
            foreach (var o in openings)
            {
                cuts.Add(o.X0);
                cuts.Add(o.X1);
            }
            cuts.Sort();
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float a = cuts[i], c = cuts[i + 1];
                if (c - a < 1e-3f)
                {
                    continue;
                }
                float mid = (a + c) * 0.5f;
                var holes = openings.FindAll(o => o.X0 <= mid && mid <= o.X1);
                holes.Sort((p, q) => p.Y0.CompareTo(q.Y0));
                float y = y0;
                foreach (var o in holes)
                {
                    if (o.Y0 - y > 1e-3f)
                    {
                        Box(b, a, c, y, o.Y0, zFront, zBack, part, y > y0);
                    }
                    y = o.Y1;
                }
                if (y1 - y > 1e-3f)
                {
                    Box(b, a, c, y, y1, zFront, zBack, part, holes.Count > 0);
                }
            }
        }

        // アルミサッシの窓（開口の中のガラスか明かり、外枠と召し合わせ、水切り、カーテン、面格子）。
        private static void Window(TerrainSculpt.BoxBatch f, float cx, float cy, float w, float h, float wall, bool lit, bool curtain, bool grille)
        {
            float a = cx - w * 0.5f, c = cx + w * 0.5f, lo = cy - h * 0.5f, hi = cy + h * 0.5f;
            Box(f, a, c, lo, hi, wall + 0.1f, wall + 0.13f, lit ? WindowGlow : Glass);
            if (curtain)
            {
                Box(f, a, a + w * 0.42f, lo, hi, wall + 0.095f, wall + 0.1f, CanvasWhite);
            }
            Box(f, a, a + 0.05f, lo, hi, wall + 0.02f, wall + 0.1f, Aluminum);
            Box(f, c - 0.05f, c, lo, hi, wall + 0.02f, wall + 0.1f, Aluminum);
            Box(f, a, c, hi - 0.05f, hi, wall + 0.02f, wall + 0.1f, Aluminum, true);
            Box(f, a, c, lo, lo + 0.05f, wall + 0.02f, wall + 0.1f, Aluminum);
            Box(f, cx - 0.025f, cx + 0.025f, lo, hi, wall + 0.04f, wall + 0.1f, Aluminum);
            Box(f, a - 0.05f, c + 0.05f, lo - 0.04f, lo, wall - 0.08f, wall + 0.1f, Aluminum, true);
            if (grille)
            {
                Box(f, a, c, lo + 0.02f, lo + 0.05f, wall - 0.07f, wall - 0.03f, Aluminum);
                Box(f, a, c, hi - 0.05f, hi - 0.02f, wall - 0.07f, wall - 0.03f, Aluminum, true);
                for (float x = a + 0.05f; x < c - 0.03f; x += 0.1f)
                {
                    Box(f, x, x + 0.02f, lo + 0.05f, hi - 0.05f, wall - 0.06f, wall - 0.04f, Aluminum);
                }
            }
        }

        // 壁の横の面に付けた室外機（wallX の壁から dir の向きへ。ファンは dir を向く）。遊ぶ面の奥（z 2.55〜3.35）。
        private static void ACUnit(TerrainSculpt.BoxBatch f, ForestMeshes m, float wallX, float dir, float y, float z)
        {
            float inner = wallX + dir * 0.12f, outer = wallX + dir * 0.42f;
            Box(f, inner, outer, y - 0.3f, y + 0.3f, z - 0.4f, z + 0.4f, VendWhite, true);
            // 壁の受けの金具と冷媒の管。
            Box(f, wallX, outer, y - 0.34f, y - 0.3f, z - 0.36f, z - 0.3f, Steel, true);
            Box(f, wallX, outer, y - 0.34f, y - 0.3f, z + 0.3f, z + 0.36f, Steel, true);
            Box(f, wallX, inner, y + 0.05f, y + 0.09f, z - 0.25f, z - 0.21f, VendWhite);
            // ファンの吹き出し口（黒い丸、格子の輪、真ん中）。
            float fx = outer + dir * 0.002f;
            var normal = dir > 0f ? Vector3.right : Vector3.left;
            Ring(m, Black, new Vector3(fx, y, z + 0.08f), normal, 0.24f, 24);
            for (int i = 1; i <= 3; i++)
            {
                Ring(m, Galvanized, new Vector3(fx + dir * 0.002f * i, y, z + 0.08f), normal, 0.24f - i * 0.06f, 20, 0.01f);
            }
            Ring(m, Galvanized, new Vector3(fx + dir * 0.008f, y, z + 0.08f), normal, 0.05f, 12);
        }

        // 正面の壁に掛けた室外機（手前へ吹き出す。下の金具）。
        private static void FacadeAC(TerrainSculpt.BoxBatch f, ForestMeshes m, float cx, float y)
        {
            const float z0 = -2.28f, z1 = -1.92f;
            Box(f, cx - 0.4f, cx + 0.4f, y, y + 0.55f, z0, z1, VendWhite, true);
            Box(f, cx - 0.38f, cx - 0.34f, y - 0.06f, y, z0 - 0.02f, z1, Steel, true);
            Box(f, cx + 0.34f, cx + 0.38f, y - 0.06f, y, z0 - 0.02f, z1, Steel, true);
            Ring(m, Black, new Vector3(cx - 0.1f, y + 0.275f, z0 - 0.002f), Vector3.back, 0.21f, 22);
            for (int i = 1; i <= 3; i++)
            {
                Ring(m, Galvanized, new Vector3(cx - 0.1f, y + 0.275f, z0 - 0.002f - 0.002f * i), Vector3.back, 0.21f - i * 0.05f, 18, 0.008f);
            }
            Tube(m, VendWhite, new Vector3(cx + 0.4f, y + 0.12f, -2.1f), new Vector3(cx + 0.55f, y + 0.12f, -1.92f), 0.025f, 8);
        }

        // BS アンテナの皿（center から axis の向きを見る皿と、受信部の腕）。
        private static void Dish(ForestMeshes r, Vector3 center, Vector3 axis, float radius)
        {
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, axis);
            var profile = new List<Vector2>();
            for (int i = 0; i <= 6; i++)
            {
                float rr = radius * i / 6f;
                profile.Add(new Vector2(rr, rr * rr / (4f * 0.2f)));
            }
            LatheRot(r, VendWhite, center, rot, profile, 20);
            var back = new List<Vector2>();
            for (int i = 6; i >= 0; i--)
            {
                float rr = radius * i / 6f;
                back.Add(new Vector2(rr, rr * rr / (4f * 0.2f) - 0.008f));
            }
            LatheRot(r, VendWhite, center, rot, back, 20);
            Tube(r, Galvanized, new List<Vector3> { center + rot * new Vector3(0f, 0f, -radius * 0.9f), center + axis * 0.2f }, 0.008f);
            r.Boulder(Black, center + axis * 0.21f, Vector3.one * 0.03f, 5, 0f, float.PositiveInfinity, 1);
        }

        // 上を向いた平らな面（粗い格子。写真の絵は世界の位置から投影する）。
        private static void Flat(ForestMeshes m, int part, float x0, float x1, float z0, float z1, float y)
        {
            int nu = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 2f));
            int nv = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / 2f));
            m.Grid(part, nu, nv, (u, v) => new Vector3(Mathf.Lerp(x0, x1, u), y, Mathf.Lerp(z0, z1, v)), false);
        }

        // 手前を向いた平らな面。
        private static void Wall(ForestMeshes m, int part, float x0, float x1, float y0, float y1, float z)
        {
            int nu = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 2f));
            int nv = Mathf.Max(1, Mathf.CeilToInt((y1 - y0) / 2f));
            m.Grid(part, nu, nv, (u, v) => new Vector3(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v), z), false);
        }

        // 波板（山は奥行きの向きに走る。height(z) が谷と山の真ん中の高さ。underside なら平らな裏の面も作る）。
        private static void Corrugated(ForestMeshes m, int part, float x0, float x1, float z0, float z1, Func<float, float> height, float pitch, float amplitude,
            bool underside)
        {
            int nu = Mathf.CeilToInt((x1 - x0) / pitch) * 6;
            m.Grid(part, nu, 2, (u, v) =>
            {
                float x = Mathf.Lerp(x0, x1, u);
                float z = Mathf.Lerp(z0, z1, v);
                return new Vector3(x, height(z) + amplitude * Mathf.Cos(2f * Mathf.PI * (x - x0) / pitch), z);
            }, false);
            if (underside)
            {
                m.Grid(part, Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 2f)), 2, (u, v) =>
                {
                    float z = Mathf.Lerp(z0, z1, v);
                    return new Vector3(Mathf.Lerp(x0, x1, u), height(z) - amplitude - 0.004f, z);
                }, true);
            }
        }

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

        // 正面を向いた円。
        private static void Disc(ForestMeshes m, int part, Vector3 center, float radius, int sides)
        {
            var loop = new List<Vector3>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                loop.Add(center + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            m.Face(part, loop, Vector3.back);
        }

        // 上を向いた円。
        private static void DiscUp(ForestMeshes m, int part, Vector3 center, float radius, int sides)
        {
            var loop = new List<Vector3>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                loop.Add(center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            m.Face(part, loop, Vector3.up);
        }

        // normal を向いた円（width を与えると、その幅の輪）。
        private static void Ring(ForestMeshes m, int part, Vector3 center, Vector3 normal, float radius, int sides, float width = 0f)
        {
            Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(normal, u);
            if (width <= 0f)
            {
                var loop = new List<Vector3>();
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    loop.Add(center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius);
                }
                m.Face(part, loop, normal);
                return;
            }
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, c = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 da = u * Mathf.Cos(a) + v * Mathf.Sin(a), dc = u * Mathf.Cos(c) + v * Mathf.Sin(c);
                m.Face(part, new List<Vector3> { center + da * (radius - width), center + da * radius, center + dc * radius, center + dc * (radius - width) }, normal);
            }
        }

        // 回転体（profile は〈半径, 高さ〉。下の真ん中から外を回って上の真ん中へ）。
        private static void Lathe(ForestMeshes m, int part, Vector3 center, IList<Vector2> profile, int sides)
        {
            LatheRot(m, part, center, Quaternion.identity, profile, sides);
        }

        // 回した回転体（rotation で軸を傾ける）。
        private static void LatheRot(ForestMeshes m, int part, Vector3 center, Quaternion rotation, IList<Vector2> profile, int sides)
        {
            int n = profile.Count - 1;
            m.Grid(part, sides, n, (u, v) =>
            {
                Vector2 p = profile[Mathf.RoundToInt(v * n)];
                float a = u * Mathf.PI * 2f;
                return center + rotation * new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x);
            }, false);
        }

        // 管（2 点を結ぶ、なめらかな円の断面）。
        private static void Tube(ForestMeshes m, int part, Vector3 a, Vector3 c, float radius, int sides)
        {
            m.Tube(part, new List<Vector3> { a, c }, new List<float> { radius, radius }, sides, true);
        }

        // 折れ線の管。
        private static void Tube(ForestMeshes m, int part, List<Vector3> path, float radius)
        {
            var radii = new List<float>();
            for (int i = 0; i < path.Count; i++)
            {
                radii.Add(radius);
            }
            m.Tube(part, path, radii, 10, true);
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
            string asphalt = TerrainSculpt.Photos.Asphalt;
            string concrete = TerrainSculpt.Photos.Concrete;
            string planks = TerrainSculpt.Photos.OldPlanks;
            // 道（舗装・断面の層・暗渠のコンクリート・白華・管）。
            parts[Asphalt] = Surface(decor, "AlleyModelAsphalt", new Color(0.2f, 0.2f, 0.21f), new Color(0.12f, 0.12f, 0.13f), new Color(0.21f, 0.21f, 0.22f), asphalt, 0.45f, 0.9f, 0.35f);
            parts[Patch] = Surface(decor, "AlleyModelAsphaltPatch", new Color(0.12f, 0.12f, 0.13f), new Color(0.07f, 0.07f, 0.08f), new Color(0.13f, 0.13f, 0.14f), asphalt, 0.6f, 0.7f, 0.4f);
            parts[Paint] = Surface(decor, "AlleyModelRoadPaint", new Color(0.72f, 0.72f, 0.69f), new Color(0.55f, 0.55f, 0.52f), new Color(0.74f, 0.74f, 0.7f), asphalt, 0.45f, 0.35f, 0.2f);
            parts[Curb] = Surface(decor, "AlleyModelConcrete", new Color(0.46f, 0.45f, 0.42f), new Color(0.32f, 0.31f, 0.29f), new Color(0.48f, 0.47f, 0.44f), concrete, 0.5f, 0.8f, 0.2f);
            parts[Pavers] = Surface(decor, "AlleyModelPavers", new Color(0.44f, 0.42f, 0.39f), new Color(0.3f, 0.29f, 0.27f), new Color(0.46f, 0.44f, 0.41f), TerrainSculpt.Photos.Pavers, 0.5f, 0.85f, 0.25f);
            parts[Gravel] = Surface(decor, "AlleyModelRoadBase", new Color(0.42f, 0.4f, 0.37f), new Color(0.28f, 0.27f, 0.25f), new Color(0.44f, 0.42f, 0.39f), TerrainSculpt.Photos.RiverPebbles, 1.4f, 0.9f, 0.1f);
            parts[Earth] = Surface(decor, "AlleyModelSubgrade", new Color(0.34f, 0.26f, 0.19f), new Color(0.22f, 0.16f, 0.12f), new Color(0.36f, 0.27f, 0.2f), TerrainSculpt.Photos.Soil, 0.5f, 0.8f, 0.05f);
            parts[Culvert] = Surface(decor, "AlleyModelCulvert", new Color(0.44f, 0.44f, 0.43f), new Color(0.3f, 0.3f, 0.29f), new Color(0.46f, 0.46f, 0.45f), concrete, 0.4f, 0.8f, 0.15f);
            parts[SewerConcrete] = Surface(decor, "AlleyModelSewerConcrete", new Color(0.28f, 0.29f, 0.28f), new Color(0.17f, 0.18f, 0.17f), new Color(0.29f, 0.3f, 0.29f), concrete, 0.4f, 0.9f, 0.45f);
            parts[Lime] = Surface(decor, "AlleyModelEfflorescence", new Color(0.66f, 0.66f, 0.62f), new Color(0.5f, 0.5f, 0.47f), new Color(0.68f, 0.68f, 0.64f), concrete, 1f, 0.4f, 0.1f);
            parts[GasPipe] = Surface(decor, "AlleyModelGasPipe", new Color(0.82f, 0.66f, 0.12f), new Color(0.62f, 0.48f, 0.08f), new Color(0.84f, 0.68f, 0.13f), concrete, 2f, 0.15f, 0.45f);
            parts[WaterPipe] = Surface(decor, "AlleyModelWaterPipe", new Color(0.12f, 0.28f, 0.62f), new Color(0.08f, 0.2f, 0.46f), new Color(0.13f, 0.3f, 0.64f), concrete, 2f, 0.15f, 0.45f);
            // 建物（モルタル・下見板・柱の木・アルミ・ガラス・トタン・錆びたトタン・タイル・スラブの小口）。
            parts[Mortar] = Surface(decor, "AlleyModelMortar", new Color(0.56f, 0.53f, 0.48f), new Color(0.4f, 0.38f, 0.34f), new Color(0.58f, 0.55f, 0.5f), concrete, 0.7f, 0.75f, 0.1f);
            parts[Clapboard] = Surface(decor, "AlleyModelClapboard", new Color(0.33f, 0.24f, 0.17f), new Color(0.2f, 0.14f, 0.1f), new Color(0.35f, 0.25f, 0.18f), planks, 0.5f, 0.85f, 0.1f);
            parts[Timber] = Surface(decor, "AlleyModelTimber", new Color(0.2f, 0.14f, 0.1f), new Color(0.12f, 0.08f, 0.06f), new Color(0.21f, 0.15f, 0.11f), planks, 0.6f, 0.7f, 0.2f);
            parts[Aluminum] = Surface(decor, "AlleyModelAluminum", new Color(0.66f, 0.67f, 0.66f), new Color(0.5f, 0.51f, 0.5f), new Color(0.68f, 0.69f, 0.68f), concrete, 2f, 0.12f, 0.75f);
            parts[Glass] = Surface(decor, "AlleyModelGlass", new Color(0.05f, 0.06f, 0.08f), new Color(0.04f, 0.05f, 0.06f), new Color(0.05f, 0.06f, 0.08f), concrete, 1f, 0.05f, 0.95f);
            parts[Galvanized] = Surface(decor, "AlleyModelGalvanized", new Color(0.52f, 0.54f, 0.55f), new Color(0.38f, 0.4f, 0.41f), new Color(0.54f, 0.56f, 0.57f), TerrainSculpt.Photos.RustyMetal, 0.8f, 0.4f, 0.55f);
            parts[Rusty] = Surface(decor, "AlleyModelRustyTin", new Color(0.4f, 0.24f, 0.15f), new Color(0.26f, 0.14f, 0.08f), new Color(0.42f, 0.25f, 0.16f), TerrainSculpt.Photos.RustyPaintedMetal, 0.6f, 0.9f, 0.3f);
            parts[Tile] = Surface(decor, "AlleyModelFacadeTile", new Color(0.52f, 0.42f, 0.33f), new Color(0.36f, 0.28f, 0.21f), new Color(0.54f, 0.44f, 0.34f), TerrainSculpt.Photos.DarkBrick, 0.9f, 0.75f, 0.3f);
            parts[SlabEdge] = Surface(decor, "AlleyModelSlabEdge", new Color(0.62f, 0.6f, 0.56f), new Color(0.46f, 0.44f, 0.41f), new Color(0.64f, 0.62f, 0.58f), concrete, 0.6f, 0.6f, 0.15f);
            // 鉄と設備（塗装の鉄・縞鋼板・FRP・帆布・コンクリート柱・磁器・黄色の塗装・黒）。
            parts[Steel] = Surface(decor, "AlleyModelPaintedSteel", new Color(0.22f, 0.23f, 0.25f), new Color(0.14f, 0.15f, 0.16f), new Color(0.23f, 0.24f, 0.26f), TerrainSculpt.Photos.RustyPaintedMetal, 0.8f, 0.3f, 0.45f);
            parts[Checker] = Surface(decor, "AlleyModelCheckerPlate", new Color(0.42f, 0.43f, 0.44f), new Color(0.3f, 0.31f, 0.32f), new Color(0.44f, 0.45f, 0.46f), TerrainSculpt.Photos.MetalPlate, 1.2f, 0.9f, 0.55f);
            parts[Frp] = Surface(decor, "AlleyModelFrpTank", new Color(0.58f, 0.66f, 0.68f), new Color(0.44f, 0.5f, 0.52f), new Color(0.6f, 0.68f, 0.7f), concrete, 1.2f, 0.25f, 0.35f);
            parts[CanvasRed] = Surface(decor, "AlleyModelCanvasRed", new Color(0.6f, 0.1f, 0.09f), new Color(0.42f, 0.06f, 0.05f), new Color(0.62f, 0.11f, 0.1f), concrete, 1.5f, 0.25f, 0.15f);
            parts[CanvasWhite] = Surface(decor, "AlleyModelCanvasWhite", new Color(0.78f, 0.76f, 0.7f), new Color(0.6f, 0.58f, 0.53f), new Color(0.8f, 0.78f, 0.72f), concrete, 1.5f, 0.25f, 0.15f);
            parts[PoleConcrete] = Surface(decor, "AlleyModelPoleConcrete", new Color(0.6f, 0.6f, 0.57f), new Color(0.44f, 0.44f, 0.42f), new Color(0.62f, 0.62f, 0.59f), concrete, 0.8f, 0.7f, 0.2f);
            parts[Porcelain] = Surface(decor, "AlleyModelPorcelain", new Color(0.86f, 0.86f, 0.84f), new Color(0.7f, 0.7f, 0.68f), new Color(0.88f, 0.88f, 0.86f), concrete, 2f, 0.05f, 0.9f);
            parts[Yellow] = Surface(decor, "AlleyModelYellowPaint", new Color(0.86f, 0.68f, 0.1f), new Color(0.66f, 0.5f, 0.06f), new Color(0.88f, 0.7f, 0.11f), concrete, 1.5f, 0.3f, 0.35f);
            parts[Black] = Surface(decor, "AlleyModelBlackPaint", new Color(0.05f, 0.05f, 0.06f), new Color(0.04f, 0.04f, 0.05f), new Color(0.05f, 0.05f, 0.06f), concrete, 1.5f, 0.2f, 0.4f);
            // 自販機の塗装と暗がりと暖簾。
            parts[VendRed] = Surface(decor, "AlleyModelVendingRed", new Color(0.66f, 0.07f, 0.07f), new Color(0.5f, 0.05f, 0.05f), new Color(0.68f, 0.08f, 0.08f), concrete, 2f, 0.1f, 0.7f);
            parts[VendWhite] = Surface(decor, "AlleyModelVendingWhite", new Color(0.84f, 0.85f, 0.85f), new Color(0.7f, 0.71f, 0.71f), new Color(0.86f, 0.87f, 0.87f), concrete, 2f, 0.1f, 0.7f);
            parts[VendBlue] = Surface(decor, "AlleyModelVendingBlue", new Color(0.1f, 0.24f, 0.6f), new Color(0.07f, 0.17f, 0.45f), new Color(0.11f, 0.26f, 0.62f), concrete, 2f, 0.1f, 0.7f);
            parts[Void] = Surface(decor, "AlleyModelDarkRecess", new Color(0.02f, 0.02f, 0.025f), new Color(0.02f, 0.02f, 0.025f), new Color(0.02f, 0.02f, 0.025f), concrete, 1f, 0f, 0f);
            parts[Noren] = Surface(decor, "AlleyModelNoren", new Color(0.12f, 0.16f, 0.4f), new Color(0.08f, 0.1f, 0.28f), new Color(0.13f, 0.17f, 0.42f), concrete, 1.5f, 0.3f, 0.05f);
            // 光る物（窓・店の中・ちょうちん・行灯・自販機・値段の表示・看板・投光器）。
            string folder = decor.Folder;
            parts[WindowGlow] = Emissive("AlleyModelWindowGlow", new Color(1f, 0.72f, 0.42f), 1.5f, folder);
            parts[ShopGlow] = Emissive("AlleyModelShopGlow", new Color(1f, 0.6f, 0.3f), 1.6f, folder);
            parts[LanternGlow] = Emissive("AlleyModelChochinGlow", new Color(1f, 0.28f, 0.14f), 2.2f, folder);
            parts[SignGlow] = Emissive("AlleyModelAndonGlow", new Color(1f, 0.86f, 0.5f), 1.8f, folder);
            parts[VendGlow] = Emissive("AlleyModelVendingGlow", new Color(0.92f, 0.97f, 1f), 1.9f, folder);
            parts[LedGlow] = Emissive("AlleyModelLedGlow", new Color(0.35f, 1f, 0.45f), 2.2f, folder);
            parts[BoardMagenta] = Emissive("AlleyModelBillboardMagenta", new Color(1f, 0.28f, 0.68f), 1.1f, folder);
            parts[BoardCyan] = Emissive("AlleyModelBillboardCyan", new Color(0.25f, 0.8f, 1f), 0.6f, folder);
            parts[FloodGlow] = Emissive("AlleyModelFloodlightGlow", new Color(1f, 0.95f, 0.85f), 2.4f, folder);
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
