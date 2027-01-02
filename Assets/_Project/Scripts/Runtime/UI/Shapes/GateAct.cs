using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 試合へ入るときのゲート（D-99 の T12。docs/15 6.80 で図形から描き直した）。今の時刻だけから描く。
    /// - 閉じる: 行き先のステージの色の光の帯が先に走り、その後ろから扉が加速してぶつかる（<see cref="Slam"/>）。合わせ目で火花が上下へ散り、扉が少し
    ///   跳ね返る。左右の扉に半分ずつ付いた錠がかみ合って回り（<see cref="Lock"/>）、そこから名前の札が左右へ開いて、文字が 1 つずつ立ち上がる。
    ///   効果音 UiGateClose の 2 つの山が、この 2 つの時刻。
    /// - 閉じている間: 扉の中の大きな名前の文字と縞がゆっくり流れ、錠がゆっくり回る。
    /// - 開く: 札が合わせ目へ畳まれ、錠が戻り、扉が少し押してから左右へ走る（光の帯が後ろに伸びる）。
    /// </summary>
    public sealed class GateAct
    {
        /// <summary>扉がぶつかる時刻・錠がかかる時刻・閉じる演出の長さ（秒）。</summary>
        public const float Slam = 0.32f;
        public const float Lock = 0.46f;
        public const float CloseSeconds = 0.5f;

        /// <summary>開く演出の長さと、扉が動き出す時刻（秒）。</summary>
        public const float OpenSeconds = 0.56f;
        public const float Release = 0.08f;

        /// <summary>名前の札の大きさ。</summary>
        public static readonly Vector2 PlateSize = new Vector2(760f, 150f);

        private const float LockRadius = 152f;

        private readonly List<float> _lefts = new List<float>();

        public struct Look
        {
            /// <summary>閉じ始めてからの秒と、開き始めてからの秒（開いていなければ負）。</summary>
            public float Close;
            public float Open;

            /// <summary>通しの時刻（閉じている間の流れ）。</summary>
            public float Time;
            public string Name;
            public Color Accent;
            public Color Door;

            /// <summary>光の強さ（A-6 の設定。0〜1）。</summary>
            public float Flash;
        }

        /// <summary>扉の縁が真ん中からどれだけ離れているか（half は、開ききったときの離れ）。</summary>
        public static float Gap(float close, float open, float half)
        {
            if (open >= 0f)
            {
                if (open < Release)
                {
                    return 0f;
                }
                // 加速して走り、画面の外で止まる（効果音の、止まる音の時刻）。
                return half * UiEase.InOutCubic(UiEase.Clamp01((open - Release) / (OpenSeconds - Release - 0.015f)));
            }
            if (close < Slam)
            {
                return half * (1f - Mathf.Pow(UiEase.Clamp01(close / Slam), 2.4f));
            }
            // ぶつかって、少し跳ね返る。
            float s = UiEase.Clamp01((close - Slam) / 0.13f);
            return 26f * Mathf.Sin(s * Mathf.PI) * (1f - s);
        }

        /// <summary>画面の幅が width のとき、扉が画面の外に出きる離れ。</summary>
        public static float Half(float width) => width * 0.5f + 540f * ScreenCuts.Slant + 14f;

        /// <summary>札の出具合（0〜1。日本語の名前の文字も、これに合わせる）。</summary>
        public static float Plate(float close, float open) => open >= 0f
            ? 1f - UiEase.InCubic(UiEase.Clamp01(open / 0.1f))
            : UiEase.SnapOut(UiEase.Clamp01((close - 0.36f) / 0.14f));

        public void Paint(ShapeBrush b, float width, in Look look)
        {
            float half = Half(width);
            float gap = Gap(look.Close, look.Open, half);
            float s = look.Open < 0f ? look.Close - Slam : -1f;
            b.Save();
            if (s >= 0f && s < 0.2f)
            {
                float shake = 13f * (1f - s / 0.2f) * (1f - s / 0.2f);
                int step = (int)(s * 60f);
                b.Move(0f, (ActParts.Noise(step, 4) - 0.5f) * 2f * shake);
            }
            for (int side = 0; side < 2; side++)
            {
                Door(b, half, gap, side == 0 ? -1f : 1f, look);
            }
            if (gap < 40f)
            {
                Seam(b, look, s);
            }
            float plate = Plate(look.Close, look.Open);
            if (plate > 0.01f)
            {
                NamePlate(b, look, plate);
            }
            b.Restore();
        }

        // 扉 1 枚（dir: 左 -1・右 1）と、その縁の前を走る光の帯。
        private static void Door(ShapeBrush b, float half, float gap, float dir, in Look look)
        {
            float slant = ScreenCuts.Slant;
            float edge = dir * gap;
            float far = dir * (half + 700f);
            // 光の帯: 閉じるときは縁の前へ先に走り、ぶつかると縁の太さにつぶれる。開くときは後ろへ伸びる。
            float lead = Mathf.Min(440f * Mathf.Sin(UiEase.Clamp01(gap / half) * Mathf.PI), gap * 0.7f);
            if (lead > 1f)
            {
                float x = edge - dir * lead * 0.5f;
                b.Slant(x, 0f, lead, 1190f, slant, look.Accent);
                b.Slant(edge - dir * (lead + 34f), 0f, 16f, 1190f, slant, Color.white);
                b.Slant(edge - dir * (lead + 70f), 0f, 6f, 1190f, slant, look.Accent);
            }
            // 扉の面。
            float w = Mathf.Abs(far - edge);
            Color deep = Color.Lerp(look.Door, ActParts.Ink, 0.55f);
            var shift = new Vector2(590f * slant, 590f);
            var near = new Vector2(edge, 0f);
            var outer = new Vector2(far, 0f);
            b.Quad(near + shift, outer + shift, outer - shift, near - shift, look.Door, deep, deep, look.Door);
            b.Save();
            b.ClipHalf(near, new Vector2(dir, -dir * slant).normalized);
            b.Move(edge, 0f);
            // 大きな名前の文字（縁だけ）が、上下で逆に流れる。
            if (!string.IsNullOrEmpty(look.Name))
            {
                const float Size = 330f;
                const float Tracking = 0.05f;
                float step = ShapeBrush.Width(look.Name, Size, Tracking) + 240f;
                Color line = ActParts.Fade(look.Accent, 0.3f);
                for (int row = 0; row < 2; row++)
                {
                    b.Save();
                    b.Move(0f, row == 0 ? 330f : -330f);
                    b.Lean(slant);
                    float start = dir < 0f ? -w - step : -step;
                    float flow = Mathf.Repeat(look.Time * 34f * (row == 0 ? 1f : -1f), step);
                    for (float x = start + flow; x < (dir < 0f ? step : w); x += step)
                    {
                        b.TextOutline(look.Name, x, -Size * 0.5f, Size, 0f, 4f, line, Tracking);
                    }
                    b.Restore();
                }
            }
            // 縁の近くの縞と、縁の線。
            for (int i = 0; i < 7; i++)
            {
                float x = dir * (92f + i * 46f + Mathf.Repeat(look.Time * 20f, 46f));
                float thick = 20f * (1f - i / 8f);
                b.Slant(x, 0f, thick, 1190f, slant, ActParts.Fade(look.Accent, 0.2f * (1f - i / 8f)));
            }
            b.Slant(dir * 9f, 0f, 18f, 1190f, slant, look.Accent);
            b.Slant(dir * 20f, 0f, 4f, 1190f, slant, Color.white);
            b.Slant(dir * 50f, 0f, 7f, 1190f, slant, look.Accent);
            // 横のレール 2 本。
            foreach (float y in new[] { 215f, -215f })
            {
                b.Quad(new Vector2(dir * 56f + y * slant, y + 2f), new Vector2(dir * 640f, y + 2f), new Vector2(dir * 640f, y - 2f), new Vector2(dir * 56f + y * slant, y - 2f),
                    ActParts.Fade(look.Accent, 0.7f), ActParts.Fade(look.Accent, 0f), ActParts.Fade(look.Accent, 0f), ActParts.Fade(look.Accent, 0.7f));
            }
            // 錠の半分（扉と一緒に動く）。
            float turn = LockTurn(look);
            if (turn <= 0f || gap > 30f)
            {
                LockShape(b, 0f, look.Accent, 1f);
            }
            b.Restore();
        }

        private static float LockTurn(in Look look) => look.Open >= 0f
            ? 1f - UiEase.InCubic(UiEase.Clamp01(look.Open / Release))
            : UiEase.SnapOut(UiEase.Clamp01((look.Close - (Lock - 0.1f)) / 0.11f));

        // 錠: 太い菱形の輪と、内側の細い輪・四隅の爪。
        private static void LockShape(ShapeBrush b, float degrees, Color accent, float grow)
        {
            b.Save();
            b.Rotate(degrees);
            b.Regular(Vector2.zero, LockRadius * 1.16f * grow, 4, 0f, ActParts.Ink);
            b.Ring(Vector2.zero, LockRadius * grow, 20f, 4, 0f, accent);
            b.Ring(Vector2.zero, LockRadius * 0.76f * grow, 5f, 4, 0f, Color.white);
            for (int i = 0; i < 4; i++)
            {
                Vector2 way = ShapeBrush.Direction(i * 90f);
                b.Save();
                b.Move(way * LockRadius * 1.02f * grow);
                b.Rotate(i * 90f);
                b.Triangle(new Vector2(38f, 0f), new Vector2(0f, 22f), new Vector2(0f, -22f), Color.white);
                b.Restore();
            }
            b.Restore();
        }

        // 合わせ目: 錠がかみ合って回る。ぶつかった瞬間の光と火花。
        private static void Seam(ShapeBrush b, in Look look, float s)
        {
            float slant = ScreenCuts.Slant;
            float turn = LockTurn(look);
            if (turn > 0f)
            {
                // 閉じている間はゆっくり回り続け、開くときは元の向きへ戻る（菱形なので 90 度ごとに同じ形）。
                float idle = Mathf.Repeat(Mathf.Max(0f, look.Close - CloseSeconds) * 9f, 90f);
                LockShape(b, (90f + idle) * turn, look.Accent, 1f + 0.12f * Mathf.Sin(UiEase.Clamp01(turn) * Mathf.PI));
            }
            if (s < 0f)
            {
                return;
            }
            float light = 1f - UiEase.Clamp01(s / 0.13f);
            if (light > 0f)
            {
                b.Slant(0f, 0f, 150f * light * light + 6f, 1190f, slant, ActParts.Fade(Color.white, Mathf.Lerp(0.5f, 1f, look.Flash)));
            }
            float spread = UiEase.Span(s, 0f, 0.5f);
            foreach (float way in new[] { 1f, -1f })
            {
                var from = new Vector2(way * 330f * slant, way * 330f);
                ActParts.Shards(b, from, way > 0f ? 31 : 47, 15, way > 0f ? 72f : 252f, 74f, 30f, 620f, 46f, spread, Color.white, look.Accent);
            }
            // 錠がかかった瞬間の、広がる菱形。
            float ring = UiEase.Span(look.Close, Lock - 0.02f, 0.4f);
            if (ring > 0f && ring < 1f)
            {
                float thin = (1f - ring) * (1f - ring);
                b.Ring(Vector2.zero, LockRadius + 640f * UiEase.Expo(ring), 34f * thin, 4, 0f, Color.white);
                b.Ring(Vector2.zero, LockRadius + 420f * UiEase.Expo(ring), 18f * thin, 4, 0f, look.Accent);
            }
        }

        // 名前の札: 合わせ目から左右へ開く。文字は 1 つずつ下から立ち上がる。
        private void NamePlate(ShapeBrush b, in Look look, float open)
        {
            const float Lean = 0.3f;
            float w = PlateSize.x * open;
            float h = PlateSize.y;
            float back = look.Open >= 0f ? open : UiEase.SnapOut(UiEase.Clamp01((look.Close - 0.4f) / 0.14f));
            b.Slant(14f, -12f, PlateSize.x * back, h, Lean, look.Accent);
            b.Slant(0f, 0f, w + 12f, h + 12f, Lean, look.Accent);
            b.Slant(0f, 0f, w, h, Lean, Color.white);
            // 札の中の、左右の端の細い線。
            b.Slant(-w * 0.5f + 22f, 0f, 6f, h, Lean, look.Accent);
            b.Slant(w * 0.5f - 22f, 0f, 6f, h, Lean, look.Accent);
            if (string.IsNullOrEmpty(look.Name))
            {
                return;
            }
            const float Track = 0.04f;
            float size = Mathf.Min(58f, (PlateSize.x - 120f) / Mathf.Max(0.1f, ShapeBrush.Width(look.Name, 1f, Track)));
            float line = NameLine - size * 0.5f;
            ShapeBrush.Layout(look.Name, size, 0.5f, Track, _lefts);
            b.Save();
            b.ClipRect(0f, NameLine, w - 60f, size + 14f);
            for (int i = 0; i < look.Name.Length; i++)
            {
                float rise = look.Open >= 0f ? 1f : UiEase.SnapOut(UiEase.Clamp01((look.Close - 0.4f - i * 0.011f) / 0.16f));
                b.Save();
                b.Move(_lefts[i], line - (1f - rise) * (size + 20f));
                b.Lean(0.2f);
                b.Letter(look.Name[i], size, ActParts.Ink);
                b.Restore();
            }
            b.Restore();
        }

        /// <summary>札の中の、英字の名前の高さ（真ん中）。</summary>
        public const float NameLine = 20f;
    }
}
