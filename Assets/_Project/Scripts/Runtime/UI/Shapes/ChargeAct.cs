using System;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 力をためる技の絵（docs/15 6.86。ユーザーの要望、2026-12-31: 作り直した演出に合わせる）。RISK TAKER の ALL IN と、撃破技の溜めが使う。
    /// 「力を吸い込んでいる」と読める定石（まわりの破片が本人へ集まる・輪が外から内へ締まる）を、平らな切り絵で描く。キャラクターのすぐ後ろの層
    /// （ActBackdrop）に描くので、本人の姿は隠さない。
    /// - ためている間: 炎の形の切り絵（墨・段階の色・白の 3 枚重ね。1 秒に 12 回だけ形が変わる）、外から刺さるくさび、締まる輪、足元に段階の
    ///   目盛り（いくつまでたまったか）、技が出る側へ進む矢じり。段階が上がるほど、炎は大きく、くさびは多く速くなる。
    /// - 段階が上がった瞬間: 炎がしぼみきった 1 コマの後、星が大きく開いて破片が散る。
    /// - 当たった瞬間: 技の出る側に、段階の色の大きな星と輪と破片。
    /// 最後の段階は虹色（刃ごとに色が違い、流れる）。座標は m（遊ぶ面の世界の座標）。時刻だけから 1 枚を描く。
    /// </summary>
    public sealed class ChargeAct
    {
        /// <summary>段階が上がった瞬間の絵と、当たった瞬間の絵の長さ（秒）。</summary>
        public const float RiseSeconds = 0.42f;
        public const float HitSeconds = 0.5f;

        private const int Spikes = 15;
        private const float Boil = 12f;
        private readonly Vector2[] _outline = new Vector2[Spikes * 2];

        /// <summary>ためている人 1 人の様子。</summary>
        public struct Look
        {
            public Vector2 Center;

            /// <summary>今の段階（0 から）と、段階の数。</summary>
            public int Level;
            public int Levels;
            public Color Color;
            public bool Rainbow;

            /// <summary>ためている途中か（離した後は、炎だけが残る）と、向き（1 か -1）。</summary>
            public bool Charging;
            public int Facing;

            /// <summary>矢じりの場所（真ん中からの横の距離）。</summary>
            public float Reach;

            /// <summary>ため始めてからの秒と、最後に段階が上がってからの秒（まだなら無限大）。</summary>
            public float Age;
            public float SinceRise;

            public int Seed;
        }

        /// <summary>段階 level の目盛りの色（level は 0 から）。ChargeAuraView が渡す。</summary>
        private readonly Func<int, Color> _colorOf;

        public ChargeAct(Func<int, Color> colorOf)
        {
            _colorOf = colorOf;
        }

        public void Paint(ShapeBrush b, in Look look)
        {
            float power = look.Levels > 1 ? look.Level / (float)(look.Levels - 1) : 1f;
            b.Save();
            b.Move(look.Center);
            if (look.Charging)
            {
                Gather(b, look, power);
            }
            Flame(b, look, power);
            if (look.Charging)
            {
                Pips(b, look);
                Arrows(b, look);
            }
            Rise(b, look, power);
            b.Restore();
        }

        /// <summary>ためて出した技が当たった瞬間。t は当たってからの秒、facing は技の向き。</summary>
        public void PaintHit(ShapeBrush b, Vector2 at, int level, int levels, float t, int facing, Color color, bool rainbow, int seed)
        {
            if (t < 0f || t >= HitSeconds)
            {
                return;
            }
            float power = levels > 1 ? level / (float)(levels - 1) : 1f;
            float size = 1.9f + 2.3f * power;
            b.Save();
            b.Move(at);
            if (t < 0.034f)
            {
                ActParts.Star(b, Vector2.zero, size * 1.12f, seed, Skin.Ink, 13);
                ActParts.Star(b, Vector2.zero, size, seed, Color.white, 13);
            }
            else
            {
                float s = t - 0.034f;
                float open = UiEase.Expo(UiEase.Span(s, 0f, 0.3f));
                float left = 1f - UiEase.InCubic(UiEase.Span(s, 0f, HitSeconds - 0.034f));
                float thin = 1f - UiEase.Span(s, 0f, 0.3f);
                if (thin > 0.02f)
                {
                    b.Ring(Vector2.zero, size * (0.75f + 0.75f * open), size * 0.2f * thin, 10, 14f, Skin.Ink);
                    b.Ring(Vector2.zero, size * (0.75f + 0.75f * open), size * 0.12f * thin, 10, 14f, rainbow ? Hue(s * 2f) : color);
                }
                float star = size * (0.95f - 0.25f * open) * left;
                int step = Mathf.FloorToInt(s * 20f);
                for (int i = 0; i < (rainbow ? 3 : 1); i++)
                {
                    ActParts.Star(b, Vector2.zero, star * (1f - 0.16f * i), seed + step + i, rainbow ? Hue(s * 1.6f + i * 0.33f) : color, 13);
                }
                ActParts.Star(b, Vector2.zero, star * 0.6f, seed + step, Color.white, 11);
                float hollow = UiEase.Glide(UiEase.Span(s, 0.05f, 0.2f));
                if (hollow > 0.02f)
                {
                    ActParts.Star(b, Vector2.zero, star * 0.46f * hollow, seed + step + 5, Skin.Ink, 9);
                }
                float shard = UiEase.Span(s, 0f, HitSeconds - 0.034f);
                float way = facing < 0 ? 180f : 0f;
                ActParts.Shards(b, Vector2.zero, seed + 7, 8 + Mathf.RoundToInt(12f * power), way, 62f, 0.5f, 2.6f + 3.2f * power, 0.34f + 0.2f * power, shard,
                    rainbow ? Hue(0.1f) : color, Color.white, rainbow ? Hue(0.55f) : Skin.Ink);
            }
            b.Restore();
        }

        // 外から本人へ集まるくさびと、締まる輪。
        private static void Gather(ShapeBrush b, in Look look, float power)
        {
            float far = 2.7f + 0.9f * power;
            float beat = Mathf.Lerp(0.62f, 0.34f, power);
            float turn = Mathf.Repeat(look.Age / beat, 1f);
            float close = UiEase.InCubic(turn);
            float radius = Mathf.Lerp(far, 0.9f, close);
            float thick = Mathf.Lerp(0.03f, 0.17f + 0.05f * power, close);
            if (turn < 0.94f)
            {
                Color ring = look.Rainbow ? Hue(look.Age * 1.7f) : look.Color;
                b.Ring(Vector2.zero, radius, thick + 0.07f, 8, 22.5f + 40f * turn, Skin.Ink);
                b.Ring(Vector2.zero, radius, thick, 8, 22.5f + 40f * turn, ring);
            }
            int count = 7 + Mathf.RoundToInt(9f * power);
            for (int i = 0; i < count; i++)
            {
                float life = Mathf.Lerp(0.5f, 0.3f, power) * (0.8f + 0.5f * ActParts.Noise(look.Seed, i));
                float clock = look.Age / life + ActParts.Noise(look.Seed, i + 30);
                int round = Mathf.FloorToInt(clock);
                float p = clock - round;
                float angle = 360f * ActParts.Noise(look.Seed + round, i + 60);
                float at = Mathf.Lerp(far * (0.85f + 0.4f * ActParts.Noise(look.Seed + round, i + 90)), 0.75f, UiEase.InCubic(p));
                float length = 0.25f + 1.15f * p * p;
                float half = (0.055f + 0.05f * power) * (0.4f + 0.6f * Mathf.Sin(Mathf.Min(1f, p * 1.15f) * Mathf.PI));
                Color color = i % 4 == 3 ? Skin.Ink : i % 2 == 0 ? Color.white : look.Rainbow ? Hue(ActParts.Noise(look.Seed, i)) : look.Color;
                Vector2 way = ShapeBrush.Direction(angle);
                var side = new Vector2(-way.y, way.x);
                // 先が本人に向いた、細長いひし形。
                b.Quad(way * at, way * (at + length * 0.35f) + side * half, way * (at + length), way * (at + length * 0.35f) - side * half, color);
            }
        }

        // 炎の形の切り絵。
        private void Flame(ShapeBrush b, in Look look, float power)
        {
            float grow = UiEase.OutBack(UiEase.Span(look.Age, 0f, 0.18f), 2f);
            // 段階が上がる直前の 1 コマは、小さくしぼむ（次に大きく開くのを際立たせる）。
            if (look.SinceRise < 0.034f)
            {
                grow *= 0.62f;
            }
            else if (look.SinceRise < 0.4f)
            {
                grow *= 1f + 0.35f * Mathf.Exp(-11f * (look.SinceRise - 0.034f));
            }
            int step = Mathf.FloorToInt(look.Age * Boil);
            float rx = (0.62f + 0.36f * power) * grow;
            float ry = (1.0f + 0.42f * power) * grow;
            float tall = (0.34f + 0.72f * power) * grow;
            Color back = look.Rainbow ? Color.white : look.Color;
            Layer(b, look, step, rx + 0.12f, ry + 0.12f, tall * 1.12f, Skin.Ink, false);
            Layer(b, look, step, rx, ry, tall, back, look.Rainbow);
            Color core = look.Level == 0 && !look.Rainbow ? Skin.PaperDim : Color.Lerp(back, Color.white, 0.72f);
            Layer(b, look, step + 7, rx * 0.8f, ry * 0.8f, tall * 0.55f, core, false);
        }

        // ぎざぎざの炎 1 枚。上へ行くほど長く、先が上へなびく。
        private void Layer(ShapeBrush b, in Look look, int step, float rx, float ry, float tall, Color color, bool rainbow)
        {
            for (int i = 0; i < Spikes; i++)
            {
                float a = (i + 0.5f * ActParts.Noise(look.Seed + step, i)) * 360f / Spikes;
                float valley = a - 180f / Spikes;
                Vector2 way = ShapeBrush.Direction(a);
                float up = 0.5f + 0.5f * way.y;
                float reach = tall * (0.3f + 0.9f * up * up) * (0.55f + 0.75f * ActParts.Noise(look.Seed + step, i + 40));
                Vector2 low = ShapeBrush.Direction(valley);
                _outline[i * 2] = new Vector2(low.x * rx, low.y * ry);
                var tip = new Vector2(way.x * rx, way.y * ry);
                _outline[i * 2 + 1] = tip + (way * 0.45f + new Vector2(0f, 0.75f)).normalized * reach;
            }
            for (int i = 0; i < _outline.Length; i++)
            {
                Color wedge = rainbow ? Hue(look.Age * 0.9f + (i / 2) / (float)Spikes) : color;
                b.Triangle(Vector2.zero, _outline[i], _outline[(i + 1) % _outline.Length], wedge);
            }
        }

        // 足元の目盛り: たまった段階だけ、その段階の色で塗る。
        private void Pips(ShapeBrush b, in Look look)
        {
            const float w = 0.34f;
            const float h = 0.15f;
            const float gap = 0.09f;
            float y = -1.52f;
            float x = -(look.Levels - 1) * (w + gap) * 0.5f;
            for (int i = 0; i < look.Levels; i++)
            {
                bool lit = i <= look.Level;
                float pop = i == look.Level && look.SinceRise < 1f ? 1f + 0.8f * Mathf.Exp(-12f * look.SinceRise) : 1f;
                b.Slant(x, y, (w + 0.09f) * pop, (h + 0.09f) * pop, Skin.Lean, Skin.Ink);
                b.Slant(x, y, w * pop, h * pop, Skin.Lean, !lit ? Skin.InkLift : i == look.Levels - 1 ? Hue(look.Age * 1.2f) : _colorOf(i));
                x += w + gap;
            }
        }

        // 技が出る側へ進む矢じり（墨の縁つき）。1 枚ずつ前へ送られる。
        private static void Arrows(ShapeBrush b, in Look look)
        {
            float march = Mathf.Repeat(look.Age * 3.2f, 1f);
            for (int i = 0; i < 3; i++)
            {
                float p = (i + UiEase.Sweep(march)) / 3f;
                float size = Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI);
                if (size < 0.08f)
                {
                    continue;
                }
                float x = (look.Reach - 0.35f + 1.35f * p) * look.Facing;
                Color color = look.Rainbow ? Hue(look.Age + i * 0.3f) : look.Color;
                Chevron(b, x, 0.62f * size + 0.09f, 0.36f * size + 0.13f, look.Facing, Skin.Ink);
                Chevron(b, x, 0.62f * size, 0.24f * size, look.Facing, i == 1 ? Color.white : color);
            }
        }

        private static void Chevron(ShapeBrush b, float x, float half, float thick, int facing, Color color)
        {
            float tip = x + half * 0.62f * facing;
            float t = thick * facing;
            b.Quad(new Vector2(x - t, half), new Vector2(x, half), new Vector2(tip, 0f), new Vector2(tip - t, 0f), color);
            b.Quad(new Vector2(tip - t, 0f), new Vector2(tip, 0f), new Vector2(x, -half), new Vector2(x - t, -half), color);
        }

        // 段階が上がった瞬間の輪と破片。
        private static void Rise(ShapeBrush b, in Look look, float power)
        {
            float s = look.SinceRise - 0.034f;
            if (s < 0f || s >= RiseSeconds)
            {
                return;
            }
            Color color = look.Rainbow ? Hue(s * 2f) : look.Color;
            float thin = 1f - UiEase.Span(s, 0f, 0.26f);
            if (thin > 0.02f)
            {
                float radius = 1.2f + (1.3f + 0.9f * power) * UiEase.Expo(UiEase.Span(s, 0f, 0.3f));
                b.Ring(Vector2.zero, radius, 0.4f * thin + 0.05f, 8, 22.5f, Skin.Ink);
                b.Ring(Vector2.zero, radius, 0.34f * thin, 8, 22.5f, s < 0.05f ? Color.white : color);
            }
            ActParts.Shards(b, Vector2.zero, look.Seed + look.Level * 13, 9 + 2 * look.Level, 90f, 180f, 1.1f, 1.9f + 1.5f * power, 0.26f + 0.12f * power, UiEase.Span(s, 0f, RiseSeconds),
                color, Color.white, look.Rainbow ? Hue(s + 0.5f) : Skin.Ink);
        }

        private static Color Hue(float turn) => Color.HSVToRGB(Mathf.Repeat(turn, 1f), 0.62f, 1f);
    }
}
