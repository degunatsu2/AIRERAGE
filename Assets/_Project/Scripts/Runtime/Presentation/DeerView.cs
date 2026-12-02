using System.Collections.Generic;
using Airerage.Core.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 鹿（秋の森。StageTrapKind.Deer。2026-12-02 の要望。表示だけ。ニホンジカの雄の冬毛）。位置と跳ね方は Core（StageTrap.TryGetDeer）。
    /// 動きは実際のシカを手本にした（docs/16 6.15 の出典）:
    /// - 奥の森から速歩（対角の足を同時に出す）で出てきて、遊ぶ面で横を向く。
    /// - 跳ね回る（バウンド。1 歩 3〜4.5m）: 踏み切りで後ろ足を伸ばし、宙では前足を前へ・後ろ足を後ろへ伸ばして長く浮き（ヤブや倒木を
    ///   跳び越える浮く時間の長い襲歩）、前足から着地する。警戒すると尾を立てて白い尻の毛を見せる。
    /// - その場で跳ねる（ストッティング）: 足をつっぱったまま 4 本同時に跳ね上がる。
    /// - 最後に奥の森へ跳ねて帰る。
    /// </summary>
    public sealed class DeerView : AnimalViewBase
    {
        [SerializeField] private Transform _root;
        [Tooltip("体の向きと傾き（頭は +X）")]
        [SerializeField] private Transform _pose;
        [SerializeField] private Transform _neck;
        [SerializeField] private Transform _tail;
        [Tooltip("足の付け根（前左・前右・後左・後右）と、膝から下")]
        [SerializeField] private Transform[] _upper = new Transform[0];
        [SerializeField] private Transform[] _lower = new Transform[0];
        [SerializeField] private ParticleSystem _dust;

        /// <summary>奥の森の深さ（m。出てくる所と帰る所）。</summary>
        public const float BackDepth = 32f;

        private float _facing = 1f;
        private int _lastHop = -1;

        /// <summary>今見えているか（テスト用）。</summary>
        public bool Shown { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform root, Transform pose, Transform neck, Transform tail, Transform[] upper, Transform[] lower, ParticleSystem dust)
        {
            _root = root;
            _pose = pose;
            _neck = neck;
            _tail = tail;
            _upper = upper;
            _lower = lower;
            _dust = dust;
        }

        protected override int PreviewAge(StageTrap trap)
        {
            return trap.EnterTicks + 50;
        }

        protected override void Render()
        {
            if (_root == null || !Clock(out StageTrap trap, out int tick, out int seed, out float between))
            {
                return;
            }
            Shown = trap.TryGetDeer(tick, seed, out int age, out int course, out System.Numerics.Vector2 p, out System.Numerics.Vector2 v, out bool onPlane);
            if (_root.gameObject.activeSelf != Shown)
            {
                _root.gameObject.SetActive(Shown);
            }
            if (!Shown)
            {
                _lastHop = -1;
                return;
            }
            float a = age + between;
            float time = a / 60f;
            IReadOnlyList<int> landings = trap.DeerLandingTicks(course);
            int length = trap.DeerPathLength(course);
            Vector3 position = ToVector3(p);
            if (onPlane && trap.TryGetDeer(tick + 1, seed, out int nextAge, out _, out System.Numerics.Vector2 next, out _, out bool nextOn) && nextOn && nextAge == age + 1)
            {
                position = Vector3.Lerp(position, ToVector3(next), between);
            }
            if (!onPlane && age < trap.EnterTicks)
            {
                // 奥の森から速歩で出てくる（最後の 3 割で横を向く）。
                float t = a / trap.EnterTicks;
                float first = FirstDirection(trap, course);
                _facing = first;
                position.z = Mathf.Lerp(BackDepth, 0f, Smooth(t));
                float trot = time * 2.4f * Mathf.PI * 2f;
                position.y += 0.06f * Mathf.Abs(Mathf.Sin(trot));
                float yaw = Mathf.Lerp(-90f, first > 0f ? 0f : 180f, Smooth((t - 0.65f) / 0.35f));
                Pose(position, yaw, 0f);
                Trot(trot, 24f);
                Tail(10f);
                return;
            }
            if (!onPlane)
            {
                // 奥の森へ跳ねて帰る。
                float t = (a - trap.EnterTicks - length) / trap.ExitTicks;
                float bound = time * 1.6f * Mathf.PI * 2f;
                position.z = Mathf.Lerp(0f, BackDepth, Smooth(t));
                position.y += 1.2f * Mathf.Abs(Mathf.Sin(bound * 0.5f));
                Pose(position, Mathf.Lerp(_facing > 0f ? 0f : 180f, -90f, Smooth(t / 0.3f)), 0f);
                Bound(Mathf.Repeat(bound / Mathf.PI * 0.5f, 1f));
                Tail(60f);
                return;
            }
            // 跳ね回る: 今の跳ねのどのあたりか（着地のティックから）。
            float hopAge = a - trap.EnterTicks;
            int hop = 0;
            while (hop < landings.Count && landings[hop] <= hopAge)
            {
                hop++;
            }
            float start = hop == 0 ? 0f : landings[hop - 1];
            float end = hop < landings.Count ? landings[hop] : length;
            float f = Mathf.Clamp01((hopAge - start) / Mathf.Max(1f, end - start));
            if (hop != _lastHop)
            {
                if (_lastHop >= 0 && _dust != null)
                {
                    // 着地の土ぼこりと落ち葉。
                    _dust.transform.position = new Vector3(position.x, position.y - 1.3f, 0.2f);
                    _dust.Emit(14);
                }
                _lastHop = hop;
            }
            if (Mathf.Abs(v.X) > 0.6f)
            {
                _facing = Mathf.Sign(v.X);
            }
            bool stot = Mathf.Abs(v.X) < 0.6f;
            float pitch = stot ? 0f : Mathf.Clamp(Mathf.Atan2(v.Y, Mathf.Abs(v.X)) * Mathf.Rad2Deg * 0.45f, -18f, 18f);
            Pose(position, _facing > 0f ? 0f : 180f, pitch);
            if (stot)
            {
                Stot(f);
            }
            else
            {
                Bound(f);
            }
            Tail(65f);
        }

        // 最初の跳ねの向き（右なら +1）。
        private static float FirstDirection(StageTrap trap, int course)
        {
            IReadOnlyList<System.Numerics.Vector2> landings = trap.CourseLandings(course);
            for (int i = 1; i < landings.Count; i++)
            {
                float dx = landings[i].X - landings[0].X;
                if (Mathf.Abs(dx) > 0.1f)
                {
                    return Mathf.Sign(dx);
                }
            }
            return 1f;
        }

        private void Pose(Vector3 position, float yaw, float pitch)
        {
            _root.position = position;
            if (_pose != null)
            {
                _pose.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, pitch);
            }
            if (_neck != null)
            {
                // 跳ぶときに首を上げ、着地で前へ。
                _neck.localRotation = Quaternion.Euler(0f, 0f, -pitch * 0.6f);
            }
        }

        // 速歩: 対角の足（前左と後右、前右と後左）を同時に振る。
        private void Trot(float phase, float swing)
        {
            float s = Mathf.Sin(phase);
            Leg(0, swing * s, -20f * Mathf.Max(0f, -s));
            Leg(3, swing * s, -20f * Mathf.Max(0f, -s));
            Leg(1, -swing * s, -20f * Mathf.Max(0f, s));
            Leg(2, -swing * s, -20f * Mathf.Max(0f, s));
        }

        // 跳ね（f は 1 回の跳ねの 0〜1）: 踏み切り → 宙で前足を前へ・後ろ足を後ろへ伸ばす → 前足から着地。
        private void Bound(float f)
        {
            // 鍵の姿勢（前の付け根・前の膝・後ろの付け根・後ろの膝）。
            Vector4 takeoff = new Vector4(45f, -95f, -40f, 25f);
            Vector4 flight = new Vector4(62f, -25f, -58f, 5f);
            Vector4 landing = new Vector4(28f, 0f, 30f, -65f);
            Vector4 k = f < 0.18f ? Vector4.Lerp(landing, takeoff, Smooth(f / 0.18f))
                : f < 0.65f ? Vector4.Lerp(takeoff, flight, Smooth((f - 0.18f) / 0.47f))
                : Vector4.Lerp(flight, landing, Smooth((f - 0.65f) / 0.35f));
            for (int i = 0; i < 2; i++)
            {
                Leg(i, k.x + i * 6f, k.y);
                Leg(2 + i, k.z - i * 6f, k.w);
            }
        }

        // その場で跳ねる（ストッティング）: 足をつっぱったまま、少し開く。
        private void Stot(float f)
        {
            float splay = 6f + 4f * Mathf.Sin(f * Mathf.PI);
            Leg(0, splay, 0f);
            Leg(1, splay, 0f);
            Leg(2, -splay, 0f);
            Leg(3, -splay, 0f);
        }

        private void Leg(int i, float upper, float lower)
        {
            if (i < _upper.Length && _upper[i] != null)
            {
                _upper[i].localRotation = Quaternion.Euler(0f, 0f, upper);
            }
            if (i < _lower.Length && _lower[i] != null)
            {
                _lower[i].localRotation = Quaternion.Euler(0f, 0f, lower);
            }
        }

        private void Tail(float raise)
        {
            if (_tail != null)
            {
                _tail.localRotation = Quaternion.Euler(0f, 0f, raise);
            }
        }
    }
}
