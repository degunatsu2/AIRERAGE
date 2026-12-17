using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Runtime.Social
{
    /// <summary>
    /// 試合の結果に触れない、見た目だけのやり取りの種類（docs/23 T10-21）。入力（PlayerInput）には入れず、セッションのメッセージで送る
    /// （巻き戻しで消えたり出たりしない。入力の量も増えない）。
    /// </summary>
    public enum CommsKind : byte
    {
        /// <summary>U-1 ピン（チーム対戦の味方だけに）。</summary>
        Ping = 1,

        /// <summary>U-2 エモート（結果の画面と待機所。全員に）。</summary>
        Emote = 2,

        /// <summary>U-9 定型文（待機所。全員に）。</summary>
        Chat = 3,
    }

    /// <summary>ピンの種類（照準の先にあるものから選ぶ。長押しは HELP）。</summary>
    public enum PingKind : byte
    {
        Here = 0,
        Coin = 1,
        Bank = 2,
        Enemy = 3,
        Help = 4,
    }

    /// <summary>エモート（キーボードの 1〜4、ゲームパッドは Y を押しながら十字キーの上・右・下・左）。煽りに使いにくい言葉だけ。</summary>
    public enum EmoteId : byte
    {
        Hello = 0,
        Nice = 1,
        GoodGame = 2,
        Thanks = 3,
    }

    /// <summary>待機所の定型文（U-9）。番号だけを送り、受けた人の言語で出す。皮肉に使いにくい言葉を選んだ。</summary>
    public enum ChatPhrase : byte
    {
        Hi = 0,
        OneMore = 1,
        Wait = 2,
        Ready = 3,
        Switching = 4,
        Teams = 5,
        Thanks = 6,
        SeeYou = 7,
    }

    /// <summary>ピン・エモート・定型文の一覧と、画面に出す言葉と色（docs/23 T10-21）。</summary>
    public static class CommsCatalog
    {
        public const int PingKinds = 5;
        public const int Emotes = 4;
        public const int Phrases = 8;

        /// <summary>種類 kind の番号 id が正しいか（届いたメッセージの検査）。</summary>
        public static bool IsValid(CommsKind kind, int id)
        {
            switch (kind)
            {
                case CommsKind.Ping:
                    return id >= 0 && id < PingKinds;
                case CommsKind.Emote:
                    return id >= 0 && id < Emotes;
                case CommsKind.Chat:
                    return id >= 0 && id < Phrases;
                default:
                    return false;
            }
        }

        public static string EmoteText(EmoteId id)
        {
            switch (id)
            {
                case EmoteId.Hello:
                    return Loc.T("HI!", "やあ！");
                case EmoteId.Nice:
                    return Loc.T("NICE!", "ナイス！");
                case EmoteId.GoodGame:
                    return "GG";
                case EmoteId.Thanks:
                    return Loc.T("THANKS!", "ありがとう！");
                default:
                    return string.Empty;
            }
        }

        /// <summary>エモートの吹き出しの縁の色。</summary>
        public static Color EmoteColor(EmoteId id)
        {
            switch (id)
            {
                case EmoteId.Hello:
                    return new Color(0.35f, 0.8f, 1f);
                case EmoteId.Nice:
                    return new Color(1f, 0.78f, 0.2f);
                case EmoteId.GoodGame:
                    return new Color(0.35f, 0.9f, 0.5f);
                default:
                    return new Color(1f, 0.45f, 0.65f);
            }
        }

        public static string PhraseText(ChatPhrase phrase)
        {
            switch (phrase)
            {
                case ChatPhrase.Hi:
                    return Loc.T("HI! LET'S PLAY", "よろしく！");
                case ChatPhrase.OneMore:
                    return Loc.T("ONE MORE!", "もう一回！");
                case ChatPhrase.Wait:
                    return Loc.T("WAIT A MOMENT", "ちょっと待って");
                case ChatPhrase.Ready:
                    return Loc.T("READY!", "準備OK！");
                case ChatPhrase.Switching:
                    return Loc.T("CHANGING MY CHARACTER", "キャラを変えるね");
                case ChatPhrase.Teams:
                    return Loc.T("LET'S PLAY TEAMS", "チーム戦にしよう");
                case ChatPhrase.Thanks:
                    return Loc.T("THANKS!", "ありがとう！");
                case ChatPhrase.SeeYou:
                    return Loc.T("GOOD GAMES, SEE YOU!", "おつかれさま！");
                default:
                    return string.Empty;
            }
        }

        public static string PingText(PingKind kind)
        {
            switch (kind)
            {
                case PingKind.Coin:
                    return Loc.T("COIN", "コイン");
                case PingKind.Bank:
                    return Loc.T("TO THE BANK", "拠点へ");
                case PingKind.Enemy:
                    return Loc.T("ENEMY", "敵");
                case PingKind.Help:
                    return Loc.T("HELP!", "助けて！");
                default:
                    return Loc.T("HERE", "ここ！");
            }
        }

        /// <summary>ピンの印の色（種類で分ける。人の色は縁の線で出す）。</summary>
        public static Color PingColor(PingKind kind)
        {
            switch (kind)
            {
                case PingKind.Coin:
                    return new Color(1f, 0.84f, 0.25f);
                case PingKind.Bank:
                    return new Color(0.4f, 1f, 0.6f);
                case PingKind.Enemy:
                    return new Color(1f, 0.32f, 0.3f);
                case PingKind.Help:
                    return new Color(1f, 0.58f, 0.15f);
                default:
                    return new Color(0.55f, 0.9f, 1f);
            }
        }
    }
}
