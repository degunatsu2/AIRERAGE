using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 画面の部品（札・見出し・ゲージ・操作のキー）を、演出（○○Act）と同じ絵柄で描く筆づかい（docs/15 6.84）。メニュー（uGUI）と試合の
    /// 表示（OnGUI の <c>HudCanvas</c>）の両方で使うので、どの画面の札も同じ形・同じ色になる。
    /// 決まり: 面は平らな不透明の色（墨・紙・画面の色）だけ。細い枠で囲まず、後ろにずらした面と太い縁で見せる。傾きは 18°。強い物ほど大きく、
    /// 選んだ物は明暗を反対にする。模様は、同じ色の少し明るい（暗い）色で入れる。
    /// 座標は、部品の真ん中が原点・上が正・単位は画面のピクセル（高さ 1080 のとき）。
    /// </summary>
    public static class Skin
    {
        /// <summary>斜めの傾き（18°。高さ 1 に対する横のずれ）。</summary>
        public const float Lean = ScreenCuts.Slant;

        /// <summary>墨（暗い面と、明るい面の上の文字）と、墨の上に入れる模様の色。</summary>
        public static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f);
        public static readonly Color InkLift = new Color(0.105f, 0.125f, 0.195f);

        /// <summary>紙（明るい面）と、紙の上に入れる模様の色。</summary>
        public static readonly Color Paper = new Color(0.925f, 0.938f, 0.968f);
        public static readonly Color PaperDim = new Color(0.835f, 0.862f, 0.915f);

        /// <summary>数（枚数・時間）の金色。</summary>
        public static readonly Color Gold = new Color(1f, 0.82f, 0.25f);

        private static readonly Vector2[] Corners = new Vector2[6];

        /// <summary>面 face の上に載せる文字の色（明るい面なら墨、暗い面なら白）。</summary>
        public static Color On(Color face)
        {
            float light = 0.299f * face.r + 0.587f * face.g + 0.114f * face.b;
            return light > 0.46f ? Ink : Color.white;
        }

        /// <summary>
        /// 刃の形の面: 幅 w・高さ h の平行四辺形（上が右へ傾く）。右下の角を、高さの cut の割合だけ斜めに落とす（0 なら落とさない）。
        /// </summary>
        public static void Blade(ShapeBrush b, float w, float h, Color face, float cut = 0f, float lean = Lean)
        {
            float s = h * 0.5f * lean;
            float x = w * 0.5f;
            float y = h * 0.5f;
            int n = 0;
            Corners[n++] = new Vector2(-x - s, -y);
            if (cut > 0f)
            {
                float up = h * cut;
                Corners[n++] = new Vector2(x - s - up * 0.9f, -y);
                Corners[n++] = new Vector2(x - s + up * lean, -y + up);
            }
            else
            {
                Corners[n++] = new Vector2(x - s, -y);
            }
            Corners[n++] = new Vector2(x + s, y);
            Corners[n++] = new Vector2(-x + s, y);
            b.Fill(Corners, n, face, -1);
        }

        /// <summary>
        /// 札: 後ろに画面の色 back の面を (shift.x, shift.y) だけずらして置き、その手前に face の面。後ろの面の見えている所が、太い縁になる。
        /// </summary>
        public static void Plate(ShapeBrush b, float w, float h, Color face, Color back, Vector2 shift, float cut = 0f, float lean = Lean)
        {
            b.Save();
            b.Move(shift);
            Blade(b, w, h, back, cut, lean);
            b.Restore();
            Blade(b, w, h, face, cut, lean);
        }

        /// <summary>面の中に、大きな文字 word を模様として敷く（傾けて、left から右へ。面の外は切る）。</summary>
        public static void WordTexture(ShapeBrush b, string word, float w, float h, float size, float left, float bottom, Color color, float lean = Lean)
        {
            b.Save();
            ClipBlade(b, w, h, lean);
            b.Lean(0.2f);
            b.Text(word, -w * 0.5f + left, -h * 0.5f + bottom, size, 0f, color, 0.03f);
            b.Restore();
        }

        /// <summary>これから描く物を、<see cref="Blade"/> の形の中だけにする（Save と Restore で囲んで使う）。cut は落とした右下の角。</summary>
        public static void ClipBlade(ShapeBrush b, float w, float h, float lean = Lean, float cut = 0f)
        {
            var across = new Vector2(1f, -lean);
            b.ClipHalf(new Vector2(-w * 0.5f, 0f), across);
            b.ClipHalf(new Vector2(w * 0.5f, 0f), -across);
            b.ClipHalf(new Vector2(0f, h * 0.5f), Vector2.down);
            b.ClipHalf(new Vector2(0f, -h * 0.5f), Vector2.up);
            if (cut > 0f)
            {
                float up = h * cut;
                float corner = w * 0.5f - h * 0.5f * lean;
                b.ClipHalf(new Vector2(corner - 0.9f * up, -h * 0.5f), new Vector2(-up, (0.9f + lean) * up));
            }
        }

        /// <summary>斜めの短い線 3 本（面の右の端の飾り）。x・y は真ん中、h は高さ。</summary>
        public static void Ticks(ShapeBrush b, float x, float y, float h, float width, float gap, int count, Color color, float lean = Lean)
        {
            for (int i = 0; i < count; i++)
            {
                b.Slant(x + (i - (count - 1) * 0.5f) * (width + gap), y, width, h, lean, color);
            }
        }

        /// <summary>
        /// ゲージ: 斜めに区切った升 cells 個のうち、value（0〜1）の分を fill の色にする。先頭の升は途中まで塗り、その先端に白い縁を付ける。
        /// </summary>
        public static void Gauge(ShapeBrush b, float x, float y, float w, float h, int cells, float value, Color fill, Color groove, float gap = 3f, float lean = Lean)
        {
            float step = w / cells;
            float at = Mathf.Clamp01(value) * cells;
            for (int i = 0; i < cells; i++)
            {
                float left = x - w * 0.5f + step * i;
                float cell = step - gap;
                float part = Mathf.Clamp01(at - i);
                if (part < 1f)
                {
                    b.Slant(left + cell * 0.5f, y, cell, h, lean, groove);
                }
                if (part > 0f)
                {
                    b.Slant(left + cell * part * 0.5f, y, cell * part, h, lean, fill);
                    if (part < 1f)
                    {
                        b.Slant(left + cell * part, y, 3f, h * 1.25f, lean, Color.white);
                    }
                }
            }
        }

        /// <summary>アンカー（題字の先と同じ、菱形の枠）。カーソルと見出しの印に使う。</summary>
        public static void Anchor(ShapeBrush b, float x, float y, float half, Color line, Color inside)
        {
            var at = new Vector2(x, y);
            b.Diamond(at, half, line);
            b.Diamond(at, half * 0.56f, inside);
        }
    }
}
