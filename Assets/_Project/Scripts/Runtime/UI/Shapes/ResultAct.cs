using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 結果の画面の後ろの絵（docs/15 6.80）。
    /// - 始まり: 右の端から白・1 位の色・濃い色の 3 枚の斜めの面が走ってきて画面を覆い（<see cref="Covered"/>。ここで試合の画面が暗くなる）、
    ///   そのまま左へ引いて、1 位の札の後ろの大きな面として止まる（形が消えずに、次の役になる）。
    /// - 1 位の札が叩きつけられる瞬間（<see cref="Impact"/>。音 ResultSlam の山）に、札の後ろで星形の爆発・札の形の枠・破片が弾ける。
    /// - 2 位以降の札は <see cref="RowStep"/> 秒ごとに右から滑り込み、通ったあとに細い線が残って消える。
    /// - ページを替えると、面の縁が動いて、色の帯が走り抜ける。
    /// 座標は、1920×1080 の画面の左上を原点とした基準の大きさ（<see cref="Look"/> の四角。ResultsView と同じ）で受け取る。
    /// </summary>
    public sealed class ResultAct
    {
        /// <summary>画面を覆う時刻（秒）。ここより前は、結果の札を描かない。</summary>
        public const float Covered = 0.15f;

        /// <summary>1 位の札が叩きつけられる時刻（秒）。</summary>
        public const float Impact = 0.36f;

        /// <summary>1 位の札が落ち始めてから、叩きつけられるまで（秒）。</summary>
        public const float Drop = 0.12f;

        /// <summary>2 位の札が止まる時刻と、次の札までの間（秒）。</summary>
        public const float FirstRow = 0.52f;
        public const float RowStep = 0.085f;

        /// <summary>札が右の端から止まるまで（秒）。</summary>
        public const float RowRun = 0.2f;

        // 濃い面の右の縁（真ん中の高さの x。基準の大きさ）。ページごと。
        private const float EdgeRanking = 852f;
        private const float EdgeStats = 214f;

        private readonly List<float> _lefts = new List<float>(16);

        /// <summary>1 枚を描くのに要る物。</summary>
        public struct Look
        {
            /// <summary>結果を出してからの秒と、今のページを出してからの秒。</summary>
            public float Time;
            public float PageTime;

            /// <summary>今のページ（0: 順位、1: 表）と、めくった向き（1 なら次へ）。</summary>
            public int Page;
            public int PageStep;

            /// <summary>1 位の人（チーム）の色と、後ろに流す文字。</summary>
            public Color Color;
            public string Wall;

            /// <summary>1 位の札と、2 位以降の札の場所（基準の大きさ。左上が原点）。</summary>
            public Rect Hero;
            public IReadOnlyList<Rect> Rows;
        }

        /// <summary>光の強さ（オプションの「光の点滅を弱める」。0〜1）。</summary>
        public float Flash { get; set; } = 1f;

        /// <summary>結果を開いてから、ページをめくったか。</summary>
        public static bool Turned(float time, float pageTime) => time - pageTime > 0.01f;

        /// <summary>中身の動きの時刻。開いたときは、開いてからの秒。ページをめくって戻ったときは、1 位の札がぶつかったところから。</summary>
        public static float Clock(float time, float pageTime) => Turned(time, pageTime) ? pageTime + Impact : time;

        /// <summary>i 番目（0 が 2 位）の札が止まる時刻。</summary>
        public static float RowAt(int i) => FirstRow + i * RowStep;

        /// <summary>1 位の札の大きさ（1 が普通。奥へ落ちてきて、ぶつかった瞬間に少し沈んで戻る）。まだ出ないときは 0。</summary>
        public static float HeroScale(float t)
        {
            float s = t - Impact;
            if (s < -Drop)
            {
                return 0f;
            }
            return s < 0f ? Mathf.Lerp(1f, 1.75f, UiEase.OutCubic(-s / Drop)) : 1f - 0.04f * Mathf.Exp(-s * 13f) * Mathf.Cos(s * 34f);
        }

        /// <summary>1 位の札の濃さ（落ちてくる間に、はっきりする）。</summary>
        public static float HeroAlpha(float t) => UiEase.Span(t, Impact - Drop, 0.045f);

        /// <summary>i 番目（0 が 2 位）の札の、止まる場所からの横のずれ（基準の大きさ。右が正）。速いまま着いて、少し行きすぎて戻る。</summary>
        public static float RowOffset(int i, float t)
        {
            float s = t - RowAt(i);
            if (s < 0f)
            {
                return 1100f * Mathf.Min(1f, Mathf.Pow(-s / RowRun, 0.8f));
            }
            return s > 0.24f ? 0f : -26f * Mathf.Sin(Mathf.PI * s / 0.24f) * (1f - s / 0.24f);
        }

        /// <summary>結果の表の行の現れ方（0〜1）。row は上からの番号。表は上の線が伸びてから、下へ開く。</summary>
        public static float TableRow(int row, float pageTime) => UiEase.Expo(UiEase.Span(pageTime, 0.1f + row * 0.018f, 0.26f));

        public void Paint(ShapeBrush b, float width, in Look look)
        {
            // 基準の大きさ（1920 幅）が画面に収まらないときは、縮める（ResultsView と同じ）。
            float k = Mathf.Min(1f, width / 1920f);
            float half = width * 0.5f / k;
            b.Save();
            b.Scale(k);
            float t = look.Time;
            Color bright = look.Color;
            Color deep = Color.Lerp(look.Color, ActParts.Ink, 0.64f);
            Color dark = Color.Lerp(look.Color, ActParts.Ink, 0.86f);

            float edge = Edge(look, half);
            float left = -half - ScreenCuts.Reach / k - 80f;
            // 走ってくる面（右の端から左へ）。先頭は白、次が明るい色、最後が濃い色。引くときは、逆の順に右の縁が追いかける。
            float enter = UiEase.InCubic(UiEase.Span(t, 0f, Covered));
            float back = Mathf.Lerp(half + 600f, left, enter);
            float white = Mathf.Lerp(half + 700f, edge + 74f, UiEase.Expo(UiEase.Span(t, Covered + 0.05f, 0.42f)));
            float color = Mathf.Lerp(half + 700f, edge + 46f, UiEase.Expo(UiEase.Span(t, Covered + 0.025f, 0.42f)));
            float slab = Mathf.Lerp(half + 700f, edge, UiEase.Expo(UiEase.Span(t, Covered, 0.42f)));
            float tall = 1f / k;
            Column(b, back, white, tall, Color.white);
            Column(b, back + 120f * (1f - enter), white - 10f, tall, ActParts.Ink);
            Column(b, back + 150f * (1f - enter), color, tall, bright);
            Column(b, back + 420f * (1f - enter), slab, tall, deep, dark);
            if (t >= Covered)
            {
                Pattern(b, left, slab, tall, t, look, bright);
                Turn(b, half, tall, look, bright);
                if (look.Page == 0)
                {
                    Hero(b, look, bright);
                    Rows(b, half, look, bright);
                }
            }
            b.Restore();
        }

        // 濃い面の右の縁（描く座標）。ページを替えると動く。
        private static float Edge(in Look look, float half)
        {
            float now = (look.Page == 0 ? EdgeRanking : EdgeStats) - 960f;
            float before = (look.Page == 0 ? EdgeStats : EdgeRanking) - 960f;
            // 開いた直後（めくっていない）は、そのままの場所。
            float edge = Turned(look.Time, look.PageTime) ? Mathf.Lerp(before, now, UiEase.Glide(UiEase.Span(look.PageTime, 0f, 0.42f))) : now;
            return Mathf.Max(edge, -half + 60f);
        }

        private static void Column(ShapeBrush b, float x0, float x1, float tall, Color color) => Column(b, x0, x1, tall, color, color);

        // 画面の上から下までの斜めの面。top は上の端の色、bottom は下の端の色。
        private static void Column(ShapeBrush b, float x0, float x1, float tall, Color top, Color bottom)
        {
            if (x1 <= x0)
            {
                return;
            }
            float y = 560f * tall;
            float r = y * ScreenCuts.Slant;
            b.Quad(new Vector2(x0 - r, -y), new Vector2(x1 - r, -y), new Vector2(x1 + r, y), new Vector2(x0 + r, y), bottom, bottom, top, top);
        }

        // 濃い面の中の模様: 流れる縞と、互い違いに流れる大きな文字。縁には、外へ小さくなる菱形の点。
        private void Pattern(ShapeBrush b, float left, float slab, float tall, float t, in Look look, Color bright)
        {
            float show = UiEase.Span(t, Covered + 0.1f, 0.3f);
            b.Save();
            var normal = new Vector2(-1f, ScreenCuts.Slant);
            b.ClipHalf(new Vector2(slab, 0f), normal);
            b.Stripes(new Rect(left, -560f * tall, slab - left + 400f, 1120f * tall), -18f, 46f, 0.42f, t * 22f, ActParts.Fade(bright, 0.075f * show));
            const float Size = 158f;
            const float Gap = 214f;
            float length = ShapeBrush.Width(look.Wall, Size, 0.06f) + Size * 0.7f;
            for (int row = 0; row < 6; row++)
            {
                float y = 470f * tall - row * Gap;
                if (y < -700f * tall)
                {
                    break;
                }
                float dir = row % 2 == 0 ? 1f : -1f;
                // 出てくるときは速く流れ込み、そのままゆっくり流れ続ける。
                float flow = dir * (t * 26f - 700f * (1f - UiEase.Expo(UiEase.Span(t, Covered, 0.8f))));
                float x = left - length + Mathf.Repeat(flow, length);
                for (; x < slab + 260f; x += length)
                {
                    b.Save();
                    b.Lean(ScreenCuts.Slant);
                    b.Text(look.Wall, x - y * ScreenCuts.Slant, y - Size * 0.5f, Size, 0f, ActParts.Fade(bright, (row % 2 == 0 ? 0.3f : 0.17f) * show), 0.06f);
                    b.Restore();
                }
            }
            b.Restore();
            for (int column = 0; column < 4; column++)
            {
                float grow = UiEase.OutBack(UiEase.Span(t, Covered + 0.24f + column * 0.04f, 0.26f));
                float size = (9.5f - column * 2.2f) * grow;
                for (int i = -20; i <= 20 && size > 0.3f; i++)
                {
                    float y = (i + (column & 1) * 0.5f) * 30f * tall;
                    b.Diamond(new Vector2(slab + 104f + column * 21f + y * ScreenCuts.Slant, y), size, ActParts.Fade(bright, 0.85f - column * 0.17f));
                }
            }
        }

        // ページをめくる帯（めくった向きへ走り抜ける）。
        private static void Turn(ShapeBrush b, float half, float tall, in Look look, Color bright)
        {
            float p = UiEase.Span(look.PageTime, 0f, 0.3f);
            if (!Turned(look.Time, look.PageTime) || p >= 1f)
            {
                return;
            }
            // 次へは右から左、前へは左から右（中身が動く向きと同じ）。
            float reach = half + 560f;
            float head = Mathf.Lerp(reach, -reach, UiEase.Sweep(p));
            float tail = Mathf.Lerp(reach, -reach, UiEase.Sweep(UiEase.Span(look.PageTime, 0.05f, 0.25f)));
            float a = look.PageStep >= 0 ? head : -tail;
            float z = look.PageStep >= 0 ? tail : -head;
            Column(b, a, z, tall, bright);
            Column(b, a - 30f, a - 16f, tall, Color.white);
            Column(b, z + 16f, z + 30f, tall, Color.white);
        }

        private void Hero(ShapeBrush b, in Look look, Color bright)
        {
            float s = look.Time - Impact;
            if (s < 0f || s > 0.7f)
            {
                return;
            }
            // 札の形（ResultsView の大きな札と同じ傾き）。
            var at = new Vector2(look.Hero.center.x - 960f, 540f - look.Hero.center.y);
            float w = look.Hero.width * 0.5f;
            float h = look.Hero.height * 0.5f;
            const float Lean = 0.1f;
            if (Flash > 0.5f && s < 0.05f)
            {
                ActParts.Rays(b, at, 2200f, 34, 0.2f, 0.02f, s < 0.025f ? 1 : 2, Color.white);
            }
            float grow = UiEase.Expo(UiEase.Span(s, 0f, 0.26f));
            float gone = UiEase.InCubic(UiEase.Span(s, 0.08f, 0.24f));
            if (gone < 1f)
            {
                int step = Mathf.FloorToInt(s * 24f);
                float size = (430f + 180f * grow) * (1f - 0.55f * gone);
                ActParts.Star(b, at, size * 1.16f, 11 + step, ActParts.Fade(bright, 1f - gone), 17);
                ActParts.Star(b, at, size * 0.96f, 41 + step, ActParts.Fade(Color.white, 1f - gone), 17);
            }
            for (int i = 0; i < 2; i++)
            {
                float p = UiEase.Span(s, i * 0.07f, 0.5f);
                if (p <= 0f || p >= 1f)
                {
                    continue;
                }
                float wide = UiEase.Expo(p) * (i == 0 ? 120f : 62f);
                float line = (i == 0 ? 16f : 8f) * (1f - p) * (1f - p);
                Frame(b, at, w + wide, h + wide, Lean, line, i == 0 ? Color.white : bright);
            }
            float run = UiEase.Span(s, 0f, 0.6f);
            ActParts.Shards(b, new Vector2(at.x - w, at.y - h), 23, 11, 215f, 62f, 20f, 420f, 46f, run, Color.white, bright, bright);
            ActParts.Shards(b, new Vector2(at.x + w, at.y + h), 24, 11, 35f, 62f, 20f, 420f, 46f, run, Color.white, bright, bright);
        }

        private void Frame(ShapeBrush b, Vector2 at, float w, float h, float lean, float line, Color color)
        {
            if (line < 0.4f)
            {
                return;
            }
            float r = h * lean;
            b.Line(new Vector2(at.x - w - r, at.y - h), new Vector2(at.x + w - r, at.y - h), line, color);
            b.Line(new Vector2(at.x + w - r, at.y - h), new Vector2(at.x + w + r, at.y + h), line, color);
            b.Line(new Vector2(at.x + w + r, at.y + h), new Vector2(at.x - w + r, at.y + h), line, color);
            b.Line(new Vector2(at.x - w + r, at.y + h), new Vector2(at.x - w - r, at.y - h), line, color);
        }

        // 2 位以降の札の通ったあと（右へ残る細い線）と、止まった瞬間の小さな破片。
        private static void Rows(ShapeBrush b, float half, in Look look, Color bright)
        {
            if (look.Rows == null)
            {
                return;
            }
            float page = Clock(look.Time, look.PageTime);
            for (int i = 0; i < look.Rows.Count; i++)
            {
                float s = page - RowAt(i);
                if (s < -RowRun || s > 0.4f)
                {
                    continue;
                }
                Rect row = look.Rows[i];
                float y = 540f - row.center.y;
                float right = row.xMax - 960f;
                float run = UiEase.Expo(UiEase.Span(s, -RowRun, 0.5f));
                for (int line = 0; line < 3; line++)
                {
                    float n = ActParts.Noise(i + 7, line);
                    float at = y + (line - 1) * row.height * 0.33f + (n - 0.5f) * 14f;
                    float x0 = Mathf.Lerp(right - 40f, half + 80f, UiEase.InCubic(UiEase.Span(s, -0.02f + 0.03f * line, 0.3f)));
                    float x1 = half + 200f;
                    if (run > 0.2f && x1 > x0)
                    {
                        b.Slant((x0 + x1) * 0.5f, at, x1 - x0, line == 1 ? 9f : 4f, 0.32f, line == 1 ? Color.white : bright);
                    }
                }
                ActParts.Shards(b, new Vector2(row.xMin - 960f - 10f, y), 61 + i, 5, 180f, 44f, 6f, 130f, 20f, UiEase.Span(s, 0f, 0.36f), Color.white, bright);
            }
        }

        /// <summary>見出し「RESULT」。1 文字ずつ上から落ちて止まり、下に線が伸びる。x・y は文字の左の下の角（基準の大きさ）、size は文字の高さ。</summary>
        public void PaintHeading(ShapeBrush b, float width, float t, string text, float x, float y, float size, Color color)
        {
            if (t < Covered)
            {
                return;
            }
            float k = Mathf.Min(1f, width / 1920f);
            b.Save();
            b.Scale(k);
            b.Move(x - 960f, 540f - y);
            ShapeBrush.Layout(text, size, 0f, 0.03f, _lefts);
            float full = ShapeBrush.Width(text, size, 0.03f);
            float line = UiEase.Expo(UiEase.Span(t, Covered + 0.06f, 0.5f));
            b.Slant(full * 0.5f * line + 4f, -size * 0.42f, full * line, size * 0.13f, ScreenCuts.Slant, color);
            b.Slant(full * line + size * 0.55f, -size * 0.42f, size * 0.5f, size * 0.13f, ScreenCuts.Slant, Color.white);
            for (int i = 0; i < text.Length; i++)
            {
                float s = t - Covered - 0.05f - i * 0.028f;
                if (s <= 0f)
                {
                    continue;
                }
                float p = UiEase.OutBack(UiEase.Clamp01(s / 0.22f), 1.4f);
                b.Save();
                b.Lean(0.2f);
                b.Move(_lefts[i], (1f - p) * size * 1.5f);
                b.Letter(text[i], size, Color.Lerp(Color.white, color, UiEase.Span(s, 0.06f, 0.16f)));
                b.Restore();
            }
            b.Restore();
        }
    }
}
