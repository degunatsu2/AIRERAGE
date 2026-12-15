using System;
using System.Collections.Generic;
using Airerage.Core.Input;
using Airerage.Core.Replay;
using NUnit.Framework;

namespace Airerage.Core.Tests.Replay
{
    /// <summary>
    /// リプレイの共有（docs/23_quality_up_plan.md T10-12）の送る側と受け取る側: 何人にでも同じファイルが届き、先に送りすぎない。
    /// 壊れたメッセージ・大きすぎるファイル・ハッシュの合わない中身・試合の記録でない物・違う手順の版は受け取らない。
    /// </summary>
    public class ReplayShareTests
    {
        // 部分がいくつかに分かれる大きさの記録（入力をばらばらにして、圧縮しても小さくならないように）。
        private static byte[] RecordingFile(int ticks, int seed = 7)
        {
            var random = new Random(seed);
            const int players = 4;
            var inputs = new List<PlayerInput>(ticks * players);
            for (int i = 0; i < ticks * players; i++)
            {
                inputs.Add(new PlayerInput((sbyte)random.Next(-127, 128), (sbyte)random.Next(-127, 128), (InputButtons)random.Next(0, 64),
                    (sbyte)random.Next(-127, 128), (sbyte)random.Next(-127, 128)));
            }
            var checkpoints = new List<KeyValuePair<int, ulong>> { new KeyValuePair<int, ulong>(ticks, 42UL) };
            return new MatchRecording("build-a", "{\"Mode\":\"Local\"}", players, 0, inputs, checkpoints).ToBytes();
        }

        // 送る側と受け取る側をつなぐ（信頼性あり・順序ありの通信路のつもりで、送った物をそのまま届ける）。
        private sealed class Wire
        {
            public readonly Queue<byte[]> ToReceiver = new Queue<byte[]>();
            public readonly Queue<byte[]> ToSender = new Queue<byte[]>();
            public int MaxInFlight;
            public int Capacity = int.MaxValue;
        }

        private static void Run(ReplayShareSender sender, int peer, ReplayShareReceiver receiver, Wire wire, int rounds = 1000)
        {
            for (int round = 0; round < rounds && !receiver.Closed; round++)
            {
                sender.Pump((id, data) =>
                {
                    if (id != peer || wire.ToReceiver.Count >= wire.Capacity)
                    {
                        return false;
                    }
                    wire.ToReceiver.Enqueue(data);
                    wire.MaxInFlight = Math.Max(wire.MaxInFlight, wire.ToReceiver.Count);
                    return true;
                });
                // 届けるのは 1 フレームに 1 つずつ（受け取ったと知らせる前に送りすぎないかを見る）。
                if (wire.ToReceiver.Count > 0)
                {
                    receiver.Received(wire.ToReceiver.Dequeue());
                }
                receiver.Pump(data =>
                {
                    wire.ToSender.Enqueue(data);
                    return true;
                });
                while (wire.ToSender.Count > 0)
                {
                    sender.Received(peer, wire.ToSender.Dequeue());
                }
            }
        }

        [Test]
        public void AFileOfSeveralChunks_ArrivesIntact_AndTheSenderNeverRunsAheadOfTheWindow()
        {
            byte[] file = RecordingFile(1200);
            Assert.That(file.Length, Is.GreaterThan(ReplayShareProtocol.ChunkBytes * 3), "部分が 3 つ以上に分かれる大きさでない");
            var sender = new ReplayShareSender(file, "ALICE");
            var receiver = new ReplayShareReceiver();
            var wire = new Wire();
            sender.Connected(3);
            Run(sender, 3, receiver, wire);

            Assert.That(receiver.State, Is.EqualTo(ReplayShareReceiveState.Complete), receiver.Problem.ToString());
            Assert.That(receiver.File, Is.EqualTo(file));
            Assert.That(receiver.SenderName, Is.EqualTo("ALICE"));
            Assert.That(receiver.Recording, Is.Not.Null);
            Assert.That(receiver.Recording.Build, Is.EqualTo("build-a"));
            Assert.That(receiver.Progress, Is.EqualTo(1f));
            Assert.That(receiver.Closed, Is.True);
            Assert.That(sender.Delivered, Is.EqualTo(1));
            Assert.That(sender.Failed, Is.EqualTo(0));
            Assert.That(sender.Sending, Is.EqualTo(0));
            Assert.That(wire.MaxInFlight, Is.LessThanOrEqualTo(ReplayShareProtocol.Window + 1), "受け取った知らせを待たずに送りすぎた（知らせ + 窓）");
        }

        [Test]
        public void SeveralFriends_EachGetTheSameFile_InTurn()
        {
            byte[] file = RecordingFile(700, seed: 3);
            var sender = new ReplayShareSender(file, "HOST");
            for (int friend = 0; friend < 3; friend++)
            {
                var receiver = new ReplayShareReceiver();
                sender.Connected(friend);
                Run(sender, friend, receiver, new Wire());
                Assert.That(receiver.State, Is.EqualTo(ReplayShareReceiveState.Complete), $"{friend + 1} 人目: {receiver.Problem}");
                Assert.That(receiver.File, Is.EqualTo(file));
                sender.Disconnected(friend);
            }
            Assert.That(sender.Delivered, Is.EqualTo(3));
            Assert.That(sender.Failed, Is.EqualTo(0), "受け取り終えた後に切れたのを失敗に数えた");
        }

        [Test]
        public void WhenTheWireIsBusy_TheSenderWaits_AndResumesLater()
        {
            byte[] file = RecordingFile(900, seed: 11);
            var sender = new ReplayShareSender(file, "BOB");
            var receiver = new ReplayShareReceiver();
            var wire = new Wire { Capacity = 1 };
            sender.Connected(0);
            Run(sender, 0, receiver, wire, rounds: 5000);
            Assert.That(receiver.State, Is.EqualTo(ReplayShareReceiveState.Complete), receiver.Problem.ToString());
            Assert.That(receiver.File, Is.EqualTo(file));
        }

        [Test]
        public void ACorruptedChunk_FailsTheHashCheck_AndTheSenderHearsWhy()
        {
            byte[] file = RecordingFile(300, seed: 5);
            var sender = new ReplayShareSender(file, "EVE");
            var receiver = new ReplayShareReceiver();
            sender.Connected(0);
            bool flipped = false;
            for (int round = 0; round < 1000 && !receiver.Closed; round++)
            {
                sender.Pump((id, data) =>
                {
                    if (!flipped && ReplayShareProtocol.TryRead(data, out ReplayShareMessage m, out _) && m.Kind == ReplayShareMessageKind.Chunk)
                    {
                        // 中身の 1 バイトを変える（形は正しいまま）。
                        data = (byte[])data.Clone();
                        data[data.Length - 1] ^= 0x5A;
                        flipped = true;
                    }
                    receiver.Received(data);
                    return true;
                });
                receiver.Pump(data =>
                {
                    sender.Received(0, data);
                    return true;
                });
            }
            Assert.That(receiver.State, Is.EqualTo(ReplayShareReceiveState.Failed));
            Assert.That(receiver.Problem, Is.EqualTo(ReplayShareProblem.HashMismatch));
            Assert.That(receiver.File, Is.Null);
            Assert.That(sender.Failed, Is.EqualTo(1));
            Assert.That(sender.LastProblem, Is.EqualTo(ReplayShareProblem.HashMismatch));
        }

        [Test]
        public void SomethingThatIsNotARecording_IsRefused_EvenWithTheRightHash()
        {
            var junk = new byte[20000];
            new Random(9).NextBytes(junk);
            var sender = new ReplayShareSender(junk, "MALLORY");
            var receiver = new ReplayShareReceiver();
            sender.Connected(0);
            Run(sender, 0, receiver, new Wire());
            Assert.That(receiver.State, Is.EqualTo(ReplayShareReceiveState.Failed));
            Assert.That(receiver.Problem, Is.EqualTo(ReplayShareProblem.NotARecording));
            Assert.That(sender.LastProblem, Is.EqualTo(ReplayShareProblem.NotARecording));
        }

        [Test]
        public void AnOfferLargerThanTheLimit_IsRefusedBeforeAnythingIsAllocated()
        {
            // 送る側の確かめを通らない大きさの知らせを、手で作る。
            byte[] offer = ReplayShareProtocol.Offer(1000, new byte[ReplayShareProtocol.HashBytes], "X");
            BitConverter.GetBytes(ReplayShareProtocol.MaxFileBytes + 1).CopyTo(offer, 6);
            var receiver = new ReplayShareReceiver();
            receiver.Received(offer);
            Assert.That(receiver.State, Is.EqualTo(ReplayShareReceiveState.Failed));
            Assert.That(receiver.Problem, Is.EqualTo(ReplayShareProblem.TooLarge));
            Assert.That(receiver.Length, Is.EqualTo(0));
        }

        [Test]
        public void MalformedMessages_AreRejected()
        {
            byte[] file = RecordingFile(200);
            byte[] chunk = ReplayShareProtocol.Chunk(0, file, file.Length);
            Assert.That(ReplayShareProtocol.TryRead(chunk, out ReplayShareMessage ok, out _), Is.True);
            Assert.That(ok.Index, Is.EqualTo(0));

            // 短すぎる・印が違う・長さが合わない・知らない種類。
            Assert.That(ReplayShareProtocol.TryRead(new byte[3], out _, out ReplayShareProblem p1), Is.False);
            Assert.That(p1, Is.EqualTo(ReplayShareProblem.BadMessage));
            byte[] badMagic = (byte[])chunk.Clone();
            badMagic[0] = (byte)'Z';
            Assert.That(ReplayShareProtocol.TryRead(badMagic, out _, out _), Is.False);
            byte[] truncated = new byte[chunk.Length - 1];
            Array.Copy(chunk, truncated, truncated.Length);
            Assert.That(ReplayShareProtocol.TryRead(truncated, out _, out _), Is.False);
            byte[] unknown = ReplayShareProtocol.Ack(1);
            unknown[5] = 99;
            Assert.That(ReplayShareProtocol.TryRead(unknown, out _, out _), Is.False);
            byte[] negativeAck = ReplayShareProtocol.Ack(0);
            BitConverter.GetBytes(-5).CopyTo(negativeAck, 6);
            Assert.That(ReplayShareProtocol.TryRead(negativeAck, out _, out _), Is.False);

            // 手順の版が違う。
            byte[] newer = ReplayShareProtocol.Ack(1);
            newer[4] = ReplayShareProtocol.Version + 1;
            Assert.That(ReplayShareProtocol.TryRead(newer, out _, out ReplayShareProblem p2), Is.False);
            Assert.That(p2, Is.EqualTo(ReplayShareProblem.ProtocolMismatch));
            var receiver = new ReplayShareReceiver();
            receiver.Received(newer);
            Assert.That(receiver.Problem, Is.EqualTo(ReplayShareProblem.ProtocolMismatch));

            // 順番を飛ばした部分は壊れているとみなす。
            var skipping = new ReplayShareReceiver();
            skipping.Received(ReplayShareProtocol.Offer(file.Length, ReplayShareProtocol.HashOf(file, file.Length), "A"));
            if (ReplayShareProtocol.ChunkCountOf(file.Length) > 1)
            {
                skipping.Received(ReplayShareProtocol.Chunk(1, file, file.Length));
                Assert.That(skipping.Problem, Is.EqualTo(ReplayShareProblem.BadMessage));
            }
        }

        [Test]
        public void TheSendersName_IsCleaned()
        {
            Assert.That(ReplayShareProtocol.CleanName("  BOB  "), Is.EqualTo("BOB"));
            Assert.That(ReplayShareProtocol.CleanName("A\u0007B\nC<color>"), Is.EqualTo("ABCcolor"));
            Assert.That(ReplayShareProtocol.CleanName(new string('W', 40)).Length, Is.EqualTo(ReplayShareProtocol.MaxNameLength));
            Assert.That(ReplayShareProtocol.CleanName(null), Is.EqualTo("?"));
            Assert.That(ReplayShareProtocol.CleanName("\u0001\u0002"), Is.EqualTo("?"));
        }

        [Test]
        public void ADisconnectInTheMiddle_CountsAsFailed_ButAfterDeliveryItDoesNot()
        {
            byte[] file = RecordingFile(800);
            var sender = new ReplayShareSender(file, "S");
            sender.Connected(0);
            sender.Pump((id, data) => true);
            sender.Disconnected(0);
            Assert.That(sender.Failed, Is.EqualTo(1));
            Assert.That(sender.LastProblem, Is.EqualTo(ReplayShareProblem.Disconnected));

            var receiver = new ReplayShareReceiver();
            receiver.Received(ReplayShareProtocol.Offer(file.Length, ReplayShareProtocol.HashOf(file, file.Length), "S"));
            receiver.Fail(ReplayShareProblem.Disconnected);
            Assert.That(receiver.State, Is.EqualTo(ReplayShareReceiveState.Failed));
            Assert.That(receiver.Closed, Is.True, "切れたのに、相手へ知らせようとして待っている");
        }

        [Test]
        public void TheSenderRejectsAnEmptyOrOversizedFile()
        {
            Assert.Throws<ArgumentException>(() => new ReplayShareSender(new byte[0], "A"));
            Assert.Throws<ArgumentException>(() => new ReplayShareSender(new byte[ReplayShareProtocol.MaxFileBytes + 1], "A"));
        }
    }
}
