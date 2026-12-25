using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// メニューの画面の切り替えに重ねる形（docs/15 6.80）。どれも、始めてからの秒だけから 1 枚を描く。画面そのもの（写し）は
    /// <see cref="ScreenTransition"/> が動かす。薄く重ねて混ぜる所はなく、形の縁で前の画面と次の画面を分ける（途中の灰色を作らない）。
    /// 座標は、画面の真ん中が原点、高さが 1080（上が正）。
    /// </summary>
    public static class ScreenCuts
    {
        /// <summary>斜めの線の傾き（18°。札・帯・白い背景の境目と同じ）。</summary>
        public const float Slant = 0.3249f;

        /// <summary>斜めの線が、画面の上の端・下の端で横にずれる量。</summary>
        public const float Reach = 540f * Slant;

        internal static readonly Color Navy = new Color(0.043f, 0.055f, 0.16f);
        internal static readonly Color Cyan = new Color(0.22f, 0.784f, 1f);
        internal static readonly Color Paper = new Color(0.95f, 0.96f, 0.975f);

        /// <summary>左の端が x0、右の端が x1（真ん中の高さで）の、画面の上から下までの斜めの帯。</summary>
        internal static void Column(ShapeBrush b, float x0, float x1, Color color)
        {
            if (x1 <= x0)
            {
                return;
            }
            const float Y = 560f;
            const float R = Y * Slant;
            b.Quad(new Vector2(x0 - R, -Y), new Vector2(x1 - R, -Y), new Vector2(x1 + R, Y), new Vector2(x0 + R, Y), color);
        }
    }

    /// <summary>
    /// タイトル → メインメニュー（スカイダイブ）: ロゴのアンカーの菱形が画面いっぱいに広がり（水色 → 紺 → 白の 3 枚）、最後の白が、そのまま
    /// メインメニューの左の白い背景になる（右の縁が 18° の線になって、右から戻ってくる）。
    /// </summary>
    public sealed class DiveCut
    {
        /// <summary>白が画面を覆う時刻。ここで次の画面を後ろに出す。</summary>
        public const float Covered = 0.28f;

        /// <summary>白い紙がなくなり、本物の白い背景だけになる時刻。</summary>
        public const float Handover = 0.84f;

        /// <summary>広がる菱形。from はロゴのアンカーの場所。</summary>
        public void PaintGrow(ShapeBrush b, float width, float t, Vector2 from)
        {
            float hit = UiEase.Expo(UiEase.Span(t, 0f, 0.3f));
            float left = 1f - UiEase.Span(t, 0.04f, 0.24f);
            b.Rect(from.x, from.y, width * 2f * hit, 12f * left, ScreenCuts.Cyan);
            b.Rect(from.x, from.y, 12f * left, 2200f * hit, ScreenCuts.Cyan);
            for (int i = 0; i < 12; i++)
            {
                // 打ち込みで飛び散る小さな菱形（1 つおきに遠くへ）。
                Vector2 way = ShapeBrush.Direction(i * 30f + 15f);
                float far = i % 2 == 0 ? 330f : 210f;
                b.Diamond(from + way * (70f + far * hit), (i % 2 == 0 ? 20f : 12f) * left, i % 3 == 0 ? Color.white : ScreenCuts.Cyan);
            }
            float full = (Mathf.Abs(from.x) + width * 0.5f + Mathf.Abs(from.y) + 540f) * 1.02f;
            Grow(b, from, full, UiEase.Span(t, 0f, 0.215f), ScreenCuts.Cyan);
            Grow(b, from, full, UiEase.Span(t, 0.04f, 0.215f), ScreenCuts.Navy);
            Grow(b, from, full, UiEase.Span(t, 0.08f, 0.2f), ScreenCuts.Paper);
        }

        private static void Grow(ShapeBrush b, Vector2 from, float full, float p, Color color)
        {
            if (p > 0f)
            {
                b.Regular(from, Mathf.Lerp(26f, full, UiEase.InCubic(p)), 4, 90f + 45f * (1f - p), color);
            }
        }

        /// <summary>
        /// 白い紙が左へ戻る。band は白い背景の色の帯の左の端、edge は白い背景の右の端（どちらも真ん中の高さの x）。帯の色は、白い背景のもの。
        /// </summary>
        public void PaintSheet(ShapeBrush b, float width, float t, float band, float edge, Color bandColor, Color accent)
        {
            float s = t - Covered;
            // 最後は下から上へ拭き取って、本物の白い背景の細かい模様（細い帯・縫い目）を見せる。
            float wiped = UiEase.Sweep(UiEase.Span(s, 0.34f, 0.22f));
            if (wiped >= 1f)
            {
                return;
            }
            b.Save();
            if (wiped > 0f)
            {
                b.ClipHalf(new Vector2(0f, Mathf.Lerp(-560f, 560f, wiped)), Vector2.up);
            }
            float from = width * 0.5f + ScreenCuts.Reach + 60f;
            float left = -width * 0.5f - ScreenCuts.Reach - 60f;
            ScreenCuts.Column(b, left, Mathf.Lerp(from, edge - 8f, UiEase.Glide(UiEase.Span(s, 0.075f, 0.44f))), ScreenCuts.Navy);
            ScreenCuts.Column(b, left, Mathf.Lerp(from, edge - 8f, UiEase.Glide(UiEase.Span(s, 0.045f, 0.44f))), accent);
            ScreenCuts.Column(b, left, Mathf.Lerp(from, edge, UiEase.Glide(UiEase.Span(s, 0.02f, 0.44f))), bandColor);
            ScreenCuts.Column(b, left, Mathf.Lerp(from, band, UiEase.Glide(UiEase.Span(s, 0f, 0.44f))), ScreenCuts.Paper);
            b.Restore();
        }
    }

    /// <summary>
    /// モードを決めたとき（メインメニュー ⇔ キャラクター選択）: 決めた札が、その場所から左右いっぱいに伸びて帯になり、上下に開いて画面を覆う。
    /// 中では行き先の名前が大きく打ち込まれ、縁取りの文字の列が交互に流れる。最後は、名前ごと斜めの柱に切り分かれて、上下に抜ける。
    /// </summary>
    public sealed class CascadeCut
    {
        /// <summary>画面を覆う時刻。ここで前の画面を消し、次の画面を後ろに出す。</summary>
        public const float Covered = 0.3f;

        /// <summary>柱に切り分かれて抜け始める時刻。</summary>
        public const float Opens = 0.52f;
        public const float Seconds = 0.9f;

        private const int Columns = 6;

        /// <summary>
        /// plate は決めた札の場所（なければ、大きさ 0 で画面の端の真ん中）。dir は 1 なら進む、-1 なら戻る。accent は行き先の色。invert は
        /// 切り分かれる瞬間に、柱を 1 本おきに紺へ入れ替えるか。
        /// </summary>
        public void Paint(ShapeBrush b, float width, float t, Rect plate, int dir, string label, Color accent, bool invert)
        {
            if (t < Opens - 0.05f)
            {
                float run = UiEase.Sweep(UiEase.Span(t, 0.01f, 0.17f));
                float open = UiEase.Sweep(UiEase.Span(t, 0.1f, 0.2f));
                float follow = UiEase.Sweep(UiEase.Span(t, 0.125f, 0.2f));
                float half = width * 0.5f + ScreenCuts.Reach + 40f;
                float x0 = Mathf.Lerp(plate.xMin, -half, run);
                float x1 = Mathf.Lerp(plate.xMax, half, run);
                // 伸びるときに少し薄くなり、そこから開く（ためと開放）。
                float squash = plate.height * 0.24f * Mathf.Sin(Mathf.PI * UiEase.Clamp01(run));
                float y0 = Mathf.Lerp(plate.yMin + squash, -560f, dir > 0 ? open : follow);
                float y1 = Mathf.Lerp(plate.yMax - squash, 560f, dir > 0 ? follow : open);
                float h = (y1 - y0) * 0.5f;
                if (h <= 0f)
                {
                    return;
                }
                float r = h * ScreenCuts.Slant;
                b.Quad(new Vector2(x0 - r, y0), new Vector2(x1 - r, y0), new Vector2(x1 + r, y1), new Vector2(x0 + r, y1), accent);
                if (open <= 0f)
                {
                    return;
                }
                b.Save();
                b.ClipRect(0f, (y0 + y1) * 0.5f, width * 2f, y1 - y0);
                Words(b, width, t, dir, label, Darker(accent), Color.white, ScreenCuts.Navy);
                b.Restore();
                return;
            }
            float span = width + ScreenCuts.Reach * 2f + 40f;
            float each = span / Columns;
            for (int i = 0; i < Columns; i++)
            {
                int order = dir > 0 ? i : Columns - 1 - i;
                float p = UiEase.Span(t, Opens + order * 0.026f, 0.24f);
                if (p >= 1f)
                {
                    continue;
                }
                float x0 = -span * 0.5f + i * each;
                float y = (i % 2 == 0 ? 1f : -1f) * 1180f * UiEase.InCubic(p);
                b.Save();
                b.Move(y * ScreenCuts.Slant, y);
                b.ClipHalf(new Vector2(x0, 0f), new Vector2(1f, -ScreenCuts.Slant));
                b.ClipHalf(new Vector2(x0 + each, 0f), new Vector2(-1f, ScreenCuts.Slant));
                bool odd = invert && i % 2 != 0;
                b.Rect(0f, 0f, span * 1.2f, 1130f, odd ? ScreenCuts.Navy : accent);
                Words(b, width, t, dir, label, odd ? new Color(0.13f, 0.16f, 0.32f) : Darker(accent), odd ? accent : Color.white, odd ? Color.clear : ScreenCuts.Navy);
                b.Restore();
                // 切れ目の白い線（切った瞬間に上下へ走る）。
                float line = UiEase.Expo(UiEase.Span(t, Opens - 0.05f, 0.1f)) * (1f - UiEase.Span(t, Opens + order * 0.026f, 0.1f));
                if (i > 0 && line > 0f)
                {
                    b.Line(new Vector2(x0 - 560f * line * ScreenCuts.Slant, -560f * line), new Vector2(x0 + 560f * line * ScreenCuts.Slant, 560f * line), 7f, Color.white);
                }
            }
        }

        private static Color Darker(Color accent) => Color.Lerp(accent, ScreenCuts.Navy, 0.24f);

        private static void Words(ShapeBrush b, float width, float t, int dir, string label, Color rows, Color ink, Color shade)
        {
            if (string.IsNullOrEmpty(label))
            {
                return;
            }
            const float RowSize = 176f;
            const float RowGap = 236f;
            float one = ShapeBrush.Width(label + "  ", RowSize, 0.04f);
            float flow = UiEase.Expo(UiEase.Span(t, 0.08f, 0.9f)) * 760f + t * 160f;
            for (int row = -2; row <= 2; row++)
            {
                float way = (row & 1) == 0 ? dir : -dir;
                float x = -way * flow + row * 330f;
                x -= one * Mathf.Floor((x + width * 0.5f) / one);
                for (x -= one; x < width * 0.5f + one; x += one)
                {
                    b.TextOutline(label, x, row * RowGap - RowSize * 0.5f, RowSize, 0f, 5f, rows, 0.04f);
                }
            }
            // 行き先の名前: 1 文字ずつ、下の線から打ち上がる。止まった後も少しずつ大きくなる。
            float size = Mathf.Min(240f, width * 0.8f / Mathf.Max(0.01f, ShapeBrush.Width(label, 1f, 0.03f)));
            float grow = 1f + 0.05f * UiEase.Span(t, 0.2f, 0.6f);
            b.Save();
            b.Scale(grow);
            b.Lean(0.2f);
            float total = ShapeBrush.Width(label, size, 0.03f);
            float bottom = -size * 0.5f;
            float bar = UiEase.Expo(UiEase.Span(t, 0.14f, 0.34f));
            b.Rect(-dir * total * 0.5f + dir * total * 0.5f * bar, bottom - size * 0.24f, total * bar, size * 0.075f, ink);
            ShapeBrush.Layout(label, size, 0.5f, 0.03f, Lefts);
            b.ClipHalf(new Vector2(0f, bottom - size * 0.09f), Vector2.up);
            for (int i = 0; i < label.Length; i++)
            {
                int order = dir > 0 ? i : label.Length - 1 - i;
                float p = UiEase.Expo(UiEase.Span(t, 0.13f + order * 0.014f, 0.3f));
                if (p <= 0f || label[i] == ' ')
                {
                    continue;
                }
                float y = bottom - (1f - p) * size * 1.2f;
                if (shade.a > 0f)
                {
                    b.Save();
                    b.Move(Lefts[i] + size * 0.05f, y - size * 0.05f);
                    b.Letter(label[i], size, shade);
                    b.Restore();
                }
                b.Save();
                b.Move(Lefts[i], y);
                b.Letter(label[i], size, ink);
                b.Restore();
            }
            b.Restore();
        }

        private static readonly System.Collections.Generic.List<float> Lefts = new System.Collections.Generic.List<float>(32);
    }

    /// <summary>
    /// メニューの中の移動（ガスト）: 斜めの帯が画面を横切り、その縁で前の画面と次の画面が入れ替わる。速いほど帯が太く、線が離れる。
    /// </summary>
    public sealed class GustCut
    {
        public const float Seconds = 0.34f;

        /// <summary>入れ替わりの線の、真ん中の高さの x（dir が 1 なら右から左へ、-1 なら左から右へ）。</summary>
        public static float Front(float width, float t, int dir)
        {
            float far = width * 0.5f + ScreenCuts.Reach + 180f;
            return dir * Mathf.Lerp(far, -far, UiEase.CubicBezier(0.3f, 0.02f, 0.3f, 1f, t / Seconds));
        }

        public void Paint(ShapeBrush b, float width, float t, int dir, Color accent)
        {
            if (t <= 0f || t >= Seconds)
            {
                return;
            }
            float x = Front(width, t, dir);
            float speed = Mathf.Abs(Front(width, t + 0.008f, dir) - Front(width, t - 0.008f, dir));
            // 進む向き（dir が 1 なら左）を正にした距離で、線と帯を並べる。
            Bar(b, x, dir, speed * 0.75f + 70f, 10f, Color.white);
            Bar(b, x, dir, speed * 0.4f + 34f, 24f + speed * 0.1f, Color.Lerp(accent, Color.white, 0.45f));
            Bar(b, x, dir, -speed * 0.1f, 90f + speed * 0.95f, accent);
            Bar(b, x, dir, -speed * 0.62f - 62f, 20f + speed * 0.12f, ScreenCuts.Navy);
            Bar(b, x, dir, -speed * 0.9f - 104f, 8f, accent);
        }

        private static void Bar(ShapeBrush b, float front, int dir, float ahead, float w, Color color)
        {
            float x = front - dir * ahead;
            ScreenCuts.Column(b, x - w * 0.5f, x + w * 0.5f, color);
        }
    }
}
