using Airerage.Core.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// アシカのビーチボール（水族館の屋外。StageTrapKind.BeachBall。2026-12-02 の要望。表示だけ）。ボールの出番・着地点・遊ぶ面の近くにある
    /// 間の位置は Core（StageTrap.TryGetBeachBall）。アシカのショーの「鼻の上でボールを回して止め、首を振って投げる」を手本にした
    /// （docs/16 6.17）:
    /// - ふだんは岩の上で胸を起こして座り、首をゆらして見回し、ときどき首を上げて吠える。
    /// - 予告: バケツからボールを鼻へ受け、首を真上に伸ばして鼻の上で回しながら弾ませる。着地点に警告の縞と記号。
    /// - 首を少し沈めてから前へ振り、ボールを山なりに跳ね飛ばす。着地点の影がだんだん濃く大きくなる。
    /// - ボールは氷で跳ね（氷の粉）、手前（カメラの側）へ山なりに飛んで、消える前に網目で薄くなって消える。
    /// </summary>
    public sealed class SeaLionView : AnimalViewBase
    {
        [SerializeField] private Transform _root;
        [Tooltip("向き（頭は +X。鼻をボールの行き先へ向ける）")]
        [SerializeField] private Transform _pose;
        [SerializeField] private Transform _neck;
        [SerializeField] private Transform _head;
        [SerializeField] private Transform _jaw;
        [Tooltip("鼻の先（ボールを乗せる所）")]
        [SerializeField] private Transform _nose;
        [SerializeField] private Transform[] _flippers = new Transform[0];
        [Tooltip("ボール（半径は仕掛けの半径に合わせて作る）と、受け取る所（バケツ）")]
        [SerializeField] private Transform _ball;
        [SerializeField] private Renderer _ballRenderer;
        [SerializeField] private Transform _bucket;
        [SerializeField] private ParticleSystem _impact;
        [SerializeField] private Material _warningMaterial;

        /// <summary>警告の縞の高さ（m。地面の上の帯）と、記号の地面からの高さ（m）。</summary>
        public const float StripeHeight = 0.35f;
        public const float IconHeight = 2.6f;

        /// <summary>手前へ飛んで消えるまでの薄くなる長さ（秒）。</summary>
        public const float FadeSeconds = 0.35f;

        /// <summary>バケツから鼻へ受けるまで（ティック）と、投げる前に首を沈める長さ（ティック）。</summary>
        public const int CatchTicks = 20;
        public const int WindUpTicks = 14;

        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        private WarningOverlay _warning;
        private SpriteRenderer _shadow;
        private Sprite _shadowSprite;
        private MaterialPropertyBlock _block;
        private readonly Rect[] _area = new Rect[1];
        private readonly Vector2[] _icon = new Vector2[1];
        private Vector3 _launchOffset;
        private float _spin;
        private Vector3 _lastBall;
        private bool _ballShown;
        private long _landedEvent = -1;
        private float _yaw = 90f;

        /// <summary>ボールが見えているか・警告を出しているか（テスト用）。</summary>
        public bool BallShown => _ballShown;
        public bool WarningShown => _warning != null && _warning.IconCount > 0;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform root, Transform pose, Transform neck, Transform head, Transform jaw, Transform nose, Transform[] flippers, Transform ball,
            Transform bucket, ParticleSystem impact, Material warningMaterial)
        {
            _root = root;
            _pose = pose;
            _neck = neck;
            _head = head;
            _jaw = jaw;
            _nose = nose;
            _flippers = flippers;
            _ball = ball;
            _ballRenderer = ball != null ? ball.GetComponentInChildren<Renderer>() : null;
            _bucket = bucket;
            _impact = impact;
            _warningMaterial = warningMaterial;
        }

        protected override void Awake()
        {
            base.Awake();
            _block = new MaterialPropertyBlock();
            if (_warningMaterial != null)
            {
                var sign = new GameObject("BallWarning");
                sign.transform.SetParent(transform, false);
                _warning = sign.AddComponent<WarningOverlay>();
                _warning.Initialize(_warningMaterial, -0.7f);
            }
            // 着地点とボールの下の丸い影（やわらかい黒い円。地面に寝かせる）。
            _shadowSprite = SoftSprites.CreateGlow("BeachBallShadow");
            var shadow = new GameObject("BallShadow");
            shadow.transform.SetParent(transform, false);
            shadow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _shadow = shadow.AddComponent<SpriteRenderer>();
            _shadow.sprite = _shadowSprite;
            _shadow.color = new Color(0f, 0f, 0f, 0f);
            _shadow.shadowCastingMode = ShadowCastingMode.Off;
            _shadow.enabled = false;
            SetBall(false, 1f);
        }

        private void OnDestroy()
        {
            SoftSprites.Release(_shadowSprite);
        }

        // 撮影は鼻の上でボールを弾ませている所。
        protected override int PreviewTick(StageTrap trap)
        {
            for (int tick = 0; tick < trap.Period * 4; tick++)
            {
                if (trap.TryGetBeachBall(tick, 0, out int age, out _, out _, out _, out _) && age == trap.BallWarnTicks - WindUpTicks - 10)
                {
                    return tick;
                }
            }
            return -1;
        }

        protected override int PreviewAge(StageTrap trap)
        {
            return 0;
        }

        protected override void Render()
        {
            if (_root == null || !Clock(out StageTrap trap, out int tick, out int seed, out float between) || trap.Kind != StageTrapKind.BeachBall)
            {
                return;
            }
            bool active = trap.TryGetBeachBall(tick, seed, out int age, out System.Numerics.Vector2 target, out System.Numerics.Vector3 core, out bool warning, out _);
            float a = age + between;
            float time = (tick + between) / 60f;
            float r = trap.HalfSize.X;
            float ground = trap.BeamMin.Y;
            int warn = trap.BallWarnTicks;
            int flight = trap.BallFlightTicks;
            int bounce = trap.BallBounceTicks;

            // ---- アシカの姿勢 ----
            float balance = 0f;
            float flick = 0f;
            float wantYaw = 90f + Mathf.Sin(time * 0.37f) * 30f;
            if (active && a < warn + flight + 40f)
            {
                // 鼻をボールの行き先へ（真正面は 90°）。
                float dx = target.X - trap.Muzzle.X;
                wantYaw = Mathf.Atan2(trap.Depth, dx) * Mathf.Rad2Deg;
                balance = a < warn ? Smooth(a / CatchTicks) : 1f - Smooth((a - warn - 8f) / 40f);
                if (a > warn - WindUpTicks && a < warn)
                {
                    // 首を沈めてため、
                    flick = -Smooth((a - (warn - WindUpTicks)) / WindUpTicks) * 25f;
                }
                else if (a >= warn && a < warn + 30f)
                {
                    // 前へ振る（鼻先を行き先の上へ）。
                    float u = (a - warn) / 30f;
                    flick = Mathf.Lerp(-25f, -70f, Smooth(u * 2.5f)) * (1f - Smooth((u - 0.4f) / 0.6f));
                }
            }
            _yaw = ForcedTick >= 0 ? wantYaw : Mathf.MoveTowardsAngle(_yaw, wantYaw, 200f * Time.deltaTime);
            if (_pose != null)
            {
                _pose.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            }
            // 吠える（ふだんの 8 秒ごとに 1 回、0.9 秒で 3 声）。
            float barkWindow = Mathf.Repeat(time + trap.Muzzle.X, 8f);
            float bark = balance < 0.05f && barkWindow < 0.9f ? Smooth(barkWindow / 0.15f) * Smooth((0.9f - barkWindow) / 0.15f) : 0f;
            float jaw = bark * Mathf.Abs(Mathf.Sin(barkWindow * Mathf.PI * 3.3f)) * 28f;
            float bob = balance * Mathf.Sin(a * 0.35f) * 4f;
            if (_neck != null)
            {
                _neck.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(Mathf.Sin(time * 0.5f) * 6f + bark * 12f, bob, balance) + flick * 0.35f);
            }
            if (_head != null)
            {
                float idleLook = Mathf.Sin(time * 0.61f) * 20f * (1f - balance);
                _head.localRotation = Quaternion.Euler(0f, idleLook, Mathf.Lerp(bark * 28f, 82f, balance) + flick);
            }
            if (_jaw != null)
            {
                _jaw.localRotation = Quaternion.Euler(0f, 0f, -jaw);
            }
            for (int i = 0; i < _flippers.Length; i++)
            {
                if (_flippers[i] != null)
                {
                    // 前足で岩を押さえ、ボールを回す間は少し開いて釣り合いを取る。
                    float side = i == 0 ? 1f : -1f;
                    _flippers[i].localRotation = Quaternion.Euler(-side * (6f + balance * 14f + bark * 8f), 0f, 0f);
                }
            }

            // ---- ボール ----
            if (!active)
            {
                SetBall(false, 1f);
                SetShadow(false, Vector3.zero, 0f, 0f);
                _warning?.Hide();
                return;
            }
            Vector3 position;
            float fade = 1f;
            Vector3 noseTop = _nose != null ? _nose.position + Vector3.up * r : new Vector3(core.X, core.Y, core.Z);
            if (a < warn)
            {
                if (a < CatchTicks && _bucket != null)
                {
                    // バケツから鼻へ山なりに受ける。
                    float u = a / CatchTicks;
                    position = Vector3.Lerp(_bucket.position + Vector3.up * r, noseTop, u) + Vector3.up * (1.4f * 4f * u * (1f - u));
                }
                else
                {
                    position = noseTop + Vector3.up * (0.14f * Mathf.Abs(Mathf.Sin(a * 0.35f)));
                }
                _launchOffset = position - new Vector3(core.X, core.Y, core.Z);
                _spin += 540f * Time.deltaTime;
                SetShadow(false, Vector3.zero, 0f, 0f);
            }
            else if (a < warn + flight)
            {
                Vector3 now = new Vector3(core.X, core.Y, core.Z);
                if (trap.TryGetBeachBall(tick + 1, seed, out int nextAge, out _, out System.Numerics.Vector3 next, out _, out _) && nextAge == age + 1)
                {
                    now = Vector3.Lerp(now, new Vector3(next.X, next.Y, next.Z), between);
                }
                float u = (a - warn) / flight;
                position = now + _launchOffset * (1f - u) * (1f - u);
                // 着地点の影: 近づくほど濃く大きく。
                SetShadow(true, new Vector3(target.X, ground + 0.03f, 0f), Mathf.Lerp(0.5f, 2.3f, u) * r, Mathf.Lerp(0.12f, 0.5f, u * u));
            }
            else
            {
                // 跳ねて手前へ（横と奥行きは Core、高さは跳ね返りの山なり〈見た目だけ〉）。
                Vector3 now = new Vector3(core.X, core.Y, core.Z);
                if (trap.TryGetBeachBall(tick + 1, seed, out int nextAge, out _, out System.Numerics.Vector3 next, out _, out _) && nextAge == age + 1)
                {
                    now = Vector3.Lerp(now, new Vector3(next.X, next.Y, next.Z), between);
                }
                float s = (a - warn - flight) / 60f;
                float up = StageTrap.BeachBallBounceUp;
                float g = StageTrap.BeachBallGravity;
                float first = 2f * up / g;
                float height = s < first ? up * s - 0.5f * g * s * s : Mathf.Max(0f, up * 0.45f * (s - first) - 0.5f * g * (s - first) * (s - first));
                position = new Vector3(now.x, ground + r + height, now.z);
                float left = (warn + flight + bounce - a) / 60f;
                fade = Mathf.Clamp01(left / FadeSeconds);
                SetShadow(true, new Vector3(position.x, ground + 0.03f, position.z), 2.2f * r / (1f + height * 0.25f), 0.45f * fade / (1f + height * 0.3f));
                long eventIndex = tick - age;
                if (_landedEvent != eventIndex && _impact != null)
                {
                    // 着地の氷の粉。
                    _landedEvent = eventIndex;
                    _impact.transform.position = new Vector3(target.X, ground + 0.1f, 0f);
                    _impact.Emit(26);
                }
            }
            // 回転: 進んだ距離を半径で割った角度（鼻の上では縦の軸の周りに回る）。
            if (_ballShown && a >= warn)
            {
                Vector3 moved = position - _lastBall;
                if (moved.sqrMagnitude > 1e-6f && moved.sqrMagnitude < 4f)
                {
                    Vector3 axis = Vector3.Cross(Vector3.up, moved.normalized);
                    if (axis.sqrMagnitude > 1e-4f)
                    {
                        _ball.rotation = Quaternion.AngleAxis(moved.magnitude / r * Mathf.Rad2Deg, axis.normalized) * _ball.rotation;
                    }
                }
            }
            else
            {
                _ball.rotation = Quaternion.Euler(0f, _spin, 18f);
            }
            _lastBall = position;
            _ball.position = position;
            SetBall(true, fade);

            // 着地点の警告（予告から着地まで。Core の warning）。
            if (_warning != null)
            {
                if (warning)
                {
                    float w = r + 0.7f;
                    _area[0] = new Rect(target.X - w, ground, w * 2f, StripeHeight);
                    _icon[0] = new Vector2(target.X, ground + IconHeight);
                    _warning.Show(_area, _icon, 0.55f + 0.45f * Mathf.Sin(Time.time * 9f));
                }
                else
                {
                    _warning.Hide();
                }
            }
        }

        private void SetBall(bool shown, float fade)
        {
            _ballShown = shown;
            if (_ball == null)
            {
                return;
            }
            if (_ball.gameObject.activeSelf != shown)
            {
                _ball.gameObject.SetActive(shown);
            }
            if (shown && _ballRenderer != null && _block != null)
            {
                _ballRenderer.GetPropertyBlock(_block);
                _block.SetFloat(FadeId, fade);
                _ballRenderer.SetPropertyBlock(_block);
            }
        }

        private void SetShadow(bool shown, Vector3 at, float radius, float alpha)
        {
            if (_shadow == null)
            {
                return;
            }
            _shadow.enabled = shown && alpha > 0.005f;
            if (_shadow.enabled)
            {
                _shadow.transform.position = at;
                // 絵の大きさは 1 単位（128 ピクセル、ピクセルあたり 128）。
                float size = radius * 2f / Mathf.Max(0.01f, _shadowSprite.bounds.size.x);
                _shadow.transform.localScale = new Vector3(size, size, 1f);
                _shadow.color = new Color(0f, 0f, 0f, alpha);
            }
        }
    }
}
