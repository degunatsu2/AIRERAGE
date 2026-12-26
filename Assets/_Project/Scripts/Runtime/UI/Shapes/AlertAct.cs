using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 試合の途中の、画面を横切る知らせの帯（100 枚のコインの予告・ミッション。docs/15 6.80）。1 本の線が左右へ走り、上下へ開いて帯になり、
    /// 題の単語が 1 つずつ右から飛んできて止まる。<see cref="Look.HitEvery"/> を渡すと、単語の止まる時刻と帯の跳ねを、警報の音の拍に合わせる。
    /// 最後は文字が左へ走り去り、帯が線に戻って閉じる。試合の途中なので、画面を覆わない（帯の高さは前と同じ）。
    /// 字の形がない題（日本語）は描かず、呼ぶ側が字体で重ねる（<see cref="DecisionAct.CanDraw"/>・<see cref="Slide"/>・<see cref="Hold"/>）。
    /// </summary>
    public sealed class AlertAct
    {
        /// <summary>線が帯に開き始める時刻（秒）。</summary>
        public const float Open = 0.05f;

        /// <summary>音に合わせないときの、最初の単語が止まる時刻（秒）。</summary>
        public const float Land = 0.2f;

        /// <summary>警報の音の、最初の打音の時刻（秒。tools/audio の jackpot_alarm）。</summary>
        public const float FirstHit = 0.02f;

        /// <summary>帯の傾き（度。右が上がる）。</summary>
        public const float Tilt = 3f;

        /// <summary>帯の高さの半分。</summary>
        public const float Half = 60f;

        private const float Exit = 0.4f;
        private const float Fly = 0.1f;

        private readonly List<float> _lefts = new List<float>(32);
        private readonly List<int> _words = new List<int>(32);
        private string _title;

        /// <summary>見た目。</summary>
        public struct Look
        {
            /// <summary>題（英字だけ描く。描けない文字があれば何も描かない）。</summary>
            public string Title;

            /// <summary>縁・縞・文字の色。</summary>
            public Color Accent;

            /// <summary>虹色か（Accent を使わない）。</summary>
            public bool Rainbow;

            /// <summary>帯の真ん中の高さ（画面の真ん中から上へ）。</summary>
            public float Y;

            /// <summary>警報の打音の間隔（秒。0 なら音に合わせない）と、打音の数。</summary>
            public float HitEvery;
            public int Hits;

            /// <summary>光の強さ（0〜1。「光の点滅を弱める」の設定）。</summary>
            public float Flash;

            /// <summary>題を収める幅（描く座標。画面の右上の順位の札にかからない幅。0 なら画面の幅から決める）。</summary>
            public float Free;
        }

        /// <summary>題と説明の濃さ（0〜1。字体で描く文字に使う）。</summary>
        public static float Hold(float t, float seconds) => UiEase.Clamp01((t - Land + Fly) / 0.06f) * (1f - UiEase.Clamp01((t - seconds + Exit) / 0.2f));

        /// <summary>字体で描く題の横のずれ（描く座標。右から飛んできて止まり、左へ走り去る）。</summary>
        public static float Slide(float t, float seconds, float width) => Arrive(t - Land) * width * 0.5f - UiEase.InCubic(UiEase.Span(t, seconds - Exit, 0.3f)) * width * 0.7f;

        // 飛んでくる文字の、止まる所からのずれ（1 で飛び始め、0 で止まる。s は止まる時刻からの秒）。止まった直後は、少し行きすぎて震えて戻る。
        private static float Arrive(float s)
        {
            if (s < 0f)
            {
                return Mathf.Min(1f, -s / Fly);
            }
            return -0.026f * Mathf.Exp(-13f * s) * Mathf.Sin(46f * s);
        }

        /// <summary>帯が開いているか（線だけの間は false）。</summary>
        public static bool IsOpen(float t, float seconds) => t > Open + 0.05f && t < seconds - 0.08f;

        /// <summary>単語 index が止まる時刻（秒）。</summary>
        public static float LandAt(int index, float hitEvery) => hitEvery > 0f ? FirstHit + hitEvery * (index + 1) : Land + 0.08f * index;

        public void Paint(ShapeBrush b, float width, float t, float seconds, in Look look)
        {
            if (t < 0f || t >= seconds)
            {
                return;
            }
            float reach = width * 0.5f + 140f;
            float kick = Kick(t, look);
            float open = UiEase.OutBack(UiEase.Span(t, Open, 0.17f), 1.5f);
            float shut = UiEase.InCubic(UiEase.Span(t, seconds - 0.13f, 0.1f));
            float half = (Half + 9f * kick) * open * (1f - shut);
            Color tone = look.Rainbow ? SuperAct.Rainbow(t * 0.8f, 1f) : look.Accent;

            b.Save();
            b.Move(0f, look.Y);
            b.Rotate(Tilt);
            // 開く前と閉じた後の、1 本の線。
            float run = UiEase.Expo(UiEase.Span(t, 0f, 0.09f));
            float leave = UiEase.InCubic(UiEase.Span(t, seconds - 0.05f, 0.05f));
            float line = Mathf.Max(0f, 7f * (1f - UiEase.Span(t, Open, 0.08f)) + 7f * shut);
            if (line > 0.2f)
            {
                b.Rect(leave * reach, 0f, reach * 2f * run * (1f - leave), line, Color.white);
            }
            if (half > 1f)
            {
                Band(b, width, reach, half, t, kick, look, tone);
            }
            bool drawn = !string.IsNullOrEmpty(look.Title) && DecisionAct.CanDraw(look.Title);
            if (drawn && half > 1f)
            {
                b.Save();
                b.ClipRect(0f, 0f, reach * 2f, (half - 16f) * 2f);
                Title(b, width, t, seconds, kick, look);
                b.Restore();
            }
            b.Restore();
        }

        // 打音ごとに 1 へ跳ねて消える値。
        private static float Kick(float t, in Look look)
        {
            if (look.HitEvery <= 0f)
            {
                return Mathf.Exp(-10f * Mathf.Max(0f, t - Land)) * (t >= Land ? 1f : 0f);
            }
            int hit = Mathf.Min(look.Hits - 1, Mathf.FloorToInt((t - FirstHit) / look.HitEvery));
            return hit < 0 ? 0f : Mathf.Exp(-9f * (t - FirstHit - hit * look.HitEvery));
        }

        private void Band(ShapeBrush b, float width, float reach, float half, float t, float kick, in Look look, Color tone)
        {
            b.Rect(0f, 0f, reach * 2f, half * 2f, ActParts.Fade(ActParts.Ink, 0.88f));
            // 奥を流れる大きな縁取りの文字。
            b.Save();
            b.ClipRect(0f, 0f, reach * 2f, half * 2f - 34f);
            if (!string.IsNullOrEmpty(look.Title) && DecisionAct.CanDraw(look.Title))
            {
                const float Size = 128f;
                float one = ShapeBrush.Width(look.Title, Size, 0.05f) + 120f;
                float flow = Mathf.Repeat(t * 210f + 300f * UiEase.Expo(UiEase.Span(t, Open, 0.6f)), one);
                b.Save();
                b.Lean(ScreenCuts.Slant * 0.6f);
                for (float x = -reach - flow; x < reach + 60f; x += one)
                {
                    b.TextOutline(look.Title, x, -Size * 0.5f, Size, 0f, 2.5f, ActParts.Fade(tone, 0.17f), 0.05f);
                }
                b.Restore();
            }
            else
            {
                b.Save();
                b.Lean(ScreenCuts.Slant);
                b.Stripes(new Rect(-reach - 40f, -half, reach * 2f + 80f, half * 2f), 0f, 130f, 0.4f, -t * 190f, ActParts.Fade(tone, 0.1f));
                b.Restore();
            }
            b.Restore();
            // 上下の縁: 光る線と、反対向きに流れる斜めの縞。
            for (int side = -1; side <= 1; side += 2)
            {
                float thick = 5f + 5f * kick;
                Edge(b, reach, side * (half - thick * 0.5f), thick, t * side, look);
                const float Hazard = 11f;
                float y = side * (half - thick - Hazard * 0.5f - 2f);
                b.Save();
                b.Move(0f, y);
                b.Lean(0.8f);
                b.Stripes(new Rect(-reach - 40f, -Hazard * 0.5f, reach * 2f + 80f, Hazard), 0f, 42f, 0.5f, -side * (t * 170f), ActParts.Fade(tone, 0.55f + 0.45f * kick * look.Flash));
                b.Restore();
            }
        }

        // 縁の線（虹色なら、色が横へ流れる）。
        private static void Edge(ShapeBrush b, float reach, float y, float thick, float t, in Look look)
        {
            if (!look.Rainbow)
            {
                b.Rect(0f, y, reach * 2f, thick, look.Accent);
                return;
            }
            const int Steps = 14;
            for (int i = 0; i < Steps; i++)
            {
                float x0 = Mathf.Lerp(-reach, reach, i / (float)Steps);
                float x1 = Mathf.Lerp(-reach, reach, (i + 1) / (float)Steps);
                Color c0 = SuperAct.Rainbow(i / (float)Steps * 1.5f - t * 0.9f, 1f);
                Color c1 = SuperAct.Rainbow((i + 1) / (float)Steps * 1.5f - t * 0.9f, 1f);
                b.Quad(new Vector2(x0, y - thick * 0.5f), new Vector2(x1, y - thick * 0.5f), new Vector2(x1, y + thick * 0.5f), new Vector2(x0, y + thick * 0.5f), c0, c1, c1, c0);
            }
        }

        private void Title(ShapeBrush b, float width, float t, float seconds, float kick, in Look look)
        {
            string text = look.Title;
            // 両側の宝石か矢じりまで入れて、右上の順位の札にかからない幅に収める。
            float free = Mathf.Min(width * 0.6f, (look.Free > 0f ? look.Free : width) - (look.Rainbow ? 220f : 380f));
            float size = Mathf.Min(58f, Mathf.Max(280f, free) / Mathf.Max(0.01f, ShapeBrush.Width(text, 1f, 0.05f)));
            ShapeBrush.Layout(text, size, 0.5f, 0.05f, _lefts);
            if (_title != text)
            {
                _title = text;
                _words.Clear();
                int word = 0;
                foreach (char letter in text)
                {
                    _words.Add(word);
                    word += letter == ' ' ? 1 : 0;
                }
            }
            int last = _words[_words.Count - 1];
            // 単語の間は、字の形のすき間より少し広く。
            float gap = size * 0.2f;
            float side = -_lefts[0] + gap * last * 0.5f + (look.Rainbow ? 74f : 156f);
            float drift = -14f * Mathf.Max(0f, t - LandAt(last, look.HitEvery));
            // 題は帯の上寄り（下に説明の文字）。
            b.Save();
            b.Move(drift, 14f);
            b.Lean(0.18f);
            for (int i = 0; i < text.Length; i++)
            {
                GlyphShapes.Glyph glyph = GlyphShapes.Black.Find(text[i]);
                if (glyph == null)
                {
                    continue;
                }
                float land = LandAt(_words[i], look.HitEvery);
                float s = t - land;
                if (s < -Fly)
                {
                    continue;
                }
                float away = Arrive(s) * width * 0.62f;
                float gone = UiEase.InCubic(UiEase.Span(t, seconds - Exit + 0.007f * i, 0.26f));
                away -= gone * width;
                bool flying = s < 0f || gone > 0f;
                float hit = s >= 0f ? Mathf.Exp(-12f * s) : 0f;
                float middle = (glyph.Left + glyph.Right) * 0.5f * size;
                Color face = look.Rainbow ? SuperAct.Rainbow(i * 0.05f - t * 0.55f, 1f) : look.Accent;
                face = Color.Lerp(Color.Lerp(face, Color.white, 0.25f), Color.white, Mathf.Max(hit, 0.7f * kick) * Mathf.Lerp(0.35f, 1f, look.Flash));
                for (int pass = flying ? 0 : 1; pass < 3; pass++)
                {
                    b.Save();
                    b.Move(_lefts[i] + middle + away + gap * (_words[i] - last * 0.5f), 0f);
                    // 飛んでいる間は横へ伸び、止まった瞬間は縦につぶれて戻る。
                    b.Scale((flying ? 1.7f : 1f + 0.16f * hit), 1f - 0.14f * hit + 0.05f * kick);
                    if (flying)
                    {
                        b.Lean(s < 0f ? 0.35f : -0.35f);
                    }
                    if (pass == 0)
                    {
                        // 残像。
                        b.Move((s < 0f ? 1f : 0.6f) * 130f, 0f);
                    }
                    else if (pass == 1)
                    {
                        b.Move(4f, -4f);
                    }
                    b.Move(-middle, -size * 0.5f);
                    b.Letter(text[i], size, pass == 0 ? ActParts.Fade(face, 0.28f) : pass == 1 ? new Color(0f, 0f, 0f, 0.75f) : face);
                    b.Restore();
                }
            }
            b.Restore();
            // 両側の宝石（虹色）か、矢じり。最後の単語が止まる瞬間に、外から飛び込む。
            float sign = UiEase.OutBack(UiEase.Span(t, LandAt(0, look.HitEvery) - 0.04f, 0.2f), 2.2f);
            float out1 = UiEase.InCubic(UiEase.Span(t, seconds - Exit, 0.22f));
            for (int k = -1; k <= 1; k += 2)
            {
                float x = drift + k * (side + (1f - sign) * width * 0.6f + out1 * width);
                if (look.Rainbow)
                {
                    Gem(b, new Vector2(x, 14f), 34f * (1f + 0.22f * kick), t * 260f * k, t * 0.55f + (k > 0 ? 0.4f : 0f));
                }
                else
                {
                    ActParts.Chevrons(b, x, 14f, 44f, 3, -k, 2f - Mathf.Repeat(t * 5f, 4f), look.Accent);
                }
            }
        }

        /// <summary>回る宝石（100 枚のコインの印。4 つの面の明るさを変えて、縦の軸で回る）。</summary>
        public static void Gem(ShapeBrush b, Vector2 at, float half, float degrees, float hue)
        {
            float turn = Mathf.Cos(degrees * Mathf.Deg2Rad);
            float edge = Mathf.Sin(degrees * Mathf.Deg2Rad) * 0.42f;
            float w = half * Mathf.Max(0.16f, Mathf.Abs(turn));
            var top = new Vector2(at.x, at.y + half * 1.18f);
            var bottom = new Vector2(at.x, at.y - half * 1.18f);
            var left = new Vector2(at.x - w, at.y);
            var right = new Vector2(at.x + w, at.y);
            var ridge = new Vector2(at.x + w * edge, at.y + half * 0.1f);
            Color a = SuperAct.Rainbow(hue, 1f);
            Color c = SuperAct.Rainbow(hue + 0.18f, 1f);
            b.Triangle(top, ridge, left, Color.Lerp(a, Color.white, 0.55f));
            b.Triangle(top, right, ridge, Color.Lerp(c, Color.white, 0.2f));
            b.Triangle(bottom, left, ridge, Color.Lerp(a, ActParts.Ink, 0.15f));
            b.Triangle(bottom, ridge, right, Color.Lerp(c, ActParts.Ink, 0.4f));
        }
    }
}
