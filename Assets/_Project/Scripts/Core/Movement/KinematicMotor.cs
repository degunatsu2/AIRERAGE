using System;
using System.Numerics;
using Airerage.Core.Common;
using Airerage.Core.Physics;

namespace Airerage.Core.Movement
{
    /// <summary>
    /// Rigidbody を使わない移動と衝突解決。箱を移動方向にスイープし、当たった面に沿って滑らせる。
    /// スイープ（連続判定）なので、高速でも細い壁をすり抜けない。
    /// </summary>
    public sealed class KinematicMotor
    {
        // 地形との間に残す隙間。接触したままのスイープが毎回 0 距離で当たるのを防ぐ（技術的な定数で、ゲームの調整値ではない）。
        private const float SkinWidth = 0.01f;

        // 接地判定のために下方向へ調べる距離。
        private const float GroundProbeDistance = 0.05f;

        // 1回の移動で滑らせる最大の回数（角に当たったときなど）。
        private const int MaxSlideIterations = 4;

        // この値以上上を向いた面を「地面」とみなす。
        private const float GroundNormalMinY = 0.7f;

        /// <summary>
        /// 階段の段（CastHit.Step）を乗り越えられる高さ（m）。段の横の面に当たったとき、段の上の面が足元からこの高さ以内なら、
        /// 段の上へ持ち上げて進み続ける。下りでは、立っていた人を段の上の面へこの高さまで下ろす（SnapDownStairs）。からくり屋敷の
        /// 太鼓橋（2026-12-08 の要望。2026-12-02 に秋の森のために作り、使わなくなって外したものを戻した）は、段の高さをこれより低く作る。
        /// 段でない地形には効かない（ほかのステージの動きは変わらない）。
        /// </summary>
        public const float StepUpHeight = 0.45f;

        private readonly ICollisionQuery _collision;

        public KinematicMotor(ICollisionQuery collision)
        {
            _collision = collision;
        }

        /// <summary>
        /// 地形に重なっていたら押し出す。押し出した場合 true。
        /// </summary>
        public bool Depenetrate(ref Vector3 position, Vector3 halfExtents)
        {
            if (!_collision.ComputePenetration(position, halfExtents, out Vector3 correction))
            {
                return false;
            }
            position += correction;
            return true;
        }

        /// <summary>
        /// position を delta だけ動かす。地形に当たったら面に沿って滑らせ、velocity から面に向かう成分を取り除く。
        /// </summary>
        public void Move(ref Vector3 position, ref Vector3 velocity, Vector3 halfExtents, Vector3 delta)
        {
            Vector3 remaining = delta;
            for (int i = 0; i < MaxSlideIterations; i++)
            {
                float remainingLength = remaining.Length();
                if (remainingLength < SimMath.Epsilon)
                {
                    break;
                }

                if (!_collision.SweepBox(position, halfExtents, remaining, out CastHit hit))
                {
                    position += remaining;
                    break;
                }

                Vector3 direction = remaining / remainingLength;
                float travel = hit.Distance - SkinWidth;
                if (travel > 0f)
                {
                    position += direction * travel;
                    remaining -= direction * travel;
                }

                if (TryStepUp(ref position, halfExtents, hit))
                {
                    // 段の上へ持ち上げた。横の動きはそのまま続ける。
                    continue;
                }

                remaining = RemoveIntoSurface(remaining, hit.Normal);
                velocity = RemoveIntoSurface(velocity, hit.Normal);
            }
        }

        // 段（CastHit.Step）の横の面に当たったら、段の上の面が足元から StepUpHeight 以内で、持ち上げた所が地形に重ならなければ、
        // 段の上（隙間 SkinWidth）へ持ち上げる。
        private bool TryStepUp(ref Vector3 position, Vector3 halfExtents, CastHit hit)
        {
            if (!hit.Step || hit.Normal.X * hit.Normal.X < GroundNormalMinY * GroundNormalMinY)
            {
                return false;
            }
            float climb = hit.StepTop - (position.Y - halfExtents.Y);
            if (!(climb > 0f) || climb > StepUpHeight)
            {
                return false;
            }
            var lifted = new Vector3(position.X, position.Y + climb + SkinWidth, position.Z);
            if (_collision.ComputePenetration(lifted, halfExtents, out _))
            {
                return false;
            }
            position = lifted;
            return true;
        }

        /// <summary>
        /// 階段を下りるとき: 足元に地面がなく、すぐ下（StepUpHeight 以内）に段（CastHit.Step）の上の面があれば、そこへ下ろす。
        /// 下ろしたら true（落ちる速さは 0 に）。立っていて（wasGrounded）、上へ動いていない人だけに使う（CharacterSimulator）。
        /// </summary>
        public bool SnapDownStairs(ref Vector3 position, ref Vector3 velocity, Vector3 halfExtents)
        {
            if (ProbeGround(position, halfExtents))
            {
                return false;
            }
            var down = new Vector3(0f, -(StepUpHeight + SkinWidth), 0f);
            if (!_collision.SweepBox(position, halfExtents, down, out CastHit hit) || !hit.Step || hit.Normal.Y < GroundNormalMinY)
            {
                return false;
            }
            position.Y -= MathF.Max(0f, hit.Distance - SkinWidth);
            if (velocity.Y < 0f)
            {
                velocity.Y = 0f;
            }
            return true;
        }

        /// <summary>
        /// 足元に地面があるか。
        /// </summary>
        public bool ProbeGround(Vector3 position, Vector3 halfExtents)
        {
            var down = new Vector3(0f, -(GroundProbeDistance + SkinWidth), 0f);
            return _collision.SweepBox(position, halfExtents, down, out CastHit hit) && hit.Normal.Y >= GroundNormalMinY;
        }

        /// <summary>
        /// 横の side の側（-1 = 左、+1 = 右）のすぐ近くに壁があるか（壁ジャンプ。縦に近い面だけ）。
        /// </summary>
        public bool ProbeWall(Vector3 position, Vector3 halfExtents, int side)
        {
            var sideways = new Vector3(side * (GroundProbeDistance + SkinWidth), 0f, 0f);
            return _collision.SweepBox(position, halfExtents, sideways, out CastHit hit) && hit.Normal.X * side <= -GroundNormalMinY;
        }

        private static Vector3 RemoveIntoSurface(Vector3 vector, Vector3 normal)
        {
            float into = Vector3.Dot(vector, normal);
            return into < 0f ? vector - normal * into : vector;
        }
    }
}
