using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メニューの左の面（D-91 の白地。2026-12-26 に演出と同じ絵柄で描き直した。docs/15 6.84）: 紙の地に、選んでいる項目（または画面）の名前を
    /// 大きな文字で敷いてゆっくり流し、試合・ステージの画面との境目に、画面の色の太い帯・墨の帯・外へ散る菱形を 18° に傾けて置く（MenuField）。
    /// 項目を変えると、帯の色がカーソルの動いた向きに上から下へ（上へ移ったら下から上へ）塗り替わり（0.25 秒。前の色と混ぜない）、敷いた文字が
    /// 横から入れ替わり、境目が少し右へずれる。
    /// 画面いっぱいの面（ネットワークの画面と待機所。境目なし）は、右の端を画面の色で塗る。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MainMenuPanel : ShapeGraphic
    {
        /// <summary>帯の色が変わる秒数。</summary>
        public const float ColorSeconds = 0.25f;
        /// <summary>境目が動く秒数。</summary>
        public const float MoveSeconds = 0.35f;
        /// <summary>試合の画面との境目の傾き（高さ 1 に対する横のずれ）。</summary>
        public const float EdgeLean = Skin.Lean;

        // 項目ごとに境目が右へずれる量（面の幅に対する割合）、敷いた文字が入ってくる秒数。
        private const float EdgeStep = 0.008f;
        private const float WordSeconds = 0.4f;

        /// <summary>試合の画面との境目がどこにあるか。</summary>
        public enum EdgeSides
        {
            /// <summary>画面いっぱい（右の端を画面の色で塗る）。</summary>
            None,
            /// <summary>右の端（左は画面の端）。</summary>
            Right,
        }

        [Tooltip("敷く文字（英字。項目のある画面では、選んだ項目の名前に変わる）")]
        [SerializeField] private string _word = string.Empty;
        [Tooltip("試合の画面との境目")]
        [SerializeField] private EdgeSides _edges = EdgeSides.Right;
        [Tooltip("画面いっぱいの面で、画面の色に塗り始める所（面の幅に対する割合。真ん中の高さで）")]
        [SerializeField] private float _fullEdge = 0.86f;

        // 今の状態（画面の切り替えの写しにも引き継ぐため、保存する値にする）。
        [SerializeField, HideInInspector] private int _index = -1;
        [SerializeField, HideInInspector] private Color _fromColor = Color.clear;
        [SerializeField, HideInInspector] private Color _toColor = Color.clear;
        [SerializeField, HideInInspector] private float _colorAt = -10f;
        // 塗り替えが上から下へ進むか（下の項目へ移ったとき）。
        [SerializeField, HideInInspector] private bool _downward = true;
        [SerializeField, HideInInspector] private float _fromShift;
        [SerializeField, HideInInspector] private float _toShift;
        [SerializeField, HideInInspector] private float _moveAt = -10f;
        [SerializeField, HideInInspector] private float _wordAt = -10f;

        /// <summary>今選んでいる項目（テスト用。まだなければ -1）。</summary>
        public int Index => _index;

        /// <summary>帯の今の色。</summary>
        public Color BandColor => Wipe(Time.unscaledTime) >= 0.5f ? _toColor : _fromColor;

        /// <summary>境目が置き場所から右へずれている量（面の幅に対する割合。テスト用）。</summary>
        public float ShiftNow => CurrentShift(Time.unscaledTime);

        /// <summary>地の色（テスト用）。</summary>
        public Color Paper => Skin.Paper;

        /// <summary>境目（テスト用）。</summary>
        public EdgeSides Edges => _edges;

        /// <summary>敷いている文字（テスト用）。</summary>
        public string Word => _word;

        protected override float Unit(Rect rect) => 1f;

        // 帯・菱形・画面いっぱいの塗りは、面の四角の外にもはみ出す。
        protected override Rect View(Rect rect) => new Rect(rect.x - 100f, rect.y - 20f, rect.width + 900f, rect.height + 40f);

        /// <summary>紙と帯の境目と、墨の帯の右の端の場所（space の座標の x。真ん中の高さで）。</summary>
        public void EdgesIn(RectTransform space, out float bandLeft, out float right)
        {
            Rect r = rectTransform.rect;
            float edge = EdgeOf(r, Time.unscaledTime);
            float inner = edge - MenuField.InkWidth - (_edges == EdgeSides.None ? 0f : MenuField.BandWidth);
            bandLeft = space.InverseTransformPoint(rectTransform.TransformPoint(new Vector3(inner, r.center.y))).x;
            right = space.InverseTransformPoint(rectTransform.TransformPoint(new Vector3(edge, r.center.y))).x;
        }

        /// <summary>敷く文字と、試合の画面との境目（シーンのビルダー用）。</summary>
        public void Configure(string word, EdgeSides edges, float fullEdge = 0.86f)
        {
            _word = MenuOption.WordOf(word);
            _edges = edges;
            _fullEdge = fullEdge;
            SetVerticesDirty();
        }

        /// <summary>画面の色を accent にする（項目のない画面。動かさない）。</summary>
        public void SetAccent(Color accent)
        {
            if (_index == 0 && _toColor == new Color(accent.r, accent.g, accent.b, 1f))
            {
                return;
            }
            Select(0, accent);
        }

        /// <summary>敷く文字を word にする（日本語の名前なら、そのまま）。</summary>
        public void SetWord(string word)
        {
            string next = MenuOption.WordOf(word);
            if (next.Length == 0 || next == _word)
            {
                return;
            }
            _word = next;
            _wordAt = Application.isPlaying && isActiveAndEnabled ? Time.unscaledTime : -10f;
            SetVerticesDirty();
        }

        /// <summary>index 番目の項目を、色 accent で選んだ。</summary>
        public void Select(int index, Color accent)
        {
            float now = Time.unscaledTime;
            accent.a = 1f;
            // 初めてのとき・再生していないとき・出していないとき（画面を出す前に色を決める）は、動かさずにすぐその形にする。
            bool first = _index < 0 || !Application.isPlaying || !isActiveAndEnabled;
            _fromColor = first ? accent : BandColor;
            _toColor = accent;
            _downward = index >= _index;
            _colorAt = first ? -10f : now;
            float shift = EdgeStep * Mathf.Max(0, index);
            _fromShift = first ? shift : CurrentShift(now);
            _toShift = shift;
            _moveAt = first ? -10f : now;
            _index = index;
            SetVerticesDirty();
        }

        /// <summary>other の状態をそのまま写す（画面の切り替えの写し用）。</summary>
        public void CopyState(MainMenuPanel other)
        {
            if (other == null)
            {
                return;
            }
            _word = other._word;
            _index = other._index;
            _fromColor = other._fromColor;
            _toColor = other._toColor;
            _colorAt = other._colorAt;
            _downward = other._downward;
            _fromShift = other._fromShift;
            _toShift = other._toShift;
            _moveAt = other._moveAt;
            _wordAt = other._wordAt;
            color = other.color;
            SetVerticesDirty();
        }

        // 塗り替えの進み（0〜1）。
        private float Wipe(float now) => now - _colorAt >= ColorSeconds ? 1f : UiEase.Glide((now - _colorAt) / ColorSeconds);

        private float CurrentShift(float now)
        {
            float t = (now - _moveAt) / MoveSeconds;
            return t >= 1f ? _toShift : Mathf.LerpUnclamped(_fromShift, _toShift, UiEase.SnapOut(t));
        }

        // 境目の x（真ん中の高さで。面の座標）。
        /// <summary>
        /// 右の端が right の面（画面いっぱいの高さ 1080）の、画面の上から y の高さでの紙の右の縁（帯の左）の x（シーンのビルダー用）。
        /// </summary>
        public static float PaperEdge(float right, float y) => right - MenuField.InkWidth - MenuField.BandWidth + (540f - y) * Skin.Lean;

        private float EdgeOf(Rect r, float now) =>
            _edges == EdgeSides.None ? r.xMin + r.width * _fullEdge : r.xMax + r.width * CurrentShift(now);

        private void Update()
        {
            // 敷いた文字がいつもゆっくり流れているので、毎フレーム描き直す。
            SetVerticesDirty();
        }

        protected override void Paint(ShapeBrush b, float width)
        {
            Rect r = rectTransform.rect;
            float now = Application.isPlaying ? Time.unscaledTime : 0f;
            float edge = EdgeOf(r, Application.isPlaying ? now : 100000f) - r.center.x;
            float left = -width * 0.5f;
            Color accent = _index < 0 ? Skin.PaperDim : _toColor;
            MenuField.Paint(b, new MenuField.Look
            {
                Area = new Rect(left, -r.height * 0.5f, edge - left, r.height),
                Accent = accent,
                Before = _index < 0 ? accent : _fromColor,
                Wipe = Application.isPlaying ? Wipe(now) : 1f,
                Downward = _downward,
                Word = _word,
                Enter = Application.isPlaying ? UiEase.Glide(UiEase.Clamp01((now - _wordAt) / WordSeconds)) : 1f,
                Time = now,
                Full = _edges == EdgeSides.None,
            });
        }
    }
}
