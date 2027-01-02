using System;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// ミニマップの記号（docs/23 6.31）。どれも黒い縁を焼き込んだ白い絵で、描くときの色を掛けると中だけが染まる（黒は黒のまま）。
    /// 種類は色より先に形で分ける（丸 = 人とコイン、三角 = 3 枚のコイン、六角 = 赤いコイン、星 = 100 枚、四角 = アイテム、
    /// 二重の山形 = 飛ばす・運ぶギミック、警告の三角 = 危険、二重の輪 = ワープ）。小さく出すので、線を細くせず塗りで見せる。
    /// </summary>
    public sealed class MinimapIcons
    {
        private const int Size = 64;

        /// <summary>縁（黒）の太さ（絵の半分の大きさに対する割合）。</summary>
        private const float Rim = 0.2f;

        public Texture2D Disc { get; private set; }
        public Texture2D Ring { get; private set; }
        public Texture2D Diamond { get; private set; }
        public Texture2D Triangle { get; private set; }
        public Texture2D Hexagon { get; private set; }
        public Texture2D Star { get; private set; }
        public Texture2D Box { get; private set; }
        public Texture2D Chevron { get; private set; }
        public Texture2D Warning { get; private set; }
        public Texture2D Warp { get; private set; }
        public Texture2D Bumper { get; private set; }

        /// <summary>縁のない輪（脈打つ強調に使う）。</summary>
        public Texture2D Pulse { get; private set; }

        /// <summary>絵を作る（1 回だけ）。</summary>
        public void Ensure()
        {
            if (Disc != null)
            {
                return;
            }
            Disc = Outlined("Disc", (u, v) => Mathf.Sqrt(u * u + v * v) - 0.8f);
            Diamond = Outlined("Diamond", (u, v) => (Mathf.Abs(u) + Mathf.Abs(v) - 0.8f) * 0.7071f);
            Triangle = Outlined("Triangle", (u, v) => Polygon(u, v + 0.12f, 3, 0.42f, 90f));
            Hexagon = Outlined("Hexagon", (u, v) => Polygon(u, v, 6, 0.7f, 90f));
            Star = Outlined("Star", StarDistance);
            Box = Outlined("Box", (u, v) => Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) - 0.8f);
            Ring = Outlined("Ring", (u, v) => Mathf.Abs(Mathf.Sqrt(u * u + v * v) - 0.6f) - 0.16f);
            Bumper = Outlined("Bumper", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                return Mathf.Min(Mathf.Abs(r - 0.66f) - 0.12f, r - 0.24f);
            });
            Warp = Outlined("Warp", (u, v) =>
            {
                // 縦長の口と、その中の細い口。
                float r = Mathf.Sqrt(u * u / 0.42f + v * v);
                return Mathf.Min(Mathf.Abs(r - 0.74f) - 0.13f, r - 0.28f) * 0.8f;
            });
            Chevron = Outlined("Chevron", (u, v) => Mathf.Min(ChevronDistance(u, v - 0.36f), ChevronDistance(u, v + 0.3f)));
            Warning = Painted("Warning", (u, v) =>
            {
                float d = Polygon(u, v + 0.16f, 3, 0.5f, 90f);
                Color c = Shade(d);
                // 中の「!」は黒。
                float bar = Mathf.Max(Mathf.Abs(u) - 0.085f, Mathf.Abs(v + 0.02f) - 0.24f);
                float dot = Mathf.Sqrt(u * u + (v + 0.44f) * (v + 0.44f)) - 0.1f;
                float ink = Mathf.Clamp01(0.5f - Mathf.Min(bar, dot) * Size * 0.5f);
                return new Color(c.r * (1f - ink), c.g * (1f - ink), c.b * (1f - ink), c.a);
            });
            Pulse = Painted("Pulse", (u, v) => new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - (Mathf.Abs(Mathf.Sqrt(u * u + v * v) - 0.84f) - 0.1f) * Size * 0.5f)));
        }

        public void Dispose()
        {
            foreach (Texture2D texture in new[] { Disc, Ring, Diamond, Triangle, Hexagon, Star, Box, Chevron, Warning, Warp, Bumper, Pulse })
            {
                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }
            }
            Disc = null;
        }

        // 正多角形の辺までの距離（内側は負）。inner は中心から辺までの長さ、turn は辺でなく角が向く角度（度）。
        private static float Polygon(float u, float v, int sides, float inner, float turn)
        {
            float angle = Mathf.Atan2(v, u) - turn * Mathf.Deg2Rad;
            float sector = Mathf.PI * 2f / sides;
            float local = Mathf.Repeat(angle, sector) - sector * 0.5f;
            return Mathf.Sqrt(u * u + v * v) * Mathf.Cos(local) - inner;
        }

        private static float StarDistance(float u, float v)
        {
            const float outer = 0.86f;
            const float inner = 0.4f;
            float angle = Mathf.Atan2(v, u) - Mathf.PI * 0.5f;
            float sector = Mathf.PI * 2f / 5f;
            float local = Mathf.Abs(Mathf.Repeat(angle + sector * 0.5f, sector) - sector * 0.5f);
            float r = Mathf.Sqrt(u * u + v * v);
            var p = new Vector2(r * Mathf.Cos(local), r * Mathf.Sin(local));
            var tip = new Vector2(outer, 0f);
            var notch = new Vector2(inner * Mathf.Cos(sector * 0.5f), inner * Mathf.Sin(sector * 0.5f));
            Vector2 edge = (notch - tip).normalized;
            return Vector2.Dot(p - tip, new Vector2(edge.y, -edge.x));
        }

        // 上向きの山形 1 つ（中心が原点）。
        private static float ChevronDistance(float u, float v)
        {
            float line = Mathf.Abs(v + Mathf.Abs(u) * 0.72f - 0.2f) * 0.81f - 0.15f;
            return Mathf.Max(line, Mathf.Abs(u) - 0.68f);
        }

        // 形の内側は白、外側へ Rim の幅だけ黒い縁。
        private static Color Shade(float d)
        {
            float inside = Mathf.Clamp01(0.5f - d * Size * 0.5f);
            float cover = Mathf.Clamp01(0.5f - (d - Rim) * Size * 0.5f);
            return new Color(inside, inside, inside, Mathf.Max(inside, cover * 0.88f));
        }

        private static Texture2D Outlined(string name, Func<float, float, float> distance)
        {
            return Painted(name, (u, v) => Shade(distance(u, v)));
        }

        // u・v は -1〜1（縁の分だけ形を内側に収めるため、少し広げた座標）。小さく描いてもちらつかないよう、縮小版（ミップマップ）を付ける。
        private static Texture2D Painted(string name, Func<float, float, Color> paint)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "Minimap" + name,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float u = ((x + 0.5f) / Size * 2f - 1f) * (1f + Rim * 0.5f);
                    float v = ((y + 0.5f) / Size * 2f - 1f) * (1f + Rim * 0.5f);
                    pixels[y * Size + x] = paint(u, v);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }
    }
}
