using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 画面の左上の見出しの面（docs/15 6.84）: 画面の左上の角からはみ出す墨の面に、画面の色の面を後ろにずらして重ね、見出しの文字を大きく敷く。
    /// 見出しの文字（白）はこの上に置く uGUI の Text。左のアンカーの菱形から、選んでいる項目へワイヤーが伸びる（WireCursor）。
    /// 画面の色が変わるとき（メインメニューの項目など）は、後ろの面の色が左から塗り替わる。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HeadingSlab : ShapeGraphic
    {
        /// <summary>画面の色が塗り替わる秒数。</summary>
        public const float AccentSeconds = 0.25f;

        // 文字の左右の余白（左はアンカーの菱形の分）、文字の上下の真ん中から面の上の端までの余り、面の下の余白。
        private const float RightRoom = 74f;
        private const float BottomRoom = 26f;
        private const float AnchorHalf = 21f;

        [SerializeField] private Text _title;
        [Tooltip("アンカーの菱形の真ん中（見出しの文字の左の端からの距離。ピクセル）")]
        [SerializeField] private float _anchorGap = 46f;
        [SerializeField, HideInInspector] private Color _from = new Color(0.35f, 0.85f, 1f, 1f);
        [SerializeField, HideInInspector] private Color _to = new Color(0.35f, 0.85f, 1f, 1f);
        [SerializeField, HideInInspector] private float _at = -10f;

        private string _shown = string.Empty;
        private float _width;

        /// <summary>見出しの文字。</summary>
        public Text Title => _title;

        /// <summary>画面の色（塗り替えの途中なら、行き先の色）。</summary>
        public Color Accent => _to;

        protected override float Unit(Rect rect) => 1f;

        protected override Rect View(Rect rect) => new Rect(-4000f, -4000f, 8000f, 8000f);

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Text title, Color accent, float anchorGap)
        {
            _title = title;
            _anchorGap = anchorGap;
            accent.a = 1f;
            _from = _to = accent;
            SetVerticesDirty();
        }

        /// <summary>画面の色を変える。</summary>
        public void SetAccent(Color accent)
        {
            accent.a = 1f;
            if (accent == _to)
            {
                return;
            }
            _from = _to;
            _to = accent;
            _at = Application.isPlaying && isActiveAndEnabled ? Time.unscaledTime : -10f;
            SetVerticesDirty();
        }

        /// <summary>other の状態をそのまま写す（画面の切り替えの写し用）。</summary>
        public void CopyState(HeadingSlab other)
        {
            _from = other._from;
            _to = other._to;
            _at = other._at;
            SetVerticesDirty();
        }

        /// <summary>アンカーの菱形の真ん中（space の座標）。</summary>
        public Vector2 AnchorIn(RectTransform space)
        {
            Rect text = TitleRect();
            return space.InverseTransformPoint(rectTransform.TransformPoint(new Vector3(text.xMin - _anchorGap, text.center.y)));
        }

        // 見出しの文字の見えている四角（この部品の座標。幅は文字の幅）。
        private Rect TitleRect()
        {
            RectTransform t = _title.rectTransform;
            Rect box = t.rect;
            float w = _title.preferredWidth;
            float h = _title.fontSize;
            float x = box.xMin;
            float y = _title.alignment == TextAnchor.UpperLeft ? box.yMax - h * 0.62f : box.center.y;
            Vector3 min = rectTransform.InverseTransformPoint(t.TransformPoint(new Vector3(x, y - h * 0.5f)));
            return new Rect(min.x, min.y, w, h);
        }

        private void Update()
        {
            if (_title == null)
            {
                return;
            }
            if (Time.unscaledTime - _at < AccentSeconds + 0.05f || _shown != _title.text || !Mathf.Approximately(_width, _title.preferredWidth))
            {
                SetVerticesDirty();
            }
        }

        protected override void Paint(ShapeBrush b, float width)
        {
            if (_title == null)
            {
                return;
            }
            _shown = _title.text;
            _width = _title.preferredWidth;
            Rect self = rectTransform.rect;
            Rect text = TitleRect();
            b.Move(-self.center);
            // 面: 左と上は画面の外まで。右の辺は 18°。
            float bottom = text.yMin - BottomRoom;
            float top = self.yMax + 40f;
            float h = top - bottom;
            float mid = (top + bottom) * 0.5f;
            float right = text.xMax + RightRoom + (mid - text.center.y) * Skin.Lean;
            float left = self.xMin - 120f;
            b.Move((left + right) * 0.5f, mid);
            float w = right - left;
            float wipe = Application.isPlaying ? UiEase.Glide(UiEase.Clamp01((Time.unscaledTime - _at) / AccentSeconds)) : 1f;
            b.Save();
            b.Move(13f, -12f);
            if (wipe < 1f)
            {
                Skin.Blade(b, w, h, _from);
                b.ClipHalf(new Vector2(Mathf.Lerp(-w * 0.5f, w * 0.5f + h, wipe), 0f), new Vector2(-1f, Skin.Lean));
            }
            Skin.Blade(b, w, h, _to);
            b.Restore();
            Skin.Blade(b, w, h, Skin.Ink);
            string word = MenuOption.WordOf(_title.text);
            if (word.Length > 0)
            {
                Skin.WordTexture(b, word, w, h, h * 1.02f, text.xMin - left - 60f, -h * 0.2f, Skin.InkLift);
            }
            b.Move(-(left + right) * 0.5f, -mid);
            Skin.Anchor(b, text.xMin - _anchorGap, text.center.y, AnchorHalf, _to, Skin.Ink);
        }
    }
}
