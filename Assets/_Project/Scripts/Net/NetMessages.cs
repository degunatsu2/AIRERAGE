using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Airerage.Core.Input;
using Airerage.Runtime.Profile;

namespace Airerage.Net
{
    /// <summary>セッションのメッセージの種類（先頭の1バイト）。</summary>
    public enum NetKind : byte
    {
        /// <summary>ホスト → クライアント: あなたのプレイヤーの番号。</summary>
        Welcome = 1,

        /// <summary>ホスト → 全員: 試合の開始（人数、試合の番号、調整値とルール）。再戦のときも送る。</summary>
        Start = 2,

        /// <summary>入力のメッセージ（InputMessage）。宛先のプレイヤーの番号つき。ホストが中継する。</summary>
        Input = 3,

        /// <summary>クライアント → ホスト: 確定した状態のチェックサム（不一致の検出）。</summary>
        Checksum = 4,

        /// <summary>ホスト → クライアント: 満員か、試合中なので参加できない。</summary>
        Refused = 5,

        /// <summary>クライアント → ホスト: 自分のプレイヤーネーム（ロビーで。変えるたびに送る）。</summary>
        Hello = 6,

        /// <summary>ホスト → クライアント: ロビーの顔ぶれ（番号ごとに、つながっているか、プレイヤーネーム、キャラクター）。変わるたびに送る。</summary>
        Lobby = 7,

        /// <summary>クライアント → ホスト: 自分が選んだキャラクターの番号（ロビーで。変えるたびに送る。docs/13 T5-5）。</summary>
        Pick = 8,

        /// <summary>クライアント → ホスト: 準備完了か（待機所の READY、キャラクター選択の決定。docs/15 T6-7）。</summary>
        Ready = 9,

        /// <summary>
        /// ホスト → クライアント: 試合中にプレイヤーが抜けた（試合の番号、抜けた人、抜けたティック、その前までのその人の入力。docs/15 T6-10）。
        /// </summary>
        Left = 10,

        /// <summary>
        /// クライアント → ホスト: RANDOM で選んでよいステージ（StageCatalog の番号のビット。オプションの RANDOM STAGES。ロビーに入ったときに
        /// 送る。ユーザーの要望、2026-10-26）。ホストは全員が選んでよいステージだけから RANDOM で選ぶ。
        /// </summary>
        StagePool = 11,

        /// <summary>
        /// クライアント → ホスト: 自分が入りたいチーム（1〜4。待機所で。チーム対戦のときだけ。docs/19 T9-5）。ホストはだれのチームでも
        /// 変えられる（D-78）。
        /// </summary>
        Team = 12,

        /// <summary>
        /// クライアント → ホスト: 観戦の待機所に入るか（1）、出て試合に参加するか（0）。待機所で。観戦の人は試合に参加せず、見るだけ
        /// （docs/19。ユーザーの要望、2026-11-02）。ホストは観戦にできない。
        /// </summary>
        Spectate = 13,

        /// <summary>観戦の人 → ホスト: 試合（番号）を見始めた（ホストは確定した入力を送り始める。開始のメッセージの送り直しも止める）。</summary>
        Watching = 14,

        /// <summary>ホスト → 観戦の人: 確定したティックの全員の入力（試合の番号、最初のティック、人数、ティックごとの全員の入力）。</summary>
        SpectateInputs = 15,

        /// <summary>
        /// ホスト → 全員: キャラクター選択・ステージ選択・試合の途中に、人が部屋に入った（プレイヤーネーム）。入った人は試合が終わるまで
        /// 待機所で待つ。試合中の人の画面の左下に「名前 JOIN」を出す（2026-11-03 のユーザーの要望）。
        /// </summary>
        Joined = 16,

        /// <summary>
        /// クライアント → ホスト: アイテムを選ぶ画面を開いているか（待機所の「アイテム選択中……」）と、プリアイテムで持って始めるアイテム
        /// （最大 3 つ。ItemId。ユーザーの要望、2026-11-05。docs/20_item_plan.md）。変えるたびに送る。
        /// </summary>
        Items = 17,

        /// <summary>
        /// クライアント → ホスト: 自分のビルドのシミュレーションの版の指紋（BuildFingerprint。docs/23 T10-1）。Welcome を受けたらすぐ、Hello の
        /// 前に送る。ホストは自分の指紋と違えば断る（Refused の理由 VersionMismatch）。これを送らずに Hello を送ってきた人（前の版）も断る。
        /// </summary>
        Version = 18,

        /// <summary>
        /// 送った人 → ホスト → 届ける人: ピン・エモート・定型文（送った人、種類、種類ごとの番号、試合の番号、ピンの場所。docs/23 T10-21）。
        /// 入力（PlayerInput）とは別の知らせで、シミュレーションには入らない。ホストは送った人の番号を自分で付け直し、回数の制限を確かめて
        /// から、ピンはチームの味方だけへ、エモートと定型文は全員へ中継する。
        /// </summary>
        Comm = 19,

        /// <summary>クライアント → ホスト: 結果の画面の再戦の投票（試合の番号、投票するか。A-11。docs/23 T10-21）。</summary>
        Vote = 20,

        /// <summary>
        /// ホスト → 全員: 再戦の投票の様子（試合の番号、投票した人のビット、投票できる人のビット、再戦までの秒数の 10 倍。255 は
        /// カウントダウンなし）。変わるたびに送る。
        /// </summary>
        Votes = 21,

        /// <summary>
        /// ホスト → 全員: 通信が途切れて外した人の「抜けた」で確定してよい期限を延ばす（試合の番号、その人、期限のティック。docs/23 T10-23 A-12）。
        /// 毎フレーム確実でない経路で送る（届かなくても次のフレームのものが新しい期限を運ぶ。期限は短くならない）。
        /// </summary>
        Away = 22,

        /// <summary>ホスト → クライアント: 席の合言葉（Welcome の後。通信が途切れて戻るときに、同じ人だと確かめる。A-12）。</summary>
        Ticket = 23,

        /// <summary>クライアント → ホスト: 試合（番号）の席（番号）に戻りたい（合言葉つき。A-12）。</summary>
        Rejoin = 24,

        /// <summary>
        /// ホスト → 戻る人: 戻ってよい（席の番号と、その試合の開始のメッセージ）。続けて試合の初めからの確定した入力（SpectateInputs）を送る。
        /// </summary>
        Resume = 25,

        /// <summary>戻る人 → ホスト: 確定した入力で追いついた（試合の番号、席、追いついたティック）。ホストが戻るティックを決める。</summary>
        RejoinReady = 26,

        /// <summary>
        /// ホスト → 全員: プレイヤーが戻る（試合の番号、その人、戻るティック、その人が抜けたティック、そのとき外れているほかの人の区間）。
        /// 戻るティックの前までは「抜けた」で確定し、戻るティックからその人の入力を使う。
        /// </summary>
        Returned = 27,

        /// <summary>ホスト → 戻ろうとした人: 戻れない（理由。試合が終わった・合言葉が違うなど）。</summary>
        RejoinDenied = 28,

        /// <summary>
        /// クライアント → ホスト: 自分のプレイヤーの札（称号の番号 2 バイトと模様の番号 1 バイト。CardCatalog の番号。docs/23 T10-27）。
        /// Hello の後と、プロフィールで変えたときに送る。見た目だけで、シミュレーションには入らない。知らない番号は「なし」として読む。
        /// </summary>
        Card = 29,

        /// <summary>
        /// クライアント → ホスト: 自分のランク戦のレートと、このシーズンの試合の数（それぞれ 2 バイト。O-3。docs/23 6.25）。ホストは待機所の
        /// 様子と試合の開始のメッセージで全員へ配る。
        /// </summary>
        Rank = 30,

        /// <summary>
        /// ホスト → 全員: ランク戦の結果（試合の番号、レートを動かすか、プレイヤーごとの順位。O-3）。全員の入力が確定した最後の状態から、ホストが
        /// 1 回だけ決めて送る。増減は、全員が試合の始めのレートから同じ計算をする（RatingRules.Deltas）。
        /// </summary>
        RankResult = 31,
    }

    /// <summary>戻れない理由（RejoinDenied。A-12）。</summary>
    public enum RejoinRefusal : byte
    {
        /// <summary>その試合はもう終わったか、ない。</summary>
        NoMatch = 0,

        /// <summary>合言葉が違うか、その席はほかの人がいる。</summary>
        NotYourSeat = 1,
    }

    /// <summary>Returned の、そのとき外れているほかの人の区間（A-12。戻る人が途中から始めるときに使う）。</summary>
    public readonly struct AwaySpan
    {
        public readonly int Player;
        public readonly int From;
        public readonly int Through;
        public readonly bool Returned;

        public AwaySpan(int player, int from, int through, bool returned)
        {
            Player = player;
            From = from;
            Through = through;
            Returned = returned;
        }
    }

    /// <summary>ホストが参加を断った理由（Refused のメッセージの 2 バイト目。前の版の Refused は理由なしで、満員とみなす）。</summary>
    public enum RefuseReason : byte
    {
        /// <summary>満員か、受け付けていない段階。</summary>
        Full = 0,

        /// <summary>シミュレーションの版（BuildFingerprint）が違う。ホストの指紋つき。</summary>
        VersionMismatch = 1,
    }

    /// <summary>
    /// 待機所でホストが決めるアイテムのルール（モード・初期アイテム数・ドロップ頻度・ドロップするアイテム。docs/20_item_plan.md）。
    /// ロビーのメッセージで全員へ送り、試合の開始のときに MatchRules に入れる。
    /// </summary>
    public readonly struct LobbyItems : IEquatable<LobbyItems>
    {
        public readonly Airerage.Core.Items.ItemMode Mode;
        public readonly int StartCount;
        public readonly int DropRate;
        public readonly ulong Pool;

        public LobbyItems(Airerage.Core.Items.ItemMode mode, int startCount, int dropRate, ulong pool)
        {
            Mode = mode >= Airerage.Core.Items.ItemMode.Default && mode <= Airerage.Core.Items.ItemMode.PreItem ? mode : Airerage.Core.Items.ItemMode.Default;
            StartCount = Math.Max(1, Math.Min(Airerage.Core.Items.ItemCatalog.BagSlots, startCount));
            DropRate = Math.Max(0, Math.Min(2, dropRate));
            ulong valid = pool & Airerage.Core.Items.ItemCatalog.AllMask;
            Pool = valid == 0 ? Airerage.Core.Items.ItemCatalog.AllMask : valid;
        }

        /// <summary>初めの値（アイテムなし、3 個、中、すべてのアイテム）。</summary>
        public static LobbyItems Default => new LobbyItems(Airerage.Core.Items.ItemMode.Default, Airerage.Core.Items.ItemCatalog.BagSlots, 1,
            Airerage.Core.Items.ItemCatalog.AllMask);

        public LobbyItems WithMode(Airerage.Core.Items.ItemMode mode) => new LobbyItems(mode, StartCount, DropRate, Pool);
        public LobbyItems WithStartCount(int count) => new LobbyItems(Mode, count, DropRate, Pool);
        public LobbyItems WithDropRate(int rate) => new LobbyItems(Mode, StartCount, rate, Pool);
        public LobbyItems WithPool(ulong pool) => new LobbyItems(Mode, StartCount, DropRate, pool);

        /// <summary>試合のルールに入れる。</summary>
        public void ApplyTo(Airerage.Core.Match.MatchRules rules)
        {
            rules.ItemMode = Mode;
            rules.StartItemCount = StartCount;
            rules.ItemDropRate = DropRate;
            rules.ItemDropPool = (long)Pool;
        }

        public bool Equals(LobbyItems other)
        {
            return Mode == other.Mode && StartCount == other.StartCount && DropRate == other.DropRate && Pool == other.Pool;
        }

        public override bool Equals(object obj)
        {
            return obj is LobbyItems other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine((int)Mode, StartCount, DropRate, Pool);
        }
    }

    /// <summary>
    /// 待機所でホストが決める試合のルール（カスタムルールのプリセット。M-1・M-2。docs/23_quality_up_plan.md 6.5）。ロビーのメッセージで
    /// 全員へ送り（待機所に出す）、試合の開始のときにホストが MatchRules に入れる（値は今までどおり開始のメッセージの MatchRules で届く）。
    /// </summary>
    public readonly struct LobbyRules : IEquatable<LobbyRules>
    {
        /// <summary>プリセットの番号（0 が STANDARD、1 が MISSION、2〜4 が CUSTOM 1〜3。RuleSettings）。</summary>
        public readonly int Preset;

        private readonly Airerage.Core.Match.CustomRules _values;

        public LobbyRules(int preset, Airerage.Core.Match.CustomRules values)
        {
            Preset = Math.Max(0, Math.Min(Airerage.Runtime.Settings.RuleSettings.PresetCount - 1, preset));
            _values = Preset == 0 || values == null ? Airerage.Core.Match.CustomRules.Standard : values.Normalized();
        }

        /// <summary>今の遊び方（STANDARD）。</summary>
        public static LobbyRules Standard => new LobbyRules(0, null);

        /// <summary>オプションの RULES で選んでいるプリセット。</summary>
        public static LobbyRules From(Airerage.Runtime.Settings.RuleSettings settings)
        {
            return settings == null ? Standard : new LobbyRules(settings.Preset, settings.Active);
        }

        /// <summary>ルールの値（写し。STANDARD なら今の遊び方の値）。</summary>
        public Airerage.Core.Match.CustomRules Values => (_values ?? Airerage.Core.Match.CustomRules.Standard).Clone();

        /// <summary>試合のルールに入れる（STANDARD なら何もしない）。</summary>
        public void ApplyTo(Airerage.Core.Match.MatchRules rules)
        {
            if (Preset != 0)
            {
                Values.ApplyTo(rules);
            }
        }

        public bool Equals(LobbyRules other)
        {
            return Preset == other.Preset && Values.Equals(other.Values);
        }

        public override bool Equals(object obj)
        {
            return obj is LobbyRules other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Preset, Values);
        }
    }

    /// <summary>
    /// ロビーの段階（docs/15 T6-7）: 待機所 → 全員が準備完了でキャラクター選択 → 全員が決定でステージ選択（ホストが選ぶ）→ 試合。
    /// 段階はホストが決めて、ロビーのメッセージで全員へ送る。
    /// </summary>
    public enum LobbyPhase : byte
    {
        Waiting = 0,
        CharacterSelect = 1,
        StageSelect = 2,
    }

    /// <summary>ロビーの1つの番号（待機所の表示に使う）。</summary>
    public readonly struct LobbySlot : IEquatable<LobbySlot>
    {
        public readonly bool Connected;

        /// <summary>プレイヤーネーム（入力がなければ空）。</summary>
        public readonly string Name;

        /// <summary>選んだキャラクターの番号（CharacterRoster の番号）。</summary>
        public readonly int Character;

        /// <summary>準備完了か（待機所の READY、キャラクター選択の決定）。</summary>
        public readonly bool Ready;

        /// <summary>チームの番号（1〜4。チーム対戦でなければ 0。docs/19 T9-5）。</summary>
        public readonly byte Team;

        /// <summary>観戦の待機所にいるか（試合に参加せず、見るだけ。docs/19）。</summary>
        public readonly bool Spectator;

        /// <summary>
        /// 途中から入って、今の選択・試合が終わるのを待っているか（2026-11-03）。次の試合（再戦・キャラクター選択へ戻る・待機所へ戻る）から
        /// 参加する。
        /// </summary>
        public readonly bool Late;

        /// <summary>アイテムを選ぶ画面を開いているか（待機所に入ったまま。状態は「アイテム選択中……」。docs/20_item_plan.md）。</summary>
        public readonly bool ItemSelecting;

        /// <summary>プレイヤーの札（称号と模様。見た目だけ。docs/23 T10-27）。</summary>
        public readonly PlayerCard Card;

        /// <summary>ランク戦のレートと試合の数（O-3。届いていなければ Known が false）。</summary>
        public readonly RankInfo Rank;

        public LobbySlot(bool connected, string name, int character = 0, bool ready = false, byte team = 0, bool spectator = false,
            bool late = false, bool itemSelecting = false, PlayerCard card = default, RankInfo rank = default)
        {
            Card = card;
            Rank = rank;
            ItemSelecting = itemSelecting;
            Connected = connected;
            Name = name ?? string.Empty;
            Character = character;
            Ready = ready;
            Team = team;
            Spectator = spectator;
            Late = late;
        }

        /// <summary>今の試合に参加する人か（つながっていて、観戦でも途中から入って待っている人でもない）。</summary>
        public bool Plays => Connected && !Spectator && !Late;

        public bool Equals(LobbySlot other)
        {
            return Connected == other.Connected && Name == other.Name && Character == other.Character && Ready == other.Ready
                && Team == other.Team && Spectator == other.Spectator && Late == other.Late && ItemSelecting == other.ItemSelecting
                && Card.Equals(other.Card) && Rank.Equals(other.Rank);
        }

        public override bool Equals(object obj)
        {
            return obj is LobbySlot other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(HashCode.Combine(Connected, Name, Character, Ready, Team, Spectator, Late, ItemSelecting), Card, Rank);
        }

        public override string ToString()
        {
            return Connected
                ? $"[{Name} #{Character}{(Team != 0 ? $" team {Team}" : string.Empty)}{(Spectator ? " spectator" : string.Empty)}{(Late ? " late" : string.Empty)}{(Ready ? " ready" : string.Empty)}{(Card.IsEmpty ? string.Empty : $" {Card}")}]"
                : "[-]";
        }
    }

    /// <summary>
    /// セッションのメッセージのバイト列（docs/10_online_plan.md T2-7）。先頭の1バイトが種類（NetKind）。
    /// 壊れたデータは FormatException。
    /// </summary>
    public static class NetMessages
    {
        public static NetKind KindOf(byte[] data)
        {
            if (data == null || data.Length == 0)
            {
                throw new FormatException("空のメッセージ");
            }
            return (NetKind)data[0];
        }

        /// <summary>あなたの番号と、ホストのビルドの指紋（docs/23 T10-1。前の版のホストは指紋を付けない）。</summary>
        public static byte[] Welcome(int player, string hostFingerprint = "")
        {
            return WithText(new[] { (byte)NetKind.Welcome, (byte)player }, hostFingerprint);
        }

        public static int ReadWelcome(byte[] data)
        {
            return ReadWelcome(data, out _);
        }

        /// <param name="hostFingerprint">ホストのビルドの指紋（前の版のホストなら空）。</param>
        public static int ReadWelcome(byte[] data, out string hostFingerprint)
        {
            Expect(data, NetKind.Welcome, 2);
            hostFingerprint = Encoding.UTF8.GetString(data, 2, data.Length - 2);
            return data[1];
        }

        /// <summary>参加を断る（理由と、版が違うときはホストの指紋）。</summary>
        public static byte[] Refused(RefuseReason reason = RefuseReason.Full, string hostFingerprint = "")
        {
            return WithText(new[] { (byte)NetKind.Refused, (byte)reason }, hostFingerprint);
        }

        /// <summary>断られた理由（前の版のホストの、理由のない Refused は Full）。</summary>
        public static RefuseReason ReadRefused(byte[] data, out string hostFingerprint)
        {
            Expect(data, NetKind.Refused, 1);
            if (data.Length < 2)
            {
                hostFingerprint = string.Empty;
                return RefuseReason.Full;
            }
            hostFingerprint = Encoding.UTF8.GetString(data, 2, data.Length - 2);
            return data[1] == (byte)RefuseReason.VersionMismatch ? RefuseReason.VersionMismatch : RefuseReason.Full;
        }

        /// <summary>自分のビルドの指紋（クライアント → ホスト）。</summary>
        public static byte[] Version(string fingerprint)
        {
            return WithText(new[] { (byte)NetKind.Version }, fingerprint);
        }

        public static string ReadVersion(byte[] data)
        {
            Expect(data, NetKind.Version, 1);
            return Encoding.UTF8.GetString(data, 1, data.Length - 1);
        }

        // head の後に text の UTF-8 を付ける。
        private static byte[] WithText(byte[] head, string text)
        {
            byte[] body = Encoding.UTF8.GetBytes(text ?? string.Empty);
            var data = new byte[head.Length + body.Length];
            Array.Copy(head, data, head.Length);
            Array.Copy(body, 0, data, head.Length, body.Length);
            return data;
        }

        /// <summary>プレイヤーネーム（UTF-8）。</summary>
        public static byte[] Hello(string name)
        {
            byte[] text = Encoding.UTF8.GetBytes(name ?? string.Empty);
            var data = new byte[1 + text.Length];
            data[0] = (byte)NetKind.Hello;
            Array.Copy(text, 0, data, 1, text.Length);
            return data;
        }

        public static string ReadHello(byte[] data)
        {
            Expect(data, NetKind.Hello, 1);
            return Encoding.UTF8.GetString(data, 1, data.Length - 1);
        }

        /// <summary>プレイヤーの札（称号の番号を下位から 2 バイト、模様の番号 1 バイト。docs/23 T10-27）。</summary>
        public static byte[] Card(PlayerCard card)
        {
            return new[] { (byte)NetKind.Card, (byte)(card.Title & 0xFF), (byte)(card.Title >> 8), card.Pattern };
        }

        /// <summary>札を読む（知らない番号は「なし」）。</summary>
        public static PlayerCard ReadCard(byte[] data)
        {
            Expect(data, NetKind.Card, 4);
            return new PlayerCard(data[1] | data[2] << 8, data[3]);
        }

        /// <summary>ランク戦のレートと試合の数（O-3）。</summary>
        public static byte[] Rank(RankInfo rank)
        {
            return new[] { (byte)NetKind.Rank, (byte)(rank.Rating & 0xFF), (byte)(rank.Rating >> 8), (byte)(rank.Matches & 0xFF), (byte)(rank.Matches >> 8) };
        }

        public static RankInfo ReadRank(byte[] data)
        {
            Expect(data, NetKind.Rank, 5);
            return new RankInfo(data[1] | data[2] << 8, data[3] | data[4] << 8);
        }

        /// <summary>ランク戦の結果（試合の番号、レートを動かすか、プレイヤーごとの順位）。</summary>
        public static byte[] RankResult(int match, bool valid, IReadOnlyList<int> places)
        {
            var data = new byte[4 + places.Count];
            data[0] = (byte)NetKind.RankResult;
            data[1] = (byte)match;
            data[2] = valid ? (byte)1 : (byte)0;
            data[3] = (byte)places.Count;
            for (int p = 0; p < places.Count; p++)
            {
                data[4 + p] = (byte)Math.Max(1, Math.Min(byte.MaxValue, places[p]));
            }
            return data;
        }

        public static int[] ReadRankResult(byte[] data, out int match, out bool valid)
        {
            Expect(data, NetKind.RankResult, 4);
            match = data[1];
            valid = data[2] != 0;
            var places = new int[data[3]];
            if (data.Length < 4 + places.Length)
            {
                throw new FormatException($"ランク戦の結果のメッセージが途中で切れています（{data.Length} バイト）");
            }
            for (int p = 0; p < places.Length; p++)
            {
                places[p] = data[4 + p];
            }
            return places;
        }

        /// <summary>RANDOM で選んでよいステージの番号のビット。</summary>
        public static byte[] StagePool(ulong mask)
        {
            var data = new byte[9];
            data[0] = (byte)NetKind.StagePool;
            for (int i = 0; i < 8; i++)
            {
                data[1 + i] = (byte)(mask >> (8 * i));
            }
            return data;
        }

        public static ulong ReadStagePool(byte[] data)
        {
            Expect(data, NetKind.StagePool, 9);
            ulong mask = 0;
            for (int i = 0; i < 8; i++)
            {
                mask |= (ulong)data[1 + i] << (8 * i);
            }
            return mask;
        }

        /// <summary>
        /// 選んだキャラクターの番号（0〜255）と衣装の色違い（CharacterPalettes の番号。見た目だけ。V-14。docs/23 T10-28b）。
        /// </summary>
        public static byte[] Pick(int character, int palette = 0)
        {
            return new[]
            {
                (byte)NetKind.Pick,
                (byte)Math.Max(0, Math.Min(byte.MaxValue, character)),
                (byte)Math.Max(0, Math.Min(byte.MaxValue, palette)),
            };
        }

        public static int ReadPick(byte[] data)
        {
            Expect(data, NetKind.Pick, 2);
            return data[1];
        }

        /// <summary>Pick の色違い（色のない 2 バイトの形なら 0。見た目だけなので、範囲の外は受けた側が いつもの色にする）。</summary>
        public static int ReadPickPalette(byte[] data)
        {
            Expect(data, NetKind.Pick, 2);
            return data.Length >= 3 ? data[2] : 0;
        }

        /// <summary>
        /// ロビーの顔ぶれと段階（段階、ホストが選んでいるステージの番号、チーム対戦か、ホストの番号、番号の順に つながっているか・
        /// キャラクターの番号・準備完了か・チームの番号・観戦か・途中から入ったか・アイテムを選んでいるか・札（称号 2 バイト・模様 1 バイト。
        /// docs/23 T10-27）・ランク戦のレート（レート 2 バイト・試合の数 2 バイト。O-3）・プレイヤーネームの UTF-8、
        /// アイテムのルール（モード・初期アイテム数・ドロップ頻度・ドロップするアイテムのビット 8 バイト）、最後に試合のルール（プリセットの
        /// 番号と CustomRules の RowCount バイト。docs/23 6.5））。
        /// </summary>
        public static byte[] Lobby(IReadOnlyList<LobbySlot> slots, LobbyPhase phase = LobbyPhase.Waiting, int stage = 0, bool teamMode = false,
            int hostSlot = 0, bool matchRunning = false, LobbyItems? items = null, LobbyRules? matchRules = null, bool ranked = false)
        {
            LobbyItems rules = items ?? LobbyItems.Default;
            LobbyRules custom = matchRules ?? LobbyRules.Standard;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((byte)NetKind.Lobby);
                writer.Write((byte)slots.Count);
                writer.Write((byte)phase);
                writer.Write((byte)Math.Max(0, Math.Min(byte.MaxValue, stage)));
                // 形式: ビット 0 がチーム対戦、ビット 1 がランク戦（O-3）。
                writer.Write((byte)((teamMode ? 1 : 0) | (ranked ? 2 : 0)));
                writer.Write((byte)Math.Max(0, Math.Min(byte.MaxValue, hostSlot)));
                writer.Write(matchRunning);
                foreach (LobbySlot slot in slots)
                {
                    byte[] name = Encoding.UTF8.GetBytes(slot.Name);
                    writer.Write(slot.Connected);
                    writer.Write((byte)Math.Max(0, Math.Min(byte.MaxValue, slot.Character)));
                    writer.Write(slot.Ready);
                    writer.Write(slot.Team);
                    writer.Write(slot.Spectator);
                    writer.Write(slot.Late);
                    writer.Write(slot.ItemSelecting);
                    writer.Write(slot.Card.Title);
                    writer.Write(slot.Card.Pattern);
                    writer.Write(slot.Rank.Rating);
                    writer.Write(slot.Rank.Matches);
                    writer.Write((byte)Math.Min(name.Length, byte.MaxValue));
                    writer.Write(name, 0, Math.Min(name.Length, byte.MaxValue));
                }
                writer.Write((byte)rules.Mode);
                writer.Write((byte)rules.StartCount);
                writer.Write((byte)rules.DropRate);
                writer.Write(rules.Pool);
                writer.Write((byte)custom.Preset);
                writer.Write(custom.Values.ToBytes());
                writer.Flush();
                return stream.ToArray();
            }
        }

        public static LobbySlot[] ReadLobby(byte[] data)
        {
            return ReadLobby(data, out _, out _, out _, out _);
        }

        public static LobbySlot[] ReadLobby(byte[] data, out LobbyPhase phase, out int stage)
        {
            return ReadLobby(data, out phase, out stage, out _, out _);
        }

        public static LobbySlot[] ReadLobby(byte[] data, out LobbyPhase phase, out int stage, out bool teamMode)
        {
            return ReadLobby(data, out phase, out stage, out teamMode, out _);
        }

        public static LobbySlot[] ReadLobby(byte[] data, out LobbyPhase phase, out int stage, out bool teamMode, out int hostSlot)
        {
            return ReadLobby(data, out phase, out stage, out teamMode, out hostSlot, out _);
        }

        public static LobbySlot[] ReadLobby(byte[] data, out LobbyPhase phase, out int stage, out bool teamMode, out int hostSlot,
            out bool matchRunning)
        {
            return ReadLobby(data, out phase, out stage, out teamMode, out hostSlot, out matchRunning, out _);
        }

        public static LobbySlot[] ReadLobby(byte[] data, out LobbyPhase phase, out int stage, out bool teamMode, out int hostSlot,
            out bool matchRunning, out LobbyItems items)
        {
            return ReadLobby(data, out phase, out stage, out teamMode, out hostSlot, out matchRunning, out items, out _, out _);
        }

        public static LobbySlot[] ReadLobby(byte[] data, out LobbyPhase phase, out int stage, out bool teamMode, out int hostSlot,
            out bool matchRunning, out LobbyItems items, out LobbyRules matchRules)
        {
            return ReadLobby(data, out phase, out stage, out teamMode, out hostSlot, out matchRunning, out items, out matchRules, out _);
        }

        public static LobbySlot[] ReadLobby(byte[] data, out LobbyPhase phase, out int stage, out bool teamMode, out int hostSlot,
            out bool matchRunning, out LobbyItems items, out LobbyRules matchRules, out bool ranked)
        {
            const int header = 7;
            const int slotHeader = 15;
            Expect(data, NetKind.Lobby, header);
            int count = data[1];
            if (data[2] > (byte)LobbyPhase.StageSelect)
            {
                throw new FormatException($"ロビーの段階が不正です（{data[2]}）");
            }
            phase = (LobbyPhase)data[2];
            stage = data[3];
            teamMode = (data[4] & 1) != 0;
            ranked = (data[4] & 2) != 0;
            hostSlot = data[5];
            matchRunning = data[6] != 0;
            var slots = new LobbySlot[count];
            int offset = header;
            for (int i = 0; i < count; i++)
            {
                if (offset + slotHeader > data.Length || offset + slotHeader + data[offset + slotHeader - 1] > data.Length)
                {
                    throw new FormatException($"ロビーのメッセージが途中で切れています（{data.Length} バイト）");
                }
                bool connected = data[offset] != 0;
                int character = data[offset + 1];
                bool ready = data[offset + 2] != 0;
                byte team = data[offset + 3];
                if (team > Airerage.Core.Match.TeamRules.MaxTeams)
                {
                    throw new FormatException($"チームの番号が不正です（{team}）");
                }
                bool spectator = data[offset + 4] != 0;
                bool late = data[offset + 5] != 0;
                bool itemSelecting = data[offset + 6] != 0;
                // 札は見た目だけなので、知らない番号は「なし」として読む（PlayerCard が範囲の外を外す）。
                var card = new PlayerCard(data[offset + 7] | data[offset + 8] << 8, data[offset + 9]);
                var rank = new RankInfo(data[offset + 10] | data[offset + 11] << 8, data[offset + 12] | data[offset + 13] << 8);
                int length = data[offset + 14];
                slots[i] = new LobbySlot(connected, Encoding.UTF8.GetString(data, offset + slotHeader, length), character, ready, team, spectator,
                    late, itemSelecting, card, rank);
                offset += slotHeader + length;
            }
            const int itemBytes = 11;
            if (offset + itemBytes > data.Length)
            {
                throw new FormatException($"ロビーのメッセージのアイテムのルールが途中で切れています（{data.Length} バイト）");
            }
            if (data[offset] > (byte)Airerage.Core.Items.ItemMode.PreItem)
            {
                throw new FormatException($"アイテムのモードが不正です（{data[offset]}）");
            }
            ulong pool = 0;
            for (int b = 0; b < 8; b++)
            {
                pool |= (ulong)data[offset + 3 + b] << (8 * b);
            }
            items = new LobbyItems((Airerage.Core.Items.ItemMode)data[offset], data[offset + 1], data[offset + 2], pool);
            offset += itemBytes;
            if (offset + 1 + Airerage.Core.Match.CustomRules.RowCount > data.Length)
            {
                throw new FormatException($"ロビーのメッセージの試合のルールが途中で切れています（{data.Length} バイト）");
            }
            if (data[offset] >= Airerage.Runtime.Settings.RuleSettings.PresetCount)
            {
                throw new FormatException($"ルールのプリセットの番号が不正です（{data[offset]}）");
            }
            matchRules = new LobbyRules(data[offset], Airerage.Core.Match.CustomRules.FromBytes(data, offset + 1));
            return slots;
        }

        /// <summary>アイテムを選ぶ画面を開いているかと、プリアイテムで持って始めるアイテム（最大 3 つ。クライアント → ホスト）。</summary>
        public static byte[] Items(bool selecting, IReadOnlyList<Airerage.Core.Items.ItemId> items)
        {
            var data = new byte[2 + Airerage.Core.Items.ItemCatalog.BagSlots];
            data[0] = (byte)NetKind.Items;
            data[1] = selecting ? (byte)1 : (byte)0;
            for (int i = 0; items != null && i < items.Count && i < Airerage.Core.Items.ItemCatalog.BagSlots; i++)
            {
                bool random = i == 0 && items[i] == Airerage.Core.Items.ItemId.Random;
                data[2 + i] = Airerage.Core.Items.ItemCatalog.IsValid(items[i]) || random ? (byte)items[i] : (byte)0;
            }
            return data;
        }

        public static Airerage.Core.Items.ItemId[] ReadItems(byte[] data, out bool selecting)
        {
            Expect(data, NetKind.Items, 2 + Airerage.Core.Items.ItemCatalog.BagSlots);
            selecting = data[1] != 0;
            var items = new Airerage.Core.Items.ItemId[Airerage.Core.Items.ItemCatalog.BagSlots];
            for (int i = 0; i < items.Length; i++)
            {
                var id = (Airerage.Core.Items.ItemId)data[2 + i];
                bool random = i == 0 && id == Airerage.Core.Items.ItemId.Random;
                items[i] = Airerage.Core.Items.ItemCatalog.IsValid(id) || random ? id : Airerage.Core.Items.ItemId.None;
            }
            return items;
        }

        /// <summary>入りたいチーム（1〜4。クライアント → ホスト）。</summary>
        public static byte[] Team(int team)
        {
            return new[] { (byte)NetKind.Team, (byte)Math.Max(0, Math.Min(byte.MaxValue, team)) };
        }

        public static int ReadTeam(byte[] data)
        {
            Expect(data, NetKind.Team, 2);
            return data[1];
        }

        /// <summary>途中から人が入った（ホスト → 全員。プレイヤーネームの UTF-8）。</summary>
        public static byte[] Joined(string name)
        {
            byte[] text = Encoding.UTF8.GetBytes(name ?? string.Empty);
            var data = new byte[1 + text.Length];
            data[0] = (byte)NetKind.Joined;
            Array.Copy(text, 0, data, 1, text.Length);
            return data;
        }

        public static string ReadJoined(byte[] data)
        {
            Expect(data, NetKind.Joined, 1);
            return Encoding.UTF8.GetString(data, 1, data.Length - 1);
        }

        /// <summary>観戦の待機所に入るか（クライアント → ホスト）。</summary>
        public static byte[] Spectate(bool spectate)
        {
            return new[] { (byte)NetKind.Spectate, (byte)(spectate ? 1 : 0) };
        }

        public static bool ReadSpectate(byte[] data)
        {
            Expect(data, NetKind.Spectate, 2);
            return data[1] != 0;
        }

        /// <summary>試合 match を見始めた（観戦の人 → ホスト）。</summary>
        public static byte[] Watching(int match)
        {
            return new[] { (byte)NetKind.Watching, (byte)match };
        }

        public static int ReadWatching(byte[] data)
        {
            Expect(data, NetKind.Watching, 2);
            return data[1];
        }

        /// <summary>1 つの観戦の入力のメッセージに入れるティックの最大の数（8 人で約 6 KB。確実に届ける経路の大きさ 16 KB に収める）。</summary>
        public const int MaxSpectateTicks = 120;

        // 1つの入力のバイト数（移動 X / Y、照準 X / Y、ボタン、照準の届く先。InputMessage と同じ並び。2026-11-12）。
        private const int InputBytes = 7;

        /// <summary>
        /// 確定したティックの全員の入力（ホスト → 観戦の人）。ticks[i] はティック startTick + i の、プレイヤーの番号の順の入力（人数 players）。
        /// </summary>
        public static byte[] SpectateInputs(int match, int startTick, int players, IReadOnlyList<PlayerInput[]> ticks)
        {
            if (ticks.Count > MaxSpectateTicks)
            {
                throw new ArgumentException($"ティックは {MaxSpectateTicks} 個まで（{ticks.Count} 個）", nameof(ticks));
            }
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((byte)NetKind.SpectateInputs);
                writer.Write((byte)match);
                writer.Write(startTick);
                writer.Write((byte)players);
                writer.Write((ushort)ticks.Count);
                foreach (PlayerInput[] inputs in ticks)
                {
                    if (inputs.Length != players)
                    {
                        throw new ArgumentException($"入力の数（{inputs.Length}）が人数（{players}）と違う", nameof(ticks));
                    }
                    foreach (PlayerInput input in inputs)
                    {
                        writer.Write(input.MoveX);
                        writer.Write(input.MoveY);
                        writer.Write(input.AimX);
                        writer.Write(input.AimY);
                        writer.Write((ushort)input.Buttons);
                        writer.Write(input.AimReach);
                    }
                }
                writer.Flush();
                return stream.ToArray();
            }
        }

        public static void ReadSpectateInputs(byte[] data, out int match, out int startTick, out PlayerInput[][] ticks)
        {
            const int header = 1 + 1 + 4 + 1 + 2;
            Expect(data, NetKind.SpectateInputs, header);
            using (var reader = new BinaryReader(new MemoryStream(data)))
            {
                reader.ReadByte();
                match = reader.ReadByte();
                startTick = reader.ReadInt32();
                int players = reader.ReadByte();
                int count = reader.ReadUInt16();
                if (players < 1 || data.Length != header + count * players * InputBytes)
                {
                    throw new FormatException($"観戦の入力のメッセージの長さが合いません（{count} ティック、{players} 人、{data.Length} バイト）");
                }
                ticks = new PlayerInput[count][];
                for (int i = 0; i < count; i++)
                {
                    ticks[i] = new PlayerInput[players];
                    for (int p = 0; p < players; p++)
                    {
                        sbyte moveX = reader.ReadSByte();
                        sbyte moveY = reader.ReadSByte();
                        sbyte aimX = reader.ReadSByte();
                        sbyte aimY = reader.ReadSByte();
                        var buttons = (InputButtons)reader.ReadUInt16();
                        byte reach = reader.ReadByte();
                        ticks[i][p] = new PlayerInput(moveX, moveY, buttons, aimX, aimY, reach);
                    }
                }
            }
        }

        /// <summary>準備完了か（クライアント → ホスト）。</summary>
        public static byte[] Ready(bool ready)
        {
            return new[] { (byte)NetKind.Ready, (byte)(ready ? 1 : 0) };
        }

        public static bool ReadReady(byte[] data)
        {
            Expect(data, NetKind.Ready, 2);
            return data[1] != 0;
        }

        /// <summary>
        /// 試合の開始（人数、試合の番号、調整値とルールの JSON を GZip で縮めたもの）。同じ人で再戦するときも送る（番号が変わる）。
        /// キャラクターが増えると調整値の JSON が大きくなるので縮める（docs/13 T5-5）。
        /// </summary>
        public static byte[] Start(int playerCount, int match, string configJson)
        {
            byte[] json = Encoding.UTF8.GetBytes(configJson ?? string.Empty);
            using (var stream = new MemoryStream())
            {
                stream.WriteByte((byte)NetKind.Start);
                stream.WriteByte((byte)playerCount);
                stream.WriteByte((byte)match);
                using (var gzip = new GZipStream(stream, CompressionLevel.Optimal, leaveOpen: true))
                {
                    gzip.Write(json, 0, json.Length);
                }
                return stream.ToArray();
            }
        }

        public static void ReadStart(byte[] data, out int playerCount, out int match, out string configJson)
        {
            Expect(data, NetKind.Start, 3);
            playerCount = data[1];
            match = data[2];
            try
            {
                using (var input = new MemoryStream(data, 3, data.Length - 3))
                using (var gzip = new GZipStream(input, CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    gzip.CopyTo(output);
                    configJson = Encoding.UTF8.GetString(output.ToArray());
                }
            }
            catch (IOException e)
            {
                // 壊れたデータ（.NET では InvalidDataException、Unity の Mono では IOException。前者は後者の派生）。
                throw new FormatException($"開始のメッセージの調整値を展開できません: {e.Message}", e);
            }
        }

        /// <summary>
        /// 宛先 target への入力のメッセージ（InputMessage.ToBytes）を包む。試合の番号 match をつける
        /// （再戦の後に、前の試合の入力が遅れて届いても使わないように）。
        /// </summary>
        public static byte[] Input(int match, int target, byte[] inputMessage)
        {
            var data = new byte[3 + inputMessage.Length];
            data[0] = (byte)NetKind.Input;
            data[1] = (byte)match;
            data[2] = (byte)target;
            Array.Copy(inputMessage, 0, data, 3, inputMessage.Length);
            return data;
        }

        public static int InputMatch(byte[] data)
        {
            Expect(data, NetKind.Input, 3);
            return data[1];
        }

        public static int InputTarget(byte[] data)
        {
            Expect(data, NetKind.Input, 3);
            return data[2];
        }

        public static byte[] InputPayload(byte[] data)
        {
            Expect(data, NetKind.Input, 3);
            var payload = new byte[data.Length - 3];
            Array.Copy(data, 3, payload, 0, payload.Length);
            return payload;
        }

        /// <summary>確定した状態のチェックサム（試合の番号つき）。</summary>
        public static byte[] Checksum(int match, int player, int tick, ulong checksum)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((byte)NetKind.Checksum);
                writer.Write((byte)match);
                writer.Write((byte)player);
                writer.Write(tick);
                writer.Write(checksum);
                writer.Flush();
                return stream.ToArray();
            }
        }

        public static void ReadChecksum(byte[] data, out int match, out int player, out int tick, out ulong checksum)
        {
            Expect(data, NetKind.Checksum, 1 + 1 + 1 + 4 + 8);
            using (var reader = new BinaryReader(new MemoryStream(data)))
            {
                reader.ReadByte();
                match = reader.ReadByte();
                player = reader.ReadByte();
                tick = reader.ReadInt32();
                checksum = reader.ReadUInt64();
            }
        }

        /// <summary>1 つの抜けた知らせに入れられる入力の最大の数（確実に届ける経路の大きさ 16 KB に収める）。</summary>
        public const int MaxLeftInputs = 2400;

        /// <summary>
        /// プレイヤー player が抜けた（試合の番号 match）。fromTick からその人の入力は抜けた人の入力。inputs はティック startTick からの、
        /// fromTick より前のその人の入力（受け手にまだ届いていないかもしれない分）。
        /// </summary>
        public static byte[] Left(int match, int player, int fromTick, int startTick, IReadOnlyList<PlayerInput> inputs)
        {
            return Left(match, player, fromTick, startTick, inputs, int.MaxValue - 1);
        }

        /// <summary>
        /// 抜けた知らせ。through は「抜けた」で確定してよい最後のティック（試合の終わりまでなら int.MaxValue - 1 = AwaySpans.Forever。
        /// 通信が途切れて戻るかもしれない人は、ホストが Away で延ばす期限。docs/23 T10-23 A-12）。
        /// </summary>
        public static byte[] Left(int match, int player, int fromTick, int startTick, IReadOnlyList<PlayerInput> inputs, int through)
        {
            if (inputs.Count > MaxLeftInputs)
            {
                throw new ArgumentException($"入力は {MaxLeftInputs} 個まで（{inputs.Count} 個）", nameof(inputs));
            }
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((byte)NetKind.Left);
                writer.Write((byte)match);
                writer.Write((byte)player);
                writer.Write(fromTick);
                writer.Write(startTick);
                writer.Write(through);
                writer.Write((ushort)inputs.Count);
                foreach (PlayerInput input in inputs)
                {
                    writer.Write(input.MoveX);
                    writer.Write(input.MoveY);
                    writer.Write(input.AimX);
                    writer.Write(input.AimY);
                    writer.Write((ushort)input.Buttons);
                    writer.Write(input.AimReach);
                }
                writer.Flush();
                return stream.ToArray();
            }
        }

        public static void ReadLeft(byte[] data, out int match, out int player, out int fromTick, out int startTick,
            out PlayerInput[] inputs)
        {
            ReadLeft(data, out match, out player, out fromTick, out startTick, out inputs, out _);
        }

        public static void ReadLeft(byte[] data, out int match, out int player, out int fromTick, out int startTick,
            out PlayerInput[] inputs, out int through)
        {
            const int header = 1 + 1 + 1 + 4 + 4 + 4 + 2;
            Expect(data, NetKind.Left, header);
            using (var reader = new BinaryReader(new MemoryStream(data)))
            {
                reader.ReadByte();
                match = reader.ReadByte();
                player = reader.ReadByte();
                fromTick = reader.ReadInt32();
                startTick = reader.ReadInt32();
                through = reader.ReadInt32();
                if (through < fromTick - 1)
                {
                    throw new FormatException($"抜けた知らせの期限（{through}）が抜けたティック（{fromTick}）より前");
                }
                int count = reader.ReadUInt16();
                if (data.Length != header + count * InputBytes)
                {
                    throw new FormatException($"抜けた知らせの長さが合いません（入力 {count} 個、{data.Length} バイト）");
                }
                inputs = new PlayerInput[count];
                for (int i = 0; i < count; i++)
                {
                    sbyte moveX = reader.ReadSByte();
                    sbyte moveY = reader.ReadSByte();
                    sbyte aimX = reader.ReadSByte();
                    sbyte aimY = reader.ReadSByte();
                    var buttons = (InputButtons)reader.ReadUInt16();
                    byte reach = reader.ReadByte();
                    inputs[i] = new PlayerInput(moveX, moveY, buttons, aimX, aimY, reach);
                }
            }
        }

        /// <summary>ピン・エモート・定型文の長さ（種類 1、送った人 1、種類 1、番号 1、試合 1、試合から送ったか 1、場所 4 + 4）。</summary>
        public const int CommBytes = 14;

        /// <summary>
        /// ピン・エモート・定型文（docs/23 T10-21）。送った人と「試合から送ったか」は、ホストが中継するときに付け直す（送る人は自分の番号と
        /// 0 を入れる）。試合から送ったもの（試合に出ている人の結果の画面のエモート・ピン）だけを試合の表示に出す。
        /// </summary>
        public static byte[] Comm(int sender, byte kind, byte id, int match, bool fromMatch, float x, float y)
        {
            var data = new byte[CommBytes];
            data[0] = (byte)NetKind.Comm;
            data[1] = (byte)sender;
            data[2] = kind;
            data[3] = id;
            data[4] = (byte)match;
            data[5] = (byte)(fromMatch ? 1 : 0);
            WriteSingle(data, 6, x);
            WriteSingle(data, 10, y);
            return data;
        }

        public static void ReadComm(byte[] data, out int sender, out byte kind, out byte id, out int match, out bool fromMatch, out float x,
            out float y)
        {
            Expect(data, NetKind.Comm, CommBytes);
            if (data.Length != CommBytes)
            {
                throw new FormatException($"ピン・エモート・定型文の長さが合いません（{data.Length} バイト）");
            }
            sender = data[1];
            kind = data[2];
            id = data[3];
            match = data[4];
            fromMatch = data[5] != 0;
            x = ReadSingle(data, 6);
            y = ReadSingle(data, 10);
        }

        /// <summary>再戦の投票（A-11。docs/23 T10-21）。</summary>
        public static byte[] Vote(int match, bool wants)
        {
            return new[] { (byte)NetKind.Vote, (byte)match, (byte)(wants ? 1 : 0) };
        }

        public static void ReadVote(byte[] data, out int match, out bool wants)
        {
            Expect(data, NetKind.Vote, 3);
            match = data[1];
            wants = data[2] != 0;
        }

        /// <summary>カウントダウンがないことを表す値（Votes の 5 バイト目）。</summary>
        public const byte NoCountdown = 255;

        /// <summary>再戦の投票の様子（投票した人と投票できる人は番号のビット。countdownTenths は 0〜254、または NoCountdown）。</summary>
        public static byte[] Votes(int match, int voted, int eligible, byte countdownTenths)
        {
            return new[]
            {
                (byte)NetKind.Votes, (byte)match, (byte)(voted & 0xFF), (byte)((voted >> 8) & 0xFF), (byte)(eligible & 0xFF),
                (byte)((eligible >> 8) & 0xFF), countdownTenths,
            };
        }

        public static void ReadVotes(byte[] data, out int match, out int voted, out int eligible, out byte countdownTenths)
        {
            Expect(data, NetKind.Votes, 7);
            match = data[1];
            voted = data[2] | (data[3] << 8);
            eligible = data[4] | (data[5] << 8);
            countdownTenths = data[6];
        }

        /// <summary>期限を延ばす知らせ（Away。docs/23 T10-23 A-12）。</summary>
        public static byte[] Away(int match, int player, int through)
        {
            var data = new byte[7];
            data[0] = (byte)NetKind.Away;
            data[1] = (byte)match;
            data[2] = (byte)player;
            WriteInt(data, 3, through);
            return data;
        }

        public static void ReadAway(byte[] data, out int match, out int player, out int through)
        {
            ExpectExactly(data, NetKind.Away, 7);
            match = data[1];
            player = data[2];
            through = ReadInt(data, 3);
        }

        /// <summary>席の合言葉（Ticket）。</summary>
        public static byte[] Ticket(ulong token)
        {
            var data = new byte[9];
            data[0] = (byte)NetKind.Ticket;
            WriteLong(data, 1, token);
            return data;
        }

        public static ulong ReadTicket(byte[] data)
        {
            ExpectExactly(data, NetKind.Ticket, 9);
            return ReadLong(data, 1);
        }

        /// <summary>戻りたい（Rejoin）。</summary>
        public static byte[] Rejoin(int match, int slot, ulong token)
        {
            var data = new byte[11];
            data[0] = (byte)NetKind.Rejoin;
            data[1] = (byte)match;
            data[2] = (byte)slot;
            WriteLong(data, 3, token);
            return data;
        }

        public static void ReadRejoin(byte[] data, out int match, out int slot, out ulong token)
        {
            ExpectExactly(data, NetKind.Rejoin, 11);
            match = data[1];
            slot = data[2];
            token = ReadLong(data, 3);
        }

        /// <summary>戻れない（RejoinDenied）。</summary>
        public static byte[] RejoinDenied(RejoinRefusal reason)
        {
            return new[] { (byte)NetKind.RejoinDenied, (byte)reason };
        }

        public static RejoinRefusal ReadRejoinDenied(byte[] data)
        {
            ExpectExactly(data, NetKind.RejoinDenied, 2);
            return data[1] == (byte)RejoinRefusal.NotYourSeat ? RejoinRefusal.NotYourSeat : RejoinRefusal.NoMatch;
        }

        /// <summary>戻ってよい（Resume）。start はその試合の開始のメッセージ（Start）そのもの。</summary>
        public static byte[] Resume(int slot, byte[] start)
        {
            if (start == null || start.Length < 3 || (NetKind)start[0] != NetKind.Start)
            {
                throw new ArgumentException("開始のメッセージではありません", nameof(start));
            }
            var data = new byte[2 + start.Length];
            data[0] = (byte)NetKind.Resume;
            data[1] = (byte)slot;
            Array.Copy(start, 0, data, 2, start.Length);
            return data;
        }

        public static void ReadResume(byte[] data, out int slot, out byte[] start)
        {
            Expect(data, NetKind.Resume, 5);
            slot = data[1];
            start = new byte[data.Length - 2];
            Array.Copy(data, 2, start, 0, start.Length);
        }

        /// <summary>追いついた（RejoinReady）。</summary>
        public static byte[] RejoinReady(int match, int slot, int tick)
        {
            var data = new byte[7];
            data[0] = (byte)NetKind.RejoinReady;
            data[1] = (byte)match;
            data[2] = (byte)slot;
            WriteInt(data, 3, tick);
            return data;
        }

        public static void ReadRejoinReady(byte[] data, out int match, out int slot, out int tick)
        {
            ExpectExactly(data, NetKind.RejoinReady, 7);
            match = data[1];
            slot = data[2];
            tick = ReadInt(data, 3);
        }

        /// <summary>プレイヤー player が戻る（Returned）。away は、そのとき外れているほかの人の区間（最大 MaxPlayers 個）。</summary>
        public static byte[] Returned(int match, int player, int returnTick, int leftFrom, IReadOnlyList<AwaySpan> away)
        {
            int count = away != null ? away.Count : 0;
            if (count > 255)
            {
                throw new ArgumentException("区間が多すぎます", nameof(away));
            }
            var data = new byte[12 + count * 10];
            data[0] = (byte)NetKind.Returned;
            data[1] = (byte)match;
            data[2] = (byte)player;
            WriteInt(data, 3, returnTick);
            WriteInt(data, 7, leftFrom);
            data[11] = (byte)count;
            for (int i = 0; i < count; i++)
            {
                int offset = 12 + i * 10;
                data[offset] = (byte)away[i].Player;
                data[offset + 1] = away[i].Returned ? (byte)1 : (byte)0;
                WriteInt(data, offset + 2, away[i].From);
                WriteInt(data, offset + 6, away[i].Through);
            }
            return data;
        }

        public static void ReadReturned(byte[] data, out int match, out int player, out int returnTick, out int leftFrom, out AwaySpan[] away)
        {
            Expect(data, NetKind.Returned, 12);
            int count = data[11];
            if (data.Length != 12 + count * 10)
            {
                throw new FormatException($"戻る知らせの長さが合いません（区間 {count} 個、{data.Length} バイト）");
            }
            match = data[1];
            player = data[2];
            returnTick = ReadInt(data, 3);
            leftFrom = ReadInt(data, 7);
            if (leftFrom > returnTick)
            {
                throw new FormatException($"戻る知らせの抜けたティック（{leftFrom}）が戻るティック（{returnTick}）より後");
            }
            away = new AwaySpan[count];
            for (int i = 0; i < count; i++)
            {
                int offset = 12 + i * 10;
                int from = ReadInt(data, offset + 2);
                int through = ReadInt(data, offset + 6);
                if (through < from - 1)
                {
                    throw new FormatException($"区間の期限（{through}）が抜けたティック（{from}）より前");
                }
                away[i] = new AwaySpan(data[offset], from, through, data[offset + 1] != 0);
            }
        }

        // 小さい方のバイトから（どの PC でも同じ並び）。
        private static void WriteInt(byte[] data, int offset, int value)
        {
            for (int i = 0; i < 4; i++)
            {
                data[offset + i] = (byte)(value >> (8 * i));
            }
        }

        private static int ReadInt(byte[] data, int offset)
        {
            return data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24);
        }

        private static void WriteLong(byte[] data, int offset, ulong value)
        {
            for (int i = 0; i < 8; i++)
            {
                data[offset + i] = (byte)(value >> (8 * i));
            }
        }

        private static ulong ReadLong(byte[] data, int offset)
        {
            ulong value = 0;
            for (int i = 0; i < 8; i++)
            {
                value |= (ulong)data[offset + i] << (8 * i);
            }
            return value;
        }

        private static void ExpectExactly(byte[] data, NetKind kind, int length)
        {
            Expect(data, kind, length);
            if (data.Length != length)
            {
                throw new FormatException($"{kind} のメッセージの長さが合いません（{data.Length} バイト。{length} バイトのはず）");
            }
        }

        // 小さい方のバイトから（どの PC でも同じ並び）。
        private static void WriteSingle(byte[] data, int offset, float value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            if (!BitConverter.IsLittleEndian)
            {
                Array.Reverse(bytes);
            }
            Array.Copy(bytes, 0, data, offset, 4);
        }

        private static float ReadSingle(byte[] data, int offset)
        {
            var bytes = new byte[4];
            Array.Copy(data, offset, bytes, 0, 4);
            if (!BitConverter.IsLittleEndian)
            {
                Array.Reverse(bytes);
            }
            return BitConverter.ToSingle(bytes, 0);
        }

        private static void Expect(byte[] data, NetKind kind, int minimumLength)
        {
            if (data == null || data.Length < minimumLength || (NetKind)data[0] != kind)
            {
                throw new FormatException($"{kind} のメッセージではありません（{data?.Length ?? 0} バイト）");
            }
        }
    }
}
