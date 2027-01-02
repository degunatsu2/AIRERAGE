using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using Airerage.Net;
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
        private Func<IRankingBackend> _previousRanking;

        [OneTimeSetUp]
        public void UseTemporaryProfile()
        {
            _previous = ProfileStore.DefaultFolderOverride;
            _folder = Path.Combine(Path.GetTempPath(), "airerage-playmode-profile-" + Guid.NewGuid().ToString("N"));
            ProfileStore.DefaultFolderOverride = _folder;
            // 本物のランキング（Unity Leaderboards）に、テストの記録を送らない（docs/23 6.25）。
            _previousRanking = RankingService.BackendOverride;
            RankingService.BackendOverride = () => new OfflineRankingBackend();
        }

        [OneTimeTearDown]
        public void RestoreProfile()
        {
            ProfileStore.DefaultFolderOverride = _previous;
            RankingService.BackendOverride = _previousRanking;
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

        // つながらないランキング（どの問い合わせも Offline）。
        private sealed class OfflineRankingBackend : IRankingBackend
        {
            public Task<string> SignInAsync() => throw new RankingException(RankingProblem.Offline, "テスト中（つながない）");

            public Task SubmitAsync(string board, double score, IReadOnlyDictionary<string, object> metadata) => throw new RankingException(RankingProblem.Offline, "テスト中（つながない）");

            public Task<RankingPage> TopAsync(string board, int count) => throw new RankingException(RankingProblem.Offline, "テスト中（つながない）");

            public Task<IReadOnlyList<RankingEntry>> AroundAsync(string board, int range) => throw new RankingException(RankingProblem.Offline, "テスト中（つながない）");
        }
    }
}
