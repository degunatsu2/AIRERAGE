using Airerage.Core.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 歩くペンギン（水族館の屋外の氷。StageTrapKind.Penguin。2026-12-02 の要望。表示だけ。キングペンギン）。位置・向き・歩くか滑るかは Core
    /// （StageTrap.GetPenguin。ティック数と試合の種だけで決まる）。動きは実際のペンギンとゲームの NPC の歩き回りを手本にした（docs/16 6.17）:
    /// - よちよち歩き: 一歩ごとに体を左右へ傾けて（速いほど大きく）、足を交互に小さく上げる。翼（フリッパー）は少し開いて釣り合いを取る。
    ///   一歩は約 0.28m（歩く速さ 0.9 m/s で 1 秒に約 3 歩。キングペンギンの最も速い歩きの 1 分に 85 歩と同じくらい）。
    /// - 立ち止まると、首を回して見回す・翼をぱたぱたさせる・胸の羽を整える（NPC の待機の動きのように、間を空けてばらばらに）。
    /// - 遠い行き先へは腹ばいで滑る（トボガン。足で氷をけって進む）。
    /// - 向きを変えるときは、その場で体ごと回る（急に反対を向かない）。
    /// </summary>
    public sealed class PenguinView : AnimalViewBase
    {
        [SerializeField] private Transform _root;
        [Tooltip("向き（頭は +X）")]
        [SerializeField] private Transform _pose;
        [Tooltip("体の傾き（足もとが中心。よちよちの左右の傾きと、滑るときの前へ倒れる傾き）")]
        [SerializeField] private Transform _body;
        [SerializeField] private Transform _head;
        [Tooltip("翼（左・右）と足（左・右）")]
        [SerializeField] private Transform[] _flippers = new Transform[0];
        [SerializeField] private Transform[] _feet = new Transform[0];
        [Tooltip("滑るときに足でけり上げる氷の粉")]
        [SerializeField] private ParticleSystem _spray;

        /// <summary>一歩の長さ（m）。</summary>
        public const float StepLength = 0.28f;

        /// <summary>斜め手前を向く角度（度。真横より少しカメラへ向けて、顔と白いお腹が見えるように）。</summary>
        public const float TowardCamera = 24f;

        private float _yaw = float.NaN;
        private float _slide;
        private float _lastTime = -1f;
        private float _nextSpray;

        /// <summary>今の体の位置（足もと）と、滑っているか（テスト用）。</summary>
        public Vector3 Feet { get; private set; }
        public bool Sliding { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform root, Transform pose, Transform body, Transform head, Transform[] flippers, Transform[] feet, ParticleSystem spray)
        {
            _root = root;
            _pose = pose;
            _body = body;
            _head = head;
            _flippers = flippers;
            _feet = feet;
            _spray = spray;
        }

        protected override int PreviewAge(StageTrap trap)
        {
            return 0;
        }

        // 撮影は歩いている所。
        protected override int PreviewTick(StageTrap trap)
        {
            for (int tick = 0; tick < trap.Period * 40; tick++)
            {
                trap.GetPenguin(tick, 0, out _, out _, out bool walking, out _, out float step);
                if (walking && step > 0.6f)
                {
                    return tick;
                }
            }
            return -1;
        }

        protected override void Render()
        {
            if (_root == null || !Clock(out StageTrap trap, out int tick, out int seed, out float between) || trap.Kind != StageTrapKind.Penguin)
            {
                return;
            }
            trap.GetPenguin(tick, seed, out System.Numerics.Vector2 center, out int facing, out bool walking, out bool sliding, out float step);
            trap.GetPenguin(tick + 1, seed, out System.Numerics.Vector2 next, out _, out _, out _, out float nextStep);
            float x = Mathf.Lerp(center.X, next.X, between);
            float ground = center.Y - trap.HalfSize.Y;
            step = nextStep > step ? Mathf.Lerp(step, nextStep, between) : step;
            Sliding = sliding;

            float now = ForcedTick >= 0 ? -1f : Time.time;
            float dt = _lastTime < 0f || now < 0f ? 10f : Mathf.Clamp(now - _lastTime, 0f, 0.1f);
            _lastTime = now;
            // 体ごと回って向きを変える（1 秒に 300° まで）。
            float want = facing > 0 ? TowardCamera : 180f - TowardCamera;
            _yaw = float.IsNaN(_yaw) ? want : Mathf.MoveTowardsAngle(_yaw, want, 300f * dt);
            _slide = Mathf.MoveTowards(_slide, sliding ? 1f : 0f, dt * 4f);

            // 待機の動きの時計（ティックから。撮影でも同じ姿）。ペンギンごとにずらす。
            float time = (tick + between) / 60f + trap.Muzzle.X * 3.7f;
            float stride = step / StepLength * Mathf.PI;
            float sway = walking ? Mathf.Sin(stride) : 0f;
            // よちよち: 一歩ごとに左右へ 9°（足を上げた側へ少し跳ねる）。
            float roll = sway * 9f * (1f - _slide);
            float bob = walking ? Mathf.Abs(Mathf.Sin(stride)) * 0.03f : 0f;
            float pitch = -74f * Smooth(_slide);
            float lift = 0.2f * Smooth(_slide);
            Feet = new Vector3(x, ground, 0f);
            _root.position = new Vector3(x, ground + bob + lift, 0f);
            if (_pose != null)
            {
                _pose.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            }
            if (_body != null)
            {
                _body.localRotation = Quaternion.Euler(roll, 0f, pitch);
            }

            // 足: 歩くときは交互に上げる。滑るときは後ろへ伸ばして交互にける。
            for (int i = 0; i < _feet.Length; i++)
            {
                if (_feet[i] == null)
                {
                    continue;
                }
                float side = i == 0 ? 1f : -1f;
                float raise = walking ? Mathf.Max(0f, Mathf.Sin(stride) * side) * 0.05f : 0f;
                float kick = Mathf.Sin(time * 9f + i * Mathf.PI) * 25f * _slide;
                _feet[i].localPosition = new Vector3(_feet[i].localPosition.x, 0.03f + raise, _feet[i].localPosition.z);
                _feet[i].localRotation = Quaternion.Euler(0f, 0f, -70f * _slide + kick);
            }

            // 待機の動き（立ち止まっている間）: 見回す・翼をぱたぱた・胸の羽を整える。区切りごとにどれかを選ぶ。
            bool idle = !walking && !sliding;
            float look = 0f;
            float nod = 0f;
            float flap = 0f;
            if (idle)
            {
                float slot = Mathf.Floor(time / 3.2f);
                float within = time - slot * 3.2f;
                int pick = (int)Mathf.Repeat(slot * 7f + Mathf.Floor(trap.Muzzle.X), 4f);
                float envelope = Smooth(within / 0.4f) * Smooth((3.2f - within) / 0.4f);
                switch (pick)
                {
                    case 0:
                        look = Mathf.Sin(within * 1.9f) * 38f * envelope;
                        break;
                    case 1:
                        flap = within < 1.1f ? Mathf.Abs(Mathf.Sin(within * 16f)) * 40f * Smooth((1.1f - within) / 0.3f) : 0f;
                        look = Mathf.Sin(within * 1.2f) * 12f * envelope;
                        break;
                    case 2:
                        // 胸の羽を整える（くちばしを胸へ）。
                        nod = -38f * envelope;
                        look = Mathf.Sin(within * 5f) * 10f * envelope;
                        break;
                    default:
                        // 空を見上げて少し鳴く。
                        nod = 30f * envelope;
                        break;
                }
            }
            if (_head != null)
            {
                _head.localRotation = Quaternion.Euler(0f, look, nod + (walking ? Mathf.Sin(stride * 2f) * 4f : 0f) + 50f * Smooth(_slide));
            }
            for (int i = 0; i < _flippers.Length; i++)
            {
                if (_flippers[i] == null)
                {
                    continue;
                }
                float side = i == 0 ? 1f : -1f;
                // 開く角度（体から外へ）: 歩くとき 18°、滑るときは後ろへ伸ばして 30°、ぱたぱた。
                float open = (walking ? 18f + Mathf.Abs(sway) * 6f : 6f) + flap + 24f * _slide;
                _flippers[i].localRotation = Quaternion.Euler(-side * open, 0f, 40f * _slide);
            }

            if (_spray != null && sliding && now >= _nextSpray)
            {
                _nextSpray = now + 0.08f;
                _spray.transform.position = new Vector3(x - (facing > 0 ? 0.5f : -0.5f), ground + 0.1f, 0.1f);
                _spray.Emit(2);
            }
        }
    }
}
