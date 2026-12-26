using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Net
{
    /// <summary>
    /// 途中から人が部屋に入った知らせ（OnlineSession.JoinNotices。2026-11-03 のユーザーの要望）を、画面の左下に小さな黄色い文字で出す
    /// （日本語は「名前が入室しました」、英語は「名前 JOIN」）。左の線が伸び、そこから文字がすべり出て、最後は左の端へ戻る。OnGUI の中で呼ぶ。
    /// </summary>
    public static class JoinNoticeHud
    {
        private static readonly Color Yellow = new Color(1f, 0.86f, 0.25f);

        // 去る動きの長さ（残りの秒数）。
        private const float LeaveSeconds = 0.22f;

        /// <summary>知らせを、新しいものほど下に並べて描く（画面の下の端から bottom だけ上を下の端にする。観戦の帯の上に出すとき）。</summary>
        public static void Draw(IReadOnlyList<OnlineSession.JoinNotice> notices, float bottom = 0f)
        {
            if (notices == null || notices.Count == 0 || !HudCanvas.Painting)
            {
                return;
            }
            float unit = HudScale.Factor;
            float y = Screen.height - 40f * unit - Mathf.Max(0f, bottom);
            for (int i = notices.Count - 1; i >= 0; i--)
            {
                OnlineSession.JoinNotice notice = notices[i];
                float left = OnlineSession.JoinNotice.Seconds - notice.Age;
                float leave = UiEase.InCubic(1f - left / LeaveSeconds);
                float line = UiEase.Expo(notice.Age / 0.2f) * (1f - leave);
                float shown = UiEase.Glide(UiEase.Span(notice.Age, 0.04f, 0.32f)) * (1f - leave);
                ShapeBrush b = HudCanvas.Begin(new Vector2(24f * unit, y));
                b.Scale(unit);
                b.Slant(0f, 0f, 9f, 27f * line, Skin.Lean, Skin.Ink);
                b.Slant(0f, 0f, 5f, 22f * line, Skin.Lean, Yellow);
                HudCanvas.End();
                HudCanvas.Word(Loc.T($"{notice.Name} JOINED", $"{notice.Name}が入室しました"), new Vector2((40f - 90f * (1f - shown)) * unit, y), 13f * unit,
                    new Color(Yellow.r, Yellow.g, Yellow.b, UiEase.Clamp01(shown * 1.4f)), 0f);
                y -= 28f * unit;
            }
        }
    }
}
