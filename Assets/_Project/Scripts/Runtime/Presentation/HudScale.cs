using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// オプションの HUD SIZE（AccessibilitySettings.HudScale）で、試合中の決まった場所の表示（右上の札・下の技の札・タイマーと告知・
    /// コンボ・トレーニングの表示）を、それぞれの画面の端を軸に大きくする（docs/23_quality_up_plan.md 6.4。A-7）。
    /// OnGUI の初めに Begin で GUI.matrix に拡大を重ね、描き終えたら返した行列へ戻す。HudOcclusion へ渡す四角は、
    /// 拡大の後の画面の座標に ToScreen で直す（キャラクターの体の四角は画面の座標）。100% のときは何もしない（今までと同じ見た目）。
    /// </summary>
    public static class HudScale
    {
        /// <summary>今の倍率（1 = 100%）。</summary>
        public static float Factor => AccessibilitySettings.Current.HudScale;

        /// <summary>画面の点 pivot（OnGUI の座標）を軸に、今の倍率で大きくする。戻り値は前の GUI.matrix。</summary>
        public static Matrix4x4 Begin(Vector2 pivot)
        {
            return Begin(pivot, Factor);
        }

        /// <summary>画面の点 pivot を軸に、倍率 factor で大きくする。戻り値は前の GUI.matrix。</summary>
        public static Matrix4x4 Begin(Vector2 pivot, float factor)
        {
            Matrix4x4 previous = GUI.matrix;
            if (factor > 0f && !Mathf.Approximately(factor, 1f))
            {
                GUIUtility.ScaleAroundPivot(new Vector2(factor, factor), pivot);
            }
            return previous;
        }

        /// <summary>
        /// 今の座標の点 pivot を軸に scale 倍（と degrees 度の回転）にする行列。GUI.matrix の右に掛けて使う（GUIUtility.ScaleAroundPivot は、軸を
        /// 画面の座標で数えるので、HUD SIZE で大きくした表示の中では軸がずれる）。
        /// </summary>
        public static Matrix4x4 Around(Vector2 pivot, float scale, float degrees = 0f)
        {
            var at = new Vector3(pivot.x, pivot.y, 0f);
            return Matrix4x4.Translate(at) * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, degrees), new Vector3(scale, scale, 1f)) * Matrix4x4.Translate(-at);
        }

        /// <summary>今の GUI.matrix の下の四角を、画面の四角にする。</summary>
        public static Rect ToScreen(Rect rect)
        {
            return ToScreen(GUI.matrix, rect);
        }

        /// <summary>行列 matrix の下の四角を、画面の四角にする（拡大と移動だけ）。</summary>
        public static Rect ToScreen(Matrix4x4 matrix, Rect rect)
        {
            Vector3 min = matrix.MultiplyPoint3x4(new Vector3(rect.xMin, rect.yMin, 0f));
            Vector3 max = matrix.MultiplyPoint3x4(new Vector3(rect.xMax, rect.yMax, 0f));
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        }

        /// <summary>
        /// 上の真ん中を軸に factor 倍した表示の中で、画面の幅いっぱいに見える横の範囲（左の端の x と幅）。
        /// 画面の幅から場所を決める表示（タイマーの右の告知）は、この幅で並べて左の端の分だけずらす。
        /// </summary>
        public static void VisibleSpan(float screenWidth, float factor, out float left, out float width)
        {
            float center = screenWidth * 0.5f;
            float f = factor > 0f ? factor : 1f;
            left = center - center / f;
            width = screenWidth / f;
        }
    }
}
