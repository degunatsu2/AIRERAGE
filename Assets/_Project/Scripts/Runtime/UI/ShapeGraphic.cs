using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// <see cref="ShapeBrush"/> で描く UI の土台（docs/29 6 章）。Paint に、今の時刻の 1 枚を描くだけでよい。
    /// UI の汎用の部品（VertexHelper）を通さず、描いた形をそのままメッシュにする（頂点の多い画面いっぱいの演出でも軽い）。
    /// 座標は、この部品の四角の真ん中が原点、四角の高さが 1080（上が正）。画面いっぱいに置けば、どの大きさの画面でも同じ絵になる。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public abstract class ShapeGraphic : MaskableGraphic
    {
        /// <summary>描く座標での、四角の高さ。</summary>
        public const float Height = 1080f;

        private static Mesh _mesh;

        private readonly ShapeBrush _brush = new ShapeBrush();

        /// <summary>筆（描く側の部品を作るときに渡す）。</summary>
        protected ShapeBrush Brush => _brush;

        /// <summary>1 枚を描く。width は、高さを 1080 としたときの四角の幅。</summary>
        protected abstract void Paint(ShapeBrush brush, float width);

        /// <summary>見える範囲（この部品の座標。外の形は描かない）。四角の外にもはみ出して描く部品は、広げる。</summary>
        protected virtual Rect View(Rect rect) => rect;

        /// <summary>描く座標の 1 が、この部品の座標でいくつか。</summary>
        protected virtual float Unit(Rect rect) => rect.height / Height;

        protected override void UpdateGeometry()
        {
            Rect rect = rectTransform.rect;
            float unit = Unit(rect);
            if (rect.width < 1f || rect.height < 1f || unit <= 0f)
            {
                canvasRenderer.Clear();
                return;
            }
            _brush.Begin(UiEdgeSmoothing.LocalPixel(this), View(rect));
            _brush.Move(rect.center);
            _brush.Scale(unit);
            Paint(_brush, rect.width / unit);
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "ShapeGraphic", hideFlags = HideFlags.HideAndDontSave };
                _mesh.MarkDynamic();
            }
            _mesh.Clear();
            if (_brush.IndexCount > 0)
            {
                _mesh.SetVertices(_brush.Vertices, 0, _brush.VertexCount);
                _mesh.SetColors(_brush.Colors, 0, _brush.VertexCount);
                _mesh.SetTriangles(_brush.Indices, 0, _brush.IndexCount, 0, false);
            }
            canvasRenderer.SetMesh(_mesh);
        }
    }
}
