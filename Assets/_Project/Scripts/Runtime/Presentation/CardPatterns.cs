using System;
using System.Collections.Generic;
using Airerage.Runtime.Profile;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// プレイヤーの札の模様（L-2。docs/23 6.27）を数式で描く。画像のファイルは使わない（ほかの札の絵と同じ。PlayerStatusPlate・
    /// CharacterLogoPainter）。模様は 1 単位ごとにくり返す形で、くり返しの絵（Tile。4 単位四方・128 ピクセル）をつなぎ目なく並べられる。
    /// - Coverage: 模様の濃さ（0〜1）。u, v は単位の座標、aa は 1 ピクセルの幅（単位）。境目はなめらか。
    /// - 試合の札（PlayerStatusPlate）は、札の形で切り抜いた絵を自分で焼く（同じ Coverage を使う）。
    /// 手本: Apex のバナー・Valorant のプレイヤーカード（名前の後ろの絵）、Fall Guys の名前の札（模様の札）。文字が読めるように、札の上では
    /// 模様の色を薄く重ねる。
    /// </summary>
    public static class CardPatterns
    {
        /// <summary>くり返しの絵の大きさ（ピクセル）。</summary>
        public const int TileSize = 128;

        /// <summary>くり返しの絵 1 枚の単位の数（縦と横）。</summary>
        public const float UnitsPerTile = 4f;

        private const float Tau = 6.2831853f;

        private static readonly Dictionary<CardPatternShape, Texture2D> Tiles = new Dictionary<CardPatternShape, Texture2D>();

        /// <summary>0xRRGGBB の色。</summary>
        public static Color ToColor(int rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
        }

        /// <summary>
        /// 模様 shape の点 (u, v)（単位）での濃さ（0〜1）。どの形も u・v の 4 単位ごとにくり返す（くり返しの絵がつなぎ目なく並ぶ）。
        /// </summary>
        public static float Coverage(CardPatternShape shape, float u, float v, float aa)
        {
            aa = Mathf.Max(aa, 1e-4f);
            switch (shape)
            {
                case CardPatternShape.Stripes:
                {
                    // 45° の斜線（線の間は 0.354 単位）。
                    float d = (Frac((u + v) * 2f) - 0.5f) * 0.3536f;
                    return Band(d, 0.06f, aa);
                }
                case CardPatternShape.Chevrons:
                {
                    // 山形（縦に 0.5 単位ごと）。
                    float w = v * 2f + Mathf.Abs(Frac(u) - 0.5f) * 2f;
                    float d = (Frac(w) - 0.5f) * 0.5f * 0.707f;
                    return Band(d, 0.055f, aa);
                }
                case CardPatternShape.Dots:
                {
                    // 網点（0.25 単位の点。縦に大きさが波打つ）。
                    float cu = (Frac(u * 4f) - 0.5f) * 0.25f;
                    float cv = (Frac(v * 4f) - 0.5f) * 0.25f;
                    float radius = 0.035f + 0.045f * (0.5f + 0.5f * Mathf.Sin(Tau * v * 0.5f));
                    return Band(Mathf.Sqrt(cu * cu + cv * cv), radius, aa, true);
                }
                case CardPatternShape.Grid:
                {
                    float du = Mathf.Min(Frac(u * 2f), 1f - Frac(u * 2f)) * 0.5f;
                    float dv = Mathf.Min(Frac(v * 2f), 1f - Frac(v * 2f)) * 0.5f;
                    return Band(Mathf.Min(du, dv), 0.018f, aa);
                }
                case CardPatternShape.Hex:
                    return HexEdges(u, v, aa);
                case CardPatternShape.Waves:
                {
                    float w = v * 2f + 0.16f * Mathf.Sin(Tau * u);
                    float d = (Frac(w) - 0.5f) * 0.5f * 0.85f;
                    return Band(d, 0.05f, aa);
                }
                case CardPatternShape.Zigzag:
                {
                    float tri = Mathf.Abs(Frac(u * 2f) - 0.5f);
                    float w = v * 2f + tri * 1.2f;
                    float d = (Frac(w) - 0.5f) * 0.5f * 0.64f;
                    return Band(d, 0.045f, aa);
                }
                case CardPatternShape.Checker:
                {
                    float a = SoftSquare(u * 2f, aa * 2f);
                    float b = SoftSquare(v * 2f, aa * 2f);
                    return 0.5f + 0.5f * a * b;
                }
                case CardPatternShape.Circuit:
                    return Circuit(u, v, aa);
                case CardPatternShape.Stars:
                    return Stars(u, v, aa);
                case CardPatternShape.Rays:
                {
                    // 光芒（2 単位ごとの中心から 16 本）。中心の近くは薄く。
                    float cu = (Frac(u * 0.5f) - 0.5f) * 2f;
                    float cv = (Frac(v * 0.5f) - 0.5f) * 2f;
                    float r = Mathf.Sqrt(cu * cu + cv * cv);
                    float angle = Mathf.Atan2(cv, cu) / Tau * 16f;
                    float d = (Frac(angle) - 0.5f) / 16f * Tau * Mathf.Max(r, 0.05f);
                    float width = 0.05f + 0.12f * r;
                    return Band(d, width, aa) * Mathf.Clamp01(r * 3f);
                }
                case CardPatternShape.Coins:
                {
                    // 金貨（0.5 単位ごと。段ごとに半分ずらす）。輪と真ん中の点。
                    float row = Mathf.Floor(v * 2f);
                    float shifted = u * 2f + (Mathf.Abs(row % 2f) > 0.5f ? 0.5f : 0f);
                    float cu = (Frac(shifted) - 0.5f) * 0.5f;
                    float cv = (Frac(v * 2f) - 0.5f) * 0.5f;
                    float dist = Mathf.Sqrt(cu * cu + cv * cv);
                    return Mathf.Max(Band(dist - 0.15f, 0.028f, aa), Band(dist, 0.05f, aa, true));
                }
                case CardPatternShape.Seigaiha:
                    return Seigaiha(u, v, aa);
                case CardPatternShape.Sakura:
                    return Sakura(u, v, aa);
                case CardPatternShape.Plaid:
                {
                    // タータン（1 単位ごとに太い帯と細い線。縦と横が重なる所は濃い）。
                    float bu = Mathf.Max(Band(Frac(u) - 0.2f, 0.13f, aa), Band(Frac(u) - 0.68f, 0.025f, aa));
                    float bv = Mathf.Max(Band(Frac(v) - 0.2f, 0.13f, aa), Band(Frac(v) - 0.68f, 0.025f, aa));
                    return 0.55f * (bu + bv) - 0.1f * bu * bv;
                }
                case CardPatternShape.Triangles:
                {
                    // 三角（0.5 単位の段。上向きの三角を、段ごとに半分ずらして並べる）。
                    float row = Mathf.Floor(v * 2f);
                    float fx = Frac(u * 2f + (Mathf.Abs(row % 2f) > 0.5f ? 0.5f : 0f));
                    float fy = Frac(v * 2f);
                    float slope = (1f - 2f * Mathf.Abs(fx - 0.5f) - fy) / 2.236f;
                    float inside = Mathf.Min(slope, fy) * 0.5f;
                    return Mathf.Clamp01((inside - 0.03f) / aa + 0.5f);
                }
                default:
                    return 0f;
            }
        }

        /// <summary>模様 shape のくり返しの絵（白に濃さを透明度で。くり返しの設定。作った物を使い回す）。無地は null。</summary>
        public static Texture2D Tile(CardPatternShape shape)
        {
            if (shape == CardPatternShape.Plain)
            {
                return null;
            }
            if (Tiles.TryGetValue(shape, out Texture2D tile) && tile != null)
            {
                return tile;
            }
            tile = new Texture2D(TileSize, TileSize, TextureFormat.RGBA32, true)
            {
                name = $"CardPattern_{shape}",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[TileSize * TileSize];
            float unit = TileSize / UnitsPerTile;
            float aa = 1f / unit;
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    float c = Coverage(shape, (x + 0.5f) / unit, (y + 0.5f) / unit, aa);
                    pixels[y * TileSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(c) * 255f));
                }
            }
            tile.SetPixels32(pixels);
            tile.Apply(true, true);
            Tiles[shape] = tile;
            return tile;
        }

        /// <summary>
        /// OnGUI で、四角 rect に模様 pattern を並べて描く（模様の色、透明度 alpha。1 単位を unitPixels ピクセルに）。無地は描かない。
        /// GUI.matrix の斜めの変形の中でも使える。
        /// </summary>
        public static void DrawTiled(Rect rect, PatternDef pattern, float alpha, float unitPixels)
        {
            if (pattern == null)
            {
                return;
            }
            DrawTiled(rect, pattern.Shape, ToColor(pattern.Ink, alpha), unitPixels);
        }

        /// <summary>模様 shape を色 color で、rect に敷き詰めて描く（OnGUI。無地・透明は何もしない）。</summary>
        public static void DrawTiled(Rect rect, CardPatternShape shape, Color color, float unitPixels)
        {
            if (shape == CardPatternShape.Plain || color.a <= 0f || unitPixels <= 0f)
            {
                return;
            }
            Texture2D tile = Tile(shape);
            Color previous = GUI.color;
            GUI.color = HudFade.Apply(color);
            float tilePixels = unitPixels * UnitsPerTile;
            GUI.DrawTextureWithTexCoords(rect, tile, new Rect(0f, 0f, rect.width / tilePixels, rect.height / tilePixels));
            GUI.color = previous;
        }

        // ---------------------------------------------------------------- 形

        private static float Frac(float x)
        {
            return x - Mathf.Floor(x);
        }

        // 中心からの距離 d が halfWidth より内なら 1（境目は aa の幅でなめらか）。inside は円などの塗り（d が 0 以上の距離）。
        private static float Band(float d, float halfWidth, float aa, bool inside = false)
        {
            float distance = inside ? d : Mathf.Abs(d);
            return Mathf.Clamp01((halfWidth - distance) / aa + 0.5f);
        }

        // 青海波: 半径 0.5 の扇を 1 単位ごと・0.25 単位の段で半分ずらして重ね（下の段が手前）、4 重の輪の線を描く。
        private static float Seigaiha(float u, float v, float aa)
        {
            const float radius = 0.5f;
            const float rowStep = 0.25f;
            int top = Mathf.FloorToInt(v / rowStep);
            int bottom = Mathf.FloorToInt((v - radius) / rowStep);
            for (int row = bottom; row <= top; row++)
            {
                float cy = row * rowStep;
                float offset = (row & 1) != 0 ? 0.5f : 0f;
                float cx = Mathf.Floor(u - offset + 0.5f) + offset;
                float du = u - cx;
                float dv = v - cy;
                float dist = Mathf.Sqrt(du * du + dv * dv);
                if (dist < radius)
                {
                    // 扇の外の縁も線にして、重なりの境目を見せる。
                    float ring = (Frac(dist * 8f) - 0.5f) / 8f;
                    return Mathf.Max(Band(ring, 0.018f, aa), Band(dist - radius, 0.02f, aa));
                }
            }
            return 0f;
        }

        // 桜: 1 単位ごとと、その真ん中に 5 枚の花びらの花。花びらの先にくぼみ、真ん中に小さな穴。2 単位ごとに向きを変える。
        private static float Sakura(float u, float v, float aa)
        {
            float best = 0f;
            for (int k = 0; k < 2; k++)
            {
                float su = u + k * 0.5f;
                float sv = v + k * 0.5f;
                float cu = Frac(su) - 0.5f;
                float cv = Frac(sv) - 0.5f;
                float turn = (Mathf.Abs(Mathf.Floor(su) + Mathf.Floor(sv)) % 2f) * 0.6f + k * 0.3f;
                float r = Mathf.Sqrt(cu * cu + cv * cv);
                float angle = Mathf.Atan2(cv, cu) + turn;
                float lobe = Mathf.Abs(Mathf.Cos(angle * 2.5f));
                float edge = (k == 0 ? 0.2f : 0.12f) * (0.45f + 0.55f * lobe) * (1f - 0.22f * Mathf.Pow(lobe, 24f));
                float petal = Band(r, edge, aa, true);
                float hole = Band(r, k == 0 ? 0.028f : 0.018f, aa, true);
                best = Mathf.Max(best, petal * (1f - hole));
            }
            return best;
        }

        // ±1 の四角い波（境目はなめらか）。x は 1 ごとにくり返し、0〜0.5 が +1。
        private static float SoftSquare(float x, float aa)
        {
            float tri = Mathf.Abs(Frac(x) - 0.5f); // 0（真ん中）〜 0.5（端）
            return Mathf.Clamp((tri - 0.25f) / aa, -1f, 1f);
        }

        // 整数の組の決まった乱れ（0〜1）。くり返しのため、呼ぶ側で 16 で割った余りを渡す。
        private static float Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        private static int Wrap(int value, int period)
        {
            int m = value % period;
            return m < 0 ? m + period : m;
        }

        // 六角形の網（0.25 単位の格子と、半分ずらした格子の点のボロノイの境）。
        private static float HexEdges(float u, float v, float aa)
        {
            const float sx = 0.25f;
            const float sy = 0.5f;
            float best = float.MaxValue;
            float second = float.MaxValue;
            int ci = Mathf.FloorToInt(u / sx);
            int cj = Mathf.FloorToInt(v / sy);
            for (int j = cj - 1; j <= cj + 1; j++)
            {
                for (int i = ci - 1; i <= ci + 1; i++)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        float px = i * sx + (k == 1 ? sx * 0.5f : 0f);
                        float py = j * sy + (k == 1 ? sy * 0.5f : 0f);
                        float dx = u - px;
                        float dy = v - py;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < best)
                        {
                            second = best;
                            best = d;
                        }
                        else if (d < second)
                        {
                            second = d;
                        }
                    }
                }
            }
            return Band((second - best) * 0.5f, 0.012f, aa);
        }

        // 回路（0.25 単位のます。ますごとに横・縦・曲がりの線と、ところどころに丸い端子）。
        private static float Circuit(float u, float v, float aa)
        {
            int i = Mathf.FloorToInt(u * 4f);
            int j = Mathf.FloorToInt(v * 4f);
            float h = Hash(Wrap(i, 16), Wrap(j, 16), 3);
            float pad = Hash(Wrap(i, 16), Wrap(j, 16), 7);
            float cu = (Frac(u * 4f) - 0.5f) * 0.25f;
            float cv = (Frac(v * 4f) - 0.5f) * 0.25f;
            const float line = 0.011f;
            float c;
            if (h < 0.4f)
            {
                c = Band(cv, line, aa);
            }
            else if (h < 0.75f)
            {
                c = Band(cu, line, aa);
            }
            else if (h < 0.9f)
            {
                // 曲がり: 右へ出て下へ。
                float right = cu >= 0f ? Band(cv, line, aa) : 0f;
                float down = cv <= 0f ? Band(cu, line, aa) : 0f;
                c = Mathf.Max(right, down);
            }
            else
            {
                c = 0f;
            }
            if (pad < 0.28f)
            {
                float dist = Mathf.Sqrt(cu * cu + cv * cv);
                c = Mathf.Max(c, Mathf.Max(Band(dist - 0.032f, 0.01f, aa), Band(dist, 0.014f, aa, true)));
            }
            return c;
        }

        // 星空（0.5 単位のますの 6 割に、4 本の光の星。位置と大きさはますごとの決まった乱れ）。
        private static float Stars(float u, float v, float aa)
        {
            int i = Mathf.FloorToInt(u * 2f);
            int j = Mathf.FloorToInt(v * 2f);
            int wi = Wrap(i, 8);
            int wj = Wrap(j, 8);
            if (Hash(wi, wj, 11) > 0.62f)
            {
                return 0f;
            }
            float px = (i + 0.2f + 0.6f * Hash(wi, wj, 13)) * 0.5f;
            float py = (j + 0.2f + 0.6f * Hash(wi, wj, 17)) * 0.5f;
            float size = 0.05f + 0.09f * Hash(wi, wj, 19);
            float dx = Mathf.Abs(u - px);
            float dy = Mathf.Abs(v - py);
            float spikeH = dx < size ? Band(dy, 0.012f * (1f - dx / size), aa) : 0f;
            float spikeV = dy < size ? Band(dx, 0.012f * (1f - dy / size), aa) : 0f;
            float core = Band(Mathf.Sqrt(dx * dx + dy * dy), size * 0.22f, aa, true);
            return Mathf.Max(core, Mathf.Max(spikeH, spikeV));
        }
    }
}
