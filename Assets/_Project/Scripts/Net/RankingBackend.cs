using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Airerage.Runtime.Profile;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using Unity.Services.Leaderboards.Models;
using UnityEngine;

namespace Airerage.Net
{
    /// <summary>ランキングのサービスから届いた 1 件（まだ確かめていない値。Metadata は送った人の PC が書いた文字）。</summary>
    public sealed class RankingEntry
    {
        public string PlayerId = string.Empty;

        /// <summary>順位（1 から）。</summary>
        public int Rank;
        public double Score;

        /// <summary>送った人が付けた情報（RankingMeta の JSON。なければ空）。</summary>
        public string Metadata = string.Empty;
    }

    /// <summary>上位の 1 ページと、載っている人の数。</summary>
    public sealed class RankingPage
    {
        public IReadOnlyList<RankingEntry> Entries = Array.Empty<RankingEntry>();
        public int Total;
    }

    /// <summary>ランキングのサービスでの失敗（使う側はこの例外だけを見る。中の例外は InnerException）。</summary>
    public sealed class RankingException : Exception
    {
        public RankingException(RankingProblem problem, string message, float retryAfter = 0f, Exception inner = null) : base(message, inner)
        {
            Problem = problem;
            RetryAfter = retryAfter;
        }

        public RankingProblem Problem { get; }

        /// <summary>Busy のとき、待つ秒数。</summary>
        public float RetryAfter { get; }
    }

    /// <summary>
    /// ランキングのサービス（本物は UnityLeaderboardsBackend。テストでは偽物。docs/23 6.25）。失敗は RankingException を投げる。
    /// </summary>
    public interface IRankingBackend
    {
        /// <summary>サインインして、自分の番号を返す（済んでいればすぐ返す）。</summary>
        Task<string> SignInAsync();

        /// <summary>値を送る（表の決まりで、良い方を残すか・いちばん新しい値にするかが決まる）。</summary>
        Task SubmitAsync(string board, double score, IReadOnlyDictionary<string, object> metadata);

        /// <summary>上位 count 人。</summary>
        Task<RankingPage> TopAsync(string board, int count);

        /// <summary>自分と、上下 range 人ずつ（自分が載っていなければ空）。</summary>
        Task<IReadOnlyList<RankingEntry>> AroundAsync(string board, int range);
    }

    /// <summary>
    /// ランキングに付ける情報（サービスの Metadata。1024 バイトまで）。書いた人の PC の値なので、読む側は信用せずに、名前・キャラクターを
    /// 確かめてから出す。項目の名前は、置いた表に残る値の鍵なので変えない。
    /// </summary>
    [Serializable]
    public sealed class RankingMeta
    {
        public string name = string.Empty;
        public string character = string.Empty;
        public string build = string.Empty;
        public int[] splits = new int[0];
        public string title = string.Empty;
        public string pattern = string.Empty;
        public int matches;
        public int wins;

        /// <summary>JSON の文字から読む（空・壊れた文字なら初めの値）。</summary>
        public static RankingMeta Read(string json)
        {
            var meta = new RankingMeta();
            if (string.IsNullOrEmpty(json))
            {
                return meta;
            }
            try
            {
                JsonUtility.FromJsonOverwrite(json, meta);
            }
            catch (ArgumentException e)
            {
                // ほかの人が送った文字が JSON ではなかった（名前なしの行として出す）。
                Debug.LogWarning($"ランキング: 付いている情報を読めません（{e.Message}）");
                return new RankingMeta();
            }
            return meta;
        }
    }

    /// <summary>Unity Leaderboards を使うランキング（匿名のサインインは Relay・部屋の一覧と共通）。</summary>
    public sealed class UnityLeaderboardsBackend : IRankingBackend
    {
        public async Task<string> SignInAsync()
        {
            await Guard(ServiceSignIn.EnsureAsync());
            return AuthenticationService.Instance.PlayerId;
        }

        public async Task SubmitAsync(string board, double score, IReadOnlyDictionary<string, object> metadata)
        {
            await Guard(LeaderboardsService.Instance.AddPlayerScoreAsync(board, score, new AddPlayerScoreOptions { Metadata = metadata }));
        }

        public async Task<RankingPage> TopAsync(string board, int count)
        {
            LeaderboardScoresPage page = await Guard(LeaderboardsService.Instance.GetScoresAsync(board,
                new GetScoresOptions { Offset = 0, Limit = count, IncludeMetadata = true }));
            return new RankingPage { Entries = Convert(page.Results), Total = page.Total };
        }

        public async Task<IReadOnlyList<RankingEntry>> AroundAsync(string board, int range)
        {
            try
            {
                LeaderboardScores scores = await LeaderboardsService.Instance.GetPlayerRangeAsync(board,
                    new GetPlayerRangeOptions { RangeLimit = range, IncludeMetadata = true });
                return Convert(scores.Results);
            }
            catch (LeaderboardsException e) when (e.Reason == LeaderboardsExceptionReason.EntryNotFound)
            {
                // まだ載っていない（失敗ではない）。
                return Array.Empty<RankingEntry>();
            }
            catch (Exception e) when (IsServiceError(e))
            {
                throw Wrap(e);
            }
        }

        private static List<RankingEntry> Convert(List<LeaderboardEntry> entries)
        {
            var converted = new List<RankingEntry>();
            if (entries == null)
            {
                return converted;
            }
            foreach (LeaderboardEntry entry in entries)
            {
                converted.Add(new RankingEntry
                {
                    PlayerId = entry.PlayerId ?? string.Empty,
                    // サービスの順位は 0 から。
                    Rank = entry.Rank + 1,
                    Score = entry.Score,
                    Metadata = entry.Metadata ?? string.Empty,
                });
            }
            return converted;
        }

        private static async Task Guard(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception e) when (IsServiceError(e))
            {
                throw Wrap(e);
            }
        }

        private static async Task<T> Guard<T>(Task<T> task)
        {
            try
            {
                return await task;
            }
            catch (Exception e) when (IsServiceError(e))
            {
                throw Wrap(e);
            }
        }

        // サービスの部品が投げる例外（通信・サインイン・初期化・プロジェクトの設定がない）。
        private static bool IsServiceError(Exception e)
        {
            return e is RequestFailedException || e is ServicesInitializationException || e is ArgumentException || e is InvalidOperationException;
        }

        private static RankingException Wrap(Exception e)
        {
            switch (e)
            {
                case LeaderboardsRateLimitedException limited:
                    return new RankingException(RankingProblem.Busy, limited.Message, Mathf.Max(1f, limited.RetryAfter), limited);
                case LeaderboardsException leaderboards:
                    switch (leaderboards.Reason)
                    {
                        case LeaderboardsExceptionReason.LeaderboardNotFound:
                        case LeaderboardsExceptionReason.NotFound:
                            return new RankingException(RankingProblem.NoBoard, leaderboards.Message, 0f, leaderboards);
                        case LeaderboardsExceptionReason.NoInternetConnection:
                        case LeaderboardsExceptionReason.ServiceUnavailable:
                            return new RankingException(RankingProblem.Offline, leaderboards.Message, 0f, leaderboards);
                        case LeaderboardsExceptionReason.TooManyRequests:
                            return new RankingException(RankingProblem.Busy, leaderboards.Message, 10f, leaderboards);
                    }
                    return new RankingException(RankingProblem.Failed, $"{leaderboards.Reason}: {leaderboards.Message}", 0f, leaderboards);
                case RequestFailedException failed when failed.ErrorCode == CommonErrorCodes.TransportError
                    || failed.ErrorCode == CommonErrorCodes.Timeout || failed.ErrorCode == CommonErrorCodes.ServiceUnavailable:
                    return new RankingException(RankingProblem.Offline, failed.Message, 0f, failed);
                default:
                    return new RankingException(RankingProblem.Failed, $"{e.GetType().Name}: {e.Message}", 0f, e);
            }
        }
    }
}
