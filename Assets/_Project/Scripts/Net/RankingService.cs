using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Profile;
using UnityEngine;

namespace Airerage.Net
{
    /// <summary>
    /// ネットワークのランキング（docs/23_quality_up_plan.md 6.25。M-4 のタイムアタックと O-3 のランク戦）。App のシーンに置き、メニューの RANKING の
    /// 画面とタイムアタックの結果が OnlineRanking として使う。
    /// - 表を読むときは、その表のまだ送っていない自己ベストを先に送ってから、上位 10 人と自分の周り（上下 5 人）を読む。つながらなかった間の
    ///   記録や、ランキングができる前の記録も、次に開いたときに載る。
    /// - 同じ表は 60 秒の間は読み直さない（force のとき・送ったときは読む）。同じ表を同時に 2 回は問い合わせない。
    /// - 試合・シミュレーションには関わらない。失敗しても例外を外へ出さず、理由を RankingView.Problem で返す（ゲームは続く）。
    /// - 送る物: ゲームで付けた名前・キャラクター・時間・区切り・ビルドの版だけ（docs/23 6.25）。
    /// </summary>
    public sealed class RankingService : OnlineRanking
    {
        /// <summary>同じ表を読み直さない秒数【仮】。</summary>
        public const float CacheSeconds = 60f;

        /// <summary>上位の行の数。</summary>
        public const int TopCount = 10;

        /// <summary>自分の上下の行の数（合わせて 11 行）。</summary>
        public const int AroundRange = 5;

        /// <summary>名前を付けていない人の名前。</summary>
        public const string NoName = "PLAYER";

        private sealed class CacheEntry
        {
            public RankingView View;
            public float LoadedAt;
        }

        private readonly Dictionary<string, CacheEntry> _cache = new Dictionary<string, CacheEntry>(StringComparer.Ordinal);
        private readonly Dictionary<string, Task<RankingView>> _loading = new Dictionary<string, Task<RankingView>>(StringComparer.Ordinal);
        private IRankingBackend _backend;
        private Task _syncing;

        /// <summary>
        /// テストで、本物のサービスの代わりに使う物（null なら Unity Leaderboards）。PlayMode のテストの間は、本物のランキングに書かないように
        /// いつも偽物にする（PlayModeTestStorage）。
        /// </summary>
        public static Func<IRankingBackend> BackendOverride { get; set; }

        private IRankingBackend Backend => _backend ?? (_backend = BackendOverride != null ? BackendOverride() : new UnityLeaderboardsBackend());

        /// <summary>使うサービスを入れ替える（テスト用。前に読んだ物は捨てる）。</summary>
        public void UseBackend(IRankingBackend backend)
        {
            _backend = backend;
            _cache.Clear();
            _loading.Clear();
        }

        public override RankingView Cached(string board)
        {
            return board != null && _cache.TryGetValue(board, out CacheEntry entry) ? entry.View : null;
        }

        public override Task<RankingView> Load(string board, ProfileStore store, bool force)
        {
            if (string.IsNullOrEmpty(board))
            {
                return Task.FromResult(new RankingView { Problem = RankingProblem.NoBoard });
            }
            if (_loading.TryGetValue(board, out Task<RankingView> running) && !running.IsCompleted)
            {
                // 同じ表を読んでいる途中。force なら、終わった後にもう一度読む（送ったばかりの値を入れるため）。
                return force ? LoadAfter(running, board, store) : running;
            }
            if (!force && _cache.TryGetValue(board, out CacheEntry entry) && Time.realtimeSinceStartup - entry.LoadedAt < KeepSeconds(entry.View))
            {
                return Task.FromResult(entry.View);
            }
            Task<RankingView> task = LoadNow(board, store);
            _loading[board] = task;
            return task;
        }

        // 読めた表は 60 秒、待てと言われた表は言われた秒数、ほかの失敗は残さない（すぐ試し直せる）。
        private static float KeepSeconds(RankingView view)
        {
            return view.Succeeded ? CacheSeconds : view.Problem == RankingProblem.Busy ? view.RetryAfter : 0f;
        }

        private async Task<RankingView> LoadAfter(Task<RankingView> running, string board, ProfileStore store)
        {
            await running;
            return await Load(board, store, true);
        }

        private async Task<RankingView> LoadNow(string board, ProfileStore store)
        {
            RankingView view;
            try
            {
                string me = await Backend.SignInAsync();
                if (RankingBoards.IsTimeBoard(board))
                {
                    await SendBestTime(board, me, store);
                }
                else if (board == RankingBoards.Ranked)
                {
                    await SendRating(me, store);
                }
                Task<RankingPage> top = Backend.TopAsync(board, TopCount);
                Task<IReadOnlyList<RankingEntry>> around = Backend.AroundAsync(board, AroundRange);
                await Task.WhenAll(top, around);
                view = BuildView(board, me, top.Result, around.Result);
            }
            catch (RankingException e)
            {
                Debug.LogWarning($"{nameof(RankingService)}: 表 {board} を読めません（{e.Problem}）: {e.Message}");
                view = new RankingView { Board = board, Problem = e.Problem, RetryAfter = e.RetryAfter };
            }
            _cache[board] = new CacheEntry { View = view, LoadedAt = Time.realtimeSinceStartup };
            return view;
        }

        // 表 board のステージの自己ベスト（どのキャラクターでも）が、前に送った値より速ければ送る。
        private async Task SendBestTime(string board, string me, ProfileStore store)
        {
            if (store == null)
            {
                return;
            }
            PlayerProfile profile = store.Load();
            TimeAttackRecord best = null;
            foreach (TimeAttackRecord record in profile.TimeAttack)
            {
                if (record.IsCurrent && RankingBoards.TimeBoard(record.Stage) == board && (best == null || record.Ticks < best.Ticks))
                {
                    best = record;
                }
            }
            if (best == null || best.Ticks <= 0)
            {
                return;
            }
            int? sent = profile.SentScore(me, board);
            if (sent.HasValue && sent.Value <= best.Ticks)
            {
                return;
            }
            int ticks = best.Ticks;
            await Backend.SubmitAsync(board, ticks, new Dictionary<string, object>
            {
                ["name"] = LocalName(),
                ["character"] = best.Character,
                ["build"] = BuildFingerprint.Short(best.Build),
                ["splits"] = best.Splits ?? new int[0],
            });
            store.Update(saved => saved.MarkRankingSent(me, board, ticks));
        }

        // 自分のランク戦のレート（このシーズンに 1 試合でもしていて、まだ送っていなければ）を送る。
        private async Task SendRating(string me, ProfileStore store)
        {
            if (store == null)
            {
                return;
            }
            RankedRecord record = RankedStore.Current(store, DateTime.UtcNow);
            if (record.Matches == 0 || (!record.Unsent && store.Load().SentScore(me, RankingBoards.Ranked).HasValue))
            {
                return;
            }
            PlayerProfile profile = store.Load();
            PlayerCard card = PlayerCard.Of(profile);
            int rating = record.Rating;
            int matches = record.Matches;
            await Backend.SubmitAsync(RankingBoards.Ranked, rating, new Dictionary<string, object>
            {
                ["name"] = LocalName(),
                ["character"] = record.Character,
                ["matches"] = matches,
                ["wins"] = record.Wins,
                ["title"] = card.TitleDef != null && card.Title != 0 ? card.TitleDef.Key : string.Empty,
                ["pattern"] = card.PatternDef != null && card.Pattern != 0 ? card.PatternDef.Key : string.Empty,
            });
            store.Update(saved =>
            {
                saved.MarkRankingSent(me, RankingBoards.Ranked, rating);
                if (saved.Ranked.Matches == matches && saved.Ranked.Rating == rating)
                {
                    // 送っている間に次の試合が終わっていなければ、送り終えた。
                    saved.Ranked.Unsent = false;
                }
            });
        }

        public override Task SyncTimes(ProfileStore store)
        {
            if (_syncing == null || _syncing.IsCompleted)
            {
                _syncing = SyncNow(store);
            }
            return _syncing;
        }

        private async Task SyncNow(ProfileStore store)
        {
            if (store == null)
            {
                return;
            }
            var boards = new List<string>();
            foreach (TimeAttackRecord record in store.Load().TimeAttack)
            {
                string board = RankingBoards.TimeBoard(record.Stage);
                if (record.IsCurrent && !boards.Contains(board))
                {
                    boards.Add(board);
                }
            }
            if (boards.Count == 0)
            {
                return;
            }
            try
            {
                string me = await Backend.SignInAsync();
                foreach (string board in boards)
                {
                    try
                    {
                        await SendBestTime(board, me, store);
                    }
                    catch (RankingException e) when (e.Problem == RankingProblem.NoBoard)
                    {
                        // このステージの表だけまだない。ほかの表は送る。
                        Debug.LogWarning($"{nameof(RankingService)}: 表 {board} がまだありません（{e.Message}）");
                    }
                }
            }
            catch (RankingException e)
            {
                // つながらない・問い合わせすぎ: 次に開いたときに送り直す（送れた分は控えてある）。
                Debug.LogWarning($"{nameof(RankingService)}: 自己ベストを送れませんでした（{e.Problem}）: {e.Message}");
            }
        }

        private static string LocalName()
        {
            string name = OnlineSession.SanitizeName(PlayerPrefs.GetString(OnlineConnection.PlayerNameKey, string.Empty));
            return name.Length > 0 ? name : NoName;
        }

        private static RankingView BuildView(string board, string me, RankingPage page, IReadOnlyList<RankingEntry> around)
        {
            var view = new RankingView { Board = board, Total = page.Total, Top = Rows(page.Entries, me), Around = Rows(around, me) };
            foreach (IReadOnlyList<RankingRow> rows in new[] { view.Around, view.Top })
            {
                for (int i = 0; i < rows.Count && view.Own == null; i++)
                {
                    if (rows[i].IsMe)
                    {
                        view.Own = rows[i];
                        view.Above = i > 0 ? rows[i - 1] : null;
                    }
                }
            }
            return view;
        }

        private static List<RankingRow> Rows(IReadOnlyList<RankingEntry> entries, string me)
        {
            var rows = new List<RankingRow>(entries.Count);
            foreach (RankingEntry entry in entries)
            {
                if (entry == null || double.IsNaN(entry.Score) || entry.Score <= 0 || entry.Score > int.MaxValue)
                {
                    // 書き換えたゲームが送った、あり得ない値。
                    continue;
                }
                RankingMeta meta = RankingMeta.Read(entry.Metadata);
                string name = OnlineSession.SanitizeName(meta.name);
                rows.Add(new RankingRow
                {
                    Rank = entry.Rank,
                    Score = (int)Math.Round(entry.Score),
                    IsMe = string.Equals(entry.PlayerId, me, StringComparison.Ordinal),
                    Name = name.Length > 0 ? name : NoName,
                    Character = meta.character ?? string.Empty,
                    Build = meta.build ?? string.Empty,
                    Card = new PlayerCard(CardCatalog.TitleIndex(meta.title), CardCatalog.PatternIndex(meta.pattern)),
                    Matches = Math.Max(0, meta.matches),
                    Wins = Math.Max(0, meta.wins),
                });
            }
            return rows;
        }
    }
}
