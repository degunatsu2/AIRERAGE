using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// ゲームを始めたときのタイトルの演出（docs/15 6.82）。約 1 秒で終わる 1 つの流れ:
    /// 1. 水色と白の柱が上と下から交互に差し込み、AIRERAGE の 8 文字が 1 本に 1 文字ずつ、画面の幅いっぱいに並ぶ（A の横棒と E の縦線はまだない）。
    ///    文字とワイヤーは、水色の柱の上では白、白い柱の上では水色（1 本ごとに反転する）。
    /// 2. ワイヤーが左の外から一息で走り抜け、足りない線を埋めて文字を完成させ、アンカーに刺さる（<see cref="ConnectAt"/>）。
    /// 3. 刺さった瞬間に色が反転し、柱が上下に割れて後ろの空が開く。ロゴは縮んで、いつもの場所に落ち着く（<see cref="HandOffAt"/>）。
    /// - 色は、ロゴと同じ水色と白だけ（紺・青・オレンジが混ざると散らかって見えた。2026-12-31 のユーザーの要望）。
    /// - 曲には合わせない（2026-12-26 のユーザーの要望）。時刻は始まりからの秒。
    /// - 状態を持たず、時刻だけから 1 枚を描く。座標は、画面の真ん中が原点、高さが 1080（上が正）。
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

        /// <summary>最初の柱が動き出す時刻（秒）と、柱ごとの間、1 本が差し込む長さ。</summary>
        public const float RowAt = 0.05f;
        public const float RowStep = 0.03f;
        public const float RowSeconds = 0.26f;

        /// <summary>ワイヤーが走り出す時刻と、アンカーに刺さる時刻。</summary>
        public const float WireAt = 0.5f;
        public const float ConnectAt = 0.68f;

        /// <summary>ロゴが落ち着いて、ロゴの部品（TitleLogo）へ引き継ぐ時刻と、演出が終わる時刻。</summary>
        public const float HandOffAt = ConnectAt + 0.42f;
        public const float EndAt = ConnectAt + 0.8f;

        /// <summary>ロゴの後ろの帯と、「PRESS ANY BUTTON」が出始める時刻（<see cref="TitleIdle"/>）。</summary>
        public const float BandAt = ConnectAt + 0.16f;
        public const float PromptAt = ConnectAt + 0.42f;

        // 柱の数（8 文字とアンカー）。
        private const int Columns = 9;
        private const float Half = 540f;
        // 柱の縁の傾き（E の縦線＝ワイヤーの傾きと同じ）。
        private const float Lean = TitleLogoShape.Lean;
        // 反転を見せる長さ（秒。2 コマ）。
        private const float Invert = 0.034f;

        // 色: 白と、明るさの違う水色（海・水色・空）。
        private static readonly Color White = new Color(0.97f, 0.985f, 1f);
        private static readonly Color Sea = new Color(0.08f, 0.6f, 0.94f);
        private static readonly Color Cyan = new Color(0.14f, 0.7f, 1f);
        private static readonly Color Sky = new Color(0.36f, 0.81f, 1f);
        private static readonly Color Accent = new Color(0.22f, 0.78f, 1f);

        private readonly List<Vector2> _wire = new List<Vector2>(16);
        private ShapeBrush _b;
        private TitleLetters _letters;
        private TitleLogoPainter _logo;
        private float _width;
        private float _big;

        /// <summary>
        /// t 秒の 1 枚を描く。HandOffAt まではロゴも描き、そこからは後ろの開いていく柱だけ。EndAt を過ぎたら何も描かない。flash が false なら、
        /// 色の反転を入れない（オプションの「光の点滅を弱める」）。
        /// </summary>
        public void Paint(ShapeBrush brush, float width, float t, Placement logo, bool flash)
        {
            if (t >= EndAt)
            {
                return;
            }
            if (_b != brush)
            {
                _b = brush;
                _letters = new TitleLetters(brush);
                _logo = new TitleLogoPainter(brush);
            }
            _width = width;
            // 文字とアンカーが画面の幅いっぱいに並ぶ大きさ。
            _big = Mathf.Min(width / (TitleLogoShape.Bounds.width * 1.03f), 3.1f);
            if (t < ConnectAt)
            {
                _b.Rect(0f, 0f, width + 40f, Half * 2f + 40f, Sea);
                _b.Save();
                _b.Scale(Push(t));
                Row(t);
                Shot(t);
                _b.Restore();
                return;
            }
            float since = t - ConnectAt;
            Open(since);
            Burst(since, logo);
            if (since < Invert && flash)
            {
                Negative(since, logo);
            }
            else if (t < HandOffAt)
            {
                Settle(since, logo, White, Accent);
            }
        }

        // 止まって見えないように、並んだ後もゆっくり寄る（刺さるまで）。
        private static float Push(float t) => 1f + 0.045f * UiEase.Span(t, RowAt, ConnectAt - RowAt);

        // ---- 柱 ----

        // 柱 i の色（水色と白が交互。水色は 1 本おきに明るさを変える）と、その上に描く文字・ワイヤーの色。
        private static bool IsWhite(int i) => (i & 1) == 1;
        private static Color Tone(int i) => (i & 2) == 0 ? Cyan : Sky;
        private static Color FaceOf(int i) => IsWhite(i) ? White : Tone(i);
        private static Color InkOf(int i) => IsWhite(i) ? Cyan : White;

        // 柱 i の左の縁（真ん中の高さの x。ロゴの座標）。0 番は画面の左の外、最後の次は右の外。
        private float Edge(int i)
        {
            if (i <= 0)
            {
                return ToLogo(-_width * 0.5f - 400f);
            }
            if (i >= Columns)
            {
                return ToLogo(_width * 0.5f + 400f);
            }
            float right = i < TitleLogoShape.LetterCount ? TitleLogoShape.Left(i) : TitleLogoShape.WordRight + TitleLogoShape.Track * 1.4f;
            return right - TitleLogoShape.Track * 0.5f;
        }

        private float ToLogo(float x) => x / _big + TitleLogoShape.Bounds.center.x;
        private float ToScreen(float x) => (x - TitleLogoShape.Bounds.center.x) * _big;

        // 柱 i が差し込む割合の時刻（0〜1）。
        private static float Arrive(float t, int i, float late) => UiEase.Span(t, RowAt + RowStep * i + late, RowSeconds);

        private void Row(float t)
        {
            for (int i = 0; i < Columns; i++)
            {
                float p = Arrive(t, i, 0f);
                if (p <= 0f)
                {
                    continue;
                }
                float dir = (i & 1) == 0 ? 1f : -1f;
                float kick = Pass(t, i);
                float y = dir * (Half * 2f + 60f) * (1f - UiEase.Expo(p)) + dir * 16f * kick;
                Color color = Color.Lerp(FaceOf(i), IsWhite(i) ? Sky : White, 0.32f * kick);
                Column(i, y, -Half - 60f, Half + 60f, color);
                Ghost(t, i, y, dir, color);
                Letter(t, i, y, kick);
            }
        }

        // ワイヤーの先が柱 i を通った直後か（1 から 0 へ下がる）。
        private float Pass(float t, int i)
        {
            float at = PassAt(i);
            return t < at ? 0f : 1f - UiEase.Glide(UiEase.Span(t, at, 0.16f));
        }

        private float PassAt(int i)
        {
            float x = i < TitleLogoShape.LetterCount ? TitleLogoShape.Left(i) + TitleLogoShape.Width(i) * 0.5f : TitleLogoShape.AnchorCenter.x;
            return WireAt + (ConnectAt - WireAt) * TitleLogoTimeline.WhenAt(Mathf.InverseLerp(ToLogo(-_width * 0.5f), TitleLogoShape.AnchorCenter.x, x));
        }

        // 柱の一部（真ん中からの高さ from〜to）。縁は Lean で傾く。
        private void Column(int i, float y, float from, float to, Color color)
        {
            float l = ToScreen(Edge(i));
            float r = ToScreen(Edge(i + 1)) + 1.5f;
            _b.Quad(new Vector2(l + from * Lean, from + y), new Vector2(r + from * Lean, from + y), new Vector2(r + to * Lean, to + y), new Vector2(l + to * Lean, to + y), color);
        }

        // 柱 i の中だけを残す（真ん中の高さの傾いた縁で）。
        private void ClipColumn(int i)
        {
            _b.ClipHalf(new Vector2(ToScreen(Edge(i)), 0f), new Vector2(1f, -Lean));
            _b.ClipHalf(new Vector2(ToScreen(Edge(i + 1)), 0f), new Vector2(-1f, Lean));
        }

        // 柱の中の、はみ出すほど大きい同じ文字（柱の色と少しだけ違う色。柱と逆へゆっくり流れる）。
        private void Ghost(float t, int i, float y, float dir, Color color)
        {
            if (i >= TitleLogoShape.LetterCount)
            {
                return;
            }
            float p = Arrive(t, i, 0f);
            float middle = ToScreen(TitleLogoShape.Left(i) + TitleLogoShape.Width(i) * 0.5f);
            _b.Save();
            ClipColumn(i);
            // 出てきた瞬間は文字の色（白か水色）、すぐに柱の色へ沈む。
            Color ink = InkOf(i);
            Color tint = Color.Lerp(ink, Color.Lerp(color, ink, 0.13f), UiEase.Glide(UiEase.Span(p, 0.12f, 0.5f)));
            float drift = -dir * (260f * (1f - UiEase.Expo(p)) + 26f * (t - RowAt));
            _letters.At(i, new Vector2(middle + dir * 40f, y + drift + dir * 60f), 1180f, TitleLogoShape.StrokeWidth * 1.25f, 1f, tint);
            _b.Restore();
        }

        // 並んだ文字（ワイヤーが通るまでは、A の横棒と E の縦線がない）。柱より少し遅れて、大きい所から縮んで止まる。
        private void Letter(float t, int i, float y, float kick)
        {
            float p = Arrive(t, i, 0.05f);
            if (p <= 0f)
            {
                return;
            }
            float size = Mathf.LerpUnclamped(1.7f, 1f, UiEase.OutBack(p, 1.3f)) * (1f + 0.1f * kick);
            if (i >= TitleLogoShape.LetterCount)
            {
                Frame(new Vector2(ToScreen(TitleLogoShape.AnchorCenter.x), Y(TitleLogoShape.AnchorCenter.y) + y), size, 90f * (1f - UiEase.Expo(p)), InkOf(i));
                return;
            }
            var at = new Vector2(ToScreen(TitleLogoShape.Left(i) + TitleLogoShape.Width(i) * 0.5f), Y(TitleLogoShape.Cap * 0.5f) + y);
            _letters.At(i, at, TitleLogoShape.Cap * _big * size, TitleLogoShape.StrokeWidth, 1f, InkOf(i));
        }

        private float Y(float y) => (TitleLogoShape.Bounds.center.y - y) * _big;

        private void Frame(Vector2 at, float size, float degrees, Color color)
        {
            _b.Ring(at, TitleLogoShape.AnchorHalf * _big * size, TitleLogoShape.FrameWidth * _big * size, 4, 90f + degrees, color);
        }

        // ---- ワイヤー ----

        // 左の外から、角で止まらずに走り抜ける。
        private void Shot(float t)
        {
            float p = UiEase.Span(t, WireAt, ConnectAt - WireAt);
            if (p <= 0f)
            {
                return;
            }
            // 画面の左の外から始まる分だけ、始まりを後ろへ伸ばす。
            Vector2 first = TitleLogoShape.WirePoint(0);
            Vector2 back = (first - TitleLogoShape.WirePoint(1)).normalized;
            float lead = Mathf.Max(0f, (first.x - ToLogo(-_width * 0.5f - 60f)) / Mathf.Max(0.1f, -back.x));
            float head = (lead + TitleLogoShape.WireTotal) * TitleLogoTimeline.Run(p);
            _wire.Clear();
            Vector2 tail = first + back * lead;
            if (head < lead)
            {
                _wire.Add(tail);
                _wire.Add(tail - back * Mathf.Max(0.5f, head));
            }
            else
            {
                TitleLogoShape.WireUpTo(Mathf.Max(0.5f, head - lead), _wire);
                _wire[0] = tail;
            }
            // 柱ごとに切り分けて、その柱の文字と同じ色で描く。先は菱形。
            Vector2 tip = _wire[_wire.Count - 1];
            for (int i = 0; i < Columns; i++)
            {
                if (ToLogo(-_width * 0.5f) > Edge(i + 1) || tip.x + 60f < Edge(i))
                {
                    continue;
                }
                _b.Save();
                ClipColumn(i);
                _b.Scale(_big, -_big);
                _b.Move(-TitleLogoShape.Bounds.center);
                _b.Bevel(_wire, _wire.Count, TitleLogoShape.WireWidth, InkOf(i));
                _b.Diamond(tip, 22f, InkOf(i));
                _b.Restore();
            }
            // 文字は、ワイヤーの手前。
            for (int i = 0; i < TitleLogoShape.LetterCount; i++)
            {
                float dir = (i & 1) == 0 ? 1f : -1f;
                float kick = Pass(t, i);
                if (kick > 0f)
                {
                    Letter(t, i, dir * 16f * kick, kick);
                }
            }
        }

        // ---- 刺さった後 ----

        // 刺さった瞬間の 2 コマ: 白い画面に水色のロゴ → 水色の画面に白いロゴ。
        private void Negative(float since, Placement logo)
        {
            _b.Rect(0f, 0f, _width + 40f, Half * 2f + 40f, since < Invert * 0.5f ? White : Cyan);
            Settle(since, logo, since < Invert * 0.5f ? Cyan : White, since < Invert * 0.5f ? Sky : White);
        }

        // 柱が、アンカーの側から順に、上下へ割れて開く。白いロゴが読めるように、刺さった後の柱は全部水色（白は割れ目の縁だけ）。
        private void Open(float since)
        {
            for (int i = 0; i < Columns; i++)
            {
                float p = UiEase.Span(since, Invert + 0.016f * (Columns - 1 - i), 0.34f);
                if (p >= 1f)
                {
                    continue;
                }
                float far = (Half + 90f) * UiEase.Sweep(p);
                Color color = IsWhite(i) ? Sea : Tone(i);
                Column(i, far, 0f, Half + 60f, color);
                Column(i, -far, -Half - 60f, 0f, color);
                if (p > 0f)
                {
                    // 割れ目の縁の光。
                    float edge = 22f * (1f - UiEase.Glide(p));
                    Column(i, far, 0f, edge, White);
                    Column(i, -far, -edge, 0f, White);
                }
            }
        }

        // アンカーからはじける星と破片。
        private void Burst(float since, Placement logo)
        {
            Vector2 at = Place(since, logo, TitleLogoShape.AnchorCenter, out float scale);
            float star = 1f - UiEase.Expo(UiEase.Span(since, 0.03f, 0.34f));
            if (star > 0.02f)
            {
                ActParts.Star(_b, at, 430f * star, 5, Accent, 13);
                ActParts.Star(_b, at, 330f * star, 5, White, 13);
            }
            float shard = UiEase.Span(since, 0.02f, 0.5f);
            ActParts.Shards(_b, at, 31, 16, 180f, 150f, scale * 40f, 620f, 40f, shard, White, Accent, Cyan);
        }

        // 大きいロゴが縮んで、いつもの場所へ。
        private void Settle(float since, Placement logo, Color ink, Color accent)
        {
            Vector2 center = Place(since, logo, TitleLogoShape.Bounds.center, out float scale);
            _b.Save();
            _b.Move(center);
            _b.Scale(scale, -scale);
            _b.Move(-TitleLogoShape.Bounds.center);
            _logo.Paint(TitleLogoTimeline.ConnectAt + since, -1f, ink, accent);
            _b.Restore();
        }

        // ロゴの座標 point が、画面のどこにあるか（縮んでいく途中）。
        private Vector2 Place(float since, Placement logo, Vector2 point, out float scale)
        {
            float p = UiEase.Sweep(UiEase.Span(since, Invert, HandOffAt - ConnectAt - Invert));
            scale = Mathf.Lerp(_big * Push(ConnectAt), logo.Scale, p);
            Vector2 center = Vector2.Lerp(Vector2.zero, logo.Center, p);
            Vector2 from = point - TitleLogoShape.Bounds.center;
            return center + new Vector2(from.x, -from.y) * scale;
        }
    }
}
