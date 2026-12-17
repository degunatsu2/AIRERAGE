using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Airerage.Net;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using NUnit.Framework;
using Unity.Networking.Transport.Relay;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 公開の部屋の一覧と QUICK MATCH（docs/23 T10-24。O-1・O-2）: NETWORK の下のページの QUICK MATCH・ROOM LIST から開く。
    /// QUICK MATCH は同じ版の部屋を人の多い順に入ってみて、だめなら少し待って探し直し、それでもなければ公開の部屋を立てて待機所へ。
    /// ROOM LIST は部屋がなければ案内を出し、部屋を並べ、選んだ部屋の参加コードで入る。待機所の ROOM: PUBLIC で公開をやめる・戻すと、
    /// 一覧から外す・載せ直す。抜けたら一覧から外す。一覧のサービスと Relay には問い合わせない（偽物）。
    /// </summary>
    public sealed class RoomListFlowTests
    {
        private const string HostCode = "PB12QK";

        // 偽物の一覧（部屋を決めておける。載せる・外す求めを記録する）。
        private sealed class FakeDirectory : IRoomDirectory
        {
            public readonly List<RoomListing> Rooms = new List<RoomListing>();
            public readonly List<string> Calls = new List<string>();
            public readonly List<RoomListing> Opened = new List<RoomListing>();
            public int Finds;
            private int _next = 1;

            public Task<string> OpenAsync(RoomListing listing)
            {
                Calls.Add("open");
                Opened.Add(listing);
                return Task.FromResult("lobby" + _next++);
            }

            public Task UpdateAsync(string id, RoomListing listing)
            {
                Calls.Add("update " + id);
                return Task.CompletedTask;
            }

            public Task HeartbeatAsync(string id)
            {
                Calls.Add("heartbeat " + id);
                return Task.CompletedTask;
            }

            public Task CloseAsync(string id)
            {
                Calls.Add("close " + id);
                return Task.CompletedTask;
            }

            public Task<IReadOnlyList<RoomListing>> FindAsync(string version)
            {
                Finds++;
                return Task.FromResult<IReadOnlyList<RoomListing>>(new List<RoomListing>(Rooms));
            }
        }

        // 偽物の Relay: 割り当てはすぐ作れ、参加コードで入るのは断る（Joined に問い合わせたコードを順に残す）。
        private sealed class FakeRelay : IRelayBackend
        {
            public readonly List<string> Joined = new List<string>();
            public int Creates;

            public Task<RelayHostAllocation> CreateAsync(int maxClients)
            {
                Creates++;
                return Task.FromResult(new RelayHostAllocation(FakeServer(), HostCode));
            }

            public Task<RelayServerData> JoinAsync(string joinCode)
            {
                Joined.Add(joinCode);
                return Task.FromException<RelayServerData>(new RequestFailedException(404, "join code not found"));
            }
        }

        private static RoomListing Room(string id, string host, string code, int people, RoomStage stage = RoomStage.Waiting, bool team = false,
            string version = null)
        {
            return new RoomListing(id, host, code, version ?? BuildFingerprint.Value, people, team, stage, 0, 0, 100);
        }

        [UnityTest]
        public IEnumerator QuickMatch_TriesTheBusiestRooms_ThenHostsAPublicRoom()
        {
            yield return OpenMenu();
            var menu = UnityEngine.Object.FindFirstObjectByType<MenuScreens>();
            var connection = UnityEngine.Object.FindFirstObjectByType<OnlineConnection>();
            var online = UnityEngine.Object.FindFirstObjectByType<OnlineMenu>();
            var directory = new FakeDirectory();
            var relay = new FakeRelay();
            connection.RoomDirectory = directory;
            connection.RelayBackend = relay;
            directory.Rooms.Add(Room("few", "FEW", "FFFF11", 1));
            directory.Rooms.Add(Room("busy", "BUSY", "BBBB22", 3));
            directory.Rooms.Add(Room("old", "OLD", "OOOO33", 2, version: "ffffffffffffffff"));
            directory.Rooms.Add(Room("solo4", "SOLO4", "SSSS44", 4));

            // NETWORK の下のページに QUICK MATCH と ROOM LIST が先頭から並ぶ。
            menu.Network.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            Assert.That(menu.ShowingNetworkMenu, Is.True, "NETWORK で下のページを出さない");
            Assert.That(menu.NetworkMenu.KeyAt(0), Is.EqualTo(SubMenuScreen.QuickMatch), "QUICK MATCH が先頭にない");
            Assert.That(menu.NetworkMenu.KeyAt(1), Is.EqualTo(SubMenuScreen.RoomList), "ROOM LIST が 2 番目にない");
            Assert.That(menu.NetworkMenu.Has(SubMenuScreen.OnlineMatch), Is.True, "ONLINE MATCH がなくなった");

            menu.NetworkMenu.Option(SubMenuScreen.QuickMatch).Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            var screen = menu.RoomList as RoomListScreen;
            Assert.That(screen, Is.Not.Null, "メニューに部屋の一覧の画面がない");
            Assert.That(screen.IsShowing && screen.QuickMode, Is.True, "QUICK MATCH で探す画面を出さない");
            Assert.That(menu.ShowingNetworkMenu, Is.False, "探す画面の後ろに下のページが残っている");
            Assert.That(connection.QuickMatching, Is.True, "開いても探し始めない");
            Assert.That(screen.BackButton.Label, Is.EqualTo("CANCEL"), "探している間の BACK が CANCEL でない");

            // 人の多い順に入ってみる（ほかの版・個人戦で 4 人そろった部屋は選ばない）。断られたら少し待って探し直し、それでもなければ立てる。
            yield return WaitFor(() => relay.Joined.Count >= 2, 5f, "見つけた部屋に入ってみない");
            Assert.That(relay.Joined.GetRange(0, 2), Is.EqualTo(new[] { "BBBB22", "FFFF11" }), "人の多い部屋から入ってみない");
            yield return WaitFor(() => connection.Session != null && connection.Session.IsHost, 10f, "どこにも入れないのに部屋を立てない");
            Assert.That(relay.Joined, Is.EqualTo(new[] { "BBBB22", "FFFF11", "BBBB22", "FFFF11" }), "探し直さないで部屋を立てた");
            Assert.That(directory.Finds, Is.EqualTo(OnlineConnection.QuickMatchRounds), "探した回数が違う");
            Assert.That(connection.QuickMatchHost && connection.PublicRoomWanted, Is.True, "立てた部屋を公開しない");

            // 待機所へ引き継ぎ、公開の一覧に載せる。
            yield return WaitFor(() => online.IsOpen && online.ShownPanel == "Waiting", 5f, "部屋を立てても待機所へ引き継がない");
            menu.Transition.Complete();
            Assert.That(screen.IsShowing, Is.False, "待機所の後ろに探す画面が残っている");
            yield return WaitFor(() => connection.PublicRoomListed, 3f, "立てた部屋を一覧に載せない");
            Assert.That(directory.Opened[0].JoinCode, Is.EqualTo(HostCode));
            Assert.That(directory.Opened[0].People, Is.EqualTo(1));
            Assert.That(directory.Opened[0].Stage, Is.EqualTo(RoomStage.Waiting));
            Assert.That(directory.Opened[0].Version, Is.EqualTo(BuildFingerprint.Value), "版を載せない");
            Assert.That(online.VisibilityButton.gameObject.activeInHierarchy, Is.True, "待機所に ROOM: PUBLIC がない");
            Assert.That(online.VisibilityButton.Label, Is.EqualTo("ROOM: PUBLIC"));
            Assert.That(online.WaitingInfo, Does.Contain(Loc.T("QUICK MATCH: WAITING FOR PLAYERS", "QUICK MATCH: 参加者を待っています")),
                "QUICK MATCH で待っていることを出さない");

            // 公開をやめると一覧から外し、戻すと載せ直す。
            online.VisibilityButton.Button.onClick.Invoke();
            yield return WaitFor(() => !connection.PublicRoomListed, 3f, "公開をやめても一覧から外さない");
            Assert.That(directory.Calls, Does.Contain("close lobby1"));
            Assert.That(online.VisibilityButton.Label, Is.EqualTo("ROOM: PRIVATE"));
            online.VisibilityButton.Button.onClick.Invoke();
            yield return WaitFor(() => connection.PublicRoomListed, 3f, "公開に戻しても一覧に載せない");

            // 抜けたら一覧から外す。次の部屋は非公開から。
            connection.Leave();
            yield return null;
            Assert.That(directory.Calls, Does.Contain("close lobby2"), "抜けても一覧から外さない");
            Assert.That(connection.PublicRoomWanted || connection.QuickMatchHost, Is.False, "抜けても公開のまま");
        }

        [UnityTest]
        public IEnumerator RoomList_ExplainsAnEmptyList_ShowsRooms_AndJoinsTheChosenOne()
        {
            yield return OpenMenu();
            var menu = UnityEngine.Object.FindFirstObjectByType<MenuScreens>();
            var connection = UnityEngine.Object.FindFirstObjectByType<OnlineConnection>();
            var directory = new FakeDirectory();
            var relay = new FakeRelay();
            connection.RoomDirectory = directory;
            connection.RelayBackend = relay;

            menu.Network.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            menu.NetworkMenu.Option(SubMenuScreen.RoomList).Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            var screen = menu.RoomList as RoomListScreen;
            Assert.That(screen.IsShowing && !screen.QuickMode, Is.True, "ROOM LIST で一覧を出さない");
            Assert.That(connection.QuickMatching, Is.False, "一覧を開いただけで QUICK MATCH を始めた");

            // 部屋がなければ、部屋を立てれば入ってくると案内する（空の一覧で帰らせない）。
            yield return WaitFor(() => directory.Finds >= 1 && screen.StatusText.Contains("HOST PUBLIC ROOM"), 5f, "部屋がないときの案内を出さない");
            Assert.That(screen.Row(0).gameObject.activeSelf, Is.False, "部屋がないのに札を出している");

            // 部屋が増えたら、すぐ遊べる部屋・人の多い部屋から並べる。
            directory.Rooms.Add(Room("match", "LATE", "MMMM11", 5, RoomStage.InMatch, team: true));
            directory.Rooms.Add(Room("wait", "MIKA", "WWWW22", 2));
            yield return new WaitForSecondsRealtime(RoomListScreen.RefreshCooldownSeconds + 0.1f);
            screen.Refresh(false);
            yield return WaitFor(() => screen.Rooms.Count == 2, 5f, "読み直しても部屋を並べない");
            Assert.That(screen.Rooms[0].JoinCode, Is.EqualTo("WWWW22"), "待機所の部屋が先頭にない");
            Assert.That(screen.Row(0).gameObject.activeSelf && screen.Row(1).gameObject.activeSelf, Is.True, "部屋の札を出さない");
            Assert.That(screen.Row(0).Label, Is.EqualTo("MIKA"), "札にホストの名前を出さない");
            Assert.That(screen.Row(2).gameObject.activeSelf, Is.False, "部屋のない札を出している");
            Assert.That(RoomListScreen.SummaryEnglish(screen.Rooms[1]), Is.EqualTo($"5/{OnlineSession.MaxPlayers} TEAM IN MATCH"));
            screen.Row(0).SelectQuietly();
            yield return null;
            Assert.That(screen.DetailText, Does.Contain("MIKA"), "選んだ部屋のくわしいことを出さない");

            // 選んだ部屋の参加コードで入る。断られたら理由を出して一覧に残る。
            screen.Row(0).Button.onClick.Invoke();
            yield return WaitFor(() => relay.Joined.Count == 1, 3f, "選んだ部屋に入ろうとしない");
            Assert.That(relay.Joined[0], Is.EqualTo("WWWW22"));
            yield return WaitFor(() => !connection.Busy && screen.StatusText.Contains("join code not found"), 5f, "入れなかった理由を出さない");
            Assert.That(connection.Session, Is.Null, "断られたのに接続を作った");
            Assert.That(screen.IsShowing, Is.True, "入れなかったのに一覧を閉じた");

            // BACK で NETWORK の下のページの ROOM LIST へ戻る。
            screen.BackButton.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            Assert.That(screen.IsShowing, Is.False, "BACK で一覧を閉じない");
            Assert.That(menu.ShowingNetworkMenu, Is.True, "BACK で NETWORK の下のページへ戻らない");
        }

        [UnityTest]
        public IEnumerator RoomList_HostPublicRoom_ListsIt_AndBackReturnsToRoomList()
        {
            yield return OpenMenu();
            var menu = UnityEngine.Object.FindFirstObjectByType<MenuScreens>();
            var connection = UnityEngine.Object.FindFirstObjectByType<OnlineConnection>();
            var online = UnityEngine.Object.FindFirstObjectByType<OnlineMenu>();
            var directory = new FakeDirectory();
            connection.RoomDirectory = directory;
            connection.RelayBackend = new FakeRelay();

            menu.Network.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            menu.NetworkMenu.Option(SubMenuScreen.RoomList).Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            var screen = menu.RoomList as RoomListScreen;
            screen.NameField.text = "  HOSTY ";
            screen.HostPublicButton.Button.onClick.Invoke();
            yield return WaitFor(() => online.IsOpen && online.ShownPanel == "Waiting", 5f, "部屋を立てても待機所へ引き継がない");
            menu.Transition.Complete();
            yield return WaitFor(() => connection.PublicRoomListed, 3f, "立てた部屋を一覧に載せない");
            Assert.That(directory.Opened[0].HostName, Is.EqualTo("HOSTY"), "ホストの名前を整えて載せない");
            Assert.That(connection.QuickMatchHost, Is.False, "QUICK MATCH でないのに QUICK MATCH で待っている");

            // 待機所の LEAVE は、接続の画面でなく来た ROOM LIST の項目へ戻り、一覧から外す。
            online.LeaveButton.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            Assert.That(directory.Calls, Does.Contain("close lobby1"), "待機所から抜けても一覧から外さない");
            Assert.That(menu.ShowingNetworkMenu, Is.True, "待機所の LEAVE で NETWORK の下のページへ戻らない");
            Assert.That(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject,
                Is.SameAs(menu.NetworkMenu.Option(SubMenuScreen.RoomList).gameObject), "戻ったときに ROOM LIST が選ばれていない");
        }

        private static IEnumerator OpenMenu()
        {
            PlayerPrefs.DeleteKey(OnlineConnection.PlayerNameKey);
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");
            var menu = UnityEngine.Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            menu.Transition.Complete();
            yield return null;
        }

        [TearDown]
        public void LeaveRoom()
        {
            var connection = UnityEngine.Object.FindFirstObjectByType<OnlineConnection>();
            if (connection != null)
            {
                connection.Leave();
                connection.RoomDirectory = null;
                connection.RelayBackend = new UnityRelayBackend();
            }
        }

        // 作り物の割り当て（どこにもつながらない Relay のサーバー）。
        private static RelayServerData FakeServer()
        {
            var allocationId = new byte[16];
            for (int i = 0; i < allocationId.Length; i++)
            {
                allocationId[i] = (byte)(i + 1);
            }
            return new RelayServerData("127.0.0.1", 9, allocationId, new byte[255], new byte[255], new byte[64], false);
        }

        private static IEnumerator WaitFor(Func<bool> condition, float seconds, string message)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > seconds)
                {
                    Assert.Fail(message);
                }
                yield return null;
            }
        }
    }
}
