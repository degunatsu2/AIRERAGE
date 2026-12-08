using System;
using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// からくり屋敷の鍾乳洞と池の底（2026-12-08 の要望。調べたことと出典は docs/16 6.20）。見た目だけ（当たりは YashikiStage の地形の箱）。
    /// - 洞窟の形: 石灰岩の層理面に沿って溶けた横長の通路（天井と床は平ら、奥の壁との角は丸い）。断面ごとの輪（床 → 下の角 → 奥の壁 →
    ///   上の角 → 天井）を x に沿って並べた網。遊ぶ通路（z −1.8〜1.5）の床と天井は地形の高さそのままで、奥と手前の断面の近くだけ岩を崩す
    ///   （ふくらみ、層理の横の溝、流れの向きに尖るスカラップ、壁を伝った水の縦の溝、天井の溶食のくぼみ）。
    /// - 洞窟の中: 天井のつらら石とストロー、その真下の石筍、届いた所の石柱、幕（カーテン）、段々の畦石池（縁の堤と水）と百枚皿、
    ///   床の小さな丸い畦石池。行灯の点の光で照らす（日光は手前の断面から差し込まないように弱め、奥ほど暗い）。
    /// - 手前の断面（z −6）: 上から表土・テラロッサ（石灰岩の上の赤い土）・石灰岩。洞窟の床の下は流れ石の皮と石灰岩。
    /// - 左右の崖の口: 石垣の下の段の代わりに、石垣の載る岩盤（大理石の写真）に口が開く。
    /// - 池: 深く掘った池。護岸は石積み（和の石垣の写真。水際より下はぬれた色）、底は州浜の小石（川の小石の写真）。左右の壁に岩屋の口
    ///   （洞窟の岸）。手前の断面は池の底の下に、泥・刃金土（粘土）・栗石（砂利）の層、壁の裏に刃金土の帯。
    /// </summary>
    internal static partial class YashikiDecor
    {
        /// <summary>遊ぶ通路の手前と奥（z）。この間の床と天井は地形の高さそのまま。</summary>
        private const float CaveLaneFront = -1.8f;
        private const float CaveLaneBack = 1.5f;

        /// <summary>崖の口と池の岩屋の口の奥行き（奥の壁の z）。</summary>
        private const float CaveMouthDepth = 2.6f;

        /// <summary>床の流れ石の皮の厚さ（手前の断面）。</summary>
        private const float CaveCrust = 0.08f;

        /// <summary>池の壁の裏の刃金土の帯の幅（手前の断面）。</summary>
        private const float PondClayBand = 0.45f;

        /// <summary>崖の下の岩盤を石垣の代わりに出す奥行き（z）と、石垣に残す上の段の数（14 段のうち）。</summary>
        private const float BedrockBackZ = 10f;
        private const int BedrockRows = 3;
        private const int IshigakiRows = 14;

        /// <summary>洞窟の輪の分割・x の列の間隔・床と天井の段の角を丸める幅。</summary>
        private const int CaveRows = 80;
        private const float CaveColumnStep = 0.33f;
        private const float CaveFloorKink = 0.28f;
        private const float CaveCeilingKink = 0.3f;

        private static void Cave(StageDecor decor)
        {
            Transform root = Group(decor, "Cave");
            float[] columns = CaveColumns();
            CaveShell(decor, root, columns);
            CaveSection(decor, root, columns);
            CaveMouths(decor, root);
            PondBasin(decor, root);
            var rng = new System.Random(4207);
            CaveFormations(decor, root, rng);
            CaveLanterns(decor, root);
        }

        // ---- 材質 ----

        // 洞窟の中の岩（点の光で照らし、日光は弱め、奥ほど暗い）。
        private static Material CaveRockMaterial(StageDecor decor, string name, Color rock, Color top, float scale, float strata, float gloss)
        {
            return TerrainSculpt.RockMaterial(decor, name, m =>
            {
                m.SetColor("_RockColor", rock);
                m.SetColor("_RockDark", rock * 0.6f);
                m.SetColor("_TopColor", top);
                m.SetFloat("_TopSlope", 0.55f);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 1f);
                m.SetFloat("_Strata", strata);
                m.SetFloat("_NoiseScale", 0.45f);
                m.SetColor("_GlowColor", Color.black);
                m.SetFloat("_Cracks", 0f);
                m.SetFloat("_Ambient", 0.6f);
                TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.MarbleCliff, TerrainSculpt.Photos.MarbleCliff, scale, 1f, 0.9f);
                m.SetFloat("_PhotoColor", 0.35f);
                m.SetFloat("_DirectLight", 0.25f);
                m.SetFloat("_PointLights", 1f);
                m.SetFloat("_Gloss", gloss);
                m.SetFloat("_WetHeight", -10000f);
                m.SetColor("_WetTint", Color.white);
                m.SetVector("_DepthShade", new Vector4(-5f, 3.5f, 0.7f, 0f));
            });
        }

        // 外の岩・土・石積み（日光で照らす。wet より低い所はぬれた色。direct は日の光の割合、strength は写真の明暗の強さ）。
        private static Material OutdoorRock(StageDecor decor, string name, Color side, string sidePhoto, Color top, string topPhoto, float scale, float photoColor,
            float strata = 0f, float wet = -10000f, Color? wetTint = null, float gloss = 0f, float direct = 1f, float strength = 1f)
        {
            return TerrainSculpt.RockMaterial(decor, name, m =>
            {
                m.SetColor("_RockColor", side);
                m.SetColor("_RockDark", side * 0.72f);
                m.SetColor("_TopColor", top);
                m.SetFloat("_TopSlope", 0.6f);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 1f);
                m.SetFloat("_Strata", strata);
                m.SetFloat("_NoiseScale", 0.3f);
                m.SetColor("_GlowColor", Color.black);
                m.SetFloat("_Cracks", 0f);
                m.SetFloat("_Ambient", 0.95f);
                TerrainSculpt.ApplyPhotos(m, sidePhoto, topPhoto, scale, strength, 0.8f);
                m.SetFloat("_PhotoColor", photoColor);
                m.SetFloat("_DirectLight", direct);
                m.SetFloat("_PointLights", 0f);
                m.SetFloat("_Gloss", gloss);
                m.SetFloat("_WetHeight", wet);
                m.SetColor("_WetTint", wetTint ?? Color.white);
                m.SetVector("_DepthShade", new Vector4(0f, 1f, 0f, 0f));
            });
        }

        // ---- 洞窟の形 ----

        /// <summary>sin(πt) の e 乗（両端で sin が浮動小数の誤差で負になっても NaN にしない）。</summary>
        private static float SinPow(float t, float e)
        {
            return Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)), e);
        }

        private static float Smoother(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static bool Adjacent(YashikiStage.Span a, YashikiStage.Span b)
        {
            return Mathf.Abs(a.X1 - b.X0) < 1e-3f;
        }

        // 床の段の角を丸める範囲の真ん中（低い側へ 6cm ずらす: 高い段の縁は少しだけ丸め、低い段の付け根に流れ石のすそ）。
        private static float FloorKinkCenter(YashikiStage.Span a, YashikiStage.Span b)
        {
            return a.X1 + (a.Y > b.Y ? 0.06f : -0.06f);
        }

        /// <summary>見た目の床の高さ（x の所。段の角を丸める。平らな所は地形と同じ高さ。池の範囲は池の底）。</summary>
        private static float CaveFloorVis(float x)
        {
            YashikiStage.Span[] spans = YashikiStage.FloorSpans;
            for (int i = 0; i + 1 < spans.Length; i++)
            {
                if (!Adjacent(spans[i], spans[i + 1]))
                {
                    continue;
                }
                float center = FloorKinkCenter(spans[i], spans[i + 1]);
                if (Mathf.Abs(x - center) < CaveFloorKink * 0.5f)
                {
                    return Mathf.Lerp(spans[i].Y, spans[i + 1].Y, Smoother((x - center) / CaveFloorKink + 0.5f));
                }
            }
            return YashikiStage.CaveFloorAt(Mathf.Clamp(x, -Edge - 1f, Edge + 1f));
        }

        /// <summary>
        /// 見た目の天井の高さ（x の所。段の角を丸める）。カーテン（幕状の鍾乳石）は地形の箱と同じ幅で、下の角を丸め、真ん中が少し垂れる。
        /// </summary>
        private static float CaveCeilVis(float x)
        {
            foreach (YashikiStage.Span curtain in YashikiStage.CurtainSpans)
            {
                if (x >= curtain.X0 && x <= curtain.X1)
                {
                    float e = Mathf.Min(x - curtain.X0, curtain.X1 - x);
                    float t = 1f - Mathf.Min(1f, e / 0.3f);
                    float round = 0.35f * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)));
                    float sag = 0.1f * Mathf.Sin(Mathf.PI * (x - curtain.X0) / (curtain.X1 - curtain.X0));
                    return curtain.Y + round - sag;
                }
            }
            YashikiStage.Span[] spans = YashikiStage.CeilingSpans;
            for (int i = 0; i + 1 < spans.Length; i++)
            {
                if (!Adjacent(spans[i], spans[i + 1]))
                {
                    continue;
                }
                float boundary = spans[i].X1;
                if (Mathf.Abs(x - boundary) < CaveCeilingKink * 0.5f)
                {
                    return Mathf.Lerp(spans[i].Y, spans[i + 1].Y, Smoother((x - boundary) / CaveCeilingKink + 0.5f));
                }
            }
            return YashikiStage.CaveCeilingAt(Mathf.Clamp(x, -Edge, Edge));
        }

        /// <summary>奥の壁の z（3.1〜5.7 でゆるく波打つ。崖の口と池の岩屋の口の近くは浅く 2.6）。</summary>
        private static float CaveBackZ(float x)
        {
            float wall = 4.4f + (TerrainSculpt.Fbm(x * 0.07f, 3.7f, 71, 3) - 0.5f) * 2.6f;
            float toPond = Mathf.Min(Mathf.Abs(x - YashikiStage.PondMinX), Mathf.Abs(x - YashikiStage.PondMaxX));
            float mouth = Mathf.Max(TerrainSculpt.Smooth(45f, 49.5f, Mathf.Abs(x)), 1f - TerrainSculpt.Smooth(0.5f, 5f, toPond));
            return Mathf.Lerp(wall, CaveMouthDepth, mouth);
        }

        /// <summary>洞窟の断面の輪（x の所）。床 F・天井 C・奥の壁 Zb・下と上の角の半径と、輪の各部の長さ。</summary>
        private readonly struct CaveRing
        {
            public readonly float F;
            public readonly float C;
            public readonly float Zb;
            public readonly float RB;
            public readonly float RT;
            private readonly float _l0;
            private readonly float _la;
            private readonly float _l1;
            private readonly float _lb;
            private readonly float _total;

            public CaveRing(float x)
            {
                F = CaveFloorVis(x);
                C = CaveCeilVis(x);
                Zb = CaveBackZ(x);
                float h = C - F;
                RB = Mathf.Min(1f, 0.28f * h, Zb - 1f);
                RT = Mathf.Min(1.6f, 0.4f * h, Zb - 1f);
                _l0 = Zb - RB - Front;
                _la = Mathf.PI * 0.5f * RB;
                _l1 = h - RB - RT;
                _lb = Mathf.PI * 0.5f * RT;
                _total = _l0 + _la + _l1 + _lb + (Zb - RT - Front);
            }

            /// <summary>輪の s（0〜1。弧の長さの割合）の点（z, y）と、岩の中へ向かう向き（z, y）、部分（0 床・1 下の角・2 奥の壁・3 上の角・4 天井）。</summary>
            public void At(float s, out float z, out float y, out Vector2 inward, out int part)
            {
                float d = Mathf.Clamp01(s) * _total;
                if (d <= _l0)
                {
                    z = Front + d;
                    y = F;
                    inward = new Vector2(0f, -1f);
                    part = 0;
                    return;
                }
                d -= _l0;
                if (d <= _la)
                {
                    float a = -Mathf.PI * 0.5f + d / Mathf.Max(_la, 1e-4f) * Mathf.PI * 0.5f;
                    inward = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    z = Zb - RB + RB * inward.x;
                    y = F + RB + RB * inward.y;
                    part = 1;
                    return;
                }
                d -= _la;
                if (d <= _l1)
                {
                    z = Zb;
                    y = F + RB + d;
                    inward = new Vector2(1f, 0f);
                    part = 2;
                    return;
                }
                d -= _l1;
                if (d <= _lb)
                {
                    float a = d / Mathf.Max(_lb, 1e-4f) * Mathf.PI * 0.5f;
                    inward = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    z = Zb - RT + RT * inward.x;
                    y = C - RT + RT * inward.y;
                    part = 3;
                    return;
                }
                d -= _lb;
                z = Mathf.Max(Front, Zb - RT - d);
                y = C;
                inward = new Vector2(0f, 1f);
                part = 4;
            }
        }

        /// <summary>
        /// 洞窟の面を岩の中へ押す量（m。負なら洞窟の中へ出っ張る）。遊ぶ通路（z −1.8〜1.5）と手前の断面（z −6）では 0（地形と断面に合わせる）。
        /// </summary>
        private static float CaveDisplace(float x, float y, float z, int part)
        {
            float behind = TerrainSculpt.Smooth(CaveLaneBack, CaveLaneBack + 0.8f, z);
            float front = 1f - TerrainSculpt.Smooth(CaveLaneFront - 0.8f, CaveLaneFront, z);
            float cut = TerrainSculpt.Smooth(Front, Front + 1f, z);
            float mask = Mathf.Max(behind, front * cut);
            if (mask <= 0f)
            {
                return 0f;
            }
            float n = TerrainSculpt.Fbm(x * 0.55f + z * 0.31f, y * 0.55f - z * 0.23f, 211, 4);
            if (part == 0)
            {
                // 床: 流れ石のゆるい起伏だけ（奥は少し低く）。
                return behind * (0.02f + 0.05f * n) + front * cut * 0.04f * n;
            }
            // ふくらみと、層理（石灰岩の地層の境目が溶けてできた横の溝。1.15m ごと、高さは少し揺らす）。
            float d = (n - 0.48f) * 0.55f;
            float g = Mathf.Repeat((y + (TerrainSculpt.Fbm(x * 0.2f, z * 0.2f, 212, 2) - 0.5f) * 0.6f) / 1.15f, 1f);
            d += 0.14f * Smoother(Mathf.InverseLerp(0.78f, 0.88f, g)) * (1f - Smoother(Mathf.InverseLerp(0.9f, 1f, g)));
            if (part <= 2)
            {
                // スカラップ（流れの向きに尖る浅い皿のくぼみ。左から右へ流れた跡）。
                float scallop = Mathf.Repeat(x / 0.38f + n * 1.7f + y * 0.4f, 1f);
                d += 0.05f * scallop * scallop;
            }
            if (part == 2)
            {
                // 奥の壁を伝って流れた水の縦の溝（フルート）。
                d += 0.06f * Mathf.Sin(x * 9f + n * 5f) * TerrainSculpt.Smooth(0.35f, 0.65f, TerrainSculpt.Fbm(x * 0.3f, 1.3f, 213, 2));
            }
            if (part >= 3)
            {
                // 天井の溶食のくぼみ（ベルホール）。
                d += 0.28f * TerrainSculpt.Smooth(0.6f, 0.78f, TerrainSculpt.Fbm(x * 0.5f, z * 0.9f, 215, 2));
            }
            d *= mask;
            if (part == 4 && z < CaveLaneBack + 0.8f)
            {
                // 通路の上と手前の天井は、地形より下へ出さない（頭が岩にめり込んで見えないように）。
                d = Mathf.Max(d, -0.05f);
            }
            return d;
        }

        // 崖の口の石垣の反りの v（上 0〜下 1。石垣の格子と同じ式）。
        private static float MouthV(float x, float y, float z)
        {
            float top = SiteHeight(Mathf.Sign(x) * Edge, z);
            return Mathf.Clamp01((top - y) / (top - Depth));
        }

        // 崖の面の x（石垣の反りに合わせて外へ張り出す。lip はさらに外へ）。
        private static float CliffX(float side, float y, float z, float lip = 0f)
        {
            return side * (Edge + Flare(MouthV(side, y, z)) + lip);
        }

        /// <summary>洞窟の面の点（x の所の輪の s）。左右の端（|x| = 50）は石垣の反りまで張り出す（崖の口）。</summary>
        private static Vector3 CaveShellPoint(float x, float s)
        {
            new CaveRing(x).At(s, out float z, out float y, out Vector2 inward, out int part);
            float d = CaveDisplace(x, y, z, part);
            z += inward.x * d;
            y += inward.y * d;
            if (Mathf.Abs(x) >= Edge - 1e-4f)
            {
                x = CliffX(Mathf.Sign(x), y, z);
            }
            return new Vector3(x, y, z);
        }

        /// <summary>洞窟の床の見た目の高さ（x, z。平らな所だけ）。</summary>
        private static float CaveFloorY(float x, float z)
        {
            float f = CaveFloorVis(x);
            return f - CaveDisplace(x, f, z, 0);
        }

        /// <summary>洞窟の天井の見た目の高さ（x, z。平らな所だけ）。</summary>
        private static float CaveCeilingY(float x, float z)
        {
            float c = CaveCeilVis(x);
            return c + CaveDisplace(x, c, z, 4);
        }

        /// <summary>
        /// 洞窟の網の x の列（洞窟の面と手前の断面で同じ列を使い、つなぎ目をそろえる）。段の角・カーテン・池の壁と断面の層の境目を細かく。
        /// </summary>
        private static float[] CaveColumns()
        {
            var key = new List<float> { -Edge, Edge };
            YashikiStage.Span[] floors = YashikiStage.FloorSpans;
            for (int i = 0; i + 1 < floors.Length; i++)
            {
                if (Adjacent(floors[i], floors[i + 1]))
                {
                    float center = FloorKinkCenter(floors[i], floors[i + 1]);
                    for (int k = 0; k <= 6; k++)
                    {
                        key.Add(center + (k / 6f - 0.5f) * CaveFloorKink);
                    }
                }
            }
            YashikiStage.Span[] ceilings = YashikiStage.CeilingSpans;
            for (int i = 0; i + 1 < ceilings.Length; i++)
            {
                if (Adjacent(ceilings[i], ceilings[i + 1]))
                {
                    for (int k = 0; k <= 6; k++)
                    {
                        key.Add(ceilings[i].X1 + (k / 6f - 0.5f) * CaveCeilingKink);
                    }
                }
            }
            foreach (YashikiStage.Span curtain in YashikiStage.CurtainSpans)
            {
                key.Add(curtain.X0 - 0.002f);
                key.Add(curtain.X1 + 0.002f);
                for (float e = 0f; e < 0.3f + 1e-4f; e += 0.05f)
                {
                    key.Add(curtain.X0 + e);
                    key.Add(curtain.X1 - e);
                }
                for (float x = curtain.X0 + 0.45f; x < curtain.X1 - 0.35f; x += 0.15f)
                {
                    key.Add(x);
                }
            }
            float west = YashikiStage.PondMinX;
            float east = YashikiStage.PondMaxX;
            key.AddRange(new[]
            {
                west, west + 0.001f, east - 0.001f, east, west - PondClayBand, west - PondClayBand + 0.001f, east + PondClayBand - 0.001f, east + PondClayBand,
            });
            key.Sort();
            var all = new List<float>(key);
            for (float x = -Edge; x < Edge; x += CaveColumnStep)
            {
                int index = key.BinarySearch(x);
                if (index >= 0)
                {
                    continue;
                }
                index = ~index;
                float near = float.MaxValue;
                if (index < key.Count)
                {
                    near = key[index] - x;
                }
                if (index > 0)
                {
                    near = Mathf.Min(near, x - key[index - 1]);
                }
                if (near > 0.06f)
                {
                    all.Add(x);
                }
            }
            all.Sort();
            var columns = new List<float>();
            foreach (float x in all)
            {
                if (x < -Edge || x > Edge)
                {
                    continue;
                }
                if (columns.Count == 0 || x - columns[columns.Count - 1] > 1e-5f)
                {
                    columns.Add(x);
                }
            }
            return columns.ToArray();
        }

        private static float[] ColumnsBetween(float[] columns, float min, float max)
        {
            var list = new List<float>();
            foreach (float x in columns)
            {
                if (x >= min - 1e-5f && x <= max + 1e-5f)
                {
                    list.Add(x);
                }
            }
            return list.ToArray();
        }

        // ---- 洞窟の面 ----

        // 洞窟の面（左は崖の口から池の西の岩屋まで、右は池の東の岩屋から崖の口まで。カーテンの所は流れ石の材質）。
        private static void CaveShell(StageDecor decor, Transform root, float[] columns)
        {
            Material rock = CaveRockMaterial(decor, "YashikiCaveRock", new Color(0.6f, 0.57f, 0.52f), new Color(0.78f, 0.7f, 0.56f), 0.45f, 0.3f, 0.4f);
            Material flowstone = CaveRockMaterial(decor, "YashikiCaveFlowstone", new Color(0.84f, 0.76f, 0.62f), new Color(0.86f, 0.78f, 0.64f), 1.2f, 0.6f, 0.65f);
            var mesh = new ForestMeshes(2);
            var cuts = new List<float> { -Edge, YashikiStage.PondMinX, YashikiStage.PondMaxX };
            foreach (YashikiStage.Span curtain in YashikiStage.CurtainSpans)
            {
                cuts.Add(curtain.X0 - 0.002f);
                cuts.Add(curtain.X1 + 0.002f);
            }
            cuts.Add(Edge);
            cuts.Sort();
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float x0 = cuts[i];
                float x1 = cuts[i + 1];
                if (Mathf.Approximately(x0, YashikiStage.PondMinX))
                {
                    continue;
                }
                bool curtain = false;
                foreach (YashikiStage.Span c in YashikiStage.CurtainSpans)
                {
                    curtain |= x0 > c.X0 - 0.01f && x1 < c.X1 + 0.01f;
                }
                float[] xs = ColumnsBetween(columns, x0, x1);
                int last = xs.Length - 1;
                // 表は洞窟の中（床は上、奥の壁は手前、天井は下）。Grid の表は Cross(dP/dv, dP/du) の向き: u は +x、v は輪を床 → 天井へ。
                mesh.Grid(curtain ? 1 : 0, last, CaveRows, (u, v) => CaveShellPoint(xs[Mathf.RoundToInt(u * last)], v), false);
            }
            GameObject shell = mesh.Place(Stage, "YashikiCaveShell", root, rock, flowstone);
            NoShadow(shell);
        }

        // ---- 手前の断面 ----

        // 手前の断面の区域（0 洞窟・1 池の壁の裏の刃金土の帯・2 池）。
        private static int CaveRegion(float x)
        {
            float west = YashikiStage.PondMinX;
            float east = YashikiStage.PondMaxX;
            if (x > west && x < east)
            {
                return 2;
            }
            if ((x > west - PondClayBand && x <= west) || (x >= east && x < east + PondClayBand))
            {
                return 1;
            }
            return 0;
        }

        // 手前の断面の床から下の層の上の面: 石灰岩 → l0、栗石 → l1、刃金土 → l2、泥 → l3、流れ石の皮 → f（床）。
        private static void CaveLayers(float x, out float l0, out float l1, out float l2, out float l3, out float f)
        {
            switch (CaveRegion(x))
            {
                case 2:
                    f = YashikiStage.PondBed;
                    l0 = f - 0.92f;
                    l1 = f - 0.57f;
                    l2 = f - 0.12f;
                    l3 = f;
                    return;
                case 1:
                    f = CaveFloorVis(x);
                    l0 = YashikiStage.PondBed - 0.57f;
                    l1 = l0;
                    l2 = f - CaveCrust;
                    l3 = l2;
                    return;
                default:
                    f = CaveFloorVis(x);
                    l0 = f - CaveCrust;
                    l1 = l0;
                    l2 = l0;
                    l3 = l0;
                    return;
            }
        }

        // 手前の断面の天井から上の層の下の面: 天井 c → 石灰岩 → bedrock → テラロッサ → soil → 表土 → top（地面）。池は空ける。
        private static void CaveUpperLayers(float x, out float c, out float bedrock, out float soil, out float top)
        {
            top = SiteHeight(x, Front);
            if (CaveRegion(x) == 2)
            {
                c = top;
                bedrock = top;
                soil = top;
                return;
            }
            c = CaveCeilVis(x);
            float n = TerrainSculpt.Fbm(x * 0.4f, 3.1f, 77, 3);
            bedrock = Mathf.Max(c, top - 0.62f - 0.45f * Mathf.Pow(n, 1.5f));
            soil = Mathf.Max(bedrock, top - 0.3f - 0.1f * n);
        }

        // 断面の基盤の頁岩の上の面（−16 のまわりでゆるく波打つ。上の層の底〈いちばん低いのは堀の下の −13.7〉より下）。
        private static float ShaleTop(float x)
        {
            return -16f + 0.8f * Mathf.Sin(x * 0.045f + 0.7f) + (TerrainSculpt.Fbm(x * 0.08f, 5.3f, 91, 3) - 0.5f) * 0.8f;
        }

        // 手前の断面（z −6。カメラの側を向く）。地層の帯ごとに、洞窟の面と同じ x の列で作る（左右の端は石垣の反りの線）。
        private static void CaveSection(StageDecor decor, Transform root, float[] columns)
        {
            // 断面は夕日を正面から受けるので、日の光を弱め、写真の明暗を抑える（遊ぶ洞窟より目立たせない。石灰岩は灰色、テラロッサは渋い赤茶）。
            const float SectionLight = 0.55f;
            Material topsoil = OutdoorRock(decor, "YashikiSectionTopsoil", new Color(0.3f, 0.22f, 0.16f), TerrainSculpt.Photos.Soil,
                new Color(0.3f, 0.22f, 0.16f), TerrainSculpt.Photos.Soil, 0.6f, 0.5f, direct: SectionLight, strength: 0.8f);
            Material terraRossa = OutdoorRock(decor, "YashikiSectionTerraRossa", new Color(0.46f, 0.3f, 0.23f), TerrainSculpt.Photos.RiverPebbles,
                new Color(0.46f, 0.3f, 0.23f), TerrainSculpt.Photos.RiverPebbles, 1.2f, 0.35f, direct: SectionLight, strength: 0.8f);
            // 石灰岩は広い面になるので、写真を大きく薄く使い（繰り返しを目立たせない）、地層の縞を足す。
            Material limestone = OutdoorRock(decor, "YashikiSectionLimestone", new Color(0.6f, 0.6f, 0.58f), TerrainSculpt.Photos.MarbleCliff,
                new Color(0.6f, 0.6f, 0.58f), TerrainSculpt.Photos.MarbleCliff, 0.17f, 0.15f, 0.8f, direct: SectionLight, strength: 0.45f);
            // その下の基盤（暗い頁岩。上の面はゆるく波打つ）。
            Material shale = OutdoorRock(decor, "YashikiSectionShale", new Color(0.3f, 0.29f, 0.28f), TerrainSculpt.Photos.Rock,
                new Color(0.3f, 0.29f, 0.28f), TerrainSculpt.Photos.Rock, 0.14f, 0.1f, 1f, direct: SectionLight, strength: 0.5f);
            Material crust = OutdoorRock(decor, "YashikiSectionFlowstone", new Color(0.8f, 0.74f, 0.62f), TerrainSculpt.Photos.MarbleCliff,
                new Color(0.8f, 0.74f, 0.62f), TerrainSculpt.Photos.MarbleCliff, 1f, 0.2f, direct: SectionLight, strength: 0.6f);
            Material gravel = OutdoorRock(decor, "YashikiSectionGravel", new Color(0.5f, 0.48f, 0.44f), TerrainSculpt.Photos.RiverPebbles,
                new Color(0.5f, 0.48f, 0.44f), TerrainSculpt.Photos.RiverPebbles, 1.6f, 0.6f, direct: SectionLight, strength: 0.8f);
            Material clay = OutdoorRock(decor, "YashikiSectionClay", new Color(0.48f, 0.36f, 0.28f), TerrainSculpt.Photos.Soil,
                new Color(0.48f, 0.36f, 0.28f), TerrainSculpt.Photos.Soil, 0.8f, 0f, direct: SectionLight, strength: 0.8f);
            Material silt = OutdoorRock(decor, "YashikiSectionSilt", new Color(0.28f, 0.27f, 0.22f), TerrainSculpt.Photos.Soil,
                new Color(0.28f, 0.27f, 0.22f), TerrainSculpt.Photos.Soil, 1.2f, 0.2f, direct: SectionLight, strength: 0.8f);
            Material revetment = OutdoorRock(decor, "YashikiSectionRevetment", new Color(0.56f, 0.54f, 0.5f), TerrainSculpt.Photos.JapaneseStoneWall,
                new Color(0.56f, 0.54f, 0.5f), TerrainSculpt.Photos.JapaneseStoneWall, 0.3f, 0.3f, direct: SectionLight, strength: 0.7f);
            const int Topsoil = 0, TerraRossa = 1, Limestone = 2, Crust = 3, Gravel = 4, Clay = 5, Silt = 6, Revetment = 7, Shale = 8;
            var mesh = new ForestMeshes(9);
            int last = columns.Length - 1;

            void Strip(int submesh, int rows, Func<float, float> bottom, Func<float, float> top)
            {
                mesh.Grid(submesh, last, rows, (u, v) =>
                {
                    int i = Mathf.RoundToInt(u * last);
                    float x = columns[i];
                    float y = Mathf.Lerp(bottom(x), top(x), v);
                    if (i == 0 || i == last)
                    {
                        // 左右の端は石垣の反りの線。犬走りより下はまっすぐ下へ（外は崖の外の断面が続く）。
                        x = CliffX(Mathf.Sign(x), Mathf.Max(y, BermTop), Front);
                    }
                    return new Vector3(x, y, Front);
                }, false, (cu, cv) =>
                {
                    int i = Mathf.Min(last - 1, Mathf.FloorToInt(cu * last));
                    return top(columns[i]) - bottom(columns[i]) > 1e-3f || top(columns[i + 1]) - bottom(columns[i + 1]) > 1e-3f;
                });
            }

            float L(float x, int layer)
            {
                CaveLayers(x, out float l0, out float l1, out float l2, out float l3, out float f);
                switch (layer)
                {
                    case 0: return l0;
                    case 1: return l1;
                    case 2: return l2;
                    case 3: return l3;
                    default: return f;
                }
            }

            float U(float x, int layer)
            {
                CaveUpperLayers(x, out float c, out float bedrock, out float soil, out float top);
                switch (layer)
                {
                    case 0: return c;
                    case 1: return bedrock;
                    case 2: return soil;
                    default: return top;
                }
            }

            // 床から下（石灰岩・栗石・刃金土・泥・流れ石の皮）。下はステージの中から見下ろしても背景が見えない深さ（−40）まで。
            Strip(Shale, 16, x => SectionBottom, ShaleTop);
            Strip(Limestone, 6, ShaleTop, x => L(x, 0));
            Strip(Gravel, 1, x => L(x, 0), x => L(x, 1));
            Strip(Clay, 4, x => L(x, 1), x => L(x, 2));
            Strip(Silt, 1, x => L(x, 2), x => L(x, 3));
            Strip(Crust, 1, x => L(x, 3), x => L(x, 4));
            // 天井から上（石灰岩・テラロッサ・表土）。
            Strip(Limestone, 6, x => U(x, 0), x => U(x, 1));
            Strip(TerraRossa, 2, x => U(x, 1), x => U(x, 2));
            Strip(Topsoil, 2, x => U(x, 2), x => U(x, 3));

            // 崖より外（犬走り・護岸・堀の底・外の土手。OuterLayer の層）も −40 まで。堀の水の断面は YashikiDecor の Moat。
            foreach (float side in new[] { -1f, 1f })
            {
                float[] xs = OuterColumns(side);
                int n = xs.Length - 1;
                void Outer(int submesh, int k0, int k1)
                {
                    float Layer(float x, int k) => k == -1 ? SectionBottom : k == -2 ? ShaleTop(x) : OuterLayer(x, k);
                    Func<float, float> bottom = x => Layer(x, k0);
                    Func<float, float> top = x => Layer(x, k1);
                    mesh.Grid(submesh, n, 1, (u, v) =>
                    {
                        float x = xs[Mathf.RoundToInt(u * n)];
                        return new Vector3(x, Mathf.Lerp(bottom(x), top(x), v), Front);
                    }, false, (cu, cv) =>
                    {
                        int i = Mathf.Min(n - 1, Mathf.FloorToInt(cu * n));
                        return top(xs[i]) - bottom(xs[i]) > 1e-3f || top(xs[i + 1]) - bottom(xs[i + 1]) > 1e-3f;
                    });
                }
                Outer(Topsoil, 1, 0);
                Outer(Silt, 2, 1);
                Outer(Revetment, 3, 2);
                Outer(Clay, 4, 3);
                Outer(Gravel, 5, 4);
                Outer(Limestone, -2, 5);
                Outer(Shale, -1, -2);
            }
            GameObject section = mesh.Place(Stage, "YashikiCaveSection", root, topsoil, terraRossa, limestone, crust, gravel, clay, silt, revetment, shale);
            NoShadow(section);
        }

        // ---- 崖の口（石垣の下の岩盤） ----

        // 輪の u（0〜1。弧の長さの割合）の点。points は折れ線（z, y）。
        private static Vector2 Polyline(IList<Vector2> points, float u)
        {
            float total = 0f;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                total += Vector2.Distance(points[i], points[i + 1]);
            }
            float d = Mathf.Clamp01(u) * total;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                float length = Vector2.Distance(points[i], points[i + 1]);
                if (d <= length || i + 2 == points.Count)
                {
                    return Vector2.Lerp(points[i], points[i + 1], length > 0f ? Mathf.Clamp01(d / length) : 0f);
                }
                d -= length;
            }
            return points[points.Count - 1];
        }

        // 手前の縁（u 0 と 1）で 0 になる重み（断面の線と合わせる）。
        private static float FrontFade(float u)
        {
            return TerrainSculpt.Smooth(0f, 0.06f, u) * (1f - TerrainSculpt.Smooth(0.94f, 1f, u));
        }

        // 左右の崖の口: 石垣の下の段の代わりに岩盤の面（石垣の反りの面に沿い、口のまわりは岩が少し張り出す）。
        private static void CaveMouths(StageDecor decor, Transform root)
        {
            Material bedrock = OutdoorRock(decor, "YashikiCliffBedrock", new Color(0.6f, 0.58f, 0.53f), TerrainSculpt.Photos.MarbleCliff,
                new Color(0.46f, 0.5f, 0.36f), TerrainSculpt.Photos.Grass, 0.3f, 0.45f, 0.35f, MoatSurface + 0.1f, new Color(0.5f, 0.5f, 0.46f), 0.2f);
            var mesh = new ForestMeshes(1);
            float rowV = BedrockRows / (float)IshigakiRows;
            foreach (float side in new[] { -1f, 1f })
            {
                float RowY(float z) => Mathf.Lerp(SiteHeight(side * Edge, z), Depth, rowV);
                Patch(mesh, 0, CaveRows, 12, (u, t) =>
                {
                    Vector3 inner = CaveShellPoint(side * Edge, u);
                    Vector2 outer = Polyline(new[]
                    {
                        new Vector2(Front, Depth), new Vector2(BedrockBackZ, Depth), new Vector2(BedrockBackZ, RowY(BedrockBackZ)), new Vector2(Front, RowY(Front)),
                    }, u);
                    if (outer.x < BedrockBackZ - 1e-3f && outer.y > Depth + 0.01f)
                    {
                        outer.y = RowY(outer.x);
                    }
                    float z = Mathf.Lerp(inner.z, outer.x, t);
                    float y = Mathf.Lerp(inner.y, outer.y, t);
                    float lip = 0.45f * SinPow(t, 0.6f) * (0.5f + TerrainSculpt.Fbm(y * 0.7f, z * 0.7f, 83, 3)) * FrontFade(u);
                    return new Vector3(CliffX(side, y, z, lip), y, z);
                }, new Vector3(side, 0f, 0f));
            }
            GameObject mouths = mesh.Place(Stage, "YashikiCliffBedrock", root, bedrock);
            NoShadow(mouths);
        }

        // ---- 池 ----

        // 池の左右の壁（岩屋の口が開く石積み）・奥の壁・底（州浜の小石）。
        private static void PondBasin(StageDecor decor, Transform root)
        {
            float pond = YashikiStage.Pond;
            Material wall = OutdoorRock(decor, "YashikiPondBank", new Color(0.56f, 0.55f, 0.5f), TerrainSculpt.Photos.JapaneseStoneWall,
                new Color(0.36f, 0.44f, 0.24f), TerrainSculpt.Photos.Grass, 0.55f, 0.5f, 0f, pond + 0.05f, new Color(0.42f, 0.46f, 0.36f), 0.15f);
            Material bed = OutdoorRock(decor, "YashikiPondBed", new Color(0.52f, 0.5f, 0.45f), TerrainSculpt.Photos.RiverPebbles,
                new Color(0.52f, 0.5f, 0.45f), TerrainSculpt.Photos.RiverPebbles, 0.9f, 0.7f, 0f, pond, new Color(0.62f, 0.64f, 0.56f), 0.2f);
            var mesh = new ForestMeshes(2);
            float west = YashikiStage.PondMinX;
            float east = YashikiStage.PondMaxX;
            float back = YashikiStage.PondBack;
            float bottom = YashikiStage.PondBed;

            // 左右の壁（内の輪は岩屋の口〈洞窟の面の端の輪〉、外の輪は池の掘り込みの縁）。石積みの面を少し揺らす。
            foreach ((float x, float side) in new[] { (west, 1f), (east, -1f) })
            {
                Patch(mesh, 0, CaveRows, 14, (u, t) =>
                {
                    Vector3 inner = CaveShellPoint(x, u);
                    Vector2 outer = Polyline(new[]
                    {
                        new Vector2(Front, bottom), new Vector2(back, bottom), new Vector2(back, SiteHeight(x, back)), new Vector2(Front, SiteHeight(x, Front)),
                    }, u);
                    if (outer.x < back - 1e-3f && outer.y > bottom + 0.01f)
                    {
                        // 上の縁は地面の高さ（地面の池の穴の縁と合わせる）。
                        outer.y = SiteHeight(x, outer.x);
                    }
                    float z = Mathf.Lerp(inner.z, outer.x, t);
                    float y = Mathf.Lerp(inner.y, outer.y, t);
                    float bump = (TerrainSculpt.Fbm(y * 0.8f, z * 0.8f, 91, 3) - 0.5f) * 0.3f * SinPow(t, 0.35f) * FrontFade(u);
                    return new Vector3(x + side * bump, y, z);
                }, new Vector3(side, 0f, 0f));
            }
            // 奥の壁。
            Patch(mesh, 0, 24, 12, (u, v) =>
            {
                float x = Mathf.Lerp(west, east, u);
                float y = Mathf.Lerp(bottom, SiteHeight(x, back), v);
                float bump = (TerrainSculpt.Fbm(x * 0.8f, y * 0.8f, 92, 3) - 0.5f) * 0.3f * SinPow(u, 0.35f) * SinPow(v, 0.35f);
                return new Vector3(x, y, back - bump);
            }, Vector3.back);
            // 底（州浜: 壁ぎわへゆるく上がる。手前の断面の所は地形の高さ）。
            Patch(mesh, 1, 48, 60, (u, v) =>
            {
                float x = Mathf.Lerp(west, east, u);
                float z = Mathf.Lerp(Front, back, v);
                float toe = Mathf.Max(Mathf.Max(1f - TerrainSculpt.Smooth(west, west + 1.2f, x), TerrainSculpt.Smooth(east - 1.2f, east, x)),
                    TerrainSculpt.Smooth(back - 1.2f, back, z));
                float rise = 0.06f + 0.06f * TerrainSculpt.Fbm(x * 0.9f, z * 0.9f, 93, 3) + 0.3f * toe;
                return new Vector3(x, bottom + TerrainSculpt.Smooth(Front, Front + 0.6f, z) * rise, z);
            }, Vector3.up);
            GameObject basin = mesh.Place(Stage, "YashikiPondBasin", root, wall, bed);
            NoShadow(basin);

            // 壁の根元の石（根石）と、底の小石。
            Material stone = OutdoorRock(decor, "YashikiPondStone", new Color(0.5f, 0.49f, 0.45f), TerrainSculpt.Photos.Rock,
                new Color(0.34f, 0.4f, 0.26f), TerrainSculpt.Photos.Grass, 0.9f, 0.4f, 0f, pond + 0.05f, new Color(0.45f, 0.48f, 0.4f), 0.2f);
            var stones = new ForestMeshes(1);
            var rng = new System.Random(5113);
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            int seed = 1500;
            foreach ((float x, float side) in new[] { (west, 1f), (east, -1f) })
            {
                for (float z = Front + 0.9f; z < back - 0.4f; z += R(0.8f, 1.2f))
                {
                    var radii = new Vector3(R(0.35f, 0.55f), R(0.3f, 0.45f), R(0.4f, 0.6f));
                    stones.Boulder(0, new Vector3(x + side * R(0.05f, 0.3f), bottom + 0.1f, z), radii, seed++, 0.35f);
                }
            }
            for (float x = west + 0.8f; x < east - 0.6f; x += R(0.9f, 1.3f))
            {
                var radii = new Vector3(R(0.35f, 0.55f), R(0.3f, 0.45f), R(0.3f, 0.45f));
                stones.Boulder(0, new Vector3(x, bottom + 0.1f, back - R(0.05f, 0.3f)), radii, seed++, 0.35f);
            }
            for (int i = 0; i < 70; i++)
            {
                float x = R(west + 0.4f, east - 0.4f);
                float z = R(Front + 0.7f, back - 0.5f);
                float r = R(0.06f, 0.16f);
                stones.Boulder(0, new Vector3(x, bottom + 0.08f + r * 0.2f, z), new Vector3(r * 1.2f, r * 0.6f, r), seed++, 0.3f, float.PositiveInfinity, 1);
            }
            NoShadow(stones.Place(Stage, "YashikiPondStones", root, stone));
        }

        // ---- 鍾乳石・石筍・石柱・幕・畦石池 ----

        // 洞窟の中の飾り（遊ぶ通路より奥と、手前の断面の縁）。流れ石の材質と、たまり水。
        private static void CaveFormations(StageDecor decor, Transform root, System.Random rng)
        {
            Material flowstone = CaveRockMaterial(decor, "YashikiCaveFlowstone", new Color(0.84f, 0.76f, 0.62f), new Color(0.86f, 0.78f, 0.64f), 1.2f, 0.6f, 0.65f);
            Material pool = StageDecor.WaterMaterial("YashikiCavePool", new Color(0.36f, 0.44f, 0.4f), new Color(0.1f, 0.14f, 0.12f), false,
                YashikiStage.CaveFloorY, false, new Color(0.08f, 0.07f, 0.06f), new Color(0.35f, 0.24f, 0.14f), decor.Folder);
            var stone = new ForestMeshes(1);
            var water = new ForestMeshes(1);
            float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            float[] lanterns = CaveLanternXs;
            bool NearLantern(float x, float gap)
            {
                foreach (float l in lanterns)
                {
                    if (Mathf.Abs(x - l) < gap)
                    {
                        return true;
                    }
                }
                return false;
            }
            bool InPond(float x, float margin) => x > YashikiStage.PondMinX - margin && x < YashikiStage.PondMaxX + margin;

            // 天井のつらら石とストロー（奥の天井の平らな所）。真下に石筍、届けば石柱。
            for (float x = -Edge + 2.5f; x < Edge - 2.5f; x += R(0.6f, 1.6f))
            {
                if (InPond(x, 0.3f))
                {
                    continue;
                }
                var ring = new CaveRing(x);
                float zMax = ring.Zb - ring.RT - 0.1f;
                if (zMax < 2.05f)
                {
                    continue;
                }
                float z = R(1.9f, zMax);
                float ceiling = CaveCeilingY(x, z);
                float floor = CaveFloorY(x, z);
                float h = ceiling - floor;
                if (h < 2f)
                {
                    continue;
                }
                if (h < 3.2f && rng.NextDouble() < 0.2 && !NearLantern(x, 1f))
                {
                    Column(stone, new Vector3(x, floor, z), ceiling, R(0.22f, 0.38f), rng);
                    continue;
                }
                float length = Mathf.Min(R(0.25f, 1.3f), h * 0.35f);
                Stalactite(stone, new Vector3(x, ceiling, z), length, R(0.05f, 0.13f), rng);
                int straws = rng.Next(0, 5);
                for (int k = 0; k < straws; k++)
                {
                    float sx = x + R(-0.35f, 0.35f);
                    float sz = Mathf.Clamp(z + R(-0.3f, 0.3f), 1.9f, zMax);
                    Straw(stone, new Vector3(sx, CaveCeilingY(sx, sz), sz), R(0.08f, 0.35f), R(0.011f, 0.018f));
                }
                if (rng.NextDouble() < 0.55 && !NearLantern(x, 0.8f))
                {
                    Stalagmite(stone, new Vector3(x + R(-0.05f, 0.05f), floor, z), Mathf.Min(R(0.2f, 1.2f), h * 0.3f), R(0.1f, 0.26f), rng);
                }
            }
            // 手前の断面の縁の短いつらら石（天井の高い所）。
            for (float x = -Edge + 1.5f; x < Edge - 1.5f; x += R(0.5f, 1.4f))
            {
                if (InPond(x, 0.3f))
                {
                    continue;
                }
                float z = R(Front + 0.25f, Front + 0.8f);
                float ceiling = CaveCeilingY(x, z);
                if (ceiling - CaveFloorY(x, z) < 3f)
                {
                    continue;
                }
                Stalactite(stone, new Vector3(x, ceiling, z), R(0.12f, 0.42f), R(0.04f, 0.08f), rng);
            }
            // 幕（傾いた天井から垂れる波打つ薄い板）。奥の角の手前の天井から。
            foreach (float x in new[] { -43.5f, -6f, 17.5f, 25f, 40.5f })
            {
                if (InPond(x, 1f))
                {
                    continue;
                }
                var ring = new CaveRing(x);
                float z = ring.Zb - ring.RT - 0.15f;
                if (z < 2f)
                {
                    continue;
                }
                Drapery(stone, x - R(0.6f, 1.1f), x + R(0.6f, 1.1f), z, R(0.5f, 1.1f), rng);
            }
            // 畦石池（段の下流の縁の堤と、手前の堤。中にたまり水）。遊ぶ通路より奥だけ。
            YashikiStage.Span[] floors = YashikiStage.FloorSpans;
            for (int i = 0; i < floors.Length; i++)
            {
                YashikiStage.Span step = floors[i];
                if (!step.Step)
                {
                    continue;
                }
                bool leftLow = i > 0 && Adjacent(floors[i - 1], step) && floors[i - 1].Y < step.Y;
                bool rightLow = i + 1 < floors.Length && Adjacent(step, floors[i + 1]) && floors[i + 1].Y < step.Y;
                if (!leftLow && !rightLow)
                {
                    continue;
                }
                float x0 = step.X0 + 0.05f;
                float x1 = step.X1 - 0.05f;
                float zFront = CaveLaneBack + 0.15f;
                var ringA = new CaveRing(x0);
                var ringB = new CaveRing(x1);
                float zBack = Mathf.Min(ringA.Zb - ringA.RB, ringB.Zb - ringB.RB) - 0.1f;
                if (zBack < zFront + 0.4f)
                {
                    continue;
                }
                float y = step.Y - 0.01f;
                var path = new List<Vector3>();
                if (leftLow)
                {
                    path.Add(new Vector3(x0, y, zBack));
                }
                path.Add(new Vector3(x0, y, zFront));
                path.Add(new Vector3(x1, y, zFront));
                if (rightLow)
                {
                    path.Add(new Vector3(x1, y, zBack));
                }
                RimLine(stone, path, 0.06f);
                water.Card(0, new Vector3((x0 + x1) * 0.5f, step.Y + 0.02f, (zFront + zBack) * 0.5f), new Vector3((x1 - x0) * 0.5f, 0f, 0f),
                    new Vector3(0f, 0f, (zBack - zFront) * 0.5f), Vector3.up, Vector2.zero, Vector2.one, Color.white);
            }
            // 広間の床の小さな丸い畦石池。
            int gours = 0;
            for (int attempt = 0; attempt < 60 && gours < 12; attempt++)
            {
                float x = R(-Edge + 3f, Edge - 3f);
                YashikiStage.Span span = SpanAt(floors, x);
                if (span.Step || InPond(x, 1f) || NearLantern(x, 1.2f) || x < span.X0 + 1f || x > span.X1 - 1f)
                {
                    continue;
                }
                var ring = new CaveRing(x);
                float zMax = ring.Zb - ring.RB - 0.5f;
                if (zMax < 2.4f)
                {
                    continue;
                }
                float z = R(2.1f, zMax);
                float rx = R(0.3f, 0.7f);
                float rz = Mathf.Min(R(0.2f, 0.4f), (zMax - 1.9f) * 0.5f);
                float y = CaveFloorY(x, z);
                var loop = new List<Vector3>();
                for (int k = 0; k <= 16; k++)
                {
                    float a = k * Mathf.PI * 2f / 16f;
                    float wobble = 1f + 0.12f * Mathf.Sin(a * 3f + x);
                    loop.Add(new Vector3(x + Mathf.Cos(a) * rx * wobble, y + 0.01f, z + Mathf.Sin(a) * rz * wobble));
                }
                RimLine(stone, loop, 0.045f);
                Patch(water, 0, 16, 1, (u, v) =>
                {
                    float a = u * Mathf.PI * 2f;
                    float wobble = 1f + 0.12f * Mathf.Sin(a * 3f + x);
                    return new Vector3(x + Mathf.Cos(a) * rx * wobble * v, y + 0.035f, z + Mathf.Sin(a) * rz * wobble * v);
                }, Vector3.up);
                gours++;
            }
            NoShadow(stone.Place(Stage, "YashikiCaveFormations", root, flowstone));
            NoShadow(water.Place(Stage, "YashikiCavePools", root, pool));
        }

        private static YashikiStage.Span SpanAt(YashikiStage.Span[] spans, float x)
        {
            foreach (YashikiStage.Span span in spans)
            {
                if (x >= span.X0 && x <= span.X1)
                {
                    return span;
                }
            }
            return spans[0];
        }

        // つらら石（根は天井の岩の中。先へ細く、少しこぶがある）。
        private static void Stalactite(ForestMeshes mesh, Vector3 root, float length, float radius, System.Random rng)
        {
            var path = new List<Vector3>();
            var radii = new List<float>();
            float lean = ((float)rng.NextDouble() - 0.5f) * 0.04f;
            const int Rings = 7;
            for (int i = 0; i <= Rings; i++)
            {
                float t = i / (float)Rings;
                path.Add(root + new Vector3(lean * t, 0.12f - (length + 0.12f) * t, 0f));
                radii.Add(Mathf.Max(0.006f, radius * (1.25f - t) * (1f + 0.12f * Mathf.Sin(t * 13f + root.x * 7f))));
            }
            float seed = root.x * 3.1f + root.z;
            mesh.Tube(0, path, radii, 7, true, (i, k) => (TerrainSculpt.Noise(i * 0.9f + seed, k * 1.3f, 311) - 0.5f) * 0.35f);
        }

        // ストロー（細い筒のつらら石）。
        private static void Straw(ForestMeshes mesh, Vector3 root, float length, float radius)
        {
            mesh.Tube(0, new List<Vector3> { root + Vector3.up * 0.05f, root - Vector3.up * (length * 0.6f), root - Vector3.up * length },
                new List<float> { radius * 1.4f, radius, radius * 0.9f }, 5, true);
        }

        // 石筍（下が太く、上は丸い）。
        private static void Stalagmite(ForestMeshes mesh, Vector3 foot, float height, float radius, System.Random rng)
        {
            var path = new List<Vector3>();
            var radii = new List<float>();
            const int Rings = 6;
            for (int i = 0; i <= Rings; i++)
            {
                float t = i / (float)Rings;
                path.Add(foot + new Vector3(0f, -0.1f + (height + 0.1f) * t, 0f));
                radii.Add(radius * (1.35f - 0.95f * Mathf.Pow(t, 1.4f)) * (1f + 0.1f * Mathf.Sin(t * 11f + foot.x * 5f)));
            }
            path.Add(foot + new Vector3(0f, height + radius * 0.3f, 0f));
            radii.Add(radius * 0.12f);
            float seed = foot.x * 2.3f + foot.z * 1.7f + (float)rng.NextDouble();
            mesh.Tube(0, path, radii, 8, true, (i, k) => (TerrainSculpt.Noise(i * 0.8f + seed, k * 1.1f, 313) - 0.5f) * 0.3f);
        }

        // 石柱（つらら石と石筍がつながった柱。上下が裾広がりで、途中にこぶ）。
        private static void Column(ForestMeshes mesh, Vector3 foot, float ceiling, float radius, System.Random rng)
        {
            float[] profile = { 1.7f, 1.2f, 0.85f, 0.7f, 0.62f, 0.7f, 0.85f, 1.25f, 1.75f };
            var path = new List<Vector3>();
            var radii = new List<float>();
            float bottom = foot.y - 0.12f;
            float top = ceiling + 0.12f;
            for (int i = 0; i < profile.Length; i++)
            {
                float t = i / (float)(profile.Length - 1);
                path.Add(new Vector3(foot.x, Mathf.Lerp(bottom, top, t), foot.z));
                radii.Add(radius * profile[i] * (1f + 0.08f * Mathf.Sin(t * 17f + foot.x)));
            }
            float seed = foot.x + (float)rng.NextDouble();
            mesh.Tube(0, path, radii, 10, false, (i, k) => (TerrainSculpt.Noise(i * 0.7f + seed, k * 0.9f, 317) - 0.5f) * 0.3f);
        }

        // 幕（カーテン）: 波打つ薄い板（上は天井の岩の中）と、下の縁の丸い縁取り。
        private static void Drapery(ForestMeshes mesh, float x0, float x1, float z, float drop, System.Random rng)
        {
            float phase = (float)rng.NextDouble() * 6f;
            float Fold(float x) => 0.09f * Mathf.Sin(x * 11f + phase) + 0.04f * Mathf.Sin(x * 23f + phase * 2f);
            float Bottom(float x)
            {
                float u = Mathf.InverseLerp(x0, x1, x);
                return CaveCeilingY(x, z) - drop * (0.35f + 0.65f * SinPow(u, 0.7f)) * (0.85f + 0.15f * Mathf.Sin(x * 17f + phase));
            }
            int nu = Mathf.Max(8, Mathf.CeilToInt((x1 - x0) / 0.05f));
            Patch(mesh, 0, nu, 4, (u, v) =>
            {
                float x = Mathf.Lerp(x0, x1, u);
                float top = CaveCeilingY(x, z) + 0.15f;
                return new Vector3(x, Mathf.Lerp(top, Bottom(x), v), z + Fold(x));
            }, Vector3.back);
            var lip = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i <= nu; i++)
            {
                float x = Mathf.Lerp(x0, x1, i / (float)nu);
                lip.Add(new Vector3(x, Bottom(x), z + Fold(x)));
                radii.Add(0.022f);
            }
            mesh.Tube(0, lip, radii, 5, true);
        }

        // 畦石池の堤（丸い縁取りの線）。
        private static void RimLine(ForestMeshes mesh, IList<Vector3> path, float radius)
        {
            var points = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i + 1 < path.Count; i++)
            {
                float length = Vector3.Distance(path[i], path[i + 1]);
                int n = Mathf.Max(1, Mathf.CeilToInt(length / 0.08f));
                for (int k = 0; k < n; k++)
                {
                    Vector3 p = Vector3.Lerp(path[i], path[i + 1], k / (float)n);
                    points.Add(p);
                    radii.Add(radius * (0.85f + 0.3f * TerrainSculpt.Noise(p.x * 6f, p.z * 6f, 319)));
                }
            }
            points.Add(path[path.Count - 1]);
            radii.Add(radius);
            mesh.Tube(0, points, radii, 6, true);
        }

        // ---- 行灯 ----

        /// <summary>洞窟の行灯の x（遊ぶ通路の奥の床。崖の口・池の岩屋・カーテン・百枚皿を避ける）。</summary>
        private static readonly float[] CaveLanternXs = { -44f, -35.7f, -14.3f, -7f, 5.5f, 14f, 21f, 27.5f, 37f, 44f };

        // 行灯（木の枠に和紙。中の明かりで点の光）。
        private static void CaveLanterns(StageDecor decor, Transform root)
        {
            Material frame = Wood(decor, "CaveAndonFrame", new Color(0.18f, 0.11f, 0.07f), 0.4f);
            Material paper = decor.Unlit("CaveAndonPaper", new Color(1.5f, 0.92f, 0.52f));
            var b = new TerrainSculpt.BoxBatch(2);
            foreach (float x in CaveLanternXs)
            {
                var ring = new CaveRing(x);
                float z = Mathf.Min(2.3f, ring.Zb - ring.RB - 0.3f);
                float y = CaveFloorY(x, z);
                // 脚・下の台・和紙の箱・上の枠・提げ手。
                foreach ((float dx, float dz) in new[] { (-0.19f, -0.19f), (0.19f, -0.19f), (-0.19f, 0.19f), (0.19f, 0.19f) })
                {
                    b.Add(new Vector3(x + dx, y + 0.38f, z + dz), new Vector3(0.035f, 0.82f, 0.035f), 0);
                }
                b.Add(new Vector3(x, y + 0.14f, z), new Vector3(0.42f, 0.03f, 0.42f), 0);
                b.Add(new Vector3(x, y + 0.48f, z), new Vector3(0.34f, 0.56f, 0.34f), 1);
                b.Add(new Vector3(x, y + 0.77f, z), new Vector3(0.42f, 0.03f, 0.42f), 0);
                b.Add(new Vector3(x, y + 0.46f, z - 0.172f), new Vector3(0.02f, 0.56f, 0.006f), 0);
                b.Add(new Vector3(x, y + 0.92f, z), new Vector3(0.03f, 0.3f, 0.03f), 0);
                b.Add(new Vector3(x, y + 1.06f, z), new Vector3(0.3f, 0.03f, 0.03f), 0);
                var light = new GameObject("CaveAndonLight").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.position = new Vector3(x, y + 0.55f, z - 0.3f);
                light.type = LightType.Point;
                light.color = new Color(1f, 0.62f, 0.32f);
                light.range = 6f;
                light.intensity = 3f;
                light.shadows = LightShadows.None;
            }
            NoShadow(b.Place(decor, Stage, "CaveAndon", new[] { frame, paper }));
        }
    }
}
