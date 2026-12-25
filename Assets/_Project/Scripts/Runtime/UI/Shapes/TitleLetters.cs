using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// タイトルロゴの文字（<see cref="TitleLogoShape"/>）を、線の太さと「どこまで書いたか」を変えて <see cref="ShapeBrush"/> で描く（タイトルの演出用。
    /// docs/15 6.80）。太さが <see cref="TitleLogoShape.StrokeWidth"/>・書き終わり（1）のとき、ロゴの文字と同じ形になる。
    /// 座標はロゴと同じ（字の高さ 100、y は下向き）なので、呼ぶ側で上下を反転させる（<see cref="At"/>）。
    /// </summary>
    public sealed class TitleLetters
    {
        private readonly ShapeBrush _brush;
        private readonly List<Vector2> _line = new List<Vector2>();
        private readonly Vector2[] _corners = new Vector2[8];

        public TitleLetters(ShapeBrush brush)
        {
            _brush = brush;
        }

        /// <summary>文字 i を、真ん中が center、高さが size になるように置いて描く。</summary>
        public void At(int i, Vector2 center, float size, float weight, float drawn, Color color, float degrees = 0f)
        {
            _brush.Save();
            _brush.Move(center);
            if (degrees != 0f)
            {
                _brush.Rotate(degrees);
            }
            _brush.Scale(size / TitleLogoShape.Cap, -size / TitleLogoShape.Cap);
            _brush.Move(-(TitleLogoShape.Left(i) + TitleLogoShape.Width(i) * 0.5f), -TitleLogoShape.Cap * 0.5f);
            Draw(i, weight, drawn, color);
            _brush.Restore();
        }

        /// <summary>文字 i を、ロゴの座標のまま描く。drawn は書いた割合（0〜1）。</summary>
        public void Draw(int i, float weight, float drawn, Color color)
        {
            if (drawn <= 0f)
            {
                return;
            }
            float k = weight * 0.5f;
            float left = TitleLogoShape.Left(i);
            float width = TitleLogoShape.Width(i);
            float cap = TitleLogoShape.Cap;
            float l = left + k;
            float r = left + width - k;
            float middle = cap * 0.5f;
            switch (TitleLogoShape.Word[i])
            {
                case 'A':
                    Leg(i, weight, drawn, false, color);
                    Leg(i, weight, drawn, true, color);
                    break;
                case 'I':
                    float c = left + width * 0.5f;
                    _brush.Rect(c, cap - cap * drawn * 0.5f, weight, cap * drawn, color);
                    break;
                case 'R':
                    _line.Clear();
                    _line.Add(new Vector2(l, cap));
                    _line.Add(new Vector2(l, k));
                    _line.Add(new Vector2(r, k));
                    _line.Add(new Vector2(r, middle));
                    _line.Add(new Vector2(l + k, middle));
                    Trim(Mathf.Clamp01(drawn / 0.75f));
                    _brush.Polyline(_line, _line.Count, false, weight, color, TitleLogoShape.MiterLimit);
                    Kick(i, weight, Mathf.Clamp01((drawn - 0.75f) / 0.25f), 0f, color);
                    break;
                case 'G':
                    _line.Clear();
                    _line.Add(new Vector2(r + k, k));
                    _line.Add(new Vector2(l, k));
                    _line.Add(new Vector2(l, cap - k));
                    _line.Add(new Vector2(r, cap - k));
                    _line.Add(new Vector2(r, middle));
                    _line.Add(new Vector2((l + r) * 0.5f + 4f, middle));
                    Trim(drawn);
                    _brush.Polyline(_line, _line.Count, false, weight, color, TitleLogoShape.MiterLimit);
                    break;
                case 'E':
                    for (int bar = 0; bar < 3; bar++)
                    {
                        Bar(i, bar, weight, 0f, drawn, color);
                    }
                    break;
            }
        }

        /// <summary>A の片方の脚（下から書いた割合 drawn まで）。頂は字の上の線で平らに切る。</summary>
        public void Leg(int i, float weight, float drawn, bool right, Color color)
        {
            float cap = TitleLogoShape.Cap;
            float x0 = TitleLogoShape.Left(i);
            float w = TitleLogoShape.Width(i);
            float c = x0 + w * 0.5f;
            float apex = TitleLogoShape.ApexHalf * weight / TitleLogoShape.StrokeWidth;
            float slope = (c - apex - x0) / cap;
            float thick = weight * Mathf.Sqrt(1f + slope * slope);
            float crotch = cap - (c - x0 - thick) / slope;
            _corners[0] = new Vector2(c - apex, 0f);
            _corners[1] = new Vector2(c, 0f);
            _corners[2] = new Vector2(c, crotch);
            _corners[3] = new Vector2(x0 + thick, cap);
            _corners[4] = new Vector2(x0, cap);
            if (right)
            {
                for (int n = 0; n < 5; n++)
                {
                    _corners[n].x = c * 2f - _corners[n].x;
                }
            }
            _brush.Save();
            if (drawn < 1f)
            {
                _brush.ClipHalf(new Vector2(c, cap * (1f - drawn)), Vector2.up);
            }
            // 真ん中の縦の辺（1 → 2）は、もう片方の脚と接するので縁にしない。
            _brush.Fill(_corners, 5, color, 0b11101);
            _brush.Restore();
        }

        /// <summary>R の脚（横線の下から grow の割合まで伸ばし、付け根を軸に degrees だけ回す）。</summary>
        public void Kick(int i, float weight, float grow, float degrees, Color color)
        {
            if (grow <= 0f)
            {
                return;
            }
            float cap = TitleLogoShape.Cap;
            float k = weight * 0.5f;
            float x0 = TitleLogoShape.Left(i);
            float w = TitleLogoShape.Width(i);
            float l = x0 + k;
            float r = x0 + w - k;
            float top = cap * 0.5f + k;
            float start = l + (r - l) * 0.42f;
            float end = x0 + w - k;
            for (int n = 0; n < 6; n++)
            {
                float slope = (end - start) / (cap - top);
                end = x0 + w - weight * Mathf.Sqrt(1f + slope * slope) * 0.5f;
            }
            float tilt = (end - start) / (cap - top);
            float half = weight * Mathf.Sqrt(1f + tilt * tilt) * 0.5f;
            _brush.Save();
            if (degrees != 0f)
            {
                _brush.Move(start, top);
                _brush.Rotate(degrees);
                _brush.Move(-start, -top);
            }
            float bottom = Mathf.Lerp(top, cap, grow);
            float foot = Mathf.Lerp(start, end, grow);
            _brush.Quad(new Vector2(start - half, top - 0.5f), new Vector2(start + half, top - 0.5f), new Vector2(foot + half, bottom), new Vector2(foot - half, bottom), color);
            _brush.Restore();
        }

        /// <summary>E の横線 bar（0 が上）を、左から from〜to の割合だけ描く（左の端はワイヤーの斜めの線に沿う）。</summary>
        public void Bar(int i, int bar, float weight, float from, float to, Color color)
        {
            if (to <= from)
            {
                return;
            }
            BarSpan(i, bar, weight, out float y0, out float y1, out float left0, out float left1, out float right);
            float a0 = Mathf.LerpUnclamped(left0, right, from);
            float a1 = Mathf.LerpUnclamped(left1, right, from);
            float b0 = Mathf.LerpUnclamped(left0, right, to);
            float b1 = Mathf.LerpUnclamped(left1, right, to);
            _brush.Quad(new Vector2(a0, y0), new Vector2(b0, y0), new Vector2(to >= 1f ? b0 : b1, y1), new Vector2(a1, y1), color);
        }

        /// <summary>E の横線 bar の場所（上と下の y、上の辺と下の辺の左の端、右の端）。</summary>
        public static void BarSpan(int i, int bar, float weight, out float y0, out float y1, out float left0, out float left1, out float right)
        {
            float k = weight * 0.5f;
            float center = bar == 0 ? k : bar == 1 ? TitleLogoShape.Cap * 0.5f : TitleLogoShape.Cap - k;
            y0 = center - k;
            y1 = center + k;
            left0 = TitleLogoShape.SpineX(i, y0);
            left1 = TitleLogoShape.SpineX(i, y1);
            right = TitleLogoShape.Left(i) + TitleLogoShape.Width(i) - (bar == 1 ? 8f : 0f);
        }

        // _line を、始まりから長さの割合 p までに切る。
        private void Trim(float p)
        {
            if (p >= 1f)
            {
                return;
            }
            float total = 0f;
            for (int n = 1; n < _line.Count; n++)
            {
                total += Vector2.Distance(_line[n - 1], _line[n]);
            }
            float left = total * p;
            for (int n = 1; n < _line.Count; n++)
            {
                float length = Vector2.Distance(_line[n - 1], _line[n]);
                if (left <= length)
                {
                    _line[n] = Vector2.Lerp(_line[n - 1], _line[n], length > 0f ? left / length : 0f);
                    _line.RemoveRange(n + 1, _line.Count - n - 1);
                    return;
                }
                left -= length;
            }
        }
    }
}
