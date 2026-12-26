using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// コンボの表示（docs/15 6.80）: 画面の左の端から突き出す斜めの刃に、大きな数・COMBO・もらえるコイン・相手ののけぞりの残り。
    /// 当てるたびに、刃が伸びて戻り、数が打ち付けられる（はじめの 2 コマは白黒が反転）。段階（<see cref="PraiseAct"/>）が上がると色が変わり、
    /// 色の光が刃を走り抜ける。コンボの数が決まると、刃が一度引いてから、段階の褒め言葉を先から打ち出す。最後は刃ごと左へ抜ける。
    /// </summary>
    public sealed class ComboAct
    {
        /// <summary>刃の高さと、いちばん短いときの長さ。</summary>
        public const float Height = 128f;
        public const float Length = 350f;

        /// <summary>消えるときの長さ（秒）。</summary>
        public const float Exit = 0.24f;

        private readonly PraiseAct _praise = new PraiseAct();
        private static readonly Color Gold = new Color(1f, 0.9f, 0.45f);

        /// <summary>1 つ分の様子。</summary>
        public struct Look
        {
            /// <summary>左の端と、刃の真ん中の高さ（描く座標）。</summary>
            public float Left;
            public float Y;
            public int Count;
            /// <summary>見せるコインの枚数（数え上げの途中は小数）。</summary>
            public float Coins;
            /// <summary>相手ののけぞりの残り（0〜1）。</summary>
            public float Hitstun;
            /// <summary>数が最後に増えてからの秒。</summary>
            public float Age;
            /// <summary>出てからの秒。</summary>
            public float Born;
            /// <summary>コンボが終わってからの秒（続いていれば負）と、終わってから残す秒。</summary>
            public float Ended;
            public float Linger;
            public float Alpha;
            public bool Quiet;
        }

        /// <summary>count のときの色。</summary>
        public static Color Tier(int count) => PraiseAct.Colors[PraiseAct.StageOf(count)];

        /// <summary>消えていく進み（0〜1）。</summary>
        public static float Leaving(in Look look) => UiEase.InQuint(UiEase.Span(look.Ended, look.Linger - Exit, Exit));

        /// <summary>名前などを重ねる場所（刃の左の端から）と、その横のずれ。</summary>
        public static float Slide(in Look look) =>
            -(Length + 200f) * (1f - UiEase.Expo(UiEase.Span(look.Born, 0f, 0.2f))) - (Length + 260f + PraiseAct.Length(PraiseAct.StageOf(look.Count))) * Leaving(look);

        /// <summary>1 つ分を描く。screen は画面の幅（褒め言葉の飾りが横切る長さ）。</summary>
        public void Paint(ShapeBrush b, in Look look, float screen = 1920f)
        {
            float leave = Leaving(look);
            if (look.Alpha <= 0f || leave >= 1f)
            {
                return;
            }
            Color tier = Tier(look.Count);
            int stage = PraiseAct.StageOf(look.Count);
            bool stepped = stage > 0 && look.Count == PraiseAct.CountOf(stage) && look.Age < 0.4f;
            float kick = 1f - UiEase.Expo(UiEase.Span(look.Age, 0f, 0.3f));
            bool invert = !look.Quiet && look.Age < 0.034f && look.Ended < 0f;
            float extra = Mathf.Min(look.Count, 14) * 9f;
            // 数が決まると、刃が引いて（溜め）、褒め言葉を打ち出す勢いで伸びて戻る。
            float draw = look.Ended < 0f ? 0f : look.Ended < PraiseAct.LaunchAt
                ? -54f * UiEase.OutCubic(look.Ended / PraiseAct.LaunchAt)
                : 64f * (1f - UiEase.Expo(UiEase.Span(look.Ended, PraiseAct.LaunchAt, 0.34f)));
            float right = Length + extra + 70f * kick + draw;
            b.Save();
            b.Alpha = look.Alpha;
            b.Move(look.Left + Slide(look), look.Y);
            float tip = Length + extra - 6f;
            if (look.Ended >= 0f)
            {
                _praise.PaintBack(b, stage, look.Ended, tip, 0f, screen, look.Quiet);
                _praise.Paint(b, stage, look.Ended, tip, 0f, look.Quiet);
            }
            // 後ろの色の刃（大きく動く）→ 黒い刃。
            Blade(b, right + 24f + 60f * kick, Height + 14f, 0f, tier);
            Blade(b, right, Height, 0f, invert ? Color.white : ActParts.Fade(ActParts.Ink, 0.93f));
            if (stepped)
            {
                // 5・10 になったとき、色の光が左から右へ走る。
                float p = UiEase.Expo(UiEase.Span(look.Age, 0f, 0.36f));
                float x = Mathf.Lerp(-200f, right + 200f, p);
                b.Save();
                b.ClipRect(right * 0.5f - 100f, 0f, right + 200f, Height);
                b.Slant(x, 0f, 190f * (1f - p) + 20f, Height + 20f, ScreenCuts.Slant, ActParts.Fade(tier, 0.95f));
                b.Restore();
            }
            Color ink = invert ? ActParts.Ink : Color.white;
            // 数。
            string count = CountText(look.Count);
            const float Size = 78f;
            float w = ShapeBrush.Width(count, Size, 0.02f);
            float slam = UiEase.Expo(UiEase.Span(look.Age, 0f, 0.16f));
            float shake = look.Quiet ? 0f : 7f * (1f - UiEase.Span(look.Age, 0f, 0.12f));
            int beat = Mathf.FloorToInt(look.Age * 60f);
            b.Save();
            b.Move(40f + w * 0.5f + (ActParts.Noise(beat, 1) - 0.5f) * shake, 12f + (ActParts.Noise(beat, 2) - 0.5f) * shake);
            b.Rotate(-7f * (1f - slam));
            b.Scale(Mathf.Lerp(1.75f, 1f, slam));
            b.Lean(0.14f);
            if (!invert)
            {
                b.Text(count, 5f, -Size * 0.5f - 5f, Size, 0.5f, tier, 0.02f);
            }
            b.Text(count, 0f, -Size * 0.5f, Size, 0.5f, ink, 0.02f);
            b.Restore();
            // COMBO と、もらえるコイン。
            float tx = 40f + w + 26f;
            b.Save();
            b.Lean(0.14f);
            b.Text("COMBO", tx, 24f, 25f, 0f, ink, 0.06f);
            float coin = 1f + 0.35f * kick;
            float cy = -10f;
            b.Regular(new Vector2(tx + 13f, cy), 15f * coin, 8, 22.5f, invert ? ActParts.Ink : Gold);
            b.Diamond(new Vector2(tx + 13f, cy), 7f * coin, invert ? Color.white : new Color(0.72f, 0.46f, 0.06f));
            b.Text("+" + CountText(Mathf.RoundToInt(look.Coins)), tx + 38f, cy - 13f, 27f, 0f, invert ? ActParts.Ink : Gold, 0.02f);
            b.Restore();
            // のけぞりの残り（刃の下の辺に沿う、斜めの線）。
            float y = -Height * 0.5f + 15f;
            float full = Length + extra - 96f;
            Bar(b, 34f, full, y, 9f, invert ? ActParts.Fade(ActParts.Ink, 0.25f) : new Color(1f, 1f, 1f, 0.16f));
            if (look.Hitstun > 0f)
            {
                Color fill = Color.Lerp(new Color(1f, 0.2f, 0.16f), invert ? ActParts.Ink : tier, UiEase.Clamp01(look.Hitstun * 3f));
                Bar(b, 34f, full * look.Hitstun, y, 9f, fill);
                Bar(b, 34f + full * look.Hitstun - 5f, 10f, y, 15f, invert ? ActParts.Ink : Color.white);
            }
            b.Restore();
        }

        private static void Blade(ShapeBrush b, float right, float height, float y, Color color)
        {
            float h = height * 0.5f;
            float s = h * ScreenCuts.Slant;
            b.Quad(new Vector2(-60f, y - h), new Vector2(right - s, y - h), new Vector2(right + s, y + h), new Vector2(-60f, y + h), color);
        }

        private static void Bar(ShapeBrush b, float left, float length, float y, float height, Color color)
        {
            float h = height * 0.5f;
            float s = h * ScreenCuts.Slant;
            b.Quad(new Vector2(left - s, y - h), new Vector2(left + length - s, y - h), new Vector2(left + length + s, y + h), new Vector2(left + s, y + h), color);
        }

        // 数の文字（毎フレーム文字列を作らない）。
        private static readonly string[] Numbers = new string[1000];

        private static string CountText(int value)
        {
            if (value < 0 || value >= Numbers.Length)
            {
                return value.ToString();
            }
            return Numbers[value] ??= value.ToString();
        }
    }
}
