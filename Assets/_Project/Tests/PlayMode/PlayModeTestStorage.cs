using System;
using System.IO;
using Airerage.Runtime.Profile;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// PlayMode のテストの間だけ、プロフィール（ProfileStore.Default）の置き場所を一時的なフォルダにする（docs/23 T10-15）。
    /// 試合を結果の画面まで進めるテストが、手もとの PC の本物の戦績（U-4）・タイムアタックの記録を書き換えないように。
    /// 自分のフォルダを使うテストは、今までどおり ProfileStore を作って渡す。
    /// </summary>
    [SetUpFixture]
    public sealed class PlayModeTestStorage
    {
        private string _folder;
        private string _previous;

        [OneTimeSetUp]
        public void UseTemporaryProfile()
        {
            _previous = ProfileStore.DefaultFolderOverride;
            _folder = Path.Combine(Path.GetTempPath(), "airerage-playmode-profile-" + Guid.NewGuid().ToString("N"));
            ProfileStore.DefaultFolderOverride = _folder;
        }

        [OneTimeTearDown]
        public void RestoreProfile()
        {
            ProfileStore.DefaultFolderOverride = _previous;
            try
            {
                if (Directory.Exists(_folder))
                {
                    Directory.Delete(_folder, true);
                }
            }
            catch (IOException e)
            {
                Debug.LogWarning($"一時的なプロフィールのフォルダを消せませんでした: {_folder} ({e.Message})");
            }
        }
    }
}
