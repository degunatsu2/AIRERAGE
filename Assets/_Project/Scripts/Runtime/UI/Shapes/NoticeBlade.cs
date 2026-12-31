using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// タイマーの右に並ぶ告知の札の絵（docs/15 6.84。置き場所と文字は NoticeHud）。墨の刃の下に種類の色の太い縁、秒を数える札は右に種類の色の面を
    /// 置いて、数字をその上に書く。左の斜めの縁は、タイマーの台形の右の縁と同じ傾き。座標は札（斜めの分と縁を含む）の真ん中が原点で、上が正。
    /// </summary>
    public static class NoticeBlade
    {
        /// <summary>札の高さ（下の縁を含む）と、下の縁の太さ。</summary>
        public const float Height = 36f;
        public const float Edge = 3.5f;

        /// <summary>秒の面の幅。</summary>
        public const float Block = 52f;

        /// <summary>墨の面の真ん中の高さ。</summary>
        public const float Middle = Edge * 0.5f;

        private const float Face = Height - Edge;

        /// <summary>面。seconds なら右に秒の面を置く。flash（0〜1）で秒の面が白く光る。</summary>
        public static void Paint(ShapeBrush b, float width, float lean, bool seconds, Color color, bool rainbow, float time, float flash)
        {
            float w = width - Height * lean;
            b.Save();
            b.Move(-Edge * 0.5f * lean, -Height * 0.5f + Edge * 0.5f);
            Band(b, w, Edge + 0.8f, lean, color, rainbow, time);
            b.Restore();
            b.Save();
            b.Move(Middle * lean, Middle);
            Skin.Blade(b, w, Face, Skin.Ink, 0f, lean);
            if (seconds)
            {
                b.Save();
                Skin.ClipBlade(b, w, Face, lean);
                b.Move((w - Block) * 0.5f, 0f);
                Band(b, Block, Face + 1f, lean, Color.Lerp(color, Color.white, 0.75f * flash), rainbow, time + 0.3f);
                b.Restore();
            }
            b.Restore();
        }

        /// <summary>秒の数字を書く所の真ん中（札の座標）。</summary>
        public static Vector2 SecondsAt(float width, float lean) => new Vector2((width - Height * lean - Block) * 0.5f + Middle * lean, Middle);

        /// <summary>高さの真ん中の行の、墨の面の左の端。</summary>
        public static float LeftAt(float width, float lean) => -(width - Height * lean) * 0.5f;

        /// <summary>札を覆う色の面。peel（0〜1）で左から剥がれ、剥がれる縁は白い線。</summary>
        public static void Cover(ShapeBrush b, float width, float lean, float peel, Color color, bool rainbow, float time)
        {
            if (peel >= 1f)
            {
                return;
            }
            float w = width - Height * lean;
            float left = -w * 0.5f + w * Mathf.Max(0f, peel);
            float rest = w * 0.5f - left;
            b.Save();
            b.Move((left + w * 0.5f) * 0.5f, 0f);
            Band(b, rest, Height, lean, color, rainbow, time);
            b.Restore();
            if (peel > 0f)
            {
                b.Slant(left + 2.5f, 0f, 5f, Height, lean, Color.white);
            }
        }

        // 1 色か、流れる虹色の面。
        internal static void Band(ShapeBrush b, float w, float h, float lean, Color color, bool rainbow, float time)
        {
            if (!rainbow)
            {
                b.Slant(0f, 0f, w, h, lean, color);
                return;
            }
            int steps = Mathf.Max(3, Mathf.CeilToInt(w / 22f));
            float step = w / steps;
            for (int i = 0; i < steps; i++)
            {
                Color hue = Color.HSVToRGB(Mathf.Repeat(i * step / 190f - time * 0.65f, 1f), 0.6f, 1f);
                b.Slant(-w * 0.5f + step * (i + 0.5f), 0f, step + (i < steps - 1 ? 0.6f : 0f), h, lean, hue);
            }
        }
    }
}
