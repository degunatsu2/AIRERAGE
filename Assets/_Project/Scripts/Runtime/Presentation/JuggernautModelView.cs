using Airerage.Core.Combat;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using Airerage.Core.Wire;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// JUGGERNAUT の戦車の 3D モデル（docs/13 3.37。形と絵は tools/characters/juggernaut）。状態を読んで姿勢を決める:
    /// - 向き: 左右の反転ではなく、手前を通ってその場で旋回する（左右の履帯が逆に回る）。砲塔が先に回り、車体が追う。
    /// - 足回り: 走った分だけ履帯と車輪が回る（CharacterLit.shader の _Roll）。空中では惰性で回り、だんだん止まる。
    /// - 車体: 発進と停止で前後に傾き、着地とジャンプの溜めで沈む（ばね）。空中では飛ぶ向き、ワイヤーの間はロープの向きへ少し傾く。
    ///   壁に張り付いている間は、履帯を壁に付ける。
    /// - 砲: 上下の技は真上・真下へ向け、フラックの構えは照準の方向へ向ける。撃った瞬間に砲身が下がって戻り、車体が反動で揺れる。
    /// - ハッチ: HatchOpen で開ける（0 = 閉、1 = 全開）。中に人を座らせる・立たせる所は SeatPoint・StandPoint・RimPoint。中の部品は開いて
    ///   いる間だけ描く（後で操縦士を出すための用意。今は開けない）。
    /// 揺れとばねは表示だけで、状態の時刻ではなく描画の時間で動く。
    /// </summary>
    public sealed class JuggernautModelView : CharacterModelView
    {
        // 前をカメラの方へ少し向けておく角度（度。真横だと平らに見えるため）。
        private const float FrontYaw = 13f;
        private const float HullTurnSeconds = 0.2f;
        private const float TurretTurnSeconds = 0.12f;
        private const float HalfGauge = 0.48f;
        private const float RecoilLength = 0.17f;
        private const float RecoilRate = 7f;
        private const float HatchDegrees = 108f;
        private const float HatchSpeed = 5f;
        private const float WallOffset = 0.2f;
        // 真下へ撃つときの、車体の前のめりと砲の下向き（合わせて 90 度）。
        private const float DiveHullPitch = -68f;
        private const float DiveGunPitch = -22f;
        private const float GunMinPitch = -22f;

        private static readonly int PaintId = Shader.PropertyToID("_PaintColor");
        private static readonly int Paint2Id = Shader.PropertyToID("_PaintColor2");
        private static readonly int MarkId = Shader.PropertyToID("_MarkColor");
        private static readonly int IdentId = Shader.PropertyToID("_IdentColor");
        private static readonly int RimId = Shader.PropertyToID("_RimColor");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int RollId = Shader.PropertyToID("_Roll");

        [Tooltip("姿勢の軸（体の真ん中。FBX の親）")]
        [SerializeField] private Transform _pose;
        [SerializeField] private Transform _body;
        [SerializeField] private Transform _turret;
        [SerializeField] private Transform _gun;
        [SerializeField] private Transform _barrel;
        [SerializeField] private Transform _hatch;
        [SerializeField] private Transform _antenna;
        [Tooltip("中（座席・操縦桿・画面）。ハッチが閉まっている間は出さない")]
        [SerializeField] private GameObject _cabin;
        [SerializeField] private Transform _seatPoint;
        [SerializeField] private Transform _standPoint;
        [SerializeField] private Transform _rimPoint;
        [SerializeField] private Transform _muzzle;
        [Tooltip("塗る部品（履帯を除く）")]
        [SerializeField] private Renderer[] _painted = new Renderer[0];
        [SerializeField] private Renderer _rightGear;
        [SerializeField] private Renderer _leftGear;
        [Tooltip("撃った瞬間の煙・走る間の土ぼこり・排気（なくてもよい）")]
        [SerializeField] private ParticleSystem _muzzleSmoke;
        [SerializeField] private ParticleSystem _dust;
        [SerializeField] private ParticleSystem _exhaust;
        [SerializeField] private Color _paint = new Color(0.37f, 0.47f, 0.23f);
        [SerializeField] private Color _paint2 = new Color(0.22f, 0.29f, 0.155f);
        [SerializeField] private Color _mark = new Color(0.94f, 0.88f, 0.7f);

        private struct Spring
        {
            public float Value;
            public float Speed;

            public void Step(float target, float frequency, float damping, float dt)
            {
                float w = frequency * 2f * Mathf.PI;
                // 大きなフレームでも暴れないように、細かく分けて進める。
                int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 8);
                float h = Mathf.Min(dt, 0.064f) / steps;
                for (int i = 0; i < steps; i++)
                {
                    Speed += (w * w * (target - Value) - 2f * damping * w * Speed) * h;
                    Value += Speed * h;
                }
            }

            public void Reset(float value)
            {
                Value = value;
                Speed = 0f;
            }
        }

        private MaterialPropertyBlock _block;
        private Color _owner = new Color(0.25f, 0.75f, 1f);
        private int _palette;
        private Color _flash;
        private bool _colorsChanged = true;

        private bool _primed;
        private float _hullTurn;
        private float _turretTurn;
        private float _hullYaw;
        private float _rightRoll;
        private float _leftRoll;
        private float _trackSpeed;
        private float _smoothSpeed;
        private float _fallSpeed;
        private bool _wasGrounded;
        private float _airPitch;
        private float _wallShift;
        private float _gunPitch;
        private float _turretBack;
        private float _recoilAge = 10f;
        private float _hatchShown;
        private float _idleSeconds;
        private float _swayTime;
        private int _shownFlakShots;
        private int _firedSerial = -1;
        private Spring _heave;
        private Spring _rock;
        private Spring _whip;

        public override bool HandlesSweep => true;

        /// <summary>ハッチの開き（0 = 閉、1 = 全開）。操縦士を出す演出が使う。</summary>
        public float HatchOpen { get; set; }

        /// <summary>今見えているハッチの開き（HatchOpen へ追いつく途中の値）。</summary>
        public float HatchShown => _hatchShown;

        /// <summary>座席の座る面の真ん中（座った人の腰の下）。</summary>
        public Transform SeatPoint => _seatPoint;

        /// <summary>ハッチから上半身を出すときの足の裏（座席の上に立つ）。</summary>
        public Transform StandPoint => _standPoint;

        /// <summary>ハッチの縁に腰かけるときの腰の下（後ろの縁）。</summary>
        public Transform RimPoint => _rimPoint;

        /// <summary>砲口。</summary>
        public Transform Muzzle => _muzzle;

        /// <summary>砲塔が車体に対して回っている角度・砲の上向きの角度・履帯が進んだ長さ（右）・撃った回数（テスト用）。</summary>
        public float TurretYaw { get; private set; }
        public float GunPitch => _gunPitch;
        public float Rolled => _rightRoll;
        public int ShotsShown { get; private set; }

        /// <summary>設定する（ビルダー用）。</summary>
        public void Configure(Transform pose, Transform body, Transform turret, Transform gun, Transform barrel, Transform hatch, Transform antenna, GameObject cabin,
            Transform seat, Transform stand, Transform rim, Transform muzzle, Renderer[] painted, Renderer rightGear, Renderer leftGear)
        {
            _pose = pose;
            _body = body;
            _turret = turret;
            _gun = gun;
            _barrel = barrel;
            _hatch = hatch;
            _antenna = antenna;
            _cabin = cabin;
            _seatPoint = seat;
            _standPoint = stand;
            _rimPoint = rim;
            _muzzle = muzzle;
            _painted = painted;
            _rightGear = rightGear;
            _leftGear = leftGear;
        }

        public void ConfigureParticles(ParticleSystem muzzleSmoke, ParticleSystem dust, ParticleSystem exhaust)
        {
            _muzzleSmoke = muzzleSmoke;
            _dust = dust;
            _exhaust = exhaust;
        }

        private Vector3 _bodyRest;
        private Vector3 _barrelRest;
        private bool _restRead;

        private void Awake()
        {
            ReadRest();
        }

        private void OnEnable()
        {
            // 衣装を替えて出し直したときは、途中の揺れから始めない。
            _primed = false;
            _colorsChanged = true;
        }

        private void ReadRest()
        {
            if (_restRead)
            {
                return;
            }
            _restRead = true;
            _bodyRest = _body.localPosition;
            _barrelRest = _barrel.localPosition;
        }

        public override void Paint(int palette)
        {
            _palette = palette;
            _colorsChanged = true;
            ApplyColors();
        }

        public override void SetOwnerColor(Color color)
        {
            if (color != _owner)
            {
                _owner = color;
                _colorsChanged = true;
            }
        }

        /// <summary>今の塗装の色（色違いを当てた色。テスト用）。</summary>
        public Color PaintColor => CharacterPalettes.Apply(_paint, _palette);

        public override void Render(in CharacterState state, CombatTuning combat, SkillTuning skills, float sweepDegrees, Color flash)
        {
            ReadRest();
            float dt = Time.deltaTime;
            bool stopped = state.Combat.HitstopTicksLeft > 0;
            if (!_primed)
            {
                Prime(state);
            }
            float facing = state.Facing < 0 ? -1f : 1f;
            StepTurn(facing, stopped ? 0f : dt, out float turnedDegrees);
            StepGears(state, facing, turnedDegrees, stopped ? 0f : dt);
            StepShots(state, combat);
            StepHull(state, facing, stopped ? 0f : dt);
            StepGun(state, combat, facing, sweepDegrees, stopped ? 0f : dt);
            StepHatch(dt);
            Pose(state, facing, stopped);
            EmitParticles(state, facing);
            if (flash != _flash)
            {
                _flash = flash;
                _colorsChanged = true;
            }
            ApplyColors();
        }

        private void Prime(in CharacterState state)
        {
            _primed = true;
            _hullTurn = _turretTurn = state.Facing < 0 ? 1f : 0f;
            _hullYaw = YawAt(_hullTurn);
            _trackSpeed = _smoothSpeed = 0f;
            _wasGrounded = state.Grounded;
            _airPitch = _wallShift = _gunPitch = _turretBack = 0f;
            _recoilAge = 10f;
            _shownFlakShots = state.Combat.FlakShotCount;
            _firedSerial = state.Combat.AttackSerial;
            _heave.Reset(0f);
            _rock.Reset(0f);
            _whip.Reset(0f);
        }

        // 0 = 右向き、1 = 左向き。間はカメラの方を向いて通る。
        private static float YawAt(float turn)
        {
            float t = Mathf.Clamp01(turn);
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(FrontYaw, 180f - FrontYaw, t);
        }

        private void StepTurn(float facing, float dt, out float turnedDegrees)
        {
            float target = facing < 0f ? 1f : 0f;
            _turretTurn = Mathf.MoveTowards(_turretTurn, target, dt / TurretTurnSeconds);
            _hullTurn = Mathf.MoveTowards(_hullTurn, target, dt / HullTurnSeconds);
            float yaw = YawAt(_hullTurn);
            turnedDegrees = yaw - _hullYaw;
            _hullYaw = yaw;
        }

        private void StepGears(in CharacterState state, float facing, float turnedDegrees, float dt)
        {
            bool onWall = state.WallSide != 0;
            float forward = state.Velocity.X * facing;
            if (state.Grounded)
            {
                _trackSpeed = Mathf.Lerp(_trackSpeed, forward, 1f - Mathf.Exp(-22f * dt));
            }
            else if (onWall)
            {
                // 壁では、ずり落ちる・登る速さで回る（前が上）。
                _trackSpeed = Mathf.Lerp(_trackSpeed, state.Velocity.Y * (state.WallSide * facing), 1f - Mathf.Exp(-22f * dt));
            }
            else
            {
                _trackSpeed *= Mathf.Exp(-1.3f * dt);
            }
            float turned = turnedDegrees * Mathf.Deg2Rad * HalfGauge;
            _rightRoll = Mathf.Repeat(_rightRoll + _trackSpeed * dt - turned, 1000f);
            _leftRoll = Mathf.Repeat(_leftRoll + _trackSpeed * dt + turned, 1000f);
        }

        // 撃った瞬間（空中の横・上・下の判定の始まり、フラックの砲弾）を見つけて、反動を付ける。
        private void StepShots(in CharacterState state, CombatTuning combat)
        {
            CombatState c = state.Combat;
            if (c.FlakShotCount > _shownFlakShots)
            {
                Fire(1f);
            }
            _shownFlakShots = c.FlakShotCount;
            if (state.Action.Kind != ActionKind.Attack || c.AttackSerial == _firedSerial || combat == null)
            {
                return;
            }
            AttackData attack = combat.Get(state.Action.Attack);
            switch (state.Action.Attack)
            {
                case AttackSlot.AirUp:
                case AttackSlot.AirDown:
                    if (attack.Hits.Length > 0 && state.Action.Ticks >= attack.Hits[0].StartTick)
                    {
                        _firedSerial = c.AttackSerial;
                        Fire(1.2f);
                    }
                    break;
                case AttackSlot.AirSide:
                    if (state.Action.Ticks >= attack.EffectTick)
                    {
                        _firedSerial = c.AttackSerial;
                        Fire(1.2f);
                    }
                    break;
            }
        }

        private void Fire(float strength)
        {
            ShotsShown++;
            _recoilAge = 0f;
            // 上へ撃つほど車体は沈み、前へ撃つほど鼻先が上がる。
            float up = Mathf.Sin(_gunPitch * Mathf.Deg2Rad);
            _heave.Speed -= 1.1f * strength * Mathf.Max(0f, up);
            _rock.Speed += 150f * strength * (1f - Mathf.Abs(up));
            _whip.Speed += 500f * strength;
            if (_muzzleSmoke != null)
            {
                _muzzleSmoke.Emit(14);
            }
        }

        private void StepHull(in CharacterState state, float facing, float dt)
        {
            float forward = state.Velocity.X * facing;
            _smoothSpeed = Mathf.Lerp(_smoothSpeed, state.Grounded ? forward : _smoothSpeed, 1f - Mathf.Exp(-7f * dt));
            float lean = state.Grounded ? Mathf.Clamp((forward - _smoothSpeed) * 0.75f, -7f, 7f) : 0f;
            if (state.Grounded && !_wasGrounded)
            {
                // 着地: 落ちてきた速さだけ沈む。
                float hit = Mathf.Clamp(-_fallSpeed, 0f, 24f);
                _heave.Speed -= hit * 0.075f;
                _rock.Speed -= hit * 3f;
            }
            _wasGrounded = state.Grounded;
            _fallSpeed = state.Velocity.Y;
            float sink = state.JumpSquatTicksLeft > 0 ? -0.075f : state.Action.Kind == ActionKind.Guard ? -0.055f : state.Grounded ? 0f : 0.02f;
            _heave.Step(sink, 4.2f, 0.42f, dt);
            _heave.Value = Mathf.Clamp(_heave.Value, -0.1f, 0.05f);
            _rock.Step(lean, 3.2f, 0.34f, dt);
            _whip.Step(-_rock.Value * 1.6f - lean, 2.6f, 0.14f, dt);
            _swayTime += dt * Mathf.Lerp(7f, 16f, Mathf.Clamp01(Mathf.Abs(forward) / 12f));

            float pitch = AirPitch(state, facing, out float shift);
            float rate = 1f - Mathf.Exp(-(state.Action.Kind == ActionKind.Attack ? 20f : 11f) * dt);
            _airPitch = Mathf.LerpAngle(_airPitch, pitch, rate);
            _wallShift = Mathf.Lerp(_wallShift, shift, 1f - Mathf.Exp(-18f * dt));
        }

        // 車体ごとの傾き（度。鼻先が上がる向きが正）。壁に張り付いている間は、履帯を壁に付けるための横のずれ（m）も返す。
        private float AirPitch(in CharacterState state, float facing, out float shift)
        {
            shift = 0f;
            CombatState c = state.Combat;
            if (c.IsAway)
            {
                return 5f * Mathf.Sin(Time.time * 2.6f) - 5f;
            }
            if (state.WallSide != 0)
            {
                shift = -WallOffset * state.WallSide;
                return state.WallSide * facing > 0f ? 90f : -90f;
            }
            if (state.OnLadder)
            {
                return 62f;
            }
            if (state.Grounded)
            {
                return 0f;
            }
            if (state.Action.Kind == ActionKind.Hitstun)
            {
                return Mathf.Clamp(-state.Velocity.X * facing * 1.4f, -35f, 35f) + 9f * Mathf.Sin(Time.time * 17f);
            }
            if (state.Action.Kind == ActionKind.Attack)
            {
                switch (state.Action.Attack)
                {
                    case AttackSlot.AirDown: return DiveHullPitch * Hold(state.Action.Ticks, 11, 26, 46);
                    case AttackSlot.AirUp: return 8f * Hold(state.Action.Ticks, 11, 26, 46);
                    case AttackSlot.AirNeutral: return 0f;
                }
            }
            if (state.Wire.Phase == WirePhase.Attached)
            {
                Vector2 rope = new Vector2(state.Wire.Anchor.X - state.Position.X, state.Wire.Anchor.Y - state.Position.Y);
                float angle = Mathf.Atan2(rope.y, Mathf.Max(0.001f, Mathf.Abs(rope.x))) * Mathf.Rad2Deg;
                return Mathf.Clamp(angle * 0.45f, -20f, 38f);
            }
            float climb = Mathf.Atan2(state.Velocity.Y, Mathf.Max(7f, Mathf.Abs(state.Velocity.X))) * Mathf.Rad2Deg;
            return Mathf.Clamp(climb * 0.3f, -16f, 16f);
        }

        // 技の経過 ticks での入り具合（0 → up で 1 → keep まで 1 → back で 0）。
        private static float Hold(int ticks, int up, int keep, int back)
        {
            float t = ticks < up ? ticks / (float)up : ticks < keep ? 1f : 1f - Mathf.Clamp01((ticks - keep) / (float)(back - keep));
            return t * t * (3f - 2f * t);
        }

        private void StepGun(in CharacterState state, CombatTuning combat, float facing, float sweepDegrees, float dt)
        {
            float pitch = 0f;
            bool back = false;
            bool busy = state.Action.Kind != ActionKind.Free || state.Combat.FlakStance || Mathf.Abs(state.Velocity.X) > 0.5f || !state.Grounded;
            _idleSeconds = busy ? 0f : _idleSeconds + dt;
            float look = 0f;
            if (state.Combat.FlakStance)
            {
                Vector2 aim = new Vector2(state.Combat.SkillAim.X, state.Combat.SkillAim.Y);
                if (aim.sqrMagnitude < 0.01f)
                {
                    aim = new Vector2(facing, 1f);
                }
                back = aim.x * facing < -0.05f;
                pitch = Mathf.Clamp(Mathf.Atan2(aim.y, Mathf.Abs(aim.x)) * Mathf.Rad2Deg, GunMinPitch, 90f);
            }
            else if (state.Action.Kind == ActionKind.Attack && state.Action.Attack == AttackSlot.AirUp)
            {
                pitch = 82f * Hold(state.Action.Ticks, 11, 26, 46);
            }
            else if (state.Action.Kind == ActionKind.Attack && state.Action.Attack == AttackSlot.AirDown)
            {
                pitch = DiveGunPitch * Hold(state.Action.Ticks, 11, 26, 46);
            }
            else if (state.Action.Kind == ActionKind.Guard)
            {
                pitch = 6f;
            }
            else if (_idleSeconds > 1.5f)
            {
                // 止まっている間は、砲塔がゆっくり辺りを見回す。
                float ease = Mathf.Clamp01((_idleSeconds - 1.5f) * 0.6f);
                look = Mathf.Sin((_idleSeconds - 1.5f) * 0.8f) * 9f * ease;
                pitch = Mathf.Sin((_idleSeconds - 1.5f) * 0.53f) * 3f * ease;
            }
            _gunPitch = Mathf.Lerp(_gunPitch, pitch, 1f - Mathf.Exp(-20f * dt));
            _turretBack = Mathf.MoveTowards(_turretBack, back ? 1f : 0f, dt / 0.16f);
            float b = _turretBack * _turretBack * (3f - 2f * _turretBack);
            // 後ろへ向けるときも、カメラの側を通って回る（右向きなら時計回り）。
            float backYaw = facing > 0f ? Mathf.Lerp(0f, 180f - 2f * FrontYaw, b) : Mathf.Lerp(0f, -(180f - 2f * FrontYaw), b);
            TurretYaw = YawAt(_turretTurn) - _hullYaw + backYaw + sweepDegrees * facing + look;
            _recoilAge += dt;
        }

        private void StepHatch(float dt)
        {
            _hatchShown = Mathf.MoveTowards(_hatchShown, Mathf.Clamp01(HatchOpen), HatchSpeed * dt);
            bool open = _hatchShown > 0.01f;
            if (_cabin != null && _cabin.activeSelf != open)
            {
                _cabin.SetActive(open);
            }
        }

        private void Pose(in CharacterState state, float facing, bool stopped)
        {
            Vector3 shake = Vector3.zero;
            if (stopped && state.Action.Kind == ActionKind.Hitstun)
            {
                shake = new Vector3(Mathf.Sin(Time.time * 95f), Mathf.Cos(Time.time * 83f), 0f) * 0.045f;
            }
            _pose.localPosition = new Vector3(_wallShift, 0f, 0f) + shake;
            _pose.localRotation = Quaternion.Euler(0f, _hullYaw, 0f) * Quaternion.Euler(0f, 0f, _airPitch);
            // 走る間と停まっている間のエンジンの震え。
            float rumble = 0.0045f * Mathf.Sin(_swayTime * 5.1f);
            _body.localPosition = _bodyRest + new Vector3(0f, _heave.Value + rumble, 0f);
            _body.localRotation = Quaternion.Euler(0f, 0f, _rock.Value);
            _turret.localRotation = Quaternion.Euler(0f, TurretYaw, 0f);
            _gun.localRotation = Quaternion.Euler(0f, 0f, _gunPitch);
            float kick = _recoilAge < 0.03f ? _recoilAge / 0.03f : Mathf.Exp(-(_recoilAge - 0.03f) * RecoilRate);
            _barrel.localPosition = _barrelRest + new Vector3(-RecoilLength * kick, 0f, 0f);
            float open = _hatchShown * _hatchShown * (3f - 2f * _hatchShown);
            // 走る揺れで、閉まったふたが少しだけ跳ねる。
            float rattle = Mathf.Max(0f, _heave.Speed) * 1.4f;
            _hatch.localRotation = Quaternion.Euler(0f, 0f, open * HatchDegrees + (open > 0f ? 0f : Mathf.Min(rattle, 3f)));
            float flutter = 10f * Mathf.Sin(_swayTime * 1.7f) * Mathf.Clamp01(0.25f + Mathf.Abs(_trackSpeed) * 0.08f);
            _antenna.localRotation = Quaternion.Euler(0f, flutter, Mathf.Clamp(_whip.Value, -38f, 38f));
        }

        private void EmitParticles(in CharacterState state, float facing)
        {
            if (_dust != null)
            {
                ParticleSystem.EmissionModule emission = _dust.emission;
                float speed = state.Grounded ? Mathf.Abs(state.Velocity.X) : 0f;
                emission.rateOverTime = speed > 3f ? speed * 2.2f : 0f;
            }
            if (_exhaust != null)
            {
                ParticleSystem.EmissionModule emission = _exhaust.emission;
                emission.rateOverTime = 5f + Mathf.Min(14f, Mathf.Abs(_trackSpeed));
            }
        }

        private void ApplyColors()
        {
            if (_block == null)
            {
                _block = new MaterialPropertyBlock();
            }
            if (_colorsChanged)
            {
                _colorsChanged = false;
                _block.Clear();
                FillColors(_block);
                foreach (Renderer part in _painted)
                {
                    if (part != null)
                    {
                        part.SetPropertyBlock(_block);
                    }
                }
            }
            SetGear(_rightGear, _rightRoll);
            SetGear(_leftGear, _leftRoll);
        }

        private void SetGear(Renderer gear, float roll)
        {
            if (gear == null)
            {
                return;
            }
            _block.Clear();
            FillColors(_block);
            _block.SetFloat(RollId, roll);
            gear.SetPropertyBlock(_block);
        }

        private void FillColors(MaterialPropertyBlock block)
        {
            block.SetColor(PaintId, CharacterPalettes.Apply(_paint, _palette));
            block.SetColor(Paint2Id, CharacterPalettes.Apply(_paint2, _palette));
            block.SetColor(MarkId, CharacterPalettes.Apply(_mark, _palette));
            block.SetColor(IdentId, _owner);
            block.SetColor(RimId, Color.Lerp(Color.white, _owner, 0.75f));
            block.SetFloat(FlashId, _flash.a);
            block.SetColor(FlashColorId, new Color(_flash.r, _flash.g, _flash.b));
        }
    }
}
