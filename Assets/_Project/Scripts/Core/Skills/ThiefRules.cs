using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Ai;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Movement;
using Airerage.Core.Objects;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;

namespace Airerage.Core.Skills
{
    /// <summary>THIEF の技が使う、ステージの情報（SimWorld が 1 つ作る。ギミック・仕掛け・ルール・拠点の候補）。</summary>
    public sealed class ThiefContext
    {
        public ThiefContext(IReadOnlyList<StageZone> zones, IReadOnlyList<StageTrap> traps, MatchRules rules, IReadOnlyList<BankSpot> bankSpots,
            List<CharacterState> clones, List<CpuMotionMemory> cloneMinds = null)
        {
            Zones = zones ?? new StageZone[0];
            Traps = traps ?? new StageTrap[0];
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            BankSpots = bankSpots ?? new BankSpot[0];
            Clones = clones ?? new List<CharacterState>();
            CloneMinds = cloneMinds ?? new List<CpuMotionMemory>();
        }

        /// <summary>キャラクターごとの分身の状態（SimWorld のもの。持ち主の CombatState.CloneTicksLeft が 0 より大きい間だけ意味がある）。</summary>
        public List<CharacterState> Clones { get; }

        /// <summary>キャラクターごとの分身の動きで覚えていること（Clones と同じ並び。SimWorld のもの）。</summary>
        public List<CpuMotionMemory> CloneMinds { get; }

        /// <summary>ステージのギミック（並べた順。奪うときと、置いた写しの元に使う）。</summary>
        public IReadOnlyList<StageZone> Zones { get; }

        /// <summary>ステージの仕掛け（並べた順）。</summary>
        public IReadOnlyList<StageTrap> Traps { get; }

        public MatchRules Rules { get; }

        public IReadOnlyList<BankSpot> BankSpots { get; }

        /// <summary>
        /// 進めた後のティック tick に、キャラクターが触れていた拠点の地点の番号（BankRules.Step と同じく、進める前のティックの場所。
        /// 拠点がなければ -1）。
        /// </summary>
        public int BankSpotAt(int tick)
        {
            return BankSpots.Count > 0 ? BankRules.SpotAt(Rules, BankSpots.Count, tick - 1) : -1;
        }
    }

    /// <summary>
    /// THIEF の技（ユーザーの案、2026-10-28。docs/13 3.23、docs/14 1.6。値は ThiefTuning）。SimWorld と SkillRules から呼ぶ。
    /// - 煙球（地上技）: FireSmokeBall で真下へ投げ、StepObjects で落とす。地形か持ち主以外のキャラクターに触れたら、ごく狭い範囲に攻撃を
    ///   当て（投射物の命中）、煙（Smoke。見た目だけ）を出す。
    /// - タレントスナッチ（Q）: 弾（SnatchShot）がキャラクターに当たれば、その人の Q をコピーする（ConfigFor が、THIEF の Q をその技にした
    ///   調整値を作る。相手はそのまま使える）。奪えるステージのギミック・仕掛けに当たれば、それを奪い、もう一度の Q（ThiefTuning.PlaceAttack）
    ///   で照準の方向の目の前に置く（PlacedZone・PlacedTrap。2 つまで）。置いたギミックは SimWorld がステージのギミックに加えて効かせ
    ///   （RefreshZones）、置いた仕掛けはここで動かす。コピーした技を使うか置き終えるか、弾が外れて消えたら、クールタイムを数える（AfterStep）。
    /// - ミスディレクション（E）: 透明になり、分身（SimWorld の分身の状態）を残す。分身は EASY の CPU の動きのうち移動とワイヤーだけ（CloneInput）で、
    ///   ほかの人の攻撃の判定に触れると煙になって消える（PopClones）。透明と分身は時間・R 以外の行動・もう一度の E で解ける（AfterStep）。
    /// - バンクハイスト（R）: 拠点の近くでだけ出せる（CombatState.NearBank。ActionController.CanUse）。詠唱している間は動けず（CharacterSimulator）、
    ///   もう一度 R か拠点が移ったら、詠唱した長さのコインを得る（StepHeist。台帳の CoinEventKind.Heist）。のけぞると、得ずに止まる。
    /// </summary>
    public static class ThiefRules
    {
        // 弾・煙球が一度に進む距離（m。速い弾が、薄い物を通り抜けないように分けて調べる）。
        private const float SweepStep = 0.4f;

        // 分身の動きの乱数を、ほかの選択と分けるための数。
        private const int CloneSalt = 9100;

        /// <summary>分身の動きの強さ（CPU の EASY。ユーザーの指示、2026-10-29）。</summary>
        public const CpuLevel CloneCpuLevel = CpuLevel.Easy;

        /// <summary>THIEF（Q がタレントスナッチ）か。</summary>
        public static bool IsThief(CharacterConfig config)
        {
            return config != null && config.Combat.Special1.Effect == SkillEffect.TalentSnatch;
        }

        /// <summary>
        /// キャラクターの今の調整値（THIEF がコピーした Q・奪ったギミックを持っていれば、Q をその技・置く技にした調整値。それ以外は config
        /// そのもの）。baseConfigs は全員のもとの調整値（コピーした技の出どころ）。タレントスナッチを撃っている間（StealFromSerial の攻撃）は、
        /// もとの Q のまま。
        /// </summary>
        public static CharacterConfig ConfigFor(in CharacterState state, CharacterConfig config, IReadOnlyList<CharacterConfig> baseConfigs)
        {
            CombatState c = state.Combat;
            if (c.StealKind == StealKind.None || !IsThief(config))
            {
                return config;
            }
            if (state.Action.Kind == ActionKind.Attack && state.Action.Attack == AttackSlot.Special1 && c.AttackSerial == c.StealFromSerial)
            {
                return config;
            }
            AttackData special;
            if (c.StealKind == StealKind.Skill)
            {
                if (c.StealSource < 0 || c.StealSource >= baseConfigs.Count)
                {
                    return config;
                }
                special = baseConfigs[c.StealSource].Combat.Special1;
            }
            else
            {
                special = config.Skills.Thief.PlaceAttack;
            }
            // 使い終えるまでクールタイムは数えない（使い終えたら AfterStep がもとのクールタイムを始める）。
            return new CharacterConfig
            {
                Movement = config.Movement,
                Wire = config.Wire,
                Combat = config.Combat.WithSpecial1(special, 0),
                Skills = config.Skills,
            };
        }

        /// <summary>THIEF の技の効果を起こす（SkillRules.FireEffects から。tick は進めた後のティック）。</summary>
        public static void Fire(SkillEffect effect, WorldObjects objects, List<CharacterState> states, int index, CharacterConfig config, int tick,
            ThiefContext context)
        {
            CharacterState state = states[index];
            ThiefTuning tuning = config.Skills.Thief;
            var position = new Vector2(state.Position.X, state.Position.Y);
            switch (effect)
            {
                case SkillEffect.SmokeBall:
                    objects.Add(new WorldObject
                    {
                        Kind = WorldObjectKind.SmokeBall, Owner = index, Slot = state.Action.Attack, Position = position,
                        Velocity = new Vector2(0f, -tuning.SmokeBallSpeed), SpawnTick = tick, ExpireTick = tick + tuning.SmokeBallLifetimeTicks,
                    });
                    break;

                case SkillEffect.TalentSnatch:
                {
                    Vector2 direction = SkillRules.AimDirection(state.Action.Aim, state.Facing, config.Wire.AimDeadzone);
                    objects.Add(new WorldObject
                    {
                        Kind = WorldObjectKind.SnatchShot, Owner = index, Slot = state.Action.Attack,
                        Position = position + direction * tuning.SnatchLaunchOffset, Velocity = direction * tuning.SnatchSpeed,
                        SpawnTick = tick, ExpireTick = int.MaxValue,
                    });
                    // 当たるか外れるかが決まるまで、クールタイムは数えない。
                    state.Combat.Special1CooldownTicksLeft = CombatState.CooldownWhileActive;
                    states[index] = state;
                    break;
                }

                case SkillEffect.PlaceGimmick:
                    Place(objects, state, index, config, tick, context);
                    break;

                case SkillEffect.Misdirection:
                    // 分身は、今の位置と慣性で残す（突進は次のティックから。AttackMotion）。
                    state.Combat.InvisibleTicksLeft = tuning.MisdirectionTicks;
                    state.Combat.CloneTicksLeft = tuning.MisdirectionTicks;
                    states[index] = state;
                    if (context != null)
                    {
                        while (context.Clones.Count <= index)
                        {
                            context.Clones.Add(default);
                        }
                        context.Clones[index] = SpawnClone(state);
                        while (context.CloneMinds.Count <= index)
                        {
                            context.CloneMinds.Add(CpuMotionMemory.Initial);
                        }
                        context.CloneMinds[index] = CpuMotionMemory.StartingAt(state.Position, tick);
                    }
                    break;

                case SkillEffect.BankHeist:
                    state.Combat.HeistTicks = 1;
                    state.Combat.HeistSpot = context != null ? context.BankSpotAt(tick) : -1;
                    state.Velocity = Vector3.Zero;
                    states[index] = state;
                    break;
            }
        }

        /// <summary>THIEF の効果か（SkillRules.Fire がここへ回す）。</summary>
        public static bool Handles(SkillEffect effect)
        {
            return effect == SkillEffect.SmokeBall || effect == SkillEffect.TalentSnatch || effect == SkillEffect.PlaceGimmick
                || effect == SkillEffect.Misdirection || effect == SkillEffect.BankHeist;
        }

        // ---------------------------------------------------------------- 物（煙球・弾・置いた仕掛け・ボール）

        /// <summary>
        /// THIEF の物を進める（SkillRules.StepObjects の後に呼ぶ。投射物の命中は hits に加える）。terrain は地形（置かれた物を含む）。
        /// </summary>
        public static void StepObjects(WorldObjects objects, ICollisionQuery terrain, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            StageBounds? bounds, int tick, List<HitRecord> hits, ThiefContext context, StageState stage)
        {
            ICollisionQuery ground = terrain is WorldCollision world ? world.Terrain : terrain;
            int count = objects.Count;
            for (int o = 0; o < count; o++)
            {
                WorldObject item = objects[o];
                if (item.Ended)
                {
                    continue;
                }
                switch (item.Kind)
                {
                    case WorldObjectKind.SmokeBall:
                        StepSmokeBall(ref item, objects, terrain, states, configs, bounds, hits, tick);
                        break;
                    case WorldObjectKind.SnatchShot:
                        StepSnatchShot(ref item, terrain, states, configs, bounds, tick, context, stage);
                        break;
                    case WorldObjectKind.PlacedTrap:
                        StepPlacedTrap(ref item, objects, states, configs, tick, context);
                        break;
                    case WorldObjectKind.TrapBall:
                        StepTrapBall(ref item, ground, states, configs, bounds, tick, context);
                        break;
                    default:
                        continue;
                }
                objects[o] = item;
            }
        }

        // 煙球: 真下へ落ちる。地形か持ち主以外のキャラクターに触れたら、そこで弾けて、ごく狭い範囲の相手に攻撃を当て、煙を出す。
        private static void StepSmokeBall(ref WorldObject ball, WorldObjects objects, ICollisionQuery terrain, List<CharacterState> states,
            IReadOnlyList<CharacterConfig> configs, StageBounds? bounds, List<HitRecord> hits, int tick)
        {
            ThiefTuning tuning = configs[ball.Owner].Skills.Thief;
            bool burst = Sweep(ref ball, terrain, states, configs, tuning.SmokeBallRadius, out bool reached, out _);
            // 身代わり爆弾（アイテム。だれの人形でも）に触れても弾ける（ユーザーの指定、2026-11-06）。
            if (!burst && Airerage.Core.Items.ItemRules.TouchesDecoy(objects, ball.Position, tuning.SmokeBallRadius))
            {
                burst = true;
                reached = true;
            }
            if (!burst)
            {
                if (bounds.HasValue && !bounds.Value.Contains(new Vector3(ball.Position.X, ball.Position.Y, 0f)))
                {
                    ball.Ended = true;
                }
                return;
            }
            ball.Ended = true;
            if (!reached)
            {
                return;
            }
            // 弾けた所のごく狭い範囲（持ち主以外）。
            for (int v = 0; v < states.Count; v++)
            {
                CharacterState target = states[v];
                if (TeamRules.Allies(states, v, ball.Owner) || target.Combat.IsUntouchable)
                {
                    continue;
                }
                Vector3 half = configs[v].Movement.HalfExtents;
                if (MathF.Abs(target.Position.X - ball.Position.X) < half.X + tuning.ExplosionRadius
                    && MathF.Abs(target.Position.Y - ball.Position.Y) < half.Y + tuning.ExplosionRadius)
                {
                    int facing = target.Position.X >= ball.Position.X ? 1 : -1;
                    hits.Add(new HitRecord(ball.Owner, v, ball.Slot, 0, tuning.SmokeHit, facing, AttackPower.Normal, fromObject: true));
                }
            }
            Airerage.Core.Items.ItemRules.HitDecoys(objects, ball, tuning.ExplosionRadius, tuning.SmokeHit, 0, AttackPower.Normal);
            AddSmoke(objects, ball.Owner, ball.Slot, ball.Position, tuning.SmokeRadius, tuning.SmokeTicks, tick, 0);
        }

        private static void AddSmoke(WorldObjects objects, int owner, AttackSlot slot, Vector2 position, float radius, int ticks, int tick, byte variant)
        {
            objects.Add(new WorldObject
            {
                Kind = WorldObjectKind.Smoke, Owner = owner, Slot = slot, Position = position, End = new Vector2(radius, 0f),
                SpawnTick = tick, ExpireTick = tick + ticks, Variant = variant,
            });
        }

        // 物を速度のまま進める（SweepStep ずつ）。地形か持ち主以外のキャラクターに触れたら、そこで止めて true（reached は触れたか、victim は
        // 触れたキャラクター（地形なら -1））。ステージの外は呼ぶ側が調べる。
        private static bool Sweep(ref WorldObject item, ICollisionQuery terrain, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            float radius, out bool reached, out int victim)
        {
            reached = false;
            victim = -1;
            Vector2 delta = item.Velocity * SimTime.DeltaTime;
            float distance = delta.Length();
            if (distance <= SimMath.Epsilon)
            {
                return false;
            }
            Vector2 direction = delta / distance;
            int steps = Math.Max(1, (int)MathF.Ceiling(distance / SweepStep));
            float step = distance / steps;
            for (int s = 0; s < steps; s++)
            {
                var origin = new Vector3(item.Position.X, item.Position.Y, 0f);
                if (terrain.Raycast(origin, new Vector3(direction.X, direction.Y, 0f), step, out CastHit wall))
                {
                    item.Position = new Vector2(wall.Point.X, wall.Point.Y);
                    reached = true;
                    return true;
                }
                item.Position += direction * step;
                victim = TouchingCharacter(item, states, configs, radius, includeAllies: false);
                if (victim >= 0)
                {
                    reached = true;
                    return true;
                }
            }
            return false;
        }

        // 物 item に触れている、持ち主以外のいちばん番号の小さいキャラクター（いなければ -1）。includeAllies でなければ、持ち主の味方
        // （チーム対戦）も除く。タレントスナッチの弾は味方にも当たる（味方の Q をコピーする。ダメージはない。D-82）。
        private static int TouchingCharacter(in WorldObject item, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs, float radius,
            bool includeAllies)
        {
            for (int v = 0; v < states.Count; v++)
            {
                CharacterState target = states[v];
                if (v == item.Owner || (!includeAllies && TeamRules.Allies(states, v, item.Owner)) || target.Combat.IsUntouchable)
                {
                    continue;
                }
                Vector3 half = configs[v].Movement.HalfExtents;
                if (MathF.Abs(target.Position.X - item.Position.X) < half.X + radius && MathF.Abs(target.Position.Y - item.Position.Y) < half.Y + radius)
                {
                    return v;
                }
            }
            return -1;
        }

        // タレントスナッチの弾: まっすぐ進み、キャラクター・奪えるギミック・仕掛けに当たれば奪う。地形・ステージの外・届く距離の終わりで外れる。
        private static void StepSnatchShot(ref WorldObject shot, ICollisionQuery terrain, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            StageBounds? bounds, int tick, ThiefContext context, StageState stage)
        {
            ThiefTuning tuning = configs[shot.Owner].Skills.Thief;
            Vector2 delta = shot.Velocity * SimTime.DeltaTime;
            float distance = delta.Length();
            Vector2 direction = distance > SimMath.Epsilon ? delta / distance : Vector2.UnitX;
            int steps = Math.Max(1, (int)MathF.Ceiling(distance / SweepStep));
            float step = distance / steps;
            for (int s = 0; s < steps; s++)
            {
                var origin = new Vector3(shot.Position.X, shot.Position.Y, 0f);
                if (terrain.Raycast(origin, new Vector3(direction.X, direction.Y, 0f), step, out CastHit wall))
                {
                    shot.Position = new Vector2(wall.Point.X, wall.Point.Y);
                    Miss(ref shot, states);
                    return;
                }
                shot.Position += direction * step;
                shot.ChargeMilli += (long)MathF.Round(step * 1000f);
                int victim = TouchingCharacter(shot, states, configs, tuning.SnatchRadius, includeAllies: true);
                if (victim >= 0)
                {
                    // ほかの THIEF の Q（タレントスナッチ）はコピーしない（外れたのと同じ）。
                    if (IsThief(configs[victim]))
                    {
                        Miss(ref shot, states);
                    }
                    else
                    {
                        Steal(ref shot, states, StealKind.Skill, victim, Math.Max(1, configs[victim].Combat.Special1MaxCharges),
                            configs[shot.Owner].Combat);
                    }
                    return;
                }
                if (context != null)
                {
                    int zone = StealableZoneAt(context.Zones, shot.Position, tuning.SnatchRadius, tick, context.Rules.Seed);
                    if (zone >= 0)
                    {
                        Steal(ref shot, states, StealKind.Zone, zone, 1, configs[shot.Owner].Combat);
                        return;
                    }
                    int trap = TrapAt(context.Traps, stage, shot.Position, tuning, tick);
                    if (trap >= 0)
                    {
                        Steal(ref shot, states, StealKind.Trap, trap, 1, configs[shot.Owner].Combat);
                        return;
                    }
                }
                if (shot.ChargeMilli >= (long)(tuning.SnatchRange * 1000f)
                    || (bounds.HasValue && !bounds.Value.Contains(new Vector3(shot.Position.X, shot.Position.Y, 0f))))
                {
                    Miss(ref shot, states);
                    return;
                }
            }
        }

        // 弾が外れた: 消して、クールタイムを数え始める。
        private static void Miss(ref WorldObject shot, List<CharacterState> states)
        {
            shot.Ended = true;
            CharacterState owner = states[shot.Owner];
            if (owner.Combat.Special1CooldownTicksLeft == CombatState.CooldownWhileActive && owner.Combat.StealKind == StealKind.None)
            {
                // クールタイムは、持ち主のもとの Q のもの（ThiefRules の外から渡さないので、ここでは決めず、AfterStep が数え始める）。
                owner.Combat.Special1CooldownTicksLeft = MissedCooldownMarker;
                states[shot.Owner] = owner;
            }
        }

        /// <summary>弾が外れたことを AfterStep に知らせる、クールタイムの印（AfterStep がもとのクールタイムにする）。</summary>
        private const int MissedCooldownMarker = -2;

        // 弾が当たって奪った: 消して、持ち主に奪ったものを持たせ、Q をすぐ使えるようにする（タレントスナッチを撃っている途中なら、その攻撃が
        // 終わるまでは、もとの Q のまま）。
        // ownerCombat は奪った人のこのティックの戦闘の値（もとの Q のスタック数とクールタイム。アイテムで変わったものを含む）。
        private static void Steal(ref WorldObject shot, List<CharacterState> states, StealKind kind, int source, int uses, CombatTuning ownerCombat)
        {
            shot.Ended = true;
            shot.Stored = 1;
            CharacterState owner = states[shot.Owner];
            if (owner.Combat.IsWaitingToRespawn)
            {
                return;
            }
            owner.Combat.StealKind = kind;
            owner.Combat.StealSource = source;
            owner.Combat.StealUses = uses;
            owner.Combat.StealSerial = 0;
            owner.Combat.StealFromSerial = owner.Combat.AttackSerial;
            // もとの Q のスタックとクールタイムを、奪っている間も裏で数える（マガジンマガジンでスタックが増えたとき、奪った技を使い切った
            // 後にクールタイムなしで使えてしまわないように。ユーザーの指示、2026-11-05。UpdateSteal）。
            int cooldown = owner.Combat.Special1CooldownTicksLeft;
            owner.Combat.StealSavedSpent = Math.Max(1, owner.Combat.Special1Spent);
            owner.Combat.StealSavedCooldown = cooldown > 0 ? cooldown : 0;
            owner.Combat.StealSavedMax = Math.Max(1, ownerCombat.Special1MaxCharges);
            owner.Combat.StealSavedCooldownTicks = ownerCombat.Special1CooldownTicks;
            owner.Combat.Special1Spent = 0;
            owner.Combat.Special1CooldownTicksLeft = 0;
            owner.Combat.StealCount++;
            states[shot.Owner] = owner;
        }

        /// <summary>
        /// 奪えるステージのギミックの種類か（広い所を覆う物と、動く足場・扉は奪えない。ユーザーの回答、2026-10-28）。コイルガンも奪える
        /// （2026-11-25 の要望。置いたコイルガンも触れると中に収まって撃ち出す）。
        /// </summary>
        public static bool IsStealable(in StageZone zone)
        {
            switch (zone.Kind)
            {
                case StageZoneKind.CoilGun:
                case StageZoneKind.JumpPad:
                case StageZoneKind.Updraft:
                case StageZoneKind.BoostRing:
                case StageZoneKind.SpeedLane:
                case StageZoneKind.Launcher:
                case StageZoneKind.Bumper:
                case StageZoneKind.Hazard:
                    return true;
                case StageZoneKind.Gust:
                    // 周期のある風（つむじ風）だけ。いつも吹いているビル風・下降気流は奪えない。路地裏の放流の激流（StageZone.Torrent）も
                    // 奪えない（2026-12-02 の要望。ステージの端から端まで流す大きな流れなので、置くと試合が壊れる）。放流の水（周期のある水）は
                    // もともと奪えない種類。
                    return zone.Period > 0 && !zone.Torrent;
                default:
                    return false;
            }
        }

        // 点 point（半径 radius）が触れている、奪えるギミックの番号（なければ -1）。危険は、噴き出している柱だけ。
        private static int StealableZoneAt(IReadOnlyList<StageZone> zones, Vector2 point, float radius, int tick, int seed)
        {
            var position = new Vector3(point.X, point.Y, 0f);
            var half = new Vector2(radius, radius);
            for (int i = 0; i < zones.Count; i++)
            {
                StageZone zone = zones[i].At(tick);
                if (!IsStealable(zone) || !zone.Overlaps(position, half))
                {
                    continue;
                }
                if (zone.Kind == StageZoneKind.Hazard)
                {
                    if (!StageZones.HazardColumnAt(zone, tick, seed, out float minX, out float maxX) || point.X + radius < minX || point.X - radius > maxX)
                    {
                        continue;
                    }
                }
                return i;
            }
            return -1;
        }

        // 点 point が触れている仕掛けの番号（なければ -1）: 発射装置・ピッチャーマシンの本体か、赤外線のレーダー（撃った後の待ちの間は消えて
        // いるので、本体だけ）。
        private static int TrapAt(IReadOnlyList<StageTrap> traps, StageState stage, Vector2 point, ThiefTuning tuning, int tick)
        {
            for (int i = 0; i < traps.Count; i++)
            {
                StageTrap trap = traps[i];
                // 鬼火の輪とドーナツフライヤー・森の動物・水族館のペンギンとアシカのボール・からくり屋敷の木人と鯉は奪えない（飛び回る物・ステージの外の装置・
                // 生き物で、置ける仕掛けではない）。
                if (trap.Kind == StageTrapKind.WispRing || trap.Kind == StageTrapKind.DonutFryer || trap.IsAnimal || trap.Kind == StageTrapKind.Penguin
                    || trap.Kind == StageTrapKind.BeachBall || trap.Kind == StageTrapKind.WoodenDummy || trap.Kind == StageTrapKind.Koi)
                {
                    continue;
                }
                if (Vector2.Distance(point, trap.Muzzle) <= tuning.TrapBodyRadius)
                {
                    return i;
                }
                bool reloading = stage != null && StageTraps.TryGetReload(trap, stage, i, tick, out _, out _);
                if (trap.Kind == StageTrapKind.Tripwire && !reloading && point.X >= trap.BeamMin.X - tuning.SnatchRadius
                    && point.X <= trap.BeamMax.X + tuning.SnatchRadius && point.Y >= trap.BeamMin.Y - tuning.SnatchRadius
                    && point.Y <= trap.BeamMax.Y + tuning.SnatchRadius)
                {
                    return i;
                }
            }
            return -1;
        }

        // ---------------------------------------------------------------- 置く

        // 奪ったギミック・仕掛けを、照準の方向の目の前に置く（持ち主の置いた物が上限なら、いちばん古いものを消す）。
        private static void Place(WorldObjects objects, in CharacterState state, int index, CharacterConfig config, int tick, ThiefContext context)
        {
            CombatState c = state.Combat;
            if (context == null || (c.StealKind != StealKind.Zone && c.StealKind != StealKind.Trap))
            {
                return;
            }
            ThiefTuning tuning = config.Skills.Thief;
            Vector2 direction = SkillRules.AimDirection(state.Action.Aim, state.Facing, config.Wire.AimDeadzone);
            var center = new Vector2(state.Position.X, state.Position.Y);
            Vector2 body = new Vector2(config.Movement.HalfWidth, config.Movement.HalfHeight);
            WorldObject placed;
            if (c.StealKind == StealKind.Zone)
            {
                if (c.StealSource < 0 || c.StealSource >= context.Zones.Count)
                {
                    return;
                }
                StageZone source = context.Zones[c.StealSource];
                Vector2 half = PlacedHalfSize(source, tuning);
                // 体の縁から PlaceGap 先に、置く物の手前の縁がくるように（照準の方向に沿って）。
                float reach = MathF.Abs(direction.X) * (body.X + half.X) + MathF.Abs(direction.Y) * (body.Y + half.Y) + tuning.PlaceGap;
                placed = new WorldObject
                {
                    Kind = WorldObjectKind.PlacedZone, Owner = index, Slot = AttackSlot.Special1, Position = center + direction * reach,
                    End = half, Stored = c.StealSource, Variant = Mirrors(source.Direction, direction) ? (byte)1 : (byte)0,
                    SpawnTick = tick, ExpireTick = int.MaxValue,
                };
            }
            else
            {
                if (c.StealSource < 0 || c.StealSource >= context.Traps.Count)
                {
                    return;
                }
                StageTrap source = context.Traps[c.StealSource];
                Vector2 aimOf = source.Kind == StageTrapKind.Tripwire ? source.Direction : source.LaunchVelocity;
                placed = new WorldObject
                {
                    Kind = WorldObjectKind.PlacedTrap, Owner = index, Slot = AttackSlot.Special1,
                    Position = center + direction * tuning.TrapPlaceDistance, Stored = c.StealSource,
                    Variant = Mirrors(aimOf, direction) ? (byte)1 : (byte)0, SpawnTick = tick, ExpireTick = int.MaxValue,
                    // 置いた瞬間に 1 回撃つ（赤外線は、予告を済ませた形にする。0 は待っている印なので避ける）。
                    ChargeMilli = source.Kind == StageTrapKind.Tripwire ? (tick - source.ArmTicks != 0 ? tick - source.ArmTicks : -1) : 0,
                };
            }
            RemoveOldestPlaced(objects, index, tuning.MaxPlaced - 1);
            objects.Add(placed);
        }

        // 持ち主 owner の置いた物（ギミック・仕掛け）が keep を超えていれば、古いものから消す。
        private static void RemoveOldestPlaced(WorldObjects objects, int owner, int keep)
        {
            int count = 0;
            for (int o = objects.Count - 1; o >= 0; o--)
            {
                WorldObject item = objects[o];
                if (item.Owner != owner || item.Ended || (item.Kind != WorldObjectKind.PlacedZone && item.Kind != WorldObjectKind.PlacedTrap))
                {
                    continue;
                }
                count++;
                if (count > keep)
                {
                    item.Ended = true;
                    objects[o] = item;
                }
            }
        }

        // 元の向き source を、置く向き aim の側へ左右に反転するか（横の向きを持ち、照準と逆を向いているとき）。
        private static bool Mirrors(Vector2 source, Vector2 aim)
        {
            return MathF.Abs(source.X) > 0.01f && MathF.Abs(aim.X) > 0.01f && MathF.Sign(source.X) != MathF.Sign(aim.X);
        }

        /// <summary>置いたギミックの半分の大きさ（大きいものは縮める。危険は柱 1 本の幅）。</summary>
        public static Vector2 PlacedHalfSize(in StageZone source, ThiefTuning tuning)
        {
            float width = source.MaxX - source.MinX;
            float height = source.MaxY - source.MinY;
            if (source.Kind == StageZoneKind.Hazard)
            {
                return new Vector2(source.Width * 0.5f, MathF.Min(height, tuning.PlaceMaxHazardHeight) * 0.5f);
            }
            return new Vector2(MathF.Min(width, tuning.PlaceMaxSize) * 0.5f, MathF.Min(height, tuning.PlaceMaxSize) * 0.5f);
        }

        /// <summary>置いた危険の柱の幅・丸み・落ちてくる長さを、置いた範囲より小さくする余り（m。浮動小数の丸めで範囲を超えないように）。</summary>
        private const float PlacedFit = 1e-3f;

        /// <summary>
        /// 置いたギミック item（PlacedZone）の、ステージのギミックとしての値。元のギミック source の種類・強さ・周期で、置いた位置と大きさ、
        /// 左右の反転にする。周期のあるものは、置いたティックに効き始める（ばらつきはなくす）。動かない。
        /// </summary>
        public static StageZone PlacedZone(in StageZone source, in WorldObject item)
        {
            Vector2 half = item.End;
            Vector2 direction = item.Variant == 1 ? new Vector2(-source.Direction.X, source.Direction.Y) : source.Direction;
            StageZoneTiming timing = source.Timing;
            if (timing.Period > 0)
            {
                int phase = ((timing.Period - item.SpawnTick % timing.Period) % timing.Period + timing.Period) % timing.Period;
                timing = new StageZoneTiming(timing.Period, timing.ActiveTicks, phase, 0, Math.Min(timing.WarningTicks, timing.Period - timing.ActiveTicks));
            }
            float minX = item.Position.X - half.X;
            float maxX = item.Position.X + half.X;
            float minY = item.Position.Y - half.Y;
            float maxY = item.Position.Y + half.Y;
            // 危険の柱の幅・上の丸み・落ちてくる物の長さは、置いた範囲より PlacedFit だけ小さくする。half.X * 2 をそのまま使うと、位置によっては
            // 浮動小数の丸めで範囲の幅をわずかに超え、ギミックを作れずに試合が止まっていた（2026-11-25 の指摘: 研究所のプラズマ球・雪原の
            // つららなどを置くとフリーズ）。範囲の端の差と同じ値にしても、Unity（Mono）では引き算の精度が違って超えることがあるので、少し余らせる。
            bool hazard = source.Kind == StageZoneKind.Hazard;
            float width = hazard ? MathF.Max(PlacedFit, maxX - minX - PlacedFit) : 0f;
            float cap = hazard ? MathF.Max(0f, MathF.Min(source.CapHeight, maxY - minY - PlacedFit)) : 0f;
            float fall = hazard ? MathF.Max(0f, MathF.Min(source.FallLength, maxY - minY - PlacedFit)) : 0f;
            // 電気を帯びた危険（研究所のプラズマ球）は、電気も写す。真ん中のアンカーポイントも一緒に写るので（AddPlacedAnchors）、つないだ
            // ワイヤーは電気を帯びる（2026-11-25 の要望）。
            return new StageZone(source.Kind, minX, minY, maxX, maxY, direction, source.Power, source.Limit, timing, source.Target, width, default, 0, 0, cap, fall,
                source.Electric);
        }

        /// <summary>
        /// 置いたギミックのうち、電気を帯びた物（研究所のプラズマ球を写した物）の真ん中を、アンカーポイントにする（ステージのプラズマ球の
        /// 真ん中のアンカーと同じ。つないだワイヤーは電気を帯びる。StageZones.IsWireCharged。2026-11-25 の要望）。SimWorld が毎ティック、
        /// 動く足場の当たりを作った後に呼ぶ（次の SetPlatforms で消える）。置いた物は動かないので、ワイヤーの接続先は動かない物（0）。
        /// </summary>
        public static void AddPlacedAnchors(WorldCollision collision, IReadOnlyList<StageZone> stageZones, WorldObjects objects)
        {
            if (collision == null || stageZones == null || objects == null)
            {
                return;
            }
            int keep = stageZones.Count;
            for (int o = 0; o < objects.Count; o++)
            {
                WorldObject item = objects[o];
                if (item.Kind == WorldObjectKind.PlacedZone && !item.Ended && item.Stored >= 0 && item.Stored < keep && stageZones[item.Stored].Electric)
                {
                    collision.AddMovingAnchor(new Vector3(item.Position.X, item.Position.Y, 0f), 0f, 0);
                }
            }
        }

        /// <summary>
        /// 効かせるギミックの一覧 active を、ステージのギミック stageZones と、置いたギミック（objects の PlacedZone。番号の順）にする。
        /// SimWorld が毎ティックの初めに呼ぶ。states があれば、置いたギミックに置いた人のチームを持たせる（チーム対戦で、害のある面を
        /// 味方に効かせない。D-81）。
        /// </summary>
        public static void RefreshZones(List<StageZone> active, IReadOnlyList<StageZone> stageZones, WorldObjects objects,
            IReadOnlyList<CharacterState> states = null)
        {
            int keep = stageZones.Count;
            if (active.Count > keep)
            {
                active.RemoveRange(keep, active.Count - keep);
            }
            for (int o = 0; o < objects.Count; o++)
            {
                WorldObject item = objects[o];
                if (item.Kind == WorldObjectKind.PlacedZone && !item.Ended && item.Stored >= 0 && item.Stored < keep)
                {
                    StageZone placed = PlacedZone(stageZones[item.Stored], item);
                    int team = states != null && item.Owner >= 0 && item.Owner < states.Count ? states[item.Owner].Combat.Team : 0;
                    active.Add(team != 0 ? placed.WithOwnerTeam(team) : placed);
                }
            }
        }

        /// <summary>
        /// 置いたギミック zone（PlacedZone の値）の、効かせるギミックの一覧（RefreshZones。ステージのギミックの後に置いたギミックが番号の順に
        /// 並ぶ）での番号（なければ -1）。表示が、置いたコイルガンに収まっている人を探すのに使う（CombatState.CaptureZone はこの番号）。
        /// </summary>
        public static int PlacedZoneIndex(IReadOnlyList<StageZone> stageZones, WorldObjects objects, in StageZone zone)
        {
            if (stageZones == null || objects == null)
            {
                return -1;
            }
            int keep = stageZones.Count;
            int index = keep;
            for (int o = 0; o < objects.Count; o++)
            {
                WorldObject item = objects[o];
                if (item.Kind != WorldObjectKind.PlacedZone || item.Ended || item.Stored < 0 || item.Stored >= keep)
                {
                    continue;
                }
                if (PlacedZone(stageZones[item.Stored], item).Equals(zone))
                {
                    return index;
                }
                index++;
            }
            return -1;
        }

        /// <summary>置いた仕掛けの、向き（長さ 1。赤外線のミサイル）か打ち出す速度（ピッチャーマシン）。左右の反転を当てる。</summary>
        public static Vector2 PlacedTrapAim(StageTrap source, in WorldObject item)
        {
            Vector2 aim = source.Kind == StageTrapKind.Tripwire ? source.Direction : source.LaunchVelocity;
            return item.Variant == 1 ? new Vector2(-aim.X, aim.Y) : aim;
        }

        /// <summary>置いた赤外線のレーダーの範囲（元の発射口からの位置を、置いた発射口へ移して、左右の反転を当てる）。</summary>
        public static void PlacedBeam(StageTrap source, in WorldObject item, out Vector2 min, out Vector2 max)
        {
            Vector2 a = source.BeamMin - source.Muzzle;
            Vector2 b = source.BeamMax - source.Muzzle;
            if (item.Variant == 1)
            {
                a.X = -a.X;
                b.X = -b.X;
            }
            min = item.Position + Vector2.Min(a, b);
            max = item.Position + Vector2.Max(a, b);
        }

        /// <summary>置いた赤外線のミサイルが、ティック tick に飛んでいるか（位置）、予告の間か。</summary>
        public static bool TryGetPlacedMissile(StageTrap source, in WorldObject item, int tick, out bool arming, out Vector2 position)
        {
            arming = false;
            position = item.Position;
            int tripped = (int)item.ChargeMilli;
            if (source.Kind != StageTrapKind.Tripwire || item.ChargeMilli == 0)
            {
                return false;
            }
            int age = tick - (tripped + source.ArmTicks);
            if (age < 0)
            {
                arming = true;
                return true;
            }
            if (item.HitMask != 0 || age > source.FlightTicks)
            {
                return false;
            }
            position = PlacedMissileAt(source, item, age);
            return true;
        }

        private static Vector2 PlacedMissileAt(StageTrap source, in WorldObject item, int age)
        {
            float distance = MathF.Min(source.Range, source.Speed * age * SimTime.DeltaTime);
            return item.Position + PlacedTrapAim(source, item) * distance;
        }

        // 置いた仕掛け: 赤外線は、待っている間にレーダーに触れられたら予告の後に撃ち、ミサイルは最初に当たった人で消える（置いた瞬間に 1 回
        // 撃つ）。ピッチャーマシンは、置いたティックから周期ごとにボールを打ち出す（置いた人にも当たる。ステージの仕掛けと同じ）。
        private static void StepPlacedTrap(ref WorldObject item, WorldObjects objects, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            int tick, ThiefContext context)
        {
            if (context == null || item.Stored < 0 || item.Stored >= context.Traps.Count)
            {
                item.Ended = true;
                return;
            }
            StageTrap source = context.Traps[item.Stored];
            if (source.Kind == StageTrapKind.Pitcher)
            {
                if ((tick - item.SpawnTick) % source.Period == 0)
                {
                    objects.Add(new WorldObject
                    {
                        Kind = WorldObjectKind.TrapBall, Owner = item.Owner, Slot = item.Slot, Position = item.Position,
                        Velocity = PlacedTrapAim(source, item), SpawnTick = tick,
                        ExpireTick = tick + StageTrap.BallMaxFlightTicks + source.BlinkTicks, Variant = (byte)item.Stored,
                    });
                }
                return;
            }
            int tripped = (int)item.ChargeMilli;
            if (item.ChargeMilli != 0 && tick >= tripped + source.ArmTicks + source.FlightTicks + source.CooldownTicks)
            {
                item.ChargeMilli = 0;
                item.HitMask = 0;
                tripped = 0;
            }
            // チーム対戦では、置いた人のチームの人（置いた本人を含む）は赤外線に引っかからず、ミサイルにも当たらない（D-81）。
            int spared = OwnerTeam(states, item.Owner);
            if (item.ChargeMilli == 0)
            {
                PlacedBeam(source, item, out Vector2 min, out Vector2 max);
                for (int c = 0; c < states.Count; c++)
                {
                    if (StageZones.CanBeStruck(states[c]) && !Spared(states[c], spared) && Overlaps(states[c].Position, Half(configs[c]), min, max))
                    {
                        item.ChargeMilli = tick;
                        return;
                    }
                }
                return;
            }
            int age = tick - (tripped + source.ArmTicks);
            if (age <= 0 || age > source.FlightTicks || item.HitMask != 0)
            {
                return;
            }
            Vector2 from = PlacedMissileAt(source, item, age - 1);
            Vector2 to = PlacedMissileAt(source, item, age);
            int victim = -1;
            float best = float.MaxValue;
            for (int c = 0; c < states.Count; c++)
            {
                CharacterState state = states[c];
                if (!StageZones.CanBeStruck(state) || Spared(state, spared))
                {
                    continue;
                }
                Vector2 half = Half(configs[c]) + source.HalfSize;
                var p = new Vector2(state.Position.X, state.Position.Y);
                if (StageTraps.SweptBox(from, to, p - half, p + half, out float along) && along < best)
                {
                    best = along;
                    victim = c;
                }
            }
            if (victim < 0)
            {
                return;
            }
            Vector2 aim = PlacedTrapAim(source, item);
            CharacterState hit = states[victim];
            var velocity = new Vector3(aim.X * source.Knockback, aim.Y * source.Knockback + source.Knockback * StageTraps.MissileLiftRatio, 0f);
            StageZones.Strike(ref hit, velocity, source.Power, StageTraps.StrikeImmunityTicks, configs[victim].Wire);
            states[victim] = hit;
            item.HitMask = 1;
        }

        // 置いたピッチャーマシンのボール: 重力で落ち、地形で跳ね、止まったら点滅して消える（StageTrap と同じ動き）。触れた人は弾き返し、
        // 速いボールなら吹き飛ばす（StageTraps と同じ）。
        private static void StepTrapBall(ref WorldObject ball, ICollisionQuery ground, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            StageBounds? bounds, int tick, ThiefContext context)
        {
            int index = ball.Variant;
            if (context == null || index >= context.Traps.Count)
            {
                ball.Ended = true;
                return;
            }
            StageTrap source = context.Traps[index];
            if (ball.ChargeMilli == 0)
            {
                bool rolling = ball.Stored == 1;
                var half = new Vector3(source.HalfSize.X, source.HalfSize.Y, 0.5f);
                StageTrap.StepBall(ground, half, ref ball.Position, ref ball.Velocity, ref rolling);
                ball.Stored = rolling ? 1 : 0;
                if ((rolling && MathF.Abs(ball.Velocity.X) < StageTrap.BallStopSpeed) || tick - ball.SpawnTick >= StageTrap.BallMaxFlightTicks)
                {
                    ball.ChargeMilli = tick;
                    ball.ExpireTick = tick + source.BlinkTicks;
                }
                if (bounds.HasValue && !bounds.Value.Contains(new Vector3(ball.Position.X, ball.Position.Y, 0f)))
                {
                    ball.Ended = true;
                    return;
                }
            }
            if (ball.ChargeMilli != 0)
            {
                // 点滅している間は当たらない。
                return;
            }
            StageTraps.StrikeWithBall(source, ball.Position, ball.Velocity, states, configs, OwnerTeam(states, ball.Owner));
        }

        /// <summary>置いたピッチャーマシンのボールが点滅しているか（止まって消えるまで）。</summary>
        public static bool IsBlinking(in WorldObject ball)
        {
            return ball.Kind == WorldObjectKind.TrapBall && ball.ChargeMilli != 0;
        }

        // 置いた人 owner のチーム（チームなし・範囲の外なら 0）。
        private static int OwnerTeam(IReadOnlyList<CharacterState> states, int owner)
        {
            return owner >= 0 && owner < states.Count ? states[owner].Combat.Team : 0;
        }

        // チーム team（0 ならだれも）の人か。
        private static bool Spared(in CharacterState state, int team)
        {
            return team != 0 && state.Combat.Team == team;
        }

        private static Vector2 Half(CharacterConfig config)
        {
            return new Vector2(config.Movement.HalfWidth, config.Movement.HalfHeight);
        }

        private static bool Overlaps(Vector3 position, Vector2 half, Vector2 min, Vector2 max)
        {
            return position.X + half.X >= min.X && position.X - half.X <= max.X && position.Y + half.Y >= min.Y && position.Y - half.Y <= max.Y;
        }

        // ---------------------------------------------------------------- 分身（ミスディレクション）

        /// <summary>
        /// 分身を進める（SimWorld が全員を進めた後に呼ぶ。分身は E を出したティックに Fire が作る）。分身は EASY の CPU の、移動とワイヤーだけ
        /// （CloneInput）。
        /// ステージの外に出たら消える。
        /// </summary>
        public static void StepClones(SimWorld world, List<CharacterState> clones, List<CpuMotionMemory> minds, CpuMotion motion,
            List<CharacterState> states, CharacterSimulator simulator, IReadOnlyList<CharacterConfig> configs, StageBounds? bounds, int tick, int seed)
        {
            for (int i = 0; i < states.Count && i < clones.Count; i++)
            {
                CharacterState owner = states[i];
                if (owner.Combat.CloneTicksLeft <= 0)
                {
                    continue;
                }
                CharacterConfig config = configs[i];
                CharacterState clone = clones[i];
                CpuMotionMemory mind = minds[i];
                PlayerInput input = CloneInput(world, clone, i, config, motion, ref mind, tick, seed);
                minds[i] = mind;
                simulator.Step(ref clone, input, config, tick, seed);
                clones[i] = clone;
                if (bounds.HasValue && !bounds.Value.Contains(clone.Position))
                {
                    owner.Combat.CloneTicksLeft = 0;
                    states[i] = owner;
                }
            }
        }

        // 分身: 持ち主の今の位置・慣性・向き・接地（攻撃・ワイヤー・技の状態は持たない）。
        private static CharacterState SpawnClone(in CharacterState owner)
        {
            CharacterState clone = CharacterState.Spawn(owner.Position, owner.Facing);
            clone.Velocity = owner.Velocity;
            clone.Grounded = owner.Grounded;
            clone.AirJumpsUsed = owner.AirJumpsUsed;
            clone.PreviousButtons = InputButtons.None;
            return clone;
        }

        /// <summary>
        /// 分身の入力（ユーザーの指示、2026-10-29: CPU の EASY の動きのうち、移動とワイヤーだけ）: CPU と同じ考え方（CpuMotion）で目標を
        /// 選び（コイン・相手。落ちそうなら戻る、行き詰まったら歩き回る）、走る・跳ぶ・ワイヤーで向かう。攻撃・ガード・技は押さない。
        /// 持ち主は狙わない。覚えていること（mind）は分身と一緒に SimWorld が保存して巻き戻す。world は進めている途中のワールド
        /// （全員を進めた後の状態）、tick は進めているティック。
        /// </summary>
        public static PlayerInput CloneInput(SimWorld world, in CharacterState clone, int owner, CharacterConfig config, CpuMotion motion,
            ref CpuMotionMemory mind, int tick, int seed)
        {
            MatchPhase phase = world.Phase;
            if (phase != MatchPhase.Playing && phase != MatchPhase.Overtime)
            {
                mind.LastButtons = InputButtons.None;
                return default;
            }
            int key = unchecked(seed * 7919 + CloneSalt + owner);
            if (tick >= mind.NextDecisionTick)
            {
                motion.DecideGoal(world, clone, owner, key, tick, ref mind);
                mind.NextDecisionTick = tick + motion.Tuning.DecideEveryTicks;
            }
            CpuMotion.FollowTarget(world, tick, ref mind);
            float moveX = 0f;
            float moveY = 0f;
            InputButtons buttons = InputButtons.None;
            Vector2 aim = Vector2.Zero;
            motion.Steer(world, clone, config, key, tick, ref mind, ref moveX, ref moveY, ref buttons, ref aim);
            buttons &= InputButtons.Jump | InputButtons.Wire;
            mind.LastButtons = buttons;
            PlayerInput input = PlayerInput.FromAxes(Math.Clamp(moveX, -1f, 1f), Math.Clamp(moveY, -1f, 1f), buttons);
            return aim != Vector2.Zero ? input.WithAim(aim) : input;
        }

        /// <summary>
        /// 分身に、ほかの人の攻撃の判定か、ステージの危険が当たったら、煙になって消す（透明はそのまま。ユーザーの回答、2026-10-28）。
        /// SimWorld が攻撃の命中の後に呼ぶ。
        /// </summary>
        public static void PopClones(List<CharacterState> clones, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            WorldObjects objects, int tick)
        {
            for (int i = 0; i < states.Count && i < clones.Count; i++)
            {
                CharacterState owner = states[i];
                if (owner.Combat.CloneTicksLeft <= 0)
                {
                    continue;
                }
                CharacterState clone = clones[i];
                bool popped = clone.Action.Kind == ActionKind.Hitstun || TouchedByAttack(clone, configs[i], states, configs, i);
                if (!popped)
                {
                    continue;
                }
                owner.Combat.CloneTicksLeft = 0;
                owner.Combat.ClonePopCount++;
                states[i] = owner;
                ThiefTuning tuning = configs[i].Skills.Thief;
                AddSmoke(objects, i, AttackSlot.Special2, new Vector2(clone.Position.X, clone.Position.Y), tuning.PuffRadius, tuning.PuffTicks, tick, 1);
            }
        }

        // 分身 clone（持ち主 owner の調整値 config）に、持ち主以外の人の、今出ている攻撃の判定が触れているか。
        private static bool TouchedByAttack(in CharacterState clone, CharacterConfig config, List<CharacterState> states,
            IReadOnlyList<CharacterConfig> configs, int owner)
        {
            var center = new Vector2(clone.Position.X, clone.Position.Y);
            var half = new Vector2(config.Movement.HalfWidth, config.Movement.HalfHeight);
            for (int a = 0; a < states.Count; a++)
            {
                CharacterState attacker = states[a];
                if (a == owner || attacker.Action.Kind != ActionKind.Attack || attacker.Combat.IsUntouchable)
                {
                    continue;
                }
                AttackData attack = configs[a].Combat.Get(attacker.Action.Attack);
                foreach (AttackHit hit in attack.Hits)
                {
                    if (!hit.IsActiveAt(attacker.Action.Ticks) || !attack.Uses(hit.Charge, attacker.Action.Charge))
                    {
                        continue;
                    }
                    HitResolver.Hitbox(attacker, hit, out Vector2 hitCenter, out Vector2 hitHalf);
                    if (HitShapes.Overlaps(hitCenter, hitHalf, HitResolver.HitAngle(attacker, hit), center, half))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- 詠唱（バンクハイスト）

        /// <summary>
        /// 詠唱を進める（SimWorld が拠点の確定の後に呼ぶ。pressed はこのティックに押したボタン）。もう一度 R を押したか、拠点が移ったら、
        /// 詠唱した長さのコインを得る（試合中だけ）。のけぞったら（CharacterSimulator が止める）得ない。
        /// </summary>
        public static void StepHeist(CoinLedger ledger, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs, ThiefContext context,
            int tick, bool playing, IReadOnlyList<InputButtons> pressed)
        {
            for (int i = 0; i < states.Count; i++)
            {
                CharacterState state = states[i];
                if (state.Combat.HeistTicks <= 0)
                {
                    continue;
                }
                if (state.Combat.IsWaitingToRespawn || state.Action.Kind == ActionKind.Hitstun)
                {
                    state.Combat.HeistTicks = 0;
                    states[i] = state;
                    continue;
                }
                bool again = state.Combat.HeistTicks > 1 && pressed != null && i < pressed.Count && (pressed[i] & InputButtons.Super) != 0;
                bool moved = context != null && context.BankSpotAt(tick) != state.Combat.HeistSpot;
                if (!again && !moved)
                {
                    state.Combat.HeistTicks++;
                    states[i] = state;
                    continue;
                }
                int coins = configs[i].Skills.Thief.HeistCoins(state.Combat.HeistTicks - 1);
                state.Combat.HeistTicks = 0;
                state.Combat.HeistPayoutCount++;
                state.Combat.HeistLastPayout = playing ? coins : 0;
                states[i] = state;
                if (playing && coins > 0)
                {
                    ledger.Reward(new CoinEventId(tick, CoinEventKind.Heist, i), states, i, coins);
                }
            }
        }

        // ---------------------------------------------------------------- ティックの終わり

        /// <summary>
        /// ティックの終わりの片付け（SimWorld が呼ぶ。configs は今の調整値、baseConfigs はもとの調整値、pressed はこのティックに押したボタン）:
        /// - コピーした技・奪ったギミック: 使い始めたら回数を減らし、使い終えたら（攻撃が終わり、連続技も終わったら）、もとの Q のクールタイムを
        ///   始める。弾が外れたときも、もとの Q のクールタイムを始める。
        /// - 透明と分身: 残りを減らし、R 以外の行動（攻撃・技・ガード・ワイヤー）・のけぞり・撃破・もう一度の E で解く。
        /// - 拠点の近くか（R を出せるか）を決める。
        /// </summary>
        public static void AfterStep(List<CharacterState> states, IReadOnlyList<CharacterConfig> configs, IReadOnlyList<CharacterConfig> baseConfigs,
            IReadOnlyList<InputButtons> pressed, ThiefContext context, int tick, bool playing)
        {
            for (int i = 0; i < states.Count; i++)
            {
                CharacterConfig baseConfig = baseConfigs[i];
                if (!IsThief(baseConfig))
                {
                    continue;
                }
                CharacterState state = states[i];
                UpdateSteal(ref state, baseConfig);
                UpdateInvisibility(ref state, baseConfig, pressed != null && i < pressed.Count ? pressed[i] : InputButtons.None);
                state.Combat.NearBank = playing && context != null && NearBank(state, context, baseConfig, tick);
                states[i] = state;
            }
        }

        private static void UpdateSteal(ref CharacterState state, CharacterConfig baseConfig)
        {
            ref CombatState c = ref state.Combat;
            if (c.Special1CooldownTicksLeft == MissedCooldownMarker)
            {
                c.Special1CooldownTicksLeft = baseConfig.Combat.Special1CooldownTicks;
            }
            if (c.StealKind == StealKind.None)
            {
                return;
            }
            bool inSpecial = state.Action.Kind == ActionKind.Attack && state.Action.Attack == AttackSlot.Special1 && c.AttackSerial != c.StealFromSerial;
            if (inSpecial && c.AttackSerial != c.StealSerial)
            {
                // コピーした技（置く技）を使い始めた（連続技の続きは数えない）。
                c.StealSerial = c.AttackSerial;
                if (c.ChainCount <= 1)
                {
                    c.StealUses--;
                }
            }
            bool busy = inSpecial || c.ChainCount > 0 || (c.Holding && c.HoldSlot == AttackSlot.Special1);
            if (c.StealUses > 0 || busy)
            {
                CountSavedCooldown(ref c);
                return;
            }
            c.StealKind = StealKind.None;
            c.StealSource = 0;
            c.StealSerial = 0;
            c.StealFromSerial = 0;
            c.ChainTicksLeft = 0;
            // 奪った技を使い切った（本来クールタイムが始まるとき）: 裏で数えていたもとの Q のスタックとクールタイムに戻し、止めていた
            // クールタイムを続きから数える。
            int full = c.StealSavedCooldownTicks > 0 ? c.StealSavedCooldownTicks : baseConfig.Combat.Special1CooldownTicks;
            if (c.StealSavedMax > 1)
            {
                c.Special1Spent = Math.Max(1, c.StealSavedSpent);
                c.Special1CooldownTicksLeft = c.StealSavedCooldown > 0 ? c.StealSavedCooldown : full;
            }
            else
            {
                c.Special1Spent = 0;
                c.Special1CooldownTicksLeft = full;
            }
            c.StealSavedSpent = 0;
            c.StealSavedCooldown = 0;
            c.StealSavedMax = 0;
            c.StealSavedCooldownTicks = 0;
        }

        /// <summary>
        /// 奪っている間に、もとの Q のクールタイムを裏で 1 ティック数える。使えるスタックが「スタック数 − 1」より少ない間だけ数え、
        /// 「スタック数 − 1」に届いたら止めて待つ（奪った技の分の 1 つは、使い切ってから戻す。ユーザーの指示、2026-11-05）。
        /// </summary>
        public static void CountSavedCooldown(ref CombatState c)
        {
            if (c.StealKind == StealKind.None || c.StealSavedMax <= 1)
            {
                return;
            }
            int target = c.StealSavedMax - 1;
            if (c.StealSavedMax - c.StealSavedSpent >= target)
            {
                // 届いている: その時点で止めて待つ。
                return;
            }
            if (c.StealSavedCooldown <= 0)
            {
                c.StealSavedCooldown = c.StealSavedCooldownTicks;
            }
            c.StealSavedCooldown--;
            if (c.StealSavedCooldown <= 0)
            {
                c.StealSavedSpent = Math.Max(0, c.StealSavedSpent - 1);
                c.StealSavedCooldown = 0;
            }
        }

        private static void UpdateInvisibility(ref CharacterState state, CharacterConfig baseConfig, InputButtons pressed)
        {
            ref CombatState c = ref state.Combat;
            if (c.InvisibleTicksLeft <= 0 && c.CloneTicksLeft <= 0)
            {
                return;
            }
            int full = baseConfig.Skills.Thief.MisdirectionTicks;
            bool started = c.InvisibleTicksLeft == full;
            bool acted = state.Action.Kind == ActionKind.Guard || state.Action.Kind == ActionKind.Hitstun
                || (state.Action.Kind == ActionKind.Attack && state.Action.Attack != AttackSlot.Special2 && state.Action.Attack != AttackSlot.Super)
                || (c.Holding && c.HoldSlot != AttackSlot.Super)
                || state.Wire.Phase == WirePhase.Firing || state.Wire.Phase == WirePhase.Attached
                || c.IsWaitingToRespawn || c.HasLeft;
            bool again = !started && (pressed & InputButtons.Special2) != 0;
            if (acted || again)
            {
                c.InvisibleTicksLeft = 0;
                c.CloneTicksLeft = 0;
                return;
            }
            if (c.InvisibleTicksLeft > 0)
            {
                c.InvisibleTicksLeft--;
            }
            if (c.CloneTicksLeft > 0)
            {
                c.CloneTicksLeft--;
            }
            if (c.InvisibleTicksLeft == 0)
            {
                // 透明が終わったら、分身も消える（どちらも 3 秒）。
                c.CloneTicksLeft = 0;
            }
        }

        /// <summary>キャラクター state（調整値 config）が、進めた後のティック tick の拠点の近く（ThiefTuning.HeistRange）にいるか。</summary>
        public static bool NearBank(in CharacterState state, ThiefContext context, CharacterConfig config, int tick)
        {
            int spot = context.BankSpotAt(tick);
            if (spot < 0 || state.Combat.IsWaitingToRespawn)
            {
                return false;
            }
            Vector2 bank = context.BankSpots[spot].Position;
            return Vector2.Distance(new Vector2(state.Position.X, state.Position.Y), bank) <= config.Skills.Thief.HeistRange;
        }
    }
}
