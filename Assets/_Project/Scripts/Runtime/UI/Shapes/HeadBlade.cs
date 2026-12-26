using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 頭上の番号の札・所持コイン・連鎖の絵（docs/15 6.84。置き場所は PlayerTagHud と CoinHud）。番号はその人の色の刃に墨の字、コインと連鎖は
    /// 墨の太い縁の字。ステージの中の物の上に出るので、面は小さく、色と縁で見分ける。座標は上が正。
    /// </summary>
    public static class HeadBlade
    {
        /// <summary>札の傾き（小さな札なので、大きな札より浅く）。</summary>
        public const float Lean = 0.22f;

        /// <summary>文字の大きさ（英大文字の高さ）の、札の高さに対する割合。</summary>
        public const float Letter = 0.5f;

        /// <summary>番号の札（真ん中が原点。文字は別に重ねる）。右下に墨の影、下に体を指す三角。</summary>
        public static void Tag(ShapeBrush b, float width, float height, Color color)
        {
            float w = width - height * Lean;
            float point = height * 0.26f;
            b.Slant(2.5f, -2.5f, w, height, Lean, Skin.Ink);
            b.Triangle(new Vector2(-point - 1f, -height * 0.5f - 1f), new Vector2(point + 5f, -height * 0.5f - 1f), new Vector2(2.5f, -height * 0.5f - point * 1.35f - 2.5f), Skin.Ink);
            b.Slant(0f, 0f, w, height, Lean, color);
            b.Triangle(new Vector2(-point, -height * 0.5f + 0.5f), new Vector2(point, -height * 0.5f + 0.5f), new Vector2(0f, -height * 0.5f - point * 1.2f), color);
        }

        /// <summary>墨の太い縁の字（y は文字の下の線）。縁の太さは大きさの 3 割ほど。</summary>
        public static void Word(ShapeBrush b, string text, float x, float y, float size, float anchor, Color color, float tracking = 0.02f)
        {
            float edge = Mathf.Max(3.2f, size * 0.32f);
            b.TextOutline(text, x + size * 0.05f, y - size * 0.07f, size, anchor, edge, new Color(Skin.Ink.r, Skin.Ink.g, Skin.Ink.b, color.a), tracking);
            b.Text(text, x, y, size, anchor, color, tracking);
        }

        /// <summary>墨の縁のコイン。</summary>
        public static void Coin(ShapeBrush b, float x, float y, float size)
        {
            b.Regular(new Vector2(x + size * 0.04f, y - size * 0.05f), size * 0.64f, 20, 0f, Skin.Ink);
            HudGlyphs.Coin(b, x, y, size);
        }

        /// <summary>
        /// 連鎖（真ん中の下の端が原点）: 「CHAIN ×k」と、下に次をつなげられる残りの線（left は 0〜1。負なら線を出さない）。scale は字の大きさの跳ね。
        /// </summary>
        public static void Chain(ShapeBrush b, string count, float size, float scale, float left, Color word, Color line)
        {
            const string label = "CHAIN";
            float lift = 0f;
            if (left >= 0f)
            {
                float run = size * 6.2f;
                float half = size * 0.42f;
                b.Slant(0f, half * 0.5f + 0.5f, run + 5f, half + 4f, Lean, Skin.Ink);
                float on = run * Mathf.Clamp01(left);
                b.Slant((on - run) * 0.5f, half * 0.5f + 0.5f, on, half, Lean, line);
                lift = half + 5f;
            }
            float labelWidth = ShapeBrush.Width(label, size, 0.04f);
            float countWidth = ShapeBrush.Width(count, size * 1.2f, 0.01f);
            float times = size * 0.9f;
            float gap = size * 0.42f;
            float whole = labelWidth + gap + times + countWidth;
            b.Save();
            b.Move(0f, lift + size * 0.5f);
            b.Scale(scale);
            Word(b, label, -whole * 0.5f, -size * 0.5f, size, 0f, word, 0.04f);
            var at = new Vector2(-whole * 0.5f + labelWidth + gap + times * 0.36f, -size * 0.02f);
            Times(b, at, size * 0.62f, size * 0.3f + size * 0.3f, new Color(Skin.Ink.r, Skin.Ink.g, Skin.Ink.b, word.a));
            Times(b, at, size * 0.5f, size * 0.24f, word);
            Word(b, count, whole * 0.5f, -size * 0.6f, size * 1.2f, 1f, word, 0.01f);
            b.Restore();
        }

        /// <summary>掛ける印（×）。</summary>
        public static void Times(ShapeBrush b, Vector2 at, float half, float width, Color color)
        {
            float d = half * 0.72f;
            b.Line(at + new Vector2(-d, -d), at + new Vector2(d, d), width, color);
            b.Line(at + new Vector2(-d, d), at + new Vector2(d, -d), width, color);
        }
    }
}
