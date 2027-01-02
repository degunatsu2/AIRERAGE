using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 下水道の回転灯（路地裏。2026-12-01 の 2 回目の要望: 下水道の構造を調べて、実際にありそうな装置を置く）。表示だけ。
    /// 雨水の入る下水道管の中で作業するときは、急な増水を知らせるブザー付きの回転灯を置いて退避を伝える（国土交通省の「局地的な大雨に
    /// 対する下水道管渠内工事等安全対策の手引き（案）」と自治体の特記仕様書。docs/16 6.12 の出典）。放流の予告から終わりまで、赤いレンズを
    /// 明るくし、光の帯を縦の軸の周りに回す（横から見ると、帯が伸び縮みして明滅する）。時間は放流の水の StageZoneView から読む。
    /// </summary>
    public sealed class FloodBeaconView : MonoBehaviour
    {
        [Tooltip("放流の水（周期のある水）の表示。予告と効いている間を読む")]
        [SerializeField] private StageZoneView _view;
        [Tooltip("回る光の帯（縦の軸の周りに回す）")]
        [SerializeField] private Transform[] _beams = new Transform[0];
        [Tooltip("赤いレンズ（点いている間は明るく）")]
        [SerializeField] private Renderer[] _lenses = new Renderer[0];
        [SerializeField] private Color _onColor = new Color(2.4f, 0.32f, 0.12f);
        [SerializeField] private Color _offColor = new Color(0.32f, 0.05f, 0.04f);
        [Tooltip("回る速さ（度/秒）")]
        [SerializeField] private float _spin = 420f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock _block;
        private float _angle;
        private bool _shownOn = true;

        /// <summary>点いているか（テスト用）。</summary>
        public bool IsOn { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(StageZoneView view, Transform[] beams, Renderer[] lenses)
        {
            _view = view;
            _beams = beams;
            _lenses = lenses;
        }

        private void LateUpdate()
        {
            bool on = false;
            if (_view != null)
            {
                int warning = _view.CoreZone.Timing.WarningTicks;
                on = _view.ActiveElapsedTicks >= 0 || (_view.TicksUntilActive > 0 && _view.TicksUntilActive <= warning);
            }
            Show(on, Time.deltaTime);
        }

        /// <summary>点けるか消すか（撮影のときはエディタから呼ぶ）。dt は回す時間（秒）。</summary>
        public void Show(bool on, float dt)
        {
            IsOn = on;
            if (on)
            {
                _angle = Mathf.Repeat(_angle + _spin * dt, 360f);
            }
            for (int i = 0; i < _beams.Length; i++)
            {
                if (_beams[i] == null)
                {
                    continue;
                }
                if (_beams[i].gameObject.activeSelf != on)
                {
                    _beams[i].gameObject.SetActive(on);
                }
                _beams[i].localRotation = Quaternion.Euler(0f, _angle + i * 37f, 0f);
            }
            if (on == _shownOn)
            {
                return;
            }
            _shownOn = on;
            _block ??= new MaterialPropertyBlock();
            foreach (Renderer lens in _lenses)
            {
                if (lens == null)
                {
                    continue;
                }
                lens.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, on ? _onColor : _offColor);
                lens.SetPropertyBlock(_block);
            }
        }
    }
}
