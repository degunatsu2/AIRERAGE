using System;
using System.Collections.Generic;
using System.IO;
using Airerage.Core.Match;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 自分のランク戦の成績（docs/23_quality_up_plan.md T10-25。O-3）と、ランキングの表の設定のファイル: 途中でゲームを終えたら次に開いたときに
    /// 下がること、シーズンの切り替え、段位の紋章、すべてのステージに表の設定があること。
    /// </summary>
    public sealed class RankedRecordTests
    {
        private const string BoardFolder = "Assets/_Project/Online/Leaderboards";
        private static readonly DateTime FirstSeason = new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc);

        private string _folder;
        private ProfileStore _store;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "airerage-ranked-record-" + Guid.NewGuid().ToString("N"));
            _store = new ProfileStore(_folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        [Test]
        public void ClosingTheGameMidMatch_CountsAsALoss_NextTime_ButNotInTheSameGame()
        {
            RankedStore.Current(_store, FirstSeason);
            RankedStore.Begin(_store, -25, "Thief");
            Assert.That(RankedStore.Current(_store, FirstSeason).Rating, Is.EqualTo(RatingRules.Initial), "試合の途中に画面を開いただけで下がった");
            // ゲームを開き直した（印が違う）。
            RankedRecord record = RankedStore.Settle(_store, FirstSeason, "next game");
            Assert.That(record.Rating, Is.EqualTo(RatingRules.Initial - 25));
            Assert.That(record.Matches, Is.EqualTo(1));
            Assert.That(record.Wins, Is.EqualTo(0));
            Assert.That(record.Unsent, Is.True);
            Assert.That(RankedStore.Settle(_store, FirstSeason, "third game").Rating, Is.EqualTo(RatingRules.Initial - 25), "2 回下げた");
        }

        [Test]
        public void FinishAndCancel_ClearThePendingLoss()
        {
            RankedStore.Current(_store, FirstSeason);
            RankedStore.Begin(_store, -25, "Thief");
            RankedRecord won = RankedStore.Finish(_store, 40, true);
            Assert.That(won.Rating, Is.EqualTo(RatingRules.Initial + 40));
            Assert.That(won.Best, Is.EqualTo(RatingRules.Initial + 40));
            Assert.That(RankedStore.Settle(_store, FirstSeason, "next game").Rating, Is.EqualTo(RatingRules.Initial + 40));
            RankedStore.Begin(_store, -25, "Thief");
            RankedStore.Cancel(_store);
            Assert.That(RankedStore.Settle(_store, FirstSeason, "next game").Rating, Is.EqualTo(RatingRules.Initial + 40), "取り消した試合で下がった");
            Assert.That(RankedStore.Forfeit(_store).Matches, Is.EqualTo(1), "試合をしていないのに負けを足した");
        }

        [Test]
        public void NewSeason_KeepsTheLastResult_AndPullsTheRatingHalfway()
        {
            RankedStore.Current(_store, FirstSeason);
            RankedStore.Finish(_store, 300, true);
            int season = _store.Load().Ranked.Season;
            DateTime next = RatingRules.SeasonEnd(season).AddMinutes(1);
            RankedRecord record = RankedStore.Current(_store, next);
            Assert.That(record.Season, Is.EqualTo(season + 1));
            Assert.That(record.Rating, Is.EqualTo(RatingRules.Initial + 150));
            Assert.That(record.Matches, Is.EqualTo(0));
            Assert.That(record.Unsent, Is.False, "まだ試合をしていないシーズンの表に送ろうとする");
            Assert.That(record.LastSeason, Is.EqualTo(season));
            Assert.That(record.LastRating, Is.EqualTo(RatingRules.Initial + 300));
            Assert.That(record.LastMatches, Is.EqualTo(1));
            // 時計を戻しても、シーズンは戻らない。
            Assert.That(RankedStore.Current(_store, FirstSeason).Season, Is.EqualTo(season + 1));
            // 遊ばなかったシーズンでは、前に遊んだシーズンの結果を消さない。
            record = RankedStore.Current(_store, RatingRules.SeasonEnd(season + 1).AddMinutes(1));
            Assert.That(record.LastSeason, Is.EqualTo(season));
            Assert.That(record.Rating, Is.EqualTo(RatingRules.Initial + 75));
        }

        [Test]
        public void BrokenValues_AreFixedWhenLoading()
        {
            _store.Update(p =>
            {
                p.Ranked.Rating = 999999;
                p.Ranked.Matches = -3;
                p.Ranked.Wins = 50;
            });
            RankedRecord record = _store.Load().Ranked;
            Assert.That(record.Rating, Is.EqualTo(RatingRules.Max));
            Assert.That(record.Matches, Is.EqualTo(0));
            Assert.That(record.Wins, Is.EqualTo(0));
            _store.Update(p => p.Ranked = null);
            Assert.That(_store.Load().Ranked.Rating, Is.EqualTo(RatingRules.Initial), "ランク戦の成績のない前の版のプロフィールを読めない");
        }

        [Test]
        public void EveryStage_HasALeaderboardFile_AndTheRankedBoardResetsWithTheSeason()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>("Assets/_Project/Data/Stages/StageCatalog.asset");
            var expected = new List<string> { RankingBoards.Ranked };
            foreach (StageDefinition stage in catalog.Stages)
            {
                string board = RankingBoards.TimeBoard(stage.SceneName);
                expected.Add(board);
                string path = $"{BoardFolder}/{board}.lb";
                Assert.That(File.Exists(path), Is.True, $"{stage.DisplayName} のランキングの設定（{path}）がない。ステージを足したら作って置く");
                string text = File.ReadAllText(path);
                Assert.That(text, Does.Contain("\"SortOrder\": \"asc\"").And.Contain("\"UpdateType\": \"keepBest\""), path);
                Assert.That(text, Does.Contain(stage.DisplayName), $"{path} の名前がステージの名前でない");
            }
            foreach (string file in Directory.GetFiles(BoardFolder, "*.lb"))
            {
                Assert.That(expected, Does.Contain(Path.GetFileNameWithoutExtension(file)), "どのステージのものでもない表の設定がある");
            }
            string ranked = File.ReadAllText($"{BoardFolder}/{RankingBoards.Ranked}.lb");
            Assert.That(ranked, Does.Contain("\"SortOrder\": \"desc\"").And.Contain("\"UpdateType\": \"keepLatest\""));
            Assert.That(ranked, Does.Contain($"\"Start\": \"{RatingRules.FirstSeasonEnd:yyyy-MM-dd'T'HH:mm:ss'Z'}\""), "表のリセットとゲームのシーズンの境目が違う");
            Assert.That(ranked, Does.Contain("0 0 1 1,4,7,10 *"));
            Assert.That(RatingRules.SeasonMonths, Is.EqualTo(3));
        }

        [Test]
        public void Emblems_DifferByTier_AndAreReused()
        {
            var seen = new HashSet<Hash128>();
            for (int t = 0; t <= (int)RankTier.Master; t++)
            {
                var step = new RankStep((RankTier)t, t == (int)RankTier.Master ? 0 : 1);
                Texture2D texture = RankEmblems.Texture(step);
                Assert.That(texture.width, Is.EqualTo(RankEmblems.Size));
                Assert.That(RankEmblems.Texture(step), Is.SameAs(texture), "同じ紋章を描き直した");
                Assert.That(seen.Add(Hash128.Compute(RankEmblems.Paint(step))), Is.True, $"{step.Tier} の紋章がほかと同じ");
                Assert.That(RankEmblems.NameOf(step), Is.Not.Empty);
                Assert.That(RankEmblems.NameOf(step, true), Is.Not.Empty);
            }
            Assert.That(RankEmblems.Texture(new RankStep(RankTier.Gold, 1)), Is.Not.SameAs(RankEmblems.Texture(new RankStep(RankTier.Gold, 3))), "段の違いが紋章に出ない");
        }
    }
}
