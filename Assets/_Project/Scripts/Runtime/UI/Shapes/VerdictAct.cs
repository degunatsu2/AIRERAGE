using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 自分のミッションの結果（CLEAR!・FAILED・OUT）が決まった瞬間の札（docs/15 6.80）。1 秒ほどで去るので、読ませる前に形で伝える。
    /// - 達成（CLEAR!）: 斜めの帯が真ん中から左右へ開き、文字が 1 文字ずつ打ち込まれ、左に印（✓）が 1 筆で描かれて、線が外へ散る。
    /// - 失敗（FAILED・OUT）: 同じ帯が上から落ちて止まり、斜めの割れ目で 2 つにずれる。文字も一緒にずれて、少し下がる。
    /// 去るときは、帯が右へ抜ける。座標は、画面の真ん中が原点、高さが 1080（上が正）。
    /// </summary>
    public sealed class VerdictAct
    {
        /// <summary>帯の真ん中の高さと、帯の高さ・文字の大きさ。</summary>
        public const float Y = 236f;
        public const float Height = 128f;
        public const float Size = 92f;

        /// <summary>去る動きの長さ（秒）。</summary>
        public const float Exit = 0.22f;

        private readonly List<float> _lefts = new List<float>();

        public struct Look
        {
            public string Text;
            public Color Color;
            /// <summary>達成（true）か、失敗・脱落（false）か。</summary>
            public bool Clear;
            /// <summary>光の強さ（0〜1）。</summary>
            public float Flash;
        }

        /// <summary>1 枚を描く。t は決まってからの秒、seconds は見せる長さ（去る動きを含む）。</summary>
        public void Paint(ShapeBrush b, float width, float t, float seconds, in Look look)
        {
            if (t < 0f || t >= seconds || string.IsNullOrEmpty(look.Text))
            {
                return;
            }
            float leave = UiEase.InCubic(UiEase.Span(t, seconds - Exit, Exit));
            float text = ShapeBrush.Width(look.Text, Size, 0.02f);
            float half = text * 0.5f + (look.Clear ? 190f : 120f);
            b.Save();
            b.Move(0f, Y);
            if (look.Clear)
            {
                Clear(b, t, leave, half, text, look);
            }
            else
            {
                Fail(b, t, leave, half, look);
            }
            b.Restore();
        }

        private void Clear(ShapeBrush b, float t, float leave, float half, float text, in Look look)
        {
            float open = UiEase.Expo(UiEase.Span(t, 0f, 0.2f));
            float lean = ScreenCuts.Slant;
            // 散る線（帯の後ろ）。
            Burst(b, t, half, look.Color);
            // 帯: 色 → 黒。開くときは左右へ、去るときは左の端が右へ追いつく。
            float left = Mathf.Lerp(-half * open, half + 40f, leave);
            float right = half * open;
            if (right - left > 1f)
            {
                float over = 1f + 0.5f * Mathf.Exp(-14f * t);
                b.Slant((left + right) * 0.5f + 12f, -10f, right - left, Height * over, lean, look.Color);
                bool invert = t < 0.034f && look.Flash > 0.5f;
                b.Slant((left + right) * 0.5f, 0f, right - left, Height * over, lean, invert ? Color.white : ActParts.Fade(ActParts.Ink, 0.95f));
            }
            b.Save();
            b.ClipHalf(new Vector2(left, 0f), new Vector2(1f, -lean));
            // 印: 四角の枠の中に、短い線 → 長い線の順に 1 筆で描く。
            float mark = -text * 0.5f - 66f;
            float draw = UiEase.Span(t, 0.05f, 0.16f);
            var a = new Vector2(mark - 34f, 2f);
            var c = new Vector2(mark - 8f, -26f);
            var e = new Vector2(mark + 42f, 38f);
            if (draw > 0f)
            {
                Vector2 first = Vector2.Lerp(a, c, UiEase.Clamp01(draw / 0.3f));
                b.Line(a, first, 17f, look.Color);
                if (draw > 0.3f)
                {
                    b.Line(c, Vector2.Lerp(c, e, UiEase.OutCubic((draw - 0.3f) / 0.7f)), 17f, look.Color);
                    b.Diamond(c, 12f, look.Color);
                }
            }
            // 文字: 左から 1 文字ずつ、上から打ち込まれて弾む。
            float x0 = 34f;
            ShapeBrush.Layout(look.Text, Size, 0.5f, 0.02f, _lefts);
            for (int i = 0; i < look.Text.Length; i++)
            {
                float p = UiEase.Span(t, 0.04f + 0.018f * i, 0.22f);
                if (p <= 0f)
                {
                    continue;
                }
                float fall = UiEase.OutBack(p, 2.2f);
                b.Save();
                b.Move(x0 + _lefts[i], -Size * 0.5f + 70f * (1f - fall));
                b.Lean(0.18f);
                b.Letter(look.Text[i], Size, Color.Lerp(Color.white, look.Color, 0.85f * Mathf.Exp(-9f * (t - 0.1f - 0.018f * i))));
                b.Restore();
            }
            b.Restore();
        }

        private static void Fail(ShapeBrush b, float t, float leave, float half, in Look look)
        {
            float lean = ScreenCuts.Slant;
            float fall = UiEase.InCubic(UiEase.Span(t, 0f, 0.1f));
            float s = t - 0.1f;
            float drop = 390f * (1f - fall) - (s > 0f ? 5f * Mathf.Exp(-11f * s) * Mathf.Cos(s * 50f) : 0f);
            // 割れ目に沿ってずれる量（止まった瞬間に割れ、去るときにさらに離れる）。
            float split = (s > 0f ? 13f * UiEase.OutBack(UiEase.Span(s, 0f, 0.16f), 2.4f) : 0f) + 700f * leave;
            var along = new Vector2(0.82f, 0.57f);
            var normal = new Vector2(-along.y, along.x);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Save();
                b.Move(0f, drop);
                b.Move(along * (split * side));
                b.ClipHalf(Vector2.zero, normal * -side);
                b.Slant(12f, -10f, half * 2f, Height, lean, ActParts.Fade(look.Color, 1f - 0.5f * leave));
                b.Slant(0f, 0f, half * 2f, Height, lean, ActParts.Fade(ActParts.Ink, 0.95f));
                b.Save();
                b.Lean(0.18f);
                b.Text(look.Text, 0f, -Size * 0.5f, Size, 0.5f, Color.Lerp(look.Color, Color.white, 0.85f * Mathf.Exp(-9f * Mathf.Max(0f, s)) * look.Flash), 0.02f);
                b.Restore();
                b.Restore();
            }
            if (s > 0f && s < 0.4f)
            {
                // 割れ目の白い線と、落ちる破片。
                float crack = UiEase.Expo(UiEase.Span(s, 0f, 0.14f));
                float thin = 1f - UiEase.Span(s, 0.08f, 0.2f);
                Vector2 tip = along * (150f * crack);
                Vector2 wide = normal * (4f * thin);
                b.Quad(-tip, wide, tip, -wide, Color.white);
                ActParts.Shards(b, new Vector2(0f, -Height * 0.4f), 31, 9, -90f, 80f, 40f, 190f, 26f, UiEase.Span(s, 0f, 0.4f), look.Color, Color.white, ActParts.Ink);
            }
        }

        // 帯の上下から外へ散る線。
        private static void Burst(ShapeBrush b, float t, float half, Color color)
        {
            const int Count = 18;
            float p = UiEase.Span(t, 0.03f, 0.36f);
            if (p <= 0f || p >= 1f)
            {
                return;
            }
            for (int i = 0; i < Count; i++)
            {
                float angle = i * 360f / Count + 10f;
                Vector2 dir = ShapeBrush.Direction(angle);
                // 帯の形に合わせて、横に長い楕円の縁から出る。
                var from = new Vector2(dir.x * half * 0.94f, dir.y * Height * 0.62f);
                float reach = 120f + 80f * ActParts.Noise(77, i);
                Vector2 head = from + dir * (reach * UiEase.Expo(p));
                Vector2 tail = from + dir * (reach * UiEase.InOutCubic(p));
                Vector2 n = new Vector2(-dir.y, dir.x) * (7f * (1f - p));
                b.Quad(tail, Vector2.Lerp(tail, head, 0.35f) + n, head, Vector2.Lerp(tail, head, 0.35f) - n, i % 3 == 0 ? Color.white : color);
            }
        }
    }
}
