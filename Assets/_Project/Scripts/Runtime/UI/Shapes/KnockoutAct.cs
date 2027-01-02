using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 撃破の瞬間（ステージの外へ出た所。docs/15 6.80）: 出た画面の端から内側へ、撃破された人の色の光の柱が噴き出し、星形の爆発・輪・破片が弾ける。
    /// 柱は太く出てすぐに細い線まで絞られ、その根元に「KO!」が叩きつけられて、2 つに切れて消える。
    /// 1 コマ目と 2 コマ目は、黒と白だけの平らな絵（打撃の瞬間を目に残す。手描きのアニメの「インパクトフレーム」）。
    /// </summary>
    public sealed class KnockoutAct
    {
        /// <summary>全体の長さ（秒）。</summary>
        public const float Seconds = 0.95f;

        private const string Word = "KO!";
        private const float Size = 128f;
        private const float Tilt = 9f;
        // 文字が叩きつけられ始める秒と、2 つに切れ始める秒。
        private const float Land = 0.06f;
        private const float Cut = 0.62f;
        private readonly List<float> _lefts = new List<float>(4);

        /// <summary>画面全体の平らな絵の強さ（オプションの「光の点滅を弱める」。0〜1）。</summary>
        public float Flash { get; set; } = 1f;

        /// <summary>画面の上下にかかっている帯（試合の後のリプレイ）の高さ。「KO!」はその内側に収める。</summary>
        public float Bars { get; set; }

        /// <summary>
        /// 1 枚を描く。at は出た所（画面の端の点。描く座標）、inward は画面の内側への向き、t は出てからの秒、seed は形の乱れ、color は撃破された人の色、
        /// full は画面全体の平らな絵も出すか（続けて起きたときは出さない）。
        /// </summary>
        public void Paint(ShapeBrush b, float width, Vector2 at, Vector2 inward, float t, int seed, Color color, bool full)
        {
            if (t < 0f || t >= Seconds)
            {
                return;
            }
            Vector2 along = inward.normalized;
            float angle = Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg;
            if (full && Flash > 0.5f && t < 0.05f)
            {
                Impact(b, width, at, angle, t < 0.025f, seed);
                return;
            }
            b.Save();
            b.Move(at.x, at.y);
            b.Rotate(angle);
            Beam(b, t, color);
            Burst(b, t, seed, color);
            b.Restore();
            ActParts.Shards(b, at, seed + 5, 16, angle, 70f, 40f, 760f, 64f, UiEase.Span(t, 0.03f, 0.7f), color, Color.white, ActParts.Ink);
            Letters(b, width, at, along, t, color);
        }

        // 黒と白だけの 1 枚（2 コマ目は反転）。
        private static void Impact(ShapeBrush b, float width, Vector2 at, float angle, bool first, int seed)
        {
            Color ground = first ? ActParts.Ink : Color.white;
            Color mark = first ? Color.white : ActParts.Ink;
            b.Rect(0f, 0f, width + 80f, 1160f, ground);
            // 出た所から放射状に広がる線（画面の端が中心なので、集中線の向きを逆にして根元を細くする）。
            for (int i = 0; i < 26; i++)
            {
                float turn = angle + (ActParts.Noise(seed + (first ? 0 : 9), i) - 0.5f) * 172f;
                Vector2 way = ShapeBrush.Direction(turn);
                var side = new Vector2(-way.y, way.x);
                float near = 150f + 260f * ActParts.Noise(seed, i + 30);
                float reach = width + 700f;
                float half = reach * (0.004f + 0.016f * ActParts.Noise(seed, i + 60));
                b.Triangle(at + way * near, at + way * reach + side * half, at + way * reach - side * half, mark);
            }
            ActParts.Star(b, at, 300f, seed + (first ? 3 : 4), mark);
            b.Save();
            b.Move(at.x, at.y);
            b.Rotate(angle);
            float far = width + 1200f;
            b.Triangle(new Vector2(-60f, -40f), new Vector2(far, -far * 0.16f), new Vector2(far, far * 0.16f), mark);
            b.Triangle(new Vector2(-60f, 40f), new Vector2(far, -far * 0.05f), new Vector2(far, far * 0.05f), ground);
            b.Restore();
        }

        // 光の柱（外の色・中の色・白の芯。太く出て、細い線まで絞られる）。先は斜めに切れて、画面の奥へ走る。
        private static void Beam(ShapeBrush b, float t, Color color)
        {
            float run = UiEase.Expo(UiEase.Span(t, 0f, 0.14f));
            float squeeze = UiEase.Expo(UiEase.Span(t, 0.04f, 0.4f));
            float fade = 1f - UiEase.Span(t, 0.42f, 0.2f);
            if (fade <= 0f)
            {
                return;
            }
            float length = 1500f * run;
            float thick = Mathf.Lerp(330f, 10f, squeeze) * fade;
            Wedge(b, length, thick, thick * 0.42f, ActParts.Fade(color, 0.55f));
            Wedge(b, length * 0.94f, thick * 0.66f, thick * 0.26f, color);
            Wedge(b, length * 0.86f, thick * 0.34f, thick * 0.12f, Color.white);
        }

        private static void Wedge(ShapeBrush b, float length, float root, float tip, Color color)
        {
            float cut = tip * 0.8f;
            b.Quad(new Vector2(-80f, -root * 0.5f), new Vector2(length - cut, -tip * 0.5f), new Vector2(length + cut, tip * 0.5f), new Vector2(-80f, root * 0.5f), color);
        }

        // 星形の爆発（2 コマごとに形の変わる、とがった星が 3 重）と、内側へ広がる輪。
        private static void Burst(ShapeBrush b, float t, int seed, Color color)
        {
            float grow = UiEase.Expo(UiEase.Span(t, 0f, 0.3f));
            float gone = UiEase.InCubic(UiEase.Span(t, 0.12f, 0.3f));
            if (gone < 1f)
            {
                int step = Mathf.FloorToInt(t * 24f);
                float size = (130f + 270f * grow) * (1f - gone);
                ActParts.Star(b, Vector2.zero, size * 1.25f, seed + step, color);
                ActParts.Star(b, Vector2.zero, size * 0.92f, seed + step + 31, ActParts.Ink);
                ActParts.Star(b, Vector2.zero, size * 0.7f, seed + step + 57, Color.white);
            }
            for (int i = 0; i < 2; i++)
            {
                float p = UiEase.Span(t, i * 0.06f, 0.55f);
                float thin = 1f - p;
                if (p > 0f && thin > 0f)
                {
                    b.Ring(Vector2.zero, 60f + (i == 0 ? 760f : 520f) * UiEase.Expo(p), (i == 0 ? 70f : 26f) * thin * thin, i == 0 ? 6 : 4, 30f * p + i * 45f,
                        i == 0 ? color : Color.white);
                }
            }
        }

        /// <summary>「KO!」の文字が読める間（切れ始めるまで）の、文字の場所（描く座標）。円形ゲージの名前が、ここをよける。</summary>
        public bool TryGetWord(float width, Vector2 at, Vector2 inward, float t, out Rect word)
        {
            word = default;
            if (t < Land || t >= Cut)
            {
                return false;
            }
            Vector2 center = MiddleOfWord(width, at, inward.normalized, out float w);
            // 傾いている分と、少しずつ大きくなる分を含む。
            var size = new Vector2(w * 1.06f + Size * 0.36f, Size * 1.08f + w * 0.17f);
            word = new Rect(center - size * 0.5f, size);
            return true;
        }

        // 文字の真ん中（画面に収まる所）と幅。
        private Vector2 MiddleOfWord(float width, Vector2 at, Vector2 along, out float w)
        {
            w = ShapeBrush.Width(Word, Size, 0.02f);
            float limitX = width * 0.5f - w * 0.5f - 60f;
            return new Vector2(Mathf.Clamp(at.x + along.x * 270f, -limitX, limitX), Mathf.Clamp(at.y + along.y * 210f, Bars - 400f, 400f - Bars));
        }

        // 「KO!」。端から内側へ叩きつけられ、少し大きくなり続けて、斜めに 2 つに切れて離れる。
        private void Letters(ShapeBrush b, float width, Vector2 at, Vector2 along, float t, Color color)
        {
            if (t < Land)
            {
                return;
            }
            Vector2 center = MiddleOfWord(width, at, along, out _);
            float tilt = at.x > 0f ? Tilt : -Tilt;
            float split = UiEase.InQuint(UiEase.Span(t, Cut, 0.3f));
            ShapeBrush.Layout(Word, Size, 0.5f, 0.02f, _lefts);
            for (int half = -1; half <= 1; half += 2)
            {
                b.Save();
                b.Move(center.x, center.y);
                b.Rotate(tilt);
                b.Scale(1f + 0.09f * UiEase.Span(t, 0.15f, 0.6f));
                b.Lean(0.16f);
                b.Move(half * split * 420f, half * split * 46f);
                if (split > 0f)
                {
                    b.Scale(1f, 1f - 0.75f * split);
                    b.ClipHalf(Vector2.zero, new Vector2(0.18f * half, half));
                }
                else if (half > 0)
                {
                    b.Restore();
                    break;
                }
                for (int pass = 0; pass < 3; pass++)
                {
                    for (int i = 0; i < Word.Length; i++)
                    {
                        GlyphShapes.Glyph glyph = GlyphShapes.Black.Find(Word[i]);
                        float p = UiEase.Expo(UiEase.Span(t, Land + i * 0.03f, 0.2f));
                        if (p <= 0f)
                        {
                            continue;
                        }
                        float middle = (glyph.Left + glyph.Right) * 0.5f * Size;
                        b.Save();
                        b.Move(_lefts[i] + middle - along.x * 220f * (1f - p), -along.y * 220f * (1f - p));
                        b.Rotate((1f - p) * (i - 1) * 24f);
                        b.Scale(Mathf.Lerp(2.6f, 1f, p));
                        float shadow = pass == 0 ? 9f * p : 0f;
                        b.Move(-middle + shadow, -Size * 0.5f - shadow);
                        if (pass == 1)
                        {
                            b.LetterOutline(Word[i], Size, 20f, ActParts.Ink);
                        }
                        else
                        {
                            b.Letter(Word[i], Size, pass == 0 ? color : Color.white);
                        }
                        b.Restore();
                    }
                }
                b.Restore();
            }
        }
    }
}
