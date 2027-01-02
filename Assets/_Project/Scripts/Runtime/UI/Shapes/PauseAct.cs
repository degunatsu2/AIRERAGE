using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 一時停止の画面の後ろの絵（docs/15 6.80）。今の時刻だけから描く。
    /// 一時停止の印の 2 本の棒が、上と下から走ってきて真ん中でぴたりと止まり（<see cref="Stop"/>。時間が止まる）、左右へ開いて、間に項目の面ができる。
    /// 閉じるときは面がすぐ消え、2 本の棒だけが真ん中へ走って細い線になって消える（試合はすぐ続く）。
    /// </summary>
    public sealed class PauseAct
    {
        /// <summary>棒が止まる・開き始める・開き終わる時刻（秒）と、閉じる長さ。</summary>
        public const float Stop = 0.075f;
        public const float Spread = 0.11f;
        public const float Settled = 0.27f;
        public const float ExitSeconds = 0.15f;

        /// <summary>項目の面の幅の半分。</summary>
        public const float Half = 420f;

        private const string Word = "PAUSE";
        private const float TitleSize = 84f;
        private const float TitleY = 246f;
        private const float Together = 60f;

        private readonly List<float> _lefts = new List<float>();

        /// <summary>後ろを暗くする濃さ（0〜1）。</summary>
        public static float Dim(float open) => UiEase.OutCubic(UiEase.Clamp01((open - Stop) / 0.12f));

        /// <param name="open">開いてからの秒。</param>
        /// <param name="close">閉じ始めてからの秒（閉じていなければ負）。</param>
        public void Paint(ShapeBrush b, float width, float open, float close, Color accent)
        {
            float slant = ScreenCuts.Slant;
            if (close >= 0f)
            {
                float p = UiEase.Clamp01(close / ExitSeconds);
                if (p >= 1f)
                {
                    return;
                }
                float at = Half * (1f - UiEase.InCubic(p));
                float thin = 14f * (1f - p) + 1.5f;
                Bar(b, -at, 0f, thin, slant, accent);
                Bar(b, at, 0f, thin, slant, accent);
                return;
            }
            if (open < Stop)
            {
                // 加速してきて、そのまま止まる。
                float far = 1500f * (1f - Mathf.Pow(open / Stop, 1.7f));
                Bar(b, -Together, far, 52f, slant, accent);
                Bar(b, Together, -far, 52f, slant, accent);
                return;
            }
            float grow = UiEase.SnapOut(UiEase.Clamp01((open - Spread) / (Settled - Spread)));
            float edge = Mathf.Lerp(Together, Half, grow);
            float thick = Mathf.Lerp(52f, 14f, grow);
            if (grow > 0f)
            {
                Panel(b, edge, open, slant, accent);
            }
            Bar(b, -edge, 0f, thick, slant, accent);
            Bar(b, edge, 0f, thick, slant, accent);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Slant(side * (edge + 34f * grow + thick * 0.5f), 0f, 4f * grow, 1100f, slant, ActParts.Fade(Color.white, 0.8f));
                b.Slant(side * (edge + 52f * grow + thick * 0.5f), 0f, 2f * grow, 1100f, slant, ActParts.Fade(accent, 0.8f));
            }
            // 止まった衝撃: 棒の両側へ、短い横線が走る。
            float hit = UiEase.Clamp01((open - Stop) / 0.2f);
            if (hit < 1f)
            {
                float run = UiEase.Expo(hit);
                for (int i = 0; i < 12; i++)
                {
                    float side = i % 2 == 0 ? -1f : 1f;
                    float y = (ActParts.Noise(i, 3) - 0.5f) * 980f;
                    float length = (90f + 260f * ActParts.Noise(i, 4)) * (1f - hit);
                    float x = side * (Together + 60f + 620f * run * (0.5f + 0.5f * ActParts.Noise(i, 5))) + y * slant;
                    b.Rect(x, y, length, 5f * (1f - hit) + 1f, i % 3 == 0 ? accent : Color.white);
                }
            }
        }

        private static void Bar(ShapeBrush b, float x, float y, float thick, float slant, Color accent)
        {
            b.Slant(x + y * slant, y, thick, 1100f, slant, accent);
            b.Slant(x + y * slant, y, thick * 0.62f, 1100f, slant, Color.white);
        }

        // 棒の間の面: 墨色の中を、縁だけの大きな文字がゆっくり流れる。題の文字は 1 つずつ下から立ち上がる。
        private void Panel(ShapeBrush b, float edge, float open, float slant, Color accent)
        {
            var dark = new Color(ActParts.Ink.r, ActParts.Ink.g, ActParts.Ink.b, 0.9f);
            b.Slant(0f, 0f, edge * 2f, 1100f, slant, dark);
            b.Save();
            Vector2 inward = new Vector2(1f, -slant).normalized;
            b.ClipHalf(new Vector2(-edge, 0f), inward);
            b.ClipHalf(new Vector2(edge, 0f), -inward);
            const float Big = 210f;
            const float Tracking = 0.05f;
            float step = ShapeBrush.Width(Word, Big, Tracking) + 130f;
            for (int row = 0; row < 5; row++)
            {
                float y = (row - 2) * 258f;
                float flow = Mathf.Repeat(open * 16f * (row % 2 == 0 ? 1f : -1f) + row * 317f, step);
                b.Save();
                b.Move(y * slant, y);
                b.Lean(slant);
                for (float x = -Half - step + flow; x < Half + 60f; x += step)
                {
                    b.TextOutline(Word, x, -Big * 0.5f, Big, 0f, 2.5f, ActParts.Fade(accent, 0.13f), Tracking);
                }
                b.Restore();
            }
            b.Restore();

            // 題と、その下の線。
            ShapeBrush.Layout(Word, TitleSize, 0.5f, 0.08f, _lefts);
            float middle = TitleY * slant;
            b.Save();
            b.ClipRect(middle, TitleY, 900f, TitleSize + 26f);
            for (int i = 0; i < Word.Length; i++)
            {
                float rise = UiEase.SnapOut(UiEase.Clamp01((open - 0.15f - i * 0.022f) / 0.17f));
                b.Save();
                b.Move(middle + _lefts[i], TitleY - TitleSize * 0.5f - (1f - rise) * (TitleSize + 30f));
                b.Lean(0.2f);
                b.Letter(Word[i], TitleSize, Color.white);
                b.Restore();
            }
            b.Restore();
            float line = UiEase.SnapOut(UiEase.Clamp01((open - 0.2f) / 0.22f));
            if (line > 0f)
            {
                float y = TitleY - 74f;
                b.Slant(y * slant, y, 620f * line, 5f, slant, accent);
                b.Diamond(new Vector2(y * slant - 310f * line - 16f, y), 9f, Color.white);
                b.Diamond(new Vector2(y * slant + 310f * line + 16f, y), 9f, Color.white);
            }
        }
    }
}
