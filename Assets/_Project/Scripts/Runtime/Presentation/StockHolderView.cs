using System;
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

        // コアが光ったとき（Charge = 1）の、光る所の明るさの倍率。
        private const float ChargedGlow = 3.4f;

        private static readonly int PaintColor = Shader.PropertyToID("_PaintColor");
        private static readonly int GlowBoost = Shader.PropertyToID("_GlowBoost");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        [SerializeField, ColorUsage(false)] private Color _resonance = DefaultResonance;
        [SerializeField, Range(0f, 1f)] private float _gateOpen;
        [SerializeField] private Transform _gate;
        [SerializeField] private Renderer[] _tinted;

        private MaterialPropertyBlock _block;
        private float _charge;
        private Color _flash = Color.clear;

        /// <summary>共鳴の色。</summary>
        public Color Resonance
        {
            get => _resonance;
            set
            {
                if (_resonance != value)
                {
                    _resonance = value;
                    Apply();
                }
            }
        }

        /// <summary>コアの光の強さ（0 = ふだん、1 = ワイヤーやガードを出している間）。</summary>
        public float Charge
        {
            get => _charge;
            set
            {
                float charge = Mathf.Clamp01(value);
                if (!Mathf.Approximately(_charge, charge))
                {
                    _charge = charge;
                    Apply();
                }
            }
        }

        /// <summary>全体を光らせる色（A = 強さ。攻撃を受けた瞬間などに、体と一緒に光る）。</summary>
        public Color Flash
        {
            get => _flash;
            set
            {
                if (_flash != value)
                {
                    _flash = value;
                    Apply();
                }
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

        /// <summary>本体の外の部品（装着具と小物の光る線）を足す。コアと同じ色で、コアと一緒に光る。</summary>
        public void Share(Renderer part)
        {
            Array.Resize(ref _tinted, _tinted.Length + 1);
            _tinted[_tinted.Length - 1] = part;
            Apply();
        }

        /// <summary>この部品の色を、ここで決めているか。</summary>
        public bool Paints(Renderer part) => _tinted != null && Array.IndexOf(_tinted, part) >= 0;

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
                if (part == null)
                {
                    continue;           // プレハブの読み込みの途中（OnValidate）では、まだ部品がない。読み終わると OnEnable が染める
                }
                part.GetPropertyBlock(_block);
                _block.SetColor(PaintColor, _resonance);
                if (part.sharedMaterial != null && part.sharedMaterial.HasProperty(GlowBoost))
                {
                    _block.SetFloat(GlowBoost, part.sharedMaterial.GetFloat(GlowBoost) * Mathf.Lerp(1f, ChargedGlow, _charge));
                }
                _block.SetFloat(FlashId, _flash.a);
                _block.SetColor(FlashColorId, new Color(_flash.r, _flash.g, _flash.b));
                part.SetPropertyBlock(_block);
            }
            _gate.localRotation = Quaternion.Euler(0f, 0f, -GateAngle * _gateOpen);
        }
    }
}
