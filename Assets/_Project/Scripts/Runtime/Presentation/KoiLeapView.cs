using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// からくり屋敷の池で跳ねる鯉（StageTrapKind.Koi。2026-12-08 の要望。表示だけ）。出番・跳ね出す所・体の位置は Core
    /// （StageTrap.TryGetKoi。ティック数と試合の種だけで決まる）で、ここはそれを見せる。鯉は池の手前の水面から跳ね、太鼓橋を越えて奥の
    /// 水面へ落ちる（奥行きは表示だけ。橋の面を横切る真ん中の半分だけ当たる StageTrap.KoiCrossing）。跳ねる魚の映像（鯉・ボラが水面から
    /// 体を反らせて跳び、尾びれで水を打って飛び出し、横向きに水を叩いて落ちる）を手本にした（docs/16 6.19）:
    /// - 予告: 当たる所（橋の上の跳ねの頂上の前後）に警告の縞と記号、跳ね出す手前の水面に広がる波紋。水の下で鯉の影が小さく回り、
    ///   だんだん速く浅くなって背びれが水面を切る。
    /// - 跳ねる: 進む向きに頭を向けて体を反らせ、尾びれを速く振る。出るときと落ちるときに水しぶきと「パシャッ」。
    /// </summary>
    public sealed class KoiLeapView : AnimalViewBase
    {
        [Tooltip("鯉の体（頭は +X、原点は体の真ん中）と尾びれ（付け根で回す）")]
        [SerializeField] private Transform _fish;
        [SerializeField] private Transform _tail;
        [Tooltip("水しぶき（出るとき・落ちるとき）と波紋（予告の間）")]
        [SerializeField] private ParticleSystem _splash;
        [SerializeField] private ParticleSystem _ripples;
        [SerializeField] private Material _warningMaterial;

        /// <summary>
        /// 跳ね出す手前の水面と落ちる奥の水面の奥行き（m。遊ぶ面からの距離）。Core が当たるとする跳ねの真ん中の半分は、奥行き ±LeapDepth/2 の間
        /// （太鼓橋の床と欄干の奥行きより広い）。
        /// </summary>
        public const float LeapDepth = 3.6f;

        /// <summary>警告の縞を当たる所より広げる幅（m）と、記号を縞の上に出す高さ（m）。</summary>
        public const float WarnMargin = 0.45f;
        public const float IconAbove = 1.0f;

        /// <summary>予告の間に水の下で回る半径（m）と深さ（m）。</summary>
        public const float CircleRadius = 0.9f;
        public const float SwimDepth = 0.45f;

        /// <summary>体の向きを決めるとき、奥行きの速さを弱める割合（横から見て体が細くなりすぎないように、少し横を向かせる）。</summary>
        public const float DepthFacing = 0.4f;

        private WarningOverlay _warning;
        private readonly Rect[] _area = new Rect[1];
        private readonly Vector2[] _icon = new Vector2[1];
        private long _leaptEvent = -1;
        private long _landedEvent = -1;
        private GameAudio _audio;

        /// <summary>鯉が見えているか・警告を出しているか（テスト用）。</summary>
        public bool FishShown => _fish != null && _fish.gameObject.activeSelf;
        public bool WarningShown => _warning != null && _warning.IconCount > 0;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform fish, Transform tail, ParticleSystem splash, ParticleSystem ripples, Material warningMaterial)
        {
            _fish = fish;
            _tail = tail;
            _splash = splash;
            _ripples = ripples;
            _warningMaterial = warningMaterial;
        }

        protected override void Awake()
        {
            base.Awake();
            if (_warningMaterial != null)
            {
                var sign = new GameObject("KoiWarning");
                sign.transform.SetParent(transform, false);
                _warning = sign.AddComponent<WarningOverlay>();
                _warning.Initialize(_warningMaterial, -0.7f);
            }
            SetFish(false);
        }

        // 撮影は跳ねている真ん中。
        protected override int PreviewTick(StageTrap trap)
        {
            int start = trap.KoiStartOf(0, 0);
            return start + trap.KoiWarnTicks + trap.KoiLeapTicks / 2;
        }

        protected override int PreviewAge(StageTrap trap)
        {
            return trap.KoiWarnTicks + trap.KoiLeapTicks / 2;
        }

        protected override void Render()
        {
            if (_fish == null || !Clock(out StageTrap trap, out int tick, out int seed, out float between) || trap.Kind != StageTrapKind.Koi)
            {
                return;
            }
            bool active = trap.TryGetKoi(tick, seed, out int age, out System.Numerics.Vector2 from, out System.Numerics.Vector2 to,
                out System.Numerics.Vector2 at, out System.Numerics.Vector2 velocity, out bool warning, out bool airborne);
            if (!active)
            {
                SetFish(false);
                _warning?.Hide();
                SetRipples(false, Vector3.zero);
                return;
            }
            float a = age + between;
            float surface = from.Y;
            float sign = to.X >= from.X ? 1f : -1f;
            long eventStart = tick - age;
            int warn = trap.KoiWarnTicks;
            int leap = trap.KoiLeapTicks;
            float time = Time.unscaledTime;
            if (warning)
            {
                // 手前の水の下で回り、だんだん速く浅くなって背びれが水面を切る。
                float u = a / warn;
                float turn = u * u * Mathf.PI * 2f * 3f;
                float depth = Mathf.Lerp(SwimDepth + 0.2f, 0.12f, u * u);
                var center = new Vector3(from.X, surface - depth, -LeapDepth);
                var position = center + new Vector3(Mathf.Cos(turn) * CircleRadius, 0f, Mathf.Sin(turn) * CircleRadius * 0.6f);
                // 円の接線の向きに頭を向ける（頭は +X なので、接線を +Z に合わせてから 90° 回す）。
                var tangent = new Vector3(-Mathf.Sin(turn), 0f, Mathf.Cos(turn) * 0.6f);
                SetFish(true);
                _fish.position = position;
                _fish.rotation = Quaternion.LookRotation(tangent.normalized, Vector3.up) * Quaternion.Euler(0f, -90f, 0f);
                Wag(time, 6f + u * 10f, 16f);
                SetRipples(true, new Vector3(from.X, surface + 0.02f, -LeapDepth));
                if (_warning != null)
                {
                    // 当たる所: 跳ねの真ん中の半分（頂上の前後）。高さは水面 + 跳ねの 3/4〜頂上。
                    float apex = trap.Range;
                    float half = trap.HalfSize.Y;
                    float left = Mathf.Min(from.X, to.X) - trap.HalfSize.X - WarnMargin;
                    float right = Mathf.Max(from.X, to.X) + trap.HalfSize.X + WarnMargin;
                    float bottom = surface + apex * 0.75f - half - WarnMargin;
                    float top = surface + apex + half + WarnMargin;
                    _area[0] = new Rect(left, bottom, right - left, top - bottom);
                    _icon[0] = new Vector2((left + right) * 0.5f, top + IconAbove);
                    _warning.Show(_area, _icon, 0.55f + 0.45f * Mathf.Sin(time * 9f));
                }
                return;
            }
            _warning?.Hide();
            SetRipples(false, Vector3.zero);
            if (!airborne)
            {
                SetFish(false);
                return;
            }
            if (_leaptEvent != eventStart)
            {
                _leaptEvent = eventStart;
                Splash(new Vector3(from.X, surface + 0.05f, -LeapDepth), 34);
            }
            // 体の位置はティックの間を速度で寄せ、奥行きは跳ねの進み具合で手前から奥へ。
            float leapU = Mathf.Clamp01((a - warn) / leap);
            float depthSpeed = LeapDepth * 2f / (leap / 60f);
            var p = new Vector3(at.X + velocity.X * between / 60f, at.Y + velocity.Y * between / 60f, Mathf.Lerp(-LeapDepth, LeapDepth, leapU));
            var heading = new Vector3(velocity.X, velocity.Y, depthSpeed * DepthFacing);
            if (heading.sqrMagnitude < 1e-4f)
            {
                heading = new Vector3(sign, 0f, 0f);
            }
            // 体を反らせる（出るときは背を反らし、落ちるときは横倒しに水を叩く）。
            float roll = Mathf.Lerp(0f, 70f, Mathf.Clamp01((leapU - 0.7f) / 0.3f)) * sign;
            SetFish(true);
            _fish.position = p;
            _fish.rotation = Quaternion.LookRotation(heading.normalized, Vector3.up) * Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(roll, 0f, 0f);
            Wag(time, 18f, 28f);
            if (age >= warn + leap - 2 && _landedEvent != eventStart)
            {
                _landedEvent = eventStart;
                Splash(new Vector3(to.X, surface + 0.05f, LeapDepth), 44);
            }
        }

        private void Wag(float time, float rate, float degrees)
        {
            if (_tail != null)
            {
                _tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * rate) * degrees, 0f);
            }
        }

        private void SetFish(bool shown)
        {
            if (_fish != null && _fish.gameObject.activeSelf != shown)
            {
                _fish.gameObject.SetActive(shown);
            }
        }

        private void SetRipples(bool shown, Vector3 at)
        {
            if (_ripples == null)
            {
                return;
            }
            ParticleSystem.EmissionModule emission = _ripples.emission;
            if (emission.enabled != shown)
            {
                emission.enabled = shown;
            }
            if (shown)
            {
                _ripples.transform.position = at;
            }
        }

        private void Splash(Vector3 at, int count)
        {
            if (_splash != null)
            {
                _splash.transform.position = at;
                _splash.Emit(count);
            }
            if (!InMatch)
            {
                return;
            }
            if (_audio == null)
            {
                _audio = FindFirstObjectByType<GameAudio>();
            }
            if (_audio != null)
            {
                _audio.Play(SoundId.KoiSplash, 0.75f, 0.05f);
            }
        }
    }
}
