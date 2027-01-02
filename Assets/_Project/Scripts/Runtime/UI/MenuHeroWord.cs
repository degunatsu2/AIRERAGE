using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メインメニューの右の、選んでいる項目の大きな名前（HeroWord。docs/15 6.84）。画面いっぱいに置く。名前を変えると、斜めの板が走り抜けて入れ替わる。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuHeroWord : ShapeGraphic
    {
        [Tooltip("白い紙の面の右の端（画面の幅に対する割合）")]
        [SerializeField] private float _panel = 0.42f;
        [SerializeField, HideInInspector] private string _word = string.Empty;

        private string _before = string.Empty;
        private Color _accent = Color.white;
        private float _at = -10f;

        /// <summary>今の名前（なければ空）。</summary>
        public string Word => _word;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(float panel)
        {
            _panel = panel;
            SetVerticesDirty();
        }

        /// <summary>左の面の右の端（画面の幅に対する割合。字はその右に並べる）。</summary>
        public float Panel
        {
            get => _panel;
            set
            {
                if (!Mathf.Approximately(_panel, value))
                {
                    _panel = value;
                    SetVerticesDirty();
                }
            }
        }

        /// <summary>名前を出す（空なら消す）。accent は走り抜ける板と影の色。</summary>
        public void Show(string word, Color accent)
        {
            word ??= string.Empty;
            if (word.Length > 0)
            {
                accent.a = 1f;
                _accent = accent;
            }
            if (word == _word)
            {
                return;
            }
            _before = _word;
            _word = word;
            _at = Application.isPlaying && isActiveAndEnabled ? Time.unscaledTime : -10f;
            SetVerticesDirty();
        }

        /// <summary>今の名前を、もう一度はじめから出す（前の名前は残さない）。</summary>
        public void Replay()
        {
            _before = string.Empty;
            _at = Time.unscaledTime;
            SetVerticesDirty();
        }

        /// <summary>前の名前を残さず、何も出さない（画面を隠すとき）。</summary>
        public void Clear()
        {
            _word = _before = string.Empty;
            _at = -10f;
            SetVerticesDirty();
        }

        private void Update()
        {
            // 出た後も、文字はゆっくり流れる（HeroWord）。何も出していない間は描き直さない。
            if (_word.Length > 0 || Time.unscaledTime - _at < HeroWord.Seconds + 0.1f)
            {
                SetVerticesDirty();
            }
        }

        protected override void Paint(ShapeBrush brush, float width)
        {
            float t = Application.isPlaying ? Time.unscaledTime - _at : HeroWord.Seconds + 0.5f;
            if (_word.Length == 0 && t > HeroWord.Seconds)
            {
                return;
            }
            Color deep = Color.Lerp(_accent, Skin.Ink, 0.72f);
            deep.a = 1f;
            HeroWord.Paint(brush, width, _panel, _word, _before, t, Color.white, deep, _accent);
        }
    }
}
