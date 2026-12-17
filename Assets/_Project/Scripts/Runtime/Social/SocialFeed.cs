using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Social
{
    /// <summary>届いた（自分が送ったものも含む）ピン・エモート・定型文の 1 つ（docs/23 T10-21）。</summary>
    public readonly struct SocialEvent
    {
        public readonly CommsKind Kind;

        /// <summary>送った人の番号（待機所の番号。試合では試合の人の番号と同じ）。</summary>
        public readonly int Player;

        /// <summary>種類ごとの番号（PingKind・EmoteId・ChatPhrase）。</summary>
        public readonly byte Id;

        /// <summary>ピンの場所（ワールドの座標）。ほかの種類では 0。</summary>
        public readonly Vector2 Position;

        /// <summary>届いてからの秒数。</summary>
        public readonly float Age;

        /// <summary>届いた順の通し番号（新しく届いたものを見分ける。音を 1 回だけ鳴らす）。</summary>
        public readonly int Serial;

        /// <summary>送った人の名前（届いたときのもの）。</summary>
        public readonly string Name;

        /// <summary>
        /// 試合に出ている人が試合から送ったか（結果の画面のエモート・ピン）。待機所で送ったもの・途中から入って待っている人・観戦の人のもの
        /// は false。試合の表示（結果の札・ピン）は true のものだけを出す。
        /// </summary>
        public readonly bool FromMatch;

        public SocialEvent(CommsKind kind, int player, byte id, Vector2 position, float age, int serial, string name, bool fromMatch)
        {
            Kind = kind;
            Player = player;
            Id = id;
            Position = position;
            Age = age;
            Serial = serial;
            Name = name ?? string.Empty;
            FromMatch = fromMatch;
        }

        public SocialEvent WithAge(float age)
        {
            return new SocialEvent(Kind, Player, Id, Position, age, Serial, Name, FromMatch);
        }
    }

    /// <summary>
    /// ピン・エモート・定型文の送り先と、届いたもの（ネットワーク対戦のセッション。docs/23 T10-21）。試合の結果には一切触れない。
    /// </summary>
    public interface ISocialFeed
    {
        /// <summary>送れるか（つながっていて、部屋の中にいる）。</summary>
        bool CommsAvailable { get; }

        /// <summary>自分の番号。</summary>
        int SocialLocalPlayer { get; }

        /// <summary>自分が試合に出ているか（結果の画面のエモートは、試合に出ている人だけが送る）。</summary>
        bool InMatch { get; }

        /// <summary>ピンを送れるか（チーム対戦の試合中で、自分が試合に出ている）。</summary>
        bool CanPing { get; }

        /// <summary>届いたもの（古い順。しばらくたったものは消える）。</summary>
        IReadOnlyList<SocialEvent> SocialEvents { get; }

        /// <summary>今送れるか（回数の制限）。</summary>
        bool CanSend(CommsKind kind);

        bool SendEmote(EmoteId id);

        bool SendChat(ChatPhrase phrase);

        bool SendPing(PingKind kind, Vector2 position);
    }

    /// <summary>
    /// 結果の画面の再戦の投票（A-11。docs/23 T10-21）。ホストでない人が「もう一回」に投票し、ホスト以外の全員がそろうとカウントダウンの後に
    /// 自動で再戦する（ホストを待たない）。ホストは今までどおり REMATCH ですぐ始められ、ほかの項目を選べば投票は流れる。
    /// </summary>
    public interface IRematchVote
    {
        /// <summary>自分が投票できるか（ネットワーク対戦の結果の画面で、ホストでなく、試合に出ていた）。</summary>
        bool CanVoteRematch { get; }

        /// <summary>自分が投票しているか。</summary>
        bool VotedRematch { get; }

        /// <summary>投票する・取り消す。</summary>
        void VoteRematch(bool vote);

        /// <summary>番号 player の人が投票しているか（結果の札の印）。</summary>
        bool HasVotedRematch(int player);

        /// <summary>投票した人の数。</summary>
        int RematchVotes { get; }

        /// <summary>投票できる人の数（0 なら投票はない）。</summary>
        int RematchVoters { get; }

        /// <summary>全員がそろって再戦が始まるまでの秒数（そろっていなければ負）。</summary>
        float RematchCountdown { get; }
    }

    /// <summary>ほかの人のピン・エモート・定型文を出すか（PlayerPrefs。初めは出す。待機所の定型文の一覧で切り替える）。</summary>
    public static class CommsSettings
    {
        public const string ShowOthersKey = "Airerage.Comms.ShowOthers";

        public static bool ShowOthers
        {
            get => PlayerPrefs.GetInt(ShowOthersKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(ShowOthersKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>このやり取りを画面に出すか（自分のものはいつも出す）。</summary>
        public static bool Shows(in SocialEvent e, int localPlayer)
        {
            return e.Player == localPlayer || ShowOthers;
        }
    }
}
