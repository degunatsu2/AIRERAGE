using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 命中の瞬間（docs/15 6.80）。ヒットストップ（両方が止まる間）に合わせて 3 つに分かれる:
    /// 1. 打撃（2 コマ）: 飛ばす向きへ長く伸びた、白い星と細長い光の線。いちばん大きい絵を最初の 1 コマで出す。
    /// 2. 溜め（ヒットストップの間）: 星は中が抜けて縁だけになり、3 コマごとに形を変えながらじわじわ縮む。まわりの輪はゆっくり締まる。
    /// 3. 解放（吹き飛び始め）: 向きに沿って破片と速さの線が飛び出し、平たい輪が 1 つ広がって消える。
    /// 色は当てた人の色と白と紺の 3 つだけ。画面全体は光らせない。
    /// </summary>
    public static class HitAct
    {
        /// <summary>解放してから消えるまでの長さ（秒）。</summary>
        public const float Release = 0.32f;

        /// <summary>打撃の絵の長さ（秒。2 コマ）。</summary>
        public const float Strike = 0.034f;

        /// <summary>
        /// 1 枚を描く。at は当たった所、metre は 1m の大きさ（どちらも描く座標）、t は当たってからの秒、hold はヒットストップの長さ（秒）、
        /// way は飛ばす向き、power は強さ（0〜1）、seed は形の乱れ、color は当てた人の色。
        /// </summary>
        public static void Paint(ShapeBrush b, Vector2 at, float metre, float t, float hold, Vector2 way, float power, int seed, Color color)
        {
            hold = Mathf.Max(hold, Strike);
            if (t < 0f || t >= hold + Release)
            {
                return;
            }
            // ステージ全体を映すカメラでも見える大きさに。
            float m = Mathf.Max(metre, 24f) * Mathf.Lerp(0.85f, 1.5f, power);
            float angle = way.sqrMagnitude > 0.01f ? Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg : 90f;
            b.Save();
            b.Move(at);
            b.Rotate(angle);
            if (t < Strike)
            {
                Blow(b, m, seed, color, t < Strike * 0.5f);
            }
            else if (t < hold)
            {
                Tense(b, m, (t - Strike) / Mathf.Max(0.001f, hold - Strike), t, seed, color, power);
            }
            else
            {
                Launch(b, m, t - hold, seed, color, power);
            }
            b.Restore();
        }

        // 飛ばす向き（描く座標の右）へ伸びた星と、細長い光の線。
        private static void Blow(ShapeBrush b, float m, int seed, Color color, bool first)
        {
            float big = first ? 1f : 0.86f;
            Lens(b, -m * 2.2f * big, m * 5.2f * big, m * 0.5f * big, ActParts.Ink);
            b.Save();
            b.Scale(1.3f, 1f);
            ActParts.Star(b, new Vector2(m * 0.12f, 0f), m * 1.55f * big, seed, ActParts.Ink, 9);
            ActParts.Star(b, new Vector2(m * 0.1f, 0f), m * 1.3f * big, seed, color, 9);
            ActParts.Star(b, Vector2.zero, m * 0.95f * big, seed, Color.white, 9);
            b.Restore();
            Lens(b, -m * 2f * big, m * 4.8f * big, m * 0.3f * big, Color.white);
            // 直角の短い線。
            b.Save();
            b.Rotate(78f);
            Lens(b, -m * 1.9f * big, m * 1.9f * big, m * 0.22f * big, Color.white);
            b.Restore();
        }

        // ヒットストップの間。p は 0〜1。
        private static void Tense(ShapeBrush b, float m, float p, float t, int seed, Color color, float power)
        {
            int step = Mathf.FloorToInt(t * 20f);
            float size = m * Mathf.Lerp(1.36f, 0.96f, UiEase.Expo(p));
            b.Save();
            b.Scale(1.25f, 1f);
            ActParts.Star(b, Vector2.zero, size * 1.12f, seed + step, color, 9);
            ActParts.Star(b, Vector2.zero, size * 0.86f, seed + step, Color.white, 9);
            // 中が抜けて、縁だけが残る。
            float hollow = UiEase.Glide(UiEase.Clamp01(p * 1.5f));
            if (hollow > 0.02f)
            {
                ActParts.Star(b, new Vector2(m * 0.05f, 0f), size * 0.68f * hollow, seed + step + 11, ActParts.Ink, 7);
            }
            b.Restore();
            // 強い命中だけ、締まっていく輪。どの命中も、外から集まる線。
            if (power > 0.5f)
            {
                b.Ring(Vector2.zero, m * Mathf.Lerp(2.5f, 1.7f, UiEase.Glide(p)), m * 0.06f, 6, 30f * p, ActParts.Fade(Color.white, 0.85f));
            }
            float thin = m * 0.2f * (1f - 0.75f * p);
            Lens(b, -m * Mathf.Lerp(1.9f, 1.2f, p), m * Mathf.Lerp(4.4f, 1.8f, UiEase.Expo(p)), thin, Color.white);
            for (int i = 0; i < 6; i++)
            {
                float a = 60f * i + 30f + (ActParts.Noise(seed, i) - 0.5f) * 26f;
                Vector2 dir = ShapeBrush.Direction(a);
                float near = m * Mathf.Lerp(2.6f + power, 1.75f, UiEase.Glide(p)) * (0.9f + 0.3f * ActParts.Noise(seed, i + 9));
                Needle(b, dir * near, a, m * 0.75f * (1f - 0.6f * p), m * 0.075f, color);
            }
        }

        // 吹き飛び始め。s は解放からの秒。
        private static void Launch(ShapeBrush b, float m, float s, int seed, Color color, float power)
        {
            // 平たい輪（飛ぶ向きに薄い）。
            for (int i = 0; i < (power > 0.5f ? 2 : 1); i++)
            {
                float p = UiEase.Span(s, i * 0.05f, 0.24f);
                float thin = (1f - p) * (1f - p);
                if (p <= 0f || thin <= 0.01f)
                {
                    continue;
                }
                b.Save();
                b.Move(m * (0.3f + 1.5f * i + 0.8f * p), 0f);
                b.Scale(0.34f, 1f);
                b.Ring(Vector2.zero, m * (0.7f + (2.3f - 0.8f * i) * UiEase.Expo(p)), m * 0.5f * thin, 8, 0f, i == 0 ? Color.white : color);
                b.Restore();
            }
            // 速さの線（根元が細く、先へ走り抜ける）。
            int lines = 4 + Mathf.RoundToInt(4f * power);
            for (int i = 0; i < lines; i++)
            {
                float n = ActParts.Noise(seed + 2, i);
                float p = UiEase.Span(s, 0.02f * n, 0.2f + 0.08f * n);
                if (p <= 0f || p >= 1f)
                {
                    continue;
                }
                float y = ((i + 0.5f) / lines - 0.5f) * m * 2.3f;
                float head = m * (0.8f + (4.4f + 2.4f * n) * UiEase.Expo(p));
                float tail = m * (0.5f + (4.4f + 2.4f * n) * UiEase.InCubic(p));
                float half = m * 0.055f * (1f - 0.6f * p);
                b.Quad(new Vector2(tail, y), new Vector2(Mathf.Lerp(tail, head, 0.75f), y - half), new Vector2(head, y), new Vector2(Mathf.Lerp(tail, head, 0.75f), y + half),
                    i % 2 == 0 ? Color.white : color);
            }
            // 破片。向きに沿った細い扇と、反対側へ少し。
            float shard = UiEase.Span(s, 0f, Release);
            ActParts.Shards(b, Vector2.zero, seed + 7, 9 + Mathf.RoundToInt(7f * power), 0f, 38f, m * 0.4f, m * (4.2f + 2f * power), m * 0.42f, shard, color, Color.white, ActParts.Ink);
            ActParts.Shards(b, Vector2.zero, seed + 19, 5, 180f, 60f, m * 0.4f, m * 1.9f, m * 0.26f, shard, Color.white, color);
            // 残った光の芯。
            float core = 1f - UiEase.Expo(UiEase.Span(s, 0f, 0.12f));
            if (core > 0.02f)
            {
                Lens(b, -m * 1.4f * core, m * 2.6f * core, m * 0.42f * core, Color.white);
            }
        }

        // 両端のとがった細長い形（x は a から b まで。いちばん太い所は、根元寄り）。
        private static void Lens(ShapeBrush b, float x0, float x1, float thick, Color color)
        {
            float mid = Mathf.Lerp(x0, x1, 0.32f);
            b.Quad(new Vector2(x0, 0f), new Vector2(mid, -thick * 0.5f), new Vector2(x1, 0f), new Vector2(mid, thick * 0.5f), color);
        }

        private static void Needle(ShapeBrush b, Vector2 at, float degrees, float length, float half, Color color)
        {
            Vector2 along = ShapeBrush.Direction(degrees);
            var side = new Vector2(-along.y, along.x);
            b.Triangle(at, at + along * length + side * half, at + along * length - side * half, color);
        }

        /// <summary>
        /// ジャストガードの瞬間: 縦横の細い光が十字に走り、六角形の膜が 1 枚はじけて、破片が当てた人の側（way）へ跳ね返る。t は成功してからの秒、
        /// 長さは <see cref="ParrySeconds"/>。
        /// </summary>
        public static void PaintParry(ShapeBrush b, Vector2 at, float metre, float t, Vector2 way, int seed, Color color)
        {
            if (t < 0f || t >= ParrySeconds)
            {
                return;
            }
            float m = Mathf.Max(metre, 24f);
            float angle = way.x < 0f ? 180f : 0f;
            // 膜: 1 コマ目は白く塗った六角形、すぐに縁だけになって広がる。
            float open = UiEase.Expo(UiEase.Span(t, 0f, 0.3f));
            float thin = 1f - UiEase.InCubic(UiEase.Span(t, 0.02f, 0.4f));
            if (t < 0.034f)
            {
                b.Regular(at, m * 1.75f, 6, 30f, ActParts.Ink);
                b.Regular(at, m * 1.55f, 6, 30f, t < 0.017f ? Color.white : color);
            }
            if (thin > 0.01f)
            {
                b.Ring(at, m * (1.3f + 1.9f * open), m * 0.42f * thin * thin, 6, 30f, color);
                b.Ring(at, m * (0.9f + 1.2f * open), m * 0.2f * thin * thin, 6, 30f + 24f * open, Color.white);
            }
            // 十字の光。横は長く、縦は短い。伸びきってから細くなる。
            float reach = UiEase.Expo(UiEase.Span(t, 0f, 0.09f));
            float slim = 1f - UiEase.Glide(UiEase.Span(t, 0.05f, 0.3f));
            if (slim > 0.01f)
            {
                Cross(b, at, m * 6.2f * reach, m * 0.34f * slim, 0f);
                Cross(b, at, m * 3.4f * reach, m * 0.28f * slim, 90f);
                Cross(b, at, m * 1.5f * reach, m * 0.2f * slim, 45f);
                Cross(b, at, m * 1.5f * reach, m * 0.2f * slim, -45f);
            }
            float shard = UiEase.Span(t, 0.03f, 0.42f);
            ActParts.Shards(b, at, seed + 3, 13, angle, 58f, m * 0.6f, m * 4.6f, m * 0.42f, shard, Color.white, color, Color.white);
        }

        /// <summary>ジャストガードの演出の長さ（秒）。</summary>
        public const float ParrySeconds = 0.46f;

        private static void Cross(ShapeBrush b, Vector2 at, float half, float thick, float degrees)
        {
            b.Save();
            b.Move(at);
            b.Rotate(degrees);
            b.Quad(new Vector2(-half, 0f), new Vector2(0f, -thick * 0.5f), new Vector2(half, 0f), new Vector2(0f, thick * 0.5f), Color.white);
            b.Restore();
        }
    }
}
