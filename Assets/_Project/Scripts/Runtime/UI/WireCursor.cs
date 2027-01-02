using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メニューのカーソル（docs/15 6.84）: 見出しのアンカーの菱形から、選んでいる項目の左へワイヤーを張り、先をアンカーで留める（題字のワイヤーと同じ形）。
    /// 項目を変えると、アンカーがまっすぐ飛んで次の項目に刺さる。見た目だけで、選ぶ・決めるは待たせない。
    /// 札より奥（左の面のすぐ手前）に置くので、札の上は横切らない。選んでいる札を画面が決める一覧（キャラクター選択）は、Target で渡す。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WireCursor : ShapeGraphic
    {
        /// <summary>アンカーが次の項目へ飛ぶ秒数。</summary>
        public const float FlySeconds = 0.13f;

        private const float Settle = 0.2f;
        private const float Gap = 46f;
        // 項目が見出しの真下に並んでいるとき（横のずれがこれより小さい）は、ワイヤーをまっすぐ下ろす。
        private const float Plumb = 60f;
        private const float Half = 21f;
        private const float WireWidth = 6f;

        [Tooltip("見出しの面（ワイヤーの出る所）")]
        [SerializeField] private HeadingSlab _heading;
        [Tooltip("選ぶ項目のある画面（この中の札を選んでいる間だけ出す）")]
        [SerializeField] private RectTransform _scope;

        // 今の形（画面の切り替えの写しにも引き継ぐため、保存する値にする）。
        [SerializeField, HideInInspector] private bool _shown;
        [SerializeField, HideInInspector] private Vector2 _from;
        [SerializeField, HideInInspector] private Vector2 _to;
        [SerializeField, HideInInspector] private Vector2 _origin;
        [SerializeField, HideInInspector] private float _flyAt = -10f;
        [SerializeField, HideInInspector] private Color _accent = Color.white;

        private RectTransform _aimed;

        /// <summary>選んでいる札を画面が決める一覧の、今の札（null なら EventSystem の選択を使う）。</summary>
        public RectTransform Target { get; set; }

        /// <summary>出しているか（テスト用）。</summary>
        public bool Shown => _shown;

        /// <summary>今指している札（テスト用）。</summary>
        public RectTransform Aimed => _aimed;

        /// <summary>先のアンカーの、今の場所（この部品の座標。テスト用）。</summary>
        public Vector2 Hook => Vector2.LerpUnclamped(_from, _to, Fly(Time.unscaledTime));

        protected override float Unit(Rect rect) => 1f;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(HeadingSlab heading, RectTransform scope)
        {
            _heading = heading;
            _scope = scope;
            raycastTarget = false;
        }

        /// <summary>other の形をそのまま写す（画面の切り替えの写し用）。</summary>
        public void CopyState(WireCursor other)
        {
            _shown = other._shown;
            _from = other._from;
            _to = other._to;
            _origin = other._origin;
            _flyAt = other._flyAt;
            _accent = other._accent;
            SetVerticesDirty();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _aimed = null;
        }

        /// <summary>札 target を、動かさずにすぐ指す（画面を撮る道具用）。</summary>
        public void PointNow(RectTransform target)
        {
            _aimed = target;
            _shown = target != null && _heading != null;
            if (_shown)
            {
                _origin = _heading.AnchorIn(rectTransform);
                _accent = _heading.Accent;
                _from = _to = HookFor(target);
            }
            SetVerticesDirty();
        }

        private void LateUpdate()
        {
            if (_heading == null || _scope == null)
            {
                // 画面の切り替えの写し: 写した形のまま。
                return;
            }
            RectTransform target = Current();
            if (target == null)
            {
                if (_shown)
                {
                    _shown = false;
                    _aimed = null;
                    SetVerticesDirty();
                }
                return;
            }
            float now = Time.unscaledTime;
            Vector2 at = HookFor(target);
            _origin = _heading.AnchorIn(rectTransform);
            _accent = _heading.Accent;
            if (!_shown || _aimed == null)
            {
                // 画面を出したとき: 見出しのアンカーから伸びる。
                _from = _origin;
                _flyAt = now;
            }
            else if (target != _aimed)
            {
                _from = Hook;
                _flyAt = now;
            }
            _aimed = target;
            _to = at;
            _shown = true;
            SetVerticesDirty();
        }

        // 今選んでいる札（scope の中の、見えている項目）。
        private RectTransform Current()
        {
            if (Target != null)
            {
                return Target.gameObject.activeInHierarchy ? Target : null;
            }
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null || !selected.activeInHierarchy || !selected.transform.IsChildOf(_scope))
            {
                return null;
            }
            // 入力欄は、左の見出し（NAME など）ごと 1 行として指す。
            Transform row = selected.GetComponent<InputField>() != null ? selected.transform.parent : selected.transform;
            return row as RectTransform;
        }

        /// <summary>写した形のまま動かないようにする（画面の切り替えの写し）。</summary>
        public void Detach()
        {
            _heading = null;
            _scope = null;
        }

        // 札の左の端の、少し左（この部品の座標。スクロールの外なら、見える範囲の端で止める）。
        private Vector2 HookFor(RectTransform target)
        {
            Rect r = target.rect;
            Vector2 at = rectTransform.InverseTransformPoint(target.TransformPoint(new Vector3(r.xMin + r.height * Skin.Lean * 0.5f, r.center.y)));
            Rect self = rectTransform.rect;
            float x = at.x - Gap;
            float straight = _heading.AnchorIn(rectTransform).x;
            return new Vector2(Mathf.Abs(x - straight) < Plumb ? straight : x, Mathf.Clamp(at.y, self.yMin + 90f, self.yMax - 60f));
        }

        private float Fly(float now) => UiEase.Sweep(UiEase.Clamp01((now - _flyAt) / FlySeconds));

        protected override void Paint(ShapeBrush b, float width)
        {
            if (!_shown)
            {
                return;
            }
            b.Move(-rectTransform.rect.center);
            float now = Application.isPlaying ? Time.unscaledTime : 100000f;
            float t = now - _flyAt;
            Vector2 hook = Vector2.LerpUnclamped(_from, _to, Fly(now));
            b.Line(_origin, hook, WireWidth, Skin.Ink);
            // 刺さった瞬間に少し大きくなって、元の大きさに落ち着く。
            float hit = UiEase.Span(t, FlySeconds * 0.8f, Settle);
            float size = Half * (1f + 0.45f * (1f - UiEase.OutCubic(hit)) * (t > FlySeconds * 0.8f ? 1f : 0f));
            if (t < FlySeconds)
            {
                size *= 0.8f;
            }
            Skin.Anchor(b, hook.x, hook.y, size, Skin.Ink, _accent);
        }
    }
}
