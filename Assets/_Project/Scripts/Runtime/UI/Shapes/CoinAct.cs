using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// コインを拾った瞬間と、拠点で確定した瞬間（docs/15 6.80）。
    /// - 拾った: コインの場所で、つぶれた菱形が 1 コマ光り、四つ角のきらめきと菱形の輪に分かれて消える。値打ちの大きいコインほど大きく長い。
    /// - 確定: 拾った人からコインの菱形が弧を描いて拠点の輪へ 1 枚ずつ飛び込み、最後の 1 枚が入る瞬間（<see cref="Bank"/>。音 Bank の山）に、輪が弾けて
    ///   光の帯が立ち、枚数が叩きつけられる。飛び込むあいだは、枚数が数え上がる。
    /// </summary>
    public sealed class CoinAct
    {
        /// <summary>拾った演出の長さ（秒。値打ちの大きいコインは <see cref="PickSecondsOf"/>）。</summary>
        public const float PickSeconds = 0.3f;

        /// <summary>確定の演出の長さと、最後のコインが入る時刻（秒）。</summary>
        public const float BankSeconds = 1.35f;
        public const float Bank = 0.297f;

        private static readonly Color Gold = new Color(1f, 0.8f, 0.22f);
        private static readonly Color Deep = new Color(0.85f, 0.5f, 0.05f);
        private static readonly Color Red = new Color(1f, 0.27f, 0.3f);
        private readonly List<float> _lefts = new List<float>(16);

        /// <summary>value 枚のコインの色。</summary>
        public static Color ColorOf(int value, float t) => value >= 100 ? SuperAct.Rainbow(t * 1.6f, 1f) : value >= 20 ? Red : Gold;

        /// <summary>value 枚のコインの演出の長さ。</summary>
        public static float PickSecondsOf(int value) => value >= 20 ? PickSeconds * 1.6f : PickSeconds;

        /// <summary>拾った瞬間の 1 枚を描く。at はコインの場所、metre は 1m の大きさ（描く座標）、t は拾ってからの秒。</summary>
        public static void PaintPick(ShapeBrush b, Vector2 at, float metre, float t, int value, int seed)
        {
            float seconds = PickSecondsOf(value);
            if (t < 0f || t >= seconds)
            {
                return;
            }
            float m = Mathf.Max(metre, 22f) * (value >= 20 ? 1.5f : value >= 3 ? 1.15f : 0.85f);
            float p = t / seconds;
            Color color = ColorOf(value, t);
            // 1 コマ目: 横につぶれた白い菱形。
            if (t < 0.034f)
            {
                b.Save();
                b.Move(at);
                b.Scale(t < 0.017f ? 1.7f : 0.8f, t < 0.017f ? 0.5f : 1.35f);
                b.Diamond(Vector2.zero, m * 0.62f, color);
                b.Diamond(Vector2.zero, m * 0.46f, Color.white);
                b.Restore();
            }
            // 菱形の輪。
            float thin = (1f - p) * (1f - p);
            b.Ring(at, m * (0.35f + 0.85f * UiEase.Expo(p)), m * 0.24f * thin, 4, 0f, color);
            // 縦横のきらめき（回りながら細くなる）。
            float slim = 1f - UiEase.Glide(UiEase.Clamp01(p * 1.25f));
            if (slim > 0.02f)
            {
                b.Save();
                b.Move(at);
                b.Rotate(45f * UiEase.Expo(p));
                float reach = m * (0.5f + 0.75f * UiEase.Expo(UiEase.Clamp01(p * 3f)));
                Glint(b, reach, m * 0.2f * slim, Color.white);
                b.Restore();
            }
            // 上へ舞う小さな菱形。
            int count = value >= 20 ? 10 : value >= 3 ? 5 : 3;
            for (int i = 0; i < count; i++)
            {
                float n = ActParts.Noise(seed, i);
                float a = 90f + ((i + 0.5f) / count - 0.5f) * (value >= 20 ? 330f : 150f);
                Vector2 dir = ShapeBrush.Direction(a);
                Vector2 spot = at + dir * m * (0.4f + (0.9f + 0.7f * n) * UiEase.Expo(p));
                float half = m * 0.13f * (0.6f + 0.6f * n) * (1f - UiEase.InCubic(p));
                if (half > 0.4f)
                {
                    b.Diamond(spot, half, i % 2 == 0 ? color : Color.white);
                }
            }
        }

        private static void Glint(ShapeBrush b, float reach, float thick, Color color)
        {
            b.Quad(new Vector2(-reach, 0f), new Vector2(0f, -thick), new Vector2(reach, 0f), new Vector2(0f, thick), color);
            b.Quad(new Vector2(0f, -reach), new Vector2(thick, 0f), new Vector2(0f, reach), new Vector2(-thick, 0f), color);
        }

        /// <summary>飛ぶコインの数。</summary>
        public static int CoinsOf(int amount) => Mathf.Clamp(3 + amount / 6, 4, 18);

        /// <summary>数え上がる枚数（コインが飛び込むあいだに増え、最後の 1 枚で amount になる）。</summary>
        public static int CountAt(int amount, float t)
        {
            int coins = CoinsOf(amount);
            int arrived = 0;
            for (int i = 0; i < coins; i++)
            {
                arrived += t >= ArriveAt(i, coins) ? 1 : 0;
            }
            return arrived >= coins ? amount : amount * arrived / coins;
        }

        private static float ArriveAt(int index, int count) => Mathf.Lerp(0.13f, Bank, index / (float)Mathf.Max(1, count - 1));

        /// <summary>
        /// 確定の瞬間の 1 枚を描く。from は確定した人の場所、ring は拠点の輪の真ん中、radius は輪の半径、metre は 1m の大きさ（どれも描く座標）、
        /// amount は確定した枚数、color はその人の色。chain と bonus は、コインの連鎖の数とボーナスの枚数（amount に含まれている。なければ 0）、
        /// chainColor はその色。clear は、枚数の札を出してはいけない高さ（輪の真ん中から。中に立つ人の番号の札など）。plate は、枚数の札を描くか。
        /// </summary>
        public void PaintBank(ShapeBrush b, float width, Vector2 from, Vector2 ring, float radius, float metre, float t, int amount, int seed, Color color,
            int chain = 0, int bonus = 0, Color chainColor = default, float clear = 0f, bool plate = true)
        {
            if (t < 0f || t >= BankSeconds)
            {
                return;
            }
            float m = Mathf.Max(metre, 24f);
            radius = Mathf.Max(radius, m * 1.2f);
            float big = BigOf(amount);
            int coins = CoinsOf(amount);
            // 輪: 1 枚入るたびに小さく締まり、最後に弾ける。
            float pulse = 0f;
            for (int i = 0; i < coins; i++)
            {
                float s = t - ArriveAt(i, coins);
                pulse += s >= 0f ? Mathf.Exp(-26f * s) : 0f;
            }
            if (t < Bank)
            {
                b.Ring(ring, radius * (1.06f - 0.1f * UiEase.Clamp01(pulse)), m * (0.12f + 0.12f * UiEase.Clamp01(pulse)), 32, 0f, Color.Lerp(Gold, Color.white, UiEase.Clamp01(pulse)));
            }
            else
            {
                Burst(b, ring, radius, m, t - Bank, seed, color, big);
            }
            Fly(b, from, ring, m, t, coins, seed);
            if (plate)
            {
                Amount(b, width, ring, AmountBottom(radius, metre, clear), m, t, amount, color, big, chain, bonus, chainColor);
            }
        }

        /// <summary>確定の枚数の札の、下の端の高さ（輪の真ん中から。描く座標）。引数は <see cref="PaintBank"/> と同じ。</summary>
        public static float AmountBottom(float radius, float metre, float clear)
        {
            float m = Mathf.Max(metre, 24f);
            return Mathf.Max(Mathf.Max(radius, m * 1.2f) + m * 0.8f, clear);
        }

        /// <summary>確定の枚数の札（上の「BANKED」と、下の連鎖のボーナスを含む）の幅と高さ（描く座標）。bonus は連鎖のボーナスがあるか。</summary>
        public static Vector2 AmountBox(float metre, int amount, bool bonus)
        {
            float size = AmountSize(Mathf.Max(metre, 24f), BigOf(amount));
            float tag = TagSize(size);
            return new Vector2(ShapeBrush.Width("+" + amount, size, 0.04f) + size * 1.2f, size * 1.5f + (bonus ? tag : 6f) + tag * 0.92f);
        }

        // 枚数が多いほど大きい（120 枚で最大）。
        private static float BigOf(int amount) => Mathf.Lerp(0.8f, 1.35f, UiEase.Clamp01(amount / 120f));

        // 枚数の数字の大きさと、札に付く小さな札の高さ。
        private static float AmountSize(float m, float big) => Mathf.Clamp(m * 1.6f, 44f, 92f) * big;

        private static float TagSize(float size) => Mathf.Max(26f, size * 0.36f);

        // 弧を描いて飛び込むコイン（回る菱形。尾を引く）。
        private static void Fly(ShapeBrush b, Vector2 from, Vector2 ring, float m, float t, int coins, int seed)
        {
            for (int i = 0; i < coins; i++)
            {
                float arrive = ArriveAt(i, coins);
                float leave = Mathf.Max(0f, arrive - 0.24f);
                float p = UiEase.Span(t, leave, arrive - leave);
                if (p <= 0f || p >= 1f)
                {
                    continue;
                }
                float n = ActParts.Noise(seed, i);
                // 一度外へ散ってから、吸い込まれるように入る。
                float side = (i % 2 == 0 ? 1f : -1f) * (0.4f + 0.6f * n);
                Vector2 burst = from + new Vector2(side * m * 3.2f, m * (1.2f + 2.4f * ActParts.Noise(seed, i + 40)));
                Vector2 at = Curve(from, burst, ring, UiEase.InCubic(p) * 0.55f + p * 0.45f);
                Vector2 before = Curve(from, burst, ring, Mathf.Max(0f, UiEase.InCubic(p - 0.16f) * 0.55f + (p - 0.16f) * 0.45f));
                Vector2 along = at - before;
                float half = m * 0.24f;
                if (along.sqrMagnitude > 1f)
                {
                    var across = new Vector2(-along.y, along.x).normalized * half * 0.7f;
                    b.Triangle(before, at - across, at + across, ActParts.Fade(Gold, 0.6f));
                }
                b.Save();
                b.Move(at);
                b.Scale(Mathf.Max(0.25f, Mathf.Abs(Mathf.Cos(t * 34f + i))), 1.15f);
                b.Diamond(Vector2.zero, half * 1.25f, Deep);
                b.Diamond(Vector2.zero, half, Color.Lerp(Gold, Color.white, 0.35f));
                b.Restore();
            }
        }

        private static Vector2 Curve(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return a * (u * u) + b * (2f * u * t) + c * (t * t);
        }

        // 最後の 1 枚が入った瞬間から。
        private static void Burst(ShapeBrush b, Vector2 ring, float radius, float m, float s, int seed, Color color, float big)
        {
            if (s < 0.034f)
            {
                b.Regular(ring, radius * 1.3f, 32, 0f, ActParts.Ink);
                b.Regular(ring, radius * 1.18f, 32, 0f, s < 0.017f ? Color.white : Gold);
            }
            // 立ち上がる光の帯（下が濃く、上へ消える。外へ開きながら細くなる）。
            const int Strips = 6;
            for (int i = 0; i < Strips; i++)
            {
                float side = i - (Strips - 1) * 0.5f;
                float gone = UiEase.InCubic(UiEase.Span(s, 0.06f + Mathf.Abs(side) * 0.03f, 0.34f));
                float w = radius * 0.34f * (1f - gone);
                if (w < 0.5f)
                {
                    continue;
                }
                float open = UiEase.Expo(UiEase.Span(s, 0f, 0.3f));
                float dx = side * radius * Mathf.Lerp(0.16f, 0.36f, open);
                float x = ring.x + dx;
                // 輪の下の縁から立ち上がり、輪の真ん中でいちばん明るく、上へ消える。
                float foot = ring.y - Mathf.Sqrt(Mathf.Max(0f, radius * radius - dx * dx));
                float top = ring.y + (radius * 1.5f + m * 9f * big * ActParts.Noise(seed, i + 3)) * open;
                Color lit = ActParts.Fade(i % 2 == 0 ? Gold : Color.Lerp(Gold, Color.white, 0.6f), 0.8f);
                Color none = ActParts.Fade(Gold, 0f);
                var l = new Vector2(-w * 0.5f, 0f);
                b.Quad(new Vector2(x, foot) + l, new Vector2(x, foot) - l, new Vector2(x, ring.y) - l, new Vector2(x, ring.y) + l, none, none, lit, lit);
                b.Quad(new Vector2(x, ring.y) + l, new Vector2(x, ring.y) - l, new Vector2(x, top) - l, new Vector2(x, top) + l, lit, lit, none, none);
            }
            // 広がる輪 2 つ（金と、確定した人の色）。
            for (int i = 0; i < 2; i++)
            {
                float p = UiEase.Span(s, i * 0.06f, 0.5f);
                float thin = (1f - p) * (1f - p);
                if (p > 0f && thin > 0.01f)
                {
                    b.Ring(ring, radius * (1f + (1.9f - 0.6f * i) * big * UiEase.Expo(p)), m * (i == 0 ? 0.55f : 0.32f) * thin, i == 0 ? 32 : 6, 30f * p, i == 0 ? Gold : color);
                }
            }
            ActParts.Shards(b, ring, seed + 9, Mathf.RoundToInt(10f + 8f * big), 90f, 150f, radius, m * 5.2f * big, m * 0.44f, UiEase.Span(s, 0f, 0.6f), Gold, Color.white, color);
        }

        // 左の端が x の小さな斜めの札。open は 0〜1 で左から右へ開き、leave は 0〜1 で右へ抜ける。
        private static void Tag(ShapeBrush b, float x, float y, float size, string text, Color color, float open, float leave)
        {
            float w = ShapeBrush.Width(text, size * 0.62f, 0.08f) + size * 0.9f;
            float left = x + w * leave;
            float right = x + w * UiEase.Expo(open);
            if (right - left < 1f)
            {
                return;
            }
            b.Slant((left + right) * 0.5f, y, right - left, size, ScreenCuts.Slant, color);
            if (open >= 1f && leave <= 0f)
            {
                b.Save();
                b.Move(x + w * 0.5f, y - size * 0.31f);
                b.Lean(0.18f);
                b.Text(text, 0f, 0f, size * 0.62f, 0.5f, ActParts.Ink, 0.08f);
                b.Restore();
            }
        }

        // 右の端が x の「CHAIN ×n  +n」。
        private static void Chain(ShapeBrush b, float x, float y, float size, int chain, int bonus, Color color, float open, float leave)
        {
            const string Word = "CHAIN";
            float letter = size * 0.62f;
            string count = chain.ToString();
            string plus = "+" + bonus;
            float a = ShapeBrush.Width(Word, letter, 0.06f);
            float c = ShapeBrush.Width(count, letter, 0.06f);
            float d = ShapeBrush.Width(plus, letter, 0.06f);
            float cross = letter * 0.62f;
            float gap = letter * 0.5f;
            float w = a + gap + cross + gap * 0.4f + c + gap * 1.6f + d + size * 0.9f;
            float left = x - w * UiEase.Expo(open) + w * leave;
            if (x - left < 1f)
            {
                return;
            }
            b.Slant((left + x) * 0.5f, y, x - left, size, ScreenCuts.Slant, ActParts.Ink);
            b.Slant((left + x) * 0.5f, y - size * 0.5f + 2f, x - left, 4f, ScreenCuts.Slant, color);
            if (open < 1f || leave > 0f)
            {
                return;
            }
            float at = x - w + size * 0.45f;
            b.Save();
            b.Move(0f, y - letter * 0.5f);
            b.Lean(0.18f);
            b.Text(Word, at, 0f, letter, 0f, Color.white, 0.06f);
            at += a + gap + cross * 0.5f;
            for (int i = -1; i <= 1; i += 2)
            {
                b.Save();
                b.Move(at, letter * 0.45f);
                b.Rotate(45f * i);
                b.Rect(0f, 0f, cross, letter * 0.16f, color);
                b.Restore();
            }
            at += cross * 0.5f + gap * 0.4f;
            b.Text(count, at, 0f, letter, 0f, color, 0.06f);
            at += c + gap * 1.6f;
            b.Text(plus, at, 0f, letter, 0f, color, 0.06f);
            b.Restore();
        }

        // 枚数。飛び込むあいだは小さく数え上がり、最後に叩きつけられる。後ろに、確定した人の色の斜めの札。
        private void Amount(ShapeBrush b, float width, Vector2 ring, float above, float m, float t, int amount, Color color, float big,
            int chain, int bonus, Color chainColor)
        {
            int shown = CountAt(amount, t);
            if (shown <= 0)
            {
                return;
            }
            string text = "+" + shown;
            float s = t - Bank;
            float size = AmountSize(m, big);
            float grow = s < 0f ? 0.62f + 0.06f * Mathf.Sin(t * 90f) : 1f + 0.5f * Mathf.Exp(-16f * s);
            float leave = UiEase.InCubic(UiEase.Span(t, BankSeconds - 0.24f, 0.24f));
            float w = ShapeBrush.Width(text, size, 0.04f);
            // 画面の外へはみ出さない。
            float x = Mathf.Clamp(ring.x, -width * 0.5f + w * 0.5f + 60f, width * 0.5f - w * 0.5f - 60f);
            // 札の下の端（連鎖のボーナスの札を含む）が、輪と、中に立つ人の札にかからない高さ。
            float below = size * 0.75f + (bonus > 0 ? TagSize(size) : 6f);
            float y = Mathf.Min(ring.y + above + below, 430f);
            float rise = s > 0f ? m * 0.35f * UiEase.Expo(UiEase.Span(s, 0f, 0.8f)) : 0f;
            b.Save();
            b.Move(x, y + rise + leave * 60f);
            b.Rotate(4f);
            if (s >= 0f)
            {
                // 札は左から右へ開き、右へ抜けて消える。
                float open = UiEase.Expo(UiEase.Span(s, 0f, 0.16f));
                float half = w * 0.5f + size * 0.6f;
                float left = Mathf.Lerp(-half, half, leave);
                float right = Mathf.Lerp(-half, half, open);
                if (right - left > 1f)
                {
                    b.Slant((left + right) * 0.5f + 8f, -8f, right - left, size * 1.5f, ScreenCuts.Slant, ActParts.Fade(ActParts.Ink, 0.75f));
                    b.Slant((left + right) * 0.5f, 0f, right - left, size * 1.5f, ScreenCuts.Slant, color);
                    b.Slant((left + right) * 0.5f, 0f, right - left - 10f, size * 1.5f - 10f, ScreenCuts.Slant, ActParts.Ink);
                }
                // 札の上に重ねる小さな札: 「BANKED」と、連鎖のボーナス。
                float tag = TagSize(size);
                Tag(b, -half + size * 0.1f, size * 0.75f + tag * 0.42f, tag, "BANKED", color, UiEase.Span(s, 0.07f, 0.14f), leave);
                if (bonus > 0)
                {
                    Chain(b, half - size * 0.1f, -size * 0.75f - tag * 0.42f, tag, chain, bonus, chainColor, UiEase.Span(s, 0.16f, 0.16f), leave);
                }
            }
            b.Scale(grow);
            b.Lean(0.18f);
            ShapeBrush.Layout(text, size, 0.5f, 0.04f, _lefts);
            for (int i = 0; i < text.Length; i++)
            {
                // 消えるときは、左の字から順に縦へつぶれる。
                float shut = s < 0f ? 1f : 1f - UiEase.InCubic(UiEase.Span(t, BankSeconds - 0.24f + 0.02f * i, 0.1f));
                if (shut <= 0.02f)
                {
                    continue;
                }
                Color face = Color.Lerp(Color.Lerp(Gold, Color.white, 0.25f), Color.white, s < 0f ? 0.6f : Mathf.Exp(-12f * s));
                b.Save();
                b.Scale(1f, shut);
                b.Move(_lefts[i], -size * 0.5f);
                if (s < 0f)
                {
                    b.LetterOutline(text[i], size, size * 0.12f, ActParts.Ink);
                }
                b.Letter(text[i], size, face);
                b.Restore();
            }
            b.Restore();
        }
    }
}
