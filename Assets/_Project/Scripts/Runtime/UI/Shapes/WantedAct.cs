using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// WANTED になった瞬間の手配書（ユーザーの要望、2026-12-31: 音ではなく見た目で目立たせる）。右上のその人の札の左へ、
    /// 1. 赤い刃と警告のしまの帯が、画面の右の端から走って開く。
    /// 2. 大きな手配書が回りながら飛んできて叩きつけられ（LandAt）、破片が散る。「WANTED」が 1 字ずつ打たれ、所持コインの数が数え上がる。
    /// 3. しまの帯は、サイレンの高い音と低い音（BeatSeconds ごと）に合わせて、向きと明るさが入れ替わる。
    /// 4. 手配書が小さく畳まれて、札のロゴの所へ飛び込む（Seconds）。そこで札に「WANTED!」の判が押される（PlayerBlade.Stamp）。
    /// 座標は、手配書の置き場所の真ん中が原点・上が正（OnGUI のピクセル）。時刻だけから 1 枚を描く。中の寸法は大きさ 1 の座標で書き、<see cref="Scale"/> 倍で
    /// 描く（ユーザーの要望、2026-12-31: 場所を取りすぎるので 2/3 に）。
    /// </summary>
    public static class WantedAct
    {
        /// <summary>手配書が札に収まるまで（秒）。</summary>
        public const float Seconds = 1.5f;

        /// <summary>手配書が当たる時刻と、畳み始める時刻。</summary>
        public const float LandAt = 0.15f;
        public const float FoldAt = 1.24f;

        /// <summary>サイレンの高い音と低い音が入れ替わる間隔（SoundId.WantedSiren と同じ）。</summary>
        public const float BeatSeconds = 0.3f;

        /// <summary>演出全体の大きさ。</summary>
        public const float Scale = 2f / 3f;

        /// <summary>描いた手配書の大きさ（OnGUI のピクセル）。</summary>
        public const float Width = CardWidth * Scale;
        public const float Height = CardHeight * Scale;

        // 手配書の大きさ（大きさ 1 の座標）。
        private const float CardWidth = 292f;
        private const float CardHeight = 162f;

        /// <summary>手配書の中の、ロゴを置く四角（手配書の座標。真ん中と、1 辺）。</summary>
        public static readonly Vector2 LogoAt = new Vector2(-92f, -21f);
        public const float LogoSize = 82f;

        private const float Header = 50f;
        private const float Cut = 0.17f;
        private static readonly Color Red = new Color(0.96f, 0.16f, 0.13f);

        /// <summary>時刻 t の手配書の場所・傾き（度。反時計回りが正）・大きさ（手配書の座標の 1 が何ピクセルか）。to は、札のロゴの真ん中。</summary>
        public static void Place(float t, Vector2 to, out Vector2 at, out float degrees, out float scale)
        {
            Fly(t, to / Scale, out at, out degrees, out scale);
            at *= Scale;
            scale *= Scale;
        }

        private static void Fly(float t, Vector2 to, out Vector2 at, out float degrees, out float scale)
        {
            float land = UiEase.Span(t, 0.02f, LandAt - 0.02f);
            float fold = UiEase.Span(t, FoldAt, Seconds - FoldAt);
            if (fold > 0f)
            {
                // 少し引いてから、弧を描いて札へ。
                float go = UiEase.InCubic(fold);
                at = Vector2.Lerp(Vector2.zero, to, go) + new Vector2(0f, 46f * Mathf.Sin(go * Mathf.PI));
                degrees = Mathf.Lerp(5f, -24f, go);
                scale = Mathf.Lerp(1f, 0.16f / Scale, go) + 0.10f * Mathf.Sin(Mathf.Min(1f, fold * 2.6f) * Mathf.PI) * (1f - go);
                return;
            }
            float hit = Mathf.Max(0f, t - LandAt);
            float shake = Mathf.Exp(-14f * hit) * (t >= LandAt ? 1f : 0f);
            at = Vector2.Lerp(new Vector2(420f, 60f), Vector2.zero, land * land * (3f - 2f * land)) + new Vector2(-3f * hit, 0f);
            degrees = Mathf.Lerp(-38f, 5f, land) + 4f * shake * Mathf.Sin(hit * 70f);
            scale = Mathf.Lerp(2.3f, 1f, land * land) * (1f - 0.09f * shake) + 0.012f * hit;
        }

        /// <summary>
        /// 手配書より奥（赤い刃・しまの帯・破片）と、手配書の面と文字を描く。coins は所持コイン、name は人の名前（筆の字で書けなければ null。呼ぶ側が
        /// <see cref="NameBox"/> に書く）、flash は点滅の強さ（A-6 の設定）。
        /// </summary>
        public static void Paint(ShapeBrush b, float t, Vector2 to, int coins, string name, float flash)
        {
            b.Save();
            b.Scale(Scale);
            to /= Scale;
            float open = UiEase.Expo(UiEase.Span(t, 0f, 0.2f));
            float close = UiEase.InCubic(UiEase.Span(t, FoldAt - 0.02f, 0.2f));
            bool high = Mathf.FloorToInt(t / BeatSeconds) % 2 == 0;
            if (open > 0f && close < 1f)
            {
                Back(b, t, open, close, high);
            }
            ActParts.Shards(b, Vector2.zero, 17, 16, 0f, 180f, 96f, 150f, 19f, UiEase.Span(t, LandAt, 0.5f), Red, Skin.Ink, Color.white);
            Fly(t, to, out Vector2 at, out float degrees, out float scale);
            if (t > FoldAt + 0.06f)
            {
                // 札へ飛び込む跡。
                for (int i = 1; i <= 3; i++)
                {
                    Fly(t - 0.022f * i, to, out Vector2 was, out _, out float size);
                    b.Diamond(was, CardHeight * 0.34f * size, ActParts.Fade(Red, 0.55f - 0.14f * i));
                }
            }
            b.Save();
            b.Move(at);
            b.Rotate(degrees);
            b.Scale(scale);
            Card(b, t, coins, name, high, flash);
            b.Restore();
            b.Restore();
        }

        /// <summary>手配書の中の、名前の場所と、字の高さの上限（手配書の座標）。</summary>
        public static Rect NameBox => new Rect(-36f, -2f, 166f, 22f);
        public const float NameSize = 19f;

        // 後ろの赤い刃と、上下の警告のしま。
        private static void Back(ShapeBrush b, float t, float open, float close, bool high)
        {
            const float right = 250f;
            const float full = 480f;
            float from = right - full * open;
            float to = right - full * close * 1.02f;
            to = close > 0f ? Mathf.Max(from, to) : right;
            float w = to - from;
            float x = (from + to) * 0.5f;
            const float h = 112f;
            b.Slant(x, 0f, w, h, Skin.Lean, high ? Red : Color.Lerp(Red, Skin.Ink, 0.42f));
            for (int side = -1; side <= 1; side += 2)
            {
                const float strip = 17f;
                float y = side * (h * 0.5f + strip * 0.5f + 5f);
                b.Save();
                b.Move(y * Skin.Lean, y);
                b.Slant(x, 0f, w, strip, Skin.Lean, Skin.Ink);
                b.ClipHalf(new Vector2(from, 0f), new Vector2(1f, -Skin.Lean));
                b.ClipHalf(new Vector2(to, 0f), new Vector2(-1f, Skin.Lean));
                const float step = 34f;
                float slide = Mathf.Repeat(t * 150f * side, step);
                bool lit = high == side > 0;
                for (float s = -right - step + slide; s < right + step; s += step)
                {
                    b.Slant(s, 0f, step * 0.5f, strip - 5f, 1f, lit ? Color.white : Red);
                }
                b.Restore();
            }
        }

        private static void Card(ShapeBrush b, float t, int coins, string name, bool high, float flash)
        {
            const float w = CardWidth;
            const float h = CardHeight;
            b.Save();
            b.Move(-7f, -8f);
            Skin.Blade(b, w, h, Skin.Ink, Cut, 0f);
            b.Restore();
            Skin.Blade(b, w, h, Skin.Paper, Cut, 0f);
            b.Save();
            Skin.ClipBlade(b, w, h, 0f, Cut);
            // 紙の地の模様（大きな菱形）。
            b.Diamond(new Vector2(84f, -46f), 84f, Skin.PaperDim);
            // 見出しの帯。
            float top = h * 0.5f - Header * 0.5f;
            b.Rect(0f, top, w, Header, Red);
            b.Rect(0f, h * 0.5f - Header - 3f, w, 4f, Skin.Ink);
            const string word = "WANTED";
            const float size = 31f;
            float along = -ShapeBrush.Width(word, size, 0.06f) * 0.5f;
            for (int i = 0; i < word.Length; i++)
            {
                float u = UiEase.Span(t, LandAt + 0.02f + 0.035f * i, 0.14f);
                if (u > 0f)
                {
                    float big = Mathf.Lerp(1.9f, 1f, UiEase.Expo(u));
                    b.Save();
                    b.Move(along, top - size * 0.5f * big);
                    b.Scale(big);
                    b.Letter(word[i], size, Color.white);
                    b.Restore();
                }
                along += ShapeBrush.Width(word.Substring(0, i + 2 > word.Length ? word.Length : i + 2), size, 0.06f) - ShapeBrush.Width(word.Substring(0, i + 1), size, 0.06f);
            }
            // ロゴの面（ロゴは呼ぶ側が重ねる）。
            b.Rect(LogoAt.x, LogoAt.y, LogoSize + 8f, LogoSize + 8f, Skin.Ink);
            b.Rect(LogoAt.x, LogoAt.y, LogoSize, LogoSize, high ? Red : Color.Lerp(Red, Skin.Ink, 0.3f));
            // 名前と、数え上がる所持コイン。
            Rect box = NameBox;
            if (name != null)
            {
                float letter = Mathf.Min(NameSize, box.width / Mathf.Max(0.1f, ShapeBrush.Width(name, 1f, 0.03f)));
                b.Text(name, box.xMin, box.center.y - letter * 0.5f, letter, 0f, Skin.Ink, 0.03f);
            }
            float count = UiEase.OutCubic(UiEase.Span(t, LandAt + 0.05f, 0.42f));
            float punch = 1f + 0.22f * Mathf.Exp(-9f * Mathf.Max(0f, t - LandAt - 0.45f)) * (t > LandAt + 0.45f ? 1f : 0f);
            float line = box.yMin - 41f;
            HudGlyphs.Coin(b, box.xMin + 16f, line + 15f, 32f);
            b.Text(Mathf.RoundToInt(coins * count).ToString(System.Globalization.CultureInfo.InvariantCulture), box.xMin + 40f, line, 30f * punch, 0f, Skin.Ink, 0.02f);
            float white = (t >= LandAt ? 1f - UiEase.Span(t, LandAt, 0.12f) : 0f) * flash;
            if (white > 0.02f)
            {
                b.Rect(0f, 0f, w, h, new Color(1f, 1f, 1f, white));
            }
            b.Restore();
        }
    }
}
