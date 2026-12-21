using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Threading;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Items;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Rollback;
using Airerage.Core.Simulation;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Profile;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Airerage.Net.Tests
{
    /// <summary>
    /// ランク戦（docs/23_quality_up_plan.md T10-25。O-3）を、本当の通信（127.0.0.1）で動かす: ホストが決めた順位から全員が同じ増減を計算すること、
    /// 途中で抜けた人が最下位になること、ずれた試合・ホストが抜けた試合ではレートが動かないこと、待機所の決まりと、プロフィールへの保存。
    /// </summary>
    public sealed class RankedSessionTests
    {
        private const int TimeoutMs = 20000;

        private readonly List<OnlineSession> _sessions = new List<OnlineSession>();
        private readonly List<RankedKeeper> _keepers = new List<RankedKeeper>();
        private readonly List<RewardNotice> _notices = new List<RewardNotice>();
        private OnlineStage _stage;
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "airerage-ranked-" + Guid.NewGuid().ToString("N"));
            // プレイヤー 1（2 人目）の出現位置に、コインと拠点が重なっている: 何も押さなければ 2 人目が勝つ。
            BoxTerrain floor = new BoxTerrain().AddBox(-16f, -1f, 16f, 0f, true);
            CoinSpawnPoint[] coins = { new CoinSpawnPoint(new System.Numerics.Vector2(6f, 1f), 5) };
            BankSpot[] banks = { new BankSpot(new System.Numerics.Vector2(6f, 1.5f), true) };
            Vector3[] spawns = { new Vector3(-6f, 1f, 0f), new Vector3(6f, 1f, 0f), new Vector3(0f, 1f, 0f), new Vector3(-12f, 1f, 0f) };
            _stage = new OnlineStage(floor, spawns, new StageBounds(-20f, -10f, 20f, 14f), new StageZone[0], coins, banks);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (OnlineSession session in _sessions)
            {
                session.Dispose();
            }
            _sessions.Clear();
            _keepers.Clear();
            _notices.Clear();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }

        private static MatchRules ShortMatch()
        {
            return new MatchRules { CountdownTicks = 10, DurationTicks = 90, OvertimeTicks = 0, RespawnDelayTicks = 0, Seed = 5 };
        }

        [Test]
        public void EveryoneGetsTheSameResult_FromTheHostsPlaces()
        {
            OnlineSession host = Host();
            OnlineSession second = Join(host);
            PumpUntil(() => second.LocalPlayer == 1);
            OnlineSession third = Join(host);
            PumpUntil(() => third.LocalPlayer == 2);
            host.LocalRank = new RankInfo(1200, 30);
            second.LocalRank = new RankInfo(1000, 3);
            third.LocalRank = new RankInfo(900, 12);
            host.Ranked = true;
            PumpUntil(() => third.Ranked && third.Roster[0].Rank.Rating == 1200 && third.Roster[1].Rank.Rating == 1000 && host.Roster[2].Rank.Rating == 900);

            host.StartMatch(ShortMatch());
            PumpUntil(() => _sessions.TrueForAll(s => s.RankedResult != null));
            Assert.That(host.RankedResult.Valid, Is.True);
            Assert.That(host.RankedResult.Places[1], Is.EqualTo(1), "コインを確定した 2 人目が 1 位でない");
            Assert.That(host.RankedResult.Before, Is.EqualTo(new[] { 1200, 1000, 900 }));
            Assert.That(host.RankedResult.Deltas[1], Is.GreaterThan(0));
            Assert.That(host.RankedResult.Deltas[0], Is.LessThan(0));
            foreach (OnlineSession client in new[] { second, third })
            {
                Assert.That(client.RankedResult.Places, Is.EqualTo(host.RankedResult.Places), "順位が人によって違う");
                Assert.That(client.RankedResult.Deltas, Is.EqualTo(host.RankedResult.Deltas), "増減が人によって違う");
            }
            // すぐに再戦しても、試合の後のレートから始まる。
            Assert.That(host.Desyncs, Is.Empty);
            host.RestartMatch(ShortMatch());
            PumpUntil(() => _sessions.TrueForAll(s => s.MatchNumber == host.MatchNumber && s.State == OnlineSession.SessionState.Running && s.RankedMatch));
            Assert.That(third.PlayerRanks[1].Rating, Is.EqualTo(1000 + host.PlayerRanks[1].Rating - 1000));
            Assert.That(third.PlayerRanks[1].Rating, Is.GreaterThan(1000), "再戦が前の試合の前のレートで始まった");
            Assert.That(third.PlayerRanks[1].Matches, Is.EqualTo(4));
            Assert.That(third.RankedResult, Is.Null, "再戦に前の試合の結果が残っている");
        }

        [Test]
        public void RankedRooms_UseFixedRules_NoTeams_AndUpToFourPlayers()
        {
            OnlineSession host = Host();
            var rules = new LobbyRules(2, CustomRules.Standard);
            host.Rules = rules;
            host.Items = new LobbyItems(ItemMode.ItemDrop, 2, 2, host.Items.Pool);
            host.TeamMode = true;
            host.Ranked = true;
            Assert.That(host.TeamMode, Is.False, "ランク戦とチーム対戦が同時になった");
            Assert.That(host.Items.Mode, Is.EqualTo(ItemMode.Default), "ランク戦にアイテムが出る");
            Assert.That(host.Rules, Is.EqualTo(LobbyRules.Standard), "ランク戦が STANDARD のルールでない");
            host.Ranked = false;
            Assert.That(host.Rules, Is.EqualTo(rules), "ランク戦をやめても前のルールに戻らない");
            Assert.That(host.Items.Mode, Is.EqualTo(ItemMode.ItemDrop), "ランク戦をやめても前のアイテムに戻らない");
            host.Ranked = true;
            host.TeamMode = true;
            Assert.That(host.Ranked, Is.False, "チーム対戦にしてもランク戦のまま");

            host.TeamMode = false;
            host.Ranked = true;
            for (int i = 1; i < 5; i++)
            {
                Join(host);
            }
            PumpUntil(() => host.LobbyPlayerCount == 5);
            Assert.That(host.WaitingProblem, Is.Not.Null, "5 人のランク戦に進める");
            Assert.Throws<InvalidOperationException>(() => _sessions[1].Ranked = true, "ホストでない人がランク戦にできる");
        }

        [Test]
        public void PlayerLeavingMidMatch_IsLast_AndTheProfilesAreWritten()
        {
            OnlineSession host = Host();
            OnlineSession leaves = Join(host);
            PumpUntil(() => leaves.LocalPlayer == 1);
            OnlineSession stays = Join(host);
            PumpUntil(() => stays.LocalPlayer == 2);
            ProfileStore hostStore = Keep(host, "host");
            ProfileStore leaverStore = Keep(leaves, "leaver");
            ProfileStore stayStore = Keep(stays, "stays");
            host.Ranked = true;
            PumpUntil(() => stays.Ranked && stays.Roster[1].Rank.Known);

            host.StartMatch(ShortMatch());
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 15));
            Assert.That(leaverStore.Load().Ranked.PendingDelta, Is.LessThan(0), "始まったときに、途中でやめたときの増減を控えていない");
            _keepers[1].Leave();
            leaves.Dispose();
            _sessions.Remove(leaves);
            RankedRecord left = leaverStore.Load().Ranked;
            Assert.That(left.Rating, Is.LessThan(RatingRules.Initial), "途中で抜けてもレートが下がらない");
            Assert.That(left.Matches, Is.EqualTo(1));
            Assert.That(left.PendingOwner, Is.Empty);

            PumpUntil(() => _sessions.TrueForAll(s => s.RankedResult != null));
            Assert.That(host.RankedResult.Valid, Is.True);
            Assert.That(host.RankedResult.Places[1], Is.EqualTo(3), "抜けた人が最下位でない（コインは確定していた）");
            Assert.That(stays.RankedResult.Deltas, Is.EqualTo(host.RankedResult.Deltas));
            Assert.That(host.RankedResult.Deltas[0], Is.GreaterThanOrEqualTo(0));
            Assert.That(hostStore.Load().Ranked.Rating, Is.EqualTo(RatingRules.Initial + host.RankedResult.Deltas[0]), "ホストのレートを保存していない");
            Assert.That(stayStore.Load().Ranked.Rating, Is.EqualTo(RatingRules.Initial + host.RankedResult.Deltas[2]), "残った人のレートを保存していない");
            Assert.That(stayStore.Load().Ranked.PendingOwner, Is.Empty);
        }

        [Test]
        public void LastRivalLeaving_IsAWinForTheHost_AndALeavingHostChangesNothing()
        {
            OnlineSession host = Host();
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer == 1);
            ProfileStore hostStore = Keep(host, "host");
            host.Ranked = true;
            PumpUntil(() => client.Ranked && client.Roster[0].Rank.Known);
            host.StartMatch(new MatchRules { CountdownTicks = 10, DurationTicks = 6000 });
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 20));
            client.Dispose();
            _sessions.Remove(client);
            PumpUntil(() => host.State == OnlineSession.SessionState.Ended);
            Assert.That(host.RankedResult, Is.Not.Null, "1 人だけ残ったのに結果を決めない");
            Assert.That(host.RankedResult.Places, Is.EqualTo(new[] { 1, 2 }));
            RankedRecord won = hostStore.Load().Ranked;
            Assert.That(won.Rating, Is.GreaterThan(RatingRules.Initial));
            Assert.That(won.Wins, Is.EqualTo(1));
            Assert.That(_notices.Count, Is.EqualTo(1), "結果の画面を出さずに勝ったのに、知らせがない");
            Assert.That(_notices[0].Points, Is.EqualTo(won.Rating - RatingRules.Initial));

            // ホストが抜けた: 結果を決める人がいないので、残った人のレートは動かさない【仮】。
            _sessions.Clear();
            _keepers.Clear();
            host.Dispose();
            host = Host();
            client = Join(host);
            PumpUntil(() => client.LocalPlayer == 1);
            ProfileStore clientStore = Keep(client, "client");
            host.Ranked = true;
            PumpUntil(() => client.Ranked && host.Roster[1].Rank.Known);
            host.StartMatch(new MatchRules { CountdownTicks = 10, DurationTicks = 6000 });
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 20));
            Assert.That(clientStore.Load().Ranked.PendingOwner, Is.Not.Empty);
            host.Dispose();
            _sessions.Remove(host);
            PumpUntil(() => client.State == OnlineSession.SessionState.Ended);
            PumpFrames(1);
            RankedRecord kept = clientStore.Load().Ranked;
            Assert.That(kept.Rating, Is.EqualTo(RatingRules.Initial), "ホストが抜けただけでレートが動いた");
            Assert.That(kept.PendingOwner, Is.Empty, "控えが残っている（次に開いたときに下がってしまう）");
        }

        [Test]
        public void AMatchThatDesynced_MovesNobodysRating()
        {
            // ホストはずれを見つけるとエラーのログを残す（このテストではわざとずらす）。
            LogAssert.ignoreFailingMessages = true;
            OnlineSession host = Host();
            OnlineSession client = Join(host);
            PumpUntil(() => client.LocalPlayer == 1);
            ProfileStore clientStore = Keep(client, "client");
            host.Ranked = true;
            PumpUntil(() => client.Ranked);
            MatchRules rules = ShortMatch();
            rules.DurationTicks = 240;
            host.StartMatch(rules);
            PumpUntil(() => _sessions.TrueForAll(s => s.State == OnlineSession.SessionState.Running && s.Session.CurrentTick > 30));
            // クライアントの状態だけを書き換える（改造や不具合の代わり）。
            CharacterState cheated = client.World.GetState(1);
            cheated.Coins.Banked += 500;
            client.World.SetState(1, cheated);

            PumpUntil(() => host.RankedResult != null && client.RankedResult != null);
            Assert.That(host.Desyncs, Is.Not.Empty, "前提: ずれを見つける");
            Assert.That(host.RankedResult.Valid, Is.False);
            Assert.That(client.RankedResult.Valid, Is.False);
            Assert.That(client.RankedResult.Deltas, Is.EqualTo(new[] { 0, 0 }));
            RankedRecord record = clientStore.Load().Ranked;
            Assert.That(record.Rating, Is.EqualTo(RatingRules.Initial));
            Assert.That(record.Matches, Is.EqualTo(0), "無効の試合を数えた");
            Assert.That(record.PendingOwner, Is.Empty);
        }

        private OnlineSession Host()
        {
            OnlineSession host = OnlineSession.Host(0, _stage, new CharacterConfig(), new RollbackSettings());
            host.ReplayStorage = new ReplayStore(Path.Combine(_root, "replay" + _sessions.Count));
            _sessions.Add(host);
            return host;
        }

        private OnlineSession Join(OnlineSession host)
        {
            OnlineSession client = OnlineSession.Join("127.0.0.1", host.Port, _stage, new RollbackSettings());
            client.ReplayStorage = new ReplayStore(Path.Combine(_root, "replay" + _sessions.Count));
            _sessions.Add(client);
            return client;
        }

        // session の人のレートを、一時的なプロフィールで守る。
        private ProfileStore Keep(OnlineSession session, string folder)
        {
            var store = new ProfileStore(Path.Combine(_root, folder));
            _keepers.Add(new RankedKeeper(session, store, null, null, _notices.Add));
            return store;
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
                foreach (OnlineSession session in _sessions.ToArray())
                {
                    session.Update(1f / 60f, tick => default);
                }
                foreach (RankedKeeper keeper in _keepers)
                {
                    keeper.Update();
                }
            }
        }
    }
}
