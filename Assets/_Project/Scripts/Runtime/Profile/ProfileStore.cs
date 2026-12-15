using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// プロフィール（PlayerProfile）をファイルに読み書きする（docs/23 T10-3）。置き場所は Application.persistentDataPath/Profile/profile.json
    /// （Windows では AppData\LocalLow の中。itch のアプリの更新でも消えない）。PlayerPrefs（レジストリ）は大きい値に向かないので使わない。
    /// 守ること（ポイントと持ち物を失わない）:
    /// - 書くときは一時ファイルに書いてから置き換え、前のファイルを profile.json.bak に残す（書いている途中で落ちても前の版が残る）。
    /// - 読めないファイルは消さずに profile.bad-日時.json へ移し、.bak から読む。どちらも読めなければ新しく作り、エラーを出す。
    /// - この版より新しいビルドが書いたファイルは、読めても保存しない（知らない項目を消さないように）。
    /// - 状態を持ち続けない（使う側が Load して、変えて Save する。Update が両方をまとめる）。ゲームの中に 1 つだけの物ではない（テストは別の
    ///   フォルダを渡す）。
    /// </summary>
    public sealed class ProfileStore
    {
        public const string FileName = "profile.json";

        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        private readonly string _folder;

        /// <summary>folder のプロフィールを読み書きする。</summary>
        public ProfileStore(string folder)
        {
            if (string.IsNullOrEmpty(folder))
            {
                throw new ArgumentException("プロフィールのフォルダが空です", nameof(folder));
            }
            _folder = folder;
        }

        /// <summary>ゲームのプロフィール（persistentDataPath/Profile。DefaultFolderOverride があればそこ）。</summary>
        public static ProfileStore Default => new ProfileStore(!string.IsNullOrEmpty(DefaultFolderOverride)
            ? DefaultFolderOverride
            : Path.Combine(Application.persistentDataPath, "Profile"));

        /// <summary>
        /// テストで、プロフィールの置き場所を一時的なフォルダにする（null なら persistentDataPath/Profile）。試合を結果の画面まで進めるテストが
        /// 手もとの PC の本物の戦績（U-4）を書き換えないように、PlayMode のテストの間はずっと一時的なフォルダにする（PlayModeTestStorage）。
        /// </summary>
        public static string DefaultFolderOverride { get; set; }

        public string FilePath => Path.Combine(_folder, FileName);
        public string BackupPath => FilePath + ".bak";
        private string TempPath => FilePath + ".tmp";

        /// <summary>
        /// 読む（null は返さない）。ファイルがなければ新しいプロフィール（保存はまだしない）。
        /// </summary>
        public PlayerProfile Load()
        {
            if (!File.Exists(FilePath))
            {
                // 置き換えの途中で落ちて、.bak だけが残っていることもある。
                if (File.Exists(BackupPath) && TryRead(BackupPath, out PlayerProfile fromBackup, out _))
                {
                    Debug.LogWarning($"プロフィール: {FilePath} がないので、前の版 {BackupPath} から読みました");
                    return fromBackup;
                }
                return CreateNew();
            }
            if (TryRead(FilePath, out PlayerProfile profile, out string error))
            {
                return profile;
            }
            string kept = KeepBadFile();
            if (File.Exists(BackupPath) && TryRead(BackupPath, out PlayerProfile backup, out string backupError))
            {
                Debug.LogWarning($"プロフィール: {FilePath} を読めなかったので（{error}）、前の版 {BackupPath} から読みました。読めなかったファイルは {kept} に残しました");
                return backup;
            }
            Debug.LogError($"プロフィール: {FilePath} を読めませんでした（{error}）。前の版も読めないので、新しく作ります。読めなかったファイルは {kept} に残しました");
            return CreateNew();
        }

        /// <summary>保存する。保存できなかったら false（理由はエラーに出す。ゲームは続ける）。</summary>
        public bool Save(PlayerProfile profile)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }
            if (profile.FromNewerVersion)
            {
                Debug.LogWarning($"プロフィール: {FilePath} は新しい版のゲームが書いたので、この版では保存しません（新しい版の項目を消さないように）");
                return false;
            }
            profile.Normalize();
            profile.Version = PlayerProfile.CurrentVersion;
            try
            {
                Directory.CreateDirectory(_folder);
                File.WriteAllText(TempPath, JsonUtility.ToJson(profile, true), Utf8);
                if (File.Exists(FilePath))
                {
                    File.Replace(TempPath, FilePath, BackupPath);
                }
                else
                {
                    File.Move(TempPath, FilePath);
                }
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogError($"プロフィール: {FilePath} に保存できませんでした: {exception}");
                return false;
            }
        }

        /// <summary>読んで change で変えて保存する（変えた後のプロフィールを返す）。</summary>
        public PlayerProfile Update(Action<PlayerProfile> change)
        {
            if (change == null)
            {
                throw new ArgumentNullException(nameof(change));
            }
            PlayerProfile profile = Load();
            change(profile);
            Save(profile);
            return profile;
        }

        private static PlayerProfile CreateNew()
        {
            return new PlayerProfile { Created = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) };
        }

        private static bool TryRead(string path, out PlayerProfile profile, out string error)
        {
            profile = null;
            try
            {
                string text = File.ReadAllText(path, Utf8);
                if (string.IsNullOrWhiteSpace(text))
                {
                    error = "空のファイル";
                    return false;
                }
                // 上書きで読む（ファイルにない項目は初めの値のまま。後の版で足した項目を前のファイルから読むとき）。
                var read = new PlayerProfile();
                JsonUtility.FromJsonOverwrite(text, read);
                profile = read;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
            {
                error = exception.Message;
                return false;
            }
            if (profile.Version <= 0)
            {
                error = $"形式の版がない（{profile.Version}）";
                profile = null;
                return false;
            }
            profile.FromNewerVersion = profile.Version > PlayerProfile.CurrentVersion;
            if (!profile.FromNewerVersion)
            {
                Migrate(profile);
            }
            profile.Normalize();
            error = null;
            return true;
        }

        // 前の形式を今の形式に直す（今は版 1 だけ）。意味を変えるときは CurrentVersion を上げて、ここに直し方を足す。
        private static void Migrate(PlayerProfile profile)
        {
            profile.Version = PlayerProfile.CurrentVersion;
        }

        // 読めなかったファイルを消さずに残す（手で直せるように）。
        private string KeepBadFile()
        {
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            string kept = Path.Combine(_folder, $"profile.bad-{stamp}.json");
            try
            {
                File.Move(FilePath, kept);
                return kept;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogError($"プロフィール: 読めなかったファイル {FilePath} を {kept} へ移せませんでした: {exception}");
                return FilePath;
            }
        }
    }
}
