using System;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>描く処理を外から渡して使う <see cref="ShapeGraphic"/>（画面の切り替えの形など。毎フレーム Repaint で描き直す）。</summary>
    public sealed class ShapeCanvas : ShapeGraphic
    {
        /// <summary>1 枚を描く処理（筆と、高さを 1080 としたときの幅）。</summary>
        public Action<ShapeBrush, float> Painter { get; set; }

        /// <summary>描き直す。</summary>
        public void Repaint()
        {
            SetVerticesDirty();
        }

        protected override void Paint(ShapeBrush brush, float width)
        {
            Painter?.Invoke(brush, width);
        }

        /// <summary>parent いっぱいに広がる部品を作る。</summary>
        public static ShapeCanvas Create(Transform parent, string name, Action<ShapeBrush, float> painter)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var canvas = go.AddComponent<ShapeCanvas>();
            canvas.raycastTarget = false;
            canvas.Painter = painter;
            return canvas;
        }
    }
}
