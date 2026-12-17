using System;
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
