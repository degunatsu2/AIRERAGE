using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 試合の後のリプレイ（決着の場面のスロー・ハイライト）の枠（docs/15 6.80）。
    /// - 場面の始め: 斜めに切った黒い帯が、上は左から、下は右から、決め手の人の色の刃を先頭にして走り込む。
    /// - 上の帯の右に場面の名前。1 文字ずつ上から打ち込まれて、色から白へ変わる。左に「REPLAY」の赤い札（スローの間は「SLOW」も）。
    /// - 下の帯の縁は、場面の進み具合（先頭に菱形）。
    /// - 決め手の瞬間: 帯が内側へ食い込んで戻り（シャッターを切る）、縁が太く光って、縁に沿って短い線が走る。
    /// 名前・数字・飛ばす操作の文字は、呼ぶ側が帯の中に重ねる（日本語の名前があるため）。座標は、画面の真ん中が原点、高さが 1080（上が正）。
    /// </summary>
    public sealed class ReplayAct
    {
        /// <summary>帯の高さ。</summary>
        public const float Band = 108f;

        /// <summary>帯が走り込む長さと、帯の中の文字が出始める時刻（秒）。</summary>
        public const float Run = 0.26f;
        public const float TextAt = 0.2f;

        // 下の帯の遅れと、場面の名前が打ち込まれる時刻・間隔・長さ。
        private const float Second = 0.05f;
        private const float TitleAt = 0.14f;
        private const float LetterStep = 0.024f;
        private const float Punch = 0.09f;
        private const float TitleSize = 50f;
        private const float Half = 540f;
        private static readonly Color Red = new Color(0.93f, 0.12f, 0.16f);

        private readonly List<float> _lefts = new List<float>();

        public struct Look
        {
            /// <summary>場面の名前（英字）。</summary>
            public string Title;
            /// <summary>決め手の人の色。</summary>
            public Color Color;
            /// <summary>場面が始まってからの秒と、決め手の瞬間からの秒（まだなら負）。</summary>
            public float Time;
            public float Since;
            /// <summary>場面の進み具合（0〜1）。</summary>
            public float Progress;
            /// <summary>スローで見せているか。</summary>
            public bool Slow;
            /// <summary>光の強さ（0〜1）。</summary>
            public float Flash;
        }

        /// <summary>帯の今の高さ（決め手の瞬間に食い込んで戻る）。</summary>
        public static float Height(float since)
        {
            return since < 0f ? Band : Band + 30f * Mathf.Exp(-9f * since) * Mathf.Cos(since * 16f);
        }

        /// <summary>帯の中の文字の出方（0 = まだ、1 = 出そろった）。</summary>
        public static float TextIn(float time) => UiEase.Expo(UiEase.Span(time, TextAt, 0.3f));

        public void Paint(ShapeBrush b, float width, in Look look)
        {
            float t = look.Time;
            if (t < 0f)
            {
                return;
            }
            float height = Height(look.Since);
            float flare = look.Since >= 0f ? Mathf.Exp(-6f * look.Since) : 0f;
            Color line = Color.Lerp(look.Color, Color.white, flare * look.Flash);
            float top = Bar(b, width, t, height, 1f, look.Color);
            float bottom = Bar(b, width, t - Second, height, -1f, look.Color);

            // 内側の縁の線。上は色の線、下は進み具合。
            float thick = 4f + 9f * flare;
            float left = -width * 0.5f;
            if (top > left)
            {
                b.Rect((left + top) * 0.5f, Half - height, top - left, thick, line);
            }
            if (bottom > left)
            {
                // 下の帯は右から来るので、線も右から。
                float from = width * 0.5f - (bottom - left);
                b.Rect((from + width * 0.5f) * 0.5f, height - Half, width * 0.5f - from, 4f, new Color(1f, 1f, 1f, 0.24f));
                float head = left + width * UiEase.Clamp01(look.Progress);
                if (head > from)
                {
                    b.Rect((from + head) * 0.5f, height - Half, head - from, thick, line);
                    b.Diamond(new Vector2(head, height - Half), 9f + 12f * flare, Color.white);
                }
            }
            if (look.Since >= 0f)
            {
                Sparks(b, width, height, look.Since, line);
            }

            float middle = Half - Band * 0.5f;
            Tag(b, left + 64f, middle, t, look);
            if (!string.IsNullOrEmpty(look.Title))
            {
                Title(b, width, height, t, look);
            }
        }

        // 帯 1 本。side が 1 なら上の帯（左から）、-1 なら下の帯（右から）。通った所の長さを、左の端からの x にして返す。
        private static float Bar(ShapeBrush b, float width, float t, float height, float side, Color color)
        {
            float half = width * 0.5f;
            const float lean = ScreenCuts.Slant;
            float p = UiEase.Span(t, 0f, Run);
            if (p <= 0f)
            {
                return -half;
            }
            float run = Travel(p);
            float edge = Mathf.Lerp(-half - 240f, half + 80f, run);
            float y = side * (Half - height * 0.5f);
            float far = -half - 200f;
            if (edge > far)
            {
                b.Slant(side * (far + edge) * 0.5f, y, edge - far, height, lean, ActParts.Fade(ActParts.Ink, 0.96f));
            }
            // 先頭の刃: 速いほど長い。
            float speed = Mathf.Max(0f, Travel(Mathf.Min(1f, p + 0.05f)) - Travel(Mathf.Max(0f, p - 0.05f)));
            float blade = 90f + 620f * speed;
            if (p < 1f)
            {
                b.Slant(side * (edge + blade * 0.5f), y, blade, height, lean, color);
                b.Slant(side * (edge + blade + 26f), y, 26f, height, lean, Color.white);
            }
            return Mathf.Min(half, edge);
        }

        // 帯の進み方: すぐに走り出して、長く減速する（場面はもう始まっているので、ためない）。
        private static float Travel(float p) => UiEase.CubicBezier(0.32f, 0.05f, 0.18f, 1f, p);

        // 「REPLAY」の赤い札（左から開く）と、スローの間の「SLOW」。
        private static void Tag(ShapeBrush b, float x, float y, float t, in Look look)
        {
            const float w = 246f;
            const float h = 46f;
            const float lean = ScreenCuts.Slant;
            float open = UiEase.Glide(UiEase.Span(t, 0.17f, 0.24f));
            if (open <= 0f)
            {
                return;
            }
            b.Save();
            b.ClipHalf(new Vector2(x - 20f + (w + 40f) * open, y), new Vector2(-1f, lean));
            b.Slant(x + w * 0.5f, y, w, h, lean, Red);
            // 録画の印のように、1 秒ごとに点滅する丸。
            bool on = Mathf.Repeat(t, 1f) < 0.62f;
            b.Regular(new Vector2(x + 32f, y), 9f, 20, 0f, on ? Color.white : new Color(1f, 1f, 1f, 0.3f));
            b.Text("REPLAY", x + 54f, y - 14f, 28f, 0f, Color.white, 0.04f);
            b.Restore();
            float slow = UiEase.Glide(UiEase.Span(t, 0.27f, 0.22f));
            if (look.Slow && slow > 0f)
            {
                float left = x + w + 16f;
                b.Save();
                b.ClipHalf(new Vector2(left - 20f + 190f * slow, y), new Vector2(-1f, lean));
                b.Slant(left + 73f, y, 146f, h, lean, Color.white);
                b.Text("SLOW", left + 73f, y - 13f, 26f, 0.5f, ActParts.Ink, 0.04f);
                b.Restore();
            }
        }

        // 場面の名前: 右の端から、1 文字ずつ上から落ちて止まる（帯の外は切る）。
        private void Title(ShapeBrush b, float width, float height, float t, in Look look)
        {
            ShapeBrush.Layout(look.Title, TitleSize, 1f, 0.05f, _lefts);
            float x = width * 0.5f - 44f;
            float y = Half - 60f;
            b.Save();
            b.ClipRect(0f, Half - height * 0.5f, width, height);
            for (int i = 0; i < look.Title.Length; i++)
            {
                float at = TitleAt + i * LetterStep;
                float p = UiEase.Span(t, at, Punch);
                if (p <= 0f)
                {
                    continue;
                }
                float s = t - at - Punch;
                float squash = s >= 0f ? 0.22f * Mathf.Exp(-16f * s) : -0.35f;
                b.Save();
                b.Move(x + _lefts[i], y + 110f * (1f - UiEase.InCubic(p)));
                b.Scale(1f + squash * 0.5f, 1f - squash);
                b.Letter(look.Title[i], TitleSize, Color.Lerp(look.Color, Color.white, UiEase.Span(s, 0f, 0.14f)));
                b.Restore();
            }
            b.Restore();
        }

        // 決め手の瞬間に、上下の縁に沿って真ん中から外へ走る短い線。
        private static void Sparks(ShapeBrush b, float width, float height, float since, Color color)
        {
            const int Count = 9;
            float p = UiEase.Span(since, 0f, 0.42f);
            if (p >= 1f)
            {
                return;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int way = -1; way <= 1; way += 2)
                {
                    for (int i = 0; i < Count; i++)
                    {
                        float reach = width * (0.12f + 0.4f * ActParts.Noise(41 + side * 7 + way, i));
                        float head = reach * UiEase.Expo(p);
                        float tail = reach * UiEase.InOutCubic(p);
                        float y = side * (Half - height - 9f - 34f * ActParts.Noise(59 + side + way * 3, i));
                        b.Line(new Vector2(way * tail, y), new Vector2(way * head, y), 5f * (1f - p), i % 3 == 0 ? Color.white : color);
                    }
                }
            }
        }
    }
}
