using System;
using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Items;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using Airerage.Core.Wire;
using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>技の動きの出し方。</summary>
    public enum HumanoidMoveStyle
    {
        /// <summary>体全体で出す。</summary>
        Full,

        /// <summary>立ち止まっていれば体全体で、走っているときと空中では上半身だけで出す（脚は走り・空中の姿勢のまま）。</summary>
        Upper,

        /// <summary>Upper と同じで、腕を照準の方向へ向ける。</summary>
        Aimed,

        /// <summary>走り続ける技（Clip が走り出し、Follow が繰り返す走り）。</summary>
        Dash,
    }

    /// <summary>技 1 つの動き。</summary>
    [Serializable]
    public sealed class HumanoidMove
    {
        [Tooltip("どの技か")]
        public AttackSlot Slot;

        [Tooltip("効果中にもう一度出した技か（STORM RUNNER の突風など）")]
        public bool Recast;

        public HumanoidMoveStyle Style;

        [Tooltip("動きの名前")]
        public string Clip;

        [Tooltip("続きの動き。Dash なら繰り返す走り、ほかの技なら出している間に着地したときの動き（なければ空）")]
        public string Follow;
    }

    /// <summary>状態だけでは分からない、まわりの様子（表示する側が渡す）。</summary>
    public struct HumanoidSurroundings
    {
        /// <summary>コイルガンの中か（握られている間だけ意味がある。false なら悪魔の手）。</summary>
        public bool InCoil;

        /// <summary>地面で流される速さ（m/s。ベルトコンベアと横風。右が正）。運ばれているだけなら走らない。</summary>
        public float Drift;
    }

    /// <summary>
    /// 人型のキャラクターの姿勢を、試合の状態から決める（docs/27 12 章）。状態を読むだけで、書き換えない。骨には触らない（HumanoidModelView が動かす）。
    /// 1. 状態から動きとコマを選ぶ。攻撃のコマは技のデータの発生・持続・全体の長さに合わせて伸び縮みさせるので、判定が出る瞬間に蹴りが伸びきる。
    /// 2. 投げる・狙う・使うは、走りや空中の姿勢の上半身だけに重ねる。
    /// 3. 動きが切り替わったら、直前に見せていた姿勢との差を数コマで 0 にする。新しい動きは初めから本来の速さで進むので、反応が遅れない。
    /// 4. 技にアニメ調（コマ打ち）の動きがあれば（名前の終わりが HumanoidMotion.AnimeTail）、それを見せる。絵は 1 枚ずつ、つながずに切り替える（docs/26 8.8）。
    /// 時計は試合のティック。一時停止・スロー再生・リプレイの早送りに合わせて、動きも同じ速さになる。
    /// </summary>
    public sealed class HumanoidAnimator
    {
        private enum Act : byte
        {
            Ground, Rest, Skid, Stop, Land, Air, Flip, WallJump, Wall, Climb, Swim, Drown, Hang, Guard, Attack, Slam, Dash, Hit, Fly, FlyFront, Stun, Caught, Ball,
        }

        private enum Over : byte
        {
            None, Wire, Hold, Skill, Item, Cast,
        }

        // これより長く飛んだら（リプレイで場面を移ったときなど）、つながずに切り替える（秒）。
        private const double SnapSeconds = 0.5;
        private const float MaxStep = 6f;                   // 1 回に進めるコマの上限

        // 地上。走りの割合は、この速さの間で 0 → 1（m/s）。
        private const float RunFrom = 0.4f;
        private const float RunTo = 5.5f;
        private const float SkidSpeed = 1.2f;
        private const float LandSpeed = 7f;                 // これより速く落ちて着地したら、膝で受ける（走っていれば走り続ける）
        private const float StopGain = -0.6f;               // 1 ティックにこれより遅くなったら、止まる動き（m/s）
        private const float RestAfter = 420f;               // 立ったままこれだけたったら、伸びや準備運動をする（コマ）

        // 速く動くときに体を倒す角度（度）と、効き始める速さ・最大になる速さ（m/s）。
        private const float AirLean = 30f;
        private const float RunLean = 12f;

        // 上へ狙う技でも、手前の腕は胸からこれ以上は上げない（度。上げると顔が隠れる）。奥の腕が照準の向きを指す。
        private const float NearArmRaise = 8f;

        private readonly HumanoidMotion _motion;
        private readonly IReadOnlyList<HumanoidMove> _moves;
        private readonly float _scale;
        private readonly ItemTuning _items = new ItemTuning();
        private readonly HumanoidPose _target;
        private readonly HumanoidPose _scratch;
        private readonly HumanoidPose _offset;
        private readonly bool[] _upper;
        private readonly string[] _rests;    // 長く待っているときの動き。順に見せる（rest・rest2・rest3…。あるだけ）
        private readonly int _hips, _spine, _chest, _upperChest, _neck, _head;
        private readonly int[] _shoulders = new int[2];
        private readonly int[] _arms = new int[2];

        private bool _primed;
        private double _clock;
        private int _tick;
        private CharacterState _last;
        private Act _act;
        private Over _over;
        private int _facing = 1;
        private int _serial, _overSerial;
        private bool _anime;             // 今の技をアニメ調の動きで見せるか（技の途中では切り替えない）
        private bool _overAnime;         // 上半身に重ねている技を、アニメ調の動きで見せるか
        private float _heldStep;         // コマ打ちの同じ絵を見せている間にたまった、髪を進めるコマ
        private float _time;             // 今の動きを始めてからのコマ
        private float _overTime;
        private bool _overFull;
        private Act _shot;               // 1 回だけの動き（着地・空中ジャンプなど）。Ground なら何もない
        private float _shotTime;
        private int _shotCount;
        private int _restIndex = -1;
        private float _idlePhase, _runPhase, _climbPhase, _still;
        private float _lastY;
        private float _lean, _flyRoll;
        private bool _inWater;
        private bool _struck;            // 今の攻撃の判定が、もう出たか
        private int _shownItem;          // 使う動きをもう見せたアイテムの番号（ItemBag.UseCount）
        private int _dashSerial = -1;    // 走り出しを見せ終わった攻撃の番号
        private float _easeTime, _easeLength, _offsetYaw, _offsetRoll;

        public HumanoidAnimator(HumanoidMotion motion, IReadOnlyList<HumanoidMove> moves, float scale)
        {
            _motion = motion ?? throw new ArgumentNullException(nameof(motion));
            _moves = moves ?? throw new ArgumentNullException(nameof(moves));
            _scale = scale;
            int count = motion.Bones.Length;
            Shown = new HumanoidPose(count);
            _target = new HumanoidPose(count);
            _scratch = new HumanoidPose(count);
            _offset = new HumanoidPose(count);
            _upper = new bool[count];
            for (int i = 0; i < count; i++)
            {
                string bone = motion.Bones[i];
                _upper[i] = bone != "Hips" && !bone.StartsWith("UpperLeg", StringComparison.Ordinal) && !bone.StartsWith("LowerLeg", StringComparison.Ordinal)
                    && !bone.StartsWith("Foot", StringComparison.Ordinal) && !bone.StartsWith("Toes", StringComparison.Ordinal);
            }
            var rests = new List<string>();
            for (string name = "rest"; motion.Has(name); name = "rest" + (rests.Count + 1))
            {
                rests.Add(name);
            }
            _rests = rests.ToArray();
            _hips = Need("Hips");
            _spine = Need("Spine");
            _chest = Need("Chest");
            _upperChest = Need("UpperChest");
            _neck = Need("Neck");
            _head = Need("Head");
            for (int side = 0; side < 2; side++)
            {
                string tail = side == 0 ? ".L" : ".R";
                _shoulders[side] = Need("Shoulder" + tail);
                _arms[side] = Need("UpperArm" + tail);
            }
        }

        /// <summary>見せる姿勢（左向きなら、もう左右を入れ替えてある）。</summary>
        public HumanoidPose Shown { get; }

        /// <summary>モデルの向き（度。Y 軸のまわり。90 = 右、180 = カメラ、270 = 左）。</summary>
        public float Yaw { get; private set; } = 90f;

        /// <summary>見た目の向き（+1 = 右、−1 = 左）。後ろへ狙って投げるときなどは、状態の向きと違う。</summary>
        public int Facing => _facing;

        /// <summary>今の表情（決めていなければ null）。</summary>
        public HumanoidMotion.Face Face { get; private set; }

        /// <summary>画面の中でずらす量（m。攻撃を受けた瞬間の震えと、ための震え）。</summary>
        public Vector2 Shake { get; private set; }

        /// <summary>ワイヤーを手で持っているか（どちらの手かは、ワイヤーの向きで変わる）。</summary>
        public bool HoldsWire { get; private set; }

        /// <summary>ワイヤーが伸びていく向き（世界。長さ 1。ワイヤーを持っていなければ 0）。</summary>
        public Vector2 WireDirection { get; private set; }

        /// <summary>この更新で、つながずに切り替えたか（髪の揺れも置き直す）。</summary>
        public bool Snapped { get; private set; }

        /// <summary>この更新で進んだコマ（1 コマ = 1/60 秒。止まっていれば 0）。</summary>
        public float Step { get; private set; }

        /// <summary>髪を進めるコマ。コマ打ちの動きでは、絵が変わったときにまとめて進む（1 枚の絵の中で、髪だけが動かないようにする）。</summary>
        public float HairStep { get; private set; }

        /// <summary>コマ打ちの動きの、今見せている絵（なめらかな動きを見せている間は null）。</summary>
        public HumanoidMotion.Cell Cell { get; private set; }

        /// <summary>この更新で、コマ打ちの絵が変わったか（コマ打ちの動きが始まったとき・終わったときも true）。</summary>
        public bool CellChanged { get; private set; }

        /// <summary>今の動きの名前と、上半身に重ねている動きの名前（なければ空。テストとデバッグに使う）。</summary>
        public string Clip { get; private set; } = string.Empty;
        public string OverClip { get; private set; } = string.Empty;

        /// <summary>今の動きのコマ（テストとデバッグに使う）。</summary>
        public float Frame { get; private set; }
        public float OverFrame { get; private set; }

        /// <summary>次の更新を、つながずに始める。</summary>
        public void Reset()
        {
            _primed = false;
        }

        /// <summary>
        /// 試合の外（キャラクター選択など）で、決めた動き clip のコマ frame を見せる。yaw は体の向き（90 = 右、180 = カメラの方）、step は前から進んだコマ、
        /// starts なら動きの始まり（直前の姿勢から easeFrames コマでつなぐ）。
        /// </summary>
        public void Present(string clip, float frame, float yaw, float step, bool starts, float easeFrames)
        {
            Snapped = !_primed;
            Step = Snapped ? 0f : step;
            Shake = Vector2.zero;
            HoldsWire = false;
            WireDirection = Vector2.zero;
            OverClip = string.Empty;
            HumanoidMotion.Cell shown = Cell;
            Play(clip, frame);
            Hold(shown, starts);
            Ease(yaw, step, Snapped, starts, easeFrames);
            _primed = true;
        }

        /// <param name="alpha">前のティックと今のティックの間の割合。</param>
        /// <param name="clock">見せる時刻（秒。試合のティックから作る）。</param>
        /// <param name="tick">今のティックの番号（新しいティックになったかを見る）。</param>
        public void Update(in CharacterState previous, in CharacterState current, float alpha, double clock, int tick, CombatTuning combat, SkillTuning skills,
            in HumanoidSurroundings around)
        {
            double passed = clock - _clock;
            Snapped = !_primed || passed < -0.05 || passed > SnapSeconds;
            float frames = Snapped ? 0f : Mathf.Clamp((float)passed * 60f, 0f, MaxStep);
            _clock = clock;
            if (Snapped)
            {
                Prime(current);
            }
            CombatState c = current.Combat;
            if (c.IsFrozen && !Snapped && current.Action.Kind != ActionKind.Hitstun)
            {
                // 凍っている: 凍ったときの姿勢のまま。
                Step = HairStep = 0f;
                CellChanged = false;
                Shake = Vector2.zero;
                _last = current;
                _tick = tick;
                return;
            }
            bool stopped = c.HitstopTicksLeft > 0;
            if (tick != _tick)
            {
                Watch(previous, current, around);
                _last = current;
                _tick = tick;
            }
            bool hurt = stopped && current.Action.Kind == ActionKind.Hitstun;
            float step = stopped && !hurt ? 0f : frames;
            Step = stopped ? 0f : frames;

            // 選ぶ
            HumanoidMove move = current.Action.Kind == ActionKind.Attack ? MoveOf(current.Action) : null;
            Act act = Choose(previous, current, move, around);
            Over over = ChooseOver(current, move, act);
            if (over != Over.None && (act == Act.Swim || act == Act.Flip || act == Act.WallJump))
            {
                act = Act.Air;                  // 腰が大きく回っている動きには重ねない（背中がねじれる）
            }
            Vector2 aim = AimOf(current, over);
            int facing = FacingOf(current, move, over, aim, act);
            int serial = SerialOf(current, act);
            int overSerial = over == Over.Skill ? c.AttackSerial : over == Over.Item || over == Over.Cast ? current.Items.UseCount : 0;
            bool overStarts = Snapped || over != _over || overSerial != _overSerial;
            // 立ち止まって始めたら、地面にいる間は体全体で（反動で滑っても、足は踏ん張ったまま）。走りながら・空中で始めたら上半身だけ。
            bool full = overStarts ? over > Over.Hold && act < Act.Air && Mathf.Abs(current.Velocity.X - around.Drift) < 3f : _overFull && current.Grounded;
            bool starts = Snapped || act != _act || serial != _serial;
            bool turned = facing != _facing;
            bool changed = starts || overStarts || full != _overFull || turned;
            _overTime = overStarts ? 0f : _overTime + step;
            _time = starts ? 0f : _time + step;
            if (starts)
            {
                _anime = current.Action.Kind == ActionKind.Attack && MotionSettings.Anime;
            }
            if (overStarts)
            {
                _overAnime = over == Over.Skill && MotionSettings.Anime;
            }
            float ease = changed ? EaseFrames(act, over, turned, Mathf.Abs(current.Velocity.X - around.Drift) < RunFrom) : 0f;
            _overFull = full;

            // 作る
            float y = Mathf.Lerp(previous.Position.Y, current.Position.Y, alpha);
            float climbed = Snapped ? 0f : y - _lastY;
            _lastY = y;
            float ticks = ActionTicks(previous, current, alpha);
            HumanoidMotion.Cell shown = Cell;
            Pose(act, previous, current, alpha, step, climbed, ticks, move, combat, skills, around, facing);
            OverClip = string.Empty;
            HoldsWire = act == Act.Hang || over == Over.Wire;
            WireDirection = act == Act.Hang ? ToWire(current).normalized : over == Over.Wire ? aim.normalized : Vector2.zero;
            if (over != Over.None)
            {
                AddUpper(over, current, ticks, move, combat, skills, aim, facing);
            }
            Hold(shown, starts || overStarts || turned);
            if (Cell != null)
            {
                ease = 0f;                      // コマ打ちの動きは、前の姿勢とつながずに、1 枚目の絵へ切り替える
            }
            if (facing < 0)
            {
                _target.Mirror(_motion.Opposite);
            }
            Ease(facing > 0 ? 90f + _target.Turn : 270f - _target.Turn, step, Snapped, changed, ease);
            Shake = ShakeOf(current, hurt);

            _act = act;
            _over = over;
            _facing = facing;
            _serial = serial;
            _overSerial = overSerial;
            _primed = true;
        }

        // ---------------------------------------------------------------- 選ぶ

        private void Prime(in CharacterState s)
        {
            _last = s;
            _shot = Act.Ground;
            _time = _overTime = _still = 0f;
            _lean = 0f;
            _flyRoll = 0f;
            _inWater = false;
            _shownItem = s.Items.UseCount;
            _dashSerial = -1;
            _facing = s.Facing < 0 ? -1 : 1;
            _easeLength = 0f;
            _easeTime = 0f;
            _tick = int.MinValue;
        }

        // 新しいティックで起きたこと（空中ジャンプ・着地・止まる）を見つけて、1 回だけの動きを始める。
        private void Watch(in CharacterState previous, in CharacterState s, in HumanoidSurroundings around)
        {
            if (s.Combat.WaterTicksLeft <= 0)
            {
                _inWater = false;
            }
            else if (s.Combat.HitstopTicksLeft <= 0)
            {
                // 水の中にいる間だけ、息の残りが変わる。
                _inWater = s.Combat.WaterTicksLeft != previous.Combat.WaterTicksLeft;
            }
            float along = (s.Velocity.X - around.Drift) * s.Facing;
            if (s.AirJumpsUsed > _last.AirJumpsUsed || s.JumpPadCount != _last.JumpPadCount)
            {
                Shoot(Act.Flip);
            }
            else if (s.WallJumpCount != _last.WallJumpCount)
            {
                Shoot(Act.WallJump);
            }
            else if (s.Grounded && !_last.Grounded && _last.Velocity.Y < -LandSpeed && Mathf.Abs(along) < RunTo)
            {
                Shoot(Act.Land);
            }
            else if (s.Grounded && previous.Grounded && s.Action.IsFree && along > 1f && _shot != Act.Stop
                && (s.Velocity.X - previous.Velocity.X) * s.Facing < StopGain)
            {
                Shoot(Act.Stop);
            }
            else if (_shot != Act.Ground)
            {
                bool ground = _shot < Act.Air;
                float gain = (s.Velocity.X - previous.Velocity.X) * s.Facing;
                // 地上の動きは、足が離れるか走り出すかしたらやめる。空中の動きは、着地したらやめる。
                if (ground != s.Grounded || (ground && gain > 0.1f && along > 0.5f) || (_shot == Act.Rest && Mathf.Abs(along) > RunFrom))
                {
                    _shot = Act.Ground;
                }
            }
        }

        private void Shoot(Act shot)
        {
            _shot = shot;
            _shotTime = 0f;
            _shotCount++;
        }

        private HumanoidMove MoveOf(in ActionState action)
        {
            HumanoidMove found = null;
            for (int i = 0; i < _moves.Count; i++)
            {
                HumanoidMove move = _moves[i];
                if (move.Slot == action.Attack && (move.Recast == action.Recast || (found == null && !move.Recast)))
                {
                    found = move;
                }
            }
            return found;
        }

        private Act Choose(in CharacterState previous, in CharacterState s, HumanoidMove move, in HumanoidSurroundings around)
        {
            CombatState c = s.Combat;
            if (c.IsCaptured)
            {
                return around.InCoil ? Act.Ball : Act.Caught;
            }
            if (c.IsDrowning)
            {
                return Act.Drown;
            }
            if (c.IsStunned)
            {
                return Act.Stun;
            }
            if (c.CreamStickTicksLeft > 0)
            {
                return Act.Caught;
            }
            switch (s.Action.Kind)
            {
                case ActionKind.Hitstun:
                    if (c.HitstopTicksLeft > 0)
                    {
                        return Act.Hit;
                    }
                    if (_act == Act.Fly || _act == Act.FlyFront)
                    {
                        return _act;
                    }
                    return s.Velocity.X * s.Facing > 1f ? Act.FlyFront : Act.Fly;
                case ActionKind.Guard:
                    return Act.Guard;
                case ActionKind.Attack when move != null && move.Style == HumanoidMoveStyle.Dash:
                    return s.Action.TurnTicksLeft > 0 ? Act.Skid : Act.Dash;
                case ActionKind.Attack when move != null && move.Style == HumanoidMoveStyle.Full:
                    // 着地の動きがある技は、出しきった後に足が着いたら切り替える（着地の動きを始めたら、終わりまで続ける）。
                    return !string.IsNullOrEmpty(move.Follow) && (_act == Act.Slam || (s.Grounded && _act == Act.Attack && _struck)) ? Act.Slam : Act.Attack;
            }
            if (s.OnLadder)
            {
                return Act.Climb;
            }
            if (s.WallSide != 0)
            {
                return Act.Wall;
            }
            if (!s.Grounded)
            {
                return s.Wire.Phase == WirePhase.Attached ? Act.Hang
                    : _inWater ? Act.Swim
                    : _shot == Act.Flip || _shot == Act.WallJump ? _shot : Act.Air;
            }
            float along = (s.Velocity.X - around.Drift) * s.Facing;
            float gain = (s.Velocity.X - previous.Velocity.X) * s.Facing;
            if (along < -SkidSpeed && s.Action.IsFree && (gain > 0.01f || _act == Act.Skid))
            {
                return Act.Skid;
            }
            return _shot < Act.Air ? _shot : Act.Ground;
        }

        private Over ChooseOver(in CharacterState s, HumanoidMove move, Act act)
        {
            if (act == Act.Attack || act == Act.Slam || act == Act.Dash || act >= Act.Hit || act == Act.Guard || act == Act.Drown || act == Act.Climb)
            {
                return Over.None;
            }
            if (s.Action.Kind == ActionKind.Attack)
            {
                return move != null ? Over.Skill : Over.None;
            }
            if (s.Combat.HeistTicks > 0 || (s.Items.Acting && ItemRules.TryGetCast(s, _items, out _, out _)))
            {
                return Over.Cast;
            }
            if (s.Items.UseCount != _shownItem || (_over == Over.Item && _overTime < _motion["item"].Length))
            {
                return Over.Item;               // すぐに終わるアイテムも、使う動きは終わりまで見せる
            }
            if (s.Combat.Holding || ItemRules.AimsWithCursor(s))
            {
                return Over.Hold;
            }
            if (s.Wire.Phase == WirePhase.Firing || s.Wire.Phase == WirePhase.Retracting || (s.Wire.Phase == WirePhase.Attached && act != Act.Hang))
            {
                return Over.Wire;
            }
            return Over.None;
        }

        // 狙っている向き（世界の向き。なければ 0）。
        private static Vector2 AimOf(in CharacterState s, Over over)
        {
            switch (over)
            {
                case Over.Wire when s.Wire.Phase == WirePhase.Firing:
                    return new Vector2(s.Wire.HookDirection.X, s.Wire.HookDirection.Y);
                case Over.Wire when s.Wire.Phase == WirePhase.Retracting:
                    return new Vector2(s.Wire.HookPosition.X - s.Position.X, s.Wire.HookPosition.Y - s.Position.Y);
                case Over.Wire:
                    return ToWire(s);
                case Over.Hold when !s.Combat.Holding:
                    return new Vector2(s.Items.ActAim.X, s.Items.ActAim.Y);
                case Over.Hold:
                case Over.Skill:
                    return new Vector2(s.Combat.SkillAim.X, s.Combat.SkillAim.Y);
                case Over.Item when ItemRules.IsAimed((ItemId)s.Items.LastUsed):
                    return new Vector2(s.Items.ActAim.X, s.Items.ActAim.Y);
                default:
                    return Vector2.zero;
            }
        }

        // 引っ張られている向き（ロープが角に掛かっていれば、いちばん近い角）。
        private static Vector2 ToWire(in CharacterState s)
        {
            System.Numerics.Vector3 to = s.Wire.Pivots.Count > 0 ? s.Wire.Pivots[s.Wire.Pivots.Count - 1] : s.Wire.Anchor;
            return new Vector2(to.X - s.Position.X, to.Y - s.Position.Y);
        }

        private int FacingOf(in CharacterState s, HumanoidMove move, Over over, Vector2 aim, Act act)
        {
            int facing = s.Facing < 0 ? -1 : 1;
            if (act == Act.Skid && s.Action.Kind == ActionKind.Attack)
            {
                return -facing;                 // 走り続ける技の反転: 向きは反転が終わったときに変わるので、先に次の向きの姿勢を見せる
            }
            bool turns = over == Over.Hold || over == Over.Item || (over == Over.Skill && move.Style == HumanoidMoveStyle.Aimed);
            if (!turns || (s.Grounded && Mathf.Abs(s.Velocity.X) > RunTo && over != Over.Skill))
            {
                return facing;
            }
            float side = aim.x * facing;
            // 後ろを狙っているなら振り向く（真上・真下の近くでは、行ったり来たりしないように今の向きのまま）。
            return side < -0.25f * aim.magnitude || (side < 0f && _facing != facing) ? -facing : facing;
        }

        private int SerialOf(in CharacterState s, Act act)
        {
            switch (act)
            {
                case Act.Attack:
                case Act.Slam:
                case Act.Dash:
                    return s.Combat.AttackSerial;
                case Act.Hit:
                    return s.Combat.LastDamagedTick;
                case Act.Flip:
                case Act.WallJump:
                case Act.Land:
                case Act.Stop:
                    return _shotCount;
                default:
                    return 0;
            }
        }

        // 切り替わるときに、差をなくすまでのコマ。技の出始めと、攻撃を受けたときは速く、元の構えへ戻るときはゆっくり。
        private float EaseFrames(Act to, Over over, bool turned, bool still)
        {
            if (to != _act || !turned)
            {
                switch (to)
                {
                    case Act.Hit:
                        return 1f;
                    case Act.Slam:
                    case Act.Flip:
                    case Act.WallJump:
                    case Act.Land:
                        return 2f;
                    case Act.Attack:
                    case Act.Dash:
                    case Act.Guard:
                    case Act.Ball:
                        return 2.5f;
                    case Act.Stun:
                    case Act.Skid:
                        return 3f;
                    case Act.Fly:
                    case Act.FlyFront:
                        return 4f;
                    case Act.Hang:
                    case Act.Wall:
                    case Act.Stop:
                    case Act.Caught:
                        return 5f;
                    case Act.Swim:
                    case Act.Drown:
                        return 10f;
                    case Act.Rest:
                        return 24f;
                }
            }
            if (over != _over)
            {
                return over == Over.None ? 9f : over == Over.Skill ? 2f : 3f;
            }
            if (to == _act)
            {
                return 6f;                      // 振り向き
            }
            // 地上と空中のふつうの姿勢へ戻る
            switch (_act)
            {
                case Act.Ground:
                case Act.Air:
                    return 4f;
                case Act.Fly:
                case Act.FlyFront:
                case Act.Flip:
                    return 10f;
                case Act.Rest:
                    return still ? 24f : 6f;    // 準備運動の途中で走り出したら、すぐに走りの姿勢へ
                default:
                    return still ? 14f : 8f;    // 立ち止まっていれば、構えからゆっくり力を抜く
            }
        }

        // ---------------------------------------------------------------- 作る

        private void Pose(Act act, in CharacterState previous, in CharacterState s, float alpha, float step, float climbed, float ticks, HumanoidMove move,
            CombatTuning combat, SkillTuning skills, in HumanoidSurroundings around, int facing)
        {
            var velocity = new Vector2(Mathf.Lerp(previous.Velocity.X, s.Velocity.X, alpha), Mathf.Lerp(previous.Velocity.Y, s.Velocity.Y, alpha));
            float along = (velocity.x - (s.Grounded ? around.Drift : 0f)) * facing;
            float speed = Mathf.Abs(along);
            _shotTime += step;
            _still = act == Act.Ground && _over == Over.None && speed < RunFrom ? _still + step : 0f;
            if (_shot != Act.Ground && _shotTime >= _motion[ClipOf(_shot)].Length)
            {
                _shot = Act.Ground;
            }
            else if (_still > RestAfter && _rests.Length > 0)
            {
                _still = 0f;
                _restIndex = (_restIndex + 1) % _rests.Length;
                Shoot(Act.Rest);
            }
            if (act != Act.Attack)
            {
                _struck = false;
            }
            _shownItem = s.Items.UseCount;

            float lean = 0f;
            switch (act)
            {
                case Act.Ground:
                {
                    HumanoidMotion.Clip run = _motion["run"];
                    float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RunFrom, RunTo, speed));
                    _idlePhase += step;
                    _runPhase += step * Rate(run, speed);
                    if (w <= 0f)
                    {
                        _runPhase = 0f;         // いつも同じ足から走り出す
                    }
                    Play("idle", _idlePhase);
                    if (w > 0f)
                    {
                        run.Sample(_runPhase, _scratch);
                        _target.BlendTo(_scratch, w);
                        if (w > 0.5f)
                        {
                            Clip = "run";
                            Frame = _runPhase;
                            Face = run.FaceAt(_runPhase);
                        }
                    }
                    lean = -RunLean * Mathf.InverseLerp(12f, 36f, speed);
                    break;
                }
                case Act.Skid:
                {
                    HumanoidMotion.Clip skid = Version("skid", _anime);
                    Play(skid, s.Action.Kind == ActionKind.Attack ? _time * skid.Length / Mathf.Max(1, skills.Run.TurnTicks) : _time);
                    _runPhase = 0f;
                    break;
                }
                case Act.Rest:
                case Act.Stop:
                case Act.Land:
                case Act.Flip:
                case Act.WallJump:
                    Play(ClipOf(act), _time);
                    if (act != Act.Flip)
                    {
                        _idlePhase = 0f;
                    }
                    break;
                case Act.Air:
                    Play("air", _motion["air"].FrameOf(velocity.y));
                    lean = -AirLean * Mathf.Clamp((along - Mathf.Sign(along) * 9f) * (Mathf.Abs(along) > 9f ? 1f / 22f : 0f), -0.5f, 1f);
                    break;
                case Act.Wall:
                    Play("wall", _time);
                    break;
                case Act.Climb:
                {
                    HumanoidMotion.Clip climb = _motion["climb"];
                    _climbPhase += climbed / Mathf.Max(0.1f, climb.Stride * _scale) * climb.Frames;
                    Play("climb", _climbPhase);
                    break;
                }
                case Act.Swim:
                {
                    // 進む向きへ体を向ける。止まっているときは、体を起こして立ち泳ぎ。
                    float fast = Mathf.InverseLerp(1f, 6f, velocity.magnitude);
                    _runPhase += step * Mathf.Lerp(0.8f, 1.5f, fast);
                    Play("swim", _runPhase);
                    lean = Mathf.Lerp(28f, Mathf.Clamp(Mathf.Atan2(velocity.y, Mathf.Max(3f, speed)) * Mathf.Rad2Deg, -50f, 60f), fast);
                    break;
                }
                case Act.Drown:
                    Play("drown", _time);
                    break;
                case Act.Hang:
                    Hang(previous, s, alpha, facing, velocity);
                    break;
                case Act.Guard when !s.Grounded:
                    Play("air", _motion["air"].FrameOf(velocity.y));
                    Layer(_motion["guard"], ticks, 0f, false);
                    break;
                case Act.Guard:
                    Play("guard", ticks);
                    break;
                case Act.Dash:
                    Dash(move, s, step, ticks, speed);
                    break;
                case Act.Slam:
                    Play(Version(move.Follow, _anime), _time);
                    break;
                case Act.Attack:
                {
                    AttackData attack = combat.Get(s.Action.Attack);
                    _struck = ticks >= (attack.Hits.Length > 0 ? attack.FirstHitTick : attack.EffectTick);
                    HumanoidMotion.Clip clip = Version(move.Clip, _anime);
                    Play(clip, FrameOfMove(clip, attack, s.Action, ticks, skills));
                    break;
                }
                case Act.Hit:
                    Play("hit", _time + 1f);
                    break;
                case Act.Fly:
                case Act.FlyFront:
                    Fly(act, s, step, facing, velocity);
                    break;
                case Act.Stun:
                    Play("stun", _time);
                    break;
                case Act.Ball:
                {
                    Play("ball", _time);
                    var to = new Vector2(s.Combat.SkillAim.X, s.Combat.SkillAim.Y);
                    lean = to == Vector2.zero ? 0f : AngleOf(to, facing);
                    break;
                }
                default:
                    Play("caught", _time);
                    break;
            }
            // 体を倒す角度は、速さが急に変わっても遅れてついていく。
            _lean = Snapped || Cell != null ? lean : Mathf.LerpAngle(_lean, lean, 1f - Mathf.Exp(-step / 5f));
            _target.Roll += _lean;
        }

        private string ClipOf(Act shot)
        {
            switch (shot)
            {
                case Act.Rest:
                    return _rests[_restIndex];
                case Act.Stop:
                    return "stop";
                case Act.Land:
                    return "land";
                case Act.Flip:
                    return "flip";
                case Act.WallJump:
                    return "walljump";
                default:
                    return "idle";
            }
        }

        // 名前の動き。anime なら、アニメ調の動きがあればそれ。
        private HumanoidMotion.Clip Version(string name, bool anime)
        {
            HumanoidMotion.Clip clip = _motion[name];
            return anime && clip.Anime != null ? clip.Anime : clip;
        }

        private void Play(string name, float frame)
        {
            Play(_motion[name], frame);
        }

        private void Play(HumanoidMotion.Clip clip, float frame)
        {
            clip.Sample(frame, _target);
            _target.Roll = 0f;
            Clip = clip.Name;
            Frame = frame;
            Face = clip.FaceAt(frame);
            Cell = clip.CellAt(frame);
        }

        // コマ打ちの絵が変わったかを見て、髪を進めるコマを決める。shown は、この更新の前に見せていた絵、again なら同じ絵でも描き直す。
        private void Hold(HumanoidMotion.Cell shown, bool again)
        {
            CellChanged = Cell != shown || (again && Cell != null);
            _heldStep = Snapped ? 0f : Mathf.Min(_heldStep + Step, MaxStep);
            HairStep = Cell == null || CellChanged ? _heldStep : 0f;
            _heldStep -= HairStep;
        }

        // 走りのコマの進む速さ。作った速さより速いときは、足が回りすぎて見えないように、速さの平方根で上げる（歩幅が伸びたことにする）。
        private float Rate(HumanoidMotion.Clip run, float speed)
        {
            float natural = run.Stride * _scale * 60f / run.Frames;
            return natural > 0f ? Mathf.Sqrt(Mathf.Max(speed, 0.5f) / natural) : 1f;
        }

        // ワイヤーで引っ張られている: 手前の腕をロープの方へ伸ばし、体は揺れの後ろへなびく。
        private void Hang(in CharacterState previous, in CharacterState s, float alpha, int facing, Vector2 velocity)
        {
            Vector2 to = ToWire(s) + new Vector2(s.Position.X - previous.Position.X, s.Position.Y - previous.Position.Y) * (1f - alpha);
            float angle = AngleOf(to, facing);
            Vector2 rope = new Vector2(to.x * facing, to.y).normalized;
            float swing = velocity.x * facing * rope.y - velocity.y * rope.x;
            float roll = -Mathf.Clamp(swing * 0.9f, -20f, 20f);
            HumanoidMotion.Clip clip = _motion["hang"];
            Play(clip, FrameOfAngle(clip, angle - roll - _lean));
            _target.Roll = roll;
        }

        private void Dash(HumanoidMove move, in CharacterState s, float step, float ticks, float speed)
        {
            HumanoidMotion.Clip start = Version(move.Clip, _anime);
            HumanoidMotion.Clip run = Version(move.Follow, _anime);
            if (ticks < start.Length && s.Action.TurnTicksLeft == 0 && _dashSerial != s.Combat.AttackSerial)
            {
                Play(start, ticks);
                _runPhase = 0f;
                return;
            }
            _dashSerial = s.Combat.AttackSerial;
            // 段差を跳び越えている間は、脚を開いたまま。
            _runPhase += step * Rate(run, speed) * (s.Grounded ? 1f : 0.2f);
            Play(run, _runPhase);
        }

        // 吹き飛び: 体の後ろ（後ろから受けたなら前）を、飛んでいく向きへ向ける。手足は後からついてくる。
        private void Fly(Act act, in CharacterState s, float step, int facing, Vector2 velocity)
        {
            Play(act == Act.Fly ? "fly" : "flyf", _time);
            float roll = _flyRoll;
            if (s.Grounded)
            {
                roll = 0f;
                _target.Hips.y -= 0.30f;        // 地面を滑る: 腰を落とす
            }
            else if (velocity.sqrMagnitude > 4f)
            {
                float angle = AngleOf(velocity, facing);
                roll = act == Act.Fly ? Mathf.DeltaAngle(180f, angle) : angle;
            }
            bool starts = _act != act;
            _flyRoll = starts ? roll : Mathf.LerpAngle(_flyRoll, roll, 1f - Mathf.Exp(-step / 4f));
            _target.Roll = _flyRoll;
        }

        // 攻撃のコマ: 印（hold・a・b・c）を、技のデータの発生・持続の終わり・全体の長さに合わせる。
        private static float FrameOfMove(HumanoidMotion.Clip clip, AttackData attack, in ActionState action, float ticks, SkillTuning skills)
        {
            float first, last, total;
            if (action.Recast)
            {
                first = skills.SpeedBoost.GustWindupTicks;
                last = first;
                total = first + skills.SpeedBoost.GustRecoveryTicks;
            }
            else
            {
                total = attack.TotalTicksFor(action.Charge);
                if (attack.Hits.Length > 0)
                {
                    first = attack.FirstHitTick;
                    last = first;
                    foreach (AttackHit hit in attack.Hits)
                    {
                        last = Mathf.Max(last, hit.StartTick + hit.ActiveTicks);
                    }
                }
                else
                {
                    first = last = attack.EffectTick;
                }
            }
            float tick = 0f, frame = 0f;
            float result = -1f;
            void Reach(float toTick, string mark)
            {
                if (result >= 0f || !clip.TryGetMark(mark, out float toFrame) || toTick <= tick)
                {
                    return;
                }
                if (ticks <= toTick)
                {
                    result = Mathf.Lerp(frame, toFrame, (ticks - tick) / (toTick - tick));
                }
                tick = toTick;
                frame = toFrame;
            }
            Reach(first - 1f, "hold");
            Reach(first, "a");
            Reach(last, "b");
            Reach(total, "c");
            return result >= 0f ? result : Mathf.Min(frame + (ticks - tick), clip.Length);
        }

        // 攻撃・ガードを始めてからのティック（端数つき）。
        private static float ActionTicks(in CharacterState previous, in CharacterState current, float alpha)
        {
            ActionState now = current.Action;
            ActionState then = previous.Action;
            bool same = then.Kind == now.Kind && then.Ticks <= now.Ticks
                && (now.Kind != ActionKind.Attack || previous.Combat.AttackSerial == current.Combat.AttackSerial);
            return Mathf.Max(0f, same ? Mathf.Lerp(then.Ticks, now.Ticks, alpha) : now.Ticks - 1 + alpha);
        }

        // 向き（世界）を、見た目の前から測った角度（度。上が正、−180〜180）にする。
        private static float AngleOf(Vector2 direction, int facing)
        {
            return Mathf.Atan2(direction.y, direction.x * facing) * Mathf.Rad2Deg;
        }

        // 角度で選ぶ動き（つかまる・狙う）のコマ。一周してつながる。
        private static float FrameOfAngle(HumanoidMotion.Clip clip, float angle)
        {
            return Mathf.Repeat((angle - clip.Param.x) / (clip.Param.y - clip.Param.x), 1f) * clip.Length;
        }

        // 上半身に、狙う・投げる・使う動きを重ねる。上半身の向きは、脚の姿勢に左右されないように、画面での向きをそのまま保つ。
        private void AddUpper(Over over, in CharacterState s, float ticks, HumanoidMove move, CombatTuning combat, SkillTuning skills, Vector2 aim, int facing)
        {
            HumanoidMotion.Clip clip;
            float frame;
            float turn = 0f;
            float angle = aim == Vector2.zero ? 0f : AngleOf(aim, facing);
            switch (over)
            {
                case Over.Wire:
                case Over.Hold:
                    clip = _motion["aim"];
                    frame = FrameOfAngle(clip, angle - _target.Roll);
                    break;
                case Over.Skill:
                    clip = Version(move.Clip, _overAnime);
                    frame = FrameOfMove(clip, combat.Get(s.Action.Attack), s.Action, ticks, skills);
                    turn = move.Style == HumanoidMoveStyle.Aimed ? Mathf.Clamp(angle, -100f, 100f) - _target.Roll : 0f;
                    break;
                case Over.Cast:
                    clip = _motion["cast"];
                    frame = _overTime;
                    break;
                default:
                    // 照準の方向に出すアイテムは投げ、自分に使うアイテムは掲げる。
                    clip = _motion[aim == Vector2.zero ? "item" : "throw"];
                    frame = _overTime;
                    turn = aim == Vector2.zero ? 0f : Mathf.Clamp(angle, -100f, 100f) - _target.Roll;
                    break;
            }
            Layer(clip, frame, turn, _overFull);
        }

        // 動き clip を上半身に重ねる（full なら体全体）。turn は、画面の中で腕を上げ下げする角度（度）。一部は背中で、残りは肩で向ける。
        private void Layer(HumanoidMotion.Clip clip, float frame, float turn, bool full)
        {
            clip.Sample(frame, _scratch);
            OverClip = clip.Name;
            OverFrame = frame;
            Face = clip.FaceAt(frame) ?? Face;
            Cell = clip.CellAt(frame) ?? Cell;

            Quaternion[] from = _scratch.Rotations;
            Quaternion[] to = _target.Rotations;
            Quaternion spine = Quaternion.Euler(0f, 90f + _scratch.Turn, 0f) * from[_hips] * from[_spine];
            if (full)
            {
                float roll = _target.Roll;
                _target.CopyFrom(_scratch);
                _target.Roll = roll;
            }
            else
            {
                for (int i = 0; i < to.Length; i++)
                {
                    if (_upper[i])
                    {
                        to[i] = from[i];
                    }
                }
            }
            spine = Quaternion.Euler(0f, 0f, turn * 0.35f) * spine;
            to[_spine] = Quaternion.Inverse(Quaternion.Euler(0f, 90f + _target.Turn, 0f) * to[_hips]) * spine;
            if (turn == 0f)
            {
                return;
            }
            Quaternion chest = spine * to[_chest] * to[_upperChest];
            Tilt(to, _arms[0], chest * to[_shoulders[0]], turn * 0.65f);
            Tilt(to, _arms[1], chest * to[_shoulders[1]], Mathf.Min(turn * 0.65f, NearArmRaise));
            Tilt(to, _head, chest * to[_neck], turn * 0.25f);
        }

        // 骨を、画面の中で degrees だけ回す。parent は親の骨の、画面での向き。
        private static void Tilt(Quaternion[] rotations, int bone, Quaternion parent, float degrees)
        {
            rotations[bone] = Quaternion.Inverse(parent) * Quaternion.Euler(0f, 0f, degrees) * parent * rotations[bone];
        }

        // 直前に見せていた姿勢との差を、数コマで 0 にする。
        private void Ease(float yaw, float step, bool snap, bool changed, float length)
        {
            Quaternion[] shown = Shown.Rotations;
            Quaternion[] target = _target.Rotations;
            Quaternion[] offset = _offset.Rotations;
            if (snap)
            {
                _easeLength = 0f;
            }
            else if (changed)
            {
                for (int i = 0; i < shown.Length; i++)
                {
                    offset[i] = shown[i] * Quaternion.Inverse(target[i]);
                }
                _offset.Hips = Shown.Hips - _target.Hips;
                _offsetYaw = Mathf.DeltaAngle(yaw, Yaw);    // 体はカメラの側へ少し開いているので、振り向くときは正面を通る（はしごでは背中）
                _offsetRoll = Mathf.DeltaAngle(_target.Roll, Shown.Roll);
                _easeLength = length;
                _easeTime = 0f;
            }
            _easeTime += step;
            float left = _easeLength > 0f ? 1f - Mathf.Clamp01(_easeTime / _easeLength) : 0f;
            float w = left * left;
            Shown.Turn = _target.Turn;
            if (w <= 0f)
            {
                Shown.CopyFrom(_target);
                Yaw = yaw;
                return;
            }
            for (int i = 0; i < shown.Length; i++)
            {
                shown[i] = Quaternion.Slerp(Quaternion.identity, offset[i], w) * target[i];
            }
            Shown.Hips = _target.Hips + _offset.Hips * w;
            Shown.Roll = _target.Roll + _offsetRoll * w;
            Yaw = yaw + _offsetYaw * w;
        }

        // 攻撃を受けて止まっている間の震え（地面では横、空中では縦。止まる残りが少なくなると小さく）と、撃破技をためている間の細かい震え。
        private Vector2 ShakeOf(in CharacterState s, bool hurt)
        {
            float beat = Mathf.Sin((float)(_clock * 60.0 % 2.0) * Mathf.PI);
            if (hurt)
            {
                float amount = 0.07f * Mathf.Clamp01(0.35f + s.Combat.HitstopTicksLeft / 14f) * Mathf.Sign(beat);
                return s.Grounded ? new Vector2(amount, 0f) : new Vector2(0f, amount);
            }
            return s.Action.KoCharging ? new Vector2(0.018f * beat, 0f) : Vector2.zero;
        }

        private int Need(string bone)
        {
            int index = _motion.IndexOf(bone);
            if (index < 0)
            {
                throw new InvalidOperationException($"動きのデータに骨 {bone} がない");
            }
            return index;
        }
    }
}
