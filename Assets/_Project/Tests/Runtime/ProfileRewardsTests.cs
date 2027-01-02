using System;
using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 実績（L-1）・プレイヤーの札（L-2）・熟練度（L-3。docs/23 T10-27）: 一覧の整合（鍵が重ならない・報酬が札の一覧にある・すべての称号と模様に
    /// 手に入れ方がある）、戦績からの達成と報酬（もう一度数えても重ねない）、熟練度のレベル、札を選ぶ規則、模様のつなぎ目、知らせの並び。
    /// </summary>
    public sealed class ProfileRewardsTests
    {
        private static readonly DateTime When = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

        private static MatchSummary Summary(string character, bool won, int damage = 10, int banked = 0, int knockouts = 0)
        {
            return new MatchSummary
            {
                Date = When.ToString("o"),
                Mode = (int)CareerMode.VsCpu,
                Stage = "Stage_Athletic",
                Character = character,
                Place = won ? 1 : 2,
                Players = 4,
                Won = won,
                Knockouts = knockouts,
                Damage = damage,
                CoinsBanked = banked,
                Ticks = 3600,
            };
        }

        [Test]
        public void Catalog_KeysAreUnique_AndEveryRewardExists()
        {
            var keys = new HashSet<string>();
            foreach (AchievementDef def in Achievements.All)
            {
                Assert.That(keys.Add(def.Key), Is.True, $"実績の鍵が重なっている: {def.Key}");
                Assert.That(def.Goal, Is.GreaterThan(0), def.Key);
                Assert.That(def.NameEn, Is.Not.Empty, def.Key);
                Assert.That(def.NameJa, Is.Not.Empty, def.Key);
                Assert.That(def.DescEn, Is.Not.Empty, def.Key);
                Assert.That(def.DescJa, Is.Not.Empty, def.Key);
                Assert.That(def.Reward, Is.Not.Empty, $"{def.Key} に報酬がない");
                bool title = def.Reward.StartsWith("title.", StringComparison.Ordinal);
                int index = title ? CardCatalog.TitleIndex(def.Reward) : CardCatalog.PatternIndex(def.Reward);
                Assert.That(index, Is.GreaterThan(0), $"{def.Key} の報酬 {def.Reward} が札の一覧にない");
            }
            var titles = new HashSet<string>();
            foreach (TitleDef title in CardCatalog.Titles)
            {
                Assert.That(titles.Add(title.Key), Is.True, $"称号の鍵が重なっている: {title.Key}");
            }
            var patterns = new HashSet<string>();
            foreach (PatternDef pattern in CardCatalog.Patterns)
            {
                Assert.That(patterns.Add(pattern.Key), Is.True, $"模様の鍵が重なっている: {pattern.Key}");
            }
            Assert.That(CardCatalog.Patterns.Count, Is.LessThanOrEqualTo(byte.MaxValue), "模様の番号は 1 バイトで送る");
            Assert.That(CardCatalog.Titles.Count, Is.LessThanOrEqualTo(ushort.MaxValue));
        }

        [Test]
        public void EveryTitleAndPattern_HasAWayToGetIt()
        {
            for (int i = 1; i < CardCatalog.Titles.Count; i++)
            {
                string text = ProfileRewards.SourceText(CardCatalog.Titles[i].Key, false);
                Assert.That(text, Is.Not.EqualTo("Not available yet"), $"称号 {CardCatalog.Titles[i].Key} の手に入れ方がない");
                Assert.That(CardCatalog.TitleText(CardCatalog.Titles[i], false), Is.Not.Empty);
                Assert.That(CardCatalog.TitleText(CardCatalog.Titles[i], true), Is.Not.Empty);
            }
            for (int i = 1; i < CardCatalog.Patterns.Count; i++)
            {
                string text = ProfileRewards.SourceText(CardCatalog.Patterns[i].Key, false);
                Assert.That(text, Is.Not.EqualTo("Not available yet"), $"模様 {CardCatalog.Patterns[i].Key} の手に入れ方がない");
                Assert.That(CardCatalog.Patterns[i].Shape, Is.Not.EqualTo(CardPatternShape.Plain), CardCatalog.Patterns[i].Key);
            }
            Assert.That(ProfileRewards.SourceText(Mastery.TitleKey("Thief", 2), false, key => key == "Thief" ? "THIEF" : key),
                Does.Contain("level 10").And.Contain("THIEF"));
        }

        [Test]
        public void EveryCharacter_HasAnEpithet_AndMasteryRewards()
        {
            foreach (Mastery.Epithet epithet in Mastery.Epithets)
            {
                Assert.That(CardCatalog.PatternIndex(Mastery.PatternKey(epithet.Character)), Is.GreaterThan(0), epithet.Character);
                for (int tier = 1; tier <= Mastery.TitleLevels.Length; tier++)
                {
                    string key = Mastery.TitleKey(epithet.Character, tier);
                    Assert.That(CardCatalog.TitleIndex(key), Is.GreaterThan(0), key);
                    Assert.That(ProfileRewards.TryParseMasteryTitle(key, out string character, out int parsed), Is.True, key);
                    Assert.That(character, Is.EqualTo(epithet.Character));
                    Assert.That(parsed, Is.EqualTo(tier));
                }
            }
            Assert.That(ProfileRewards.TryParseMasteryTitle("title.veteran", out _, out _), Is.False);
            Assert.That(ProfileRewards.TryParseMasteryTitle("title.mastery.Thief.9", out _, out _), Is.False);
        }

        [Test]
        public void MasteryLevels_GrowWithXp_AndStopAtTheMax()
        {
            Assert.That(Mastery.Level(0), Is.EqualTo(1));
            Assert.That(Mastery.Level(Mastery.XpToReach(2) - 1), Is.EqualTo(1));
            Assert.That(Mastery.Level(Mastery.XpToReach(2)), Is.EqualTo(2));
            Assert.That(Mastery.Level(Mastery.XpToReach(Mastery.MaxLevel)), Is.EqualTo(Mastery.MaxLevel));
            Assert.That(Mastery.Level(long.MaxValue / 4), Is.EqualTo(Mastery.MaxLevel));
            for (int level = 2; level <= Mastery.MaxLevel; level++)
            {
                Assert.That(Mastery.XpToReach(level), Is.GreaterThan(Mastery.XpToReach(level - 1)), $"レベル {level}");
            }
            Mastery.Progress(Mastery.XpToReach(3) + 7, out int at, out long into, out long span);
            Assert.That(at, Is.EqualTo(3));
            Assert.That(into, Is.EqualTo(7));
            Assert.That(span, Is.EqualTo(Mastery.XpToReach(4) - Mastery.XpToReach(3)));
        }

        [Test]
        public void AFirstMatch_UnlocksAchievements_AndGrantsRewardsOnce()
        {
            var profile = new PlayerProfile();
            MatchRewards first = ProfileRewards.RecordMatch(profile, Summary("StormRunner", true), false, When, "STORM RUNNER");

            Assert.That(first.Recorded, Is.True);
            Assert.That(profile.HasAchievement("first_flight"), Is.True);
            Assert.That(profile.HasAchievement("first_win"), Is.True);
            Assert.That(profile.HasAchievement("graduate"), Is.False, "チュートリアルを終えていない");
            Assert.That(profile.Owns("title.rookie"), Is.True);
            Assert.That(profile.Owns("title.winner"), Is.True);
            Assert.That(first.Notices.Exists(n => n.Kind == RewardNoticeKind.Achievement && n.Key == "first_flight"), Is.True);
            Assert.That(profile.UnseenAchievements, Is.EqualTo(profile.Achievements.Count), "達成したばかりの実績は NEW");

            // もう一度数えても、同じ実績・報酬を重ねない。
            int unlocked = profile.Achievements.Count;
            int owned = profile.Owned.Count;
            Assert.That(ProfileRewards.Refresh(profile, false, When), Is.Empty);
            Assert.That(profile.Achievements.Count, Is.EqualTo(unlocked));
            Assert.That(profile.Owned.Count, Is.EqualTo(owned));

            // チュートリアルを終えたら、次に数えたときに達成する。
            List<RewardNotice> later = ProfileRewards.Refresh(profile, true, When);
            Assert.That(later.Exists(n => n.Key == "graduate"), Is.True);
            Assert.That(profile.Owns("pattern.checker"), Is.True);
        }

        [Test]
        public void MasteryLevelUp_IsAnnounced_AndGrantsTheCharacterPattern()
        {
            var profile = new PlayerProfile();
            // 1 試合で 2 レベル目に届くだけの経験値（与えた威力 ÷ 4）。
            int damage = (int)Mastery.XpToReach(2) * Mastery.DamagePerXp;
            MatchRewards rewards = ProfileRewards.RecordMatch(profile, Summary("Thief", false, damage), false, When, "THIEF");

            Assert.That(rewards.LevelBefore, Is.EqualTo(1));
            Assert.That(rewards.LevelAfter, Is.GreaterThanOrEqualTo(2));
            Assert.That(rewards.Notices.Exists(n => n.Kind == RewardNoticeKind.MasteryLevel && n.Level == rewards.LevelAfter), Is.True);
            Assert.That(profile.Owns(Mastery.PatternKey("Thief")), Is.True, "レベル 2 でキャラクターの模様");
            Assert.That(rewards.Notices.Exists(n => n.Kind == RewardNoticeKind.MasteryReward && n.Reward == Mastery.PatternKey("Thief")), Is.True);
            Assert.That(ProfileRewards.LevelOf(profile.Career, "Thief"), Is.EqualTo(rewards.LevelAfter));
            Assert.That(ProfileRewards.LevelOf(profile.Career, "Juggernaut"), Is.EqualTo(1), "遊んでいないキャラクターは 1");
        }

        [Test]
        public void OldCareers_AreCountedAgain_WhenTheProfileIsRefreshed()
        {
            // 実績を作る前の版で遊んだ戦績（Achievements が空）。
            var profile = new PlayerProfile();
            for (int i = 0; i < 12; i++)
            {
                profile.Career.Record(Summary("DefaultCharacter", i % 2 == 0, 30, 0, 1));
            }
            Assert.That(profile.Achievements, Is.Empty);

            List<RewardNotice> notices = ProfileRewards.Refresh(profile, false, When);

            Assert.That(profile.HasAchievement("first_flight"), Is.True);
            Assert.That(profile.HasAchievement("warmed_up"), Is.True, "10 試合");
            Assert.That(profile.HasAchievement("regular"), Is.False, "25 試合はまだ");
            Assert.That(notices.Count, Is.GreaterThanOrEqualTo(2));
            AchievementDef regular = Achievements.Find("regular");
            Assert.That(Achievements.Progress(regular, profile, false), Is.EqualTo(12));
            Assert.That(Achievements.Ratio(regular, profile, false), Is.EqualTo(12f / 25f).Within(1e-5f));
            Assert.That(Achievements.ProgressText(regular, 12), Is.EqualTo("12 / 25"));
        }

        [Test]
        public void Cards_OnlyUseOwnedTitlesAndPatterns()
        {
            var profile = new PlayerProfile();
            Assert.That(profile.ChooseTitle("title.veteran"), Is.False, "持っていない称号");
            Assert.That(profile.ChoosePattern("pattern.stripes"), Is.False, "持っていない模様");
            Assert.That(profile.ChoosePattern(CardCatalog.PlainPattern), Is.True, "無地はいつでも");
            Assert.That(profile.Pattern, Is.Empty);
            Assert.That(PlayerCard.Of(profile).IsEmpty, Is.True);

            profile.Grant("title.veteran");
            profile.Grant("pattern.stripes");
            Assert.That(profile.ChooseTitle("title.veteran"), Is.True);
            Assert.That(profile.ChoosePattern("pattern.stripes"), Is.True);
            PlayerCard card = PlayerCard.Of(profile);
            Assert.That(card.Title, Is.EqualTo(CardCatalog.TitleIndex("title.veteran")));
            Assert.That(card.Pattern, Is.EqualTo(CardCatalog.PatternIndex("pattern.stripes")));
            Assert.That(card.TitleDef.Key, Is.EqualTo("title.veteran"));
            Assert.That(card.PatternDef.Shape, Is.EqualTo(CardPatternShape.Stripes));
            Assert.That(profile.ChooseTitle(string.Empty), Is.True, "称号なしに戻せる");
            Assert.That(PlayerCard.Of(profile).Title, Is.EqualTo(0));

            // ファイルを手で書き換えて、持っていない物を選んでいても、保存と読み込みで外す。
            profile.Title = "title.legend";
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "airerage-cards-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new ProfileStore(folder);
                Assert.That(store.Save(profile), Is.True);
                PlayerProfile read = store.Load();
                Assert.That(read.Title, Is.Empty);
                Assert.That(read.Pattern, Is.EqualTo("pattern.stripes"));
            }
            finally
            {
                if (System.IO.Directory.Exists(folder))
                {
                    System.IO.Directory.Delete(folder, true);
                }
            }

            // 知らない番号は「なし」。
            var unknown = new PlayerCard(60000, 250);
            Assert.That(unknown.IsEmpty, Is.True);
        }

        [Test]
        public void Achievements_AreMarkedSeen_OnlyOnce()
        {
            var profile = new PlayerProfile();
            Assert.That(profile.Unlock("first_flight", When), Is.True);
            Assert.That(profile.Unlock("first_flight", When), Is.False, "同じ実績は 1 回だけ");
            Assert.Throws<ArgumentException>(() => profile.Unlock(string.Empty, When));
            Assert.That(profile.UnseenAchievements, Is.EqualTo(1));
            Assert.That(profile.MarkSeen("first_flight"), Is.True);
            Assert.That(profile.MarkSeen("first_flight"), Is.False);
            Assert.That(profile.MarkSeen("nothing"), Is.False);
            Assert.That(profile.UnseenAchievements, Is.EqualTo(0));
        }

        [Test]
        public void Patterns_JoinSeamlessly_AtTheTileEdges()
        {
            foreach (CardPatternShape shape in Enum.GetValues(typeof(CardPatternShape)))
            {
                if (shape == CardPatternShape.Plain)
                {
                    continue;
                }
                float total = 0f;
                for (int i = 0; i < 40; i++)
                {
                    float u = i * 0.173f % CardPatterns.UnitsPerTile;
                    float v = i * 0.311f % CardPatterns.UnitsPerTile;
                    float here = CardPatterns.Coverage(shape, u, v, 0.05f);
                    Assert.That(here, Is.InRange(0f, 1f), $"{shape} ({u}, {v})");
                    Assert.That(CardPatterns.Coverage(shape, u + CardPatterns.UnitsPerTile, v, 0.05f), Is.EqualTo(here).Within(0.02f),
                        $"{shape} が横のつなぎ目でずれる ({u}, {v})");
                    Assert.That(CardPatterns.Coverage(shape, u, v + CardPatterns.UnitsPerTile, 0.05f), Is.EqualTo(here).Within(0.02f),
                        $"{shape} が縦のつなぎ目でずれる ({u}, {v})");
                    total += here;
                }
                Assert.That(total, Is.GreaterThan(0f), $"{shape} が何も描かない");
                Assert.That(total, Is.LessThan(40f), $"{shape} が全部を塗る");
                Texture2D tile = CardPatterns.Tile(shape);
                Assert.That(tile, Is.Not.Null, shape.ToString());
                Assert.That(tile.wrapMode, Is.EqualTo(TextureWrapMode.Repeat));
                Assert.That(tile.width, Is.EqualTo(CardPatterns.TileSize));
            }
            Assert.That(CardPatterns.Tile(CardPatternShape.Plain), Is.Null);
        }

        [Test]
        public void Toasts_AreQueued_AndTheOverflowIsMerged()
        {
            var go = new GameObject("RewardToastHudTest");
            try
            {
                var hud = go.AddComponent<RewardToastHud>();
                var notices = new List<RewardNotice>();
                for (int i = 0; i < 7; i++)
                {
                    notices.Add(new RewardNotice { Kind = RewardNoticeKind.Achievement, Key = $"a{i}", NameEn = $"A{i}", NameJa = $"A{i}" });
                }
                hud.Show(notices);
                Assert.That(hud.Pending, Is.EqualTo(RewardToastHud.MaxQueued), "入りきらない分は 1 つにまとめる");
                hud.Show(null);
                hud.Show(new List<RewardNotice>());
                Assert.That(hud.Pending, Is.EqualTo(RewardToastHud.MaxQueued));
                Assert.That(RewardToastHud.NameOf(new RewardNotice { NameEn = "EN", NameJa = "JA" }, true), Is.EqualTo("JA"));
                hud.Clear();
                Assert.That(hud.Pending, Is.EqualTo(0));
                Assert.That(hud.Current, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
