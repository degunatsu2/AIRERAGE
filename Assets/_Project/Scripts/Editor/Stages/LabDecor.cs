using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 研究所（SECRET LAB）の足場と小物の模型（2026-12-09。古いステージの足場と小物を秋の森とからくり屋敷の質感に上げる第 5 弾。
    /// docs/16 6.25 に調べたことと出典）。地形の箱の見た目は外し（当たりとオレンジの縁は残る）、研究施設の実物の構造から作る:
    /// - 棟の床: 鉄筋コンクリートの床版（エポキシ樹脂の塗り床・通路の黄色の線・縁の亜鉛めっきの段鼻）と、その下の溶接の H 形の大梁
    ///   （上下のフランジ・奥まったウェブ・中間スチフナー・高力ボルトの添え板）。谷の側の縁に黄色と黒の警告の縞。
    /// - 実験室（クリーンルーム）: 壁は H 形鋼の柱と断熱サンドイッチパネル（アルミの目地・巾木）、天井は溝形鋼の鼻隠しとパネルの天井、
    ///   上は縞鋼板の屋根と黄色の縁の線、天井の下に LED の照明の板。中の培養槽はステンレスの台と鏡板・上の配管、吊り下げのモニター。
    /// - 扉の戸袋: 上へ開く扉の両側の溝形鋼のガイド（ゴムの案内）と、上の開閉機の箱（ガラリと黄色の回転灯）、扉の上の警告の縞。
    /// - 気送管の柱: ガラスの管を挟む H 形鋼の柱（前と奥）、5m ごとのつなぎ梁（管のフランジを受ける）と X の筋交い、添え板。
    ///   内側の柱の下（管への入口）のまぐさに警告の縞。上の棚は鋼製のグレーチングの踊り場（奥に手すりと幅木・方杖）。
    /// - キャットウォーク: 溝形鋼の側桁と、ベアリングバーとクロスバーのグレーチング（すき間から下が透ける）、根太、奥の手すり。
    /// - 換気口: 亜鉛めっき鋼板の角ダクト（1.5m ごとのフランジの継ぎ目・板の X の折り目（クロスブレーキ）・正面の吹き出しのガラリ・
    ///   縦穴の側の吹き出し口）と、奥の吊りボルト。
    /// - 制御甲板: ベルトコンベアの架台（溝形鋼の側枠・ゴムのベルトの床・黄色のスカート・両側の縞鋼板の点検通路・下の戻りベルトと
    ///   ローラー）、外の端の奥に駆動のモーターと減速機。
    /// - 甲板の柱（プラズマ球の台）: 高圧の磁器の支持がいし（茶色の釉薬のかさの重なり・亜鉛めっきの金具）と鋼の台、高電圧の標識。
    /// - 縦穴の上の輪: エレベーターの機械の梁（箱形の桁・警告の縞のウェブ）と、奥の巻上機（電動機と綱車）。
    /// 模型は遊ぶ面の当たり（x・y）の外に出さない（刺さる足場の正面は z −2.0 で縁に合わせ、上の面は当たりの上の面の少し下）。
    /// 遊ぶ面の奥（z が 2.4 より奥）は背景として当たりの外へ出てよい。
    /// </summary>
    internal static class LabDecor
    {
        private const string Stage = "SecretLab";

        // 部分（材質）の番号。どの網も同じ並びの材質を持つ（使わない部分は空）。
        private const int Panel = 0;
        private const int Frame = 1;
        private const int Steel = 2;
        private const int SteelDark = 3;
        private const int Grating = 4;
        private const int Galv = 5;
        private const int Yellow = 6;
        private const int Black = 7;
        private const int Epoxy = 8;
        private const int Concrete = 9;
        private const int Rubber = 10;
        private const int Porcelain = 11;
        private const int Stainless = 12;
        private const int Lamp = 13;
        private const int Amber = 14;
        private const int Green = 15;
        private const int Red = 16;
        private const int Trace = 17;
        private const int Checker = 18;
        private const int ScreenGlass = 19;
        private const int PartCount = 20;

        /// <summary>実験室の培養槽の x（西の側。東は鏡に映す）と奥行き。</summary>
        internal static readonly float[] TankXs = { -39f, -35f, -31f };
        internal const float TankZ = 2.6f;

        /// <summary>培養槽のガラスの下と上の高さ（ステンレスの台の上から、上の鏡板の下まで）。</summary>
        internal const float TankGlassBottom = 0.7f;
        internal const float TankGlassTop = 4.6f;

        /// <summary>吊り下げのモニターの x（西）・高さ・画面の奥行き。</summary>
        private const float MonitorX = -34.5f;
        private const float MonitorY = 6.1f;
        private const float MonitorZ = 1.9f;

        public static void Dress(StageDecor decor)
        {
            HideTerrain(decor);
            var root = new GameObject("LabModels").transform;
            root.SetParent(decor.Root, false);
            Material[] parts = Parts(decor);

            var slabs = new TerrainSculpt.BoxBatch(PartCount);
            var steel = new TerrainSculpt.BoxBatch(PartCount);
            var grating = new TerrainSculpt.BoxBatch(PartCount);
            var props = new TerrainSculpt.BoxBatch(PartCount);
            var fittings = new ForestMeshes(PartCount);
            foreach (float s in new[] { 1f, -1f })
            {
                WingFloor(slabs, s);
                Room(slabs, s);
                DoorPocket(steel, fittings, s);
                TubeFrame(steel, fittings, s);
                TubeLedge(steel, grating, s);
                Catwalk(steel, grating, s);
                Duct(steel, fittings, s);
                Conveyor(steel, fittings, s);
                Insulator(steel, fittings, s);
                Tanks(props, fittings, s);
                Monitor(props, fittings, s);
            }
            HeadBeam(steel, fittings);

            Place(slabs, decor, root, "LabSlabs", parts);
            Place(steel, decor, root, "LabSteelwork", parts);
            Place(grating, decor, root, "LabGratings", parts);
            Place(props, decor, root, "LabEquipment", parts);
            fittings.Place(Stage, "LabFittings", root, parts);
        }

        // 地形の箱の見た目をすべて外す（当たりとオレンジの縁は残る）。模型の印として、名前 + "Model" の空の物体を置く（StageDressing は
        // ブロックを作らない。ほかの作り直したステージと同じ決まり）。
        private static void HideTerrain(StageDecor decor)
        {
            GameObject terrain = GameObject.Find("Terrain");
            if (terrain == null)
            {
                throw new InvalidOperationException("研究所の地形（Terrain）が見つからない");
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

        // ---- 棟の床 ----

        // 床版（コンクリートとエポキシの塗り床）と、その下の溶接の H 形の大梁（正面）・奥の梁・小梁。
        private static void WingFloor(TerrainSculpt.BoxBatch b, float s)
        {
            const float xa = -49f;
            const float xb = -20f;
            B(b, s, xa, xb, -0.34f, -0.12f, -2f, 2f, Concrete, true);
            B(b, s, xa, xb, -0.12f, -0.01f, -1.86f, 2f, Epoxy);
            // 縁の段鼻（亜鉛めっきの山形鋼）と、通路の黄色の線。
            B(b, s, xa, xb, -0.14f, -0.01f, -2f, -1.86f, Grating);
            B(b, s, xa + 0.3f, xb - 0.6f, -0.01f, -0.005f, -1.72f, -1.6f, Yellow);
            B(b, s, xa + 0.3f, xb - 0.6f, -0.01f, -0.005f, 1.6f, 1.72f, Yellow);
            // 谷の側の縁の警告の縞（床の上の 0.45m の帯）。
            int k = 0;
            for (float z = -1.86f; z < 2f - 1e-3f; z += 0.3f, k++)
            {
                B(b, s, xb - 0.45f, xb, -0.01f, -0.005f, z, Mathf.Min(z + 0.3f, 2f), k % 2 == 0 ? Yellow : Black);
            }
            Girder(b, s, xa, xb, -0.34f, -2f);
            // 奥の梁と、前と奥をつなぐ小梁（1.5m ごと。下から見える）。
            B(b, s, xa, xb, -2f, -0.34f, 1.58f, 2f, Steel, true);
            for (float x = xa + 0.75f; x < xb - 0.3f; x += 1.5f)
            {
                B(b, s, x - 0.08f, x + 0.08f, -0.8f, -0.34f, -1.58f, 1.58f, Steel, true);
            }
            // 両端の妻の板。
            B(b, s, xb - 0.1f, xb, -2f, -0.34f, -1.58f, 1.58f, Steel, true);
            B(b, s, xa, xa + 0.1f, -2f, -0.34f, -1.58f, 1.58f, Steel, true);
        }

        // 溶接の H 形の大梁（正面 z −2）: 上下のフランジ・奥まったウェブ・中間スチフナー・4 間ごとの添え板と高力ボルト。
        private static void Girder(TerrainSculpt.BoxBatch b, float s, float xa, float xb, float top, float bottom)
        {
            const float flange = 0.14f;
            const float z = -2f;
            B(b, s, xa, xb, top - flange, top, z, z + 0.42f, Steel, true);
            B(b, s, xa, xb, bottom, bottom + flange, z, z + 0.42f, Steel, true);
            B(b, s, xa, xb, bottom + flange, top - flange, z + 0.16f, z + 0.3f, Steel);
            int bays = Mathf.Max(1, Mathf.RoundToInt((xb - xa - 0.16f) / 1.5f));
            float pitch = (xb - xa - 0.16f) / bays;
            for (int i = 0; i <= bays; i++)
            {
                float x = xa + 0.08f + i * pitch;
                B(b, s, x - 0.05f, x + 0.05f, bottom + flange, top - flange, z + 0.01f, z + 0.16f, Steel);
            }
            for (int i = 1; i < bays; i += 4)
            {
                float x = xa + 0.08f + (i + 0.5f) * pitch;
                B(b, s, x - 0.36f, x + 0.36f, bottom + flange + 0.08f, top - flange - 0.08f, z + 0.12f, z + 0.16f, Steel);
                for (int c = 0; c < 4; c++)
                {
                    float bx = x + (c < 2 ? -0.26f + c * 0.14f : 0.12f + (c - 2) * 0.14f);
                    for (float y = bottom + flange + 0.2f; y < top - flange - 0.15f; y += 0.22f)
                    {
                        B(b, s, bx - 0.025f, bx + 0.025f, y - 0.025f, y + 0.025f, z + 0.09f, z + 0.12f, Galv);
                    }
                }
            }
        }

        // ---- 実験室（クリーンルーム） ----

        private static void Room(TerrainSculpt.BoxBatch b, float s)
        {
            // 壁: 正面は H 形鋼の柱（両側のフランジと奥まったウェブ）、その奥に断熱サンドイッチパネル（1.2m ごとのアルミの目地）。
            B(b, s, -42.5f, -42.44f, 0f, 7f, -2f, -1.5f, Steel);
            B(b, s, -42.06f, -42f, 0f, 7f, -2f, -1.5f, Steel);
            B(b, s, -42.44f, -42.06f, 0f, 7f, -1.82f, -1.72f, Steel);
            B(b, s, -42.5f, -42f, 0f, 0.05f, -2f, -1.5f, Steel);
            foreach (float bz in new[] { -1.9f, -1.6f })
            {
                foreach (float bx in new[] { -42.38f, -42.12f })
                {
                    B(b, s, bx - 0.025f, bx + 0.025f, 0.05f, 0.1f, bz - 0.025f, bz + 0.025f, Galv);
                }
            }
            B(b, s, -42.47f, -42.03f, 0f, 7f, -1.5f, 2f, Panel);
            foreach (float z in new[] { -0.3f, 0.9f })
            {
                B(b, s, -42.48f, -42.02f, 0f, 7f, z - 0.012f, z + 0.012f, Frame);
            }
            B(b, s, -42.48f, -42.02f, 3.488f, 3.512f, -1.5f, 2f, Frame);
            // 部屋の側の巾木（アルミ）。
            B(b, s, -42.03f, -42f, 0f, 0.14f, -1.5f, 2f, Frame);

            // 天井: 正面は溝形鋼の鼻隠し（上下のフランジ・奥まったウェブ・スチフナー）、上は縞鋼板の屋根と黄色の縁の線。
            const float xa = -42.5f;
            const float xb = -27.4f;
            B(b, s, xa, xb, 7.5f, 7.6f, -2f, -1.78f, Steel);
            B(b, s, xa, xb, 7f, 7.1f, -2f, -1.78f, Steel, true);
            B(b, s, xa, xb, 7.1f, 7.5f, -1.9f, -1.78f, Steel);
            for (float x = xa + 0.6f; x < xb - 0.3f; x += 1.5f)
            {
                B(b, s, x - 0.035f, x + 0.035f, 7.1f, 7.5f, -1.99f, -1.9f, Steel);
            }
            B(b, s, xa, xb, 7.04f, 7.56f, -1.78f, 2f, Panel, true);
            B(b, s, xa, xb, 7.56f, 7.59f, -1.78f, 2f, Checker);
            B(b, s, xa + 0.3f, xb - 0.3f, 7.59f, 7.596f, -1.7f, -1.58f, Yellow);
            // 天井の下の LED の照明の板（枠と光る面）。
            foreach (float x in new[] { -40.3f, -37.2f, -34.1f, -31f, -28.6f })
            {
                foreach (float z in new[] { -0.7f, 0.9f })
                {
                    B(b, s, x - 0.62f, x + 0.62f, 7.02f, 7.04f, z - 0.34f, z + 0.34f, Frame, true);
                    B(b, s, x - 0.55f, x + 0.55f, 7.004f, 7.02f, z - 0.27f, z + 0.27f, Lamp, true);
                }
            }
        }

        // ---- 扉の戸袋 ----

        // 上へ開く扉の両側のガイド（溝形鋼。扉の側にゴムの案内）と、上の開閉機の箱（ガラリと黄色の回転灯）、扉の上の警告の縞。
        private static void DoorPocket(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            Jamb(b, m, s, -27.4f, -27f, true);
            Jamb(b, m, s, -26f, -25.6f, false);
            // 開閉機の箱。
            B(b, s, -27.4f, -25.6f, 9f, 9.6f, -1.94f, 2f, Steel, true);
            B(b, s, -27.4f, -25.6f, 9f, 9.07f, -2f, -1.94f, Steel, true);
            B(b, s, -27.4f, -25.6f, 9.53f, 9.6f, -2f, -1.94f, Steel);
            B(b, s, -27.3f, -26.4f, 9.1f, 9.5f, -1.95f, -1.94f, SteelDark);
            for (float y = 9.15f; y < 9.5f; y += 0.1f)
            {
                Vector3 c = new Vector3(s * -26.85f, y, -1.97f);
                b.Add(c, new Vector3(0.88f, 0.08f, 0.012f), Steel, Quaternion.Euler(40f, 0f, 0f), true, true);
            }
            B(b, s, -26.25f, -25.8f, 9.16f, 9.44f, -1.995f, -1.94f, Amber);
            B(b, s, -26.3f, -25.75f, 9.12f, 9.48f, -1.96f, -1.94f, SteelDark);
        }

        // ガイドの溝形鋼（ウェブは扉から遠い側、フランジは正面と奥）。doorOnRight は扉が x の大きい側にあるとき（西の内側のガイド）。
        private static void Jamb(TerrainSculpt.BoxBatch b, ForestMeshes m, float s, float xa, float xb, bool doorOnRight)
        {
            const float y0 = 4.2f;
            const float y1 = 9f;
            float webA = doorOnRight ? xa : xb - 0.07f;
            float webB = doorOnRight ? xa + 0.07f : xb;
            B(b, s, webA, webB, y0, y1, -1.86f, 1.86f, Steel);
            B(b, s, xa, xb, y0, y1, -1.995f, -1.86f, Steel);
            B(b, s, xa, xb, y0, y1, 1.86f, 2f, Steel);
            float guideA = doorOnRight ? xb - 0.04f : xa;
            float guideB = doorOnRight ? xb : xa + 0.04f;
            B(b, s, guideA, guideB, y0, y1, -1.86f, 1.86f, Rubber);
            B(b, s, xa, xb, y0, y0 + 0.04f, -1.86f, 1.86f, Steel, true);
            Stripes(m, s, xa, xb, y0, y0 + 0.42f, -2f);
        }

        // ---- 気送管の柱と上の棚 ----

        private static void TubeFrame(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            Column(b, s, -49.4f, -49f, 0f, 30f);
            Column(b, s, -45.6f, -45.2f, 2.6f, 30f);
            // 管への入口のまぐさ（内側の柱の下）と警告の縞。
            B(b, s, -45.6f, -45.2f, 2.6f, 3.04f, -1.99f, 1.99f, Steel, true);
            Stripes(m, s, -45.6f, -45.2f, 2.62f, 3.02f, -2f);
        }

        // 前と奥の H 形鋼の柱（フランジは正面と平行。ウェブは真ん中）と、5m ごとのつなぎ梁（管のフランジを受ける）、X の筋交い、
        // 正面の添え板とボルト。
        private static void Column(TerrainSculpt.BoxBatch b, float s, float xa, float xb, float y0, float y1)
        {
            float xc = (xa + xb) * 0.5f;
            foreach (float face in new[] { -1f, 1f })
            {
                float zo = face * 1.99f;
                float zi = face * 1.61f;
                B(b, s, xa, xb, y0, y1, zo, zo - face * 0.06f, Steel);
                B(b, s, xc - 0.03f, xc + 0.03f, y0, y1, zo - face * 0.06f, zi + face * 0.06f, Steel);
                B(b, s, xa, xb, y0, y1, zi + face * 0.06f, zi, Steel);
            }
            var heights = new List<float> { y1 - 0.12f };
            for (float y = 7.6f; y < y1 - 1f; y += 5f)
            {
                heights.Add(y);
            }
            foreach (float y in heights)
            {
                B(b, s, xa + 0.04f, xb - 0.04f, y - 0.1f, y + 0.1f, -1.61f, 1.61f, Steel, true);
                // 正面の添え板とボルト（2 列 × 3 段）。
                if (y < y1 - 1f)
                {
                    B(b, s, xa + 0.03f, xb - 0.03f, y - 0.32f, y + 0.32f, -1.999f, -1.99f, Steel);
                    for (int c = 0; c < 2; c++)
                    {
                        for (int r = 0; r < 3; r++)
                        {
                            float bx = xa + 0.12f + c * (xb - xa - 0.24f);
                            float by = y - 0.2f + r * 0.2f;
                            B(b, s, bx - 0.025f, bx + 0.025f, by - 0.025f, by + 0.025f, -2f, -1.999f, Galv);
                        }
                    }
                }
            }
            heights.Sort();
            float lowest = Mathf.Max(y0, 0f) + 0.3f;
            var levels = new List<float> { lowest };
            levels.AddRange(heights);
            for (int i = 0; i + 1 < levels.Count; i++)
            {
                float ya = levels[i] + 0.1f;
                float yb = levels[i + 1] - 0.1f;
                if (yb - ya < 1f)
                {
                    continue;
                }
                b.Strut(new Vector3(s * xc, ya, -1.55f), new Vector3(s * xc, yb, 1.55f), 0.06f, 0.08f, Steel);
                b.Strut(new Vector3(s * xc, ya, 1.55f), new Vector3(s * xc, yb, -1.55f), 0.06f, 0.08f, Steel);
            }
        }

        // 上の棚: 溝形鋼の縁とグレーチングの床、奥の手すりと幅木、内側の柱への方杖（奥）。
        private static void TubeLedge(TerrainSculpt.BoxBatch b, TerrainSculpt.BoxBatch g, float s)
        {
            const float xa = -45.2f;
            const float xb = -38f;
            ChannelEdge(b, s, xa, xb, 29.4f, 30f, -2f);
            ChannelEdge(b, s, xa, xb, 29.4f, 30f, 2f);
            GratingDeck(g, s, xa + 0.05f, xb - 0.05f, 29.9f, 29.99f);
            Joists(b, s, xa, xb, 29.5f, 29.9f);
            B(b, s, xb - 0.06f, xb, 29.4f, 30f, -1.82f, 1.82f, Steel);
            Handrail(b, s, xa + 0.1f, xb - 0.1f, 30f);
            b.Strut(new Vector3(s * (xb - 1.2f), 29.4f, 2.6f), new Vector3(s * xa, 25.2f, 2.6f), 0.12f, 0.12f, Steel);
            B(b, s, xb - 1.5f, xb - 0.9f, 29.3f, 29.4f, 2.4f, 2.8f, Steel, true);
        }

        // ---- キャットウォーク ----

        private static void Catwalk(TerrainSculpt.BoxBatch b, TerrainSculpt.BoxBatch g, float s)
        {
            const float xa = -19f;
            const float xb = -8f;
            ChannelEdge(b, s, xa, xb, 6f, 6.5f, -2f);
            ChannelEdge(b, s, xa, xb, 6f, 6.5f, 2f);
            GratingDeck(g, s, xa + 0.06f, xb - 0.06f, 6.4f, 6.49f);
            Joists(b, s, xa, xb, 6.1f, 6.4f);
            B(b, s, xa, xa + 0.06f, 6f, 6.5f, -1.82f, 1.82f, Steel);
            B(b, s, xb - 0.06f, xb, 6f, 6.5f, -1.82f, 1.82f, Steel);
            Handrail(b, s, xa + 0.15f, xb - 0.15f, 6.5f);
        }

        // 溝形鋼の側桁（z は外の面。−2 は正面、2 は奥）: 上下のフランジと奥まったウェブ。
        private static void ChannelEdge(TerrainSculpt.BoxBatch b, float s, float xa, float xb, float y0, float y1, float z)
        {
            float d = Mathf.Sign(z);
            B(b, s, xa, xb, y1 - 0.08f, y1, z, z - d * 0.18f, Steel);
            B(b, s, xa, xb, y0, y0 + 0.08f, z, z - d * 0.18f, Steel, true);
            B(b, s, xa, xb, y0 + 0.08f, y1 - 0.08f, z - d * 0.08f, z - d * 0.16f, Steel);
            // ウェブのスチフナー（1.4m ごと）。
            for (float x = xa + 0.7f; x < xb - 0.3f; x += 1.4f)
            {
                B(b, s, x - 0.03f, x + 0.03f, y0 + 0.08f, y1 - 0.08f, z - d * 0.01f, z - d * 0.08f, Steel);
            }
        }

        // 下の根太（1.4m ごと。下から見える）。
        private static void Joists(TerrainSculpt.BoxBatch b, float s, float xa, float xb, float y0, float y1)
        {
            for (float x = xa + 0.7f; x < xb - 0.3f; x += 1.4f)
            {
                B(b, s, x - 0.05f, x + 0.05f, y0, y1, -1.82f, 1.82f, Steel, true);
            }
        }

        // グレーチング: x の向きのベアリングバー（奥行き 0.1m ごと）と、クロスバー（0.12m ごと）。すき間から下が透ける。
        private static void GratingDeck(TerrainSculpt.BoxBatch g, float s, float xa, float xb, float y0, float y1)
        {
            for (float z = -1.78f; z < 1.79f; z += 0.1f)
            {
                B(g, s, xa, xb, y0, y1, z - 0.012f, z + 0.012f, Grating, true);
            }
            for (float x = xa + 0.06f; x < xb - 0.02f; x += 0.12f)
            {
                B(g, s, x - 0.01f, x + 0.01f, y1 - 0.035f, y1, -1.8f, 1.8f, Grating);
            }
        }

        // 奥の手すり（遊ぶ面の奥 z 2.5。支柱・上の手すり・中さん・幅木。安全の黄色）。
        private static void Handrail(TerrainSculpt.BoxBatch b, float s, float xa, float xb, float floor)
        {
            const float z = 2.52f;
            int posts = Mathf.Max(2, Mathf.RoundToInt((xb - xa) / 1.4f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float x = Mathf.Lerp(xa, xb, i / (float)(posts - 1));
                B(b, s, x - 0.03f, x + 0.03f, floor, floor + 1.1f, z - 0.03f, z + 0.03f, Yellow);
            }
            B(b, s, xa - 0.03f, xb + 0.03f, floor + 1.06f, floor + 1.12f, z - 0.035f, z + 0.035f, Yellow, true);
            B(b, s, xa, xb, floor + 0.55f, floor + 0.59f, z - 0.02f, z + 0.02f, Yellow, true);
            B(b, s, xa, xb, floor, floor + 0.12f, 2.42f, 2.45f, Yellow);
        }

        // ---- 換気口（角ダクト） ----

        private static void Duct(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            const float xa = -36f;
            const float xb = -28f;
            const float y0 = 16f;
            const float y1 = 16.6f;
            // 胴（板の X の折り目は正面と上の面に網で足す）。
            B(b, s, xa, xb, y0 + 0.03f, y1 - 0.03f, -1.95f, 1.95f, Galv, true);
            int panels = 5;
            float pitch = (xb - xa) / panels;
            for (int i = 0; i <= panels; i++)
            {
                float x = xa + i * pitch;
                float fa = Mathf.Max(xa, x - 0.04f);
                float fb = Mathf.Min(xb, x + 0.04f);
                B(b, s, fa, fb, y0, y1, -2f, 2f, Grating, true);
            }
            for (int i = 0; i < panels; i++)
            {
                float pa = xa + i * pitch + 0.04f;
                float pb = xa + (i + 1) * pitch - 0.04f;
                CrossBreak(m, s, pa, pb, y0 + 0.03f, y1 - 0.03f, -1.95f, true);
                CrossBreak(m, s, pa, pb, -1.95f, 1.95f, y1 - 0.03f, false);
            }
            // 正面の吹き出しのガラリ（真ん中の板）。
            float gc = xa + 2.5f * pitch;
            B(b, s, gc - 0.5f, gc + 0.5f, y0 + 0.08f, y1 - 0.08f, -1.975f, -1.95f, Frame);
            B(b, s, gc - 0.44f, gc + 0.44f, y0 + 0.12f, y1 - 0.12f, -1.977f, -1.975f, SteelDark);
            for (float y = y0 + 0.16f; y < y1 - 0.14f; y += 0.07f)
            {
                b.Add(new Vector3(s * gc, y, -1.985f), new Vector3(0.86f, 0.05f, 0.008f), Frame, Quaternion.Euler(35f, 0f, 0f), true, true);
            }
            // 縦穴の側の吹き出し口（端の枠・奥の暗い口・斜めの羽根）。
            B(b, s, xb - 0.05f, xb, y0, y0 + 0.05f, -2f, 2f, Grating, true);
            B(b, s, xb - 0.05f, xb, y1 - 0.05f, y1, -2f, 2f, Grating);
            B(b, s, xb - 0.05f, xb, y0, y1, -2f, -1.9f, Grating);
            B(b, s, xb - 0.05f, xb, y0, y1, 1.9f, 2f, Grating);
            B(b, s, xb - 0.07f, xb - 0.05f, y0, y1, -2f, 2f, SteelDark);
            for (float y = y0 + 0.12f; y < y1 - 0.08f; y += 0.1f)
            {
                b.Add(new Vector3(s * (xb - 0.028f), y, 0f), new Vector3(0.012f, 0.07f, 3.8f), Frame, Quaternion.Euler(0f, 0f, s * 35f), true, true);
            }
            // 外の端の蓋。
            B(b, s, xa, xa + 0.05f, y0, y1, -2f, 2f, Grating);
            // 奥の吊りボルトと受けの金具（天井まで）。
            foreach (float x in new[] { xa + 0.8f, xb - 0.8f })
            {
                B(b, s, x - 0.05f, x + 0.05f, y0 + 0.1f, y1 - 0.1f, 1.95f, 2.6f, Steel, true);
                B(b, s, x - 0.015f, x + 0.015f, y1 - 0.1f, 46f, 2.535f, 2.565f, Steel);
            }
        }

        // ダクトの板の X の折り目（クロスブレーキ）: 4 枚の三角で真ん中を少し外へふくらませる。front は正面（z 一定）、それ以外は上の面
        // （y 一定。a・b は z の範囲、level は y）。
        private static void CrossBreak(ForestMeshes m, float s, float xa, float xb, float a, float b, float level, bool front)
        {
            const float bulge = 0.014f;
            float x0 = Mathf.Min(s * xa, s * xb);
            float x1 = Mathf.Max(s * xa, s * xb);
            Vector3 P(float x, float v, float lift) => front ? new Vector3(x, v, level - lift) : new Vector3(x, level + lift, v);
            Vector3 outward = front ? Vector3.back : Vector3.up;
            Vector3 c = P((x0 + x1) * 0.5f, (a + b) * 0.5f, bulge);
            Vector3 p00 = P(x0, a, 0f);
            Vector3 p10 = P(x1, a, 0f);
            Vector3 p11 = P(x1, b, 0f);
            Vector3 p01 = P(x0, b, 0f);
            m.Face(Galv, new[] { c, p00, p10 }, outward);
            m.Face(Galv, new[] { c, p10, p11 }, outward);
            m.Face(Galv, new[] { c, p11, p01 }, outward);
            m.Face(Galv, new[] { c, p01, p00 }, outward);
        }

        // ---- 制御甲板（ベルトコンベア） ----

        private static void Conveyor(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            const float xa = -16f;
            const float xb = -4f;
            const float y0 = 22f;
            const float y1 = 22.6f;
            ChannelEdge(b, s, xa, xb, y0, y1, -2f);
            ChannelEdge(b, s, xa, xb, y0, y1, 2f);
            // ローラーの軸のボルト（1m ごと）。
            for (float x = xa + 0.5f; x < xb - 0.2f; x += 1f)
            {
                B(b, s, x - 0.04f, x + 0.04f, y1 - 0.2f, y1 - 0.12f, -1.93f, -1.9f, Galv);
            }
            // 両側の縞鋼板の点検通路と、ベルトの床（ゴム）・黄色のスカート。
            const float xe = xb - 0.4f;
            B(b, s, xa, xe, y1 - 0.06f, y1 - 0.01f, -1.82f, -1.32f, Checker, true);
            B(b, s, xa, xe, y1 - 0.06f, y1 - 0.01f, 1.32f, 1.82f, Checker, true);
            B(b, s, xa, xe, y1 - 0.1f, y1 - 0.02f, -1.26f, 1.26f, Rubber, true);
            B(b, s, xa, xe, y1 - 0.12f, y1 - 0.008f, -1.32f, -1.26f, Yellow);
            B(b, s, xa, xe, y1 - 0.12f, y1 - 0.008f, 1.26f, 1.32f, Yellow);
            // 下の戻りベルトと戻りローラー。
            B(b, s, xa + 0.3f, xb - 0.3f, y0 + 0.08f, y0 + 0.11f, -1.2f, 1.2f, Rubber, true);
            for (float x = xa + 1f; x < xb - 0.5f; x += 2.5f)
            {
                m.Tube(Galv, new[] { new Vector3(s * x, y0 + 0.17f, -1.25f), new Vector3(s * x, y0 + 0.17f, 1.25f) }, new[] { 0.055f }, 10, true);
            }
            // 縦穴の側の端の板と、上の警告の縞。
            B(b, s, xb - 0.06f, xb, y0, y1 - 0.06f, -1.82f, 1.82f, Steel);
            int k = 0;
            for (float z = -1.82f; z < 1.81f; z += 0.26f, k++)
            {
                B(b, s, xb - 0.4f, xb, y1 - 0.06f, y1 - 0.004f, z, Mathf.Min(z + 0.26f, 1.82f), k % 2 == 0 ? Yellow : Black);
            }
            B(b, s, xa, xa + 0.06f, y0, y1 - 0.06f, -1.82f, 1.82f, Steel);
            // 外の端の奥の駆動部（電動機と減速機。遊ぶ面の奥）。
            float mx = s * (xa + 1.1f);
            m.Tube(Steel, new[] { new Vector3(mx, y0 + 0.3f, 2.45f), new Vector3(mx, y0 + 0.3f, 3.35f) }, new[] { 0.26f }, 18, true);
            for (float z = 2.55f; z < 3.3f; z += 0.08f)
            {
                m.Tube(Steel, new[] { new Vector3(mx, y0 + 0.3f, z), new Vector3(mx, y0 + 0.3f, z + 0.03f) }, new[] { 0.29f }, 18, false);
            }
            B(b, s, xa + 0.4f, xa + 1.8f, y0 - 0.12f, y0 + 0.02f, 2.4f, 3.5f, Steel, true);
            B(b, s, xa + 0.15f, xa + 0.7f, y0 + 0.02f, y0 + 0.62f, 2.4f, 3.1f, Steel, true);
        }

        // ---- 甲板の柱（プラズマ球の台）: 高圧の磁器の支持がいし ----

        private static void Insulator(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            const float xa = -16.6f;
            const float xb = -16f;
            const float y0 = 22f;
            const float y1 = 26.5f;
            float xc = s * (xa + xb) * 0.5f;
            // 鋼の台（底の板とボルト・上の板）。
            B(b, s, xa, xb, y0, y0 + 0.06f, -0.42f, 0.42f, Steel, true);
            B(b, s, xa + 0.04f, xb - 0.04f, y0 + 0.06f, y0 + 0.86f, -0.26f, 0.26f, Steel, true);
            B(b, s, xa, xb, y0 + 0.86f, y0 + 0.92f, -0.3f, 0.3f, Steel, true);
            foreach (float z in new[] { -0.34f, 0.34f })
            {
                B(b, s, xa + 0.08f, xa + 0.14f, y0 + 0.06f, y0 + 0.11f, z - 0.03f, z + 0.03f, Galv);
                B(b, s, xb - 0.14f, xb - 0.08f, y0 + 0.06f, y0 + 0.11f, z - 0.03f, z + 0.03f, Galv);
            }
            // 正面の高電圧の標識（黄色の三角に黒の縁と稲妻）。
            HighVoltageSign(m, xc, y0 + 0.5f, -0.262f);
            // 磁器のがいし: 亜鉛めっきの金具の間に、大小のかさを交互に重ねる。
            float ya = y0 + 0.92f;
            float yb = y1 - 0.2f;
            m.Tube(Galv, new[] { new Vector3(xc, ya, 0f), new Vector3(xc, ya + 0.16f, 0f) }, new[] { 0.17f }, 20, true);
            m.Tube(Galv, new[] { new Vector3(xc, yb, 0f), new Vector3(xc, y1, 0f) }, new[] { 0.17f }, 20, true);
            var path = new List<Vector3>();
            var radii = new List<float>();
            float y = ya + 0.16f;
            path.Add(new Vector3(xc, y, 0f));
            radii.Add(0.11f);
            int i = 0;
            while (y + 0.17f < yb)
            {
                float r = i % 2 == 0 ? 0.29f : 0.22f;
                path.Add(new Vector3(xc, y + 0.03f, 0f));
                radii.Add(0.12f);
                path.Add(new Vector3(xc, y + 0.045f, 0f));
                radii.Add(r);
                path.Add(new Vector3(xc, y + 0.07f, 0f));
                radii.Add(r - 0.015f);
                path.Add(new Vector3(xc, y + 0.12f, 0f));
                radii.Add(0.115f);
                y += 0.15f;
                i++;
            }
            path.Add(new Vector3(xc, yb, 0f));
            radii.Add(0.11f);
            m.Tube(Porcelain, path, radii, 22, false);
        }

        private static void HighVoltageSign(ForestMeshes m, float x, float y, float z)
        {
            const float r = 0.2f;
            Vector3 Tri(float scale, int k)
            {
                float a = Mathf.PI * 0.5f + k * Mathf.PI * 2f / 3f;
                return new Vector3(x + Mathf.Cos(a) * r * scale, y - 0.03f + Mathf.Sin(a) * r * scale, z);
            }
            m.Face(Black, new[] { Tri(1f, 0), Tri(1f, 1), Tri(1f, 2) }, Vector3.back);
            var inner = new[] { Tri(0.78f, 0), Tri(0.78f, 1), Tri(0.78f, 2) };
            for (int k = 0; k < 3; k++)
            {
                inner[k].z -= 0.002f;
            }
            m.Face(Yellow, inner, Vector3.back);
            // 稲妻（2 つの斜めの四角）。
            float zf = z - 0.004f;
            m.Face(Black, new[] { new Vector3(x + 0.01f, y + 0.08f, zf), new Vector3(x + 0.045f, y + 0.08f, zf), new Vector3(x + 0.005f, y - 0.01f, zf),
                new Vector3(x - 0.03f, y - 0.01f, zf) }, Vector3.back);
            m.Face(Black, new[] { new Vector3(x - 0.005f, y + 0.005f, zf), new Vector3(x + 0.03f, y + 0.005f, zf), new Vector3(x - 0.015f, y - 0.1f, zf) },
                Vector3.back);
        }

        // ---- 縦穴の上の輪（エレベーターの機械の梁） ----

        private static void HeadBeam(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            const float xa = -3f;
            const float xb = 3f;
            const float y0 = 33f;
            const float y1 = 33.5f;
            // 箱形の桁: 上のフランジ（縞鋼板）・下のフランジ・正面と奥のウェブ。
            B(b, 1f, xa, xb, y1 - 0.08f, y1, -2f, 2f, Checker, true);
            B(b, 1f, xa, xb, y0, y0 + 0.08f, -2f, 2f, Steel, true);
            B(b, 1f, xa, xb, y0 + 0.08f, y1 - 0.08f, -1.92f, -1.86f, Steel);
            B(b, 1f, xa, xb, y0 + 0.08f, y1 - 0.08f, 1.86f, 1.92f, Steel);
            B(b, 1f, xa, xa + 0.08f, y0 + 0.08f, y1 - 0.08f, -1.92f, 1.92f, Steel);
            B(b, 1f, xb - 0.08f, xb, y0 + 0.08f, y1 - 0.08f, -1.92f, 1.92f, Steel);
            Stripes(m, 1f, xa + 0.08f, xb - 0.08f, y0 + 0.1f, y1 - 0.1f, -1.925f);
            // フランジのボルト。
            for (float x = xa + 0.25f; x < xb - 0.1f; x += 0.5f)
            {
                B(b, 1f, x - 0.025f, x + 0.025f, y1 - 0.06f, y1 - 0.02f, -2.005f, -2f, Galv);
                B(b, 1f, x - 0.025f, x + 0.025f, y0 + 0.02f, y0 + 0.06f, -2.005f, -2f, Galv);
            }
            // 奥の巻上機（ギアレス。手前から綱車・ブレーキの胴・電動機が同じ軸に並ぶ。遊ぶ面の奥）。
            const float cy = y1 + 0.74f;
            B(b, 1f, -1f, 1f, y1, y1 + 0.12f, 2.45f, 4.15f, Steel, true);
            B(b, 1f, -0.42f, 0.42f, y1 + 0.12f, y1 + 0.34f, 2.6f, 4.05f, Steel, true);
            var sheave = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i <= 10; i++)
            {
                sheave.Add(new Vector3(0f, cy, 2.6f + i * 0.05f));
                radii.Add(i % 2 == 0 ? 0.6f : 0.55f);
            }
            m.Tube(Steel, sheave, radii, 28, true);
            m.Tube(Galv, new[] { new Vector3(0f, cy, 2.55f), new Vector3(0f, cy, 2.6f) }, new[] { 0.16f }, 16, true);
            m.Tube(Yellow, new[] { new Vector3(0f, cy, 3.1f), new Vector3(0f, cy, 3.36f) }, new[] { 0.46f }, 24, true);
            m.Tube(Steel, new[] { new Vector3(0f, cy, 3.36f), new Vector3(0f, cy, 4.05f) }, new[] { 0.52f }, 24, true);
            for (float z = 3.44f; z < 4f; z += 0.08f)
            {
                m.Tube(Steel, new[] { new Vector3(0f, cy, z), new Vector3(0f, cy, z + 0.03f) }, new[] { 0.56f }, 24, false);
            }
        }

        // ---- 実験室の小物 ----

        // 培養槽のステンレスの台（スカートと制御の箱）・上の鏡板・天井までの配管（ガラスと中の液はステージの組み立てで置く）。
        private static void Tanks(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            foreach (float xw in TankXs)
            {
                float x = s * xw;
                m.Tube(Stainless, new[] { new Vector3(x, 0f, TankZ), new Vector3(x, TankGlassBottom - 0.06f, TankZ) }, new[] { 1.02f }, 28, true);
                m.Tube(Stainless, new[] { new Vector3(x, TankGlassBottom - 0.06f, TankZ), new Vector3(x, TankGlassBottom, TankZ) }, new[] { 1.06f }, 28, true);
                m.Tube(Rubber, new[] { new Vector3(x, -0.0f, TankZ), new Vector3(x, 0.05f, TankZ) }, new[] { 1.05f }, 28, false);
                // 上の鏡板（フランジと、なだらかな皿の形）。
                m.Tube(Stainless, new[] { new Vector3(x, TankGlassTop, TankZ), new Vector3(x, TankGlassTop + 0.07f, TankZ) }, new[] { 1.06f }, 28, true);
                var dome = new List<Vector3>();
                var radii = new List<float>();
                for (int i = 0; i <= 6; i++)
                {
                    float t = i / 6f;
                    dome.Add(new Vector3(x, TankGlassTop + 0.07f + Mathf.Sin(t * Mathf.PI * 0.5f) * 0.42f, TankZ));
                    radii.Add(Mathf.Max(0.05f, Mathf.Cos(t * Mathf.PI * 0.5f) * 1.0f));
                }
                m.Tube(Stainless, dome, radii, 28, true);
                // 天井までの配管 2 本と、真ん中の撹拌機の電動機。
                foreach (float dx in new[] { -0.45f, 0.45f })
                {
                    m.Tube(Stainless, new[] { new Vector3(x + dx, TankGlassTop + 0.2f, TankZ), new Vector3(x + dx, 7.04f, TankZ) }, new[] { 0.055f }, 10, false);
                    m.Tube(Stainless, new[] { new Vector3(x + dx, 6.2f, TankZ), new Vector3(x + dx, 6.28f, TankZ) }, new[] { 0.09f }, 10, true);
                }
                m.Tube(Steel, new[] { new Vector3(x, TankGlassTop + 0.42f, TankZ), new Vector3(x, TankGlassTop + 0.75f, TankZ) }, new[] { 0.2f }, 16, true);
                // 台の正面の制御の箱（状態の緑のランプ）。
                float zf = TankZ - 1.08f;
                b.Add(new Vector3(x, 0.38f, zf + 0.06f), new Vector3(0.5f, 0.42f, 0.12f), Steel, 0f, true);
                b.Add(new Vector3(x - 0.12f, 0.46f, zf - 0.005f), new Vector3(0.08f, 0.08f, 0.01f), Green);
                b.Add(new Vector3(x + 0.08f, 0.34f, zf - 0.005f), new Vector3(0.2f, 0.12f, 0.01f), ScreenGlass);
            }
        }

        // 天井から吊った監視のモニター（黒い枠・暗い画面に波形と棒グラフ・格子）。
        private static void Monitor(TerrainSculpt.BoxBatch b, ForestMeshes m, float s)
        {
            float x = s * MonitorX;
            const float w = 3.4f;
            const float h = 1.4f;
            b.Add(new Vector3(x, MonitorY, MonitorZ + 0.08f), new Vector3(w + 0.16f, h + 0.16f, 0.12f), Black, 0f, true);
            b.Add(new Vector3(x, MonitorY, MonitorZ + 0.015f), new Vector3(w, h, 0.01f), ScreenGlass);
            foreach (float dx in new[] { -1.3f, 1.3f })
            {
                b.Add(new Vector3(x + dx, (MonitorY + h * 0.5f + 0.08f + 7.04f) * 0.5f, MonitorZ + 0.08f),
                    new Vector3(0.04f, 7.04f - (MonitorY + h * 0.5f + 0.08f), 0.04f), Frame);
            }
            float zf = MonitorZ + 0.008f;
            // 格子（薄い線）。
            for (int i = 1; i < 8; i++)
            {
                b.Add(new Vector3(x - w * 0.5f + i * w / 8f, MonitorY, zf), new Vector3(0.008f, h * 0.88f, 0.002f), Trace);
            }
            for (int i = 1; i < 4; i++)
            {
                b.Add(new Vector3(x, MonitorY - h * 0.5f + i * h / 4f, zf), new Vector3(w * 0.94f, 0.008f, 0.002f), Trace);
            }
            // 波形（左の 2/3）。
            float prevX = x - w * 0.45f;
            float prevY = MonitorY + 0.25f;
            for (int i = 1; i <= 40; i++)
            {
                float t = i / 40f;
                float px = x - w * 0.45f + t * w * 0.58f;
                float py = MonitorY + 0.25f + Mathf.Sin(t * 19f) * 0.18f * (0.6f + 0.4f * Mathf.Sin(t * 5f));
                b.Strut(new Vector3(prevX, prevY, zf - 0.003f), new Vector3(px, py, zf - 0.003f), 0.025f, 0.004f, Trace);
                prevX = px;
                prevY = py;
            }
            // 棒グラフ（右下）。
            float[] bars = { 0.35f, 0.6f, 0.45f, 0.8f, 0.55f, 0.7f };
            for (int i = 0; i < bars.Length; i++)
            {
                float bx = x + w * 0.2f + i * 0.17f;
                float bh = bars[i] * 0.6f;
                b.Add(new Vector3(bx, MonitorY - h * 0.38f + bh * 0.5f, zf - 0.003f), new Vector3(0.1f, bh, 0.004f), Green);
            }
            // 赤い警告の点。
            b.Add(new Vector3(x + w * 0.42f, MonitorY + h * 0.36f, zf - 0.003f), new Vector3(0.1f, 0.1f, 0.004f), Red);
        }

        // ---- 道具 ----

        // 黄色と黒の斜めの警告の縞（正面を向く細かい格子のマスを塗り分ける）。x は西の座標（s で鏡に映す）。
        private static void Stripes(ForestMeshes m, float s, float xa, float xb, float y0, float y1, float z)
        {
            const float cell = 0.025f;
            const float width = 0.14f;
            float x0 = Mathf.Min(s * xa, s * xb);
            float x1 = Mathf.Max(s * xa, s * xb);
            int nu = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / cell));
            int nv = Mathf.Max(1, Mathf.CeilToInt((y1 - y0) / cell));
            m.Grid(nu, nv, (u, v) => new Vector3(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v), z), false, (u, v) =>
            {
                float t = (s * Mathf.Lerp(x0, x1, u) + Mathf.Lerp(y0, y1, v)) / width;
                return Mathf.FloorToInt(t + 1000f) % 2 == 0 ? Yellow : Black;
            });
        }

        // 西の座標の箱（x は s で鏡に映す。範囲の向きは問わない）。
        private static void B(TerrainSculpt.BoxBatch b, float s, float xa, float xb, float y0, float y1, float z0, float z1, int part,
            bool under = false)
        {
            float x0 = Mathf.Min(s * xa, s * xb);
            float x1 = Mathf.Max(s * xa, s * xb);
            float za = Mathf.Min(z0, z1);
            float zb = Mathf.Max(z0, z1);
            float ya = Mathf.Min(y0, y1);
            float yb = Mathf.Max(y0, y1);
            b.Add(new Vector3((x0 + x1) * 0.5f, (ya + yb) * 0.5f, (za + zb) * 0.5f), new Vector3(x1 - x0, yb - ya, zb - za), part, 0f, under);
        }

        // ---- 材質（光るもののほかは Airerage/TerrainRock。写真の絵は世界の位置から投影する） ----

        private static Material[] Parts(StageDecor decor)
        {
            var parts = new Material[PartCount];
            // 断熱サンドイッチパネル（少し青みの白い焼付け塗装）と、アルミの目地・巾木。
            parts[Panel] = Surface(decor, "LabSandwichPanel", new Color(0.84f, 0.86f, 0.87f), new Color(0.7f, 0.72f, 0.74f), new Color(0.88f, 0.9f, 0.91f),
                TerrainSculpt.Photos.Concrete, 1.2f, 0.1f, 0.25f);
            parts[Frame] = Surface(decor, "LabAluminium", new Color(0.7f, 0.72f, 0.75f), new Color(0.55f, 0.57f, 0.6f), new Color(0.76f, 0.78f, 0.8f),
                TerrainSculpt.Photos.RustyMetal, 0.6f, 0.08f, 0.55f);
            // 構造の鋼材（研究所の柱と同じ紺の塗装）と、奥まった所の暗い鋼。
            parts[Steel] = Surface(decor, "LabSteelBlue", new Color(0.24f, 0.3f, 0.4f), new Color(0.17f, 0.21f, 0.29f), new Color(0.3f, 0.36f, 0.46f),
                TerrainSculpt.Photos.RustyPaintedMetal, 0.5f, 0.16f, 0.3f);
            parts[SteelDark] = Surface(decor, "LabSteelShadow", new Color(0.1f, 0.12f, 0.15f), new Color(0.07f, 0.08f, 0.1f), new Color(0.12f, 0.14f, 0.17f),
                TerrainSculpt.Photos.MetalPlate, 0.6f, 0.15f, 0.1f);
            // 亜鉛めっきの鋼（グレーチング・段鼻・ボルト）と、ダクトの亜鉛めっき鋼板（花模様のまだら）。
            parts[Grating] = Surface(decor, "LabGalvanized", new Color(0.6f, 0.62f, 0.63f), new Color(0.45f, 0.47f, 0.48f), new Color(0.66f, 0.68f, 0.69f),
                TerrainSculpt.Photos.MetalPlate, 0.5f, 0.25f, 0.35f);
            parts[Galv] = Surface(decor, "LabDuctZinc", new Color(0.68f, 0.7f, 0.71f), new Color(0.54f, 0.56f, 0.57f), new Color(0.74f, 0.76f, 0.77f),
                TerrainSculpt.Photos.Concrete, 0.7f, 0.22f, 0.45f);
            // 安全の黄色と警告の黒。
            parts[Yellow] = Surface(decor, "LabSafetyYellow", new Color(0.95f, 0.72f, 0.1f), new Color(0.76f, 0.55f, 0.07f), new Color(0.98f, 0.78f, 0.18f),
                TerrainSculpt.Photos.RustyPaintedMetal, 0.6f, 0.1f, 0.25f);
            parts[Black] = Surface(decor, "LabHazardBlack", new Color(0.07f, 0.07f, 0.08f), new Color(0.05f, 0.05f, 0.06f), new Color(0.09f, 0.09f, 0.1f),
                TerrainSculpt.Photos.MetalPlate, 0.6f, 0.15f, 0.2f);
            // エポキシ樹脂の塗り床（灰緑。つや）と、床版のコンクリート。
            parts[Epoxy] = Surface(decor, "LabEpoxyFloor", new Color(0.42f, 0.49f, 0.48f), new Color(0.34f, 0.4f, 0.39f), new Color(0.45f, 0.52f, 0.51f),
                TerrainSculpt.Photos.Concrete, 1.5f, 0.12f, 0.55f);
            parts[Concrete] = Surface(decor, "LabSlabConcrete", new Color(0.58f, 0.58f, 0.56f), new Color(0.44f, 0.44f, 0.42f), new Color(0.62f, 0.62f, 0.6f),
                TerrainSculpt.Photos.Concrete, 1f, 0.45f, 0f);
            // ゴム（ベルト・案内・パッキン）。
            parts[Rubber] = Surface(decor, "LabRubber", new Color(0.075f, 0.075f, 0.08f), new Color(0.05f, 0.05f, 0.055f), new Color(0.09f, 0.09f, 0.095f),
                TerrainSculpt.Photos.Concrete, 2f, 0.2f, 0.12f);
            // 磁器のがいし（茶色の釉薬。強いつや）と、ステンレス（培養槽。ヘアラインのつや）。
            parts[Porcelain] = Surface(decor, "LabPorcelain", new Color(0.4f, 0.2f, 0.1f), new Color(0.28f, 0.13f, 0.06f), new Color(0.46f, 0.24f, 0.12f),
                TerrainSculpt.Photos.Concrete, 2f, 0.04f, 0.9f);
            parts[Stainless] = Surface(decor, "LabStainless", new Color(0.74f, 0.76f, 0.78f), new Color(0.56f, 0.58f, 0.6f), new Color(0.8f, 0.82f, 0.84f),
                TerrainSculpt.Photos.RustyMetal, 0.4f, 0.06f, 0.75f);
            // 光（LED の照明・回転灯・状態のランプ・画面の線）。
            parts[Lamp] = Emissive("LabLedPanel", new Color(0.95f, 0.98f, 1f), 1.5f, decor.Folder);
            parts[Amber] = Emissive("LabAmberLamp", new Color(1f, 0.6f, 0.12f), 2.4f, decor.Folder);
            parts[Green] = Emissive("LabStatusGreen", new Color(0.3f, 1f, 0.5f), 2.2f, decor.Folder);
            parts[Red] = Emissive("LabStatusRed", new Color(1f, 0.18f, 0.12f), 2.6f, decor.Folder);
            parts[Trace] = Emissive("LabScreenTrace", new Color(0.35f, 0.85f, 1f), 1.6f, decor.Folder);
            // 縞鋼板（屋根・点検通路・梁の上）。
            parts[Checker] = Surface(decor, "LabCheckerPlate", new Color(0.5f, 0.53f, 0.56f), new Color(0.38f, 0.4f, 0.43f), new Color(0.56f, 0.59f, 0.62f),
                TerrainSculpt.Photos.MetalPlate, 0.6f, 0.6f, 0.3f);
            // 画面の暗いガラス（かすかに青く光る）。
            parts[ScreenGlass] = Emissive("LabScreenGlass", new Color(0.04f, 0.1f, 0.2f), 1f, decor.Folder);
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
