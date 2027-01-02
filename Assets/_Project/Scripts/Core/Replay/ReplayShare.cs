using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Airerage.Core.Replay
{
    /// <summary>リプレイの共有のメッセージの種類（docs/23_quality_up_plan.md T10-12）。</summary>
    public enum ReplayShareMessageKind : byte
    {
        /// <summary>送る側 → 受け取る側: これから送るファイル（大きさ・ハッシュ・送る人の名前）。</summary>
        Offer = 1,

        /// <summary>送る側 → 受け取る側: ファイルの一部（番号の順に届く）。</summary>
        Chunk = 2,

        /// <summary>受け取る側 → 送る側: ここまで受け取った部分の数（送る側はこれを見て、先に送りすぎない）。</summary>
        Ack = 3,

        /// <summary>受け取る側 → 送る側: 受け取り終えた（確かめた結果）。</summary>
        Done = 4,

        /// <summary>どちらからでも: 断る（理由つき）。</summary>
        Refuse = 5,
    }

    /// <summary>リプレイの共有がうまくいかなかった理由。</summary>
    public enum ReplayShareProblem : byte
    {
        None = 0,

        /// <summary>相手のゲームの共有の手順の版が違う。</summary>
        ProtocolMismatch = 1,

        /// <summary>ファイルが大きすぎる。</summary>
        TooLarge = 2,

        /// <summary>メッセージの形が正しくない。</summary>
        BadMessage = 3,

        /// <summary>届いた中身のハッシュが合わない。</summary>
        HashMismatch = 4,

        /// <summary>届いた物が試合の記録として読めない。</summary>
        NotARecording = 5,

        /// <summary>しばらく何も届かない。</summary>
        Timeout = 6,

        /// <summary>途中で接続が切れた。</summary>
        Disconnected = 7,

        /// <summary>やめた。</summary>
        Cancelled = 8,

        /// <summary>コードでつなぐサービスに断られた（コードが違う・期限切れなど）。</summary>
        ServiceFailed = 9,

        /// <summary>受け取ったファイルを保存できなかった。</summary>
        SaveFailed = 10,
    }

    /// <summary>読み取ったメッセージ。</summary>
    public struct ReplayShareMessage
    {
        public ReplayShareMessageKind Kind;

        /// <summary>Offer: ファイルの大きさ（バイト）。</summary>
        public int Length;

        /// <summary>Offer: ファイルの SHA-256。</summary>
        public byte[] Hash;

        /// <summary>Offer: 送る人の名前（整えた物）。</summary>
        public string Name;

        /// <summary>Chunk: 番号。Ack: 受け取った部分の数。</summary>
        public int Index;

        /// <summary>Chunk: 中身（メッセージの中の範囲）。</summary>
        public ArraySegment<byte> Data;

        /// <summary>Done: うまく受け取れたか。</summary>
        public bool Ok;

        /// <summary>Done・Refuse: 理由。</summary>
        public ReplayShareProblem Problem;
    }

    /// <summary>
    /// リプレイの共有（O-4。docs/23_quality_up_plan.md T10-12）のメッセージの形。通信路（Relay の参加コードでつなぐ TransportLink の
    /// 信頼性あり・順序ありの経路）の上で、リプレイのファイル（MatchRecording の .airreplay）をそのまま分けて送る。
    /// - どのメッセージも頭に印（"ARSH"）と手順の版（Version）と種類を書く。版が違えば ProtocolMismatch として断る。
    /// - ファイルの大きさは MaxFileBytes まで。部分の大きさは ChunkBytes（通信路の 1 つのメッセージの上限より小さく）。
    /// - 受け取る側は、届いた順に組み立て、SHA-256 を確かめ、MatchRecording として読めるかを確かめてから保存する（知らない人のファイルを
    ///   黙って読まない）。試合のシミュレーションには関わらない（ロールバックへの影響なし。docs/23 2 章の C）。
    /// </summary>
    public static class ReplayShareProtocol
    {
        /// <summary>手順の版。メッセージの形を変えたら上げる。</summary>
        public const byte Version = 1;

        /// <summary>送れるファイルの大きさの上限（8MB。60 分・8 人の記録でも十分小さい）。</summary>
        public const int MaxFileBytes = 8 * 1024 * 1024;

        /// <summary>1 つの部分の大きさ（通信路の信頼性ありの経路の 1 つのメッセージの上限 16KB より小さく）。</summary>
        public const int ChunkBytes = 6000;

        /// <summary>受け取ったと知らされる前に、先に送ってよい部分の数（通信路の送信の待ち行列をあふれさせない）。</summary>
        public const int Window = 4;

        /// <summary>送る人の名前の長さの上限（文字）。</summary>
        public const int MaxNameLength = 16;

        /// <summary>SHA-256 の長さ（バイト）。</summary>
        public const int HashBytes = 32;

        private static readonly byte[] Magic = { (byte)'A', (byte)'R', (byte)'S', (byte)'H' };

        // 印（4）・版（1）・種類（1）。
        private const int HeaderBytes = 6;

        /// <summary>ファイルを分けた部分の数。</summary>
        public static int ChunkCountOf(int length)
        {
            return (length + ChunkBytes - 1) / ChunkBytes;
        }

        /// <summary>ファイルの SHA-256。</summary>
        public static byte[] HashOf(byte[] file, int length)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return sha.ComputeHash(file, 0, length);
            }
        }

        /// <summary>
        /// 名前を整える（制御文字と前後の空白を除き、MaxNameLength 文字まで。空なら "?"）。相手が送ってきた名前をそのまま画面に出さない。
        /// </summary>
        public static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "?";
            }
            var text = new StringBuilder(MaxNameLength);
            foreach (char c in name)
            {
                if (char.IsControl(c) || char.IsSurrogate(c) || c == '<' || c == '>')
                {
                    continue;
                }
                text.Append(c);
            }
            string cleaned = text.ToString().Trim();
            if (cleaned.Length > MaxNameLength)
            {
                cleaned = cleaned.Substring(0, MaxNameLength).Trim();
            }
            return cleaned.Length > 0 ? cleaned : "?";
        }

        public static byte[] Offer(int length, byte[] hash, string name)
        {
            if (length <= 0 || length > MaxFileBytes)
            {
                throw new ArgumentOutOfRangeException(nameof(length), $"送るファイルの大きさ {length}（1〜{MaxFileBytes}）");
            }
            if (hash == null || hash.Length != HashBytes)
            {
                throw new ArgumentException("ハッシュが SHA-256 の長さではありません", nameof(hash));
            }
            using (var body = new MemoryStream())
            using (var writer = new BinaryWriter(body, new UTF8Encoding(false)))
            {
                WriteHeader(writer, ReplayShareMessageKind.Offer);
                writer.Write(length);
                writer.Write(hash);
                writer.Write(CleanName(name));
                writer.Flush();
                return body.ToArray();
            }
        }

        public static byte[] Chunk(int index, byte[] file, int length)
        {
            int offset = index * ChunkBytes;
            if (index < 0 || offset >= length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), $"部分の番号 {index}（ファイルは {length} バイト）");
            }
            int count = Math.Min(ChunkBytes, length - offset);
            using (var body = new MemoryStream(HeaderBytes + 8 + count))
            using (var writer = new BinaryWriter(body))
            {
                WriteHeader(writer, ReplayShareMessageKind.Chunk);
                writer.Write(index);
                writer.Write(count);
                writer.Write(file, offset, count);
                writer.Flush();
                return body.ToArray();
            }
        }

        public static byte[] Ack(int received)
        {
            return Small(ReplayShareMessageKind.Ack, received, 0);
        }

        public static byte[] Done(bool ok, ReplayShareProblem problem)
        {
            return Small(ReplayShareMessageKind.Done, ok ? 1 : 0, (byte)problem);
        }

        public static byte[] Refuse(ReplayShareProblem problem)
        {
            return Small(ReplayShareMessageKind.Refuse, 0, (byte)problem);
        }

        /// <summary>
        /// メッセージを読む。共有のメッセージでなければ false（problem は BadMessage）、手順の版が違えば false（problem は ProtocolMismatch）。
        /// </summary>
        public static bool TryRead(byte[] data, out ReplayShareMessage message, out ReplayShareProblem problem)
        {
            message = default;
            problem = ReplayShareProblem.BadMessage;
            if (data == null || data.Length < HeaderBytes)
            {
                return false;
            }
            for (int i = 0; i < Magic.Length; i++)
            {
                if (data[i] != Magic[i])
                {
                    return false;
                }
            }
            if (data[4] != Version)
            {
                problem = ReplayShareProblem.ProtocolMismatch;
                return false;
            }
            var kind = (ReplayShareMessageKind)data[5];
            try
            {
                using (var body = new MemoryStream(data, HeaderBytes, data.Length - HeaderBytes, false))
                using (var reader = new BinaryReader(body, new UTF8Encoding(false, true)))
                {
                    message.Kind = kind;
                    switch (kind)
                    {
                        case ReplayShareMessageKind.Offer:
                            message.Length = reader.ReadInt32();
                            message.Hash = reader.ReadBytes(HashBytes);
                            if (message.Hash.Length != HashBytes)
                            {
                                return false;
                            }
                            message.Name = CleanName(reader.ReadString());
                            break;
                        case ReplayShareMessageKind.Chunk:
                            message.Index = reader.ReadInt32();
                            int count = reader.ReadInt32();
                            int start = HeaderBytes + 8;
                            if (message.Index < 0 || count <= 0 || count > ChunkBytes || start + count != data.Length)
                            {
                                return false;
                            }
                            message.Data = new ArraySegment<byte>(data, start, count);
                            body.Position = body.Length;
                            break;
                        case ReplayShareMessageKind.Ack:
                        case ReplayShareMessageKind.Done:
                        case ReplayShareMessageKind.Refuse:
                            int value = reader.ReadInt32();
                            byte reason = reader.ReadByte();
                            if (reason > (byte)ReplayShareProblem.SaveFailed)
                            {
                                return false;
                            }
                            message.Index = value;
                            message.Ok = value == 1;
                            message.Problem = (ReplayShareProblem)reason;
                            if (kind == ReplayShareMessageKind.Ack && value < 0)
                            {
                                return false;
                            }
                            break;
                        default:
                            return false;
                    }
                    if (body.Position != body.Length)
                    {
                        return false;
                    }
                }
            }
            catch (EndOfStreamException)
            {
                return false;
            }
            catch (DecoderFallbackException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
            problem = ReplayShareProblem.None;
            return true;
        }

        private static void WriteHeader(BinaryWriter writer, ReplayShareMessageKind kind)
        {
            writer.Write(Magic);
            writer.Write(Version);
            writer.Write((byte)kind);
        }

        private static byte[] Small(ReplayShareMessageKind kind, int value, byte reason)
        {
            using (var body = new MemoryStream(HeaderBytes + 5))
            using (var writer = new BinaryWriter(body))
            {
                WriteHeader(writer, kind);
                writer.Write(value);
                writer.Write(reason);
                writer.Flush();
                return body.ToArray();
            }
        }
    }

    /// <summary>
    /// リプレイを送る側（docs/23 T10-12）。参加コードを開いている間、つないできた人それぞれに同じファイルを送る（何人でも順に）。
    /// 通信はしない: Connected・Disconnected・Received で起きたことを知らせ、Pump に「送る」関数を渡して毎フレーム呼ぶ。
    /// </summary>
    public sealed class ReplayShareSender
    {
        private sealed class Peer
        {
            public bool Offered;
            public int NextChunk;
            public int Acked;
            public bool Finished;
        }

        private readonly byte[] _file;
        private readonly byte[] _offer;
        private readonly Dictionary<int, Peer> _peers = new Dictionary<int, Peer>();
        private readonly List<int> _order = new List<int>();

        /// <param name="file">送るファイル（.airreplay の中身）。</param>
        /// <param name="senderName">送る人の名前（受け取った人の一覧に出す）。</param>
        public ReplayShareSender(byte[] file, string senderName)
        {
            if (file == null || file.Length == 0)
            {
                throw new ArgumentException("送るファイルが空です", nameof(file));
            }
            if (file.Length > ReplayShareProtocol.MaxFileBytes)
            {
                throw new ArgumentException($"送るファイルが大きすぎます（{file.Length} バイト。上限 {ReplayShareProtocol.MaxFileBytes}）", nameof(file));
            }
            _file = file;
            ChunkCount = ReplayShareProtocol.ChunkCountOf(file.Length);
            _offer = ReplayShareProtocol.Offer(file.Length, ReplayShareProtocol.HashOf(file, file.Length), senderName);
        }

        public int ChunkCount { get; }

        public int FileLength => _file.Length;

        /// <summary>受け取り終えた（確かめて保存できた）人の数。</summary>
        public int Delivered { get; private set; }

        /// <summary>途中でうまくいかなかった人の数（切れた・断られた）。</summary>
        public int Failed { get; private set; }

        /// <summary>最後にうまくいかなかった理由。</summary>
        public ReplayShareProblem LastProblem { get; private set; }

        /// <summary>今送っている人の数。</summary>
        public int Sending
        {
            get
            {
                int count = 0;
                foreach (Peer peer in _peers.Values)
                {
                    count += peer.Finished ? 0 : 1;
                }
                return count;
            }
        }

        public void Connected(int peer)
        {
            if (!_peers.ContainsKey(peer))
            {
                _order.Add(peer);
            }
            _peers[peer] = new Peer();
        }

        public void Disconnected(int peer)
        {
            if (_peers.TryGetValue(peer, out Peer state))
            {
                if (!state.Finished)
                {
                    Failed++;
                    LastProblem = ReplayShareProblem.Disconnected;
                }
                _peers.Remove(peer);
                _order.Remove(peer);
            }
        }

        /// <summary>相手 peer から届いたメッセージ。終わった（Done・Refuse）なら true（呼ぶ側は接続を切ってよい）。</summary>
        public bool Received(int peer, byte[] data)
        {
            if (!_peers.TryGetValue(peer, out Peer state) || state.Finished)
            {
                return false;
            }
            if (!ReplayShareProtocol.TryRead(data, out ReplayShareMessage message, out ReplayShareProblem problem))
            {
                Finish(state, false, problem);
                return true;
            }
            switch (message.Kind)
            {
                case ReplayShareMessageKind.Ack:
                    if (message.Index > state.NextChunk)
                    {
                        // 送っていない部分まで受け取ったと言うのはおかしい。
                        Finish(state, false, ReplayShareProblem.BadMessage);
                        return true;
                    }
                    state.Acked = Math.Max(state.Acked, message.Index);
                    return false;
                case ReplayShareMessageKind.Done:
                    Finish(state, message.Ok, message.Ok ? ReplayShareProblem.None : message.Problem);
                    return true;
                case ReplayShareMessageKind.Refuse:
                    Finish(state, false, message.Problem);
                    return true;
                default:
                    Finish(state, false, ReplayShareProblem.BadMessage);
                    return true;
            }
        }

        /// <summary>
        /// 送れる物を送る（つないだ順に）。send(相手, メッセージ) が false を返したら（通信路が混んでいる）、その相手は次のフレームに回す。
        /// </summary>
        public void Pump(Func<int, byte[], bool> send)
        {
            foreach (int id in _order)
            {
                Peer state = _peers[id];
                if (state.Finished)
                {
                    continue;
                }
                if (!state.Offered)
                {
                    if (!send(id, _offer))
                    {
                        continue;
                    }
                    state.Offered = true;
                }
                while (state.NextChunk < ChunkCount && state.NextChunk - state.Acked < ReplayShareProtocol.Window)
                {
                    if (!send(id, ReplayShareProtocol.Chunk(state.NextChunk, _file, _file.Length)))
                    {
                        break;
                    }
                    state.NextChunk++;
                }
            }
        }

        /// <summary>相手 peer に送り終えた割合（0〜1。知らない相手は 0）。</summary>
        public float ProgressOf(int peer)
        {
            return _peers.TryGetValue(peer, out Peer state) ? (float)state.Acked / ChunkCount : 0f;
        }

        private void Finish(Peer state, bool ok, ReplayShareProblem problem)
        {
            state.Finished = true;
            if (ok)
            {
                Delivered++;
            }
            else
            {
                Failed++;
                LastProblem = problem;
            }
        }
    }

    /// <summary>受け取る側の段階。</summary>
    public enum ReplayShareReceiveState
    {
        /// <summary>つないで、送る側の知らせ（Offer）を待っている。</summary>
        Waiting,

        /// <summary>受け取っている。</summary>
        Receiving,

        /// <summary>受け取り終え、確かめた（File と Recording が使える）。</summary>
        Complete,

        /// <summary>うまくいかなかった（Problem）。</summary>
        Failed,
    }

    /// <summary>
    /// リプレイを受け取る側（docs/23 T10-12）。届いたメッセージを Received に渡し、Pump に「送る」関数を渡して毎フレーム呼ぶ。
    /// 大きさの上限を超える物・ハッシュの合わない物・試合の記録として読めない物は受け取らない（Failed）。
    /// </summary>
    public sealed class ReplayShareReceiver
    {
        private byte[] _file;
        private byte[] _hash;
        private int _chunks;
        private int _received;
        private int _ackSent;
        private byte[] _pending;
        private bool _closing;

        public ReplayShareReceiveState State { get; private set; } = ReplayShareReceiveState.Waiting;

        public ReplayShareProblem Problem { get; private set; }

        /// <summary>送る人の名前（Offer が届いてから）。</summary>
        public string SenderName { get; private set; } = string.Empty;

        /// <summary>ファイルの大きさ（Offer が届いてから。それまで 0）。</summary>
        public int Length { get; private set; }

        /// <summary>受け取った割合（0〜1）。</summary>
        public float Progress => _chunks > 0 ? (float)_received / _chunks : 0f;

        /// <summary>受け取ったファイル（Complete のときだけ）。</summary>
        public byte[] File => State == ReplayShareReceiveState.Complete ? _file : null;

        /// <summary>受け取ったファイルを読んだ記録（Complete のときだけ）。</summary>
        public MatchRecording Recording { get; private set; }

        /// <summary>送る物を送り終え、接続を切ってよいか（Complete か Failed で、最後の知らせを送った）。</summary>
        public bool Closed => _closing && _pending == null;

        public void Received(byte[] data)
        {
            if (State == ReplayShareReceiveState.Complete || State == ReplayShareReceiveState.Failed)
            {
                return;
            }
            if (!ReplayShareProtocol.TryRead(data, out ReplayShareMessage message, out ReplayShareProblem problem))
            {
                Fail(problem, true);
                return;
            }
            switch (message.Kind)
            {
                case ReplayShareMessageKind.Offer when State == ReplayShareReceiveState.Waiting:
                    if (message.Length <= 0 || message.Length > ReplayShareProtocol.MaxFileBytes)
                    {
                        Fail(ReplayShareProblem.TooLarge, true);
                        return;
                    }
                    SenderName = message.Name;
                    Length = message.Length;
                    _hash = message.Hash;
                    _chunks = ReplayShareProtocol.ChunkCountOf(message.Length);
                    _file = new byte[message.Length];
                    State = ReplayShareReceiveState.Receiving;
                    break;
                case ReplayShareMessageKind.Chunk when State == ReplayShareReceiveState.Receiving:
                    int offset = message.Index * ReplayShareProtocol.ChunkBytes;
                    int expected = Math.Min(ReplayShareProtocol.ChunkBytes, Length - offset);
                    // 信頼性あり・順序ありの経路なので、番号の順に届く。違えば壊れている。
                    if (message.Index != _received || message.Data.Count != expected)
                    {
                        Fail(ReplayShareProblem.BadMessage, true);
                        return;
                    }
                    Buffer.BlockCopy(message.Data.Array, message.Data.Offset, _file, offset, message.Data.Count);
                    _received++;
                    if (_received == _chunks)
                    {
                        Verify();
                    }
                    break;
                case ReplayShareMessageKind.Refuse:
                    Fail(message.Problem == ReplayShareProblem.None ? ReplayShareProblem.Cancelled : message.Problem, false);
                    break;
                default:
                    Fail(ReplayShareProblem.BadMessage, true);
                    break;
            }
        }

        /// <summary>外から止める（時間切れ・切断・やめた）。相手に知らせられるなら知らせる。</summary>
        public void Fail(ReplayShareProblem problem)
        {
            if (State == ReplayShareReceiveState.Complete || State == ReplayShareReceiveState.Failed)
            {
                return;
            }
            Fail(problem, problem != ReplayShareProblem.Disconnected);
        }

        /// <summary>受け取ったファイルを保存できなかった（相手には受け取れなかったと知らせる）。</summary>
        public void SaveFailed()
        {
            if (State != ReplayShareReceiveState.Complete)
            {
                return;
            }
            Recording = null;
            _file = null;
            State = ReplayShareReceiveState.Failed;
            Problem = ReplayShareProblem.SaveFailed;
            _pending = ReplayShareProtocol.Done(false, ReplayShareProblem.SaveFailed);
            _closing = true;
        }

        /// <summary>送る物（受け取った数の知らせ・終わりの知らせ）を送る。send が false なら次のフレームに回す。</summary>
        public void Pump(Func<byte[], bool> send)
        {
            if (_pending == null && State == ReplayShareReceiveState.Receiving && _received > _ackSent)
            {
                if (send(ReplayShareProtocol.Ack(_received)))
                {
                    _ackSent = _received;
                }
                return;
            }
            if (_pending != null && send(_pending))
            {
                _pending = null;
            }
        }

        private void Verify()
        {
            byte[] hash = ReplayShareProtocol.HashOf(_file, _file.Length);
            for (int i = 0; i < hash.Length; i++)
            {
                if (hash[i] != _hash[i])
                {
                    Fail(ReplayShareProblem.HashMismatch, true);
                    return;
                }
            }
            try
            {
                using (var input = new MemoryStream(_file, false))
                {
                    // 違う版の記録も受け取る（一覧で「この版では再生できません」と出す。docs/23 T10-10）。
                    Recording = MatchRecording.Read(input, allowOtherStateFormat: true);
                }
            }
            catch (MatchRecordingException)
            {
                Fail(ReplayShareProblem.NotARecording, true);
                return;
            }
            State = ReplayShareReceiveState.Complete;
            _pending = ReplayShareProtocol.Done(true, ReplayShareProblem.None);
            _closing = true;
        }

        private void Fail(ReplayShareProblem problem, bool tell)
        {
            State = ReplayShareReceiveState.Failed;
            Problem = problem;
            _file = null;
            Recording = null;
            _pending = tell ? ReplayShareProtocol.Done(false, problem) : null;
            _closing = true;
        }
    }
}
