using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 復帰の瞬間（docs/15 6.80）: 上から細い光の線が降り、足もとに当たった瞬間（<see cref="Land"/>。音 Respawn の山）に太い柱になって、縦の帯に分かれながら
    /// 外へ開いて消える。足もとでは菱形の輪が 2 つ広がり、破片が上へ舞う。柱の真ん中はすぐに空いて、戻ってきたキャラクターが見える。
    /// </summary>
    public sealed class RespawnAct
    {
        /// <summary>全体の長さと、光が足もとに当たる時刻（秒）。</summary>
        public const float Seconds = 0.72f;
        public const float Land = 0.09f;

        /// <summary>1 枚を描く。at はキャラクターの真ん中（描く座標）、metre は 1m の大きさ（描く座標）、t は始まってからの秒。</summary>
        public void Paint(ShapeBrush b, Vector2 at, float metre, float t, int seed, Color color)
        {
            if (t < 0f || t >= Seconds)
            {
                return;
            }
            // ステージ全体を映すカメラでも見える大きさに。
            float m = Mathf.Max(metre, 26f);
            float foot = at.y - m * 1.1f;
            const float Sky = 640f;
            if (t < Land)
            {
                float fall = UiEase.InCubic(t / Land);
                float y = Mathf.Lerp(Sky, foot, fall);
                float tail = Mathf.Lerp(Sky + 200f, foot + (Sky - foot) * 0.55f, fall);
                b.Quad(new Vector2(at.x - m * 0.05f, tail), new Vector2(at.x + m * 0.05f, tail), new Vector2(at.x + m * 0.16f, y), new Vector2(at.x - m * 0.16f, y),
                    ActParts.Fade(color, 0f), ActParts.Fade(color, 0f), Color.white, Color.white);
                b.Diamond(new Vector2(at.x, y), m * 0.34f, Color.white);
                return;
            }
            float s = t - Land;
            float height = Sky - foot + 40f;
            // 柱: 縦の帯 7 本が、真ん中から外へ開きながら細くなる（外の帯ほど遅れて消える）。
            const int Strips = 7;
            for (int i = 0; i < Strips; i++)
            {
                float side = i - (Strips - 1) * 0.5f;
                float p = UiEase.Expo(UiEase.Span(s, 0f, 0.34f));
                float gone = UiEase.InCubic(UiEase.Span(s, 0.05f + Mathf.Abs(side) * 0.035f, 0.26f));
                float w = m * 0.42f * (1f - gone) * (1f - 0.4f * p);
                if (w < 0.4f)
                {
                    continue;
                }
                float x = at.x + side * m * Mathf.Lerp(0.16f, 0.62f, p);
                Color root = ActParts.Fade(Mathf.Abs(side) < 1.5f ? Color.white : color, 0.95f);
                // 上へ行くほど薄い。上の端は、帯ごとに長さが違う。
                float top = foot + height * (0.45f + 0.55f * ActParts.Noise(seed, i));
                b.Quad(new Vector2(x - w * 0.5f, foot), new Vector2(x + w * 0.5f, foot), new Vector2(x + w * 0.5f, top), new Vector2(x - w * 0.5f, top),
                    root, root, ActParts.Fade(color, 0f), ActParts.Fade(color, 0f));
            }
            // 足もとの輪（平たい菱形）。
            for (int i = 0; i < 2; i++)
            {
                float p = UiEase.Span(s, i * 0.07f, 0.5f);
                float thin = (1f - p) * (1f - p);
                if (p <= 0f || thin <= 0.01f)
                {
                    continue;
                }
                b.Save();
                b.Move(at.x, foot);
                b.Scale(1f, 0.36f);
                b.Ring(Vector2.zero, m * (0.5f + (i == 0 ? 4.6f : 3f) * UiEase.Expo(p)), m * (i == 0 ? 0.55f : 0.3f) * thin, 4, 0f, i == 0 ? color : Color.white);
                b.Restore();
            }
            // 上へ舞う破片。
            ActParts.Shards(b, new Vector2(at.x, foot), seed + 3, 12, 90f, 62f, m * 0.3f, m * 6f, m * 0.42f, UiEase.Span(s, 0f, 0.55f), color, Color.white);
            // 当たった瞬間の、足もとの横の光。
            float flat = 1f - UiEase.Expo(UiEase.Span(s, 0f, 0.3f));
            if (flat > 0.01f)
            {
                b.Diamond(new Vector2(at.x, foot), m * 0.5f * flat, Color.white);
                b.Triangle(new Vector2(at.x - m * 5.5f * (1f - flat * 0.6f), foot), new Vector2(at.x, foot + m * 0.16f * flat), new Vector2(at.x, foot - m * 0.16f * flat), Color.white);
                b.Triangle(new Vector2(at.x + m * 5.5f * (1f - flat * 0.6f), foot), new Vector2(at.x, foot - m * 0.16f * flat), new Vector2(at.x, foot + m * 0.16f * flat), Color.white);
            }
        }
    }
}
