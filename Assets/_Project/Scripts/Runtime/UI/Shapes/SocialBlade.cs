using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>エモートの吹き出し・再戦の投票の印・ピンの絵（docs/15 6.84。出し方は SocialHud）。座標は上が正。</summary>
    public static class SocialBlade
    {
        public static readonly Color Green = new Color(0.25f, 0.86f, 0.45f);

        /// <summary>
        /// 吹き出し。原点は尾の先。白い斜めの刃の左と下にエモートの色の縁、下に尾。返すのは、文字の真ん中。
        /// </summary>
        public static Vector2 Bubble(ShapeBrush b, float width, float height, Color color)
        {
            const float tail = 12f;
            const float edge = 4.5f;
            var center = new Vector2(width * 0.5f - 18f, tail + edge + height * 0.5f);
            b.Fill(Skin.Ink, new Vector2(-1f, -4f), new Vector2(28f, tail + edge + 4f), new Vector2(3f, tail + edge + 4f));
            b.Save();
            b.Move(center);
            Skin.Blade(b, width + 9f + edge, height + 9f + edge, Skin.Ink, 0.16f);
            HudSkin.EdgePlate(b, width, height, Color.white, color, new Vector2(-edge, -edge), 0.16f);
            b.Restore();
            b.Fill(color, Vector2.zero, new Vector2(23f, tail + 1f), new Vector2(6f, tail + 1f));
            return center;
        }

        /// <summary>投票の印: 緑の六角形にチェック。原点は真ん中。</summary>
        public static void Vote(ShapeBrush b, float size)
        {
            b.Regular(Vector2.zero, size * 0.58f, 6, 0f, Skin.Ink);
            b.Regular(Vector2.zero, size * 0.5f, 6, 0f, Green);
            HudGlyphs.Check(b, 0f, 0f, size * 0.56f, Color.white);
        }

        /// <summary>ピンの印: 人の色の菱形の中に、種類の色の菱形。原点は真ん中、size は幅。</summary>
        public static void Pin(ShapeBrush b, float size, Color owner, Color color)
        {
            float half = size * 0.5f;
            b.Diamond(Vector2.zero, half + 8f, Skin.Ink);
            b.Diamond(Vector2.zero, half + 4.5f, owner);
            b.Diamond(Vector2.zero, half, color);
            b.Diamond(Vector2.zero, half * 0.3f, Color.white);
        }
    }
}
