using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 試合の中の演出（始まりの合図・決着・撃破など）で使い回す部品（docs/29 6 章）: 破片・集中線・叩きつける文字・矢じりの並び。どれも、
    /// 今の時刻だけから描く（前のコマの状態を持たない）。
    /// </summary>
    public static class ActParts
    {
        /// <summary>文字や帯の影に使う、ほとんど黒の紺。</summary>
        public static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f);

        /// <summary>0〜1 の決まった乱れ（同じ番号なら、いつも同じ値）。</summary>
        public static float Noise(int seed, int index)
        {
            float v = Mathf.Sin(seed * 12.9898f + index * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        /// <summary>濃さ a を掛けた色。</summary>
        public static Color Fade(Color color, float a) => new Color(color.r, color.g, color.b, color.a * a);

        /// <summary>
        /// 破片: center から、向き degrees のまわり spread 度の範囲へ飛び散る三角・平行四辺形・菱形。勢いよく出て止まりながら小さくなる。
        /// t は 0〜1（飛び散る間の進み）。
        /// </summary>
        public static void Shards(ShapeBrush b, Vector2 center, int seed, int count, float degrees, float spread, float near, float reach, float size, float t, params Color[] colors)
        {
            if (t <= 0f || t >= 1f)
            {
                return;
            }
            float run = UiEase.Expo(t);
            for (int i = 0; i < count; i++)
            {
                float n0 = Noise(seed, i * 5);
                float n1 = Noise(seed, i * 5 + 1);
                float n2 = Noise(seed, i * 5 + 2);
                float angle = degrees + (((i + n0) / count) * 2f - 1f) * spread;
                float far = Mathf.Lerp(near, near + reach * (0.35f + 0.65f * n1), run);
                float half = size * (0.35f + 0.65f * n2) * (1f - UiEase.InCubic(t));
                if (half < 0.5f)
                {
                    continue;
                }
                Vector2 at = center + ShapeBrush.Direction(angle) * far;
                Color color = colors[i % colors.Length];
                b.Save();
                b.Move(at);
                // 飛ぶ向きへ伸び、止まるにつれて縮む。
                b.Rotate(angle + (n2 - 0.5f) * 160f * run);
                float stretch = 1f + 2.6f * (1f - UiEase.Clamp01(t * 3f));
                switch (i % 3)
                {
                    case 0:
                        b.Triangle(new Vector2(half * stretch, 0f), new Vector2(-half * 0.7f, half * 0.72f), new Vector2(-half * 0.7f, -half * 0.72f), color);
                        break;
                    case 1:
                        b.Slant(0f, 0f, half * 1.7f * stretch, half * 0.62f, 0.5f, color);
                        break;
                    default:
                        b.Quad(new Vector2(half * stretch, 0f), new Vector2(0f, half * 0.62f), new Vector2(-half * stretch, 0f), new Vector2(0f, -half * 0.62f), color);
                        break;
                }
                b.Restore();
            }
        }

        /// <summary>
        /// 集中線: 画面の外から真ん中 center へ向かう細い三角。inner は、線の先が真ん中からどこまで来るか（画面の角までの長さの割合）。
        /// 線ごとの太さ・長さは step（コマの番号など）が変わるたびに変わる。
        /// </summary>
        public static void Rays(ShapeBrush b, Vector2 center, float width, int count, float inner, float thick, int step, Color color)
        {
            float far = new Vector2(width * 0.5f + Mathf.Abs(center.x), 540f + Mathf.Abs(center.y)).magnitude + 60f;
            for (int i = 0; i < count; i++)
            {
                float n0 = Noise(step + 3, i * 3);
                float n1 = Noise(step + 3, i * 3 + 1);
                float angle = (i + n0 * 0.9f) * 360f / count;
                Vector2 along = ShapeBrush.Direction(angle);
                var side = new Vector2(-along.y, along.x);
                float tip = far * Mathf.Min(0.98f, inner + n1 * 0.34f);
                float half = far * thick * (0.3f + 0.7f * n0);
                b.Triangle(center + along * tip, center + along * far + side * half, center + along * far - side * half, color);
            }
        }

        /// <summary>とがった星形の爆発（角の向きと長さは seed で乱れる）。size は角の長さの目安。</summary>
        public static void Star(ShapeBrush b, Vector2 at, float size, int seed, Color color, int points = 11)
        {
            for (int i = 0; i < points; i++)
            {
                float a = (i + (Noise(seed, i) - 0.5f) * 0.7f) * 360f / points;
                float reach = size * (0.62f + 0.75f * Noise(seed, i + 40));
                Vector2 tip = ShapeBrush.Direction(a) * reach;
                Vector2 left = ShapeBrush.Direction(a + 90f) * size * (2.97f / points);
                b.Triangle(at + tip, at + left, at - left, color);
            }
        }

        /// <summary>矢じり（›）の並び。dir が 1 なら右向き。lit は光らせる番号（ほかは薄い）。</summary>
        public static void Chevrons(ShapeBrush b, float x, float y, float size, int count, int dir, float lit, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                float left = x + dir * i * size * 0.78f;
                float near = Mathf.Abs(i - lit);
                Color c = Fade(color, 0.22f + 0.78f * UiEase.Clamp01(1f - near));
                float w = size * 0.3f * dir;
                float tip = size * 0.42f * dir;
                b.Quad(new Vector2(left, y + size * 0.5f), new Vector2(left + w, y + size * 0.5f), new Vector2(left + w + tip, y), new Vector2(left + tip, y), c);
                b.Quad(new Vector2(left + tip, y), new Vector2(left + w + tip, y), new Vector2(left + w, y - size * 0.5f), new Vector2(left, y - size * 0.5f), c);
            }
        }

        /// <summary>
        /// 緑 → 黄 → 赤のゲージの、from から to（0〜1）までの色つきの帯（x0 から幅 w。上下の真ん中が y、高さ h）。
        /// </summary>
        public static void HeatBar(ShapeBrush b, float x0, float w, float y, float h, float to, float alpha)
        {
            var green = new Color(0.2f, 0.95f, 0.35f, alpha);
            var yellow = new Color(1f, 0.88f, 0.15f, alpha);
            var red = new Color(1f, 0.2f, 0.18f, alpha);
            for (int i = 0; i < 2; i++)
            {
                float a = i * 0.5f;
                float e = Mathf.Min(to, a + 0.5f);
                if (e <= a)
                {
                    return;
                }
                Color ca = i == 0 ? green : yellow;
                Color cb = Color.Lerp(ca, i == 0 ? yellow : red, (e - a) * 2f);
                b.Quad(new Vector2(x0 + w * a, y - h * 0.5f), new Vector2(x0 + w * e, y - h * 0.5f), new Vector2(x0 + w * e, y + h * 0.5f), new Vector2(x0 + w * a, y + h * 0.5f), ca, cb, cb, ca);
            }
        }
    }
}
