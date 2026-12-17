using System;
using Airerage.Core.Input;
using Airerage.Core.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Net.Tests
{
    public sealed class NetMessagesTests
    {
        [Test]
        public void Welcome_RoundTrips()
        {
            byte[] data = NetMessages.Welcome(3);
            Assert.That(NetMessages.KindOf(data), Is.EqualTo(NetKind.Welcome));
            Assert.That(NetMessages.ReadWelcome(data), Is.EqualTo(3));
        }

        [Test]
        public void RejoinMessages_RoundTrip()
        {
            // 切断からの復帰（docs/23 T10-23 A-12）の知らせ。
            NetMessages.ReadLeft(NetMessages.Left(3, 2, 100, 90, new PlayerInput[0], 140), out int match, out int player, out int from,
                out int start, out PlayerInput[] inputs, out int through);
            Assert.That(new[] { match, player, from, start, inputs.Length, through }, Is.EqualTo(new[] { 3, 2, 100, 90, 0, 140 }));
            NetMessages.ReadLeft(NetMessages.Left(3, 2, 100, 100, new PlayerInput[0]), out _, out _, out _, out _, out _, out int forever);
            Assert.That(forever, Is.EqualTo(Airerage.Core.Rollback.AwaySpans.Forever), "期限のない抜けた知らせはずっと");
            Assert.Throws<FormatException>(() => NetMessages.ReadLeft(NetMessages.Left(3, 2, 100, 100, new PlayerInput[0], 50),
                out _, out _, out _, out _, out _, out _));

            NetMessages.ReadAway(NetMessages.Away(4, 1, 123456), out int awayMatch, out int awayPlayer, out int lease);
            Assert.That(new[] { awayMatch, awayPlayer, lease }, Is.EqualTo(new[] { 4, 1, 123456 }));
            Assert.That(NetMessages.ReadTicket(NetMessages.Ticket(0xFEDCBA9876543210UL)), Is.EqualTo(0xFEDCBA9876543210UL));
            NetMessages.ReadRejoin(NetMessages.Rejoin(5, 3, 0x0102030405060708UL), out int rejoinMatch, out int slot, out ulong token);
            Assert.That(new[] { rejoinMatch, slot }, Is.EqualTo(new[] { 5, 3 }));
            Assert.That(token, Is.EqualTo(0x0102030405060708UL));
            Assert.That(NetMessages.ReadRejoinDenied(NetMessages.RejoinDenied(RejoinRefusal.NotYourSeat)), Is.EqualTo(RejoinRefusal.NotYourSeat));
            NetMessages.ReadRejoinReady(NetMessages.RejoinReady(6, 2, 7777), out int readyMatch, out int readySlot, out int tick);
            Assert.That(new[] { readyMatch, readySlot, tick }, Is.EqualTo(new[] { 6, 2, 7777 }));

            byte[] startMessage = NetMessages.Start(2, 7, "{}");
            NetMessages.ReadResume(NetMessages.Resume(1, startMessage), out int resumeSlot, out byte[] resumedStart);
            Assert.That(resumeSlot, Is.EqualTo(1));
            Assert.That(resumedStart, Is.EqualTo(startMessage));

            var spans = new[] { new AwaySpan(0, 50, 80, false), new AwaySpan(3, 10, Airerage.Core.Rollback.AwaySpans.Forever, false), new AwaySpan(2, 60, 99, true) };
            NetMessages.ReadReturned(NetMessages.Returned(8, 1, 200, 150, spans), out int returnedMatch, out int returning, out int returnTick,
                out int leftFrom, out AwaySpan[] read);
            Assert.That(new[] { returnedMatch, returning, returnTick, leftFrom }, Is.EqualTo(new[] { 8, 1, 200, 150 }));
            Assert.That(read.Length, Is.EqualTo(3));
            for (int i = 0; i < spans.Length; i++)
            {
                Assert.That(read[i].Player, Is.EqualTo(spans[i].Player));
                Assert.That(read[i].From, Is.EqualTo(spans[i].From));
                Assert.That(read[i].Through, Is.EqualTo(spans[i].Through));
                Assert.That(read[i].Returned, Is.EqualTo(spans[i].Returned));
            }
        }

        [Test]
        public void VersionMessages_RoundTrip_AndOldMessagesStillRead()
        {
            // 版の照合（docs/23 T10-1）: Welcome にホストの指紋、Refused に理由とホストの指紋、Version に自分の指紋。
            Assert.That(NetMessages.ReadWelcome(NetMessages.Welcome(2, "abc123"), out string host), Is.EqualTo(2));
            Assert.That(host, Is.EqualTo("abc123"));
            Assert.That(NetMessages.ReadWelcome(new[] { (byte)NetKind.Welcome, (byte)5 }, out string old), Is.EqualTo(5));
            Assert.That(old, Is.Empty, "前の版のホストの Welcome は指紋なし");

            Assert.That(NetMessages.ReadRefused(NetMessages.Refused(RefuseReason.VersionMismatch, "ff00"), out string by),
                Is.EqualTo(RefuseReason.VersionMismatch));
            Assert.That(by, Is.EqualTo("ff00"));
            Assert.That(NetMessages.ReadRefused(NetMessages.Refused(), out _), Is.EqualTo(RefuseReason.Full));
            Assert.That(NetMessages.ReadRefused(new[] { (byte)NetKind.Refused }, out _), Is.EqualTo(RefuseReason.Full), "前の版の Refused は満員");

            byte[] version = NetMessages.Version("0123456789abcdef");
            Assert.That(NetMessages.KindOf(version), Is.EqualTo(NetKind.Version));
            Assert.That(NetMessages.ReadVersion(version), Is.EqualTo("0123456789abcdef"));
            Assert.Throws<FormatException>(() => NetMessages.ReadVersion(NetMessages.Hello("x")));
        }

        [Test]
        public void Lobby_CarriesTheMatchRules()
        {
            // 待機所の試合のルール（docs/23 6.5）: プリセットの番号と CUSTOM の値がアイテムのルールの後ろに乗る。
            var custom = new Airerage.Core.Match.CustomRules { Time = 4, Respawn = 0, KoReward = 3, Hazards = false };
            var slots = new[] { new LobbySlot(true, "HOST", 2, false, 0, false, false, false), new LobbySlot(true, "名前", 1, true, 0, false, false, false) };
            byte[] data = NetMessages.Lobby(slots, LobbyPhase.Waiting, 3, false, 0, false, LobbyItems.Default, new LobbyRules(2, custom));
            LobbySlot[] read = NetMessages.ReadLobby(data, out LobbyPhase phase, out int stage, out _, out _, out _, out LobbyItems items, out LobbyRules rules);
            Assert.That(read.Length, Is.EqualTo(2));
            Assert.That(read[1].Name, Is.EqualTo("名前"));
            Assert.That(stage, Is.EqualTo(3));
            Assert.That(items, Is.EqualTo(LobbyItems.Default));
            Assert.That(rules.Preset, Is.EqualTo(2));
            Assert.That(rules.Values, Is.EqualTo(custom));

            // 送らなければ STANDARD。STANDARD はどんな値を渡しても今の遊び方の値。
            NetMessages.ReadLobby(NetMessages.Lobby(slots), out _, out _, out _, out _, out _, out _, out LobbyRules standard);
            Assert.That(standard, Is.EqualTo(LobbyRules.Standard));
            Assert.That(new LobbyRules(0, custom).Values, Is.EqualTo(Airerage.Core.Match.CustomRules.Standard));

            // 途中で切れたルール・範囲の外のプリセットは読めない。
            Assert.Throws<FormatException>(() => NetMessages.ReadLobby(data.AsSpan(0, data.Length - 1).ToArray()));
            byte[] broken = (byte[])data.Clone();
            broken[data.Length - 9] = 9;
            Assert.Throws<FormatException>(() => NetMessages.ReadLobby(broken));
        }

        [Test]
        public void Lobby_CarriesEachPlayersCard_AndCardMessagesRoundTrip()
        {
            // プレイヤーの札（docs/23 T10-27 L-2）: 称号と模様の番号を待機所の札ごとに送る。シミュレーションには入れない。
            var card = new Airerage.Runtime.Profile.PlayerCard(3, 2);
            var slots = new[] { new LobbySlot(true, "HOST", 0, false, 0, false, false, false, card), new LobbySlot(true, "B") };
            LobbySlot[] read = NetMessages.ReadLobby(NetMessages.Lobby(slots));
            Assert.That(read[0].Card, Is.EqualTo(card), "札が届く");
            Assert.That(read[0], Is.EqualTo(slots[0]));
            Assert.That(read[1].Card.IsEmpty, Is.True, "札のない人は空");
            Assert.That(read[1].Name, Is.EqualTo("B"), "札の後ろの名前も読める");

            byte[] message = NetMessages.Card(card);
            Assert.That(NetMessages.KindOf(message), Is.EqualTo(NetKind.Card));
            Assert.That(NetMessages.ReadCard(message), Is.EqualTo(card));

            // 知らない番号（新しい版の称号など）は「なし」として読む。
            message[1] = 0xFF;
            message[2] = 0xFF;
            message[3] = 0xFF;
            Assert.That(NetMessages.ReadCard(message).IsEmpty, Is.True);
            Assert.Throws<FormatException>(() => NetMessages.ReadCard(NetMessages.Welcome(1)));
            Assert.Throws<FormatException>(() => NetMessages.ReadCard(new byte[] { (byte)NetKind.Card, 1 }));
        }

        [Test]
        public void Start_RoundTripsCountAndConfig()
        {
            byte[] data = NetMessages.Start(4, 7, "{\"a\":\"ワイヤー\"}");
            NetMessages.ReadStart(data, out int count, out int match, out string json);
            Assert.That(count, Is.EqualTo(4));
            Assert.That(match, Is.EqualTo(7));
            Assert.That(json, Is.EqualTo("{\"a\":\"ワイヤー\"}"));
        }

        [Test]
        public void Start_CompressesTheConfigs_SoFourCharactersFitInOneMessage()
        {
            // キャラクターが 4 体違っても、通信路の 1 つのメッセージの上限（16 KB）に収まる（docs/13 T5-5）。
            string one = JsonUtility.ToJson(new CharacterConfig());
            string json = "[" + one + "," + one.Replace("8", "9") + "," + one.Replace("1", "2") + "," + one.Replace("0", "3") + "]";
            byte[] data = NetMessages.Start(4, 1, json);
            NetMessages.ReadStart(data, out _, out _, out string back);
            Assert.That(back, Is.EqualTo(json));
            Assert.That(data.Length, Is.LessThan(16 * 1024), $"縮めても大きすぎる（JSON {json.Length} 文字）");
            Assert.That(data.Length, Is.LessThan(json.Length / 2), "縮めていない");
            Assert.Throws<FormatException>(() => NetMessages.ReadStart(new byte[] { (byte)NetKind.Start, 1, 1, 9, 9, 9 }, out _, out _, out _));
        }

        [Test]
        public void StagePool_RoundTrips()
        {
            const ulong mask = 0x8000_0000_0000_0105UL;
            byte[] data = NetMessages.StagePool(mask);
            Assert.That(NetMessages.KindOf(data), Is.EqualTo(NetKind.StagePool));
            Assert.That(NetMessages.ReadStagePool(data), Is.EqualTo(mask));
            Assert.Throws<FormatException>(() => NetMessages.ReadStagePool(new[] { (byte)NetKind.StagePool, (byte)1 }));
        }

        [Test]
        public void Pick_RoundTrips()
        {
            byte[] data = NetMessages.Pick(2);
            Assert.That(NetMessages.KindOf(data), Is.EqualTo(NetKind.Pick));
            Assert.That(NetMessages.ReadPick(data), Is.EqualTo(2));
            Assert.That(NetMessages.ReadPick(NetMessages.Pick(-3)), Is.Zero);
            // 衣装の色違い（docs/23 T10-28b）: 3 バイト目。色のない 2 バイトの形は いつもの色。
            byte[] colored = NetMessages.Pick(4, 3);
            Assert.That(NetMessages.ReadPick(colored), Is.EqualTo(4));
            Assert.That(NetMessages.ReadPickPalette(colored), Is.EqualTo(3));
            Assert.That(NetMessages.ReadPickPalette(data), Is.Zero);
            Assert.That(NetMessages.ReadPickPalette(new[] { (byte)NetKind.Pick, (byte)2 }), Is.Zero);
            Assert.Throws<FormatException>(() => NetMessages.ReadPickPalette(new[] { (byte)NetKind.Pick }));
        }

        [Test]
        public void Input_KeepsTargetAndPayload()
        {
            byte[] data = NetMessages.Input(5, 2, new byte[] { 9, 8, 7 });
            Assert.That(NetMessages.KindOf(data), Is.EqualTo(NetKind.Input));
            Assert.That(NetMessages.InputMatch(data), Is.EqualTo(5));
            Assert.That(NetMessages.InputTarget(data), Is.EqualTo(2));
            Assert.That(NetMessages.InputPayload(data), Is.EqualTo(new byte[] { 9, 8, 7 }));
        }

        [Test]
        public void Checksum_RoundTrips()
        {
            byte[] data = NetMessages.Checksum(3, 1, 1234567, 0xfedcba9876543210UL);
            NetMessages.ReadChecksum(data, out int match, out int player, out int tick, out ulong checksum);
            Assert.That(match, Is.EqualTo(3));
            Assert.That(player, Is.EqualTo(1));
            Assert.That(tick, Is.EqualTo(1234567));
            Assert.That(checksum, Is.EqualTo(0xfedcba9876543210UL));
        }

        [Test]
        public void BrokenData_ThrowsFormatException()
        {
            Assert.Throws<FormatException>(() => NetMessages.KindOf(new byte[0]));
            Assert.Throws<FormatException>(() => NetMessages.ReadWelcome(new[] { (byte)NetKind.Welcome }));
            Assert.Throws<FormatException>(() => NetMessages.ReadChecksum(new[] { (byte)NetKind.Checksum, (byte)1, (byte)2 }, out _, out _, out _, out _));
            Assert.Throws<FormatException>(() => NetMessages.InputTarget(NetMessages.Welcome(1)));
        }

        [Test]
        public void Comm_RoundTrips_AndHasAFixedLength()
        {
            // ピン・エモート・定型文（docs/23 T10-21）。
            byte[] data = NetMessages.Comm(3, 1, 2, 250, true, -12.5f, 33.25f);
            Assert.That(data.Length, Is.EqualTo(NetMessages.CommBytes));
            Assert.That(NetMessages.KindOf(data), Is.EqualTo(NetKind.Comm));
            NetMessages.ReadComm(data, out int sender, out byte kind, out byte id, out int match, out bool fromMatch, out float x, out float y);
            Assert.That(sender, Is.EqualTo(3));
            Assert.That(kind, Is.EqualTo(1));
            Assert.That(id, Is.EqualTo(2));
            Assert.That(match, Is.EqualTo(250));
            Assert.That(fromMatch, Is.True);
            Assert.That(x, Is.EqualTo(-12.5f));
            Assert.That(y, Is.EqualTo(33.25f));
            var longer = new byte[NetMessages.CommBytes + 1];
            Array.Copy(data, longer, data.Length);
            Assert.Throws<FormatException>(() => NetMessages.ReadComm(longer, out _, out _, out _, out _, out _, out _, out _), "長さの違うメッセージを読んだ");
        }

        [Test]
        public void Votes_RoundTrip()
        {
            // 再戦の投票（A-11）。
            NetMessages.ReadVote(NetMessages.Vote(7, true), out int match, out bool wants);
            Assert.That(match, Is.EqualTo(7));
            Assert.That(wants, Is.True);
            NetMessages.ReadVote(NetMessages.Vote(255, false), out match, out wants);
            Assert.That(match, Is.EqualTo(255));
            Assert.That(wants, Is.False);

            NetMessages.ReadVotes(NetMessages.Votes(9, 0b1010_0000_0110, 0b1111_0000_0110, 27), out match, out int voted, out int voters, out byte tenths);
            Assert.That(match, Is.EqualTo(9));
            Assert.That(voted, Is.EqualTo(0b1010_0000_0110));
            Assert.That(voters, Is.EqualTo(0b1111_0000_0110));
            Assert.That(tenths, Is.EqualTo(27));
            NetMessages.ReadVotes(NetMessages.Votes(0, 0, 0, NetMessages.NoCountdown), out _, out _, out _, out tenths);
            Assert.That(tenths, Is.EqualTo(NetMessages.NoCountdown));
        }
    }
}
