using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// タイトルロゴの形（字の高さ 100 の座標。x は右、y は下向き。<see cref="TitleLogo"/> とテストが使う）。
    /// 文字は案のページの F2 ラムダ（線の太さ 13・字間 16・横棒のない Λ・3 本線の E）。E の縦線はワイヤーで、16° 傾いて文字の下まで
    /// 伸び、E の横線はその斜めの線から始まる。ワイヤーの上がる区間（A の横棒の位置を通る区間と、E から E へ渡る区間）は平行。
    /// </summary>
    public static class TitleLogoShape
    {
        public const float Cap = 100f;
        public const float StrokeWidth = 13f;
        /// <summary>ワイヤーの太さ（文字の線と同じ。2026-11-16 のユーザーの訂正）。</summary>
        public const float WireWidth = StrokeWidth;
        public const float FrameWidth = 11f;
        public const float PulseWidth = 2.6f;
        public const float MiterLimit = 6f;
        public const float Track = 16f;
        /// <summary>E の縦線（ワイヤー）の傾き（tan 16°。上ほど右）。</summary>
        public const float Lean = 0.2867f;
        /// <summary>E の縦線が文字の下へ伸びる長さ。</summary>
        public const float Drop = 20f;
        /// <summary>ワイヤーの始まりの x（A の左の外）。</summary>
        public const float StartX = -36f;
        /// <summary>文字の右の端からアンカーの枠の外の角までの間。</summary>
        public const float AnchorGap = 34f;
        /// <summary>アンカーの枠（菱形の中心から角まで）と中の菱形の大きさ。</summary>
        public const float AnchorHalf = 56f;
        public const float InnerHalf = 25f;

        public const string Word = "AIRERAGE";
        public static int LetterCount => Word.Length;

        private static readonly float[] Widths = { 86f, 13f, 70f, 74f, 70f, 86f, 72f, 74f };
        private static readonly float[] Lefts = BuildLefts();
        private static readonly Vector2[] Wire = BuildWire();
        private static readonly float[] WireCumulative = BuildCumulative();

        /// <summary>E の文字の番号（ワイヤーが縦線になる）。</summary>
        public static readonly int[] EIndices = { 3, 7 };

        public static float Left(int letter) => Lefts[letter];
        public static float Width(int letter) => Widths[letter];

        /// <summary>文字の右の端（字間を含まない）。</summary>
        public static float WordRight => Lefts[LetterCount - 1] + Widths[LetterCount - 1];

        /// <summary>アンカーの中心（文字の高さの真ん中）。</summary>
        public static Vector2 AnchorCenter => Wire[Wire.Length - 1];

        /// <summary>ワイヤーの折れ線の点の数と、k 番目の点（0 が始まり、最後がアンカーの中心）。</summary>
        public static int WirePointCount => Wire.Length;
        public static Vector2 WirePoint(int k) => Wire[k];

        /// <summary>ワイヤーの長さ（始まりからアンカーの中心まで）と、k 番目の点までの長さ。</summary>
        public static float WireTotal => WireCumulative[WireCumulative.Length - 1];
        public static float WireLengthTo(int k) => WireCumulative[k];

        /// <summary>描く範囲（線の太さ・尖った角を含む）。</summary>
        public static Rect Bounds
        {
            get
            {
                float outer = AnchorHalf + FrameWidth * 0.5f * 1.4143f;
                float xMin = StartX - WireWidth;
                float xMax = AnchorCenter.x + outer + 2f;
                float yMin = Mathf.Min(-12f, AnchorCenter.y - outer) - 2f;
                float yMax = Mathf.Max(Cap - StrokeWidth * 0.5f + Drop + WireWidth * 1.1f, AnchorCenter.y + outer) + 2f;
                return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            }
        }

        /// <summary>E の縦線（ワイヤー）の、高さ y での x（e は E の文字の番号）。</summary>
        public static float SpineX(int e, float y)
        {
            float bottom = Cap - StrokeWidth * 0.5f;
            return Lefts[e] + WireWidth * 0.5f + Lean * (bottom - y);
        }

        /// <summary>文字 i の線（中心線の折れ線）。</summary>
        public static IEnumerable<Vector2[]> LetterLines(int i)
        {
            float k = StrokeWidth * 0.5f;
            float l = Lefts[i] + k;
            float r = Lefts[i] + Widths[i] - k;
            float top = k;
            float bottom = Cap - k;
            float mid = Cap * 0.5f;
            float c = (l + r) * 0.5f;
            // 線の端はまっすぐ切る。A と R の脚は LetterQuads で（上と下を水平に切る）。重なると、出てくる途中の半透明で濃く見えるので、
            // 線どうしは重ねない。
            switch (Word[i])
            {
                case 'I':
                    yield return new[] { new Vector2(l, 0f), new Vector2(l, Cap) };
                    break;
                case 'R':
                    yield return new[] { new Vector2(l, Cap), new Vector2(l, top), new Vector2(r, top), new Vector2(r, mid), new Vector2(l + k, mid) };
                    break;
                case 'G':
                    yield return new[]
                    {
                        new Vector2(r + k, top), new Vector2(l, top), new Vector2(l, bottom), new Vector2(r, bottom), new Vector2(r, mid), new Vector2(c + 4f, mid),
                    };
                    break;
            }
        }

        /// <summary>A の頂の平らな所の幅の半分（頂は字の上の線で平らに切る）。</summary>
        public const float ApexHalf = 4.4f;

        // 斜めの線を上と下で水平に切った形の、横の太さ（線の太さ StrokeWidth を斜めに測った幅）。slope は高さ 1 あたりの横のずれ。
        private static float SlantedThickness(float slope) => StrokeWidth * Mathf.Sqrt(1f + slope * slope);

        /// <summary>
        /// 文字 i の塗る形（凸の多角形）: A の左右の半分（頂は字の上の線で平らに、脚は下の線で水平に切る）、R の脚（上は横線の下、下は字の
        /// 下の線で水平に切り、右下の角を字の右の端に合わせる）、E の横線（左の端はワイヤーの斜めの線に沿う）。
        /// </summary>
        public static IEnumerable<Vector2[]> LetterQuads(int i)
        {
            float k = StrokeWidth * 0.5f;
            float x0 = Lefts[i];
            float w = Widths[i];
            if (Word[i] == 'A')
            {
                float c = x0 + w * 0.5f;
                float slope = (c - ApexHalf - x0) / Cap;
                float thick = SlantedThickness(slope);
                // 内側の線が真ん中の線と交わる高さ（脚の内側の股）。
                float crotch = Cap - (c - x0 - thick) / slope;
                yield return new[]
                {
                    new Vector2(c - ApexHalf, 0f), new Vector2(c, 0f), new Vector2(c, crotch), new Vector2(x0 + thick, Cap), new Vector2(x0, Cap),
                };
                yield return new[]
                {
                    new Vector2(c, 0f), new Vector2(c + ApexHalf, 0f), new Vector2(x0 + w, Cap), new Vector2(x0 + w - thick, Cap), new Vector2(c, crotch),
                };
                yield break;
            }
            if (Word[i] == 'R')
            {
                float l = x0 + k;
                float r = x0 + w - k;
                float top = Cap * 0.5f + k;
                float start = l + (r - l) * 0.42f;
                // 下の端の中心を、右下の角が字の右の端にそろうように決める（傾きで太さが変わるので数回くり返して合わせる）。
                float end = x0 + w - k;
                for (int n = 0; n < 6; n++)
                {
                    end = x0 + w - SlantedThickness((end - start) / (Cap - top)) * 0.5f;
                }
                float half = SlantedThickness((end - start) / (Cap - top)) * 0.5f;
                yield return new[]
                {
                    new Vector2(start - half, top), new Vector2(start + half, top), new Vector2(end + half, Cap), new Vector2(end - half, Cap),
                };
                yield break;
            }
            if (Word[i] != 'E')
            {
                yield break;
            }
            float right = Lefts[i] + Widths[i];
            float[] centers = { k, Cap * 0.5f, Cap - k };
            for (int b = 0; b < centers.Length; b++)
            {
                float y0 = centers[b] - k;
                float y1 = centers[b] + k;
                float barRight = b == 1 ? right - 8f : right;
                yield return new[]
                {
                    new Vector2(SpineX(i, y0), y0), new Vector2(barRight, y0), new Vector2(barRight, y1), new Vector2(SpineX(i, y1), y1),
                };
            }
        }

        /// <summary>菱形（中心 center、中心から角まで half。上から時計回り）。</summary>
        public static Vector2[] Diamond(Vector2 center, float half)
        {
            return new[]
            {
                center + new Vector2(0f, -half), center + new Vector2(half, 0f), center + new Vector2(0f, half), center + new Vector2(-half, 0f),
            };
        }

        /// <summary>ワイヤーの始まりから length までの折れ線（points に入れる）。</summary>
        public static void WireUpTo(float length, List<Vector2> points)
        {
            points.Clear();
            points.Add(Wire[0]);
            for (int k = 1; k < Wire.Length; k++)
            {
                if (length >= WireCumulative[k])
                {
                    points.Add(Wire[k]);
                    continue;
                }
                float segment = WireCumulative[k] - WireCumulative[k - 1];
                float p = segment > 0f ? (length - WireCumulative[k - 1]) / segment : 1f;
                if (p > 0.0001f)
                {
                    points.Add(Vector2.Lerp(Wire[k - 1], Wire[k], p));
                }
                return;
            }
        }

        private static float[] BuildLefts()
        {
            var lefts = new float[Widths.Length];
            float x = 0f;
            for (int i = 0; i < Widths.Length; i++)
            {
                lefts[i] = x;
                x += Widths[i] + Track;
            }
            return lefts;
        }

        // ワイヤーの折れ線: 始まり → 1 つ目の E の左上 → その下 → 2 つ目の E の左上 → その下 → 横へ → アンカーの中心。最後は、2 つ目の E の
        // 下で曲がった後に水平に右へ伸び、アンカーの左下の辺に垂直に入れる所（中心から左下 45° の線の上）でもう一度曲がって、辺の真ん中から
        // 中心へつながる（案の I2 のアイコンと同じ入り方。2026-11-16 のユーザーの訂正）。
        private static Vector2[] BuildWire()
        {
            float top = StrokeWidth * 0.5f;
            float below = Cap - StrokeWidth * 0.5f + Drop;
            int e1 = 3;
            int e2 = 7;
            var p1 = new Vector2(SpineX(e1, top), top);
            var p2 = new Vector2(SpineX(e1, below), below);
            var p3 = new Vector2(SpineX(e2, top), top);
            var p4 = new Vector2(SpineX(e2, below), below);
            float rise = (p2.y - p3.y) / (p3.x - p2.x);
            var p0 = new Vector2(StartX, p1.y + rise * (p1.x - StartX));
            float mid = Cap * 0.5f;
            float wordRight = Lefts[Widths.Length - 1] + Widths[Widths.Length - 1];
            float outer = AnchorHalf + FrameWidth * 0.5f * 1.4143f;
            var p6 = new Vector2(wordRight + AnchorGap + outer, mid);
            var p5 = new Vector2(p6.x - (p4.y - mid), p4.y);
            return new[] { p0, p1, p2, p3, p4, p5, p6 };
        }

        private static float[] BuildCumulative()
        {
            var sums = new float[Wire.Length];
            for (int k = 1; k < Wire.Length; k++)
            {
                sums[k] = sums[k - 1] + Vector2.Distance(Wire[k - 1], Wire[k]);
            }
            return sums;
        }
    }
}
