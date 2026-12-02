using Airerage.Core.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 鳥（秋の森。StageTrapKind.Bird。2026-12-02 の要望。表示だけ。川辺に多いアオサギ）。位置は Core（StageTrap.TryGetBird）、足から下げた
    /// アクセサリ（菱形のアンカー）は体の中心 + StageTrap.BirdAnchorOffset（ワイヤーがつながる所。Core の AddAnchors と同じ）。
    /// 動きは実際のアオサギを手本にした（docs/16 6.15 の出典）: 首を S 字に縮めて頭を肩に引き寄せ、足は尾の後ろへまっすぐ伸ばし、
    /// 弓なりの大きな翼でゆっくり重く羽ばたく（毎秒 2 回ほど）。ときどき翼を広げたまま短く滑空する。打ち下ろしで体がわずかに浮く。
    /// </summary>
    public sealed class HeronView : AnimalViewBase
    {
        [SerializeField] private Transform _root;
        [Tooltip("体の向き（頭は +X）")]
        [SerializeField] private Transform _pose;
        [Tooltip("翼の付け根（左〈+Z〉・右〈-Z〉）と、手首から先")]
        [SerializeField] private Transform[] _inner = new Transform[0];
        [SerializeField] private Transform[] _outer = new Transform[0];
        [SerializeField] private Transform _head;
        [Tooltip("足から下げた菱形のアクセサリ（アンカー）")]
        [SerializeField] private Transform _charm;

        /// <summary>羽ばたきの回数（毎秒）と、滑空の間隔・長さ（秒）。</summary>
        public const float WingbeatHz = 2f;
        public const float GlideEvery = 7f;
        public const float GlideSeconds = 1.3f;

        /// <summary>今見えているか（テスト用）。</summary>
        public bool Shown { get; private set; }

        /// <summary>アクセサリの位置（テスト用）。</summary>
        public Vector3 CharmPosition => _charm != null ? _charm.position : Vector3.zero;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform root, Transform pose, Transform[] inner, Transform[] outer, Transform head, Transform charm)
        {
            _root = root;
            _pose = pose;
            _inner = inner;
            _outer = outer;
            _head = head;
            _charm = charm;
        }

        protected override int PreviewAge(StageTrap trap)
        {
            return (int)(trap.EventTicks * 0.42f);
        }

        protected override void Render()
        {
            if (_root == null || !Clock(out StageTrap trap, out int tick, out int seed, out float between))
            {
                return;
            }
            Shown = trap.TryGetBird(tick, seed, out int age, out System.Numerics.Vector2 body, out _, out int direction);
            if (_root.gameObject.activeSelf != Shown)
            {
                _root.gameObject.SetActive(Shown);
            }
            if (!Shown)
            {
                return;
            }
            Vector3 position = ToVector3(body);
            if (trap.TryGetBird(tick + 1, seed, out int nextAge, out System.Numerics.Vector2 next, out _, out _) && nextAge == age + 1)
            {
                position = Vector3.Lerp(position, ToVector3(next), between);
            }
            float time = (age + between) / 60f;
            // 羽ばたき（滑空の間は翼を少し下げた弓なりのまま止める）。
            bool gliding = Mathf.Repeat(time, GlideEvery) > GlideEvery - GlideSeconds;
            float phase = time * WingbeatHz * Mathf.PI * 2f;
            float beat = gliding ? 0f : Mathf.Cos(phase);
            float lift = gliding ? 0f : -0.07f * beat;
            _root.position = position + new Vector3(0f, lift, 0f);
            if (_pose != null)
            {
                // 進む向きへ。体はわずかに頭を上げる。
                _pose.localRotation = Quaternion.Euler(0f, direction > 0 ? 0f : 180f, 0f) * Quaternion.Euler(0f, 0f, 4f + 2f * beat);
            }
            for (int i = 0; i < _inner.Length; i++)
            {
                // 左の翼は +Z、右は -Z に伸びる。上げるのは、左は X 軸の負の向き、右は正の向きに回すこと。
                float sign = i == 0 ? -1f : 1f;
                float innerAngle = gliding ? -6f : 32f * beat + 6f;
                if (_inner[i] != null)
                {
                    _inner[i].localRotation = Quaternion.Euler(sign * innerAngle, 0f, 0f);
                }
                if (i < _outer.Length && _outer[i] != null)
                {
                    // 手首から先は少し遅れて動き、打ち上げでたたむ（翼を後ろへ引く）。
                    float lag = gliding ? -10f : 26f * Mathf.Cos(phase - 0.9f);
                    float fold = gliding ? 0f : 18f * Mathf.Max(0f, Mathf.Sin(phase));
                    _outer[i].localRotation = Quaternion.Euler(sign * lag, sign * fold, 0f);
                }
            }
            if (_head != null)
            {
                // 頭は羽ばたきに逆らってほとんど動かない（頭を安定させる）。
                _head.localRotation = Quaternion.Euler(0f, 0f, -2f * beat);
            }
            if (_charm != null)
            {
                // アクセサリはアンカーの位置そのもの（体の揺れでずらさない）。くるくると少し回る。
                _charm.position = position + ToVector3(StageTrap.BirdAnchorOffset);
                _charm.rotation = Quaternion.Euler(0f, 25f * Mathf.Sin(time * 1.3f), 45f);
            }
        }
    }
}
