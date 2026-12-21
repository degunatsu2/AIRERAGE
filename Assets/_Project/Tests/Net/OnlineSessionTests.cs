using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Rollback;
using Airerage.Core.Simulation;
using Airerage.Core.Tests.Support;
using Airerage.Core.Replay;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Simulation;
using NUnit.Framework;

namespace Airerage.Net.Tests
{
    /// <summary>
    /// OnlineSession を、同じプロセスの中で、本当の通信（127.0.0.1）を通して複数動かす（docs/10_online_plan.md T2-7）。
    /// 全員が入力を送り合い、同じ状態になること、ホストがチェックサムを比べて不一致がないことを確かめる。
    /// </summary>
    public sealed class OnlineSessionTests
    {
        private const int TimeoutMs = 20000;
        private const float FrameSeconds = 1f / 60f;
        private static readonly Vector3 SpawnBase = new Vector3(0f, 1f, 0f);

        private readonly List<OnlineSession> _sessions = new List<OnlineSession>();
        private BoxTerrain _terrain;
        private OnlineStage _stage;
        private Func<int, int, PlayerInput> _input;
        // 試合の記録（docs/23 T10-9）の置き場所（ゲームのフォルダに書かないように、テストごとの一時的なフォルダ）。
        private string _replayRoot;

        [SetUp]
        public void SetUp()
        {
            _terrain = TestArenas.Playground();
            _stage = null;
            _input = Scripted;
            _replayRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "airerage-replays-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (OnlineSession session in _sessions)
            {
                session.Dispose();
            }
            _sessions.Clear();
            if (System.IO.Directory.Exists(_replayRoot))
            {
                System.IO.Directory.Delete(_replayRoot, true);
            }
        }

        [Test]
        public void EveryPlayer_RecordsTheSameConfirmedInputs_AndTheRecordingReplaysTheMatch()
        {
            // 試合の記録（docs/23 T10-9）: 3 人の本当の通信（遅延と欠落あり。巻き戻しが起きる）で短い試合を最後まで進めると、全員が
            // 確定した同じ入力と同じチェックサムを記録して、試合が終わってから 2 秒で保存する。保存した記録を、記録の始めの設定から作った
            // 別のワールドで再生すると、チェックサムがすべて合う（予測の入力が混ざっていない）。
            BoxTerrain floor = new BoxTerrain().AddBox(-16f, -1f, 16f, 0f, true).AddBox(-16f, 9f, 16f, 10f, true);
            StageZone[] zones = { new StageZone(StageZoneKind.JumpPad, -2f, 0f, 2f, 0.4f, System.Numerics.Vector2.UnitY, 22f) };
            CoinSpawnPoint[] coins = { new CoinSpawnPoint(new System.Numerics.Vector2(-3f, 1f), 3), new CoinSpawnPoint(new System.Numerics.Vector2(3f, 1f), 1) };
            BankSpot[] banks = { new BankSpot(new System.Numerics.Vector2(0f, 1.5f), true) };
            Vector3[] spawns = { new Vector3(-6f, 1f, 0f), new Vector3(6f, 1f, 0f), new Vector3(0f, 1f, 0f) };
            _stage = new OnlineStage(floor, spawns, new StageBounds(-20f, -10f, 20f, 14f), zones, coins, banks);
            _input = (player, tick) =>
            {
                PlayerInput input = Scripted(player, tick);
                return (tick + player * 11) % 40 < 2 ? PlayerInput.FromAxes(input.Move.X, 0f, input.Buttons | InputButtons.Attack) : input;
            };
            var rules = new MatchRules { CountdownTicks = 30, DurationTicks = 420, OvertimeTicks = 60, Seed = 11 };
            int end = rules.CountdownTicks + rules.DurationTicks + rules.OvertimeTicks + ReplayCapture.TailTicks + 60;

            OnlineSession host = Host();
            var clients = new List<OnlineSession> { Join(host), Join(host) };
            PumpUntil(() => clients.TrueForAll(c => c.LocalPlayer >= 0));
            foreach (OnlineSession session in _sessions)
            {
                session.Link.SetSimulatedConditions(25, 3, 2);
            }
            host.StartMatch(rules);
            PumpUntil(() => clients.TrueForAll(c => c.State == OnlineSession.SessionState.Running));
            foreach (OnlineSession session in _sessions)
            {
                session.TickLimit = end;
            }
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == end && s.Session.ConfirmedTick >= end - 1));
            PumpFrames(2);
            Assert.That(host.Desyncs, Is.Empty);

            var recordings = new List<MatchRecording>();
            foreach (OnlineSession session in _sessions)
            {
                ReplayCapture capture = session.Capture;
                Assert.That(capture, Is.Not.Null, $"プレイヤー {session.LocalPlayer}: 記録していない");
                Assert.That(capture.EndedAt, Is.GreaterThan(0), $"プレイヤー {session.LocalPlayer}: 試合の終わりを見ていない");
                Assert.That(capture.Saved, Is.True, $"プレイヤー {session.LocalPlayer}: 終わってから 2 秒で保存していない");
                Assert.That(capture.SavedPath, Does.StartWith(_replayRoot));
                recordings.Add(ReplayStore.Load(capture.SavedPath));
            }
            MatchRecording first = recordings[0];
            Assert.That(first.PlayerCount, Is.EqualTo(3));
            Assert.That(first.TickCount, Is.GreaterThanOrEqualTo(rules.CountdownTicks + rules.DurationTicks + ReplayCapture.TailTicks));
            Assert.That(first.Build, Is.EqualTo(BuildFingerprint.Value));
            for (int r = 1; r < recordings.Count; r++)
            {
                MatchRecording other = recordings[r];
                int ticks = Math.Min(first.TickCount, other.TickCount);
                for (int t = 0; t < ticks; t++)
                {
                    for (int p = 0; p < 3; p++)
                    {
                        Assert.That(other.InputAt(t, p), Is.EqualTo(first.InputAt(t, p)), $"記録 {r} のティック {t} のプレイヤー {p} の入力が違う");
                    }
                }
                for (int c = 0; c < other.CheckpointCount; c++)
                {
                    KeyValuePair<int, ulong> point = other.CheckpointAt(c);
                    if (first.TryGetCheckpoint(point.Key, out ulong expected))
                    {
                        Assert.That(point.Value, Is.EqualTo(expected), $"記録 {r} のティック {point.Key} のチェックサムが違う");
                    }
                }
            }

            ReplaySetup setup = ReplaySetup.FromJson(first.Setup);
            Assert.That(setup.Mode, Is.EqualTo(ReplaySetup.Modes.Online));
            Assert.That(setup.PlayerCount, Is.EqualTo(3));
            Assert.That(setup.Match.Seed, Is.EqualTo(11));
            var stage = new MatchStage(_stage.Terrain, _stage.Bounds, _stage.Zones, _stage.CoinSpawns, _stage.BankSpots, _stage.Platforms, _stage.Traps);
            var playback = new MatchPlayback(first, MatchWorldFactory.Create(stage, setup));
            Assert.That(playback.RunToEnd(), Is.True, $"再生のチェックサムが {playback.DivergedAt} ティックで違った");
            Assert.That(playback.VerifiedCheckpoints, Is.GreaterThanOrEqualTo(first.TickCount / 60 - 1), "確定したチェックサムを残していない");
            Assert.That(playback.World.Phase, Is.EqualTo(MatchPhase.Finished), "再生した試合が終わっていない");
        }

        [Test]
        public void ThreePlayers_StayInSyncOverLoopback()
        {
            const int ticks = 360;
            OnlineSession host = Host();
            OnlineSession client1 = Join(host);
            OnlineSession client2 = Join(host);
            PumpUntil(() => client1.LocalPlayer >= 0 && client2.LocalPlayer >= 0);
            Assert.That(host.LobbyPlayerCount, Is.EqualTo(3));
            Assert.That(new[] { client1.LocalPlayer, client2.LocalPlayer }, Is.EquivalentTo(new[] { 1, 2 }));

            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running));
            foreach (OnlineSession session in _sessions)
            {
                session.TickLimit = ticks;
            }

            // 全員が最後のティックまで進み、全員の入力が届いて確定するまで回す。最後にもう一度回して、届いた入力で計算し直させる。
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == ticks && s.Session.ConfirmedTick >= ticks - 1));
            PumpFrames(2);

            ulong expected = host.World.Checksum();
            foreach (OnlineSession session in _sessions)
            {
                Assert.That(session.PlayerCount, Is.EqualTo(3));
                Assert.That(session.World.Tick, Is.EqualTo(ticks));
                Assert.That(session.World.Checksum(), Is.EqualTo(expected), $"プレイヤー {session.LocalPlayer} の状態が違う");
            }
            Assert.That(host.ComparedChecksums, Is.GreaterThan(0), "チェックサムを比べていない");
            Assert.That(host.Desyncs, Is.Empty);

            // 入力どおりに動いている（全員が出現位置から離れている）。
            for (int p = 0; p < 3; p++)
            {
                Vector3 spawn = OnlineSession.SpawnPosition(SpawnBase, p, 3);
                Assert.That(Vector3.Distance(host.World.GetState(p).Position, spawn), Is.GreaterThan(1f), $"プレイヤー {p} が動いていない");
            }
        }

        [Test]
        public void AClientWithAnotherBuild_LeavesBeforeJoining_AndTheRoomStaysOpen()
        {
            // 版の照合（docs/23 T10-1）: ホストと指紋が違うクライアントは、Welcome でホストの指紋を見て、参加する前に抜ける。
            OnlineSession host = Host();
            OnlineSession other = Join(host);
            other.LocalFingerprint = "0000000000000000";
            PumpUntil(() => other.State == OnlineSession.SessionState.Ended);
            Assert.That(other.VersionMismatch, Is.True);
            Assert.That(other.LocalPlayer, Is.EqualTo(-1));
            Assert.That(other.Status, Does.Contain(BuildFingerprint.Short(host.LocalFingerprint)), "ホストの版を出す");
            PumpUntil(() => host.LobbyPlayerCount == 1);

            // 同じ版の人は今までどおり入れる。
            OnlineSession same = Join(host);
            PumpUntil(() => same.LocalPlayer == 1 && host.LobbyPlayerCount == 2);
            Assert.That(same.VersionMismatch, Is.False);
            Assert.That(same.State, Is.EqualTo(OnlineSession.SessionState.Lobby));
        }

        [Test]
        public void AnOldClientThatSendsNoVersion_IsRefused()
        {
            // 前の版のクライアント（Welcome を受けたら Version を送らずに Hello を送る）を、通信路を直接使って装う。
            OnlineSession host = Host();
            using (TransportLink old = TransportLink.Connect("127.0.0.1", host.Port))
            {
                var events = new List<TransportLink.Event>();
                bool refused = false;
                bool helloSent = false;
                var watch = Stopwatch.StartNew();
                while (!refused)
                {
                    Assert.That(watch.ElapsedMilliseconds, Is.LessThan(TimeoutMs), "断られなかった");
                    PumpFrames(1);
                    events.Clear();
                    old.Update(events);
                    foreach (TransportLink.Event e in events)
                    {
                        if (e.Kind != TransportLink.EventKind.Data)
                        {
                            continue;
                        }
                        if (NetMessages.KindOf(e.Data) == NetKind.Welcome && !helloSent)
                        {
                            helloSent = true;
                            old.Send(0, NetMessages.Hello("OLD"), reliable: true);
                        }
                        else if (NetMessages.KindOf(e.Data) == NetKind.Refused)
                        {
                            Assert.That(NetMessages.ReadRefused(e.Data, out string by), Is.EqualTo(RefuseReason.VersionMismatch));
                            Assert.That(by, Is.EqualTo(host.LocalFingerprint));
                            refused = true;
                        }
                    }
                    Thread.Sleep(1);
                }
            }
            PumpUntil(() => host.LobbyPlayerCount == 1);
        }

        [Test]
        public void TwoPlayers_WithSimulatedDelayAndLoss_StayInSync_AndReportCorrections()
        {
            // 片道 40ms（往復 80ms）、揺らぎ ±5ms、欠落 5%。入力が遅れて届くので、予測が外れて巻き戻し、表示中の位置が変わる。
            const int ticks = 240;
            OnlineSession host = Host();
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer >= 0);
            host.Link.SetSimulatedConditions(40, 5, 5);
            client.Link.SetSimulatedConditions(40, 5, 5);
            host.StartMatch();
            PumpUntil(() => client.State == OnlineSession.SessionState.Running);
            host.TickLimit = ticks;
            client.TickLimit = ticks;

            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == ticks && s.Session.ConfirmedTick >= ticks - 1));
            PumpFrames(2);

            Assert.That(client.World.Checksum(), Is.EqualTo(host.World.Checksum()));
            Assert.That(host.Desyncs, Is.Empty);
            int corrections = host.CorrectionCount + client.CorrectionCount;
            Assert.That(corrections, Is.GreaterThan(0), "前提: 予測が外れて位置が変わっている");
            Assert.That(Math.Max(host.LargestCorrection, client.LargestCorrection), Is.GreaterThan(0f));

            // 位置が変わった量は、取り出すと 0 に戻る。
            host.ConsumeCorrection(1);
            Assert.That(host.ConsumeCorrection(1), Is.EqualTo(Vector3.Zero));
        }

        [Test]
        public void TwoPlayers_OnAStageWithGimmicksAndKnockouts_StayInSync()
        {
            // 床の上のジャンプ台、上昇気流、加速リング、低い天井の撃破（ジャンプ台で打ち上がると上の外に出る）、コイン。
            // 攻撃も押し、遅延と欠落で巻き戻しを起こす（docs/11_combat_plan.md T3-8）。
            const int ticks = 360;
            BoxTerrain floor = new BoxTerrain().AddBox(-12f, -1f, 12f, 0f, true);
            StageZone[] zones =
            {
                new StageZone(StageZoneKind.JumpPad, -6f, 0f, -2f, 0.4f, System.Numerics.Vector2.UnitY, 24f),
                new StageZone(StageZoneKind.Updraft, 2f, 0f, 5f, 6f, System.Numerics.Vector2.Zero, 45f, 8f),
                new StageZone(StageZoneKind.BoostRing, -1f, 2f, 1f, 5f, System.Numerics.Vector2.UnitX, 18f),
            };
            CoinSpawnPoint[] coins =
            {
                new CoinSpawnPoint(new System.Numerics.Vector2(-4f, 1f), 5),
                new CoinSpawnPoint(new System.Numerics.Vector2(4f, 1f), 5),
                new CoinSpawnPoint(new System.Numerics.Vector2(0f, 3f), 10),
                new CoinSpawnPoint(new System.Numerics.Vector2(8f, 2f), 10),
            };
            _stage = new OnlineStage(floor, new[] { new Vector3(-4f, 1f, 0f), new Vector3(4f, 1f, 0f) }, new StageBounds(-20f, -10f, 20f, 8f), zones, coins);
            _input = (player, tick) =>
            {
                PlayerInput input = Scripted(player, tick);
                return (tick + player * 11) % 60 < 2 ? PlayerInput.FromAxes(input.Move.X, 0f, input.Buttons | InputButtons.Attack) : input;
            };
            OnlineSession host = Host();
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer >= 0);
            host.Link.SetSimulatedConditions(40, 5, 5);
            client.Link.SetSimulatedConditions(40, 5, 5);
            host.StartMatch();
            PumpUntil(() => client.State == OnlineSession.SessionState.Running);
            host.TickLimit = ticks;
            client.TickLimit = ticks;

            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == ticks && s.Session.ConfirmedTick >= ticks - 1));
            PumpFrames(2);

            Assert.That(client.World.Checksum(), Is.EqualTo(host.World.Checksum()));
            Assert.That(host.Desyncs, Is.Empty);
            Assert.That(host.Session.RollbackCount + client.Session.RollbackCount, Is.GreaterThan(0), "前提: 巻き戻した");
            Assert.That(host.World.GetState(0).JumpPadCount, Is.GreaterThan(0), "前提: ジャンプ台が効いた");
            Assert.That(host.World.GetState(0).Combat.Falls + host.World.GetState(1).Combat.Falls, Is.GreaterThan(0), "前提: 撃破が起きた");
            Assert.That(host.World.GetState(0).Coins.Held + host.World.GetState(1).Coins.Held, Is.GreaterThan(0), "前提: コインを拾った");
        }

        [Test]
        public void FourPlayers_PlayAWholeMatch_WithCoinsBanksAndTheJackpot_AndRestart()
        {
            // T4-9: 4 人の本当の通信（遅延と欠落あり）で、短い試合を最後まで（カウントダウン → コイン・拠点の移動・100 枚のコイン・
            // 攻撃と撃破 → 終盤 → 時間切れ（アディショナルタイムを含む）→ 終わり）進め、全員が同じ状態で終わる。その後に再戦する。
            BoxTerrain floor = new BoxTerrain().AddBox(-16f, -1f, 16f, 0f, true).AddBox(-16f, 9f, 16f, 10f, true);
            StageZone[] zones =
            {
                new StageZone(StageZoneKind.JumpPad, -2f, 0f, 2f, 0.4f, System.Numerics.Vector2.UnitY, 22f),
                new StageZone(StageZoneKind.Updraft, 9f, 0f, 12f, 6f, System.Numerics.Vector2.Zero, 60f, 13f),
            };
            CoinSpawnPoint[] coins =
            {
                new CoinSpawnPoint(new System.Numerics.Vector2(-9f, 1f), 1),
                new CoinSpawnPoint(new System.Numerics.Vector2(-3f, 1f), 3),
                new CoinSpawnPoint(new System.Numerics.Vector2(3f, 1f), 1),
                new CoinSpawnPoint(new System.Numerics.Vector2(9f, 1f), 20),
                new CoinSpawnPoint(new System.Numerics.Vector2(0f, 4f), 100, CoinSpawnKind.Jackpot),
                new CoinSpawnPoint(new System.Numerics.Vector2(-6f, 4f), 100, CoinSpawnKind.Jackpot),
            };
            BankSpot[] banks =
            {
                new BankSpot(new System.Numerics.Vector2(0f, 1.5f), true),
                new BankSpot(new System.Numerics.Vector2(-8f, 1.5f), false),
                new BankSpot(new System.Numerics.Vector2(8f, 1.5f), false),
            };
            Vector3[] spawns = { new Vector3(-6f, 1f, 0f), new Vector3(6f, 1f, 0f), new Vector3(-2f, 1f, 0f), new Vector3(2f, 1f, 0f) };
            _stage = new OnlineStage(floor, spawns, new StageBounds(-20f, -10f, 20f, 14f), zones, coins, banks);
            _input = (player, tick) =>
            {
                PlayerInput input = Scripted(player, tick);
                return (tick + player * 11) % 40 < 2 ? PlayerInput.FromAxes(input.Move.X, 0f, input.Buttons | InputButtons.Attack) : input;
            };
            var rules = new MatchRules
            {
                CountdownTicks = 30,
                DurationTicks = 900,
                OvertimeTicks = 60,
                CoinSpawnIntervalTicks = 120,
                HotAreaIntervalTicks = 300,
                HotAreaNoticeTicks = 60,
                HotAreaLifetimeTicks = 300,
                JackpotTicksBeforeEnd = 600,
                JackpotNoticeTicks = 120,
                BankMoveIntervalTicks = 240,
                BankNoticeTicks = 60,
                Seed = 7,
            };
            int end = rules.CountdownTicks + rules.DurationTicks + rules.OvertimeTicks + 30;

            OnlineSession host = Host();
            var clients = new List<OnlineSession> { Join(host), Join(host), Join(host) };
            PumpUntil(() => clients.TrueForAll(c => c.LocalPlayer >= 0));
            foreach (OnlineSession session in _sessions)
            {
                session.Link.SetSimulatedConditions(25, 3, 2);
            }
            host.StartMatch(rules);
            PumpUntil(() => clients.TrueForAll(c => c.State == OnlineSession.SessionState.Running));
            foreach (OnlineSession session in _sessions)
            {
                session.TickLimit = end;
            }
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == end && s.Session.ConfirmedTick >= end - 1));
            PumpFrames(2);

            ulong expected = host.World.Checksum();
            foreach (OnlineSession session in _sessions)
            {
                Assert.That(session.PlayerCount, Is.EqualTo(4));
                Assert.That(session.World.Phase, Is.EqualTo(MatchPhase.Finished), $"プレイヤー {session.LocalPlayer}: 試合が終わっていない");
                Assert.That(session.World.Checksum(), Is.EqualTo(expected), $"プレイヤー {session.LocalPlayer} の状態が違う");
            }
            Assert.That(host.Desyncs, Is.Empty);
            Assert.That(host.ComparedChecksums, Is.GreaterThan(0));

            var states = new List<CharacterState>();
            int picked = 0;
            int falls = 0;
            for (int p = 0; p < 4; p++)
            {
                CharacterState state = host.World.GetState(p);
                states.Add(state);
                picked += state.Coins.Held + state.Coins.Banked;
                falls += state.Combat.Falls;
            }
            CoinTotals totals = host.World.Coins.Totals(states);
            Assert.That(totals.IsConserved, Is.True, totals.ToString());
            Assert.That(totals.Generated, Is.GreaterThanOrEqualTo(100), "前提: 100 枚のコインが出た");
            Assert.That(picked, Is.GreaterThan(0), "前提: だれかがコインを拾った");
            Assert.That(BankRules.MovesAt(rules, end), Is.GreaterThanOrEqualTo(3), "前提: 拠点が移った");
            Assert.That(MatchResults.Rank(states, host.World.Match.Winner), Has.Length.EqualTo(4));

            // 再戦: 同じ 4 人で、新しい試合を同じ状態で進める。
            host.RestartMatch(rules);
            PumpUntil(() => clients.TrueForAll(c => c.MatchNumber == host.MatchNumber));
            foreach (OnlineSession session in _sessions)
            {
                session.TickLimit = 180;
            }
            PumpUntil(() => _sessions.TrueForAll(s => s.MatchNumber == host.MatchNumber && s.Session.CurrentTick == 180 && s.Session.ConfirmedTick >= 179));
            PumpFrames(2);
            foreach (OnlineSession session in _sessions)
            {
                Assert.That(session.World.Checksum(), Is.EqualTo(host.World.Checksum()), $"再戦の後に、プレイヤー {session.LocalPlayer} の状態が違う");
            }
            Assert.That(host.Desyncs, Is.Empty, "再戦の後に不一致");
        }

        [Test]
        public void ClientsReceiveHostConfig()
        {
            var config = new CharacterConfig();
            config.Wire.MaxLength = 9.5f;
            OnlineSession host = Host(config);
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer >= 0);

            host.StartMatch();
            PumpUntil(() => client.State == OnlineSession.SessionState.Running);
            Assert.That(client.World.GetConfig(0).Wire.MaxLength, Is.EqualTo(9.5f));
            Assert.That(client.World.GetConfig(1).Wire.MaxLength, Is.EqualTo(9.5f));

            // ホストの元の設定を後から変えても、試合の値は変わらない（全員の値がずれない）。
            config.Wire.MaxLength = 3f;
            Assert.That(host.World.GetConfig(0).Wire.MaxLength, Is.EqualTo(9.5f));
        }

        [Test]
        public void PlayerNames_AreSharedWithEveryone_AndCanChangeInTheLobby()
        {
            OnlineSession host = Host();
            host.LocalName = "  Bob\n ";
            OnlineSession first = Join(host);
            first.LocalName = "Alice";
            OnlineSession second = Join(host);
            PumpUntil(() => first.LocalPlayer >= 0 && second.LocalPlayer >= 0);
            first.LocalName = "Alice the very long name";
            PumpFrames(5);

            host.StartMatch();
            PumpUntil(() => first.State == OnlineSession.SessionState.Running && second.State == OnlineSession.SessionState.Running);
            var expected = new[] { "Bob", "Alice the ve", string.Empty };
            Assert.That(host.PlayerNames, Is.EqualTo(expected), "ホストの名前の表");
            Assert.That(first.PlayerNames, Is.EqualTo(expected), "クライアントに届いた名前");
            Assert.That(second.PlayerNames, Is.EqualTo(expected), "名前のない人は空");
            Assert.That(OnlineSession.SanitizeName(null), Is.EqualTo(string.Empty));
        }

        [Test]
        public void PlayerCards_AreSharedInTheLobby_AndInTheMatch()
        {
            // プレイヤーの札（docs/23 T10-27 L-2）: 待機所の札と開始のメッセージで全員へ。シミュレーションには入らない。
            var hostCard = new Airerage.Runtime.Profile.PlayerCard(1, 1);
            var clientCard = new Airerage.Runtime.Profile.PlayerCard(2, 3);
            OnlineSession host = Host();
            host.LocalCard = hostCard;
            OnlineSession first = Join(host);
            first.LocalCard = clientCard;
            OnlineSession second = Join(host);
            PumpUntil(() => first.LocalPlayer >= 0 && second.LocalPlayer >= 0);
            PumpUntil(() => second.Roster[1].Card.Equals(clientCard) && second.Roster[0].Card.Equals(hostCard));
            Assert.That(host.Roster[1].Card, Is.EqualTo(clientCard), "ホストの待機所");
            Assert.That(host.Roster[2].Card.IsEmpty, Is.True, "札のない人");

            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running));
            var expected = new[] { hostCard, clientCard, Airerage.Runtime.Profile.PlayerCard.None };
            foreach (OnlineSession session in _sessions)
            {
                Assert.That(session.PlayerCards, Is.EqualTo(expected), $"プレイヤー {session.LocalPlayer} の札の表");
            }
        }

        [Test]
        public void OutfitColors_ReachEveryone_AndDoNotChangeTheMatch()
        {
            // 衣装の色違い（docs/23 T10-28b V-14）: キャラクターと一緒にホストへ送り、開始のメッセージで全員へ。見た目だけなので
            // シミュレーションには入らず、範囲の外は いつもの色。
            OnlineSession host = Host();
            host.LocalPalette = 3;
            OnlineSession first = Join(host);
            first.LocalPalette = 2;
            OnlineSession second = Join(host);
            second.LocalPalette = 99;
            PumpUntil(() => first.LocalPlayer >= 0 && second.LocalPlayer >= 0);
            Assert.That(second.LocalPalette, Is.Zero, "範囲の外は いつもの色");
            PumpFrames(10);

            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running));
            foreach (OnlineSession session in _sessions)
            {
                Assert.That(session.PlayerPalettes, Is.EqualTo(new[] { 3, 2, 0 }), $"プレイヤー {session.LocalPlayer} の色の表");
            }
        }

        [Test]
        public void EachPlayer_UsesTheCharacterTheyPicked_AndStaysInSync()
        {
            // キャラクターの選択（docs/13 T5-5）: ロビーで選んだ番号をホストへ送り、ホストが開始のメッセージで各自の調整値を全員へ送る。
            const int ticks = 240;
            var standard = new CharacterConfig();
            var fast = new CharacterConfig();
            fast.Movement.RunSpeed = 11f;
            fast.Combat.SuperGaugeCost = 500;
            OnlineSession host = OnlineSession.Host(0, new OnlineStage(_terrain, new[] { SpawnBase }), new[] { standard, fast },
                new RollbackSettings());
            _sessions.Add(host);
            host.LocalCharacter = 1;
            OnlineSession first = Join(host);
            first.LocalCharacter = 1;
            OnlineSession second = Join(host);
            second.LocalCharacter = 5;
            PumpUntil(() => first.LocalPlayer >= 0 && second.LocalPlayer >= 0);
            PumpUntil(() => first.Roster[1].Character == 1 && first.Roster[0].Character == 1);
            Assert.That(host.Roster[2].Character, Is.Zero, "選べない番号は 0 になる");

            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running));
            foreach (OnlineSession session in _sessions)
            {
                Assert.That(session.PlayerCharacters, Is.EqualTo(new[] { 1, 1, 0 }), $"プレイヤー {session.LocalPlayer} のキャラクターの表");
                Assert.That(session.World.GetConfig(0).Movement.RunSpeed, Is.EqualTo(11f));
                Assert.That(session.World.GetConfig(1).Movement.RunSpeed, Is.EqualTo(11f));
                Assert.That(session.World.GetConfig(2).Movement.RunSpeed, Is.EqualTo(standard.Movement.RunSpeed));
                Assert.That(session.World.GetConfig(1).Combat.SuperGaugeCost, Is.EqualTo(500));
                session.TickLimit = ticks;
            }

            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == ticks && s.Session.ConfirmedTick >= ticks - 1));
            PumpFrames(2);
            ulong expected = host.World.Checksum();
            foreach (OnlineSession session in _sessions)
            {
                Assert.That(session.World.Checksum(), Is.EqualTo(expected), $"プレイヤー {session.LocalPlayer} の状態が違う");
            }
            Assert.That(host.Desyncs, Is.Empty);
        }

        [Test]
        public void ClientsReceiveTheMatchRules()
        {
            OnlineSession host = Host();
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer >= 0);

            host.StartMatch(new MatchRules { CountdownTicks = 30, DurationTicks = 90, RespawnDelayTicks = 20, InvincibleTicks = 10 });
            PumpUntil(() => client.State == OnlineSession.SessionState.Running);
            MatchRules rules = client.World.Rules;
            Assert.That(rules.CountdownTicks, Is.EqualTo(30));
            Assert.That(rules.DurationTicks, Is.EqualTo(90));
            Assert.That(rules.RespawnDelayTicks, Is.EqualTo(20));
            Assert.That(rules.InvincibleTicks, Is.EqualTo(10));

            // 全員が終わりまで進み、同じ状態で止まる。
            PumpUntil(() => _sessions.TrueForAll(s => s.World.Phase == MatchPhase.Finished && s.Session.ConfirmedTick >= 125));
            PumpFrames(2);
            Assert.That(client.World.Checksum(), Is.EqualTo(host.World.Checksum()));
            Assert.That(host.Desyncs, Is.Empty);
        }

        [Test]
        public void ClientsSeeTheHostsCustomRules_AndPlayTheMatchWithThem()
        {
            // 待機所の試合のルール（docs/23 6.5）: ホストが決めたプリセットがクライアントの待機所に届き、試合のルールに入る。
            // 時間の制限なし（TIME LIMIT: OFF）の試合は、CUSTOM の制限時間でも制限なしのまま。
            OnlineSession host = Host();
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer >= 0);
            var custom = new CustomRules { Respawn = 0, KoReward = 0, Hazards = false, Wanted = false };
            host.Rules = new LobbyRules(Airerage.Runtime.Settings.RuleSettings.FirstCustom, custom);
            PumpUntil(() => client.Rules.Preset == Airerage.Runtime.Settings.RuleSettings.FirstCustom);
            Assert.That(client.Rules.Values, Is.EqualTo(custom));
            Assert.Throws<InvalidOperationException>(() => client.Rules = LobbyRules.Standard, "クライアントはルールを決められない");

            host.StartMatch(new MatchRules { CountdownTicks = 30, DurationTicks = 0 });
            PumpUntil(() => client.State == OnlineSession.SessionState.Running);
            foreach (OnlineSession session in new[] { host, client })
            {
                MatchRules rules = session.World.Rules;
                Assert.That(rules.DurationTicks, Is.EqualTo(0), "時間の制限なしの試合に制限時間が入った");
                Assert.That(rules.RespawnDelayTicks, Is.EqualTo(2 * 60));
                Assert.That(rules.KoRewardBase, Is.EqualTo(0));
                Assert.That(rules.StageHazards, Is.False);
            }
            PumpFrames(30);
            Assert.That(host.Desyncs, Is.Empty);
        }

        [Test]
        public void Restart_StartsANewMatch_ForEveryone_AndStaysInSync()
        {
            // 遅延と欠落があっても、前の試合の入力やチェックサムが新しい試合に混ざらない（試合の番号で分ける）。
            OnlineSession host = Host();
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer >= 0);
            host.Link.SetSimulatedConditions(40, 5, 5);
            client.Link.SetSimulatedConditions(40, 5, 5);
            // 2 人とも確定 0 で同点なので、時間切れでアディショナルタイム（30 ティック）に入ってから終わる（T4-8）。
            var rules = new MatchRules { CountdownTicks = 20, DurationTicks = 100, OvertimeTicks = 30 };
            host.StartMatch(rules);
            PumpUntil(() => _sessions.TrueForAll(s => s.World != null && s.World.Phase == MatchPhase.Finished));
            int firstMatch = host.MatchNumber;

            host.RestartMatch(rules);
            PumpUntil(() => client.MatchNumber == host.MatchNumber);
            Assert.That(host.MatchNumber, Is.EqualTo(firstMatch + 1));
            foreach (OnlineSession session in _sessions)
            {
                session.TickLimit = 200;
            }
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == 200 && s.Session.ConfirmedTick >= 199));
            PumpFrames(2);

            Assert.That(client.World.Checksum(), Is.EqualTo(host.World.Checksum()), "始め直した後に状態が違う");
            Assert.That(host.Desyncs, Is.Empty, "前の試合のチェックサムが混ざった");
            Assert.That(client.World.Phase, Is.EqualTo(MatchPhase.Finished));
        }

        [Test]
        public void Restart_ResendsTheStart_UntilTheClientHasStarted_AndDuplicatesAreIgnored()
        {
            // 配布したビルドの再戦で、クライアントが始まらずに止まった（2026-10-14）。開始のメッセージが届いたと分かるまで送り直す。
            OnlineSession host = Host();
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer >= 0);
            var rules = new MatchRules { CountdownTicks = 10, DurationTicks = 60, OvertimeTicks = 0 };
            host.StartMatch(rules);
            PumpUntil(() => _sessions.TrueForAll(s => s.World != null && s.World.Phase == MatchPhase.Finished));

            // クライアントからホストへの送信を全部落とす（ホストは、クライアントが新しい試合を始めたことを知れない）。
            client.Link.SetSimulatedConditions(0, 0, 100);
            host.RestartMatch(rules);
            int match = host.MatchNumber;
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 1500)
            {
                PumpFrames(1);
                Thread.Sleep(1);
            }
            Assert.That(client.MatchNumber, Is.EqualTo(match), "クライアントに開始のメッセージが届かない");
            Assert.That(host.StartResends, Is.GreaterThan(0), "始めたと分からないのに、送り直さない");
            int startedTick = client.Session.CurrentTick;
            Assert.That(startedTick, Is.GreaterThan(0), "前提: クライアントが新しい試合を進めている");

            // 送信を戻すと、そろって進み、送り直しも止まる。送り直された開始のメッセージで、クライアントが始め直さない。
            client.Link.SetSimulatedConditions(0, 0, 0);
            foreach (OnlineSession session in _sessions)
            {
                session.TickLimit = 150;
            }
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == 150 && s.Session.ConfirmedTick >= 149));
            int resends = host.StartResends;
            PumpFrames(60);
            Assert.That(host.StartResends, Is.EqualTo(resends), "クライアントが始めた後も送り直している");
            Assert.That(client.MatchNumber, Is.EqualTo(match));
            Assert.That(client.World.Checksum(), Is.EqualTo(host.World.Checksum()), "送り直しのあとに状態が違う");
            Assert.That(host.Desyncs, Is.Empty);
        }

        [Test]
        public void RestartMatch_OnlyForTheHostDuringAMatch()
        {
            OnlineSession host = Host();
            Assert.Throws<InvalidOperationException>(() => host.RestartMatch(), "ロビーで始め直せた");
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer >= 0);
            host.StartMatch();
            PumpUntil(() => client.State == OnlineSession.SessionState.Running);
            Assert.Throws<InvalidOperationException>(() => client.RestartMatch(), "クライアントが始め直せた");
        }

        [Test]
        public void StartMatch_WithoutRules_HasNoTimeLimit()
        {
            OnlineSession host = Host();
            host.StartMatch();
            Assert.That(host.World.Rules.HasTimeLimit, Is.False);
            Assert.Throws<Airerage.Core.Common.InvalidTuningException>(() => Host().StartMatch(new MatchRules { CountdownTicks = -1 }));
        }

        [Test]
        public void JoinDuringAMatch_WaitsAsASpectator_TheOthersAreTold_AndCanPlayAfterBackToTheRoom()
        {
            // 試合の途中から入った人（2026-11-03 のユーザーの要望）: 観戦の列で今の試合が終わるのを待ち、試合中の全員に「名前 JOIN」を知らせる。
            // 待っている人がいる間は、ホストの再戦を押せない（結果の画面）。待機所へ戻ると、見出しを選んで参加できる。
            OnlineSession host = Host();
            OnlineSession player = Join(host);
            PumpUntil(() => player.LocalPlayer == 1);
            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => player.State == OnlineSession.SessionState.Running && player.World.Tick > 30);

            OnlineSession late = Join(host);
            late.LocalName = "NEWCOMER";
            PumpUntil(() => late.LocalPlayer == 2 && late.LocalLate && late.MatchRunning);
            Assert.That(late.State, Is.EqualTo(OnlineSession.SessionState.Lobby), "途中から入った人が試合を始めた");
            Assert.That(late.Roster[0].Connected && late.Roster[1].Connected, Is.True, "待機所に試合中の人が出ない");
            Assert.That(late.Roster[1].Late, Is.False);
            Assert.That(late.LocalSpectator, Is.True, "途中から入った人が観戦の列にいない");
            Assert.That(host.HasLateJoiners && late.HasLateJoiners, Is.True);
            Assert.That(host.PlayerCount, Is.EqualTo(2), "途中から入った人が試合の人数に入った");
            Assert.That(host.LobbyParticipantCount, Is.EqualTo(2));

            PumpUntil(() => player.JoinNotices.Count == 1 && host.JoinNotices.Count == 1);
            Assert.That(player.JoinNotices[0].Name, Is.EqualTo("NEWCOMER"));
            Assert.That(late.JoinNotices, Is.Empty, "入った本人に知らせた");
            // 名前を変えても、もう一度は知らせない。知らせは 5 秒で消える。
            late.LocalName = "RENAMED";
            PumpUntil(() => host.Roster[2].Name == "RENAMED");
            PumpFrames((int)(OnlineSession.JoinNotice.Seconds * 60f) + 10);
            Assert.That(player.JoinNotices, Is.Empty, "知らせが消えない");
            Assert.That(host.State, Is.EqualTo(OnlineSession.SessionState.Running), "途中から人が入ったら試合が止まった");
            Assert.That(player.State, Is.EqualTo(OnlineSession.SessionState.Running));
            Assert.That(host.Desyncs, Is.Empty);

            // 全員で待機所へ戻る（BACK ROOM）と、待っていた人は観戦の列のまま、待つ印が外れる。PLAYERS を選んで参加し、3 人で遊ぶ。
            host.ReturnToLobby(LobbyPhase.Waiting);
            PumpUntil(() => late.State == OnlineSession.SessionState.Lobby && player.State == OnlineSession.SessionState.Lobby && !late.LocalLate);
            Assert.That(late.LocalSpectator, Is.True, "待機所に戻ったら観戦の列から出た");
            Assert.That(host.HasLateJoiners, Is.False);
            late.LocalSpectator = false;
            PumpUntil(() => !host.Roster[2].Spectator);
            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => late.State == OnlineSession.SessionState.Running && late.MatchNumber == host.MatchNumber
                && player.MatchNumber == host.MatchNumber);
            Assert.That(late.IsSpectating, Is.False);
            Assert.That(host.PlayerCount, Is.EqualTo(3));
            const int ticks = 120;
            host.TickLimit = ticks;
            player.TickLimit = ticks;
            late.TickLimit = ticks;
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == ticks && s.Session.ConfirmedTick >= ticks - 1));
            PumpFrames(2);
            Assert.That(late.World.Checksum(), Is.EqualTo(host.World.Checksum()), "途中から入った人の次の試合がずれた");
            Assert.That(player.World.Checksum(), Is.EqualTo(host.World.Checksum()));
            Assert.That(host.Desyncs, Is.Empty);
        }

        [Test]
        public void JoinDuringAMatch_LeavingBeforeItEnds_DoesNotStopTheMatch_AndAFullRoomIsRefused()
        {
            OnlineSession host = Host();
            OnlineSession player = Join(host);
            PumpUntil(() => player.LocalPlayer == 1);
            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => player.State == OnlineSession.SessionState.Running);

            OnlineSession late = Join(host);
            PumpUntil(() => late.LocalLate);
            late.Dispose();
            _sessions.Remove(late);
            PumpUntil(() => host.LobbyPlayerCount == 2);
            PumpFrames(30);
            Assert.That(host.State, Is.EqualTo(OnlineSession.SessionState.Running), "待っていた人が抜けたら試合が終わった");
            Assert.That(host.HasDeparted(1), Is.False);

            // 試合中に 8 人まで入れて、9 人目は断る。
            var waiting = new List<OnlineSession>();
            for (int i = 0; i < OnlineSession.MaxPlayers - 2; i++)
            {
                waiting.Add(Join(host));
            }
            PumpUntil(() => host.LobbyPlayerCount == OnlineSession.MaxPlayers && waiting.TrueForAll(s => s.LocalLate));
            OnlineSession ninth = Join(host);
            PumpUntil(() => ninth.State == OnlineSession.SessionState.Ended);
            Assert.That(ninth.LocalPlayer, Is.EqualTo(-1));

            // 待機所へ戻ると、待っていた人は観戦の列のまま待つ印が外れる（参加は各自が見出しを選ぶ）。
            host.ReturnToLobby(LobbyPhase.Waiting);
            PumpUntil(() => waiting.TrueForAll(s => s.State == OnlineSession.SessionState.Lobby && !s.LocalLate));
            Assert.That(waiting.TrueForAll(s => s.LocalSpectator), Is.True, "待っていた人が観戦の列にいない");
            Assert.That(host.LobbyParticipantCount, Is.EqualTo(2));
        }

        [Test]
        public void JoinDuringCharacterSelect_SeesTheMatchStart_AsItHappens()
        {
            // キャラクター選択の途中から入った人の待機所の表示は、試合が始まったら「選択中」から「対戦中」へすぐに変わる（2026-11-03 の指摘）。
            OnlineSession host = Host();
            OnlineSession player = Join(host);
            PumpUntil(() => player.LocalPlayer == 1);
            host.LocalReady = true;
            player.LocalReady = true;
            PumpUntil(() => player.Phase == LobbyPhase.CharacterSelect);
            OnlineSession late = Join(host);
            PumpUntil(() => late.LocalLate && late.Phase == LobbyPhase.CharacterSelect);
            Assert.That(late.MatchRunning, Is.False, "選択の途中なのに試合中");
            Assert.That(late.LocalSpectator, Is.True, "途中から入った人が観戦の列にいない");
            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => late.MatchRunning, "試合が始まっても、待っている人に試合中と伝わらない");
            Assert.That(late.State, Is.EqualTo(OnlineSession.SessionState.Lobby), "待っている人が試合に入った");
            Assert.That(host.PlayerCount, Is.EqualTo(2));
            host.ReturnToLobby(LobbyPhase.Waiting);
            PumpUntil(() => !late.MatchRunning && !late.LocalLate && late.Phase == LobbyPhase.Waiting);
        }

        [Test]
        public void PlayerLeavingDuringMatch_IsRemoved_AndTheOthersGoOnInSync()
        {
            // 試合中に抜けた人を外して、残りの人で続ける（docs/15 T6-10）。
            OnlineSession host = Host();
            OnlineSession stays = Join(host);
            OnlineSession leaves = Join(host);
            PumpUntil(() => stays.LocalPlayer >= 0 && leaves.LocalPlayer >= 0);
            int leaver = leaves.LocalPlayer;
            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 30));

            leaves.Dispose();
            _sessions.Remove(leaves);
            PumpUntil(() => host.HasDeparted(leaver) && stays.HasDeparted(leaver));
            int ticks = Math.Max(host.Session.CurrentTick, stays.Session.CurrentTick) + 180;
            host.TickLimit = ticks;
            stays.TickLimit = ticks;
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == ticks && s.Session.ConfirmedTick >= ticks - 1));
            PumpFrames(2);

            Assert.That(host.State, Is.EqualTo(OnlineSession.SessionState.Running), "残りの人の試合が終わった");
            Assert.That(stays.State, Is.EqualTo(OnlineSession.SessionState.Running));
            Assert.That(stays.World.Checksum(), Is.EqualTo(host.World.Checksum()), "残りの人の状態がそろわない");
            Assert.That(host.Desyncs, Is.Empty);
            Assert.That(host.World.GetState(leaver).Combat.HasLeft, Is.True, "抜けた人のキャラクターが外れていない");
            Assert.That(host.Status, Does.Contain("left").Or.Contain("抜けました"));
            Assert.That(stays.Status, Does.Contain("left").Or.Contain("抜けました"));
        }

        [Test]
        public void PlayerLeaving_WithDelayAndLoss_StillLeavesTheOthersInSync()
        {
            // 片道 40ms・欠落 5% で、入力や確認応答が遅れて届いたり、届かなかったりしても、残りの人はそろう（抜ける人の送信は欠落させない。
            // 切断の知らせが欠落すると、気づくのが接続の時間切れまで遅れるため）。
            OnlineSession host = Host();
            OnlineSession stays = Join(host);
            OnlineSession leaves = Join(host);
            PumpUntil(() => stays.LocalPlayer >= 0 && leaves.LocalPlayer >= 0);
            host.Link.SetSimulatedConditions(40, 5, 5);
            stays.Link.SetSimulatedConditions(40, 5, 5);
            leaves.Link.SetSimulatedConditions(40, 5, 0);
            int leaver = leaves.LocalPlayer;
            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 60));

            leaves.Dispose();
            _sessions.Remove(leaves);
            PumpUntil(() => host.HasDeparted(leaver) && stays.HasDeparted(leaver));
            int ticks = Math.Max(host.Session.CurrentTick, stays.Session.CurrentTick) + 180;
            host.TickLimit = ticks;
            stays.TickLimit = ticks;
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == ticks && s.Session.ConfirmedTick >= ticks - 1));
            PumpFrames(2);

            Assert.That(stays.World.Checksum(), Is.EqualTo(host.World.Checksum()), "残りの人の状態がそろわない");
            Assert.That(host.Desyncs, Is.Empty);
        }

        [Test]
        public void LastClientLeavingDuringMatch_EndsTheMatch()
        {
            OnlineSession host = Host();
            OnlineSession leaves = Join(host);
            PumpUntil(() => leaves.LocalPlayer >= 0);
            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 30));

            leaves.Dispose();
            _sessions.Remove(leaves);
            PumpUntil(() => host.State == OnlineSession.SessionState.Ended);
            Assert.That(host.Status, Does.Contain("disconnected").Or.Contain("接続が切れました"));
        }

        [Test]
        public void Rematch_AfterSomeoneLeft_StartsWithThePeopleWhoStayed()
        {
            OnlineSession host = Host();
            OnlineSession leaves = Join(host);
            PumpUntil(() => leaves.LocalPlayer == 1);
            OnlineSession stays = Join(host);
            PumpUntil(() => stays.LocalPlayer == 2);
            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 30));
            leaves.Dispose();
            _sessions.Remove(leaves);
            PumpUntil(() => host.HasDeparted(1) && stays.HasDeparted(1));

            host.RestartMatch();
            PumpUntil(() => stays.State == OnlineSession.SessionState.Running && stays.MatchNumber == host.MatchNumber && stays.Session.CurrentTick > 30
                && host.Session.CurrentTick > 30);

            Assert.That(host.PlayerCount, Is.EqualTo(2), "抜けた人を入れて始め直した");
            Assert.That(stays.PlayerCount, Is.EqualTo(2));
            Assert.That(stays.LocalPlayer, Is.EqualTo(1), "番号を詰めていない");
            Assert.That(stays.HasDeparted(1), Is.False);
        }

        [Test]
        public void LeavingFromTheResults_KeepsTheRoomOpen_EvenWhenTheHostIsLeftAlone()
        {
            // 結果の画面の EXIT（2026-11-03）: 試合が終わった後に抜けた人がいても、ホストの部屋は閉じない（BACK ROOM で待機所へ戻って人を待つ）。
            OnlineSession host = Host();
            OnlineSession leaves = Join(host);
            PumpUntil(() => leaves.LocalPlayer == 1);
            host.StartMatch(new MatchRules { CountdownTicks = 10, DurationTicks = 60, OvertimeTicks = 0 });
            PumpUntil(() => _sessions.TrueForAll(s => s.World != null && s.World.Phase == MatchPhase.Finished));

            leaves.Dispose();
            _sessions.Remove(leaves);
            PumpUntil(() => host.HasDeparted(1));
            Assert.That(host.State, Is.EqualTo(OnlineSession.SessionState.Running), "結果の画面で抜けた人がいて、部屋が閉じた");
            Assert.That(host.LobbyParticipantCount, Is.EqualTo(1), "抜けた人を数えている");

            host.ReturnToLobby(LobbyPhase.Waiting);
            Assert.That(host.State, Is.EqualTo(OnlineSession.SessionState.Lobby), "待機所へ戻れない");
            OnlineSession joins = Join(host);
            PumpUntil(() => joins.LocalPlayer >= 1 && host.LobbyPlayerCount == 2);
        }

        [Test]
        public void Lobby_ShowsWhoIsConnected_OnTheHostAndEveryClient()
        {
            OnlineSession host = Host();
            host.LocalName = "Bob";
            OnlineSession first = Join(host);
            first.LocalName = "Alice";
            OnlineSession second = Join(host);
            PumpUntil(() => first.LocalPlayer >= 0 && second.LocalPlayer >= 0);
            PumpUntil(() => second.Roster[1].Name == "Alice");

            // 8 人分の番号（チーム対戦は 8 人まで。docs/19 T9-4）。いない番号は空。
            var expected = new LobbySlot[OnlineSession.MaxPlayers];
            expected[0] = new LobbySlot(true, "Bob");
            expected[1] = new LobbySlot(true, "Alice");
            expected[2] = new LobbySlot(true, string.Empty);
            for (int p = 3; p < expected.Length; p++)
            {
                expected[p] = new LobbySlot(false, string.Empty);
            }
            Assert.That(host.Roster, Is.EqualTo(expected), "ホストの待機所");
            Assert.That(first.Roster, Is.EqualTo(expected), "クライアントの待機所");
            Assert.That(second.Roster, Is.EqualTo(expected), "あとから来たクライアントの待機所");

            // 名前を変えると、全員の待機所に届く。
            second.LocalName = "Carol";
            host.LocalName = "Bobby";
            PumpUntil(() => first.Roster[2].Name == "Carol" && first.Roster[0].Name == "Bobby");
            Assert.That(second.Roster[0].Name, Is.EqualTo("Bobby"));
        }

        [Test]
        public void RandomStagePool_IsWhatEveryoneHasChecked()
        {
            // オプションの RANDOM STAGES（ユーザーの要望、2026-10-26）: ホストは全員がチェックを付けているステージだけから RANDOM で選ぶ。
            OnlineSession host = Host();
            host.LocalStagePool = 0b1111UL;
            OnlineSession first = Join(host);
            first.LocalStagePool = 0b0111UL;
            OnlineSession second = Join(host);
            PumpUntil(() => first.LocalPlayer >= 0 && second.LocalPlayer >= 0);
            second.LocalStagePool = 0b1110UL;
            PumpUntil(() => host.CommonStagePool == 0b0110UL);
            Assert.That(host.CommonStagePool, Is.EqualTo(0b0110UL), "全員の共通のステージ");

            // 抜けた人のチェックは数えない。
            second.Dispose();
            _sessions.Remove(second);
            PumpUntil(() => host.CommonStagePool == 0b0111UL);
            Assert.That(host.CommonStagePool, Is.EqualTo(0b0111UL));
        }

        [Test]
        public void Lobby_ALeavingPlayer_IsShownAsWaiting_AndTheNumbersCloseUpAtTheStart()
        {
            OnlineSession host = Host();
            OnlineSession leaves = Join(host);
            PumpUntil(() => leaves.LocalPlayer == 1);
            OnlineSession first = Join(host);
            PumpUntil(() => first.LocalPlayer == 2);
            first.LocalName = "Alice";
            OnlineSession second = Join(host);
            PumpUntil(() => second.LocalPlayer == 3);
            second.LocalName = "Carol";
            PumpFrames(5);

            leaves.Dispose();
            _sessions.Remove(leaves);
            PumpUntil(() => !host.Roster[1].Connected && !first.Roster[1].Connected && !second.Roster[1].Connected);
            Assert.That(first.Roster[2], Is.EqualTo(new LobbySlot(true, "Alice")), "残った人の表示が変わった");
            Assert.That(host.LobbyPlayerCount, Is.EqualTo(3));

            // 空いた番号を詰めて始める（3 人で、番号は 0〜2）。
            host.StartMatch();
            PumpUntil(() => first.State == OnlineSession.SessionState.Running && second.State == OnlineSession.SessionState.Running);
            Assert.That(host.PlayerCount, Is.EqualTo(3));
            Assert.That(first.LocalPlayer, Is.EqualTo(1), "番号が詰まらない");
            Assert.That(second.LocalPlayer, Is.EqualTo(2));
            Assert.That(first.PlayerNames, Is.EqualTo(new[] { string.Empty, "Alice", "Carol" }));

            const int ticks = 120;
            foreach (OnlineSession session in _sessions)
            {
                session.TickLimit = ticks;
            }
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == ticks && s.Session.ConfirmedTick >= ticks - 1));
            PumpFrames(2);
            Assert.That(first.World.Checksum(), Is.EqualTo(host.World.Checksum()));
            Assert.That(second.World.Checksum(), Is.EqualTo(host.World.Checksum()));
            Assert.That(host.Desyncs, Is.Empty);
        }

        [Test]
        public void Lobby_EveryoneReady_MovesToCharacterSelect_ThenStageSelect_AndTheMatchStartsOnTheChosenStage()
        {
            // ネットワーク対戦の流れ（docs/15 T6-7）: 待機所で全員が準備完了 → キャラクター選択 → 全員が決定 → ステージ選択（ホスト）→
            // 開始のメッセージのステージを全員が読み込んで（BeginPending）始める。
            var characters = new[] { new CharacterConfig(), CharacterPresets.RiskTaker() };
            OnlineSession host = OnlineSession.Host(0, characters, new RollbackSettings());
            _sessions.Add(host);
            OnlineSession client = OnlineSession.Join("127.0.0.1", host.Port, new RollbackSettings());
            _sessions.Add(client);
            PumpUntil(() => client.LocalPlayer == 1 && client.Roster[1].Connected);
            Assert.That(host.Phase, Is.EqualTo(LobbyPhase.Waiting));

            host.LocalReady = true;
            PumpUntil(() => client.Roster[0].Ready);
            Assert.That(client.Phase, Is.EqualTo(LobbyPhase.Waiting), "1 人だけの準備完了で進んだ");
            client.LocalReady = true;
            PumpUntil(() => client.Phase == LobbyPhase.CharacterSelect);
            Assert.That(host.Phase, Is.EqualTo(LobbyPhase.CharacterSelect));
            Assert.That(host.LocalReady || client.LocalReady, Is.False, "段階が変わっても準備完了が残っている");

            // キャラクター選択の途中から入った人は、待機所で待つ（試合の人数・決定に入らない。2026-11-03）。
            OnlineSession late = OnlineSession.Join("127.0.0.1", host.Port, new RollbackSettings());
            _sessions.Add(late);
            PumpUntil(() => late.LocalPlayer == 2 && late.LocalLate && client.Roster[2].Late && client.Roster[2].Spectator);
            Assert.That(late.State, Is.EqualTo(OnlineSession.SessionState.Lobby));
            Assert.That(late.MatchRunning, Is.False, "選択の途中なのに試合中と出ている");
            Assert.That(host.LobbyParticipantCount, Is.EqualTo(2));
            late.Dispose();
            _sessions.Remove(late);
            PumpUntil(() => host.LobbyPlayerCount == 2 && !client.Roster[2].Connected);

            client.LocalCharacter = 1;
            PumpUntil(() => host.Roster[1].Character == 1);
            host.LocalReady = true;
            client.LocalReady = true;
            PumpUntil(() => client.Phase == LobbyPhase.StageSelect);
            host.StageCursor = 3;
            PumpUntil(() => client.StageCursor == 3);

            // ステージ選択からキャラクター選択へ戻せる（決定は外れる）。
            host.BackToCharacterSelect();
            PumpUntil(() => client.Phase == LobbyPhase.CharacterSelect);
            Assert.That(client.Roster[1].Ready, Is.False);
            host.LocalReady = true;
            client.LocalReady = true;
            PumpUntil(() => client.Phase == LobbyPhase.StageSelect);

            host.StartMatch(MatchRules.FreePlay(), 3);
            PumpUntil(() => client.State == OnlineSession.SessionState.Loading);
            Assert.That(host.State, Is.EqualTo(OnlineSession.SessionState.Loading), "ステージを読み込む前に始めた");
            Assert.That(host.PendingStage, Is.EqualTo(3));
            Assert.That(client.PendingStage, Is.EqualTo(3), "開始のメッセージにステージの番号がない");
            PumpFrames(10);
            Assert.That(client.State, Is.EqualTo(OnlineSession.SessionState.Loading), "送り直しの開始のメッセージで状態が変わった");

            var stage = new OnlineStage(_terrain, new[] { SpawnBase });
            host.BeginPending(stage, 3);
            PumpFrames(5);
            client.BeginPending(stage, 3);
            PumpUntil(() => client.State == OnlineSession.SessionState.Running && host.State == OnlineSession.SessionState.Running);
            Assert.That(client.StageIndex, Is.EqualTo(3));
            Assert.That(client.PlayerCharacters, Is.EqualTo(new[] { 0, 1 }), "選んだキャラクターで始まらない");
            RunTicksAndCompare(host, client, 120);

            // 再戦は同じステージなので、すぐ始まる。
            host.RestartMatch(MatchRules.FreePlay());
            PumpUntil(() => client.State == OnlineSession.SessionState.Running && client.MatchNumber == host.MatchNumber);
            Assert.That(host.State, Is.EqualTo(OnlineSession.SessionState.Running));

            // 試合の後に、全員でキャラクター選択へ戻る（T6-8）。
            host.ReturnToLobby(LobbyPhase.CharacterSelect);
            PumpUntil(() => client.State == OnlineSession.SessionState.Lobby);
            Assert.That(client.Phase, Is.EqualTo(LobbyPhase.CharacterSelect));
            Assert.That(client.World, Is.Null, "前の試合のワールドが残っている");
            Assert.That(host.Roster[1].Character, Is.EqualTo(1), "戻ったら選んだキャラクターが消えた");
        }

        [Test]
        public void Lobby_FallingBelowTwoPlayers_GoesBackToTheWaitingRoom()
        {
            OnlineSession host = OnlineSession.Host(0, new[] { new CharacterConfig() }, new RollbackSettings());
            _sessions.Add(host);
            OnlineSession client = OnlineSession.Join("127.0.0.1", host.Port, new RollbackSettings());
            _sessions.Add(client);
            PumpUntil(() => client.LocalPlayer == 1 && host.LobbyPlayerCount == 2);
            host.LocalReady = true;
            client.LocalReady = true;
            PumpUntil(() => host.Phase == LobbyPhase.CharacterSelect);
            client.Dispose();
            _sessions.Remove(client);
            PumpUntil(() => host.LobbyPlayerCount == 1);
            Assert.That(host.Phase, Is.EqualTo(LobbyPhase.Waiting), "1 人になってもキャラクター選択のまま");
        }

        // 全員を ticks まで進め、入力が確定するまで回して、状態とチェックサムがそろっていることを確かめる。
        private void RunTicksAndCompare(OnlineSession host, OnlineSession client, int ticks)
        {
            host.TickLimit = ticks;
            client.TickLimit = ticks;
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == ticks && s.Session.ConfirmedTick >= ticks - 1));
            PumpFrames(2);
            Assert.That(client.World.Checksum(), Is.EqualTo(host.World.Checksum()));
            Assert.That(host.Desyncs, Is.Empty);
            host.TickLimit = int.MaxValue;
            client.TickLimit = int.MaxValue;
        }

        [Test]
        public void ItemMessages_RoundTrip()
        {
            // アイテムのルールと、アイテムを選んでいる印（docs/20_item_plan.md）。
            var slots = new[] { new LobbySlot(true, "A", itemSelecting: true), new LobbySlot(true, "B") };
            var rules = new LobbyItems(Airerage.Core.Items.ItemMode.PreItem, 2, 0, 0b101u);
            byte[] data = NetMessages.Lobby(slots, LobbyPhase.Waiting, 0, false, 0, false, rules);
            LobbySlot[] read = NetMessages.ReadLobby(data, out _, out _, out _, out _, out _, out LobbyItems items);
            Assert.That(read, Is.EqualTo(slots));
            Assert.That(read[0].ItemSelecting, Is.True);
            Assert.That(items, Is.EqualTo(rules));
            var picks = new[] { Airerage.Core.Items.ItemId.EnergyShot, Airerage.Core.Items.ItemId.GreenBanana };
            Airerage.Core.Items.ItemId[] back = NetMessages.ReadItems(NetMessages.Items(true, picks), out bool selecting);
            Assert.That(selecting, Is.True);
            Assert.That(back, Is.EqualTo(new[] { Airerage.Core.Items.ItemId.EnergyShot, Airerage.Core.Items.ItemId.GreenBanana, Airerage.Core.Items.ItemId.None }));
            // 範囲の外の値は直す（モードはデフォルト、数は 1〜3、ドロップするアイテムは 1 つ以上）。
            Assert.That(new LobbyItems((Airerage.Core.Items.ItemMode)9, 7, 5, 0).Pool, Is.EqualTo(Airerage.Core.Items.ItemCatalog.AllMask));
        }

        [Test]
        public void LobbyMessage_RoundTrips_AndRejectsBrokenData()
        {
            var slots = new[] { new LobbySlot(true, "ボブ", 2, true, 3), new LobbySlot(true, "Eve", 1, false, 0, spectator: true), new LobbySlot(false, string.Empty) };
            byte[] data = NetMessages.Lobby(slots, LobbyPhase.StageSelect, 4, teamMode: true);
            Assert.That(NetMessages.ReadLobby(data, out LobbyPhase phase, out int stage, out bool teamMode), Is.EqualTo(slots));
            Assert.That(phase, Is.EqualTo(LobbyPhase.StageSelect));
            Assert.That(stage, Is.EqualTo(4));
            Assert.That(teamMode, Is.True);
            // ランク戦の印と、参加者ごとのレート（O-3。docs/23 6.25）。
            var rated = new[] { new LobbySlot(true, "ボブ", 2, true, rank: new RankInfo(1234, 17)), new LobbySlot(true, "Eve", 1, false) };
            byte[] rankedLobby = NetMessages.Lobby(rated, LobbyPhase.Waiting, 0, ranked: true);
            LobbySlot[] read = NetMessages.ReadLobby(rankedLobby, out _, out _, out bool rankedTeam, out _, out _, out _, out _, out bool ranked);
            Assert.That(read, Is.EqualTo(rated));
            Assert.That(read[0].Rank.Rating, Is.EqualTo(1234));
            Assert.That(read[1].Rank.Known, Is.False, "レートの届いていない人に値がある");
            Assert.That(ranked, Is.True);
            Assert.That(rankedTeam, Is.False);
            Assert.That(NetMessages.ReadRank(NetMessages.Rank(new RankInfo(2750, 310))), Is.EqualTo(new RankInfo(2750, 310)));
            Assert.That(NetMessages.ReadRankResult(NetMessages.RankResult(7, true, new[] { 2, 1, 3 }), out int match, out bool valid), Is.EqualTo(new[] { 2, 1, 3 }));
            Assert.That(match, Is.EqualTo(7));
            Assert.That(valid, Is.True);
            Assert.Throws<FormatException>(() => NetMessages.ReadRankResult(new byte[] { (byte)NetKind.RankResult, 7, 1, 4, 1 }, out _, out _), "途中で切れた結果を読んだ");
            Assert.That(NetMessages.ReadReady(NetMessages.Ready(true)), Is.True);
            Assert.That(NetMessages.ReadTeam(NetMessages.Team(4)), Is.EqualTo(4));
            Assert.Throws<FormatException>(() => NetMessages.ReadLobby(new[] { (byte)NetKind.Lobby, (byte)2, (byte)1, (byte)9 }));
            // チームの番号が 4 より大きい。
            byte[] broken = NetMessages.Lobby(new[] { new LobbySlot(true, "A", 0, false, 1) }, LobbyPhase.Waiting, 0, true);
            broken[7 + 3] = 9;
            Assert.Throws<FormatException>(() => NetMessages.ReadLobby(broken));
        }

        [Test]
        public void EightPlayers_CanJoin_TheNinthIsRefused_AndFreeForAllStaysUpToFour()
        {
            // セッションは 8 人まで（docs/19 T9-4）。個人戦は今までどおり 4 人まで: 5 人以上は全員が READY でも進まない。
            OnlineSession host = Host();
            var clients = new List<OnlineSession>();
            for (int i = 0; i < OnlineSession.MaxPlayers - 1; i++)
            {
                clients.Add(Join(host));
            }
            PumpUntil(() => clients.TrueForAll(c => c.LocalPlayer >= 0) && host.LobbyPlayerCount == OnlineSession.MaxPlayers);
            Assert.That(clients.ConvertAll(c => c.LocalPlayer), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6, 7 }));
            OnlineSession ninth = Join(host);
            PumpUntil(() => ninth.State == OnlineSession.SessionState.Ended);
            Assert.That(host.LobbyPlayerCount, Is.EqualTo(OnlineSession.MaxPlayers));

            Assert.That(host.WaitingProblem, Is.Not.Null, "個人戦の 8 人で進めてしまう");
            Assert.Throws<InvalidOperationException>(() => host.StartMatch(MatchRules.FreePlay()), "個人戦の 8 人で始まった");
            host.LocalReady = true;
            foreach (OnlineSession client in clients)
            {
                client.LocalReady = true;
            }
            PumpUntil(() => clients.TrueForAll(c => c.Roster[c.LocalPlayer].Ready));
            PumpFrames(5);
            Assert.That(host.Phase, Is.EqualTo(LobbyPhase.Waiting), "個人戦の 8 人でキャラクター選択へ進んだ");
            Assert.That(clients[0].WaitingProblem, Is.Not.Null, "クライアントに進めない理由が出ない");

            // チーム対戦にすると、2 チームに分かれて進める（準備完了は外れるので、もう一度）。
            host.TeamMode = true;
            PumpUntil(() => clients.TrueForAll(c => c.TeamMode && c.LocalTeam != 0));
            Assert.That(host.WaitingProblem, Is.Null);
            host.LocalReady = true;
            foreach (OnlineSession client in clients)
            {
                client.LocalReady = true;
            }
            PumpUntil(() => clients.TrueForAll(c => c.Phase == LobbyPhase.CharacterSelect));
        }

        [Test]
        public void TeamMode_PlayersPickTeams_TheHostMovesAndSplits_AndTheMatchUsesTheTeams()
        {
            // 待機所のチーム分け（docs/19 T9-5。D-78）: 各自が選ぶ・ホストが動かす・均等に分けるボタン。開始のメッセージでチームが全員に届き、
            // 全員のワールドの CombatState.Team が同じになる。
            OnlineSession host = Host();
            var clients = new List<OnlineSession> { Join(host), Join(host), Join(host), Join(host) };
            PumpUntil(() => clients.TrueForAll(c => c.LocalPlayer >= 0) && host.LobbyPlayerCount == 5);

            Assert.That(host.WaitingProblem, Does.Contain("4"), "個人戦の 5 人で始められる");
            Assert.That(host.LocalTeam, Is.Zero, "個人戦なのにチームがある");
            host.TeamMode = true;
            PumpUntil(() => clients.TrueForAll(c => c.TeamMode));
            // チーム対戦にしたら、2 チームに交互に入る。
            Assert.That(TeamsOf(host.Roster, 5), Is.EqualTo(new[] { 1, 2, 1, 2, 1 }));
            PumpUntil(() => TeamsOf(clients[3].Roster, 5)[4] == 1);
            Assert.That(TeamsOf(clients[3].Roster, 5), Is.EqualTo(TeamsOf(host.Roster, 5)), "クライアントの待機所のチームが違う");

            // 各自が自分のチームを選ぶ。ホストはだれでも動かせる。クライアントはほかの人を動かせない。
            clients[0].LocalTeam = 3;
            PumpUntil(() => host.Roster[1].Team == 3);
            host.SetTeamOf(4, 4);
            PumpUntil(() => clients[3].Roster[4].Team == 4);
            Assert.Throws<InvalidOperationException>(() => clients[1].SetTeamOf(0, 2));

            // 全員が同じチームでは始められない。
            for (int p = 0; p < 5; p++)
            {
                host.SetTeamOf(p, 2);
            }
            PumpUntil(() => clients[0].Roster[4].Team == 2 && clients[0].Roster[1].Team == 2);
            Assert.That(host.WaitingProblem, Is.Not.Null, "全員が同じチームで進める");
            Assert.That(clients[0].WaitingProblem, Is.Not.Null);

            // 均等に分けるボタン: 3 人と 2 人。
            host.SplitTeams(new[] { 3, 2 }, 7);
            PumpUntil(() => CountOf(TeamsOf(clients[2].Roster, 5), 1) == 3);
            int[] teams = TeamsOf(host.Roster, 5);
            Assert.That(CountOf(teams, 1), Is.EqualTo(3));
            Assert.That(CountOf(teams, 2), Is.EqualTo(2));
            Assert.That(TeamsOf(clients[2].Roster, 5), Is.EqualTo(teams));
            Assert.Throws<ArgumentException>(() => host.SplitTeams(new[] { 4, 4 }, 0), "人数と違う配分で分けた");

            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => clients.TrueForAll(c => c.State == OnlineSession.SessionState.Running));
            for (int p = 0; p < 5; p++)
            {
                Assert.That(host.World.GetState(p).Combat.Team, Is.EqualTo(teams[p]), $"ホストのワールドの {p + 1}P のチーム");
                foreach (OnlineSession client in clients)
                {
                    Assert.That(client.World.GetState(p).Combat.Team, Is.EqualTo(teams[p]), $"クライアントのワールドの {p + 1}P のチーム");
                    Assert.That(client.PlayerTeams[p], Is.EqualTo(teams[p]));
                }
            }
            host.TickLimit = 120;
            foreach (OnlineSession client in clients)
            {
                client.TickLimit = 120;
            }
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == 120 && s.Session.ConfirmedTick >= 119));
            PumpFrames(2);
            foreach (OnlineSession client in clients)
            {
                Assert.That(client.World.Checksum(), Is.EqualTo(host.World.Checksum()), "チーム対戦で不一致");
            }
            Assert.That(host.Desyncs, Is.Empty);
        }

        [Test]
        public void Spectators_WatchWithoutPlaying_AndStayInSync_AndTheirLeavingDoesNotEndTheMatch()
        {
            // 観戦の待機所（docs/19。ユーザーの要望、2026-11-02）: 観戦の人は準備完了を待たず、試合の人数に入らず、確定した入力で同じ試合を見る。
            OnlineSession host = Host();
            OnlineSession watcher = Join(host);
            OnlineSession player = Join(host);
            OnlineSession second = Join(host);
            PumpUntil(() => host.LobbyPlayerCount == 4 && second.LocalPlayer >= 0);

            watcher.LocalSpectator = true;
            PumpUntil(() => host.Roster[1].Spectator && player.Roster[1].Spectator);
            Assert.That(watcher.LocalSpectator, Is.True);
            Assert.That(host.LobbyParticipantCount, Is.EqualTo(3), "観戦の人を参加者に数えている");
            // 観戦の人を待たずに、参加する 3 人の準備完了でキャラクター選択へ。参加する人が前の番号に詰まる（観戦の人は最後）。
            host.LocalReady = true;
            player.LocalReady = true;
            second.LocalReady = true;
            PumpUntil(() => player.Phase == LobbyPhase.CharacterSelect && watcher.Phase == LobbyPhase.CharacterSelect);
            PumpUntil(() => watcher.LocalPlayer == 3 && player.LocalPlayer == 1 && second.LocalPlayer == 2);
            Assert.That(watcher.LocalSpectator, Is.True, "番号を詰めたら観戦が外れた");

            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => watcher.State == OnlineSession.SessionState.Running && second.State == OnlineSession.SessionState.Running);
            Assert.That(watcher.IsSpectating, Is.True, "観戦の人が観戦になっていない");
            Assert.That(player.IsSpectating, Is.False);
            Assert.That(host.PlayerCount, Is.EqualTo(3), "観戦の人が試合の人数に入った");
            Assert.That(watcher.PlayerCount, Is.EqualTo(3));
            Assert.That(watcher.Session, Is.Null, "観戦の人が巻き戻しのセッションを持っている");

            // 参加する人を 180 ティックで止め、観戦の人がそこまで追いつくと、同じ状態になる。
            const int ticks = 180;
            host.TickLimit = ticks;
            player.TickLimit = ticks;
            second.TickLimit = ticks;
            PumpUntil(() => watcher.World.Tick == ticks);
            Assert.That(watcher.World.Checksum(), Is.EqualTo(host.World.Checksum()), "観戦の人の試合がずれた");
            Assert.That(host.Desyncs, Is.Empty);

            // 観戦の人が抜けても、試合は続く。
            watcher.Dispose();
            _sessions.Remove(watcher);
            host.TickLimit = int.MaxValue;
            player.TickLimit = int.MaxValue;
            second.TickLimit = int.MaxValue;
            PumpUntil(() => host.Session.CurrentTick > ticks + 60 && host.LobbyPlayerCount == 3);
            Assert.That(host.State, Is.EqualTo(OnlineSession.SessionState.Running), "観戦の人が抜けたら試合が終わった");
            Assert.That(host.HasDeparted(1) || host.HasDeparted(2), Is.False, "参加している人が抜けたことになった");
        }

        [Test]
        public void Spectator_WatchesTheRematch_AndCanJoinTheNextMatchFromTheWaitingRoom()
        {
            OnlineSession host = Host();
            OnlineSession player = Join(host);
            OnlineSession watcher = Join(host);
            PumpUntil(() => watcher.LocalPlayer == 2 && host.LobbyPlayerCount == 3);
            watcher.LocalSpectator = true;
            PumpUntil(() => host.Roster[2].Spectator);
            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => watcher.IsSpectating && watcher.World.Tick > 30);

            // 再戦: 観戦の人も新しい試合を見る。
            host.RestartMatch(MatchRules.FreePlay());
            PumpUntil(() => watcher.IsSpectating && watcher.MatchNumber == host.MatchNumber && watcher.World.Tick > 30);
            Assert.That(host.PlayerCount, Is.EqualTo(2));

            // 待機所に戻ってから参加に戻ると、次の試合では 3 人で遊ぶ。
            host.ReturnToLobby(LobbyPhase.Waiting);
            PumpUntil(() => watcher.State == OnlineSession.SessionState.Lobby);
            Assert.That(watcher.IsSpectating, Is.False);
            watcher.LocalSpectator = false;
            PumpUntil(() => !host.Roster[2].Spectator);
            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => watcher.State == OnlineSession.SessionState.Running);
            Assert.That(watcher.IsSpectating, Is.False, "参加に戻ったのに観戦のまま");
            Assert.That(host.PlayerCount, Is.EqualTo(3));
        }

        [Test]
        public void TeamMode_ASpectatorJoinsATeam_AndTheHostCanSendSomeoneToWatch()
        {
            OnlineSession host = Host();
            OnlineSession first = Join(host);
            OnlineSession second = Join(host);
            PumpUntil(() => second.LocalPlayer >= 0 && host.LobbyPlayerCount == 3);
            host.TeamMode = true;
            PumpUntil(() => second.TeamMode);
            host.SetSpectatorOf(2, true);
            PumpUntil(() => second.LocalSpectator);
            Assert.That(second.Roster[2].Team, Is.Zero, "観戦の人にチームがある");
            Assert.That(host.WaitingProblem, Is.Null, "観戦の人を除いた 2 人は 2 チームに分かれている");
            // 観戦の待機所から、見出しを選んでチームに入る（LocalTeam）。
            second.LocalTeam = 4;
            PumpUntil(() => !host.Roster[2].Spectator && host.Roster[2].Team == 4);
            Assert.That(second.LocalSpectator, Is.False);
            host.SetSpectatorOf(0, true);
            Assert.That(host.Roster[0].Spectator, Is.True, "ホストが観戦の待機所に入れない");
        }

        [Test]
        public void HostCanSpectate_StillRelaysAndChecksDesyncs_AndOtherSpectatorsWatchToo()
        {
            // ホストが観戦（大会で開催者が参加者どうしの試合を見る。2026-11-03 のユーザーの要望）: 参加するクライアントの入力を中継し、
            // 自分のワールドは中継した入力で進め、参加する人のチェックサムと比べてずれを判定する。ほかの観戦の人にも確定した入力を送る。
            OnlineSession host = Host();
            OnlineSession a = Join(host);
            OnlineSession b = Join(host);
            OnlineSession watcher = Join(host);
            PumpUntil(() => host.LobbyPlayerCount == 4 && watcher.LocalPlayer >= 0);
            host.LocalSpectator = true;
            watcher.LocalSpectator = true;
            PumpUntil(() => host.Roster[0].Spectator && a.Roster[0].Spectator && host.Roster[3].Spectator);
            Assert.That(host.LobbyParticipantCount, Is.EqualTo(2));
            a.LocalReady = true;
            b.LocalReady = true;
            PumpUntil(() => a.Phase == LobbyPhase.CharacterSelect && watcher.Phase == LobbyPhase.CharacterSelect);
            // 参加する 2 人が前の番号、観戦のホストと観戦の人が後ろ。「(HOST)」はホストの番号で分かる。
            PumpUntil(() => a.LocalPlayer == 0 && b.LocalPlayer == 1 && a.HostSlot == host.HostSlot);
            Assert.That(host.HostSlot, Is.GreaterThanOrEqualTo(2), "観戦のホストが参加する人の前にいる");
            Assert.That(host.LocalSpectator, Is.True);

            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => a.State == OnlineSession.SessionState.Running && b.State == OnlineSession.SessionState.Running
                && watcher.IsSpectating);
            Assert.That(host.IsSpectating, Is.True, "ホストが観戦になっていない");
            Assert.That(host.PlayerCount, Is.EqualTo(2));

            const int ticks = 300;
            a.TickLimit = ticks;
            b.TickLimit = ticks;
            PumpUntil(() => host.World.Tick == ticks && watcher.World.Tick == ticks);
            Assert.That(host.World.Checksum(), Is.EqualTo(a.World.Checksum()), "観戦しているホストのワールドがずれた");
            Assert.That(watcher.World.Checksum(), Is.EqualTo(a.World.Checksum()), "観戦の人のワールドがずれた");
            PumpFrames(5);
            Assert.That(host.ComparedChecksums, Is.GreaterThan(0), "観戦しているホストがずれを判定していない");
            Assert.That(host.Desyncs, Is.Empty);

            // 再戦も、ホストは観戦のまま。
            host.RestartMatch(MatchRules.FreePlay());
            PumpUntil(() => a.MatchNumber == host.MatchNumber && a.State == OnlineSession.SessionState.Running && host.IsSpectating);
        }

        private static int[] TeamsOf(IReadOnlyList<LobbySlot> roster, int count)
        {
            var teams = new int[count];
            for (int p = 0; p < count; p++)
            {
                teams[p] = roster[p].Team;
            }
            return teams;
        }

        private static int CountOf(int[] values, int value)
        {
            int count = 0;
            foreach (int v in values)
            {
                count += v == value ? 1 : 0;
            }
            return count;
        }

        [Test]
        public void StartMatch_OnClient_Throws()
        {
            OnlineSession host = Host();
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer >= 0);
            Assert.Throws<InvalidOperationException>(() => client.StartMatch());
        }

        // 各プレイヤーの決まった入力（ティックとプレイヤーの番号だけで決まる）。左右の移動、ジャンプ、ワイヤーを含む。
        private static PlayerInput Scripted(int player, int tick)
        {
            int phase = (tick / 45 + player) % 4;
            float x = phase == 0 ? 1f : phase == 1 ? 0f : phase == 2 ? -1f : 0.5f;
            InputButtons buttons = InputButtons.None;
            if ((tick + player * 7) % 50 < 3)
            {
                buttons |= InputButtons.Jump;
            }
            if ((tick + player * 13) % 90 < 30)
            {
                buttons |= InputButtons.Wire;
            }
            return PlayerInput.FromAxes(x, 0f, buttons);
        }

        // ── 切断からの復帰（docs/23 T10-23 A-12）──

        // 全員を、今のいちばん先のティックから 180 ティック先まで進め、確定させてから、ホストとほかの全員のチェックサムを比べる。
        private void RunOnAndCompare(OnlineSession host, string message)
        {
            int ticks = 0;
            foreach (OnlineSession session in _sessions)
            {
                ticks = Math.Max(ticks, session.Session.CurrentTick);
            }
            ticks += 180;
            foreach (OnlineSession session in _sessions)
            {
                session.TickLimit = ticks;
            }
            PumpUntil(() => _sessions.TrueForAll(s => s.Session.CurrentTick == ticks && s.Session.ConfirmedTick >= ticks - 1), message);
            PumpFrames(2);
            foreach (OnlineSession session in _sessions)
            {
                Assert.That(session.State, Is.EqualTo(OnlineSession.SessionState.Running), message + ": 試合が終わった");
                Assert.That(session.World.Checksum(), Is.EqualTo(host.World.Checksum()), message + ": 状態がそろわない");
            }
            Assert.That(host.Desyncs, Is.Empty, message + ": 不一致が出た");
        }

        [Test]
        public void PlayerCutOff_IsRemovedForAWhile_ThenReturnsOverTheSameConnection_AndEveryoneStaysInSync()
        {
            // 通信が途切れた人（送ったものが届かない）を、ホストは 3 秒で戻れるように外し、残りの人は進み続ける。通信が戻ると、外された人は
            // 同じ接続で席を求め、確定した入力で追いついて、同じ試合に戻る。全員の状態がそろう。
            OnlineSession host = Host();
            OnlineSession stays = Join(host);
            OnlineSession cut = Join(host);
            PumpUntil(() => stays.LocalPlayer >= 0 && cut.LocalPlayer >= 0);
            int player = cut.LocalPlayer;
            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 30));

            cut.Link.SetSimulatedConditions(0, 0, 100);
            PumpUntil(() => host.HasDeparted(player) && stays.HasDeparted(player), "途切れた人が外されない");
            Assert.That(host.AwaitingRejoinSeconds(player), Is.GreaterThanOrEqualTo(0f), "戻れる人として外されていない");
            int stalledAt = stays.Session.CurrentTick;
            PumpUntil(() => stays.Session.CurrentTick > stalledAt + 60 && cut.Rejoining != OnlineSession.RejoinPhase.None,
                "残りの人が進まないか、外された人が戻ろうとしない");

            cut.Link.SetSimulatedConditions(0, 0, 0);
            PumpUntil(() => cut.Rejoining == OnlineSession.RejoinPhase.None && !host.HasDeparted(player) && !stays.HasDeparted(player),
                "外された人が戻らない");
            Assert.That(cut.State, Is.EqualTo(OnlineSession.SessionState.Running));
            Assert.That(cut.LocalPlayer, Is.EqualTo(player), "戻った席が違う");

            RunOnAndCompare(host, "戻った後");
            Assert.That(host.World.GetState(player).Combat.HasLeft, Is.False, "戻った人のキャラクターが外れたまま");
        }

        [Test]
        public void ClientLosingItsConnection_ReconnectsAndReturnsToTheSameMatch()
        {
            // 接続そのものを失った人（ケーブルが抜けた）は、つなぎ直して合言葉で同じ席を求める。ホストがまだ気づいていなくても、そこで外して
            // 戻す（前の接続は切る）。
            OnlineSession host = Host();
            OnlineSession stays = Join(host);
            OnlineSession lost = Join(host);
            PumpUntil(() => stays.LocalPlayer >= 0 && lost.LocalPlayer >= 0);
            int player = lost.LocalPlayer;
            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 60));

            lost.SimulateConnectionLoss();
            Assert.That(lost.Rejoining, Is.EqualTo(OnlineSession.RejoinPhase.Reconnecting));
            PumpUntil(() => lost.Rejoining == OnlineSession.RejoinPhase.None && !host.HasDeparted(player) && !stays.HasDeparted(player),
                "つなぎ直した人が戻らない");
            Assert.That(lost.State, Is.EqualTo(OnlineSession.SessionState.Running));
            Assert.That(lost.LocalPlayer, Is.EqualTo(player));

            RunOnAndCompare(host, "つなぎ直して戻った後");
        }

        [Test]
        public void ClientHearingNothingFromTheHost_ReconnectsByItself_AndReturns()
        {
            // ホストからの知らせだけが届かなくなった（クライアントからは届く）: クライアントは 5 秒で接続を知らせずに捨ててつなぎ直し、
            // 同じ試合に戻る（ホストは、捨てた接続をゲームを終えた人として外さない）。
            OnlineSession host = Host();
            OnlineSession deaf = Join(host);
            PumpUntil(() => deaf.LocalPlayer >= 0);
            int player = deaf.LocalPlayer;
            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 30));

            host.Link.SetSimulatedConditions(0, 0, 100);
            PumpUntil(() => deaf.Rejoining != OnlineSession.RejoinPhase.None, "ホストから何も届かないのに、つなぎ直さない");
            PumpUntil(() => host.HasDeparted(player), "捨てた接続の人を外さない");
            Assert.That(host.AwaitingRejoinSeconds(player), Is.GreaterThanOrEqualTo(0f), "捨てた接続の人を、ゲームを終えた人として外した");
            host.Link.SetSimulatedConditions(0, 0, 0);
            PumpUntil(() => deaf.Rejoining == OnlineSession.RejoinPhase.None && !host.HasDeparted(player), "つなぎ直した人が戻らない");
            RunOnAndCompare(host, "ホストから届かなくなって戻った後");
        }

        [Test]
        public void TwoPlayerMatch_HostGoesOnAlone_UntilTheCutPlayerReturns()
        {
            // 2 人の試合で相手が途切れても、ホストはすぐには終えずに 1 人で進み（戻るのを最長 60 秒待つ）、相手が戻れば続ける。
            OnlineSession host = Host();
            OnlineSession cut = Join(host);
            PumpUntil(() => cut.LocalPlayer >= 0);
            int player = cut.LocalPlayer;
            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 30));

            cut.Link.SetSimulatedConditions(0, 0, 100);
            PumpUntil(() => host.HasDeparted(player), "途切れた人が外されない");
            int aloneAt = host.Session.CurrentTick;
            PumpUntil(() => host.Session.CurrentTick > aloneAt + 120, "1 人になったホストが進まない");
            Assert.That(host.State, Is.EqualTo(OnlineSession.SessionState.Running), "1 人になってすぐ試合を終えた");

            cut.Link.SetSimulatedConditions(0, 0, 0);
            PumpUntil(() => cut.Rejoining == OnlineSession.RejoinPhase.None && !host.HasDeparted(player), "途切れた人が戻らない");
            RunOnAndCompare(host, "2 人の試合に戻った後");
        }

        [Test]
        public void PlayerWhoQuit_CannotComeBack_AndTheLastOneLeftEndsTheMatch()
        {
            // ゲームを終えた（接続を閉じた）人は今までどおり試合の終わりまで外し、席の合言葉を知っていても戻れない。
            OnlineSession host = Host();
            OnlineSession stays = Join(host);
            OnlineSession quits = Join(host);
            PumpUntil(() => stays.LocalPlayer >= 0 && quits.LocalPlayer >= 0);
            int player = quits.LocalPlayer;
            host.StartMatch();
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 30));
            quits.Dispose();
            _sessions.Remove(quits);
            PumpUntil(() => host.HasDeparted(player) && stays.HasDeparted(player));
            Assert.That(host.AwaitingRejoinSeconds(player), Is.EqualTo(-1f), "閉じた人を戻れる人として外した");
            Assert.That(stays.Session.DepartedThrough(player), Is.EqualTo(AwaySpans.Forever), "閉じた人の区間に期限がある");
        }

        private OnlineSession Host(CharacterConfig config = null)
        {
            OnlineSession host = _stage != null
                ? OnlineSession.Host(0, _stage, config ?? new CharacterConfig(), new RollbackSettings())
                : OnlineSession.Host(0, _terrain, SpawnBase, config ?? new CharacterConfig(), new RollbackSettings());
            host.ReplayStorage = new ReplayStore(System.IO.Path.Combine(_replayRoot, "host"));
            _sessions.Add(host);
            return host;
        }

        private OnlineSession Join(OnlineSession host)
        {
            OnlineSession client = _stage != null
                ? OnlineSession.Join("127.0.0.1", host.Port, _stage, new RollbackSettings())
                : OnlineSession.Join("127.0.0.1", host.Port, _terrain, SpawnBase, new RollbackSettings());
            client.ReplayStorage = new ReplayStore(System.IO.Path.Combine(_replayRoot, "client" + _sessions.Count));
            _sessions.Add(client);
            return client;
        }

        private void PumpUntil(Func<bool> done, string message)
        {
            var watch = Stopwatch.StartNew();
            while (!done())
            {
                if (watch.ElapsedMilliseconds > TimeoutMs)
                {
                    Assert.Fail(message + ": " + string.Join(" / ", _sessions.ConvertAll(s => s.Status)));
                }
                PumpFrames(1);
                Thread.Sleep(1);
            }
        }

        // 全員を1フレームずつ（1/60 秒として）進めることを、条件を満たすまで繰り返す。時間内に満たさなければ失敗。
        private void PumpUntil(Func<bool> done)
        {
            var watch = Stopwatch.StartNew();
            while (!done())
            {
                if (watch.ElapsedMilliseconds > TimeoutMs)
                {
                    Assert.Fail("時間内に終わらなかった: " + string.Join(" / ", _sessions.ConvertAll(s => s.Status)));
                }
                PumpFrames(1);
                Thread.Sleep(1);
            }
        }

        private void PumpFrames(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                foreach (OnlineSession session in _sessions)
                {
                    OnlineSession current = session;
                    current.Update(FrameSeconds, tick => _input(current.LocalPlayer, tick));
                }
            }
        }
    }
}
