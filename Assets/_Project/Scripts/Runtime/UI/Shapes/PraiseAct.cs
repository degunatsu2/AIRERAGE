using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// コンボの数が決まった瞬間（相手ののけぞりが終わったとき）の褒め言葉（docs/15 6.83）。コンボの刃（<see cref="ComboAct"/>）の先から色の札が
    /// 突き出し、文字が 1 つずつ打ち付けられる。段階は刃の色と同じで、上がるほど大きく・長く・飾りが増える:
    /// 1. GOOD: 札だけ。2. GREAT: 札が 2 枚と破片。3. EXCELLENT: 後ろに星。4. WONDERFUL: 画面を横切る帯と輪。
    /// 5. LEGENDARY: 1 文字ずつの札が、今までの段階の色でめくれて並び、集中線が走る。
    /// </summary>
    public sealed class PraiseAct
    {
        public const int Stages = 5;

        /// <summary>褒め言葉（段階の順。どれも、前より強い褒め言葉になる形容詞）。</summary>
        public static readonly string[] Words = { "GOOD", "GREAT", "EXCELLENT", "WONDERFUL", "LEGENDARY" };

        /// <summary>段階の色（熱が上がる順。コンボの刃の色も同じ）。</summary>
        public static readonly Color[] Colors =
        {
            new Color(1f, 0.85f, 0.25f), new Color(1f, 0.52f, 0.14f), new Color(1f, 0.26f, 0.5f), new Color(0.62f, 0.34f, 1f), new Color(0.16f, 0.88f, 1f),
        };

        // 段階が始まるコンボの数、文字の高さ、見せておく長さ（秒）。
        private static readonly int[] From = { 2, 4, 7, 10, 15 };
        private static readonly float[] Sizes = { 50f, 56f, 60f, 66f, 70f };
        private static readonly float[] Holds = { 1.35f, 1.5f, 1.75f, 2.1f, 2.7f };

        /// <summary>刃が引いてから、札が突き出すまで（秒）と、文字の間。</summary>
        public const float LaunchAt = 0.07f;
        private const float LetterAt = 0.12f;
        private const float LetterStep = 0.022f;
        private const float Tracking = 0.03f;
        private const float Pad = 34f;

        private readonly List<float> _lefts = new List<float>(12);

        /// <summary>コンボの数 count の段階（0 から）。</summary>
        public static int StageOf(int count)
        {
            for (int i = From.Length - 1; i > 0; i--)
            {
                if (count >= From[i])
                {
                    return i;
                }
            }
            return 0;
        }

        /// <summary>段階 stage が始まるコンボの数。</summary>
        public static int CountOf(int stage) => From[stage];

        /// <summary>褒め言葉を見せておく長さ（秒）。</summary>
        public static float Hold(int stage) => Holds[stage];

        /// <summary>
        /// 褒め言葉の後ろ（刃より奥）に描く飾り。(x, y) は刃の先の真ん中。t はコンボの数が決まってからの秒。
        /// </summary>
        public void PaintBack(ShapeBrush b, int stage, float t, float x, float y, float screen, bool quiet)
        {
            float s = t - LaunchAt;
            if (s <= 0f)
            {
                return;
            }
            Color color = Colors[stage];
            float middle = x + Length(stage) * 0.5f;
            if (stage >= 3)
            {
                // 画面の左の端から右の端まで横切る帯（細くなって消える）。
                float run = UiEase.Expo(UiEase.Span(s, 0f, 0.26f));
                float thin = 1f - UiEase.Sweep(UiEase.Span(s, 0.08f, 0.36f));
                if (thin > 0.01f)
                {
                    b.Slant((screen * run) * 0.5f, y, screen * run, 210f * thin, ScreenCuts.Slant, color);
                    b.Slant((screen * run) * 0.5f, y - 62f * thin, screen * run, 26f * thin, ScreenCuts.Slant, Color.white);
                }
            }
            if (stage >= 4 && s < 0.5f && !quiet)
            {
                float left = 1f - UiEase.Span(s, 0f, 0.5f);
                b.Save();
                b.Alpha *= left;
                ActParts.Rays(b, new Vector2(middle, y), screen * 2f, 26, 0.24f + 0.3f * (1f - left), 0.012f, Mathf.FloorToInt(s * 30f), Color.white);
                b.Restore();
            }
            if (stage >= 2)
            {
                // 札の後ろの星。大きく開いて、少し残ってから閉じる。
                float open = UiEase.OutBack(UiEase.Span(s, 0f, 0.24f), 1.8f) * (1f - UiEase.Sweep(UiEase.Span(s, 0.42f, 0.4f)));
                if (open > 0.01f)
                {
                    float size = (150f + 26f * stage) * open;
                    b.Save();
                    b.Move(middle, y);
                    b.Rotate(26f * s);
                    b.Scale(1.7f, 1f);
                    ActParts.Star(b, Vector2.zero, size * 1.16f, 3 + stage, Color.white, 13);
                    ActParts.Star(b, Vector2.zero, size, 3 + stage, Colors[stage == 4 ? 2 : stage - 1], 13);
                    b.Restore();
                }
            }
            if (stage >= 3)
            {
                for (int i = 0; i < stage - 1; i++)
                {
                    float p = UiEase.Span(s, 0.05f + 0.07f * i, 0.5f);
                    if (p > 0f && p < 1f)
                    {
                        b.Ring(new Vector2(middle, y), 90f + 330f * UiEase.Expo(p), 26f * (1f - p), 6, 12f * i, i == 0 ? Color.white : Colors[(stage + i) % Stages]);
                    }
                }
            }
            if (stage >= 1)
            {
                ActParts.Shards(b, new Vector2(middle, y), 11 + stage, 6 + 5 * stage, 90f, 180f, 60f + Length(stage) * 0.3f, 130f + 70f * stage, 18f + 5f * stage, UiEase.Span(s, 0.02f, 0.5f + 0.1f * stage), Color.white, color, Colors[(stage + 1) % Stages]);
            }
        }

        /// <summary>褒め言葉の札と文字。</summary>
        public void Paint(ShapeBrush b, int stage, float t, float x, float y, bool quiet)
        {
            float s = t - LaunchAt;
            if (s <= 0f)
            {
                return;
            }
            string word = Words[stage];
            float size = Sizes[stage];
            float full = Length(stage);
            Color color = Colors[stage];
            // 出た後も、ゆっくり右へ流れ続ける。
            float drift = 9f * Mathf.Min(s, 3f);
            float height = size * 1.62f;
            b.Save();
            b.Move(x + drift, y);
            if (stage < 4)
            {
                float open = UiEase.Expo(UiEase.Span(s, 0f, 0.2f));
                if (stage >= 1)
                {
                    float back = UiEase.Expo(UiEase.Span(s, 0.03f, 0.26f));
                    Plate(b, 0f, full * back + 26f * back, height + 22f, 0f, Colors[stage - 1]);
                }
                Plate(b, 0f, full * open + 9f, height + 9f, 0f, ActParts.Ink);
                Plate(b, 0f, full * open, height, 0f, color);
                // 札の中を走る縞（段階が上がるほど速い）。
                b.Save();
                b.ClipHalf(new Vector2(full * open, 0f), new Vector2(-1f, ScreenCuts.Slant));
                b.ClipHalf(Vector2.zero, new Vector2(1f, -ScreenCuts.Slant));
                for (int i = 0; i < 2 + stage; i++)
                {
                    float at = Mathf.Repeat(s * (150f + 90f * stage) + i * full / (2 + stage), full + 80f) - 40f;
                    b.Slant(at, 0f, 26f, height, ScreenCuts.Slant, ActParts.Fade(Color.white, 0.2f));
                }
                b.Restore();
            }
            ShapeBrush.Layout(word, size, 0f, Tracking, _lefts);
            Color ink = stage < 2 ? ActParts.Ink : Color.white;
            for (int i = 0; i < word.Length; i++)
            {
                float at = LetterAt - LaunchAt + LetterStep * i;
                float p = UiEase.Span(s, at, 0.2f);
                if (p <= 0f)
                {
                    continue;
                }
                float next = i + 1 < word.Length ? _lefts[i + 1] : _lefts[i] + (ShapeBrush.Width(word, size, Tracking) - _lefts[i]) + Tracking * size;
                float wide = next - _lefts[i];
                float center = Pad + _lefts[i] + wide * 0.5f - Tracking * size * 0.5f;
                float dir = (i & 1) == 0 ? 1f : -1f;
                float fall = UiEase.OutBack(p, 1.6f);
                // 出た後、文字が順に小さく跳ねる（段階が上がるほど大きい）。
                float wave = Mathf.Repeat(s - 0.5f - 0.045f * i, 0.9f);
                float hop = s > 0.5f + 0.045f * i && wave < 0.22f ? Mathf.Sin(wave / 0.22f * Mathf.PI) * (3f + 4f * stage) : 0f;
                bool fresh = !quiet && s < at + 0.034f;
                b.Save();
                b.Move(center, dir * 70f * (1f - fall) + hop);
                if (stage == 4)
                {
                    // 1 文字ずつの札。今までの段階の色でめくれて並ぶ。
                    Color tile = Colors[i % Stages];
                    float turn = UiEase.OutBack(UiEase.Span(s, at - 0.03f, 0.22f), 1.4f);
                    b.Save();
                    b.Scale(turn, 1f);
                    b.Slant(4f, -6f, wide + 6f, height + 20f, ScreenCuts.Slant * 0.6f, ActParts.Ink);
                    b.Slant(0f, 0f, wide - 2f, height + 14f, ScreenCuts.Slant * 0.6f, fresh ? Color.white : tile);
                    b.Restore();
                    ink = i % Stages < 2 || i % Stages == 4 ? ActParts.Ink : Color.white;
                }
                b.Scale(Mathf.LerpUnclamped(2.1f, 1f, fall));
                b.Lean(0.14f);
                b.Move(-(wide - Tracking * size) * 0.5f, -size * 0.5f);
                if (stage >= 2 && stage < 4)
                {
                    b.Save();
                    b.Move(5f, -5f);
                    b.Letter(word[i], size, ActParts.Ink);
                    b.Restore();
                }
                b.Letter(word[i], size, fresh && stage < 4 ? Color.white : ink);
                b.Restore();
            }
            // 止まった後、光が 1 度走り抜ける。
            float shine = UiEase.Span(s, 0.34f, 0.32f);
            if (shine > 0f && shine < 1f)
            {
                b.Save();
                b.ClipHalf(new Vector2(full, 0f), new Vector2(-1f, ScreenCuts.Slant));
                b.ClipHalf(Vector2.zero, new Vector2(1f, -ScreenCuts.Slant));
                b.Slant(Mathf.Lerp(-60f, full + 60f, UiEase.Sweep(shine)), 0f, 46f + 14f * stage, height + (stage == 4 ? 14f : 0f), ScreenCuts.Slant, ActParts.Fade(Color.white, 0.62f));
                b.Restore();
            }
            b.Restore();
        }

        /// <summary>札の長さ（刃の先から）。</summary>
        public static float Length(int stage) => ShapeBrush.Width(Words[stage], Sizes[stage], Tracking) + Pad * 2f;

        // 左の端が x（真ん中の高さ）、長さ w の斜めの札。
        private static void Plate(ShapeBrush b, float x, float w, float h, float y, Color color) => b.Slant(x + w * 0.5f, y, w, h, ScreenCuts.Slant, color);
    }
}
