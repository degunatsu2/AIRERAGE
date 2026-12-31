using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 告知の札（NoticeBlade）の「呼び出し」（ユーザーの要望、2026-12-31: 音ではなく見た目で目立たせる）。大事な告知は、いつもの大きさで静かに出る
    /// のではなく、
    /// 1. タイマーの後ろから、細い刃が 3 本、右へ走り抜ける（0〜0.3 秒）。
    /// 2. 札が Big 倍の大きさで、種類の色で塗りつぶした姿で飛び出す。文字は 1 字ずつ打ち込まれ、面の中を矢じりが右へ流れる。2 回、白黒が入れ替わる。
    /// 3. HoldSeconds 秒見せたら、いつもの大きさへ縮みながら、色の面が左から剥がれて、墨の札（NoticeBlade）になる。
    /// 座標は NoticeBlade と同じ（札の真ん中が原点で上が正。大きさは札の方で掛ける）。age は札がせり出し始めてからの秒。
    /// キルログのようによく出る札には使わない（どれも大きく出ると、どれも目立たない）。
    /// </summary>
    public static class NoticeCall
    {
        /// <summary>呼び出しの間の大きさ（いつもの札の何倍か）。</summary>
        public const float Big = 1.6f;

        /// <summary>大きいまま見せる長さと、いつもの札に戻るまでの長さ（秒）。</summary>
        public const float HoldSeconds = 1.05f;
        public const float SettleSeconds = 0.26f;
        public const float Seconds = HoldSeconds + SettleSeconds;

        private const float LetterStep = 0.026f;
        private const float LetterAt = 0.10f;
        private const float LetterSeconds = 0.16f;
        private const float Tracking = 0.05f;
        private const float MostSize = 16f;
        private const float Inset = 14f;

        private static readonly float[] Blinks = { 0.36f, 0.52f };
        // 白黒が入れ替わっている長さ（60 コマで 4 コマと 3 コマ）。
        private const float FirstBlink = 0.066f;
        private const float BlinkSeconds = 0.05f;
        private static readonly List<float> Lefts = new List<float>();
        private static readonly Vector2[] Corners = new Vector2[6];

        /// <summary>今の大きさ（いつもの札の何倍か）。</summary>
        public static float Grow(float age) => Mathf.Lerp(Big, 1f, UiEase.Glide(UiEase.Span(age, HoldSeconds, SettleSeconds)));

        /// <summary>色の面が剥がれた割合（0 = 全部覆っている → 1 = いつもの札）。</summary>
        public static float Peel(float age) => UiEase.Glide(UiEase.Span(age, HoldSeconds + 0.03f, SettleSeconds));

        /// <summary>札より奥を走り抜ける 3 本の刃と、札の先で弾ける破片。</summary>
        public static void Whip(ShapeBrush b, float width, float lean, float age, Color color)
        {
            float left = -width * 0.5f;
            for (int i = 2; i >= 0; i--)
            {
                float u = UiEase.Span(age, 0.035f * i, 0.30f);
                if (u <= 0f || u >= 1f)
                {
                    continue;
                }
                float far = width * (1.55f - 0.22f * i);
                float head = left + far * UiEase.Expo(u);
                float tail = left + far * UiEase.InCubic(u);
                float y = i == 0 ? 0f : i == 1 ? 12f : -13f;
                float high = i == 0 ? 12f : 5f;
                b.Slant((head + tail) * 0.5f + y * lean, y, head - tail, high, lean, i == 0 ? Color.white : i == 1 ? color : Skin.Ink);
            }
            ActParts.Shards(b, new Vector2(width * 0.5f, 0f), 41, 9, 0f, 62f, 6f, 78f, 11f, UiEase.Span(age, 0.06f, 0.42f), Color.white, color, Skin.Ink);
        }

        /// <summary>白黒が入れ替わっている間か。点滅を抑える設定（A-6）では入れ替えない。</summary>
        public static bool Inverted(float age, float flash)
        {
            if (flash < 0.5f)
            {
                return false;
            }
            if (age < FirstBlink)
            {
                return true;
            }
            foreach (float at in Blinks)
            {
                if (age >= at && age < at + BlinkSeconds)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 札を覆う色の面と、その上の文字。title が筆の字で書けないとき（日本語の名前が入るとき）は null を渡し、呼ぶ側が
        /// <see cref="TitleBox"/> の中に字体で書く。seconds が負なら秒の面はない。quiet は、点滅を抑える設定（A-6）。
        /// </summary>
        public static void Cover(ShapeBrush b, float width, float lean, float age, string title, string seconds, Color color, bool rainbow, float time, float flash)
        {
            float peel = Peel(age);
            if (peel >= 1f)
            {
                return;
            }
            const float h = NoticeBlade.Height;
            float w = width - h * lean;
            float edge = -w * 0.5f + w * peel;
            b.Save();
            b.ClipHalf(new Vector2(edge, 0f), new Vector2(1f, -lean));
            // またたき: 色あせさせず、紙を裏返したように、白い面と墨の字へ入れ替える（出た瞬間と、読ませている間の 2 回）。
            bool inverted = Inverted(age, flash);
            NoticeBlade.Band(b, w, h, lean, color, rainbow, time);
            if (inverted)
            {
                b.Slant(0f, 0f, w, h, lean, Skin.Paper);
            }
            b.Save();
            Skin.ClipBlade(b, w, h, lean);
            // 右へ流れる矢じり（面と同じ色みの、少し明るい色）。
            const float step = 46f;
            Color tone = inverted ? Skin.PaperDim : rainbow ? new Color(1f, 1f, 1f, 0.3f) : Color.Lerp(color, Color.white, 0.28f);
            float slide = Mathf.Repeat(time * 120f, step);
            for (float x = -w * 0.5f - step * 2f + slide; x < w * 0.5f + step; x += step)
            {
                const float thick = 19f;
                const float tip = 15f;
                Corners[0] = new Vector2(x, -h * 0.5f);
                Corners[1] = new Vector2(x + thick, -h * 0.5f);
                Corners[2] = new Vector2(x + thick + tip, 0f);
                Corners[3] = new Vector2(x + tip, 0f);
                b.Quad(Corners[0], Corners[1], Corners[2], Corners[3], tone);
                b.Quad(Corners[3], Corners[2], new Vector2(x + thick, h * 0.5f), new Vector2(x, h * 0.5f), tone);
            }
            b.Restore();
            Color ink = rainbow || inverted ? Skin.Ink : Skin.On(color);
            if (seconds != null)
            {
                float at = (w - NoticeBlade.Block) * 0.5f;
                b.Slant(at, 0f, NoticeBlade.Block, h, lean, Skin.Ink);
                float punch = 1f + 0.9f * (1f - UiEase.Expo(UiEase.Span(age, 0.12f, 0.24f)));
                float size = 20f * punch;
                b.Text(seconds, at, -size * 0.5f, size, 0.5f, rainbow ? Color.white : Color.Lerp(color, Color.white, 0.35f));
            }
            if (title != null)
            {
                Rect box = TitleBox(width, lean, seconds != null);
                float size = Mathf.Min(MostSize, box.width / Mathf.Max(0.1f, ShapeBrush.Width(title, 1f, Tracking)));
                ShapeBrush.Layout(title, size, 0f, Tracking, Lefts);
                for (int i = 0; i < title.Length; i++)
                {
                    float u = UiEase.Span(age, LetterAt + LetterStep * i, LetterSeconds);
                    if (u <= 0f || title[i] == ' ')
                    {
                        continue;
                    }
                    float big = Mathf.Lerp(2.3f, 1f, UiEase.Expo(u));
                    b.Save();
                    b.Move(box.xMin + Lefts[i], box.center.y - size * 0.5f * big);
                    b.Scale(big);
                    b.Letter(title[i], size, u < 0.45f && !inverted ? Color.white : ink);
                    b.Restore();
                }
            }
            if (peel > 0f)
            {
                b.Slant(edge + 3f, 0f, 6f, h, lean, Color.white);
            }
            b.Restore();
        }

        /// <summary>呼び出しの間の文字の場所（札の座標。真ん中の行）。</summary>
        public static Rect TitleBox(float width, float lean, bool seconds)
        {
            float left = NoticeBlade.LeftAt(width, lean) + Inset;
            float right = -NoticeBlade.LeftAt(width, lean) - (seconds ? NoticeBlade.Block : 0f) - 10f;
            return new Rect(left, -10f, Mathf.Max(1f, right - left), 20f);
        }
    }
}
