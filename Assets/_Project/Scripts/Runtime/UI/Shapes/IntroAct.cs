using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 試合の始まりの演出の、空撮から試合の画面へ飛び込む所（docs/15 6.80）: 手描きの集中線のように 2 コマごとに形の変わる線が濃くなっていき、
    /// ステージの名前の縁取りの文字がカメラの横を通り過ぎて、白い光の瞬間に輪と破片が弾ける。時刻は演出の基準の秒（MatchIntroTimeline）。
    /// </summary>
    public static class IntroAct
    {
        // 集中線の形を変える間（秒。24 コマの絵で 2 コマ打ち）。
        private const float StepSeconds = 1f / 24f;
        private const int LineCount = 84;

        /// <summary>
        /// 1 枚を描く。dive は集中線の始まりからの秒、flash は白い光までの秒（dive の始まりから）、stage はステージの名前（字の形のない文字を含む
        /// ときは描かない）。
        /// </summary>
        public static void Paint(ShapeBrush b, float width, float dive, float flash, string stage, Color accent, float light)
        {
            if (dive < 0f || dive > flash + 0.6f)
            {
                return;
            }
            float corner = Mathf.Sqrt(width * width * 0.25f + 540f * 540f) + 40f;
            float after = dive - flash;
            if (after < 0.1f)
            {
                Lines(b, corner, dive, UiEase.Clamp01(dive / flash), after > 0f ? 1f - after / 0.1f : 1f, accent);
            }
            Name(b, width, dive, flash, stage, accent);
            if (after < 0f)
            {
                return;
            }
            if (after < 0.05f && light > 0.5f)
            {
                b.Rect(0f, 0f, width + 80f, 1160f, ActParts.Fade(Color.white, after < 0.034f ? 0.95f : 0.6f));
            }
            float ring = UiEase.Expo(UiEase.Span(after, 0f, 0.5f));
            float thin = 1f - UiEase.Span(after, 0.05f, 0.45f);
            if (thin > 0f)
            {
                b.Ring(Vector2.zero, 40f + 900f * ring, 150f * thin * thin, 4, 45f * ring, accent);
                b.Ring(Vector2.zero, 20f + 640f * ring, 46f * thin, 4, -20f - 60f * ring, Color.white);
            }
            ActParts.Shards(b, Vector2.zero, 21, 22, 0f, 180f, 120f, 1050f, 70f, UiEase.Span(after, 0f, 0.6f), Color.white, accent, ActParts.Ink);
        }

        // 集中線（外が太く、内へとがる三角）。奥へ飛び込むほど内側まで届き、数も増える。
        private static void Lines(ShapeBrush b, float corner, float t, float progress, float alpha, Color accent)
        {
            int step = Mathf.FloorToInt(t / StepSeconds);
            int count = Mathf.RoundToInt(LineCount * Mathf.Lerp(0.35f, 1f, progress));
            for (int i = 0; i < count; i++)
            {
                float a = (i + ActParts.Noise(step, i) * 0.9f) * 360f / count;
                float near = corner * Mathf.Lerp(0.78f, 0.3f, UiEase.InCubic(progress)) * (0.8f + 0.5f * ActParts.Noise(step, i + 200));
                float thick = Mathf.Lerp(5f, 30f, UiEase.InCubic(progress)) * (0.3f + ActParts.Noise(step, i + 400));
                Vector2 along = ShapeBrush.Direction(a);
                var side = new Vector2(-along.y, along.x);
                Color color = i % 9 == 0 ? accent : i % 9 == 4 ? ActParts.Ink : Color.white;
                b.Triangle(along * near, along * corner + side * thick, along * corner - side * thick, ActParts.Fade(color, (0.45f + 0.5f * progress) * alpha));
            }
        }

        // ステージの名前の縁取りの文字が、奥から来て、こちらの横を通り過ぎる。
        private static void Name(ShapeBrush b, float width, float dive, float flash, string stage, Color accent)
        {
            float t = UiEase.Span(dive, flash - 0.24f, 0.42f);
            if (t <= 0f || t >= 1f || string.IsNullOrEmpty(stage) || !DecisionAct.CanDraw(stage))
            {
                return;
            }
            float size = width * 0.5f / Mathf.Max(0.01f, ShapeBrush.Width(stage, 1f, 0.05f));
            float near = UiEase.InQuint(t);
            for (int i = 0; i < 3; i++)
            {
                float scale = Mathf.Lerp(0.4f, 1f, t) + (5.5f - i * 1.3f) * near;
                b.Save();
                b.Rotate(-4f * near);
                b.Scale(scale);
                Color color = i == 0 ? Color.white : accent;
                b.TextOutline(stage, 0f, -size * 0.5f, size, 0.5f, (i == 0 ? 6f : 4f) / scale, ActParts.Fade(color, (i == 0 ? 0.95f : 0.6f) * Mathf.Min(1f, t * 6f)), 0.05f);
                b.Restore();
            }
        }
    }
}
