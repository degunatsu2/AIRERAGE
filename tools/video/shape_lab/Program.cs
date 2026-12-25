// 図形の演出（ShapeBrush で描くもの）を、Unity なしで動画の生データにする（使い方は shape_lab.py）。
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

public static class Program
{
    public static int Main(string[] args)
    {
        // 場面 始まり 終わり 1 秒の枚数 幅 高さ 字体のフォルダ 出力
        string scene = args[0];
        float from = float.Parse(args[1], CultureInfo.InvariantCulture);
        float to = float.Parse(args[2], CultureInfo.InvariantCulture);
        float fps = float.Parse(args[3], CultureInfo.InvariantCulture);
        int width = int.Parse(args[4]);
        int height = int.Parse(args[5]);
        Resources.Folder = args[6];
        GlyphShapes.Black.Find('A');
        if (args[7] == "time")
        {
            Time(scene, from, to, fps, width, height);
            return 0;
        }
        int frames = Math.Max(1, (int)MathF.Round((to - from) * fps));
        var watch = Stopwatch.StartNew();
        long most = 0;
        double paint = 0;
        var pens = new ConcurrentBag<Pen>();
        using (var stream = File.Create(args[7]))
        {
            const int Batch = 32;
            for (int start = 0; start < frames; start += Batch)
            {
                int count = Math.Min(Batch, frames - start);
                var images = new byte[count][];
                Parallel.For(0, count, i =>
                {
                    if (!pens.TryTake(out Pen pen))
                    {
                        pen = new Pen(scene, width, height);
                    }
                    images[i] = pen.Draw(from + (start + i) / fps, out int triangles, out double ms);
                    lock (pens)
                    {
                        most = Math.Max(most, triangles);
                        paint = Math.Max(paint, ms);
                    }
                    pens.Add(pen);
                });
                foreach (byte[] image in images)
                {
                    stream.Write(image, 0, image.Length);
                }
            }
        }
        Console.WriteLine($"{frames} 枚  三角形は多いときで {most}、描く計算は長いときで {paint:0.0} ms、全部で {watch.Elapsed.TotalSeconds:0.0} 秒");
        return 0;
    }

    // 描く計算だけの重さ（1 枚ずつ順に。2 周目を測る）。
    private static void Time(string scene, float from, float to, float fps, int width, int height)
    {
        int frames = Math.Max(1, (int)MathF.Round((to - from) * fps));
        var brush = new ShapeBrush();
        Action<ShapeBrush, float, float> painter = Scenes.Create(scene);
        float unit = 1080f / height;
        var cost = new double[frames];
        var size = new int[frames];
        for (int round = 0; round < 3; round++)
        {
            for (int i = 0; i < frames; i++)
            {
                var watch = Stopwatch.StartNew();
                brush.Begin(unit, new Rect(-width * unit * 0.5f, -540f, width * unit, 1080f));
                painter(brush, width * unit, from + i / fps);
                double ms = watch.Elapsed.TotalMilliseconds;
                cost[i] = round < 2 ? ms : Math.Min(cost[i], ms);
                size[i] = brush.IndexCount / 3;
            }
        }
        double sum = 0;
        int worst = 0;
        for (int i = 0; i < frames; i++)
        {
            sum += cost[i];
            worst = cost[i] > cost[worst] ? i : worst;
        }
        Console.WriteLine($"描く計算: 平均 {sum / frames:0.00} ms、いちばん重いのは {from + worst / fps:0.00} の {cost[worst]:0.00} ms（三角形 {size[worst]}）");
    }

    private sealed class Pen
    {
        private readonly ShapeBrush _brush = new ShapeBrush();
        private readonly Action<ShapeBrush, float, float> _painter;
        private readonly int _width;
        private readonly int _height;

        public Pen(string scene, int width, int height)
        {
            _painter = Scenes.Create(scene);
            _width = width;
            _height = height;
        }

        // 画面の高さを 1080 とした座標で描かせて、三角形を塗る（重ねる順は描いた順。ゲームの UI と同じ）。
        public byte[] Draw(float time, out int triangles, out double ms)
        {
            var watch = Stopwatch.StartNew();
            float unit = 1080f / _height;
            _brush.Begin(unit, new Rect(-_width * unit * 0.5f, -540f, _width * unit, 1080f));
            _painter(_brush, _width * unit, time);
            ms = watch.Elapsed.TotalMilliseconds;
            triangles = _brush.IndexCount / 3;
            var canvas = new float[_width * _height * 3];
            for (int i = 0; i < canvas.Length; i += 3)
            {
                canvas[i] = Scenes.Ground.r * 255f;
                canvas[i + 1] = Scenes.Ground.g * 255f;
                canvas[i + 2] = Scenes.Ground.b * 255f;
            }
            for (int t = 0; t < _brush.IndexCount; t += 3)
            {
                Triangle(canvas, _brush.Indices[t], _brush.Indices[t + 1], _brush.Indices[t + 2], unit);
            }
            var image = new byte[canvas.Length];
            for (int i = 0; i < image.Length; i++)
            {
                image[i] = (byte)Math.Clamp(canvas[i] + 0.5f, 0f, 255f);
            }
            return image;
        }

        private void Triangle(float[] canvas, int ia, int ib, int ic, float unit)
        {
            Vector2 a = Pixel(_brush.Vertices[ia], unit);
            Vector2 b = Pixel(_brush.Vertices[ib], unit);
            Vector2 c = Pixel(_brush.Vertices[ic], unit);
            Color32 ca = _brush.Colors[ia];
            Color32 cb = _brush.Colors[ib];
            Color32 cc = _brush.Colors[ic];
            float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
            if (MathF.Abs(area) < 1e-6f)
            {
                return;
            }
            int x0 = Math.Max(0, (int)MathF.Floor(MathF.Min(a.x, MathF.Min(b.x, c.x)) - 0.5f));
            int x1 = Math.Min(_width - 1, (int)MathF.Ceiling(MathF.Max(a.x, MathF.Max(b.x, c.x)) - 0.5f));
            int y0 = Math.Max(0, (int)MathF.Floor(MathF.Min(a.y, MathF.Min(b.y, c.y)) - 0.5f));
            int y1 = Math.Min(_height - 1, (int)MathF.Ceiling(MathF.Max(a.y, MathF.Max(b.y, c.y)) - 0.5f));
            float inverse = 1f / area;
            for (int y = y0; y <= y1; y++)
            {
                float py = y + 0.5f;
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f;
                    float wb = ((px - a.x) * (c.y - a.y) - (c.x - a.x) * (py - a.y)) * inverse;
                    float wc = ((b.x - a.x) * (py - a.y) - (px - a.x) * (b.y - a.y)) * inverse;
                    float wa = 1f - wb - wc;
                    // 隣り合う三角形で同じ画素を 2 回塗らないように、辺の上は片側だけに入れる。
                    if (wa < 0f || wb <= 0f && !(wb == 0f && area > 0f) || wc < 0f)
                    {
                        continue;
                    }
                    float alpha = (ca.a * wa + cb.a * wb + cc.a * wc) / 255f;
                    int o = (y * _width + x) * 3;
                    canvas[o] += (ca.r * wa + cb.r * wb + cc.r * wc - canvas[o]) * alpha;
                    canvas[o + 1] += (ca.g * wa + cb.g * wb + cc.g * wc - canvas[o + 1]) * alpha;
                    canvas[o + 2] += (ca.b * wa + cb.b * wb + cc.b * wc - canvas[o + 2]) * alpha;
                }
            }
        }

        private Vector2 Pixel(Vector2 p, float unit) => new Vector2(_width * 0.5f + p.x / unit, _height * 0.5f - p.y / unit);
    }
}
