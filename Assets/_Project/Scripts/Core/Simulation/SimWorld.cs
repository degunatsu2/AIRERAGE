using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Economy;
using Airerage.Core.Combat;
using Airerage.Core.Input;
using Airerage.Core.Items;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Physics;
using Airerage.Core.Skills;
using Airerage.Core.Wire;

namespace Airerage.Core.Simulation
{
    /// <summary>
    /// シミュレーション全体。固定ティックで全キャラクターを進める。
    /// Unity 側の SimulationRunner や、ネットワークの予測・再計算から同じように呼ぶ。
    /// </summary>
    public sealed class SimWorld
    {
        private readonly CharacterSimulator _simulator;
        private readonly HitResolver _hits = new HitResolver();
        private readonly List<CharacterState> _states = new List<CharacterState>();
        private readonly List<CharacterConfig> _configs = new List<CharacterConfig>();

        // 試合のルールで変えた調整値の写し（もとの調整値ごとに 1 つ。Ruled）。
        private readonly Dictionary<CharacterConfig, CharacterConfig> _ruledConfigs = new Dictionary<CharacterConfig, CharacterConfig>();
        private readonly List<CharacterState> _spawns = new List<CharacterState>();
        private readonly CoinField _coins = new CoinField();
        private readonly List<KnockoutRecord> _knockouts = new List<KnockoutRecord>();
        private readonly WorldObjects _objects = new WorldObjects();
        private readonly List<HitRecord> _projectileHits = new List<HitRecord>();
        private readonly WorldCollision _collision;
        private readonly List<StagePlatform> _platforms = new List<StagePlatform>();
        private readonly List<StageTrap> _traps = new List<StageTrap>();
        private readonly StageState _stage = new StageState();
        // 効かせるギミック（ステージのギミック ＋ THIEF が置いたギミック。毎ティックの初めに作り直す。ThiefRules.RefreshZones）。
        private readonly List<StageZone> _zoneList = new List<StageZone>();
        // 今の調整値（THIEF がコピーした Q を持っていれば、その技にしたもの。ThiefRules.ConfigFor）。状態から決まる。
        private readonly List<CharacterConfig> _tickConfigs = new List<CharacterConfig>();
        // 分身の状態（THIEF の E。キャラクターごと。持ち主の CombatState.CloneTicksLeft が 0 より大きい間だけ動く）。
        private readonly List<CharacterState> _clones = new List<CharacterState>();
        // 分身の動き（EASY の CPU の、移動とワイヤーだけ）で覚えていること（分身と一緒に保存して巻き戻す）と、その考え方。
        private readonly List<Ai.CpuMotionMemory> _cloneMinds = new List<Ai.CpuMotionMemory>();
        private readonly Ai.CpuMotion _cloneMotion = new Ai.CpuMotion(Ai.CpuTuning.For(ThiefRules.CloneCpuLevel));
        // このティックに押したボタン（THIEF のもう一度の E・R）。
        private readonly List<InputButtons> _pressed = new List<InputButtons>();
        private readonly ThiefContext _thief;
        // パッシブアイテムで値を変えた調整値（もとの調整値と持っているパッシブの組ごとに 1 つ。ItemRules.ConfigFor）。
        private readonly Dictionary<(CharacterConfig, int), CharacterConfig> _itemConfigs = new Dictionary<(CharacterConfig, int), CharacterConfig>();
        private MatchState _match = MatchState.None;
        // 試合の成績（U-3。キャラクターごと。状態の一部で、巻き戻しで一緒に戻る。チェックサムには入れない。MatchStatsRules）。
        private readonly List<PlayerStats> _stats = new List<PlayerStats>();
        // このティックを進める前の状態の写し（ワイヤーをつないだ回数と技を出した回数を数える。状態ではない。MatchStatsRules）。
        private readonly List<CharacterState> _before = new List<CharacterState>();

        /// <param name="bounds">ステージの範囲。外に出たキャラクターは撃破になる（T3-3）。null なら撃破はない。</param>
        /// <param name="zones">ステージのギミック（ジャンプ台など）。渡した順によらず、決まった順（StageZone.CompareTo）に並べて効かせる。</param>
        /// <param name="rules">試合のルール（カウントダウン、制限時間、復帰、コインの出現。docs/12）。null なら MatchRules.FreePlay()。不正なら InvalidTuningException。</param>
        /// <param name="coinSpawns">コインの出現地点（docs/12 T4-4）。渡した順によらず、決まった順（CoinSpawnPoint.CompareTo）に並べて番号をつける。</param>
        /// <param name="bankSpots">拠点の候補の地点（docs/12 T4-7）。渡した順によらず、決まった順（BankSpot.CompareTo）に並べて番号をつける。</param>
        /// <param name="platforms">動く足場と扉（ユーザーの要望、2026-10-26）。渡した順によらず、決まった順（StagePlatform.CompareTo）に並べて番号をつける。</param>
        /// <param name="traps">ステージの仕掛け（赤外線とミサイル、ピッチャーマシン。ユーザーの要望、2026-10-26）。決まった順（StageTrap.CompareTo）に
        /// 並べて番号をつけ、ボールの道のりを collision（動かない地形）から求める。</param>
        public SimWorld(ICollisionQuery collision, StageBounds? bounds = null, IReadOnlyList<StageZone> zones = null, MatchRules rules = null,
            IReadOnlyList<CoinSpawnPoint> coinSpawns = null, IReadOnlyList<BankSpot> bankSpots = null,
            IReadOnlyList<StagePlatform> platforms = null, IReadOnlyList<StageTrap> traps = null)
        {
            rules = rules ?? MatchRules.FreePlay();
            // ステージの危険を切った試合（M-2）は、危険と攻撃してくる仕掛けを入れない（全員が同じルールで同じように除く）。
            if (!rules.StageHazards)
            {
                zones = StageHazardRules.Keep(zones, false);
                traps = traps != null ? StageHazardRules.Keep(traps, false) : null;
            }
            if (platforms != null)
            {
                _platforms.AddRange(platforms);
                _platforms.Sort((a, b) => a.CompareTo(b));
            }
            if (traps != null)
            {
                _traps.AddRange(traps);
                _traps.Sort((a, b) => a.CompareTo(b));
                foreach (StageTrap trap in _traps)
                {
                    trap.Prepare(collision);
                }
            }
            _stage.Reset(_platforms.Count, _traps.Count);
            var banks = new List<BankSpot>();
            if (bankSpots != null)
            {
                banks.AddRange(bankSpots);
                banks.Sort((a, b) => a.CompareTo(b));
            }
            BankSpots = banks;
            var spawnPoints = new List<CoinSpawnPoint>();
            if (coinSpawns != null)
            {
                spawnPoints.AddRange(coinSpawns);
                spawnPoints.Sort((a, b) => a.CompareTo(b));
            }
            CoinSpawns = spawnPoints;
            Rules = rules;
            Rules.Validate().ThrowIfInvalid();
            var sorted = new List<StageZone>();
            if (zones != null)
            {
                sorted.AddRange(zones);
                sorted.Sort((a, b) => a.CompareTo(b));
            }
            Zones = sorted;
            _zoneList.AddRange(sorted);
            Coins = new CoinLedger(_coins);
            _collision = new WorldCollision(collision);
            _simulator = new CharacterSimulator(_collision, _zoneList);
            _simulator.SetCoilUsers(_states, _clones);
            Bounds = bounds;
            _thief = new ThiefContext(sorted, _traps, Rules, BankSpots, _clones, _cloneMinds);
            ItemTuning.Validate().ThrowIfInvalid();
            _hits.Items = ItemTuning;
            // 攻撃は木人（からくり屋敷）にも当たる。
            _hits.Traps = _traps;
            _hits.Stage = _stage;
        }

        /// <summary>アイテムの値（全員で同じ。docs/20_item_plan.md）。</summary>
        public ItemTuning ItemTuning { get; } = new ItemTuning();

        /// <summary>
        /// キャラクター index に、持って始めるアイテムを入れる（プリアイテム。試合を始める前に呼ぶ）。items の前から、使えるアイテムを
        /// Rules.StartItemCount 個まで Z・X・C の枠の順に入れる（プリアイテムのモードでなければ何もしない）。
        /// </summary>
        public void SetItems(int index, IReadOnlyList<ItemId> items)
        {
            if (Rules.ItemMode != ItemMode.PreItem)
            {
                return;
            }
            CharacterState state = _states[index];
            // ランダムセレクトなら、試合の種と番号から選ぶ（全員が同じアイテムになる）。
            state.Items = ItemRules.StartingBag(ItemRules.ResolveStartItems(items, Rules.StartItemCount, Rules.Seed, index), Rules.StartItemCount);
            _states[index] = state;
            RefreshConfig(index);
        }

        /// <summary>ワールドに置かれた物と投射物（docs/13 T5-6）。状態の一部（巻き戻しとチェックサムに乗る）。表示用に読むだけにする。</summary>
        public WorldObjects Objects => _objects;

        /// <summary>地形に、置かれた物のアンカーポイントを加えた当たりの調べ方（照準の表示の予測に使う）。</summary>
        public ICollisionQuery Collision => _collision;

        /// <summary>動く足場と扉（番号の順。CastHit.Body・WireState.AnchorBody は番号 + 1）。</summary>
        public IReadOnlyList<StagePlatform> Platforms => _platforms;

        /// <summary>ステージの仕掛け（番号の順）。</summary>
        public IReadOnlyList<StageTrap> Traps => _traps;

        /// <summary>扉の開き具合と仕掛けの時刻（状態の一部。巻き戻しとチェックサムに乗る）。表示用に読むだけにする。</summary>
        public StageState Stage => _stage;

        /// <summary>ステージの範囲（null なら撃破はない）。</summary>
        public StageBounds? Bounds { get; }

        /// <summary>ステージのギミック（効かせる順）。</summary>
        public IReadOnlyList<StageZone> Zones { get; }

        /// <summary>
        /// 今効かせているギミック（ステージのギミック Zones の後に、THIEF が置いたギミックの写しが続く。次の Step の初めに作り直す）。
        /// 表示用に読むだけにする。
        /// </summary>
        public IReadOnlyList<StageZone> ActiveZones => _zoneList;

        /// <summary>試合のルール。</summary>
        public MatchRules Rules { get; }

        /// <summary>コイン台帳（コインの増減はすべてここを通す。docs/12 T4-3）。状態は CoinField と各キャラクターの Coins。</summary>
        public CoinLedger Coins { get; }

        /// <summary>コインの出現地点（番号の順）。</summary>
        public IReadOnlyList<CoinSpawnPoint> CoinSpawns { get; }

        /// <summary>拠点の候補の地点（番号の順。先頭が試合の始まりの拠点）。今の拠点は BankRules.SpotAt(Rules, BankSpots.Count, Tick)。</summary>
        public IReadOnlyList<BankSpot> BankSpots { get; }

        /// <summary>次に進めるティックの、試合の段階（ティック数、ルール、MatchState から決まる。MatchFlow.PhaseAt）。</summary>
        public MatchPhase Phase => MatchFlow.PhaseAt(Rules, _match, Tick);

        /// <summary>アディショナルタイムと勝者（docs/12 T4-8）。状態の一部（巻き戻しとチェックサムに乗る）。</summary>
        public MatchState Match => _match;

        /// <summary>
        /// 試合の成績（U-3。番号の順。試合の間に数えた値。状態の一部で、巻き戻しで一緒に戻る）。撃破した数・された数は CombatState にある。
        /// 試合の結果には使わない（表示と称号 MatchAwards だけ）。
        /// </summary>
        public IReadOnlyList<PlayerStats> Stats => _stats;

        /// <summary>キャラクター index の試合の成績（U-3）。</summary>
        public PlayerStats GetStats(int index)
        {
            return _stats[index];
        }

        /// <summary>直前の Step で当たった命中（表示とデバッグ用。状態ではないので、巻き戻しでは戻らない）。</summary>
        public IReadOnlyList<HitRecord> LastHits => _hits.LastHits;

        /// <summary>直前の Step の撃破（表示とデバッグ用。状態ではない）。</summary>
        public IReadOnlyList<KnockoutRecord> LastKnockouts => _knockouts;

        /// <summary>これまでに進めたティック数。</summary>
        public int Tick { get; private set; }

        public int CharacterCount => _states.Count;

        /// <summary>キャラクターを追加し、その番号を返す。調整値が不正なら InvalidTuningException。</summary>
        public int AddCharacter(CharacterConfig config, Vector3 spawnPosition, int facing = 1)
        {
            ValidateConfig(config);
            config = Ruled(config);
            _configs.Add(config);
            _tickConfigs.Add(config);
            CharacterState spawn = CharacterState.Spawn(spawnPosition, facing);
            _spawns.Add(spawn);
            _states.Add(spawn);
            _clones.Add(default);
            _cloneMinds.Add(Ai.CpuMotionMemory.Initial);
            _pressed.Add(InputButtons.None);
            _stats.Add(default);
            _before.Add(default);
            return _states.Count - 1;
        }

        /// <summary>
        /// キャラクター index のチームを決める（チーム対戦。1〜TeamRules.MaxTeams、0 ならチームなし。試合を始める前に全員分を呼ぶ）。
        /// 撃破されて戻っても、抜けても変わらない（出現したときの状態にも書く）。
        /// </summary>
        public void SetTeam(int index, byte team)
        {
            if (team > TeamRules.MaxTeams)
            {
                throw new ArgumentOutOfRangeException(nameof(team), team, $"チームの番号は 0〜{TeamRules.MaxTeams}");
            }
            CharacterState state = _states[index];
            state.Combat.Team = team;
            _states[index] = state;
            CharacterState spawn = _spawns[index];
            spawn.Combat.Team = team;
            _spawns[index] = spawn;
        }

        public CharacterState GetState(int index)
        {
            return _states[index];
        }

        /// <summary>キャラクター index の分身の状態（THIEF の E。持ち主の CombatState.CloneTicksLeft が 0 より大きい間だけ意味がある）。</summary>
        public CharacterState GetClone(int index)
        {
            return _clones[index];
        }

        /// <summary>キャラクター index の分身が出ているか。</summary>
        public bool HasClone(int index)
        {
            return _states[index].Combat.CloneTicksLeft > 0;
        }

        /// <summary>状態を直接書き換える（位置のリセット、テスト、入力の再生で使う）。</summary>
        public void SetState(int index, CharacterState state)
        {
            _states[index] = state;
            RefreshConfig(index);
        }

        /// <summary>全状態（ティック数、全キャラクターの状態、ワールド全体のコイン）を snapshot に書き写す（ロールバックの保存）。</summary>
        public void SaveTo(WorldSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }
            snapshot.Capture(Tick, _states, _coins, _match, _objects, _stage, _clones, _cloneMinds, _stats);
        }

        /// <summary>snapshot の全状態に戻す（ロールバックの巻き戻し）。キャラクターの数が違えば ArgumentException。</summary>
        public void LoadFrom(WorldSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }
            if (snapshot.CharacterCount != _states.Count)
            {
                throw new ArgumentException(
                    $"スナップショットのキャラクターの数（{snapshot.CharacterCount}）がワールド（{_states.Count}）と違います", nameof(snapshot));
            }
            for (int i = 0; i < _states.Count; i++)
            {
                _states[i] = snapshot.GetState(i);
                _clones[i] = snapshot.GetClone(i);
                _cloneMinds[i] = snapshot.GetCloneMind(i);
                _stats[i] = snapshot.GetStats(i);
            }
            _coins.CopyFrom(snapshot.Coins);
            _objects.CopyFrom(snapshot.Objects);
            if (snapshot.Stage.Count == _stage.Count && snapshot.Stage.TrapCount == _stage.TrapCount)
            {
                _stage.CopyFrom(snapshot.Stage);
            }
            _match = snapshot.Match;
            Tick = snapshot.Tick;
            RefreshConfigs();
            ThiefRules.RefreshZones(_zoneList, Zones, _objects, _states);
        }

        /// <summary>今の全状態のチェックサム（WorldSnapshot.Checksum と同じ値）。</summary>
        public ulong Checksum()
        {
            return StateCodec.WorldChecksum(Tick, _states, _coins, _match, _objects, _stage, _clones, _cloneMinds);
        }

        /// <summary>
        /// キャラクター index の今の調整値（THIEF がコピーした Q・奪ったギミックを持っていれば、Q をその技にしたもの。ThiefRules.ConfigFor）。
        /// 表示と CPU はこちらを使う。
        /// </summary>
        public CharacterConfig GetConfig(int index)
        {
            return _tickConfigs[index];
        }

        /// <summary>キャラクター index のもとの調整値（SetConfig・AddCharacter で渡したもの）。</summary>
        public CharacterConfig GetBaseConfig(int index)
        {
            return _configs[index];
        }

        public void SetConfig(int index, CharacterConfig config)
        {
            ValidateConfig(config);
            config = Ruled(config);
            _configs[index] = config;
            RefreshConfig(index);
        }

        // 試合のルールで変える調整値（撃破技の溜めを切った試合〈MatchRules.KoCharge が false〉は、溜めの長さを 0 にした写し。S-8）。
        // 同じ調整値には同じ写しを使う（THIEF がコピーする Q の元も、この写し）。
        private CharacterConfig Ruled(CharacterConfig config)
        {
            if (Rules.KoCharge || config.Combat.KoChargeMaxTicks == 0)
            {
                return config;
            }
            if (!_ruledConfigs.TryGetValue(config, out CharacterConfig ruled))
            {
                CombatTuning combat = config.Combat.Clone();
                combat.KoChargeMaxTicks = 0;
                ruled = new CharacterConfig { Movement = config.Movement, Wire = config.Wire, Combat = combat, Skills = config.Skills };
                _ruledConfigs[config] = ruled;
            }
            return ruled;
        }

        private void RefreshConfigs()
        {
            for (int i = 0; i < _states.Count; i++)
            {
                RefreshConfig(i);
            }
        }

        private void RefreshConfig(int index)
        {
            CharacterConfig config = ThiefRules.ConfigFor(_states[index], _configs[index], _configs);
            ItemBag bag = _states[index].Items;
            int key = ItemRules.PassiveKey(bag);
            if (key != 0)
            {
                // 持っているパッシブアイテムで値を変える（もとの調整値のままなら、同じ写しを使い回す）。
                if (ReferenceEquals(config, _configs[index]))
                {
                    if (!_itemConfigs.TryGetValue((config, key), out CharacterConfig cached))
                    {
                        cached = ItemRules.ConfigFor(bag, config, ItemTuning);
                        _itemConfigs[(config, key)] = cached;
                    }
                    config = cached;
                }
                else
                {
                    config = ItemRules.ConfigFor(bag, config, ItemTuning);
                }
            }
            _tickConfigs[index] = config;
        }

        /// <summary>
        /// 1ティック進める。inputs はキャラクターの番号順で、数が一致しなければ ArgumentException。
        /// 全員を進めた後に、攻撃の命中を決めて当て（HitResolver）、ステージの外に出たキャラクターを撃破にする（KnockoutResolver）。
        /// 被弾と撃破でコインを落とし（CoinDropRules。docs/12 T4-6）、終わったコンボと撃破の報酬を払う（CombatRewardRules。T4-5）。
        /// 最後に、フィールドのコインの出現・拾得・消滅を決め（FieldCoinRules。docs/12 T4-4）、拠点に触れている人の所持コインを
        /// 確定する（BankRules。T4-7）。
        /// 技の効果と置かれた物（docs/13 T5-6）: 全員を進めた後に効果を起こし、物を進め（投射物の命中は HitResolver で一緒に当てる）、
        /// 命中の後に寿命が来た・壊れた物を取り除く（SkillRules）。効率のボーナスはティックの終わりに加える（CoinBonusRules）。
        /// 試合の段階（Phase）がカウントダウンの間は入力を無視し、終わった後は全員を止める（ティック数だけ進める）。
        /// 時間切れの瞬間に、アディショナルタイムに入るか終わるかを決め、アディショナルタイム中は勝者と終わりを決める（MatchFlow。T4-8）。
        /// </summary>
        public void Step(IReadOnlyList<PlayerInput> inputs)
        {
            if (inputs == null)
            {
                throw new ArgumentNullException(nameof(inputs));
            }
            if (inputs.Count != _states.Count)
            {
                throw new ArgumentException(
                    $"入力の数（{inputs.Count}）がキャラクターの数（{_states.Count}）と一致しません", nameof(inputs));
            }

            MatchPhase phase = Phase;
            Coins.BeginTick(Tick + 1);
            _knockouts.Clear();
            if (phase == MatchPhase.Finished)
            {
                _hits.Clear();
                Tick++;
                return;
            }
            for (int i = 0; i < _states.Count; i++)
            {
                _before[i] = _states[i];
            }
            // THIEF が置いたギミックも、ステージのギミックと一緒に効かせる（このティックの初めの物から決める）。
            ThiefRules.RefreshZones(_zoneList, Zones, _objects, _states);
            // コイルガンの側のクールタイム（撃ち出した直後の使用中）を、全員と分身で同じように進める（StageZones.IsCoilBusy）。
            StageZones.CountDownCoil(_states);
            StageZones.CountDownCoil(_clones);
            // 置かれた物のアンカーポイントは、このティックの初めの物から決める（巻き戻しても全員で同じ）。
            _collision.Refresh(_objects);
            // 動く足場と扉: このティックの位置の当たりを作り、動いた分だけ乗っている人とつないだワイヤーを運ぶ。
            _collision.SetPlatforms(_platforms, _stage, Tick);
            // ドーナツ（キッチンのドーナツフライヤー）の真ん中もアンカーにし、つないだワイヤーを運ぶ（2026-11-24）。
            StageTraps.AddAnchors(_collision, _traps, _stage, Tick, Rules.Seed);
            // THIEF が写して置いたプラズマ球の真ん中のアンカー（つなぐと電気を帯びたワイヤー。2026-11-25 の要望）。
            ThiefRules.AddPlacedAnchors(_collision, Zones, _objects);
            StagePlatforms.Carry(_platforms, _stage, _states, _tickConfigs, Tick);
            StageTraps.CarryWires(_traps, _stage, _states, _tickConfigs, Tick, Rules.Seed, Bounds);
            for (int i = 0; i < _states.Count; i++)
            {
                CharacterState state = _states[i];
                bool leaving = inputs[i].IsHeld(InputButtons.Leave);
                if (leaving && !state.Combat.HasLeft)
                {
                    // 試合から抜けた（ネットワーク対戦。全員が同じティックからこの入力を使う。docs/15 T6-10）。
                    state = KnockoutResolver.Departed(state, _spawns[i]);
                }
                else if (!leaving && state.Combat.HasLeft)
                {
                    // 切断から戻った（抜けた入力の後に、その人の入力が続いた。全員が同じティックから。docs/23 T10-23 A-12）。
                    state = KnockoutResolver.Rejoined(state, Rules);
                }
                PlayerInput input = phase == MatchPhase.Countdown ? default : inputs[i];
                if (state.Combat.IsAway)
                {
                    // メーデーで吊られている間（JUGGERNAUT の R）は、動かずに運ばれる先を選ぶ（JuggernautRules）。
                    _pressed[i] = InputButtons.None;
                    JuggernautRules.StepMayday(ref state, input, _tickConfigs[i], _collision, Bounds);
                    _states[i] = state;
                    continue;
                }
                // このティックに押したボタン（止まっている間は、押したことにしない）。
                _pressed[i] = state.Combat.HitstopTicksLeft > 0 ? InputButtons.None : input.Buttons & ~state.PreviousButtons;
                // アイテムのキー（拾う・捨てる・使う）と、使っているアイテムの間の動き（docs/20_item_plan.md）。
                input = ItemRules.BeforeMove(ref state, input, i, _tickConfigs[i], ItemTuning, _objects, _collision, Tick + 1,
                    phase != MatchPhase.Countdown);
                Vector3 held = state.Position;
                Vector3 flight = state.Velocity;
                // 行動の速さの強化の間は、速さを上げた調整値で動かす（SpeedBoosts）。
                _simulator.Step(ref state, input, SpeedBoosts.EffectiveConfig(state, _tickConfigs[i]), Tick, Rules.Seed);
                ItemRules.AfterMove(ref state, held, flight, ItemTuning);
                _states[i] = state;
            }
            // THIEF の分身（移動とワイヤーだけ）。
            ThiefRules.StepClones(this, _clones, _cloneMinds, _cloneMotion, _states, _simulator, _configs, Bounds, Tick, Rules.Seed);
            Tick++;
            // ステージの仕掛け（赤外線とミサイル、ピッチャーマシンのボール）と、荷役の網の跳ね返し。
            StageTraps.Step(_traps, _stage, _states, _tickConfigs, Tick, Rules.Seed);
            StagePlatforms.Bounce(_platforms, _stage, _states, _tickConfigs, Tick);
            // ステージの危険に当たった人が、威力に応じてコインを落とす。
            CoinDropRules.DropOnHazards(Coins, _states, Rules, Tick);
            SkillRules.FireEffects(_objects, Coins, _states, _tickConfigs, Tick, _thief, _collision);
            _projectileHits.Clear();
            SkillRules.StepObjects(_objects, _collision, _states, _tickConfigs, Bounds, Tick, _projectileHits);
            ThiefRules.StepObjects(_objects, _collision, _states, _tickConfigs, Bounds, Tick, _projectileHits, _thief, _stage);
            JuggernautRules.StepObjects(_objects, _collision, _states, _tickConfigs, Bounds, Tick, _projectileHits, _platforms, _stage, _pressed);
            // アイテム（使っているアイテムの攻撃と風、落ちているアイテム・エネルギーショット・砂岩ボール、アイテムドロップ）。
            ItemRules.StepWorld(_states, _tickConfigs, ItemTuning, _objects, _collision, Bounds, Rules, CoinSpawns, Tick,
                phase == MatchPhase.Playing || phase == MatchPhase.Overtime, _projectileHits, Coins);
            // 電気を帯びたワイヤー（研究所のプラズマ球にワイヤーをつないでいる間、ロープに触れた相手に電気の攻撃）。
            // THIEF が置いたプラズマ球も含めて調べる（効かせているギミックの一覧）。
            StageZones.StepChargedWires(_zoneList, _states, _tickConfigs, _projectileHits);
            // 木人（からくり屋敷の訓練場）: 揺れ、触れた人を弾き、折れて飛ぶ体は触れた人に折った攻撃を当てる。
            StageTraps.StepDummies(_traps, _stage, _states, _tickConfigs, _collision, Bounds, Tick, _projectileHits);
            _hits.Resolve(_states, _tickConfigs, Tick, _objects, Rules.Seed, _projectileHits);
            ThiefRules.PopClones(_clones, _states, _tickConfigs, _objects, Tick);
            SkillRules.EndObjects(_objects, Coins, _states, _tickConfigs, Rules, Tick, BankSpots,
                phase == MatchPhase.Playing || phase == MatchPhase.Overtime);
            CoinDropRules.DropOnHits(Coins, _states, _hits.LastHits, Rules, Tick);
            if (Bounds.HasValue)
            {
                KnockoutResolver.Resolve(_states, _spawns, Bounds.Value, Rules, _knockouts, _tickConfigs);
                CoinDropRules.DropOnKnockouts(Coins, _states, _knockouts, Bounds.Value, CoinSpawns, Rules, Tick, _tickConfigs);
            }
            CombatRewardRules.Step(Coins, _states, _hits.LastEndedCombos, _knockouts, Rules, Tick, _tickConfigs);
            bool active = phase == MatchPhase.Playing || phase == MatchPhase.Overtime;
            FieldCoinRules.Step(Coins, _states, _tickConfigs, CoinSpawns, Rules, Tick, active);
            // ホットエリア（30 秒ごとのフルーツとコイン）。
            HotAreaRules.Step(Coins, ref _match, _states, _tickConfigs, CoinSpawns, Rules, _collision, Bounds, Tick, active);
            // 鬼火の輪（恐怖の館。くぐった人にコイン）。
            StageTraps.StepWispRings(_traps, _stage, _states, _tickConfigs, Coins, Tick, Rules.Seed, active);
            if (phase == MatchPhase.Overtime)
            {
                MatchFlow.StepOvertime(ref _match, _states, _tickConfigs, BankSpots, Rules, Tick);
            }
            // ミッションサバイバルでは、拠点はコインを確定しない（拠点に触れるミッションの目印。M-10）。
            BankRules.Step(Coins, _states, _tickConfigs, BankSpots, Rules, Tick, active && !Rules.IsMissions);
            // 順位の低い人ほど、1 秒ごとにゲージを得る（逆転の要素）。
            CatchUpRules.Step(_states, _tickConfigs, Rules, Tick, active);
            ThiefRules.StepHeist(Coins, _states, _tickConfigs, _thief, Tick, active, _pressed);
            ThiefRules.AfterStep(_states, _tickConfigs, _configs, _pressed, _thief, Tick, active);
            CoinBonusRules.Mint(Coins, _states, Tick);
            // ミッションサバイバル（M-10）: コインの増減が全部済んだ後に、ミッションの達成・失敗・脱落・ポイントを決める。
            MissionRules.Step(ref _match, _states, _tickConfigs, _spawns, _hits.LastHits, Bounds, BankSpots, Rules, Tick,
                phase == MatchPhase.Playing);
            // タイムアタック（M-4）: ステージのコインを全部拾ったらクリア。
            TimeAttackRules.Step(ref _match, Coins.Field, CoinSpawns, Rules, Tick, phase == MatchPhase.Playing);
            StagePlatforms.UpdateDoors(_platforms, _stage, _states, _tickConfigs, Tick);
            // 試合の成績（U-3）: このティックの命中とコインの取引と、進めた後の状態から数える（結果には使わない）。
            MatchStatsRules.Step(_stats, _states, _before, _hits.LastHits, Coins.Events, Tick, active, _knockouts);
            if (phase == MatchPhase.Playing && Rules.HasTimeLimit && Tick == Rules.CountdownTicks + Rules.DurationTicks)
            {
                if (Rules.IsMissions)
                {
                    // ミッションサバイバルに時間の制限を付けた試合は、時間切れでそのまま終わる（アディショナルタイムはコインの試合だけ）。
                    if (!_match.HasEnded)
                    {
                        _match.EndTick = Tick;
                    }
                }
                else
                {
                    MatchFlow.DecideAtTimeUp(ref _match, _states, Tick);
                }
            }
            RefreshConfigs();
        }

        private static void ValidateConfig(CharacterConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }
            config.Validate();
        }
    }
}
