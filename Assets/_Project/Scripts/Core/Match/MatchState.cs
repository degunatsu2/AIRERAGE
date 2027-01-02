using System;
using System.Collections.Generic;
using Airerage.Core.Economy;
using Airerage.Core.Simulation;

namespace Airerage.Core.Match
{
    /// <summary>
    /// 試合の進み具合のうち、ティック数とルールだけでは決まらないもの（アディショナルタイムと勝者。docs/12_match_plan.md T4-8）。
    /// ワールドの状態に持ち、巻き戻しとチェックサムに乗せる。値がないものは -1（None）。
    /// </summary>
    public struct MatchState : IEquatable<MatchState>
    {
        /// <summary>アディショナルタイムが始まったティック（なければ -1）。</summary>
        public int OvertimeStartTick;

        /// <summary>試合が終わったティック（このティックからは Finished。まだなら -1）。</summary>
        public int EndTick;

        /// <summary>アディショナルタイムで拠点にたどり着いて勝った人（なければ -1。順位は確定コインで決める）。</summary>
        public int Winner;

        /// <summary>
        /// フルーツを最後に取られたホットエリアの回（HotAreaRules。1 回目が 1。まだなければ -1）。同時に出ているホットエリアは 1 つまでなので、
        /// 今のホットエリアの回と同じならフルーツはもうない。
        /// </summary>
        public int HotFruitTaken;

        /// <summary>ミッションサバイバル（M-10。MissionRules）: 今の（判定した後は直前の）ミッションの通し番号（0 から。まだなければ -1）。</summary>
        public int MissionSerial;

        /// <summary>今のミッションの種類（MissionKind）。</summary>
        public MissionKind MissionKind;

        /// <summary>今のミッションが出たティックと、制限時間（ティック）。StartTick + LimitTicks のティックに判定する。</summary>
        public int MissionStartTick;
        public int MissionLimitTicks;

        /// <summary>判定した後の、次のミッション（新しいラウンドなら全員の復活）のティック（判定する前は -1）。</summary>
        public int MissionNextTick;

        /// <summary>ラウンドの番号（1 から。まだなければ 0）と、ラウンドの中で何問目か（0 から。制限時間の短くなり方に使う）。</summary>
        public int MissionRound;
        public int MissionInRound;

        /// <summary>直前の判定で最後に残ってポイントを得た人（チーム対戦なら残ったチームの番号のいちばん小さい人。なければ -1）。</summary>
        public int RoundWinner;

        /// <summary>直前の判定で、残っていた全員が失敗した（だれも脱落しない。D-108）。</summary>
        public bool MissionAllFailed;

        /// <summary>タイムアタック（M-4。TimeAttackRules）: ステージのコインを全部拾ったティック（まだなら -1）。クリアの時間はここから決まる。</summary>
        public int ClearTick;

        /// <summary>始まったときの状態（どれもまだない）。</summary>
        public static MatchState None => new MatchState
        {
            OvertimeStartTick = -1, EndTick = -1, Winner = -1, HotFruitTaken = -1, MissionSerial = -1, MissionNextTick = -1, RoundWinner = -1,
            ClearTick = -1,
        };

        /// <summary>ミッションを判定した後で、次を待っているか。</summary>
        public bool MissionJudged => MissionSerial >= 0 && MissionNextTick >= 0;

        public bool HasOvertime => OvertimeStartTick >= 0;
        public bool HasEnded => EndTick >= 0;

        public bool Equals(MatchState other)
        {
            return OvertimeStartTick == other.OvertimeStartTick && EndTick == other.EndTick && Winner == other.Winner
                && HotFruitTaken == other.HotFruitTaken && MissionSerial == other.MissionSerial && MissionKind == other.MissionKind
                && MissionStartTick == other.MissionStartTick && MissionLimitTicks == other.MissionLimitTicks
                && MissionNextTick == other.MissionNextTick && MissionRound == other.MissionRound && MissionInRound == other.MissionInRound
                && RoundWinner == other.RoundWinner && MissionAllFailed == other.MissionAllFailed && ClearTick == other.ClearTick;
        }

        public override bool Equals(object obj)
        {
            return obj is MatchState other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(HashCode.Combine(OvertimeStartTick, EndTick, Winner, HotFruitTaken),
                HashCode.Combine(MissionSerial, MissionKind, MissionStartTick, MissionLimitTicks, MissionNextTick, MissionRound, MissionInRound),
                HashCode.Combine(RoundWinner, MissionAllFailed, ClearTick));
        }

        public override string ToString()
        {
            return $"overtime={OvertimeStartTick} end={EndTick} winner={Winner} fruit={HotFruitTaken}"
                + (MissionSerial >= 0
                    ? $" mission#{MissionSerial}={MissionKind}@{MissionStartTick}+{MissionLimitTicks} next={MissionNextTick} round={MissionRound}.{MissionInRound} roundWinner={RoundWinner}{(MissionAllFailed ? " allFailed" : "")}"
                    : string.Empty)
                + (ClearTick >= 0 ? $" clear={ClearTick}" : string.Empty);
        }
    }

    /// <summary>
    /// 試合の段階と、アディショナルタイムの決まり（docs/12_match_plan.md 4.2、T4-8。D-25、D-45 とその細部の決定）。
    /// - 時間切れ（カウントダウン＋試合の長さのティック）で、確定コインで順位をつける。逆転できる人がいれば
    ///   アディショナルタイム（MatchRules.OvertimeTicks。5 秒）に入る。いなければ、そこで終わる。
    /// - 逆転できる人: 確定＋所持が、ほかの人の確定の最大以上（同点も含む。D-45）。ただし、ただ一人の首位（確定がほかの全員より
    ///   多い人）は数えない（首位は、拠点に着けば勝ちで終わるが、首位がいるだけではアディショナルタイムに入らない）。
    /// - アディショナルタイム中: 拠点に触れた人のうち、確定＋所持がほかの人の確定の最大以上の人がいれば、その人の勝ちで終わる
    ///   （首位が着いても首位の勝ち。同じティックに何人もいれば、確定＋所持が多い人、同じなら番号の小さい人）。逆転できる人が
    ///   いなくなったら、その場で終わる。時間が過ぎたら終わる（確定コインの順位のまま）。拠点は移動し続ける。
    /// 段階は、ティック数とルールと MatchState から決まる（PhaseAt）。
    /// </summary>
    public static class MatchFlow
    {
        /// <summary>ティック tick（それまでに進めたティック数）からの1ティックが、試合のどの段階か。</summary>
        public static MatchPhase PhaseAt(MatchRules rules, in MatchState state, int tick)
        {
            if (tick < rules.CountdownTicks)
            {
                return MatchPhase.Countdown;
            }
            if (state.HasEnded && tick >= state.EndTick)
            {
                return MatchPhase.Finished;
            }
            if (!rules.HasTimeLimit || tick < rules.CountdownTicks + rules.DurationTicks)
            {
                return MatchPhase.Playing;
            }
            return state.HasOvertime ? MatchPhase.Overtime : MatchPhase.Finished;
        }

        /// <summary>
        /// 今の段階の残り（ティック）: カウントダウン中は始まるまで、試合中は時間切れまで（時間の制限がなければ -1）、
        /// アディショナルタイム中はその終わりまで、終わった後は 0。
        /// </summary>
        public static int TicksLeftAt(MatchRules rules, in MatchState state, int tick)
        {
            switch (PhaseAt(rules, state, tick))
            {
                case MatchPhase.Countdown:
                    return rules.CountdownTicks - tick;
                case MatchPhase.Playing:
                    return rules.HasTimeLimit ? rules.CountdownTicks + rules.DurationTicks - tick : -1;
                case MatchPhase.Overtime:
                    return Math.Max(0, state.OvertimeStartTick + rules.OvertimeTicks - tick);
                default:
                    return 0;
            }
        }

        /// <summary>
        /// キャラクター index が、拠点にたどり着けば勝てるか（確定＋所持が、ほかの人の確定の最大以上）。チーム対戦なら、チームの確定＋所持の
        /// 合計とほかのチームの確定の合計で比べる（D-86。TeamRules）。
        /// </summary>
        public static bool CanWinAtTheBank(IReadOnlyList<CharacterState> states, int index)
        {
            return TeamRules.PotentialOf(states, index) >= TeamRules.BestRivalScore(states, index);
        }

        /// <summary>ただ一人の首位（確定がほかの全員より多い。チーム対戦ならチームの確定の合計がほかのチームより多い）か。</summary>
        public static bool IsSoleLeader(IReadOnlyList<CharacterState> states, int index)
        {
            return states.Count == 1 || TeamRules.ScoreOf(states, index) > TeamRules.BestRivalScore(states, index);
        }

        /// <summary>逆転できる人（ただ一人の首位を除いて、拠点にたどり着けば勝てる人）がいるか。</summary>
        public static bool AnyChallenger(IReadOnlyList<CharacterState> states)
        {
            for (int i = 0; i < states.Count; i++)
            {
                if (!IsSoleLeader(states, i) && CanWinAtTheBank(states, i))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 時間切れの瞬間に呼ぶ（tick は時間切れのティック）。逆転できる人がいればアディショナルタイムを始め、いなければ終える。
        /// </summary>
        public static void DecideAtTimeUp(ref MatchState state, IReadOnlyList<CharacterState> states, int tick)
        {
            if (state.HasOvertime || state.HasEnded)
            {
                return;
            }
            if (AnyChallenger(states))
            {
                state.OvertimeStartTick = tick;
            }
            else
            {
                state.EndTick = tick;
            }
        }

        /// <summary>
        /// アディショナルタイムの1ティック（SimWorld が、コインの拾得の後・拠点での確定の前に呼ぶ）。tick は進めた後のティック。
        /// 勝つ人が拠点に着いた、逆転できる人がいなくなった、時間が過ぎた、のどれかで試合を終える（次のティックから Finished）。
        /// </summary>
        public static void StepOvertime(ref MatchState state, IReadOnlyList<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            IReadOnlyList<BankSpot> spots, MatchRules rules, int tick)
        {
            if (!state.HasOvertime || state.HasEnded)
            {
                return;
            }
            int winner = -1;
            int best = -1;
            if (spots != null && spots.Count > 0)
            {
                System.Numerics.Vector2 bank = spots[BankRules.SpotAt(rules, spots.Count, tick - 1)].Position;
                for (int i = 0; i < states.Count; i++)
                {
                    CharacterState s = states[i];
                    if (s.Combat.IsWaitingToRespawn || s.Combat.IsAway || !CanWinAtTheBank(states, i)
                        || !BankRules.Touches(s.Position, configs[i].Movement.HalfExtents, bank, rules.BankRadius))
                    {
                        continue;
                    }
                    int total = TeamRules.PotentialOf(states, i);
                    if (total > best)
                    {
                        best = total;
                        winner = i;
                    }
                }
            }
            if (winner >= 0)
            {
                state.Winner = winner;
                state.EndTick = tick;
            }
            else if (!AnyChallenger(states) || tick >= state.OvertimeStartTick + rules.OvertimeTicks)
            {
                state.EndTick = tick;
            }
        }
    }
}
