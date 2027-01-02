using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 図形の演出（ActLayer）に添える、斜めの小さな札の文字（人の名前や短い説明。日本語も出る。docs/15 6.80・6.84）。墨の刃の左と下に色の縁。札が右へ
    /// 伸びてから文字が見える。
    /// </summary>
    public static class SlantLabel
    {
        /// <summary>
        /// 札を描く。at は札の縦の真ん中の点（OnGUI の座標）、anchor は at が札の横のどこか（0 = 左の端、0.5 = 真ん中）、show は出方 0〜1。
        /// 戻り値は札の幅。
        /// </summary>
        public static float Draw(Vector2 at, float anchor, float height, string text, Color accent, float show)
        {
            if (show <= 0f || string.IsNullOrEmpty(text))
            {
                return 0f;
            }
            float size = height * 0.42f;
            float width = HudCanvas.Width(text, size, 0.03f) + height * 1.7f;
            if (!HudCanvas.Painting)
            {
                return width;
            }
            var plate = new Rect(at.x - width * anchor, at.y - height * 0.5f, width * show, height);
            float edge = height * 0.11f;
            HudPlate.Ink(plate, accent, Mathf.Clamp01(show * 2f), 0.2f, edge);
            HudCanvas.Begin(new Vector2(plate.x + width * 0.5f + edge * 0.5f, at.y - edge * 0.5f));
            HudCanvas.Text(text, 0f, -size * 0.5f, size, 0.5f, new Color(1f, 1f, 1f, show * show), 0f, 0.03f);
            HudCanvas.End();
            return width;
        }
    }
}
