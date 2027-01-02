using System;
using System.Globalization;
using System.IO;
using Airerage.Core.Replay;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// リプレイの一覧の 1 行（docs/23_quality_up_plan.md T10-10）。ファイルを読み、試合の始めの設定（日時・モード・ステージ・人）と、この版で
    /// 再生できるかを持つ。読めないファイルも一覧に出す（理由を見せて、消せるようにする）。
    /// - 状態の形式の版かティックレートが違う記録は、再生できない（シミュレーションの作りが変わっている。Smash Bros. のように、更新の後の古い
    ///   リプレイは見られない）。
    /// - ビルドの指紋だけが違う記録は、再生できる（結果に関わらない所だけが変わったことも多い）。再生のチェックサムがずれたら、そこで知らせる。
    /// </summary>
    public sealed class ReplayEntry
    {
        private ReplayEntry(string path, string kind)
        {
            Path = path;
            Kind = kind;
        }

        public string Path { get; }

        /// <summary>置き場所のフォルダ（ReplayStore.RecentFolder など）。</summary>
        public string Kind { get; }

        /// <summary>読んだ記録（読めなければ null）。</summary>
        public MatchRecording Recording { get; private set; }

        /// <summary>試合の始めの設定（読めなければ null）。</summary>
        public ReplaySetup Setup { get; private set; }

        /// <summary>再生できない理由（再生できれば null。日本語の設定なら日本語）。</summary>
        public string Problem { get; private set; }

        /// <summary>記録したビルドがこのビルドと同じ版か。</summary>
        public bool SameBuild { get; private set; }

        public bool Playable => Problem == null;

        /// <summary>試合の長さ（秒。読めなければ 0）。</summary>
        public float Seconds => Recording != null ? Recording.Seconds : 0f;

        /// <summary>記録を始めた日時（この PC の時刻。分からなければ null）。</summary>
        public DateTime? LocalDate
        {
            get
            {
                if (Setup == null || string.IsNullOrEmpty(Setup.Date))
                {
                    return null;
                }
                return DateTime.TryParse(Setup.Date, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime date)
                    ? date.ToLocalTime()
                    : (DateTime?)null;
            }
        }

        /// <summary>path のリプレイを読む（例外は投げず、読めなければ Problem に理由を入れる）。build はこのビルドの指紋。</summary>
        public static ReplayEntry Read(string path, string kind, string build)
        {
            var entry = new ReplayEntry(path, kind);
            try
            {
                entry.Recording = ReplayStore.Load(path, allowOtherStateFormat: true);
            }
            catch (MatchRecordingException exception)
            {
                entry.Problem = exception.Problem == MatchRecordingProblem.NewerFormat
                    ? Loc.T("Recorded with a newer version. It cannot be played.", "新しいバージョンのリプレイです。再生できません。")
                    : exception.Problem == MatchRecordingProblem.OlderFormat
                    ? Loc.T("Recorded with an older version. It cannot be played.", "古いバージョンのリプレイです。再生できません。")
                    : Loc.T("The file is damaged.", "ファイルが破損しています。");
                return entry;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                entry.Problem = Loc.T("The file cannot be read.", "ファイルを読み込めません。");
                UnityEngine.Debug.LogWarning($"リプレイ: {path} を読めません: {exception.Message}");
                return entry;
            }
            try
            {
                entry.Setup = ReplaySetup.FromJson(entry.Recording.Setup);
            }
            catch (FormatException exception)
            {
                entry.Problem = Loc.T("The match settings cannot be read.", "試合の設定を読み込めません。");
                UnityEngine.Debug.LogWarning($"リプレイ: {path} の試合の設定を読めません: {exception.Message}");
                return entry;
            }
            if (entry.Setup.PlayerCount != entry.Recording.PlayerCount)
            {
                entry.Problem = Loc.T("The file is damaged.", "ファイルが破損しています。");
                return entry;
            }
            entry.SameBuild = string.Equals(entry.Recording.Build, build, StringComparison.Ordinal);
            if (!entry.Recording.MatchesThisFormat)
            {
                entry.Problem = Loc.T("Recorded before a game update that changed the simulation. It can no longer be played.",
                    "古いバージョンのリプレイです。再生できません。");
            }
            return entry;
        }

        /// <summary>ステージが見つからないなど、外から再生できない理由を加える。</summary>
        public void MarkUnplayable(string problem)
        {
            if (Problem == null)
            {
                Problem = problem;
            }
        }

        /// <summary>「m:ss」の長さ。</summary>
        public static string FormatLength(float seconds)
        {
            int total = Math.Max(0, (int)Math.Round(seconds));
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
