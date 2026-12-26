using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 必殺技を出した瞬間（docs/15 6.80）: 画面が暗くなり、菱形の窓がひねりながら出した人の周りまで一気に閉じる（ためる間）。窓の外では集中線が
    /// 出した人へ向かって走り、技の名前の帯が横切る。技が開く瞬間（<see cref="Open"/>。音 SuperStart の山）に、窓が弾けるように開いて、菱形の輪と
    /// 破片が飛び散る。窓の縁と帯の縁は虹色（必殺技の目印。技の札の線と同じ）。
    /// </summary>
    public sealed class SuperAct
    {
        /// <summary>全体の長さ（秒）。</summary>
        public const float Seconds = 0.82f;

        /// <summary>技が開く瞬間（秒）。</summary>
        public const float Open = 0.31f;

        private const float Window = 205f;
        private const float BandHeight = 132f;
        private const float NameSize = 78f;
        private const float NameFrom = 0.05f;
        private const float NameSpread = 0.09f;
        private const float NameTracking = 0.04f;
        private const float NameGrow = 0.05f;
        private const float Run = 0.01f;
        private const float Leave = 0.5f;
        private const float LeaveFor = 0.16f;

        /// <summary>帯の傾き（右が上がる向きが正。度）。</summary>
        public const float BandTilt = -3f;

        private readonly List<float> _lefts = new List<float>(32);

        /// <summary>画面全体の光の強さ（オプションの「光の点滅を弱める」。0〜1）。</summary>
        public float Flash { get; set; } = 1f;

        /// <summary>技の名前を収める幅（描く座標。帯の真ん中から左右に同じだけ。右上の順位の札に隠れない幅。0 なら画面の幅から決める）。</summary>
        public float Free { get; set; }

        /// <summary>技の名前の帯を描くか（同じ高さにお知らせの帯が出ているときは描かない）。</summary>
        public bool ShowsName { get; set; } = true;

        /// <summary>技の名前の帯の真ん中の高さ（出した人と重ならない側）。</summary>
        public static float BandY(Vector2 at) => at.y < -40f ? 270f : -270f;

        /// <summary>帯の上の小さな文字（出した人の名前）の濃さと、横のずれ（描く座標）。</summary>
        public static float LabelAlpha(float t) => UiEase.Span(t, NameFrom + 0.06f, 0.08f) * (1f - UiEase.Span(t, Leave, 0.08f));

        /// <summary>技の名前の帯の半分の高さ（真ん中は <see cref="BandY"/>）。帯が出ていなければ false。帯に重なる札を隠すのに使う。</summary>
        public static bool TryGetBand(float t, out float half)
        {
            half = BandHeight * 0.5f * (1f - UiEase.InQuint(UiEase.Span(t, Leave, LeaveFor)));
            return t > Run && t < Leave + LeaveFor;
        }

        /// <summary>技の名前の文字の大きさ。長い名前は、free（0 なら画面の幅から）に収まるまで小さくする。width は画面の幅（描く座標）。</summary>
        public static float NameSizeFor(string name, float width, float free)
        {
            float room = Mathf.Min(width * 0.8f, free > 0f ? free / (1f + NameGrow) : width);
            return NameSize * Mathf.Min(1f, room / Mathf.Max(1f, ShapeBrush.Width(name, NameSize, NameTracking)));
        }

        /// <summary>
        /// 1 枚を描く。at は出した人の位置（描く座標）、t は出してからの秒、name は技の名前、theme はキャラクターの色、darkness は暗さ（0〜1）。
        /// </summary>
        public void Paint(ShapeBrush b, float width, Vector2 at, float t, string name, Color theme, float darkness, int seed)
        {
            if (t < 0f || t >= Seconds)
            {
                return;
            }
            float shut = UiEase.Expo(UiEase.Span(t, 0f, 0.16f));
            float open = UiEase.Expo(UiEase.Span(t, Open, 0.42f));
            float dark = darkness * UiEase.Span(t, 0f, 0.05f) * (1f - UiEase.Span(t, Open + 0.02f, 0.26f));
            float radius = Mathf.Lerp(1500f, Window, shut) - 26f * UiEase.Span(t, 0.12f, Open - 0.12f) + 1700f * open;
            float turn = 45f * (1f - shut) + 5f * UiEase.Span(t, 0f, Open) + 34f * open;
            float far = width + 900f;
            if (dark > 0f)
            {
                b.Hole(at, radius, 4, turn, far, ActParts.Fade(ActParts.Ink, dark));
            }
            if (t < Open)
            {
                // ためる間: 集中線が、窓の縁まで来る。
                int step = Mathf.FloorToInt(t * 24f);
                float reach = new Vector2(width * 0.5f + Mathf.Abs(at.x), 540f + Mathf.Abs(at.y)).magnitude + 60f;
                float inner = (radius + 150f) / reach;
                ActParts.Rays(b, at, width, 26, inner, 0.011f, seed + step, ActParts.Fade(theme, 0.85f * shut));
                ActParts.Rays(b, at, width, 14, inner + 0.08f, 0.006f, seed + step + 40, ActParts.Fade(Color.white, 0.8f * shut));
            }
            else
            {
                if (Flash > 0.5f && t < Open + 0.034f)
                {
                    // 開く瞬間: 出した人から外へ、白い星形。
                    ActParts.Rays(b, at, width, 30, 0.12f, 0.016f, seed + 7, ActParts.Fade(Color.white, 0.9f));
                }
                Rings(b, at, t - Open, theme);
                ActParts.Shards(b, at, seed + 3, 18, 0f, 180f, 130f, 620f, 46f, UiEase.Span(t, Open, 0.46f), theme, Color.white, ActParts.Ink);
            }
            Frame(b, at, radius, turn, t);
            if (ShowsName)
            {
                Name(b, width, BandY(at), t, name, theme);
            }
        }

        // 窓の縁（虹色の太い線と、少し遅れて来る白い細い線）。
        private static void Frame(ShapeBrush b, Vector2 at, float radius, float turn, float t)
        {
            float thin = 1f - UiEase.Span(t, Open, 0.22f);
            if (thin <= 0f)
            {
                return;
            }
            float w = Mathf.Lerp(46f, 11f, UiEase.Expo(UiEase.Span(t, 0f, 0.22f))) * thin;
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = ShapeBrush.Direction(turn + i * 90f);
                Vector2 c = ShapeBrush.Direction(turn + i * 90f + 90f);
                Color ca = Rainbow(i * 0.25f - t * 1.4f, 1f);
                Color cc = Rainbow((i + 1) * 0.25f - t * 1.4f, 1f);
                float outer = radius + w * 1.414f;
                b.Quad(at + a * radius, at + a * outer, at + c * outer, at + c * radius, ca, ca, cc, cc);
            }
            float late = UiEase.Expo(UiEase.Span(t, 0.05f, 0.22f));
            float white = Mathf.Lerp(1200f, 34f, late) + 900f * UiEase.Expo(UiEase.Span(t, Open, 0.4f));
            b.Ring(at, radius + white, 4f * thin, 4, turn - 12f * (1f - late), ActParts.Fade(Color.white, 0.85f));
        }

        // 開いた後に広がる輪。
        private static void Rings(ShapeBrush b, Vector2 at, float t, Color theme)
        {
            for (int i = 0; i < 3; i++)
            {
                float p = UiEase.Span(t, i * 0.05f, 0.46f);
                float thin = (1f - p) * (1f - p);
                if (p > 0f && thin > 0f)
                {
                    b.Ring(at, 90f + (820f - i * 190f) * UiEase.Expo(p), (i == 0 ? 90f : 30f) * thin, 4, 20f * p + i * 45f,
                        i == 0 ? theme : i == 1 ? Color.white : Rainbow(t * 2f, 1f));
                }
            }
        }

        // 技の名前の帯。左から走り込み、文字が右から順にぶつかって並び、最後は上下の幅が閉じる。
        private void Name(ShapeBrush b, float width, float y, float t, string name, Color theme)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }
            float run = UiEase.Expo(UiEase.Span(t, Run, 0.2f));
            bool open = TryGetBand(t, out float bandHalf);
            float height = bandHalf * 2f;
            if (!open || run <= 0f || height < 1f)
            {
                return;
            }
            float half = width * 0.5f + 160f;
            float right = Mathf.Lerp(-half, half, run);
            float slant = ScreenCuts.Slant;
            b.Save();
            b.Move(0f, y);
            b.Rotate(BandTilt);
            Slab(b, -half, right, height + 26f, 0f, slant, theme);
            // 技が開いた後は、後ろの試合が見えるように薄くする。
            Slab(b, -half, right - 30f, height, 0f, slant, ActParts.Fade(ActParts.Ink, Mathf.Lerp(0.94f, 0.62f, UiEase.Span(t, Open, 0.12f))));
            // 上下の縁に、流れる虹色の線。
            const int Steps = 10;
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = side * (height * 0.5f - 5f);
                for (int i = 0; i < Steps; i++)
                {
                    float x0 = Mathf.Lerp(-half, right - 30f, i / (float)Steps);
                    float x1 = Mathf.Lerp(-half, right - 30f, (i + 1) / (float)Steps);
                    Color c0 = Rainbow(i / (float)Steps * 1.2f - t * 1.6f, 1f);
                    Color c1 = Rainbow((i + 1) / (float)Steps * 1.2f - t * 1.6f, 1f);
                    b.Quad(new Vector2(x0 + edge * slant - 1.5f, edge - 3f), new Vector2(x1 + edge * slant, edge - 3f), new Vector2(x1 + edge * slant, edge + 3f),
                        new Vector2(x0 + edge * slant - 1.5f, edge + 3f), c0, c1, c1, c0);
                }
            }
            if (DecisionAct.CanDraw(name))
            {
                b.Save();
                b.ClipRect(0f, 0f, width + 400f, Mathf.Max(1f, height - 14f));
                float size = NameSizeFor(name, width, Free);
                // 後ろを流れる、縁だけの大きな名前。
                b.Save();
                b.Lean(0.16f);
                float ghost = size * 1.5f;
                float period = ShapeBrush.Width(name, ghost, NameTracking) + 110f;
                float drift = -240f * t;
                for (float x = -half + drift; x < half; x += period)
                {
                    b.TextOutline(name, x, -ghost * 0.5f, ghost, 0f, 3f, ActParts.Fade(theme, 0.42f * run), NameTracking);
                }
                b.Restore();
                b.Lean(0.16f);
                b.Scale(1f + NameGrow * UiEase.Span(t, 0.2f, 0.5f));
                ShapeBrush.Layout(name, size, 0.5f, NameTracking, _lefts);
                // 名前が長くても、同じ時間で並び終わる。
                float step = Mathf.Min(0.014f, NameSpread / name.Length);
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 0; i < name.Length; i++)
                    {
                        float p = UiEase.Expo(UiEase.Span(t, NameFrom + i * step, 0.2f));
                        if (p <= 0f || name[i] == ' ')
                        {
                            continue;
                        }
                        b.Save();
                        b.Move(_lefts[i] + 760f * (1f - p), -size * 0.5f);
                        b.Scale(1f + 1.1f * (1f - p), 1f);
                        if (pass == 0)
                        {
                            b.Move(6f, -6f);
                            b.Letter(name[i], size, theme);
                        }
                        else
                        {
                            b.Letter(name[i], size, Color.white);
                        }
                        b.Restore();
                    }
                }
                b.Restore();
            }
            b.Restore();
        }

        private static void Slab(ShapeBrush b, float left, float right, float height, float y, float slant, Color color)
        {
            float h = height * 0.5f;
            b.Quad(new Vector2(left - 80f, y - h), new Vector2(right - h * slant, y - h), new Vector2(right + h * slant, y + h), new Vector2(left - 80f, y + h), color);
        }

        /// <summary>虹色（明るく、少し白を混ぜた色）。phase は 1 で 1 周。</summary>
        public static Color Rainbow(float phase, float alpha)
        {
            Color color = Color.HSVToRGB(Mathf.Repeat(phase, 1f), 0.62f, 1f);
            color.a = alpha;
            return color;
        }
    }
}
