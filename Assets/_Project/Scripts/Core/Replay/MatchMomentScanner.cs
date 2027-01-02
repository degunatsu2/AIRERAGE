using System;
using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Match;
using Airerage.Core.Simulation;

namespace Airerage.Core.Replay
{
    /// <summary>名場面の出来事の種類（docs/23_quality_up_plan.md T10-11）。</summary>
    public enum MomentKind : byte
    {
        /// <summary>2 回以上つながったコンボ（相手ののけぞりが切れたか、撃破されたところで終わる）。</summary>
        Combo = 0,

        /// <summary>FATAL（速く打った撃破技など）を当てた。</summary>
        Fatal = 1,

        /// <summary>ルーレットの最大（JACKPOT）の攻撃を当てた。</summary>
        Jackpot = 2,

        /// <summary>相手を撃破した（最後にダメージを与えていた）。</summary>
        Knockout = 3,

        /// <summary>拠点でコインを確定した。</summary>
        Bank = 4,

        /// <summary>拠点でコインを確定して、ただ一人の首位になった（逆転）。</summary>
        LeadChange = 5,
    }

    /// <summary>1 つの名場面の出来事。ティックはどれもワールドのティック（その状態が見えるティック）。</summary>
    public struct MatchMoment : IEquatable<MatchMoment>
    {
        public MomentKind Kind;

        /// <summary>手柄の人（見せる人）。</summary>
        public int Player;

        /// <summary>相手（いなければ -1）。</summary>
        public int Other;

        /// <summary>出来事の始まり（コンボなら最初の命中の少し前）。</summary>
        public int Start;

        /// <summary>決め手のティック（スローの中心。撃破なら撃破につながった命中、コンボなら最後の命中）。</summary>
        public int Anchor;

        /// <summary>出来事の終わり（撃破なら外へ出た少し後）。</summary>
        public int End;

        /// <summary>出来事に気づいたティック（撃破なら外へ出たティック、コンボなら終わったティック）。</summary>
        public int At;

        /// <summary>点数（ハイライトを選ぶのに使う）。</summary>
        public int Value;

        /// <summary>コンボのつながった数（コンボのとき）。</summary>
        public int Hits;

        /// <summary>コンボのダメージの合計（コンボのとき）。</summary>
        public int Damage;

        /// <summary>確定したコインの数（拠点のとき）。</summary>
        public int Amount;

        public bool Equals(MatchMoment other)
        {
            return Kind == other.Kind && Player == other.Player && Other == other.Other && Start == other.Start && Anchor == other.Anchor
                && End == other.End && At == other.At && Value == other.Value && Hits == other.Hits && Damage == other.Damage
                && Amount == other.Amount;
        }

        public override bool Equals(object obj) => obj is MatchMoment other && Equals(other);

        public override int GetHashCode() => HashCode.Combine((int)Kind, Player, Other, Anchor, At, Value);

        public override string ToString() => $"{Kind} P{Player + 1}->P{Other + 1} @{Anchor} [{Start},{End}] v{Value}";
    }

    /// <summary>試合のハイライト（V-2）。手柄の人の、短い時間に集まった名場面の範囲。</summary>
    public struct MatchHighlight
    {
        /// <summary>見せる人（ハイライトがなければ -1）。</summary>
        public int Player;

        /// <summary>見せる範囲（ワールドのティック。End は含まない）。</summary>
        public int Start;
        public int End;

        /// <summary>スローにする決め手のティック（撃破か FATAL があれば。なければ -1）。</summary>
        public int SlowAnchor;

        /// <summary>撃破の相手など、一緒に映す人（いなければ -1）。</summary>
        public int Other;

        /// <summary>範囲の中の出来事の点数の合計。</summary>
        public int Score;

        /// <summary>範囲の中の最大のコンボのつながった数と、コンボのダメージの合計。</summary>
        public int MaxHits;
        public int Damage;

        /// <summary>範囲の中の撃破・FATAL・JACKPOT の数と、確定したコイン。</summary>
        public int Knockouts;
        public int Fatals;
        public int Jackpots;
        public int Banked;

        /// <summary>範囲の中で逆転した（拠点で確定してただ一人の首位になった）か。</summary>
        public bool LeadChange;

        public bool IsValid => Player >= 0 && End > Start;

        public static MatchHighlight None => new MatchHighlight { Player = -1, SlowAnchor = -1, Other = -1 };
    }

    /// <summary>決着の場面（V-1）の種類。</summary>
    public enum FinalMomentKind : byte
    {
        None = 0,

        /// <summary>試合の終わりの直前の撃破。</summary>
        Knockout = 1,

        /// <summary>アディショナルタイムに拠点へたどり着いて勝った。</summary>
        Bank = 2,
    }

    /// <summary>決着の場面（V-1）。スローで見せる範囲。ティックはワールドのティック。</summary>
    public struct FinalMoment
    {
        public FinalMomentKind Kind;

        /// <summary>映す人（撃破した人・拠点にたどり着いた人）。</summary>
        public int Focus;

        /// <summary>撃破された人（いなければ -1）。</summary>
        public int Other;

        /// <summary>見せる範囲（End は含まない）。</summary>
        public int Start;
        public int End;

        /// <summary>スローにする範囲（SlowTo は含まない）。</summary>
        public int SlowFrom;
        public int SlowTo;

        /// <summary>決め手のティック（撃破につながった命中・拠点に着いたティック）。</summary>
        public int Impact;

        public bool IsValid => Kind != FinalMomentKind.None && End > Start;

        public static FinalMoment None => new FinalMoment { Focus = -1, Other = -1, Impact = -1 };
    }

    /// <summary>
    /// 確定したワールドを 1 ティックずつ見て、名場面（コンボ・FATAL・撃破・逆転）を集める（docs/23_quality_up_plan.md T10-11）。
    /// 試合の後のハイライト（V-2。Overwatch の Play of the Game のように、短い時間に集まった出来事の点数の合計がいちばん高い場面を、勝った人の中から）と、
    /// 決着の場面（V-1。試合の終わりの直前の撃破か、アディショナルタイムに拠点へたどり着いた場面）を選ぶ。
    /// 状態を読むだけで、ワールドに何も書かない（試合の進み方は変わらない）。同じワールドの流れからは、いつも同じ結果を出す（決定論）。
    /// 点数と長さは【仮】（変えてよい）。
    /// </summary>
    public sealed class MatchMomentScanner
    {
        /// <summary>ハイライトで点数を足し合わせる、出来事の決め手の間の長さ（6 秒）【仮】。</summary>
        public const int HighlightWindowTicks = 360;

        /// <summary>ハイライトの前と後に足す長さ（1.25 秒・1 秒）【仮】。</summary>
        public const int HighlightLeadTicks = 75;
        public const int HighlightTailTicks = 60;

        /// <summary>ハイライトの長さの範囲（5〜8 秒。docs/22 の V-2）。</summary>
        public const int HighlightMinTicks = 300;
        public const int HighlightMaxTicks = 480;

        /// <summary>ハイライトにする点数の下限（これより低ければハイライトを出さない）【仮】。</summary>
        public const int HighlightThreshold = 25;

        /// <summary>決着の撃破を探す、試合の終わりの前の長さ（4 秒）【仮】。</summary>
        public const int FinalSearchTicks = 240;

        /// <summary>決着の場面の、決め手の前に見せる長さ（撃破は 1 秒、拠点は 1.5 秒）と、終わりの後に見せる長さ【仮】。</summary>
        public const int FinalLeadTicks = 60;
        public const int FinalBankLeadTicks = 90;
        public const int FinalTailTicks = 24;

        /// <summary>スローにする範囲（決め手の前 6 ティックから後 18 ティック。0.4 秒の出来事を 0.3 倍で約 1.3 秒）【仮】。</summary>
        public const int SlowBeforeTicks = 6;
        public const int SlowAfterTicks = 18;

        /// <summary>同じ人の撃破が続いたと見なす間（6 秒。2 人目からマルチ撃破の上乗せ）【仮】。</summary>
        public const int MultiKnockoutTicks = 360;

        /// <summary>撃破につながった命中から外へ出るまでの長さの上限（これより前の命中は決め手にしない）。</summary>
        public const int ImpactLookbackTicks = 180;

        /// <summary>点数【仮】: コンボは ダメージ＋つながった数ごとに 3、FATAL 30、JACKPOT 25、撃破 40（続けて撃破すると 25 を足す）、
        /// 拠点の確定は 3 枚ごとに 1（40 まで）、逆転 25。</summary>
        public const int ComboHitValue = 3;
        public const int FatalValue = 30;
        public const int JackpotValue = 25;
        public const int KnockoutValue = 40;
        public const int MultiKnockoutBonus = 25;
        public const int BankDivisor = 3;
        public const int BankCap = 40;
        public const int LeadChangeValue = 25;

        /// <summary>名場面にする拠点の確定の下限（枚）。</summary>
        public const int MinimumBanked = 10;

        private readonly CharacterState[] _previous;
        private readonly CharacterState[] _current;
        private readonly OpenCombo[] _combos;
        private readonly List<MatchMoment> _moments = new List<MatchMoment>();
        private bool _primed;
        private int _lastTick = int.MinValue;

        public MatchMomentScanner(int playerCount)
        {
            if (playerCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(playerCount), playerCount, "1 人以上です");
            }
            _previous = new CharacterState[playerCount];
            _current = new CharacterState[playerCount];
            _combos = new OpenCombo[playerCount];
        }

        public int PlayerCount => _previous.Length;

        /// <summary>集めた出来事（気づいた順）。</summary>
        public IReadOnlyList<MatchMoment> Moments => _moments;

        /// <summary>最後に見たワールドのティック（まだ見ていなければ int.MinValue）。</summary>
        public int LastTick => _lastTick;

        /// <summary>
        /// 1 ティック進んだ後のワールドを見る（ティックの順に、同じワールドの流れで呼ぶ）。最初の 1 回は始めの状態を覚えるだけ。
        /// 人数が違うワールド、前と同じか前より前のティックなら ArgumentException。
        /// </summary>
        public void Observe(SimWorld world)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }
            if (world.CharacterCount != _previous.Length)
            {
                throw new ArgumentException($"ワールドの人数（{world.CharacterCount}）が {_previous.Length} 人と違います", nameof(world));
            }
            for (int p = 0; p < _current.Length; p++)
            {
                _current[p] = world.GetState(p);
            }
            Advance(world.Tick);
        }

        /// <summary>ティック tick の全員の状態 states を見る（Observe(SimWorld) と同じ。テストと、ワールドを持たない呼び出し用）。</summary>
        public void Observe(int tick, IReadOnlyList<CharacterState> states)
        {
            if (states == null)
            {
                throw new ArgumentNullException(nameof(states));
            }
            if (states.Count != _previous.Length)
            {
                throw new ArgumentException($"状態の数（{states.Count}）が {_previous.Length} 人と違います", nameof(states));
            }
            for (int p = 0; p < _current.Length; p++)
            {
                _current[p] = states[p];
            }
            Advance(tick);
        }

        private void Advance(int tick)
        {
            if (tick <= _lastTick)
            {
                throw new ArgumentException($"ティック {tick} は前に見たティック {_lastTick} より後ではありません", nameof(tick));
            }
            if (_primed)
            {
                for (int p = 0; p < _current.Length; p++)
                {
                    ObservePlayer(p, tick);
                }
            }
            _primed = true;
            _lastTick = tick;
            Array.Copy(_current, _previous, _current.Length);
        }

        /// <summary>
        /// ハイライトを選ぶ。[earliest, latest] に決め手のある出来事から、人ごとに HighlightWindowTicks の中に集まった点数の合計が
        /// いちばん高い範囲（同じなら後の範囲・番号の小さい人）。合計が HighlightThreshold より低ければ None。
        /// 範囲は前後を足して HighlightMinTicks〜HighlightMaxTicks にし、[earliest, latest] に収める。
        /// eligible を渡すと、true の番号の人の場面だけから選ぶ（勝った人・勝ったチームのプレイ。MatchResults.Winners。ユーザーの決定、2026-12-22）。
        /// </summary>
        public MatchHighlight BestHighlight(int earliest, int latest, IReadOnlyList<bool> eligible = null)
        {
            MatchHighlight best = MatchHighlight.None;
            int bestScore = 0;
            int bestAnchor = int.MinValue;
            var mine = new List<MatchMoment>();
            for (int player = 0; player < _previous.Length; player++)
            {
                if (eligible != null && (player >= eligible.Count || !eligible[player]))
                {
                    continue;
                }
                mine.Clear();
                foreach (MatchMoment moment in _moments)
                {
                    if (moment.Player == player && moment.Value > 0 && moment.Anchor >= earliest && moment.Anchor <= latest)
                    {
                        mine.Add(moment);
                    }
                }
                // 決め手の順（同じなら気づいた順）。List.Sort は安定でないので、番号を足して比べる。
                SortByAnchor(mine);
                int sum = 0;
                int first = 0;
                for (int last = 0; last < mine.Count; last++)
                {
                    sum += mine[last].Value;
                    while (mine[last].Anchor - mine[first].Anchor > HighlightWindowTicks)
                    {
                        sum -= mine[first].Value;
                        first++;
                    }
                    // 点数の高い範囲。同じなら後の範囲（人は番号の順に見るので、まったく同じなら番号の小さい人のまま）。
                    if (sum >= HighlightThreshold && (sum > bestScore || (sum == bestScore && mine[last].Anchor > bestAnchor)))
                    {
                        bestScore = sum;
                        bestAnchor = mine[last].Anchor;
                        best = Summarize(mine, first, last, player, sum, earliest, latest);
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// 決着の場面を選ぶ。latest は記録がある最後のティック。アディショナルタイムに拠点へたどり着いて勝った試合はその場面、
        /// それ以外は試合の終わりの前 FinalSearchTicks の中のいちばん後の撃破（手柄の人がいるもの）。なければ None。
        /// タイムアタックは対象にしない（クリアの演出は TimeAttackHud）。
        /// </summary>
        public FinalMoment FindFinal(MatchRules rules, in MatchState match, int latest)
        {
            if (rules == null || rules.IsTimeAttack)
            {
                return FinalMoment.None;
            }
            int end = EndTickOf(rules, match);
            if (end < 0 || end > latest)
            {
                return FinalMoment.None;
            }
            int earliest = rules.CountdownTicks;
            if (!rules.IsMissions && match.Winner >= 0 && match.Winner < _previous.Length)
            {
                var bank = new FinalMoment
                {
                    Kind = FinalMomentKind.Bank,
                    Focus = match.Winner,
                    Other = -1,
                    Impact = end,
                    Start = Math.Max(earliest, end - FinalBankLeadTicks),
                    SlowFrom = end - SlowBeforeTicks,
                    SlowTo = end + SlowAfterTicks,
                    End = Math.Min(latest + 1, end + SlowAfterTicks + FinalTailTicks),
                };
                return bank.IsValid ? bank : FinalMoment.None;
            }
            for (int i = _moments.Count - 1; i >= 0; i--)
            {
                MatchMoment moment = _moments[i];
                if (moment.Kind != MomentKind.Knockout || moment.At > end)
                {
                    continue;
                }
                if (moment.At < end - FinalSearchTicks)
                {
                    break;
                }
                var knockout = new FinalMoment
                {
                    Kind = FinalMomentKind.Knockout,
                    Focus = moment.Player,
                    Other = moment.Other,
                    Impact = moment.Anchor,
                    Start = Math.Max(earliest, moment.Anchor - FinalLeadTicks),
                    SlowFrom = moment.Anchor - SlowBeforeTicks,
                    SlowTo = moment.Anchor + SlowAfterTicks,
                    End = Math.Min(latest + 1, Math.Max(moment.Anchor + SlowAfterTicks, moment.At) + FinalTailTicks),
                };
                return knockout.IsValid ? knockout : FinalMoment.None;
            }
            return FinalMoment.None;
        }

        /// <summary>試合が終わった（Finished になった）ティック。時間の制限がなく、まだ終わっていなければ -1。</summary>
        public static int EndTickOf(MatchRules rules, in MatchState match)
        {
            if (rules == null)
            {
                return -1;
            }
            if (match.HasEnded)
            {
                return match.EndTick;
            }
            if (!rules.HasTimeLimit)
            {
                return -1;
            }
            int timeUp = rules.CountdownTicks + rules.DurationTicks;
            return match.HasOvertime ? Math.Max(timeUp, match.OvertimeStartTick + rules.OvertimeTicks) : timeUp;
        }

        // 1 人分: コンボの始まり・続き・終わり、FATAL・JACKPOT、撃破、拠点の確定。
        private void ObservePlayer(int p, int tick)
        {
            CharacterState before = _previous[p];
            CharacterState now = _current[p];
            CombatState combat = now.Combat;
            bool newHit = combat.LastDamagedTick != before.Combat.LastDamagedTick && combat.HasLastAttacker && combat.LastAttacker != p
                && combat.LastAttacker < _previous.Length && combat.ComboCount > 0;
            if (newHit)
            {
                int hitTick = combat.LastDamagedTick + 1;
                ref OpenCombo open = ref _combos[p];
                if (combat.ComboCount == 1 || !open.Active || open.Attacker != combat.LastAttacker)
                {
                    CloseCombo(p, tick);
                    open = new OpenCombo
                    {
                        Active = true,
                        Attacker = combat.LastAttacker,
                        FirstHit = hitTick,
                    };
                }
                open.LastHit = hitTick;
                open.Hits = combat.ComboCount;
                open.Damage = combat.ComboDamage;
            }
            else if (_combos[p].Active && now.Action.Kind != ActionKind.Hitstun && combat.HitstopTicksLeft == 0)
            {
                CloseCombo(p, tick);
            }

            if (combat.FatalHitCount > before.Combat.FatalHitCount && combat.HasLastAttacker && combat.LastAttacker != p)
            {
                AddInstant(MomentKind.Fatal, combat.LastAttacker, p, combat.LastDamagedTick + 1, tick, FatalValue);
            }
            if (combat.JackpotHitCount > before.Combat.JackpotHitCount && combat.HasLastAttacker && combat.LastAttacker != p)
            {
                AddInstant(MomentKind.Jackpot, combat.LastAttacker, p, combat.LastDamagedTick + 1, tick, JackpotValue);
            }

            if (combat.Falls > before.Combat.Falls)
            {
                CloseCombo(p, tick);
                // 手柄は外へ出る前の状態の「最後にダメージを与えた人」（その人の撃破の数が増えていれば）。
                int attacker = before.Combat.HasLastAttacker ? before.Combat.LastAttacker : -1;
                if (attacker == p || attacker < 0 || attacker >= _previous.Length
                    || _current[attacker].Combat.Knockouts <= _previous[attacker].Combat.Knockouts)
                {
                    attacker = -1;
                }
                if (attacker >= 0)
                {
                    int impact = before.Combat.LastDamagedTick + 1;
                    if (impact > tick || tick - impact > ImpactLookbackTicks)
                    {
                        impact = tick - 20;
                    }
                    int value = KnockoutValue;
                    for (int i = _moments.Count - 1; i >= 0; i--)
                    {
                        MatchMoment earlier = _moments[i];
                        if (earlier.At < tick - MultiKnockoutTicks)
                        {
                            break;
                        }
                        if (earlier.Kind == MomentKind.Knockout && earlier.Player == attacker)
                        {
                            value += MultiKnockoutBonus;
                            break;
                        }
                    }
                    _moments.Add(new MatchMoment
                    {
                        Kind = MomentKind.Knockout,
                        Player = attacker,
                        Other = p,
                        Start = impact - 45,
                        Anchor = impact,
                        End = tick + 20,
                        At = tick,
                        Value = value,
                    });
                }
            }

            int gained = now.Coins.Banked - before.Coins.Banked;
            if (gained >= MinimumBanked)
            {
                bool lead = !MatchFlow.IsSoleLeader(_previous, p) && MatchFlow.IsSoleLeader(_current, p);
                _moments.Add(new MatchMoment
                {
                    Kind = lead ? MomentKind.LeadChange : MomentKind.Bank,
                    Player = p,
                    Other = -1,
                    Start = tick - 60,
                    Anchor = tick,
                    End = tick + 30,
                    At = tick,
                    Value = Math.Min(BankCap, gained / BankDivisor) + (lead ? LeadChangeValue : 0),
                    Amount = gained,
                });
            }
        }

        private void AddInstant(MomentKind kind, int player, int other, int anchor, int tick, int value)
        {
            _moments.Add(new MatchMoment
            {
                Kind = kind,
                Player = player,
                Other = other,
                Start = anchor - 30,
                Anchor = anchor,
                End = anchor + 30,
                At = tick,
                Value = value,
            });
        }

        // 受けている人 victim のコンボを終える（2 回以上つながっていれば名場面に加える）。
        private void CloseCombo(int victim, int tick)
        {
            OpenCombo open = _combos[victim];
            _combos[victim] = default;
            if (!open.Active || open.Hits < 2)
            {
                return;
            }
            _moments.Add(new MatchMoment
            {
                Kind = MomentKind.Combo,
                Player = open.Attacker,
                Other = victim,
                Start = open.FirstHit - 20,
                Anchor = open.LastHit,
                End = Math.Max(open.LastHit + 30, tick),
                At = tick,
                Value = open.Damage + ComboHitValue * (open.Hits - 1),
                Hits = open.Hits,
                Damage = open.Damage,
            });
        }

        // mine[first..last] の出来事からハイライトを作る。
        private static MatchHighlight Summarize(List<MatchMoment> mine, int first, int last, int player, int score, int earliest, int latest)
        {
            var highlight = new MatchHighlight
            {
                Player = player,
                Score = score,
                SlowAnchor = -1,
                Other = -1,
            };
            int start = int.MaxValue;
            int end = int.MinValue;
            int slowValue = -1;
            for (int i = first; i <= last; i++)
            {
                MatchMoment moment = mine[i];
                start = Math.Min(start, moment.Start);
                end = Math.Max(end, moment.End);
                switch (moment.Kind)
                {
                    case MomentKind.Combo:
                        highlight.MaxHits = Math.Max(highlight.MaxHits, moment.Hits);
                        highlight.Damage += moment.Damage;
                        break;
                    case MomentKind.Fatal:
                        highlight.Fatals++;
                        break;
                    case MomentKind.Jackpot:
                        highlight.Jackpots++;
                        break;
                    case MomentKind.Knockout:
                        highlight.Knockouts++;
                        break;
                    case MomentKind.Bank:
                    case MomentKind.LeadChange:
                        highlight.Banked += moment.Amount;
                        highlight.LeadChange |= moment.Kind == MomentKind.LeadChange;
                        break;
                }
                bool slowable = moment.Kind == MomentKind.Knockout || moment.Kind == MomentKind.Fatal || moment.Kind == MomentKind.Jackpot;
                if (slowable && moment.Value >= slowValue)
                {
                    slowValue = moment.Value;
                    highlight.SlowAnchor = moment.Anchor;
                    highlight.Other = moment.Other;
                }
            }
            if (highlight.Other < 0)
            {
                // スローにする出来事がなければ、いちばん点数の高い出来事の相手を一緒に映す。
                int bestValue = -1;
                for (int i = first; i <= last; i++)
                {
                    if (mine[i].Value > bestValue)
                    {
                        bestValue = mine[i].Value;
                        highlight.Other = mine[i].Other;
                    }
                }
            }
            start -= HighlightLeadTicks;
            end += HighlightTailTicks;
            if (end - start < HighlightMinTicks)
            {
                // 短ければ、前へ 2/3・後へ 1/3 だけ伸ばす（前の流れのほうが場面が分かる）。
                int missing = HighlightMinTicks - (end - start);
                start -= missing * 2 / 3;
                end += missing - missing * 2 / 3;
            }
            if (end - start > HighlightMaxTicks)
            {
                // 長ければ、前を削る（決め手と終わりは残す）。
                start = end - HighlightMaxTicks;
            }
            // 記録の範囲に収める（はみ出した分は反対の側へ寄せる）。
            if (start < earliest)
            {
                end = Math.Min(latest + 1, end + (earliest - start));
                start = earliest;
            }
            if (end > latest + 1)
            {
                start = Math.Max(earliest, start - (end - latest - 1));
                end = latest + 1;
            }
            highlight.Start = start;
            highlight.End = end;
            return highlight;
        }

        // 決め手の順に並べる（同じ決め手は加えた順のまま）。
        private static void SortByAnchor(List<MatchMoment> moments)
        {
            for (int i = 1; i < moments.Count; i++)
            {
                MatchMoment moment = moments[i];
                int j = i - 1;
                while (j >= 0 && moments[j].Anchor > moment.Anchor)
                {
                    moments[j + 1] = moments[j];
                    j--;
                }
                moments[j + 1] = moment;
            }
        }

        private struct OpenCombo
        {
            public bool Active;
            public int Attacker;
            public int FirstHit;
            public int LastHit;
            public int Hits;
            public int Damage;
        }
    }
}
