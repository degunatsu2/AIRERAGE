using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 画面の下の技の札（特殊攻撃 2 枚と必殺技）と、その周りの札の絵（docs/15 6.84。読むものと並べ方は SkillHud）。座標は札の真ん中が
    /// 原点で、上が正。
    /// - たまっている途中は墨の面。左からたまった分だけ沈んだ色で満ちて、先の縁が光る。使えるようになったら、面ごと技の色に反転して文字が墨になる。
    /// - 左と下の太い縁。続けて使える技（スタック）は、左の縁を数だけ区切ったゲージにする。
    /// - 必殺技は横に長く、ゲージの％を大きく書く。出せる量の所に虹色の線。出せるようになったら縁が虹色になる。
    /// </summary>
    public static class SkillBlade
    {
        /// <summary>札の高さと、真ん中の高さで測った幅（特殊攻撃、必殺技）、札の間。</summary>
        public const float Height = 62f;
        public const float SpecialWidth = 114f;
        public const float SuperWidth = 196f;
        public const float Gap = 13f;

        /// <summary>左と下の縁の太さと、スタックのゲージの太さ。</summary>
        public const float Edge = 5f;
        public const float StackWidth = 8f;

        /// <summary>3 枚の並びの全体の幅（斜めの分を含む）。</summary>
        public const float Total = SpecialWidth * 2f + SuperWidth + Gap * 2f + Height * Lean;

        private const float Lean = Skin.Lean;
        private const float Cut = 0.24f;

        public static readonly Color Special = new Color(0.35f, 0.85f, 1f);
        public static readonly Color Super = Skin.Gold;

        // バンクハイストの 10 秒ごとのゲージの色。
        private static readonly Color HeistTen = new Color(1f, 0.5f, 0.15f);

        /// <summary>札 1 枚に出すもの。</summary>
        public struct Face
        {
            public bool IsSuper;
            public bool Ready;
            public bool InUse;

            /// <summary>左からたまった割合（0〜1）と、必殺技を出せる量の線の位置（負なら出さない）。</summary>
            public float Fill;
            public float Line;

            /// <summary>真ん中の文字と、下の小さな文字、キーの名前（「Q / LT」なら 2 つの札に分ける）。</summary>
            public string Text;
            public string Label;
            public string Key;

            /// <summary>続けて使える回数（1 ならゲージを出さない）と、たまっている数（端数は次の 1 つのたまり具合）。</summary>
            public int MaxCharges;
            public float Stacks;

            /// <summary>バンクハイストの 5 秒と 10 秒のゲージ（負なら出さない）。</summary>
            public float HeistFive;
            public float HeistTen;

            /// <summary>真ん中に技の絵を出すので、文字を書かない。</summary>
            public bool Icon;
        }

        /// <summary>左から index 枚目の幅と、並びの真ん中から見た x。</summary>
        public static float WidthOf(int index) => index == 2 ? SuperWidth : SpecialWidth;

        public static float CenterOf(int index)
        {
            const float left = -(SpecialWidth * 2f + SuperWidth + Gap * 2f) * 0.5f;
            return left + index * (SpecialWidth + Gap) + WidthOf(index) * 0.5f;
        }

        /// <summary>札 1 枚（光や虹色の動きは Glow）。</summary>
        public static void Paint(ShapeBrush b, in Face f)
        {
            float w = f.IsSuper ? SuperWidth : SpecialWidth;
            Color accent = f.IsSuper ? Super : Special;
            bool lit = f.Ready || f.InUse;
            Color face = f.InUse ? Color.white : f.Ready ? accent : Skin.Ink;
            Color edge = f.InUse ? accent : f.Ready ? Color.white : Color.Lerp(Skin.InkLift, accent, 0.35f);
            HudSkin.EdgePlate(b, w, Height, face, edge, f.MaxCharges > 1 ? new Vector2(-Edge * Lean, -Edge) : new Vector2(-Edge, -Edge), Cut);
            if (f.MaxCharges > 1)
            {
                Stack(b, w, f.MaxCharges, f.Stacks, accent);
            }

            b.Save();
            Skin.ClipBlade(b, w, Height, Lean, Cut);
            if (!lit && f.Fill > 0.003f)
            {
                // たまった分（左から。札と同じ傾き）と、先の光る縁。
                float run = w * Mathf.Clamp01(f.Fill);
                b.Slant((run - w) * 0.5f, 0f, run, Height, Lean, Color.Lerp(accent, Skin.Ink, 0.62f));
                if (f.Fill < 0.995f)
                {
                    b.Slant(run - w * 0.5f, 0f, 3.5f, Height, Lean, accent);
                }
            }
            if (!lit && f.Line >= 0f)
            {
                // 必殺技を出せる量の所に、細い線。
                b.Slant((f.Line - 0.5f) * w - (f.Line > 0.985f ? 3f : 0f), 0f, 1.6f, Height, Lean, ActParts.Fade(Color.white, 0.35f));
            }
            if (f.Ready && !f.InUse && f.IsSuper && f.Fill < 0.995f)
            {
                // 出せるようになった後も、ゲージのたまっていない分は少し暗くして残す。
                float rest = w * (1f - Mathf.Clamp01(f.Fill));
                b.Slant((w - rest) * 0.5f, 0f, rest, Height, Lean, Color.Lerp(accent, Skin.Ink, 0.3f));
            }
            if (f.HeistFive >= 0f)
            {
                HeistBar(b, w, 0, f.HeistFive, accent);
                HeistBar(b, w, 1, f.HeistTen, HeistTen);
            }
            b.Restore();

            Color ink = lit ? Skin.Ink : Color.white;
            float lift = f.HeistFive >= 0f ? 9f : 0f;
            if (f.IsSuper)
            {
                SuperText(b, w, f, ink, lift);
            }
            else if (!f.Icon)
            {
                SpecialText(b, w, f, ink);
            }
            Keys(b, -w * 0.5f + Height * 0.5f * Lean + 4f, Height * 0.5f - 3f, f.Key, lit ? Skin.Paper : Color.Lerp(Skin.Paper, Skin.InkLift, 0.35f));
        }

        private static void SpecialText(ShapeBrush b, float w, in Face f, Color ink)
        {
            bool label = !string.IsNullOrEmpty(f.Label);
            if (f.Ready || f.InUse && f.Text.Length > 6)
            {
                Name(b, f.Text, 0f, label ? 0f : -5f, w - 24f, label ? 11.5f : 14f, ink);
            }
            else
            {
                Leaning(b, f.Text, 4f, -9f, Fit(f.Text, 25f, w - 26f), ink);
            }
            if (label)
            {
                Leaning(b, f.Label, -3f, -Height * 0.5f + 4.5f, Fit(f.Label, 8.5f, w - 34f), f.Ready || f.InUse ? ActParts.Fade(ink, 0.8f) : new Color(1f, 1f, 1f, 0.72f));
            }
        }

        private static void SuperText(ShapeBrush b, float w, in Face f, Color ink, float lift)
        {
            // 右に大きな％（出せるようになったら「READY!」を大きく）。
            bool ready = f.Ready && !f.InUse;
            float right = w * 0.5f - 15f;
            if (ready)
            {
                Leaning(b, f.Label, -10f, -11f, Fit(f.Label, 23f, w - 62f), ink);
                Leaning(b, f.Text, right - 1f, Height * 0.5f - 15f, 9.5f, ink, 1f);
                return;
            }
            Leaning(b, f.Text, right, -9f + lift * 0.6f, Fit(f.Text, 25f, w - 54f), ink, 1f);
            if (!string.IsNullOrEmpty(f.Label))
            {
                Leaning(b, f.Label, -w * 0.5f + 9f, -Height * 0.5f + 5f + lift, Fit(f.Label, 8.5f, w - 40f), new Color(1f, 1f, 1f, 0.72f), 0f);
            }
        }

        // 字を札と同じ向きへ少し傾けて書く（anchor は 0 左・0.5 真ん中・1 右）。
        private static void Leaning(ShapeBrush b, string text, float x, float y, float size, Color color, float anchor = 0.5f)
        {
            b.Save();
            b.Move(x + y * Lean, y);
            b.Lean(0.2f);
            b.Text(text, 0f, 0f, size, anchor, color, 0.01f);
            b.Restore();
        }

        private static float Fit(string text, float size, float room)
        {
            return string.IsNullOrEmpty(text) ? size : Mathf.Min(size, room / Mathf.Max(0.1f, ShapeBrush.Width(text, 1f, 0.01f)));
        }

        // 技の名前: 1 行に収まらなければ、空白で 2 行に分けて大きく書く（それでも長ければ縮める）。y は真ん中。
        private static void Name(ShapeBrush b, string text, float x, float y, float room, float size, Color color)
        {
            int split = Split(text);
            if (split < 0 || Fit(text, size, room) >= size * 0.8f)
            {
                float one = Fit(text, size * 1.15f, room);
                Leaning(b, text, x, y - one * 0.5f, one, color);
                return;
            }
            string first = text.Substring(0, split);
            string second = text.Substring(split + 1);
            float each = Mathf.Min(Fit(first, size, room), Fit(second, size, room));
            each = Mathf.Min(size, each);
            float gap = each * 0.42f;
            Leaning(b, first, x, y + gap * 0.5f, each, color);
            Leaning(b, second, x, y - gap * 0.5f - each, each, color);
        }

        // 2 行に分ける空白（2 行の長さがいちばん近い所。なければ負）。
        private static int Split(string text)
        {
            int best = -1;
            for (int i = 1; i < text.Length - 1; i++)
            {
                if (text[i] == ' ' && (best < 0 || Mathf.Abs(text.Length - 1 - 2 * i) < Mathf.Abs(text.Length - 1 - 2 * best)))
                {
                    best = i;
                }
            }
            return best;
        }

        // キーの札（左の上の角に掛ける。left は左の端）。「 / 」で分けて並べる。
        private static void Keys(ShapeBrush b, float left, float y, string keys, Color face)
        {
            const float size = 10.5f;
            int from = 0;
            while (!string.IsNullOrEmpty(keys) && from < keys.Length)
            {
                int to = keys.IndexOf(" / ", from, System.StringComparison.Ordinal);
                string key = to < 0 ? keys.Substring(from) : keys.Substring(from, to - from);
                float w = Mathf.Max(20f, ShapeBrush.Width(key, size, 0.04f) + 13f);
                b.Slant(left + w * 0.5f + 2f, y - 2f, w, 19f, Lean, Skin.Ink);
                b.Slant(left + w * 0.5f, y, w, 19f, Lean, face);
                b.Text(key, left + w * 0.5f, y - size * 0.5f, size, 0.5f, Skin.Ink, 0.04f);
                left += w + 4f;
                from = to < 0 ? keys.Length : to + 3;
            }
        }

        // スタックのゲージ: 札の左の縁を、数だけ縦に区切る（下からたまる。たまっている途中の 1 つは沈んだ色）。
        private static void Stack(ShapeBrush b, float w, int count, float stacks, Color color)
        {
            const float gap = 4f;
            float each = (Height + Edge - gap * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                float bottom = -Height * 0.5f - Edge + i * (each + gap);
                float part = Mathf.Clamp01(stacks - i);
                Bar(b, w, bottom, each, 1f, Skin.Ink);
                Bar(b, w, bottom, each, part, part >= 1f ? color : Color.Lerp(color, Skin.Ink, 0.45f));
            }
        }

        private static void Bar(ShapeBrush b, float w, float bottom, float height, float part, Color color)
        {
            float tall = height * part;
            if (tall > 0.2f)
            {
                float y = bottom + tall * 0.5f;
                b.Slant(-w * 0.5f - 3f - StackWidth * 0.5f + y * Lean, y, StackWidth, tall, Lean, color);
            }
        }

        private static void HeistBar(ShapeBrush b, float w, int row, float fill, Color color)
        {
            float y = -Height * 0.5f + 3.5f + row * 6f;
            b.Rect(0f, y, w * 1.4f, 4.5f, Skin.InkLift);
            float run = w * Mathf.Clamp01(fill);
            b.Slant(-w * 0.5f + run * 0.5f + y * Lean, y, run, 4.5f, Lean, color);
        }

        // ---------------------------------------------------------------- 動き

        /// <summary>
        /// 札に重ねる光（毎フレーム描く）。sinceReady は使えるようになってからの秒、sinceUsed は使ってからの秒、beat は小節の頭からの秒、time は
        /// 虹色を流す時刻、light は光の強さ（A-6 の設定）。
        /// </summary>
        public static void Glow(ShapeBrush b, in Face f, float sinceReady, float sinceUsed, float beat, float time, float light)
        {
            float w = f.IsSuper ? SuperWidth : SpecialWidth;
            Color accent = f.IsSuper ? Super : Special;
            // 使えるようになった: 同じ形の枠が外へ広がって消える。
            float ghost = sinceReady / 0.42f;
            if (ghost >= 0f && ghost < 1f)
            {
                float grow = 1f + 26f * UiEase.Expo(ghost) / Height;
                Frame(b, w, grow, 7f * (1f - ghost), ActParts.Fade(f.IsSuper ? Rainbow(time) : accent, 1f - ghost));
            }
            b.Save();
            Skin.ClipBlade(b, w, Height, Lean, Cut);
            float white = Mathf.Exp(-13f * Mathf.Max(0f, sinceReady)) * light;
            if (white > 0.02f)
            {
                b.Rect(0f, 0f, w * 1.6f, Height, new Color(1f, 1f, 1f, 0.9f * white));
            }
            if (sinceUsed < 0.3f)
            {
                // 使った瞬間は白く、すぐに技の色へ変わって抜ける。
                Color burst = Color.Lerp(accent, Color.white, Mathf.Exp(-38f * sinceUsed));
                b.Rect(0f, 0f, w * 1.6f, Height, ActParts.Fade(burst, (1f - sinceUsed / 0.3f) * (sinceUsed < 0.034f ? light : 0.8f)));
            }
            Sweep(b, w, sinceReady - 0.03f, 0.95f * light);
            if (f.IsSuper && f.Ready && !f.InUse)
            {
                Sweep(b, w, beat * 0.7f, 0.7f * light);
            }
            if (f.Line >= 0f && !f.Ready)
            {
                // 必殺技を出せる量の印（虹色。数字にかからないように、上と下の端だけ）。
                float x = (f.Line - 0.5f) * w - (f.Line > 0.985f ? 3f : 0f);
                RainbowTick(b, x, Height * 0.5f - 6f, 12f, time);
                RainbowTick(b, x, -Height * 0.5f + 5f, 10f, time + 0.25f);
            }
            b.Restore();
            if (f.IsSuper && f.Ready && !f.InUse)
            {
                RainbowEdge(b, w, time);
            }
        }

        private static Color Rainbow(float time) => Color.HSVToRGB(Mathf.Repeat(time / 1.2f, 1f), 0.65f, 1f);

        // 札と同じ形の枠（grow 倍）。
        private static void Frame(ShapeBrush b, float w, float grow, float thick, Color color)
        {
            float half = Height * 0.5f;
            float s = half * Lean;
            b.Save();
            b.Scale(grow);
            _frame[0] = new Vector2(-w * 0.5f - s, -half);
            _frame[1] = new Vector2(w * 0.5f - s, -half);
            _frame[2] = new Vector2(w * 0.5f + s, half);
            _frame[3] = new Vector2(-w * 0.5f + s, half);
            b.Polyline(_frame, 4, true, thick / grow, color);
            b.Restore();
        }

        private static readonly Vector2[] _frame = new Vector2[4];

        // 札の中を、札と同じ傾きの白い面が左から右へ走る。
        private static void Sweep(ShapeBrush b, float w, float age, float strength)
        {
            float t = age / 0.34f;
            if (t < 0f || t >= 1f)
            {
                return;
            }
            float x = Mathf.Lerp(-w * 0.62f, w * 0.62f, UiEase.InOutCubic(t));
            float wide = w * 0.24f * Mathf.Sin(t * Mathf.PI);
            b.Slant(x, 0f, wide, Height, Lean, new Color(1f, 1f, 1f, strength));
            b.Slant(x - wide * 0.5f - 7f, 0f, 4f, Height, Lean, new Color(1f, 1f, 1f, strength * 0.7f));
        }

        // 虹色の短い線（色は上へ流れる）。
        private static void RainbowTick(ShapeBrush b, float x, float y, float height, float time)
        {
            b.Slant(x + y * Lean, y, 8f, height, Lean, Skin.Ink);
            const int steps = 3;
            for (int i = 0; i < steps; i++)
            {
                float at = y + height * ((i + 0.5f) / steps - 0.5f);
                b.Slant(x + at * Lean, at, 4.5f, height / steps + 0.5f, Lean, Color.HSVToRGB(Mathf.Repeat(i / 9f - time / 1.2f, 1f), 0.6f, 1f));
            }
        }

        // 左と下の縁を虹色に流す。
        private static void RainbowEdge(ShapeBrush b, float w, float time)
        {
            const int steps = 14;
            float half = Height * 0.5f;
            float s = half * Lean;
            float cut = Height * Cut;
            float run = w - cut * 0.9f;
            for (int i = 0; i < steps; i++)
            {
                float from = -w * 0.5f - s - Edge + run * i / steps;
                b.Slant(from + run / steps * 0.5f, -half - Edge * 0.5f, run / steps + 0.6f, Edge, Lean, Color.HSVToRGB(Mathf.Repeat(i / 14f - time / 1.4f, 1f), 0.62f, 1f));
            }
            for (int i = 0; i < 5; i++)
            {
                float tall = (Height - Edge) / 5f;
                float y = -half + tall * (i + 0.5f);
                b.Slant(-w * 0.5f - Edge * 0.5f - Edge * Lean * 0.5f + y * Lean, y, Edge, tall + 0.6f, Lean, Color.HSVToRGB(Mathf.Repeat(-(i + 1) / 14f - time / 1.4f, 1f), 0.62f, 1f));
            }
        }

        // ---------------------------------------------------------------- 周りの札

        /// <summary>逆転の恩恵の印（上向きの山形と順位）。flash は 0〜1 で白く光る。</summary>
        public static void Buff(ShapeBrush b, string rank, float alpha, float scale, float flash, Color color)
        {
            const float w = 84f;
            const float h = 25f;
            b.Save();
            b.Scale(scale);
            b.Alpha *= alpha;
            Color face = Color.Lerp(color, Color.white, flash);
            HudSkin.EdgePlate(b, w, h, Skin.Ink, face, new Vector2(-3f, -3f));
            b.Slant(-w * 0.5f + 14f, 0f, 28f, h, Lean, face);
            HudGlyphs.ChevronUp(b, -w * 0.5f + 14f, 0f, 15f, Skin.Ink);
            b.Text(rank, 13f, -6f, 12f, 0.5f, face, 0.03f);
            b.Restore();
        }

        /// <summary>頭上の通知の札の面（真ん中から左右へ開く）。open は開き具合、cover は白い光の濃さ。戻り値は、上に書く文字の濃さ。</summary>
        public static float Notice(ShapeBrush b, float width, float height, float open, float cover, Color color)
        {
            float w = Mathf.Max(0.5f, width * open);
            HudSkin.EdgePlate(b, w, height, Color.Lerp(Skin.Ink, Color.Lerp(color, Color.white, cover), cover), color, new Vector2(-3f, -3f));
            return open > 0.85f ? 1f - cover : 0f;
        }

        /// <summary>
        /// 拾ったアイテムの札の面（中の絵と文字は SkillHud が重ねる）。色の面が左から右へ走り（run）、右へ剥がれて（peel）中身が見える。終わりは
        /// 同じ面が左から覆って（cover）右へ抜ける（gone）。whiten は出た瞬間の白さ。
        /// </summary>
        public static void Pickup(ShapeBrush b, float w, float h, Color accent, float run, float peel, float cover, float gone, float whiten)
        {
            float left = -w * 0.5f;
            if (peel > 0f && cover < 1f)
            {
                HudSkin.EdgePlate(b, w, h, Skin.Ink, accent, new Vector2(-5f, -5f), 0.2f, Lean * 0.6f);
                // 左の、アイテムの色の面（絵の下）。
                b.Save();
                Skin.ClipBlade(b, w, h, Lean * 0.6f, 0.2f);
                b.Slant(left + h * 0.44f, 0f, h * 0.88f, h, Lean * 0.6f, Color.Lerp(accent, Skin.Ink, 0.35f));
                b.Restore();
            }
            float from = gone > 0f || cover > 0f ? gone : peel;
            float to = gone > 0f || cover > 0f ? cover : run;
            if (to - from > 0.002f)
            {
                b.Slant(left + w * (from + to) * 0.5f, 0f, w * (to - from), h, Lean * 0.6f, Color.Lerp(accent, Color.white, whiten));
            }
        }

        /// <summary>ローカル対戦の、技の札の上の名前の面（プレイヤーの色の刃。width は文字の幅）。</summary>
        public static void NameFace(ShapeBrush b, float width, Color color)
        {
            b.Slant(-3f, -3f, width + 24f, 20f, Lean, Skin.Ink);
            b.Slant(0f, 0f, width + 24f, 20f, Lean, color);
        }
    }
}
