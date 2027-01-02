using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 試合の表示で使う、ふつうの札（docs/15 6.84）。四角 rect（OnGUI の座標）いっぱいに、墨の斜めの刃と、左と下に色の太い縁を描く。中の文字や印は、
    /// 呼ぶ側が重ねる。斜めなので、文字を置ける左右の端は高さで変わる（<see cref="Left"/> と <see cref="Right"/>）。
    /// </summary>
    public static class HudPlate
    {
        /// <summary>縁の太さ。</summary>
        public const float Edge = 5f;

        /// <summary>傾き（高さ 1 あたりの横のずれ）。高い札は、横のずれが大きくなりすぎないように浅くする。</summary>
        public static float LeanOf(float height) => Skin.Lean * Mathf.Min(1f, 96f / Mathf.Max(1f, height));

        /// <summary>墨の札。cut は右下の角を切る量（高さに対する割合）、alpha は濃さ。</summary>
        public static void Ink(Rect rect, Color accent, float alpha = 1f, float cut = 0.18f, float edge = Edge)
        {
            Plate(rect, Skin.Ink, accent, alpha, cut, edge);
        }

        /// <summary>face の色の面の札。</summary>
        public static void Plate(Rect rect, Color face, Color accent, float alpha = 1f, float cut = 0.18f, float edge = Edge)
        {
            if (!HudCanvas.Painting || alpha <= 0.001f)
            {
                return;
            }
            ShapeBrush b = HudCanvas.Begin(rect);
            b.Alpha *= alpha;
            Paint(b, rect.width, rect.height, face, accent, cut, edge);
            HudCanvas.End();
        }

        /// <summary>縁のない、1 色の斜めの面。</summary>
        public static void Slab(Rect rect, Color face, float alpha = 1f, float cut = 0f)
        {
            if (!HudCanvas.Painting || alpha <= 0.001f)
            {
                return;
            }
            float lean = LeanOf(rect.height);
            ShapeBrush b = HudCanvas.Begin(rect);
            b.Alpha *= alpha;
            Skin.Blade(b, rect.width - rect.height * lean, rect.height, face, cut, lean);
            HudCanvas.End();
        }

        /// <summary>残りの棒（詠唱・耐久）: 墨の細い刃の中に、左から value（0〜1）の分だけ fill の色。center は真ん中の点（OnGUI の座標）。</summary>
        public static void Bar(Vector2 center, float width, float height, float value, Color fill, float alpha = 1f)
        {
            if (!HudCanvas.Painting || alpha <= 0.001f)
            {
                return;
            }
            float rim = height * 0.28f;
            ShapeBrush b = HudCanvas.Begin(center);
            b.Alpha *= alpha;
            b.Slant(0f, 0f, width + rim * 2.6f, height + rim * 2f, Skin.Lean, Skin.Ink);
            float length = width * Mathf.Clamp01(value);
            if (length > 0.2f)
            {
                b.Slant((length - width) * 0.5f, 0f, length, height, Skin.Lean, fill);
                b.Slant(length - width * 0.5f, 0f, height * 0.34f, height + rim, Skin.Lean, Color.white);
            }
            HudCanvas.End();
        }

        /// <summary>
        /// 四角 rect の縦の真ん中に文字を 1 行（anchor は 0 が左・0.5 が真ん中・1 が右。size は英大文字の高さ）。幅に収まらなければ縮める。文字だけを
        /// 置くときに使う（いくつも並べるときは、HudCanvas.Begin と End の間に続けて書く）。
        /// </summary>
        public static void Text(Rect rect, string text, float size, Color color, float anchor = 0f, float tracking = 0.02f)
        {
            if (!HudCanvas.Painting || string.IsNullOrEmpty(text))
            {
                return;
            }
            HudCanvas.Begin(new Vector2(rect.x + rect.width * anchor, rect.center.y));
            HudCanvas.Text(text, 0f, -size * 0.5f, size, anchor, color, rect.width, tracking);
            HudCanvas.End();
        }

        /// <summary>札の絵（原点は四角の真ん中）。</summary>
        public static void Paint(ShapeBrush b, float width, float height, Color face, Color accent, float cut, float edge)
        {
            float lean = LeanOf(height);
            float h = height - edge;
            b.Save();
            b.Move(edge * 0.5f, edge * 0.5f);
            HudSkin.EdgePlate(b, width - edge - h * lean, h, face, accent, new Vector2(-edge, -edge), cut, lean);
            b.Restore();
        }

        /// <summary>縦の位置 y（OnGUI の座標）で、札の中の左の端（縁の内側）と右の端の x。</summary>
        public static float Left(Rect rect, float y, float edge = Edge)
        {
            return rect.x + edge + (rect.yMax - edge - y) * LeanOf(rect.height);
        }

        public static float Right(Rect rect, float y)
        {
            return rect.xMax - (y - rect.y) * LeanOf(rect.height);
        }
    }
}
