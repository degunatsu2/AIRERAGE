using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// コンボの数が決まった瞬間（相手ののけぞりが終わったとき）の褒め言葉（docs/15 6.83・6.87）。コンボの刃（<see cref="ComboAct"/>）の右下の角に、
    /// 小さな札が斜めに貼り付く（ユーザーの要望、2026-12-31。それまでは刃の先から大きく突き出し、画面を横切る帯が走った）。大きく出て叩きつけられ、
    /// 文字が 1 つずつ打たれる。段階は刃の色と同じで、上がるほど少しずつ大きく・長く・飾りが増える:
    /// 1. GOOD: 札だけ。2. GREAT: 札が 2 枚と破片。3. EXCELLENT: 後ろに星。4. WONDERFUL: 広がる輪。
    /// 5. LEGENDARY: 1 文字ずつの札が、今までの段階の色でめくれて並ぶ。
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
        private static readonly float[] Sizes = { 25f, 27f, 28f, 30f, 32f };
        private static readonly float[] Holds = { 1.35f, 1.5f, 1.75f, 2.1f, 2.7f };

        /// <summary>数が決まってから、札が刃に当たるまで（秒）と、文字が打たれる時刻・間（音 PraiseGood〜 の山と同じ）。</summary>
        public const float LandAt = 0.07f;
        private const float LetterAt = 0.12f;
        private const float LetterStep = 0.022f;
        private const float Tracking = 0.03f;
        private const float Pad = 17f;

        /// <summary>貼り付いた札の傾き（度。右が上）と、刃の先から右へはみ出す長さ。</summary>
        public const float Tilt = 8f;
        public const float Overhang = 40f;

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

        /// <summary>札の真ん中（刃の座標。tip は刃の先）。刃の右下の角に重なる。</summary>
        public static Vector2 Place(int stage, float tip) => new Vector2(tip + Overhang - Length(stage) * 0.5f, -ComboAct.Height * 0.5f - 7f);

        /// <summary>札が刃に当たってからの、刃の揺れ（当たった瞬間が 1、すぐ 0 へ）。t はコンボの数が決まってからの秒。</summary>
        public static float Jolt(float t) => t < LandAt ? 0f : Mathf.Exp(-(t - LandAt) * 16f);

        /// <summary>褒め言葉の後ろ（刃より奥）に描く飾り。tip は刃の先。t はコンボの数が決まってからの秒。</summary>
        public void PaintBack(ShapeBrush b, int stage, float t, float tip)
        {
            float s = t - LandAt;
            if (s <= 0f || stage < 1)
            {
                return;
            }
            Vector2 at = Place(stage, tip);
            Color color = Colors[stage];
            if (stage >= 2)
            {
                // 札の後ろの星。大きく開いて、少し残ってから閉じる。
                float open = UiEase.OutBack(UiEase.Span(s, 0f, 0.2f), 1.8f) * (1f - UiEase.Sweep(UiEase.Span(s, 0.42f, 0.36f)));
                if (open > 0.01f)
                {
                    float size = (44f + 5f * stage) * open;
                    b.Save();
                    b.Move(at);
                    b.Rotate(Tilt + 30f * s);
                    b.Scale(2f, 1f);
                    ActParts.Star(b, Vector2.zero, size * 1.16f, 3 + stage, Color.white, 13);
                    ActParts.Star(b, Vector2.zero, size, 3 + stage, Colors[stage == 4 ? 2 : stage - 1], 13);
                    b.Restore();
                }
            }
            for (int i = 0; i < stage - 2; i++)
            {
                float p = UiEase.Span(s, 0.03f + 0.07f * i, 0.42f);
                if (p > 0f && p < 1f)
                {
                    b.Ring(at, 40f + 105f * UiEase.Expo(p), 12f * (1f - p), 6, 12f * i, i == 0 ? Color.white : Colors[(stage + i) % Stages]);
                }
            }
            ActParts.Shards(b, at, 11 + stage, 4 + 3 * stage, -20f, 110f, 30f + Length(stage) * 0.3f, 50f + 14f * stage, 9f + 1.5f * stage, UiEase.Span(s, 0f, 0.42f + 0.06f * stage),
                color, Color.white, Colors[(stage + 1) % Stages]);
        }

        /// <summary>褒め言葉の札と文字（刃の手前）。tip は刃の先。</summary>
        public void Paint(ShapeBrush b, int stage, float t, float tip, bool quiet)
        {
            // 当たる少し前から、少し大きく見えている（手前から貼り付けにくる）。
            float come = UiEase.Span(t, LandAt - 0.034f, 0.034f);
            if (come <= 0f)
            {
                return;
            }
            float s = t - LandAt;
            string word = Words[stage];
            float size = Sizes[stage];
            float full = Length(stage);
            float left = -full * 0.5f;
            Color color = Colors[stage];
            float height = size * 1.62f;
            float land = UiEase.Expo(UiEase.Span(s, 0f, 0.16f));
            // 貼り付いた後の、小さな揺れ戻り。
            float sway = s > 0f ? 5f * Mathf.Exp(-9f * s) * Mathf.Sin(s * 46f) : 0f;
            bool hit = !quiet && s >= 0f && s < 0.034f;
            b.Save();
            b.Move(Place(stage, tip) + new Vector2(26f, 20f) * (s < 0f ? 1f - come : 0f));
            b.Rotate((s < 0f ? Mathf.Lerp(22f, 13f, come) : Mathf.Lerp(13f, Tilt, land)) + (quiet ? 0f : sway));
            b.Scale(s < 0f ? Mathf.Lerp(1.7f, 1.2f, come) : Mathf.LerpUnclamped(1.2f, 1f, land));
            if (stage < 4)
            {
                if (stage >= 1)
                {
                    float back = UiEase.OutBack(UiEase.Span(s, 0.02f, 0.2f), 1.6f);
                    b.Slant(-7f * back, -8f * back, full + 6f, height + 4f, ScreenCuts.Slant, Colors[stage - 1]);
                }
                b.Slant(0f, 0f, full + 8f, height + 8f, ScreenCuts.Slant, ActParts.Ink);
                b.Slant(0f, 0f, full, height, ScreenCuts.Slant, hit ? Color.white : color);
                // 札の中を走る縞（段階が上がるほど速い）。
                b.Save();
                Clip(b, left, full);
                for (int i = 0; i < 1 + stage; i++)
                {
                    float at = left + Mathf.Repeat(Mathf.Max(0f, s) * (80f + 45f * stage) + i * full / (1 + stage), full + 40f) - 20f;
                    b.Slant(at, 0f, 13f, height, ScreenCuts.Slant, ActParts.Fade(Color.white, 0.2f));
                }
                b.Restore();
            }
            ShapeBrush.Layout(word, size, 0f, Tracking, _lefts);
            float wordWidth = ShapeBrush.Width(word, size, Tracking);
            Color ink = stage < 2 ? ActParts.Ink : Color.white;
            for (int i = 0; i < word.Length; i++)
            {
                float at = LetterAt - LandAt + LetterStep * i;
                float p = UiEase.Span(s, at, 0.16f);
                if (p <= 0f)
                {
                    continue;
                }
                float next = i + 1 < word.Length ? _lefts[i + 1] : wordWidth + Tracking * size;
                float wide = next - _lefts[i];
                float center = left + Pad + _lefts[i] + wide * 0.5f - Tracking * size * 0.5f;
                float fall = UiEase.OutBack(p, 1.6f);
                // 出た後、文字が順に小さく跳ねる（段階が上がるほど大きい）。
                float wave = Mathf.Repeat(s - 0.5f - 0.045f * i, 0.9f);
                float hop = s > 0.5f + 0.045f * i && wave < 0.22f ? Mathf.Sin(wave / 0.22f * Mathf.PI) * (1.5f + 1.5f * stage) : 0f;
                bool fresh = !quiet && s < at + 0.034f;
                b.Save();
                b.Move(center, hop);
                if (stage == 4)
                {
                    // 1 文字ずつの札。今までの段階の色でめくれて並ぶ。
                    float turn = UiEase.OutBack(UiEase.Span(s, at - 0.03f, 0.2f), 1.4f);
                    b.Save();
                    b.Scale(turn, 1f);
                    b.Slant(2f, -3f, wide + 5f, height + 10f, ScreenCuts.Slant * 0.6f, ActParts.Ink);
                    b.Slant(0f, 0f, wide - 1f, height + 6f, ScreenCuts.Slant * 0.6f, fresh ? Color.white : Colors[i % Stages]);
                    b.Restore();
                    ink = i % Stages < 2 || i % Stages == 4 ? ActParts.Ink : Color.white;
                }
                b.Scale(Mathf.LerpUnclamped(1.9f, 1f, fall));
                b.Lean(0.14f);
                b.Move(-(wide - Tracking * size) * 0.5f, -size * 0.5f);
                if (stage >= 2 && stage < 4)
                {
                    b.Save();
                    b.Move(2.5f, -2.5f);
                    b.Letter(word[i], size, ActParts.Ink);
                    b.Restore();
                }
                b.Letter(word[i], size, fresh && stage < 4 ? Color.white : ink);
                b.Restore();
            }
            // 止まった後、光が 1 度走り抜ける。
            float shine = UiEase.Span(s, 0.34f, 0.3f);
            if (shine > 0f && shine < 1f)
            {
                b.Save();
                Clip(b, left, full);
                b.Slant(left + Mathf.Lerp(-30f, full + 30f, UiEase.Sweep(shine)), 0f, 22f + 6f * stage, height + (stage == 4 ? 6f : 0f), ScreenCuts.Slant, ActParts.Fade(Color.white, 0.62f));
                b.Restore();
            }
            b.Restore();
        }

        /// <summary>札の長さ。</summary>
        public static float Length(int stage) => ShapeBrush.Width(Words[stage], Sizes[stage], Tracking) + Pad * 2f;

        // 札の左右の斜めの辺で切り抜く。
        private static void Clip(ShapeBrush b, float left, float full)
        {
            b.ClipHalf(new Vector2(left + full, 0f), new Vector2(-1f, ScreenCuts.Slant));
            b.ClipHalf(new Vector2(left, 0f), new Vector2(1f, -ScreenCuts.Slant));
        }
    }
}
