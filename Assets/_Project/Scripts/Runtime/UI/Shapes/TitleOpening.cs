using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// ゲームを始めたときのタイトルの演出（docs/15 6.80）。タイトルの曲の前奏（最初の小節の頭から 12 拍。約 6.6 秒）に合わせて、AIRERAGE の
    /// 8 文字を 1 文字ずつ画面いっぱいの図形で見せ、ワイヤーが文字を縫ってアンカーにつながった瞬間（12 拍目。曲の本編の頭）に、窓が開いて
    /// タイトルの画面になる。
    /// - 時刻は拍（0 が最初の小節の頭）。画面の切り替わり・着地は、曲の強い音の拍に置く（<see cref="Cuts"/>。強い音の場所は listen.py で測った）。
    /// - 状態を持たず、拍だけから 1 枚を描く。だから、途中から見せても、曲と少しずれても、同じ拍なら同じ絵になる。
    /// - 座標は、画面の真ん中が原点、高さが 1080（上が正）。最後のロゴの位置と大きさ（<see cref="Placement"/>）は、呼ぶ側が渡す。
    /// 前半の AIR は空の色（紺・水色・白）で滑らかに、後半の RAGE は熱の色（橙・赤・黒）で鋭く動かす。
    /// </summary>
    public sealed class TitleOpening
    {
        /// <summary>最後に落ち着くロゴの場所（ロゴの範囲の真ん中の位置と、ロゴの座標 1 あたりの長さ）。</summary>
        public struct Placement
        {
            public Vector2 Center;
            public float Scale;

            public Placement(Vector2 center, float scale)
            {
                Center = center;
                Scale = scale;
            }
        }

        /// <summary>文字ごとの場面の始まり（拍）。A・I・R・E・R・A・G・E の順。</summary>
        public static readonly float[] Cuts = { 0f, 1f, 1.75f, 3f, 3.75f, 4.5f, 5f, 6f };

        /// <summary>全部の文字がそろって出る拍（前奏でいちばん低い音が鳴る所）、色が入れ替わる拍、ワイヤーが走り出す拍。</summary>
        public const float WordAt = 7.25f;
        public const float SwapAt = 8f;
        public const float WireAt = 9f;

        /// <summary>ワイヤーが角（1〜5）とアンカー（6）に着く拍。</summary>
        public static readonly float[] Arrivals = { 9.25f, 9.75f, 10.5f, 11f, 11.5f, 12f };

        /// <summary>アンカーにつながって窓が開き始める拍（曲の本編の頭）と、演出が終わる拍。</summary>
        public const float ConnectAt = 12f;
        public const float EndAt = 14.5f;

        /// <summary>ロゴの後ろの帯と、「PRESS ANY BUTTON」が出始める拍（<see cref="TitleIdle"/>）。</summary>
        public const float BandAt = 12.2f;
        public const float PromptAt = 13f;

        /// <summary>最初の拍より、これだけ前から動き始める（拍）。</summary>
        public const float Lead = 0.9f;

        private const float Lean = 0.325f;
        private const float Half = 540f;

        private static readonly Color Navy = new Color(0.035f, 0.062f, 0.165f);
        private static readonly Color Blue = new Color(0.07f, 0.24f, 0.72f);
        private static readonly Color Cyan = new Color(0.22f, 0.78f, 1f);
        private static readonly Color White = new Color(0.97f, 0.985f, 1f);
        private static readonly Color Orange = new Color(1f, 0.47f, 0.07f);
        private static readonly Color Red = new Color(0.9f, 0.1f, 0.15f);
        private static readonly Color Black = new Color(0.045f, 0.04f, 0.055f);
        private static readonly Color Yellow = new Color(1f, 0.84f, 0.2f);
        // まだワイヤーが通っていない文字。
        private static readonly Color Asleep = new Color(0.1f, 0.2f, 0.42f);

        private readonly List<Vector2> _wire = new List<Vector2>();
        private ShapeBrush _b;
        private TitleLetters _letters;
        private float _width;
        private bool _flash;

        /// <summary>
        /// 後ろの面（文字の場面・ロゴの後ろの地・開いていく窓）を描く。beat が EndAt を過ぎたら何も描かない。flash が false なら、1〜2 コマの
        /// 色の反転を入れない（オプションの「光の点滅を弱める」）。
        /// </summary>
        public void PaintStage(ShapeBrush brush, float width, float beat, Placement logo, bool flash)
        {
            Use(brush, width, flash);
            if (beat < WordAt)
            {
                Letters(beat);
            }
            else if (beat < ConnectAt)
            {
                Word(beat, logo);
            }
            else if (beat < EndAt)
            {
                Window(beat, logo);
            }
        }

        private void Use(ShapeBrush brush, float width, bool flash)
        {
            if (_b != brush)
            {
                _b = brush;
                _letters = new TitleLetters(brush);
            }
            _width = width;
            _flash = flash;
        }

        // ---- 1 文字ずつの場面 ----

        private delegate void Scene(float t);

        // 場面の並び: 今の場面の上に、次の場面が拍の直前に滑り込む（境目は斜め。着くのがちょうど拍）。
        private void Letters(float beat)
        {
            int now = 0;
            while (now + 1 < Cuts.Length && beat >= Cuts[now + 1])
            {
                now++;
            }
            Paint(now, beat - Cuts[now]);
            if (now + 1 < Cuts.Length)
            {
                float p = UiEase.Span(beat, Cuts[now + 1] - Wipe(now + 1), Wipe(now + 1));
                if (p > 0f)
                {
                    // 出だしは遅く、着く直前がいちばん速い。
                    Enter(now + 1, UiEase.InCubic(p) * 0.35f + UiEase.Sweep(p) * 0.65f, beat - Cuts[now + 1]);
                }
            }
        }

        // 次の場面が滑り込む時間（拍）。
        private static float Wipe(int scene) => scene == 5 ? 0.18f : scene == 4 ? 0.12f : 0.26f;

        // 場面 scene を、境目が p まで進んだ所の内側だけに描く。
        private void Enter(int scene, float p, float t)
        {
            _b.Save();
            float reach = _width * 0.5f + Half * Lean + 20f;
            switch (scene)
            {
                case 1:
                    // 上から落ちてくる。
                    _b.ClipHalf(new Vector2(0f, Mathf.Lerp(Half + 200f, -Half - 200f, p)), new Vector2(-0.12f, 1f));
                    _b.Move(0f, 900f * (1f - p));
                    break;
                case 3:
                case 7:
                    // 左から払う。
                    _b.ClipHalf(new Vector2(Mathf.Lerp(-reach, reach, p), 0f), new Vector2(-1f, Lean));
                    _b.Move(-700f * (1f - p), 0f);
                    break;
                case 4:
                    // 手前から叩きつける（境目はない。地の色は前の場面の帯と同じ）。
                    break;
                case 5:
                    // 真ん中から菱形に開く。
                    _b.ClipRegular(Vector2.zero, Mathf.Lerp(0f, reach * 1.6f, p), 4, 90f);
                    break;
                default:
                    // 右から押してくる。
                    _b.ClipHalf(new Vector2(Mathf.Lerp(reach, -reach, p), 0f), new Vector2(1f, -Lean));
                    _b.Move(700f * (1f - p), 0f);
                    break;
            }
            Paint(scene, t);
            _b.Restore();
        }

        private void Paint(int scene, float t)
        {
            switch (scene)
            {
                case 0:
                    SceneA(t);
                    break;
                case 1:
                    SceneI(t);
                    break;
                case 2:
                    SceneR(t);
                    break;
                case 3:
                    SceneE(t);
                    break;
                case 4:
                    SceneRage(t);
                    break;
                case 5:
                    SceneSpear(t);
                    break;
                case 6:
                    SceneG(t);
                    break;
                default:
                    SceneSlash(t);
                    break;
            }
        }

        private void Fill(Color color) => _b.Rect(0f, 0f, _width + 1600f, Half * 2f + 1600f, color);

        // 着いた瞬間から少しだけ寄っていて、すぐに戻り、その後もゆっくり動き続ける。
        private void Punch(float t, float strength)
        {
            float back = t <= 0f ? 1f + strength : 1f + strength * (1f - UiEase.Expo(t / 0.5f));
            _b.Scale(back + 0.03f * Mathf.Max(0f, t));
        }

        // A: 小さな菱形が息を吸い、最初の拍で 2 本の脚がぶつかって A になる。内側から空の色が立ち上がる。
        private void SceneA(float t)
        {
            Fill(Navy);
            Marks(t + Lead, Color.Lerp(Navy, Cyan, 0.4f));
            float intro = UiEase.Expo(UiEase.Span(t, -Lead, 0.5f));
            float line = UiEase.Sweep(UiEase.Span(t, -Lead + 0.12f, 0.6f));
            if (t < 0f)
            {
                _b.Line(new Vector2(-_width * 0.6f * line, 60f), new Vector2(_width * 0.6f * line, 60f), 3f, Cyan);
                _b.Line(new Vector2(0f, 60f - 700f * line), new Vector2(0f, 60f + 700f * line), 3f, Cyan);
                float inhale = 1f - 0.75f * UiEase.InCubic(UiEase.Span(t, -0.3f, 0.3f));
                _b.Diamond(new Vector2(0f, 60f), 34f * intro * inhale, White);
                _b.Ring(new Vector2(0f, 60f), 90f * intro * inhale, 5f, 4, 90f, White);
            }
            _b.Save();
            Punch(t, 0.42f);
            if (t >= 0f)
            {
                // ぶつかった衝撃: 頂から広がる菱形の輪。
                for (int i = 0; i < 3; i++)
                {
                    float p = UiEase.Span(t, i * 0.09f, 0.8f);
                    if (p > 0f && p < 1f)
                    {
                        _b.Ring(new Vector2(0f, 360f), 60f + 1500f * UiEase.Expo(p), 46f * (1f - p) * (1f - i * 0.25f), 4, 90f, i == 1 ? White : Cyan);
                    }
                }
            }
            // 左右へ広がる、縁だけの A の残像。
            for (int i = 3; i >= 1; i--)
            {
                float p = UiEase.Glide(UiEase.Span(t, 0.04f * i, 0.7f));
                if (p <= 0f)
                {
                    continue;
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    _b.Save();
                    _b.Move(side * (90f + 215f * i) * p, 0f);
                    _b.Scale(7.6f * (1f - 0.09f * i));
                    Outline(new[] { new Vector2(-43f, -50f), new Vector2(-6.4f, 50f), new Vector2(6.4f, 50f), new Vector2(43f, -50f) }, false, 0.75f, Color.Lerp(Navy, Cyan, 0.95f - 0.24f * i));
                    _b.Restore();
                }
            }
            float rise = UiEase.Glide(UiEase.Span(t, 0.03f, 0.42f));
            if (rise > 0f)
            {
                // A の内側の三角。
                _b.Save();
                _b.ClipHalf(new Vector2(0f, -400f + 760f * rise), Vector2.down);
                _b.Triangle(new Vector2(-250f, -380f), new Vector2(250f, -380f), new Vector2(0f, 250f), Cyan);
                _b.Restore();
            }
            float close = 1f - UiEase.InQuint(UiEase.Span(t, -0.34f, 0.34f));
            float squash = t < 0f ? 1f : 0.9f + 0.1f * UiEase.Spring(t / 0.7f, 3f, 5f);
            _b.Save();
            _b.Scale(2f - squash, squash);
            for (int side = -1; side <= 1; side += 2)
            {
                _b.Save();
                _b.Move(side * 520f * close, -900f * close);
                _b.Scale(7.6f, -7.6f);
                _b.Move(-(TitleLogoShape.Left(0) + TitleLogoShape.Width(0) * 0.5f), -TitleLogoShape.Cap * 0.5f);
                _letters.Leg(0, 19f, 1f, side > 0, White);
                _b.Restore();
            }
            _b.Restore();
            _b.Restore();
        }

        private void Outline(Vector2[] points, bool closed, float width, Color color) => _b.Polyline(points, points.Length, closed, width, color);

        // 方眼の印（＋）。真ん中から外へ順に出る。
        private void Marks(float t, Color color)
        {
            const float Step = 240f;
            int columns = Mathf.CeilToInt(_width / Step / 2f);
            for (int j = -2; j <= 2; j++)
            {
                for (int i = -columns; i <= columns; i++)
                {
                    float far = Mathf.Sqrt(i * i + j * j);
                    float p = UiEase.Expo(UiEase.Span(t, 0.1f + far * 0.05f, 0.5f));
                    if (p <= 0f)
                    {
                        continue;
                    }
                    var at = new Vector2(i * Step, j * Step);
                    _b.Rect(at.x, at.y, 26f * p, 3f, color);
                    _b.Rect(at.x, at.y, 3f, 26f * p, color);
                }
            }
        }

        // I: 上から落ちてきた太い柱が、着いた勢いで細くなって I になる。後ろを風の線が流れる。
        private void SceneI(float t)
        {
            Fill(Cyan);
            float wind = UiEase.Expo(UiEase.Span(t, -0.1f, 0.8f)) * 0.8f + 0.35f * Mathf.Max(0f, t + 0.1f);
            for (int i = 0; i < 18; i++)
            {
                float y = Half - (i + 0.5f) * (Half * 2f / 18f);
                float length = 240f + 760f * Noise(i, 2);
                float round = _width + length + 400f;
                float x = _width * 0.5f + length - Mathf.Repeat(round * (wind * (0.6f + 0.7f * Noise(i, 1)) + Noise(i, 3)), round);
                float grown = UiEase.Expo(UiEase.Span(t, -0.15f + 0.1f * Noise(i, 5), 0.4f));
                _b.Slant(x, y, length * grown, 8f + 26f * Noise(i, 4), Lean, i % 3 == 0 ? White : i % 3 == 1 ? Blue : Color.Lerp(Cyan, White, 0.45f));
            }
            float land = UiEase.Expo(UiEase.Span(t, 0f, 0.45f));
            float top = Mathf.Lerp(Half + 900f, 400f, land);
            float wide = t < 0f ? 470f : Mathf.LerpUnclamped(470f, 168f, UiEase.OutBack(UiEase.Span(t, 0f, 0.36f), 2.4f));
            const float Bottom = -400f;
            _b.Save();
            Punch(t, 0.06f);
            // 着いた後、風に切られて 5 つに分かれ、互い違いにずれる。
            float cut = UiEase.Flick(UiEase.Span(t, 0.26f, 0.4f));
            const int Slices = 5;
            for (int i = 0; i < Slices; i++)
            {
                float y0 = Mathf.Lerp(Bottom, top, i / (float)Slices);
                float y1 = Mathf.Lerp(Bottom, top, (i + 1) / (float)Slices);
                float push = ((i & 1) == 0 ? 1f : -1f) * (38f + 34f * Noise(i, 6)) * cut;
                _b.Rect(push + 24f, (y0 + y1) * 0.5f - 24f, wide, y1 - y0, Blue);
            }
            for (int i = 0; i < Slices; i++)
            {
                float y0 = Mathf.Lerp(Bottom, top, i / (float)Slices);
                float y1 = Mathf.Lerp(Bottom, top, (i + 1) / (float)Slices);
                float push = ((i & 1) == 0 ? 1f : -1f) * (38f + 34f * Noise(i, 6)) * cut;
                _b.Rect(push, (y0 + y1) * 0.5f, wide, y1 - y0 + (cut > 0f ? 0f : 0.5f), White);
            }
            if (t >= 0f)
            {
                float p = UiEase.Span(t, 0f, 0.6f);
                // 着いた所から左右へ払う線。
                float s = UiEase.Expo(p);
                _b.Rect(-90f - 620f * s, Bottom, 900f * (1f - p), 16f * (1f - p), White);
                _b.Rect(90f + 620f * s, Bottom, 900f * (1f - p), 16f * (1f - p), White);
            }
            _b.Restore();
        }

        // R: 1 本の線が R を書き、最後に脚を蹴り出す。後ろに丸と、半拍ごとに回る輪。
        private void SceneR(float t)
        {
            Fill(White);
            _b.Save();
            Punch(t, 0.05f);
            float disc = UiEase.Expo(UiEase.Span(t, 0f, 0.7f));
            _b.Regular(new Vector2(210f, 90f), 400f * disc, 96, 0f, Cyan);
            float turn = UiEase.Flick(UiEase.Span(t, 0.12f, 0.5f)) * 90f + UiEase.Flick(UiEase.Span(t, 0.62f, 0.5f)) * 90f;
            if (disc > 0.05f)
            {
                _b.Arc(new Vector2(210f, 90f), 470f * disc, 34f * disc, 20f + turn, 120f, 40, Blue);
                _b.Arc(new Vector2(210f, 90f), 470f * disc, 34f * disc, 200f + turn, 60f, 22, Navy);
            }
            _b.Dots(new Rect(-_width * 0.5f - 60f, -Half - 60f, 760f, 560f), 58f,
                p => 24f * Mathf.Clamp01(1.15f - p.x - p.y * 0.8f) * UiEase.Glide(UiEase.Span(t, 0.05f + p.x * 0.35f, 0.5f)), Blue);
            float write = UiEase.Glide(UiEase.Span(t, -0.12f, 0.5f)) * 0.75f;
            _b.Save();
            _b.Scale(7.6f, -7.6f);
            _b.Move(-(TitleLogoShape.Left(2) + TitleLogoShape.Width(2) * 0.5f), -TitleLogoShape.Cap * 0.5f);
            _letters.Draw(2, 19f, write, Navy);
            float kick = UiEase.Span(t, 0.36f, 0.34f);
            _letters.Kick(2, 19f, UiEase.Expo(kick), 0f, Navy);
            _b.Restore();
            _b.Restore();
        }

        // E（前半と後半のつなぎ）: 3 本の帯が払って E になり、次の拍で帯が太って画面を埋め、空の色から熱の色へ変わる。
        private void SceneE(float t)
        {
            Fill(Blue);
            float grow = UiEase.Sweep(UiEase.Span(t, 0.3f, 0.34f));
            const float S = 7.6f;
            float center = TitleLogoShape.Left(3) + TitleLogoShape.Width(3) * 0.5f;
            for (int bar = 0; bar < 3; bar++)
            {
                TitleLetters.BarSpan(3, bar, 21f, out float y0, out float y1, out float left0, out float left1, out float right);
                float land = UiEase.Expo(UiEase.Span(t, bar * 0.07f, 0.4f));
                float tail = Mathf.Lerp(-_width, (left0 - center) * S, land);
                float tail1 = Mathf.Lerp(-_width, (left1 - center) * S, land);
                float head = (right - center) * S;
                float top = Mathf.Lerp((50f - y0) * S, Half - bar * 360f, grow);
                float bottom = Mathf.Lerp((50f - y1) * S, Half - (bar + 1) * 360f, grow);
                _b.Quad(new Vector2(tail, top), new Vector2(tail1, bottom), new Vector2(head, bottom), new Vector2(head, top), bar == 1 ? Cyan : White);
                // 熱の色の帯が、横線を追い越して画面を埋める（前半と後半のつなぎ）。
                float run = UiEase.Sweep(UiEase.Span(t, 0.28f + bar * 0.045f, 0.33f));
                if (run > 0f)
                {
                    float reach = _width * 0.5f + 160f;
                    float front = Mathf.Lerp(-reach, reach, run);
                    _b.Quad(new Vector2(-reach - 200f, top), new Vector2(-reach - 200f, bottom), new Vector2(front - 60f, bottom), new Vector2(front + 60f, top), Heat[bar]);
                }
            }
        }

        private static readonly Color[] Heat = { Orange, Red, Orange };

        // R（RAGE）: 熱の色。大きな R が手前から叩きつけられ、破片が飛ぶ。後ろを黒い帯が払う。
        private void SceneRage(float t)
        {
            bool inverted = _flash && t >= 0f && t < 0.06f;
            Color ground = inverted ? Black : Orange;
            Color ink = inverted ? Orange : Black;
            Fill(ground);
            // 前の場面の 3 本の帯の続き: 真ん中の赤い帯が、拍と同時に細くなって消える。
            float seam = 360f * (1f - UiEase.Expo(UiEase.Span(t, 0f, 0.3f)));
            if (!inverted && seam > 1f)
            {
                _b.Rect(0f, 0f, _width + 1600f, seam, Red);
            }
            float slide = UiEase.Expo(UiEase.Span(t, 0f, 0.9f));
            for (int i = 0; i < 5; i++)
            {
                float x = -_width * 0.75f + i * 430f + 900f * (1f - slide) + 60f * t;
                _b.Slant(x, 0f, 60f + 110f * Noise(i, 7), 1300f, 0.62f, Color.Lerp(ground, Red, 0.55f));
            }
            _b.Save();
            Punch(t, 0.16f);
            Shards(new Vector2(150f, -300f), t, 14, 11, White, Red);
            float slam = t < 0f ? 1f + 7f * (1f - UiEase.InCubic(UiEase.Span(t, -0.2f, 0.2f))) : 1f;
            float tilt = -8f * (1f - UiEase.Expo(UiEase.Span(t, 0f, 0.5f)));
            _letters.At(4, new Vector2(24f, -24f), 760f * slam, 23f, 1f, White, tilt);
            _letters.At(4, Vector2.zero, 760f * slam, 23f, 1f, ink, tilt);
            _b.Restore();
        }

        // 鋭い三角の破片。center から外へ飛び、回りながら小さくなる。
        private void Shards(Vector2 center, float t, int count, int seed, Color a, Color b)
        {
            if (t < 0f)
            {
                return;
            }
            for (int i = 0; i < count; i++)
            {
                float p = UiEase.Span(t, 0f, 0.75f + 0.5f * Noise(i, seed));
                if (p >= 1f)
                {
                    continue;
                }
                float angle = 360f * (i + Noise(i, seed + 1) * 0.8f) / count;
                Vector2 way = ShapeBrush.Direction(angle);
                float far = 260f + 900f * Noise(i, seed + 2);
                _b.Save();
                _b.Move(center + way * (60f + far * UiEase.Expo(p)));
                _b.Rotate(angle + 240f * (Noise(i, seed + 3) - 0.5f) * p);
                float s = (50f + 110f * Noise(i, seed + 4)) * (1f - p * p);
                _b.Triangle(new Vector2(s * 1.7f, 0f), new Vector2(-s * 0.5f, s * 0.42f), new Vector2(-s * 0.7f, -s * 0.3f), (i & 1) == 0 ? a : b);
                _b.Restore();
            }
        }

        // A（槍）: 三角の輪が奥から次々に迫り、A が槍のように突き上がる。
        private void SceneSpear(float t)
        {
            Fill(Black);
            for (int i = 0; i < 6; i++)
            {
                float depth = Mathf.Repeat(i / 6f + t * 0.8f, 1f);
                float size = 420f * Mathf.Exp(depth * 2.1f);
                _b.Ring(new Vector2(0f, -40f - size * 0.12f), size, 16f + size * 0.07f, 3, 90f, (i & 1) == 0 ? Red : Color.Lerp(Black, Red, 0.45f));
            }
            _b.Save();
            Punch(t, 0.05f);
            float thrust = UiEase.Expo(UiEase.Span(t, -0.06f, 0.36f));
            _letters.At(5, new Vector2(0f, -620f * (1f - thrust) - 20f), 800f, 21f, 1f, White);
            _b.Restore();
        }

        // G: 1 本の線が渦を巻いて G を書く。後ろに網点と、半拍で回る四角い輪。
        private void SceneG(float t)
        {
            Fill(Red);
            _b.Dots(new Rect(-_width * 0.5f - 40f, -Half - 40f, _width + 80f, 620f), 64f,
                p => 40f * Mathf.Clamp01(1f - p.y * 1.25f) * UiEase.Glide(UiEase.Span(t, Mathf.Abs(p.x - 0.5f) * 0.5f, 0.6f)), Color.Lerp(Red, Black, 0.75f));
            _b.Save();
            Punch(t, 0.08f);
            float spin = UiEase.Flick(UiEase.Span(t, 0.08f, 0.5f)) * 90f + UiEase.Flick(UiEase.Span(t, 0.5f, 0.5f)) * 90f;
            float open = UiEase.Expo(UiEase.Span(t, 0f, 0.6f));
            _b.Ring(Vector2.zero, 640f * open, 26f, 4, spin, Orange);
            _b.Ring(Vector2.zero, 720f * open, 8f, 4, -spin, White);
            float turn = -110f * (1f - UiEase.Expo(UiEase.Span(t, -0.1f, 0.6f)));
            float write = UiEase.Glide(UiEase.Span(t, -0.12f, 0.55f));
            _letters.At(6, Vector2.zero, 720f, 21f, write, White, turn);
            _b.Restore();
        }

        // E（最後の文字）: 3 本の斬撃が画面を切り、切り口から E の横線が出る。終わりに画面が上下から閉じて、細い線になる。
        private void SceneSlash(float t)
        {
            float slip0 = UiEase.Expo(UiEase.Span(t, SlashAt(0) + 0.06f, 0.5f)) + 0.35f * Mathf.Max(0f, t - 0.2f);
            float slip1 = UiEase.Expo(UiEase.Span(t, SlashAt(1) + 0.06f, 0.5f)) + 0.35f * Mathf.Max(0f, t - 0.45f);
            SlashGround(t, White, Black, -46f * slip0);
            // 斬撃の線で画面が帯に分かれ、帯ごとに色が入れ替わって、斬撃の向きに沿って互い違いにずれる。
            for (int cut = 0; cut < 3; cut++)
            {
                float run = UiEase.Expo(UiEase.Span(t, SlashAt(cut) - 0.03f, 0.3f));
                if (run <= 0f || cut == 2)
                {
                    continue;
                }
                _b.Save();
                // この斬撃より下、次の斬撃より上（次がまだなら下まで全部）の帯。斬撃の先が通った所まで。
                _b.ClipHalf(new Vector2(0f, SlashY(cut)), new Vector2(SlashSlope, -1f));
                float next = UiEase.Expo(UiEase.Span(t, SlashAt(cut + 1) - 0.03f, 0.3f));
                _b.ClipHalf(new Vector2(0f, Mathf.Lerp(-Half - 700f, SlashY(cut + 1), next)), new Vector2(-SlashSlope, 1f));
                _b.ClipHalf(new Vector2(Mathf.Lerp(-_width * 0.62f, _width * 0.62f, run), 0f), new Vector2(-1f, -SlashSlope));
                SlashGround(t, cut == 0 ? Red : White, cut == 0 ? White : Red, cut == 0 ? 46f * slip0 : 46f * slip0 - 104f * slip1);
                _b.Restore();
            }
            for (int cut = 0; cut < 3; cut++)
            {
                // 斬撃: 細長い菱形が一瞬で走り、線になって残る。
                float p = UiEase.Span(t, SlashAt(cut) - 0.05f, 0.42f);
                if (p <= 0f)
                {
                    continue;
                }
                float reach = _width * 0.6f;
                var from = new Vector2(-reach, SlashY(cut) - reach * SlashSlope);
                var to = new Vector2(reach, SlashY(cut) + reach * SlashSlope);
                Vector2 tip = Vector2.Lerp(from, to, UiEase.Expo(p));
                Vector2 middle = Vector2.Lerp(from, tip, 0.62f);
                float thick = 6f + 84f * (1f - UiEase.OutCubic(p));
                Vector2 side = new Vector2(-(to - from).y, (to - from).x).normalized * thick * 0.5f;
                _b.Quad(from, middle - side, tip, middle + side, Black);
            }
            float shut = UiEase.InCubic(UiEase.Span(t, 0.78f, 0.44f));
            if (shut > 0f)
            {
                float gap = Mathf.Lerp(Half + 260f, 5f, shut);
                _b.Slant(0f, gap + 700f, _width + 900f, 1400f, 0f, Black);
                _b.Slant(0f, -gap - 700f, _width + 900f, 1400f, 0f, Black);
            }
        }

        private const float SlashSlope = 0.24f;

        private static float SlashAt(int cut) => cut * 0.25f;

        private static float SlashY(int cut) => cut == 0 ? 190f : cut == 1 ? -190f : -Half - 900f;

        // 最後の E の地と文字（帯ごとに色を変えて、重ねて描く）。
        private void SlashGround(float t, Color ground, Color ink, float slip)
        {
            Fill(ground);
            _b.Save();
            _b.Move(slip, slip * SlashSlope);
            Punch(t, 0.12f);
            _b.Scale(8.4f, -8.4f);
            _b.Move(-(TitleLogoShape.Left(7) + TitleLogoShape.Width(7) * 0.5f), -TitleLogoShape.Cap * 0.5f);
            for (int bar = 0; bar < 3; bar++)
            {
                _letters.Bar(7, bar, 22f, 0f, UiEase.Expo(UiEase.Span(t, bar * 0.06f, 0.4f)), ink);
            }
            _b.Restore();
        }

        // ---- 全部の文字とワイヤー ----

        // 文字の全体の見せ方（ロゴの座標のどこを、画面のどこに、どの大きさで置くか）。
        private struct View
        {
            public Vector2 Focus;
            public Vector2 At;
            public float Zoom;
        }

        private void Apply(View view)
        {
            _b.Move(view.At);
            _b.Scale(view.Zoom, -view.Zoom);
            _b.Move(-view.Focus);
        }

        private void Word(float beat, Placement logo)
        {
            float t = beat - WordAt;
            if (beat < SwapAt + 0.86f)
            {
                Split(beat, t);
            }
            float cover = UiEase.Sweep(UiEase.Span(beat, SwapAt + 0.42f, 0.44f));
            if (cover >= 1f)
            {
                WireScene(beat, logo);
            }
            else if (cover > 0f)
            {
                // 両側から紺の面が閉じて、ワイヤーの場面へ。
                float reach = _width * 0.5f + Half * Lean + 40f;
                for (int side = -1; side <= 1; side += 2)
                {
                    _b.Save();
                    _b.ClipHalf(new Vector2(side * Mathf.Lerp(reach, 0f, cover), 0f), new Vector2(side, -side * Lean));
                    WireScene(beat, logo);
                    _b.Restore();
                }
            }
        }

        // 全部の文字: 空の色と熱の色が、真ん中の E を境に分かれる。次の拍で色が入れ替わる。
        private void Split(float beat, float t)
        {
            bool swapped = beat >= SwapAt;
            bool inverted = _flash && t < 0.07f;
            float since = swapped ? beat - SwapAt : t;
            Color airGround = swapped ? Navy : Cyan;
            Color airInk = swapped ? Cyan : White;
            Color rageGround = swapped ? Black : Orange;
            Color rageInk = swapped ? Orange : Black;
            if (inverted)
            {
                airGround = White;
                airInk = Black;
                rageGround = White;
                rageInk = Black;
            }
            float zoom = 2.05f * (swapped ? 1.06f - 0.06f * UiEase.Expo(since / 0.5f) + 0.02f * since : 1f + 0.9f * (1f - UiEase.Expo(t / 0.5f)) + 0.02f * t);
            float weight = swapped ? 17f : Mathf.Lerp(30f, 17f, UiEase.Expo(t / 0.6f));
            // 分かれ目は、真ん中の E（4 文字目）を通る。
            float middle = TitleLogoShape.Left(3) + TitleLogoShape.Width(3) * 0.5f;
            float wordMiddle = TitleLogoShape.WordRight * 0.5f;
            float edge = (middle - wordMiddle) * zoom;
            for (int side = 0; side < 2; side++)
            {
                _b.Save();
                _b.ClipHalf(new Vector2(edge, 0f), side == 0 ? new Vector2(-1f, Lean) : new Vector2(1f, -Lean));
                Fill(side == 0 ? airGround : rageGround);
                Color echo = Color.Lerp(side == 0 ? airGround : rageGround, side == 0 ? airInk : rageInk, 0.28f);
                // 上下の行は、縁だけの文字が左右へ流れる。
                for (int row = -2; row <= 2; row++)
                {
                    if (row == 0)
                    {
                        continue;
                    }
                    float way = (row & 1) == 0 ? 1f : -1f;
                    float x = way * (420f * (1f - UiEase.Expo(since / 0.7f)) + 70f * beat) + (row & 1) * 160f;
                    _b.TextOutline(side == 0 ? "AIR AIR AIR AIR AIR AIR" : "RAGE RAGE RAGE RAGE RAGE", x, row * 215f - 70f, 140f, 0.5f, 4f, echo, 0.06f);
                }
                _b.Save();
                _b.Scale(zoom, -zoom);
                _b.Move(-wordMiddle, -TitleLogoShape.Cap * 0.5f);
                for (int i = 0; i < TitleLogoShape.LetterCount; i++)
                {
                    _letters.Draw(i, weight, 1f, side == 0 ? airInk : rageInk);
                }
                _b.Restore();
                _b.Restore();
            }
            // 分かれ目の線。
            float line = UiEase.Expo(UiEase.Span(since, 0f, 0.4f));
            _b.Save();
            _b.Move(edge, 0f);
            _b.Lean(Lean);
            _b.Rect(0f, 0f, 14f + 60f * (1f - line), 1200f, White);
            _b.Restore();
        }

        // ワイヤーの場面: 文字を縫って走るワイヤーの先をカメラが追い、最後に引いて、ロゴの場所に収まる。
        private void WireScene(float beat, Placement logo)
        {
            Fill(Navy);
            View view = Camera(beat, logo);
            // 奥の印は、カメラの動きの一部だけ動く（奥行き）。
            _b.Save();
            _b.Move(-Mathf.Repeat((view.Focus.x * view.Zoom) * 0.35f, 240f), Mathf.Repeat(view.Focus.y * view.Zoom * 0.35f, 240f));
            Marks(9f, Color.Lerp(Navy, Cyan, 0.22f));
            _b.Restore();
            _b.Save();
            Apply(view);
            LogoAt(beat);
            _b.Restore();
        }

        // カメラ: ワイヤーの先を、前後の時刻の平均で滑らかに追う。
        private View Camera(float beat, Placement logo)
        {
            Vector2 focus = Vector2.zero;
            const int Samples = 12;
            for (int i = 0; i < Samples; i++)
            {
                focus += Tip(beat - 0.34f + 0.52f * i / (Samples - 1));
            }
            focus /= Samples;
            focus.y = Mathf.Lerp(focus.y, 50f, 0.35f);
            float close = Mathf.Lerp(5.4f, 4.3f, UiEase.Span(beat, WireAt - 0.5f, 3f));
            float pull = UiEase.Sweep(UiEase.Span(beat, 11.42f, ConnectAt - 11.42f));
            Rect bounds = TitleLogoShape.Bounds;
            return new View
            {
                Focus = Vector2.Lerp(focus, bounds.center, pull),
                At = Vector2.Lerp(new Vector2(-60f, 0f), logo.Center, pull),
                Zoom = Mathf.Exp(Mathf.Lerp(Mathf.Log(close), Mathf.Log(logo.Scale), pull)),
            };
        }

        /// <summary>beat 拍目のワイヤーの長さ（角ごとに、直線では速く、角で止まる）。</summary>
        public static float WireLength(float beat)
        {
            float start = WireAt;
            for (int k = 0; k < Arrivals.Length; k++)
            {
                if (beat < Arrivals[k])
                {
                    if (beat <= start)
                    {
                        return TitleLogoShape.WireLengthTo(k);
                    }
                    float p = (beat - start) / (Arrivals[k] - start);
                    return Mathf.Lerp(TitleLogoShape.WireLengthTo(k), TitleLogoShape.WireLengthTo(k + 1), UiEase.Sweep(p) * 0.45f + TitleLogoTimeline.OutQuart(p) * 0.55f);
                }
                start = Arrivals[k];
            }
            return TitleLogoShape.WireTotal;
        }

        // beat 拍目のワイヤーの先。
        private Vector2 Tip(float beat)
        {
            TitleLogoShape.WireUpTo(Mathf.Max(0.01f, WireLength(beat)), _wire);
            return _wire[_wire.Count - 1];
        }

        // ロゴ（文字・ワイヤー・アンカーの枠・先の菱形・角の輪）を、ロゴの座標で描く。
        private void LogoAt(float beat)
        {
            TitleLogoShape.WireUpTo(WireLength(beat), _wire);
            _b.Bevel(_wire, _wire.Count, TitleLogoShape.WireWidth, Cyan);
            // ワイヤーの先が通った所から、文字が白く起きる。
            float awake = _wire[_wire.Count - 1].x + 6f;
            for (int i = 0; i < TitleLogoShape.LetterCount; i++)
            {
                float left = TitleLogoShape.Left(i);
                float right = left + TitleLogoShape.Width(i);
                if (awake < right + 40f)
                {
                    _letters.Draw(i, TitleLogoShape.StrokeWidth, 1f, Asleep);
                }
                if (awake > left - 40f)
                {
                    _b.Save();
                    _b.ClipHalf(new Vector2(awake, TitleLogoShape.Cap * 0.5f), new Vector2(-1f, -Lean));
                    _letters.Draw(i, TitleLogoShape.StrokeWidth, 1f, White);
                    _b.Restore();
                }
            }
            Vector2 anchor = TitleLogoShape.AnchorCenter;
            float frame = UiEase.OutBack(UiEase.Span(beat, 10.6f, 0.5f), 2f);
            if (frame > 0f)
            {
                _b.Ring(anchor, TitleLogoShape.AnchorHalf * frame, TitleLogoShape.FrameWidth, 4, 90f, White);
            }
            for (int k = 0; k < Arrivals.Length - 1; k++)
            {
                float p = UiEase.Span(beat, Arrivals[k], 0.6f);
                if (p > 0f && p < 1f)
                {
                    _b.Ring(TitleLogoShape.WirePoint(k + 1), Mathf.Lerp(6f, 46f, UiEase.Expo(p)), 9f * (1f - p), 4, 90f, White);
                }
            }
            if (beat < ConnectAt)
            {
                Vector2 tip = _wire[_wire.Count - 1];
                float hold = UiEase.OutBack(UiEase.Span(beat, SwapAt + 0.6f, 0.4f), 2f);
                _b.Diamond(tip, 13f * hold, White);
                _b.Diamond(tip, 7f * hold, Cyan);
            }
        }

        // ---- 窓が開いて、タイトルの画面へ ----

        // つながった瞬間、アンカーを中心に菱形の窓が開き、後ろのステージが見える。紙吹雪のような小さな図形が散る。
        private void Window(float beat, Placement logo)
        {
            float t = beat - ConnectAt;
            Vector2 center = logo.Center + Flip(TitleLogoShape.AnchorCenter - TitleLogoShape.Bounds.center) * logo.Scale;
            float open = UiEase.Sweep(UiEase.Span(t, 0f, 0.95f));
            float far = _width + Half * 2f;
            float radius = Mathf.Lerp(TitleLogoShape.AnchorHalf * logo.Scale, far * 1.25f, open);
            if (open < 1f)
            {
                _b.Hole(center, radius, 4, 90f, far * 2f, Navy);
                _b.Ring(center, radius + 30f, 60f + 150f * open, 4, 90f, Cyan);
                _b.Ring(center, radius + 16f, 30f, 4, 90f, White);
            }
            float second = UiEase.Sweep(UiEase.Span(t, 0.1f, 1.1f));
            if (second > 0f && second < 1f)
            {
                _b.Ring(center, Mathf.Lerp(TitleLogoShape.AnchorHalf * logo.Scale, far, second), 26f * (1f - second), 4, 90f, White);
            }
            Confetti(center, t);
        }

        private static Vector2 Flip(Vector2 v) => new Vector2(v.x, -v.y);

        private void Confetti(Vector2 center, float t)
        {
            Color[] colors = { White, Cyan, Orange, White, Cyan, Yellow };
            for (int i = 0; i < 44; i++)
            {
                float life = 1.3f + 1.1f * Noise(i, 21);
                float p = UiEase.Span(t, 0f, life);
                if (p >= 1f)
                {
                    continue;
                }
                Vector2 way = ShapeBrush.Direction(360f * (i + Noise(i, 22)) / 44f);
                float far = 300f + 1500f * Noise(i, 23) * Noise(i, 24);
                Vector2 at = center + way * (40f + far * UiEase.Expo(p)) + new Vector2(0f, -120f * p * p);
                float s = (10f + 26f * Noise(i, 25)) * (1f - UiEase.InCubic(p));
                _b.Save();
                _b.Move(at);
                _b.Rotate(360f * Noise(i, 26) + 300f * (Noise(i, 27) - 0.5f) * t);
                switch (i % 3)
                {
                    case 0:
                        _b.Diamond(Vector2.zero, s, colors[i % colors.Length]);
                        break;
                    case 1:
                        _b.Triangle(new Vector2(s, 0f), new Vector2(-s * 0.7f, s * 0.8f), new Vector2(-s * 0.7f, -s * 0.8f), colors[i % colors.Length]);
                        break;
                    default:
                        _b.Rect(0f, 0f, s * 2.6f, s * 0.5f, colors[i % colors.Length]);
                        break;
                }
                _b.Restore();
            }
        }

        // 番号 i と種 seed から決まる、0〜1 のばらつき（いつも同じ値）。
        private static float Noise(int i, int seed)
        {
            uint h = (uint)(i * 374761393 + seed * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }
}
