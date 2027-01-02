using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メニューの背景: ステージをゆっくり横切って映すカメラ（D-69 の (b)）。向きは変えず（横から見たまま）、位置だけをゆっくり動かす。
    /// タイトルからメインメニューへの切り替え（D-87 の T4 スカイダイブ）でも距離は変えない（前は前へ突進して元の距離へ戻ったが、
    /// メインメニューでズームの前に戻るのが不自然だった。2026-11-18 の要望）。
    /// ゲームを始めたときのタイトルの演出では、窓が開いてステージが見える瞬間に、少し寄った所から元の距離へ引く（PullBack。docs/15 6.80。
    /// 元の距離で落ち着くので、その後に動きが戻ることはない）。
    /// </summary>
    public sealed class MenuCameraDrift : MonoBehaviour
    {
        [Tooltip("映す中心（ステージの真ん中のあたり）")]
        [SerializeField] private Vector3 _center = new Vector3(0f, 6f, 0f);
        [Tooltip("左右と上下に動く幅（m）")]
        [SerializeField] private Vector2 _range = new Vector2(22f, 5f);
        [Tooltip("ステージからの距離（m）")]
        [SerializeField] private float _distance = 44f;
        [Tooltip("1 往復にかかる秒数（左右）")]
        [SerializeField] private float _period = 70f;

        // 引き始めの距離（元の距離に対する割合）と、引き終わるまでの秒。
        private const float PullFrom = 0.72f;
        private const float PullSeconds = 1.8f;

        private float _pulledAt = -1000f;

        /// <summary>今の距離（元の距離に対する割合。テスト用）。</summary>
        public float Reach => Mathf.LerpUnclamped(PullFrom, 1f, UiEase.Expo((Time.unscaledTime - _pulledAt) / PullSeconds));

        /// <summary>少し寄った所から元の距離へ引く（since 秒前に始めたことにする）。</summary>
        public void PullBack(float since = 0f)
        {
            _pulledAt = Time.unscaledTime - since;
        }

        private void LateUpdate()
        {
            float t = Time.unscaledTime * Mathf.PI * 2f / Mathf.Max(1f, _period);
            transform.position = _center + new Vector3(Mathf.Sin(t) * _range.x, Mathf.Sin(t * 1.7f + 1f) * _range.y, -_distance * Reach);
            transform.rotation = Quaternion.identity;
        }
    }
}
