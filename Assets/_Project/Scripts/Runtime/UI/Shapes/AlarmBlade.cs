using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// ステージ全体の危険（吹雪・放流）の予告の帯の絵（docs/15 6.84。出し方は StageZoneView）。墨の帯の上と下に、流れる黄色の斜線。文字の左右に警告の
    /// 三角。座標は帯の真ん中が原点で、上が正。
    /// </summary>
    public static class AlarmBlade
    {
        private static readonly Color Yellow = new Color(1f, 0.82f, 0.1f);
        private static readonly Color Orange = new Color(1f, 0.62f, 0.05f);

        /// <summary>文字の色（blink は明滅の明るい側か）。</summary>
        public static Color Tone(bool blink) => blink ? Yellow : Orange;

        /// <summary>帯。text は文字の幅、time は秒（斜線の流れ）。</summary>
        public static void Paint(ShapeBrush b, float width, float height, float text, float time, bool blink)
        {
            float rail = height * 0.13f;
            b.Rect(0f, 0f, width, height, Skin.Ink);
            Color tone = Tone(blink);
            Rail(b, width, height * 0.5f - rail * 0.5f, rail, time, tone);
            Rail(b, width, -height * 0.5f + rail * 0.5f, rail, -time, tone);
            float side = text * 0.5f + height * 0.62f;
            Sign(b, new Vector2(-side, 0f), height * 0.62f, tone);
            Sign(b, new Vector2(side, 0f), height * 0.62f, tone);
        }

        /// <summary>警告の三角と「!」（size は高さ）。</summary>
        public static void Sign(ShapeBrush b, Vector2 at, float size, Color color)
        {
            float half = size * 0.56f;
            float bottom = at.y - size * 0.5f;
            b.Triangle(new Vector2(at.x - half, bottom), new Vector2(at.x + half, bottom), new Vector2(at.x, at.y + size * 0.5f), color);
            b.Fill(Skin.Ink, new Vector2(at.x - size * 0.035f, bottom + size * 0.3f), new Vector2(at.x + size * 0.035f, bottom + size * 0.3f),
                new Vector2(at.x + size * 0.065f, bottom + size * 0.66f), new Vector2(at.x - size * 0.065f, bottom + size * 0.66f));
            b.Diamond(new Vector2(at.x, bottom + size * 0.17f), size * 0.075f, Skin.Ink);
        }

        private static void Rail(ShapeBrush b, float width, float y, float height, float time, Color color)
        {
            float step = height * 2.6f;
            float shift = Mathf.Repeat(time * 60f, step);
            for (float x = -width * 0.5f - step + shift; x < width * 0.5f + step; x += step)
            {
                b.Slant(x, y, step * 0.5f, height, 1f, color);
            }
        }
    }
}
