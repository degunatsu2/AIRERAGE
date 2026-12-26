using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// チェックの箱が付いているときの面（docs/15 6.84。RANDOM STAGES とアイテムを選ぶ画面）: 箱を画面の色で塗り、墨の太いチェックの印を重ねる。
    /// 面の色は Graphic の色（AccentTint が画面の色にする）。
    /// </summary>
    public sealed class CheckTick : ShapeGraphic
    {
        protected override float Unit(Rect rect) => 1f;

        protected override void Paint(ShapeBrush b, float width)
        {
            Rect r = rectTransform.rect;
            float h = r.height;
            Skin.Blade(b, r.width, h, color, 0f, Skin.Lean);
            var points = new[] { new Vector2(-0.3f, 0.02f) * h, new Vector2(-0.08f, -0.22f) * h, new Vector2(0.34f, 0.28f) * h };
            b.Polyline(points, points.Length, false, h * 0.17f, Skin.On(color));
        }
    }
}
