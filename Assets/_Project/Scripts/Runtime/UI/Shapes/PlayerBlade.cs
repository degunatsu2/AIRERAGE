using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// プレイヤー 1 人の札（右上の表・結果・待機所）の絵（docs/15 6.84）。墨の刃の左に、順位の色（1 位 金・2 位 銀・3 位 銅・ほか 鉄）の面と
    /// 大きな順位、その右と左下の縁にその人の色。上の段はロゴと名前（とアイテムバッグ）、下の段は確定コイン（大きく）・所持コイン・
    /// 撃破した数・撃破された数。ここでは図形だけを描く（名前・ロゴ・アイテムの絵は、呼ぶ側が <see cref="LayoutOf"/> の場所に置く）。
    /// 座標は、札の左上が原点・下が正（<see cref="X"/> と <see cref="Y"/> で筆の座標に直す）。大きさは倍率 1 のとき。
    /// </summary>
    public static class PlayerBlade
    {
        public const float Width = 320f;
        public const float Height = 64f;

        /// <summary>上の段（名前）と下の段（数）の境。</summary>
        public const float DividerY = 25f;

        /// <summary>順位の面の幅と、その右の、その人の色の帯の幅。</summary>
        public const float RankWidth = 48f;
        public const float StripWidth = 6f;

        /// <summary>ロゴと、アイテムバッグの 1 枠の大きさ。</summary>
        public const float IconSize = 22f;

        /// <summary>右下の角を落とす割合（高さに対して）と、左下の縁の太さ。</summary>
        public const float Cut = 0.24f;
        public const float Edge = 6f;

        /// <summary>斜めの傾き（縦 1 に対する横）。</summary>
        public const float Lean = Skin.Lean;

        /// <summary>刃の幅（傾きの分を除いた、横の長さ）。</summary>
        public const float BladeWidth = Width - Height * Lean;

        private const int BagSlots = 3;
        private const float SlotGap = 2f;
        private static readonly float[] CellWeights = { 0.405f, 0.255f, 0.17f, 0.17f };
        private static readonly Color Grey = new Color(0.46f, 0.47f, 0.5f);
        private static readonly Vector2[] Corners = new Vector2[8];

        /// <summary>札の中の配置（札の左上が原点）。</summary>
        public struct Layout
        {
            public Rect Rank;
            public Rect Logo;
            public Rect Name;
            public Rect[] Slots;

            /// <summary>下の段の 4 つの欄（確定コイン・所持コイン・撃破した数・撃破された数）。</summary>
            public Rect[] Cells;

            /// <summary>下の段の全体（重ねる文字を置く）。</summary>
            public Rect BottomRow;
        }

        /// <summary>札に出す値。</summary>
        public struct Face
        {
            public int Rank;

            /// <summary>確定コインが 1 枚以上あるか（なければ、順位の面は鉄の色）。</summary>
            public bool Scored;
            public Color Color;
            public Color BankColor;

            /// <summary>灰色に沈める割合（撃破されている間）。</summary>
            public float Grey;
            public string Bank;
            public string Coins;
            public string Kills;
            public string Falls;

            /// <summary>大きな欄が、ミッションのポイント（星の印）か。</summary>
            public bool Points;
            public bool Bag;
            public bool Crown;
        }

        /// <summary>札の x を、札の真ん中を原点にした筆の座標にする（y は上下を反対に）。</summary>
        public static float X(float x) => x - Width * 0.5f;
        public static float Y(float y) => Height * 0.5f - y;

        /// <summary>高さ y での左の辺の x（上ほど右）。</summary>
        public static float LeftAt(float y) => Lean * (Height - y);

        /// <summary>高さ y での右の辺の x（下ほど左。右下は、角を落とした斜めの辺）。</summary>
        public static float RightAt(float y)
        {
            float from = Height * (1f - Cut);
            float edge = Width - Lean * y;
            if (y <= from)
            {
                return edge;
            }
            return Mathf.Lerp(Width - Lean * from, Width - Lean * Height - Height * Cut * 0.9f, (y - from) / (Height - from));
        }

        /// <summary>札の中の配置。bag はアイテムバッグを出すか。</summary>
        public static Layout LayoutOf(bool bag)
        {
            var layout = new Layout();
            float side = RankWidth + StripWidth;
            layout.Rank = new Rect(LeftAt(Height * 0.5f), 0f, RankWidth, Height);
            float top = (DividerY - IconSize) * 0.5f;
            layout.Logo = new Rect(LeftAt(top) + side + 5f, top, IconSize, IconSize);
            float right = RightAt(top + IconSize) - 7f;
            layout.Slots = new Rect[bag ? BagSlots : 0];
            if (bag)
            {
                float left = right - (BagSlots * IconSize + (BagSlots - 1) * SlotGap);
                for (int i = 0; i < BagSlots; i++)
                {
                    layout.Slots[i] = new Rect(left + i * (IconSize + SlotGap), top, IconSize, IconSize);
                }
                right = left - 14f;
            }
            float nameX = layout.Logo.xMax + 5f;
            layout.Name = new Rect(nameX, top, right - nameX, IconSize);

            float rowHeight = Height - DividerY;
            float from = LeftAt(DividerY + 7f) + side + 6f;
            float to = RightAt(DividerY + rowHeight * 0.5f + 8f) - 5f;
            layout.BottomRow = new Rect(from, DividerY, to - from, rowHeight);
            layout.Cells = new Rect[CellWeights.Length];
            float x = from;
            for (int i = 0; i < CellWeights.Length; i++)
            {
                float width = (to - from) * CellWeights[i];
                layout.Cells[i] = new Rect(x, DividerY, width - 5f, rowHeight);
                x += width;
            }
            return layout;
        }

        private static readonly Layout Plain = LayoutOf(false);
        private static readonly Layout WithBag = LayoutOf(true);

        /// <summary>配置（LayoutOf の結果の使い回し）。</summary>
        public static Layout Of(bool bag) => bag ? WithBag : Plain;

        private static Color Tone(Color color, float grey) => Color.Lerp(color, Grey, grey);

        /// <summary>札の面（墨の刃・左下の縁・上の段の明るい面・順位の面と帯）。原点は札の真ん中。</summary>
        public static void PaintPlate(ShapeBrush b, in Face f)
        {
            Color color = Tone(f.Color, f.Grey);
            HudSkin.EdgePlate(b, BladeWidth, Height, Skin.Ink, color, new Vector2(-Edge, -Edge), Cut);
            b.Save();
            Skin.ClipBlade(b, BladeWidth, Height, Lean, Cut);
            b.Slant(0f, Y(DividerY * 0.5f), Width, DividerY, Lean, Skin.InkLift);
            float left = -BladeWidth * 0.5f;
            Color metal = Tone(HudGlyphs.Metal(f.Scored ? f.Rank : 4), f.Grey);
            b.Slant(left + RankWidth * 0.5f, 0f, RankWidth, Height, Lean, metal);
            b.Slant(left + RankWidth + StripWidth * 0.5f, 0f, StripWidth, Height, Lean, color);
            if (f.Bag)
            {
                // アイテムバッグの後ろは、墨の面に戻して区切る。
                float from = WithBag.Slots[0].xMin - 7f;
                b.Slant(X(from) + 60f, Y(DividerY * 0.5f), 120f, DividerY, Lean, Skin.Ink);
            }
            b.Restore();
        }

        /// <summary>札の中身（順位・数・王冠・アイテムの枠）。原点は札の真ん中。</summary>
        public static void PaintContent(ShapeBrush b, in Face f)
        {
            Layout layout = Of(f.Bag);
            b.Save();
            b.Move(-BladeWidth * 0.5f + RankWidth * 0.5f + 1f, -16.5f);
            b.Lean(0.2f);
            string rank = f.Rank < 10 ? Digits[Mathf.Max(0, f.Rank)] : f.Rank.ToString();
            b.Text(rank, 0f, 0f, 33f, 0.5f, Color.Lerp(Skin.Ink, Skin.InkLift, f.Grey));
            b.Restore();
            for (int i = 0; i < layout.Slots.Length; i++)
            {
                Rect slot = layout.Slots[i];
                b.Slant(X(slot.center.x), Y(slot.center.y), slot.width, slot.height, 0.12f, Skin.InkLift);
            }
            float mid = Y(layout.BottomRow.center.y) + 0.5f;
            Color pale = Tone(Color.white, f.Grey);
            Color gold = Tone(f.BankColor, f.Grey);
            Rect bank = layout.Cells[0];
            if (f.Points)
            {
                HudGlyphs.Star(b, X(bank.xMin + 7.5f), mid, 17f, gold);
            }
            else
            {
                HudGlyphs.Bank(b, X(bank.xMin + 7.5f), mid, 15f, gold);
            }
            Value(b, f.Bank, bank, 19f, mid, 18.5f, gold);
            Rect coins = layout.Cells[1];
            HudGlyphs.Coin(b, X(coins.xMin + 6.5f), mid, 13f);
            Value(b, f.Coins, coins, 16f, mid, 13f, pale);
            Rect kills = layout.Cells[2];
            HudGlyphs.Burst(b, X(kills.xMin + 7f), mid, 16f);
            Value(b, f.Kills, kills, 16.5f, mid, 13f, pale);
            Rect falls = layout.Cells[3];
            HudGlyphs.Fallen(b, X(falls.xMin + 7f), mid, 16f, Tone(new Color(1f, 0.56f, 0.54f), f.Grey));
            Value(b, f.Falls, falls, 16.5f, mid, 13f, pale);
            if (f.Crown)
            {
                float at = X(LeftAt(Height * 0.5f)) - Edge - 17f;
                HudGlyphs.Crown(b, at + 1.5f, -1.5f, 31f, Skin.Ink);
                HudGlyphs.Crown(b, at, 0f, 28f, Skin.Gold);
            }
        }

        private static readonly string[] Digits = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };

        // 欄 cell の数（印の右。入らなければ、横に縮める）。
        private static void Value(ShapeBrush b, string text, Rect cell, float inset, float mid, float size, Color color)
        {
            float room = cell.width - inset;
            float width = ShapeBrush.Width(text, size, 0.01f);
            float fit = Mathf.Min(1f, room / width);
            float whole = Mathf.Min(1f, fit / 0.76f);
            b.Save();
            b.Move(X(cell.xMin + inset), mid);
            b.Scale(Mathf.Max(fit, 0.76f * whole), whole);
            b.Text(text, 0f, -size * 0.5f, size, 0f, color, 0.01f);
            b.Restore();
        }

        // ---------------------------------------------------------------- 重ねる演出（毎フレーム描く）

        /// <summary>札の全体に、色 color を重ねる（白く光る・赤くなる）。</summary>
        public static void Veil(ShapeBrush b, Color color)
        {
            Skin.Blade(b, BladeWidth, Height, color, Cut);
        }

        /// <summary>札のまわりに広がって消える枠。progress は 0〜1。</summary>
        public static void Ripple(ShapeBrush b, Color color, float progress)
        {
            if (progress >= 1f)
            {
                return;
            }
            float spread = 5f + 32f * UiEase.OutCubic(progress);
            float half = Height * 0.5f + spread;
            float side = BladeWidth * 0.5f + spread * Mathf.Sqrt(1f + Lean * Lean);
            Corners[0] = new Vector2(-side - Lean * half, -half);
            Corners[1] = new Vector2(side - Lean * half, -half);
            Corners[2] = new Vector2(side + Lean * half, half);
            Corners[3] = new Vector2(-side + Lean * half, half);
            b.Polyline(Corners, 4, true, Mathf.Lerp(5f, 1f, progress), ActParts.Fade(color, (1f - progress) * 0.95f));
        }

        /// <summary>ひび割れ（撃破された瞬間）: 当たった点から縁まで走る、白い稲妻形の割れ目。amount は濃さと伸び（0〜1）。</summary>
        public static void Crack(ShapeBrush b, float amount)
        {
            if (amount <= 0f)
            {
                return;
            }
            b.Save();
            Skin.ClipBlade(b, BladeWidth, Height, Lean, Cut);
            var from = new Vector2(28f, 4f);
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 40f + 22f * ActParts.Noise(5, i);
                Vector2 along = ShapeBrush.Direction(angle);
                var across = new Vector2(-along.y, along.x);
                Vector2 last = from;
                float reach = (70f + 150f * Mathf.Abs(along.x)) * amount;
                for (int k = 1; k <= 4; k++)
                {
                    Vector2 next = from + along * (reach * k / 4f) + across * ((ActParts.Noise(9 + i, k) - 0.5f) * 20f);
                    b.Line(last, next, Mathf.Lerp(3.4f, 0.9f, k / 4f), new Color(1f, 1f, 1f, 0.92f * amount));
                    last = next;
                }
            }
            b.Restore();
        }

        /// <summary>下の段に重ねる文字（「RESPAWN 2.4」「JACKPOT!」など）。</summary>
        public static void RowText(ShapeBrush b, string text, Color back, Color color, float alpha)
        {
            Layout layout = Plain;
            float y = Y(layout.BottomRow.center.y) - 0.5f;
            b.Save();
            Skin.ClipBlade(b, BladeWidth, Height, Lean, Cut);
            float left = -BladeWidth * 0.5f + RankWidth + StripWidth;
            b.Slant((left + BladeWidth * 0.5f) * 0.5f, y, BladeWidth * 0.5f - left, Height - DividerY, Lean, ActParts.Fade(back, alpha));
            b.Restore();
            b.Text(text, X(layout.BottomRow.center.x), y - 8f, 16f, 0.5f, ActParts.Fade(color, alpha), 0.06f);
        }

        /// <summary>「+増えた数」の札（上の段の右の端から左へ開き、右へ閉じる）。age は 0〜1、open と close は開く間と閉じる間の割合。</summary>
        public static void Gain(ShapeBrush b, string text, bool bag, float age, float open, float close)
        {
            Rect row = Of(bag).Name;
            float k = UiEase.Expo(UiEase.Span(age, 0f, open)) * (1f - UiEase.InCubic(UiEase.Span(age, 1f - close, close)));
            float full = Mathf.Min(row.width, ShapeBrush.Width(text, 13f, 0.02f) + 26f);
            float width = full * k;
            if (width < 2f)
            {
                return;
            }
            var green = new Color(0.42f, 0.98f, 0.5f);
            float y = Y(DividerY * 0.5f);
            b.Slant(X(row.xMax - width * 0.5f), y, width, DividerY - 3f, Lean, Color.Lerp(green, Color.white, Mathf.Exp(-26f * age)));
            if (width > full * 0.9f)
            {
                b.Text(text, X(row.xMax - width * 0.5f), y - 6.5f, 13f, 0.5f, Skin.Ink, 0.02f);
            }
        }

        /// <summary>順位を上げた印: 札の左に、上向きの山形が count 個、浮かび上がって消える。p は 0〜1。</summary>
        public static void Overtake(ShapeBrush b, Color color, int count, float p, bool crown)
        {
            const float size = 24f;
            float appear = Mathf.Clamp01(p / 0.15f);
            float leave = Mathf.Clamp01((p - 0.7f) / 0.3f);
            float rise = -(1f - UiEase.OutCubic(appear)) * 20f + UiEase.InCubic(leave) * 16f;
            float x = X(LeftAt(Height * 0.5f)) - Edge - 16f - (crown ? 32f : 0f);
            for (int i = 0; i < count; i++)
            {
                float y = ((count - 1) * 0.5f - i) * 14f + rise;
                Color c = Color.Lerp(color, Skin.Ink, 0.16f * (count - 1 - i));
                HudGlyphs.ChevronUp(b, x + 1.5f, y - 1.5f, size, ActParts.Fade(Skin.Ink, appear * (1f - leave)));
                HudGlyphs.ChevronUp(b, x, y, size, ActParts.Fade(i == 0 ? Color.Lerp(c, Color.white, 0.25f) : c, appear * (1f - leave)));
            }
        }

        /// <summary>
        /// 「WANTED!」の判: 大きな判が落ちてきて（fall 0〜1）当たり、しぶきが飛ぶ（landed 0〜1 は当たってからの進み）。strength は濃さ（消えるときは
        /// ふくらみながら薄くなる）、flash は当たった瞬間の白さの強さ。
        /// </summary>
        public static void Stamp(ShapeBrush b, float fall, float landed, float strength, float flash)
        {
            float press = fall >= 1f ? Mathf.Exp(-12f * landed) : 0f;
            float scale = Mathf.Lerp(3.2f, 1f, fall * fall * fall) * (1f - 0.1f * press) * (1f + 0.15f * (1f - strength));
            Color ink = Color.Lerp(new Color(1f, 0.17f, 0.12f), Color.white, press * flash);
            ink.a = strength * Mathf.Lerp(0.35f, 1f, fall);
            const float w = 206f;
            const float h = 42f;
            b.Save();
            b.Move(26f, 0f);
            b.Rotate(11f);
            b.Scale(scale);
            if (fall >= 1f && landed < 0.6f)
            {
                float t = landed / 0.6f;
                for (int i = 0; i < 16; i++)
                {
                    Vector2 along = ShapeBrush.Direction((i + 0.35f * ActParts.Noise(3, i)) * 22.5f);
                    float border = Mathf.Min(w * 0.5f / Mathf.Max(0.01f, Mathf.Abs(along.x)), h * 0.5f / Mathf.Max(0.01f, Mathf.Abs(along.y)));
                    float reach = 10f + 22f * ActParts.Noise(4, i);
                    Vector2 at = along * (border + 3f + reach * UiEase.OutCubic(t));
                    b.Line(at, at + along * (reach * (1f - t) + 1f), Mathf.Lerp(4f, 0.8f, t), ink);
                }
            }
            b.Rect(0f, 0f, w, h, ActParts.Fade(Skin.Ink, ink.a * 0.86f));
            Frame(b, w, h, 4f, ink);
            Frame(b, w - 13f, h - 13f, 1.6f, ink);
            b.Text("WANTED!", 0f, -10.5f, 21f, 0.5f, ink, 0.04f);
            b.Restore();
        }

        private static void Frame(ShapeBrush b, float w, float h, float width, Color color)
        {
            Corners[0] = new Vector2(-w * 0.5f, -h * 0.5f);
            Corners[1] = new Vector2(w * 0.5f, -h * 0.5f);
            Corners[2] = new Vector2(w * 0.5f, h * 0.5f);
            Corners[3] = new Vector2(-w * 0.5f, h * 0.5f);
            b.Polyline(Corners, 4, true, width, color);
        }

        /// <summary>
        /// ロゴの所の手配書: 傾いて浮いた紙が落ちてきて押され（fall 0〜1）、朱色の輪が広がる（ring 0〜1）。dissolve が 0 より大きければ、光の粒に
        /// なって散る（0〜1）。
        /// </summary>
        public static void Poster(ShapeBrush b, bool bag, float fall, float ring, float dissolve)
        {
            Rect slot = Of(bag).Logo;
            var at = new Vector2(X(slot.center.x), Y(slot.center.y));
            const float width = 29f;
            const float height = 27f;
            if (dissolve > 0f)
            {
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dissolve * 1.6f));
                if (fade > 0f)
                {
                    b.Save();
                    b.Move(at);
                    b.Rotate(6f);
                    b.Scale(1f + 0.25f * dissolve);
                    HudGlyphs.Poster(b, 0f, 0f, width, height, fade);
                    b.Restore();
                }
                for (int i = 0; i < 22; i++)
                {
                    float n0 = ActParts.Noise(21, i);
                    float n1 = ActParts.Noise(22, i);
                    float n2 = ActParts.Noise(23, i);
                    Vector2 start = at + new Vector2((n0 - 0.5f) * width, (n1 - 0.5f) * height);
                    Vector2 p = start + new Vector2((n0 - 0.5f) * 90f, 40f + 90f * n2) * dissolve + new Vector2(0f, 30f * dissolve * dissolve);
                    b.Diamond(p, Mathf.Lerp(3.4f, 0.8f, dissolve) * (0.7f + 0.6f * n2), new Color(1f, 0.95f, 0.7f, (1f - dissolve) * (0.6f + 0.4f * Mathf.Sin(dissolve * 30f + i))));
                }
                return;
            }
            if (fall >= 1f && ring < 1f)
            {
                b.Ring(at, Mathf.Lerp(width * 0.5f, width * 1.4f, UiEase.OutCubic(ring)), Mathf.Lerp(4f, 1f, ring), 20, 0f, new Color(0.95f, 0.17f, 0.1f, 0.8f * (1f - ring)));
            }
            b.Save();
            b.Move(at);
            b.Rotate(Mathf.Lerp(24f, 6f, fall * fall));
            b.Scale(Mathf.Lerp(2.4f, 1f, fall * fall));
            HudGlyphs.Poster(b, 0f, 0f, width, height, Mathf.Lerp(0.15f, 1f, fall));
            b.Restore();
        }

        /// <summary>100 枚のコインを取った札: 虹色の斜めの帯が流れ、左下の縁も虹色になる。time は秒、strength は濃さ。</summary>
        public static void Rainbow(ShapeBrush b, float time, float strength)
        {
            const int bands = 14;
            float step = (BladeWidth + 40f) / bands;
            float slide = Mathf.Repeat(time * 90f, step);
            b.Save();
            Skin.ClipBlade(b, BladeWidth, Height, Lean, Cut);
            for (int i = -1; i < bands + 1; i++)
            {
                float x = -BladeWidth * 0.5f - 20f + step * (i + 0.5f) + slide;
                b.Slant(x, 0f, step + 0.6f, Height, Lean, Hue(x, time, 0.62f, 0.42f * strength));
            }
            b.Restore();
            const int edge = 24;
            float part = BladeWidth / edge;
            for (int i = 0; i < edge; i++)
            {
                float x = -BladeWidth * 0.5f + part * (i + 0.5f) - Lean * (Height * 0.5f + Edge * 0.5f) - Edge;
                if (x < BladeWidth * 0.5f - 40f)
                {
                    b.Slant(x, -Height * 0.5f - Edge * 0.5f, part + 0.6f, Edge, Lean, Hue(x, time, 0.7f, strength));
                }
            }
            b.Slant(-BladeWidth * 0.5f - Edge * 0.5f, -Edge * 0.5f, Edge, Height, Lean, Hue(-160f, time, 0.7f, strength));
        }

        private static Color Hue(float x, float time, float saturation, float alpha)
        {
            Color color = Color.HSVToRGB(Mathf.Repeat(x / Width - time * 0.8f, 1f), saturation, 1f);
            color.a = alpha;
            return color;
        }
    }
}
