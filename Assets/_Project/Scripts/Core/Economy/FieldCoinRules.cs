using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Match;
using Airerage.Core.Simulation;

namespace Airerage.Core.Economy
{
    /// <summary>
    /// フィールドのコインの決まり（docs/12_match_plan.md T4-4）。SimWorld が、全員を進めて命中と撃破を決めた後に呼ぶ。
    /// 増減はすべて CoinLedger を通す。
    /// - 出現: 試合が始まったとき、ふつうの出現地点の全部に出す。その後は、コインが拾われてから
    ///   MatchRules.CoinSpawnIntervalTicks たつと、同じ地点にまた出す（拾われてから数える。ユーザーの要望、2026-10-13）。
    ///   同じ地点のコインは1つまで。出現地点のコインは消えない。終盤に間隔が短くなる COIN RUSH はなくした（ホットエリアに置き換えた。
    ///   ユーザーの要望、2026-11-02。HotAreaRules）。
    /// - 100 枚のコイン: 時間の制限があるとき、残り MatchRules.JackpotTicksBeforeEnd（1 分 10 秒）で予告し（表示と音だけ）、
    ///   その MatchRules.JackpotNoticeTicks（10 秒）後に出す。場所は候補の地点（CoinSpawnKind.Jackpot）から1つを、試合の種
    ///   （MatchRules.Seed）で選ぶ。1 試合に1回。予告の時刻と場所は、ティック数とルールだけから決まる（JackpotAnnounceTick など）。
    /// - 拾得: キャラクターの箱を MatchRules.CoinPickupRadius だけ広げた中にコインの中心が入ったら拾う。何人も触れていたら、
    ///   いちばん近い人（同じなら番号の小さい人）が拾う。復帰を待っている人は拾わない。拾えるティックより前は拾えない。
    ///   拾った人は、コインの価値 × CombatTuning.GaugePerCoin のゲージも得る（ユーザーの要望、2026-10-15）。
    /// - 消滅: 寿命（ExpireTick）のティックで消える（ドロップのコイン。T4-6）。
    /// コインは番号の順、キャラクターは番号の順に調べる（結果が順番で変わらない）。
    /// </summary>
    public static class FieldCoinRules
    {
        private const int Never = int.MaxValue;

        // 100 枚のコインの場所を選ぶ乱数の、ほかの選択と分けるための数。
        private const int JackpotSalt = 100;

        /// <param name="tick">このティック（進めた後のティック。取引のイベント ID に使う）。</param>
        /// <param name="playing">試合中か（出現は試合中だけ）。</param>
        public static void Step(CoinLedger ledger, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            IReadOnlyList<CoinSpawnPoint> spawns, MatchRules rules, int tick, bool playing)
        {
            if (playing)
            {
                Spawn(ledger, spawns, rules, tick);
            }
            Pickup(ledger, states, configs, spawns, rules, tick);
            Expire(ledger, tick);
        }

        private static void Spawn(CoinLedger ledger, IReadOnlyList<CoinSpawnPoint> spawns, MatchRules rules, int tick)
        {
            if (spawns == null)
            {
                return;
            }
            for (int i = 0; i < spawns.Count; i++)
            {
                if (spawns[i].Kind != CoinSpawnKind.Regular || tick < ledger.Field.SpawnReadyTick(i) || HasCoinFrom(ledger.Field, i))
                {
                    continue;
                }
                CoinSpawnPoint point = spawns[i];
                ledger.Spawn(new CoinEventId(tick, CoinEventKind.Spawn, i), point.Position, point.Value, tick, Never, i);
            }
            SpawnJackpot(ledger, spawns, rules, tick);
        }

        /// <summary>
        /// 100 枚のコインを予告するティック（それまでに進めたティック数。MatchRules.PhaseAt と同じ数え方）。
        /// 出ない試合（時間の制限がない、試合が短すぎる）なら -1。
        /// </summary>
        public static int JackpotAnnounceTick(MatchRules rules)
        {
            if (!rules.HasTimeLimit || rules.DurationTicks <= rules.JackpotTicksBeforeEnd)
            {
                return -1;
            }
            return rules.CountdownTicks + rules.DurationTicks - rules.JackpotTicksBeforeEnd;
        }

        /// <summary>100 枚のコインが出るティック（このティックからのステップで出る）。出ない試合なら -1。</summary>
        public static int JackpotSpawnTick(MatchRules rules)
        {
            int announce = JackpotAnnounceTick(rules);
            return announce < 0 ? -1 : announce + rules.JackpotNoticeTicks;
        }

        /// <summary>100 枚のコインが出る地点の番号（spawns の中の番号。候補がない・出ない試合なら -1）。</summary>
        public static int JackpotSpot(MatchRules rules, IReadOnlyList<CoinSpawnPoint> spawns)
        {
            if (spawns == null || JackpotAnnounceTick(rules) < 0)
            {
                return -1;
            }
            int candidates = 0;
            for (int i = 0; i < spawns.Count; i++)
            {
                candidates += spawns[i].Kind == CoinSpawnKind.Jackpot ? 1 : 0;
            }
            if (candidates == 0)
            {
                return -1;
            }
            int chosen = StableHash.Range(rules.Seed, JackpotSalt, 0, candidates);
            for (int i = 0; i < spawns.Count; i++)
            {
                if (spawns[i].Kind == CoinSpawnKind.Jackpot && chosen-- == 0)
                {
                    return i;
                }
            }
            return -1;
        }

        private static void SpawnJackpot(CoinLedger ledger, IReadOnlyList<CoinSpawnPoint> spawns, MatchRules rules, int tick)
        {
            // tick は進めた後のティックなので、このステップは tick - 1 から。
            if (tick - 1 != JackpotSpawnTick(rules))
            {
                return;
            }
            int spot = JackpotSpot(rules, spawns);
            if (spot >= 0)
            {
                ledger.Spawn(new CoinEventId(tick, CoinEventKind.Spawn, spot), spawns[spot].Position, spawns[spot].Value, tick, Never, spot);
            }
        }

        private static bool HasCoinFrom(CoinField field, int source)
        {
            foreach (FieldCoin coin in field.Coins)
            {
                if (coin.Source == source)
                {
                    return true;
                }
            }
            return false;
        }

        private static void Pickup(CoinLedger ledger, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs,
            IReadOnlyList<CoinSpawnPoint> spawns, MatchRules rules, int tick)
        {
            IReadOnlyList<FieldCoin> coins = ledger.Field.Coins;
            for (int c = 0; c < coins.Count; c++)
            {
                FieldCoin coin = coins[c];
                if (tick < coin.PickableFromTick)
                {
                    continue;
                }
                int picker = ClosestToucher(coin.Position, states, configs, rules.CoinPickupRadius);
                if (picker >= 0 && ledger.Pickup(new CoinEventId(tick, CoinEventKind.Pickup, coin.Id), coin.Id, states, picker))
                {
                    // 拾ったコインの価値の分だけ、ゲージも増える（ユーザーの要望、2026-10-15）。
                    CharacterState state = states[picker];
                    CombatTuning.AddGauge(ref state.Combat, coin.Value * configs[picker].Combat.GaugePerCoin, configs[picker].Skills.CoinBoost);
                    // 効率が上がっていれば、ボーナスをためる（フィーバータイム。CoinBonusRules）。
                    CoinBonusRules.Accrue(ref state, configs[picker], coin.Value);
                    states[picker] = state;
                    if (coin.Source >= 0)
                    {
                        // 拾われたときから、次に出るまでを数える。タイムアタック（M-4）では出直さない（拾った地点の印。TimeAttackRules）。
                        ledger.Field.SetSpawnReady(coin.Source, rules.IsTimeAttack ? Never : tick + rules.CoinSpawnIntervalTicks);
                    }
                    if (rules.CoinChain && IsStageCoin(coin, spawns))
                    {
                        Chain(ledger, states, picker, rules, tick, coin.Id);
                    }
                    // 拾ったコインはなくなったので、同じ位置から調べ直す。
                    c--;
                }
            }
        }

        /// <summary>
        /// 連鎖に数えるコインか（ふつうの出現地点に出たコイン。ドロップ・ホットエリア・100 枚のコインは数えない。S-3）。
        /// </summary>
        public static bool IsStageCoin(in FieldCoin coin, IReadOnlyList<CoinSpawnPoint> spawns)
        {
            return coin.Origin == CoinEventKind.Spawn && spawns != null && coin.Source >= 0 && coin.Source < spawns.Count
                && spawns[coin.Source].Kind == CoinSpawnKind.Regular;
        }

        /// <summary>
        /// 連鎖の何枚目のボーナス（2 枚目から +1・+2…、rules.CoinChainMaxBonus まで。1 枚目と連鎖を切ったルールは 0）。表示にも使う。
        /// </summary>
        public static int ChainBonusOf(int chain, MatchRules rules)
        {
            return rules.CoinChain ? Math.Max(0, Math.Min(chain - 1, rules.CoinChainMaxBonus)) : 0;
        }

        /// <summary>キャラクター state の連鎖が、ティック tick にまだ続いているか（次に拾えばつながる）。</summary>
        public static bool ChainAlive(in CharacterState state, MatchRules rules, int tick)
        {
            return rules.CoinChain && state.CoinChain > 0 && tick - state.CoinChainTick <= rules.CoinChainWindowTicks;
        }

        // コインの連鎖（S-3）: 前に拾ってから CoinChainWindowTicks 以内なら数を足し、2 枚目からボーナスを渡す（台帳の取引。拾ったコインの番号で
        // 1 回だけ）。間があいていたら 1 から数え直す。
        private static void Chain(CoinLedger ledger, List<CharacterState> states, int picker, MatchRules rules, int tick, int coinId)
        {
            CharacterState state = states[picker];
            state.CoinChain = ChainAlive(state, rules, tick) ? state.CoinChain + 1 : 1;
            state.CoinChainTick = tick;
            states[picker] = state;
            int bonus = ChainBonusOf(state.CoinChain, rules);
            if (bonus > 0)
            {
                ledger.Reward(new CoinEventId(tick, CoinEventKind.ChainBonus, coinId), states, picker, bonus);
            }
        }

        /// <summary>
        /// 位置 coin に触れている人のうち、いちばん近い人（同じなら番号の小さい人。いなければ -1）。キャラクターの箱を radius だけ広げた中に
        /// 入っていれば触れている。復帰を待っている人と、メーデーで吊られている人は数えない。
        /// </summary>
        internal static int ClosestToucher(Vector2 coin, List<CharacterState> states, IReadOnlyList<CharacterConfig> configs, float radius)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < states.Count; i++)
            {
                CharacterState state = states[i];
                // メーデーで吊られている人（JUGGERNAUT の R）は、その場にいないので拾わない。
                if (state.Combat.IsWaitingToRespawn || state.Combat.IsAway)
                {
                    continue;
                }
                Vector3 half = configs[i].Movement.HalfExtents;
                float dx = coin.X - state.Position.X;
                float dy = coin.Y - state.Position.Y;
                // ゴールドマグネット（アイテム）で拾える範囲が広がる。
                float reach = radius * configs[i].Combat.ItemCoinPickupScale;
                if (MathF.Abs(dx) > half.X + reach || MathF.Abs(dy) > half.Y + reach)
                {
                    continue;
                }
                float distance = dx * dx + dy * dy;
                if (distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private static void Expire(CoinLedger ledger, int tick)
        {
            IReadOnlyList<FieldCoin> coins = ledger.Field.Coins;
            for (int c = 0; c < coins.Count; c++)
            {
                FieldCoin coin = coins[c];
                if (coin.ExpireTick <= tick && ledger.Expire(new CoinEventId(tick, CoinEventKind.Expire, coin.Id), coin.Id))
                {
                    c--;
                }
            }
        }
    }
}
