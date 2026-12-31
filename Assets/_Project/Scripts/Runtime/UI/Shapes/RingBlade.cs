using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 円形ゲージの絵（docs/15 6.86。ユーザーの要望、2026-12-31: 作り直した演出と UI に合わせる）。D-76 の「斜めの区切り」と「光る先端」を、平らな色の
    /// 切り絵で描き直した物。すべての円形ゲージがこの絵を使う（SlantedRingGauge がメッシュにする）。
    /// - 輪: 斜めに切った刃 16 枚を、墨の一回り大きい刃の上に重ねる。残りの分だけ種類の色で塗り、残っていない所は墨のまま。
    /// - 先端: 次に減る刃は外へ飛び出し、切り口は白い。外側に、時計の針のように先端を指すくさびが付く。
    /// - 減った刃は、白くなって輪から外れ、回りながら小さくなって消える（音がなくても、減っていく拍子が目で分かる）。
    /// - 残り 25% を切ると（数え下げだけ）、刃が警告の赤とゲージの色に交互に変わり、くさびが脈打つ。
    /// - 出るときは刃が 12 時から順に外側から滑り込み、終わると輪が弾けて、ゲージの色と墨の破片が散る（拠点での確定と同じ散り方。ユーザーの要望、2026-12-31）。
    /// 座標は m（輪の真ん中が原点、上が正）。時刻だけから 1 枚を描く。
    /// </summary>
    public static class RingBlade
    {
        public const int Segments = 16;

        /// <summary>残りがこの割合より少ないと、警告の見せ方になる（数え下げのゲージだけ）。</summary>
        public const float LowFraction = 0.25f;

        /// <summary>刃が出そろうまで・減った刃が消えるまで・終わりの破片の長さ（秒）。</summary>
        public const float AppearSeconds = 0.2f;
        public const float DropSeconds = 0.3f;
        public const float BurstSeconds = 0.6f;

        private const float Step = 360f / Segments;
        private const float GapDegrees = 3.4f;
        private static readonly Color Alarm = new Color(1f, 0.24f, 0.2f);

        /// <summary>1 枚の絵に要る値。</summary>
        public struct Look
        {
            public float Radius;
            public float Width;
            public float Fraction;
            public Color Color;

            /// <summary>数え下げのゲージか（残りが少ないときに警告する）。</summary>
            public bool Countdown;

            /// <summary>出てからの秒と、点滅の強さ（A-6 の設定）。</summary>
            public float Age;
            public float Flash;

            /// <summary>区切りごとの、最後に塗られた・外れた時からの秒（SlantedRingGauge が覚える。なければ null）。</summary>
            public float[] SinceLit;
            public float[] SinceGone;
        }

        /// <summary>先端の向き（度。12 時が 0 で、時計回りが正）。</summary>
        public static float TipDegrees(float fraction) => fraction * 360f;

        /// <summary>ゲージ 1 つを描く。</summary>
        public static void Paint(ShapeBrush b, in Look look)
        {
            float lit = Mathf.Clamp01(look.Fraction) * Segments;
            bool low = look.Countdown && look.Fraction < LowFraction;
            // 警告は、滑らかな明滅ではなく、2 色を切り替える。点滅を抑える設定では、赤のまま。
            bool red = low && (look.Flash < 0.5f || Mathf.Repeat(look.Age * 5f, 1f) < 0.5f);
            Color face = red ? Alarm : new Color(look.Color.r, look.Color.g, look.Color.b, 1f);
            float w = look.Width * (low ? 1.16f : 1f);
            float rim = Mathf.Clamp(w * 0.24f, 0.022f, 0.06f);
            int head = Mathf.Clamp(Mathf.CeilToInt(lit) - 1, 0, Segments - 1);
            for (int i = 0; i < Segments; i++)
            {
                float come = UiEase.OutBack(UiEase.Span(look.Age, 0.006f * i, AppearSeconds - 0.006f * Segments), 1.3f);
                if (come <= 0.01f)
                {
                    continue;
                }
                float radius = look.Radius * (1.45f - 0.45f * come);
                float a0 = i * Step + GapDegrees * 0.5f;
                float a1 = (i + 1) * Step - GapDegrees * 0.5f;
                bool tip = i == head && lit > 0f;
                float amount = Mathf.Clamp01(lit - i);
                float pop = tip ? w * 0.42f : 0f;
                // 塗られたばかりの刃は、大きく出て戻る。
                float fresh = look.SinceLit != null ? Mathf.Exp(-13f * look.SinceLit[i]) : 0f;
                pop += w * 0.55f * fresh;
                Blade(b, radius + pop * 0.5f, w + pop + rim * 2f, a0 - rim / radius * 57.3f, a1 + rim / radius * 57.3f, Skin.Ink);
                if (amount < 1f)
                {
                    Blade(b, radius + pop * 0.5f, (w + pop) * 0.42f, a0 + 1.5f, a1 - 1.5f, Skin.InkLift);
                }
                if (amount > 0f)
                {
                    float cut = Mathf.Lerp(a0, a1, amount);
                    Color color = fresh > 0.5f ? Color.white : face;
                    Blade(b, radius + pop * 0.5f, w + pop, a0, cut, color);
                    if (tip)
                    {
                        // 白い切り口。
                        float edge = Mathf.Min(cut - a0, Mathf.Max(2.2f, w * 0.34f / radius * 57.3f));
                        Blade(b, radius + pop * 0.5f, w + pop, cut - edge, cut, Color.white);
                    }
                }
            }
            if (lit > 0f && look.Age > AppearSeconds * 0.6f)
            {
                Pointer(b, look.Radius + w * 0.98f, w, TipDegrees(look.Fraction), low ? 1f + 0.3f * Mathf.Abs(Mathf.Sin(look.Age * 15.7f)) * look.Flash : 1f, face);
            }
            if (look.SinceGone != null)
            {
                for (int i = 0; i < Segments; i++)
                {
                    Drop(b, look.Radius, w, i, look.SinceGone[i], face);
                }
            }
        }

        /// <summary>
        /// 終わりの絵。t は消え始めてからの秒（長さは BurstSeconds）。拠点でコインを確定した瞬間（CoinAct）と同じ散り方: 輪が弾けて 2 重の輪が広がり、
        /// 三角・平行四辺形・ひし形の破片が、輪の縁から上へ開いた扇の形に、勢いよく伸びて出て、止まりながら小さくなる。色はゲージの色と墨の 2 色だけ。
        /// </summary>
        public static void PaintBurst(ShapeBrush b, float radius, float width, float t, Color color)
        {
            float p = UiEase.Clamp01(t / BurstSeconds);
            if (p >= 1f)
            {
                return;
            }
            var solid = new Color(color.r, color.g, color.b, 1f);
            if (t < 0.034f)
            {
                // 弾ける瞬間の、太い輪。
                b.Ring(Vector2.zero, radius, width * 2.2f, Segments * 2, 0f, Skin.Ink);
                b.Ring(Vector2.zero, radius, width * 1.5f, Segments * 2, 0f, solid);
            }
            for (int i = 0; i < 2; i++)
            {
                float q = UiEase.Span(t, i * 0.06f, BurstSeconds * 0.85f);
                float thin = (1f - q) * (1f - q);
                if (q > 0f && thin > 0.01f)
                {
                    b.Ring(Vector2.zero, radius * (1f + (0.62f - 0.2f * i) * UiEase.Expo(q)), width * (i == 0 ? 1.5f : 0.95f) * thin, i == 0 ? Segments * 2 : 6, 30f * q, i == 0 ? solid : Skin.Ink);
                }
            }
            // 破片の部品はピクセルの大きさを前提にしている（小さすぎる物は描かない）ので、1 m を 100 として描く。
            const float Unit = 100f;
            b.Save();
            b.Scale(1f / Unit);
            ActParts.Shards(b, Vector2.zero, 9, 18, 90f, 150f, radius * Unit, (0.45f + radius) * Unit, Mathf.Clamp(width * 1.7f, 0.14f, 0.32f) * Unit, p, solid, Skin.Ink);
            b.Restore();
        }

        // 輪から外れた刃: 白くなって外へ出て、回りながら小さくなる。
        private static void Drop(ShapeBrush b, float radius, float width, int index, float since, Color color)
        {
            if (since < 0f || since >= DropSeconds)
            {
                return;
            }
            float p = since / DropSeconds;
            float left = 1f - UiEase.InCubic(p);
            float angle = (index + 0.5f) * Step;
            Vector2 way = Direction(angle);
            float length = radius * Step * Mathf.Deg2Rad * 0.4f * left;
            b.Save();
            b.Move(way * (radius + width * 0.4f + (0.18f + radius * 0.22f) * UiEase.Expo(p)));
            b.Rotate(-angle - 70f * UiEase.OutCubic(p));
            b.Slant(0f, 0f, length * 2f, width * 1.15f * left, 0.6f, p < 0.35f ? Color.white : color);
            b.Restore();
        }

        // 外側から先端を指すくさび（墨の縁つき）。
        private static void Pointer(ShapeBrush b, float at, float width, float degrees, float scale, Color color)
        {
            Vector2 way = Direction(degrees);
            var side = new Vector2(way.y, -way.x);
            float size = Mathf.Clamp(width, 0.09f, 0.2f) * scale;
            b.Triangle(way * (at - size * 0.3f), way * (at + size * 1.35f) + side * size * 0.95f, way * (at + size * 1.35f) - side * size * 0.95f, Skin.Ink);
            b.Triangle(way * (at + size * 0.05f), way * (at + size * 1.12f) + side * size * 0.6f, way * (at + size * 1.12f) - side * size * 0.6f, Color.white);
            b.Quad(way * (at + size * 0.72f) + side * size * 0.37f, way * (at + size * 1.12f) + side * size * 0.6f, way * (at + size * 1.12f) - side * size * 0.6f, way * (at + size * 0.72f) - side * size * 0.37f, color);
        }

        // 斜めに切った刃 1 枚（外の縁は先へ、内の縁は後ろへずらす）。角度は度（12 時が 0、時計回り）。
        private static void Blade(ShapeBrush b, float radius, float width, float a0, float a1, Color color, float skew = 1f)
        {
            if (a1 - a0 <= 0.03f || width <= 0f)
            {
                return;
            }
            float half = width * 0.5f;
            float lean = width * 0.62f * skew / Mathf.Max(0.05f, radius) * 57.3f * 0.5f + 2.4f * skew;
            float outer = radius + half;
            float inner = Mathf.Max(0f, radius - half);
            b.Quad(Direction(a0 + lean) * outer, Direction(a1 + lean) * outer, Direction(a1 - lean) * inner, Direction(a0 - lean) * inner, color);
        }

        private static Vector2 Direction(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }
    }
}
