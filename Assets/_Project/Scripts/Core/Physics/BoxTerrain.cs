using System;
using System.Collections.Generic;
using System.Numerics;

namespace Airerage.Core.Physics
{
    /// <summary>
    /// 軸平行な矩形（XY 平面上。Z 方向には無限に続く）とアンカーポイントの集まりでできた地形。
    /// スイープは Minkowski 和を使った厳密な計算で、結果が決定的になる。
    /// Unity のシーンでは、軸平行な BoxCollider から作る（Airerage.Runtime の SceneTerrainBuilder）。
    /// Unity の物理エンジン（PhysX）のクエリは、形状を約2mm膨らませて扱うため使わない（docs/03_architecture.md 4.2）。
    /// </summary>
    public sealed class BoxTerrain : ICollisionQuery
    {
        public readonly struct Box
        {
            public readonly Vector2 Min;
            public readonly Vector2 Max;
            public readonly bool Attachable;

            /// <summary>当たったときの CastHit.Body（動かない地形は 0。動く足場は番号 + 1）。</summary>
            public readonly int Tag;

            /// <summary>階段の 1 段か（歩いて当たると乗り越える。CastHit.Step。2026-12-02）。</summary>
            public readonly bool Step;

            public Box(Vector2 min, Vector2 max, bool attachable, int tag = 0, bool step = false)
            {
                Min = min;
                Max = max;
                Attachable = attachable;
                Tag = tag;
                Step = step;
            }
        }

        /// <summary>
        /// フックだけが掛かる線（A から B。どちらの側からも掛かり、ワイヤーは必ずつながる）。人・ロープ・攻撃・物は通り抜ける（地形の
        /// 当たりには入らない）。遊ぶ面の奥にある物の輪郭に使う（からくり屋敷の屋根。2026-12-08 の要望）。
        /// </summary>
        public readonly struct HookLine
        {
            public readonly Vector2 A;
            public readonly Vector2 B;

            public HookLine(Vector2 a, Vector2 b)
            {
                A = a;
                B = b;
            }
        }

        /// <summary>ロープが巻き付く角を、角から外側へずらす距離（m）。角を通る線が箱の面に触れて遮られたと判定しないように。</summary>
        public const float RopeCornerOffset = 0.01f;

        // フックの線に当たったとみなす、出発点からの最小の距離（m。線の上から撃った線そのものには掛からない）。
        private const float HookLineMinDistance = 1e-3f;

        private readonly List<Box> _boxes = new List<Box>();
        private readonly List<Vector3> _anchors = new List<Vector3>();
        private readonly List<float> _anchorRadii = new List<float>();
        private readonly List<RopeCorner> _ropeCorners = new List<RopeCorner>();
        private readonly List<HookLine> _hookLines = new List<HookLine>();
        private bool _ropeCornersDirty = true;

        public IReadOnlyList<Box> Boxes => _boxes;
        public IReadOnlyList<Vector3> AnchorPoints => _anchors;
        public IReadOnlyList<float> AnchorRadii => _anchorRadii;
        public IReadOnlyList<HookLine> HookLines => _hookLines;

        public IReadOnlyList<RopeCorner> RopeCorners
        {
            get
            {
                if (_ropeCornersDirty)
                {
                    BuildRopeCorners();
                }
                return _ropeCorners;
            }
        }

        /// <summary>
        /// 矩形を追加する。最小値が最大値より小さくない（NaN を含む）場合は ArgumentException。tag は当たったときの CastHit.Body。
        /// step は階段の 1 段（歩いて当たると乗り越える。CastHit.Step）。
        /// </summary>
        public BoxTerrain AddBox(float minX, float minY, float maxX, float maxY, bool attachable = false, int tag = 0, bool step = false)
        {
            if (!(minX < maxX) || !(minY < maxY))
            {
                throw new ArgumentException(
                    $"矩形の最小値は最大値より小さくしてください（min=({minX}, {minY}) max=({maxX}, {maxY})）");
            }
            _boxes.Add(new Box(new Vector2(minX, minY), new Vector2(maxX, maxY), attachable, tag, step));
            _ropeCornersDirty = true;
            return this;
        }

        /// <summary>矩形とアンカーポイントをすべて取り除く（動く足場の当たりを、ティックごとに作り直す。WorldCollision）。</summary>
        public void Clear()
        {
            _boxes.Clear();
            _anchors.Clear();
            _anchorRadii.Clear();
            _hookLines.Clear();
            _ropeCornersDirty = true;
        }

        /// <summary>フックだけが掛かる線を追加する（HookLine）。端が有限でない、または長さが 0 なら ArgumentException。</summary>
        public BoxTerrain AddHookLine(float ax, float ay, float bx, float by)
        {
            if (!IsFinite(ax) || !IsFinite(ay) || !IsFinite(bx) || !IsFinite(by) || (ax == bx && ay == by))
            {
                throw new ArgumentException($"フックの線の端は有限で、長さのある線にします（({ax}, {ay})〜({bx}, {by})）");
            }
            _hookLines.Add(new HookLine(new Vector2(ax, ay), new Vector2(bx, by)));
            return this;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>
        /// ワイヤーのフックの当たり: 地形（Raycast）と、フックだけが掛かる線（HookLine）の近い方。線に当たったら必ずつながる（Body は 0）。
        /// </summary>
        public bool RaycastHook(Vector3 origin, Vector3 direction, float maxDistance, out CastHit hit)
        {
            bool found = Raycast(origin, direction, maxDistance, out hit);
            if (RaycastHookLines(origin, direction, found ? hit.Distance : maxDistance, out CastHit line))
            {
                hit = line;
                found = true;
            }
            return found;
        }

        /// <summary>
        /// origin から direction（XY の単位ベクトル）へ maxDistance までで、最初に当たるフックの線（どちらの側からも当たる。線の端も含む）。
        /// 面の向きは、線に垂直で origin の側。
        /// </summary>
        public bool RaycastHookLines(Vector3 origin, Vector3 direction, float maxDistance, out CastHit hit)
        {
            hit = default;
            bool found = false;
            float best = maxDistance;
            var o = new Vector2(origin.X, origin.Y);
            var d = new Vector2(direction.X, direction.Y);
            for (int i = 0; i < _hookLines.Count; i++)
            {
                HookLine line = _hookLines[i];
                Vector2 e = line.B - line.A;
                float denom = Cross(d, e);
                if (MathF.Abs(denom) < 1e-9f)
                {
                    // 線と平行（重なっていても掛からない）。
                    continue;
                }
                Vector2 toA = line.A - o;
                float t = Cross(toA, e) / denom;
                float s = Cross(toA, d) / denom;
                if (t < HookLineMinDistance || t > best || s < 0f || s > 1f)
                {
                    continue;
                }
                var normal = Vector2.Normalize(new Vector2(-e.Y, e.X));
                if (Vector2.Dot(normal, d) > 0f)
                {
                    normal = -normal;
                }
                best = t;
                found = true;
                hit.Distance = t;
                hit.Point = new Vector3(o.X + d.X * t, o.Y + d.Y * t, origin.Z);
                hit.Normal = new Vector3(normal.X, normal.Y, 0f);
                hit.Attachable = true;
                hit.Body = 0;
                hit.Step = false;
                hit.StepTop = 0f;
            }
            return found;
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.X * b.Y - a.Y * b.X;
        }

        /// <summary>アンカーポイントを追加する（radius はエイムアシストの半径。0 なら WireTuning.AimAssistRadius）。</summary>
        public BoxTerrain AddAnchor(float x, float y, float radius = 0f)
        {
            if (radius < 0f || float.IsNaN(radius) || float.IsInfinity(radius))
            {
                throw new ArgumentException($"アンカーポイントの半径は 0 以上の有限な値にします（{radius}）");
            }
            _anchors.Add(new Vector3(x, y, 0f));
            _anchorRadii.Add(radius);
            return this;
        }

        /// <summary>箱が地形に重なっているか（tolerance より深い重なりのみ）。</summary>
        public bool IsOverlapping(Vector3 center, Vector3 halfExtents, float tolerance = 1e-4f)
        {
            foreach (Box box in _boxes)
            {
                if (OverlapDepth(box, center, halfExtents, out _, out _) > tolerance)
                {
                    return true;
                }
            }
            return false;
        }

        public bool SweepBox(Vector3 center, Vector3 halfExtents, Vector3 delta, out CastHit hit)
        {
            hit = default;
            bool found = false;
            float bestT = float.MaxValue;
            var origin = new Vector2(center.X, center.Y);
            var direction = new Vector2(delta.X, delta.Y);
            var half = new Vector2(halfExtents.X, halfExtents.Y);

            foreach (Box box in _boxes)
            {
                if (!SegmentVsBox(origin, direction, box.Min - half, box.Max + half, out float t, out Vector2 normal))
                {
                    continue;
                }
                if (t < bestT)
                {
                    bestT = t;
                    found = true;
                    hit = new CastHit
                    {
                        Distance = t * direction.Length(),
                        Point = new Vector3(origin + direction * t, 0f),
                        Normal = new Vector3(normal, 0f),
                        Attachable = box.Attachable,
                        Body = box.Tag,
                        Step = box.Step,
                        StepTop = box.Max.Y,
                    };
                }
            }
            return found;
        }

        public bool ComputePenetration(Vector3 center, Vector3 halfExtents, out Vector3 correction)
        {
            correction = Vector3.Zero;
            Vector3 current = center;
            bool any = false;
            foreach (Box box in _boxes)
            {
                if (OverlapDepth(box, current, halfExtents, out Vector2 axis, out float depth) <= 0f)
                {
                    continue;
                }
                Vector3 push = new Vector3(axis * depth, 0f);
                current += push;
                correction += push;
                any = true;
            }
            return any;
        }

        public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out CastHit hit)
        {
            return SweepBox(origin, Vector3.Zero, direction * maxDistance, out hit);
        }

        // 各矩形の4つの角を外側へ少しずらし、ほかの矩形に埋まっていないものだけを残す（並びは矩形を追加した順で決まる）。
        private void BuildRopeCorners()
        {
            _ropeCorners.Clear();
            foreach (Box box in _boxes)
            {
                for (int i = 0; i < 4; i++)
                {
                    float sx = (i & 1) == 0 ? -1f : 1f;
                    float sy = (i & 2) == 0 ? -1f : 1f;
                    float vx = sx < 0f ? box.Min.X : box.Max.X;
                    float vy = sy < 0f ? box.Min.Y : box.Max.Y;
                    float x = vx + sx * RopeCornerOffset;
                    float y = vy + sy * RopeCornerOffset;
                    if (!ContainsPoint(x, y))
                    {
                        _ropeCorners.Add(new RopeCorner(new Vector3(vx, vy, 0f), new Vector3(x, y, 0f)));
                    }
                }
            }
            _ropeCornersDirty = false;
        }

        private bool ContainsPoint(float x, float y)
        {
            foreach (Box box in _boxes)
            {
                if (x > box.Min.X && x < box.Max.X && y > box.Min.Y && y < box.Max.Y)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 線分 origin + direction * t（0 ≦ t ≦ 1）と矩形の最初の交差。開始時に内部にある場合は対象外。
        /// </summary>
        private static bool SegmentVsBox(Vector2 origin, Vector2 direction, Vector2 min, Vector2 max, out float t, out Vector2 normal)
        {
            t = 0f;
            normal = Vector2.Zero;
            float tEnter = float.NegativeInfinity;
            float tExit = float.PositiveInfinity;
            Vector2 enterNormal = Vector2.Zero;

            for (int axis = 0; axis < 2; axis++)
            {
                float o = axis == 0 ? origin.X : origin.Y;
                float d = axis == 0 ? direction.X : direction.Y;
                float lo = axis == 0 ? min.X : min.Y;
                float hi = axis == 0 ? max.X : max.Y;

                if (MathF.Abs(d) < 1e-9f)
                {
                    if (o <= lo || o >= hi)
                    {
                        return false;
                    }
                    continue;
                }

                float t1 = (lo - o) / d;
                float t2 = (hi - o) / d;
                float near = MathF.Min(t1, t2);
                float far = MathF.Max(t1, t2);
                if (near > tEnter)
                {
                    tEnter = near;
                    enterNormal = axis == 0 ? new Vector2(-MathF.Sign(d), 0f) : new Vector2(0f, -MathF.Sign(d));
                }
                if (far < tExit)
                {
                    tExit = far;
                }
            }

            if (tEnter > tExit || tExit <= 0f || tEnter > 1f || tEnter < 0f)
            {
                return false;
            }
            t = tEnter;
            normal = enterNormal;
            return true;
        }

        /// <summary>重なりの深さ（最も浅く抜けられる軸）。重なっていなければ 0 以下。</summary>
        private static float OverlapDepth(Box box, Vector3 center, Vector3 halfExtents, out Vector2 pushAxis, out float depth)
        {
            float overlapLeft = center.X + halfExtents.X - box.Min.X;
            float overlapRight = box.Max.X - (center.X - halfExtents.X);
            float overlapBottom = center.Y + halfExtents.Y - box.Min.Y;
            float overlapTop = box.Max.Y - (center.Y - halfExtents.Y);

            float minX = MathF.Min(overlapLeft, overlapRight);
            float minY = MathF.Min(overlapBottom, overlapTop);
            if (minX <= 0f || minY <= 0f)
            {
                pushAxis = Vector2.Zero;
                depth = 0f;
                return 0f;
            }

            if (minX < minY)
            {
                pushAxis = overlapLeft < overlapRight ? new Vector2(-1f, 0f) : new Vector2(1f, 0f);
                depth = minX;
            }
            else
            {
                pushAxis = overlapBottom < overlapTop ? new Vector2(0f, -1f) : new Vector2(0f, 1f);
                depth = minY;
            }
            return depth;
        }
    }
}
