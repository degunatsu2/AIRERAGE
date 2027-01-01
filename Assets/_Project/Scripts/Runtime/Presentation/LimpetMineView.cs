using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// JUGGERNAUT の E の地雷（docs/13 3.42）。飛んでいる間は磁石の足を下へすぼめて回り、張り付いた瞬間に 4 本が開いて面をつかむ。
    /// 赤い灯は、飛んでいる間はつきっぱなし、張り付いた後は点滅する。
    /// </summary>
    public sealed class LimpetMineView : MonoBehaviour
    {
        /// <summary>張り付いた面から、地雷の中心までの高さ（m。足の磁石の底が面に着く）。</summary>
        public const float Stand = 0.104f;

        private const float FoldedDegrees = -72f;
        private const float OpenSeconds = 0.16f;
        private const float SpinDegreesPerSecond = 560f;
        private const float BlinksPerSecond = 3f;

        [SerializeField] private Transform[] _legs;
        [SerializeField] private Renderer _lamp;

        private bool _set;
        private float _setAt;
        private float _spin;

        /// <summary>足が開ききっているか（テスト用）。</summary>
        public bool IsOpen { get; private set; }

        /// <summary>部品をつなぐ（エディタの JuggernautArmsBuilder が呼ぶ）。</summary>
        public void Configure(Transform[] legs, Renderer lamp)
        {
            _legs = legs;
            _lamp = lamp;
        }

        /// <summary>set は張り付いているか、up は地雷の上の向き。</summary>
        public void Render(Vector3 position, Vector3 up, bool set)
        {
            if (!set)
            {
                _set = false;
                _spin += SpinDegreesPerSecond * Time.deltaTime;
            }
            else if (!_set)
            {
                _set = true;
                _setAt = Time.time;
                // 足の 1 本が手前を向く角度へそろえる。
                _spin = Mathf.Round(_spin / 90f) * 90f + 45f;
            }
            float t = set ? Mathf.Clamp01((Time.time - _setAt) / OpenSeconds) : 0f;
            // 行きすぎて戻る開き方（ばねの足）。
            float open = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
            foreach (Transform leg in _legs)
            {
                leg.localRotation = Quaternion.Euler(0f, 0f, FoldedDegrees * (1f - open));
            }
            IsOpen = t >= 1f;
            transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, _spin, 0f));
            transform.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(t * Mathf.PI));
            _lamp.enabled = !set || Mathf.Repeat(Time.time * BlinksPerSecond, 1f) < 0.5f;
        }

        /// <summary>張り付いて足が開いた形にする（エディタの撮影用）。</summary>
        public void PreviewSet(Vector3 position, Vector3 up)
        {
            _set = true;
            _spin = 45f;
            _setAt = Time.time - OpenSeconds * 1.01f;
            Render(position, up, true);
            _lamp.enabled = true;
        }
    }
}
