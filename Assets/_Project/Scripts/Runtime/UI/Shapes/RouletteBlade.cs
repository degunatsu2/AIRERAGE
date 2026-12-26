using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// ルーレットの技の、頭上の盤の絵（docs/15 6.84。回り方と目は RouletteView）。平らな色の盤に墨の縁と金の輪、上に針。座標は盤の真ん中が原点で、
    /// 上が正。
    /// </summary>
    public static class RouletteBlade
    {
        /// <summary>
        /// 盤。degrees は盤の回り（時計回り。0 で目 0 の始まりが真上）、numbers は目ごとの数（「×」は図形で描くので入れない）、picked は止まった目
        /// （回っている間は -1）。
        /// </summary>
        public static void Wheel(ShapeBrush b, float radius, float degrees, Color[] colors, string[] numbers, int picked)
        {
            int count = colors.Length;
            float part = 360f / count;
            b.Regular(Vector2.zero, radius + 5f, 40, 0f, Skin.Ink);
            b.Regular(Vector2.zero, radius, 40, 0f, Skin.Gold);
            float face = radius * 0.9f;
            for (int i = 0; i < count; i++)
            {
                // 筆の角度は反時計回り（0 が右）。
                float from = 90f - degrees - i * part;
                b.Arc(Vector2.zero, face * 0.5f, face, from - part, part, 10, colors[i]);
            }
            for (int i = 0; i < count; i++)
            {
                Vector2 along = ShapeBrush.Direction(90f - degrees - i * part);
                b.Line(along * radius * 0.2f, along * face, 2.2f, Skin.Gold);
            }
            for (int i = 0; i < count; i++)
            {
                Vector2 at = ShapeBrush.Direction(90f - degrees - (i + 0.5f) * part) * radius * 0.6f;
                bool on = i == picked;
                Color ink = Skin.On(colors[i]);
                Number(b, numbers[i], at, on ? 13f : 9f, on && ink.r > 0.5f ? Skin.Gold : ink, false);
            }
            b.Regular(Vector2.zero, radius * 0.24f, 6, 0f, Skin.Ink);
            b.Regular(Vector2.zero, radius * 0.17f, 6, 0f, Skin.Gold);
            // 針。
            Vector2 tip = new Vector2(0f, radius - 9f);
            b.Triangle(tip + new Vector2(-14f, 25f), tip + new Vector2(14f, 25f), tip + new Vector2(0f, -6f), Skin.Ink);
            b.Triangle(tip + new Vector2(-8.5f, 21.5f), tip + new Vector2(8.5f, 21.5f), tip + new Vector2(0f, 1f), Color.white);
        }

        /// <summary>「×」と数。真ん中が at、size は英大文字の高さ。outline は墨の縁を付けるか。</summary>
        public static void Number(ShapeBrush b, string number, Vector2 at, float size, Color color, bool outline)
        {
            float half = size * 0.34f;
            float gap = size * 0.2f;
            float text = ShapeBrush.Width(number, size, 0.01f);
            float left = at.x - (half * 2f + gap + text) * 0.5f;
            var cross = new Vector2(left + half, at.y);
            if (outline)
            {
                HeadBlade.Times(b, cross, half + size * 0.16f, size * 0.52f, Skin.Ink);
                HeadBlade.Word(b, number, left + half * 2f + gap, at.y - size * 0.5f, size, 0f, color, 0.01f);
            }
            else
            {
                b.Text(number, left + half * 2f + gap, at.y - size * 0.5f, size, 0f, color, 0.01f);
            }
            HeadBlade.Times(b, cross, half, size * 0.24f, color);
        }
    }
}
