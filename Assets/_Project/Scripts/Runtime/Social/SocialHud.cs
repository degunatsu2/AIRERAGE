using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using UnityEngine;

namespace Airerage.Runtime.Social
{
    /// <summary>
    /// ピン・エモート・再戦の投票の印を OnGUI で描く部品（docs/23 T10-21）。どれも表示だけで、試合の状態には触れない。OnGUI の中で呼ぶ。
    /// </summary>
    public static class SocialHud
    {
        /// <summary>エモートの吹き出しを出しておく秒数。</summary>
        public const float EmoteSeconds = 2.6f;

        // 吹き出しと印が飛び出す時間と、去る時間（残りの秒数）。去るときは速く縮む。
        private const float PopSeconds = 0.26f;
        private const float LeaveSeconds = 0.14f;

        // ピンが上から落ちてくる長さと高さ。
        private const float DropSeconds = 0.1f;
        private const float DropHeight = 150f;

        private static readonly Color Ink = new Color(0.08f, 0.09f, 0.12f);
        private static readonly Color VoteGreen = new Color(0.25f, 0.86f, 0.45f);

        private static Texture2D _diamond;
        private static Texture2D _ring;
        private static Texture2D _rounded;
        private static Texture2D _check;
        private static Texture2D _arrow;
        private static GUIStyle _bubble;
        private static GUIStyle _bubbleText;
        private static GUIStyle _label;

        // ---- エモート（U-2） ----

        /// <summary>
        /// エモート e の吹き出しを、tail（吹き出しの尾の先。OnGUI の座標）の上に描く。出す時間を過ぎていれば何もしない。尾の先から傾きながら
        /// 弾んで開き、ふわふわ揺れて、最後に尾の先へ縮んで消える。
        /// </summary>
        public static void DrawEmoteBubble(Vector2 tail, in SocialEvent e, float scale = 1f)
        {
            if (e.Kind != CommsKind.Emote || e.Age >= EmoteSeconds)
            {
                return;
            }
            Prepare();
            var id = (EmoteId)e.Id;
            string text = CommsCatalog.EmoteText(id);
            _bubbleText.fontSize = Mathf.RoundToInt(22f * scale);
            Vector2 size = GameFonts.CalcSize(_bubbleText, new GUIContent(text));
            float width = Mathf.Max(58f * scale, size.x + 26f * scale);
            float height = 40f * scale;
            float bob = Mathf.Sin(e.Age * 5.2f) * 2.5f * scale;
            var rect = new Rect(tail.x - 14f * scale, tail.y - height - 10f * scale + bob, width, height);
            float leave = UiEase.InCubic(UiEase.Span(e.Age, EmoteSeconds - LeaveSeconds, LeaveSeconds));
            float alpha = 1f - leave;
            float pop = UiEase.OutBack(e.Age / PopSeconds, 2.6f) * (1f - 0.7f * leave);
            float tilt = -22f * (1f - UiEase.Spring(e.Age / 0.7f, 5f, 5f));

            Matrix4x4 matrix = GUI.matrix;
            Color previous = GUI.color;
            GUI.matrix = matrix * HudScale.Around(new Vector2(rect.x + 14f * scale, rect.yMax + 10f * scale), Mathf.Max(0.001f, pop), tilt);
            Color edge = CommsCatalog.EmoteColor(id);
            // 縁（エモートの色）→ 白い吹き出し → 尾 → 文字。
            GUI.color = HudFade.Apply(new Color(edge.r, edge.g, edge.b, alpha));
            GUI.Box(Expand(rect, 3f * scale), GUIContent.none, _bubble);
            DrawTail(new Vector2(rect.x + 20f * scale, rect.yMax - 2f * scale), 13f * scale, 4f * scale);
            GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, alpha));
            GUI.Box(rect, GUIContent.none, _bubble);
            DrawTail(new Vector2(rect.x + 20f * scale, rect.yMax - 3f * scale), 9f * scale, 0f);
            GUI.color = HudFade.Apply(new Color(Ink.r, Ink.g, Ink.b, alpha));
            GameFonts.Label(rect, text, _bubbleText);
            GUI.matrix = matrix;
            GUI.color = previous;
        }

        /// <summary>events の中で、番号 player の人のいちばん新しい出している途中のエモート（なければ false）。</summary>
        public static bool TryLatestEmote(IReadOnlyList<SocialEvent> events, int player, bool fromMatch, int localPlayer, out SocialEvent latest)
        {
            latest = default;
            if (events == null)
            {
                return false;
            }
            for (int i = events.Count - 1; i >= 0; i--)
            {
                SocialEvent e = events[i];
                if (e.Kind == CommsKind.Emote && e.Player == player && e.FromMatch == fromMatch && e.Age < EmoteSeconds
                    && CommsSettings.Shows(e, localPlayer))
                {
                    latest = e;
                    return true;
                }
            }
            return false;
        }

        // ---- 再戦の投票（A-11） ----

        /// <summary>再戦に投票した印（緑の丸にチェック）を center に描く。age は投票してからの秒数（回りながら弾んで出て、輪が広がる）。</summary>
        public static void DrawVoteMark(Vector2 center, float size, float age)
        {
            Prepare();
            Color previous = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            float ring = UiEase.Span(age, 0.06f, 0.4f);
            if (ring > 0f && ring < 1f)
            {
                float wide = size * Mathf.Lerp(0.9f, 2.4f, UiEase.Expo(ring));
                GUI.color = HudFade.Apply(new Color(VoteGreen.r, VoteGreen.g, VoteGreen.b, 1f - ring));
                GUI.DrawTexture(new Rect(center.x - wide * 0.5f, center.y - wide * 0.5f, wide, wide), _ring);
            }
            float pop = UiEase.OutBack(age / PopSeconds, 2.8f);
            GUI.matrix = matrix * HudScale.Around(center, Mathf.Max(0.001f, pop), -70f * (1f - UiEase.Expo(age / 0.3f)));
            GUI.color = HudFade.Apply(Color.white);
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), _check);
            GUI.matrix = matrix;
            GUI.color = previous;
        }

        // ---- ピン（U-1） ----

        /// <summary>
        /// 届いたピンを描く（試合から送られた、出す時間の中のものだけ）。画面の中なら指した所に菱形の印と輪と文字、画面の外なら端に矢印。
        /// colorOf は人の色（印の縁）。distanceFrom は自分の場所（距離を出す。なければ null）。
        /// </summary>
        public static void DrawPings(IReadOnlyList<SocialEvent> events, Camera camera, int localPlayer, System.Func<int, Color> colorOf,
            Vector2? distanceFrom, float scale = 1f)
        {
            if (events == null || camera == null)
            {
                return;
            }
            Prepare();
            for (int i = 0; i < events.Count; i++)
            {
                SocialEvent e = events[i];
                if (e.Kind != CommsKind.Ping || !e.FromMatch || e.Age >= PingRules.Lifetime || !CommsSettings.Shows(e, localPlayer))
                {
                    continue;
                }
                DrawPing(e, camera, colorOf != null ? colorOf(e.Player) : Color.white, distanceFrom, scale);
            }
        }

        private static void DrawPing(in SocialEvent e, Camera camera, Color owner, Vector2? from, float scale)
        {
            var kind = (PingKind)e.Id;
            Color color = CommsCatalog.PingColor(kind);
            float leave = UiEase.InCubic(UiEase.Span(e.Age, PingRules.Lifetime - LeaveSeconds, LeaveSeconds));
            float alpha = 1f - leave;
            var world = new Vector3(e.Position.x, e.Position.y, 0f);
            Color previous = GUI.color;
            if (ScreenEdgeMarker.Locate(camera, world, 56f * scale, out Vector2 edge, out float angle))
            {
                // 画面の外: 端の矢印と、その内側に種類の文字。
                ScreenEdgeMarker.DrawArrow(_arrow, edge, angle, 30f * scale, HudFade.Apply(new Color(color.r, color.g, color.b, alpha)));
                Vector2 label = ScreenEdgeMarker.Inward(edge, angle, 40f * scale);
                DrawLabel(new Vector2(label.x, label.y - 10f * scale), CommsCatalog.PingText(kind), e.Name, null, owner, alpha, scale);
                GUI.color = previous;
                return;
            }
            // 印は、光の線を引きながら上から落ちてきて、指した所に刺さる。刺さった瞬間に白く光ってから本来の色へ。
            float fall = UiEase.InCubic(UiEase.Span(e.Age, 0f, DropSeconds));
            float landed = e.Age - DropSeconds;
            var at = new Vector2(edge.x, edge.y - DropHeight * scale * (1f - fall));
            float squash = landed >= 0f ? 0.45f * Mathf.Exp(-14f * landed) * Mathf.Cos(landed * 34f) : 0f;
            float size = 30f * scale * (1f + squash) * (1f - 0.6f * leave);
            float trail = 1f - UiEase.Span(e.Age, DropSeconds, 0.16f);
            if (trail > 0f)
            {
                float top = edge.y - DropHeight * 1.5f * scale;
                float thin = 5f * scale * trail;
                GUI.color = HudFade.Apply(new Color(color.r, color.g, color.b, trail));
                GUI.DrawTexture(new Rect(at.x - thin * 0.5f, top, thin, Mathf.Max(0f, at.y - top)), Texture2D.whiteTexture);
            }
            if (landed >= 0f)
            {
                // 刺さってから 1 秒ごとに広がって消える輪（最初の 2 回だけ大きく）。出だしが速く、広がりながら薄くなる。
                float ringT = Mathf.Repeat(landed, 1f);
                float ringSize = Mathf.Lerp(size * 0.8f, 30f * scale * (landed < 2f ? 4.2f : 2.4f), UiEase.Expo(ringT));
                GUI.color = HudFade.Apply(new Color(color.r, color.g, color.b, alpha * (1f - ringT) * (1f - ringT)));
                GUI.DrawTexture(new Rect(edge.x - ringSize * 0.5f, edge.y - ringSize * 0.5f, ringSize, ringSize), _ring);
            }
            // 人の色の縁 → 種類の色の菱形（45° 回した四角）。
            Matrix4x4 matrix = GUI.matrix;
            GUI.matrix = matrix * HudScale.Around(at, 1f, 45f);
            float outline = size + 7f * scale;
            float white = landed >= 0f ? Mathf.Exp(-9f * landed) * AccessibilitySettings.Current.Flash01 : 0f;
            GUI.color = HudFade.Apply(new Color(owner.r, owner.g, owner.b, alpha));
            GUI.DrawTexture(new Rect(at.x - outline * 0.5f, at.y - outline * 0.5f, outline, outline), _diamond);
            Color body = Color.Lerp(color, Color.white, white);
            GUI.color = HudFade.Apply(new Color(body.r, body.g, body.b, alpha));
            GUI.DrawTexture(new Rect(at.x - size * 0.5f, at.y - size * 0.5f, size, size), _diamond);
            GUI.matrix = matrix;
            if (landed >= 0f)
            {
                float shown = UiEase.Glide(UiEase.Span(landed, 0f, 0.24f));
                string distance = from.HasValue ? $"{Mathf.RoundToInt((e.Position - from.Value).magnitude)}m" : null;
                DrawLabel(new Vector2(edge.x, edge.y + 15f * scale + (8f + 14f * (1f - shown)) * scale), CommsCatalog.PingText(kind), e.Name, distance,
                    owner, alpha * UiEase.Clamp01(shown * 1.5f), scale);
            }
            GUI.color = previous;
        }

        // 印の下の 2 行（種類と距離、送った人の名前）。
        private static void DrawLabel(Vector2 top, string kind, string name, string distance, Color owner, float alpha, float scale)
        {
            _label.fontSize = Mathf.RoundToInt(17f * scale);
            string first = distance != null ? $"{kind}  {distance}" : kind;
            float width = 320f * scale;
            GuidePlate.DrawText(new Rect(top.x - width * 0.5f, top.y, width, 22f * scale), first, _label, new Color(1f, 1f, 1f, alpha));
            _label.fontSize = Mathf.RoundToInt(14f * scale);
            GuidePlate.DrawText(new Rect(top.x - width * 0.5f, top.y + 20f * scale, width, 20f * scale), name, _label,
                new Color(owner.r, owner.g, owner.b, alpha));
        }

        private static Rect Expand(Rect rect, float by)
        {
            return new Rect(rect.x - by, rect.y - by, rect.width + by * 2f, rect.height + by * 2f);
        }

        // 吹き出しの尾（下向きの三角）。
        private static void DrawTail(Vector2 top, float size, float grow)
        {
            Matrix4x4 matrix = GUI.matrix;
            var center = new Vector2(top.x, top.y + size * 0.35f);
            GUI.matrix = matrix * HudScale.Around(center, 1f, 90f);
            float s = size + grow;
            GUI.DrawTexture(new Rect(center.x - s * 0.5f, center.y - s * 0.5f, s, s), _arrow);
            GUI.matrix = matrix;
        }

        private static void Prepare()
        {
            if (_diamond != null && _bubble != null)
            {
                return;
            }
            _diamond = Make("PingDiamond", 64, (u, v) =>
            {
                // 少し角を丸めた四角（45° 回して菱形にする）。
                float dx = Mathf.Max(0f, Mathf.Abs(u - 0.5f) - 0.36f);
                float dy = Mathf.Max(0f, Mathf.Abs(v - 0.5f) - 0.36f);
                return Mathf.Clamp01((0.1f - Mathf.Sqrt(dx * dx + dy * dy)) * 64f);
            });
            _ring = Make("PingRing", 96, (u, v) =>
            {
                float r = new Vector2(u - 0.5f, v - 0.5f).magnitude;
                return Mathf.Clamp01(1f - Mathf.Abs(r - 0.46f) * 96f / 2.2f);
            });
            _rounded = Make("BubbleRound", 32, (u, v) =>
            {
                float dx = Mathf.Max(0f, Mathf.Abs(u - 0.5f) - 0.2f);
                float dy = Mathf.Max(0f, Mathf.Abs(v - 0.5f) - 0.2f);
                return Mathf.Clamp01((0.3f - Mathf.Sqrt(dx * dx + dy * dy)) * 32f);
            });
            _check = MakeColored("VoteCheck", 64, (u, v) =>
            {
                float r = new Vector2(u - 0.5f, v - 0.5f).magnitude;
                float disc = Mathf.Clamp01((0.47f - r) * 64f);
                // チェックの線（v は下が 0）。
                float line = Mathf.Min(Segment(u, v, 0.27f, 0.52f, 0.44f, 0.33f), Segment(u, v, 0.44f, 0.33f, 0.74f, 0.69f));
                float stroke = Mathf.Clamp01((0.065f - line) * 64f);
                Color c = Color.Lerp(VoteGreen, Color.white, stroke);
                c.a = disc;
                return c;
            });
            _arrow = ScreenEdgeMarker.CreateArrowTexture(48);
            _bubble = new GUIStyle { border = new RectOffset(12, 12, 12, 12) };
            _bubble.normal.background = _rounded;
            _bubbleText = GameFonts.Use(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });
            _bubbleText.normal.textColor = Color.white;
            _label = GameFonts.Use(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold });
            _label.normal.textColor = Color.white;
        }

        private static float Segment(float u, float v, float ax, float ay, float bx, float by)
        {
            var p = new Vector2(u, v);
            var a = new Vector2(ax, ay);
            var b = new Vector2(bx, by);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        private static Texture2D Make(string name, int size, System.Func<float, float, float> alpha)
        {
            return MakeColored(name, size, (u, v) => new Color(1f, 1f, 1f, alpha(u, v)));
        }

        private static Texture2D MakeColored(string name, int size, System.Func<float, float, Color> color)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp,
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    texture.SetPixel(x, y, color((x + 0.5f) / size, (y + 0.5f) / size));
                }
            }
            texture.Apply();
            return texture;
        }
    }
}
