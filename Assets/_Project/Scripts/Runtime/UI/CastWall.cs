using Airerage.Runtime.Settings;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// キャラクター選択の後ろの絵（<see cref="CastAct"/>。docs/15 6.80）: 選んでいるキャラクターの色の帯と、名前の大きな文字の流れ、決めたときの叩きつけ。
    /// 白い背景の後ろに置く。何を見せるかは CharacterSelectMotion が毎フレーム渡す。
    /// 状態はすべて保存できる値で持つ（画面の切り替えの写しが、同じ絵のまま動き続けるため）。
    /// </summary>
    public sealed class CastWall : ShapeGraphic
    {
        private const float Never = -100f;

        [SerializeField, HideInInspector] private string _name = string.Empty;
        [SerializeField, HideInInspector] private string _before = string.Empty;
        [SerializeField, HideInInspector] private Color _tone = Color.white;
        [SerializeField, HideInInspector] private Color _toneBefore = Color.white;
        [SerializeField, HideInInspector] private float _changedAt = Never;
        [SerializeField, HideInInspector] private float _decidedAt = Never;

        private readonly CastAct _act = new CastAct();

        /// <summary>見せている名前（なければ空。テスト用）。</summary>
        public string ShownName => _name;

        /// <summary>決めた演出を見せているか（テスト用）。</summary>
        public bool Deciding => Time.unscaledTime - _decidedAt < CastAct.DecideSeconds;

        /// <summary>決めた後の見た目か（決めた演出の間も含む。テスト用）。</summary>
        public bool Decided => _decidedAt > Never;

        /// <summary>parent の index 番目の子として、画面いっぱいに作る。</summary>
        public static CastWall Create(Transform parent, int index)
        {
            var go = new GameObject("CastWall", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.SetSiblingIndex(index);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var wall = go.AddComponent<CastWall>();
            wall.raycastTarget = false;
            return wall;
        }

        /// <summary>見せるキャラクター（毎フレーム呼んでよい。変わったときだけ演出が出る。name が空なら何も出さない）。決めた演出の間は、終わってから変わる。</summary>
        public void Show(string name, Color color)
        {
            name ??= string.Empty;
            if (name == _name)
            {
                _tone = color;
                return;
            }
            if (Deciding && name.Length > 0)
            {
                return;
            }
            _before = _name;
            _toneBefore = _name.Length > 0 ? _tone : color;
            _name = name;
            _tone = color;
            _changedAt = Time.unscaledTime;
            _decidedAt = Never;
        }

        /// <summary>今見せているキャラクターに決めた。</summary>
        public void Decide(string name, Color color)
        {
            _name = name ?? string.Empty;
            _tone = color;
            _changedAt = Never;
            _decidedAt = Time.unscaledTime;
        }

        /// <summary>決めたのを取り消した。</summary>
        public void Release() => _decidedAt = Never;

        /// <summary>source と同じ状態にする（画面の切り替えの、出てくる画面の写し）。</summary>
        public void CopyState(CastWall source)
        {
            _name = source._name;
            _before = source._before;
            _tone = source._tone;
            _toneBefore = source._toneBefore;
            _changedAt = source._changedAt;
            _decidedAt = source._decidedAt;
        }

        private void Update()
        {
            SetVerticesDirty();
        }

        protected override void Paint(ShapeBrush brush, float width)
        {
            if (_name.Length == 0)
            {
                return;
            }
            float now = Time.unscaledTime;
            _act.Paint(brush, width, new CastAct.Look
            {
                Name = _name,
                Before = _before,
                Color = _tone,
                ColorBefore = _toneBefore,
                Since = now - _changedAt,
                Decide = Decided ? now - _decidedAt : -1f,
                Time = now,
                Flash = AccessibilitySettings.Current.Flash01,
            });
        }
    }
}
