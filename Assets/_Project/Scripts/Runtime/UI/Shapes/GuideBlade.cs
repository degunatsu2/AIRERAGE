using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>誘導表示の札の印。</summary>
    public enum GuideMark
    {
        Bank,
        Coin,
        Pile,
        Jackpot,
        Fruit,
        Person,
        Poster,
        Star,
    }

    /// <summary>
    /// 画面の外の物（拠点・コイン・ほかの人）と、重要な出来事を指す札の絵（docs/15 6.84。置き場所と文字は EdgeGuideLayer）。墨の刃の左に、色の
    /// 面と印。左と下に色の太い縁。文字は右の墨の面に重ねる。100 枚のコインは虹色。座標は札の真ん中が原点で、上が正。
    /// </summary>
    public static class GuideBlade
    {
        /// <summary>札の大きさ（斜めの分を含む）と、左と下の縁の太さ。</summary>
        public const float Width = 180f;
        public const float Height = 48f;
        public const float Edge = 4.5f;

        /// <summary>左の色の面の幅。</summary>
        public const float Block = 48f;

        private const float Lean = Skin.Lean;
        private const float Cut = 0.24f;
        private const float Blade = Width - Height * Lean;

        /// <summary>高さ y の行の、文字を置ける範囲の真ん中の x と幅。</summary>
        public static float TextCenter(float y) => Block * 0.5f + y * Lean;

        public const float TextWidth = Blade - Block - 14f;

        /// <summary>札の面と印。rainbow なら虹色（time で流れる）。</summary>
        public static void Paint(ShapeBrush b, GuideMark mark, Color color, bool rainbow, float time)
        {
            Color edge = rainbow ? Color.HSVToRGB(Mathf.Repeat(1f - time * 0.8f, 1f), 0.62f, 1f) : color;
            HudSkin.EdgePlate(b, Blade, Height, Skin.Ink, edge, new Vector2(-Edge, -Edge), Cut);
            b.Save();
            Skin.ClipBlade(b, Blade, Height, Lean, Cut);
            float x = -Blade * 0.5f + Block * 0.5f;
            if (rainbow)
            {
                const int stripes = 6;
                for (int i = 0; i < stripes; i++)
                {
                    float w = Block / stripes;
                    b.Slant(x - Block * 0.5f + w * (i + 0.5f), 0f, w + 0.6f, Height, Lean, Color.HSVToRGB(Mathf.Repeat(i / 8f - time * 0.8f, 1f), 0.62f, 1f));
                }
            }
            else
            {
                b.Slant(x, 0f, Block, Height, Lean, color);
            }
            b.Restore();
            if (rainbow)
            {
                Rim(b, time);
            }
            Mark(b, mark, x + 1f, 0f, 29f, color, time);
        }

        // 左と下の縁を虹色に流す。
        private static void Rim(ShapeBrush b, float time)
        {
            const int steps = 12;
            float s = Height * 0.5f * Lean;
            float run = Blade - Height * Cut * 0.9f;
            for (int i = 0; i < steps; i++)
            {
                float w = run / steps;
                b.Slant(-Blade * 0.5f - s - Edge + w * (i + 0.5f), -Height * 0.5f - Edge * 0.5f, w + 0.6f, Edge, Lean, Color.HSVToRGB(Mathf.Repeat(i / 12f - time * 0.8f, 1f), 0.62f, 1f));
            }
            b.Slant(-Blade * 0.5f - Edge * 0.5f - Edge * Lean * 0.5f - Edge * Lean * 0.5f, -Edge * 0.5f, Edge, Height - Edge, Lean, Color.HSVToRGB(Mathf.Repeat(-time * 0.8f - 0.08f, 1f), 0.62f, 1f));
        }

        /// <summary>印（色 color の面の上に描く。面と同じ色の物は墨で描く）。</summary>
        public static void Mark(ShapeBrush b, GuideMark mark, float x, float y, float size, Color color, float time)
        {
            Color ink = Skin.On(color);
            switch (mark)
            {
                case GuideMark.Bank:
                    HudGlyphs.Bank(b, x, y, size, ink);
                    break;
                case GuideMark.Coin:
                    b.Regular(new Vector2(x + 1.5f, y - 1.5f), size * 0.52f, 20, 0f, Skin.Ink);
                    HudGlyphs.Coin(b, x, y, size);
                    break;
                case GuideMark.Pile:
                    b.Regular(new Vector2(x, y), size * 0.62f, 24, 0f, Skin.Ink);
                    HudGlyphs.CoinPile(b, x, y, size * 0.98f);
                    break;
                case GuideMark.Jackpot:
                    b.Regular(new Vector2(x, y), size * 0.6f, 24, 0f, Skin.Ink);
                    HudGlyphs.RainbowCoin(b, x, y, size * 1.04f, time);
                    break;
                case GuideMark.Fruit:
                    HudGlyphs.Fruit(b, x, y, size * 1.08f);
                    break;
                case GuideMark.Person:
                    HudGlyphs.Person(b, x, y, size, ink);
                    break;
                case GuideMark.Poster:
                    b.Save();
                    b.Move(x, y);
                    b.Rotate(5f);
                    HudGlyphs.Poster(b, 0f, 0f, size * 0.86f, size * 1.12f, 1f);
                    b.Restore();
                    break;
                default:
                    HudGlyphs.Star(b, x, y, size, ink);
                    break;
            }
        }

        /// <summary>札を 1 色で覆う（光る瞬間）。</summary>
        public static void Veil(ShapeBrush b, Color color)
        {
            b.Save();
            Skin.ClipBlade(b, Blade, Height, Lean, Cut);
            b.Rect(0f, 0f, Width, Height, color);
            b.Restore();
        }

        /// <summary>札と同じ形の枠が広がって消える（progress は 0〜1）。</summary>
        public static void Ripple(ShapeBrush b, Color color, float progress, float alpha)
        {
            float spread = 5f + 30f * (1f - Mathf.Pow(1f - Mathf.Clamp01(progress), 3f));
            float half = Height * 0.5f + spread;
            float side = Blade * 0.5f + spread;
            float s = half * Lean;
            _frame[0] = new Vector2(-side - s, -half);
            _frame[1] = new Vector2(side - s, -half);
            _frame[2] = new Vector2(side + s, half);
            _frame[3] = new Vector2(-side + s, half);
            b.Polyline(_frame, 4, true, Mathf.Lerp(5f, 1.2f, progress), new Color(color.r, color.g, color.b, (1f - progress) * 0.9f * alpha));
        }

        private static readonly Vector2[] _frame = new Vector2[4];

        /// <summary>方向を指す矢印（真ん中が at、degrees は右が 0 で反時計回り）。後ろに墨の影。</summary>
        public static void Pointer(ShapeBrush b, Vector2 at, float size, float degrees, Color color)
        {
            HudGlyphs.Pointer(b, at + new Vector2(2f, -2.5f), size * 1.06f, degrees, new Color(Skin.Ink.r, Skin.Ink.g, Skin.Ink.b, color.a));
            HudGlyphs.Pointer(b, at, size, degrees, color);
        }
    }
}
