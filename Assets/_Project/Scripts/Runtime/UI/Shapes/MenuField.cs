using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// メニューの左の面（docs/15 6.84）: 紙の地に、選んでいる項目の名前を紙と同じ色みの大きな文字で敷き、右の縁に画面の色の太い帯・墨の帯・外へ散る菱形を置く。
    /// 帯は結果の画面・画面の切り替えと同じ重ね方で、切り替えから画面へ形がつながる。画面いっぱいに使うとき（Full）は、帯の外も画面の色で塗り、
    /// 端に沿って大きな文字を立てる。
    /// </summary>
    public static class MenuField
    {
        private const float Lean = Skin.Lean;

        /// <summary>画面の色の帯の幅と、墨の帯の幅。</summary>
        public const float BandWidth = 92f;
        public const float InkWidth = 16f;

        /// <summary>描く物の指定。</summary>
        public struct Look
        {
            /// <summary>面の四角（右の縁は、高さの真ん中の x）。</summary>
            public Rect Area;
            /// <summary>画面の色。</summary>
            public Color Accent;
            /// <summary>前の画面の色と、塗り替えの進み（0〜1。1 なら塗り替わっている）、上から下へ塗るか。</summary>
            public Color Before;
            public float Wipe;
            public bool Downward;
            /// <summary>敷く文字（英字）と、その文字が入ってくる進み（0〜1）。</summary>
            public string Word;
            public float Enter;
            /// <summary>時刻（文字がゆっくり流れる）。</summary>
            public float Time;
            /// <summary>縁の外側も画面の色で塗るか（画面いっぱいの紙）。</summary>
            public bool Full;
        }

        /// <summary>塗り替えのない、いつもの形。</summary>
        public static void Paint(ShapeBrush b, Rect area, Color accent, string word, float t)
        {
            Paint(b, new Look { Area = area, Accent = accent, Before = accent, Wipe = 1f, Word = word, Enter = 1f, Time = t });
        }

        public static void Paint(ShapeBrush b, Look look)
        {
            Rect area = look.Area;
            float mid = area.center.y;
            float edge = area.xMax;
            b.Save();
            b.ClipHalf(new Vector2(Under(edge, look.Full), mid), new Vector2(-1f, Lean));
            b.Rect(area.center.x + 200f, mid, area.width + 800f, area.height + 4f, Skin.Paper);
            Words(b, area, look);
            b.Restore();

            // 縁: 前の色の上を、今の色が上（下）から塗り替える。
            if (look.Wipe < 1f)
            {
                Edge(b, area, look.Before, look);
                b.Save();
                float y = Mathf.Lerp(area.yMax + 60f, area.yMin - 60f, look.Wipe);
                if (!look.Downward)
                {
                    y = area.yMin + area.yMax - y;
                }
                b.ClipHalf(new Vector2(edge, y), look.Downward ? Vector2.up : Vector2.down);
                Edge(b, area, look.Accent, look);
                b.Restore();
            }
            else
            {
                Edge(b, area, look.Accent, look);
            }
        }

        // 紙が終わる所: 上に重ねる帯の真ん中の下。帯と同じ縁で切ると、縁を溶かす幅の分だけ紙が透けて、墨の縁に白い線が出る
        // （ユーザーの指摘、2026-12-31）。
        private static float Under(float edge, bool full) => full ? edge - InkWidth * 0.5f : edge - InkWidth - BandWidth * 0.5f;

        // 敷く文字（2 行を反対向きに流す）。
        private static void Words(ShapeBrush b, Rect area, Look look)
        {
            if (string.IsNullOrEmpty(look.Word))
            {
                return;
            }
            float size = area.height * 0.33f;
            float run = ShapeBrush.Width(look.Word, size, 0.04f) + size * 0.7f;
            if (run <= size)
            {
                return;
            }
            float slide = (1f - look.Enter) * 220f;
            b.Lean(0.2f);
            for (int row = 0; row < 2; row++)
            {
                float y = area.yMin + size * (0.06f + row * 1.22f);
                float move = Mathf.Repeat(look.Time * 26f + row * run * 0.45f, run);
                for (float x = area.xMin - 300f - (row == 0 ? move : run - move); x < area.xMax + 300f; x += run)
                {
                    b.Text(look.Word, x + (row == 0 ? slide : -slide), y, size, 0f, Skin.PaperDim, 0.04f);
                }
            }
        }

        // 右の縁: 画面の色 ｜ 墨 ｜ 外へ散る菱形（画面いっぱいのときは、外も画面の色）。
        private static void Edge(ShapeBrush b, Rect area, Color accent, Look look)
        {
            float mid = area.center.y;
            float edge = area.xMax;
            float h = area.height + 4f;
            if (look.Full)
            {
                Color lift = Color.Lerp(accent, Color.white, 0.22f);
                b.Save();
                b.ClipHalf(new Vector2(edge - InkWidth * 0.5f, mid), new Vector2(1f, -Lean));
                b.Rect(edge + 500f, mid, 1400f, h, accent);
                Halftone(b, area, lift);
                b.Restore();
                b.Slant(edge - 8f, mid, InkWidth, h, Lean, Skin.Ink);
                return;
            }
            // 画面の色の帯は、墨の帯の真ん中の下まで入れる（縁どうしをそろえると、間から後ろが透ける）。
            b.Slant(edge - InkWidth * 0.75f - BandWidth * 0.5f, mid, BandWidth + InkWidth * 0.5f, h, Lean, accent);
            b.Slant(edge - InkWidth * 0.5f, mid, InkWidth, h, Lean, Skin.Ink);
            Halftone(b, area, accent);
        }

        private static void Halftone(ShapeBrush b, Rect area, Color color)
        {
            float mid = area.center.y;
            int rows = Mathf.CeilToInt(area.height * 0.5f / 50f) + 1;
            for (int column = 0; column < 5; column++)
            {
                float half = 15f - column * 2.9f;
                float x = area.xMax + 18f + column * 25f;
                for (int i = -rows; i <= rows; i++)
                {
                    float y = mid + (i + (column % 2) * 0.5f) * 50f;
                    b.Diamond(new Vector2(x + (y - mid) * Lean, y), half, color);
                }
            }
        }
    }
}
