using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 舞い落ちる大きな落ち葉の足場の揺れ（秋の森。2026-11-30 の要望で作った新しいステージ。表示だけ）。落ち葉は左右に揺れながら
    /// 落ちる（flutter。docs/16 6.10 の出典）: 横へ動く向きに傾き、揺れの折り返しで水平に戻る。足場の動き（Core の道のり）から横の
    /// 速さを求めて、見た目の葉だけを傾ける（当たりの箱は傾かない）。
    /// </summary>
    public sealed class LeafFlutterView : MonoBehaviour
    {
        [Tooltip("傾ける葉（足場の見た目の子）")]
        [SerializeField] private Transform _leaf;
        [Tooltip("横の速さ 1 m/s あたりの傾き（度）")]
        [SerializeField] private float _tiltPerSpeed = 7f;
        [Tooltip("傾きの上限（度）")]
        [SerializeField] private float _maxTilt = 22f;

        private Vector3 _last;
        private bool _hasLast;
        private float _tilt;

        /// <summary>今の傾き（度。テスト用）。</summary>
        public float Tilt => _tilt;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform leaf, float tiltPerSpeed, float maxTilt)
        {
            _leaf = leaf;
            _tiltPerSpeed = tiltPerSpeed;
            _maxTilt = maxTilt;
        }

        private void LateUpdate()
        {
            if (_leaf == null)
            {
                return;
            }
            Vector3 position = transform.position;
            float dt = Time.deltaTime;
            if (_hasLast && dt > 0f)
            {
                float vx = (position.x - _last.x) / dt;
                // 道のりの終わりで上へ戻る瞬間（大きく飛ぶ）は傾けない。
                if (Mathf.Abs(vx) < 30f)
                {
                    float target = Mathf.Clamp(-vx * _tiltPerSpeed, -_maxTilt, _maxTilt);
                    _tilt = Mathf.Lerp(_tilt, target, 1f - Mathf.Exp(-dt * 6f));
                }
            }
            _last = position;
            _hasLast = true;
            _leaf.localRotation = Quaternion.Euler(0f, 0f, _tilt) * Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.7f + position.y) * 12f, 0f);
        }
    }
}
