using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// JUGGERNAUT の R（メーデー）で戦車を吊って運ぶ重輸送ヘリコプター（docs/13 3.42）。原点は、吊った戦車のハッチの上。
    /// - 機体: 動きから傾ける。速さを上げるときは機首を下げ、止まるときは機首を上げる（本物のヘリと同じ。回転面を傾けて進むため）。
    /// - 吊り具: 2 つのフック → 枠の四隅 → 車体の四隅。帯は 1 本ずつ両端を合わせるので、機体が傾いても外れない。吊っていない間は後ろへなびく。
    /// - ローター: 前後で逆向きに回る。羽は本物の形のまま回し、回った跡の薄い円（プレイヤーの色の輪つき）を重ねる。
    /// 位置は JuggernautEffectsView が決める（状態を読むだけ。シミュレーションには影響しない）。
    /// </summary>
    public sealed class CarrierHelicopterView : MonoBehaviour
    {
        // 吊り具の寸法（m。tools/characters/juggernaut_arms/design.py の HOOK・FRAME・LUG と同じ）。
        private const float HookX = 0.66f;
        private const float HookY = 1.015f;
        private const float FrameX = 0.66f;
        private const float FrameZ = 0.66f;
        private const float FrameY = 0.16f;
        private const float FrameEnd = 0.1f;
        // 車体の吊り金具（戦車の体の真ん中から。m）。前は斜めの板の上の端、後ろは機関室の上の角（戦車の網の面の高さを測り、輪の分だけ上にした）。
        private static readonly Vector3 FrontLug = new Vector3(0.45f, -0.075f, 0.6f);
        private static readonly Vector3 RearLug = new Vector3(-0.63f, -0.075f, 0.6f);
        /// <summary>原点から、吊った戦車の体の真ん中まで（m。体の高さの半分 0.95 ＋ すき間 0.25）。</summary>
        public const float LoadBelow = 1.2f;
        public const float UpLength = 1f;
        public const float LowLength = 1.24f;

        /// <summary>機体が傾く中心の高さ（原点から。m）。</summary>
        public const float CenterY = 2f;

        private const float RotorDegreesPerSecond = 1260f;
        private const float MaxTilt = 17f;
        // 戦車と同じだけ、機首をカメラの側へ向ける（奥行きが見えるように）。
        private const float TowardCamera = JuggernautModelView.FrontYaw;
        private const float TurnDegreesPerSecond = 540f;
        // これより速く位置が変わったら、飛んだのではなく置き直した（巻き戻し・リプレイの移動）とみなす（m/s）。
        private const float TeleportSpeed = 150f;

        [SerializeField] private Transform _air;
        [SerializeField] private Transform _frame;
        [SerializeField] private Transform _rotorFront;
        [SerializeField] private Transform _rotorRear;
        [SerializeField] private Transform[] _discs;
        [SerializeField] private Renderer[] _rings;
        [SerializeField] private Transform[] _upStraps;
        [SerializeField] private Transform[] _lowStraps;
        [SerializeField] private Renderer[] _painted;

        private MaterialPropertyBlock _block;
        private Vector3 _last;
        private Vector3 _velocity;
        private Vector3 _push;
        private float _heading;
        private float _tilt;
        private float _rotor;
        private float _clock;
        private bool _primed;

        /// <summary>機首を下げている角度（度。上げているときは負。テスト用）。</summary>
        public float Tilt => _tilt;

        /// <summary>吊り帯のいちばん長い伸び（1 = もとの長さ。テスト用）。</summary>
        public float LongestStrap { get; private set; }

        /// <summary>部品をつなぐ（エディタの JuggernautArmsBuilder が呼ぶ）。</summary>
        public void Configure(Transform air, Transform frame, Transform rotorFront, Transform rotorRear, Transform[] discs, Renderer[] rings,
            Transform[] upStraps, Transform[] lowStraps, Renderer[] painted)
        {
            _air = air;
            _frame = frame;
            _rotorFront = rotorFront;
            _rotorRear = rotorRear;
            _discs = discs;
            _rings = rings;
            _upStraps = upStraps;
            _lowStraps = lowStraps;
            _painted = painted;
        }

        /// <summary>プレイヤーの色と、色違いの番号で塗る。</summary>
        public void Paint(int palette, Color owner)
        {
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            JuggernautColors.Fill(_block, palette, owner);
            foreach (Renderer part in _painted)
            {
                part.SetPropertyBlock(_block);
            }
            _block.Clear();
            _block.SetColor("_Color", new Color(owner.r, owner.g, owner.b, 1f));
            foreach (Renderer ring in _rings)
            {
                ring.SetPropertyBlock(_block);
            }
        }

        /// <summary>吊っている戦車の体（向きと傾きに、帯の先を合わせる。null なら機首と同じ向き）。</summary>
        public Transform Load { get; set; }

        /// <summary>吊り帯の先（部品の座標。テスト用）。</summary>
        public Vector3 LugAt(int index)
        {
            Vector3 lug = (index & 1) == 0 ? FrontLug : RearLug;
            lug.z *= (index & 2) == 0 ? 1f : -1f;
            Quaternion turn = Load != null ? Quaternion.Inverse(transform.rotation) * Load.rotation : Quaternion.identity;
            return new Vector3(0f, -LoadBelow, 0f) + turn * lug;
        }

        /// <summary>出し始め（次の Render で、動きの記憶を捨てる）。</summary>
        public void Restart() => _primed = false;

        /// <summary>at に置く。facing は向き（1 = 右）、loaded は戦車を吊っているか。</summary>
        public void Render(Vector3 at, int facing, bool loaded) => Render(at, facing, loaded, Time.deltaTime);

        /// <summary>経った時間 dt を指定して置く（エディタの撮影用）。</summary>
        public void Render(Vector3 at, int facing, bool loaded, float dt)
        {
            float heading = facing >= 0 ? TowardCamera : 180f - TowardCamera;
            if (!_primed || (dt > 0f && (at - _last).sqrMagnitude > TeleportSpeed * TeleportSpeed * dt * dt))
            {
                _primed = true;
                _last = at;
                _velocity = Vector3.zero;
                _push = Vector3.zero;
                _heading = heading;
                _tilt = 0f;
            }
            if (dt > 0f)
            {
                Vector3 velocity = (at - _last) / dt;
                Vector3 before = _velocity;
                _velocity = Vector3.Lerp(_velocity, velocity, 1f - Mathf.Exp(-14f * dt));
                _push = Vector3.Lerp(_push, (_velocity - before) / dt, 1f - Mathf.Exp(-9f * dt));
                _last = at;
                _clock += dt;
                _rotor = Mathf.Repeat(_rotor + RotorDegreesPerSecond * dt, 360f);
                _heading = Mathf.MoveTowards(_heading, heading, TurnDegreesPerSecond * dt);
                // 進む向きへ押しているときは機首を下げ、止めているときは上げる。
                float forward = (_push.x * 0.34f + _velocity.x * 0.45f) * (facing >= 0 ? 1f : -1f);
                _tilt = Mathf.Lerp(_tilt, Mathf.Clamp(forward, -MaxTilt, MaxTilt), 1f - Mathf.Exp(-10f * dt));
            }
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, _heading, 0f));

            float bob = Mathf.Sin(_clock * 2.3f) * 0.045f;
            float roll = Mathf.Sin(_clock * 1.7f + 0.6f) * 1.4f;
            _air.localPosition = new Vector3(0f, CenterY + bob, 0f);
            _air.localRotation = Quaternion.Euler(0f, 0f, -_tilt) * Quaternion.Euler(roll, 0f, 0f);
            _rotorFront.localRotation = Quaternion.Euler(0f, -_rotor, 0f);
            _rotorRear.localRotation = Quaternion.Euler(0f, _rotor + 60f, 0f);
            for (int i = 0; i < _discs.Length; i++)
            {
                _discs[i].localRotation = Quaternion.Euler(0f, _rotor * (i == 0 ? -0.33f : 0.33f), 0f);
            }

            // 吊り枠は、動きに遅れてなびく（吊っている間は、車体につながって張っている）。
            Vector3 trail = Vector3.ClampMagnitude(-_velocity * 0.022f, loaded ? 0.1f : 0.4f);
            trail.y *= 0.3f;
            trail = Quaternion.Inverse(transform.rotation) * trail;
            _frame.localPosition = new Vector3(0f, FrameY, 0f) + trail;
            _frame.localRotation = Quaternion.Euler(roll * -0.5f, 0f, loaded ? 0f : Mathf.Clamp(-trail.x * 30f, -12f, 12f));
            LongestStrap = 0f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? 1f : -1f;
                float z = (i & 2) == 0 ? 1f : -1f;
                Vector3 hook = transform.InverseTransformPoint(_air.TransformPoint(new Vector3(x * HookX, HookY - CenterY, 0f)));
                Vector3 corner = _frame.localPosition + _frame.localRotation * new Vector3(x * FrameX, 0f, z * FrameZ);
                Vector3 up = _frame.localRotation * Vector3.up * FrameEnd;
                Vector3 end = loaded ? LugAt(i)
                    : corner - up + Vector3.ClampMagnitude(new Vector3(trail.x * 1.1f, -1f, 0f), 1f) * LowLength;
                Stretch(_upStraps[i], hook, corner + up, UpLength);
                Stretch(_lowStraps[i], corner - up, end, LowLength);
            }
        }

        // 帯を a から b へ張る（網は原点から +Y へ length の長さ）。
        private void Stretch(Transform strap, Vector3 a, Vector3 b, float length)
        {
            Vector3 along = b - a;
            strap.localPosition = a;
            strap.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.right, along), along);
            float scale = along.magnitude / length;
            strap.localScale = new Vector3(1f, scale, 1f);
            LongestStrap = Mathf.Max(LongestStrap, scale);
        }
    }
}
