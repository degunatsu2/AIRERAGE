using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 確認の窓の後ろの帯（docs/15 6.80）。今の時刻だけから描く。左右から 2 本の線が走って真ん中ですれ違い、上下へ開いて暗い帯になる。帯の縁の斜めの縞は、
    /// 上と下で逆にゆっくり流れる。窓そのもの（白い札）は ConfirmDialog が <see cref="Plate"/> の大きさで開く。
    /// </summary>
    public static class DialogAct
    {
        /// <summary>線がすれ違う時刻と、開き終わる時刻（秒）。決定を受け付け始めるまで（0.2 秒）に終える。</summary>
        public const float Cross = 0.06f;
        public const float Settled = 0.2f;

        /// <summary>帯の高さ。</summary>
        public const float BandHeight = 500f;
        private const float Edge = 20f;

        /// <summary>後ろを暗くする濃さ（0〜1）。</summary>
        public static float Dim(float t) => UiEase.OutCubic(UiEase.Clamp01(t / 0.12f));

        /// <summary>窓の大きさ（横・縦の倍率）。横の線から、縦に開く。</summary>
        public static Vector2 Plate(float t)
        {
            float p = UiEase.Clamp01((t - Cross) / (Settled - Cross));
            return p <= 0f ? new Vector2(1f, 0f) : new Vector2(Mathf.LerpUnclamped(1.12f, 1f, UiEase.SnapOut(p)), UiEase.OutBack(p, 1.1f));
        }

        public static void Paint(ShapeBrush b, float width, float t, Color accent)
        {
            float slant = ScreenCuts.Slant;
            float reach = width + 400f;
            float run = UiEase.Clamp01(t / Cross);
            float open = UiEase.SnapOut(UiEase.Clamp01((t - Cross) / (Settled - Cross)));
            if (open <= 0f)
            {
                // 2 本の線: 上は左から、下は右から。
                float length = reach * UiEase.InCubic(run);
                b.Slant(-reach * 0.5f + length * 0.5f, 5f, length, 9f, slant, accent);
                b.Slant(reach * 0.5f - length * 0.5f, -5f, length, 9f, slant, Color.white);
                return;
            }
            float h = BandHeight * open;
            b.Rect(0f, 0f, reach, h, new Color(ActParts.Ink.r, ActParts.Ink.g, ActParts.Ink.b, 0.86f));
            for (int side = -1; side <= 1; side += 2)
            {
                float y = side * h * 0.5f;
                b.Rect(0f, y, reach, Edge, ActParts.Ink);
                b.Save();
                b.ClipRect(0f, y, reach, Edge);
                float flow = Mathf.Repeat(t * 46f * side, 56f);
                for (float x = -reach * 0.5f - 60f + flow; x < reach * 0.5f + 60f; x += 56f)
                {
                    b.Slant(x, y, 28f, Edge + 2f, 1f, accent);
                }
                b.Restore();
                b.Rect(0f, y - side * (Edge * 0.5f + 5f), reach, 3f, ActParts.Fade(Color.white, 0.85f));
            }
        }
    }
}
