using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 一覧の画面のタブの面（docs/15 6.84）: 選んでいないタブは紙より少し暗い札、今のタブは墨の札で後ろに画面の色。今のタブが変わると、墨の札が
    /// 横へすべって移る。どのタブが今かは、画面がこの部品の RectTransform を今のタブの文字の位置と幅に置くことで伝わる（文字の色は TabInk が決める）。
    /// </summary>
    public sealed class TabBlade : ShapeGraphic
    {
        /// <summary>墨の札が移る時間（秒）。</summary>
        public const float SlideSeconds = 0.16f;

        // 文字の左右の余白と、札の高さ（ピクセル）。
        public const float Padding = 20f;
        public const float BladeHeight = 42f;

        [SerializeField] private Text[] _tabs = new Text[0];
        [SerializeField] private Color _accent = Color.white;

        private float _fromLeft;
        private float _fromRight;
        private float _left;
        private float _right;
        private float _movedAt = -100f;
        private bool _placed;

        /// <summary>今のタブの番号（文字の位置から決める。なければ -1）。</summary>
        public int Current
        {
            get
            {
                float x = rectTransform.anchoredPosition.x;
                for (int i = 0; i < _tabs.Length; i++)
                {
                    if (_tabs[i] != null && Mathf.Abs(_tabs[i].rectTransform.anchoredPosition.x - x) < 1f)
                    {
                        return i;
                    }
                }
                return -1;
            }
        }

        public void Configure(Text[] tabs, Color accent)
        {
            _tabs = tabs;
            _accent = accent;
            raycastTarget = false;
        }

        protected override float Unit(Rect rect) => 1f;

        protected override Rect View(Rect rect) => new Rect(rect.x - 2000f, rect.y - 100f, rect.width + 4000f, rect.height + 200f);

        private void LateUpdate()
        {
            float left = rectTransform.anchoredPosition.x;
            float right = left + rectTransform.sizeDelta.x;
            if (!_placed)
            {
                Arrange();
                return;
            }
            if (Mathf.Abs(left - _left) > 0.5f || Mathf.Abs(right - _right) > 0.5f)
            {
                Slide(out _fromLeft, out _fromRight);
                _left = left;
                _right = right;
                _movedAt = Time.unscaledTime;
                RefreshInk();
            }
            if (Time.unscaledTime - _movedAt < SlideSeconds + 0.1f)
            {
                SetVerticesDirty();
            }
        }

        /// <summary>今のタブの位置へ、動かさずに置く（出した直後と、画面を撮る道具）。</summary>
        public void Arrange()
        {
            _fromLeft = _left = rectTransform.anchoredPosition.x;
            _fromRight = _right = _left + rectTransform.sizeDelta.x;
            _placed = true;
            SetVerticesDirty();
            RefreshInk();
        }

        // 文字の色を今のタブに合わせて塗り直す。
        private void RefreshInk()
        {
            foreach (Text tab in _tabs)
            {
                if (tab != null)
                {
                    tab.SetVerticesDirty();
                }
            }
        }

        protected override void OnDisable()
        {
            _placed = false;
            base.OnDisable();
        }

        // 墨の札の今の左右の端（文字の端の位置）。進む側の端が先に着く。
        private void Slide(out float left, out float right)
        {
            float t = (Time.unscaledTime - _movedAt) / SlideSeconds;
            float ahead = UiEase.OutCubic(Mathf.Clamp01(t * 1.5f));
            float behind = UiEase.OutCubic(Mathf.Clamp01(t));
            bool toRight = _left >= _fromLeft;
            left = Mathf.Lerp(_fromLeft, _left, toRight ? behind : ahead);
            right = Mathf.Lerp(_fromRight, _right, toRight ? ahead : behind);
        }

        protected override void Paint(ShapeBrush b, float width)
        {
            // この部品の真ん中を原点にした座標へ（文字の位置は anchoredPosition で比べる）。
            float origin = rectTransform.anchoredPosition.x + rectTransform.rect.width * 0.5f;
            foreach (Text tab in _tabs)
            {
                if (tab == null)
                {
                    continue;
                }
                float x = tab.rectTransform.anchoredPosition.x;
                float w = tab.rectTransform.sizeDelta.x;
                b.Save();
                b.Move(x + w * 0.5f - origin, 0f);
                Skin.Blade(b, w + Padding * 2f, BladeHeight, Skin.PaperDim, 0.24f, Skin.Lean);
                b.Restore();
            }
            float left = rectTransform.anchoredPosition.x;
            float right = left + rectTransform.sizeDelta.x;
            if (Application.isPlaying && _placed)
            {
                Slide(out left, out right);
            }
            b.Save();
            b.Move((left + right) * 0.5f - origin, 0f);
            Skin.Plate(b, right - left + Padding * 2f, BladeHeight, Skin.Ink, _accent, new Vector2(-6f, -6f), 0.24f, Skin.Lean);
            b.Restore();
        }
    }
}
