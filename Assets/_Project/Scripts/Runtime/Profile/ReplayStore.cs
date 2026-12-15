using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Airerage.Core.Replay;
using UnityEngine;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// 試合の記録（リプレイ）のファイルの置き場所（docs/23_quality_up_plan.md T10-9）。Application.persistentDataPath/Replays の中に:
    /// - Recent: 自動で残す最近の試合（新しい順に RecentLimit 個まで。古い物から消す。保存したい試合は T10-10 の SAVE で Saved へ写す）。
    /// - Saved: 自分で残したリプレイ（自動では消さない）。
    /// - TimeAttack: タイムアタックの自己ベストの走り（ステージ × キャラクターごとに 1 つ。ゴースト・ランキングの確かめに使う）。
    /// 書くときは一時ファイルに書いてから置き換える（書いている途中で落ちても前のファイルが残る）。書けなくてもゲームは止めない（エラーに出す）。
    /// </summary>
    public sealed class ReplayStore
    {
        /// <summary>リプレイのファイルの拡張子。</summary>
        public const string Extension = ".airreplay";

        /// <summary>自動で残す最近の試合の数。</summary>
        public const int RecentLimit = 20;

        public const string RecentFolder = "Recent";
        public const string SavedFolder = "Saved";
        public const string TimeAttackFolder = "TimeAttack";

        private readonly string _root;

        public ReplayStore(string root)
        {
            if (string.IsNullOrEmpty(root))
            {
                throw new ArgumentException("リプレイのフォルダが空です", nameof(root));
            }
            _root = root;
        }

        /// <summary>ゲームのリプレイ（persistentDataPath/Replays）。</summary>
        public static ReplayStore Default => new ReplayStore(Path.Combine(Application.persistentDataPath, "Replays"));

        public string Root => _root;

        public string FolderOf(string kind)
        {
            return Path.Combine(_root, kind);
        }

        /// <summary>
        /// 最近の試合として残す（ファイルの名前は日時・モード・ステージ）。残した後に、古い物を RecentLimit 個まで消す。
        /// 残したファイルのパス（残せなければ null）。
        /// </summary>
        public string SaveRecent(MatchRecording recording, DateTime utcNow, string mode, string stage)
        {
            string stamp = utcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            string path = Path.Combine(FolderOf(RecentFolder), $"{stamp}_{Safe(mode)}_{Safe(stage)}{Extension}");
            if (!Write(path, recording))
            {
                return null;
            }
            PruneRecent(RecentLimit);
            return path;
        }

        /// <summary>自分で残すリプレイとして写す（名前が重なれば番号を付ける）。写したファイルのパス（写せなければ null）。</summary>
        public string Keep(string recentPath)
        {
            if (string.IsNullOrEmpty(recentPath) || !File.Exists(recentPath))
            {
                Debug.LogError($"リプレイ: 残すファイルがありません: {recentPath}");
                return null;
            }
            string folder = FolderOf(SavedFolder);
            string name = Path.GetFileNameWithoutExtension(recentPath);
            string path = Path.Combine(folder, name + Extension);
            for (int i = 2; File.Exists(path); i++)
            {
                path = Path.Combine(folder, $"{name}_{i}{Extension}");
            }
            try
            {
                Directory.CreateDirectory(folder);
                File.Copy(recentPath, path);
                return path;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogError($"リプレイ: {recentPath} を {path} へ写せませんでした: {exception}");
                return null;
            }
        }

        /// <summary>タイムアタックの自己ベストの走りを残す（前の走りを置き換える）。残したファイルのパス（残せなければ null）。</summary>
        public string SaveTimeAttackBest(MatchRecording recording, string stage, string character)
        {
            string path = TimeAttackPath(stage, character);
            return Write(path, recording) ? path : null;
        }

        /// <summary>タイムアタックの自己ベストの走りのファイル（ないこともある）。</summary>
        public string TimeAttackPath(string stage, string character)
        {
            return Path.Combine(FolderOf(TimeAttackFolder), $"{Safe(stage)}__{Safe(character)}{Extension}");
        }

        /// <summary>kind のフォルダのリプレイのファイル（新しい順）。フォルダがなければ空。</summary>
        public List<string> List(string kind)
        {
            var files = new List<string>();
            string folder = FolderOf(kind);
            if (!Directory.Exists(folder))
            {
                return files;
            }
            files.AddRange(Directory.GetFiles(folder, "*" + Extension));
            // 名前の頭が日時なので、名前の逆順が新しい順（書いた時刻は写したときに変わるので使わない）。
            files.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(b), Path.GetFileName(a)));
            return files;
        }

        /// <summary>読む（読めなければ MatchRecordingException。ファイルが読めなければ IOException）。</summary>
        public static MatchRecording Load(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            {
                return MatchRecording.Read(stream);
            }
        }

        private static bool Write(string path, MatchRecording recording)
        {
            if (recording == null)
            {
                throw new ArgumentNullException(nameof(recording));
            }
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(temp, recording.ToBytes());
                if (File.Exists(path))
                {
                    File.Replace(temp, path, null);
                }
                else
                {
                    File.Move(temp, path);
                }
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogError($"リプレイ: {path} に保存できませんでした: {exception}");
                return false;
            }
        }

        // 新しい順に keep 個を残し、古い物を消す（自動で残す最近の試合だけ）。
        private void PruneRecent(int keep)
        {
            List<string> files = List(RecentFolder);
            for (int i = keep; i < files.Count; i++)
            {
                try
                {
                    File.Delete(files[i]);
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    Debug.LogError($"リプレイ: 古い記録 {files[i]} を消せませんでした: {exception}");
                }
            }
        }

        // ファイルの名前に使える文字だけにする（英数字・ハイフン・下線。ほかは下線。長さは 40 文字まで）。
        private static string Safe(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "unknown";
            }
            var safe = new StringBuilder(Math.Min(text.Length, 40));
            foreach (char c in text)
            {
                if (safe.Length >= 40)
                {
                    break;
                }
                safe.Append(c < 128 && (char.IsLetterOrDigit(c) || c == '-') ? c : '_');
            }
            return safe.ToString();
        }
    }
}
