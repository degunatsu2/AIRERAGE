using Airerage.Core.Match;
using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>試合の後の称号（U-3。MatchAwards）の名前・説明・色（結果の画面の札）。名前は英語のまま、説明は言語の設定に合わせる。</summary>
    public static class AwardText
    {
        /// <summary>札の名前（英語。日本語の設定でも英語。BANK・COIN と同じ）。</summary>
        public static string Title(MatchAward award)
        {
            switch (award)
            {
                case MatchAward.Mvp: return "MVP";
                case MatchAward.KoKing: return "KO KING";
                case MatchAward.CoinKing: return "COIN KING";
                case MatchAward.BankMaster: return "BANKER";
                case MatchAward.HeavyHitter: return "HEAVY HITTER";
                case MatchAward.ComboArtist: return "COMBO ARTIST";
                case MatchAward.Speedster: return "SPEEDSTER";
                case MatchAward.WireMaster: return "WIRE MASTER";
                case MatchAward.IronWall: return "IRON WALL";
                case MatchAward.Survivor: return "SURVIVOR";
                case MatchAward.Skydiver: return "SKYDIVER";
                default: return string.Empty;
            }
        }

        /// <summary>札の右の短い説明（言語の設定に合わせる）。</summary>
        public static string Describe(MatchAward award)
        {
            switch (award)
            {
                case MatchAward.Mvp: return Loc.T("Most valuable", "いちばん活躍");
                case MatchAward.KoKing: return Loc.T("Most KOs", "いちばん撃破");
                case MatchAward.CoinKing: return Loc.T("Most coins earned", "いちばん稼いだ");
                case MatchAward.BankMaster: return Loc.T("Most coins banked", "いちばん確定");
                case MatchAward.HeavyHitter: return Loc.T("Most damage", "いちばん威力");
                case MatchAward.ComboArtist: return Loc.T("Longest combo", "最長コンボ");
                case MatchAward.Speedster: return Loc.T("Top speed", "いちばん速い");
                case MatchAward.WireMaster: return Loc.T("Most wire hooks", "ワイヤーの達人");
                case MatchAward.IronWall: return Loc.T("Most just guards", "ジャストガード");
                case MatchAward.Survivor: return Loc.T("Fewest falls", "いちばん落ちない");
                case MatchAward.Skydiver: return Loc.T("Most falls", "いちばん落ちた");
                default: return string.Empty;
            }
        }

        /// <summary>札の色。</summary>
        public static Color ColorOf(MatchAward award)
        {
            switch (award)
            {
                case MatchAward.Mvp: return new Color(1f, 0.8f, 0.22f);
                case MatchAward.KoKing: return new Color(1f, 0.36f, 0.36f);
                case MatchAward.CoinKing: return new Color(1f, 0.9f, 0.32f);
                case MatchAward.BankMaster: return new Color(0.36f, 0.95f, 0.55f);
                case MatchAward.HeavyHitter: return new Color(1f, 0.56f, 0.22f);
                case MatchAward.ComboArtist: return new Color(1f, 0.42f, 0.86f);
                case MatchAward.Speedster: return new Color(0.36f, 0.9f, 1f);
                case MatchAward.WireMaster: return new Color(0.42f, 1f, 0.84f);
                case MatchAward.IronWall: return new Color(0.62f, 0.76f, 1f);
                case MatchAward.Survivor: return new Color(0.78f, 1f, 0.62f);
                case MatchAward.Skydiver: return new Color(0.78f, 0.62f, 1f);
                default: return Color.white;
            }
        }
    }
}
