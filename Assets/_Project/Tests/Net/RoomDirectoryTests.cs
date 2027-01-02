using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Airerage.Net.Tests
{
    /// <summary>
    /// 公開の部屋の一覧（docs/23 T10-24。O-1・O-2）: 部屋のデータの読み書き、一覧の並べ方と QUICK MATCH で入ってみる部屋、ホストの部屋を
    /// 一覧に載せておく PublicRoom（載せる・載せ直しは 2 秒に 1 回まで・10 秒ごとに生きている知らせ・やめたら外す・失敗したら間を空けて
    /// やり直す・続けて失敗したら載せ直す・ゲームを終えるときは外す求めだけ送る）。サービスには問い合わせない（偽物の一覧）。
    /// </summary>
    public class RoomDirectoryTests
    {
        private const string Version = "0123456789abcdef";

        private static RoomListing Room(string id, string code, int people, RoomStage stage = RoomStage.Waiting, bool team = false,
            string version = Version, long created = 100, string host = "HOST")
        {
            return new RoomListing(id, host, code, version, people, team, stage, 0, 0, created);
        }

        // 偽物の一覧（求めを記録する。Opening を渡すと、載せる求めはそれが終わるまで終わらない）。
        private sealed class FakeDirectory : IRoomDirectory
        {
            public readonly List<string> Calls = new List<string>();
            public readonly List<RoomListing> Sent = new List<RoomListing>();
            public TaskCompletionSource<string> Opening;
            public int FailNext;
            private int _next = 1;

            public Task<string> OpenAsync(RoomListing listing)
            {
                Record("open", listing);
                if (TakeFailure())
                {
                    return Task.FromException<string>(new InvalidOperationException("open failed"));
                }
                return Opening != null ? Opening.Task : Task.FromResult("lobby" + _next++);
            }

            public Task UpdateAsync(string id, RoomListing listing)
            {
                Record("update " + id, listing);
                return TakeFailure() ? Task.FromException(new InvalidOperationException("update failed")) : Task.CompletedTask;
            }

            public Task HeartbeatAsync(string id)
            {
                Record("heartbeat " + id, default);
                return TakeFailure() ? Task.FromException(new InvalidOperationException("heartbeat failed")) : Task.CompletedTask;
            }

            public Task CloseAsync(string id)
            {
                Record("close " + id, default);
                return Task.CompletedTask;
            }

            public Task<IReadOnlyList<RoomListing>> FindAsync(string version)
            {
                return Task.FromResult<IReadOnlyList<RoomListing>>(new List<RoomListing>());
            }

            public int Count(string call)
            {
                lock (Calls)
                {
                    return Calls.FindAll(c => c == call).Count;
                }
            }

            private void Record(string call, RoomListing listing)
            {
                lock (Calls)
                {
                    Calls.Add(call);
                    Sent.Add(listing);
                }
            }

            private bool TakeFailure()
            {
                if (FailNext <= 0)
                {
                    return false;
                }
                FailNext--;
                return true;
            }
        }

        [Test]
        public void Codec_RoundTripsTheListing()
        {
            RoomListing room = new RoomListing(string.Empty, "MIKA", "AB12CD", Version, 3, true, RoomStage.Selecting, 2, 1, 0);
            Dictionary<string, string> data = RoomListingCodec.ToData(room);
            var created = new DateTime(2026, 12, 17, 3, 4, 5, DateTimeKind.Utc);
            Assert.That(RoomListingCodec.TryRead("lobby1", "MIKA", created, data, out RoomListing read), Is.True);
            Assert.That(read.Id, Is.EqualTo("lobby1"));
            Assert.That(read.HostName, Is.EqualTo("MIKA"));
            Assert.That(read.JoinCode, Is.EqualTo("AB12CD"));
            Assert.That(read.Version, Is.EqualTo(Version));
            Assert.That(read.People, Is.EqualTo(3));
            Assert.That(read.TeamMode, Is.True);
            Assert.That(read.Stage, Is.EqualTo(RoomStage.Selecting));
            Assert.That(read.RulesPreset, Is.EqualTo(2));
            Assert.That(read.ItemMode, Is.EqualTo(1));
            Assert.That(read.CreatedTicks, Is.EqualTo(created.Ticks));
            Assert.That(read.SameContent(room), Is.True, "中身が同じなのに違うとみなす");
            Assert.That(read.Ranked, Is.False);
            Assert.That(data.Count, Is.LessThanOrEqualTo(20), "一覧のサービスの部屋のデータは 20 個まで");

            // ランク戦の部屋（O-3。docs/23 6.25）。
            RoomListing ranked = new RoomListing(string.Empty, "MIKA", "AB12CD", Version, 3, false, RoomStage.Waiting, 0, 0, 0, ranked: true);
            Assert.That(RoomListingCodec.TryRead("lobby2", "MIKA", created, RoomListingCodec.ToData(ranked), out RoomListing readRanked), Is.True);
            Assert.That(readRanked.Ranked, Is.True, "ランク戦の印が一覧に載らない");
            Assert.That(readRanked.SameContent(room), Is.False);
        }

        [Test]
        public void Codec_RejectsBrokenRooms_AndFixesNamesAndCodes()
        {
            Dictionary<string, string> good = RoomListingCodec.ToData(Room(string.Empty, "AB12CD", 2));
            DateTime now = DateTime.UtcNow;

            Assert.That(RoomListingCodec.TryRead(string.Empty, "A", now, good, out _), Is.False, "ID のない部屋を読んだ");
            Assert.That(RoomListingCodec.TryRead("x", "A", now, null, out _), Is.False, "データのない部屋を読んだ");
            foreach (string key in new[] { RoomListingCodec.CodeKey, RoomListingCodec.VersionKey, RoomListingCodec.StageKey,
                         RoomListingCodec.PeopleKey, RoomListingCodec.TeamKey })
            {
                var broken = new Dictionary<string, string>(good);
                broken.Remove(key);
                Assert.That(RoomListingCodec.TryRead("x", "A", now, broken, out _), Is.False, $"{key} のない部屋を読んだ");
            }
            var unknownStage = new Dictionary<string, string>(good) { [RoomListingCodec.StageKey] = "7" };
            Assert.That(RoomListingCodec.TryRead("x", "A", now, unknownStage, out _), Is.False, "知らない段階の部屋を読んだ");
            var badPeople = new Dictionary<string, string>(good) { [RoomListingCodec.PeopleKey] = "lots" };
            Assert.That(RoomListingCodec.TryRead("x", "A", now, badPeople, out _), Is.False, "人数の読めない部屋を読んだ");

            // 参加コードは大文字にそろえ、名前のないホストは PLAYER。
            var messy = new Dictionary<string, string>(good) { [RoomListingCodec.CodeKey] = "ab-12cd" };
            Assert.That(RoomListingCodec.TryRead("x", "  ", now, messy, out RoomListing read), Is.True);
            Assert.That(read.JoinCode, Is.EqualTo("AB12CD"));
            Assert.That(read.HostName, Is.EqualTo(RoomListing.UnnamedHost));
            Assert.That(RoomListing.DisplayName(string.Empty), Is.EqualTo(RoomListing.UnnamedHost));
        }

        [Test]
        public void ForList_KeepsOpenRoomsOfThisVersion_ReadyRoomsFirst()
        {
            var rooms = new List<RoomListing>
            {
                Room("a", "AAAA11", 2, RoomStage.InMatch),
                Room("b", "BBBB22", 1, created: 50),
                Room("c", "CCCC33", 3),
                Room("d", "DDDD44", 1, created: 10),
                Room("e", "EEEE55", 2, RoomStage.Selecting),
                Room("old", "FFFF66", 2, version: "ffffffffffffffff"),
                Room("full", "GGGG77", RoomListing.Capacity, team: true),
                Room("dup", "CCCC33", 1),
                Room("mine", "HHHH88", 2),
            };
            List<RoomListing> list = RoomPicker.ForList(rooms, Version, "mine");
            Assert.That(list.ConvertAll(r => r.Id), Is.EqualTo(new[] { "c", "d", "b", "e", "a" }),
                "待機所 → 選択中 → 試合中、人の多い順、古い順に並ばない（ほかの版・満員・同じコード・自分の部屋は除く）");
            Assert.That(RoomPicker.ForList(null, Version), Is.Empty);
        }

        [Test]
        public void ForQuickMatch_SkipsRoomsWhoseMatchIsFull()
        {
            var rooms = new List<RoomListing>
            {
                Room("solo4", "AAAA11", 4),
                Room("team4", "BBBB22", 4, team: true),
                Room("solo3", "CCCC33", 3),
                Room("solo1", "DDDD44", 1),
                Room("solo2", "EEEE55", 2),
            };
            List<RoomListing> picked = RoomPicker.ForQuickMatch(rooms, Version, 3);
            Assert.That(picked.ConvertAll(r => r.Id), Is.EqualTo(new[] { "team4", "solo3", "solo2" }),
                "個人戦で 4 人そろった部屋を選んだか、人の多い順に 3 つ選ばない");
        }

        [Test]
        public void PublicRoom_Opens_ThrottlesUpdates_SendsHeartbeats_AndCloses()
        {
            var directory = new FakeDirectory();
            var room = new PublicRoom(directory);
            RoomListing want = Room(string.Empty, "AB12CD", 1);

            room.Update(0.016f, want);
            Assert.That(directory.Calls, Is.EqualTo(new[] { "open" }));
            Assert.That(room.IsListed, Is.True);
            Assert.That(room.Id, Is.EqualTo("lobby1"));
            Assert.That(room.Listed.JoinCode, Is.EqualTo("AB12CD"));

            // 中身が変わっても、載せ直しは 2 秒に 1 回まで。
            RoomListing two = Room(string.Empty, "AB12CD", 2);
            room.Update(1f, two);
            Assert.That(directory.Count("update lobby1"), Is.Zero, "2 秒たつ前に載せ直した");
            room.Update(1.1f, two);
            Assert.That(directory.Count("update lobby1"), Is.EqualTo(1), "2 秒たっても載せ直さない");
            Assert.That(room.Listed.People, Is.EqualTo(2));
            room.Update(5f, two);
            Assert.That(directory.Count("update lobby1"), Is.EqualTo(1), "変わっていないのに載せ直した");

            // 変わらなければ、10 秒ごとに生きている知らせ（載せ直しも知らせになる）。
            room.Update(4.9f, two);
            Assert.That(directory.Count("heartbeat lobby1"), Is.Zero, "10 秒たつ前に知らせた");
            room.Update(0.2f, two);
            Assert.That(directory.Count("heartbeat lobby1"), Is.EqualTo(1), "10 秒たっても知らせない");

            // 載せなくなったら外す。
            room.Update(0.016f, null);
            Assert.That(directory.Count("close lobby1"), Is.EqualTo(1));
            Assert.That(room.IsListed, Is.False);
            room.Update(30f, null);
            Assert.That(directory.Calls.Count, Is.EqualTo(4), "外した後に求めを送った");
        }

        [Test]
        public void PublicRoom_WaitsBeforeRetrying_AndReopensAfterRepeatedFailures()
        {
            var directory = new FakeDirectory { FailNext = 1 };
            var room = new PublicRoom(directory);
            RoomListing want = Room(string.Empty, "AB12CD", 1);

            room.Update(0.016f, want);
            Assert.That(room.IsListed, Is.False);
            Assert.That(room.Problem, Does.Contain("open failed"), "失敗の理由を残さない");
            room.Update(1f, want);
            Assert.That(directory.Count("open"), Is.EqualTo(1), "間を空けずにやり直した");
            room.Update(1.1f, want);
            room.Update(0.016f, want);
            Assert.That(directory.Count("open"), Is.EqualTo(2), "2 秒たってもやり直さない");
            Assert.That(room.IsListed, Is.True);
            Assert.That(room.Problem, Is.Empty, "うまくいったのに失敗の理由が残っている");

            // 生きている知らせが 3 回続けて失敗したら、部屋が消えたとみなして載せ直す。
            directory.FailNext = 3;
            float[] waits = { 10.1f, 2.1f + 0.016f, 4.1f + 0.016f };
            for (int i = 0; i < waits.Length; i++)
            {
                room.Update(waits[i], want);
                room.Update(0.016f, want);
            }
            Assert.That(directory.Count("heartbeat lobby1"), Is.EqualTo(3));
            Assert.That(directory.Count("close lobby1"), Is.EqualTo(1), "載せ直す前に前の部屋を外さない");
            Assert.That(room.IsListed, Is.False);
            room.Update(8.1f, want);
            room.Update(0.016f, want);
            Assert.That(directory.Count("open"), Is.EqualTo(3), "続けて失敗した後に載せ直さない");
            Assert.That(room.Id, Is.EqualTo("lobby2"));
        }

        [Test]
        public void PublicRoom_StopsListingWhileWaitingToRetry()
        {
            var directory = new FakeDirectory();
            var room = new PublicRoom(directory);
            RoomListing want = Room(string.Empty, "AB12CD", 1);
            room.Update(0.016f, want);
            directory.FailNext = 1;
            room.Update(10.1f, want);
            Assert.That(directory.Count("heartbeat lobby1"), Is.EqualTo(1));
            // やり直しを待っている間にホストが部屋をやめても、外しにいく。
            room.Update(0.016f, null);
            Assert.That(directory.Count("close lobby1"), Is.EqualTo(1), "やり直しを待っている間に部屋をやめても外さない");
            Assert.That(room.IsListed, Is.False);
        }

        [Test]
        public void PublicRoom_Abandon_ClosesTheListedRoom()
        {
            var directory = new FakeDirectory();
            var room = new PublicRoom(directory);
            room.Update(0.016f, Room(string.Empty, "AB12CD", 1));
            room.Abandon();
            Assert.That(directory.Count("close lobby1"), Is.EqualTo(1), "ゲームを終えるときに外さない");
            Assert.That(room.IsListed, Is.False);
        }

        [UnityTest]
        public IEnumerator PublicRoom_Abandon_WhileOpening_ClosesOnceItIsListed()
        {
            var directory = new FakeDirectory { Opening = new TaskCompletionSource<string>() };
            var room = new PublicRoom(directory);
            room.Update(0.016f, Room(string.Empty, "AB12CD", 1));
            Assert.That(room.Busy, Is.True);
            room.Abandon();
            Assert.That(directory.Count("close lobby9"), Is.Zero);
            directory.Opening.SetResult("lobby9");
            float start = Time.realtimeSinceStartup;
            while (directory.Count("close lobby9") == 0 && Time.realtimeSinceStartup - start < 3f)
            {
                yield return null;
            }
            Assert.That(directory.Count("close lobby9"), Is.EqualTo(1), "載せる途中でやめた部屋を、載った後に外さない");
        }
    }
}
