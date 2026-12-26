using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 大事な物（拠点・ホットエリア・100 枚のコイン）が現れる瞬間（docs/15 6.80）。現れる時刻は決まっているので、その前から絵と音をそろえて始める。
    /// - 前の 3 秒: 照準の枠が、1 秒ごとに角度を変えながら 1 段ずつ閉じる（どこに出るかと、あと何秒かが形で分かる）。
    /// - 直前（<see cref="Rush"/>。音 Appear の吸い込み）: 線が真ん中へ吸い込まれて芯が育ち、一瞬だけ細い線になって止まる。
    /// - 現れた瞬間（t = 0。音の山）: 白い多角形が開いて太い輪になり、光の柱と破片が外へ抜ける。真ん中はすぐ空いて、出てきた物が見える。
    /// </summary>
    public sealed class AppearAct
    {
        /// <summary>枠が閉じ始めてから現れるまでの秒、線が吸い込まれ始めてから現れるまでの秒、現れてから消えるまでの秒。</summary>
        public const float Lead = 3f;
        public const float Rush = 0.42f;
        public const float Seconds = 0.8f;

        /// <summary>なくなるとき（拠点が移った後の、前の場所）の長さ（秒）。</summary>
        public const float LeaveSeconds = 0.42f;

        // 芯が細い線になって止まる長さ（秒）。
        private const float Still = 0.05f;
        // 物がこれより小さく映るとき（ステージ全体を映すカメラ）も、この半径で描く。
        private const float SmallestRadius = 34f;

        /// <summary>
        /// 現れる前の枠が、真ん中から上下にどこまで届くか（描く座標。枠が出ていなければ 0）。枠のすぐ外に字を置くのに使う（枠が閉じるのと一緒に
        /// 字も寄る。真ん中へ吸い込まれる間は、縮まない）。
        /// </summary>
        public static float FrameReach(float radius, float t)
        {
            if (t < -Lead || t >= 0f)
            {
                return 0f;
            }
            FrameAt(t, out int step, out _, out float snap, out float size, out float turn);
            float up = Mathf.Max(Mathf.Abs(Mathf.Cos(turn * Mathf.Deg2Rad)), Mathf.Abs(Mathf.Sin(turn * Mathf.Deg2Rad)));
            return Mathf.Max(radius, SmallestRadius) * (size * up + 0.06f) * (step == 0 ? snap : 1f);
        }

        // 照準の枠: 残りの秒が減るたびに、45 度回りながら 1 段閉じる（閉じた後は、止まって待つ）。size は物の半径の何倍か、turn は度。
        private static void FrameAt(float t, out int step, out float inStep, out float snap, out float size, out float turn)
        {
            step = Mathf.Clamp(Mathf.FloorToInt(Lead + t), 0, 2);
            inStep = Lead + t - step;
            snap = UiEase.Expo(UiEase.Span(inStep, 0f, 0.26f));
            size = Mathf.Lerp(step == 0 ? 3.4f : ScaleOf(step - 1), ScaleOf(step), snap);
            turn = 45f * (step - 1 + snap);
        }

        /// <summary>
        /// 1 枚を描く。at は現れる場所（描く座標）、radius は物の大きさ（描く座標の半径）、t は現れてからの秒（前は負）、rainbow なら虹色（100 枚のコイン）。
        /// flash は光の強さ（0〜1。点滅を弱める設定では小さい）。
        /// </summary>
        public void Paint(ShapeBrush b, Vector2 at, float radius, float t, int seed, Color color, bool rainbow, float flash)
        {
            float r = Mathf.Max(radius, SmallestRadius);
            if (t < -Lead || t >= Seconds)
            {
                return;
            }
            if (t < 0f)
            {
                Before(b, at, r, t, seed, color, rainbow);
                return;
            }
            After(b, at, r, t, seed, color, rainbow, flash);
        }

        /// <summary>なくなる 1 枚を描く（輪が 4 つに分かれ、回りながら真ん中へ縮んで、縦の線になって消える）。</summary>
        public void PaintLeave(ShapeBrush b, Vector2 at, float radius, float t, Color color)
        {
            if (t < 0f || t >= LeaveSeconds)
            {
                return;
            }
            float r = Mathf.Max(radius, SmallestRadius);
            float shut = UiEase.InCubic(UiEase.Span(t, 0f, 0.24f));
            if (shut < 1f)
            {
                for (int i = 0; i < 4; i++)
                {
                    float from = i * 90f + 150f * shut;
                    b.Arc(at, r * (1f - 0.92f * shut), r * 0.12f * (1f + shut), from, Mathf.Lerp(82f, 40f, shut), 8, color);
                }
            }
            float line = UiEase.Span(t, 0.22f, 0.2f);
            if (line > 0f && line < 1f)
            {
                float w = r * 0.16f * (1f - line);
                float h = r * (0.5f + 4.2f * UiEase.Expo(line));
                b.Diamond(at, r * 0.4f * (1f - line), Color.white);
                b.Quad(new Vector2(at.x - w, at.y), new Vector2(at.x, at.y - h), new Vector2(at.x + w, at.y), new Vector2(at.x, at.y + h), Color.white);
            }
        }

        private static void Before(ShapeBrush b, Vector2 at, float r, float t, int seed, Color color, bool rainbow)
        {
            FrameAt(t, out int step, out float inStep, out float snap, out float size, out float turn);
            float gather = UiEase.InCubic(UiEase.Span(t, -Rush, Rush - Still));
            float frame = r * size * (1f - 0.72f * gather);
            turn += 60f * gather;
            float alpha = step == 0 ? UiEase.Clamp01(snap * 1.4f) : 1f;
            Color tone = rainbow ? Rainbow(-t * 0.5f, 0.1f) : color;
            if (gather < 1f)
            {
                for (int i = 0; i < 4; i++)
                {
                    float angle = turn + i * 90f;
                    Bracket(b, at, frame, angle, r * 0.95f * (1f - 0.5f * gather), r * 0.13f, r * 0.05f, ActParts.Fade(ActParts.Ink, 0.55f * alpha));
                    Bracket(b, at, frame, angle, r * 0.95f * (1f - 0.5f * gather), r * 0.13f, 0f, ActParts.Fade(Color.Lerp(tone, Color.white, 0.85f * (1f - snap)), alpha));
                }
            }
            // 1 段閉じるたびに、内側へ縮む細い輪（音の波を逆に再生したように）。
            float wave = UiEase.Span(inStep, 0f, 0.5f);
            if (wave < 1f && gather <= 0f)
            {
                b.Ring(at, r * Mathf.Lerp(3.1f, 0.7f, UiEase.OutCubic(wave)), r * 0.05f * Mathf.Sin(wave * Mathf.PI) + 0.6f, 4, turn, ActParts.Fade(tone, 0.7f * (1f - wave)));
            }
            if (t < -Rush)
            {
                return;
            }
            // 吸い込まれる線。1 本ずつ出る時刻が違い、真ん中へ近づくほど速い。
            const int Lines = 22;
            for (int i = 0; i < Lines; i++)
            {
                float delay = 0.17f * ActParts.Noise(seed, i);
                float p = UiEase.Span(t, -Rush + delay, Rush - Still - delay);
                if (p <= 0f || p >= 1f)
                {
                    continue;
                }
                Vector2 dir = ShapeBrush.Direction(i * 360f / Lines + 13f * ActParts.Noise(seed + 5, i));
                float far = r * (4.6f + 2.4f * ActParts.Noise(seed + 9, i));
                float head = Mathf.Lerp(far, r * 0.2f, UiEase.InCubic(p));
                float tail = Mathf.Lerp(far, r * 0.2f, UiEase.InCubic(Mathf.Max(0f, p - 0.24f)));
                float w = r * Mathf.Lerp(0.03f, 0.085f, ActParts.Noise(seed + 2, i));
                Vector2 n = new Vector2(-dir.y, dir.x) * w;
                Color c = i % 3 == 0 ? Color.white : rainbow ? Rainbow(i / (float)Lines, 0.05f) : color;
                Vector2 a = at + dir * head;
                Vector2 z = at + dir * tail;
                b.Quad(a - n, a + n, z + n * 0.15f, z - n * 0.15f, c, c, ActParts.Fade(c, 0f), ActParts.Fade(c, 0f));
            }
            // 芯: 吸い込んで育ち、最後に縦へ細くつぶれて止まる。
            float press = UiEase.Expo(UiEase.Span(t, -Still, Still));
            float core = r * 0.62f * gather;
            if (core > 0.5f)
            {
                b.Quad(new Vector2(at.x - core * (1f - 0.9f * press), at.y), new Vector2(at.x, at.y - core * (1f + 1.6f * press)), new Vector2(at.x + core * (1f - 0.9f * press), at.y),
                    new Vector2(at.x, at.y + core * (1f + 1.6f * press)), Color.white);
            }
        }

        private static void After(ShapeBrush b, Vector2 at, float r, float t, int seed, Color color, bool rainbow, float flash)
        {
            // 開いた瞬間: 黒い縁のついた白い八角形が、2 コマで大きくなり、中から穴が開いて輪になる。
            float open = UiEase.Expo(UiEase.Span(t, 0f, 0.42f));
            float outer = r * Mathf.Lerp(0.9f, 3.05f, open);
            float hole = Mathf.Lerp(-0.12f, 1f, UiEase.OutCubic(UiEase.Span(t, 0.03f, 0.3f)));
            float thick = outer * (1f - Mathf.Max(0f, hole));
            float turn = 22.5f + 40f * (1f - open);
            if (thick > 0.6f)
            {
                Color ring = Color.Lerp(rainbow ? Rainbow(t * 1.2f, 0.12f) : color, Color.white, Mathf.Exp(-9f * t) * (0.4f + 0.6f * flash));
                if (hole <= 0f)
                {
                    b.Regular(at, outer + r * 0.12f, 8, turn, ActParts.Ink);
                    b.Regular(at, outer, 8, turn, ActParts.Fade(ring, 0.55f + 0.45f * flash));
                }
                else
                {
                    b.Ring(at, outer + r * 0.05f, thick + r * 0.1f, 8, turn, ActParts.Fade(ActParts.Ink, 0.7f * (1f - open)));
                    b.Ring(at, outer, thick, 8, turn, ring);
                }
            }
            // 遅れて追いかける、向きの違う細い輪 2 つ。
            for (int i = 0; i < 2; i++)
            {
                float p = UiEase.Span(t, 0.07f + 0.07f * i, 0.5f);
                float thin = (1f - p) * (1f - p);
                if (p <= 0f || thin < 0.01f)
                {
                    continue;
                }
                Color c = rainbow ? Rainbow(0.35f + 0.3f * i + t, 0.1f) : i == 0 ? Color.white : color;
                b.Ring(at, r * (0.8f + (i == 0 ? 2.1f : 3.6f) * UiEase.Expo(p)), r * (i == 0 ? 0.2f : 0.12f) * thin, i == 0 ? 4 : 8, 45f * i + 60f * p, c);
            }
            // 外へ抜ける光の柱（長い 4 本と短い 8 本）。根元から細くなって離れる。
            for (int i = 0; i < 12; i++)
            {
                bool big = i % 3 == 0;
                float p = UiEase.Span(t, big ? 0f : 0.03f, big ? 0.36f : 0.28f);
                if (p <= 0f || p >= 1f)
                {
                    continue;
                }
                Vector2 dir = ShapeBrush.Direction(i * 30f + (big ? 0f : 4f));
                float head = r * (1.1f + (big ? 4.6f : 2.2f) * UiEase.Expo(p));
                float tail = r * (0.9f + (big ? 4.6f : 2.2f) * UiEase.InOutCubic(p));
                float w = r * (big ? 0.15f : 0.08f) * (1f - p);
                Vector2 n = new Vector2(-dir.y, dir.x) * w;
                Vector2 middle = at + dir * Mathf.Lerp(tail, head, 0.3f);
                Color c = big ? Color.white : rainbow ? Rainbow(i / 12f, 0.1f) : color;
                b.Quad(at + dir * tail, middle + n, at + dir * head, middle - n, c);
            }
            // 破片は輪の外側から出て、真ん中（出てきた物）には掛からない。
            ActParts.Shards(b, at, seed + 7, 16, 90f, 180f, r * 2.1f, r * 3.4f, r * 0.34f, UiEase.Span(t, 0.05f, 0.6f), Color.white, rainbow ? Rainbow(0.1f, 0f) : color,
                rainbow ? Rainbow(0.55f, 0f) : Color.white);
        }

        // 枠の大きさ（段ごと。物の半径の何倍か）。
        private static float ScaleOf(int step) => step == 0 ? 2.5f : step == 1 ? 1.95f : 1.45f;

        // 枠の 1 つ（L の字のかど）。向き angle の、真ん中から size 離れた所を角にする。
        private static void Bracket(ShapeBrush b, Vector2 at, float size, float angle, float arm, float width, float edge, Color color)
        {
            Vector2 corner = at + ShapeBrush.Direction(angle) * size;
            Vector2 u = ShapeBrush.Direction(angle + 135f);
            Vector2 v = ShapeBrush.Direction(angle - 135f);
            Side(b, corner, u, v, arm, width, edge, color);
            Side(b, corner, v, u, arm, width, edge, color);
        }

        // かどの片方の腕（かどから dir へ arm の長さ、内側 side へ width の太さ。先は斜めに切る）。
        private static void Side(ShapeBrush b, Vector2 corner, Vector2 dir, Vector2 side, float arm, float width, float edge, Color color)
        {
            Vector2 start = corner - (dir + side) * edge;
            b.Quad(start, start + dir * (arm + edge * 2f), start + dir * (arm + edge * 2f - width) + side * (width + edge * 2f), start + (dir + side) * (width + edge * 2f), color);
        }

        private static Color Rainbow(float turn, float white)
        {
            Color c = Color.HSVToRGB(Mathf.Repeat(turn, 1f), 0.72f, 1f);
            return Color.Lerp(c, Color.white, white);
        }
    }
}
