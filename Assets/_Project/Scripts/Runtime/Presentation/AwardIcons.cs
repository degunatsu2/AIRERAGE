using System.Collections.Generic;
using Airerage.Core.Match;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 試合の後の称号（U-3）のアイコン（docs/23 6.30。2026-12-22 のユーザーの要望: 称号はアイコンにして、プレイヤーの札の右上に）。
    /// 称号の色（AwardText.ColorOf）のメダル（丸い縁と、暗い中の色）の真ん中に、白い印。印は小さくても形で見分けられるように、1 つの太い形にする:
    /// MVP 星・KO KING 衝撃・COIN KING コイン・BANKER 銀行・HEAVY HITTER ハンマー・COMBO ARTIST 重なる矢・SPEEDSTER 稲妻・WIRE MASTER アンカーと
    /// ワイヤー・IRON WALL 盾・SURVIVOR ハート・SKYDIVER パラシュート。
    /// どれも形の式（境目までの距離）から描くので、縁がなめらか。1 種類 1 回だけ作って使い回す。
    /// </summary>
    public static class AwardIcons
    {
        /// <summary>絵の大きさ（ピクセル）。</summary>
        public const int Size = 160;

        private static readonly Dictionary<MatchAward, Texture2D> Cache = new Dictionary<MatchAward, Texture2D>();

        /// <summary>称号 award のアイコン（称号なしは null）。</summary>
        public static Texture2D Texture(MatchAward award)
        {
            if (award == MatchAward.None)
            {
                return null;
            }
            if (!Cache.TryGetValue(award, out Texture2D texture) || texture == null)
            {
                texture = Bake(award);
                Cache[award] = texture;
            }
            return texture;
        }

        private static Texture2D Bake(MatchAward award)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "AwardIcon" + award,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            Color color = AwardText.ColorOf(award);
            var pixels = new Color[Size * Size];
            // 1 点の大きさ（形の座標は中心が 0、メダルの半径が 1、y は上が正）。
            const float reach = 1.06f;
            float pixel = 2f * reach / Size;
            for (int j = 0; j < Size; j++)
            {
                for (int i = 0; i < Size; i++)
                {
                    var p = new Vector2((i + 0.5f) * pixel - reach, (j + 0.5f) * pixel - reach);
                    pixels[j * Size + i] = Shade(award, p, color, pixel);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        // メダルの 1 点の色: 外の暗い縁 → 色の輪（上ほど明るい）→ 暗い中 → 白い印（下に影）。
        private static Color Shade(MatchAward award, Vector2 p, Color color, float pixel)
        {
            float r = p.magnitude;
            float light = Mathf.Clamp01(0.5f + p.y * 0.5f);
            Color result = new Color(0.02f, 0.03f, 0.06f, Cover(r - 1f, pixel));
            Color ring = Color.Lerp(color * 0.72f, Color.Lerp(color, Color.white, 0.45f), light);
            result = Over(result, ring, Cover(r - 0.93f, pixel));
            Color inner = Color.Lerp(color * 0.2f, color * 0.46f, light);
            result = Over(result, inner, Cover(r - 0.76f, pixel));
            float shadow = Cover(Glyph(award, p + new Vector2(-0.03f, 0.06f)), pixel * 3f) * 0.55f * Cover(r - 0.76f, pixel);
            result = Over(result, new Color(0f, 0f, 0f), shadow);
            Color glyph = Color.Lerp(Color.Lerp(color, Color.white, 0.6f), Color.white, light);
            result = Over(result, glyph, Cover(Glyph(award, p), pixel));
            return result;
        }

        private static Color Over(Color below, Color above, float alpha)
        {
            Color c = Color.Lerp(below, above, alpha);
            c.a = below.a;
            return c;
        }

        private static float Cover(float distance, float pixel)
        {
            return Mathf.Clamp01(0.5f - distance / pixel);
        }

        /// <summary>称号の印の形: 点 p（中心が 0、メダルの半径が 1）から形の境目までの距離（中は負）。</summary>
        public static float Glyph(MatchAward award, Vector2 p)
        {
            switch (award)
            {
                case MatchAward.Mvp:
                    return Star(p + new Vector2(0f, 0.02f), 5, 0.62f, 0.27f, 0f);
                case MatchAward.KoKing:
                    // 大きなとげの衝撃と、真ん中の抜け。
                    return Mathf.Max(Star(p, 8, 0.66f, 0.34f, 0.2f), 0.13f - p.magnitude);
                case MatchAward.CoinKing:
                    // 厚い縁のコインと、真ん中の縦の印。
                    return Mathf.Min(Mathf.Abs(p.magnitude - 0.45f) - 0.09f, Box(p, 0.075f, 0.23f));
                case MatchAward.BankMaster:
                    return Bank(p);
                case MatchAward.HeavyHitter:
                {
                    // 右上を向いたハンマー。
                    Vector2 q = Rotate(p, -42f);
                    float head = Box(q - new Vector2(0f, 0.32f), 0.42f, 0.19f) - 0.03f;
                    float handle = Box(q - new Vector2(0f, -0.24f), 0.075f, 0.42f) - 0.02f;
                    return Mathf.Min(head, handle);
                }
                case MatchAward.ComboArtist:
                {
                    // 右へ重なっていく 3 つの矢（連なる攻撃）。
                    float best = float.PositiveInfinity;
                    for (int i = 0; i < 3; i++)
                    {
                        float x = -0.3f + i * 0.32f;
                        float size = 0.24f + i * 0.09f;
                        best = Mathf.Min(best, Segment(p, new Vector2(x - size * 0.45f, size), new Vector2(x + size * 0.45f, 0f), 0.075f));
                        best = Mathf.Min(best, Segment(p, new Vector2(x - size * 0.45f, -size), new Vector2(x + size * 0.45f, 0f), 0.075f));
                    }
                    return best;
                }
                case MatchAward.Speedster:
                    return Polygon(p, Bolt);
                case MatchAward.WireMaster:
                {
                    // 右上のアンカー（菱形）へ伸びるワイヤーと、左下の持ち手の輪。
                    var anchor = new Vector2(0.27f, 0.27f);
                    Vector2 d = p - anchor;
                    float diamond = Mathf.Abs((Mathf.Abs(d.x) + Mathf.Abs(d.y)) * 0.7071f - 0.19f) - 0.065f;
                    float wire = Segment(p, new Vector2(-0.24f, -0.24f), new Vector2(0.14f, 0.14f), 0.055f);
                    float grip = Mathf.Abs((p - new Vector2(-0.36f, -0.36f)).magnitude - 0.14f) - 0.06f;
                    return Mathf.Min(Mathf.Min(diamond, wire), grip);
                }
                case MatchAward.IronWall:
                {
                    float outer = Shield(p, 1f);
                    float seam = Mathf.Max(Mathf.Abs(outer + 0.13f) - 0.035f, -1f);
                    return Mathf.Max(outer, -seam);
                }
                case MatchAward.Survivor:
                    return Heart(p * 0.92f + new Vector2(0f, 0.05f));
                case MatchAward.Skydiver:
                    return Parachute(p);
                default:
                    return float.PositiveInfinity;
            }
        }

        private static readonly Vector2[] Bolt =
        {
            new Vector2(0.16f, 0.64f), new Vector2(-0.36f, -0.08f), new Vector2(-0.05f, -0.08f),
            new Vector2(-0.18f, -0.64f), new Vector2(0.38f, 0.13f), new Vector2(0.06f, 0.13f),
        };

        // 角の数 points、外の半径 outer・内の半径 inner の星（turn は 1 つの角に対する回し方）。
        private static float Star(Vector2 p, int points, float outer, float inner, float turn)
        {
            float sector = Mathf.PI * 2f / points;
            float angle = Mathf.Atan2(p.x, p.y) + turn * sector;
            float local = Mathf.Abs(Mathf.Repeat(angle + sector * 0.5f, sector) - sector * 0.5f);
            Vector2 q = new Vector2(Mathf.Sin(local), Mathf.Cos(local)) * p.magnitude;
            var a = new Vector2(0f, outer);
            Vector2 b = new Vector2(Mathf.Sin(sector * 0.5f), Mathf.Cos(sector * 0.5f)) * inner;
            Vector2 edge = (b - a).normalized;
            // 辺の外が正。
            float side = -(edge.x * (q.y - a.y) - edge.y * (q.x - a.x));
            return -side;
        }

        private static float Bank(Vector2 p)
        {
            float roof = Polygon(p, BankRoof);
            float beam = Box(p - new Vector2(0f, 0.15f), 0.46f, 0.045f);
            float floor = Box(p - new Vector2(0f, -0.44f), 0.52f, 0.07f);
            float columns = float.PositiveInfinity;
            for (int i = -1; i <= 1; i++)
            {
                columns = Mathf.Min(columns, Box(p - new Vector2(i * 0.31f, -0.14f), 0.075f, 0.2f));
            }
            return Mathf.Min(Mathf.Min(roof, beam), Mathf.Min(floor, columns));
        }

        private static readonly Vector2[] BankRoof = { new Vector2(0f, 0.58f), new Vector2(-0.54f, 0.24f), new Vector2(0.54f, 0.24f) };

        private static float Shield(Vector2 p, float scale)
        {
            // 上は平ら、下は 2 つの円の重なりでとがる。
            var q = new Vector2(Mathf.Abs(p.x), p.y) / scale;
            float top = q.y - 0.5f;
            float side = q.x - 0.44f;
            float bottom = (q - new Vector2(-0.4f, 0.14f)).magnitude - 0.845f;
            return Mathf.Max(top, Mathf.Max(side, q.y < 0.14f ? bottom : -1f)) * scale;
        }

        private static float Heart(Vector2 p)
        {
            float x = Mathf.Abs(p.x);
            // 2 つの丸と、下へとがる四角（45 度の角）。
            float lobe = (new Vector2(x, p.y) - new Vector2(0.255f, 0.2f)).magnitude - 0.285f;
            var tip = new Vector2(0f, -0.52f);
            float edge = (x - tip.x) * 0.7071f - (p.y - tip.y) * 0.7071f;
            float wedge = Mathf.Max(edge, p.y - 0.2f);
            wedge = Mathf.Max(wedge, x - 0.46f);
            return Mathf.Min(lobe, wedge);
        }

        private static float Parachute(Vector2 p)
        {
            // 傘（半円。下の縁は 3 つの弧でくぼむ）、2 本のひも、人。
            var center = new Vector2(0f, 0.12f);
            float dome = Mathf.Max((p - center).magnitude - 0.5f, center.y - p.y);
            for (int i = -1; i <= 1; i++)
            {
                dome = Mathf.Max(dome, 0.155f - (p - new Vector2(i * 0.325f, 0.08f)).magnitude);
            }
            float left = Segment(p, new Vector2(-0.44f, 0.14f), new Vector2(-0.04f, -0.32f), 0.03f);
            float right = Segment(p, new Vector2(0.44f, 0.14f), new Vector2(0.04f, -0.32f), 0.03f);
            float head = (p - new Vector2(0f, -0.3f)).magnitude - 0.1f;
            float body = Segment(p, new Vector2(0f, -0.42f), new Vector2(0f, -0.6f), 0.075f);
            return Mathf.Min(Mathf.Min(dome, Mathf.Min(left, right)), Mathf.Min(head, body));
        }

        private static float Box(Vector2 p, float halfWidth, float halfHeight)
        {
            var d = new Vector2(Mathf.Abs(p.x) - halfWidth, Mathf.Abs(p.y) - halfHeight);
            return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - a - ab * t).magnitude - radius;
        }

        private static float Polygon(Vector2 p, Vector2[] points)
        {
            float best = float.PositiveInfinity;
            bool inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                best = Mathf.Min(best, Segment(p, points[j], points[i], 0f));
                if (points[i].y > p.y != points[j].y > p.y
                    && p.x < (points[j].x - points[i].x) * (p.y - points[i].y) / (points[j].y - points[i].y) + points[i].x)
                {
                    inside = !inside;
                }
            }
            return inside ? -best : best;
        }

        private static Vector2 Rotate(Vector2 p, float degrees)
        {
            float r = -degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(r);
            float sin = Mathf.Sin(r);
            return new Vector2(p.x * cos - p.y * sin, p.x * sin + p.y * cos);
        }
    }
}
