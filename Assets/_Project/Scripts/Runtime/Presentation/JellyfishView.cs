using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 水族館のクラゲ（跳ね返す物 + ZoneLook.Jellyfish。2026-11-30 の要望で作った新しいステージ。表示だけ）。本物のミズクラゲは、
    /// 傘をすぼめて水を押し出し、広げて戻る動きをくり返して進む（docs/16 6.10 の出典）。傘を周期的にすぼめ・広げ、触手をゆらす。
    /// 浮き沈みの動きそのものは Core のギミックの往復（ZoneSpec.Moving）。
    /// </summary>
    public sealed class JellyfishView : MonoBehaviour
    {
        [Tooltip("傘（すぼめる・広げる）")]
        [SerializeField] private Transform _bell;
        [Tooltip("触手（ゆらす）")]
        [SerializeField] private Transform[] _tentacles = new Transform[0];
        [Tooltip("脈打つ速さ（回/秒）")]
        [SerializeField] private float _rate = 0.7f;

        private Vector3 _bellScale;
        private Quaternion[] _rest;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform bell, Transform[] tentacles, float rate)
        {
            _bell = bell;
            _tentacles = tentacles;
            _rate = rate;
        }

        private void Awake()
        {
            _bellScale = _bell != null ? _bell.localScale : Vector3.one;
            _rest = new Quaternion[_tentacles.Length];
            for (int i = 0; i < _tentacles.Length; i++)
            {
                _rest[i] = _tentacles[i] != null ? _tentacles[i].localRotation : Quaternion.identity;
            }
        }

        private void LateUpdate()
        {
            float t = Time.time * _rate + transform.position.x * 0.13f;
            // すぼめるのは速く、広げるのはゆっくり（脈の形）。
            float phase = t - Mathf.Floor(t);
            float squeeze = phase < 0.3f ? Mathf.Sin(phase / 0.3f * Mathf.PI * 0.5f) : Mathf.Cos((phase - 0.3f) / 0.7f * Mathf.PI * 0.5f);
            if (_bell != null)
            {
                _bell.localScale = new Vector3(_bellScale.x * (1f - 0.16f * squeeze), _bellScale.y * (1f + 0.12f * squeeze), _bellScale.z * (1f - 0.16f * squeeze));
            }
            for (int i = 0; i < _tentacles.Length; i++)
            {
                if (_tentacles[i] == null)
                {
                    continue;
                }
                float sway = Mathf.Sin(t * Mathf.PI * 2f - i * 0.9f) * 9f;
                _tentacles[i].localRotation = _rest[i] * Quaternion.Euler(sway, 0f, sway * 0.6f);
            }
        }
    }
}
