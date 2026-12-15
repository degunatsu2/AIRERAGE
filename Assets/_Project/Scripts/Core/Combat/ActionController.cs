using System;
using System.Numerics;
using Airerage.Core.Common;
using Airerage.Core.Input;
using Airerage.Core.Movement;
using Airerage.Core.Objects;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using Airerage.Core.Wire;

namespace Airerage.Core.Combat
{
    /// <summary>
    /// アクション状態の遷移とキャンセルの可否を1か所で決める（docs/01_game_design.md 6.2、6.3。docs/11_combat_plan.md T3-4）。
    /// のけぞりに入るのは命中のとき（HitResolver）。
    /// - 攻撃は Free のときに攻撃ボタンを押すと始まる（先行入力 AttackBufferTicks。種類と向きは押したときのスティックで決める）。
    ///   ワイヤーを射出中は始められない。
    ///   接続中に押すと、ワイヤーを解除して慣性を引き継ぎ、攻撃を始める（ワイヤー→攻撃。D-18、D-19）。
    /// - 種類は、地上なら方向に関係なく地上技、空中なら移動のスティックの向きで決める（上下を優先。【仮】。D-35）。
    /// - 攻撃中のキャンセル（同じティックに複数を押したら、ジャンプ → ワイヤー → 攻撃 の順に優先）:
    ///   - 攻撃→ジャンプ: その攻撃が当たっていて、ジャンプできる（地上か、空中ジャンプが残っている）とき（D-42）。
    ///   - 攻撃→ワイヤー: 攻撃のデータの WireCancelFromTick 以降で、ワイヤーを射出できて、クールタイムがないとき。
    ///     当たっていなくてもよい。使うとクールタイム（WireCancelCooldownTicks）が始まる（D-20、P-1）。
    ///   - 地上技→空中の攻撃: 地上技が当たっていて、空中にいるとき。回数に数えない（D-42）。
    ///   - 攻撃→攻撃: その攻撃が当たっていて、今の連携でまだ使っていないとき（1回まで。D-17）。地上技→地上技はできない。
    /// - 連携（攻撃→攻撃の回数）は、ワイヤーで接続したとき、攻撃がキャンセルされずに最後まで終わったとき、のけぞったとき、
    ///   Free で着地しているときに戻る。ジャンプのキャンセルでは戻らない（ユーザーとの合意、2026-10-13）。
    /// - ガード（T3-5。D-21）: Free のときにガードボタンを押すと、GuardTicks の間ガードする（全方向・空中可）。
    ///   クールタイム中・射出中はできない。接続中に押すと、ワイヤーを解除して慣性を引き継ぐ【仮】。攻撃とガードを同時に押したらガード。
    ///   ガードが終わってから GuardCooldownTicks の間は次のガードができない。攻撃を受けたときの結果は HitResolver が決める。
    ///   ガードの途中でも、攻撃・ワイヤーでキャンセルして動ける（ユーザーの要望、2026-10-13）。ただし攻撃をガードした後の
    ///   ガード硬直の間はできない（CancelFromTick）。キャンセルしてもガードは終わったことになり、クールタイムが始まる。
    /// - 攻撃中・のけぞり中・ガード中の移動・ジャンプ・ワイヤーの入力は無視する（ControlInput）。攻撃のデータが決める動きは ApplyMotion。
    /// - 特殊攻撃と必殺技（docs/13 T5-2、T5-3。D-53、D-55）: 出し方とキャンセルは通常攻撃と同じ（先行入力、ワイヤー→技、
    ///   ガード→技、当たったときの攻撃→技・技→攻撃）。ただし、攻撃（技を含む）→特殊攻撃・必殺技のキャンセルは、攻撃→攻撃の
    ///   1 回とは別枠で、数えず、1 回を使った後でもできる（当たったときだけ。ユーザーの要望、2026-10-15）。技→通常攻撃は 1 回に数える。
    ///   地上でも空中でも同じ技。違うのは使う条件だけ: 特殊攻撃はそれぞれのクールタイム（使い始めたときから数える）が 0 のとき、
    ///   必殺技はゲージが SuperGaugeCost 以上のとき（出したときに減る）。条件を満たさない間は出ず、先行入力の間に満たせば出る。
    ///   同じティックに複数を押したら、必殺技 → 特殊攻撃 2 → 特殊攻撃 1 → 通常攻撃 の順に優先する【仮】。
    /// - 長押しの技（AttackData.HoldMaxTicks。docs/13 T5-6）: 出せるときにボタンを押したままなら、技を出さずにためる（Free のまま
    ///   動ける。CombatState.Holding）。離したときに技を出し、ためた長さを ActionState.Charge に入れる。ためている間に攻撃を受けたり、
    ///   ほかの行動を始めたりしたら、ためるのをやめる（何も出ない）。AttackData.HoldRooted の技は、ためている間その場から動かない
    ///   （向きは変えられる。RISK TAKER のオールイン）。照準の方向に出す技（AttackData.AimHold）も同じ形で待ち、離した瞬間の照準の方向に
    ///   出す（ためても強くならない。2026-10-29）。
    /// - 攻撃を始めるたびに CombatState.AttackSerial を 1 増やす（攻撃 1 回ごとの番号）。
    /// - 走り続ける地上技（AttackData.Run。STORM RUNNER）: TotalTicks で終わらず、別の行動（ジャンプ・ワイヤー・ガード・空中の攻撃・
    ///   技）の入力で終わって、そのティックにその行動を始める（当たっていなくてもよい）。地上技の入力は無視する。だんだん加速し、
    ///   逆向きに入力すると反転する。足場が途切れたら・壁にぶつかったら浅い角度で跳ぶ（AfterMove）。
    /// - 行動の速さの強化（SpeedBoosts）の間は、攻撃のフレームを速く進める（ヒットストップ・のけぞり・ガードは速くしない）。
    /// - 効果中にもう一度出せる技（行動の速さの強化）は、効果中なら止めているクールタイムのままでも出せる（CanRecast）。
    /// - 続けて使える特殊攻撃（CombatTuning.Special1MaxCharges が 2 以上。ワープポータル）は、回数が残っていれば出せる。減っている間は
    ///   クールタイムごとに 1 つずつ戻る（C-6）。コズミックレイ（必殺技）は、自分のワープポータルが 2 つあるときだけ出せる。
    /// - JUGGERNAUT（2026-10-29）: ガードを押し続けるとガードを延ばせ（CombatTuning.GuardHoldMaxTicks）、地上ならガードしながら歩ける
    ///   （GuardWalk）。地上技は攻撃中も左右に動け（AttackData.Mobile）、押し続けている間は続き、長く押すとゆっくり上がる（HeldSustain）。
    ///   フラック（Q）は、構えていなければ構えるだけ（回数を使わない。構えの間は JuggernautRules.UpdateStance）、構えていれば撃つ。
    /// </summary>
    public static class ActionController
    {

        /// <summary>
        /// 移動の前に呼ぶ。攻撃中・のけぞり中ならティックを進めて、終わったら Free に戻す。攻撃中ならキャンセルを決める。
        /// Free なら攻撃を始めるかを決める。
        /// </summary>
        public static void Update(ref CharacterState state, in InputFrame input, CharacterConfig config)
        {
            CombatTuning combat = config.Combat;
            RememberSkillAim(ref state, input, combat);
            UpdateTimers(ref state, input, combat, config.Movement.MoveDeadzone);
            JuggernautRules.UpdateStance(ref state, input, config);
            if (state.Wire.Phase == WirePhase.Attached)
            {
                state.Combat.AttackCancelUsed = false;
            }
            if (state.Combat.Holding && UpdateHold(ref state, input, config))
            {
                return;
            }

            switch (state.Action.Kind)
            {
                case ActionKind.Hitstun:
                    state.Combat.AttackCancelUsed = false;
                    state.Action.Ticks++;
                    if (state.Action.Ticks < state.Action.Duration + 1)
                    {
                        return;
                    }
                    state.Action = default;
                    break;

                case ActionKind.Attack:
                    if (HoldKoCharge(ref state, input, combat))
                    {
                        // 撃破技をためている（判定の 1 ティック前で止まっている。S-8）。
                        return;
                    }
                    AdvanceAttack(ref state, config, input);
                    UpdateSustain(ref state, input, combat);
                    if (EndOnHit(ref state, config))
                    {
                        // 当たって攻撃を終えた。このティックから次の行動ができる。
                        break;
                    }
                    if (combat.Get(state.Action.Attack).Run)
                    {
                        if (UpdateRun(ref state, input, config))
                        {
                            return;
                        }
                        // 別の行動で走るのをやめた。このティックに、その行動を始める。
                        break;
                    }
                    if (state.Action.Ticks < LengthOf(state, config))
                    {
                        TryCancel(ref state, input, config);
                        return;
                    }
                    // キャンセルされずに最後まで終わった。
                    state.Action = default;
                    state.Combat.AttackCancelUsed = false;
                    break;

                case ActionKind.Guard:
                    state.Action.Ticks++;
                    if (state.Action.Ticks < state.Action.Duration || HoldsGuard(state, input, combat))
                    {
                        if (state.Action.Ticks >= state.Action.CancelFromTick)
                        {
                            TryCancelGuard(ref state, input, config);
                        }
                        return;
                    }
                    EndGuard(ref state, combat);
                    break;
            }

            if (state.Grounded)
            {
                state.Combat.AttackCancelUsed = false;
            }
            if (input.WasPressed(InputButtons.Guard) && state.Combat.GuardCooldownTicksLeft == 0 && state.Wire.Phase != WirePhase.Firing)
            {
                StartGuard(ref state, config);
                return;
            }
            if (state.Combat.AttackBufferTicksLeft == 0 || state.Wire.Phase == WirePhase.Firing)
            {
                return;
            }
            AttackSlot slot = BufferedSlot(state);
            if (!CanUse(state, slot, combat))
            {
                return;
            }
            if (TryBeginHold(ref state, slot, input, combat))
            {
                return;
            }
            if (state.Wire.Phase == WirePhase.Attached)
            {
                WireController.Release(ref state, WireReleaseReason.Attack, config.Wire);
            }
            StartAttack(ref state, slot, combat, input);
            TurnToAim(ref state, combat.Get(slot), config.Wire.AimDeadzone);
        }

        /// <summary>技の枠のボタン（特殊攻撃と必殺技。それ以外は攻撃ボタン）。</summary>
        public static InputButtons ButtonOf(AttackSlot slot)
        {
            switch (slot)
            {
                case AttackSlot.Special1: return InputButtons.Special1;
                case AttackSlot.Special2: return InputButtons.Special2;
                case AttackSlot.Super: return InputButtons.Super;
                default: return InputButtons.Attack;
            }
        }

        // 長押しの技で、ボタンを押したままなら、ためるのを始める（先行入力は使い切る）。始めたら true。
        private static bool TryBeginHold(ref CharacterState state, AttackSlot slot, in InputFrame input, CombatTuning combat)
        {
            if (!combat.Get(slot).HoldsBeforeFiring || !input.IsHeld(ButtonOf(slot)))
            {
                return false;
            }
            state.Combat.Holding = true;
            state.Combat.HoldSlot = slot;
            state.Combat.HoldTicks = 0;
            state.Combat.HoldVariant = 0;
            state.Combat.AttackBufferTicksLeft = 0;
            // 押したときに横を入れていれば、その向きを向く。ためている間は向きを変えられ、離したときの向きで出す。
            if (state.Combat.BufferedFacing != 0)
            {
                state.Facing = state.Combat.BufferedFacing;
                state.Combat.BufferedFacing = 0;
            }
            return true;
        }

        /// <summary>
        /// ためている技が、ためている間にワイヤー・攻撃のボタンで選ぶ技（PASTRY CHEF の E。SkillEffect.Cream）なら、押したボタンで
        /// 選び（ワイヤーはオレンジ、攻撃は抹茶。CombatState.HoldVariant）、そのボタンを入力から取り除く（ワイヤーを撃たず、攻撃も
        /// 出さない）。ActionController.Update の前に呼ぶ。
        /// </summary>
        public static void TakeHoldChoice(ref CharacterState state, ref InputFrame frame, ref PlayerInput input, CombatTuning combat)
        {
            if (!state.Combat.Holding || combat.Get(state.Combat.HoldSlot).Effect != SkillEffect.Cream)
            {
                return;
            }
            if (frame.WasPressed(InputButtons.Wire))
            {
                state.Combat.HoldVariant = (byte)CreamFlavor.Orange;
            }
            if (frame.WasPressed(InputButtons.Attack))
            {
                state.Combat.HoldVariant = (byte)CreamFlavor.Matcha;
            }
            const InputButtons taken = InputButtons.Wire | InputButtons.Attack;
            input = new PlayerInput(input.MoveX, input.MoveY, input.Buttons & ~taken, input.AimX, input.AimY, input.AimReach);
            frame = new InputFrame(input, state.PreviousButtons & ~taken);
        }

        /// <summary>その場から動かずにためている（AttackData.HoldRooted）か。移動・ジャンプ・ワイヤーの入力を無視する。</summary>
        public static bool IsRootedHold(in CharacterState state, CombatTuning combat)
        {
            return state.Combat.Holding && combat.Get(state.Combat.HoldSlot).HoldRooted;
        }

        // ためている技: 押している間はためる。離したら技を出す（出したら true）。Free でなくなったら、ためるのをやめる。
        private static bool UpdateHold(ref CharacterState state, in InputFrame input, CharacterConfig config)
        {
            CombatTuning combat = config.Combat;
            AttackSlot slot = state.Combat.HoldSlot;
            if (!state.Action.IsFree)
            {
                state.Combat.Holding = false;
                state.Combat.HoldTicks = 0;
                return false;
            }
            AttackData holding = combat.Get(slot);
            if (input.IsHeld(ButtonOf(slot)))
            {
                if (state.Combat.HoldTicks < holding.HoldMaxTicks)
                {
                    state.Combat.HoldTicks++;
                }
                // 長押しになった瞬間に出す技（離さなくても出る。SOLDERER のイナズマステップ。ユーザーの要望、2026-10-22）。
                if (!holding.FiresWhenCharged || !holding.IsCharged(state.Combat.HoldTicks))
                {
                    return false;
                }
            }
            int charge = state.Combat.HoldTicks;
            state.Combat.Holding = false;
            state.Combat.HoldTicks = 0;
            if (!CanUse(state, slot, combat) || state.Wire.Phase == WirePhase.Firing)
            {
                return false;
            }
            if (state.Wire.Phase == WirePhase.Attached)
            {
                WireController.Release(ref state, WireReleaseReason.Attack, config.Wire);
            }
            StartAttack(ref state, slot, combat, input);
            state.Action.Charge = charge;
            AttackData started = combat.Get(slot);
            TurnToAim(ref state, started, config.Wire.AimDeadzone);
            if (slot == AttackSlot.Special1 && started.ChainMax > 1)
            {
                AfterChainStep(ref state, combat);
            }
            return true;
        }

        // 照準の向きに出す技（AttackData.AimTurnsFacing）: 技の向きを照準（マウスポインター。ゲームパッドは右スティックか移動のスティック）の
        // 方向の長さ 1 にし、向きもそちらへ変える（照準がなければ向いている方向）。
        private static void TurnToAim(ref CharacterState state, AttackData attack, float deadzone)
        {
            if (!attack.AimTurnsFacing)
            {
                return;
            }
            state.Action.Aim = SkillRules.AimDirection(state.Combat.SkillAim, state.Facing, deadzone);
            if (MathF.Abs(state.Action.Aim.X) > 0.1f)
            {
                state.Facing = state.Action.Aim.X > 0f ? 1 : -1;
            }
        }

        /// <summary>
        /// 技を使う条件を満たしているか（特殊攻撃はクールタイムが 0、必殺技はゲージが足りる。通常攻撃はいつでも true）。
        /// 表示（使えるかどうか）にも使う。
        /// </summary>
        public static bool CanUse(in CharacterState state, AttackSlot slot, CombatTuning combat)
        {
            switch (slot)
            {
                case AttackSlot.Special1:
                    if (combat.Special1.Effect == SkillEffect.Flak && !JuggernautRules.CanFlak(state))
                    {
                        // フラックは地上でだけ（JUGGERNAUT の Q。構えている間も地上）。
                        return false;
                    }
                    return combat.Special1MaxCharges > 1 ? state.Combat.Special1Spent < combat.Special1MaxCharges
                        : state.Combat.Special1CooldownTicksLeft == 0 || CanRecast(state, slot, combat) || CanChain(state, combat);
                case AttackSlot.Special2:
                    return combat.Special2MaxCharges > 1 ? state.Combat.Special2Spent < combat.Special2MaxCharges
                        : state.Combat.Special2CooldownTicksLeft == 0 || CanRecast(state, slot, combat);
                case AttackSlot.Super:
                    // コズミックレイは、自分のワープポータルが 2 つないと出せない（docs/14 1.1）。バンクハイストは、拠点の近くでだけ
                    // （THIEF の R。ThiefRules が CombatState.NearBank を決める）。詠唱している間は、もう一度は出せない。
                    return state.Combat.Gauge >= combat.SuperGaugeCost
                        && (combat.Super.Effect != SkillEffect.CosmicRay || state.Combat.PortalCount >= 2)
                        && (combat.Super.Effect != SkillEffect.BankHeist || (state.Combat.NearBank && state.Combat.HeistTicks == 0));
                default: return true;
            }
        }

        /// <summary>
        /// 今の攻撃の長さ（ティック。ふつうは AttackData.TotalTicks。効果中にもう一度出した突風は、溜めと硬直の合計）。
        /// </summary>
        public static int LengthOf(in CharacterState state, CharacterConfig config)
        {
            if (state.Action.Recast)
            {
                SpeedBoostTuning boost = config.Skills.SpeedBoost;
                return boost.GustWindupTicks + boost.GustRecoveryTicks;
            }
            AttackData attack = config.Combat.Get(state.Action.Attack);
            if (attack.HeldSustain && state.Action.Charge >= 0)
            {
                // 押し続けている間は続く（離したら Charge が -1 になり、TotalTicks で終わる）。
                return Math.Max(attack.TotalTicks, attack.SustainMaxTicks);
            }
            return attack.TotalTicksFor(state.Action.Charge);
        }

        // 押し続けている間は続く技（AttackData.HeldSustain）: 押し続けた長さを Charge に数え、離したら -1 にする（もう続かない）。
        private static void UpdateSustain(ref CharacterState state, in InputFrame input, CombatTuning combat)
        {
            if (!combat.Get(state.Action.Attack).HeldSustain || state.Action.Charge < 0)
            {
                return;
            }
            state.Action.Charge = input.IsHeld(InputButtons.Attack) ? state.Action.Charge + 1 : -1;
        }

        // ガードを押し続けて延ばしているか（CombatTuning.GuardHoldMaxTicks まで。JUGGERNAUT）。
        private static bool HoldsGuard(in CharacterState state, in InputFrame input, CombatTuning combat)
        {
            return combat.GuardHoldMaxTicks > 0 && input.IsHeld(InputButtons.Guard) && state.Action.Ticks < combat.GuardHoldMaxTicks;
        }

        // 当たったら終える攻撃（AttackData.EndsOnHit。SOLDERER のストンピング）: 当たったときの動き（反動）を 1 回つけて、攻撃を終える。
        private static bool EndOnHit(ref CharacterState state, CharacterConfig config)
        {
            AttackData attack = config.Combat.Get(state.Action.Attack);
            if (!attack.EndsOnHit || !state.Action.Connected)
            {
                return false;
            }
            float scale = SpeedBoosts.ScaleOf(state, config);
            foreach (AttackMotion motion in attack.Motions)
            {
                if (motion.RequiresHit)
                {
                    state.Velocity.X = motion.VelocityX * state.Facing * scale;
                    state.Velocity.Y = motion.VelocityY * scale;
                    state.Grounded = state.Grounded && motion.VelocityY <= 0f;
                    break;
                }
            }
            state.Action = default;
            state.Combat.AttackCancelUsed = false;
            return true;
        }

        /// <summary>連続技（AttackData.ChainMax。特殊攻撃 1）の次を、今出せるか（続けて出せる時間の中で、回数が残っている）。</summary>
        public static bool CanChain(in CharacterState state, CombatTuning combat)
        {
            return combat.Special1.ChainMax > 1 && state.Combat.Special1CooldownTicksLeft == CombatState.CooldownWhileActive
                && state.Combat.ChainTicksLeft > 0 && state.Combat.ChainCount < combat.Special1.ChainMax;
        }

        // 連続技を 1 回出した後（ためた長さが決まってから）: 続けられるなら次を待ち（クールタイムを止める）、回数を使い切ったか長押しで
        // 出したなら終わり、出した回数 × クールタイムを数える。
        private static void AfterChainStep(ref CharacterState state, CombatTuning combat)
        {
            AttackData attack = combat.Special1;
            state.Combat.ChainCount++;
            if (attack.IsCharged(state.Action.Charge) || state.Combat.ChainCount >= attack.ChainMax)
            {
                EndChain(ref state.Combat, combat);
                return;
            }
            state.Combat.Special1CooldownTicksLeft = CombatState.CooldownWhileActive;
            state.Combat.ChainTicksLeft = attack.ChainWindowTicks;
        }

        /// <summary>連続技を終える（出した回数 × クールタイム。撃破で終えるときにも使う）。</summary>
        public static void EndChain(ref CombatState combat, CombatTuning tuning)
        {
            combat.Special1CooldownTicksLeft = Math.Max(1, combat.ChainCount) * tuning.Special1CooldownTicks;
            combat.ChainCount = 0;
            combat.ChainTicksLeft = 0;
        }

        /// <summary>
        /// 効果中にもう一度出せる技（行動の速さの強化。もう一度出すと強化を解いて突風を撃つ）を、今もう一度出せるか。
        /// </summary>
        public static bool CanRecast(in CharacterState state, AttackSlot slot, CombatTuning combat)
        {
            int cooldown = slot == AttackSlot.Special1 ? state.Combat.Special1CooldownTicksLeft
                : slot == AttackSlot.Special2 ? state.Combat.Special2CooldownTicksLeft : 0;
            return cooldown == CombatState.CooldownWhileActive && combat.Get(slot).Effect == SkillEffect.SpeedBoost
                && state.Combat.SpeedBoostTicksLeft > 0;
        }

        /// <summary>
        /// アクション中にシミュレーションへ渡す入力。攻撃中・のけぞり中・その場でためている間は、移動・ジャンプ・ワイヤーの入力を
        /// 無視する（空中では勢いのまま動く）。それ以外の Free ならそのまま（フラックの構えの間は動かない）。動ける攻撃（AttackData.Mobile）と、地上の歩けるガード
        /// （CombatTuning.GuardWalk。grounded は地上にいるか）は、左右の移動だけを残す（JUGGERNAUT）。
        /// </summary>
        public static PlayerInput ControlInput(in CharacterState state, PlayerInput input, CombatTuning combat, bool grounded = false)
        {
            if (state.Action.IsFree && !IsRootedHold(state, combat))
            {
                // フラックの構え（JUGGERNAUT の Q）の間は、その場から動かない（上下は弾道の段階を選ぶのに使う。JuggernautRules）。
                return state.Combat.FlakStance ? new PlayerInput(0, 0, input.Buttons, input.AimX, input.AimY, input.AimReach) : input;
            }
            if (state.Wire.Whip && state.Action.Kind != ActionKind.Hitstun)
            {
                // インバータの鞭（つながっていない電気のワイヤー）は、押している間は攻撃・技・ガードをしても続く（ワイヤーのボタンと照準を
                // 残す。ユーザーの要望、2026-10-22）。のけぞったら回収する。
                return new PlayerInput(0, 0, input.Buttons & ~InputButtons.Jump, input.AimX, input.AimY, input.AimReach);
            }
            bool walk = (state.Action.Kind == ActionKind.Attack && combat.Get(state.Action.Attack).Mobile)
                || (state.Action.Kind == ActionKind.Guard && combat.GuardWalk && grounded);
            return new PlayerInput(walk ? input.MoveX : (sbyte)0, 0, input.Buttons & ~(InputButtons.Jump | InputButtons.Wire));
        }

        /// <summary>
        /// ヒットストップの間に呼ぶ（ほかの処理は止まる）。攻撃を押したら、そのときの向きで先行入力にする（止まっている間は減らない）。
        /// ジャンプを押したら覚えておき、止まりが解けたティックに押したとみなす。
        /// </summary>
        public static void RecordHitstopPresses(ref CharacterState state, PlayerInput input, CharacterConfig config)
        {
            var frame = new InputFrame(input, state.PreviousButtons);
            RememberSkillAim(ref state, frame, config.Combat);
            BufferPresses(ref state, frame, config.Combat, config.Movement.MoveDeadzone);
            state.Combat.HitstopPresses |= frame.Pressed & InputButtons.Jump;
        }

        /// <summary>
        /// ヒットストップが解けたティックの入力。止まっている間に押したジャンプを、このティックに押したことにする
        /// （覚えていた押下は消す）。
        /// </summary>
        public static InputFrame TakeHitstopPresses(ref CharacterState state, PlayerInput input, out PlayerInput effectiveInput)
        {
            InputButtons buffered = state.Combat.HitstopPresses;
            state.Combat.HitstopPresses = InputButtons.None;
            effectiveInput = new PlayerInput(input.MoveX, input.MoveY, input.Buttons | buffered, input.AimX, input.AimY, input.AimReach);
            return new InputFrame(effectiveInput, state.PreviousButtons & ~buffered);
        }

        /// <summary>
        /// 通常の移動の計算の後に呼ぶ。攻撃のデータが決める速度を当てる（踏み込み、飛び出し、飛び込み。X は向いている方向が正）。
        /// 決めていない間は慣性のまま。撃破技なら、最初の判定が出るティックに、その時点の（慣性の）速さを覚える（D-38）。
        /// </summary>
        public static void ApplyMotion(ref CharacterState state, CharacterConfig config)
        {
            if (state.Action.Kind != ActionKind.Attack)
            {
                return;
            }
            CombatTuning combat = config.Combat;
            AttackData attack = combat.Get(state.Action.Attack);
            float scale = SpeedBoosts.ScaleOf(state, config);
            if (attack.Run)
            {
                ApplyRun(ref state, config.Skills.Run, scale);
                return;
            }
            if (state.Action.KoCharging)
            {
                // 撃破技をためている間は、技の動きを止める（慣性と重力のまま。S-8）。
                return;
            }
            if (state.Action.Recast && state.Action.Ticks < config.Skills.SpeedBoost.GustWindupTicks)
            {
                // 突風の溜め: ほとんど止まる（撃つと反動で下がる。SkillRules）。
                state.Velocity *= config.Skills.SpeedBoost.GustWindupBrake;
                return;
            }
            // 行動の速さの強化でフレームを飛ばしたティックは、飛ばしたフレームの分も順に調べる（1 ティックだけの動きを落とさない）。
            int ticks = state.Action.Ticks;
            int from = ticks - Math.Max(1, state.Action.Advance) + 1;
            if (attack.SpeedScaled && from <= attack.FirstHitTick && attack.FirstHitTick <= ticks)
            {
                state.Action.StrikeSpeed = state.Velocity.Length();
            }
            for (int t = from; t <= ticks; t++)
            {
                foreach (AttackMotion motion in attack.Motions)
                {
                    if (!motion.IsActiveAt(t) || (motion.RequiresHit && !state.Action.Connected) || !attack.Uses(motion.Charge, state.Action.Charge))
                    {
                        continue;
                    }
                    if (motion.AlongAim)
                    {
                        // 技の向きへ（イナズマステップ）。
                        state.Velocity.X = state.Action.Aim.X * motion.VelocityX * scale;
                        state.Velocity.Y = state.Action.Aim.Y * motion.VelocityX * scale;
                        if (state.Velocity.Y > 0f)
                        {
                            state.Grounded = false;
                        }
                        continue;
                    }
                    state.Velocity.X = motion.VelocityX * state.Facing * scale;
                    state.Velocity.Y = motion.VelocityY * scale;
                }
            }
            if (attack.HeldSustain && attack.SustainRiseSpeed > 0f && state.Action.Charge >= attack.SustainRiseFromTicks)
            {
                // 押し続けて長押しになったら、回りながらゆっくり上がる（JUGGERNAUT の地上技。重力は受けない）。
                state.Velocity.Y = attack.SustainRiseSpeed * scale;
                state.Grounded = false;
            }
        }

        // 走る速さを当てる（反転の間は止まっていく）。縦の速さは重力と跳ぶ動きのまま。
        private static void ApplyRun(ref CharacterState state, RunTuning run, float scale)
        {
            if (state.Action.RunSpeed <= 0f)
            {
                // 走り始めたティック。
                state.Action.RunSpeed = run.InitialSpeed;
            }
            float speed = state.Action.RunSpeed * scale;
            if (state.Action.TurnTicksLeft > 0)
            {
                speed *= (float)state.Action.TurnTicksLeft / run.TurnTicks;
            }
            state.Velocity.X = speed * state.Facing;
        }

        /// <summary>今の攻撃の段階（攻撃中でなければ null）。</summary>
        public static AttackPhase? CurrentPhase(in CharacterState state, CombatTuning combat)
        {
            if (state.Action.Kind != ActionKind.Attack)
            {
                return null;
            }
            return combat.Get(state.Action.Attack).PhaseAt(state.Action.Ticks);
        }

        /// <summary>
        /// 攻撃の種類を選ぶ。地上なら方向に関係なく地上技（D-35）。空中なら移動のスティックの向きで、
        /// 上下と横が同じ大きさ（斜め）なら上下を優先する【仮】。
        /// </summary>
        public static AttackSlot SelectAttack(bool grounded, Vector2 move, float deadzone)
        {
            if (grounded)
            {
                return AttackSlot.Ground;
            }
            float x = MathF.Abs(move.X);
            float y = MathF.Abs(move.Y);
            if (y >= deadzone && y >= x)
            {
                return move.Y > 0f ? AttackSlot.AirUp : AttackSlot.AirDown;
            }
            return x >= deadzone ? AttackSlot.AirSide : AttackSlot.AirNeutral;
        }

        // 攻撃・技のボタンの先行入力（押したときのスティックの向きも覚える）と、ワイヤーキャンセル・ガード・特殊攻撃のクールタイムを進める。
        private static void UpdateTimers(ref CharacterState state, in InputFrame input, CombatTuning combat, float deadzone)
        {
            if (!BufferPresses(ref state, input, combat, deadzone) && state.Combat.AttackBufferTicksLeft > 0)
            {
                state.Combat.AttackBufferTicksLeft--;
            }
            CountDown(ref state.Combat.WireCancelCooldownTicksLeft);
            CountDown(ref state.Combat.GuardCooldownTicksLeft);
            CountDown(ref state.Combat.Special1CooldownTicksLeft);
            CountDown(ref state.Combat.Special2CooldownTicksLeft);
            CountDown(ref state.Combat.CoinBoostTicksLeft);
            CountDown(ref state.Combat.SpeedBoostTicksLeft);
            CountDown(ref state.Combat.SkyBoostTicksLeft);
            CountDown(ref state.Combat.WarpCooldownTicks);
            if (state.Combat.ChainTicksLeft > 0)
            {
                state.Combat.ChainTicksLeft--;
                if (state.Combat.ChainTicksLeft == 0 && state.Combat.ChainCount > 0)
                {
                    // 続けて出せる時間が切れた。
                    EndChain(ref state.Combat, combat);
                }
            }
            Recharge(ref state.Combat.Special1Spent, ref state.Combat.Special1CooldownTicksLeft, combat.Special1MaxCharges, combat.Special1CooldownTicks);
            Recharge(ref state.Combat.Special2Spent, ref state.Combat.Special2CooldownTicksLeft, combat.Special2MaxCharges, combat.Special2CooldownTicks);
            // 行動の速さの強化が終わったら（時間切れ・撃破）、止めていたクールタイムを数え始める。
            if (state.Combat.SpeedBoostTicksLeft == 0)
            {
                ReleaseBoostCooldown(ref state.Combat.Special1CooldownTicksLeft, combat, AttackSlot.Special1);
                ReleaseBoostCooldown(ref state.Combat.Special2CooldownTicksLeft, combat, AttackSlot.Special2);
            }
        }

        private static void ReleaseBoostCooldown(ref int cooldown, CombatTuning combat, AttackSlot slot)
        {
            if (cooldown == CombatState.CooldownWhileActive && combat.Get(slot).Effect == SkillEffect.SpeedBoost)
            {
                cooldown = combat.CooldownTicksOf(slot);
            }
        }

        // 撃破技の溜め（S-8。CombatTuning.KoChargeMaxTicks）: 撃破技の判定が出る 1 ティック前で、攻撃ボタンを押している間は進めずにためる
        // （最長まで。ためた長さは ActionState.KoCharge）。ためていたら true（このティックは攻撃を進めず、キャンセルも調べない）。
        private static bool HoldKoCharge(ref CharacterState state, in InputFrame input, CombatTuning combat)
        {
            state.Action.KoCharging = false;
            if (state.Action.Attack != combat.KoAttack || state.Action.Recast || state.Action.KoCharge >= combat.KoChargeMaxTicks
                || !input.IsHeld(InputButtons.Attack) || state.Action.Ticks != combat.KoChargeTick())
            {
                return false;
            }
            state.Action.KoCharge++;
            state.Action.KoCharging = true;
            state.Action.Advance = 0;
            return true;
        }

        // 攻撃のフレームを進める（行動の速さの強化の間は速く。1 ティックに 2 つまで。遅くなっている間は、ときどき進めない。SpeedBoosts）。
        private static void AdvanceAttack(ref CharacterState state, CharacterConfig config, in InputFrame input)
        {
            int advance = 1;
            int percent = SpeedBoosts.PercentOf(state, config);
            if (percent != 0)
            {
                state.Action.TickRemainder += Math.Abs(percent);
                if (state.Action.TickRemainder >= 100)
                {
                    state.Action.TickRemainder -= 100;
                    advance = percent > 0 ? 2 : 0;
                }
            }
            int before = state.Action.Ticks;
            if (advance > 1 && state.Action.Attack == config.Combat.KoAttack && state.Action.KoCharge == 0 && input.IsHeld(InputButtons.Attack))
            {
                // 速く進めても、ためる所（撃破技の溜め）は飛ばさない。
                int pause = config.Combat.KoChargeTick();
                if (before < pause && before + advance > pause)
                {
                    advance = pause - before;
                }
            }
            state.Action.Ticks += advance;
            state.Action.Advance = advance;
            int rehit = config.Combat.Get(state.Action.Attack).RehitTicks;
            if (rehit > 0 && before / rehit != state.Action.Ticks / rehit)
            {
                // 当てた相手を忘れて、もう一度当たるようにする（AttackData.RehitTicks）。
                state.Action.HitMask = 0;
            }
        }

        // 走り続ける地上技（AttackData.Run。SkillTuning.Run）。走り続けるなら true。別の行動の入力があったら、走るのをやめて false
        // （呼ぶ側が、このティックにその行動を始める）。地上技の入力は無視する（走ったまま）。
        private static bool UpdateRun(ref CharacterState state, in InputFrame input, CharacterConfig config)
        {
            RunTuning run = config.Skills.Run;
            CombatTuning combat = config.Combat;
            ref ActionState action = ref state.Action;
            if (action.RunSpeed <= 0f)
            {
                action.RunSpeed = run.InitialSpeed;
            }
            bool other = (input.WasPressed(InputButtons.Jump) && CanJump(state, config.Movement))
                || (input.WasPressed(InputButtons.Wire) && state.Wire.Phase == WirePhase.Ready)
                || (input.WasPressed(InputButtons.Guard) && state.Combat.GuardCooldownTicksLeft == 0);
            if (!other && state.Combat.AttackBufferTicksLeft > 0)
            {
                AttackSlot next = BufferedSlot(state);
                if (next == AttackSlot.Ground)
                {
                    state.Combat.AttackBufferTicksLeft = 0;
                }
                else
                {
                    other = CanUse(state, next, combat);
                }
            }
            if (other)
            {
                state.Action = default;
                return false;
            }

            // 同じ相手には RehitTicks に 1 回まで当たる（最後に当たってから RehitTicks たったら、当てた相手の記録を消す）。
            if (action.HitMask != 0 && action.Ticks - action.LastHitTicks >= run.RehitTicks)
            {
                action.HitMask = 0;
            }
            if (action.TurnTicksLeft > 0)
            {
                action.TurnTicksLeft--;
                if (action.TurnTicksLeft == 0)
                {
                    state.Facing = -state.Facing;
                    action.RunSpeed = run.InitialSpeed;
                }
            }
            else if (state.Grounded && input.Move.X * state.Facing <= -config.Movement.MoveDeadzone)
            {
                // 逆向きに入力した: 止まってから、速さを初めに戻して逆向きに走る（ユーザーの回答、2026-10-16）。
                action.TurnTicksLeft = run.TurnTicks;
            }
            else if (state.Grounded)
            {
                action.RunSpeed = MathF.Min(run.MaxSpeed, action.RunSpeed + run.Acceleration * SimTime.DeltaTime);
            }
            return true;
        }

        /// <summary>
        /// 移動と接地の後に呼ぶ。走り続ける地上技なら、足場が途切れたとき・壁にぶつかったときに浅い角度で跳ぶ（壁なら反対側へ）。
        /// wasGrounded はこのティックの移動の前に接地していたか、velocityBeforeMove は移動の前の速度。
        /// </summary>
        public static void AfterMove(ref CharacterState state, bool wasGrounded, Vector3 velocityBeforeMove, CharacterConfig config)
        {
            if (state.Action.Kind != ActionKind.Attack || !config.Combat.Get(state.Action.Attack).Run || state.Action.TurnTicksLeft > 0)
            {
                return;
            }
            RunTuning run = config.Skills.Run;
            float speed = state.Action.RunSpeed * SpeedBoosts.ScaleOf(state, config);
            float rise = speed * MathF.Tan(run.JumpAngleDeg * (MathF.PI / 180f));
            bool forward = velocityBeforeMove.X * state.Facing > 1f;
            if (forward && MathF.Abs(state.Velocity.X) < MathF.Abs(velocityBeforeMove.X) * 0.5f)
            {
                // 壁にぶつかった: 壁ジャンプの要領で反対側へ。
                state.Facing = -state.Facing;
                state.Velocity = new Vector3(state.Facing * speed, rise, 0f);
                state.Grounded = false;
                state.CoyoteTicksLeft = 0;
                return;
            }
            if (wasGrounded && !state.Grounded && state.Velocity.Y <= 0f)
            {
                // 足場が途切れた。
                state.Velocity.Y = rise;
                state.CoyoteTicksLeft = 0;
            }
        }

        private static void CountDown(ref int ticksLeft)
        {
            if (ticksLeft > 0)
            {
                ticksLeft--;
            }
        }

        // ガードを攻撃・ワイヤーでキャンセルする。ワイヤーはこのティックの移動とワイヤーの処理で射出する。
        private static void TryCancelGuard(ref CharacterState state, in InputFrame input, CharacterConfig config)
        {
            if (input.WasPressed(InputButtons.Wire) && state.Wire.Phase == WirePhase.Ready)
            {
                EndGuard(ref state, config.Combat);
                return;
            }
            if (state.Combat.AttackBufferTicksLeft > 0 && CanUse(state, BufferedSlot(state), config.Combat))
            {
                EndGuard(ref state, config.Combat);
                if (!TryBeginHold(ref state, BufferedSlot(state), input, config.Combat))
                {
                    StartAttack(ref state, BufferedSlot(state), config.Combat, input);
                    TurnToAim(ref state, config.Combat.Get(state.Action.Attack), config.Wire.AimDeadzone);
                }
            }
        }

        private static void EndGuard(ref CharacterState state, CombatTuning combat)
        {
            state.Action = default;
            state.Combat.GuardCooldownTicksLeft = combat.GuardCooldownTicks;
        }

        // ガードを始める。接続中ならワイヤーを解除する。攻撃の先行入力は捨てる（ガードの後に勝手に攻撃しないように）。
        private static void StartGuard(ref CharacterState state, CharacterConfig config)
        {
            if (state.Wire.Phase == WirePhase.Attached)
            {
                WireController.Release(ref state, WireReleaseReason.Guard, config.Wire);
            }
            state.Action = new ActionState
            {
                Kind = ActionKind.Guard,
                Duration = config.Combat.GuardTicks,
                CancelFromTick = 1,
            };
            state.Combat.AttackBufferTicksLeft = 0;
        }

        // このティックに押した攻撃・技のボタンを先行入力にする（優先: 必殺技 → 特殊攻撃 2 → 特殊攻撃 1 → 通常攻撃）。押していれば true。
        private static bool BufferPresses(ref CharacterState state, in InputFrame input, CombatTuning combat, float deadzone)
        {
            if (input.WasPressed(InputButtons.Super))
            {
                BufferAttack(ref state, input, combat, deadzone, AttackSlot.Super);
            }
            else if (input.WasPressed(InputButtons.Special2))
            {
                BufferAttack(ref state, input, combat, deadzone, AttackSlot.Special2);
            }
            else if (input.WasPressed(InputButtons.Special1))
            {
                BufferAttack(ref state, input, combat, deadzone, AttackSlot.Special1);
            }
            else if (input.WasPressed(InputButtons.Attack))
            {
                BufferAttack(ref state, input, combat, deadzone, SelectAttack(false, input.Move, deadzone));
            }
            else
            {
                return false;
            }
            return true;
        }

        /// <summary>技のボタン（Q・E・R）。押している間の照準を、技の照準として覚える。</summary>
        public const InputButtons SkillButtons = InputButtons.Special1 | InputButtons.Special2 | InputButtons.Super;

        // 技の照準（CombatState.SkillAim）: 技のボタンを押している間の、毎ティックの照準を覚える。技はこの照準で出す（押している間に
        // 出る技は今の照準、離してから出る技（ため技、先行入力）は最後に押していたティックの照準）。オンラインでは照準をこの間だけ送る
        // （InputNormalizer）。今のティックのボタンだけで決めるので、正規化の前と後で結果が変わらない。
        // 出している間ずっと照準を追う技（AttackData.TracksAim。ボールライトニング）は、ボタンを離していても照準があれば覚える
        // （オンラインでは、その間は照準を送る。TracksAimNow）。
        private static void RememberSkillAim(ref CharacterState state, in InputFrame input, CombatTuning combat)
        {
            if ((input.Held & SkillButtons) != 0 || (TracksAimNow(state, combat) && input.Aim != System.Numerics.Vector2.Zero))
            {
                state.Combat.SkillAim = input.Aim;
            }
        }

        /// <summary>
        /// 今の攻撃が、出している間ずっと照準を追う技か（AttackData.TracksAim。SOLDERER のボールライトニングは、1 つずつ放つときの
        /// 照準の方向へ）。オンラインでは、この間は照準を送る（InputNormalizer）。
        /// </summary>
        public static bool TracksAimNow(in CharacterState state, CombatTuning combat)
        {
            // 握られている間（コイルガンの中で照準を向ける。悪魔の手でも送るが、結果は変わらない。2026-11-24）も照準を送る。
            return (state.Action.Kind == ActionKind.Attack && combat.Get(state.Action.Attack).TracksAim) || JuggernautRules.TracksAim(state)
                || state.Combat.CaptureTicks > 0;
        }

        private static void BufferAttack(ref CharacterState state, in InputFrame input, CombatTuning combat, float deadzone, AttackSlot slot)
        {
            state.Combat.AttackBufferTicksLeft = Math.Max(1, combat.AttackBufferTicks);
            state.Combat.BufferedAttack = slot;
            state.Combat.BufferedFacing = (sbyte)(input.Move.X >= deadzone ? 1 : input.Move.X <= -deadzone ? -1 : 0);
        }

        // 先行入力から出す技（通常攻撃は地上なら地上技、空中なら押したときの向きの技。特殊攻撃と必殺技はそのまま）。
        private static AttackSlot BufferedSlot(in CharacterState state)
        {
            AttackSlot buffered = state.Combat.BufferedAttack;
            return state.Grounded && !CombatTuning.IsSpecial(buffered) ? AttackSlot.Ground : buffered;
        }

        // 攻撃中のキャンセル。キャンセルしたら、Free にする（ジャンプ・ワイヤーは、このティックの移動とワイヤーの処理で行う）か、
        // 次の攻撃を始める。
        private static void TryCancel(ref CharacterState state, in InputFrame input, CharacterConfig config)
        {
            CombatTuning combat = config.Combat;
            AttackData attack = combat.Get(state.Action.Attack);
            bool hit = state.Action.Connected;

            if (hit && input.WasPressed(InputButtons.Jump) && CanJump(state, config.Movement))
            {
                state.Action = default;
                return;
            }

            int wireCancelFrom = state.Action.Recast ? Math.Max(attack.WireCancelFromTick, config.Skills.SpeedBoost.GustWindupTicks + 1)
                : attack.WireCancelFromTick;
            if (input.WasPressed(InputButtons.Wire) && state.Action.Ticks >= wireCancelFrom
                && state.Combat.WireCancelCooldownTicksLeft == 0 && state.Wire.Phase == WirePhase.Ready)
            {
                state.Action = default;
                state.Combat.WireCancelCooldownTicksLeft = combat.WireCancelCooldownTicks;
                return;
            }

            if (!hit || state.Combat.AttackBufferTicksLeft == 0)
            {
                return;
            }
            AttackSlot next = BufferedSlot(state);
            if (!CanUse(state, next, combat))
            {
                return;
            }
            // 特殊攻撃と必殺技へのキャンセルは、攻撃→攻撃の 1 回とは別枠（数えず、使った後でもできる。ユーザーの要望、2026-10-15）。
            // 回数はそれぞれのクールタイムとゲージで限られる。地上技→空中の攻撃も数えない（D-42）。
            bool groundToAir = state.Action.Attack == AttackSlot.Ground && !state.Grounded;
            if (CombatTuning.IsSpecial(next) || groundToAir)
            {
                // 長押しの技なら、攻撃を終えてためるのを始める。
                state.Action = default;
                if (!TryBeginHold(ref state, next, input, combat))
                {
                    StartAttack(ref state, next, combat, input);
                    TurnToAim(ref state, combat.Get(next), config.Wire.AimDeadzone);
                }
                return;
            }
            if (state.Combat.AttackCancelUsed || (state.Action.Attack == AttackSlot.Ground && next == AttackSlot.Ground))
            {
                return;
            }
            state.Action = default;
            if (!TryBeginHold(ref state, next, input, combat))
            {
                StartAttack(ref state, next, combat, input);
                TurnToAim(ref state, combat.Get(next), config.Wire.AimDeadzone);
            }
            state.Combat.AttackCancelUsed = true;
        }

        // 攻撃を始める（先行入力を使い切る）。押したときに横を入れていれば、その向きを向く。技なら技の照準（SkillAim）を覚える
        // （照準の向きに出す技）。
        // 特殊攻撃ならクールタイムを始め、必殺技ならゲージを使う。
        private static void StartAttack(ref CharacterState state, AttackSlot slot, CombatTuning combat, in InputFrame input)
        {
            if (state.Combat.BufferedFacing != 0)
            {
                state.Facing = state.Combat.BufferedFacing;
            }
            if (slot == AttackSlot.Special1 && combat.Special1.Effect == SkillEffect.Flak && !state.Combat.FlakStance)
            {
                // フラック: 構えていなければ構えるだけ（回数を使わない。撃つのは構えてから Q。JuggernautRules）。
                JuggernautRules.EnterStance(ref state, input);
                return;
            }
            bool recast = CanRecast(state, slot, combat);
            state.Action = new ActionState
            {
                Kind = ActionKind.Attack,
                Attack = slot,
                Ticks = 0,
                Advance = 1,
                Aim = CombatTuning.IsSpecial(slot) ? state.Combat.SkillAim : System.Numerics.Vector2.Zero,
                Recast = recast,
            };
            state.Combat.AttackBufferTicksLeft = 0;
            state.Combat.AttackSerial++;
            switch (slot)
            {
                case AttackSlot.Special1:
                    Spend(ref state.Combat.Special1Spent, ref state.Combat.Special1CooldownTicksLeft, combat.Special1MaxCharges, combat.Special1CooldownTicks);
                    break;
                case AttackSlot.Special2:
                    Spend(ref state.Combat.Special2Spent, ref state.Combat.Special2CooldownTicksLeft, combat.Special2MaxCharges, combat.Special2CooldownTicks);
                    break;
                case AttackSlot.Super:
                    state.Combat.Gauge -= combat.SuperGaugeCost;
                    break;
            }
        }

        // 特殊攻撃を 1 回使う。続けて使える技（スタック）は回数を 1 つ減らし、戻るのを待っていなければクールタイムを始める。
        // ふつうの技は、クールタイムを始める。
        private static void Spend(ref int spent, ref int cooldown, int maxCharges, int cooldownTicks)
        {
            if (maxCharges > 1)
            {
                spent++;
                if (cooldown <= 0)
                {
                    cooldown = cooldownTicks;
                }
                return;
            }
            cooldown = cooldownTicks;
        }

        // スタックの技: クールタイムが終わったら 1 つ戻し、まだ減っていれば次のクールタイムを始める。
        private static void Recharge(ref int spent, ref int cooldown, int maxCharges, int cooldownTicks)
        {
            if (maxCharges > 1 && cooldown == 0 && spent > 0)
            {
                spent--;
                if (spent > 0)
                {
                    cooldown = cooldownTicks;
                }
            }
        }

        // Locomotion と同じ条件で、このティックにジャンプできるか（地上・コヨーテタイム・空中ジャンプの残り）。
        private static bool CanJump(in CharacterState state, MovementTuning movement)
        {
            return state.Grounded || state.CoyoteTicksLeft > 0 || state.AirJumpsUsed < movement.AirJumps;
        }
    }
}
