using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>試合の表示（右上の札・技の札・タイマー・誘導表示など）の絵（docs/15 6.84）。座標は上が正。</summary>
    public static class HudSkin
    {
        /// <summary>
        /// タイマー: 画面の上の端（原点）から下がる墨の台形。後ろに色 accent の台形をのぞかせる。gauge は下の縁の残り（0〜1。負なら出さない）、
        /// scale は数字の大きさ（1 がふつう）。
        /// </summary>
        public static void Timer(ShapeBrush b, float w, float h, float side, string label, string digits, Color digitsColor, Color accent, float gauge, float scale)
        {
            float x = w * 0.5f;
            const float rim = 8f;
            b.Quad(new Vector2(-x - rim, 4f), new Vector2(x + rim, 4f), new Vector2(x - side + rim * 0.7f, -h - rim), new Vector2(-x + side - rim * 0.7f, -h - rim), accent);
            b.Quad(new Vector2(-x, 4f), new Vector2(x, 4f), new Vector2(x - side, -h), new Vector2(-x + side, -h), Skin.Ink);
            b.Text(label, 0f, -21f, 11f, 0.5f, accent, 0.12f);
            b.Save();
            b.Move(0f, -51f);
            b.Scale(scale);
            float size = Mathf.Min(44f, (w - side * 2f - 18f) / Mathf.Max(0.1f, ShapeBrush.Width(digits, 1f, 0.01f)));
            b.Text(digits, 0f, -size * 0.5f, size, 0.5f, digitsColor, 0.01f);
            b.Restore();
            if (gauge >= 0f)
            {
                float run = w - side * 2f - 22f;
                float on = run * Mathf.Clamp01(gauge);
                b.Rect(0f, -h + 9f, run, 5f, Skin.InkLift);
                b.Rect((on - run) * 0.5f, -h + 9f, on, 5f, accent);
            }
        }

        /// <summary>
        /// 札: 墨などの面の、左と下に、色 edge の太い縁（後ろにずらした面の、見えている所だけを塗る。透かしたときに、後ろの面が透けて
        /// 見えない）。shift は後ろの面のずれ（左下。x も y も 0 以下）。
        /// </summary>
        public static void EdgePlate(ShapeBrush b, float w, float h, Color face, Color edge, Vector2 shift, float cut = 0f, float lean = Skin.Lean)
        {
            var across = new Vector2(1f, -lean);
            var left = new Vector2(-w * 0.5f + 0.8f, 0f);
            b.Save();
            b.ClipHalf(left, -across);
            b.Move(shift);
            Skin.Blade(b, w, h, edge, cut, lean);
            b.Restore();
            b.Save();
            b.ClipHalf(left, across);
            b.ClipHalf(new Vector2(0f, -h * 0.5f + 0.8f), Vector2.down);
            b.Move(shift);
            Skin.Blade(b, w, h, edge, cut, lean);
            b.Restore();
            Skin.Blade(b, w, h, face, cut, lean);
        }

        /// <summary>チームの見出し: チームの色の刃に名前、右の墨の面に確定の合計（ミッションならポイント）。</summary>
        public static void TeamHeader(ShapeBrush b, float w, float h, string name, string total, bool points, Color color)
        {
            float blade = w - h * Skin.Lean;
            Skin.Blade(b, blade, h, color);
            float size = h * 0.46f;
            float number = ShapeBrush.Width(total, size, 0.02f);
            float block = number + size * 3f;
            b.Slant((blade - block) * 0.5f, 0f, block, h, Skin.Lean, Skin.Ink);
            float right = blade * 0.5f - size * 0.8f;
            b.Text(total, right, -size * 0.5f, size, 1f, Skin.Gold, 0.02f);
            if (points)
            {
                HudGlyphs.Star(b, right - number - size, 0f, size * 1.3f, Skin.Gold);
            }
            else
            {
                HudGlyphs.Bank(b, right - number - size, 0f, size * 1.2f, Skin.Gold);
            }
            b.Text(name, -blade * 0.5f + size * 0.8f, -size * 0.5f, size, 0f, Skin.On(color), 0.06f);
        }
    }
}
