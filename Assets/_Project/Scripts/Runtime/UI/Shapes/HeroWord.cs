using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// メインメニューの右の、選んでいる項目の大きな名前（docs/15 6.84）: 名前を 2 段に割り、段ごとに、白い紙の面の斜めの縁から画面の右の端の手前までの幅へそろえて組む
    /// （全部の字が画面に収まる。2026-12-31 までは、前に立つキャラクターに合わせて右へはみ出させていた）。
    ///
    /// 名前が変わるときは、段ごとに 1 枚の斜めの板が右から左へ走り抜ける。板の前の縁が前の名前を消し、後ろの縁が次の名前を出す（0.3 秒ほど）。
    /// </summary>
    public static class HeroWord
    {
        /// <summary>文字の傾き（横のずれ ÷ 高さ）。</summary>
        public const float Lean = 0.2f;

        /// <summary>名前が出そろうまでの秒数。</summary>
        public const float Seconds = 0.5f;

        // 紙の面の右の縁から文字までの余白、文字から画面の右の端までの余白、段の間、いちばん高い段の高さ、文字のかたまりの真ん中の高さ（px。高さ 1080 の画面で）。
        private const float Margin = 104f;
        private const float RightMargin = 60f;
        private const float Gap = 30f;
        private const float TallestRow = 356f;
        private const float MiddleY = 44f;
        private const float Tracking = -0.02f;

        // 段ごとの遅れと、板の前の縁・後ろの縁が走る時間（秒）。
        private const float RowStep = 0.045f;
        private const float FrontSeconds = 0.13f;
        private const float BackAt = 0.05f;
        private const float BackSeconds = 0.2f;

        /// <summary>名前を段に割る（空白があれば語ごと。なければ真ん中で、奇数の文字数なら上の段を短く）。</summary>
        public static string[] Rows(string word)
        {
            if (string.IsNullOrEmpty(word))
            {
                return System.Array.Empty<string>();
            }
            int space = word.IndexOf(' ');
            if (space > 0)
            {
                return new[] { word.Substring(0, space), word.Substring(space + 1) };
            }
            return word.Length < 3 ? new[] { word } : new[] { word.Substring(0, word.Length / 2), word.Substring(word.Length / 2) };
        }

        /// <summary>
        /// 名前 word を描く。panel は白い紙の面の右の端（画面の幅に対する割合）、before は前の名前（なければ空）、t は変わってからの秒、drop は文字の後ろへずらした影の色、
        /// blade は走り抜ける板の色。
        /// </summary>
        public static void Paint(ShapeBrush b, float width, float panel, string word, string before, float t, Color face, Color drop, Color blade)
        {
            float left = width * (panel - 0.5f) - 220f;
            float right = width * 0.5f + 40f;
            string[] rows = Rows(word);
            string[] old = Rows(before);
            var heights = new float[2];
            var tops = new float[2];
            int count = Mathf.Max(rows.Length, old.Length);
            for (int i = 0; i < count; i++)
            {
                float u = t - i * RowStep;
                float front = Mathf.Lerp(right + 200f, left, UiEase.Sweep(UiEase.Span(u, 0f, FrontSeconds)));
                float back = Mathf.Lerp(right + 200f, left - 40f, UiEase.Sweep(UiEase.Span(u, BackAt, BackSeconds)));
                if (i < old.Length && front > left + 1f)
                {
                    Layout(old, width, panel, heights, tops);
                    b.Save();
                    b.ClipHalf(new Vector2(front, tops[i] - heights[i] * 0.5f), new Vector2(-0.951f, 0.309f));
                    Row(b, old[i], width, tops[i], heights[i], 0f, 0f, face, drop);
                    b.Restore();
                }
                float top = tops[i];
                float height = heights[i];
                if (i < rows.Length)
                {
                    Layout(rows, width, panel, heights, tops);
                    top = tops[i];
                    height = heights[i];
                    if (u > BackAt)
                    {
                        float settle = UiEase.Glide(UiEase.Span(u, BackAt, Seconds - BackAt - RowStep));
                        // 出た後も、上の段は左へ、下の段は右へ、ゆっくり流れる（完全には止まらない）。
                        float drift = (i == 0 ? -1f : 1f) * 16f * (1f - Mathf.Exp(-Mathf.Max(0f, u - Seconds) / 5f));
                        b.Save();
                        b.ClipHalf(new Vector2(back, top - height * 0.5f), new Vector2(0.951f, -0.309f));
                        Row(b, rows[i], width, top, height, (1f - settle) * 170f + drift, (1f - settle) * 0.1f, face, drop);
                        b.Restore();
                    }
                }
                if (front < right + 199f && back > left - 39f && height > 1f)
                {
                    float tall = height * 1.12f;
                    b.Slant((front + back) * 0.5f, top - height * 0.5f, Mathf.Max(0f, back - front), tall, Skin.Lean, blade);
                }
            }
        }

        // 段の高さ: それぞれの幅を、紙の縁から右の端までにそろえる。縁は斜めなので、段の場所と交互に決める。
        private static void Layout(string[] rows, float width, float panel, float[] heights, float[] tops)
        {
            float right = width * 0.5f - RightMargin;
            for (int i = 0; i < rows.Length; i++)
            {
                heights[i] = 0f;
                tops[i] = 0f;
            }
            for (int pass = 0; pass < 4; pass++)
            {
                float total = Gap * (rows.Length - 1);
                for (int i = 0; i < rows.Length; i++)
                {
                    float room = right - Edge(width, panel, tops[i] - heights[i] * 0.5f);
                    heights[i] = Mathf.Min(TallestRow, room / Mathf.Max(0.1f, ShapeBrush.Width(rows[i], 1f, Tracking) + Lean));
                    total += heights[i];
                }
                float y = MiddleY + total * 0.5f;
                for (int i = 0; i < rows.Length; i++)
                {
                    tops[i] = y;
                    y -= heights[i] + Gap;
                }
            }
        }

        private static void Row(ShapeBrush b, string text, float width, float top, float height, float shift, float spread, Color face, Color drop)
        {
            float right = width * 0.5f - RightMargin + shift;
            b.Save();
            b.Move(right, top - height);
            b.Lean(Lean);
            if (drop.a > 0f)
            {
                b.Text(text, -height * Lean - 13f, -11f, height, 1f, drop, Tracking + spread);
            }
            b.Text(text, -height * Lean, 0f, height, 1f, face, Tracking + spread);
            b.Restore();
        }

        // 高さ y での、紙の面の右の縁（MainMenuPanel の縁と同じ傾き）から余白を取った所。
        private static float Edge(float width, float panel, float y) => width * (panel - 0.5f) + 24f + y * Skin.Lean + Margin;
    }
}
