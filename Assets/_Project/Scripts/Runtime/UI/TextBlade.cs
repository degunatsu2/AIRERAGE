using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 試合の画面の上に 1 行だけ出す文の、後ろの墨の札（docs/15 6.84。結果の画面の知らせなど）。札の幅は文の長さに合わせ、文が空なら出さない。
    /// 文字の置き場所（RectTransform と寄せる向き）はそのままで、同じ親の中で文字の 1 つ前に置く。
    /// </summary>
    public sealed class TextBlade : ShapeGraphic
    {
        // 文字の左右の余白と、札の高さ（文字の大きさに対する割合）、後ろの面のずれ。
        private const float Padding = 1.1f;
        private const float HeightOf = 1.75f;
        private const float Shift = 5f;

        [SerializeField] private Text _source;

        private string _shown;
        private Color _edge;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Text source)
        {
            _source = source;
            raycastTarget = false;
            SetVerticesDirty();
        }

        /// <summary>出している札の幅（文がなければ 0。テスト用）。</summary>
        public float Width => Shown ? _source.preferredWidth + _source.fontSize * Padding * 2f : 0f;

        private bool Shown => _source != null && _source.isActiveAndEnabled && !string.IsNullOrEmpty(_source.text);

        protected override float Unit(Rect rect) => 1f;

        protected override Rect View(Rect rect) => new Rect(rect.x - 80f, rect.y - 40f, rect.width + 160f, rect.height + 80f);

        private void LateUpdate()
        {
            string text = Shown ? _source.text : string.Empty;
            Color edge = _source != null ? _source.color : Color.clear;
            if (text != _shown || edge != _edge)
            {
                _shown = text;
                _edge = edge;
                SetVerticesDirty();
            }
        }

        protected override void Paint(ShapeBrush b, float width)
        {
            if (!Shown)
            {
                return;
            }
            Rect area = rectTransform.rect;
            float w = Width;
            float h = _source.fontSize * HeightOf;
            int column = (int)_source.alignment % 3;
            float x = column == 0 ? area.xMin + w * 0.5f - _source.fontSize * Padding : column == 1 ? area.center.x : area.xMax - w * 0.5f + _source.fontSize * Padding;
            Color back = _source.color;
            back.a = 1f;
            b.Save();
            b.Move(x - area.center.x, 0f);
            Skin.Plate(b, w, h, Skin.Ink, back, new Vector2(-Shift, -Shift), 0.24f, Skin.Lean);
            b.Restore();
        }
    }
}
