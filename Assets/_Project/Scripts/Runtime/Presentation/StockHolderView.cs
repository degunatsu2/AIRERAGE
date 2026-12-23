using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// ストックホルダー（docs/25）の見た目: 共鳴の色 1 つで、真ん中の結晶・差し色の輪と線・井戸の光をまとめて染める。門の開き具合も持つ。
    /// 材質は全員で共有し、色は MaterialPropertyBlock で人ごとに変える。
    /// </summary>
    [ExecuteAlways]
    public sealed class StockHolderView : MonoBehaviour
    {
        /// <summary>仮の共鳴の色（青。キャラクターごとの色は未決定）。</summary>
        public static readonly Color DefaultResonance = new Color(0f, 0.665f, 0.906f);

        // 門がいちばん開いたときの角度（度）。tools/equipment/stock_holder/design.py の GATE_OPEN と同じ。
        private const float GateAngle = 22f;

        private static readonly int PaintColor = Shader.PropertyToID("_PaintColor");

        [SerializeField, ColorUsage(false)] private Color _resonance = DefaultResonance;
        [SerializeField, Range(0f, 1f)] private float _gateOpen;
        [SerializeField] private Transform _gate;
        [SerializeField] private Renderer[] _tinted;

        private MaterialPropertyBlock _block;

        /// <summary>共鳴の色。</summary>
        public Color Resonance
        {
            get => _resonance;
            set
            {
                _resonance = value;
                Apply();
            }
        }

        /// <summary>門の開き具合（0 = 閉、1 = 全開）。</summary>
        public float GateOpen
        {
            get => _gateOpen;
            set
            {
                _gateOpen = Mathf.Clamp01(value);
                Apply();
            }
        }

        /// <summary>部品をつなぐ（エディタの StockHolderBuilder が呼ぶ）。</summary>
        public void Configure(Transform gate, Renderer[] tinted)
        {
            _gate = gate;
            _tinted = tinted;
            Apply();
        }

        private void OnEnable()
        {
            Apply();
        }

        private void OnValidate()
        {
            Apply();
        }

        private void Apply()
        {
            if (_gate == null || _tinted == null)
            {
                return;
            }
            _block ??= new MaterialPropertyBlock();
            foreach (Renderer part in _tinted)
            {
                part.GetPropertyBlock(_block);
                _block.SetColor(PaintColor, _resonance);
                part.SetPropertyBlock(_block);
            }
            _gate.localRotation = Quaternion.Euler(0f, 0f, -GateAngle * _gateOpen);
        }
    }
}
