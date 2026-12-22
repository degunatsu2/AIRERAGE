using System;
using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;

namespace Airerage.Core.Match
{
    /// <summary>
    /// 試合の成績を数える（U-3。docs/23_quality_up_plan.md 6.14）。SimWorld.Step の終わりに、そのティックの命中（HitResolver.LastHits）・
    /// コインの取引（CoinLedger.Events）・状態から数える。数えるのは試合の間（Playing と Overtime）だけ。
    /// 状態（PlayerStats）は SimWorld が持ち、巻き戻しで一緒に戻すので、予測で動いた分を二重に数えない（docs/23 2.2 の 3）。
    /// ここで数えた値は、試合の結果（順位・コイン・勝敗）に使わない。
    /// </summary>
    public static class MatchStatsRules
    {
        /// <summary>攻撃を受けてからこのティック数の間は、速さを最高速度に数えない（吹き飛ばされた速さを除く）【仮】。</summary>
        public const int SpeedGraceTicks = 60;

        /// <summary>撃破の前このティック数（10 秒）の間に攻撃を当てていた人に、アシストを数える【仮】。</summary>
        public const int AssistWindowTicks = 10 * Airerage.Core.Common.SimTime.TicksPerSecond;

        /// <summary>
        /// 1 ティック分を数える。stats と states と before は同じ人数・同じ番号の順。before はこのティックを進める前の状態
        /// （ワイヤーをつないだ瞬間と、攻撃を始めた瞬間を見分ける。null なら数えない）。
        /// knockouts はこのティックの撃破（アシストを数える。null なら数えない）。
        /// active が false（カウントダウン・試合の後）なら何もしない。
        /// </summary>
        public static void Step(List<PlayerStats> stats, IReadOnlyList<CharacterState> states, IReadOnlyList<CharacterState> before,
            IReadOnlyList<HitRecord> hits, IReadOnlyList<CoinEvent> coinEvents, int tick, bool active,
            IReadOnlyList<KnockoutRecord> knockouts = null)
        {
            if (!active)
            {
                return;
            }
            int count = Math.Min(stats.Count, states.Count);
            if (hits != null)
            {
                for (int h = 0; h < hits.Count; h++)
                {
                    CountHit(stats, states, hits[h], count, tick);
                }
            }
            if (knockouts != null)
            {
                for (int k = 0; k < knockouts.Count; k++)
                {
                    CountAssists(stats, knockouts[k], count, tick);
                }
            }
            if (coinEvents != null)
            {
                for (int e = 0; e < coinEvents.Count; e++)
                {
                    CountCoins(stats, coinEvents[e], count);
                }
            }
            for (int i = 0; i < count; i++)
            {
                CharacterState state = states[i];
                PlayerStats s = stats[i];
                if (before != null && i < before.Count)
                {
                    CharacterState previous = before[i];
                    if (previous.Wire.Phase != WirePhase.Attached && state.Wire.Phase == WirePhase.Attached)
                    {
                        s.Wires++;
                    }
                    if (StartsAttack(previous, state))
                    {
                        s.AddUse(state.Action.Attack);
                    }
                }
                if (StaysAirborne(state))
                {
                    s.AirTicks++;
                    if (s.AirTicks > s.LongestAirTicks)
                    {
                        s.LongestAirTicks = s.AirTicks;
                    }
                }
                else
                {
                    s.AirTicks = 0;
                }
                if (CountsSpeed(state, tick))
                {
                    int speed = SpeedCm(state);
                    if (speed > s.TopSpeedCm)
                    {
                        s.TopSpeedCm = speed;
                    }
                }
                stats[i] = s;
            }
        }

        /// <summary>
        /// このティックに攻撃を始めたか（攻撃を始めるたびに進む CombatState.AttackSerial が変わり、攻撃中）。攻撃→攻撃のキャンセルで
        /// 同じ種類の攻撃を出し直しても数える。フラックの構え（AttackSerial が進まない）は数えない。
        /// </summary>
        public static bool StartsAttack(in CharacterState before, in CharacterState after)
        {
            return after.Action.Kind == ActionKind.Attack && after.Combat.AttackSerial != before.Combat.AttackSerial;
        }

        /// <summary>
        /// 地面に足をつけずに飛び続けている状態か（PlayerStats.AirTicks を続ける）。地面・梯子・撃破の後の復帰待ち・抜けた・脱落・メーデー・
        /// 捕まっている間は続けない。
        /// </summary>
        public static bool StaysAirborne(in CharacterState state)
        {
            CombatState combat = state.Combat;
            return !state.Grounded && !state.OnLadder && combat.RespawnTicksLeft <= 0 && !combat.HasLeft && !combat.Eliminated
                && !combat.IsAway && combat.CaptureTicks <= 0;
        }

        /// <summary>この状態の速さを、最高速度に数えるか（自分で動いている間だけ）。</summary>
        public static bool CountsSpeed(in CharacterState state, int tick)
        {
            CombatState combat = state.Combat;
            if (state.Action.Kind == ActionKind.Hitstun || combat.RespawnTicksLeft > 0 || combat.HasLeft || combat.Eliminated
                || combat.IsAway || combat.CaptureTicks > 0)
            {
                return false;
            }
            return !combat.HasLastAttacker || tick - combat.LastDamagedTick >= SpeedGraceTicks;
        }

        /// <summary>横と縦の速さ（cm/s。切り捨て）。</summary>
        public static int SpeedCm(in CharacterState state)
        {
            float x = state.Velocity.X;
            float y = state.Velocity.Y;
            float speed = (float)Math.Sqrt(x * x + y * y);
            if (!(speed > 0f))
            {
                return 0;
            }
            return speed >= 1e6f ? 100000000 : (int)(speed * 100f);
        }

        /// <summary>得たコインに数える取引か（拾った・報酬・ボーナス。移動の確定・ドロップ・預け入れは数えない）。</summary>
        public static bool IsEarning(CoinEventKind kind)
        {
            switch (kind)
            {
                case CoinEventKind.Pickup:
                case CoinEventKind.DamageReward:
                case CoinEventKind.KoReward:
                case CoinEventKind.CoinBonus:
                case CoinEventKind.Heist:
                case CoinEventKind.ItemBonus:
                case CoinEventKind.WispGift:
                case CoinEventKind.ChainBonus:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>確定したコインに数える取引か。</summary>
        public static bool IsBanking(CoinEventKind kind)
        {
            return kind == CoinEventKind.Bank || kind == CoinEventKind.RayBank || kind == CoinEventKind.ItemBank;
        }

        private static void CountHit(List<PlayerStats> stats, IReadOnlyList<CharacterState> states, in HitRecord hit, int count, int tick)
        {
            int attacker = hit.Attacker;
            int victim = hit.Victim;
            if (victim < 0 || victim >= count)
            {
                return;
            }
            switch (hit.Result)
            {
                case HitResult.Guarded:
                {
                    PlayerStats v = stats[victim];
                    v.Guards++;
                    stats[victim] = v;
                    return;
                }
                case HitResult.JustGuarded:
                {
                    PlayerStats v = stats[victim];
                    v.JustGuards++;
                    stats[victim] = v;
                    return;
                }
            }
            if (attacker < 0 || attacker >= count || attacker == victim)
            {
                return;
            }
            PlayerStats hurt = stats[victim];
            hurt.DamageTaken += Math.Max(0, hit.Damage);
            hurt.SetHitBy(attacker, tick + 1);
            stats[victim] = hurt;
            PlayerStats a = stats[attacker];
            a.Hits++;
            if (hit.IsFatalHit)
            {
                a.Fatals++;
            }
            a.Damage += Math.Max(0, hit.Damage);
            CombatState target = states[victim].Combat;
            if (target.HasLastAttacker && target.LastAttacker == attacker && target.ComboCount > a.MaxCombo)
            {
                a.MaxCombo = target.ComboCount;
            }
            if (a.MaxCombo < 1)
            {
                a.MaxCombo = 1;
            }
            stats[attacker] = a;
        }

        // 撃破された人に、手柄の人のほかに攻撃を当てていた人へアシストを数え、覚え書きを消す（次の撃破には数えない）。
        private static void CountAssists(List<PlayerStats> stats, in KnockoutRecord knockout, int count, int tick)
        {
            int victim = knockout.Victim;
            if (victim < 0 || victim >= count)
            {
                return;
            }
            PlayerStats fallen = stats[victim];
            for (int a = 0; a < Math.Min(count, PlayerStats.HitBySlots); a++)
            {
                int at = fallen.HitBy(a);
                fallen.SetHitBy(a, 0);
                if (at <= 0 || a == victim || a == knockout.Attacker || tick - (at - 1) > AssistWindowTicks)
                {
                    continue;
                }
                PlayerStats helper = stats[a];
                helper.Assists++;
                stats[a] = helper;
            }
            stats[victim] = fallen;
        }

        private static void CountCoins(List<PlayerStats> stats, in CoinEvent coin, int count)
        {
            int character = coin.Character;
            if (character < 0 || character >= count || coin.Amount <= 0)
            {
                return;
            }
            CoinEventKind kind = coin.Id.Kind;
            if (IsEarning(kind))
            {
                PlayerStats s = stats[character];
                s.CoinsEarned += coin.Amount;
                if (kind == CoinEventKind.ChainBonus)
                {
                    s.ChainCoins += coin.Amount;
                }
                stats[character] = s;
            }
            else if (IsBanking(kind))
            {
                PlayerStats s = stats[character];
                s.CoinsBanked += coin.Amount;
                stats[character] = s;
            }
        }
    }
}
