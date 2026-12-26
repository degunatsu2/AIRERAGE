using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 試合が始まる前の、上下のシネマスコープの帯の絵（docs/15 6.84。出す時刻は MatchIntroTimeline、並べるのは MatchHud、帯が開くときの突進は
    /// <see cref="IntroAct"/>）。座標は高さ 1080 の画面の単位で、上が正。
    /// - 帯: 墨の面に、帯からはみ出す大きなステージの名前を地より少し明るい色で流し、内側の縁にステージの色の太い線と細い線。
    /// - ステージの名前: ステージの色の刃が左から走り抜け、通ったあとに文字が残る。
    /// - Loading: 斜めの升のゲージと数。数が跳ぶたびに、文字が赤と水色にずれて 3 つに切れる。
    /// - 人の札: 人の色の面（名前）を、ロゴとキャラクターの名前を載せる墨の L 字がはさむ。
    /// </summary>
    public static class IntroBands
    {
        /// <summary>帯の高さ（画面の高さの 13%）。</summary>
        public const float Height = 140.4f;

        /// <summary>人の札の高さと、下の墨の面（キャラクターの名前）の高さ、文字の左右の余白。</summary>
        public const float PlateHeight = 90f;
        public const float StripHeight = 28f;
        public const float TextMargin = 12f;

        // 上の帯の中の場所（原点は画面の上の辺の真ん中。左の端からの距離と、上の辺からの距離）。
        private const float NameLeft = 118f;
        private const float NameSize = 45f;
        private const float NameBase = 71f;
        private const float GaugeWidth = 452f;
        private const float RightMargin = 62f;

        private static readonly Color Red = new Color(1f, 0.16f, 0.4f);
        private static readonly Color Cyan = new Color(0.1f, 0.94f, 1f);

        /// <summary>帯 1 本。原点は画面の上（top）か下の辺の真ん中。word は地に流す大きな文字、drift は文字のずれ、lap は内側の太い線の長さ（左の端から）。</summary>
        public static void Band(ShapeBrush b, float width, bool top, Color accent, string word, float drift, float lap)
        {
            float sign = top ? -1f : 1f;
            float wide = width + 8f;
            b.Rect(0f, sign * Height * 0.5f, wide, Height, Skin.Ink);
            if (!string.IsNullOrEmpty(word))
            {
                const float size = Height * 1.2f;
                b.Save();
                b.ClipRect(0f, sign * Height * 0.5f, wide, Height);
                b.Move(-width * 0.5f + drift, sign * Height * 0.5f - size * 0.62f);
                b.Lean(Skin.Lean);
                float step = ShapeBrush.Width(word, size, 0.02f) + size * 0.7f;
                for (float x = 0f; x < width + size - drift; x += step)
                {
                    b.Text(word, x, 0f, size, 0f, Skin.InkLift, 0.02f);
                }
                b.Restore();
            }
            float inner = sign * Height;
            b.Rect(0f, inner - sign * 2.5f, wide, 5f, accent);
            b.Rect(0f, inner - sign * 12f, wide, 2f, ActParts.Fade(accent, 0.55f));
            if (lap > 0f)
            {
                // 名前の下だけ太い（切った紙を 1 枚重ねた形）。
                float tall = 15f;
                b.Slant(-wide * 0.5f + lap * 0.5f - 20f, inner - sign * tall * 0.5f, lap + 40f, tall, Skin.Lean, accent);
            }
        }

        /// <summary>上の帯の、ステージの名前の幅（下の太い線の長さに使う）。</summary>
        public static float NameWidth(string name) => ShapeBrush.Width(name, NameSize, 0.03f);

        /// <summary>
        /// ステージの名前（上の帯の左）。原点は画面の上の辺の真ん中、t は名前が出始めてからの秒。戻り値は、下に添える別の名前（日本語。呼ぶ側が描く）の
        /// 左の端と文字の下の辺。
        /// </summary>
        public static Vector2 Name(ShapeBrush b, float width, string name, float t, Color accent)
        {
            float left = -width * 0.5f + NameLeft;
            float length = NameWidth(name) + 70f;
            float lead = UiEase.Expo(UiEase.Span(t, 0f, 0.3f));
            float tail = UiEase.Expo(UiEase.Span(t, 0.12f, 0.36f));
            // 左の印: ステージの色の刃と、アンカーの菱形。
            float mark = UiEase.OutBack(UiEase.Span(t, 0f, 0.26f), 1.4f);
            const float middle = -Height * 0.47f;
            if (mark > 0f)
            {
                b.Slant(left - 52f, middle, 46f * mark, 92f, Skin.Lean, accent);
                Skin.Anchor(b, left - 52f, middle, 17f * mark, Skin.On(accent), accent);
            }
            if (tail > 0f)
            {
                b.Save();
                b.ClipHalf(new Vector2(left - 14f + length * tail, middle), new Vector2(-1f, Skin.Lean));
                b.Text(name, left, -NameBase, NameSize, 0f, Color.white, 0.03f);
                b.Restore();
            }
            if (lead > tail)
            {
                float from = left - 14f + length * tail;
                float to = left - 14f + length * lead;
                b.Slant((from + to) * 0.5f, middle, to - from, 92f, Skin.Lean, accent);
            }
            return new Vector2(left + 2f, -NameBase - 34f);
        }

        /// <summary>
        /// 読み込みのゲージ（上の帯の右）。原点は画面の上の辺の真ん中。percent は 0〜100、complete で「Complete」（shown が偽の間は消えている。
        /// 点滅）。glitch の間は、文字とゲージがずれて乱れる（seed を替えるたびに形が変わる）。
        /// </summary>
        public static void Loading(ShapeBrush b, float width, int percent, bool complete, bool shown, bool glitch, int seed, Color accent)
        {
            float right = width * 0.5f - RightMargin;
            float left = right - GaugeWidth;
            if (complete)
            {
                if (shown)
                {
                    Words(b, left, right, "Complete", "100%", Color.Lerp(accent, Color.white, 0.35f), glitch, seed);
                }
            }
            else
            {
                Words(b, left, right, "Loading......", Percent(percent), Color.white, glitch, seed);
            }
            float jitter = glitch ? (ActParts.Noise(seed, 3) - 0.5f) * 18f : 0f;
            const float gaugeY = -92f;
            Color fill = complete ? shown ? Color.white : Color.Lerp(accent, Skin.Ink, 0.55f) : accent;
            Skin.Gauge(b, (left + right) * 0.5f + jitter, gaugeY, GaugeWidth, 17f, 26, percent / 100f, fill, Skin.InkLift, 4f);
            if (!glitch)
            {
                return;
            }
            for (int i = 0; i < 6; i++)
            {
                float w = Mathf.Lerp(8f, 86f, ActParts.Noise(seed, 20 + i));
                float h = Mathf.Lerp(3f, 9f, ActParts.Noise(seed, 40 + i));
                float x = left - 40f + ActParts.Noise(seed, 60 + i) * (GaugeWidth + 40f);
                float y = -20f - ActParts.Noise(seed, 80 + i) * 86f;
                float pick = ActParts.Noise(seed, 100 + i);
                b.Slant(x, y, w, h, Skin.Lean, pick < 0.33f ? Red : pick < 0.66f ? Cyan : Color.white);
            }
        }

        private static readonly string[] Percents = new string[101];

        private static string Percent(int value)
        {
            value = Mathf.Clamp(value, 0, 100);
            return Percents[value] ?? (Percents[value] = value + "%");
        }

        // ゲージの上の文字: 左に言葉、右に大きな数。乱れている間は、赤と水色をずらして重ね、横に 3 つに切ってずらす。
        private static void Words(ShapeBrush b, float left, float right, string word, string number, Color color, bool glitch, int seed)
        {
            if (!glitch)
            {
                Line(b, left, right, word, number, color, 0f);
                return;
            }
            Line(b, left, right, word, number, ActParts.Fade(Red, 0.85f), 5f);
            Line(b, left, right, word, number, ActParts.Fade(Cyan, 0.85f), -5f);
            const int slices = 3;
            const float top = -20f;
            const float bottom = -78f;
            for (int i = 0; i < slices; i++)
            {
                float high = Mathf.Lerp(top, bottom, i / (float)slices);
                float low = Mathf.Lerp(top, bottom, (i + 1) / (float)slices);
                b.Save();
                b.ClipRect((left + right) * 0.5f, (high + low) * 0.5f, 2000f, high - low);
                Line(b, left, right, word, number, color, (ActParts.Noise(seed, 10 + i) - 0.5f) * 34f);
                b.Restore();
            }
        }

        private static void Line(ShapeBrush b, float left, float right, string word, string number, Color color, float shift)
        {
            b.Text(word, left + 8f + shift, -73f, 21f, 0f, color, 0.05f);
            b.Text(number, right + 6f + shift, -73f, 42f, 1f, color, 0f);
        }

        /// <summary>
        /// 人の札の面。原点は札の真ん中、width は両端の斜めの分を含む幅。flash は着いた瞬間の白さ（0〜1）。名前・ロゴ・キャラクターの名前は呼ぶ側が載せる。
        /// </summary>
        public static void Plate(ShapeBrush b, float width, Color color, float flash)
        {
            const float h = PlateHeight;
            float w = width - h * Skin.Lean;
            HudSkin.EdgePlate(b, w, h, Color.Lerp(color, Color.white, flash), Color.white, new Vector2(-6f, -6f), 0.2f);
            b.Save();
            Skin.ClipBlade(b, w, h, Skin.Lean, 0.2f);
            // 左の墨の面（ロゴ）と、下の墨の面（キャラクターの名前）。
            float logo = LogoWidth(width);
            b.Slant(-w * 0.5f + logo * 0.5f - 10f, 0f, logo + 20f, h + 4f, Skin.Lean, Skin.Ink);
            b.Rect(0f, -h * 0.5f + StripHeight * 0.5f, width, StripHeight, Skin.Ink);
            b.Restore();
        }

        /// <summary>札の左の墨の面（ロゴ）の幅。札が狭いほど細い。</summary>
        public static float LogoWidth(float width) => Mathf.Clamp(width * 0.24f, 48f, 74f);

        /// <summary>札の左の墨の面の真ん中（ロゴの場所）。</summary>
        public static Vector2 LogoAt(float width) => new Vector2(-(width - PlateHeight * Skin.Lean) * 0.5f + LogoWidth(width) * 0.5f + 1f, 0f);

        /// <summary>札の文字の面の左の端と右の端（高さ y の所。札の真ん中が原点）。</summary>
        public static Vector2 TextSpan(float width, float y)
        {
            float w = width - PlateHeight * Skin.Lean;
            return new Vector2(-w * 0.5f + LogoWidth(width) + y * Skin.Lean + TextMargin, w * 0.5f + y * Skin.Lean - TextMargin);
        }

        /// <summary>称号の小さな札（人の札の左上から上へはみ出す）。原点は札の真ん中。</summary>
        public static void Tag(ShapeBrush b, float width, float height, Color color)
        {
            float w = width - height * Skin.Lean;
            Skin.Blade(b, w, height, Skin.Ink);
            b.Slant(-w * 0.5f + 3f, 0f, 6f, height, Skin.Lean, color);
        }
    }
}
