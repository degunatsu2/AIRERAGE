using System;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 髪の揺れ（docs/27 12 章）。VRM の揺れ骨と同じ計算（元の向きへ戻る力・重さ・抵抗・丸い当たり）を、1/60 秒ごとに進める。
    /// 位置はキャラクターの真ん中から測るので、走っても瞬間移動しても髪は乱れない。その代わり、進む速さに応じた向かい風を当てて、
    /// 走ると後ろへ流れ、落ちると上へなびくようにする。画面の描く速さが 1/60 秒より細かいときは、前後の結果の間を見せる。
    /// </summary>
    [Serializable]
    public sealed class HairSway
    {
        /// <summary>髪の束 1 本（根もとから先への骨の並び）。</summary>
        [Serializable]
        public sealed class Strand
        {
            public Transform[] Bones;

            [Tooltip("元の姿勢の、親から見た回転")]
            public Quaternion[] Rest;

            [Tooltip("元の姿勢で骨の先がある向き（骨の軸で、長さ 1）")]
            public Vector3[] Axis;

            [Tooltip("骨の長さ（m。試合での大きさ）")]
            public float[] Length;

            [Tooltip("元の向きへ戻る力（VRM の stiffness）")]
            public float Stiffness = 1f;

            [Tooltip("重さ（VRM の gravityPower）")]
            public float Gravity = 0.1f;

            [Tooltip("抵抗（VRM の dragForce。1 で勢いが残らない）")]
            public float Drag = 0.5f;

            [Tooltip("束の太さ（m。体の当たりから離す）")]
            public float Radius = 0.02f;

            [Tooltip("風の受けやすさ")]
            public float Wind = 1f;

            [Tooltip("はためき（吹き流し。向かい風が強いほど、根もとから先へ波が走る）")]
            public float Flutter;

            [Tooltip("後ろ髪か（頭と首の前へ回り込まない）")]
            public bool Behind;
        }

        /// <summary>髪が入り込まない丸い当たり（2 点の間を太らせた形）。</summary>
        [Serializable]
        public struct Body
        {
            public Transform Bone;

            [Tooltip("両端（骨の軸で）")]
            public Vector3 From;
            public Vector3 To;

            [Tooltip("太さ（m。試合での大きさ）")]
            public float Radius;
        }

        /// <summary>
        /// 後ろ髪が越えない面。丸い当たりだけだと、首を反らしたときに元の向きが首の中を通り、髪が首の反対側（顔の前）へ押し出される。
        /// </summary>
        [Serializable]
        public struct Wall
        {
            public Transform Bone;

            [Tooltip("面の上の点と、前の向き（どちらも骨の軸で）")]
            public Vector3 Point;
            public Vector3 Front;
        }

        // 1 コマ（1/60 秒）に、力 1 で動く長さ（m）。VRM の式と同じ。
        private const float Unit = 1f / 60f;

        // 向かい風: 速さが上がるほど強く、だんだん頭打ちになる（9.5 m/s で元へ戻る力と同じくらい = 45 度ほど後ろへ流れる）。
        private const float WindMax = 3.6f;
        private const float WindSpeed = 28f;

        // 骨が元の形から曲がる角度の上限（度。根もとの骨と、その先の骨）。速く振っても、髪の先が輪を描いて丸まらない。
        private const float RootBend = 60f;
        private const float LinkBend = 34f;

        // 吹き流しを走る波: 1 秒の回数（止まっているときと、速さ 1 m/s ごとの上乗せ）と、骨 1 本ごとの遅れ（波 1 つを 1 として）。
        private const float WaveRate = 1.6f;
        private const float WaveRateBySpeed = 0.16f;
        private const float WaveLag = 0.24f;

        [SerializeField] private Strand[] _strands = Array.Empty<Strand>();
        [SerializeField] private Body[] _bodies = Array.Empty<Body>();
        [SerializeField] private Wall[] _walls = Array.Empty<Wall>();

        [NonSerialized] private Vector3[][] _now;
        [NonSerialized] private Vector3[][] _before;
        [NonSerialized] private float _left;
        [NonSerialized] private float _time;
        [NonSerialized] private float _wave;

        // 当たりの今の位置（center から。1 コマの間は動かないので、骨ごとに求め直さない）。
        [NonSerialized] private Vector3[] _bodyFrom;
        [NonSerialized] private Vector3[] _bodyAxis;

        public Strand[] Strands => _strands;
        public Body[] Bodies => _bodies;

        public void Configure(Strand[] strands, Body[] bodies, Wall[] walls)
        {
            _strands = strands;
            _bodies = bodies;
            _walls = walls;
            _now = null;
        }

        /// <summary>
        /// 髪を進めて、骨を回す（体の骨を動かした後に呼ぶ）。center はキャラクターの真ん中、velocity は進む速さ（m/s）、frames は進んだコマ、
        /// snap なら揺れをやめて元の形に置き直す。
        /// </summary>
        public void Apply(Vector3 center, Vector3 velocity, float frames, bool snap)
        {
            if (_strands.Length == 0)
            {
                return;
            }
            if (snap || _now == null)
            {
                Settle(center);
                return;
            }
            _left += frames;
            _time += frames * Unit;
            float speed = velocity.magnitude;
            if (_left >= 1f)
            {
                PlaceBodies(center);
            }
            while (_left >= 1f)
            {
                _left -= 1f;
                _wave = Mathf.Repeat(_wave + Unit * (WaveRate + WaveRateBySpeed * speed), 1f);
                Vector3 wind = speed > 0.01f ? velocity / -speed * (WindMax * (1f - Mathf.Exp(-speed / WindSpeed))) : Vector3.zero;
                // 風のむら: 速いほど細かくはためく。立っているときは、ときどきそよぐ。
                float flutter = Mathf.PerlinNoise(_time * 5.3f, 0.37f) - 0.5f;
                wind += new Vector3(-wind.y, wind.x, 0f) * (flutter * 0.7f)
                    + new Vector3(0f, 0f, (Mathf.PerlinNoise(_time * 6.1f, 7.7f) - 0.5f) * 0.45f * wind.magnitude)
                    + new Vector3(Mathf.PerlinNoise(_time * 0.7f, 3.1f) - 0.5f, 0f, Mathf.PerlinNoise(_time * 0.6f, 5.9f) - 0.5f) * 0.35f;
                for (int i = 0; i < _strands.Length; i++)
                {
                    StepStrand(_strands[i], _now[i], _before[i], center, wind);
                }
            }
            for (int i = 0; i < _strands.Length; i++)
            {
                Show(_strands[i], _now[i], _before[i], center);
            }
        }

        // 今の体の姿勢に、元の形の髪を置く。
        private void Settle(Vector3 center)
        {
            _left = 0f;
            if (_now == null || _now.Length != _strands.Length)
            {
                _now = new Vector3[_strands.Length][];
                _before = new Vector3[_strands.Length][];
            }
            if (_bodyFrom == null || _bodyFrom.Length != _bodies.Length)
            {
                _bodyFrom = new Vector3[_bodies.Length];
                _bodyAxis = new Vector3[_bodies.Length];
            }
            for (int i = 0; i < _strands.Length; i++)
            {
                Strand strand = _strands[i];
                _now[i] = _now[i] ?? new Vector3[strand.Bones.Length];
                _before[i] = _before[i] ?? new Vector3[strand.Bones.Length];
                for (int k = 0; k < strand.Bones.Length; k++)
                {
                    Transform bone = strand.Bones[k];
                    bone.localRotation = strand.Rest[k];
                    _now[i][k] = _before[i][k] = bone.position - center + bone.rotation * strand.Axis[k] * strand.Length[k];
                }
            }
        }

        private void PlaceBodies(Vector3 center)
        {
            for (int i = 0; i < _bodies.Length; i++)
            {
                Body body = _bodies[i];
                _bodyFrom[i] = body.Bone.TransformPoint(body.From) - center;
                _bodyAxis[i] = body.Bone.TransformPoint(body.To) - center - _bodyFrom[i];
            }
        }

        private void StepStrand(Strand strand, Vector3[] now, Vector3[] before, Vector3 center, Vector3 wind)
        {
            Vector3 blown = wind * strand.Wind;
            for (int k = 0; k < strand.Bones.Length; k++)
            {
                if (strand.Flutter > 0f)
                {
                    // 布を波が走る: 先の骨ほど遅れて、風に直角の向き（画面の上下と奥行き）へ振れる。
                    float turn = (_wave - k * WaveLag) * 2f * Mathf.PI;
                    blown = wind * strand.Wind + (new Vector3(-wind.y, wind.x, 0f) * Mathf.Sin(turn) + new Vector3(0f, 0f, 0.6f * wind.magnitude) * Mathf.Cos(turn)) * strand.Flutter;
                }
                Transform bone = strand.Bones[k];
                Quaternion rest = bone.parent.rotation * strand.Rest[k];
                Vector3 head = bone.position - center;
                Vector3 along = rest * strand.Axis[k];
                // 先の骨ほど軽くしなう。
                float stiffness = strand.Stiffness * (1f - 0.1f * Mathf.Min(k, 3));
                Vector3 next = now[k] + (now[k] - before[k]) * (1f - strand.Drag)
                    + (along * stiffness + Vector3.down * strand.Gravity + blown) * Unit;
                next = head + (next - head).normalized * strand.Length[k];
                if (strand.Behind)
                {
                    next = KeepBehind(next, center);
                }
                next = PushOut(next, strand.Radius);
                next = head + Vector3.RotateTowards(along, next - head, (k == 0 ? RootBend : LinkBend) * Mathf.Deg2Rad, 0f) * strand.Length[k];
                before[k] = now[k];
                now[k] = next;
                bone.rotation = Quaternion.FromToRotation(along, next - head) * rest;
            }
        }

        // 前の結果と今の結果の間（_left の割合）を見せる。長さは骨が保つので、向きだけを決める。
        private void Show(Strand strand, Vector3[] now, Vector3[] before, Vector3 center)
        {
            for (int k = 0; k < strand.Bones.Length; k++)
            {
                Transform bone = strand.Bones[k];
                Quaternion rest = bone.parent.rotation * strand.Rest[k];
                Vector3 to = Vector3.LerpUnclamped(before[k], now[k], _left) - (bone.position - center);
                bone.rotation = to.sqrMagnitude > 1e-10f ? Quaternion.FromToRotation(rest * strand.Axis[k], to) * rest : rest;
            }
        }

        private Vector3 KeepBehind(Vector3 point, Vector3 center)
        {
            for (int i = 0; i < _walls.Length; i++)
            {
                Wall wall = _walls[i];
                Vector3 front = wall.Bone.TransformDirection(wall.Front);
                point -= front * Mathf.Max(0f, Vector3.Dot(point + center - wall.Bone.TransformPoint(wall.Point), front));
            }
            return point;
        }

        private Vector3 PushOut(Vector3 point, float radius)
        {
            for (int i = 0; i < _bodies.Length; i++)
            {
                Vector3 from = _bodyFrom[i];
                Vector3 axis = _bodyAxis[i];
                float length = axis.sqrMagnitude;
                float t = length > 1e-10f ? Mathf.Clamp01(Vector3.Dot(point - from, axis) / length) : 0f;
                Vector3 nearest = from + axis * t;
                Vector3 away = point - nearest;
                float gap = _bodies[i].Radius + radius;
                float distance = away.magnitude;
                if (distance < gap && distance > 1e-6f)
                {
                    point = nearest + away * (gap / distance);
                }
            }
            return point;
        }
    }
}
