using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;

namespace Airerage.Net
{
    /// <summary>公開の部屋が今どこまで進んでいるか（一覧に出す。docs/23 T10-24）。</summary>
    public enum RoomStage : byte
    {
        /// <summary>待機所（すぐ遊べる）。</summary>
        Waiting = 0,

        /// <summary>キャラクター選択・ステージ選択（入ると今の試合が終わるまで待つ）。</summary>
        Selecting = 1,

        /// <summary>試合中（入ると今の試合が終わるまで待つ）。</summary>
        InMatch = 2,
    }

    /// <summary>
    /// 公開の部屋の一覧の 1 行（docs/23_quality_up_plan.md T10-24。O-1・O-2）。ホストが一覧のサービスに載せ、ほかの人は一覧から参加コードを
    /// 読んで入る（入り方は参加コードと同じ Relay。部屋の中のことは今までどおり OnlineSession が受け持つ）。
    /// </summary>
    public readonly struct RoomListing : IEquatable<RoomListing>
    {
        /// <summary>一覧のサービスの部屋の ID（載せる前は空）。</summary>
        public readonly string Id;

        /// <summary>ホストの名前（部屋の名前として出す）。</summary>
        public readonly string HostName;

        /// <summary>入るための参加コード（Relay）。</summary>
        public readonly string JoinCode;

        /// <summary>ゲームの版の指紋（T10-1。同じ版の部屋だけを探す）。</summary>
        public readonly string Version;

        /// <summary>部屋にいる人（ホストと観戦の人を含む）。</summary>
        public readonly int People;

        /// <summary>チーム対戦か（個人戦は 4 人まで）。</summary>
        public readonly bool TeamMode;

        public readonly RoomStage Stage;

        /// <summary>ルールのプリセットの番号（0 が STANDARD。RuleSettings）。</summary>
        public readonly int RulesPreset;

        /// <summary>アイテムのモード（0 がなし。Airerage.Core.Items.ItemMode）。</summary>
        public readonly int ItemMode;

        /// <summary>ランク戦の部屋か（O-3。docs/23 6.25）。</summary>
        public readonly bool Ranked;

        /// <summary>載せた時刻（UTC の DateTime.Ticks。古い部屋を先にするのに使う。載せる前は 0）。</summary>
        public readonly long CreatedTicks;

        public RoomListing(string id, string hostName, string joinCode, string version, int people, bool teamMode, RoomStage stage,
            int rulesPreset, int itemMode, long createdTicks, bool ranked = false)
        {
            Id = id ?? string.Empty;
            HostName = hostName ?? string.Empty;
            JoinCode = joinCode ?? string.Empty;
            Version = version ?? string.Empty;
            People = Math.Max(0, people);
            TeamMode = teamMode;
            Stage = stage;
            RulesPreset = Math.Max(0, rulesPreset);
            ItemMode = Math.Max(0, itemMode);
            CreatedTicks = createdTicks;
            Ranked = ranked;
        }

        /// <summary>名前が空のホストの部屋の名前。</summary>
        public const string UnnamedHost = "PLAYER";

        /// <summary>一覧に出す名前（整えて、空なら PLAYER）。</summary>
        public static string DisplayName(string name)
        {
            string clean = OnlineSession.SanitizeName(name);
            return clean.Length > 0 ? clean : UnnamedHost;
        }

        /// <summary>部屋に入れる人数（観戦の人を含む。セッションの上限）。</summary>
        public static int Capacity => OnlineSession.MaxPlayers;

        /// <summary>試合に出られる人数（個人戦は 4 人、チーム対戦は 8 人）。</summary>
        public int PlayerLimit => TeamMode ? OnlineSession.MaxPlayers : OnlineSession.MaxFreeForAllPlayers;

        /// <summary>満員か（もう入れない）。</summary>
        public bool IsFull => People >= Capacity;

        /// <summary>ID と載せた時刻を付けた写し。</summary>
        public RoomListing WithId(string id, long createdTicks)
        {
            return new RoomListing(id, HostName, JoinCode, Version, People, TeamMode, Stage, RulesPreset, ItemMode, createdTicks, Ranked);
        }

        /// <summary>一覧に出す中身が同じか（ID と時刻は比べない。変わったときだけ載せ直す）。</summary>
        public bool SameContent(RoomListing other)
        {
            return HostName == other.HostName && JoinCode == other.JoinCode && Version == other.Version && People == other.People
                && TeamMode == other.TeamMode && Stage == other.Stage && RulesPreset == other.RulesPreset && ItemMode == other.ItemMode
                && Ranked == other.Ranked;
        }

        public bool Equals(RoomListing other)
        {
            return Id == other.Id && CreatedTicks == other.CreatedTicks && SameContent(other);
        }

        public override bool Equals(object obj)
        {
            return obj is RoomListing other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((Id ?? string.Empty).GetHashCode() * 397) ^ (JoinCode ?? string.Empty).GetHashCode() ^ People;
            }
        }

        public override string ToString()
        {
            return $"{HostName} [{JoinCode}] {People}/{Capacity} {(TeamMode ? "TEAM" : "SOLO")} {Stage}";
        }
    }

    /// <summary>
    /// 一覧のサービスの部屋のデータ（文字の鍵と値）と RoomListing の変換（サービスに問い合わせずに試せるように分けた）。検索に使う値は
    /// 索引の付いた欄（版は S1、段階は S2、人数は N1、チーム対戦は N2）に入れる。
    /// </summary>
    public static class RoomListingCodec
    {
        public const string VersionKey = "v";
        public const string StageKey = "st";
        public const string PeopleKey = "n";
        public const string TeamKey = "t";
        public const string CodeKey = "c";
        public const string RulesKey = "r";
        public const string ItemsKey = "i";
        public const string RankedKey = "k";

        /// <summary>部屋のデータ（鍵と値）。</summary>
        public static Dictionary<string, string> ToData(RoomListing listing)
        {
            return new Dictionary<string, string>
            {
                [VersionKey] = listing.Version,
                [StageKey] = ((int)listing.Stage).ToString(CultureInfo.InvariantCulture),
                [PeopleKey] = listing.People.ToString(CultureInfo.InvariantCulture),
                [TeamKey] = listing.TeamMode ? "1" : "0",
                [CodeKey] = listing.JoinCode,
                [RulesKey] = listing.RulesPreset.ToString(CultureInfo.InvariantCulture),
                [ItemsKey] = listing.ItemMode.ToString(CultureInfo.InvariantCulture),
                [RankedKey] = listing.Ranked ? "1" : "0",
            };
        }

        /// <summary>
        /// 部屋のデータから読む。参加コード・版がない、数が読めない、知らない段階なら false（ほかの版や壊れた部屋は一覧に出さない）。
        /// </summary>
        public static bool TryRead(string id, string name, DateTime createdUtc, IReadOnlyDictionary<string, string> data, out RoomListing listing)
        {
            listing = default;
            if (data == null || string.IsNullOrEmpty(id))
            {
                return false;
            }
            string code = JoinCodes.Normalize(Get(data, CodeKey));
            string version = Get(data, VersionKey);
            if (code.Length == 0 || version.Length == 0)
            {
                return false;
            }
            if (!TryInt(data, StageKey, out int stage) || stage < 0 || stage > (int)RoomStage.InMatch
                || !TryInt(data, PeopleKey, out int people) || !TryInt(data, TeamKey, out int team))
            {
                return false;
            }
            TryInt(data, RulesKey, out int rules);
            TryInt(data, ItemsKey, out int items);
            TryInt(data, RankedKey, out int ranked);
            listing = new RoomListing(id, RoomListing.DisplayName(name), code, version, people, team != 0, (RoomStage)stage, rules, items,
                createdUtc.Ticks, ranked != 0);
            return true;
        }

        private static string Get(IReadOnlyDictionary<string, string> data, string key)
        {
            return data.TryGetValue(key, out string value) && value != null ? value : string.Empty;
        }

        private static bool TryInt(IReadOnlyDictionary<string, string> data, string key, out int value)
        {
            return int.TryParse(Get(data, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }
    }

    /// <summary>
    /// 公開の部屋の並べ方と、QUICK MATCH で入ってみる部屋の選び方（docs/23 T10-24）。人の少ないうちは「すぐ遊べる部屋に人を集める」のが
    /// いちばん待たない（人の多い部屋から入る。部屋が分かれると、どの部屋も人が足りなくなる）。
    /// </summary>
    public static class RoomPicker
    {
        /// <summary>
        /// 一覧に出す部屋: 版が同じで、満員でなく、参加コードの重ならない部屋を、待機所 → 選択中 → 試合中、同じなら人の多い順、同じなら
        /// 古い順に。exceptId（自分が載せている部屋）は除く。
        /// </summary>
        public static List<RoomListing> ForList(IEnumerable<RoomListing> rooms, string version, string exceptId = "")
        {
            var picked = new List<RoomListing>();
            var codes = new HashSet<string>();
            if (rooms == null)
            {
                return picked;
            }
            foreach (RoomListing room in rooms)
            {
                if (room.Version != version || room.IsFull || room.JoinCode.Length == 0
                    || (!string.IsNullOrEmpty(exceptId) && room.Id == exceptId) || !codes.Add(room.JoinCode))
                {
                    continue;
                }
                picked.Add(room);
            }
            picked.Sort(Compare);
            return picked;
        }

        /// <summary>
        /// QUICK MATCH で入ってみる部屋（多くて max 個）: 一覧の順のうち、試合に出られる人数がいっぱいでない部屋（個人戦は 4 人まで。
        /// いっぱいの部屋に入っても観戦かチーム対戦への切り替え待ちになる）。
        /// </summary>
        public static List<RoomListing> ForQuickMatch(IEnumerable<RoomListing> rooms, string version, int max)
        {
            var picked = new List<RoomListing>();
            foreach (RoomListing room in ForList(rooms, version))
            {
                if (picked.Count >= max)
                {
                    break;
                }
                if (room.People < room.PlayerLimit)
                {
                    picked.Add(room);
                }
            }
            return picked;
        }

        private static int Compare(RoomListing a, RoomListing b)
        {
            int stage = ((int)a.Stage).CompareTo((int)b.Stage);
            if (stage != 0)
            {
                return stage;
            }
            int people = b.People.CompareTo(a.People);
            if (people != 0)
            {
                return people;
            }
            int created = a.CreatedTicks.CompareTo(b.CreatedTicks);
            return created != 0 ? created : string.CompareOrdinal(a.JoinCode, b.JoinCode);
        }
    }

    /// <summary>
    /// 公開の部屋の一覧のサービス（docs/23 T10-24。D-103【仮】）。ホストは自分の部屋を載せ、変わったら載せ直し、生きていることを知らせ、
    /// やめたら外す。ほかの人は同じ版の部屋を探す。テストではサービスに問い合わせない偽物に差し替える。
    /// </summary>
    public interface IRoomDirectory
    {
        /// <summary>部屋を載せる（戻り値は部屋の ID）。失敗したら RequestFailedException など。</summary>
        Task<string> OpenAsync(RoomListing listing);

        /// <summary>載せている部屋の中身を変える。</summary>
        Task UpdateAsync(string id, RoomListing listing);

        /// <summary>載せている部屋が生きていることを知らせる（しばらく知らせないと一覧に出なくなる）。</summary>
        Task HeartbeatAsync(string id);

        /// <summary>部屋を一覧から外す。</summary>
        Task CloseAsync(string id);

        /// <summary>版 version の公開の部屋を探す（満員や壊れた部屋も含むことがある。選ぶのは RoomPicker）。</summary>
        Task<IReadOnlyList<RoomListing>> FindAsync(string version);
    }

    /// <summary>
    /// Unity Gaming Services の Lobby（Multiplayer Services 2.3.3 に入っている。追加のパッケージは要らない）を一覧に使う。部屋の中の
    /// やり取りは使わず（Lobby の部屋にはホストだけが入る）、一覧と参加コードの受け渡しだけに使う。ダッシュボードで Lobby を有効にしておく。
    /// 問い合わせの回数の制限（プレイヤーは探す・入るが 1 秒に 1 回、変更が 1 分に 60 回）は PublicRoom と RoomListScreen の間隔で守る。
    /// </summary>
    public sealed class UnityLobbyDirectory : IRoomDirectory
    {
        /// <summary>1 回に探す部屋の数。</summary>
        public const int QueryCount = 25;

        public async Task<string> OpenAsync(RoomListing listing)
        {
            await ServiceSignIn.EnsureAsync();
            var options = new CreateLobbyOptions { IsPrivate = false, IsLocked = listing.IsFull, Data = ToLobbyData(listing) };
            Lobby lobby = await LobbyService.Instance.CreateLobbyAsync(LobbyName(listing), RoomListing.Capacity, options);
            return lobby.Id;
        }

        public async Task UpdateAsync(string id, RoomListing listing)
        {
            await ServiceSignIn.EnsureAsync();
            var options = new UpdateLobbyOptions { Name = LobbyName(listing), IsLocked = listing.IsFull, Data = ToLobbyData(listing) };
            await LobbyService.Instance.UpdateLobbyAsync(id, options);
        }

        public async Task HeartbeatAsync(string id)
        {
            await ServiceSignIn.EnsureAsync();
            await LobbyService.Instance.SendHeartbeatPingAsync(id);
        }

        public async Task CloseAsync(string id)
        {
            await ServiceSignIn.EnsureAsync();
            await LobbyService.Instance.DeleteLobbyAsync(id);
        }

        public async Task<IReadOnlyList<RoomListing>> FindAsync(string version)
        {
            await ServiceSignIn.EnsureAsync();
            var options = new QueryLobbiesOptions
            {
                Count = QueryCount,
                Filters = new List<QueryFilter>
                {
                    new QueryFilter(QueryFilter.FieldOptions.S1, version, QueryFilter.OpOptions.EQ),
                },
                // 人の多い部屋から（早く試合が始まる）。同じなら古い部屋から。
                Order = new List<QueryOrder>
                {
                    new QueryOrder(false, QueryOrder.FieldOptions.N1),
                    new QueryOrder(true, QueryOrder.FieldOptions.Created),
                },
            };
            QueryResponse response = await LobbyService.Instance.QueryLobbiesAsync(options);
            var rooms = new List<RoomListing>();
            if (response?.Results == null)
            {
                return rooms;
            }
            foreach (Lobby lobby in response.Results)
            {
                if (lobby == null || lobby.IsLocked || lobby.Data == null)
                {
                    continue;
                }
                var data = new Dictionary<string, string>();
                foreach (KeyValuePair<string, DataObject> pair in lobby.Data)
                {
                    data[pair.Key] = pair.Value?.Value ?? string.Empty;
                }
                if (RoomListingCodec.TryRead(lobby.Id, lobby.Name, lobby.Created, data, out RoomListing listing))
                {
                    rooms.Add(listing);
                }
            }
            return rooms;
        }

        // 部屋の名前（ホストの名前。空なら PLAYER）。
        private static string LobbyName(RoomListing listing)
        {
            return RoomListing.DisplayName(listing.HostName);
        }

        // 部屋のデータ（だれでも読める。検索に使う値は索引の欄に）。
        private static Dictionary<string, DataObject> ToLobbyData(RoomListing listing)
        {
            Dictionary<string, string> values = RoomListingCodec.ToData(listing);
            var data = new Dictionary<string, DataObject>();
            foreach (KeyValuePair<string, string> pair in values)
            {
                DataObject.IndexOptions index = default;
                switch (pair.Key)
                {
                    case RoomListingCodec.VersionKey:
                        index = DataObject.IndexOptions.S1;
                        break;
                    case RoomListingCodec.StageKey:
                        index = DataObject.IndexOptions.S2;
                        break;
                    case RoomListingCodec.PeopleKey:
                        index = DataObject.IndexOptions.N1;
                        break;
                    case RoomListingCodec.TeamKey:
                        index = DataObject.IndexOptions.N2;
                        break;
                }
                data[pair.Key] = new DataObject(DataObject.VisibilityOptions.Public, pair.Value, index);
            }
            return data;
        }
    }
}
