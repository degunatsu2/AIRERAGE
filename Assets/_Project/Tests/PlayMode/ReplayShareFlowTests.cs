using System;
using System.Collections;
using System.IO;
using Airerage.Core.Input;
using Airerage.Core.Replay;
using Airerage.Core.Simulation;
using Airerage.Net;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// リプレイの共有（docs/23 T10-12。NETWORK の下の REPLAY SHARE）を、本当のメニューと本当の通信路（Unity Transport。Relay の代わりに
    /// 同じ PC の中でつなぐ LoopbackShareLinks）で通しで確かめる: 送るリプレイを一覧から選ぶ → 共有コード → 友だちが受け取る（中身が同じ・
    /// 2 回受け取っても増えない）→ 友だちのコードで受け取る → WATCH で INBOX のタブ → 戻ると共有の画面。
    /// </summary>
    public sealed class ReplayShareFlowTests
    {
        private string _root;
        private string _friendRoot;

        [SetUp]
        public void SetUp()
        {
            string id = Guid.NewGuid().ToString("N");
            _root = Path.Combine(Application.temporaryCachePath, "replay-share-" + id);
            _friendRoot = Path.Combine(Application.temporaryCachePath, "replay-share-friend-" + id);
            ReplayStore.DefaultRootOverride = _root;
        }

        [TearDown]
        public void TearDown()
        {
            ReplayStore.DefaultRootOverride = null;
            foreach (string root in new[] { _root, _friendRoot })
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        [UnityTest]
        public IEnumerator ReplayShare_SendsAndReceives_ThroughTheNetworkPage()
        {
            var store = new ReplayStore(_root);
            string path = SaveRecording(store);
            byte[] original = File.ReadAllBytes(path);

            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading, 10f, "メニューにならない");
            var menu = UnityEngine.Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            menu.Transition.Complete();
            yield return null;

            // 1. NETWORK の下のページに ONLINE MATCH と REPLAY SHARE。
            menu.Network.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            Assert.That(menu.ShowingNetworkMenu, Is.True, "NETWORK で下のページを出さない");
            Assert.That(menu.NetworkMenu.Has(SubMenuScreen.OnlineMatch), Is.True, "NETWORK の下に ONLINE MATCH がない");
            Assert.That(menu.NetworkMenu.Has(SubMenuScreen.ReplayShare), Is.True, "NETWORK の下に REPLAY SHARE がない");
            menu.NetworkMenu.Option(SubMenuScreen.ReplayShare).Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            var screen = menu.ReplayShare as ReplayShareScreen;
            Assert.That(screen, Is.Not.Null, "メニューにリプレイの共有の画面がない");
            Assert.That(screen.IsShowing, Is.True, "REPLAY SHARE で共有の画面を出さない");
            Assert.That(screen.Session, Is.Null, "開いただけで共有を始めている");
            Assert.That(screen.CodeText, Is.EqualTo("------"), "コードがないのにコードを出している");
            screen.Links = new LoopbackShareLinks();
            screen.Store = store;

            // 2. SEND → 送るリプレイを選ぶ一覧 → 選ぶと共有コード。
            screen.SendButton.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            ReplayListScreen list = menu.Replays;
            Assert.That(list.IsShowing && list.Picking, Is.True, "SEND で送るリプレイを選ぶ一覧を出さない");
            Assert.That(screen.IsShowing, Is.False, "一覧を出しても共有の画面が残っている");
            Assert.That(list.Entries, Has.Count.EqualTo(1), "前提: RECENT に 1 つ");
            list.Rows[0].Button.onClick.Invoke();
            yield return null;
            Assert.That(list.IsShowing, Is.False, "選んでも一覧が閉じない");
            Assert.That(screen.IsShowing, Is.True, "選んでも共有の画面に戻らない");
            yield return WaitFor(() => screen.Session != null && screen.Session.Status == ReplayShareStatus.Active && !string.IsNullOrEmpty(screen.Session.Code),
                10f, "共有コードが出ない");
            string code = screen.Session.Code;
            Assert.That(screen.CodeText, Is.EqualTo(code), "共有コードを大きく出さない");

            // 3. 友だちが受け取る（別の PC の代わりに別の置き場所）。中身が同じで、送った側は送り終えた数を数える。
            var friendStore = new ReplayStore(_friendRoot);
            var friend = new ReplayShareSession(new LoopbackShareLinks());
            friend.Store = (file, sender) => friendStore.SaveReceived(file, sender, DateTime.UtcNow);
            _ = friend.Receive(code);
            yield return WaitFor(() =>
            {
                friend.Update(Time.unscaledDeltaTime);
                return friend.Status == ReplayShareStatus.Received || friend.Status == ReplayShareStatus.Failed;
            }, 15f, "友だちが受け取り終えない");
            Assert.That(friend.Status, Is.EqualTo(ReplayShareStatus.Received), $"友だちが受け取れない（{friend.Problem}: {friend.Detail}）");
            Assert.That(File.Exists(friend.SavedPath), Is.True, "受け取ったリプレイを保存しない");
            Assert.That(friendStore.KindOf(friend.SavedPath), Is.EqualTo(ReplayStore.ReceivedFolder), "受け取ったリプレイが Received にない");
            CollectionAssert.AreEqual(original, File.ReadAllBytes(friend.SavedPath), "受け取った中身が送った中身と違う");
            // 受け取り終えた知らせは、受け取った側の次の Update で通信路から出る（画面なら開いている間ずっと Update する）。
            yield return WaitFor(() =>
            {
                friend.Update(Time.unscaledDeltaTime);
                return screen.Session.Sender != null && screen.Session.Sender.Delivered == 1;
            }, 5f, "送った側が送り終えたと数えない");
            Assert.That(screen.Session.Status, Is.EqualTo(ReplayShareStatus.Active), "1 人に送り終えたらコードを閉じた（ほかの友だちも受け取れるように開いたまま）");
            string first = friend.SavedPath;
            friend.Dispose();

            // 同じリプレイをもう一度受け取っても増えない。
            var again = new ReplayShareSession(new LoopbackShareLinks());
            again.Store = (file, sender) => friendStore.SaveReceived(file, sender, DateTime.UtcNow);
            _ = again.Receive(code);
            yield return WaitFor(() =>
            {
                again.Update(Time.unscaledDeltaTime);
                return again.Status == ReplayShareStatus.Received || again.Status == ReplayShareStatus.Failed;
            }, 15f, "2 回目の受け取りが終わらない");
            Assert.That(again.Status, Is.EqualTo(ReplayShareStatus.Received), $"2 回目に受け取れない（{again.Problem}: {again.Detail}）");
            Assert.That(again.SavedPath, Is.EqualTo(first), "同じリプレイを 2 つ保存した");
            Assert.That(friendStore.List(ReplayStore.ReceivedFolder), Has.Count.EqualTo(1), "同じリプレイで Received が増えた");
            again.Dispose();

            // 4. 友だちのコードで受け取る → WATCH で INBOX のタブのその行。
            var sender = new ReplayShareSession(new LoopbackShareLinks());
            byte[] friendsReplay = File.ReadAllBytes(path);
            _ = sender.Send(friendsReplay, "FRIEND");
            yield return WaitFor(() =>
            {
                sender.Update(Time.unscaledDeltaTime);
                return sender.Status == ReplayShareStatus.Active && !string.IsNullOrEmpty(sender.Code);
            }, 10f, "友だちのコードが出ない");
            screen.CodeField.text = sender.Code.ToLowerInvariant();
            screen.ReceiveButton.Button.onClick.Invoke();
            yield return WaitFor(() =>
            {
                sender.Update(Time.unscaledDeltaTime);
                return screen.Session != null && !screen.Session.IsSender
                    && (screen.Session.Status == ReplayShareStatus.Received || screen.Session.Status == ReplayShareStatus.Failed);
            }, 15f, "友だちのコードで受け取り終えない");
            Assert.That(screen.Session.Status, Is.EqualTo(ReplayShareStatus.Received), $"受け取れない: {screen.StatusText}");
            Assert.That(screen.ReceivedPath, Is.Not.Empty, "受け取ったリプレイのパスがない");
            Assert.That(store.KindOf(screen.ReceivedPath), Is.EqualTo(ReplayStore.ReceivedFolder), "受け取ったリプレイが Received にない");
            Assert.That(Path.GetFileName(screen.ReceivedPath), Does.Contain("from-FRIEND"), "ファイルの名前に送った人の名前がない");
            Assert.That(screen.StatusText, Does.Contain("FRIEND"), "だれから受け取ったかを出さない");
            Assert.That(screen.WatchButton.Button.interactable, Is.True, "受け取ったのに WATCH を押せない");
            screen.WatchButton.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            Assert.That(list.IsShowing, Is.True, "WATCH で一覧を出さない");
            Assert.That(list.Picking, Is.False, "WATCH の一覧が送るリプレイを選ぶ形のまま");
            Assert.That(list.Tab, Is.EqualTo(Array.IndexOf(ReplayListScreen.TabKinds, ReplayStore.ReceivedFolder)), "INBOX のタブでない");
            Assert.That(list.Entries, Has.Count.EqualTo(1), "INBOX に受け取ったリプレイがない");
            Assert.That(list.Entries[0].Problem, Is.Null.Or.Empty, $"受け取ったリプレイを再生できない: {list.Entries[0].Problem}");
            Assert.That(list.SelectedIndex, Is.EqualTo(0), "受け取ったリプレイの行を選んでいない");

            // 戻ると共有の画面。
            ExecuteEvents.Execute(list.Rows[0].gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            menu.Transition.Complete();
            yield return null;
            Assert.That(list.IsShowing, Is.False, "戻っても一覧が閉じない");
            Assert.That(screen.IsShowing, Is.True, "一覧から戻ると共有の画面でない");
            sender.Dispose();

            // 共有の画面の BACK で NETWORK の下のページ（REPLAY SHARE を選んだ形）。
            screen.BackButton.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            Assert.That(screen.IsShowing, Is.False, "BACK で共有の画面が閉じない");
            Assert.That(menu.ShowingNetworkMenu, Is.True, "BACK で NETWORK の下のページへ戻らない");
        }

        // 2 人・40 秒のシングルの記録を RECENT に残す（試合を進めずに、空の入力で作る）。
        private static string SaveRecording(ReplayStore store)
        {
            var setup = new ReplaySetup { Mode = ReplaySetup.Modes.Single, StageScene = "Stage_Athletic", Stage = 0, Date = "2026-12-15T09:30:00.0000000Z" };
            var config = new CharacterConfig();
            for (int p = 0; p < 2; p++)
            {
                setup.AddPlayer(config, 0, "Standard", string.Empty, new System.Numerics.Vector3(p * 4f, 2f, 0f), 1, 0, null, p == 0 ? -1 : 2);
            }
            var recorder = new MatchRecorder(2, 0);
            var inputs = new PlayerInput[2];
            for (int t = 0; t < 60 * 40; t++)
            {
                recorder.Add(t, inputs);
            }
            MatchRecording recording = recorder.Build(BuildFingerprint.Value, setup.ToJson());
            return store.SaveRecent(recording, new DateTime(2026, 12, 15, 9, 30, 0, DateTimeKind.Utc), setup.Mode, setup.StageScene);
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
