using Airerage.Runtime.Settings;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 試合へ入るときのゲート（D-99 の T12。2026-11-17 のユーザーの決定）: 行き先のステージの色の扉が左右から閉じて真ん中でぶつかり、合わせ目の錠が
    /// 回って、ステージの名前の札が開く。扉が開くと試合の始まりの演出（シネマスコープの帯つき）が見える。絵は <see cref="GateAct"/>（docs/15 6.80）。
    /// 時刻は ScreenCurtain が決める。日本語の名前は ScreenCurtain の Text。
    /// </summary>
    public sealed class CurtainGraphic : ShapeGraphic
    {
        [SerializeField, HideInInspector] private Color _door = new Color(0.07f, 0.09f, 0.13f);
        [SerializeField, HideInInspector] private Color _accent = new Color(0.35f, 0.85f, 1f);

        private readonly GateAct _act = new GateAct();
        private float _closeTime = -1f;
        private float _openTime = -1f;
        private string _name = string.Empty;

        /// <summary>扉の閉じ具合（0〜1。1 でぶつかる）・札の出具合（0〜1）・扉の開き具合（0〜1）。</summary>
        public float Close => Mathf.Clamp01(_closeTime / GateAct.Slam);
        public float Plate => _closeTime < 0f ? 0f : GateAct.Plate(_closeTime, _openTime);
        public float Open => Mathf.Clamp01((_openTime - GateAct.Release) / (GateAct.OpenSeconds - GateAct.Release));
        public Color Accent => _accent;

        /// <summary>札に描いている名前（図形で描けない名前は空。ScreenCurtain が Text で出す）。</summary>
        public string DrawnName => _name;

        /// <summary>閉じ始めてからの秒と、開き始めてからの秒（まだ開いていなければ負）。</summary>
        public void Set(float closeTime, float openTime)
        {
            _closeTime = closeTime;
            _openTime = openTime;
            SetVerticesDirty();
        }

        /// <summary>何も描かない。</summary>
        public void Hide() => Set(-1f, -1f);

        /// <summary>行き先の名前。図形で描ければ true（英字・数字だけ）。</summary>
        public bool SetName(string text)
        {
            bool drawable = !string.IsNullOrEmpty(text) && DecisionAct.CanDraw(text);
            _name = drawable ? text : string.Empty;
            SetVerticesDirty();
            return drawable;
        }

        /// <summary>扉の色（行き先のステージの色）。扉は暗く沈めた色、縁はステージの色。</summary>
        public void SetStageColor(Color accent)
        {
            _accent = new Color(accent.r, accent.g, accent.b, 1f);
            _door = Color.Lerp(new Color(0.05f, 0.06f, 0.09f), _accent, 0.22f);
            SetVerticesDirty();
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void Paint(ShapeBrush brush, float width)
        {
            if (_closeTime < 0f)
            {
                return;
            }
            _act.Paint(brush, width, new GateAct.Look
            {
                Close = _closeTime,
                Open = _openTime,
                Time = _closeTime + Mathf.Max(0f, _openTime),
                Name = _name,
                Accent = _accent,
                Door = _door,
                Flash = AccessibilitySettings.Current.Flash01,
            });
        }
    }
}
