using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 試合の始まりの合図（ON YOUR MARKS → GET READY…… → ROLL!。docs/15 6.80）。曲の拍に合わせて、同じ 1 本の帯が姿を変えていく。
    /// - ON YOUR MARKS: 白い線が画面を走り抜け、線が上下に開いて黒い帯になり、単語が 1 つずつ叩きつけられる。帯の下の縁が、始まりまでのゲージ
    ///   （緑 → 黄 → 赤）。
    /// - GET READY: 前の言葉が真ん中で切れて左右へ飛び、文字が上下から噛み合う。字間が詰まり、「……」の点が 1 つずつ灯って、最後に帯ごと 1 本の
    ///   線まで潰れる（ため）。
    /// - ROLL!: 線が白く弾け、帯が上下へ飛び去る（開放）。大きな文字を残して、最後は文字が転がりながら右へ走り去る。
    /// 時刻は「ROLL! の何秒前か」だけで決まる（前のコマの状態を持たない）。
    /// </summary>
    public sealed class RoundCallAct
    {
        public const string Marks = "ON YOUR MARKS";
        public const string Ready = "GET READY";
        public const string Go = "ROLL!";

        /// <summary>始まってから、文字が去り終わるまで（秒）。</summary>
        public const float GoSeconds = 0.8f;

        /// <summary>ON YOUR MARKS の拍より、これだけ早く線が走り始める（秒）。</summary>
        public const float Lead = 0.12f;

        private const float Middle = 60f;
        private const int Dots = 6;

        // ROLL! で弾ける帯の、開ききった半分の高さと、真ん中から離れるまでの秒。
        private const float SheetHalf = 400f;
        private const float SheetSeconds = 0.14f;

        private readonly List<float> _lefts = new List<float>(32);

        /// <summary>縁や影の色（ステージの色を明るくしたもの）。</summary>
        public Color Accent { get; set; } = new Color(0.22f, 0.78f, 1f);

        /// <summary>白く弾ける強さ（オプションの「光の点滅を弱める」。0〜1）。</summary>
        public float Flash { get; set; } = 1f;

        /// <summary>震えの強さ（オプションの「画面の揺れを弱める」。0〜1）。</summary>
        public float Shake { get; set; } = 1f;

        /// <summary>
        /// 1 枚を描く。before は ROLL! までの秒（始まった後は負）、marks と ready は、それぞれの言葉を ROLL! の何秒前に出すか。
        /// </summary>
        public void Paint(ShapeBrush b, float width, float before, float marks, float ready)
        {
            if (before > marks + Lead || before <= -GoSeconds)
            {
                return;
            }
            if (before > 0f)
            {
                PaintBand(b, width, before, marks, ready);
            }
            else
            {
                PaintGo(b, width, -before);
            }
        }

        /// <summary>
        /// 合図の帯（ROLL! の後は、大きな文字）が隠す範囲。真ん中の高さ（画面の真ん中から上へ）・半分の幅と高さ・傾き（度。右が上がる）。1080 の画面で
        /// 数える。出ていなければ false。題の文字に重なる札（番号・所持コイン・照準の距離）を隠すのに使う。
        /// </summary>
        public static bool TryGetCover(float width, float before, float marks, float ready, out float middle, out Vector2 half, out float tilt)
        {
            middle = Middle;
            half = new Vector2(width * 0.5f + 90f, 0f);
            tilt = 0f;
            if (before > 0f)
            {
                Band(before, marks, ready, out float height, out tilt, out _, out _);
                half.y = height * 0.5f;
                return before < marks;
            }
            if (before > -SheetSeconds)
            {
                // 弾けた帯が真ん中から離れるまでは、画面のほとんどが帯の下になる。
                half.y = SheetHalf;
                return true;
            }
            // 文字は、右から順に走り去る（0.46 秒から）。
            half = new Vector2(width * 0.35f, GoSize(width) * 0.62f);
            return before > -(GoSeconds - 0.2f);
        }

        private static float GoSize(float width) => Mathf.Min(330f, width * 0.66f / ShapeBrush.Width(Go, 1f, 0.03f));

        // 帯の高さと傾き。crush は最後の 0.12 秒で線まで潰れる進み、wait は GET READY の間のためる進み。
        private static void Band(float before, float marks, float ready, out float height, out float tilt, out float crush, out float wait)
        {
            float t = marks - before;
            float u = ready - before;
            crush = UiEase.InQuint(1f - UiEase.Clamp01(before / 0.12f));
            float open = UiEase.Expo(UiEase.Span(t, 0f, 0.2f));
            float second = UiEase.Expo(UiEase.Span(u, 0f, 0.16f));
            wait = UiEase.Span(u, 0.12f, Mathf.Max(0.1f, ready - 0.12f));
            height = 236f * open + 74f * second - 66f * UiEase.InCubic(wait);
            height = Mathf.Lerp(height, 7f, crush);
            tilt = Mathf.Lerp(-7f, -3.2f, open);
            tilt = Mathf.Lerp(tilt, 2.6f, UiEase.Spring(UiEase.Span(u, 0f, 0.3f), 1.5f, 6f));
            tilt = Mathf.Lerp(tilt, 0f, crush);
        }

        private void PaintBand(ShapeBrush b, float width, float before, float marks, float ready)
        {
            float t = marks - before;
            float u = ready - before;
            Band(before, marks, ready, out float height, out float tilt, out float crush, out float wait);
            float reach = width * 0.5f + 90f;

            b.Save();
            b.Move(0f, Middle);
            b.Rotate(tilt);
            if (t < 0f)
            {
                // 線が走り抜ける。
                float head = Mathf.Lerp(-reach, reach, UiEase.Sweep(UiEase.Span(t, -Lead, Lead)));
                b.Quad(new Vector2(-reach, -1f), new Vector2(head, -4.5f), new Vector2(head, 4.5f), new Vector2(-reach, 1f), Color.white);
                b.Diamond(new Vector2(head, 0f), 22f, Color.white);
                b.Restore();
                return;
            }

            // 帯。GET READY の瞬間だけ、合図の色に光る。最後は白へ。
            float hit = Mathf.Max(1f - UiEase.Span(t, 0f, 0.07f), u >= 0f ? 1f - UiEase.Span(u, 0f, 0.07f) : 0f);
            Color fill = Color.Lerp(new Color(ActParts.Ink.r, ActParts.Ink.g, ActParts.Ink.b, 0.93f), Accent, hit * 0.9f);
            fill = Color.Lerp(fill, Accent, UiEase.Clamp01(crush * 3f));
            fill = Color.Lerp(fill, Color.white, UiEase.Clamp01(crush * 2f - 0.6f));
            b.Rect(0f, 0f, reach * 2f, height, fill);
            b.Save();
            b.ClipRect(0f, 0f, reach * 2f, height);
            PaintBack(b, width, reach, height, t, u);
            float squash = Mathf.Max(0.02f, 1f - crush);
            b.Save();
            b.Scale(1f, squash);
            if (u < 0.12f)
            {
                PaintMarks(b, width, t, u);
            }
            if (u >= 0f)
            {
                PaintReady(b, width, u, wait);
            }
            b.Restore();
            b.Restore();

            // 上の縁の線と、下の縁のゲージ。
            float edge = height * 0.5f;
            float run = UiEase.Expo(UiEase.Span(t, 0f, 0.24f));
            float line = Mathf.Lerp(5f, 2f, crush);
            b.Rect(0f, edge, reach * 2f, line, Color.Lerp(Color.white, Accent, run));
            float gauge = Mathf.Lerp(15f, 3f, crush);
            float y = -edge - gauge * 0.5f + 1f;
            b.Rect(0f, y, reach * 2f, gauge, new Color(0.02f, 0.03f, 0.05f, 0.9f));
            float full = UiEase.Clamp01(t / Mathf.Max(0.01f, marks));
            ActParts.HeatBar(b, -reach, reach * 2f, y, gauge, full, 1f);
            float tip = -reach + reach * 2f * full;
            b.Diamond(new Vector2(tip, y), gauge * 1.25f * (1f - crush), Color.white);
            b.Restore();
        }

        // 帯の奥: 大きな縁取りの文字がゆっくり流れ、両端の斜めの縞が真ん中へ向かう。
        private void PaintBack(ShapeBrush b, float width, float reach, float height, float t, float u)
        {
            string word = u >= 0f ? Ready : Marks;
            const float Size = 208f;
            float one = ShapeBrush.Width(word, Size, 0.05f) + 120f;
            float x = -Mathf.Repeat(t * 150f, one) - one;
            Color rows = ActParts.Fade(Accent, 0.2f);
            for (; x < reach + one; x += one)
            {
                b.TextOutline(word, x - reach, -Size * 0.5f, Size, 0f, 4f, rows, 0.05f);
            }
            Color stripe = ActParts.Fade(Accent, 0.85f);
            float grow = UiEase.Expo(UiEase.Span(t, 0.02f, 0.3f)) * width * 0.1f;
            for (int side = -1; side <= 1; side += 2)
            {
                b.Save();
                b.Scale(side, 1f);
                // 外側ほど太く、真ん中へ向かうほど細くなる縞。
                float march = Mathf.Repeat(t * 210f, 46f);
                for (int i = 0; i < 9; i++)
                {
                    float at = reach - i * 46f - march + 46f;
                    float thick = 26f * UiEase.Clamp01(1f - (reach - at) / Mathf.Max(1f, grow * 1.9f));
                    if (thick > 0.6f)
                    {
                        b.Slant(at, 0f, thick, height + 4f, -ScreenCuts.Slant * side, stripe);
                    }
                }
                b.Restore();
            }
        }

        private void PaintMarks(ShapeBrush b, float width, float t, float u)
        {
            float size = Mathf.Min(138f, width * 0.7f / ShapeBrush.Width(Marks, 1f, 0.02f));
            ShapeBrush.Layout(Marks, size, 0.5f, 0.02f, _lefts);
            float cut = UiEase.InQuint(UiEase.Span(u, -0.125f, 0.145f));
            float slash = UiEase.Expo(UiEase.Span(u, -0.11f, 0.08f));
            for (int half = 0; half < (cut > 0f ? 2 : 1); half++)
            {
                b.Save();
                if (cut > 0f)
                {
                    // 真ん中で切れて、上は右へ・下は左へ飛ぶ。
                    b.ClipHalf(Vector2.zero, half == 0 ? Vector2.up : Vector2.down);
                    b.Move((half == 0 ? 1f : -1f) * cut * (width * 0.75f + 400f), 0f);
                }
                b.Lean(0.16f);
                // 着いた後も、少しずつ大きくなり続ける（止まって見えない）。
                b.Scale(1f + 0.04f * UiEase.Span(t, 0.2f, 1.2f));
                int word = 0;
                int from = 0;
                for (int i = 0; i <= Marks.Length; i++)
                {
                    if (i < Marks.Length && Marks[i] != ' ')
                    {
                        continue;
                    }
                    PaintWord(b, from, i, size, t - word * 0.05f);
                    word++;
                    from = i + 1;
                }
                b.Restore();
            }
            if (slash > 0f && u < 0.06f)
            {
                float reach = width * 0.5f + 90f;
                float thick = 9f * (1f - UiEase.Span(u, 0f, 0.06f));
                b.Quad(new Vector2(-reach, -1f), new Vector2(Mathf.Lerp(-reach, reach, slash), -thick), new Vector2(Mathf.Lerp(-reach, reach, slash), thick), new Vector2(-reach, 1f), Color.white);
            }
        }

        // ON YOUR MARKS の 1 語（from から to の手前まで）: 大きく右から叩きつけ、着いてから影が離れる。
        private void PaintWord(ShapeBrush b, int from, int to, float size, float t)
        {
            if (t < 0f)
            {
                return;
            }
            float p = UiEase.Expo(UiEase.Span(t, 0f, 0.17f));
            float shadow = 8f * UiEase.Expo(UiEase.Span(t, 0.07f, 0.16f));
            float middle = (_lefts[from] + _lefts[to - 1]) * 0.5f + size * 0.4f;
            b.Save();
            b.Move(middle + (1f - p) * 260f, 0f);
            b.Scale(Mathf.Lerp(1.75f, 1f, p));
            b.Move(-middle, -size * 0.5f);
            Color ink = Color.Lerp(Accent, Color.white, UiEase.Span(t, 0.03f, 0.05f));
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = from; i < to; i++)
                {
                    b.Save();
                    b.Move(_lefts[i] + (pass == 0 ? shadow : 0f), pass == 0 ? -shadow : 0f);
                    if (pass == 0)
                    {
                        b.Letter(Marks[i], size, Accent);
                    }
                    else
                    {
                        b.Letter(Marks[i], size, ink);
                    }
                    b.Restore();
                }
            }
            b.Restore();
        }

        private void PaintReady(ShapeBrush b, float width, float u, float wait)
        {
            const float Dot = 0.3f;
            float tracking = Mathf.Lerp(0.2f, 0.01f, UiEase.InCubic(wait));
            float unit = ShapeBrush.Width(Ready, 1f, 0.2f) + Dots * Dot + 0.3f;
            float size = Mathf.Min(150f, width * 0.74f / unit);
            float word = ShapeBrush.Width(Ready, size, tracking);
            float dots = (Dots * Dot + 0.12f) * size;
            float left = -(word + dots) * 0.5f;
            ShapeBrush.Layout(Ready, size, 0f, tracking, _lefts);
            // 近づくほど細かく震える。
            float shake = 5f * Shake * UiEase.InCubic(wait);
            int step = Mathf.FloorToInt(u * 60f);
            b.Save();
            b.Move((ActParts.Noise(step, 1) - 0.5f) * 2f * shake, (ActParts.Noise(step, 2) - 0.5f) * 2f * shake);
            b.Lean(0.16f);
            for (int i = 0; i < Ready.Length; i++)
            {
                float t = u - i * 0.012f;
                if (t < 0f || Ready[i] == ' ')
                {
                    continue;
                }
                // 上と下から交互に噛み合う。
                float p = UiEase.Expo(UiEase.Span(t, 0f, 0.15f));
                float y = -size * 0.5f + (i % 2 == 0 ? 1f : -1f) * (1f - p) * size * 1.7f;
                float shadow = 8f * UiEase.Expo(UiEase.Span(t, 0.07f, 0.14f));
                b.Save();
                b.Move(left + _lefts[i] + shadow, y - shadow);
                b.Letter(Ready[i], size, Accent);
                b.Restore();
                b.Save();
                b.Move(left + _lefts[i], y);
                b.Letter(Ready[i], size, Color.white);
                b.Restore();
            }
            // 「……」: 点が 1 つずつ灯る（始まりまでの残り）。
            for (int i = 0; i < Dots; i++)
            {
                float t = u - 0.06f - i * 0.016f;
                if (t < 0f)
                {
                    continue;
                }
                bool lit = wait >= (float)(i + 1) / (Dots + 1);
                float pop = UiEase.Expo(UiEase.Span(t, 0f, 0.14f));
                float beat = lit ? 1f + 0.7f * (1f - UiEase.Expo(UiEase.Span(wait - (float)(i + 1) / (Dots + 1), 0f, 0.16f))) : 1f;
                var at = new Vector2(left + word + size * (0.24f + i * Dot), -size * 0.36f);
                b.Diamond(at, size * 0.12f * pop * beat, lit ? Color.white : ActParts.Fade(Accent, 0.45f));
            }
            b.Restore();
        }

        private void PaintGo(ShapeBrush b, float width, float s)
        {
            float reach = width * 0.5f + 90f;
            var center = new Vector2(0f, Middle);

            // 弾ける帯: 白 → 合図の色の 2 段で開き、真ん中から上下へ飛び去る。
            float burst = UiEase.Expo(UiEase.Span(s, -0.02f, 0.06f));
            float split = UiEase.Expo(UiEase.Span(s, 0.05f, 0.26f));
            bool white = s < 0.034f;
            Color sheet = white ? ActParts.Fade(Color.white, Mathf.Lerp(0.4f, 1f, Flash)) : ActParts.Fade(Accent, Mathf.Lerp(0.55f, 1f, Flash));
            float outer = Mathf.Lerp(8f, SheetHalf, burst) + 420f * split;
            float inner = 520f * split;
            if (split < 1f && outer > inner)
            {
                b.Save();
                b.Move(center);
                for (int side = -1; side <= 1; side += 2)
                {
                    float lean = 60f * split * side;
                    b.Quad(new Vector2(-reach, side * inner - lean), new Vector2(reach, side * inner + lean), new Vector2(reach, side * outer + lean), new Vector2(-reach, side * outer - lean), sheet);
                }
                b.Restore();
            }

            // 集中線は 3 コマごとに描き直す。
            if (s < 0.24f)
            {
                ActParts.Rays(b, center, width, 34, 0.42f + 0.4f * UiEase.Span(s, 0f, 0.24f), 0.016f * (1f - UiEase.Span(s, 0.05f, 0.19f)), Mathf.FloorToInt(s * 20f), Color.white);
            }

            // 菱形の衝撃の輪。
            float ring = UiEase.Expo(UiEase.Span(s, 0.02f, 0.44f));
            float thick = 120f * (1f - UiEase.Span(s, 0.02f, 0.36f));
            if (thick > 0.5f && ring > 0f)
            {
                b.Ring(center, Mathf.Lerp(150f, 1050f, ring), thick, 4, 0f, white ? ActParts.Ink : Accent);
                b.Ring(center, Mathf.Lerp(90f, 760f, ring), thick * 0.3f, 4, 0f, Color.white);
            }
            ActParts.Shards(b, center, 11, 11, 0f, 34f, 240f, 900f, 66f, UiEase.Span(s, 0.02f, 0.5f), Color.white, Accent, ActParts.Ink);
            ActParts.Shards(b, center, 23, 11, 180f, 34f, 240f, 900f, 66f, UiEase.Span(s, 0.02f, 0.5f), Accent, Color.white, ActParts.Ink);

            PaintRoll(b, width, s, white);
        }

        private void PaintRoll(ShapeBrush b, float width, float s, bool white)
        {
            float size = GoSize(width);
            float land = UiEase.Expo(UiEase.Span(s, 0f, 0.2f));
            float drift = 0.05f * UiEase.Span(s, 0.12f, 0.4f);
            float scale = Mathf.Lerp(1.42f, 1f, land) + drift;
            ShapeBrush.Layout(Go, size, 0.5f, 0.03f, _lefts);
            float outline = size * 0.085f;

            // 広がりながら消える、縁取りの写し。
            for (int echo = 1; echo <= 3; echo++)
            {
                float p = UiEase.Span(s, 0.04f + echo * 0.03f, 0.34f);
                if (p <= 0f || p >= 1f)
                {
                    continue;
                }
                b.Save();
                b.Move(0f, Middle);
                b.Scale(1f + 0.24f * echo * UiEase.Expo(p));
                b.Lean(0.2f);
                b.TextOutline(Go, 0f, -size * 0.5f, size, 0.5f, 7f * (1f - p), ActParts.Fade(echo == 2 ? Color.white : Accent, 0.9f * (1f - p)), 0.03f);
                b.Restore();
            }

            b.Save();
            b.Move(0f, Middle);
            b.Scale(scale);
            float shadow = size * 0.055f * UiEase.Expo(UiEase.Span(s, 0.05f, 0.18f));
            // 影 → 縁 → 芯の順に、全部の文字を重ねる。
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < Go.Length; i++)
                {
                    // 右の文字から順に、転がりながら走り去る。
                    float away = UiEase.InCubic(UiEase.Span(s, 0.46f + (Go.Length - 1 - i) * 0.02f, 0.26f));
                    if (away >= 1f)
                    {
                        continue;
                    }
                    GlyphShapes.Glyph glyph = GlyphShapes.Black.Find(Go[i]);
                    float middle = (glyph.Left + glyph.Right) * 0.5f * size;
                    // 叩きつけた瞬間は 1 文字ずつ少し傾いていて、すぐにそろう。
                    float wobble = (i % 2 == 0 ? -7f : 6f) * (1f - land);
                    b.Save();
                    b.Lean(0.2f * (1f - away));
                    b.Move(_lefts[i] + middle + away * (width * 0.62f + 420f), 0f);
                    b.Rotate(wobble - away * 420f);
                    b.Move(-middle, -size * 0.5f);
                    if (pass == 0)
                    {
                        b.Move(shadow, -shadow);
                        b.Letter(Go[i], size, white ? ActParts.Ink : Accent);
                        b.LetterOutline(Go[i], size, outline, white ? ActParts.Ink : Accent);
                    }
                    else if (pass == 1)
                    {
                        b.LetterOutline(Go[i], size, outline, white ? Color.white : ActParts.Ink);
                    }
                    else
                    {
                        b.Letter(Go[i], size, white ? ActParts.Ink : Color.white);
                    }
                    b.Restore();
                }
            }
            b.Restore();
        }
    }
}
