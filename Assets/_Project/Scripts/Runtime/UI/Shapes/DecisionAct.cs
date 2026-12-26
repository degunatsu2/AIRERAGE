using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 試合の大きな区切り（FINISH!・名前 WINS!・CLEAR!・OVERTIME。docs/15 6.80）。
    /// - 決着（<see cref="PaintFinish"/>）: 2 枚の斜めの刃が左右から走ってきて真ん中でぶつかり、その合わせ目を境に、文字と地の色が反転する。刃は
    ///   すぐに 1 本の帯まで縮んで、試合の画面が見える。最後は合わせ目が右へ走り抜けて、帯が閉じる。
    /// - 延長（<see cref="PaintOvertime"/>）: 警告の縞に挟まれた帯に「OVER」が、少し遅れて「TIME」が反対側からぶつかる。
    /// 文字は字の形（Orbitron）で描く。字の形がない文字（日本語の名前）は描かず、呼ぶ側が字体で重ねる（<see cref="CanDraw"/>・<see cref="Hold"/>）。
    /// </summary>
    public sealed class DecisionAct
    {
        /// <summary>刃がぶつかるまで（秒）。決着の音の頭を、ここに合わせる。</summary>
        public const float Impact = 0.1f;

        /// <summary>「TIME」がぶつかる時刻（秒。延長の音の 2 つ目の山）。</summary>
        public const float SecondHit = 0.23f;

        /// <summary>帯の真ん中の高さ（画面の真ん中から上へ）。</summary>
        public const float Middle = 86f;

        private const float BandHeight = 330f;
        private const float Exit = 0.3f;

        private readonly List<float> _lefts = new List<float>(48);

        public float Flash { get; set; } = 1f;

        /// <summary>text の全部の文字の形があるか（なければ、文字だけ呼ぶ側が字体で描く）。</summary>
        public static bool CanDraw(string text)
        {
            foreach (char letter in text)
            {
                if (letter != ' ' && GlyphShapes.Black.Find(letter) == null)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>帯が出ていて、文字を読める間の濃さ（0〜1。帯の外の説明の文字の出し入れにも使う）。</summary>
        public static float Hold(float t, float seconds) => UiEase.Clamp01((t - Impact - 0.08f) / 0.1f) * UiEase.Clamp01((seconds - Exit - t) / 0.08f + 1f);

        /// <summary>
        /// 決着の帯の、真ん中の高さ（画面の真ん中から上へ）と半分の高さ。1080 の画面で数える。出ていなければ false。帯に重なる札を隠すのに使う。
        /// </summary>
        public static bool TryGetBand(float t, float seconds, out float middle, out float half)
        {
            float shrink = UiEase.Expo(UiEase.Span(t, Impact + 0.05f, 0.3f));
            middle = Middle * shrink;
            half = Mathf.Lerp(1200f, BandHeight, shrink) * 0.5f;
            return t > Impact * 0.5f && t < seconds - 0.06f;
        }

        /// <summary>延長（OVERTIME）の帯の半分の高さ（真ん中は <see cref="Middle"/>）。出ていなければ false。帯に重なる札を隠すのに使う。</summary>
        public static bool TryGetOvertimeBand(float t, float seconds, out float half)
        {
            half = BandHeight * 0.5f * UiEase.Expo(UiEase.Span(t, 0f, 0.16f));
            return t >= 0f && t < seconds - 0.06f;
        }

        /// <summary>決着。t は出してからの秒、seconds は全体の長さ。confetti は紙吹雪を舞わせるか（タイムアタックのクリア）。</summary>
        public void PaintFinish(ShapeBrush b, float width, float t, float seconds, string text, Color accent, bool confetti)
        {
            if (t < 0f || t >= seconds)
            {
                return;
            }
            float reach = width * 0.5f + ScreenCuts.Reach + 60f;
            float close = UiEase.InQuint(UiEase.Span(t, 0f, Impact));
            float shrink = UiEase.Expo(UiEase.Span(t, Impact + 0.05f, 0.3f));
            float leave = UiEase.InQuint(UiEase.Span(t, seconds - Exit, 0.2f));
            float shut = UiEase.Expo(UiEase.Span(t, seconds - 0.12f, 0.12f));
            float height = Mathf.Lerp(1200f, BandHeight, shrink) * (1f - shut);
            float seam = 36f * UiEase.Span(t, Impact, seconds) + (reach + 200f) * leave;
            float middle = Middle * shrink;
            bool flash = Flash > 0.5f && t >= Impact && t < Impact + 0.034f;
            Color left = flash ? Color.white : accent;
            Color right = ActParts.Ink;

            b.Save();
            b.Move(0f, middle);
            float gapL = Mathf.Lerp(-reach * 2f, 0f, close);
            float gapR = Mathf.Lerp(reach * 2f, 0f, close);
            float half = height * 0.5f;
            float r = half * ScreenCuts.Slant;
            // 左の刃と右の刃（合わせ目は斜め）。
            b.Quad(new Vector2(-reach * 2f, -half), new Vector2(seam + gapL - r, -half), new Vector2(seam + gapL + r, half), new Vector2(-reach * 2f, half), left);
            b.Quad(new Vector2(seam + gapR - r, -half), new Vector2(reach * 2f, -half), new Vector2(reach * 2f, half), new Vector2(seam + gapR + r, half), right);
            if (t >= Impact)
            {
                b.Save();
                b.ClipRect(0f, 0f, reach * 4f, height);
                bool drawn = CanDraw(text);
                for (int side = 0; side < 2; side++)
                {
                    b.Save();
                    b.ClipHalf(new Vector2(seam, 0f), new Vector2(side == 0 ? -1f : 1f, (side == 0 ? 1f : -1f) * ScreenCuts.Slant));
                    Color ground = side == 0 ? left : right;
                    Rows(b, width, t, text, drawn, Color.Lerp(ground, side == 0 ? ActParts.Ink : accent, side == 0 ? 0.16f : 0.3f));
                    if (drawn)
                    {
                        Slam(b, width, t - Impact, text, side == 0 ? ActParts.Ink : Color.white, side == 0 ? new Color(1f, 1f, 1f, 0.9f) : accent);
                    }
                    b.Restore();
                }
                b.Restore();
                // 合わせ目の光る線。ぶつかった瞬間は太く、すぐに細い線になる。
                float line = Mathf.Lerp(64f, 5f, UiEase.Expo(UiEase.Span(t, Impact, 0.16f))) * (1f - leave);
                float over = half + 40f * (1f - shrink);
                b.Line(new Vector2(seam - over * ScreenCuts.Slant, -over), new Vector2(seam + over * ScreenCuts.Slant, over), line, Color.white);
                Edge(b, reach, half, seam, accent);
            }
            b.Restore();
            if (t < Impact)
            {
                return;
            }
            float burst = UiEase.Span(t, Impact, 0.62f);
            var at = new Vector2(0f, middle);
            ActParts.Shards(b, at, 41, 12, 72f, 38f, 60f, 1000f, 72f, burst, Color.white, accent, ActParts.Ink);
            ActParts.Shards(b, at, 43, 12, 252f, 38f, 60f, 1000f, 72f, burst, accent, Color.white, ActParts.Ink);
            if (confetti)
            {
                Confetti(b, width, t - Impact, seconds - Impact, accent);
            }
        }

        // 帯の上下の縁の細い線（合わせ目から左右へ走る）。
        private static void Edge(ShapeBrush b, float reach, float half, float seam, Color accent)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float y = side * (half - 9f);
                float x = seam + y * ScreenCuts.Slant;
                b.Quad(new Vector2(-reach * 2f, y - 2f), new Vector2(x, y - 2f), new Vector2(x, y + 2f), new Vector2(-reach * 2f, y + 2f), ActParts.Fade(ActParts.Ink, 0.75f));
                b.Quad(new Vector2(x, y - 2f), new Vector2(reach * 2f, y - 2f), new Vector2(reach * 2f, y + 2f), new Vector2(x, y + 2f), ActParts.Fade(accent, 0.9f));
            }
        }

        // 帯の奥で流れる、縁取りの文字の列（字の形がないときは縞）。
        private static void Rows(ShapeBrush b, float width, float t, string text, bool drawn, Color color)
        {
            float flow = UiEase.Expo(UiEase.Span(t, Impact, 0.8f)) * 420f + t * 90f;
            if (!drawn)
            {
                b.Save();
                b.Lean(ScreenCuts.Slant);
                b.Stripes(new Rect(-width, -620f, width * 2f, 1240f), 0f, 120f, 0.34f, flow, color);
                b.Restore();
                return;
            }
            const float Size = 250f;
            float one = ShapeBrush.Width(text, Size, 0.04f) + 110f;
            for (int row = -2; row <= 2; row++)
            {
                float x = ((row & 1) == 0 ? -flow : flow) + row * 210f;
                x -= one * Mathf.Floor((x + width * 0.5f) / one) + one;
                for (; x < width * 0.5f + one; x += one)
                {
                    b.TextOutline(text, x, row * 300f - Size * 0.5f, Size, 0f, 4f, color, 0.04f);
                }
            }
        }

        // 叩きつけられる文字（ぶつかってから t 秒）。1 文字ずつ、真ん中から外へ少し遅れて着く。
        private void Slam(ShapeBrush b, float width, float t, string text, Color ink, Color shade)
        {
            float size = Mathf.Min(196f, width * 0.76f / Mathf.Max(0.01f, ShapeBrush.Width(text, 1f, 0.03f)));
            ShapeBrush.Layout(text, size, 0.5f, 0.03f, _lefts);
            float grow = 1f + 0.05f * UiEase.Span(t, 0.1f, 1.8f);
            float shadow = size * 0.06f * UiEase.Expo(UiEase.Span(t, 0.12f, 0.2f));
            b.Save();
            b.Scale(grow);
            b.Lean(0.16f);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < text.Length; i++)
                {
                    GlyphShapes.Glyph glyph = GlyphShapes.Black.Find(text[i]);
                    if (glyph == null)
                    {
                        continue;
                    }
                    float away = Mathf.Abs(i - (text.Length - 1) * 0.5f);
                    float p = UiEase.Expo(UiEase.Span(t, away * 0.012f, 0.22f));
                    float middle = (glyph.Left + glyph.Right) * 0.5f * size;
                    b.Save();
                    b.Move((_lefts[i] + middle) * Mathf.Lerp(1.7f, 1f, p), 0f);
                    b.Scale(Mathf.Lerp(2.3f, 1f, p));
                    b.Move(-middle + (pass == 0 ? shadow : 0f), -size * 0.5f - (pass == 0 ? shadow : 0f));
                    b.Letter(text[i], size, pass == 0 ? shade : ink);
                    b.Restore();
                }
            }
            b.Restore();
        }

        // 紙吹雪（上へ噴き上がり、ひらひら落ちる）。
        private static void Confetti(ShapeBrush b, float width, float t, float seconds, Color accent)
        {
            float gone = 1f - UiEase.Span(t, seconds - 0.4f, 0.4f);
            for (int i = 0; i < 70; i++)
            {
                float n0 = ActParts.Noise(71, i * 4);
                float n1 = ActParts.Noise(71, i * 4 + 1);
                float n2 = ActParts.Noise(71, i * 4 + 2);
                float n3 = ActParts.Noise(71, i * 4 + 3);
                float s = t - n3 * 0.12f;
                if (s <= 0f)
                {
                    continue;
                }
                int side = i % 2 == 0 ? -1 : 1;
                float up = 900f + 1100f * n1;
                float x = side * (width * 0.5f + 20f) - side * (220f + 900f * n0) * UiEase.Expo(Mathf.Min(1f, s / 1.6f)) + 26f * Mathf.Sin(s * 5f + n2 * 9f);
                float y = -560f + up * (1f - Mathf.Exp(-2.2f * s)) * 1.1f - 330f * s * s * 0.5f;
                b.Save();
                b.Move(x, y);
                b.Rotate(n2 * 360f + s * (n0 - 0.5f) * 520f);
                b.Scale(1f, Mathf.Cos(s * (5f + 5f * n1) + n2 * 6f));
                Color color = i % 4 == 0 ? Color.white : i % 4 == 1 ? accent : i % 4 == 2 ? new Color(1f, 0.42f, 0.5f) : new Color(0.3f, 0.82f, 1f);
                b.Slant(0f, 0f, 26f, 15f, 0.3f, ActParts.Fade(color, gone));
                b.Restore();
            }
        }

        /// <summary>延長。beat は曲の拍（縁の縞が拍で跳ねる。曲がなければ秒 × 2）。</summary>
        public void PaintOvertime(ShapeBrush b, float width, float t, float seconds, Color accent, double beat)
        {
            if (t < 0f || t >= seconds)
            {
                return;
            }
            float reach = width * 0.5f + 80f;
            float open = UiEase.Expo(UiEase.Span(t, 0f, 0.16f));
            float leave = UiEase.InQuint(UiEase.Span(t, seconds - 0.24f, 0.24f));
            float second = UiEase.Span(t, SecondHit, 0.4f);
            float kick = second > 0f ? Mathf.Exp(-9f * (t - SecondHit)) : 0f;
            float half = (BandHeight * 0.5f + 34f * kick) * open;
            bool flash = Flash > 0.5f && (t < 0.034f || (t >= SecondHit && t < SecondHit + 0.034f));
            float pulse = Mathf.Exp(-5f * (float)(beat - System.Math.Floor(beat)));
            b.Save();
            b.Move(0f, Middle);
            for (int side = -1; side <= 1; side += 2)
            {
                // 出るときは、上の半分は左へ・下の半分は右へ走り去る。
                b.Save();
                b.Move(-side * leave * (width + 200f), 0f);
                b.ClipHalf(Vector2.zero, new Vector2(0f, side));
                b.Rect(0f, 0f, reach * 2f, half * 2f, flash ? accent : ActParts.Fade(ActParts.Ink, 0.94f));
                // 警告の縞（上は左へ、下は右へ流れる）。
                float stripe = 34f + 10f * pulse;
                float y = side * (half - stripe * 0.5f);
                if (half > stripe)
                {
                    b.Rect(0f, y, reach * 2f, stripe, accent);
                    b.Save();
                    b.Move(0f, y);
                    b.Lean(0.9f);
                    b.Stripes(new Rect(-reach - 60f, -stripe * 0.5f, reach * 2f + 120f, stripe), 0f, 84f, 0.46f, side * -(t * 260f + 40f * (float)beat), ActParts.Ink);
                    b.Restore();
                }
                b.Save();
                b.ClipRect(0f, 0f, reach * 2f, half * 2f - 60f);
                Overtime(b, width, t, flash ? ActParts.Ink : Color.white, flash ? Color.white : accent);
                b.Restore();
                b.Restore();
            }
            b.Restore();
            if (second > 0f)
            {
                float burst = UiEase.Span(t, SecondHit, 0.5f);
                var at = new Vector2(0f, Middle);
                ActParts.Shards(b, at, 51, 10, 90f, 50f, 120f, 620f, 58f, burst, Color.white, accent, ActParts.Ink);
                ActParts.Shards(b, at, 53, 10, 270f, 50f, 120f, 620f, 58f, burst, accent, Color.white, ActParts.Ink);
            }
        }

        private static void Overtime(ShapeBrush b, float width, float t, Color ink, Color shade)
        {
            const string First = "OVER";
            const string Second = "TIME";
            float size = Mathf.Min(176f, width * 0.76f / ShapeBrush.Width(First + Second, 1f, 0.03f));
            float w0 = ShapeBrush.Width(First, size, 0.03f);
            float w1 = ShapeBrush.Width(Second, size, 0.03f);
            float gap = size * 0.12f;
            float left = -(w0 + gap + w1) * 0.5f;
            // 1 つ目は真ん中に着き、2 つ目がぶつかると、はね返りながら場所を空ける。
            float first = UiEase.Expo(UiEase.Span(t, 0f, 0.17f));
            float push = UiEase.Spring(UiEase.Span(t, SecondHit, 0.36f), 1.6f, 6f);
            float second = UiEase.InQuint(UiEase.Span(t, SecondHit - 0.1f, 0.1f));
            float shake = t >= SecondHit ? Mathf.Exp(-12f * (t - SecondHit)) * 16f * Mathf.Sin((t - SecondHit) * 90f) : 0f;
            float shadow = size * 0.06f * UiEase.Expo(UiEase.Span(t, 0.1f, 0.2f));
            float grow = 1f + 0.045f * UiEase.Span(t, SecondHit + 0.1f, 1.6f);
            b.Save();
            b.Scale(grow);
            b.Lean(0.16f);
            float x0 = Mathf.Lerp(-w0 * 0.5f, left, push) + (1f - first) * -520f;
            float x1 = left + w0 + gap + (1f - second) * (width * 0.6f + 300f) + shake;
            for (int pass = 0; pass < 2; pass++)
            {
                float d = pass == 0 ? shadow : 0f;
                b.Save();
                b.Move(x0 + w0 * 0.5f, 0f);
                b.Scale(Mathf.Lerp(1.8f, 1f, first));
                b.Text(First, -w0 * 0.5f + d, -size * 0.5f - d, size, 0f, pass == 0 ? shade : ink, 0.03f);
                b.Restore();
                if (t >= SecondHit - 0.1f)
                {
                    b.Text(Second, x1 + d, -size * 0.5f - d, size, 0f, pass == 0 ? shade : ink, 0.03f);
                }
            }
            b.Restore();
        }
    }
}
