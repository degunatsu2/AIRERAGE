using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Physics;

namespace Airerage.Core.Simulation
{
    // からくり屋敷の仕掛けの決まり（2026-12-08 の要望）。
    // - 木人（StageTrapKind.WoodenDummy）: 攻撃の判定が重なると（HitResolver から StrikeDummies。同じ攻撃の同じ判定では 1 回だけ）、
    //   吹き飛びの強さに応じて揺れる（根元を軸に、ばねと減衰で戻る）。揺れている木人に触れた人は、揺れの勢いに応じた強さで弾き返される
    //   （止まっていても軽く押し返す。バンパーと同じ決まり）。吹き飛びが BreakKnockback 以上の攻撃なら根元から折れ、その吹き飛びで
    //   重力のある放物線を飛ぶ（地形で跳ねる）。飛ぶ体が速い間は、触れた人（折った人を除く）にその攻撃の威力と吹き飛びを当て（折った人の
    //   命中。コンボとコインもその人のもの）、ほかの木人にも同じ攻撃を当てる（強ければ続けて折れる）。折れてから RepairTicks で直る。
    // - 鯉（StageTrapKind.Koi）: 池の手前から橋を越えて奥へ跳ねる。遊ぶ面を横切っている間（跳ねの真ん中の半分）に体に重なった人は、鯉の進む向きに吹き飛び、威力の枚数のコインを落とす（ステージの危険）。
    public static partial class StageTraps
    {
        /// <summary>木人に触れた人を弾き返す強さ（m/s。止まっているとき）と、揺れの先の速さ 1 m/s あたりに足す強さ【仮】。</summary>
        public const float DummyBumpPower = 8f;
        public const float DummyBumpPerSwing = 2.2f;

        /// <summary>弾き返す強さの上限（m/s）【仮】。</summary>
        public const float DummyBumpMax = 26f;

        /// <summary>揺れの速さの上限（rad/s）【仮】。</summary>
        public const float DummyMaxSpin = 9f;

        /// <summary>鯉に当たったときの、上向きに足す速さ（吹き飛びの速さに対する割合）【仮】。</summary>
        public const float KoiLiftRatio = 0.6f;

        /// <summary>
        /// 攻撃した人 attacker の判定（中心 center、半分の大きさ half。同じ攻撃の同じ判定の印 key）が重なった、立っている木人に攻撃を当てる
        /// （HitResolver から）。knock は世界の向きの吹き飛び（m/s。倍率を掛けた後）、damage は威力。当てたら true（攻撃した人は止まる）。
        /// </summary>
        public static bool StrikeDummies(IReadOnlyList<StageTrap> traps, StageState stage, int attacker, int key, Vector2 center, Vector2 half,
            Vector2 knock, int damage, AttackHit data, int tick)
        {
            if (traps == null || stage == null)
            {
                return false;
            }
            bool struck = false;
            for (int i = 0; i < traps.Count; i++)
            {
                StageTrap trap = traps[i];
                if (trap.Kind != StageTrapKind.WoodenDummy)
                {
                    continue;
                }
                DummyState dummy = stage.DummyOf(i);
                if (dummy.Broken || dummy.HasKey(key))
                {
                    continue;
                }
                Vector2 body = trap.DummyCenterAt(dummy.Angle);
                if (MathF.Abs(body.X - center.X) >= half.X + trap.HalfSize.X || MathF.Abs(body.Y - center.Y) >= half.Y + trap.HalfSize.Y)
                {
                    continue;
                }
                dummy.AddKey(key);
                // 吹き飛びが真上・真下なら、判定の中心から木人へ向かう向きに揺らす。
                float side = MathF.Abs(knock.X) > 0.05f ? MathF.Sign(knock.X) : (body.X >= center.X ? 1f : -1f);
                Hit(trap, ref dummy, i, attacker, knock, side, damage, data.HitstopTicks, data.HitstunTicks, data.Gauge, tick);
                stage.SetDummy(i, dummy);
                struck = true;
            }
            return struck;
        }

        // 木人に攻撃（吹き飛び knock・威力 damage）を当てる: 強ければ折れて飛び、弱ければ side の向きに揺れる。
        private static void Hit(StageTrap trap, ref DummyState dummy, int index, int attacker, Vector2 knock, float side, int damage, int hitstop,
            int hitstun, int gauge, int tick)
        {
            float strength = knock.Length();
            if (strength >= trap.BreakKnockback)
            {
                Vector2 body = trap.DummyCenterAt(dummy.Angle);
                float roll = dummy.Angle;
                dummy = new DummyState
                {
                    BrokenTick = Math.Max(1, tick),
                    Position = body,
                    Velocity = knock,
                    Roll = roll,
                    // 横へ飛ぶ向きに倒れ込むように回る（右へ飛ぶなら時計回り＝傾きが正の向き）。
                    RollSpeed = side * strength * StageTrap.DummyTumblePerKnockback,
                    BreakerSlot = attacker + 1,
                    Damage = Math.Max(1, damage),
                    Knock = knock,
                    HitstopTicks = hitstop,
                    HitstunTicks = hitstun,
                    Gauge = gauge,
                    DummyMask = 1u << index,
                    Key0 = dummy.Key0,
                    Key1 = dummy.Key1,
                    Key2 = dummy.Key2,
                    Key3 = dummy.Key3,
                };
                return;
            }
            dummy.Spin = Math.Clamp(dummy.Spin + side * strength * StageTrap.DummySwingPerKnockback, -DummyMaxSpin, DummyMaxSpin);
        }

        /// <summary>
        /// 木人 trap のワイヤーのアンカー（立っている間の、揺れる体の真ん中。折れている間はない。2026-12-08 の要望で木人にもつながる）。
        /// </summary>
        public static bool TryGetDummyAnchor(StageTrap trap, DummyState dummy, out Vector2 center)
        {
            if (trap.Kind != StageTrapKind.WoodenDummy || dummy.Broken)
            {
                center = Vector2.Zero;
                return false;
            }
            center = trap.DummyCenterAt(dummy.Angle);
            return true;
        }

        /// <summary>
        /// 木人をティック tick（進めた後のティック）に進める: 立っている木人は揺れて、触れた人を弾き返す。折れた木人は飛んで、速い間は触れた人と
        /// ほかの木人に攻撃を当てる（人への命中は hits に足す。HitResolver が当てる）。折れてから RepairTicks で直る。
        /// </summary>
        public static void StepDummies(IReadOnlyList<StageTrap> traps, StageState stage, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            ICollisionQuery collision, StageBounds? bounds, int tick, List<HitRecord> hits)
        {
            if (traps == null || stage == null)
            {
                return;
            }
            for (int i = 0; i < traps.Count; i++)
            {
                StageTrap trap = traps[i];
                if (trap.Kind != StageTrapKind.WoodenDummy)
                {
                    continue;
                }
                DummyState dummy = stage.DummyOf(i);
                if (dummy.Broken)
                {
                    if (tick - dummy.BrokenTick >= trap.RepairTicks)
                    {
                        // 直った（立って止まった木人。前の攻撃の印も消す）。
                        stage.SetDummy(i, default);
                        continue;
                    }
                    Fly(trap, ref dummy, collision, bounds);
                    if (dummy.Velocity.Length() >= StageTrap.DummyMinHarmSpeed)
                    {
                        StrikeWithDummy(traps, stage, i, ref dummy, states, configs, tick, hits);
                    }
                    stage.SetDummy(i, dummy);
                    continue;
                }
                Swing(ref dummy);
                BumpPlayers(trap, dummy, states, configs);
                stage.SetDummy(i, dummy);
            }
        }

        // 立っている木人の揺れ（ばねと減衰。速さを先に更新する）。ほとんど止まったら、止まった状態（既定の値）に戻す。
        private static void Swing(ref DummyState dummy)
        {
            if (dummy.Angle == 0f && dummy.Spin == 0f)
            {
                return;
            }
            float dt = SimTime.DeltaTime;
            dummy.Spin += (-StageTrap.DummySpring * dummy.Angle - StageTrap.DummyDamping * dummy.Spin) * dt;
            dummy.Angle += dummy.Spin * dt;
            if (MathF.Abs(dummy.Angle) > StageTrap.DummyMaxAngle)
            {
                // 傾きの上限で、跳ね返るように戻る。
                dummy.Angle = MathF.Sign(dummy.Angle) * StageTrap.DummyMaxAngle;
                dummy.Spin = -dummy.Spin * 0.5f;
            }
            if (MathF.Abs(dummy.Angle) < 0.002f && MathF.Abs(dummy.Spin) < 0.02f)
            {
                dummy.Angle = 0f;
                dummy.Spin = 0f;
            }
        }

        // 立っている木人に触れた人を、木人の中心から外向き（少し上向きを足す）に弾き返す。揺れの先が人へ向かって動いているほど強い。
        private static void BumpPlayers(StageTrap trap, DummyState dummy, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs)
        {
            Vector2 body = trap.DummyCenterAt(dummy.Angle);
            for (int c = 0; c < states.Count; c++)
            {
                CharacterState state = states[c];
                if (!StageZones.CanBeHitByStage(state) || state.Combat.IsUntouchable
                    || !Overlaps(state.Position, Half(configs[c]), body - trap.HalfSize, body + trap.HalfSize))
                {
                    continue;
                }
                float dx = state.Position.X - body.X;
                float side = MathF.Abs(dx) > 0.05f ? MathF.Sign(dx) : (dummy.Spin >= 0f ? 1f : -1f);
                // 揺れの先（木人の高さ 2 倍の所）の横の速さのうち、人へ向かう分。
                float toward = MathF.Max(0f, dummy.Spin * trap.HalfSize.Y * 2f * side);
                float power = MathF.Min(DummyBumpMax, DummyBumpPower + toward * DummyBumpPerSwing);
                Vector2 normal = Vector2.Normalize(new Vector2(side, 0.35f));
                if (StageZones.BumpAlong(ref state, normal, power))
                {
                    states[c] = state;
                }
            }
        }

        // 折れて飛ぶ木人: 重力で落ち、動かない地形で跳ねる（横の速さは少し残す）。撃破の線より下に出たら止める（直るのを待つ）。
        private static void Fly(StageTrap trap, ref DummyState dummy, ICollisionQuery collision, StageBounds? bounds)
        {
            float dt = SimTime.DeltaTime;
            if (bounds.HasValue && dummy.Position.Y < bounds.Value.MinY - 4f)
            {
                dummy.Velocity = Vector2.Zero;
                dummy.RollSpeed = 0f;
                return;
            }
            dummy.Velocity.Y -= StageTrap.DummyGravity * dt;
            // 飛ぶ体の当たりは、幹の太さの四角（回っても同じ大きさ）。
            float r = trap.HalfSize.X;
            var half = new Vector3(r, r, 0.4f);
            Vector2 position = dummy.Position;
            if (MoveDummyAxis(collision, ref position, half, dummy.Velocity.X * dt, true))
            {
                dummy.Velocity.X = -dummy.Velocity.X * StageTrap.DummyRestitution;
                dummy.RollSpeed = -dummy.RollSpeed * 0.5f;
            }
            if (MoveDummyAxis(collision, ref position, half, dummy.Velocity.Y * dt, false))
            {
                bool landed = dummy.Velocity.Y < 0f;
                dummy.Velocity.Y = -dummy.Velocity.Y * StageTrap.DummyRestitution;
                if (landed)
                {
                    dummy.Velocity.X *= StageTrap.DummyBounceFriction;
                    dummy.RollSpeed *= StageTrap.DummyBounceFriction;
                    if (MathF.Abs(dummy.Velocity.Y) < 1.5f)
                    {
                        // 地面に横たわる: 転がって止まる。
                        dummy.Velocity.Y = 0f;
                        dummy.Velocity.X = MathF.Abs(dummy.Velocity.X) < 0.3f ? 0f : dummy.Velocity.X * 0.9f;
                        dummy.RollSpeed = MathF.Abs(dummy.RollSpeed) < 0.2f ? 0f : dummy.RollSpeed * 0.85f;
                    }
                }
            }
            dummy.Position = position;
            dummy.Roll += dummy.RollSpeed * dt;
        }

        private static bool MoveDummyAxis(ICollisionQuery collision, ref Vector2 position, Vector3 half, float distance, bool horizontal)
        {
            if (distance == 0f)
            {
                return false;
            }
            var delta = horizontal ? new Vector3(distance, 0f, 0f) : new Vector3(0f, distance, 0f);
            if (collision != null && collision.SweepBox(new Vector3(position.X, position.Y, 0f), half, delta, out CastHit hit))
            {
                float moved = MathF.Sign(distance) * MathF.Max(0f, hit.Distance - 0.01f);
                position += horizontal ? new Vector2(moved, 0f) : new Vector2(0f, moved);
                return true;
            }
            position += horizontal ? new Vector2(distance, 0f) : new Vector2(0f, distance);
            return false;
        }

        // 飛ぶ木人 index が、触れた人（折った人を除く。1 人 1 回）とほかの立っている木人（1 本 1 回）に、運んでいる攻撃を当てる。
        private static void StrikeWithDummy(IReadOnlyList<StageTrap> traps, StageState stage, int index, ref DummyState dummy, List<CharacterState> states,
            IReadOnlyList<CharacterConfig> configs, int tick, List<HitRecord> hits)
        {
            StageTrap trap = traps[index];
            float r = trap.HalfSize.X;
            // 飛ぶ体の当たりは、幹の長さの半分ほどの丸い範囲（回っている棒の届く所）。
            float reach = MathF.Max(r, trap.HalfSize.Y * 0.75f);
            int breaker = dummy.Breaker;
            int facing = dummy.Knock.X >= 0f ? 1 : -1;
            AttackHit data = null;
            if (hits != null && breaker >= 0 && breaker < states.Count)
            {
                for (int v = 0; v < states.Count && v < 32; v++)
                {
                    if (v == breaker || (dummy.HitMask & (1u << v)) != 0 || states[v].Combat.IsUntouchable || !StageZones.CanBeHitByStage(states[v]))
                    {
                        continue;
                    }
                    Vector2 half = Half(configs[v]);
                    if (MathF.Abs(states[v].Position.X - dummy.Position.X) >= half.X + reach
                        || MathF.Abs(states[v].Position.Y - dummy.Position.Y) >= half.Y + reach)
                    {
                        continue;
                    }
                    data ??= new AttackHit
                    {
                        Damage = dummy.Damage,
                        Gauge = dummy.Gauge,
                        HitstopTicks = dummy.HitstopTicks,
                        HitstunTicks = dummy.HitstunTicks,
                        KnockbackX = MathF.Abs(dummy.Knock.X),
                        KnockbackY = dummy.Knock.Y,
                    };
                    hits.Add(new HitRecord(breaker, v, AttackSlot.Ground, 0, data, facing, AttackPower.Normal, fromObject: true));
                    dummy.HitMask |= 1u << v;
                }
            }
            for (int j = 0; j < traps.Count && j < 32; j++)
            {
                if (j == index || traps[j].Kind != StageTrapKind.WoodenDummy || (dummy.DummyMask & (1u << j)) != 0)
                {
                    continue;
                }
                DummyState other = stage.DummyOf(j);
                if (other.Broken)
                {
                    continue;
                }
                StageTrap otherTrap = traps[j];
                Vector2 body = otherTrap.DummyCenterAt(other.Angle);
                if (MathF.Abs(body.X - dummy.Position.X) >= otherTrap.HalfSize.X + reach
                    || MathF.Abs(body.Y - dummy.Position.Y) >= otherTrap.HalfSize.Y + reach)
                {
                    continue;
                }
                dummy.DummyMask |= 1u << j;
                float side = MathF.Abs(dummy.Knock.X) > 0.05f ? MathF.Sign(dummy.Knock.X) : (body.X >= dummy.Position.X ? 1f : -1f);
                Hit(otherTrap, ref other, j, breaker, dummy.Knock, side, dummy.Damage, dummy.HitstopTicks, dummy.HitstunTicks, dummy.Gauge, tick);
                // 続けて折れた木人は、この木人が当てた人には当たらない（同じ攻撃が 2 回当たらないように）。
                if (other.Broken)
                {
                    other.HitMask |= dummy.HitMask;
                    other.DummyMask |= dummy.DummyMask;
                }
                stage.SetDummy(j, other);
            }
        }

        // 跳ねている鯉: 遊ぶ面を横切っている間（跳ねの真ん中の半分）に体に重なった人は、鯉の進む向き（横向きを強く）に吹き飛び、威力の枚数のコインを落とす。
        private static void StepKoi(StageTrap trap, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs, int tick, int seed)
        {
            if (!trap.TryGetKoi(tick, seed, out int age, out Vector2 from, out Vector2 to, out Vector2 koi, out _, out _, out bool airborne) || !airborne
                || !trap.KoiCrossing(age))
            {
                return;
            }
            float sign = to.X >= from.X ? 1f : -1f;
            for (int c = 0; c < states.Count; c++)
            {
                CharacterState state = states[c];
                if (!StageZones.CanBeStruck(state) || !Overlaps(state.Position, Half(configs[c]), koi - trap.HalfSize, koi + trap.HalfSize))
                {
                    continue;
                }
                var knock = new Vector3(sign * trap.Knockback, trap.Knockback * KoiLiftRatio, 0f);
                StageZones.Strike(ref state, knock, trap.Power, StrikeImmunityTicks, configs[c].Wire);
                states[c] = state;
            }
        }
    }
}
