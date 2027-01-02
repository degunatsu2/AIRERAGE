using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// ゲームパッドで使う、頭上のアイテムバッグの絵（docs/15 6.84。中身と動きは ItemWheel）。墨の刃に 3 つの枠、枠の上に十字キーの向き、捨てる間は
    /// 左にゴミ箱の札。座標は真ん中の枠の真ん中が原点で、上が正。アイテムの絵は呼ぶ側が重ねる。
    /// </summary>
    public static class BagBlade
    {
        public const float Cell = 46f;
        public const float Gap = 8f;

        private const float Pad = 9f;
        private const float Edge = 4f;
        private const float Lean = Skin.Lean * 0.5f;
        private const float Height = Cell + Pad * 2f;
        private const float Width = Cell * 3f + Gap * 2f + Pad * 2f + 8f;
        private static readonly Color Key = new Color(0.35f, 0.85f, 1f);
        private static readonly Color Red = new Color(1f, 0.25f, 0.24f);

        /// <summary>左から index 番目の枠の真ん中の x。</summary>
        public static float CellX(int index) => (index - 1) * (Cell + Gap);

        /// <summary>札の面と枠。drop は捨てるボタンも押しているか。</summary>
        public static void Plate(ShapeBrush b, bool drop)
        {
            if (drop)
            {
                b.Save();
                b.Move(-Width * 0.5f - 25f, 0f);
                HudSkin.EdgePlate(b, 46f, Height, Red, Skin.Ink, new Vector2(-Edge, -Edge), 0f, Lean);
                Trash(b, 34f);
                b.Restore();
            }
            HudSkin.EdgePlate(b, Width, Height, Skin.Ink, drop ? Red : Key, new Vector2(-Edge, -Edge), 0.18f, Lean);
            for (int i = 0; i < 3; i++)
            {
                b.Slant(CellX(i), 0f, Cell, Cell, Lean, Skin.InkLift);
                Arrow(b, new Vector2(CellX(i) + Height * 0.5f * Lean, Height * 0.5f + 8f), i);
            }
        }

        /// <summary>枠 index の、クールタイムの残り（left 0〜1 の分だけ上から暗く）と秒数。</summary>
        public static void Cooldown(ShapeBrush b, int index, float left, string seconds)
        {
            float x = CellX(index);
            float h = Cell * Mathf.Clamp01(left);
            b.Slant(x + (Cell - h) * 0.5f * Lean, (Cell - h) * 0.5f, Cell, h, Lean, ActParts.Fade(Skin.Ink, 0.72f));
            if (!string.IsNullOrEmpty(seconds))
            {
                HeadBlade.Word(b, seconds, x, -8f, 16f, 0.5f, Color.white);
            }
        }

        /// <summary>使えない枠 index に付く、赤いバツ印。</summary>
        public static void Cross(ShapeBrush b, int index, float alpha)
        {
            var at = new Vector2(CellX(index), 0f);
            HeadBlade.Times(b, at, Cell * 0.5f, 13f, ActParts.Fade(Skin.Ink, alpha));
            HeadBlade.Times(b, at, Cell * 0.44f, 7.5f, ActParts.Fade(Red, alpha));
        }

        // 十字キーの向き（0 左・1 上・2 右）の三角。
        private static void Arrow(ShapeBrush b, Vector2 at, int slot)
        {
            float degrees = slot == 0 ? 180f : slot == 1 ? 90f : 0f;
            b.Regular(at, 10.5f, 3, degrees, Skin.Ink);
            b.Regular(at, 6.5f, 3, degrees, Color.white);
        }

        // ゴミ箱（ふた・持ち手・先の細い箱と縦の筋）。
        private static void Trash(ShapeBrush b, float size)
        {
            b.Save();
            b.Scale(size / 34f);
            Color white = Color.white;
            b.Rect(0f, 14.5f, 9f, 3.5f, white);
            b.Rect(0f, 10f, 27f, 4f, white);
            b.Fill(white, new Vector2(-11f, 6f), new Vector2(-8.5f, -16f), new Vector2(8.5f, -16f), new Vector2(11f, 6f));
            b.Line(new Vector2(-4.2f, 2f), new Vector2(-3.4f, -12f), 2.4f, Red);
            b.Line(new Vector2(4.2f, 2f), new Vector2(3.4f, -12f), 2.4f, Red);
            b.Restore();
        }
    }
}
