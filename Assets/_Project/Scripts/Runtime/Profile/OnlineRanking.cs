using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// ネットワークのランキング表の番号（Unity Leaderboards の Leaderboard ID。docs/23 6.25）。表の設定は Assets/_Project/Online/Leaderboards の
    /// .lb ファイル（ファイルの名前が番号）で、Unity のエディタの Deployment から置く。
    /// </summary>
    public static class RankingBoards
    {
        /// <summary>タイムアタックの表の番号の頭（ステージごとに 1 つ。時間の短い順）。</summary>
        public const string TimePrefix = "time_attack_";

        /// <summary>ランク戦の表の番号（レートの高い順。O-3）。</summary>
        public const string Ranked = "ranked";

        private const string ScenePrefix = "Stage_";

        /// <summary>ステージ stageScene（StageDefinition.SceneName。Stage_Athletic など）のタイムアタックの表の番号（time_attack_2_athletic。2 はコインの
        /// 配置の番号 TimeAttackRecord.CurrentCourse。配置を変えたら新しい表から始める）。</summary>
        public static string TimeBoard(string stageScene)
        {
            if (string.IsNullOrEmpty(stageScene))
            {
                return string.Empty;
            }
            string name = stageScene.StartsWith(ScenePrefix, StringComparison.Ordinal) ? stageScene.Substring(ScenePrefix.Length) : stageScene;
            return $"{TimePrefix}{TimeAttackRecord.CurrentCourse}_{name.ToLowerInvariant()}";
        }

        /// <summary>タイムアタックの表の番号か。</summary>
        public static bool IsTimeBoard(string board)
        {
            return board != null && board.StartsWith(TimePrefix, StringComparison.Ordinal);
        }
    }

    /// <summary>ランキングに送った値の控え（PlayerProfile.RankingSent。同じ値を何度も送らない）。</summary>
    [Serializable]
    public sealed class RankingSent
    {
        public string Board = string.Empty;
        public int Score;
    }

    /// <summary>ランキングを読めなかった・送れなかった理由。</summary>
    public enum RankingProblem
    {
        None,

        /// <summary>表がまだない（Unity のダッシュボードに置いていない）。</summary>
        NoBoard,

        /// <summary>つながらない（インターネットに出られない・サービスが止まっている）。</summary>
        Offline,

        /// <summary>続けて問い合わせすぎた（RetryAfter 秒待つ）。</summary>
        Busy,

        /// <summary>そのほか（ログに理由）。</summary>
        Failed,
    }

    /// <summary>ランキングの 1 行。</summary>
    public sealed class RankingRow
    {
        /// <summary>順位（1 から）。</summary>
        public int Rank;

        /// <summary>値（タイムアタックはティック、ランク戦はレート）。</summary>
        public int Score;

        /// <summary>この PC の人の行か。</summary>
        public bool IsMe;

        /// <summary>名前（ほかの人が付けた文字。出す前に使えない文字を除いてある）。</summary>
        public string Name = string.Empty;

        /// <summary>キャラクター（CharacterConfigAsset の名前。分からなければ空）。</summary>
        public string Character = string.Empty;

        /// <summary>記録を出したビルドの短い版（分からなければ空）。</summary>
        public string Build = string.Empty;

        /// <summary>プレイヤーの札（L-2。ランク戦の表だけ）。</summary>
        public PlayerCard Card = PlayerCard.None;

        /// <summary>ランク戦の試合の数と勝った数（ランク戦の表だけ）。</summary>
        public int Matches;
        public int Wins;
    }

    /// <summary>1 つの表を読んだ結果（上位と、自分の周り）。</summary>
    public sealed class RankingView
    {
        public string Board = string.Empty;

        /// <summary>上位（1 位から）。</summary>
        public IReadOnlyList<RankingRow> Top = Array.Empty<RankingRow>();

        /// <summary>自分の周り（自分がまだ載っていなければ空）。</summary>
        public IReadOnlyList<RankingRow> Around = Array.Empty<RankingRow>();

        /// <summary>自分の行（まだ載っていなければ null）。</summary>
        public RankingRow Own;

        /// <summary>自分のすぐ上の行（1 位か、載っていなければ null）。</summary>
        public RankingRow Above;

        /// <summary>載っている人の数。</summary>
        public int Total;

        public RankingProblem Problem;

        /// <summary>Busy のとき、待つ秒数。</summary>
        public float RetryAfter;

        public bool Succeeded => Problem == RankingProblem.None;

        /// <summary>読めなかった理由の文（読めたら空）。</summary>
        public string ProblemText
        {
            get
            {
                switch (Problem)
                {
                    case RankingProblem.None:
                        return string.Empty;
                    case RankingProblem.NoBoard:
                        return Loc.T("This ranking is not open yet", "このランキングは準備中です");
                    case RankingProblem.Offline:
                        return Loc.T("Could not connect to the server", "サーバーに接続できませんでした");
                    case RankingProblem.Busy:
                        int seconds = Mathf.Max(1, Mathf.CeilToInt(RetryAfter));
                        return Loc.T($"Too many requests. Try again in {seconds} s", $"アクセスが集中しています。{seconds}秒後にもう一度お試しください");
                    default:
                        return Loc.T("Could not load the ranking", "ランキングを取得できませんでした");
                }
            }
        }

        /// <summary>自分のすぐ上の順位まであと何秒か（タイムアタック。同じ順位に並ぶのではなく抜くには 1 ティック速く）。分からなければ空。</summary>
        public string GapText()
        {
            if (Own == null || Above == null)
            {
                return string.Empty;
            }
            if (RankingBoards.IsTimeBoard(Board))
            {
                int ticks = Mathf.Max(1, Own.Score - Above.Score);
                // 切り上げ（「あと 0.01 秒」で届かない、がないように）。
                string gap = (Mathf.Ceil(ticks * 100f / 60f) / 100f).ToString("0.00", CultureInfo.InvariantCulture);
                return Loc.T($"{gap} s to #{Above.Rank}", $"{Above.Rank}位まであと{gap}秒");
            }
            int points = Mathf.Max(1, Above.Score - Own.Score);
            return Loc.T($"{points} RP to #{Above.Rank}", $"{Above.Rank}位まであと{points} RP");
        }
    }

    /// <summary>
    /// ネットワークのランキングの窓口（App のシーンに 1 つ置く。中身は Net の RankingService。Runtime は通信のアセンブリを参照できないので、
    /// ここには使う側から見える形だけを書く）。どのメソッドも例外を投げず、できなかったことは RankingView.Problem で返す。試合には関わらない。
    /// </summary>
    public abstract class OnlineRanking : MonoBehaviour
    {
        /// <summary>
        /// 表 board を読む。タイムアタックの表なら、まだ送っていない自己ベスト（store のプロフィール）を先に送る。force でなければ、少し前に
        /// 読んだ物をそのまま返す（問い合わせを減らす）。
        /// </summary>
        public abstract Task<RankingView> Load(string board, ProfileStore store, bool force);

        /// <summary>前に読んだ表（なければ null。古くてもよい。画面を切り替えた瞬間に出すため）。</summary>
        public abstract RankingView Cached(string board);

        /// <summary>まだ送っていないタイムアタックの自己ベストをすべて送る（つながらなかった間の記録や、前の版の記録）。</summary>
        public abstract Task SyncTimes(ProfileStore store);

        /// <summary>シーンの中のランキングの窓口（なければ null。検証用のシーンなど）。</summary>
        public static OnlineRanking Find()
        {
            return FindFirstObjectByType<OnlineRanking>();
        }
    }
}
