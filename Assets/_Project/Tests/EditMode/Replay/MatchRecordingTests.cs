using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Airerage.Core.Ai;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Physics;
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
                    // ティック 200〜229 に全員が逆へ歩いたことにする（記録と違う入力。1 人だけだと、のけぞっている間に当たって何も変わらないことがある）。
                    bool changed = t >= 200 && t < 230;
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
        public void ARecordingOfAnotherStateFormat_CanStillBeListed()
        {
            var inputs = new[] { default(PlayerInput) };
            var old = new MatchRecording("b", "{\"stage\":\"x\"}", 1, 0, inputs, null, stateFormat: StateCodec.FormatVersion - 1);
            MatchRecording listed = MatchRecording.FromBytes(old.ToBytes(), allowOtherStateFormat: true);
            Assert.IsFalse(listed.MatchesThisFormat, "一覧には出すが、再生はできない");
            Assert.AreEqual("{\"stage\":\"x\"}", listed.Setup);
        }

        [Test]
        public void Clip_KeepsTheInputsFromTheStart_AndRemembersWhereToStartWatching()
        {
            MatchRecording full = Play(900, out _);
            MatchRecording clip = MatchRecording.FromBytes(full.Clip(300, 600).ToBytes());
            Assert.AreEqual(300, clip.ViewStart);
            Assert.AreEqual(600, clip.TickCount, "見始めより前の入力も残す（ワールドを始めから進め直すため）");
            Assert.AreEqual(full.StartTick, clip.StartTick);
            for (int i = 0; i < clip.CheckpointCount; i++)
            {
                Assert.LessOrEqual(clip.CheckpointAt(i).Key, 600);
            }

            // 切り抜きを再生して、終わりで元の記録の同じ位置と同じ状態になる。
            var straight = new MatchPlayback(full, NewWorld());
            straight.SeekTo(600);
            var clipped = new MatchPlayback(clip, NewWorld());
            clipped.SeekTo(clip.ViewStart);
            Assert.AreEqual(300, clipped.Position);
            Assert.IsTrue(clipped.RunToEnd());
            Assert.AreEqual(straight.World.Checksum(), clipped.World.Checksum());

            Assert.Throws<ArgumentOutOfRangeException>(() => full.Clip(600, 600), "見始めは終わりより前");
            Assert.Throws<ArgumentOutOfRangeException>(() => full.Clip(0, full.TickCount + 1));
            Assert.AreEqual(0, full.ViewStart);
        }

        [Test]
        public void SeekStep_ReachesTheSameStateInSmallSteps()
        {
            MatchRecording recording = Play(700, out ulong finalChecksum);
            var playback = new MatchPlayback(recording, NewWorld(), keyframeInterval: 120);
            int calls = 0;
            while (!playback.SeekStep(650, 37))
            {
                calls++;
                Assert.Less(calls, 100);
            }
            Assert.Greater(calls, 10, "1 回では進めきらない");
            Assert.AreEqual(650, playback.Position);
            playback.SeekStep(100, 37);
            Assert.LessOrEqual(playback.Position, 100, "後ろへはキーフレームから");
            playback.SeekTo(recording.TickCount);
            Assert.AreEqual(finalChecksum, playback.World.Checksum());
            Assert.Throws<ArgumentOutOfRangeException>(() => playback.SeekStep(0, 0));
        }

        [Test]
        public void TimelineScan_FindsTheStart_AndGivesTheViewerKeyframesAhead()
        {
            MatchRecording recording = Play(900, out _);
            var viewer = new MatchPlayback(recording, NewWorld(), keyframeInterval: 120);
            var scan = new ReplayTimelineScan(new MatchPlayback(recording, NewWorld(), keyframeInterval: recording.TickCount + 1), viewer);
            Assert.IsFalse(scan.Done);
            int rounds = 0;
            while (!scan.Advance(50))
            {
                rounds++;
            }
            Assert.AreEqual(17, rounds, "900 ティックを 50 ずつ");
            Assert.AreEqual(1f, scan.Progress);
            Assert.AreEqual(-1, scan.DivergedAt);
            Assert.AreEqual(1 + 900 / 120, viewer.KeyframeCount, "見ている再生はまだ進めていないが、先のキーフレームがある");
            Assert.AreEqual(0, viewer.Position);

            // 試合の始まり（カウントダウン 30 ティックの後）の印。
            Assert.IsTrue(scan.Marks.Count >= 1);
            Assert.AreEqual(ReplayMarkKind.Start, scan.Marks[0].Kind);
            Assert.AreEqual(30, scan.Marks[0].Position);

            // 渡されたキーフレームから飛んだ状態は、始めから進めた状態と同じ。
            var straight = new MatchPlayback(recording, NewWorld());
            straight.SeekTo(845);
            viewer.SeekTo(845);
            Assert.AreEqual(straight.World.Checksum(), viewer.World.Checksum());

            Assert.Throws<ArgumentException>(() => new ReplayTimelineScan(viewer, viewer));
            Assert.Throws<ArgumentException>(() => viewer.AddKeyframe(10, NewWorld()), "ティックの合わないワールドは渡せない");
        }

        [Test]
        public void TimelineScan_MarksKnockouts_WithTheFallenPlayer()
        {
            // 1 人を撃破の範囲の外へ出して、撃破の印が付く。
            var coins = new[] { new CoinSpawnPoint(new Vector2(0f, 6f), 1) };
            SimWorld Make()
            {
                // 壁のない足場（右の端から落ちる）。
                var world = new SimWorld(new BoxTerrain().AddBox(-20f, -1f, 20f, 0f), new StageBounds(-60f, -20f, 60f, 40f), null, Rules(), coins);
                world.AddCharacter(CharacterPresets.Standard(), new Vector3(-12f, GroundY, 0f), 1);
                world.AddCharacter(CharacterPresets.Standard(), new Vector3(12f, GroundY, 0f), -1);
                return world;
            }
            SimWorld live = Make();
            var recorder = new MatchRecorder(live.CharacterCount, live.Tick);
            var inputs = new PlayerInput[2];
            for (int t = 0; t < 600; t++)
            {
                // P2 はずっと右へ走る（足場の外へ落ちて撃破される）。
                inputs[1] = new PlayerInput(PlayerInput.AxisMax, 0, InputButtons.None);
                recorder.Add(live.Tick, inputs);
                live.Step(inputs);
                if (recorder.WantsCheckpoint)
                {
                    recorder.Checkpoint(live.Checksum());
                }
            }
            Assert.Greater(live.GetState(1).Combat.Falls, 0, "前提: P2 が撃破されている");
            MatchRecording recording = recorder.Build("b", "{}");
            var scan = new ReplayTimelineScan(new MatchPlayback(recording, Make()));
            scan.Advance(int.MaxValue);
            bool found = false;
            foreach (ReplayMark mark in scan.Marks)
            {
                found |= mark.Kind == ReplayMarkKind.Knockout && mark.Player == 1;
            }
            Assert.IsTrue(found, string.Join(", ", scan.Marks));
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
