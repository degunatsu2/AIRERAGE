using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// サウンドテスト（L-5。docs/23 6.29）の音の大きさの棒（スペクトラム）。鳴っている音（AudioListener）の周波数ごとの強さを、斜めの棒の
    /// 高さで見せる。棒の下はイメージカラー、上は白へのグラデーション。帯は人の耳に合わせて低い音を細かく分ける（対数の間隔）。
    /// 上がるときは速く、下がるときはゆっくり（音楽プレイヤーのメーターと同じ見え方）。表示だけで、試合には関わらない。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SpectrumBars : MaskableGraphic
    {
        // 周波数の細かさ（AudioListener.GetSpectrumData は 64〜8192 の 2 のべき乗）。
        private const int SampleCount = 512;
        // 棒が下がる速さ（1 秒あたり、高さの割合）。
        private const float FallPerSecond = 1.6f;
        // 強さを高さにする倍率（-60 dB で 0、0 dB で 1 にしたうえでの見やすさの補正）。
        private const float FloorDb = -64f;

        [SerializeField] private int _bars = 28;
        [SerializeField] private float _slant = 0.18f;
        [SerializeField] private float _gap = 6f;
        [SerializeField] private Color _bottom = new Color(0.68f, 0.56f, 1f, 1f);
        [SerializeField] private Color _top = Color.white;

        private float[] _samples;
        private float[] _levels;
        private int[] _bandEdges;
        private bool _live = true;

        /// <summary>今の棒の高さ（0〜1。テスト用）。</summary>
        public float LevelAt(int bar) => _levels != null && bar >= 0 && bar < _levels.Length ? _levels[bar] : 0f;

        /// <summary>棒の数。</summary>
        public int Bars => _bars;

        /// <summary>鳴っている音を毎フレーム読むか（止めると、棒はゆっくり 0 へ下がる）。</summary>
        public bool Live
        {
            get => _live;
            set => _live = value;
        }

        /// <summary>棒の数・傾き・下の色を決める。</summary>
        public void Configure(int bars, float slant, Color bottom)
        {
            _bars = Mathf.Clamp(bars, 4, 64);
            _slant = slant;
            _bottom = bottom;
            raycastTarget = false;
            _levels = null;
            SetVerticesDirty();
        }

        private void EnsureBuffers()
        {
            if (_levels != null && _levels.Length == _bars)
            {
                return;
            }
            _samples = new float[SampleCount];
            _levels = new float[_bars];
            _bandEdges = new int[_bars + 1];
            // 対数の間隔（約 60 Hz〜16 kHz。48 kHz で 1 つの区切りは 47 Hz）。同じ区切りに重ならないように 1 つずつは進める。
            float low = Mathf.Log(1.3f);
            float high = Mathf.Log(SampleCount * 0.66f);
            int previous = 0;
            for (int i = 0; i <= _bars; i++)
            {
                int edge = Mathf.RoundToInt(Mathf.Exp(Mathf.Lerp(low, high, (float)i / _bars)));
                edge = Mathf.Clamp(Mathf.Max(edge, i == 0 ? 1 : previous + 1), 1, SampleCount);
                _bandEdges[i] = edge;
                previous = edge;
            }
        }

        private void Update()
        {
            EnsureBuffers();
            bool changed = false;
            float fall = FallPerSecond * Time.unscaledDeltaTime;
            if (_live)
            {
                AudioListener.GetSpectrumData(_samples, 0, FFTWindow.BlackmanHarris);
            }
            for (int i = 0; i < _bars; i++)
            {
                float target = 0f;
                if (_live)
                {
                    float peak = 0f;
                    for (int k = _bandEdges[i]; k < _bandEdges[i + 1] && k < SampleCount; k++)
                    {
                        peak = Mathf.Max(peak, _samples[k]);
                    }
                    // 高い音ほど弱く出るので、少し持ち上げる（ピンクノイズがおよそ平らに見える程度）。
                    float tilt = 1f + 2.2f * i / Mathf.Max(1, _bars - 1);
                    float db = 20f * Mathf.Log10(Mathf.Max(peak * tilt, 1e-6f));
                    target = Mathf.Clamp01((db - FloorDb) / -FloorDb);
                }
                float level = target > _levels[i] ? Mathf.Lerp(_levels[i], target, 0.6f) : Mathf.Max(target, _levels[i] - fall);
                if (!Mathf.Approximately(level, _levels[i]))
                {
                    _levels[i] = level;
                    changed = true;
                }
            }
            if (changed)
            {
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            EnsureBuffers();
            Rect r = GetPixelAdjustedRect();
            float barWidth = (r.width - _gap * (_bars - 1)) / _bars;
            if (barWidth <= 0f)
            {
                return;
            }
            for (int i = 0; i < _bars; i++)
            {
                // いちばん低い所にも薄い棒（止まっていても棒の並びが見える）。
                float level = Mathf.Max(0.04f, _levels[i]);
                float height = r.height * level;
                float x = r.xMin + i * (barWidth + _gap);
                float shift = height * _slant;
                Color top = Color.Lerp(_bottom, _top, level);
                Color bottom = _bottom;
                bottom.a = 0.55f + 0.45f * level;
                int start = vh.currentVertCount;
                vh.AddVert(new Vector2(x, r.yMin), bottom, Vector2.zero);
                vh.AddVert(new Vector2(x + barWidth, r.yMin), bottom, Vector2.zero);
                vh.AddVert(new Vector2(x + barWidth + shift, r.yMin + height), top, Vector2.zero);
                vh.AddVert(new Vector2(x + shift, r.yMin + height), top, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);
            }
            UiEdgeSmoothing.Apply(vh, this);
        }
    }
}
