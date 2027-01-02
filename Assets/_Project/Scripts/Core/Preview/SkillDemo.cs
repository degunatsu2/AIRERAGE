using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Ai;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;

namespace Airerage.Core.Preview
{
    /// <summary>
    /// 技の見本（docs/23_quality_up_plan.md T10-13。A-2 キャラクターの使い方の動画）: キャラクター選択の F1 の説明で、技（Q・E・R）を
    /// 出している短い動きを見せるための、小さな部屋のワールドと台本。
    /// - 動画のファイルは作らない。試合と同じシミュレーション（SimWorld）を、技のデータから作った台本の入力で動かす（鉄拳 8 の技表の
    ///   実演と同じ考え方）。技の値を変えても見本が古くならず、新しいキャラクターも、技の効果の種類が今までの種類ならそのまま動く。
    /// - 台本は効果の種類（SkillEffect）と技のデータ（長押し・照準・続けて使える回数・判定と動き）から決め、キャラクターごとのコードは
    ///   書かない。2 つの段の技（地雷を撃ってからもう一度 E で爆発、構えてから撃つ、ポータルを 2 つ置いてからビーム など）は、続きの
    ///   操作まで台本に入れる。
    /// - 部屋は床・左右の壁（つなげる）・天井（つなげない）。演じる人（0）と的（1。何もしない）の 2 人。必殺技はゲージを満たしてから。
    /// - 表示だけのもの（試合とは別のワールド）。試合の状態・通信・記録には一切触れない。
    /// </summary>
    public sealed class SkillDemo
    {
        /// <summary>技を見せる人（ワールドの番号）。</summary>
        public const int Performer = 0;

        /// <summary>的（何もしない。STANDARD の調整値）。</summary>
        public const int Target = 1;

        /// <summary>部屋の床の半分の幅（m。壁の内側）。</summary>
        public const float RoomHalfWidth = 13f;

        /// <summary>部屋の天井の高さ（m。床の上面から天井の下面まで）。</summary>
        public const float RoomHeight = 9f;

        /// <summary>台本の長さの上限（ティック。これを超えたら台本を打ち切る）。</summary>
        public const int MaxScriptTicks = 10 * SimTime.TicksPerSecond;

        /// <summary>台本が終わってから見せ続ける長さ（ティック。吹き飛んだ的や残った物を見せる）。</summary>
        public const int TailTicks = 70;

        // 初めの立ち位置（部屋の真ん中からの x。m）。
        private const float PerformerX = -4f;
        private const float TargetX = 3f;

        // 長押しで狙う技を押し続ける長さ（ティック。照準の矢印を見せる）。
        private const int AimHoldTicks = 26;

        // 技を出してから次の操作までの間（ティック）。
        private const int SettleTicks = 24;

        // 近づくときの余裕（m）。
        private const float ReachSlack = 0.5f;

        private readonly List<Beat> _beats = new List<Beat>();
        private readonly PlayerInput[] _inputs = new PlayerInput[2];
        private readonly Vector2 _origin;
        private readonly int _startGauge;
        private int _beat;
        private int _beatTick;
        private int _tail;
        private Vector2 _cursor;
        private bool _hasCursor;

        /// <summary>
        /// performer の技 slot の見本を作る。部屋の床の上面の真ん中を origin に置く（表示は試合のステージから遠く離れた所に置くため）。
        /// target は的の調整値（null なら CharacterPresets.Standard。THIEF の Q がコピーする技も的の Q）。
        /// </summary>
        public SkillDemo(CharacterConfig performer, AttackSlot slot, Vector2 origin, CharacterConfig target = null)
        {
            if (performer == null)
            {
                throw new ArgumentNullException(nameof(performer));
            }
            if (slot != AttackSlot.Special1 && slot != AttackSlot.Special2 && slot != AttackSlot.Super)
            {
                throw new ArgumentOutOfRangeException(nameof(slot), slot, "技の見本は Q・E・R だけ");
            }
            Slot = slot;
            Attack = performer.Combat.Get(slot);
            _origin = origin;
            target = target ?? CharacterPresets.Standard();
            float performerX = PerformerX;
            float targetX = TargetX;
            Layout(Attack.Effect, ref performerX, ref targetX);
            var banks = new List<BankSpot>();
            if (Attack.Effect == SkillEffect.BankHeist)
            {
                // バンクハイストは拠点の近くでしか出せないので、演じる人の所に拠点を置く。
                banks.Add(new BankSpot(origin + new Vector2(performerX, 1.5f), true));
            }
            World = new SimWorld(Room(origin), Bounds(origin), null, MatchRules.FreePlay(), null, banks);
            World.AddCharacter(performer, new Vector3(origin.X + performerX, origin.Y + performer.Movement.HalfHeight + 0.01f, 0f), 1);
            World.AddCharacter(target, new Vector3(origin.X + targetX, origin.Y + target.Movement.HalfHeight + 0.01f, 0f), -1);
            CharacterState self = World.GetState(Performer);
            if (slot == AttackSlot.Super)
            {
                self.Combat.Gauge = CombatTuning.MaxGauge;
            }
            if (Attack.Effect == SkillEffect.Safe)
            {
                // 金庫はコインを預ける技なので、コインを持たせておく。
                self.Coins.Held = 150;
            }
            World.SetState(Performer, self);
            _startGauge = self.Combat.Gauge;
            Script(performer);
        }

        /// <summary>見本のワールド（表示はこれを読む）。</summary>
        public SimWorld World { get; }

        /// <summary>見せている技の枠（Q・E・R）。</summary>
        public AttackSlot Slot { get; }

        /// <summary>見せている技のデータ。</summary>
        public AttackData Attack { get; }

        /// <summary>見本を始めてから進めたティック数。</summary>
        public int Tick { get; private set; }

        /// <summary>台本の操作を終えたか（その後も TailTicks の間は進める）。</summary>
        public bool ScriptDone => _beat >= _beats.Count;

        /// <summary>見本が終わったか（台本を終えて TailTicks たった。次の技へ移ってよい）。</summary>
        public bool Finished => ScriptDone && _tail >= TailTicks;

        /// <summary>技を出したか（行動が技になった・クールタイムが始まった・ゲージを使った・長押しを始めた・構えた）。</summary>
        public bool Used { get; private set; }

        /// <summary>的に当たったか（的の最後に攻撃した人が演じる人になった）。</summary>
        public bool TargetHit { get; private set; }

        /// <summary>演じる人が撃破されたか（見本としてはおかしい。テストで確かめる）。</summary>
        public bool PerformerDefeated { get; private set; }

        /// <summary>演じる人の今の入力（照準の矢印と予測線は、この照準で出す）。</summary>
        public PlayerInput PerformerInput => _inputs[Performer];

        /// <summary>見本の進み具合の目安（0〜1。台本の長さの見積もりから）。</summary>
        public float Progress
        {
            get
            {
                if (Finished)
                {
                    return 1f;
                }
                int estimate = EstimatedTicks;
                return estimate <= 0 ? 0f : Math.Min(1f, Tick / (float)estimate);
            }
        }

        /// <summary>見本の長さの見積もり（ティック。台本の各段の長さの上限の合計を、ほどほどに縮めたもの）。</summary>
        public int EstimatedTicks { get; private set; }

        /// <summary>メーデーで場所を選んでいる間のカーソル（表示用）。選んでいなければ false。</summary>
        public bool TryGetTargetCursor(out Vector2 cursor)
        {
            cursor = _cursor;
            return _hasCursor;
        }

        /// <summary>部屋の地形（床の上面の真ん中が origin）。</summary>
        public static BoxTerrain Room(Vector2 origin)
        {
            float x = origin.X;
            float y = origin.Y;
            float w = RoomHalfWidth;
            return new BoxTerrain()
                .AddBox(x - w - 1f, y - 2f, x + w + 1f, y, attachable: true)                           // 床
                .AddBox(x - w - 1f, y - 2f, x - w, y + RoomHeight + 1f, attachable: true)                // 左の壁
                .AddBox(x + w, y - 2f, x + w + 1f, y + RoomHeight + 1f, attachable: true)                // 右の壁
                .AddBox(x - w - 1f, y + RoomHeight, x + w + 1f, y + RoomHeight + 1f, attachable: false); // 天井（つなげない）
        }

        /// <summary>撃破の範囲（部屋より十分に広い。見本では撃破を起こさない）。</summary>
        public static StageBounds Bounds(Vector2 origin)
        {
            return new StageBounds(origin.X - 40f, origin.Y - 20f, origin.X + 40f, origin.Y + 40f);
        }

        /// <summary>1 ティック進める（台本の入力で）。</summary>
        public void Step()
        {
            _inputs[Target] = default;
            _hasCursor = false;
            if (_beat < _beats.Count)
            {
                Beat beat = _beats[_beat];
                _inputs[Performer] = beat.Input(_beatTick);
                World.Step(_inputs);
                _beatTick++;
                if (_beatTick >= beat.MaxTicks || (_beatTick >= beat.MinTicks && (beat.Done == null || beat.Done())))
                {
                    _beat++;
                    _beatTick = 0;
                }
            }
            else
            {
                _inputs[Performer] = Idle(AimAtTarget());
                World.Step(_inputs);
                _tail++;
            }
            Tick++;
            Observe();
        }

        private void Observe()
        {
            CharacterState self = World.GetState(Performer);
            CharacterState target = World.GetState(Target);
            if (self.Action.Kind == ActionKind.Attack && self.Action.Attack == Slot)
            {
                Used = true;
            }
            if ((Slot == AttackSlot.Special1 && self.Combat.Special1CooldownTicksLeft != 0)
                || (Slot == AttackSlot.Special2 && self.Combat.Special2CooldownTicksLeft != 0)
                || (Slot == AttackSlot.Super && self.Combat.Gauge < _startGauge)
                || (self.Combat.Holding && self.Combat.HoldSlot == Slot)
                || self.Combat.FlakStance || self.Combat.IsAway)
            {
                Used = true;
            }
            if (target.Combat.HasLastAttacker && target.Combat.LastAttacker == Performer)
            {
                TargetHit = true;
            }
            if (self.Combat.RespawnTicksLeft > 0)
            {
                PerformerDefeated = true;
            }
        }

        // ---------------------------------------------------------------- 台本

        // 1 つの段: MinTicks 以上たって Done（null ならすぐ）になるか、MaxTicks たったら次の段へ。
        private sealed class Beat
        {
            public int MinTicks;
            public int MaxTicks;
            public Func<int, PlayerInput> Input;
            public Func<bool> Done;
        }

        // 効果の種類によっては、立ち位置を変える（離れて撃つ技、間を走る技）。
        private static void Layout(SkillEffect effect, ref float performerX, ref float targetX)
        {
            switch (effect)
            {
                case SkillEffect.Missile:
                case SkillEffect.Flak:
                case SkillEffect.TalentSnatch:
                    performerX = -6f;
                    targetX = 3f;
                    break;
                case SkillEffect.Portal:
                    performerX = -7f;
                    targetX = 4f;
                    break;
                case SkillEffect.CosmicRay:
                    performerX = -7f;
                    targetX = 1f;
                    break;
                case SkillEffect.Misdirection:
                    performerX = 1f;
                    targetX = 4f;
                    break;
                case SkillEffect.Mine:
                    // 地雷は低い山なりで届く距離（MineRange）が短いので、的を近くに置く。
                    performerX = -3.5f;
                    targetX = 0.5f;
                    break;
            }
        }

        private void Script(CharacterConfig config)
        {
            AttackData attack = Attack;
            InputButtons button = ButtonOf(Slot);
            Wait(24);
            switch (attack.Effect)
            {
                case SkillEffect.None:
                {
                    // 判定のある技: 技の動きで届く所まで近づいて、的の方へ。続けて使える技はくり返す。
                    int times = Math.Max(1, Math.Min(3, attack.ChainMax));
                    for (int i = 0; i < times; i++)
                    {
                        Approach(attack, 4f);
                        Press(button, 1, AimAtTarget);
                        Wait(Math.Max(SettleTicks, attack.TotalTicks + 8));
                    }
                    break;
                }

                case SkillEffect.Projectile:
                case SkillEffect.Missile:
                    Fire(attack, button, AimAtTarget);
                    Wait(60);
                    break;

                case SkillEffect.BallLightning:
                    // 球は放つ瞬間の照準へ進むので、出している間ずっと的の方へ。
                    Approach(attack, 6f);
                    Press(button, attack.TotalTicks, AimAtTarget);
                    Wait(90);
                    break;

                case SkillEffect.TeaParty:
                    Approach(attack, 3.5f);
                    Press(button, 1, AimAtTarget);
                    Wait(attack.TotalTicks + 40);
                    break;

                case SkillEffect.Cream:
                    // 長押しの間に攻撃を押して抹茶を選び、的の方へ放つ。
                    Press(button, 8, AimAtTarget, InputButtons.Attack, 3);
                    Wait(90);
                    break;

                case SkillEffect.SpeedBoost:
                    // 風をまとって走り、もう一度押して突風。
                    Press(button, 1, AimAtTarget);
                    Wait(16);
                    Move(1f, 40);
                    Press(button, 1, AimAtTarget);
                    Wait(60);
                    break;

                case SkillEffect.WindZone:
                {
                    // 斜め上へ風の帯を置いて、乗って飛ぶ。
                    var up = Vector2.Normalize(new Vector2(0.55f, 0.85f));
                    Fire(attack, button, () => up);
                    Wait(8);
                    Jump(12, 0.4f);
                    Move(0.4f, 80);
                    break;
                }

                case SkillEffect.SkyBoost:
                {
                    // 何もない空中にもワイヤーがつながる。
                    var air = Vector2.Normalize(new Vector2(0.45f, 0.9f));
                    Press(button, 1, AimAtTarget);
                    Wait(20);
                    Jump(10, 0f);
                    Press(InputButtons.Wire, 55, () => air);
                    Move(0.6f, 40);
                    break;
                }

                case SkillEffect.CoinBoost:
                    // 強くなってから、的に通常の攻撃を当てる。
                    Press(button, 1, AimAtTarget);
                    Wait(attack.TotalTicks + 6);
                    Approach(config.Combat.Ground, 2.5f);
                    Press(InputButtons.Attack, 1, AimAtTarget);
                    Wait(50);
                    break;

                case SkillEffect.MirrorBall:
                    // 頭上に置いた玉にワイヤーをつなぐ。
                    Press(button, 1, AimAtTarget);
                    Wait(20);
                    Jump(8, 0f);
                    Press(InputButtons.Wire, 60, () => new Vector2(0.05f, 1f));
                    Wait(30);
                    break;

                case SkillEffect.Safe:
                    // 長押しで持っているコインを預け、金庫を置いて離れる。
                    Press(button, Math.Min(150, Math.Max(1, attack.HoldMaxTicks)), AimAtTarget);
                    Wait(16);
                    Move(-1f, 36);
                    Wait(20);
                    break;

                case SkillEffect.Portal:
                    // 1 つ置いて走り、長押しで 2 つ目を置いて入る（1 つ目から出る）。
                    Press(button, 1, AimAtTarget);
                    Wait(12);
                    Move(1f, 60);
                    Press(button, Math.Max(1, Math.Min(attack.HoldMaxTicks, 18)), AimAtTarget);
                    Wait(50);
                    break;

                case SkillEffect.CosmicRay:
                {
                    // ポータルを的をはさんで 2 つ置いてから、ポータルの間にビーム。
                    InputButtons portal = PortalButton(config);
                    if (portal != InputButtons.None)
                    {
                        Press(portal, 1, AimAtTarget);
                        Wait(12);
                        MoveTo(_origin.X + 7f, 120);
                        Press(portal, 1, AimAtTarget);
                        Wait(14);
                    }
                    Press(button, 1, AimAtTarget);
                    Wait(attack.TotalTicks + 30);
                    break;
                }

                case SkillEffect.CottonCandy:
                    // 跳んで、足元にわたがしを置いて弾む。
                    Jump(12, 0f);
                    Until(() => World.GetState(Performer).Velocity.Y <= 0f, 40, Idle);
                    Press(button, 1, AimAtTarget);
                    Wait(90);
                    break;

                case SkillEffect.Inverter:
                    // オンにして、的の方へ外したワイヤーを押し続ける（鞭）。最後にオフ。
                    Press(button, 1, AimAtTarget);
                    Wait(16);
                    Approach(null, 3.5f);
                    Press(InputButtons.Wire, 70, AimAtTarget);
                    Wait(20);
                    Press(button, 1, AimAtTarget);
                    Wait(16);
                    break;

                case SkillEffect.TalentSnatch:
                    // 的の Q をコピーして、そのまま使う。
                    Fire(attack, button, AimAtTarget);
                    Wait(40);
                    Approach(null, 3f);
                    Press(button, 1, AimAtTarget);
                    Wait(60);
                    break;

                case SkillEffect.Misdirection:
                    // 的と反対の方へ消えて、分身を残す。
                    Fire(attack, button, () => new Vector2(-0.95f, 0.3f));
                    Wait(150);
                    break;

                case SkillEffect.BankHeist:
                    // 拠点の近くで詠唱して、もう一度押して止める（コインを得る）。
                    Press(button, 1, AimAtTarget);
                    Wait(5 * SimTime.TicksPerSecond);
                    Press(button, 1, AimAtTarget);
                    Wait(40);
                    break;

                case SkillEffect.Flak:
                    // 構えて、的に届く弾道で撃つ。
                    Press(button, 1, AimAtTarget);
                    Wait(16);
                    Until(() => false, 30, t => Idle(FlakAim()));
                    Press(button, 1, FlakAim);
                    Wait(70);
                    break;

                case SkillEffect.Mine:
                    // 的へ山なりに地雷を撃って張り付け、もう一度押して爆発させる。
                    Fire(attack, button, MineAim);
                    Until(MineStuck, 2 * SimTime.TicksPerSecond, Idle);
                    Wait(20);
                    Press(button, 1, AimAtTarget);
                    Wait(60);
                    break;

                case SkillEffect.Mayday:
                    // 飛び去って、的の向こうの空いた所を選んで降りる。
                    Press(button, 1, AimAtTarget);
                    Until(() => World.GetState(Performer).Combat.MaydayPhase == JuggernautRules.MaydaySelect, 3 * SimTime.TicksPerSecond, Idle);
                    Choose(config, 36);
                    Until(() => !World.GetState(Performer).Combat.IsAway, 6 * SimTime.TicksPerSecond, Idle);
                    Wait(30);
                    break;

                default:
                    // まだ見せ方を決めていない種類: 的に近づいて、的の方へ。
                    Approach(attack, 4f);
                    Fire(attack, button, AimAtTarget);
                    Wait(60);
                    break;
            }
            int estimate = 0;
            foreach (Beat beat in _beats)
            {
                estimate += Math.Min(beat.MaxTicks, Math.Max(beat.MinTicks, 30));
            }
            EstimatedTicks = Math.Min(MaxScriptTicks, estimate) + TailTicks;
            // 台本が長すぎたら打ち切る（最後の段が終わらない見本を防ぐ）。
            int total = 0;
            for (int i = 0; i < _beats.Count; i++)
            {
                total += _beats[i].MaxTicks;
                if (total > MaxScriptTicks)
                {
                    _beats.RemoveRange(i + 1, _beats.Count - i - 1);
                    break;
                }
            }
        }

        private static InputButtons ButtonOf(AttackSlot slot)
        {
            switch (slot)
            {
                case AttackSlot.Special1:
                    return InputButtons.Special1;
                case AttackSlot.Special2:
                    return InputButtons.Special2;
                default:
                    return InputButtons.Super;
            }
        }

        // ポータルを置く技のボタン（コズミックレイの前に使う）。なければ None。
        private static InputButtons PortalButton(CharacterConfig config)
        {
            if (config.Combat.Special1.Effect == SkillEffect.Portal)
            {
                return InputButtons.Special1;
            }
            return config.Combat.Special2.Effect == SkillEffect.Portal ? InputButtons.Special2 : InputButtons.None;
        }

        private void Add(int minTicks, int maxTicks, Func<int, PlayerInput> input, Func<bool> done)
        {
            _beats.Add(new Beat { MinTicks = Math.Max(1, minTicks), MaxTicks = Math.Max(1, maxTicks), Input = input, Done = done });
        }

        private void Wait(int ticks)
        {
            Add(ticks, ticks, t => Idle(AimAtTarget()), null);
        }

        private void Until(Func<bool> done, int maxTicks, Func<int, PlayerInput> input)
        {
            Add(1, maxTicks, input, done);
        }

        private PlayerInput Idle(int tick)
        {
            return Idle(AimAtTarget());
        }

        // ボタン button を ticks の間押す（照準 aim。choice を押し始めから choiceTick に 1 ティック押す）。
        private void Press(InputButtons button, int ticks, Func<Vector2> aim, InputButtons choice = InputButtons.None, int choiceTick = -1)
        {
            Add(ticks, ticks, t =>
            {
                InputButtons held = button;
                if (choice != InputButtons.None && t == choiceTick)
                {
                    held |= choice;
                }
                return PlayerInput.FromAxes(0f, 0f, held).WithAim(aim());
            }, null);
            // 離す（次の押し始めを、押し続けと区別させる）。
            Add(1, 1, t => Idle(aim()), null);
        }

        // 長押しで狙う技は狙ってから離し、ほかは短く押す。
        private void Fire(AttackData attack, InputButtons button, Func<Vector2> aim)
        {
            Press(button, attack.AimHold ? AimHoldTicks : 1, aim);
        }

        private void Move(float x, int ticks)
        {
            Add(ticks, ticks, t => PlayerInput.FromAxes(x, 0f, InputButtons.None).WithAim(AimAtTarget()), null);
        }

        private void MoveTo(float worldX, int maxTicks)
        {
            Add(1, maxTicks, t =>
            {
                float dx = worldX - World.GetState(Performer).Position.X;
                return PlayerInput.FromAxes(Math.Sign(dx), 0f, InputButtons.None).WithAim(AimAtTarget());
            }, () => Math.Abs(worldX - World.GetState(Performer).Position.X) < 0.5f);
        }

        private void Jump(int ticks, float moveX)
        {
            Add(ticks, ticks, t => PlayerInput.FromAxes(moveX, 0f, InputButtons.Jump).WithAim(AimAtTarget()), null);
            Add(1, 1, t => Idle(AimAtTarget()), null);
        }

        // 的に近づく: 技 attack の動きで判定が的に届く（attack が null なら range の内に入る）まで。
        private void Approach(AttackData attack, float range)
        {
            Add(1, 2 * SimTime.TicksPerSecond, t =>
            {
                float dx = World.GetState(Target).Position.X - World.GetState(Performer).Position.X;
                return PlayerInput.FromAxes(Math.Sign(dx), 0f, InputButtons.None).WithAim(AimAtTarget());
            }, () => Reaches(attack, range));
        }

        private bool Reaches(AttackData attack, float range)
        {
            CharacterState self = World.GetState(Performer);
            CharacterState target = World.GetState(Target);
            float distance = Math.Abs(target.Position.X - self.Position.X);
            if (distance <= range * 0.4f)
            {
                return true;
            }
            if (attack != null && attack.Hits != null && attack.Hits.Length > 0)
            {
                // 的が少し（ReachSlack）遠くにいても届くまで近づく（届くぎりぎりでは、判定の端が触れるだけで当たらないことがある）。
                int facing = target.Position.X >= self.Position.X ? 1 : -1;
                Vector3 probe = target.Position + new Vector3(facing * ReachSlack, 0f, 0f);
                return CpuSkills.ReachesAfterMotion(self, attack, 0, facing, AimAtTarget(), 1f, probe,
                    World.GetConfig(Target).Movement.HalfExtents);
            }
            return distance <= range;
        }

        // メーデーで場所を選ぶ: カーソルを演じる人の上から的の向こうへ動かしてから決める。
        private void Choose(CharacterConfig config, int ticks)
        {
            JuggernautTuning tuning = config.Skills.Juggernaut;
            Add(ticks + 1, ticks + 1, t =>
            {
                JuggernautRules.TargetArea(World.Bounds, tuning, out Vector2 center, out Vector2 half);
                CharacterState target = World.GetState(Target);
                var body = new Vector2(config.Movement.HalfWidth, config.Movement.HalfHeight);
                var desired = new Vector2(target.Position.X + 3.5f, _origin.Y + body.Y + 0.6f);
                Vector2 free = PlacementRules.FreePosition(World.Collision, desired, body, Vector2.Zero);
                CharacterState self = World.GetState(Performer);
                var start = new Vector2(self.Combat.MaydayFrom.X, _origin.Y + RoomHeight - 1.5f);
                float k = Math.Min(1f, t / (float)Math.Max(1, ticks));
                float eased = 1f - (1f - k) * (1f - k);
                _cursor = Vector2.Lerp(start, free, eased);
                _hasCursor = true;
                InputButtons buttons = t >= ticks ? InputButtons.Attack : InputButtons.None;
                return JuggernautRules.EncodeTarget(PlayerInput.FromAxes(0f, 0f, buttons), _cursor, center, half);
            }, null);
        }

        private Vector2 AimAtTarget()
        {
            CharacterState self = World.GetState(Performer);
            CharacterState target = World.GetState(Target);
            var delta = new Vector2(target.Position.X - self.Position.X, target.Position.Y - self.Position.Y);
            return delta.LengthSquared() > SimMath.Epsilon ? Vector2.Normalize(delta) : new Vector2(self.Facing >= 0 ? 1f : -1f, 0f);
        }

        private Vector2 FlakAim()
        {
            CharacterState self = World.GetState(Performer);
            CharacterConfig config = World.GetConfig(Performer);
            int level = JuggernautRules.FlakLevel(self, config.Skills.Juggernaut);
            return CpuSkills.TrySolveFlak(World, self, config, Target, level, out Vector2 aim) ? aim : Vector2.Normalize(new Vector2(1f, 0.6f));
        }

        private Vector2 MineAim()
        {
            CharacterState self = World.GetState(Performer);
            CharacterState target = World.GetState(Target);
            JuggernautTuning tuning = World.GetConfig(Performer).Skills.Juggernaut;
            var from = new Vector2(self.Position.X, self.Position.Y);
            var to = new Vector2(target.Position.X, target.Position.Y);
            return CpuSkills.SolveBallistic(from, to, tuning.MineSpeed, tuning.MineGravity, out Vector2 aim) ? aim : AimAtTarget();
        }

        // 撃った地雷が張り付いたか。
        private bool MineStuck()
        {
            WorldObjects objects = World.Objects;
            for (int i = 0; i < objects.Count; i++)
            {
                WorldObject item = objects[i];
                if (item.Kind == WorldObjectKind.Mine && item.Owner == Performer && !item.Ended && !JuggernautRules.IsFlying(item))
                {
                    return true;
                }
            }
            return false;
        }

        private static PlayerInput Idle(Vector2 aim)
        {
            return PlayerInput.FromAxes(0f, 0f, InputButtons.None).WithAim(aim);
        }
    }
}
