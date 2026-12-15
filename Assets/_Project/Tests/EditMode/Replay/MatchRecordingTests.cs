using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Airerage.Core.Ai;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Replay;
using Airerage.Core.Simulation;
using Airerage.Core.Tests.Support;
using NUnit.Framework;

namespace Airerage.Core.Tests.Replay
{
    /// <summary>
    /// 試合の記録（docs/23_quality_up_plan.md T10-9）: CPU 4 体の試合を記録し、ファイルの形にして読み直し、同じ設定で作った別のワールドで
    /// 再生すると、チェックサムがすべて合う。入力が 1 つでも違えば、ずれたティックが分かる。壊れたファイル・違う版は読まない。
    /// </summary>
    public class MatchRecordingTests
    {
        private const float GroundY = 0.91f;
        private const int Seed = 12345;

        private static MatchRules Rules()
        {
            return new MatchRules
            {
                CountdownTicks = 30,
                DurationTicks = 60 * 20,
                Seed = Seed,
            };
        }

        private static SimWorld NewWorld()
        {
            var coins = new[]
            {
                new CoinSpawnPoint(new Vector2(-6f, 3f), 1), new CoinSpawnPoint(new Vector2(0f, 6f), 5), new CoinSpawnPoint(new Vector2(6f, 3f), 3),
            };
            var world = new SimWorld(TestArenas.Playground(), new StageBounds(-60f, -20f, 60f, 40f), null, Rules(), coins);
            CharacterConfig[] configs = { CharacterPresets.Standard(), CharacterPresets.StormRunner(), CharacterPresets.Solderer(), CharacterPresets.Thief() };
            for (int p = 0; p < configs.Length; p++)
            {
                world.AddCharacter(configs[p], new Vector3(-12f + p * 8f, GroundY, 0f), p < 2 ? 1 : -1);
            }
            return world;
        }

        // CPU に試合をさせて記録する（CPU の入力は毎ティックの全員の入力として加える。ローカルの試合と同じ）。
        private static MatchRecording Play(int ticks, out ulong finalChecksum, int checkpointInterval = MatchRecorder.DefaultCheckpointInterval)
        {
            SimWorld world = NewWorld();
            var cpus = new CpuPlayer[world.CharacterCount];
            for (int p = 0; p < cpus.Length; p++)
            {
                cpus[p] = new CpuPlayer(p, CpuTuning.For(CpuLevel.Hell), Seed + p);
            }
            var recorder = new MatchRecorder(world.CharacterCount, world.Tick, checkpointInterval);
            var inputs = new PlayerInput[world.CharacterCount];
            for (int t = 0; t < ticks; t++)
            {
                for (int p = 0; p < inputs.Length; p++)
                {
                    inputs[p] = cpus[p].Think(world);
                }
                recorder.Add(world.Tick, inputs);
                world.Step(inputs);
                if (recorder.WantsCheckpoint)
                {
                    recorder.Checkpoint(world.Checksum());
                }
            }
            finalChecksum = world.Checksum();
            recorder.Checkpoint(finalChecksum);
            return recorder.Build("test-build", "{\"stage\":\"test\"}");
        }

        [Test]
        public void RecordedMatch_ReplaysToTheSameStateAfterARoundTripThroughTheFile()
        {
            MatchRecording recording = Play(900, out ulong finalChecksum);
            byte[] bytes = recording.ToBytes();
            MatchRecording loaded = MatchRecording.FromBytes(bytes);

            Assert.AreEqual(4, loaded.PlayerCount);
            Assert.AreEqual(900, loaded.TickCount);
            Assert.AreEqual("test-build", loaded.Build);
            Assert.AreEqual("{\"stage\":\"test\"}", loaded.Setup);
            Assert.AreEqual(15, loaded.CheckpointCount, "1 秒ごとのチェックサム（最後のティックは間隔に当たるので重ねない）");
            for (int t = 0; t < loaded.TickCount; t++)
            {
                for (int p = 0; p < loaded.PlayerCount; p++)
                {
                    Assert.AreEqual(recording.InputAt(t, p), loaded.InputAt(t, p), $"ティック {t} のプレイヤー {p}");
                }
            }

            var playback = new MatchPlayback(loaded, NewWorld());
            Assert.IsTrue(playback.RunToEnd(), $"チェックサムが {playback.DivergedAt} ティックで違った");
            Assert.AreEqual(15, playback.VerifiedCheckpoints);
            Assert.AreEqual(finalChecksum, playback.World.Checksum());
            // 4 人の 15 秒の試合（CPU は毎ティック照準を動かす）が数十 KB に収まる。
            Assert.Less(bytes.Length, 40 * 1024, $"記録の大きさ {bytes.Length} バイト");
        }

        [Test]
        public void ADifferentInput_IsDetectedAtTheNextCheckpoint()
        {
            MatchRecording recording = Play(600, out _, checkpointInterval: 60);
            var inputs = new List<PlayerInput>();
            for (int t = 0; t < recording.TickCount; t++)
            {
                for (int p = 0; p < recording.PlayerCount; p++)
                {
                    PlayerInput input = recording.InputAt(t, p);
                    // ティック 200〜229 にプレイヤー 1 が逆へ歩いたことにする（記録と違う入力）。
                    bool changed = t >= 200 && t < 230 && p == 1;
                    inputs.Add(changed ? new PlayerInput((sbyte)(input.MoveX == 0 ? 127 : -input.MoveX), input.MoveY, input.Buttons, input.AimX, input.AimY, input.AimReach) : input);
                }
            }
            var checkpoints = new List<KeyValuePair<int, ulong>>();
            for (int i = 0; i < recording.CheckpointCount; i++)
            {
                checkpoints.Add(recording.CheckpointAt(i));
            }
            var tampered = new MatchRecording(recording.Build, recording.Setup, recording.PlayerCount, recording.StartTick, inputs, checkpoints);

            var playback = new MatchPlayback(tampered, NewWorld());
            Assert.IsFalse(playback.RunToEnd());
            Assert.AreEqual(240, playback.DivergedAt, "入力を変えたティック（200〜229）の次のチェックサム（1 秒ごと）で分かる");
        }

        [Test]
        public void SeekingBackAndForth_GivesTheSameStateAsPlayingStraight()
        {
            MatchRecording recording = Play(900, out _);
            var straight = new MatchPlayback(recording, NewWorld(), keyframeInterval: 120);
            straight.SeekTo(700);
            ulong at700 = straight.World.Checksum();
            straight.SeekTo(250);
            ulong at250 = straight.World.Checksum();

            var other = new MatchPlayback(recording, NewWorld(), keyframeInterval: 120);
            other.SeekTo(250);
            Assert.AreEqual(at250, other.World.Checksum(), "後ろへ戻った状態がまっすぐ進めた状態と同じ");
            other.SeekTo(700);
            Assert.AreEqual(at700, other.World.Checksum());
            straight.SeekTo(recording.TickCount);
            Assert.IsTrue(straight.IsAtEnd);
            Assert.IsFalse(straight.Diverged);
        }

        [Test]
        public void BrokenFiles_AreRejectedWithAReason()
        {
            byte[] bytes = Play(120, out _).ToBytes();

            var notAReplay = Assert.Throws<MatchRecordingException>(() => MatchRecording.FromBytes(System.Text.Encoding.ASCII.GetBytes("airerage-input-recording 2\n")));
            Assert.AreEqual(MatchRecordingProblem.NotARecording, notAReplay.Problem);

            byte[] truncated = new byte[bytes.Length / 2];
            Array.Copy(bytes, truncated, truncated.Length);
            Assert.AreEqual(MatchRecordingProblem.Corrupt, Assert.Throws<MatchRecordingException>(() => MatchRecording.FromBytes(truncated)).Problem);

            byte[] flipped = (byte[])bytes.Clone();
            flipped[flipped.Length - 3] ^= 0x40;
            Assert.AreEqual(MatchRecordingProblem.Corrupt, Assert.Throws<MatchRecordingException>(() => MatchRecording.FromBytes(flipped)).Problem);

            byte[] newer = (byte[])bytes.Clone();
            newer[8] = (byte)(MatchRecording.FormatVersion + 1);
            Assert.AreEqual(MatchRecordingProblem.NewerFormat, Assert.Throws<MatchRecordingException>(() => MatchRecording.FromBytes(newer)).Problem);
        }

        [Test]
        public void ARecordingOfAnotherStateFormat_IsRejectedAsOlder()
        {
            var inputs = new[] { default(PlayerInput) };
            var old = new MatchRecording("b", "{}", 1, 0, inputs, null, stateFormat: StateCodec.FormatVersion - 1);
            Assert.IsFalse(old.MatchesThisFormat);
            var error = Assert.Throws<MatchRecordingException>(() => MatchRecording.FromBytes(old.ToBytes()));
            Assert.AreEqual(MatchRecordingProblem.OlderFormat, error.Problem);
        }

        [Test]
        public void Recorder_RejectsSkippedTicks_AndStopsAtItsLimit()
        {
            var recorder = new MatchRecorder(2, 10, checkpointInterval: 2, maxTicks: 3);
            var inputs = new PlayerInput[2];
            Assert.IsTrue(recorder.Add(10, inputs));
            Assert.Throws<InvalidOperationException>(() => recorder.Add(12, inputs), "ティックを飛ばさない");
            Assert.Throws<InvalidOperationException>(() => recorder.Add(10, inputs), "同じティックを重ねない");
            Assert.IsFalse(recorder.WantsCheckpoint);
            Assert.IsTrue(recorder.Add(11, inputs));
            Assert.IsTrue(recorder.WantsCheckpoint);
            recorder.Checkpoint(7UL);
            recorder.Checkpoint(8UL);
            Assert.IsFalse(recorder.WantsCheckpoint);
            Assert.IsTrue(recorder.Add(12, inputs));
            Assert.IsTrue(recorder.IsFull);
            Assert.IsFalse(recorder.Add(13, inputs), "上限を超えた分は加えない");

            MatchRecording recording = MatchRecording.FromBytes(recorder.Build("", "").ToBytes());
            Assert.AreEqual(3, recording.TickCount);
            Assert.AreEqual(10, recording.StartTick);
            Assert.IsTrue(recording.TryGetCheckpoint(2, out ulong sum));
            Assert.AreEqual(7UL, sum, "同じティックに 2 回は残さない");
        }

        [Test]
        public void Write_AndRead_WorkOnStreams()
        {
            MatchRecording recording = Play(60, out _);
            using (var stream = new MemoryStream())
            {
                recording.Write(stream);
                stream.Position = 0;
                MatchRecording loaded = MatchRecording.Read(stream);
                Assert.AreEqual(recording.TickCount, loaded.TickCount);
                Assert.AreEqual(recording.CheckpointCount, loaded.CheckpointCount);
            }
        }
    }
}
