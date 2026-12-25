using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 図形の演出（ActLayer）に添える、斜めの小さな札の文字（人の名前や短い説明。日本語も出るので字体で描く。docs/15 6.80）。OnGUI で呼ぶ。
    /// 左の縁の色の線が先に立ち、札が右へ伸びてから文字が見える。
    /// </summary>
    public static class SlantLabel
    {
        /// <summary>
        /// 札を描く。at は札の縦の真ん中の点（OnGUI の座標）、anchor は at が札の横のどこか（0 = 左の端、0.5 = 真ん中）、show は出し具合（0〜1）。
        /// 戻り値は札の幅。
        /// </summary>
        public static float Draw(Vector2 at, float anchor, float height, string text, GUIStyle style, Color accent, float show)
        {
            if (show <= 0f || string.IsNullOrEmpty(text))
            {
                return 0f;
            }
            float pad = height * 0.62f;
            float width = GameFonts.CalcSize(style, new GUIContent(text)).x + pad * 2f;
            var plate = new Rect(at.x - width * anchor, at.y - height * 0.5f, width, height);
            Color previous = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            Matrix4x4 shear = Matrix4x4.identity;
            shear.m01 = -ScreenCuts.Slant;
            Vector3 center = plate.center;
            GUI.matrix = matrix * Matrix4x4.Translate(center) * shear * Matrix4x4.Translate(-center);
            GUI.color = HudFade.Apply(new Color(ActParts.Ink.r, ActParts.Ink.g, ActParts.Ink.b, 0.9f * show));
            GUI.DrawTexture(new Rect(plate.x, plate.y, plate.width * show, plate.height), Texture2D.whiteTexture);
            GUI.color = HudFade.Apply(new Color(accent.r, accent.g, accent.b, show));
            GUI.DrawTexture(new Rect(plate.x, plate.y, Mathf.Max(3f, height * 0.16f), plate.height), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, show * show));
            GameFonts.Label(plate, text, style);
            GUI.color = previous;
            return width;
        }
    }
}
