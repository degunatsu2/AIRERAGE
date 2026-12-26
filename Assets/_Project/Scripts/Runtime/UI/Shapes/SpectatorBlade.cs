using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 観戦の帯の、1 人分の札の絵（docs/15 6.84。中身を決めるのは SpectatorBoardHud）。右上の札（PlayerBlade）と同じ、墨の刃と順位の色の面。
    /// 上の段に順位・ロゴ・名前・印、真ん中に BANK（大きく）・COIN・K/F・MAX COMBO、下に技の小さな札 3 枚とアイテムの枠。
    /// 座標は札の真ん中が原点で、上が正。大きさは倍率 1 のとき。
    /// </summary>
    public static class SpectatorBlade
    {
        public const float Width = 320f;
        public const float Height = 120f;

        /// <summary>傾き。背が高いので、ほかの札の半分にする。</summary>
        public const float Lean = Skin.Lean * 0.5f;

        /// <summary>左と下の、その人の色の縁の太さ。</summary>
        public const float Edge = 5f;

        /// <summary>斜めの分を除いた幅。</summary>
        public const float BladeWidth = Width - Height * Lean - Edge;

        /// <summary>上の段の高さと、順位の面の幅。</summary>
        public const float RowHeight = 34f;
        public const float RankWidth = 40f;

        /// <summary>技の小さな札とアイテムの枠の大きさ、その段の真ん中の高さ。</summary>
        public const float MiniWidth = 62f;
        public const float MiniHeight = 33f;
        public const float MiniGap = 7f;
        public const float ItemSize = 22f;
        public const float MiniY = -Height * 0.5f + Edge + 23f;

        private const float Cut = 0.13f;
        private static readonly Color Grey = new Color(0.46f, 0.47f, 0.5f);

        /// <summary>札に出す値。</summary>
        public struct Face
        {
            public int Rank;
            public bool Scored;
            public Color Color;
            public Color BankColor;

            /// <summary>灰色に沈める割合（撃破されて戻るのを待つ間）。</summary>
            public float Grey;
            public string Number;
            public string BankLabel;
            public string Bank;
            public string Coins;
            public string Record;
            public string Combo;
            public bool Crown;
            public bool Wanted;
            public bool Away;
            public bool Viewed;
            public bool Items;
        }

        /// <summary>高さ y での、縁の内側の左の端と、右の端。</summary>
        public static float LeftAt(float y) => -Width * 0.5f + Edge + (Height * 0.5f + y) * Lean;

        public static float RightAt(float y) => Width * 0.5f - (Height * 0.5f - y) * Lean;

        /// <summary>上の段の真ん中の高さ。</summary>
        public static float RowY => (Height - Edge - RowHeight) * 0.5f + Edge * 0.5f;

        /// <summary>左から index 枚目（0 Q・1 E・2 R）の小さな札と、slot 番目のアイテムの枠の真ん中の x。</summary>
        public static float MiniX(int index) => LeftAt(MiniY) + 9f + MiniWidth * 0.5f + index * (MiniWidth + MiniGap);

        public static float ItemX(int slot) => MiniX(2) + MiniWidth * 0.5f + 7f + ItemSize * 0.5f + slot * (ItemSize + 2f);

        /// <summary>ロゴの真ん中の x と、名前を書ける左右の端（右の端は、番号や印の分だけ手前）。</summary>
        public static float LogoX => LeftAt(RowY) + RankWidth + 23f;

        public static float NameLeft => LogoX + 19f;

        public static float NameRight(in Face f)
        {
            return RightAt(RowY) - 44f - (f.Crown ? 25f : 0f) - (f.Wanted ? 62f : 0f) - (f.Away ? 48f : 0f);
        }

        /// <summary>札の面と、上と真ん中の段（名前とロゴは呼ぶ側）。</summary>
        public static void Paint(ShapeBrush b, in Face f)
        {
            Color color = Tone(f.Color, f.Grey);
            float face = Height - Edge;
            b.Save();
            b.Move(Edge * 0.5f, Edge * 0.5f);
            HudSkin.EdgePlate(b, BladeWidth, face, Skin.Ink, f.Viewed ? Color.white : color, new Vector2(-Edge, -Edge), Cut, Lean);
            Skin.ClipBlade(b, BladeWidth, face, Lean, Cut);
            float top = (face - RowHeight) * 0.5f;
            b.Slant(0f, top, Width * 1.2f, RowHeight, Lean, Skin.InkLift);
            float left = -BladeWidth * 0.5f + top * Lean;
            b.Slant(left + RankWidth * 0.5f, top, RankWidth, RowHeight, Lean, Tone(HudGlyphs.Metal(f.Scored ? f.Rank : 4), f.Grey));
            b.Slant(left + RankWidth + 2.5f, top, 5f, RowHeight, Lean, color);
            b.Restore();

            float row = RowY;
            b.Save();
            b.Move(LeftAt(row) + RankWidth * 0.5f, row - 10.5f);
            b.Lean(0.2f);
            b.Text(f.Rank.ToString(), 0f, 0f, 21f, 0.5f, Skin.Ink);
            b.Restore();

            // 右から、番号・王冠・WANTED・離れている印。
            float right = RightAt(row) - 9f;
            b.Text(f.Number, right, row - 6f, 12f, 1f, color, 0.02f);
            right = RightAt(row) - 44f;
            if (f.Crown)
            {
                HudGlyphs.Crown(b, right - 11f, row, 20f, Skin.Gold);
                right -= 25f;
            }
            if (f.Wanted)
            {
                Flag(b, right - 29f, row, 56f, "WANTED", new Color(1f, 0.22f, 0.2f), Color.white);
                right -= 62f;
            }
            if (f.Away)
            {
                Flag(b, right - 22f, row, 42f, "AWAY", Skin.Paper, Skin.Ink);
            }

            // 真ん中の段: 小さな見出しと、大きな数。
            Color dim = new Color(1f, 1f, 1f, 0.55f);
            float label = RowY - RowHeight * 0.5f - 14f;
            float number = label - 17f;
            float from = LeftAt(number) + 9f;
            float span = RightAt(number) - 10f - from;
            Cell(b, f.BankLabel, f.Bank, from, span * 0.33f, label, number - 2.5f, 17f, Tone(f.BankColor, f.Grey), dim);
            Cell(b, "COIN", f.Coins, from + span * 0.33f, span * 0.22f, label, number, 12.5f, Tone(Color.white, f.Grey), dim);
            Cell(b, "K / F", f.Record, from + span * 0.55f, span * 0.2f, label, number, 12.5f, Tone(Color.white, f.Grey), dim);
            Cell(b, "COMBO", f.Combo, from + span * 0.76f, span * 0.24f, label, number, 12.5f, Tone(Color.white, f.Grey), dim);

            for (int i = 0; f.Items && i < 3; i++)
            {
                b.Slant(ItemX(i), MiniY, ItemSize, ItemSize, 0.12f, Skin.InkLift);
            }
            if (f.Viewed)
            {
                // 追っている人: 札の上の縁に、白い三角。
                float x = LeftAt(Height * 0.5f) + 24f;
                b.Triangle(new Vector2(x - 9f, Height * 0.5f + 9f), new Vector2(x + 9f, Height * 0.5f + 9f), new Vector2(x, Height * 0.5f - 1f), Color.white);
            }
        }

        private static void Cell(ShapeBrush b, string label, string value, float x, float width, float labelY, float valueY, float size, Color color, Color dim)
        {
            b.Text(label, x, labelY, 6.5f, 0f, dim, 0.08f);
            float room = width - 6f;
            float wide = ShapeBrush.Width(value, size, 0.01f);
            b.Save();
            b.Move(x, valueY);
            b.Scale(Mathf.Min(1f, room / Mathf.Max(1f, wide)), 1f);
            b.Text(value, 0f, 0f, size, 0f, color, 0.01f);
            b.Restore();
        }

        private static void Flag(ShapeBrush b, float x, float y, float width, string text, Color face, Color ink)
        {
            b.Slant(x, y, width, 16f, Skin.Lean, face);
            b.Text(text, x, y - 3.8f, 7.6f, 0.5f, ink, 0.04f);
        }

        /// <summary>
        /// 技の小さな札（真ん中が x, y）。使えるなら技の色の面に墨の字、まだなら墨の面にたまった分。number は左上のキー、charges は続けて使える回数。
        /// </summary>
        public static void Mini(ShapeBrush b, float x, float y, string key, string text, bool super, bool ready, bool inUse, float fill, float line, int charges, float stacks,
            bool icon, float grey, float time)
        {
            Color accent = Tone(super ? SkillBlade.Super : SkillBlade.Special, grey);
            bool lit = ready || inUse;
            const float w = MiniWidth - MiniHeight * Skin.Lean + 6f;
            b.Save();
            b.Move(x, y);
            Skin.Blade(b, w, MiniHeight, inUse ? Color.white : ready ? accent : Skin.InkLift, 0.24f);
            b.Save();
            Skin.ClipBlade(b, w, MiniHeight, Skin.Lean, 0.24f);
            if (!lit && fill > 0.003f)
            {
                float run = w * Mathf.Clamp01(fill);
                b.Slant((run - w) * 0.5f, 0f, run, MiniHeight, Skin.Lean, Color.Lerp(accent, Skin.Ink, 0.5f));
            }
            if (super && ready)
            {
                // 必殺技が使える: 下の縁が虹色に流れる。
                const int parts = 10;
                for (int i = 0; i < parts; i++)
                {
                    float at = -w * 0.5f - 4f + (w + 8f) * (i + 0.5f) / parts;
                    b.Slant(at, -MiniHeight * 0.5f + 2.5f, (w + 8f) / parts + 0.5f, 5f, Skin.Lean, Color.HSVToRGB(Mathf.Repeat(i / (float)parts - time / 1.2f, 1f), 0.75f, 1f));
                }
            }
            if (!lit && line >= 0f)
            {
                b.Slant((line - 0.5f) * w - (line > 0.985f ? 2f : 0f), 0f, 1.4f, MiniHeight, Skin.Lean, new Color(1f, 1f, 1f, 0.4f));
            }
            b.Restore();
            Color ink = lit ? Skin.Ink : Tone(Color.white, grey);
            b.Text(key, -w * 0.5f + MiniHeight * 0.5f * Skin.Lean + 1f, MiniHeight * 0.5f - 9f, 6.5f, 0f, lit ? ActParts.Fade(Skin.Ink, 0.7f) : new Color(1f, 1f, 1f, 0.6f));
            if (!icon)
            {
                float size = Mathf.Min(super ? 11f : 12f, (w - 13f) / Mathf.Max(0.1f, ShapeBrush.Width(text, 1f, 0.02f)));
                b.Text(text, 1f, -size * 0.5f - 3f, size, 0.5f, ink, 0.02f);
            }
            if (charges > 1)
            {
                int full = Mathf.FloorToInt(stacks + 0.0001f);
                for (int c = 0; c < charges; c++)
                {
                    b.Slant(w * 0.5f - 6f - (charges - 1 - c) * 8f + 4f, MiniHeight * 0.5f - 5f, 6f, 5f, Skin.Lean, c < full ? ink : ActParts.Fade(ink, 0.28f));
                }
            }
            b.Restore();
        }

        /// <summary>札を暗くして、真ん中に文字（RESPAWN 2.4 ／ LEFT ／ OUT）を置くための帯。</summary>
        public static void Shade(ShapeBrush b, bool gone)
        {
            b.Save();
            b.Move(Edge * 0.5f, Edge * 0.5f);
            float face = Height - Edge;
            Skin.Blade(b, BladeWidth, face, ActParts.Fade(Skin.Ink, gone ? 0.72f : 0.5f), Cut, Lean);
            Skin.ClipBlade(b, BladeWidth, face, Lean, Cut);
            b.Slant(0f, -6f, Width * 1.2f, 40f, Lean, Skin.Ink);
            b.Restore();
        }

        private static Color Tone(Color color, float grey) => Color.Lerp(color, Grey, grey);
    }
}
