using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 実績・熟練度・ミッション・ランクの知らせの札の絵（docs/15 6.84。中身と出し方は RewardToastHud）。墨の刃の左に種類の色の面と、墨の印。
    /// 座標は札の真ん中が原点で、上が正。
    /// </summary>
    public static class ToastBlade
    {
        public const float Width = 640f;
        public const float Height = 104f;

        /// <summary>左と下の縁の太さと、印を置く色の面の幅。</summary>
        public const float Edge = 6f;
        public const float Block = 118f;

        private const float Lean = Skin.Lean;
        private const float Cut = 0.2f;
        private const float Face = Height - Edge;
        private const float BladeWidth = Width - Height * Lean - Edge;

        /// <summary>印の真ん中の x。</summary>
        public const float IconX = -BladeWidth * 0.5f + Block * 0.5f + Edge * 0.5f;

        /// <summary>高さ y の行の、文字の左の端と、文字に使える幅。</summary>
        public static float TextLeft(float y) => -BladeWidth * 0.5f + Block + y * Lean + 22f;

        public static float TextRoom(float y) => BladeWidth * 0.5f + Mathf.Min(0f, y) * Lean + y * Lean * (y > 0f ? 1f : 0f) - 14f - TextLeft(y);

        /// <summary>札の面。word は、後ろに大きく敷く言葉（種類の英語の短い名前）。</summary>
        public static void Plate(ShapeBrush b, Color accent, string word)
        {
            b.Save();
            b.Move(Edge * 0.5f, Edge * 0.5f);
            HudSkin.EdgePlate(b, BladeWidth, Face, Skin.Ink, accent, new Vector2(-Edge, -Edge), Cut);
            Skin.ClipBlade(b, BladeWidth, Face, Lean, Cut);
            // 面の中に、地の色の大きな言葉を切り抜いて敷く。
            float size = 84f;
            b.Text(word, BladeWidth * 0.5f + 8f, -Face * 0.5f - 12f, size, 1f, Skin.InkLift, 0.01f);
            b.Slant((Block - BladeWidth) * 0.5f, 0f, Block, Face, Lean, accent);
            b.Restore();
        }

        /// <summary>札の上を、左から右へ走る光（p は 0〜1）。</summary>
        public static void Sheen(ShapeBrush b, float p, float strength)
        {
            if (p <= 0f || p >= 1f || strength <= 0f)
            {
                return;
            }
            b.Save();
            b.Move(Edge * 0.5f, Edge * 0.5f);
            Skin.ClipBlade(b, BladeWidth, Face, Lean, Cut);
            float x = (UiEase.InOutCubic(p) - 0.5f) * (BladeWidth + 120f);
            b.Slant(x, 0f, 70f, Face, Lean, new Color(1f, 1f, 1f, 0.26f * strength * Mathf.Sin(p * Mathf.PI)));
            b.Slant(x + 52f, 0f, 14f, Face, Lean, new Color(1f, 1f, 1f, 0.2f * strength * Mathf.Sin(p * Mathf.PI)));
            b.Restore();
        }

        /// <summary>来るときと帰るときに、札を覆う色（from〜to は札の幅に対する割合、open は縦の開き具合）。</summary>
        public static void Cover(ShapeBrush b, float from, float to, float open, Color color)
        {
            if (to - from <= 0.002f)
            {
                return;
            }
            b.Save();
            b.Move(Edge * 0.5f, Edge * 0.5f);
            Skin.ClipBlade(b, BladeWidth + Edge * 2f, Face + Edge * 2f);
            float w = BladeWidth + 30f;
            float left = -w * 0.5f + w * from;
            float right = -w * 0.5f + w * to;
            b.Slant((left + right) * 0.5f, 0f, right - left, (Face + Edge * 2f) * Mathf.Min(1f, open), Lean, color);
            b.Restore();
        }

        /// <summary>印が打ち込まれた瞬間に散る線（since は打ち込まれてからの秒）。</summary>
        public static void Burst(ShapeBrush b, float since, Color color)
        {
            float p = UiEase.Span(since, 0f, 0.34f);
            if (p <= 0f || p >= 1f)
            {
                return;
            }
            float away = Mathf.Lerp(36f, 80f, UiEase.Expo(p));
            float length = 32f * (1f - p);
            for (int i = 0; i < 10; i++)
            {
                Vector2 along = ShapeBrush.Direction(i * 36f + 12f);
                var at = new Vector2(IconX, 0f);
                b.Line(at + along * away, at + along * (away + length), Mathf.Lerp(5f, 1.5f, p), color);
            }
        }

        /// <summary>実績の印: 回りながら止まる、大小 4 本ずつの光の星（墨の色）。since は打ち込まれてからの秒、scale は大きさ。</summary>
        public static void Star(ShapeBrush b, float since, float scale)
        {
            b.Save();
            b.Move(IconX, 0f);
            b.Rotate(90f * Mathf.Pow(1f - Mathf.Clamp01(since / 0.6f), 3f));
            b.Scale(scale);
            for (int i = 0; i < 8; i++)
            {
                Vector2 along = ShapeBrush.Direction(i * 45f);
                var across = new Vector2(-along.y, along.x);
                float reach = i % 2 == 0 ? 37f : 21f;
                float half = i % 2 == 0 ? 7.5f : 5.5f;
                b.Fill(Skin.Ink, across * half, across * -half, along * reach);
            }
            b.Regular(Vector2.zero, 10f, 4, 0f, Skin.Ink);
            b.Regular(Vector2.zero, 5f, 4, 0f, Color.white);
            b.Restore();
        }

        /// <summary>熟練度とミッションの印: 墨の菱形の中に大きな文字 text、下に小さな文字 tag。</summary>
        public static void Badge(ShapeBrush b, string text, string tag, Color accent, float scale)
        {
            b.Save();
            b.Move(IconX, 5f);
            b.Scale(scale);
            b.Diamond(Vector2.zero, 38f, Skin.Ink);
            float size = Mathf.Min(24f, 44f / Mathf.Max(0.5f, ShapeBrush.Width(text, 1f, 0.01f)));
            b.Text(text, 0f, -size * 0.5f, size, 0.5f, Color.white, 0.01f);
            b.Restore();
            float width = ShapeBrush.Width(tag, 11f, 0.03f) + 16f;
            b.Slant(IconX - 34f * Lean, -34f, width, 17f, Lean, Skin.Ink);
            b.Text(tag, IconX - 34f * Lean, -39.5f, 11f, 0.5f, accent, 0.03f);
        }
    }
}
