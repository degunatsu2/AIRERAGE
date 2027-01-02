using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 埠頭（FROZEN WHARF）の足場と小物の模型（2026-12-09。古いステージの足場と小物を秋の森とからくり屋敷の質感に上げる第 6 弾。
    /// docs/16 6.26 に調べたことと出典）。地形の箱の見た目は外し（当たりとオレンジの縁は残る）、港の実物の構造から作る:
    /// - 岸壁: 鋼管杭の上の桟橋（杭頭のコンクリートの受け・縦横の梁・床版）。正面は上部工（コーピング）のコンクリートと目地、
    ///   縦の V 形の防舷材（ゴム）、はしご。上は舗装と目地・黄色の縁の線・排水の溝蓋・マンホール。両端にも防舷材。
    /// - 係船柱（ボラード）: 鋳鉄の曲柱（頭の張り出し）と、ボルトで留めた台座。タグボートの上も同じ形。
    /// - コンテナ: 20 フィートの鋼製の箱（台形の波板の側板・上下の側桁・隅柱と隅金具・フォークポケット・扉の 4 本の閂と
    ///   カムの受け・屋根のへこみ・錆の筋・番号）。扉はステージの真ん中の側。海に浮かぶ灰色のコンテナは水際の藻と錆。
    /// - タグボート: 船体の曲面（船底の赤・黒の外板・白い線・甲板の塗装）、舷側のゴムの防舷材と船首の大きな防舷材、
    ///   吊るしたタイヤ、操舵室（窓・ひさし・ワイパー・扉・丸窓・舷灯・救命浮環）、門形のマスト（レーダー・マスト灯）。
    /// - クレーン（遊ぶ面の脚と桁）: 箱形の脚（隅の山形鋼・ダイヤフラムの線・点検口・番号の板・警戒の帯・走行の台車と車輪と
    ///   レール）、箱桁（上下のフランジ・垂直スチフナー・水平スチフナー・添え板とボルト・トロリーのレールと点検通路・端の警戒の縞）。
    /// - 灯台の前の柱: 亜鉛めっきの鋼の格子の塔（4 本の柱・水平材・X の筋交い・中のはしごと踊り場）と、上のグレーチングの床。
    /// - 倉庫: 片持ちの庇（折板の屋根・鼻隠しと樋・下の照明）と、奥の建屋（波板の外壁・コンクリートの腰壁・シャッター・扉・窓・
    ///   看板・縦樋・切妻の屋根）。
    /// 模型は遊ぶ面の当たり（x・y）の外に出さない（正面は z −2.0 付近、上の面は当たりの上の面の少し下）。遊ぶ面の奥（z が 2.4 より奥）は
    /// 背景として当たりの外へ出てよい。動くコンテナ・荷台・ボラードの見た目（HollowContainer・Pallet・SlidingBollard）は動くので、
    /// 世界の位置から絵を投影しない材質（URP の Lit）で作る。
    /// </summary>
    internal static class WharfDecor
    {
        private const string Stage = "FrozenWharf";

        // 部分（材質）の番号。どの網も同じ並びの材質を持つ（使わない部分は空）。
        private const int Concrete = 0;
        private const int Pavement = 1;
        private const int Yellow = 2;
        private const int White = 3;
        private const int Rubber = 4;
        private const int CastIron = 5;
        private const int Steel = 6;
        private const int SteelDark = 7;
        private const int CraneBlue = 8;
        private const int Black = 9;
        private const int BoxBlue = 10;
        private const int BoxGreen = 11;
        private const int BoxOrange = 12;
        private const int BoxGrey = 13;
        private const int BoxMaroon = 14;
        private const int BoxTeal = 15;
        private const int BoxWhite = 16;
        private const int HullBlack = 17;
        private const int HullRed = 18;
        private const int Superstructure = 19;
        private const int Glass = 20;
        private const int DeckPaint = 21;
        private const int Lamp = 22;
        private const int NavRed = 23;
        private const int NavGreen = 24;
        private const int Cladding = 25;
        private const int Slime = 26;
        private const int Rust = 27;
        private const int Checker = 28;
        private const int Rope = 29;
        private const int PartCount = 30;

        // 岸壁（西。東は鏡）の範囲と高さ、遊ぶ面の奥へ続く桟橋の奥の端。
        private const float QuayOuter = -48f;
        private const float QuayInner = -20f;
        private const float QuayBottom = -0.6f;
        private const float QuayTop = 1f;
        private const float PavementTop = 0.99f;
        private const float QuayBack = 10f;

        // 海の水面（Sea の水の判定の上の面）と、杭の下の端（撃破の線の下）。
        private const float SeaLevel = -5f;
        private const float PileFoot = -12.5f;

        // タグボートの甲板と竜骨の高さ。
        private const float TugTop = -3.01f;
        private const float TugKeel = -7f;

        // クレーンの脚の中心（x）と、桁の下と上の面。
        private const float CraneLegX = 25.5f;
        private const float BeamBottom = 24.5f;
        private const float BeamTop = 25.9f;

        public static void Dress(StageDecor decor, IList<float> bollardXs)
        {
            HideTerrain(decor);
            var root = new GameObject("WharfModels").transform;
            root.SetParent(decor.Root, false);
            Material[] parts = Parts(decor);

            var quays = new TerrainSculpt.BoxBatch(PartCount);
            var boxes = new TerrainSculpt.BoxBatch(PartCount);
            var steel = new TerrainSculpt.BoxBatch(PartCount);
            var tug = new TerrainSculpt.BoxBatch(PartCount);
            var building = new TerrainSculpt.BoxBatch(PartCount);
            var round = new ForestMeshes(PartCount);
            var hull = new ForestMeshes(PartCount);

            foreach (float s in new[] { 1f, -1f })
            {
                Quay(quays, round, s);
                Crane(steel, round, s);
            }
            foreach (float x in bollardXs)
            {
                // 岸壁の端ぎりぎりのボラードは、台座を岸壁の端で切る（柱の頭だけが端から少し出る）。
                Bollard(round, quays, new Vector3(x, PavementTop, 0f), 1f, -QuayOuter);
            }
            Containers(boxes);
            Tug(tug, hull);
            foreach (float x in new[] { -5f, 5f })
            {
                Bollard(round, tug, new Vector3(x, TugTop, 0f), 1f);
            }
            LighthouseTower(steel);
            Warehouse(building, round);

            Place(quays, decor, root, "WharfQuays", parts);
            Place(boxes, decor, root, "WharfContainers", parts);
            Place(steel, decor, root, "WharfSteelwork", parts);
            Place(tug, decor, root, "WharfTugFittings", parts);
            Place(building, decor, root, "WharfWarehouse", parts);
            round.Place(Stage, "WharfRoundParts", root, parts);
            hull.Place(Stage, "WharfTugHull", root, parts);
        }

        // 地形の箱の見た目をすべて外す（当たりとオレンジの縁は残る）。模型の印として、名前 + "Model" の空の物体を置く（StageDressing は
        // ブロックを作らない。ほかの作り直したステージと同じ決まり）。
        private static void HideTerrain(StageDecor decor)
        {
            GameObject terrain = GameObject.Find("Terrain");
            if (terrain == null)
            {
                throw new InvalidOperationException("埠頭の地形（Terrain）が見つからない");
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

        // ---- 岸壁 ----

        // 鋼管杭の桟橋: 杭の上のコンクリートの受け、縦横の梁、床版と舗装。正面は上部工（コーピング）と防舷材とはしご。
        private static void Quay(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            const float xa = QuayOuter;
            const float xb = QuayInner;
            const float end = 0.3f;
            // 舗装（遊ぶ面の奥の桟橋まで続く）と、正面の縁の鋼の段鼻。
            B(b, s, xa, xb, 0.86f, PavementTop, -2f, QuayBack, Pavement);
            B(b, s, xa, xb, 0.93f, 0.995f, -2.012f, -1.95f, Steel);
            // 上部工（正面の梁）と、床版・横の梁・縦の梁（下から見える）。
            B(b, s, xa + end, xb - end, QuayBottom, 0.86f, -2f, -1.3f, Concrete, true);
            B(b, s, xa + end, xb - end, 0.35f, 0.86f, -1.3f, QuayBack, Concrete, true);
            for (float x = xa + 1.2f; x < xb - 0.5f; x += 4f)
            {
                B(b, s, x - 0.25f, x + 0.25f, QuayBottom, 0.35f, -1.3f, QuayBack, Concrete, true);
            }
            foreach (float z in new[] { 1f, 3.2f, 6.6f })
            {
                B(b, s, xa + end, xb - end, QuayBottom + 0.1f, 0.35f, z - 0.3f, z + 0.3f, Concrete, true);
            }
            B(b, s, xa + end, xb - end, QuayBottom, 0.35f, QuayBack - 0.6f, QuayBack, Concrete, true);
            // 上部工の目地（約 7m ごと）と、舗装の目地（切れ目）。
            for (float x = xa + 7f; x < xb - 1f; x += 7f)
            {
                B(b, s, x - 0.015f, x + 0.015f, QuayBottom, 0.86f, -2.004f, -2f, SteelDark);
                B(b, s, x - 0.012f, x + 0.012f, PavementTop, PavementTop + 0.0015f, -1.94f, QuayBack, SteelDark);
            }
            foreach (float z in new[] { 1.1f, 4.4f, 7.7f })
            {
                B(b, s, xa + 0.05f, xb - 0.05f, PavementTop, PavementTop + 0.0015f, z - 0.012f, z + 0.012f, SteelDark);
            }
            // 縁の黄色の線（水際の注意）と、奥の白い区画の線。
            B(b, s, xa + 0.2f, xb - 0.2f, PavementTop, PavementTop + 0.0025f, -1.84f, -1.7f, Yellow);
            B(b, s, xa + 0.6f, xb - 0.6f, PavementTop, PavementTop + 0.0025f, 5.2f, 5.32f, White);
            // 正面の縦の V 形の防舷材（鋼の取り付け板・ゴムの胴・当たる面）。
            for (float x = xa + 3.5f; x < xb - 1f; x += 6.5f)
            {
                B(b, s, x - 0.38f, x + 0.38f, -0.55f, 0.8f, -2.03f, -2f, Steel);
                B(b, s, x - 0.3f, x + 0.3f, -0.5f, 0.75f, -2.2f, -2.03f, Rubber);
                // 当たる面の鋼の枠（塗装）と、低摩擦の樹脂のパッド。
                B(b, s, x - 0.34f, x + 0.34f, -0.52f, 0.77f, -2.26f, -2.2f, Yellow);
                foreach ((float pa, float pb) in new[] { (-0.46f, 0.08f), (0.18f, 0.72f) })
                {
                    B(b, s, x - 0.27f, x + 0.27f, pa, pb, -2.3f, -2.26f, Rubber);
                }
                foreach (float bx in new[] { -0.33f, 0.33f })
                {
                    foreach (float by in new[] { -0.47f, 0.72f })
                    {
                        B(b, s, x + bx - 0.03f, x + bx + 0.03f, by - 0.03f, by + 0.03f, -2.05f, -2.03f, Steel);
                    }
                }
            }
            // 両端（海の側）の防舷材（上部工の端の面から、当たりの端まで。dir は端から内向き）。
            foreach ((float face, float dir) in new[] { (xb, -1f), (xa, 1f) })
            {
                float inner = face + dir * end;
                foreach (float zc in new[] { -1.1f, 1.1f })
                {
                    B(b, s, inner, inner - dir * 0.04f, -0.55f, 0.8f, zc - 0.75f, zc + 0.75f, Steel);
                    B(b, s, inner - dir * 0.04f, face + dir * 0.05f, -0.5f, 0.75f, zc - 0.65f, zc + 0.65f, Rubber);
                    B(b, s, face + dir * 0.05f, face, -0.42f, 0.67f, zc - 0.45f, zc + 0.45f, Rubber);
                }
            }
            // はしご（上部工の正面。防舷材の間。黄色の手すりの頭）。
            float lx = xa + 12.6f;
            foreach (float rx in new[] { -0.25f, 0.25f })
            {
                B(b, s, lx + rx - 0.03f, lx + rx + 0.03f, QuayBottom, 0.9f, -2.12f, -2f, Steel);
                B(b, s, lx + rx - 0.035f, lx + rx + 0.035f, 0.9f, PavementTop, -2.13f, -2f, Yellow);
            }
            for (float y = QuayBottom + 0.15f; y < 0.85f; y += 0.3f)
            {
                B(b, s, lx - 0.22f, lx + 0.22f, y, y + 0.035f, -2.1f, -2.04f, Steel);
            }
            // 排水の溝蓋（舗装の上）とマンホール。
            for (float x = xa + 4f; x < xb - 1f; x += 7f)
            {
                B(b, s, x - 0.35f, x + 0.35f, PavementTop, PavementTop + 0.004f, 1.25f, 1.65f, Steel);
                for (float gx = -0.3f; gx <= 0.3f; gx += 0.06f)
                {
                    B(b, s, x + gx - 0.012f, x + gx + 0.012f, PavementTop + 0.004f, PavementTop + 0.005f, 1.3f, 1.6f, SteelDark);
                }
            }
            foreach (float x in new[] { xa + 6f, xb - 9f })
            {
                Vector3 c = new Vector3(s * x, PavementTop, 0.6f);
                m.Tube(Steel, new[] { c, c + Vector3.up * 0.006f }, new[] { 0.34f, 0.34f }, 20, true);
                m.Tube(SteelDark, new[] { c + Vector3.up * 0.006f, c + Vector3.up * 0.007f }, new[] { 0.26f, 0.26f }, 20, true);
            }
            // 鋼管杭（梁の下。奥だけ。泳いで通る遊ぶ面には立てない）: 杭頭のコンクリートの受け、水際の藻、水の上の塗装。
            for (float x = xa + 1.2f; x < xb - 0.5f; x += 4f)
            {
                foreach (float z in new[] { 3.2f, 6.6f, 9.4f })
                {
                    B(b, s, x - 0.55f, x + 0.55f, QuayBottom - 0.4f, QuayBottom, z - 0.55f, z + 0.55f, Concrete, true);
                    Vector3 foot = new Vector3(s * x, PileFoot, z);
                    m.Tube(Rust, new[] { foot, new Vector3(foot.x, SeaLevel - 0.6f, z) }, new[] { 0.4f, 0.4f }, 14, false);
                    m.Tube(Slime, new[] { new Vector3(foot.x, SeaLevel - 0.6f, z), new Vector3(foot.x, SeaLevel + 0.7f, z) }, new[] { 0.42f, 0.42f }, 14, false);
                    m.Tube(SteelDark, new[] { new Vector3(foot.x, SeaLevel + 0.7f, z), new Vector3(foot.x, QuayBottom - 0.4f, z) }, new[] { 0.4f, 0.4f }, 14, false);
                }
            }
        }

        // 係船柱（鋳鉄の曲柱）。base は台座の下の中心、scale は大きさの倍率（高さ 0.9m × scale）。
        // maxX は台座の右の端の上限（岸壁の端で切る）。
        private static void Bollard(ForestMeshes m, TerrainSculpt.BoxBatch b, Vector3 basePoint, float scale, float maxX = float.MaxValue)
        {
            float k = scale;
            float right = Mathf.Min(basePoint.x + 0.4f * k, maxX);
            Box(b, basePoint.x - 0.4f * k, right, basePoint.y, basePoint.y + 0.06f * k, basePoint.z - 0.4f * k, basePoint.z + 0.4f * k, CastIron);
            foreach (float bx in new[] { -0.3f, 0.3f })
            {
                foreach (float bz in new[] { -0.3f, 0.3f })
                {
                    if (basePoint.x + (bx + 0.035f) * k > right)
                    {
                        continue;
                    }
                    b.Add(basePoint + new Vector3(bx * k, 0.075f * k, bz * k), new Vector3(0.07f * k, 0.03f * k, 0.07f * k), Steel);
                }
            }
            float[] heights = { 0.06f, 0.14f, 0.3f, 0.55f, 0.68f, 0.76f, 0.82f, 0.86f, 0.89f, 0.9f };
            float[] radii = { 0.32f, 0.28f, 0.25f, 0.25f, 0.29f, 0.36f, 0.37f, 0.33f, 0.22f, 0.05f };
            var path = new Vector3[heights.Length];
            var r = new float[heights.Length];
            for (int i = 0; i < heights.Length; i++)
            {
                path[i] = basePoint + new Vector3(0f, heights[i] * k, 0f);
                r[i] = radii[i] * k;
            }
            m.Tube(CastIron, path, r, 18, true);
        }

        // ---- コンテナ ----

        private static void Containers(TerrainSculpt.BoxBatch b)
        {
            var random = new System.Random(6106);
            // 岸壁の上に積んだコンテナ（扉は真ん中の側）。
            Container(b, -42f, -36f, 1f, 3.6f, BoxBlue, true, random, false);
            Container(b, -42f, -36f, 3.6f, 6.2f, BoxOrange, true, random, false);
            Container(b, 36f, 42f, 1f, 3.6f, BoxGreen, false, random, false);
            Container(b, 36f, 42f, 3.6f, 6.2f, BoxMaroon, false, random, false);
            // クレーンの桁の上に積んだコンテナ。
            Container(b, -24f, -18f, BeamTop, BeamTop + 2.6f, BoxTeal, true, random, false);
            Container(b, -12f, -6f, BeamTop, BeamTop + 2.6f, BoxWhite, true, random, false);
            Container(b, -23.5f, -18.5f, BeamTop + 2.6f, BeamTop + 5.2f, BoxBlue, true, random, false);
            Container(b, 18f, 24f, BeamTop, BeamTop + 2.6f, BoxGreen, false, random, false);
            Container(b, 6f, 12f, BeamTop, BeamTop + 2.6f, BoxOrange, false, random, false);
            Container(b, 18.5f, 23.5f, BeamTop + 2.6f, BeamTop + 5.2f, BoxMaroon, false, random, false);
            // 岸壁の下の海に浮かぶ灰色のコンテナ（水際の藻と錆）。
            Container(b, -37f, -31f, -6.4f, -3.6f, BoxGrey, true, random, true);
            Container(b, 31f, 37f, -6.4f, -3.6f, BoxGrey, false, random, true);
        }

        // 20 フィートのコンテナ（x0〜x1・y0〜y1。奥行きは遊ぶ面の箱の z −2〜2）。扉は doorRight なら右の端、そうでなければ左の端。
        private static void Container(TerrainSculpt.BoxBatch b, float x0, float x1, float y0, float y1, int paint, bool doorRight, System.Random random,
            bool floating)
        {
            const float zf = -2f;
            const float zb = 2f;
            const float post = 0.16f;
            float top = y1 - 0.003f;
            // 隅柱と隅金具（前と奥の 4 本。正面の隅金具に穴）。
            foreach (bool right in new[] { false, true })
            {
                float xa = right ? x1 - post : x0;
                float xc = xa + post;
                foreach ((float za, float zc) in new[] { (zf, zf + post), (zb - post, zb) })
                {
                    Box(b, xa, xc, y0 + 0.12f, top - 0.12f, za + 0.01f, zc - 0.01f, paint);
                    Box(b, xa, xc, y0, y0 + 0.12f, za, zc, paint, true);
                    Box(b, xa, xc, top - 0.12f, top, za, zc, paint);
                    if (za < 0f)
                    {
                        Box(b, xa + 0.05f, xc - 0.05f, y0 + 0.035f, y0 + 0.085f, zf - 0.003f, zf, SteelDark);
                        Box(b, xa + 0.05f, xc - 0.05f, top - 0.085f, top - 0.035f, zf - 0.003f, zf, SteelDark);
                    }
                }
            }
            // 上下の側桁（前と奥）と、中の詰め物（外から見えない面を閉じる）。
            foreach ((float za, float zc) in new[] { (zf, zf + 0.14f), (zb - 0.14f, zb) })
            {
                Box(b, x0 + post, x1 - post, y0, y0 + 0.16f, za, zc, paint, true);
                Box(b, x0 + post, x1 - post, top - 0.1f, top, za, zc, paint);
            }
            Box(b, x0 + post, x1 - post, y0 + 0.16f, top - 0.1f, zf + 0.12f, zb - 0.12f, paint);
            // 正面の側板: 台形の波板（外の平らな面・斜めの面・奥の面）。
            float panelBottom = y0 + 0.16f;
            float panelTop = top - 0.1f;
            Box(b, x0 + post, x1 - post, panelBottom, panelTop, zf + 0.1f, zf + 0.12f, paint);
            for (float x = x0 + post + 0.04f; x + 0.2f < x1 - post; x += 0.28f)
            {
                Box(b, x + 0.035f, x + 0.145f, panelBottom, panelTop, zf + 0.05f, zf + 0.1f, paint);
                Slant(b, new Vector2(x, zf + 0.1f), new Vector2(x + 0.035f, zf + 0.05f), panelBottom, panelTop, paint);
                Slant(b, new Vector2(x + 0.145f, zf + 0.05f), new Vector2(x + 0.18f, zf + 0.1f), panelBottom, panelTop, paint);
            }
            // 屋根（少し低い板と、浅いへこみの列）。
            Box(b, x0 + post, x1 - post, top - 0.045f, top - 0.015f, zf + 0.14f, zb - 0.14f, paint);
            for (float x = x0 + 0.4f; x + 0.3f < x1 - 0.3f; x += 0.6f)
            {
                Box(b, x, x + 0.3f, top - 0.015f, top - 0.006f, zf + 0.3f, zb - 0.3f, paint);
            }
            // フォークポケット（20 フィートの下の側桁の 2 つの穴）。
            float mid = (x0 + x1) * 0.5f;
            if (x1 - x0 > 5.5f)
            {
                foreach (float fx in new[] { -1.03f, 1.03f })
                {
                    Box(b, mid + fx - 0.18f, mid + fx + 0.18f, y0 + 0.025f, y0 + 0.13f, zf - 0.003f, zf, SteelDark);
                }
            }
            // 扉の端: 枠（上のヘッダーと下の敷居）、2 枚の扉と横の波、4 本の閂とカムの受け、取っ手。
            float o = doorRight ? 1f : -1f;
            float xe = doorRight ? x1 : x0;
            float zIn0 = zf + post;
            float zIn1 = zb - post;
            Box(b, Mathf.Min(xe, xe - o * post), Mathf.Max(xe, xe - o * post), top - 0.25f, top, zIn0, zIn1, paint);
            Box(b, Mathf.Min(xe, xe - o * post), Mathf.Max(xe, xe - o * post), y0, y0 + 0.22f, zIn0, zIn1, paint);
            float doorFace = xe - o * 0.03f;
            foreach ((float za, float zc) in new[] { (zIn0, -0.01f), (0.01f, zIn1) })
            {
                Box(b, Mathf.Min(doorFace, doorFace - o * 0.03f), Mathf.Max(doorFace, doorFace - o * 0.03f), y0 + 0.22f, top - 0.25f, za, zc, paint);
                for (float y = y0 + 0.42f; y < top - 0.45f; y += 0.36f)
                {
                    Box(b, Mathf.Min(doorFace, doorFace + o * 0.012f), Mathf.Max(doorFace, doorFace + o * 0.012f), y, y + 0.16f, za + 0.04f, zc - 0.04f, paint);
                }
            }
            foreach (float zc in new[] { -1.45f, -0.55f, 0.55f, 1.45f })
            {
                Box(b, Mathf.Min(doorFace, xe - o * 0.002f), Mathf.Max(doorFace, xe - o * 0.002f), y0 + 0.16f, top - 0.18f, zc - 0.025f, zc + 0.025f, Steel);
                foreach (float yk in new[] { y0 + 0.16f, top - 0.28f })
                {
                    Box(b, Mathf.Min(doorFace, xe - o * 0.002f), Mathf.Max(doorFace, xe - o * 0.002f), yk, yk + 0.1f, zc - 0.05f, zc + 0.05f, Steel);
                }
                float handle = y0 + 1.1f;
                Box(b, Mathf.Min(doorFace, xe - o * 0.004f), Mathf.Max(doorFace, xe - o * 0.004f), handle, handle + 0.05f,
                    zc + (zc < 0f ? 0.03f : -0.33f), zc + (zc < 0f ? 0.33f : -0.03f), Steel);
            }
            // 扉の銘板（CSC の板）。
            Box(b, Mathf.Min(doorFace, doorFace + o * 0.016f), Mathf.Max(doorFace, doorFace + o * 0.016f), y0 + 1.5f, y0 + 1.7f, 0.12f, 0.42f, Steel);
            // 反対の端の壁（縦の波）。
            float xo = doorRight ? x0 : x1;
            float wall = xo + o * 0.06f;
            Box(b, Mathf.Min(wall, wall + o * 0.03f), Mathf.Max(wall, wall + o * 0.03f), y0 + 0.16f, top - 0.1f, zIn0, zIn1, paint);
            for (float z = zIn0 + 0.1f; z + 0.12f < zIn1; z += 0.28f)
            {
                Box(b, wall, xo + o * 0.002f, y0 + 0.16f, top - 0.1f, z, z + 0.11f, paint);
            }
            // 番号（右上の白い 2 行）と錆の筋。
            float codeX = doorRight ? x0 + 0.5f : x1 - 1.4f;
            Box(b, codeX, codeX + 0.9f, top - 0.36f, top - 0.29f, zf + 0.044f, zf + 0.05f, BoxWhite);
            Box(b, codeX, codeX + 0.5f, top - 0.48f, top - 0.41f, zf + 0.044f, zf + 0.05f, BoxWhite);
            int streaks = floating ? 7 : 3;
            for (int i = 0; i < streaks; i++)
            {
                float xs = x0 + post + 0.13f + 0.28f * random.Next(0, Mathf.Max(1, (int)((x1 - x0 - 0.6f) / 0.28f)));
                float length = Range(random, 0.3f, floating ? 1.6f : 1f);
                float width = Range(random, 0.03f, 0.08f);
                Box(b, xs - width * 0.5f, xs + width * 0.5f, panelTop - length, panelTop, zf + 0.047f, zf + 0.05f, Rust);
            }
            if (floating)
            {
                // 水際の藻（水面の少し上まで）と、喫水の線の錆。
                Box(b, x0 + 0.02f, x1 - 0.02f, SeaLevel - 0.2f, SeaLevel + 0.28f, zf - 0.006f, zf + 0.1f, Slime);
                Box(b, x0 + 0.02f, x1 - 0.02f, SeaLevel + 0.28f, SeaLevel + 0.36f, zf - 0.004f, zf + 0.1f, Rust);
            }
        }

        // 波板の斜めの面（x・z の 2 点 p → q を結ぶ細い板。高さ y0〜y1）。
        private static void Slant(TerrainSculpt.BoxBatch b, Vector2 p, Vector2 q, float y0, float y1, int part)
        {
            float dx = q.x - p.x;
            float dz = q.y - p.y;
            float length = Mathf.Sqrt(dx * dx + dz * dz);
            float yaw = Mathf.Atan2(-dz, dx) * Mathf.Rad2Deg;
            var center = new Vector3((p.x + q.x) * 0.5f, (y0 + y1) * 0.5f, (p.y + q.y) * 0.5f);
            b.Add(center, new Vector3(length, y1 - y0, 0.006f), part, Quaternion.Euler(0f, yaw, 0f), false, true);
        }

        // ---- タグボート ----

        private static float TugV(float y)
        {
            return (y - TugKeel) / (TugTop - TugKeel);
        }

        // 船尾（左。下ほど切り上がる）と船首（右。下ほど引っ込む）の x。
        private static float SternX(float y)
        {
            float t = (TugTop - y) / (TugTop - TugKeel);
            return -5.78f + 0.9f * t * t;
        }

        private static float BowX(float y)
        {
            float t = (TugTop - y) / (TugTop - TugKeel);
            return 5.6f - 1.7f * Mathf.Pow(t, 1.5f);
        }

        // 半幅（u は船尾 0 → 船首 1、v は竜骨 0 → 甲板 1）。船首は上ほどふくらむ。
        private static float HullHalf(float u, float v)
        {
            float section = 0.32f + 0.68f * (1f - Mathf.Pow(1f - v, 2.6f));
            float plan = 1f;
            if (u > 0.55f)
            {
                float t = (u - 0.55f) / 0.45f;
                float e = 1.8f + 1.6f * v;
                plan = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(t, e))) * 0.95f + 0.05f;
            }
            else if (u < 0.1f)
            {
                plan = 0.88f + 0.12f * (u / 0.1f);
            }
            return 1.98f * section * plan;
        }

        private static Vector3 HullPoint(float u, float v, float side)
        {
            float y = Mathf.Lerp(TugKeel, TugTop, v);
            return new Vector3(Mathf.Lerp(SternX(y), BowX(y), u), y, side * HullHalf(u, v));
        }

        // 船体の表面の z（手前の側。x の位置と高さ y で）。
        private static float HullFrontZ(float x, float y)
        {
            float u = Mathf.Clamp01((x - SternX(y)) / (BowX(y) - SternX(y)));
            return -HullHalf(u, TugV(y));
        }

        private static void Tug(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            const int nu = 48;
            // 船体: 船底の赤（水の下）・黒の外板・白い線・黒の舷縁。手前と奥の 2 面。
            void Band(float yA, float yB, int part, int nv)
            {
                float vA = TugV(yA);
                float vB = TugV(yB);
                foreach (float side in new[] { -1f, 1f })
                {
                    m.Grid(nu, nv, (u, w) => HullPoint(u, Mathf.Lerp(vA, vB, w), side), side < 0f, (u, w) => part);
                }
            }
            Band(TugKeel, SeaLevel, HullRed, 10);
            Band(SeaLevel, -3.5f, HullBlack, 6);
            Band(-3.5f, -3.32f, White, 2);
            Band(-3.32f, TugTop, HullBlack, 2);
            // 船底の平らな面。
            m.Grid(nu, 4, (u, w) =>
            {
                Vector3 p = HullPoint(u, 0f, 1f);
                return new Vector3(p.x, TugKeel, Mathf.Lerp(-p.z, p.z, w));
            }, false, (u, w) => HullRed);
            // 船尾の板（水の下は赤、上は黒）。
            foreach ((float yA, float yB, int part) in new[] { (TugKeel, SeaLevel, HullRed), (SeaLevel, TugTop, HullBlack) })
            {
                var loop = new List<Vector3>();
                for (int i = 0; i <= 8; i++)
                {
                    loop.Add(HullPoint(0f, Mathf.Lerp(TugV(yA), TugV(yB), i / 8f), -1f));
                }
                for (int i = 8; i >= 0; i--)
                {
                    loop.Add(HullPoint(0f, Mathf.Lerp(TugV(yA), TugV(yB), i / 8f), 1f));
                }
                m.Face(part, loop, Vector3.left);
            }
            // 甲板（緑がかった灰色の塗装）。
            var deck = new List<Vector3>();
            for (int i = 0; i <= nu; i++)
            {
                deck.Add(HullPoint(i / (float)nu, 1f, -1f));
            }
            for (int i = nu; i >= 0; i--)
            {
                deck.Add(HullPoint(i / (float)nu, 1f, 1f));
            }
            m.Face(DeckPaint, deck, Vector3.up);
            // 舷側のゴムの防舷材（手前と奥）と、船尾の横の防舷材、船首の大きな防舷材。
            float fenderY = -3.4f;
            foreach (float side in new[] { -1f, 1f })
            {
                var path = new List<Vector3>();
                for (int i = 0; i <= 40; i++)
                {
                    float u = Mathf.Lerp(0.02f, 0.97f, i / 40f);
                    Vector3 p = HullPoint(u, TugV(fenderY), side);
                    path.Add(p + new Vector3(0f, 0f, side * 0.08f));
                }
                m.Tube(Rubber, path, new[] { 0.16f }, 10, true);
            }
            m.Tube(Rubber, new[]
            {
                new Vector3(SternX(fenderY) - 0.04f, fenderY, HullFrontZ(SternX(fenderY) + 0.01f, fenderY) + 0.1f),
                new Vector3(SternX(fenderY) - 0.04f, fenderY, -HullFrontZ(SternX(fenderY) + 0.01f, fenderY) - 0.1f),
            }, new[] { 0.16f }, 10, true);
            var stem = new List<Vector3>();
            for (int i = 0; i <= 10; i++)
            {
                float y = Mathf.Lerp(-3.25f, -5.3f, i / 10f);
                stem.Add(new Vector3(BowX(y) + 0.04f, y, 0f));
            }
            m.Tube(Rubber, stem, new[] { 0.34f }, 14, true);
            // 吊るしたタイヤ（手前の舷側）とロープ。
            foreach (float tx in new[] { -4f, -1.8f, 0.6f, 3f })
            {
                const float ty = -4.15f;
                const float tr = 0.32f;
                float tz = HullFrontZ(tx, ty) - 0.13f;
                var ring = new List<Vector3>();
                for (int i = 0; i <= 16; i++)
                {
                    float a = i * Mathf.PI * 2f / 16f;
                    ring.Add(new Vector3(tx + Mathf.Cos(a) * tr, ty + Mathf.Sin(a) * tr, tz));
                }
                m.Tube(Rubber, ring, new[] { 0.11f }, 8, false);
                b.Strut(new Vector3(tx, ty + tr + 0.1f, tz), new Vector3(tx, -3.28f, HullFrontZ(tx, -3.3f) - 0.06f), 0.035f, 0.035f, Rope);
            }
            // 錨の穴（船首の手前）。
            float hx = 4.3f;
            float hy = -3.8f;
            Vector3 hawse = new Vector3(hx, hy, HullFrontZ(hx, hy) - 0.01f);
            m.Tube(Steel, new[] { hawse + new Vector3(0f, 0f, 0.05f), hawse + new Vector3(0f, 0f, -0.04f) }, new[] { 0.22f, 0.22f }, 16, true);
            m.Tube(Black, new[] { hawse + new Vector3(0f, 0f, -0.04f), hawse + new Vector3(0f, 0f, -0.045f) }, new[] { 0.15f, 0.15f }, 16, true);

            // 操舵室（下の甲板室・上の操舵室の窓・ひさし・屋根）。
            const float cx0 = -2f;
            const float cx1 = 2.5f;
            Box(b, cx0 + 0.02f, cx1 - 0.02f, TugTop, -1.45f, -1.99f, 1.99f, Superstructure);
            Box(b, cx0 + 0.1f, cx1 - 0.1f, -1.45f, -0.12f, -1.9f, 1.9f, Superstructure);
            Box(b, cx0 + 0.05f, cx1 - 0.05f, -1.5f, -1.42f, -2.04f, 1.99f, Steel);
            Box(b, cx0 + 0.05f, cx1 - 0.05f, -0.12f, -0.015f, -1.95f, 1.95f, Superstructure);
            Box(b, cx0 + 0.05f, cx1 - 0.05f, -0.37f, -0.3f, -2.15f, -1.9f, Superstructure, true);
            // 正面の窓（5 枚）と、窓枠・ワイパー。
            const float wy0 = -1.15f;
            const float wy1 = -0.42f;
            float wx0 = cx0 + 0.25f;
            float wx1 = cx1 - 0.25f;
            float pane = (wx1 - wx0 - 4f * 0.08f) / 5f;
            Box(b, wx0, wx1, wy0, wy1, -1.915f, -1.9f, Glass);
            for (int i = 1; i < 5; i++)
            {
                float mx = wx0 + i * (pane + 0.08f) - 0.08f;
                Box(b, mx, mx + 0.08f, wy0, wy1, -1.93f, -1.9f, Superstructure);
            }
            Box(b, wx0 - 0.05f, wx1 + 0.05f, wy0 - 0.06f, wy0, -1.96f, -1.9f, Superstructure);
            Box(b, wx0 - 0.05f, wx1 + 0.05f, wy1, wy1 + 0.05f, -1.94f, -1.9f, Superstructure);
            for (int i = 1; i <= 3; i++)
            {
                float px = wx0 + i * (pane + 0.08f) + pane * 0.3f;
                b.Strut(new Vector3(px, wy0 + 0.04f, -1.925f), new Vector3(px + 0.28f, wy0 + 0.55f, -1.925f), 0.025f, 0.01f, Black);
            }
            // 横の窓（船首と船尾の側）。
            foreach ((float x, float dir) in new[] { (cx0 + 0.1f, -1f), (cx1 - 0.1f, 1f) })
            {
                foreach ((float za, float zc) in new[] { (-1.6f, -0.2f), (0.2f, 1.6f) })
                {
                    Box(b, Mathf.Min(x, x + dir * 0.015f), Mathf.Max(x, x + dir * 0.015f), wy0, wy1, za, zc, Glass);
                }
            }
            // 甲板室の扉（枠・取っ手・敷居）と丸窓。
            Box(b, -1.55f, -0.75f, TugTop + 0.25f, -1.75f, -2f, -1.99f, Superstructure);
            Box(b, -1.6f, -1.55f, TugTop + 0.2f, -1.7f, -1.997f, -1.99f, SteelDark);
            Box(b, -0.75f, -0.7f, TugTop + 0.2f, -1.7f, -1.997f, -1.99f, SteelDark);
            Box(b, -1.6f, -0.7f, -1.75f, -1.7f, -1.997f, -1.99f, SteelDark);
            Box(b, -1.62f, -0.68f, TugTop, TugTop + 0.25f, -2.02f, -1.99f, Steel);
            Box(b, -0.95f, -0.85f, -2.45f, -2.25f, -2.03f, -2f, Steel);
            foreach (float px in new[] { 0.45f, 1.55f })
            {
                Vector3 c = new Vector3(px, -2.25f, -1.99f);
                m.Tube(Steel, new[] { c + new Vector3(0f, 0f, 0.005f), c + new Vector3(0f, 0f, -0.04f) }, new[] { 0.2f, 0.2f }, 18, true);
                m.Tube(Glass, new[] { c + new Vector3(0f, 0f, -0.04f), c + new Vector3(0f, 0f, -0.046f) }, new[] { 0.15f, 0.15f }, 18, true);
            }
            // 救命浮環（甲板室の正面）。
            var buoy = new List<Vector3>();
            for (int i = 0; i <= 18; i++)
            {
                float a = i * Mathf.PI * 2f / 18f;
                buoy.Add(new Vector3(2.1f + Mathf.Cos(a) * 0.24f, -2.35f + Mathf.Sin(a) * 0.24f, -2.06f));
            }
            m.Tube(BoxOrange, buoy, new[] { 0.065f }, 8, false);
            // 舷灯（右舷は緑。手前の側）。奥は赤。
            Box(b, 2.12f, 2.36f, -1.38f, -1.2f, -2.1f, -2.02f, NavGreen);
            Box(b, 2.1f, 2.38f, -1.4f, -1.18f, -2.02f, -1.99f, Black);
            Box(b, 2.12f, 2.36f, -1.38f, -1.2f, 2.02f, 2.1f, NavRed);

            // 門形のマスト（2 本の脚・横の棒・頂の棒）、レーダー、マスト灯。
            const float mx0 = 1f;
            foreach (float side in new[] { -1f, 1f })
            {
                m.Tube(Superstructure, new[] { new Vector3(mx0, -0.01f, side * 1.85f), new Vector3(mx0, 5.2f, side * 0.22f) }, new[] { 0.12f, 0.09f }, 10, true);
                b.Add(new Vector3(mx0, 0.003f, side * 1.85f), new Vector3(0.36f, 0.036f, 0.36f), Steel);
            }
            foreach (float y in new[] { 2.4f, 4f })
            {
                float half = Mathf.Lerp(1.85f, 0.22f, (y + 0.01f) / 5.21f);
                m.Tube(Superstructure, new[] { new Vector3(mx0, y, -half), new Vector3(mx0, y, half) }, new[] { 0.06f, 0.06f }, 8, true);
            }
            m.Tube(Superstructure, new[] { new Vector3(mx0, 5.1f, 0f), new Vector3(mx0, 5.9f, 0f) }, new[] { 0.09f, 0.07f }, 10, true);
            Box(b, mx0 - 0.14f, mx0 + 0.14f, 4.04f, 4.1f, -0.95f, 0.95f, Steel);
            Box(b, mx0 - 0.08f, mx0 + 0.08f, 4.1f, 4.2f, -0.12f, 0.12f, Black);
            Box(b, mx0 - 0.07f, mx0 + 0.07f, 4.2f, 4.3f, -0.9f, 0.9f, Superstructure);
            foreach (float y in new[] { 4.95f, 5.45f })
            {
                Box(b, mx0 - 0.07f, mx0 + 0.07f, y, y + 0.12f, -0.2f, -0.07f, Lamp);
            }
            Box(b, mx0 - 0.06f, mx0 + 0.06f, 5.88f, 5.97f, -0.06f, 0.06f, Lamp);
        }

        // ---- クレーン（遊ぶ面の脚と桁） ----

        private static void Crane(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            float lx0 = -CraneLegX - 0.5f;
            float lx1 = -CraneLegX + 0.5f;
            // 走行の台車（車輪 3 つ・つり合いの梁）と岸壁のレール。
            // 台車の上の梁（つり合いの梁）と、車輪をはさむ横の板。
            B(b, s, lx0 + 0.02f, lx1 - 0.02f, 1.78f, 2.2f, -1.95f, 1.95f, SteelDark, true);
            B(b, s, lx0, lx1, 1.95f, 2.2f, -2f, 2f, CraneBlue);
            foreach (float px in new[] { -0.36f, 0.3f })
            {
                B(b, s, -CraneLegX + px, -CraneLegX + px + 0.06f, 1.12f, 1.78f, -1.7f, 1.7f, CraneBlue, true);
            }
            // レール（舗装に埋め込み、頭だけが出る）。
            B(b, s, -CraneLegX - 0.1f, -CraneLegX + 0.1f, PavementTop - 0.04f, PavementTop + 0.006f, -2f, 2.1f, Steel);
            foreach (float z in new[] { -1.2f, 0f, 1.2f })
            {
                Vector3 c = new Vector3(s * -CraneLegX, PavementTop + 0.006f + 0.34f, z);
                m.Tube(Steel, new[] { c + new Vector3(-0.12f, 0f, 0f), c + new Vector3(0.12f, 0f, 0f) }, new[] { 0.34f, 0.34f }, 20, true);
                foreach (float fx in new[] { -1f, 1f })
                {
                    m.Tube(SteelDark, new[] { c + new Vector3(fx * 0.12f, 0f, 0f), c + new Vector3(fx * 0.15f, 0f, 0f) }, new[] { 0.4f, 0.4f }, 20, true);
                }
                m.Tube(SteelDark, new[] { c + new Vector3(-0.3f, 0f, 0f), c + new Vector3(0.3f, 0f, 0f) }, new[] { 0.09f, 0.09f }, 10, true);
            }
            // 脚: 箱の胴・前後の隅の山形鋼・ダイヤフラムの線。
            B(b, s, lx0 + 0.03f, lx1 - 0.03f, 2.2f, BeamBottom, -1.97f, 1.97f, CraneBlue);
            foreach (float xa in new[] { lx0, lx1 - 0.1f })
            {
                foreach (float za in new[] { -2f, 1.9f })
                {
                    B(b, s, xa, xa + 0.1f, 2.2f, BeamBottom, za, za + 0.1f, CraneBlue);
                }
            }
            for (float y = 5.5f; y < BeamBottom - 1f; y += 3.3f)
            {
                B(b, s, lx0 + 0.1f, lx1 - 0.1f, y, y + 0.05f, -1.99f, -1.97f, CraneBlue);
            }
            // 根元の警戒の帯（黄と黒の交互）。
            for (int i = 0; i < 6; i++)
            {
                float y = 2.2f + i * 0.3f;
                B(b, s, lx0 + 0.1f, lx1 - 0.1f, y, y + 0.3f, -1.995f, -1.97f, i % 2 == 0 ? Yellow : Black);
            }
            // 点検口（扉・すき間・取っ手・蝶番）と番号の板。
            B(b, s, lx0 + 0.2f, lx1 - 0.2f, 4.6f, 6.2f, -1.985f, -1.97f, CraneBlue);
            B(b, s, lx0 + 0.17f, lx0 + 0.2f, 4.57f, 6.23f, -1.982f, -1.97f, SteelDark);
            B(b, s, lx1 - 0.2f, lx1 - 0.17f, 4.57f, 6.23f, -1.982f, -1.97f, SteelDark);
            B(b, s, lx0 + 0.17f, lx1 - 0.17f, 6.2f, 6.23f, -1.982f, -1.97f, SteelDark);
            B(b, s, lx0 + 0.17f, lx1 - 0.17f, 4.57f, 4.6f, -1.982f, -1.97f, SteelDark);
            B(b, s, lx1 - 0.32f, lx1 - 0.26f, 5.25f, 5.55f, -2.01f, -1.985f, Steel);
            foreach (float y in new[] { 4.8f, 5.9f })
            {
                B(b, s, lx0 + 0.2f, lx0 + 0.28f, y, y + 0.12f, -2.0f, -1.985f, Steel);
            }
            B(b, s, lx0 + 0.15f, lx1 - 0.15f, 8f, 8.7f, -1.985f, -1.97f, White);
            B(b, s, lx0 + 0.42f, lx0 + 0.52f, 8.12f, 8.58f, -1.99f, -1.985f, Black);
            // 脚の上の添え板とボルトの列。
            B(b, s, lx0 + 0.06f, lx1 - 0.06f, BeamBottom - 0.9f, BeamBottom, -1.995f, -1.97f, CraneBlue);
            for (float y = BeamBottom - 0.78f; y < BeamBottom - 0.1f; y += 0.16f)
            {
                for (float x = lx0 + 0.18f; x < lx1 - 0.1f; x += 0.16f)
                {
                    B(b, s, x - 0.025f, x + 0.025f, y - 0.025f, y + 0.025f, -2.01f, -1.995f, Steel);
                }
            }

            // 桁: 上下のフランジ・ウェブ・垂直スチフナー・水平スチフナー・添え板とボルト。
            const float gx0 = -27f;
            const float gx1 = -3f;
            float top = BeamTop - 0.02f;
            B(b, s, gx0 + 0.02f, gx1 - 0.02f, BeamBottom + 0.08f, top - 0.08f, -1.96f, 1.96f, CraneBlue);
            B(b, s, gx0, gx1, top - 0.08f, top, -2f, 2f, CraneBlue);
            B(b, s, gx0, gx1, BeamBottom, BeamBottom + 0.08f, -2f, 2f, CraneBlue, true);
            for (float x = gx0 + 1f; x < gx1 - 0.5f; x += 1.5f)
            {
                B(b, s, x - 0.04f, x + 0.04f, BeamBottom + 0.08f, top - 0.08f, -2f, -1.96f, CraneBlue);
            }
            B(b, s, gx0 + 0.1f, gx1 - 0.1f, 25.15f, 25.21f, -1.99f, -1.96f, CraneBlue);
            B(b, s, -15.4f, -14.6f, BeamBottom + 0.12f, top - 0.12f, -2.0f, -1.96f, CraneBlue);
            for (float y = BeamBottom + 0.25f; y < top - 0.2f; y += 0.22f)
            {
                for (float x = -15.3f; x < -14.65f; x += 0.16f)
                {
                    B(b, s, x - 0.025f, x + 0.025f, y - 0.025f, y + 0.025f, -2.015f, -2.0f, Steel);
                }
            }
            // 上: 縞鋼板の点検通路とトロリーのレール。
            foreach ((float za, float zc) in new[] { (-1.9f, -0.6f), (0.6f, 1.9f) })
            {
                B(b, s, gx0 + 0.1f, gx1 - 0.1f, top, top + 0.012f, za, zc, Checker);
            }
            foreach (float z in new[] { -0.3f, 0.3f })
            {
                B(b, s, gx0 + 0.05f, gx1 - 0.05f, top, top + 0.016f, z - 0.05f, z + 0.05f, Steel);
            }
            // 端: 穴の側は警戒の縞、外の端は蓋。
            for (int i = 0; i < 10; i++)
            {
                float z = -2f + i * 0.4f;
                B(b, s, gx1 - 0.02f, gx1, BeamBottom, top, z, z + 0.4f, i % 2 == 0 ? Yellow : Black);
            }
            B(b, s, gx0, gx0 + 0.02f, BeamBottom, top, -2f, 2f, CraneBlue);
        }

        // ---- 灯台の前の格子の塔と床 ----

        private static void LighthouseTower(TerrainSculpt.BoxBatch b)
        {
            const float x0 = -47.5f;
            const float x1 = -46.5f;
            const float y0 = 1f;
            const float y1 = 22f;
            const float z0 = -1.98f;
            const float z1 = 1.98f;
            // 4 本の柱（山形鋼）と台座。
            foreach (float x in new[] { x0, x1 - 0.1f })
            {
                foreach (float z in new[] { z0, z1 - 0.1f })
                {
                    Box(b, x, x + 0.1f, y0 + 0.08f, y1, z, z + 0.1f, Steel);
                }
            }
            Box(b, x0, x1, PavementTop, y0 + 0.08f, z0 - 0.02f, z1 + 0.02f, SteelDark);
            // 水平材（1.5m ごと）と、前後の X の筋交い・横の斜材。
            for (float y = y0 + 0.08f; y < y1 - 0.2f; y += 1.5f)
            {
                float yn = Mathf.Min(y + 1.5f, y1);
                foreach (float z in new[] { z0 + 0.03f, z1 - 0.07f })
                {
                    Box(b, x0 + 0.1f, x1 - 0.1f, y, y + 0.06f, z, z + 0.04f, Steel);
                    b.Strut(new Vector3(x0 + 0.08f, y + 0.05f, z + 0.02f), new Vector3(x1 - 0.08f, yn - 0.02f, z + 0.02f), 0.045f, 0.03f, Steel);
                    b.Strut(new Vector3(x1 - 0.08f, y + 0.05f, z + 0.02f), new Vector3(x0 + 0.08f, yn - 0.02f, z + 0.02f), 0.045f, 0.03f, Steel);
                }
                foreach (float x in new[] { x0 + 0.03f, x1 - 0.07f })
                {
                    Box(b, x, x + 0.04f, y, y + 0.06f, z0 + 0.1f, z1 - 0.1f, Steel);
                    bool up = Mathf.RoundToInt((y - y0) / 1.5f) % 2 == 0;
                    b.Strut(new Vector3(x + 0.02f, up ? y + 0.05f : yn - 0.02f, z0 + 0.08f), new Vector3(x + 0.02f, up ? yn - 0.02f : y + 0.05f, z1 - 0.08f),
                        0.04f, 0.045f, Steel);
                }
            }
            // 中のはしごと踊り場。
            foreach (float x in new[] { -47.22f, -46.78f })
            {
                Box(b, x - 0.025f, x + 0.025f, y0 + 0.08f, y1 - 0.1f, -0.03f, 0.03f, Steel);
            }
            for (float y = y0 + 0.4f; y < y1 - 0.3f; y += 0.3f)
            {
                Box(b, -47.2f, -46.8f, y, y + 0.03f, -0.02f, 0.02f, Steel);
            }
            foreach (float y in new[] { 8f, 15f })
            {
                Box(b, x0 + 0.1f, x1 - 0.1f, y - 0.05f, y, 0.2f, 1.85f, Checker, true);
            }

            // 上の床（溝形鋼の縁・根太・グレーチング）。
            const float dx0 = -50f;
            const float dx1 = -44f;
            const float dy0 = 22f;
            const float dy1 = 22.6f;
            float floor = dy1 - 0.005f;
            foreach ((float za, float zc) in new[] { (-2f, -1.9f), (1.9f, 2f) })
            {
                Box(b, dx0, dx1, dy0, floor, za, zc, Steel, true);
                Box(b, dx0, dx1, floor - 0.06f, floor, za < 0f ? za - 0.02f : za, za < 0f ? zc : zc + 0.02f, Steel);
                Box(b, dx0, dx1, dy0, dy0 + 0.06f, za < 0f ? za - 0.02f : za, za < 0f ? zc : zc + 0.02f, Steel, true);
            }
            foreach ((float xa, float xc) in new[] { (dx0, dx0 + 0.1f), (dx1 - 0.1f, dx1) })
            {
                Box(b, xa, xc, dy0, floor, -1.9f, 1.9f, Steel, true);
            }
            for (float x = dx0 + 0.75f; x < dx1 - 0.5f; x += 1.5f)
            {
                Box(b, x - 0.06f, x + 0.06f, dy0 + 0.05f, floor - 0.1f, -1.9f, 1.9f, Steel, true);
            }
            Box(b, dx0 + 0.1f, dx1 - 0.1f, floor - 0.1f, floor - 0.09f, -1.9f, 1.9f, SteelDark, true);
            for (float z = -1.85f; z < 1.86f; z += 0.1f)
            {
                Box(b, dx0 + 0.1f, dx1 - 0.1f, floor - 0.09f, floor - 0.003f, z - 0.007f, z + 0.007f, Steel);
            }
            for (float x = dx0 + 0.16f; x < dx1 - 0.1f; x += 0.12f)
            {
                Box(b, x - 0.005f, x + 0.005f, floor - 0.02f, floor, -1.9f, 1.9f, Steel);
            }
        }

        // ---- 倉庫（片持ちの庇と奥の建屋） ----

        private static void Warehouse(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            const float x0 = 38f;
            const float x1 = 48f;
            const float wall = 2.45f;
            const float back = QuayBack;
            const float eave = 14.6f;
            const float ridge = 16f;
            float ridgeZ = (wall + back) * 0.5f;
            // 庇（当たり y 12〜12.6）: 鼻隠しと樋、折板の屋根、片持ちの梁、軒裏と照明。
            const float cy0 = 12f;
            const float cy1 = 12.6f;
            float ctop = cy1 - 0.005f;
            Box(b, x0, x1, cy0, ctop, -2f, -1.9f, Superstructure, true);
            Box(b, x0 + 0.05f, x1 - 0.05f, ctop - 0.16f, ctop, -1.9f, -1.7f, Steel);
            Box(b, x0 + 0.1f, x1 - 0.1f, ctop - 0.06f, ctop - 0.04f, -1.88f, -1.72f, SteelDark);
            Box(b, x0, x1, ctop - 0.12f, ctop - 0.07f, -1.7f, wall, Cladding);
            for (float x = x0 + 0.1f; x < x1 - 0.05f; x += 0.2f)
            {
                Box(b, x - 0.03f, x + 0.03f, ctop - 0.07f, ctop - 0.002f, -1.7f, wall, Cladding);
            }
            foreach (float x in new[] { x0 + 0.2f, (x0 + x1) * 0.5f, x1 - 0.2f })
            {
                Box(b, x - 0.1f, x + 0.1f, cy0 + 0.05f, ctop - 0.12f, -1.9f, wall, Steel, true);
            }
            foreach ((float xa, float xc) in new[] { (x0, x0 + 0.06f), (x1 - 0.06f, x1) })
            {
                Box(b, xa, xc, cy0, ctop, -1.9f, wall, Superstructure);
            }
            Box(b, x0 + 0.06f, x1 - 0.06f, cy0, cy0 + 0.05f, -1.9f, wall, Cladding, true);
            foreach (float x in new[] { 40.5f, 45.5f })
            {
                Box(b, x - 0.5f, x + 0.5f, cy0 - 0.004f, cy0, -0.5f, 0.5f, Lamp);
            }

            // 建屋: コンクリートの腰壁、波板の外壁、切妻の屋根と妻壁。
            Box(b, x0, x1, PavementTop, 2.2f, wall, back, Concrete);
            Box(b, x0, x1, 2.2f, eave, wall + 0.05f, back, Cladding);
            const float shutterX0 = 39.2f;
            const float shutterX1 = 44.2f;
            const float shutterTop = 8f;
            for (float x = x0 + 0.12f; x < x1 - 0.05f; x += 0.25f)
            {
                bool overShutter = x > shutterX0 - 0.25f && x < shutterX1 + 0.25f;
                Box(b, x - 0.04f, x + 0.04f, overShutter ? shutterTop + 0.8f : 2.2f, eave, wall, wall + 0.05f, Cladding);
            }
            // シャッター（横の筋）・案内のレール・上の箱。
            Box(b, shutterX0, shutterX1, PavementTop, shutterTop, wall + 0.02f, wall + 0.05f, Steel);
            for (float y = PavementTop + 0.1f; y < shutterTop; y += 0.1f)
            {
                Box(b, shutterX0, shutterX1, y, y + 0.012f, wall + 0.015f, wall + 0.02f, SteelDark);
            }
            Box(b, shutterX0, shutterX1, PavementTop + 0.05f, PavementTop + 0.2f, wall, wall + 0.02f, Steel);
            foreach ((float xa, float xc) in new[] { (shutterX0 - 0.2f, shutterX0), (shutterX1, shutterX1 + 0.2f) })
            {
                Box(b, xa, xc, PavementTop, shutterTop + 0.6f, 2.4f, wall + 0.05f, Steel);
            }
            Box(b, shutterX0 - 0.3f, shutterX1 + 0.3f, shutterTop, shutterTop + 0.8f, 2.4f, wall + 0.05f, Steel);
            // 通用口（扉・枠・取っ手）。
            Box(b, 45.4f, 46.4f, PavementTop, 3.2f, wall - 0.01f, wall + 0.05f, Steel);
            Box(b, 45.32f, 46.48f, 3.2f, 3.28f, 2.4f, wall + 0.05f, SteelDark);
            Box(b, 46.2f, 46.3f, 1.95f, 2.05f, 2.4f, wall, SteelDark);
            // 窓（シャッターの上と通用口の上）。
            foreach ((float xa, float xc) in new[] { (39.6f, 43.8f), (45f, 47.4f) })
            {
                Box(b, xa, xc, 9.5f, 10.7f, wall - 0.02f, wall + 0.05f, Glass);
                Box(b, xa - 0.06f, xc + 0.06f, 9.44f, 9.5f, 2.4f, wall + 0.05f, Steel);
                Box(b, xa - 0.06f, xc + 0.06f, 10.7f, 10.76f, 2.4f, wall + 0.05f, Steel);
                for (float x = xa + 1.05f; x < xc - 0.5f; x += 1.05f)
                {
                    Box(b, x - 0.03f, x + 0.03f, 9.5f, 10.7f, 2.41f, wall + 0.05f, Steel);
                }
            }
            // 壁の照明（庇の下）と、庇の上の看板。
            foreach (float x in new[] { 41.5f, 45.9f })
            {
                Box(b, x - 0.15f, x + 0.15f, 11.1f, 11.35f, 2.4f, wall, Steel);
                Box(b, x - 0.12f, x + 0.12f, 11.08f, 11.12f, 2.405f, 2.44f, Lamp);
            }
            Box(b, 39.5f, 46.5f, 12.9f, 14.2f, 2.4f, wall + 0.05f, BoxBlue);
            Box(b, 39.7f, 46.3f, 13.05f, 13.2f, 2.398f, 2.4f, White);
            Box(b, 40.2f, 43.5f, 13.45f, 13.9f, 2.398f, 2.4f, White);
            // 縦樋（建屋の左の角。遊ぶ面の上には出さない。右の角は岸壁の端と同じ所なので付けない）。
            m.Tube(Steel, new[] { new Vector3(x0 - 0.1f, PavementTop, 2.62f), new Vector3(x0 - 0.1f, eave, 2.62f) }, new[] { 0.07f, 0.07f }, 10, false);
            // 屋根（前と奥の斜面・波の筋・棟包み）。
            float run = ridgeZ - wall;
            float rise = ridge - eave;
            float slope = Mathf.Sqrt(run * run + rise * rise);
            float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            foreach (float dir in new[] { 1f, -1f })
            {
                float zc = dir > 0f ? wall + run * 0.5f : back - run * 0.5f;
                Quaternion tilt = Quaternion.Euler(dir * -angle, 0f, 0f);
                b.Add(new Vector3((x0 + x1) * 0.5f, (eave + ridge) * 0.5f, zc), new Vector3(x1 - x0 + 0.4f, 0.06f, slope + 0.25f), Cladding, tilt, true, true);
                for (float x = x0 - 0.1f; x < x1 + 0.15f; x += 0.3f)
                {
                    b.Add(new Vector3(x, (eave + ridge) * 0.5f, zc) + tilt * new Vector3(0f, 0.05f, 0f), new Vector3(0.06f, 0.05f, slope + 0.25f), Cladding,
                        tilt, false, false);
                }
            }
            b.Add(new Vector3((x0 + x1) * 0.5f, ridge + 0.05f, ridgeZ), new Vector3(x1 - x0 + 0.5f, 0.12f, 0.5f), Steel, 0f, true);
            foreach ((float x, Vector3 outward) in new[] { (x0, Vector3.left), (x1, Vector3.right) })
            {
                m.Face(Cladding, new[] { new Vector3(x, eave, wall + 0.05f), new Vector3(x, ridge, ridgeZ), new Vector3(x, eave, back) }, outward);
            }
        }

        // ---- 動く足場の見た目（URP の Lit。世界の位置から投影しない） ----

        /// <summary>
        /// 運ばれる赤いコンテナの屋根か床（中がくりぬかれていて、左右の両端と手前が開いている）。visual の原点は板の真ん中。
        /// 床は合板の床と下の横の梁・奥の波板の壁と隅柱、屋根は上の側桁と隅金具・へこみ・下の梁。
        /// </summary>
        public static void HollowContainer(StageDecor decor, Transform visual, PlatformSpec spec, bool roof, float height, Color color)
        {
            Material paint = decor.Lit("WharfContainerRed", color);
            paint.SetFloat("_Smoothness", 0.35f);
            paint.SetFloat("_Metallic", 0.3f);
            Material dark = decor.Lit("WharfContainerRedDark", color * 0.55f);
            dark.SetFloat("_Smoothness", 0.25f);
            Material wood = decor.Lit("WharfContainerFloor", new Color(0.5f, 0.36f, 0.22f));
            wood.SetFloat("_Smoothness", 0.15f);
            Material hole = decor.Lit("WharfContainerHole", new Color(0.04f, 0.04f, 0.045f));
            const int P = 0;
            const int D = 1;
            const int W = 2;
            const int H = 3;
            var b = new TerrainSculpt.BoxBatch(4);
            float hx = spec.Size.x * 0.5f;
            float hy = spec.Size.y * 0.5f;
            const float zf = -2f;
            const float zb = 2f;
            // 前と奥の側桁と、両端の隅金具（穴つき）。
            foreach ((float za, float zc) in new[] { (zf, zf + 0.15f), (zb - 0.15f, zb) })
            {
                Box(b, -hx + 0.17f, hx - 0.17f, -hy, hy, za, zc, P, true);
                foreach (float x in new[] { -hx, hx - 0.17f })
                {
                    Box(b, x, x + 0.17f, -hy, hy, za, zc, P, true);
                }
            }
            foreach (float x in new[] { -hx, hx - 0.17f })
            {
                Box(b, x + 0.05f, x + 0.12f, -0.05f, 0.05f, zf - 0.003f, zf, H);
            }
            if (!roof)
            {
                // 合板の床（板の継ぎ目）と、下の横の梁（下から見える）。
                Box(b, -hx + 0.17f, hx - 0.17f, hy - 0.05f, hy - 0.004f, zf + 0.15f, zb - 0.15f, W);
                for (float x = -hx + 1.2f; x < hx - 0.5f; x += 1.22f)
                {
                    Box(b, x - 0.006f, x + 0.006f, hy - 0.004f, hy - 0.002f, zf + 0.15f, zb - 0.15f, D);
                }
                Box(b, -hx + 0.17f, hx - 0.17f, -hy + 0.04f, hy - 0.05f, zf + 0.15f, zb - 0.15f, D);
                for (float x = -hx + 0.4f; x < hx - 0.3f; x += 0.3f)
                {
                    Box(b, x - 0.04f, x + 0.04f, -hy, -hy + 0.04f, zf + 0.15f, zb - 0.15f, D, true);
                }
                // フォークポケット。
                foreach (float fx in new[] { -1.03f, 1.03f })
                {
                    Box(b, fx - 0.18f, fx + 0.18f, -hy + 0.05f, hy - 0.08f, zf - 0.003f, zf, H);
                }
                // 奥の壁（台形の波板）と奥の隅柱（床の上から屋根の下まで）。
                float wallBottom = hy;
                float wallTop = height - hy - spec.Size.y;
                Box(b, -hx + 0.17f, hx - 0.17f, wallBottom, wallTop, zb - 0.12f, zb, D);
                for (float x = -hx + 0.21f; x + 0.2f < hx - 0.17f; x += 0.28f)
                {
                    Box(b, x + 0.035f, x + 0.145f, wallBottom, wallTop, zb - 0.17f, zb - 0.12f, P);
                    Slant(b, new Vector2(x, zb - 0.12f), new Vector2(x + 0.035f, zb - 0.17f), wallBottom, wallTop, P);
                    Slant(b, new Vector2(x + 0.145f, zb - 0.17f), new Vector2(x + 0.18f, zb - 0.12f), wallBottom, wallTop, P);
                }
                foreach (float x in new[] { -hx, hx - 0.17f })
                {
                    Box(b, x, x + 0.17f, wallBottom, wallTop, zb - 0.17f, zb, P);
                }
            }
            else
            {
                // 屋根の板（少し低い面と浅いへこみ）と、下の屋根の梁（中から見える）。
                Box(b, -hx + 0.17f, hx - 0.17f, hy - 0.06f, hy - 0.02f, zf + 0.15f, zb - 0.15f, P);
                for (float x = -hx + 0.4f; x + 0.3f < hx - 0.3f; x += 0.6f)
                {
                    Box(b, x, x + 0.3f, hy - 0.02f, hy - 0.006f, zf + 0.3f, zb - 0.3f, P);
                }
                Box(b, -hx + 0.17f, hx - 0.17f, -hy + 0.05f, hy - 0.06f, zf + 0.15f, zb - 0.15f, D, true);
                for (float x = -hx + 0.5f; x < hx - 0.3f; x += 0.6f)
                {
                    Box(b, x - 0.04f, x + 0.04f, -hy, -hy + 0.05f, zf + 0.15f, zb - 0.15f, D, true);
                }
            }
            GameObject go = b.Place(decor, Stage, roof ? "WharfCarriedContainerRoof" : "WharfCarriedContainerFloor", new[] { paint, dark, wood, hole });
            go.transform.SetParent(visual, false);
        }

        /// <summary>フォークリフトの荷台（木のパレット: 上の板・桁の板・ブロック・下の板）。visual の原点は荷台の真ん中。</summary>
        public static void Pallet(StageDecor decor, Transform visual, PlatformSpec spec)
        {
            Material light = decor.Lit("WharfPalletWood", new Color(0.66f, 0.5f, 0.32f));
            light.SetFloat("_Smoothness", 0.1f);
            Material darker = decor.Lit("WharfPalletWoodDark", new Color(0.5f, 0.37f, 0.23f));
            darker.SetFloat("_Smoothness", 0.1f);
            var b = new TerrainSculpt.BoxBatch(2);
            float hx = spec.Size.x * 0.5f;
            float hy = spec.Size.y * 0.5f;
            // 上の板（奥へ 7 枚。すき間あり）。
            for (int i = 0; i < 7; i++)
            {
                float z = -2f + i * (4f / 6.5f);
                Box(b, -hx, hx, hy - 0.08f, hy - 0.003f, z, Mathf.Min(2f, z + 0.42f), i % 2, true);
            }
            // 桁の板（前・真ん中・奥）とブロック（左・真ん中・右）、下の板。
            foreach (float z in new[] { -2f, -0.2f, 1.6f })
            {
                Box(b, -hx + 0.02f, hx - 0.02f, hy - 0.16f, hy - 0.08f, z, z + 0.4f, 1, true);
                foreach (float x in new[] { -hx + 0.02f, -0.2f, hx - 0.42f })
                {
                    Box(b, x, x + 0.4f, -hy + 0.08f, hy - 0.16f, z, z + 0.4f, 0, true);
                }
            }
            foreach (float x in new[] { -hx + 0.02f, -0.2f, hx - 0.42f })
            {
                Box(b, x, x + 0.4f, -hy, -hy + 0.08f, -2f, 2f, 1, true);
            }
            GameObject go = b.Place(decor, Stage, "WharfPallet", new[] { light, darker });
            go.transform.SetParent(visual, false);
        }

        /// <summary>クレーンの脚の横を上下するボラード（鋳鉄の曲柱と、奥のレールへつなぐ台）。visual の原点はボラードの真ん中。</summary>
        public static void SlidingBollard(StageDecor decor, Transform visual, PlatformSpec spec)
        {
            Material iron = decor.Lit("WharfBollardIron", new Color(0.09f, 0.09f, 0.1f));
            iron.SetFloat("_Smoothness", 0.55f);
            iron.SetFloat("_Metallic", 0.4f);
            Material steel = decor.Lit("WharfBollardCarriage", new Color(0.32f, 0.34f, 0.37f));
            steel.SetFloat("_Smoothness", 0.4f);
            steel.SetFloat("_Metallic", 0.5f);
            var m = new ForestMeshes(PartCount);
            var b = new TerrainSculpt.BoxBatch(PartCount);
            float hy = spec.Size.y * 0.5f;
            Bollard(m, b, new Vector3(0f, -hy, 0f), 1f);
            b.Add(new Vector3(0f, 0f, 0.78f), new Vector3(0.5f, spec.Size.y - 0.1f, 0.56f), Steel);
            b.Add(new Vector3(0f, -hy + 0.03f, 0.2f), new Vector3(0.82f, 0.06f, 0.6f), CastIron);
            var materials = new Material[PartCount];
            for (int i = 0; i < PartCount; i++)
            {
                materials[i] = i == Steel ? steel : iron;
            }
            m.Place(Stage, "WharfSlidingBollard", visual, materials);
            GameObject go = b.Place(decor, Stage, "WharfSlidingBollardBase", materials);
            go.transform.SetParent(visual, false);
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
            // 上部工と床版のコンクリート（潮風で少しくすんだ灰色）と、舗装。
            parts[Concrete] = Surface(decor, "WharfConcrete", new Color(0.56f, 0.57f, 0.57f), new Color(0.4f, 0.41f, 0.42f), new Color(0.62f, 0.63f, 0.63f),
                TerrainSculpt.Photos.Concrete, 1f, 0.5f, 0.05f);
            parts[Pavement] = Surface(decor, "WharfPavement", new Color(0.6f, 0.61f, 0.62f), new Color(0.48f, 0.49f, 0.5f), new Color(0.64f, 0.65f, 0.66f),
                TerrainSculpt.Photos.Concrete, 0.7f, 0.55f, 0.05f);
            // 塗料（黄色・白）とゴム、鋳鉄。
            parts[Yellow] = Surface(decor, "WharfSafetyYellow", new Color(0.95f, 0.72f, 0.1f), new Color(0.76f, 0.55f, 0.07f), new Color(0.98f, 0.78f, 0.18f),
                TerrainSculpt.Photos.RustyPaintedMetal, 0.6f, 0.12f, 0.25f);
            parts[White] = Surface(decor, "WharfPaintWhite", new Color(0.88f, 0.89f, 0.88f), new Color(0.74f, 0.75f, 0.74f), new Color(0.92f, 0.93f, 0.92f),
                TerrainSculpt.Photos.RustyPaintedMetal, 0.6f, 0.1f, 0.3f);
            parts[Rubber] = Surface(decor, "WharfRubber", new Color(0.07f, 0.07f, 0.075f), new Color(0.045f, 0.045f, 0.05f), new Color(0.09f, 0.09f, 0.095f),
                TerrainSculpt.Photos.Concrete, 2f, 0.25f, 0.12f);
            parts[CastIron] = Surface(decor, "WharfCastIron", new Color(0.09f, 0.09f, 0.1f), new Color(0.06f, 0.06f, 0.065f), new Color(0.12f, 0.12f, 0.13f),
                TerrainSculpt.Photos.RustyMetal, 0.8f, 0.2f, 0.55f);
            // 亜鉛めっきの鋼（はしご・溝蓋・格子の塔）と、奥まった所の暗い鋼。
            parts[Steel] = Surface(decor, "WharfGalvanized", new Color(0.58f, 0.6f, 0.62f), new Color(0.44f, 0.46f, 0.48f), new Color(0.64f, 0.66f, 0.68f),
                TerrainSculpt.Photos.MetalPlate, 0.5f, 0.25f, 0.35f);
            parts[SteelDark] = Surface(decor, "WharfSteelShadow", new Color(0.12f, 0.13f, 0.15f), new Color(0.08f, 0.09f, 0.1f), new Color(0.14f, 0.15f, 0.17f),
                TerrainSculpt.Photos.RustyMetal, 0.6f, 0.2f, 0.1f);
            // クレーンの塗装（奥のクレーンと同じ青）と、警告の黒。
            parts[CraneBlue] = Surface(decor, "WharfCranePaint", new Color(0.24f, 0.42f, 0.62f), new Color(0.17f, 0.31f, 0.47f), new Color(0.28f, 0.47f, 0.67f),
                TerrainSculpt.Photos.RustyPaintedMetal, 0.5f, 0.18f, 0.35f);
            parts[Black] = Surface(decor, "WharfHazardBlack", new Color(0.06f, 0.06f, 0.07f), new Color(0.04f, 0.04f, 0.05f), new Color(0.08f, 0.08f, 0.09f),
                TerrainSculpt.Photos.MetalPlate, 0.6f, 0.15f, 0.2f);
            // コンテナの塗装（錆の浮いた鋼の写真を薄く）。
            parts[BoxBlue] = ContainerPaint(decor, "WharfBoxBlue", new Color(0.13f, 0.3f, 0.55f));
            parts[BoxGreen] = ContainerPaint(decor, "WharfBoxGreen", new Color(0.15f, 0.42f, 0.28f));
            parts[BoxOrange] = ContainerPaint(decor, "WharfBoxOrange", new Color(0.86f, 0.42f, 0.12f));
            parts[BoxGrey] = ContainerPaint(decor, "WharfBoxGrey", new Color(0.52f, 0.54f, 0.55f));
            parts[BoxMaroon] = ContainerPaint(decor, "WharfBoxMaroon", new Color(0.5f, 0.14f, 0.11f));
            parts[BoxTeal] = ContainerPaint(decor, "WharfBoxTeal", new Color(0.1f, 0.45f, 0.5f));
            parts[BoxWhite] = ContainerPaint(decor, "WharfBoxWhite", new Color(0.82f, 0.83f, 0.82f));
            // タグボート（黒の外板・赤の船底・白の上部構造・暗いガラス・甲板の塗装）。
            parts[HullBlack] = Surface(decor, "WharfHullBlack", new Color(0.08f, 0.085f, 0.09f), new Color(0.05f, 0.055f, 0.06f), new Color(0.1f, 0.105f, 0.11f),
                TerrainSculpt.Photos.RustyPaintedMetal, 0.5f, 0.2f, 0.45f);
            parts[HullRed] = Surface(decor, "WharfHullRed", new Color(0.55f, 0.13f, 0.1f), new Color(0.4f, 0.09f, 0.07f), new Color(0.6f, 0.15f, 0.12f),
                TerrainSculpt.Photos.RustyPaintedMetal, 0.5f, 0.25f, 0.25f);
            parts[Superstructure] = Surface(decor, "WharfTugWhite", new Color(0.9f, 0.91f, 0.9f), new Color(0.76f, 0.77f, 0.76f), new Color(0.93f, 0.94f, 0.93f),
                TerrainSculpt.Photos.RustyPaintedMetal, 0.5f, 0.1f, 0.4f);
            parts[Glass] = Surface(decor, "WharfGlass", new Color(0.1f, 0.15f, 0.2f), new Color(0.06f, 0.09f, 0.12f), new Color(0.12f, 0.17f, 0.22f),
                TerrainSculpt.Photos.Concrete, 2f, 0.02f, 0.95f);
            parts[DeckPaint] = Surface(decor, "WharfTugDeck", new Color(0.3f, 0.36f, 0.33f), new Color(0.22f, 0.27f, 0.25f), new Color(0.34f, 0.4f, 0.37f),
                TerrainSculpt.Photos.RustyPaintedMetal, 0.5f, 0.3f, 0.2f);
            // 光（照明・マスト灯・舷灯）。
            parts[Lamp] = Emissive("WharfLamp", new Color(1f, 0.95f, 0.82f), 1.8f, decor.Folder);
            parts[NavRed] = Emissive("WharfNavRed", new Color(1f, 0.18f, 0.12f), 2.4f, decor.Folder);
            parts[NavGreen] = Emissive("WharfNavGreen", new Color(0.25f, 1f, 0.45f), 2.2f, decor.Folder);
            // 倉庫の波板（明るい青みの灰色の塗装鋼板）、藻、錆、縞鋼板、ロープ。
            parts[Cladding] = Surface(decor, "WharfCladding", new Color(0.66f, 0.71f, 0.76f), new Color(0.52f, 0.57f, 0.62f), new Color(0.7f, 0.75f, 0.8f),
                TerrainSculpt.Photos.RustyPaintedMetal, 0.6f, 0.12f, 0.3f);
            parts[Slime] = Surface(decor, "WharfSlime", new Color(0.16f, 0.24f, 0.14f), new Color(0.1f, 0.15f, 0.09f), new Color(0.2f, 0.28f, 0.16f),
                TerrainSculpt.Photos.RustyMetal, 1f, 0.35f, 0.6f);
            parts[Rust] = Surface(decor, "WharfRust", new Color(0.42f, 0.22f, 0.12f), new Color(0.3f, 0.15f, 0.08f), new Color(0.46f, 0.25f, 0.14f),
                TerrainSculpt.Photos.RustyMetal, 0.8f, 0.4f, 0.1f);
            parts[Checker] = Surface(decor, "WharfCheckerPlate", new Color(0.5f, 0.53f, 0.56f), new Color(0.38f, 0.4f, 0.43f), new Color(0.56f, 0.59f, 0.62f),
                TerrainSculpt.Photos.MetalPlate, 0.6f, 0.6f, 0.3f);
            parts[Rope] = Surface(decor, "WharfRope", new Color(0.72f, 0.64f, 0.46f), new Color(0.55f, 0.48f, 0.34f), new Color(0.76f, 0.68f, 0.5f),
                TerrainSculpt.Photos.Concrete, 2f, 0.2f, 0.05f);
            return parts;
        }

        private static Material ContainerPaint(StageDecor decor, string name, Color color)
        {
            return Surface(decor, name, color, color * 0.72f, Color.Lerp(color, Color.white, 0.08f), TerrainSculpt.Photos.RustyPaintedMetal, 0.6f, 0.22f, 0.3f);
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
