using System;
using System.Numerics;
using Airerage.Core.Common;
using Airerage.Core.Objects;
using Airerage.Core.Physics;

namespace Airerage.Core.Wire
{
    /// <summary>射出の方向と、エイムアシストの対象。</summary>
    public readonly struct WireAim
    {
        public readonly Vector3 Direction;
        public readonly bool HasTargetPoint;
        public readonly Vector3 TargetPoint;

        public WireAim(Vector3 direction, bool hasTargetPoint, Vector3 targetPoint)
        {
            Direction = direction;
            HasTargetPoint = hasTargetPoint;
            TargetPoint = targetPoint;
        }
    }

    /// <summary>射出したときの結果の予測。</summary>
    public enum WireShotResult : byte
    {
        /// <summary>接続できる。</summary>
        Attach,

        /// <summary>接続できない地形に当たって外れる。</summary>
        HitNonAttachable,

        /// <summary>射程内に何もなく外れる。</summary>
        OutOfRange,
    }

    /// <summary>今の位置から射出したときの予測（照準のインジケーター用）。</summary>
    public readonly struct WireShotPreview
    {
        public readonly WireAim Aim;
        public readonly WireShotResult Result;

        /// <summary>接続点、当たった点、または射程の端。</summary>
        public readonly Vector3 EndPoint;

        public WireShotPreview(WireAim aim, WireShotResult result, Vector3 endPoint)
        {
            Aim = aim;
            Result = result;
            EndPoint = endPoint;
        }
    }

    /// <summary>
    /// ワイヤーの照準（D-08）とエイムアシスト。
    /// </summary>
    public static class WireTargeting
    {
        // 照準線と接続点の間に地形があるかを調べるとき、接続点の手前に残す余裕（m）。
        private const float LineOfSightTolerance = 0.05f;

        /// <summary>
        /// 照準方向。スティックの入力があればその方向、なければ「向いている方向から NeutralAimAngleDeg 上向き」。
        /// </summary>
        public static Vector3 AimDirection(Vector2 stick, int facing, WireTuning tuning)
        {
            if (stick.Length() >= tuning.AimDeadzone)
            {
                return Vector3.Normalize(new Vector3(stick.X, stick.Y, 0f));
            }
            Vector3 neutral = SimMath.DirectionFromAngleDeg(tuning.NeutralAimAngleDeg);
            return new Vector3(neutral.X * (facing < 0 ? -1f : 1f), neutral.Y, 0f);
        }

        /// <summary>
        /// 照準の届く先（reach。射程に対する割合）までの距離（m）。照準器はここに出す（2026-11-12）。
        /// </summary>
        public static float AimDistance(WireTuning tuning, float reach)
        {
            return reach >= 1f ? tuning.MaxLength : MathF.Min(tuning.MaxLength, MathF.Max(0f, reach) * tuning.MaxLength);
        }

        /// <summary>
        /// フックが飛べる距離（m）。照準の届く先に、少し先まで当たりを調べる余裕 ReachMargin を足す（射程を超えない）。空中につながる
        /// 強化の間は余裕を足さない（照準の届く先そのものにつながる）。届く先の指定がなければ射程いっぱい。
        /// </summary>
        public static float ShotReach(WireTuning tuning, float reach)
        {
            if (reach >= 1f)
            {
                return tuning.MaxLength;
            }
            float distance = AimDistance(tuning, reach) + (tuning.AttachInAir ? 0f : tuning.ReachMargin);
            return MathF.Min(tuning.MaxLength, distance);
        }

        /// <summary>
        /// エイムアシストの対象を探す。照準方向から AimAssistAngleDeg 以内か、照準の線がアンカーから AimAssistRadius（大きいアンカーは
        /// その半径 ICollisionQuery.AnchorRadii）以内を通る、
        /// 射程内・遮るものがないアンカーポイントのうち、
        /// 照準方向との角度が最も小さいもの（同じなら近いもの）を選ぶ。照準の届く先（reach）が射程より手前なら、届く先からアンカーの
        /// 判定の半径までのアンカーだけ（カーソルの先の遠いアンカーへは飛ばない。2026-11-12）。
        /// </summary>
        public static bool TryFindAssistTarget(
            Vector3 origin, Vector3 aimDirection, WireTuning tuning, ICollisionQuery collision, out Vector3 target, float reach = 1f)
        {
            float aimDistance = AimDistance(tuning, reach);
            target = default;
            bool found = false;
            float bestAngle = float.MaxValue;
            float bestDistance = float.MaxValue;

            var anchors = collision.AnchorPoints;
            var radii = collision.AnchorRadii;
            for (int i = 0; i < anchors.Count; i++)
            {
                Vector3 toAnchor = anchors[i] - origin;
                toAnchor.Z = 0f;
                float distance = toAnchor.Length();
                float radius = i < radii.Count ? MathF.Max(tuning.AimAssistRadius, radii[i]) : tuning.AimAssistRadius;
                if (distance < SimMath.Epsilon || distance > tuning.MaxLength || (reach < 1f && distance > aimDistance + radius))
                {
                    continue;
                }

                float angle = SimMath.AngleBetweenDeg(aimDirection, toAnchor / distance);
                float along = Vector3.Dot(toAnchor, aimDirection);
                bool nearTheLine = along > 0f && (toAnchor - aimDirection * along).Length() <= radius;
                if (angle > tuning.AimAssistAngleDeg && !nearTheLine)
                {
                    continue;
                }

                bool better = angle < bestAngle - SimMath.Epsilon
                    || (angle <= bestAngle + SimMath.Epsilon && distance < bestDistance);
                if (!better || !HasLineOfSight(origin, anchors[i], collision, AnchorBodyOf(collision, i)))
                {
                    continue;
                }

                found = true;
                bestAngle = angle;
                bestDistance = distance;
                target = anchors[i];
            }
            return found;
        }

        /// <summary>
        /// 射出の方向を決める（射出のときと同じ計算）。照準の入力から方向を求め、エイムアシストの対象があればそこへ向ける。
        /// reach は照準の届く先（射程に対する割合。InputFrame.Reach）。
        /// </summary>
        public static WireAim ResolveAim(Vector3 origin, Vector2 aimInput, int facing, WireTuning tuning, ICollisionQuery collision,
            float reach = 1f)
        {
            Vector3 direction = AimDirection(aimInput, facing, tuning);
            if (!TryFindAssistTarget(origin, direction, tuning, collision, out Vector3 target, reach))
            {
                return new WireAim(direction, false, default);
            }
            Vector3 toTarget = target - origin;
            toTarget.Z = 0f;
            return new WireAim(SimMath.NormalizeOr(toTarget, direction), true, target);
        }

        /// <summary>
        /// 今の位置から射出したときの結果を予測する（表示用）。フックが飛ぶ間のキャラクターの移動は考えない。
        /// フックの判定（WireController）と同じく、照準方向へフックが飛べる距離（ShotReach）まで（対象があれば対象まで）地形を調べる。
        /// 何にも当たらなければ、照準の届く先（reach。マウスカーソル）が終点（2026-11-12）。
        /// </summary>
        public static WireShotPreview PredictShot(Vector3 origin, Vector2 aimInput, int facing, WireTuning tuning, ICollisionQuery collision,
            float reach = 1f)
        {
            WireAim aim = ResolveAim(origin, aimInput, facing, tuning, collision, reach);
            float shot = ShotReach(tuning, reach);
            if (aim.HasTargetPoint)
            {
                Vector3 toTarget = aim.TargetPoint - origin;
                toTarget.Z = 0f;
                shot = toTarget.Length();
            }

            if (shot > 0f && CastHook(collision, origin, aim.Direction, shot, out CastHit hit))
            {
                return new WireShotPreview(aim, hit.Attachable || tuning.AttachAnySurface ? WireShotResult.Attach : WireShotResult.HitNonAttachable,
                    hit.Point);
            }
            if (aim.HasTargetPoint)
            {
                return new WireShotPreview(aim, WireShotResult.Attach, aim.TargetPoint);
            }
            // 空中につながる強化の間は、照準の届く先（指定がなければ最大射程）の点につながる（キャッスルインジエアー）。
            return new WireShotPreview(aim, tuning.AttachInAir ? WireShotResult.Attach : WireShotResult.OutOfRange,
                origin + aim.Direction * AimDistance(tuning, reach));
        }

        /// <summary>
        /// ワイヤーのフックの当たり（置かれた物を含む地形なら WorldCollision.RaycastHook。わたがしの足場とクリーム。地形のフックだけが
        /// 掛かる線 BoxTerrain.HookLine も）。
        /// </summary>
        public static bool CastHook(ICollisionQuery collision, Vector3 origin, Vector3 direction, float maxDistance, out CastHit hit)
        {
            if (collision is WorldCollision world)
            {
                return world.RaycastHook(origin, direction, maxDistance, out hit);
            }
            return collision is BoxTerrain terrain
                ? terrain.RaycastHook(origin, direction, maxDistance, out hit)
                : collision.Raycast(origin, direction, maxDistance, out hit);
        }

        /// <summary>
        /// from から to までの間に地形がないか。to が地形の表面にある場合も、その面自体は遮蔽とみなさない。
        /// ownBody が 0 でなければ、最初に当たったのがその物（to のアンカーが付いている動く足場）なら遮蔽とみなさない。
        /// </summary>
        public static bool HasLineOfSight(Vector3 from, Vector3 to, ICollisionQuery collision, int ownBody = 0)
        {
            Vector3 delta = to - from;
            delta.Z = 0f;
            float distance = delta.Length();
            float checkDistance = distance - LineOfSightTolerance;
            if (checkDistance <= 0f)
            {
                return true;
            }
            return !collision.Raycast(from, delta / distance, checkDistance, out CastHit hit) || (ownBody != 0 && hit.Body == ownBody);
        }

        /// <summary>point が、今もアンカーポイントか（動く足場のアンカーは動くと変わる。置かれた物のアンカーはなくなることがある）。</summary>
        public static bool IsAnchorPoint(ICollisionQuery collision, Vector3 point)
        {
            var anchors = collision.AnchorPoints;
            for (int i = 0; i < anchors.Count; i++)
            {
                if (anchors[i].X == point.X && anchors[i].Y == point.Y)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>動くアンカーを追いかける距離の最小（m。アンカーの判定の半径がこれより小さいときに使う）。</summary>
        public const float TrackRadius = 0.8f;

        /// <summary>
        /// 動く物のアンカー（荷役の網・ドーナツ・アンカー付きの動く足場）を追いかける: 狙った点 target のそばに、動く物のアンカーがあれば
        /// （そのアンカーの判定の半径〈TrackRadius 以上〉の中でいちばん近いもの）、その今の位置 current を返す。フックが飛んでいる間に毎ティック
        /// 呼ぶので、アンカーが動き続けても追える（戻っていく途中の荷役の網にもつながる。2026-11-24 の要望）。
        /// </summary>
        public static bool TryTrackAnchor(ICollisionQuery collision, Vector3 target, out Vector3 current)
        {
            current = target;
            var anchors = collision.AnchorPoints;
            var radii = collision.AnchorRadii;
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < anchors.Count; i++)
            {
                if (AnchorBodyOf(collision, i) == 0)
                {
                    continue;
                }
                float radius = i < radii.Count ? MathF.Max(TrackRadius, radii[i]) : TrackRadius;
                float dx = anchors[i].X - target.X;
                float dy = anchors[i].Y - target.Y;
                float distance = dx * dx + dy * dy;
                if (distance <= radius * radius && distance < best)
                {
                    best = distance;
                    current = anchors[i];
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// point にあるアンカーポイントが付いている物（動く足場なら番号 + 1。ほかと、point がアンカーでなければ 0）。箱のない足場のアンカー
        /// （荷役の網。2026-11-21）に空中でつながるときに、どの足場かを覚えるのに使う。
        /// </summary>
        public static int AnchorBodyAt(ICollisionQuery collision, Vector3 point)
        {
            var anchors = collision.AnchorPoints;
            for (int i = 0; i < anchors.Count; i++)
            {
                if (anchors[i].X == point.X && anchors[i].Y == point.Y)
                {
                    return AnchorBodyOf(collision, i);
                }
            }
            return 0;
        }

        // アンカーポイント index が付いている物（動く足場なら番号 + 1。ほかは 0）。
        private static int AnchorBodyOf(ICollisionQuery collision, int index)
        {
            return collision is WorldCollision world ? world.AnchorBodyOf(index) : 0;
        }
    }
}
