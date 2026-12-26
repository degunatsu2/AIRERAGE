using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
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
            if (!HudCanvas.Painting)
            {
                return;
            }
            var id = (EmoteId)e.Id;
            string text = CommsCatalog.EmoteText(id);
            const float height = 42f;
            float width = Mathf.Max(58f, HudCanvas.Width(text, 16f, 0.03f) + 34f);
            float bob = Mathf.Sin(e.Age * 5.2f) * 2.5f;
            float leave = UiEase.InCubic(UiEase.Span(e.Age, EmoteSeconds - LeaveSeconds, LeaveSeconds));
            float pop = UiEase.OutBack(e.Age / PopSeconds, 2.6f) * (1f - 0.7f * leave);
            float tilt = 22f * (1f - UiEase.Spring(e.Age / 0.7f, 5f, 5f));
            // 尾の先を軸に、弾んで開き、起き上がる。
            ShapeBrush b = HudCanvas.Begin(tail - new Vector2(0f, (6f + bob) * scale));
            b.Alpha *= 1f - leave;
            b.Scale(scale * Mathf.Max(0.001f, pop));
            b.Rotate(tilt);
            Vector2 center = SocialBlade.Bubble(b, width, height, CommsCatalog.EmoteColor(id));
            HudCanvas.Text(text, center.x, center.y - 8f, 16f, 0.5f, Skin.Ink, 0f, 0.03f);
            HudCanvas.End();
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
            if (!HudCanvas.Painting)
            {
                return;
            }
            ShapeBrush b = HudCanvas.Begin(center);
            float ring = UiEase.Span(age, 0.06f, 0.4f);
            if (ring > 0f && ring < 1f)
            {
                b.Ring(Vector2.zero, size * Mathf.Lerp(0.45f, 1.2f, UiEase.Expo(ring)), Mathf.Lerp(size * 0.14f, 1f, ring), 6, 0f, ActParts.Fade(SocialBlade.Green, 1f - ring));
            }
            b.Rotate(70f * (1f - UiEase.Expo(age / 0.3f)));
            b.Scale(Mathf.Max(0.001f, UiEase.OutBack(age / PopSeconds, 2.8f)));
            SocialBlade.Vote(b, size);
            HudCanvas.End();
        }

        // ---- ピン（U-1） ----

        /// <summary>
        /// 届いたピンを描く（試合から送られた、出す時間の中のものだけ）。画面の中なら指した所に菱形の印と輪と文字、画面の外なら端に矢印。
        /// colorOf は人の色（印の縁）。distanceFrom は自分の場所（距離を出す。なければ null）。
        /// </summary>
        public static void DrawPings(IReadOnlyList<SocialEvent> events, Camera camera, int localPlayer, System.Func<int, Color> colorOf,
            Vector2? distanceFrom, float scale = 1f)
        {
            if (events == null || camera == null || !HudCanvas.Painting)
            {
                return;
            }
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
            if (ScreenEdgeMarker.Locate(camera, world, 56f * scale, out Vector2 edge, out float angle))
            {
                // 画面の外: 端の矢印と、その内側に種類の文字。
                ShapeBrush arrow = HudCanvas.Begin(edge);
                arrow.Alpha *= alpha;
                HudGlyphs.Pointer(arrow, Vector2.zero, 40f * scale, -angle, Skin.Ink);
                HudGlyphs.Pointer(arrow, Vector2.zero, 30f * scale, -angle, color);
                HudCanvas.End();
                Vector2 label = ScreenEdgeMarker.Inward(edge, angle, 44f * scale);
                DrawLabel(new Vector2(label.x, label.y - 10f * scale), CommsCatalog.PingText(kind), e.Name, null, owner, alpha, scale);
                return;
            }
            // 印は、光の線を引きながら上から落ちてきて、指した所に刺さる。刺さった瞬間に白く光ってから本来の色へ。
            float fall = UiEase.InCubic(UiEase.Span(e.Age, 0f, DropSeconds));
            float landed = e.Age - DropSeconds;
            float up = DropHeight * (1f - fall);
            float squash = landed >= 0f ? 0.45f * Mathf.Exp(-14f * landed) * Mathf.Cos(landed * 34f) : 0f;
            float size = 30f * (1f + squash) * (1f - 0.6f * leave);
            ShapeBrush b = HudCanvas.Begin(edge);
            b.Scale(scale);
            float trail = 1f - UiEase.Span(e.Age, DropSeconds, 0.16f);
            if (trail > 0f)
            {
                b.Rect(0f, (up + DropHeight * 1.5f) * 0.5f, 6f * trail, DropHeight * 1.5f - up, ActParts.Fade(color, trail));
            }
            if (landed >= 0f)
            {
                // 刺さってから 1 秒ごとに広がって消える菱形の輪（最初の 2 回だけ大きく）。出だしが速く、広がりながら薄くなる。
                float ringT = Mathf.Repeat(landed, 1f);
                float reach = Mathf.Lerp(size * 0.5f, landed < 2f ? 66f : 40f, UiEase.Expo(ringT));
                b.Ring(Vector2.zero, reach, Mathf.Lerp(5f, 1f, ringT), 4, 0f, ActParts.Fade(color, alpha * (1f - ringT) * (1f - ringT)));
            }
            b.Alpha *= alpha;
            b.Move(0f, up);
            float white = landed >= 0f ? Mathf.Exp(-9f * landed) * AccessibilitySettings.Current.Flash01 : 0f;
            SocialBlade.Pin(b, size, owner, Color.Lerp(color, Color.white, white));
            HudCanvas.End();
            if (landed >= 0f)
            {
                float shown = UiEase.Glide(UiEase.Span(landed, 0f, 0.24f));
                string distance = from.HasValue ? $"{Mathf.RoundToInt((e.Position - from.Value).magnitude)}m" : null;
                DrawLabel(new Vector2(edge.x, edge.y + (27f + 14f * (1f - shown)) * scale), CommsCatalog.PingText(kind), e.Name, distance,
                    owner, alpha * UiEase.Clamp01(shown * 1.5f), scale);
            }
        }

        // 印の下の 2 行（種類と距離、送った人の名前）。top は 1 行目の上の真ん中。
        private static void DrawLabel(Vector2 top, string kind, string name, string distance, Color owner, float alpha, float scale)
        {
            string first = distance != null ? $"{kind}  {distance}" : kind;
            HudCanvas.Word(first, top + new Vector2(0f, 11f * scale), 13f * scale, new Color(1f, 1f, 1f, alpha));
            HudCanvas.Word(name, top + new Vector2(0f, 30f * scale), 10.5f * scale, new Color(owner.r, owner.g, owner.b, alpha));
        }
    }
}
