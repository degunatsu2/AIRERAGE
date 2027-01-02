using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// タイムアタックの結果の後ろの絵（docs/15 6.80）。今の時刻だけから描く。
    /// 左右から 2 枚の面が走って画面を覆い（<see cref="ResultAct.Covered"/>）、真ん中の 1 本のレーンになって残る。レーンの中を、速さの線が上へ流れる。
    /// クリアの時間は 0 から速く数え上がり、<see cref="ResultAct.Impact"/> で叩きつけられて止まる（音 ResultSlam）。区切りの行は、結果の画面の 2 位以降の札と同じ
    /// 間隔で滑り込む。自己ベストを更新したら、最後に「NEW RECORD!」の札が押される（<see cref="Stamp"/>。音 ResultStamp）。
    /// 座標は、画面の真ん中が原点、高さが 1080（上が正）。
    /// </summary>
    public sealed class TimeResultAct
    {
        /// <summary>時間の数字の真ん中の高さ・文字の高さ、見出しの高さ、区切りの行のいちばん上の高さと間。</summary>
        public const float TimeY = 268f;
        public const float TimeSize = 100f;
        public const float HeadlineY = 142f;
        public const float RowY = 62f;
        public const float RowStep = 54f;

        /// <summary>高さ y の所の、レーンの真ん中の横のずれ（レーンは斜めなので、中身も合わせてずらす）。</summary>
        public static float Shift(float y) => y * ScreenCuts.Slant;

        /// <summary>レーンの幅の半分。</summary>
        public const float Half = 420f;

        /// <summary>「NEW RECORD!」の札が押される時刻（秒）。区切りの行がそろった後。</summary>
        public static readonly float Stamp = ResultAct.RowAt(3) + 0.16f;

        private const string Record = "NEW RECORD!";
        private const float RecordSize = 46f;

        private readonly List<float> _lefts = new List<float>();

        public struct Look
        {
            /// <summary>結果を出してからの秒。</summary>
            public float Time;

            /// <summary>今出す時間の文字（数え上げの途中の値）。</summary>
            public string Text;
            public bool NewRecord;
            public Color Color;
            public float Flash;
        }

        /// <summary>
        /// 結果の行の面（原点は行の真ん中。width は両端の斜めの分を含む幅）: 墨の刃の左に、色 mark の面（幅 block。割合や順位を載せる）。
        /// </summary>
        public static void Row(ShapeBrush b, float width, float height, float block, Color mark)
        {
            float w = width - height * Skin.Lean;
            Skin.Blade(b, w, height, Skin.Ink, 0.22f);
            b.Slant(-w * 0.5f + block * 0.5f, 0f, block, height, Skin.Lean, mark);
        }

        /// <summary>数え上げの進み（0〜1）。叩きつけられるときに 1。</summary>
        public static float Count(float t) => UiEase.OutCubic(UiEase.Span(t, ResultAct.Covered, ResultAct.Impact - ResultAct.Covered));

        public void Paint(ShapeBrush b, float width, in Look look)
        {
            float t = look.Time;
            float slant = ScreenCuts.Slant;
            float half = width * 0.5f + 560f * slant + 40f;
            Color deep = Color.Lerp(look.Color, ActParts.Ink, 0.84f);
            Color dark = Color.Lerp(look.Color, ActParts.Ink, 0.93f);
            float covered = ResultAct.Covered;
            // 左右から走ってくる面（白 → 金 → 濃い色）。覆ったら、真ん中のレーンまで縮む。
            float enter = UiEase.InCubic(UiEase.Span(t, 0f, covered));
            for (int side = -1; side <= 1; side += 2)
            {
                float front = Mathf.Lerp(half + 40f, 0f, enter);
                float white = Mathf.Lerp(half + 60f, Half + 62f, UiEase.Expo(UiEase.Span(t, covered + 0.05f, 0.4f)));
                float gold = Mathf.Lerp(half + 60f, Half + 34f, UiEase.Expo(UiEase.Span(t, covered + 0.025f, 0.4f)));
                float slab = Mathf.Lerp(half + 60f, Half, UiEase.Expo(UiEase.Span(t, covered, 0.4f)));
                Column(b, side, front, white, Color.white, Color.white);
                Column(b, side, front + 60f * (1f - enter), white - 8f, ActParts.Ink, ActParts.Ink);
                Column(b, side, front + 90f * (1f - enter), gold, look.Color, look.Color);
                Column(b, side, front + 300f * (1f - enter), slab, deep, dark);
            }
            if (t < covered)
            {
                return;
            }
            Lane(b, t, slant, look);
            Digits(b, t, look);
            if (look.NewRecord)
            {
                RecordStamp(b, t, look);
            }
        }

        // 真ん中から x0〜x1 の斜めの面（side: 左 -1・右 1）。
        private static void Column(ShapeBrush b, int side, float x0, float x1, Color top, Color bottom)
        {
            if (x1 <= x0)
            {
                return;
            }
            var up = new Vector2(560f * ScreenCuts.Slant, 560f);
            var near = new Vector2(side * x0, 0f);
            var far = new Vector2(side * x1, 0f);
            b.Quad(near - up, far - up, far + up, near + up, bottom, bottom, top, top);
        }

        // レーンの中を上へ流れる速さの線。始まりは速く、すぐにゆっくりになる。
        private static void Lane(ShapeBrush b, float t, float slant, in Look look)
        {
            float show = UiEase.Span(t, ResultAct.Covered + 0.05f, 0.25f);
            float flow = t * 90f + 1500f * UiEase.Expo(UiEase.Span(t, ResultAct.Covered, 0.9f));
            for (int i = 0; i < 26; i++)
            {
                float n = ActParts.Noise(i, 61);
                float length = 70f + 190f * ActParts.Noise(i, 62);
                float y = Mathf.Repeat(n * 1500f + flow * (0.5f + 0.7f * ActParts.Noise(i, 63)), 1500f) - 750f;
                float x = (ActParts.Noise(i, 64) - 0.5f) * 2f * (Half - 30f) + y * slant;
                var half = new Vector2(length * 0.5f * slant, length * 0.5f);
                var at = new Vector2(x, y);
                b.Line(at - half, at + half, 2f + 3f * ActParts.Noise(i, 65), ActParts.Fade(look.Color, 0.16f * show));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                b.Slant(side * (Half - 16f), 0f, 2.5f, 1100f, slant, ActParts.Fade(Color.white, 0.35f * show));
            }
        }

        // 時間の数字。数え上げの間は少し大きく薄く、止まる瞬間に叩きつける。
        private void Digits(ShapeBrush b, float t, in Look look)
        {
            float s = t - ResultAct.Impact;
            float scale = s < 0f ? Mathf.Lerp(1f, 1.24f, UiEase.OutCubic(UiEase.Clamp01(-s / 0.1f))) : 1f - 0.05f * Mathf.Exp(-s * 13f) * Mathf.Cos(s * 34f);
            var at = new Vector2(Shift(TimeY), TimeY);
            if (s >= 0f && s < 0.7f)
            {
                if (look.Flash > 0.5f && s < 0.05f)
                {
                    ActParts.Rays(b, at, 2200f, 30, 0.2f, 0.018f, s < 0.025f ? 1 : 2, Color.white);
                }
                float grow = UiEase.Expo(UiEase.Span(s, 0f, 0.26f));
                float gone = UiEase.InCubic(UiEase.Span(s, 0.06f, 0.24f));
                if (gone < 1f)
                {
                    int step = Mathf.FloorToInt(s * 24f);
                    b.Save();
                    b.Move(at);
                    b.Scale(1.55f, 0.72f);
                    float size = (300f + 150f * grow) * (1f - 0.6f * gone);
                    ActParts.Star(b, Vector2.zero, size * 1.16f, 21 + step, ActParts.Fade(look.Color, 1f - gone), 17);
                    ActParts.Star(b, Vector2.zero, size * 0.94f, 51 + step, ActParts.Fade(Color.white, 1f - gone), 17);
                    b.Restore();
                }
                float run = UiEase.Span(s, 0f, 0.6f);
                ActParts.Shards(b, at + new Vector2(-300f, 0f), 33, 11, 180f, 70f, 20f, 430f, 42f, run, Color.white, look.Color, look.Color);
                ActParts.Shards(b, at + new Vector2(300f, 0f), 34, 11, 0f, 70f, 20f, 430f, 42f, run, Color.white, look.Color, look.Color);
            }
            // 白い爆発の上にいる間は、数字を墨色にする（白の上に白で消えないように。叩きつけた瞬間に色が入れ替わる）。
            Color face = s < 0f ? ActParts.Fade(Color.white, 0.8f) : Color.Lerp(ActParts.Ink, Color.white, UiEase.Span(s, 0.21f, 0.05f));
            // 数字の幅がそろっていないので、数え上げの間に揺れないよう、同じ幅のますに 1 つずつ置く。
            float size0 = TimeSize;
            b.Save();
            b.Move(at);
            b.Scale(scale);
            b.Lean(0.14f);
            float cell = size0 * 1.02f;
            float total = 0f;
            foreach (char c in look.Text)
            {
                total += Cell(c, cell);
            }
            float x = -total * 0.5f;
            foreach (char c in look.Text)
            {
                float w = Cell(c, cell);
                float glyph = ShapeBrush.Width(c.ToString(), size0, 0f);
                b.Save();
                b.Move(x + (w - glyph) * 0.5f, -size0 * 0.5f);
                b.Save();
                b.Move(6f, -6f);
                b.Letter(c, size0, ActParts.Fade(look.Color, s < 0f ? 0.35f : 1f));
                b.Restore();
                b.Letter(c, size0, face);
                b.Restore();
                x += w;
            }
            b.Restore();
            // 数字の下の線。
            float line = UiEase.Expo(UiEase.Span(s, 0f, 0.4f));
            if (line > 0f)
            {
                b.Slant(Shift(TimeY - 72f), TimeY - 72f, 680f * line, 7f, ScreenCuts.Slant, look.Color);
            }
        }

        private static float Cell(char c, float cell) => c == ':' || c == '.' ? cell * 0.42f : cell;

        // 「NEW RECORD!」の札: 大きい所から落ちてきて押され、少し傾いて止まる。
        private void RecordStamp(ShapeBrush b, float t, in Look look)
        {
            float s = t - Stamp;
            if (s < -0.1f)
            {
                return;
            }
            float fall = UiEase.InCubic(UiEase.Clamp01((s + 0.1f) / 0.1f));
            float scale = s < 0f ? Mathf.Lerp(2.1f, 1f, fall) : 1f - 0.05f * Mathf.Exp(-s * 14f) * Mathf.Cos(s * 36f);
            var at = new Vector2(Shift(HeadlineY), HeadlineY);
            if (s >= 0f && s < 0.45f)
            {
                float p = UiEase.Span(s, 0f, 0.4f);
                for (int i = 0; i < 2; i++)
                {
                    float wide = UiEase.Expo(p) * (70f - i * 30f);
                    float thin = (12f - i * 5f) * (1f - p) * (1f - p);
                    if (thin > 0.4f)
                    {
                        Outline(b, at, 270f + wide, 34f + wide * 0.6f, thin, i == 0 ? Color.white : look.Color);
                    }
                }
                ActParts.Shards(b, at + new Vector2(-250f, 0f), 71, 7, 185f, 60f, 10f, 190f, 26f, p, look.Color, Color.white);
                ActParts.Shards(b, at + new Vector2(250f, 0f), 72, 7, -5f, 60f, 10f, 190f, 26f, p, look.Color, Color.white);
            }
            float alpha = UiEase.Clamp01((s + 0.1f) / 0.04f);
            b.Save();
            b.Move(at);
            b.Rotate(-2.5f * fall);
            b.Scale(scale);
            b.Slant(8f, -7f, 540f, 66f, ScreenCuts.Slant, ActParts.Fade(Color.white, alpha));
            b.Slant(0f, 0f, 540f, 66f, ScreenCuts.Slant, ActParts.Fade(look.Color, alpha));
            // 2.4 秒ごとに、札の上を白い帯が通る。
            float sweep = Mathf.Repeat(Mathf.Max(0f, s - 0.6f), 2.4f) / 0.5f;
            if (s > 0.6f && sweep < 1f)
            {
                b.Save();
                Vector2 inward = new Vector2(1f, -ScreenCuts.Slant).normalized;
                b.ClipHalf(new Vector2(-270f, 0f), inward);
                b.ClipHalf(new Vector2(270f, 0f), -inward);
                b.Slant(Mathf.Lerp(-340f, 340f, UiEase.Glide(sweep)), 0f, 64f, 66f, ScreenCuts.Slant, ActParts.Fade(Color.white, 0.6f));
                b.Restore();
            }
            ShapeBrush.Layout(Record, RecordSize, 0.5f, 0.05f, _lefts);
            for (int i = 0; i < Record.Length; i++)
            {
                b.Save();
                b.Move(_lefts[i], -RecordSize * 0.5f);
                b.Lean(0.2f);
                b.Letter(Record[i], RecordSize, ActParts.Fade(ActParts.Ink, alpha));
                b.Restore();
            }
            b.Restore();
        }

        private static void Outline(ShapeBrush b, Vector2 at, float w, float h, float line, Color color)
        {
            float r = h * ScreenCuts.Slant;
            var a = new Vector2(at.x - w - r, at.y - h);
            var c = new Vector2(at.x + w - r, at.y - h);
            var d = new Vector2(at.x + w + r, at.y + h);
            var e = new Vector2(at.x - w + r, at.y + h);
            b.Line(a, c, line, color);
            b.Line(c, d, line, color);
            b.Line(d, e, line, color);
            b.Line(e, a, line, color);
        }
    }
}
