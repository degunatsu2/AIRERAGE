using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Rollback;
using Airerage.Core.Simulation;
using Airerage.Core.Tests.Support;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Social;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Net.Tests
{
    /// <summary>
    /// ピン・エモート・定型文と再戦の投票（docs/23 T10-21）を、本当の通信（127.0.0.1）を通して確かめる。どれも入力とは別の知らせで、
    /// 試合の状態（チェックサム）には触れない。
    /// </summary>
    public sealed class SessionCommsTests
    {
        private const int TimeoutMs = 20000;
        private const float FrameSeconds = 1f / 60f;
        private static readonly System.Numerics.Vector3 SpawnBase = new System.Numerics.Vector3(0f, 1f, 0f);

        private readonly List<OnlineSession> _sessions = new List<OnlineSession>();
        private BoxTerrain _terrain;
        private string _replayRoot;

        [SetUp]
        public void SetUp()
        {
            _terrain = TestArenas.Playground();
            _replayRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "airerage-comms-" + Guid.NewGuid().ToString("N"));
            PlayerPrefs.DeleteKey(CommsSettings.ShowOthersKey);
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
            PlayerPrefs.DeleteKey(CommsSettings.ShowOthersKey);
        }

        [Test]
        public void ChatAndEmotes_ReachEveryone_WithTheSenderSetByTheHost()
        {
            OnlineSession host = Host();
            OnlineSession first = Join(host);
            OnlineSession second = Join(host);
            PumpUntil(() => first.LocalPlayer >= 0 && second.LocalPlayer >= 0 && host.LobbyPlayerCount == 3);
            Assert.That(first.CommsAvailable, Is.True);

            Assert.That(first.SendChat(ChatPhrase.OneMore), Is.True);
            PumpUntil(() => Has(host, CommsKind.Chat, first.LocalPlayer) && Has(second, CommsKind.Chat, first.LocalPlayer));
            Assert.That(Count(first, CommsKind.Chat, first.LocalPlayer), Is.EqualTo(1), "送った人に 2 回届いた");
            SocialEvent chat = Last(second, CommsKind.Chat);
            Assert.That(chat.Id, Is.EqualTo((byte)ChatPhrase.OneMore));
            Assert.That(chat.FromMatch, Is.False, "待機所の定型文が試合のものになった");

            Assert.That(host.SendEmote(EmoteId.Nice), Is.True);
            PumpUntil(() => Has(first, CommsKind.Emote, host.LocalPlayer) && Has(second, CommsKind.Emote, host.LocalPlayer));

            // 送った人の番号を偽っても、ホストが本当の番号に付け直す。
            first.Link.Send(0, NetMessages.Comm(7, (byte)CommsKind.Emote, (byte)EmoteId.Thanks, 0, true, 0f, 0f), reliable: true);
            PumpUntil(() => Has(second, CommsKind.Emote, first.LocalPlayer));
            Assert.That(Count(second, CommsKind.Emote, 7), Is.Zero, "偽りの番号のまま届いた");
            Assert.That(Last(second, CommsKind.Emote).FromMatch, Is.False, "待機所から送ったのに、試合から送ったことになった");

            // 壊れた番号（ない定型文）は捨てる。
            first.Link.Send(0, NetMessages.Comm(first.LocalPlayer, (byte)CommsKind.Chat, 200, 0, false, 0f, 0f), reliable: true);
            PumpFrames(30);
            Assert.That(Count(second, CommsKind.Chat, first.LocalPlayer), Is.EqualTo(1), "ない定型文を中継した");
        }

        [Test]
        public void Comms_AreRateLimited_ByTheSender_AndByTheHost()
        {
            OnlineSession host = Host();
            OnlineSession first = Join(host);
            OnlineSession second = Join(host);
            PumpUntil(() => first.LocalPlayer >= 0 && second.LocalPlayer >= 0 && host.LobbyPlayerCount == 3);

            Assert.That(first.SendChat(ChatPhrase.Hi), Is.True);
            Assert.That(first.SendChat(ChatPhrase.Hi), Is.False, "続けて送れた");
            Assert.That(first.CanSendComms(CommsKind.Chat), Is.False);
            PumpFrames(70);
            Assert.That(first.CanSendComms(CommsKind.Chat), Is.True, "1 秒たっても送れない");

            // 手もとの制限を通らずに 10 回続けて送っても（改造したクライアント）、ホストは少ししか中継しない。
            for (int i = 0; i < 10; i++)
            {
                first.Link.Send(0, NetMessages.Comm(first.LocalPlayer, (byte)CommsKind.Chat, (byte)ChatPhrase.Wait, 0, false, 0f, 0f), reliable: true);
            }
            PumpFrames(60);
            int relayed = 0;
            foreach (SocialEvent e in second.CommsEvents)
            {
                relayed += e.Kind == CommsKind.Chat && e.Id == (byte)ChatPhrase.Wait ? 1 : 0;
            }
            Assert.That(relayed, Is.InRange(1, 2), "速すぎる定型文を中継した");
        }

        [Test]
        public void Pings_ReachOnlyTeammates_AndNotInFreeForAll()
        {
            OnlineSession host = Host();
            var clients = new List<OnlineSession> { Join(host), Join(host), Join(host) };
            PumpUntil(() => clients.TrueForAll(c => c.LocalPlayer >= 0) && host.LobbyPlayerCount == 4);

            // 個人戦ではピンを送れない（手もとでも、ホストでも止める）。
            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => clients.TrueForAll(c => c.State == OnlineSession.SessionState.Running));
            Assert.That(clients[0].CanPing, Is.False, "個人戦でピンを送れる");
            Assert.That(clients[0].SendPing(PingKind.Here, Vector2.zero), Is.False);
            clients[0].Link.Send(0, NetMessages.Comm(clients[0].LocalPlayer, (byte)CommsKind.Ping, 0, host.MatchNumber, true, 0f, 0f), reliable: true);
            PumpFrames(30);
            foreach (OnlineSession session in _sessions)
            {
                Assert.That(Count(session, CommsKind.Ping, clients[0].LocalPlayer), Is.Zero, "個人戦のピンを中継した");
            }

            // チーム対戦: 同じチームの味方だけに届く。
            host.ReturnToLobby(LobbyPhase.Waiting);
            PumpUntil(() => clients.TrueForAll(c => c.State == OnlineSession.SessionState.Lobby));
            host.TeamMode = true;
            PumpUntil(() => clients.TrueForAll(c => c.TeamMode && c.LocalTeam != 0));
            host.StartMatch(MatchRules.FreePlay());
            PumpUntil(() => clients.TrueForAll(c => c.State == OnlineSession.SessionState.Running && c.MatchNumber == host.MatchNumber));
            OnlineSession sender = clients[0];
            int team = host.World.GetState(sender.LocalPlayer).Combat.Team;
            Assert.That(sender.CanPing, Is.True, "チーム対戦でピンを送れない");
            Assert.That(sender.SendPing(PingKind.Coin, new Vector2(3f, 4f)), Is.True);
            PumpFrames(40);
            foreach (OnlineSession session in _sessions)
            {
                if (session == sender)
                {
                    Assert.That(Count(session, CommsKind.Ping, sender.LocalPlayer), Is.EqualTo(1), "自分のピンが出ない");
                    continue;
                }
                bool mate = host.World.GetState(session.LocalPlayer).Combat.Team == team;
                Assert.That(Count(session, CommsKind.Ping, sender.LocalPlayer), Is.EqualTo(mate ? 1 : 0),
                    $"{session.LocalPlayer + 1}P（{(mate ? "味方" : "敵")}）へのピン");
                if (mate)
                {
                    SocialEvent ping = Last(session, CommsKind.Ping);
                    Assert.That(ping.Position, Is.EqualTo(new Vector2(3f, 4f)));
                    Assert.That(ping.FromMatch, Is.True);
                }
            }
            // ピンは試合に触れない。
            PumpFrames(30);
            Assert.That(host.Desyncs, Is.Empty);
        }

        [Test]
        public void RematchVote_CountsDown_WhenEveryoneVoted_AndCancelling_Stops_It()
        {
            OnlineSession host = Host();
            OnlineSession first = Join(host);
            OnlineSession second = Join(host);
            PumpUntil(() => first.LocalPlayer >= 0 && second.LocalPlayer >= 0 && host.LobbyPlayerCount == 3);
            var rules = new MatchRules { CountdownTicks = 10, DurationTicks = 60, OvertimeTicks = 0 };
            host.StartMatch(rules);
            PumpUntil(() => _sessions.TrueForAll(s => s.World != null && s.World.Phase == MatchPhase.Finished));
            PumpUntil(() => first.RematchVoters == 2 && second.RematchVoters == 2);
            Assert.That(host.CanVoteRematch, Is.False, "ホストが投票できる（ホストは REMATCH を選ぶ）");
            Assert.That(first.CanVoteRematch, Is.True);

            Assert.That(first.VoteRematch(true), Is.True);
            PumpUntil(() => host.RematchVotes == 1 && second.HasVotedRematch(first.LocalPlayer));
            Assert.That(host.RematchCountdown, Is.LessThan(0f), "1 人だけでカウントダウンが始まった");

            Assert.That(second.VoteRematch(true), Is.True);
            PumpUntil(() => first.RematchCountdown >= 0f);
            Assert.That(host.RematchAgreed, Is.False, "すぐに決まった");

            // カウントダウンの途中で取り消すと止まる。
            PumpFrames(20);
            Assert.That(second.VoteRematch(false), Is.True);
            PumpUntil(() => host.RematchCountdown < 0f && first.RematchCountdown < 0f);
            Assert.That(host.RematchAgreed, Is.False);

            // もう一度そろえると、3 秒のカウントダウンの後に決まる。
            PumpFrames(20);
            Assert.That(second.VoteRematch(true), Is.True);
            var frames = 0;
            PumpUntil(() =>
            {
                frames++;
                return host.RematchAgreed;
            });
            Assert.That(frames * FrameSeconds, Is.GreaterThan(OnlineSession.RematchCountdownSeconds - 0.2f), "カウントダウンが短い");

            // 再戦が始まると、投票は消える。
            host.RestartMatch(rules);
            PumpUntil(() => first.MatchNumber == host.MatchNumber && second.MatchNumber == host.MatchNumber);
            Assert.That(host.RematchAgreed, Is.False);
            Assert.That(first.LocalVotedRematch, Is.False);
            Assert.That(host.RematchVotes, Is.Zero);
            Assert.That(first.RematchVoters, Is.Zero, "前の試合の投票が残った");
            Assert.That(host.Desyncs, Is.Empty);
        }

        [Test]
        public void RematchVote_IsDroppedWhenSomeoneLeaves()
        {
            OnlineSession host = Host();
            OnlineSession first = Join(host);
            OnlineSession second = Join(host);
            OnlineSession third = Join(host);
            PumpUntil(() => third.LocalPlayer >= 0 && host.LobbyPlayerCount == 4);
            var rules = new MatchRules { CountdownTicks = 10, DurationTicks = 60, OvertimeTicks = 0 };
            host.StartMatch(rules);
            PumpUntil(() => _sessions.TrueForAll(s => s.World != null && s.World.Phase == MatchPhase.Finished));
            PumpUntil(() => first.RematchVoters == 3);
            first.VoteRematch(true);
            second.VoteRematch(true);
            PumpUntil(() => host.RematchVotes == 2);

            // 投票していない人が抜けると、残りの全員がそろったことになる（抜けた人は数えない）。
            third.Dispose();
            _sessions.Remove(third);
            PumpUntil(() => host.RematchVoters == 2 && host.RematchCountdown >= 0f);
        }

        private static bool Has(OnlineSession session, CommsKind kind, int player)
        {
            return Count(session, kind, player) > 0;
        }

        private static int Count(OnlineSession session, CommsKind kind, int player)
        {
            int count = 0;
            foreach (SocialEvent e in session.CommsEvents)
            {
                count += e.Kind == kind && e.Player == player ? 1 : 0;
            }
            return count;
        }

        private static SocialEvent Last(OnlineSession session, CommsKind kind)
        {
            for (int i = session.CommsEvents.Count - 1; i >= 0; i--)
            {
                if (session.CommsEvents[i].Kind == kind)
                {
                    return session.CommsEvents[i];
                }
            }
            Assert.Fail($"{kind} が届いていない");
            return default;
        }

        private static PlayerInput Idle(int player, int tick)
        {
            return PlayerInput.FromAxes((tick / 30 + player) % 2 == 0 ? 0.5f : -0.5f, 0f, InputButtons.None);
        }

        private OnlineSession Host()
        {
            OnlineSession host = OnlineSession.Host(0, _terrain, SpawnBase, new CharacterConfig(), new RollbackSettings());
            host.ReplayStorage = new ReplayStore(System.IO.Path.Combine(_replayRoot, "host"));
            _sessions.Add(host);
            return host;
        }

        private OnlineSession Join(OnlineSession host)
        {
            OnlineSession client = OnlineSession.Join("127.0.0.1", host.Port, _terrain, SpawnBase, new RollbackSettings());
            client.ReplayStorage = new ReplayStore(System.IO.Path.Combine(_replayRoot, "client" + _sessions.Count));
            _sessions.Add(client);
            return client;
        }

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
                    current.Update(FrameSeconds, tick => Idle(current.LocalPlayer, tick));
                }
            }
        }
    }
}
