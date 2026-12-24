using System;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 補助の骨を、別の骨に合わせて回す（docs/26 5.2）。動き（Animator）が骨を動かした後に、元の向きからの差で決める。
    /// STORM RUNNER では、上着のすそ（ももを前へ上げると押し上げられる）と、二の腕の振り（ねじれを肩の布へ伝えない）に使う。
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class HelperBoneFollow : MonoBehaviour
    {
        /// <summary>
        /// 曲がり具合を写す組。Source が From 度まで曲がると、Target が To 度まで回る（X は始まり、Y は終わり）。
        /// どちらの骨も、自分の X 軸のまわりの回転だけを見る。
        /// </summary>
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

        /// <summary>
        /// 振りだけを写す組。Target は Source と同じ方を向くが、Source が自分の軸でねじれても回らない。
        /// 2 本は同じ親の子。Axis は、元の姿勢で Source が向いている方（親の軸で）。
        /// </summary>
        [Serializable]
        public struct Swing
        {
            public Transform Source;
            public Transform Target;
            public Quaternion SourceRest;
            public Quaternion TargetRest;
            public Vector3 Axis;
        }

        [SerializeField] private Pair[] _pairs = Array.Empty<Pair>();
        [SerializeField] private Swing[] _swings = Array.Empty<Swing>();

        /// <summary>骨の組を決める（エディタのビルダーが、元の姿勢のときに呼ぶ）。</summary>
        public void Configure(Pair[] pairs, Swing[] swings)
        {
            _pairs = pairs;
            _swings = swings;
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
            foreach (Swing swing in _swings)
            {
                Vector3 now = swing.Source.localRotation * (Quaternion.Inverse(swing.SourceRest) * swing.Axis);
                swing.Target.localRotation = Quaternion.FromToRotation(swing.Axis, now) * swing.TargetRest;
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
