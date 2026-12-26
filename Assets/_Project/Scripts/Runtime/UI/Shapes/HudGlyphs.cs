using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 試合の表示に使う印を、平らな図形で描く（docs/15 6.84）: 拠点・コイン・撃破・倒れた人・王冠・星・山形・矢印・人・フルーツ・手配書など。
    /// 図形なので、どの大きさでもぼやけない。どれも真ん中 (x, y) に、一辺 size の四角に収まる大きさで描く。色は渡した色か、決まった色。
    /// 中の座標は、真ん中が原点・上が正・一辺が 1。
    /// </summary>
    public static class HudGlyphs
    {
        private static readonly Color GoldDark = new Color(0.82f, 0.53f, 0.08f);
        private static readonly Vector2[] Points = new Vector2[24];

        private static void Open(ShapeBrush b, float x, float y, float size)
        {
            b.Save();
            b.Move(x, y);
            b.Scale(size);
        }

        // 印の一部の四角（outer の i ビット目が、角 i から次への辺を外側の縁とみなすか。隣の部品との境目を縁にすると、筋が見える）。
        private static void Part(ShapeBrush b, Color color, int outer, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3)
        {
            Points[0] = p0;
            Points[1] = p1;
            Points[2] = p2;
            Points[3] = p3;
            b.Fill(Points, 4, color, outer);
        }

        private static void Part(ShapeBrush b, Color color, int outer, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Points[0] = p0;
            Points[1] = p1;
            Points[2] = p2;
            b.Fill(Points, 3, color, outer);
        }

        /// <summary>拠点（銀行の建物）: 三角の屋根、柱 4 本、土台。</summary>
        public static void Bank(ShapeBrush b, float x, float y, float size, Color color)
        {
            Open(b, x, y, size);
            b.Triangle(new Vector2(0f, 0.46f), new Vector2(-0.48f, 0.17f), new Vector2(0.48f, 0.17f), color);
            b.Rect(0f, 0.125f, 0.84f, 0.09f, color);
            for (int i = 0; i < 4; i++)
            {
                b.Rect(-0.3f + i * 0.2f, -0.12f, 0.11f, 0.4f, color);
            }
            b.Rect(0f, -0.34f, 0.84f, 0.07f, color);
            b.Rect(0f, -0.42f, 0.98f, 0.08f, color);
            b.Restore();
        }

        /// <summary>コイン 1 枚: 金色の円と、濃い縁と、真ん中の縦の線。</summary>
        public static void Coin(ShapeBrush b, float x, float y, float size)
        {
            Open(b, x, y, size);
            b.Regular(Vector2.zero, 0.5f, 20, 0f, GoldDark);
            b.Regular(Vector2.zero, 0.38f, 20, 0f, Skin.Gold);
            b.Rect(0f, 0f, 0.11f, 0.4f, GoldDark);
            b.Restore();
        }

        /// <summary>撃破ドロップのかたまり: コイン 3 枚の山。</summary>
        public static void CoinPile(ShapeBrush b, float x, float y, float size)
        {
            Coin(b, x - size * 0.22f, y - size * 0.17f, size * 0.56f);
            Coin(b, x + size * 0.22f, y - size * 0.17f, size * 0.56f);
            Coin(b, x, y + size * 0.17f, size * 0.6f);
        }

        /// <summary>100 枚のコイン: 虹色の輪と、金色の菱形。turn は輪の色の回り（0〜1）。</summary>
        public static void RainbowCoin(ShapeBrush b, float x, float y, float size, float turn)
        {
            Open(b, x, y, size);
            const int parts = 12;
            for (int i = 0; i < parts; i++)
            {
                b.Arc(Vector2.zero, 0.41f, 0.18f, i * 360f / parts, 360f / parts + 1f, 2, Color.HSVToRGB(Mathf.Repeat(turn + i / (float)parts, 1f), 0.62f, 1f));
            }
            b.Regular(Vector2.zero, 0.3f, 16, 0f, Skin.Ink);
            b.Diamond(Vector2.zero, 0.24f, Skin.Gold);
            b.Restore();
        }

        /// <summary>撃破: 朱色のとげと、中の橙と黄。</summary>
        public static void Burst(ShapeBrush b, float x, float y, float size)
        {
            Open(b, x, y, size);
            Spikes(b, 0.5f, 0.29f, 9, 4f, new Color(1f, 0.27f, 0.16f));
            Spikes(b, 0.32f, 0.2f, 9, 4f, new Color(1f, 0.62f, 0.18f));
            b.Regular(Vector2.zero, 0.13f, 8, 0f, new Color(1f, 0.93f, 0.55f));
            b.Restore();
        }

        // とげの並んだ星形（outer と inner は半径、count はとげの数）。
        private static void Spikes(ShapeBrush b, float outer, float inner, int count, float degrees, Color color)
        {
            Vector2 last = ShapeBrush.Direction(degrees - 180f / count) * inner;
            for (int i = 0; i < count; i++)
            {
                float at = degrees + i * 360f / count;
                Vector2 tip = ShapeBrush.Direction(at) * (i % 2 == 0 ? outer : Mathf.Lerp(inner, outer, 0.72f));
                Vector2 next = ShapeBrush.Direction(at + 180f / count) * inner;
                Part(b, color, 0b0110, Vector2.zero, last, tip, next);
                last = next;
            }
        }

        /// <summary>撃破された人: 逆さまに飛ばされた人（下に頭と広げた腕、上へ開いた脚。小さくても × の形に見える）。</summary>
        public static void Fallen(ShapeBrush b, float x, float y, float size, Color color)
        {
            Open(b, x, y, size);
            b.Regular(new Vector2(0f, -0.34f), 0.15f, 12, 0f, color);
            b.Rect(0f, 0.02f, 0.24f, 0.3f, color);
            b.Line(new Vector2(-0.02f, 0.06f), new Vector2(-0.4f, 0.44f), 0.19f, color);
            b.Line(new Vector2(0.02f, 0.06f), new Vector2(0.4f, 0.44f), 0.19f, color);
            b.Line(new Vector2(-0.05f, -0.02f), new Vector2(-0.45f, -0.3f), 0.16f, color);
            b.Line(new Vector2(0.05f, -0.02f), new Vector2(0.45f, -0.3f), 0.16f, color);
            b.Restore();
        }

        /// <summary>星（ミッションのポイント）。</summary>
        public static void Star(ShapeBrush b, float x, float y, float size, Color color)
        {
            Open(b, x, y - size * 0.03f, size);
            Vector2 last = ShapeBrush.Direction(54f) * 0.21f;
            for (int i = 0; i < 5; i++)
            {
                Vector2 tip = ShapeBrush.Direction(90f + i * 72f) * 0.52f;
                Vector2 next = ShapeBrush.Direction(126f + i * 72f) * 0.21f;
                Part(b, color, 0b0110, Vector2.zero, last, tip, next);
                last = next;
            }
            b.Restore();
        }

        /// <summary>王冠: 3 つの山と、下の帯。</summary>
        public static void Crown(ShapeBrush b, float x, float y, float size, Color color)
        {
            Open(b, x, y, size);
            b.Quad(new Vector2(-0.48f, 0.3f), new Vector2(-0.38f, -0.2f), new Vector2(0f, -0.2f), new Vector2(-0.2f, 0.05f), color);
            b.Quad(new Vector2(0.48f, 0.3f), new Vector2(0.2f, 0.05f), new Vector2(0f, -0.2f), new Vector2(0.38f, -0.2f), color);
            b.Triangle(new Vector2(0f, 0.44f), new Vector2(-0.25f, -0.2f), new Vector2(0.25f, -0.2f), color);
            b.Rect(0f, -0.32f, 0.76f, 0.12f, color);
            b.Restore();
        }

        /// <summary>上向きの山形（順位が上がった印）。</summary>
        public static void ChevronUp(ShapeBrush b, float x, float y, float size, Color color)
        {
            Open(b, x, y, size);
            Part(b, color, 0b0111, new Vector2(0f, 0.32f), new Vector2(-0.48f, -0.1f), new Vector2(-0.48f, -0.36f), new Vector2(0f, 0.06f));
            Part(b, color, 0b1110, new Vector2(0f, 0.32f), new Vector2(0f, 0.06f), new Vector2(0.48f, -0.36f), new Vector2(0.48f, -0.1f));
            b.Restore();
        }

        /// <summary>右向きの矢印。</summary>
        public static void Arrow(ShapeBrush b, float x, float y, float size, Color color)
        {
            Open(b, x, y, size);
            b.Rect(-0.17f, 0f, 0.5f, 0.17f, color);
            b.Triangle(new Vector2(0.46f, 0f), new Vector2(0.02f, 0.34f), new Vector2(0.02f, -0.34f), color);
            b.Restore();
        }

        /// <summary>人（頭と肩）。</summary>
        public static void Person(ShapeBrush b, float x, float y, float size, Color color)
        {
            Open(b, x, y, size);
            b.Regular(new Vector2(0f, 0.2f), 0.21f, 16, 0f, color);
            Points[0] = new Vector2(-0.4f, -0.44f);
            Points[1] = new Vector2(0.4f, -0.44f);
            Points[2] = new Vector2(0.38f, -0.2f);
            Points[3] = new Vector2(0.22f, -0.07f);
            Points[4] = new Vector2(-0.22f, -0.07f);
            Points[5] = new Vector2(-0.38f, -0.2f);
            b.Fill(Points, 6, color, -1);
            b.Restore();
        }

        /// <summary>ホットエリアのフルーツ: 橙の実、つや、へたと葉。</summary>
        public static void Fruit(ShapeBrush b, float x, float y, float size)
        {
            Open(b, x, y, size);
            b.Rect(0.01f, 0.28f, 0.07f, 0.2f, new Color(0.42f, 0.26f, 0.12f));
            b.Quad(new Vector2(0.03f, 0.27f), new Vector2(0.18f, 0.24f), new Vector2(0.36f, 0.42f), new Vector2(0.14f, 0.44f), new Color(0.35f, 0.85f, 0.3f));
            b.Regular(new Vector2(0f, -0.11f), 0.38f, 18, 0f, new Color(0.86f, 0.32f, 0.08f));
            b.Regular(new Vector2(-0.02f, -0.08f), 0.32f, 18, 0f, new Color(1f, 0.52f, 0.12f));
            b.Regular(new Vector2(-0.13f, 0.03f), 0.08f, 10, 0f, new Color(1f, 0.92f, 0.75f));
            b.Restore();
        }

        /// <summary>手配書（WANTED）: 古い紙、朱色の帯と「WANTED」の文字、人の影。幅 width・高さ height。</summary>
        public static void Poster(ShapeBrush b, float x, float y, float width, float height, float alpha = 1f)
        {
            float before = b.Alpha;
            b.Alpha = before * alpha;
            b.Rect(x, y, width, height, new Color(0.62f, 0.42f, 0.2f));
            b.Rect(x, y, width - height * 0.08f, height * 0.92f, new Color(0.96f, 0.88f, 0.68f));
            b.Rect(x, y + height * 0.29f, width - height * 0.08f, height * 0.34f, new Color(0.8f, 0.12f, 0.08f));
            float size = Mathf.Min(height * 0.19f, width * 0.86f / ShapeBrush.Width("WANTED", 1f, 0f));
            b.Text("WANTED", x, y + height * 0.29f - size * 0.5f, size, 0.5f, Skin.Paper, 0f);
            Person(b, x, y - height * 0.2f, height * 0.5f, new Color(0.34f, 0.2f, 0.11f));
            b.Alpha = before;
        }

        /// <summary>退出: 開いた扉と、右へ出ていく矢印。</summary>
        public static void Exit(ShapeBrush b, float x, float y, float size, Color color)
        {
            Open(b, x, y, size);
            Points[0] = new Vector2(0.02f, 0.18f);
            Points[1] = new Vector2(0.02f, 0.42f);
            Points[2] = new Vector2(-0.42f, 0.42f);
            Points[3] = new Vector2(-0.42f, -0.42f);
            Points[4] = new Vector2(0.02f, -0.42f);
            Points[5] = new Vector2(0.02f, -0.18f);
            b.Polyline(Points, 6, false, 0.07f, color);
            b.Quad(new Vector2(-0.42f, 0.42f), new Vector2(-0.42f, -0.42f), new Vector2(-0.18f, -0.5f), new Vector2(-0.18f, 0.32f), color);
            b.Rect(0.11f, 0f, 0.34f, 0.12f, color);
            b.Triangle(new Vector2(0.5f, 0f), new Vector2(0.22f, 0.22f), new Vector2(0.22f, -0.22f), color);
            b.Restore();
        }

        /// <summary>緑の「済」の印（投票）。</summary>
        public static void Check(ShapeBrush b, float x, float y, float size, Color color)
        {
            Open(b, x, y, size);
            Points[0] = new Vector2(-0.4f, 0.02f);
            Points[1] = new Vector2(-0.12f, -0.28f);
            Points[2] = new Vector2(0.42f, 0.32f);
            b.Polyline(Points, 3, false, 0.18f, color);
            b.Restore();
        }

        /// <summary>矢じり（画面の外の向き。degrees の向きへとがる。0 が右、90 が上）。</summary>
        public static void Pointer(ShapeBrush b, Vector2 at, float size, float degrees, Color color)
        {
            b.Save();
            b.Move(at);
            b.Rotate(degrees);
            b.Scale(size);
            Part(b, color, 0b011, new Vector2(0.55f, 0f), new Vector2(-0.35f, 0.5f), new Vector2(-0.12f, 0f));
            Part(b, color, 0b110, new Vector2(0.55f, 0f), new Vector2(-0.12f, 0f), new Vector2(-0.35f, -0.5f));
            b.Restore();
        }

        /// <summary>金属の色の面（1 位 金・2 位 銀・3 位 銅・ほか 鉄）。</summary>
        public static Color Metal(int place)
        {
            switch (place)
            {
                case 1:
                    return new Color(1f, 0.83f, 0.3f);
                case 2:
                    return new Color(0.85f, 0.89f, 0.93f);
                case 3:
                    return new Color(0.87f, 0.58f, 0.34f);
                default:
                    return new Color(0.5f, 0.56f, 0.64f);
            }
        }
    }
}
