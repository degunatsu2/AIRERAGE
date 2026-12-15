using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Airerage.Core.Common;
using Airerage.Core.Input;
using Airerage.Core.Simulation;

namespace Airerage.Core.Replay
{
    /// <summary>
    /// 試合の記録（docs/23_quality_up_plan.md T10-9）。リプレイ（V-4）・ハイライト（V-2）・最後の撃破のスロー（V-1）・共有（O-4）・
    /// 切断からの復帰（A-12）の共通の部品。
    /// - 決定論のシミュレーションなので、試合の始めの設定と、全員のティックごとの「確定した」入力だけを持つ（状態は持たない）。
    ///   同じ版のビルドで同じ設定から同じ入力を流せば、同じ試合になる（Deterministic Lockstep の考え方。docs/23 6.9）。
    /// - 始めの設定（ステージ・ルール・キャラクターの調整値・出現位置など）は Runtime が JSON にして Setup に入れる（Core は中身を読まない）。
    /// - 決まったティックごとに、そのティックを進めた後のワールドのチェックサム（Checkpoints）を持つ。再生でチェックサムが違ったら、
    ///   黙って違う試合を見せずに「ずれた」と分かる（MatchPlayback）。
    /// - 版: 形式の版（FormatVersion）と状態の形式の版（StateCodec.FormatVersion）とビルドの指紋（Build）を頭に書く。形式か状態の版が
    ///   違う記録は読まない（MatchRecordingException）。ビルドの指紋が違う記録は読めるが、再生すると結果が違うことがあるので、Runtime が
    ///   「この版では再生できません」と出す。
    /// - ファイル: 先頭の 8 バイトの印と形式の版（圧縮しない）、その後に Deflate で圧縮した中身。中身の最後に中身のハッシュ（FNV-1a 64）を
    ///   書き、読むときに確かめる（壊れたファイルを黙って読まない）。入力はプレイヤーごとに「同じ入力が続く数」でまとめる。
    /// - 版 1・2 は Sandbox の 1 人分の入力の記録（InputRecording）。試合の記録はその続きの版 3 にした。版 4 で見始めのティック（ViewStart。
    ///   リプレイのクリップ。docs/23 T10-10）を足した。版 3 の記録も読める（見始めは 0）。
    /// </summary>
    public sealed class MatchRecording
    {
        /// <summary>形式の版。</summary>
        public const int FormatVersion = 4;

        /// <summary>読める形式のいちばん古い版（版 3 は見始めのティックがない）。</summary>
        public const int OldestReadableVersion = 3;

        /// <summary>同じ人数でいちばん多いプレイヤーの数（チーム対戦は 8 人）。</summary>
        public const int MaxPlayers = 8;

        /// <summary>読む記録の長さの上限（60 分）。それより長い記録は壊れているか、別の物とみなす。</summary>
        public const int MaxTicks = SimTime.TicksPerSecond * 60 * 60;

        // 始めの設定とビルドの指紋の長さの上限（文字数）。共有されたファイル（O-4）を読むときに、大きすぎる物を読まない。
        private const int MaxSetupLength = 1 << 20;
        private const int MaxBuildLength = 128;

        // 圧縮を解いた中身の大きさの上限（バイト）。圧縮の爆弾を読まない。
        private const long MaxPayloadBytes = 64L << 20;

        // 中身の終わりの印。
        private const uint EndMark = 0x454E4421;

        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("AIRREPLY");

        private readonly PlayerInput[] _inputs;
        private readonly int[] _checkpointTicks;
        private readonly ulong[] _checkpointSums;

        /// <param name="inputs">ティックの順・プレイヤーの番号の順に並べた入力（数は playerCount × ティック数）。写して持つ。</param>
        /// <param name="checkpoints">（記録の始めから数えたティックの数、そのティックを進めた後のチェックサム）。ティック数は 1 以上で増えていく順。</param>
        /// <param name="viewStart">再生を見せ始める所（記録の始めから数えたティックの数。0〜ティック数）。それより前は見せずに進める（クリップ）。</param>
        public MatchRecording(string build, string setup, int playerCount, int startTick, IReadOnlyList<PlayerInput> inputs,
            IReadOnlyList<KeyValuePair<int, ulong>> checkpoints, int stateFormat = StateCodec.FormatVersion, int tickRate = SimTime.TicksPerSecond,
            int viewStart = 0)
        {
            if (playerCount < 1 || playerCount > MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(playerCount), playerCount, $"人数は 1〜{MaxPlayers} 人です");
            }
            if (inputs == null)
            {
                throw new ArgumentNullException(nameof(inputs));
            }
            if (inputs.Count % playerCount != 0)
            {
                throw new ArgumentException($"入力の数（{inputs.Count}）が人数（{playerCount}）で割り切れません", nameof(inputs));
            }
            if (inputs.Count / playerCount > MaxTicks)
            {
                throw new ArgumentException($"記録が長すぎます（{inputs.Count / playerCount} ティック。上限 {MaxTicks}）", nameof(inputs));
            }
            if (startTick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(startTick), startTick, "始めのティックは 0 以上です");
            }
            Build = build ?? string.Empty;
            Setup = setup ?? string.Empty;
            if (Build.Length > MaxBuildLength)
            {
                throw new ArgumentException($"ビルドの指紋が長すぎます（{Build.Length} 文字）", nameof(build));
            }
            if (Setup.Length > MaxSetupLength)
            {
                throw new ArgumentException($"始めの設定が長すぎます（{Setup.Length} 文字）", nameof(setup));
            }
            PlayerCount = playerCount;
            StartTick = startTick;
            StateFormat = stateFormat;
            TickRate = tickRate;
            _inputs = new PlayerInput[inputs.Count];
            for (int i = 0; i < _inputs.Length; i++)
            {
                _inputs[i] = inputs[i];
            }
            int count = checkpoints?.Count ?? 0;
            _checkpointTicks = new int[count];
            _checkpointSums = new ulong[count];
            int previous = 0;
            for (int i = 0; i < count; i++)
            {
                int tick = checkpoints[i].Key;
                if (tick <= previous || tick > TickCount)
                {
                    throw new ArgumentException($"チェックサムのティック（{tick}）が増える順でないか、記録の外です（1〜{TickCount}）", nameof(checkpoints));
                }
                _checkpointTicks[i] = tick;
                _checkpointSums[i] = checkpoints[i].Value;
                previous = tick;
            }
            if (viewStart < 0 || viewStart > TickCount)
            {
                throw new ArgumentOutOfRangeException(nameof(viewStart), viewStart, $"見始めのティックは 0〜{TickCount} です");
            }
            ViewStart = viewStart;
        }

        /// <summary>
        /// 記録の一部を見せるクリップ（docs/23 T10-10 の編集）。決定論の再生は始めから進めるので、入力は始めから end ティックまで残し、
        /// 見せ始める所を viewStart にする（それより後の入力とチェックサムは捨てる）。end は 1〜ティック数、viewStart は 0〜end − 1。
        /// </summary>
        public MatchRecording Clip(int viewStart, int end)
        {
            if (end < 1 || end > TickCount)
            {
                throw new ArgumentOutOfRangeException(nameof(end), end, $"クリップの終わりは 1〜{TickCount} です");
            }
            if (viewStart < 0 || viewStart >= end)
            {
                throw new ArgumentOutOfRangeException(nameof(viewStart), viewStart, $"クリップの始めは 0〜{end - 1} です");
            }
            var inputs = new PlayerInput[end * PlayerCount];
            Array.Copy(_inputs, inputs, inputs.Length);
            var checkpoints = new List<KeyValuePair<int, ulong>>();
            for (int i = 0; i < _checkpointTicks.Length && _checkpointTicks[i] <= end; i++)
            {
                checkpoints.Add(new KeyValuePair<int, ulong>(_checkpointTicks[i], _checkpointSums[i]));
            }
            return new MatchRecording(Build, Setup, PlayerCount, StartTick, inputs, checkpoints, StateFormat, TickRate, viewStart);
        }

        /// <summary>記録したビルドの指紋（Runtime の BuildFingerprint。空でもよい）。</summary>
        public string Build { get; }

        /// <summary>始めの設定（Runtime の JSON。Core は読まない）。</summary>
        public string Setup { get; }

        public int PlayerCount { get; }

        /// <summary>最初の入力を処理する前のワールドのティック。</summary>
        public int StartTick { get; }

        /// <summary>記録したときの状態の形式の版（StateCodec.FormatVersion）。</summary>
        public int StateFormat { get; }

        public int TickRate { get; }

        /// <summary>再生を見せ始める所（記録の始めから数えたティックの数。クリップでなければ 0）。</summary>
        public int ViewStart { get; }

        /// <summary>記録したティックの数。</summary>
        public int TickCount => _inputs.Length / PlayerCount;

        /// <summary>チェックサムの数。</summary>
        public int CheckpointCount => _checkpointTicks.Length;

        /// <summary>記録の時間（秒）。</summary>
        public float Seconds => TickCount * SimTime.DeltaTime;

        /// <summary>記録の始めから index 番目（0 から）のティックの、プレイヤー player の入力。</summary>
        public PlayerInput InputAt(int index, int player)
        {
            if ((uint)index >= (uint)TickCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"ティックは 0〜{TickCount - 1} です");
            }
            if ((uint)player >= (uint)PlayerCount)
            {
                throw new ArgumentOutOfRangeException(nameof(player), player, $"プレイヤーは 0〜{PlayerCount - 1} です");
            }
            return _inputs[index * PlayerCount + player];
        }

        /// <summary>記録の始めから index 番目のティックの全員の入力を into に写す（into の長さは人数以上）。</summary>
        public void CopyInputs(int index, PlayerInput[] into)
        {
            if (into == null)
            {
                throw new ArgumentNullException(nameof(into));
            }
            if (into.Length < PlayerCount)
            {
                throw new ArgumentException($"配列が人数（{PlayerCount}）より短い", nameof(into));
            }
            if ((uint)index >= (uint)TickCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"ティックは 0〜{TickCount - 1} です");
            }
            Array.Copy(_inputs, index * PlayerCount, into, 0, PlayerCount);
        }

        /// <summary>i 番目のチェックサムの（記録の始めから数えたティックの数、チェックサム）。</summary>
        public KeyValuePair<int, ulong> CheckpointAt(int i)
        {
            return new KeyValuePair<int, ulong>(_checkpointTicks[i], _checkpointSums[i]);
        }

        /// <summary>記録の始めから ticks ティックを進めた後のチェックサムを持っていれば返す。</summary>
        public bool TryGetCheckpoint(int ticks, out ulong checksum)
        {
            int i = Array.BinarySearch(_checkpointTicks, ticks);
            if (i >= 0)
            {
                checksum = _checkpointSums[i];
                return true;
            }
            checksum = 0;
            return false;
        }

        /// <summary>このビルドで再生できる形か（状態の形式とティックレートが同じ）。ビルドの指紋は Runtime が比べる。</summary>
        public bool MatchesThisFormat => StateFormat == StateCodec.FormatVersion && TickRate == SimTime.TicksPerSecond;

        public byte[] ToBytes()
        {
            using (var output = new MemoryStream())
            {
                Write(output);
                return output.ToArray();
            }
        }

        public void Write(Stream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }
            byte[] payload = PayloadBytes();
            output.Write(Magic, 0, Magic.Length);
            WriteInt32(output, FormatVersion);
            using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
            {
                deflate.Write(payload, 0, payload.Length);
            }
        }

        /// <summary>ToBytes の形を読む。形が違うか壊れていれば MatchRecordingException。</summary>
        public static MatchRecording FromBytes(byte[] bytes, bool allowOtherStateFormat = false)
        {
            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }
            using (var input = new MemoryStream(bytes, writable: false))
            {
                return Read(input, allowOtherStateFormat);
            }
        }

        /// <summary>
        /// Write の形を読む。形が違うか壊れていれば MatchRecordingException。allowOtherStateFormat なら、状態の形式の版やティックレートが
        /// 違う記録も読む（リプレイの一覧に日時・ステージ・人を出すため。MatchesThisFormat が false になり、再生はできない）。
        /// </summary>
        public static MatchRecording Read(Stream input, bool allowOtherStateFormat = false)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }
            byte[] payload = ReadPayload(input, out int version);
            try
            {
                return ParsePayload(payload, version, allowOtherStateFormat);
            }
            catch (EndOfStreamException e)
            {
                throw new MatchRecordingException(MatchRecordingProblem.Corrupt, "記録が途中で終わっています", e);
            }
            catch (ArgumentException e)
            {
                throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"記録の中身が正しくありません: {e.Message}", e);
            }
        }

        // ---- 書く ----

        private byte[] PayloadBytes()
        {
            using (var body = new MemoryStream())
            {
                using (var writer = new BinaryWriter(body, new UTF8Encoding(false), leaveOpen: true))
                {
                    writer.Write(StateFormat);
                    writer.Write(TickRate);
                    writer.Write(Build);
                    writer.Write(Setup);
                    writer.Write(PlayerCount);
                    writer.Write(StartTick);
                    writer.Write(TickCount);
                    // 入力はプレイヤーごとに、同じ入力が続く数でまとめる（たいていの入力は何ティックも続く）。
                    for (int p = 0; p < PlayerCount; p++)
                    {
                        int t = 0;
                        while (t < TickCount)
                        {
                            PlayerInput input = _inputs[t * PlayerCount + p];
                            int run = 1;
                            while (t + run < TickCount && _inputs[(t + run) * PlayerCount + p].Equals(input))
                            {
                                run++;
                            }
                            WriteInput(writer, input);
                            WriteVarInt(writer, run);
                            t += run;
                        }
                    }
                    WriteVarInt(writer, CheckpointCount);
                    int previous = 0;
                    for (int i = 0; i < CheckpointCount; i++)
                    {
                        WriteVarInt(writer, _checkpointTicks[i] - previous);
                        writer.Write(_checkpointSums[i]);
                        previous = _checkpointTicks[i];
                    }
                    WriteVarInt(writer, ViewStart);
                    writer.Write(EndMark);
                }
                ulong hash = Fnv(body.GetBuffer(), (int)body.Length);
                body.Position = body.Length;
                byte[] hashBytes = BitConverter.GetBytes(hash);
                if (!BitConverter.IsLittleEndian)
                {
                    Array.Reverse(hashBytes);
                }
                body.Write(hashBytes, 0, hashBytes.Length);
                return body.ToArray();
            }
        }

        private static void WriteInput(BinaryWriter writer, PlayerInput input)
        {
            writer.Write(input.MoveX);
            writer.Write(input.MoveY);
            writer.Write((ushort)input.Buttons);
            writer.Write(input.AimX);
            writer.Write(input.AimY);
            writer.Write(input.AimReach);
        }

        private static void WriteVarInt(BinaryWriter writer, int value)
        {
            uint v = (uint)value;
            while (v >= 0x80)
            {
                writer.Write((byte)(v | 0x80));
                v >>= 7;
            }
            writer.Write((byte)v);
        }

        private static void WriteInt32(Stream output, int value)
        {
            output.WriteByte((byte)value);
            output.WriteByte((byte)(value >> 8));
            output.WriteByte((byte)(value >> 16));
            output.WriteByte((byte)(value >> 24));
        }

        // ---- 読む ----

        private static byte[] ReadPayload(Stream input, out int version)
        {
            var head = new byte[Magic.Length + 4];
            int read = 0;
            while (read < head.Length)
            {
                int n = input.Read(head, read, head.Length - read);
                if (n <= 0)
                {
                    break;
                }
                read += n;
            }
            for (int i = 0; i < Magic.Length; i++)
            {
                if (read < Magic.Length || head[i] != Magic[i])
                {
                    throw new MatchRecordingException(MatchRecordingProblem.NotARecording, "試合の記録ではありません");
                }
            }
            if (read < head.Length)
            {
                throw new MatchRecordingException(MatchRecordingProblem.Corrupt, "記録が途中で終わっています");
            }
            version = head[Magic.Length] | head[Magic.Length + 1] << 8 | head[Magic.Length + 2] << 16 | head[Magic.Length + 3] << 24;
            if (version < OldestReadableVersion || version > FormatVersion)
            {
                throw new MatchRecordingException(version > FormatVersion ? MatchRecordingProblem.NewerFormat : MatchRecordingProblem.OlderFormat,
                    $"対応していない記録の形式の版です（{version}。このビルドは {OldestReadableVersion}〜{FormatVersion}）");
            }
            using (var payload = new MemoryStream())
            {
                try
                {
                    using (var deflate = new DeflateStream(input, CompressionMode.Decompress, leaveOpen: true))
                    {
                        var buffer = new byte[16384];
                        while (true)
                        {
                            int n = deflate.Read(buffer, 0, buffer.Length);
                            if (n <= 0)
                            {
                                break;
                            }
                            payload.Write(buffer, 0, n);
                            if (payload.Length > MaxPayloadBytes)
                            {
                                throw new MatchRecordingException(MatchRecordingProblem.Corrupt, "記録の中身が大きすぎます");
                            }
                        }
                    }
                }
                catch (InvalidDataException e)
                {
                    throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"記録の圧縮が壊れています: {e.Message}", e);
                }
                if (payload.Length < 8)
                {
                    throw new MatchRecordingException(MatchRecordingProblem.Corrupt, "記録が途中で終わっています");
                }
                byte[] bytes = payload.ToArray();
                int bodyLength = bytes.Length - 8;
                ulong stored = BitConverter.ToUInt64(LittleEndian(bytes, bodyLength), 0);
                if (Fnv(bytes, bodyLength) != stored)
                {
                    throw new MatchRecordingException(MatchRecordingProblem.Corrupt, "記録が壊れています（ハッシュが合いません）");
                }
                Array.Resize(ref bytes, bodyLength);
                return bytes;
            }
        }

        private static byte[] LittleEndian(byte[] bytes, int offset)
        {
            var value = new byte[8];
            Array.Copy(bytes, offset, value, 0, 8);
            if (!BitConverter.IsLittleEndian)
            {
                Array.Reverse(value);
            }
            return value;
        }

        private static MatchRecording ParsePayload(byte[] payload, int version, bool allowOtherStateFormat)
        {
            using (var body = new MemoryStream(payload, writable: false))
            using (var reader = new BinaryReader(body, new UTF8Encoding(false, true)))
            {
                int stateFormat = reader.ReadInt32();
                int tickRate = reader.ReadInt32();
                if (stateFormat != StateCodec.FormatVersion && !allowOtherStateFormat)
                {
                    throw new MatchRecordingException(stateFormat > StateCodec.FormatVersion ? MatchRecordingProblem.NewerFormat : MatchRecordingProblem.OlderFormat,
                        $"状態の形式の版が違います（記録 {stateFormat}、このビルド {StateCodec.FormatVersion}）");
                }
                if ((tickRate < 1 || tickRate > 1000) || (tickRate != SimTime.TicksPerSecond && !allowOtherStateFormat))
                {
                    throw new MatchRecordingException(MatchRecordingProblem.OlderFormat, $"ティックレートが違います（記録 {tickRate}、このビルド {SimTime.TicksPerSecond}）");
                }
                string build = ReadLimitedString(reader, MaxBuildLength, "ビルドの指紋");
                string setup = ReadLimitedString(reader, MaxSetupLength, "始めの設定");
                int playerCount = reader.ReadInt32();
                int startTick = reader.ReadInt32();
                int tickCount = reader.ReadInt32();
                if (playerCount < 1 || playerCount > MaxPlayers)
                {
                    throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"人数が正しくありません（{playerCount}）");
                }
                if (tickCount < 0 || tickCount > MaxTicks || startTick < 0)
                {
                    throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"ティックの数が正しくありません（{startTick}、{tickCount}）");
                }
                var inputs = new PlayerInput[playerCount * tickCount];
                for (int p = 0; p < playerCount; p++)
                {
                    int t = 0;
                    while (t < tickCount)
                    {
                        PlayerInput input = ReadInput(reader);
                        int run = ReadVarInt(reader);
                        if (run < 1 || run > tickCount - t)
                        {
                            throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"入力の続く数が正しくありません（プレイヤー {p + 1}、ティック {t}、{run}）");
                        }
                        for (int i = 0; i < run; i++)
                        {
                            inputs[(t + i) * playerCount + p] = input;
                        }
                        t += run;
                    }
                }
                int checkpointCount = ReadVarInt(reader);
                if (checkpointCount < 0 || checkpointCount > tickCount)
                {
                    throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"チェックサムの数が正しくありません（{checkpointCount}）");
                }
                var checkpoints = new List<KeyValuePair<int, ulong>>(checkpointCount);
                int previous = 0;
                for (int i = 0; i < checkpointCount; i++)
                {
                    int step = ReadVarInt(reader);
                    if (step < 1 || step > tickCount - previous)
                    {
                        throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"チェックサムのティックが正しくありません（{i} 番目）");
                    }
                    previous += step;
                    checkpoints.Add(new KeyValuePair<int, ulong>(previous, reader.ReadUInt64()));
                }
                // 版 4 から: 見始めのティック（クリップ）。
                int viewStart = version >= 4 ? ReadVarInt(reader) : 0;
                if (viewStart < 0 || viewStart > tickCount)
                {
                    throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"見始めのティックが正しくありません（{viewStart}）");
                }
                if (reader.ReadUInt32() != EndMark || body.Position != body.Length)
                {
                    throw new MatchRecordingException(MatchRecordingProblem.Corrupt, "記録の終わりの印がありません");
                }
                return new MatchRecording(build, setup, playerCount, startTick, inputs, checkpoints, stateFormat, tickRate, viewStart);
            }
        }

        private static PlayerInput ReadInput(BinaryReader reader)
        {
            sbyte moveX = reader.ReadSByte();
            sbyte moveY = reader.ReadSByte();
            var buttons = (InputButtons)reader.ReadUInt16();
            sbyte aimX = reader.ReadSByte();
            sbyte aimY = reader.ReadSByte();
            byte reach = reader.ReadByte();
            return new PlayerInput(moveX, moveY, buttons, aimX, aimY, reach);
        }

        private static int ReadVarInt(BinaryReader reader)
        {
            uint value = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                byte b = reader.ReadByte();
                value |= (uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                {
                    return value > int.MaxValue ? -1 : (int)value;
                }
            }
            throw new MatchRecordingException(MatchRecordingProblem.Corrupt, "数の書き方が正しくありません");
        }

        private static string ReadLimitedString(BinaryReader reader, int maxLength, string name)
        {
            string value;
            try
            {
                value = reader.ReadString();
            }
            catch (DecoderFallbackException e)
            {
                throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"{name}の文字が正しくありません", e);
            }
            catch (IOException e)
            {
                throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"{name}の長さが正しくありません", e);
            }
            if (value.Length > maxLength)
            {
                throw new MatchRecordingException(MatchRecordingProblem.Corrupt, $"{name}が長すぎます（{value.Length} 文字）");
            }
            return value;
        }

        // FNV-1a 64（壊れたファイルを見つけるため。改ざんを防ぐものではない）。
        private static ulong Fnv(byte[] bytes, int length)
        {
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < length; i++)
            {
                hash ^= bytes[i];
                hash *= 1099511628211UL;
            }
            return hash;
        }
    }

    /// <summary>試合の記録を読めない理由（Runtime が画面の文を選ぶ）。</summary>
    public enum MatchRecordingProblem
    {
        /// <summary>試合の記録のファイルではない。</summary>
        NotARecording = 0,

        /// <summary>このビルドより新しい版の記録（ゲームの更新が要る）。</summary>
        NewerFormat = 1,

        /// <summary>このビルドより古い版の記録（今の版では再生できない）。</summary>
        OlderFormat = 2,

        /// <summary>壊れている。</summary>
        Corrupt = 3,
    }

    /// <summary>試合の記録を読めない（理由は Problem）。</summary>
    public sealed class MatchRecordingException : FormatException
    {
        public MatchRecordingException(MatchRecordingProblem problem, string message, Exception inner = null)
            : base(message, inner)
        {
            Problem = problem;
        }

        public MatchRecordingProblem Problem { get; }
    }
}
