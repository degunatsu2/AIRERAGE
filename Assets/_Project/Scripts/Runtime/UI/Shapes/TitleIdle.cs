using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// タイトルの画面の、ロゴの後ろの帯と「PRESS ANY BUTTON」（docs/15 6.80）。帯はアンカーから左右へ走る線が上下に開いてでき、縁の目盛りが拍ごとに
    /// 1 目盛りずつ進む。案内は、水色の板と一緒に真ん中から左右へ開いて出て、両脇の菱形が拍ごとに外へ跳ねる。
    /// 色は、ロゴと同じ水色と白だけ（帯の地も、黒ではなく深い水色を薄く敷く。2026-12-31）。
    /// 座標は、画面の真ん中が原点、高さが 1080（上が正）。
    /// </summary>
    public sealed class TitleIdle
    {
        public const string Prompt = "PRESS ANY BUTTON";
        private const float BandHeight = 302f;
        private const float PromptY = -252f;
        private const float PromptSize = 25f;
        private const float Tracking = 0.16f;
        private const float Step = 240f;
        private const float PlateHeight = 60f;
        private const float Lean = 0.325f;

        private static readonly Color Shade = new Color(0.02f, 0.36f, 0.72f, 0.5f);
        /// <summary>案内の後ろの板。後ろは明るい空やビルなので、小さな白い字が溶けない濃さの水色にする。</summary>
        private static readonly Color Plate = new Color(0.02f, 0.48f, 0.86f);
        private static readonly Color Cyan = new Color(0.22f, 0.78f, 1f);

        /// <summary>
        /// band は帯が出始めてからの拍、prompt は案内が出始めてからの拍（負ならまだ）。beat は曲の拍。center は帯の真ん中の高さ、from は線が
        /// 走り出す x（アンカーの場所）。
        /// </summary>
        public void Paint(ShapeBrush brush, float width, float band, float prompt, float beat, float center, float from)
        {
            if (band > 0f)
            {
                Band(brush, width, band, beat, center, from);
            }
            if (prompt > 0f)
            {
                Words(brush, prompt, beat);
            }
        }

        private static void Band(ShapeBrush b, float width, float t, float beat, float center, float from)
        {
            float half = width * 0.5f + 40f;
            float run = UiEase.Sweep(UiEase.Span(t, 0f, 0.5f));
            float left = Mathf.Lerp(from, -half, run);
            float right = Mathf.Lerp(from, half, run);
            float open = UiEase.Glide(UiEase.Span(t, 0.36f, 0.8f));
            float tall = BandHeight * open;
            b.Rect((left + right) * 0.5f, center, right - left, Mathf.Max(3f, tall), open > 0f ? Shade : Cyan);
            for (int side = -1; side <= 1; side += 2)
            {
                float y = center + side * tall * 0.5f;
                b.Rect((left + right) * 0.5f, y, right - left, 3f, Cyan);
                if (open <= 0f)
                {
                    continue;
                }
                // 縁の目盛り: 拍ごとに 1 目盛り進む（上は右へ、下は左へ）。
                float whole = Mathf.Floor(beat);
                float move = side * (whole + UiEase.Flick(UiEase.Span(beat - whole, 0f, 0.5f))) * Step;
                int count = Mathf.CeilToInt(width / Step) + 2;
                for (int i = 0; i < count; i++)
                {
                    float x = Mathf.Repeat(i * Step + move, count * Step) - count * Step * 0.5f;
                    b.Slant(x, y, 74f * open, 9f, Lean, Cyan);
                }
            }
        }

        private static void Words(ShapeBrush b, float t, float beat)
        {
            float phase = beat - Mathf.Floor(beat);
            float pulse = Mathf.Exp(-4f * phase);
            float show = UiEase.Expo(UiEase.Span(t, 0f, 0.8f));
            float tracking = Tracking + 0.5f * (1f - show);
            float half = ShapeBrush.Width(Prompt, PromptSize, tracking) * 0.5f;
            float seen = (half + 40f) * show;
            float middle = PromptY + PromptSize * 0.5f;
            b.Slant(0f, middle, seen * 2f, PlateHeight, Lean, Plate);
            b.Save();
            b.ClipHalf(new Vector2(-seen, middle), new Vector2(1f, -Lean));
            b.ClipHalf(new Vector2(seen, middle), new Vector2(-1f, Lean));
            float bright = Mathf.Lerp(0.72f, 1f, Mathf.Max(pulse, 1f - UiEase.Span(t, 0.6f, 0.8f)));
            b.Text(Prompt, 0f, PromptY, PromptSize, 0.5f, new Color(1f, 1f, 1f, bright), tracking);
            b.Restore();
            for (int side = -1; side <= 1; side += 2)
            {
                b.Diamond(new Vector2(side * (seen + 14f + 16f * pulse), middle), 9f + 3f * pulse, Cyan);
                b.Rect(side * (seen + 74f + 16f * pulse), middle, 70f * show, 3f, Cyan);
            }
        }
    }
}
