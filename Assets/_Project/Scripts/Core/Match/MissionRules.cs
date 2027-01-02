using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;

namespace Airerage.Core.Match
{
    /// <summary>ミッション 1 つの決まり（MissionRules.Catalog）。</summary>
    public readonly struct MissionSpec
    {
        public readonly MissionKind Kind;
        public readonly MissionStyle Style;

        /// <summary>数・距離（コインの枚数、回数、m）。使わない種類は 0。</summary>
        public readonly int Amount;

        /// <summary>この制限時間（秒）以上のときだけ出す（遠くまで行くミッションを、短い時間で出さない）。</summary>
        public readonly int MinSeconds;

        public MissionSpec(MissionKind kind, MissionStyle style, int amount = 0, int minSeconds = 0)
        {
            Kind = kind;
            Style = style;
            Amount = amount;
            MinSeconds = minSeconds;
        }
    }

    /// <summary>
    /// ミッションサバイバル（M-10。docs/23 6.7。ユーザーの指定と D-108）。MatchRules.Game が Missions の試合で、SimWorld がティックの終わりに呼ぶ。
    /// - 試合が始まると、ランダムに選んだミッション 1 つを全員に出す（種類は試合の種とミッションの通し番号から決まる。前と同じ種類は続けない）。
    /// - 制限時間（初め MissionStartSeconds 秒、ラウンドの中で MissionShortenEvery 問ごとに 1 秒短く、いちばん短くて MissionMinSeconds 秒）が来たら判定する。
    ///   達成できなかった人は脱落（見えず、何にも触れない。CombatState.Eliminated）。残っていた全員が失敗したら、だれも脱落しない（D-108）。
    ///   ミッションの途中に撃破されたら、もう達成していなければ失敗（落ちたらアウト【仮】）。
    /// - 残った人が 1 人（チーム対戦なら 1 チーム）になったら、その人（チームの全員）が 1 ポイントを得て、MissionRoundGapTicks の後に全員が出現位置から
    ///   復活して次のラウンド（制限時間も初めに戻る【仮】）。だれかのポイント（チームならチームの全員が同じ）が MissionTargetPoints に届いたら、
    ///   MissionEndDelayTicks の後に試合が終わる（順位はポイント。TeamRules.ScoreOf）。
    /// 決まり方は状態（CharacterState.Mission・MatchState）とティック数とルールと、このティックの命中だけから決まる（巻き戻しても全員で同じ）。
    /// </summary>
    public static class MissionRules
    {
        /// <summary>種類を選ぶときの、試合の種に混ぜる値。</summary>
        public const int PickSalt = 0x4D31;

        /// <summary>ステージの上の端から、のぼるミッションの目標を下げる高さ（m。上の端より上へは行けないので）。</summary>
        public const float ClimbTopMargin = 3f;

        /// <summary>「止まるな」で、止まっているとみなす速さ（m/s）と、続いたら失敗になるティック数（0.5 秒）【仮】。</summary>
        public const float StillSpeed = 3f;
        public const int StillTicks = 30;

        /// <summary>
        /// ミッションの一覧【仮】（数は、ステージの広さとキャラクターの速さで 5〜10 秒にできる値。docs/23 6.7）。並べた順が、種類を選ぶ番号の順。
        /// </summary>
        public static readonly MissionSpec[] Catalog =
        {
            new MissionSpec(MissionKind.GainCoins, MissionStyle.Achieve, 3),
            new MissionSpec(MissionKind.AttachWire, MissionStyle.Achieve, 3),
            new MissionSpec(MissionKind.LandHit, MissionStyle.Achieve),
            new MissionSpec(MissionKind.Climb, MissionStyle.Achieve, 8),
            new MissionSpec(MissionKind.TouchBank, MissionStyle.Achieve, 0, 7),
            new MissionSpec(MissionKind.Travel, MissionStyle.Achieve, 20),
            new MissionSpec(MissionKind.Attack, MissionStyle.Achieve, 4),
            new MissionSpec(MissionKind.NoGround, MissionStyle.Avoid),
            new MissionSpec(MissionKind.NoHit, MissionStyle.Avoid),
            new MissionSpec(MissionKind.NoWire, MissionStyle.Avoid),
            new MissionSpec(MissionKind.KeepMoving, MissionStyle.Avoid),
            new MissionSpec(MissionKind.EndLeft, MissionStyle.EndState),
            new MissionSpec(MissionKind.EndRight, MissionStyle.EndState),
            new MissionSpec(MissionKind.EndAirborne, MissionStyle.EndState),
        };

        /// <summary>種類 kind の決まり。</summary>
        public static MissionSpec SpecOf(MissionKind kind)
        {
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (Catalog[i].Kind == kind)
                {
                    return Catalog[i];
                }
            }
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "ミッションの一覧にない種類です");
        }

        /// <summary>ラウンドの中で inRound 問目（0 から）の制限時間（ティック）。</summary>
        public static int LimitTicks(MatchRules rules, int inRound)
        {
            int seconds = rules.MissionStartSeconds - Math.Max(0, inRound) / Math.Max(1, rules.MissionShortenEvery);
            return Math.Max(rules.MissionMinSeconds, seconds) * SimTime.TicksPerSecond;
        }

        /// <summary>
        /// 通し番号 serial のミッションの種類（試合の種から。前の種類 previous は続けない。制限時間 limitSeconds より長くかかる種類と、
        /// 拠点のないステージの拠点のミッションは出さない）。
        /// </summary>
        public static MissionKind Pick(int seed, int serial, MissionKind? previous, int limitSeconds, bool hasBank)
        {
            Span<int> candidates = stackalloc int[Catalog.Length];
            int count = 0;
            for (int i = 0; i < Catalog.Length; i++)
            {
                MissionSpec spec = Catalog[i];
                if (spec.MinSeconds > limitSeconds || (spec.Kind == MissionKind.TouchBank && !hasBank)
                    || (previous.HasValue && spec.Kind == previous.Value))
                {
                    continue;
                }
                candidates[count++] = i;
            }
            return Catalog[candidates[StableHash.Range(seed, PickSalt, serial, count)]].Kind;
        }

        /// <summary>今のミッションが出ている間か（判定する前で、試合が終わっていない）。</summary>
        public static bool IsRunning(in MatchState match)
        {
            return match.MissionSerial >= 0 && match.MissionNextTick < 0 && !match.HasEnded;
        }

        /// <summary>今のミッションの残り（ティック。出ていなければ 0）。</summary>
        public static int TicksLeft(in MatchState match, int tick)
        {
            return IsRunning(match) ? Math.Max(0, match.MissionStartTick + match.MissionLimitTicks - tick) : 0;
        }

        /// <summary>ミッションに参加している（抜けていない）か。</summary>
        public static bool Participates(in CharacterState state)
        {
            return !state.Combat.HasLeft;
        }

        /// <summary>今のラウンドで残っている（抜けていなくて、脱落していない）か。</summary>
        public static bool Alive(in CharacterState state)
        {
            return !state.Combat.HasLeft && !state.Combat.Eliminated;
        }

        /// <summary>
        /// ティックの終わりに呼ぶ（tick は進めた後のティック。playing は試合中か）。hits はこのティックの命中、spawns は出現したときの状態。
        /// </summary>
        public static void Step(ref MatchState match, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            IReadOnlyList<CharacterState> spawns, IReadOnlyList<HitRecord> hits, StageBounds? bounds, IReadOnlyList<BankSpot> banks,
            MatchRules rules, int tick, bool playing)
        {
            if (!rules.IsMissions || !playing || match.HasEnded)
            {
                return;
            }
            if (match.MissionSerial < 0)
            {
                match.MissionRound = 1;
                match.MissionInRound = 0;
                Start(ref match, states, rules, tick, banks, null);
                return;
            }
            if (match.MissionJudged)
            {
                if (tick < match.MissionNextTick)
                {
                    return;
                }
                MissionKind previous = match.MissionKind;
                if (match.RoundWinner >= 0)
                {
                    // 新しいラウンド: 全員が出現位置から復活し、制限時間も初めに戻る。
                    for (int i = 0; i < states.Count; i++)
                    {
                        if (Participates(states[i]))
                        {
                            states[i] = KnockoutResolver.Revive(states[i], spawns[i], rules, configs[i].Combat);
                        }
                    }
                    match.MissionRound++;
                    match.MissionInRound = 0;
                    match.RoundWinner = -1;
                }
                else
                {
                    match.MissionInRound++;
                }
                Start(ref match, states, rules, tick, banks, previous);
                return;
            }
            Track(match, states, configs, hits, bounds, banks, rules, tick);
            if (tick >= match.MissionStartTick + match.MissionLimitTicks)
            {
                Judge(ref match, states, configs, spawns, bounds, rules, tick);
            }
        }

        private static void Start(ref MatchState match, List<CharacterState> states, MatchRules rules, int tick, IReadOnlyList<BankSpot> banks,
            MissionKind? previous)
        {
            int limit = LimitTicks(rules, match.MissionInRound);
            match.MissionSerial++;
            match.MissionKind = Pick(rules.Seed, match.MissionSerial, previous, limit / SimTime.TicksPerSecond, banks != null && banks.Count > 0);
            match.MissionStartTick = tick;
            match.MissionLimitTicks = limit;
            match.MissionNextTick = -1;
            match.MissionAllFailed = false;
            for (int i = 0; i < states.Count; i++)
            {
                CharacterState state = states[i];
                state.Mission = new MissionStatus
                {
                    Points = state.Mission.Points,
                    Result = MissionResult.Pending,
                    Base = match.MissionKind == MissionKind.Attack ? state.Combat.AttackSerial : state.Coins.Held + state.Coins.Banked,
                    Falls = state.Combat.Falls,
                    StartX = state.Position.X,
                    StartY = state.Position.Y,
                    Attached = state.Wire.Phase == WirePhase.Attached,
                };
                states[i] = state;
            }
        }

        // ミッションが出ている間の 1 ティック: その場で決まる達成と失敗を決める。
        private static void Track(in MatchState match, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            IReadOnlyList<HitRecord> hits, StageBounds? bounds, IReadOnlyList<BankSpot> banks, MatchRules rules, int tick)
        {
            MissionSpec spec = SpecOf(match.MissionKind);
            bool graceOver = tick - match.MissionStartTick > rules.MissionGraceTicks;
            for (int i = 0; i < states.Count; i++)
            {
                CharacterState state = states[i];
                if (!Alive(state) || state.Mission.Result != MissionResult.Pending)
                {
                    continue;
                }
                MissionStatus status = state.Mission;
                if (state.Combat.Falls > status.Falls)
                {
                    // ミッションの途中に撃破された（落ちたらアウト）。
                    status.Result = MissionResult.Failed;
                    state.Mission = status;
                    states[i] = state;
                    continue;
                }
                bool attached = state.Wire.Phase == WirePhase.Attached;
                switch (match.MissionKind)
                {
                    case MissionKind.GainCoins:
                        if (state.Coins.Held + state.Coins.Banked - status.Base >= spec.Amount)
                        {
                            status.Result = MissionResult.Cleared;
                        }
                        break;
                    case MissionKind.AttachWire:
                        if (attached && !status.Attached)
                        {
                            status.Count++;
                        }
                        if (status.Count >= spec.Amount)
                        {
                            status.Result = MissionResult.Cleared;
                        }
                        break;
                    case MissionKind.LandHit:
                        if (AnyHit(hits, i, attacker: true))
                        {
                            status.Result = MissionResult.Cleared;
                        }
                        break;
                    case MissionKind.Climb:
                        if (state.Position.Y >= ClimbTarget(status.StartY, spec.Amount, bounds))
                        {
                            status.Result = MissionResult.Cleared;
                        }
                        break;
                    case MissionKind.TouchBank:
                        if (banks != null && banks.Count > 0 && !state.Combat.IsWaitingToRespawn && !state.Combat.IsAway)
                        {
                            Vector2 bank = banks[BankRules.SpotAt(rules, banks.Count, tick - 1)].Position;
                            if (BankRules.Touches(state.Position, configs[i].Movement.HalfExtents, bank, rules.BankRadius))
                            {
                                status.Result = MissionResult.Cleared;
                            }
                        }
                        break;
                    case MissionKind.Travel:
                        {
                            float dx = state.Position.X - status.StartX;
                            float dy = state.Position.Y - status.StartY;
                            if (dx * dx + dy * dy >= spec.Amount * (float)spec.Amount)
                            {
                                status.Result = MissionResult.Cleared;
                            }
                            break;
                        }
                    case MissionKind.Attack:
                        if (state.Combat.AttackSerial - status.Base >= spec.Amount)
                        {
                            status.Result = MissionResult.Cleared;
                        }
                        break;
                    case MissionKind.NoGround:
                        if (graceOver && state.Grounded && !state.Combat.IsWaitingToRespawn)
                        {
                            status.Result = MissionResult.Failed;
                        }
                        break;
                    case MissionKind.NoHit:
                        if (AnyHit(hits, i, attacker: false))
                        {
                            status.Result = MissionResult.Failed;
                        }
                        break;
                    case MissionKind.NoWire:
                        if (graceOver && attached)
                        {
                            status.Result = MissionResult.Failed;
                        }
                        break;
                    case MissionKind.KeepMoving:
                        if (graceOver && !state.Combat.IsWaitingToRespawn)
                        {
                            float vx = state.Velocity.X;
                            float vy = state.Velocity.Y;
                            status.Count = vx * vx + vy * vy < StillSpeed * StillSpeed ? status.Count + 1 : 0;
                            if (status.Count >= StillTicks)
                            {
                                status.Result = MissionResult.Failed;
                            }
                        }
                        break;
                }
                status.Attached = attached;
                state.Mission = status;
                states[i] = state;
            }
        }

        // 時間が来た: まだ決まっていない人を決め、失敗した人を脱落させ、最後の 1 人（1 チーム）が決まったらポイントを渡す。
        private static void Judge(ref MatchState match, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            IReadOnlyList<CharacterState> spawns, StageBounds? bounds, MatchRules rules, int tick)
        {
            MissionSpec spec = SpecOf(match.MissionKind);
            float centerX = bounds.HasValue ? (bounds.Value.MinX + bounds.Value.MaxX) * 0.5f : 0f;
            int alive = 0;
            int failed = 0;
            for (int i = 0; i < states.Count; i++)
            {
                CharacterState state = states[i];
                if (!Alive(state))
                {
                    continue;
                }
                alive++;
                MissionStatus status = state.Mission;
                if (status.Result == MissionResult.Pending)
                {
                    switch (spec.Style)
                    {
                        case MissionStyle.Achieve:
                            status.Result = MissionResult.Failed;
                            break;
                        case MissionStyle.Avoid:
                            status.Result = MissionResult.Cleared;
                            break;
                        default:
                            status.Result = EndStateHolds(match.MissionKind, state, centerX) ? MissionResult.Cleared : MissionResult.Failed;
                            break;
                    }
                }
                if (status.Result == MissionResult.Failed)
                {
                    failed++;
                }
                state.Mission = status;
                states[i] = state;
            }
            match.MissionAllFailed = alive > 0 && failed == alive;
            if (!match.MissionAllFailed)
            {
                for (int i = 0; i < states.Count; i++)
                {
                    if (Alive(states[i]) && states[i].Mission.Result == MissionResult.Failed)
                    {
                        states[i] = KnockoutResolver.Eliminate(states[i], spawns[i], rules, configs[i].Combat);
                    }
                }
            }
            match.RoundWinner = RoundOver(states) ? FirstAlive(states) : -1;
            if (match.RoundWinner < 0)
            {
                match.MissionNextTick = tick + rules.MissionGapTicks;
                return;
            }
            // 残った人（チームなら、残ったチームの抜けていない全員）に 1 ポイント。
            CharacterState winner = states[match.RoundWinner];
            for (int i = 0; i < states.Count; i++)
            {
                CharacterState state = states[i];
                bool sameSide = i == match.RoundWinner || (winner.Combat.Team != 0 && state.Combat.Team == winner.Combat.Team);
                if (sameSide && Participates(state))
                {
                    state.Mission.Points++;
                    states[i] = state;
                }
            }
            if (states[match.RoundWinner].Mission.Points >= rules.MissionTargetPoints)
            {
                match.Winner = match.RoundWinner;
                match.EndTick = tick + rules.MissionEndDelayTicks;
                match.MissionNextTick = match.EndTick;
            }
            else
            {
                match.MissionNextTick = tick + rules.MissionRoundGapTicks;
            }
        }

        /// <summary>のぼるミッションの目標の高さ（出たときの高さ + amount。ステージの上の端の ClimbTopMargin 下より上にはしない）。</summary>
        public static float ClimbTarget(float startY, int amount, StageBounds? bounds)
        {
            float target = startY + amount;
            if (bounds.HasValue)
            {
                target = Math.Min(target, bounds.Value.MaxY - ClimbTopMargin);
            }
            return target;
        }

        /// <summary>時間が来たときの様子で決まるミッションを、state が満たしているか（centerX はステージの左右の真ん中）。</summary>
        public static bool EndStateHolds(MissionKind kind, in CharacterState state, float centerX)
        {
            if (state.Combat.IsWaitingToRespawn)
            {
                return false;
            }
            switch (kind)
            {
                case MissionKind.EndLeft:
                    return state.Position.X < centerX;
                case MissionKind.EndRight:
                    return state.Position.X > centerX;
                case MissionKind.EndAirborne:
                    return !state.Grounded;
                default:
                    return false;
            }
        }

        /// <summary>
        /// ラウンドが終わったか: 残っている人が 1 人以上いて、その全員が同じ側（個人戦なら 1 人、チーム対戦なら同じチーム）で、参加している人は
        /// 2 つ以上の側に分かれている（1 人だけの試合は終わらない）。
        /// </summary>
        public static bool RoundOver(IReadOnlyList<CharacterState> states)
        {
            int first = FirstAlive(states);
            if (first < 0)
            {
                return false;
            }
            bool rivalParticipates = false;
            for (int i = 0; i < states.Count; i++)
            {
                if (i == first || TeamRules.Allies(states, first, i))
                {
                    continue;
                }
                if (Alive(states[i]))
                {
                    return false;
                }
                rivalParticipates |= Participates(states[i]);
            }
            return rivalParticipates;
        }

        private static int FirstAlive(IReadOnlyList<CharacterState> states)
        {
            for (int i = 0; i < states.Count; i++)
            {
                if (Alive(states[i]))
                {
                    return i;
                }
            }
            return -1;
        }

        // このティックに、index が攻撃を当てた（attacker）か受けた（!attacker）か（ガードされた・したものは数えない）。
        private static bool AnyHit(IReadOnlyList<HitRecord> hits, int index, bool attacker)
        {
            if (hits == null)
            {
                return false;
            }
            for (int h = 0; h < hits.Count; h++)
            {
                HitRecord hit = hits[h];
                if (hit.Result == HitResult.Hit && (attacker ? hit.Attacker == index && hit.Victim != index : hit.Victim == index))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
