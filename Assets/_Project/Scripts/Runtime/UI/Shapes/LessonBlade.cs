using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// チュートリアルの札の絵（docs/15 6.84。文と出し方は TutorialDirector）。墨の札の左に、手順の番号の色の面。右上に手順の目盛り。キーの札は、押す拍子に
    /// 沈む。どれも上が正。
    /// </summary>
    public static class LessonBlade
    {
        public const float Width = 900f;
        public const float Height = 172f;

        /// <summary>左の色の面の幅。</summary>
        public const float Block = 124f;

        /// <summary>縁の太さ。</summary>
        public const float Edge = 6f;

        private const float Lean = Skin.Lean * 0.6f;
        private const float PipWidth = 30f;
        private const float PipGap = 7f;

        /// <summary>高さ y（札の下の辺が 0）での、文字を置ける左の端と右の端（札の左の端が 0。height は札の高さ）。</summary>
        public static float LeftAt(float y) => Block + 22f + y * Lean;

        public static float RightAt(float y, float height) => Width - (height - y) * Lean - 24f;

        /// <summary>
        /// 札。原点は左下の角。open は左から開いた割合、number は手順の番号（1 から）、count は手順の数、since は今の手順になってからの秒、pulse は
        /// 今の目盛りの脈（0〜1）、flash は終えたばかりの目盛りの光（0〜1）。
        /// </summary>
        public static void Panel(ShapeBrush b, float height, float open, int number, int count, float since, float pulse, float flash, Color accent, Color done)
        {
            b.Save();
            if (open < 1f)
            {
                b.ClipHalf(new Vector2(-Edge * 2f + (Width + Edge * 4f) * open, 0f), new Vector2(-1f, Lean));
            }
            float face = Width - height * Lean;
            b.Save();
            b.Move(Width * 0.5f, height * 0.5f);
            HudSkin.EdgePlate(b, face, height, Skin.Ink, accent, new Vector2(-Edge, -Edge), 0.14f, Lean);
            Skin.ClipBlade(b, face, height, Lean, 0.14f);
            Skin.WordTexture(b, "LESSON", Width, height, height * 0.66f, Block + 170f, -10f, Skin.InkLift, Lean);
            b.Slant(-Width * 0.5f + (Block + height * Lean) * 0.5f, 0f, Block, height, Lean, accent);
            b.Restore();

            // 手順の番号: 前の数字が上へ抜け、次の数字が下から入る。
            float middle = height * 0.5f;
            float x = Block * 0.5f + middle * Lean;
            float turn = UiEase.Expo(UiEase.Span(since, 0.04f, 0.34f));
            b.Save();
            b.ClipRect(x, middle - 4f, Block * 1.4f, 72f);
            string digits = HudDigits(number);
            b.Text(digits, x, middle - 28f - 74f * (1f - turn), 50f, 0.5f, Skin.Ink, 0f);
            if (turn < 1f && number > 1)
            {
                b.Text(HudDigits(number - 1), x, middle - 28f + 74f * turn, 50f, 0.5f, Skin.Ink, 0f);
            }
            b.Restore();
            float top = height - 30f;
            b.Text("STEP", Block * 0.5f + top * Lean, top, 13f, 0.5f, Skin.Ink, 0.12f);
            b.Text("/ " + HudDigits(count), Block * 0.5f + 16f * Lean, 16f, 13f, 0.5f, Skin.Ink, 0.06f);

            // 手順の目盛り（終えた手順・今の手順・まだの手順）。
            float y = height - 24f;
            float right = RightAt(y, height);
            for (int i = 0; i < count; i++)
            {
                float at = right - (count - i - 0.5f) * (PipWidth + PipGap);
                float grow = UiEase.Expo(UiEase.Span(since, 0.1f + 0.018f * i, 0.24f));
                bool now = i == number - 1;
                Color color = i < number - 1 ? done : now ? accent : Skin.InkLift;
                float thick = now ? 9f + 3f * pulse : 9f;
                if (i == number - 2)
                {
                    color = Color.Lerp(color, Color.white, flash);
                    thick += 6f * flash;
                }
                b.Slant(at - PipWidth * 0.5f * (1f - grow), y, PipWidth * grow, thick, Skin.Lean, color);
            }
            b.Restore();
        }

        /// <summary>
        /// キーの札。左の端 x、下の辺 y、幅 w、高さ h。down は押す拍子（沈んで色が付く）、hold は押し続ける長さの割合（0 なら出さない）。文字の下の
        /// 端のずれを返す。
        /// </summary>
        public static float Key(ShapeBrush b, float x, float y, float w, float h, bool down, float hold, Color accent)
        {
            const float thick = 5f;
            float sink = down ? thick - 1f : 0f;
            float cx = x + w * 0.5f;
            Color deep = Color.Lerp(accent, Skin.Ink, 0.45f);
            b.Slant(cx, y + h * 0.5f - thick * 0.5f + 0.5f, w, h, Lean, deep);
            float face = y + h * 0.5f + thick * 0.5f - sink;
            b.Slant(cx, face, w, h, Lean, down ? accent : Skin.Paper);
            if (hold > 0f)
            {
                float length = (w - 12f) * Mathf.Clamp01(hold);
                b.Slant(x + 6f + length * 0.5f - (h * 0.5f - 5f) * Lean, face - h * 0.5f + 5f, length, 4f, Lean, Skin.Ink);
            }
            return thick * 0.5f - sink;
        }

        /// <summary>押す合図の「!」と、当たる瞬間に「!」まで縮む輪。原点は「!」の真ん中、size は高さ。</summary>
        public static void Signal(ShapeBrush b, float size, float ring, Color color, bool now)
        {
            b.Ring(Vector2.zero, ring, now ? 11f : 8f, 6, 30f, Skin.Ink);
            b.Ring(Vector2.zero, ring, now ? 6f : 4f, 6, 30f, color);
            float w = size * 0.13f;
            Mark(b, size, w, 5f, Skin.Ink);
            Mark(b, size, w, 0f, now ? Color.white : color);
        }

        private static void Mark(ShapeBrush b, float size, float w, float rim, Color color)
        {
            float lean = size * 0.1f;
            b.Fill(color, new Vector2(-w * 0.6f - rim, -size * 0.14f - rim), new Vector2(w * 0.6f + rim, -size * 0.14f - rim),
                new Vector2(w * 1.1f + lean + rim, size * 0.5f + rim), new Vector2(-w * 1.1f + lean - rim, size * 0.5f + rim));
            b.Diamond(new Vector2(-lean * 0.3f, -size * 0.36f), w * 1.15f + rim * 1.2f, color);
        }

        // 0〜99 の数字（作り置き。毎フレームの文字列を作らない）。
        private static readonly string[] s_digits = new string[100];

        private static string HudDigits(int value)
        {
            value = Mathf.Clamp(value, 0, 99);
            return s_digits[value] ?? (s_digits[value] = value.ToString());
        }
    }
}
