using System;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 補助の骨を、別の骨の曲がり具合に合わせて回す（docs/26 5.2）。STORM RUNNER の上着のすそは、ももを前へ上げると押し上げられる。
    /// 動き（Animator）が骨を動かした後に、元の向きからの差で決める。どちらの骨も、自分の X 軸のまわりの回転だけを見る。
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class HelperBoneFollow : MonoBehaviour
    {
        /// <summary>1 組の補助の骨。Source が From 度まで曲がると、Target が To 度まで回る（X は始まり、Y は終わり）。</summary>
        [Serializable]
        public struct Pair
        {
            public Transform Source;
            public Transform Target;
            public Quaternion SourceRest;
            public Quaternion TargetRest;
            public Vector2 From;
            public float To;
        }

        [SerializeField] private Pair[] _pairs = Array.Empty<Pair>();

        /// <summary>骨の組を決める（エディタのビルダーが、元の姿勢のときに呼ぶ）。</summary>
        public void Configure(Pair[] pairs)
        {
            _pairs = pairs;
        }

        /// <summary>今の骨の向きに合わせて、補助の骨を回す。</summary>
        public void Apply()
        {
            foreach (Pair pair in _pairs)
            {
                float bent = BendAroundX(Quaternion.Inverse(pair.SourceRest) * pair.Source.localRotation);
                float amount = Mathf.InverseLerp(pair.From.x, pair.From.y, bent);
                pair.Target.localRotation = pair.TargetRest * Quaternion.Euler(amount * pair.To, 0f, 0f);
            }
        }

        private void LateUpdate()
        {
            Apply();
        }

        // 回転のうち、X 軸のまわりの分（度。−180〜180）。
        private static float BendAroundX(Quaternion rotation)
        {
            return Mathf.DeltaAngle(0f, 2f * Mathf.Rad2Deg * Mathf.Atan2(rotation.x, rotation.w));
        }
    }
}
