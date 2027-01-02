using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Input;
using Airerage.Core.Physics;
using Airerage.Core.Rollback;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;

namespace Airerage.Core.Tests.Support
{
    /// <summary>
    /// ロールバックのセッションを、遅延・揺らぎ・欠落のある疑似ネットワークでつなぐテスト補助（docs/10_online_plan.md T2-3、T2-4）。
    /// 全員が同じ速さでフレームを進める。各プレイヤーは毎フレーム、相手ごとに InputExchange.BuildMessage で作ったメッセージを
    /// バイト列にして送り、届いたバイト列を InputExchange.Receive に渡す（製品のコードと同じ送受信の規則）。
    /// 乱数の種を固定し、毎回同じ結果になる。
    /// </summary>
    public sealed class PseudoNetwork
    {
        public static readonly Vector3[] Spawns =
        {
            new Vector3(-15f, 0.91f, 0f), new Vector3(-5f, 0.91f, 0f), new Vector3(4f, 0.91f, 0f), new Vector3(15f, 0.91f, 0f),
        };

        private readonly Random _random;
        private readonly Action<SimWorld> _setup;
        private readonly int _latency;
        private readonly int _jitter;
        private readonly double _loss;
        private readonly List<Packet> _inFlight = new List<Packet>();
        private readonly int[] _waitFrames;
        private readonly int[] _stalledByPeer;
        private readonly int[] _freezeRun;
        private readonly Vector3[] _beforeReconcile;
        private long _spreadSum;
        private int _spreadSamples;

        // 試合から抜けた人（docs/15 T6-10）: 抜けたティック（抜けていなければ int.MaxValue）と、欠落しなかったメッセージで送った入力の
        // 最後のティック（ホストが中継した入力のうち、最も先のもの。抜けたティックを決めるのに使う）と、まだ届いていない抜けた知らせ。
        private readonly int[] _leftFrom;
        private readonly int[] _lastSentTick;
        private readonly List<LeaveNotice> _notices = new List<LeaveNotice>();

        // 切断から戻る（docs/23 T10-23 A-12）: 抜けた人の期限（ホストが延ばす。期限つきでなければ int.MaxValue）・期限の先の長さ・知らせの遅れ、
        // 戻るティック（決まっていなければ int.MaxValue）、戻った人が途中から始めたか、戻った後に使った入力、確定した入力の記録（プレイヤー 0
        // をホストとみなし、その確定した入力。観戦や戻る人へ送る分）と、戻った人へ送った位置。
        private readonly int[] _leaseThrough;
        private readonly int[] _leaseLead;
        private readonly int[] _noticeLatency;
        private readonly int[] _returnTick;
        private readonly bool[] _resumed;
        private readonly int[] _streamNext;
        private readonly Dictionary<int, PlayerInput>[] _returnInputs;
        private readonly List<PlayerInput[]> _confirmedLog = new List<PlayerInput[]>();

        public PseudoNetwork(int players, RollbackSettings settings, int latencyFrames, int jitterFrames, double lossRate, int seed)
            : this(MakeScripts(players, seed), settings, latencyFrames, jitterFrames, lossRate, seed)
        {
        }

        /// <param name="scripts">プレイヤーごとの入力列（目標のティック＋入力遅延より長いこと）。</param>
        /// <param name="setup">作ったワールドの最初の状態を変える（全員のワールドと Reference のワールドに同じように。なくてもよい）。</param>
        public PseudoNetwork(PlayerInput[][] scripts, RollbackSettings settings, int latencyFrames, int jitterFrames, double lossRate, int seed,
            Action<SimWorld> setup = null)
        {
            int players = scripts.Length;
            _setup = setup;
            _random = new Random(seed);
            _latency = latencyFrames;
            _jitter = jitterFrames;
            _loss = lossRate;
            Settings = settings;
            Scripts = scripts;
            Normalized = new PlayerInput[players][];
            Sessions = new RollbackSession[players];
            Exchanges = new InputExchange[players];
            _waitFrames = new int[players];
            _stalledByPeer = new int[players];
            _freezeRun = new int[players];
            _beforeReconcile = new Vector3[players];
            _leftFrom = new int[players];
            _lastSentTick = new int[players];
            _leaseThrough = new int[players];
            _leaseLead = new int[players];
            _noticeLatency = new int[players];
            _returnTick = new int[players];
            _resumed = new bool[players];
            _streamNext = new int[players];
            _returnInputs = new Dictionary<int, PlayerInput>[players];
            Worlds = new SimWorld[players];
            for (int p = 0; p < players; p++)
            {
                Worlds[p] = MakeWorld(players);
                Sessions[p] = new RollbackSession(Worlds[p], p, settings);
                Exchanges[p] = new InputExchange(Sessions[p], settings);
                Normalized[p] = Normalize(Scripts[p], settings);
                _leftFrom[p] = int.MaxValue;
                _lastSentTick[p] = settings.InputDelayTicks - 1;
                _leaseThrough[p] = int.MaxValue;
                _returnTick[p] = int.MaxValue;
                _returnInputs[p] = new Dictionary<int, PlayerInput>();
            }
            // プレイヤー 0 の確定した入力を、ホストが観戦の人と戻る人へ送る記録とみなす（プレイヤー 0 は抜けない）。
            Sessions[0].TickConfirmed += (tick, inputs) => _confirmedLog.Add((PlayerInput[])inputs.Clone());
        }

        /// <summary>プレイヤー 0（ホストとみなす）が確定した、ティックごとの全員の入力（ティック 0 から）。</summary>
        public IReadOnlyList<PlayerInput[]> ConfirmedLog => _confirmedLog;

        /// <summary>
        /// プレイヤー leaver が試合から抜ける（切れた。docs/15 T6-10）。ホストの手順をまねる: 抜けた人が送った入力（欠落しなかった
        /// メッセージの分。ホストはすべてを中継するので全部見ている）の次のティックを抜けたティックにし、そこまでの入力と合わせて、
        /// 残りの人へ noticeLatencyFrames 後に知らせる（届いた人から RemovePlayer）。抜けた人はもう進まず、送らず、受け取らない。
        /// </summary>
        public int RemovePlayer(int leaver, int noticeLatencyFrames)
        {
            return RemovePlayer(leaver, noticeLatencyFrames, -1);
        }

        /// <summary>
        /// プレイヤー leaver が抜ける（期限つき。docs/23 T10-23 A-12）。期限は、残りの人の入力のうち最も先のティック＋ leaseLeadTicks で、毎フレーム
        /// 延ばして noticeLatencyFrames 後に知らせる（ホストの手順）。leaseLeadTicks が負なら、ずっと抜けたまま（RemovePlayer(leaver, latency)）。
        /// </summary>
        public int RemovePlayer(int leaver, int noticeLatencyFrames, int leaseLeadTicks)
        {
            int fromTick = _lastSentTick[leaver] + 1;
            _leftFrom[leaver] = fromTick;
            _resumed[leaver] = false;
            _noticeLatency[leaver] = noticeLatencyFrames;
            _leaseLead[leaver] = leaseLeadTicks;
            _leaseThrough[leaver] = leaseLeadTicks < 0 ? AwaySpans.Forever : Math.Max(fromTick - 1, Frontier() + leaseLeadTicks);
            int start = Settings.InputDelayTicks;
            var inputs = new List<PlayerInput>();
            for (int t = start; t < fromTick; t++)
            {
                inputs.Add(Normalized[leaver][t]);
            }
            for (int p = 0; p < Sessions.Length; p++)
            {
                if (!HasLeft(p))
                {
                    _notices.Add(LeaveNotice.Leave(p, Frame + noticeLatencyFrames, leaver, fromTick, start, inputs, _leaseThrough[leaver]));
                }
            }
            return fromTick;
        }

        /// <summary>
        /// 期限つきで抜けたプレイヤー player が戻る（docs/23 T10-23 A-12。ホストの手順）: 期限をもう延ばさず、その次のティックを戻るティックに
        /// して、残りの人へ知らせる（届いた人から InputExchange.RestorePlayer）。戻る人は、確定した入力（ConfirmedLog）が戻るティック − 入力遅延
        /// の手前までそろったら、そのティックまでワールドを進め、RollbackSession.Resume で途中から始める。戻るティックを返す。
        /// </summary>
        public int Rejoin(int player)
        {
            if (!HasLeft(player) || _leaseThrough[player] >= AwaySpans.Forever)
            {
                throw new InvalidOperationException($"プレイヤー {player} は期限つきで抜けていない");
            }
            int returnTick = _leaseThrough[player] + 1;
            _returnTick[player] = returnTick;
            for (int p = 0; p < Sessions.Length; p++)
            {
                if (!HasLeft(p))
                {
                    _notices.Add(LeaveNotice.Return(p, Frame + _noticeLatency[player], player, returnTick));
                }
            }
            return returnTick;
        }

        /// <summary>プレイヤー player が抜けたティック（抜けていなければ int.MaxValue）と、戻ったティック（戻っていなければ int.MaxValue）。</summary>
        public int LeftFrom(int player)
        {
            return _leftFrom[player];
        }

        public int ReturnTick(int player)
        {
            return _returnTick[player];
        }

        /// <summary>プレイヤー p が今、試合から抜けているか（戻って途中から始めたら false）。</summary>
        public bool HasLeft(int p)
        {
            return _leftFrom[p] != int.MaxValue && !_resumed[p];
        }

        // 残りの人の入力のうち、最も先のティック（ホストが期限を決めるのに使う）。
        private int Frontier()
        {
            int frontier = 0;
            for (int q = 0; q < Sessions.Length; q++)
            {
                if (!HasLeft(q))
                {
                    frontier = Math.Max(frontier, Sessions[q].LocalInputTick - 1);
                }
            }
            return frontier;
        }

        // ホスト: 抜けている人の期限を延ばして、残りの人へ知らせる（戻ることが決まった人は延ばさない）。
        private void ExtendLeases()
        {
            for (int player = 0; player < Sessions.Length; player++)
            {
                if (!HasLeft(player) || _leaseThrough[player] >= AwaySpans.Forever || _returnTick[player] != int.MaxValue)
                {
                    continue;
                }
                int through = Frontier() + _leaseLead[player];
                if (through <= _leaseThrough[player])
                {
                    continue;
                }
                _leaseThrough[player] = through;
                for (int p = 0; p < Sessions.Length; p++)
                {
                    if (!HasLeft(p))
                    {
                        _notices.Add(LeaveNotice.Extend(p, Frame + _noticeLatency[player], player, through));
                    }
                }
            }
        }

        // 戻る人: 確定した入力が戻るティック − 入力遅延 の手前までそろったら、そこまでワールドを進めて途中から始める。始めた後は、ホストが
        // 送る確定した入力をセッションに渡す（ほかの人がもう送らない、全員に確認された古い入力の分）。
        private void ResumeReturningPlayers()
        {
            for (int player = 0; player < Sessions.Length; player++)
            {
                if (_returnTick[player] == int.MaxValue)
                {
                    continue;
                }
                int start = _returnTick[player] - Settings.InputDelayTicks;
                if (!_resumed[player])
                {
                    if (_confirmedLog.Count < start)
                    {
                        continue;
                    }
                    SimWorld world = MakeWorld(Sessions.Length);
                    for (int t = 0; t < start; t++)
                    {
                        world.Step(_confirmedLog[t]);
                    }
                    Worlds[player] = world;
                    Sessions[player] = RollbackSession.Resume(world, player, Settings, _leftFrom[player], new RollbackSession.AwayPlayer[0]);
                    Exchanges[player] = new InputExchange(Sessions[player], Settings);
                    _resumed[player] = true;
                    _streamNext[player] = start;
                    _lastSentTick[player] = _returnTick[player] - 1;
                    ResumedWorldStates.Add(world.GetState(player));
                }
                for (; _streamNext[player] < _confirmedLog.Count; _streamNext[player]++)
                {
                    PlayerInput[] inputs = _confirmedLog[_streamNext[player]];
                    for (int q = 0; q < inputs.Length; q++)
                    {
                        if (q != player && !Sessions[player].HasLeft(q))
                        {
                            Sessions[player].AddRemoteInput(q, _streamNext[player], inputs[q]);
                        }
                    }
                }
            }
        }

        /// <summary>戻った人が途中から始めたときの、その人のキャラクターの状態（始めた順）。</summary>
        public List<CharacterState> ResumedWorldStates { get; } = new List<CharacterState>();

        public RollbackSettings Settings { get; }
        public PlayerInput[][] Scripts { get; }

        /// <summary>入力列を InputNormalizer で正規化したもの（実際にシミュレーションに使われる入力）。</summary>
        public PlayerInput[][] Normalized { get; }
        public RollbackSession[] Sessions { get; }
        public InputExchange[] Exchanges { get; }

        /// <summary>送ったメッセージの数と、その合計のバイト数（欠落したものを含む）。</summary>
        public int SentMessages { get; private set; }
        public long SentBytes { get; private set; }
        public SimWorld[] Worlds { get; }
        public int Frame { get; private set; }

        /// <summary>入力を待って進めなかったフレームの数（全員の合計）。</summary>
        public int StalledFrames { get; private set; }

        /// <summary>プレイヤー p が予測の上限で進めなかったフレームの数。</summary>
        public int StalledFramesOf(int p)
        {
            return _stalledByPeer[p];
        }

        /// <summary>時計が速いプレイヤー（-1 ならいない）。ExtraStepEvery フレームごとに、もう1ティック進もうとする。</summary>
        public int FastPeer { get; set; } = -1;

        public int ExtraStepEvery { get; set; }

        /// <summary>時刻の同期の勧め（InputExchange.RecommendWaitFrames）に従って待つか。</summary>
        public bool UseTimeSync { get; set; } = true;

        /// <summary>時刻の同期で待ったフレームの数（全員の合計）。</summary>
        public int TimeSyncWaitFrames { get; private set; }

        /// <summary>全員が進んでいる間の、最も進んだプレイヤーと最も遅れたプレイヤーのティックの差の平均。</summary>
        public double AverageTickSpread => _spreadSamples == 0 ? 0.0 : _spreadSum / (double)_spreadSamples;

        /// <summary>巻き戻しで、相手のキャラクターの今の位置が変わった回数（見ている人と見られているキャラクターの組ごと）。</summary>
        public int CorrectionCount { get; private set; }

        /// <summary>そのうち、VisibleCorrectionDistance 以上動いた（ワープに見える）回数。</summary>
        public int VisibleCorrectionCount { get; private set; }

        /// <summary>ワープに見えるとみなす位置の変化（m）。</summary>
        public float VisibleCorrectionDistance { get; set; } = 0.25f;

        /// <summary>巻き戻しで位置が変わった量の合計と最大（m）。</summary>
        public double CorrectionDistanceSum { get; private set; }
        public float LargestCorrection { get; private set; }

        /// <summary>
        /// 自分のティックが進まなかった（予測の上限で止まったか、時刻の同期で待った）フレームが続いた最長の長さ。
        /// 自分のキャラクターがその間止まって見える。
        /// </summary>
        public int LongestFreeze { get; private set; }

        /// <summary>同じティックについて、プレイヤーによって確定した状態のチェックサムが違った回数。</summary>
        public int ChecksumMismatches { get; private set; }

        /// <summary>確定した状態のチェックサムを比べたティックの数。</summary>
        public int ComparedTicks => _confirmed.Count;

        private readonly Dictionary<int, ulong> _confirmed = new Dictionary<int, ulong>();

        /// <summary>プレイヤー p がティック t に使う本当の入力（正規化した入力。入力遅延の分の最初のティックは空の入力）。</summary>
        public PlayerInput TrueInput(int p, int t)
        {
            if (t >= _leftFrom[p] && t < _returnTick[p])
            {
                return PlayerInput.Departed;
            }
            if (t >= _returnTick[p])
            {
                // 戻った後は、戻った人の InputExchange が正規化した入力（正規化が初めからやり直しになる）。
                return _returnInputs[p].TryGetValue(t, out PlayerInput input) ? input : default;
            }
            return t < Settings.InputDelayTicks ? default : Normalized[p][t];
        }

        /// <summary>入力列を、プレイヤーが入力した順（入力遅延の後のティックから）に正規化する。</summary>
        private static PlayerInput[] Normalize(PlayerInput[] script, RollbackSettings settings)
        {
            var normalized = new PlayerInput[script.Length];
            PlayerInput previous = default;
            for (int t = settings.InputDelayTicks; t < script.Length; t++)
            {
                normalized[t] = InputNormalizer.Normalize(script[t], previous, settings.MoveHysteresis);
                previous = normalized[t];
            }
            return normalized;
        }

        /// <summary>全員がティック targetTick まで進み、そこまでの入力がすべて確定するまでフレームを進める。</summary>
        public void RunUntil(int targetTick, int maxFrames)
        {
            for (int i = 0; i < maxFrames; i++)
            {
                if (AllDone(targetTick))
                {
                    for (int p = 0; p < Sessions.Length; p++)
                    {
                        if (!HasLeft(p))
                        {
                            Sessions[p].Reconcile();
                        }
                    }
                    CompareConfirmedChecksums();
                    return;
                }
                Step(targetTick);
            }
            throw new InvalidOperationException($"{maxFrames} フレーム以内に全員がティック {targetTick} で確定しませんでした");
        }

        /// <summary>本当の入力だけで計算したワールド（比べる基準）。</summary>
        public SimWorld Reference(int ticks)
        {
            SimWorld world = MakeWorld(Sessions.Length);
            var inputs = new PlayerInput[Sessions.Length];
            for (int t = 0; t < ticks; t++)
            {
                for (int p = 0; p < inputs.Length; p++)
                {
                    inputs[p] = TrueInput(p, t);
                }
                world.Step(inputs);
            }
            return world;
        }

        private void Step(int targetTick)
        {
            ExtendLeases();
            ResumeReturningPlayers();
            Deliver();
            for (int p = 0; p < Sessions.Length; p++)
            {
                if (HasLeft(p))
                {
                    continue;
                }
                RollbackSession session = Sessions[p];
                ReconcileAndMeasure(p);
                int tickBefore = session.CurrentTick;
                if (session.CurrentTick >= targetTick)
                {
                    session.Reconcile();
                    continue;
                }
                if (_waitFrames[p] > 0)
                {
                    _waitFrames[p]--;
                    TimeSyncWaitFrames++;
                    MeasureFreeze(p, false);
                    continue;
                }
                int steps = p == FastPeer && ExtraStepEvery > 0 && Frame % ExtraStepEvery == 0 ? 2 : 1;
                for (int i = 0; i < steps && session.CurrentTick < targetTick; i++)
                {
                    if (!session.CanAdvance)
                    {
                        StalledFrames++;
                        _stalledByPeer[p]++;
                        session.Reconcile();
                        break;
                    }
                    int inputTick = session.LocalInputTick;
                    PlayerInput used = Exchanges[p].AdvanceFrame(Scripts[p][inputTick]);
                    if (_resumed[p])
                    {
                        _returnInputs[p][inputTick] = used;
                    }
                }
                if (UseTimeSync)
                {
                    _waitFrames[p] += Exchanges[p].RecommendWaitFrames();
                }
                MeasureFreeze(p, session.CurrentTick > tickBefore);
            }
            Send();
            CompareConfirmedChecksums();
            MeasureSpread(targetTick);
            Frame++;
        }

        // 届いた入力で巻き戻し、相手のキャラクターの今の位置が変わった量を記録する（表示ではワープに見える）。
        private void ReconcileAndMeasure(int observer)
        {
            SimWorld world = Worlds[observer];
            int rollbacks = Sessions[observer].RollbackCount;
            for (int q = 0; q < world.CharacterCount; q++)
            {
                _beforeReconcile[q] = world.GetState(q).Position;
            }
            Sessions[observer].Reconcile();
            if (Sessions[observer].RollbackCount == rollbacks)
            {
                return;
            }
            for (int q = 0; q < world.CharacterCount; q++)
            {
                float distance = Vector3.Distance(world.GetState(q).Position, _beforeReconcile[q]);
                if (q == observer || distance == 0f)
                {
                    continue;
                }
                CorrectionCount++;
                CorrectionDistanceSum += distance;
                LargestCorrection = Math.Max(LargestCorrection, distance);
                if (distance >= VisibleCorrectionDistance)
                {
                    VisibleCorrectionCount++;
                }
            }
        }

        private void MeasureFreeze(int p, bool advanced)
        {
            _freezeRun[p] = advanced ? 0 : _freezeRun[p] + 1;
            LongestFreeze = Math.Max(LongestFreeze, _freezeRun[p]);
        }

        private void MeasureSpread(int targetTick)
        {
            int min = int.MaxValue;
            int max = int.MinValue;
            for (int p = 0; p < Sessions.Length; p++)
            {
                RollbackSession session = Sessions[p];
                if (HasLeft(p))
                {
                    continue;
                }
                if (session.CurrentTick >= targetTick)
                {
                    return;
                }
                min = Math.Min(min, session.CurrentTick);
                max = Math.Max(max, session.CurrentTick);
            }
            _spreadSum += max - min;
            _spreadSamples++;
        }

        private void Send()
        {
            for (int from = 0; from < Sessions.Length; from++)
            {
                for (int to = 0; to < Sessions.Length; to++)
                {
                    if (to == from || HasLeft(from) || Exchanges[from].HasLeft(to))
                    {
                        continue;
                    }
                    InputMessage message = Exchanges[from].BuildMessage(to);
                    byte[] bytes = message.ToBytes();
                    SentMessages++;
                    SentBytes += bytes.Length;
                    int deliverFrame = Frame + _latency + (_jitter > 0 ? _random.Next(_jitter + 1) : 0);
                    if (_random.NextDouble() >= _loss)
                    {
                        _inFlight.Add(new Packet(to, deliverFrame, bytes));
                        _lastSentTick[from] = Math.Max(_lastSentTick[from], message.StartTick + message.Inputs.Count - 1);
                    }
                }
            }
        }

        private void Deliver()
        {
            for (int i = 0; i < _inFlight.Count; i++)
            {
                Packet packet = _inFlight[i];
                if (packet.DeliverFrame > Frame)
                {
                    continue;
                }
                _inFlight.RemoveAt(i);
                i--;
                if (!HasLeft(packet.To))
                {
                    Exchanges[packet.To].Receive(InputMessage.FromBytes(packet.Bytes));
                }
            }
            for (int i = 0; i < _notices.Count; i++)
            {
                LeaveNotice notice = _notices[i];
                if (notice.DeliverFrame > Frame)
                {
                    continue;
                }
                _notices.RemoveAt(i);
                i--;
                switch (notice.Kind)
                {
                    case NoticeKind.Leave:
                        Exchanges[notice.To].RemovePlayer(notice.Leaver, notice.FromTick, notice.StartTick, notice.Inputs, notice.Through);
                        break;
                    case NoticeKind.Extend:
                        Exchanges[notice.To].ExtendDeparture(notice.Leaver, notice.Through);
                        break;
                    case NoticeKind.Return:
                        Exchanges[notice.To].RestorePlayer(notice.Leaver, notice.FromTick);
                        break;
                }
            }
        }

        private void CompareConfirmedChecksums()
        {
            for (int p = 0; p < Sessions.Length; p++)
            {
                RollbackSession session = Sessions[p];
                if (HasLeft(p))
                {
                    continue;
                }
                int last = Math.Min(session.ConfirmedTick + 1, session.CurrentTick);
                for (int tick = Math.Max(0, last - Settings.MaxPredictionTicks - 1); tick <= last; tick++)
                {
                    if (!session.TryGetConfirmedChecksum(tick, out ulong checksum))
                    {
                        continue;
                    }
                    if (_confirmed.TryGetValue(tick, out ulong other))
                    {
                        if (other != checksum)
                        {
                            ChecksumMismatches++;
                        }
                    }
                    else
                    {
                        _confirmed[tick] = checksum;
                    }
                }
            }
        }

        private bool AllDone(int targetTick)
        {
            for (int p = 0; p < Sessions.Length; p++)
            {
                RollbackSession session = Sessions[p];
                if (HasLeft(p))
                {
                    continue;
                }
                if (session.CurrentTick < targetTick || session.ConfirmedTick < targetTick - 1)
                {
                    return false;
                }
            }
            return true;
        }

        private SimWorld MakeWorld(int players)
        {
            var world = new SimWorld(TestArenas.Playground());
            for (int p = 0; p < players; p++)
            {
                var config = new CharacterConfig();
                config.Wire.ModelType = p % 2 == 0 ? WireModelType.Inertial : WireModelType.Responsive;
                world.AddCharacter(config, Spawns[p], p % 2 == 0 ? 1 : -1);
            }
            _setup?.Invoke(world);
            return world;
        }

        private static PlayerInput[][] MakeScripts(int players, int seed)
        {
            var scripts = new PlayerInput[players][];
            for (int p = 0; p < players; p++)
            {
                scripts[p] = MakeScript(seed * 31 + p, 4000);
            }
            return scripts;
        }

        // 人の操作に似せた入力列: ランダムな長さ（3〜40ティック）だけ同じ入力を続ける。
        private static PlayerInput[] MakeScript(int seed, int length)
        {
            var random = new Random(seed);
            var script = new PlayerInput[length];
            int t = 0;
            while (t < length)
            {
                PlayerInput input = RandomInput(random);
                int hold = 3 + random.Next(38);
                for (int i = 0; i < hold && t < length; i++, t++)
                {
                    script[t] = input;
                }
            }
            return script;
        }

        private static PlayerInput RandomInput(Random random)
        {
            float x = random.Next(3) - 1;
            float y = random.Next(3) - 1;
            switch (random.Next(5))
            {
                case 0:
                    return PlayerInput.FromAxes(x, 0f, InputButtons.None);
                case 1:
                    return PlayerInput.FromAxes(x, 0f, InputButtons.Jump);
                case 2:
                    return PlayerInput.FromAxes(x, 1f, InputButtons.Wire);
                case 3:
                    return PlayerInput.FromAxes(x, y, InputButtons.Wire)
                        .WithAim(new Vector2((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble()));
                default:
                    return default;
            }
        }

        private enum NoticeKind
        {
            Leave,
            Extend,
            Return,
        }

        // ホストからの知らせ（抜けた・期限を延ばした・戻る。戻るでは FromTick が戻るティック）。
        private readonly struct LeaveNotice
        {
            public readonly NoticeKind Kind;
            public readonly int To;
            public readonly int DeliverFrame;
            public readonly int Leaver;
            public readonly int FromTick;
            public readonly int StartTick;
            public readonly List<PlayerInput> Inputs;
            public readonly int Through;

            private LeaveNotice(NoticeKind kind, int to, int deliverFrame, int leaver, int fromTick, int startTick, List<PlayerInput> inputs,
                int through)
            {
                Kind = kind;
                To = to;
                DeliverFrame = deliverFrame;
                Leaver = leaver;
                FromTick = fromTick;
                StartTick = startTick;
                Inputs = inputs;
                Through = through;
            }

            public static LeaveNotice Leave(int to, int deliverFrame, int leaver, int fromTick, int startTick, List<PlayerInput> inputs, int through)
            {
                return new LeaveNotice(NoticeKind.Leave, to, deliverFrame, leaver, fromTick, startTick, inputs, through);
            }

            public static LeaveNotice Extend(int to, int deliverFrame, int leaver, int through)
            {
                return new LeaveNotice(NoticeKind.Extend, to, deliverFrame, leaver, 0, 0, null, through);
            }

            public static LeaveNotice Return(int to, int deliverFrame, int leaver, int returnTick)
            {
                return new LeaveNotice(NoticeKind.Return, to, deliverFrame, leaver, returnTick, 0, null, 0);
            }
        }

        private readonly struct Packet
        {
            public readonly int To;
            public readonly int DeliverFrame;
            public readonly byte[] Bytes;

            public Packet(int to, int deliverFrame, byte[] bytes)
            {
                To = to;
                DeliverFrame = deliverFrame;
                Bytes = bytes;
            }
        }
    }
}
