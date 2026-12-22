using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Airerage.Core.Match;
using Airerage.Runtime.Profile;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Airerage.Net.Tests
{
    /// <summary>
    /// ネットワークのランキングの窓口（docs/23_quality_up_plan.md T10-25）を、偽物のサービスで確かめる: 送っていない自己ベストを先に送ること、
    /// 同じ値を何度も送らないこと、少しの間は読み直さないこと、つながらない・表がないときも例外を出さないこと、ほかの人が送ったおかしな値の扱い。
    /// </summary>
    public sealed class RankingServiceTests
    {
        private const string Athletic = "time_attack_2_athletic";

        // 表を持つ偽物のサービス（時間の表は短い順で良い方を残し、ランク戦の表は高い順でいちばん新しい値）。
        private sealed class FakeBackend : IRankingBackend
        {
            public readonly Dictionary<string, Dictionary<string, RankingEntry>> Boards = new Dictionary<string, Dictionary<string, RankingEntry>>();
            public readonly List<string> Submitted = new List<string>();
            public string Me = "me";
            public int Reads;
            public RankingProblem Fail = RankingProblem.None;
            public string MissingBoard = string.Empty;

            public void Add(string board, string id, double score, string metadata)
            {
                Board(board)[id] = new RankingEntry { PlayerId = id, Score = score, Metadata = metadata };
            }

            private Dictionary<string, RankingEntry> Board(string board)
            {
                if (!Boards.TryGetValue(board, out Dictionary<string, RankingEntry> entries))
                {
                    Boards[board] = entries = new Dictionary<string, RankingEntry>();
                }
                return entries;
            }

            private void Check(string board)
            {
                if (Fail != RankingProblem.None)
                {
                    throw new RankingException(Fail, "偽物の失敗", 12f);
                }
                if (board == MissingBoard)
                {
                    throw new RankingException(RankingProblem.NoBoard, "表がない");
                }
            }

            private List<RankingEntry> Sorted(string board)
            {
                IEnumerable<RankingEntry> entries = Board(board).Values;
                List<RankingEntry> sorted = (RankingBoards.IsTimeBoard(board) ? entries.OrderBy(e => e.Score) : entries.OrderByDescending(e => e.Score)).ToList();
                for (int i = 0; i < sorted.Count; i++)
                {
                    sorted[i].Rank = i + 1;
                }
                return sorted;
            }

            public Task<string> SignInAsync()
            {
                Check(null);
                return Task.FromResult(Me);
            }

            public Task SubmitAsync(string board, double score, IReadOnlyDictionary<string, object> metadata)
            {
                Check(board);
                Submitted.Add($"{board}={score}");
                var meta = new RankingMeta { name = (string)metadata["name"], character = (string)metadata["character"] };
                if (metadata.TryGetValue("matches", out object matches))
                {
                    meta.matches = (int)matches;
                    meta.wins = (int)metadata["wins"];
                }
                bool better = !Board(board).TryGetValue(Me, out RankingEntry before) || !RankingBoards.IsTimeBoard(board) || score < before.Score;
                if (better)
                {
                    Add(board, Me, score, JsonUtility.ToJson(meta));
                }
                return Task.CompletedTask;
            }

            public Task<RankingPage> TopAsync(string board, int count)
            {
                Check(board);
                Reads++;
                List<RankingEntry> sorted = Sorted(board);
                return Task.FromResult(new RankingPage { Entries = sorted.Take(count).ToList(), Total = sorted.Count });
            }

            public Task<IReadOnlyList<RankingEntry>> AroundAsync(string board, int range)
            {
                Check(board);
                List<RankingEntry> sorted = Sorted(board);
                int me = sorted.FindIndex(e => e.PlayerId == Me);
                IReadOnlyList<RankingEntry> rows = me < 0 ? new List<RankingEntry>() : sorted.Skip(Math.Max(0, me - range)).Take(me - Math.Max(0, me - range) + range + 1).ToList();
                return Task.FromResult(rows);
            }
        }

        private string _folder;
        private ProfileStore _store;
        private FakeBackend _backend;
        private GameObject _object;
        private RankingService _service;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "airerage-ranking-" + Guid.NewGuid().ToString("N"));
            _store = new ProfileStore(_folder);
            _backend = new FakeBackend();
            _object = new GameObject("RankingService");
            _service = _object.AddComponent<RankingService>();
            _service.UseBackend(_backend);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_object);
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        // 偽物はすぐに答えるので、その場で終わっている。
        private RankingView Load(string board, bool force = false)
        {
            Task<RankingView> task = _service.Load(board, _store, force);
            Assert.That(task.IsCompleted, Is.True);
            Assert.That(task.Exception, Is.Null, "例外を外へ出した");
            return task.Result;
        }

        private void Record(string stage, string character, int ticks)
        {
            _store.Update(p => p.RecordTimeAttack(new TimeAttackRecord { Stage = stage, Character = character, Ticks = ticks, Splits = new[] { ticks }, Course = TimeAttackRecord.CurrentCourse }));
        }

        [Test]
        public void UnsentBest_IsSentBeforeReading_AndOnlyOnce()
        {
            _backend.Add(Athletic, "rival", 3000, "{\"name\":\"RIVAL\"}");
            Record("Stage_Athletic", "Thief", 4000);
            Record("Stage_Athletic", "StormRunner", 3600);
            RankingView view = Load(Athletic);
            Assert.That(_backend.Submitted, Is.EqualTo(new[] { Athletic + "=3600" }), "ステージでいちばん速い記録を 1 回だけ送る");
            Assert.That(view.Top.Count, Is.EqualTo(2));
            Assert.That(view.Own.Rank, Is.EqualTo(2));
            Assert.That(view.Own.Character, Is.EqualTo("StormRunner"));
            Assert.That(view.Above.Name, Is.EqualTo("RIVAL"));
            Assert.That(view.GapText(), Does.Contain("10.00"), "すぐ上の人までの差（600 ティック）が違う");

            Load(Athletic, force: true);
            Assert.That(_backend.Submitted.Count, Is.EqualTo(1), "同じ値をもう一度送った");
            Record("Stage_Athletic", "Thief", 2999);
            view = Load(Athletic, force: true);
            Assert.That(_backend.Submitted.Count, Is.EqualTo(2));
            Assert.That(view.Own.Rank, Is.EqualTo(1));
            Assert.That(view.Above, Is.Null);

            // 別の人としてサインインした（PC の移し替えなど）: その人としてはまだ送っていない。
            _backend.Me = "another";
            Load(Athletic, force: true);
            Assert.That(_backend.Submitted.Count, Is.EqualTo(3));
        }

        [Test]
        public void SameBoard_IsNotReadAgainForAWhile_ButFailuresAreRetried()
        {
            Load(Athletic);
            Load(Athletic);
            Assert.That(_backend.Reads, Is.EqualTo(1), "少し前に読んだ表を読み直した");
            Load(Athletic, force: true);
            Assert.That(_backend.Reads, Is.EqualTo(2));
            Assert.That(_service.Cached(Athletic), Is.Not.Null);
            Assert.That(_service.Cached("time_attack_2_lab"), Is.Null);

            LogAssert.Expect(LogType.Warning, new Regex("を読めません"));
            _backend.Fail = RankingProblem.Offline;
            RankingView failed = Load("time_attack_2_lab");
            Assert.That(failed.Problem, Is.EqualTo(RankingProblem.Offline));
            Assert.That(failed.ProblemText, Is.Not.Empty);
            _backend.Fail = RankingProblem.None;
            Assert.That(Load("time_attack_2_lab").Succeeded, Is.True, "失敗を覚えていて、読み直さない");
        }

        [Test]
        public void SyncTimes_SendsEveryUnsentBest_AndSkipsAMissingBoard()
        {
            Record("Stage_Athletic", "Thief", 4000);
            Record("Stage_Lab", "Thief", 5000);
            Record("Stage_Forest", "Thief", 6000);
            _backend.MissingBoard = "time_attack_2_lab";
            LogAssert.Expect(LogType.Warning, new Regex("time_attack_2_lab"));
            Task sync = _service.SyncTimes(_store);
            Assert.That(sync.IsCompleted && sync.Exception == null, Is.True);
            Assert.That(_backend.Submitted, Is.EquivalentTo(new[] { "time_attack_2_athletic=4000", "time_attack_2_forest=6000" }));

            // 表ができたら、残りだけを送る。
            _backend.MissingBoard = string.Empty;
            _service.SyncTimes(_store);
            Assert.That(_backend.Submitted.Count, Is.EqualTo(3));
            Assert.That(_backend.Submitted[2], Is.EqualTo("time_attack_2_lab=5000"));

            // つながらなくても例外にしない。
            Record("Stage_Lab", "Thief", 4900);
            _backend.Fail = RankingProblem.Busy;
            LogAssert.Expect(LogType.Warning, new Regex("送れませんでした"));
            Assert.That(_service.SyncTimes(_store).Exception, Is.Null);
        }

        [Test]
        public void Rating_IsSentOnlyAfterARankedMatch()
        {
            Load(RankingBoards.Ranked);
            Assert.That(_backend.Submitted, Is.Empty, "ランク戦をしていない人を表に載せた");
            RankedStore.Current(_store, DateTime.UtcNow);
            RankedStore.Finish(_store, 32, true);
            RankingView view = Load(RankingBoards.Ranked, force: true);
            Assert.That(_backend.Submitted, Is.EqualTo(new[] { $"ranked={RatingRules.Initial + 32}" }));
            Assert.That(view.Own.Score, Is.EqualTo(RatingRules.Initial + 32));
            Assert.That(view.Own.Matches, Is.EqualTo(1));
            Assert.That(view.Own.Wins, Is.EqualTo(1));
            Assert.That(_store.Load().Ranked.Unsent, Is.False);
            Load(RankingBoards.Ranked, force: true);
            Assert.That(_backend.Submitted.Count, Is.EqualTo(1), "変わっていないレートを送り直した");
            // 下がっても送る（いちばん新しい値）。
            RankedStore.Finish(_store, -50, false);
            Assert.That(Load(RankingBoards.Ranked, force: true).Own.Score, Is.EqualTo(RatingRules.Initial - 18));
        }

        [Test]
        public void StrangeEntriesFromOthers_AreCleanedOrDropped()
        {
            _backend.Add(Athletic, "a", 0, "{}");
            _backend.Add(Athletic, "b", double.NaN, "{}");
            _backend.Add(Athletic, "c", 3000, "{\"name\":\"<size=200>BIG\\n</size>\",\"character\":\"NoSuchCharacter\",\"title\":\"no.such.title\"}");
            _backend.Add(Athletic, "d", 3100, "これは JSON ではない");
            LogAssert.Expect(LogType.Warning, new Regex("付いている情報を読めません"));
            RankingView view = Load(Athletic);
            Assert.That(view.Succeeded, Is.True);
            Assert.That(view.Top.Count, Is.EqualTo(2), "あり得ない値の行を出した");
            Assert.That(view.Top[0].Name, Does.Not.Contain("\n"), "名前の改行をそのまま出した");
            Assert.That(view.Top[0].Card.Title, Is.EqualTo(0));
            Assert.That(view.Top[1].Name, Is.EqualTo(RankingService.NoName));
            Assert.That(view.Own, Is.Null);
        }
    }
}
