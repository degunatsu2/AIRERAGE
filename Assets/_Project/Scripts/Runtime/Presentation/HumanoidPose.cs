using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 人型のキャラクターの姿勢 1 つ（骨の回転・腰の位置・体の向き）。骨の並びは HumanoidMotion.Bones。
    /// 回転は、親の骨から見た「元の姿勢からの差」をモデルの軸（右 +X・上 +Y・前 +Z）で持つ。
    /// </summary>
    public sealed class HumanoidPose
    {
        public HumanoidPose(int bones)
        {
            Rotations = new Quaternion[bones];
            Reset();
        }

        public Quaternion[] Rotations { get; }

        /// <summary>腰の、元の姿勢からの移動（m。身長 1.60 m の寸法）。</summary>
        public Vector3 Hips;

        /// <summary>体をカメラの方へ回す角度（度。0 なら真横を向く。右向き・左向きのどちらでも同じ値）。</summary>
        public float Turn;

        /// <summary>画面の中で体を回す角度（度。反時計回りが正。体の真ん中が軸）。</summary>
        public float Roll;

        public void Reset()
        {
            for (int i = 0; i < Rotations.Length; i++)
            {
                Rotations[i] = Quaternion.identity;
            }
            Hips = Vector3.zero;
            Turn = 0f;
            Roll = 0f;
        }

        public void CopyFrom(HumanoidPose other)
        {
            other.Rotations.CopyTo(Rotations, 0);
            Hips = other.Hips;
            Turn = other.Turn;
            Roll = other.Roll;
        }

        /// <summary>other へ、割合 t だけ近づける。</summary>
        public void BlendTo(HumanoidPose other, float t)
        {
            if (t <= 0f)
            {
                return;
            }
            for (int i = 0; i < Rotations.Length; i++)
            {
                Rotations[i] = Blend(Rotations[i], other.Rotations[i], t);
            }
            Hips = Vector3.LerpUnclamped(Hips, other.Hips, t);
            Turn = Mathf.LerpUnclamped(Turn, other.Turn, t);
            Roll = Mathf.LerpUnclamped(Roll, other.Roll, t);
        }

        /// <summary>左右を入れ替える（右向きの姿勢を、左向きの姿勢にする）。opposite は反対側の骨の番号（HumanoidMotion.Opposite）。</summary>
        public void Mirror(int[] opposite)
        {
            for (int i = 0; i < Rotations.Length; i++)
            {
                int j = opposite[i];
                if (j < i)
                {
                    continue;
                }
                Quaternion a = Flip(Rotations[i]);
                Rotations[i] = Flip(Rotations[j]);
                Rotations[j] = a;
            }
            Hips.x = -Hips.x;
            Roll = -Roll;
        }

        /// <summary>左右を反転した回転（体の真ん中の面に映した動き）。</summary>
        public static Quaternion Flip(Quaternion q)
        {
            return new Quaternion(q.x, -q.y, -q.z, q.w);
        }

        /// <summary>近い方を通って混ぜる（向きの差が小さいときの速い補間）。</summary>
        public static Quaternion Blend(Quaternion a, Quaternion b, float t)
        {
            float s = 1f - t;
            float u = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f ? -t : t;
            return Normalize(new Quaternion(a.x * s + b.x * u, a.y * s + b.y * u, a.z * s + b.z * u, a.w * s + b.w * u));
        }

        private static Quaternion Normalize(Quaternion q)
        {
            float length = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (length < 1e-6f)
            {
                return Quaternion.identity;
            }
            float k = 1f / length;
            return new Quaternion(q.x * k, q.y * k, q.z * k, q.w * k);
        }
    }
}
