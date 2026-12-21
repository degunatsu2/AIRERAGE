using System.Collections.Generic;
using Airerage.Core.Match;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// ランク戦（O-3。docs/23_quality_up_plan.md 6.25）の段位の紋章を数式で描く（画像のファイルは使わない。CardPatterns と同じ）。
    /// 六角の金属の台に、このゲームの目印の菱形（アンカー・ロゴと同じ形）をはめた形。段位が上がるほど羽が増え（SILVER 1 組 … MASTER 4 組と
    /// 冠）、下の菱形の数が段（III は 1 つ、I は 3 つ）。手本: Apex・Overwatch・ロケットリーグのランクの印（形の土台は同じで、羽と飾りと色で
    /// 段位を見分ける。小さくても色だけに頼らず、羽と菱形の数でも分かる）。
    /// </summary>
    public static class RankEmblems
    {
        /// <summary>絵の大きさ（ピクセル。1 度描いたら使い回す）。</summary>
        public const int Size = 192;

        private const float CenterY = 0.08f;
        private const float HexRadius = 0.47f;

        private static readonly Color[] Mains =
        {
            new Color(0.80f, 0.50f, 0.30f), new Color(0.70f, 0.77f, 0.86f), new Color(0.98f, 0.76f, 0.24f),
            new Color(0.30f, 0.85f, 0.78f), new Color(0.42f, 0.62f, 1.00f), new Color(0.84f, 0.42f, 1.00f),
        };

        private static readonly Color[] Lights =
        {
            new Color(1f, 0.78f, 0.58f), new Color(0.97f, 0.99f, 1f), new Color(1f, 0.95f, 0.68f),
            new Color(0.82f, 1f, 0.97f), new Color(0.87f, 0.94f, 1f), new Color(1f, 0.85f, 1f),
        };

        private static readonly Color[] Darks =
        {
            new Color(0.36f, 0.18f, 0.10f), new Color(0.28f, 0.33f, 0.42f), new Color(0.50f, 0.29f, 0.05f),
            new Color(0.06f, 0.33f, 0.37f), new Color(0.14f, 0.17f, 0.52f), new Color(0.32f, 0.07f, 0.47f),
        };

        // 段位ごとの羽の組の数と、羽 1 枚ずつの先の位置（上の長い羽から）。
        private static readonly int[] Wings = { 0, 1, 2, 3, 3, 4 };
        private static readonly float[] WingLengths = { 0.90f, 0.80f, 0.68f, 0.55f };
        private static readonly float[] WingRises = { 0.36f, 0.22f, 0.09f, -0.03f };

        private static readonly string[] NamesEn = { "BRONZE", "SILVER", "GOLD", "PLATINUM", "DIAMOND", "MASTER" };
        private static readonly string[] NamesJa = { "ブロンズ", "シルバー", "ゴールド", "プラチナ", "ダイヤモンド", "マスター" };
        private static readonly string[] Divisions = { string.Empty, " I", " II", " III" };

        private static readonly Dictionary<int, Texture2D> Cache = new Dictionary<int, Texture2D>();

        /// <summary>段位の色（文字・縁・ゲージ）。</summary>
        public static Color ColorOf(RankTier tier)
        {
            return Mains[(int)tier];
        }

        /// <summary>段位と段の名前（「GOLD II」／「ゴールド II」。MASTER は段なし）。</summary>
        public static string NameOf(RankStep step, bool japanese = false)
        {
            return (japanese ? NamesJa : NamesEn)[(int)step.Tier] + Divisions[Mathf.Clamp(step.Division, 0, 3)];
        }

        /// <summary>段位だけの名前。</summary>
        public static string NameOf(RankTier tier, bool japanese = false)
        {
            return (japanese ? NamesJa : NamesEn)[(int)tier];
        }

        /// <summary>紋章の絵（正方形・背景は透明）。段位の一覧（段を区別しない）には Division 0 を渡す（下の菱形なし）。</summary>
        public static Texture2D Texture(RankStep step)
        {
            int key = (int)step.Tier * 4 + Mathf.Clamp(step.Division, 0, 3);
            if (Cache.TryGetValue(key, out Texture2D texture) && texture != null)
            {
                return texture;
            }
            // 縮めて使うので、小さい版（ミップマップ）も作る。
            texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = $"RankEmblem_{step.Tier}_{step.Division}",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
            };
            texture.SetPixels(Paint(step));
            texture.Apply(true, true);
            Cache[key] = texture;
            return texture;
        }

        /// <summary>紋章の色を塗る（左下から右へ、下から上へ。Size × Size）。</summary>
        public static Color[] Paint(RankStep step)
        {
            var pixels = new Color[Size * Size];
            for (int row = 0; row < Size; row++)
            {
                float y = (row + 0.5f) / Size * 2f - 1f;
                for (int column = 0; column < Size; column++)
                {
                    float x = (column + 0.5f) / Size * 2f - 1f;
                    pixels[row * Size + column] = At(step, x, y);
                }
            }
            return pixels;
        }

        // 点 (x, y)（-1〜1。上が +）の色。奥から: 光、羽、冠、六角の台、真ん中の菱形、段の菱形。
        private static Color At(RankStep step, float x, float y)
        {
            int tier = (int)step.Tier;
            Color main = Mains[tier];
            Color light = Lights[tier];
            Color dark = Darks[tier];
            float ax = Mathf.Abs(x);
            float up = y - CenterY;
            var result = new Color(main.r, main.g, main.b, 0f);
            if (step.Tier >= RankTier.Diamond)
            {
                float glow = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + up * up) / 0.98f);
                result.a = glow * glow * (step.Tier == RankTier.Master ? 0.6f : 0.45f);
            }
            for (int i = Wings[tier] - 1; i >= 0; i--)
            {
                float rootY = CenterY + 0.24f - i * 0.17f;
                float tipX = WingLengths[i];
                float tipY = rootY + WingRises[i];
                float feather = Polygon(ax, y, 0.30f, rootY + 0.075f, tipX - 0.10f, tipY + 0.02f, tipX, tipY + 0.06f, tipX - 0.07f, tipY - 0.10f,
                    0.30f, rootY - 0.10f);
                Over(ref result, feather - 0.028f, dark);
                Over(ref result, feather, Color.Lerp(Scale(main, 0.72f), light, (y - (rootY - 0.1f)) / 0.4f + (ax - 0.3f) * 0.5f));
                Over(ref result, Polygon(ax, y, 0.30f, rootY, tipX - 0.04f, tipY - 0.005f, tipX - 0.045f, tipY - 0.03f, 0.30f, rootY - 0.03f), dark, 0.35f);
            }
            if (step.Tier == RankTier.Master)
            {
                float bottom = CenterY + 0.56f;
                float crown = Polygon(x, y, -0.24f, bottom, -0.30f, bottom + 0.25f, -0.13f, bottom + 0.14f, 0f, bottom + 0.33f, 0.13f, bottom + 0.14f,
                    0.30f, bottom + 0.25f, 0.24f, bottom);
                Over(ref result, crown - 0.028f, new Color(0.42f, 0.22f, 0.02f));
                Over(ref result, crown, Color.Lerp(new Color(0.98f, 0.68f, 0.16f), new Color(1f, 0.97f, 0.72f), (y - bottom) / 0.3f));
            }
            // 六角の台: 縁は左上からの光で、辺ごとに明るさを変える（面取りした金属）。
            float slanted = ax * 0.5f + Mathf.Abs(up) * 0.8660254f;
            float hex = Mathf.Max(ax, slanted);
            bool side = ax > slanted;
            float facing = 0.5f + 0.5f * (-0.45f * Mathf.Sign(x) * (side ? 1f : 0.5f) + 0.89f * (side ? 0f : Mathf.Sign(up) * 0.866f));
            Over(ref result, hex - HexRadius - 0.035f, Scale(dark, 0.7f));
            Over(ref result, hex - HexRadius, Color.Lerp(Scale(dark, 1.2f), light, facing));
            Over(ref result, hex - HexRadius + 0.035f, Color.Lerp(Scale(main, 0.75f), Scale(main, 1.08f), facing));
            Over(ref result, hex - HexRadius + 0.085f, Scale(dark, 0.55f));
            Over(ref result, hex - HexRadius + 0.10f, Color.Lerp(Scale(dark, 0.35f), Scale(dark, 0.9f) + Scale(main, 0.12f), (up + 0.4f) / 0.8f));
            // 真ん中の菱形: 4 つの面。
            float diamond = ax + Mathf.Abs(up) / 1.25f;
            float facet = up > 0f ? (x < 0f ? 1f : 0.72f) : (x < 0f ? 0.5f : 0.22f);
            Over(ref result, (diamond - 0.262f) * 0.78f, Scale(dark, 0.5f));
            Over(ref result, (diamond - 0.235f) * 0.78f, Color.Lerp(Scale(main, 0.62f), light, facet));
            Over(ref result, (diamond - 0.115f) * 0.78f, Color.Lerp(light, Color.white, facet));
            // 段の菱形（III は 1 つ、II は 2 つ、I は 3 つ）。
            int pips = step.Division > 0 ? 4 - step.Division : 0;
            for (int i = 0; i < pips; i++)
            {
                float pip = (Mathf.Abs(x - (i - (pips - 1) * 0.5f) * 0.25f) + Mathf.Abs(y + 0.70f)) * 0.707f;
                Over(ref result, pip - 0.108f, Scale(dark, 0.6f));
                Over(ref result, pip - 0.08f, Color.Lerp(main, light, (y + 0.80f) / 0.2f));
            }
            return result;
        }

        private static Color Scale(Color color, float amount)
        {
            return new Color(color.r * amount, color.g * amount, color.b * amount, 1f);
        }

        // 形（distance が負なら中）を上に重ねる。ふちは 1 ピクセルの幅でなめらかに。
        private static void Over(ref Color under, float distance, Color color, float alpha = 1f)
        {
            float cover = Mathf.Clamp01(0.5f - distance * Size * 0.5f) * alpha;
            if (cover <= 0f)
            {
                return;
            }
            float left = under.a * (1f - cover);
            float total = cover + left;
            under.r = Mathf.Clamp01((color.r * cover + under.r * left) / total);
            under.g = Mathf.Clamp01((color.g * cover + under.g * left) / total);
            under.b = Mathf.Clamp01((color.b * cover + under.b * left) / total);
            under.a = total;
        }

        // 点から多角形（x, y の並び）までの距離（中は負）。
        private static float Polygon(float px, float py, params float[] points)
        {
            int count = points.Length / 2;
            float nearest = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                float ax = points[i * 2];
                float ay = points[i * 2 + 1];
                float bx = points[j * 2];
                float by = points[j * 2 + 1];
                float ex = bx - ax;
                float ey = by - ay;
                float t = Mathf.Clamp01(((px - ax) * ex + (py - ay) * ey) / (ex * ex + ey * ey));
                float dx = px - ax - ex * t;
                float dy = py - ay - ey * t;
                nearest = Mathf.Min(nearest, dx * dx + dy * dy);
                if ((ay > py) != (by > py) && px < ex * (py - ay) / ey + ax)
                {
                    inside = !inside;
                }
            }
            return (inside ? -1f : 1f) * Mathf.Sqrt(nearest);
        }
    }
}
