using System;
using System.Collections.Generic;
using System.IO;
using Airerage.Runtime.Profile;
using NUnit.Framework;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 日替わりのミッションとショップ（L-4。docs/23 T10-28a）:
    /// - いつも易・中・難の 3 つ。同じ日は同じ物、朝 4 時で日が変わり、達成した枠だけが入れ替わる（やり残しは残る）。
    /// - 引き直しは 1 日 1 回、達成していない枠だけ。
    /// - 進み具合は足し合わせる物と 1 試合のいちばん良い値の物があり、達成したらポイントを 1 回だけ渡す。
    /// - ショップは模様・称号・メニューの曲をポイントと交換する（足りない・持っている物は何も変えない）。交換していない曲は選べない。
    /// </summary>
    public sealed class MissionShopTests
    {
        private const string Created = "2026-01-01T00:00:00.0000000Z";
        private static readonly DateTime Day1 = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Local);
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "airerage-missions-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        private static PlayerProfile NewProfile()
        {
            return new PlayerProfile { Created = Created };
        }

        private static MatchSummary Match(int maxCombo = 0, string character = "Standard", bool won = false, int place = 2, int players = 4)
        {
            return new MatchSummary
            {
                Mode = (int)CareerMode.VsCpu,
                Stage = "Stage_Athletic",
                Character = character,
                Place = place,
                Players = players,
                Won = won,
                MaxCombo = maxCombo,
                Ticks = 3600,
            };
        }

        // 枠を決まったミッションにする（今日の物として。Refresh で入れ替わらない）。
        private static void SetMissions(PlayerProfile profile, DateTime now, params string[] keys)
        {
            profile.Missions = new List<MissionSlot>();
            foreach (string key in keys)
            {
                profile.Missions.Add(new MissionSlot { Key = key, Day = DailyMissions.DayOf(now) });
            }
            profile.MissionDay = DailyMissions.DayOf(now);
        }

        [Test]
        public void Catalog_HasValidMissions_AndEveryTierCanBeRerolled()
        {
            var keys = new HashSet<string>();
            var perTier = new int[DailyMissions.SlotCount];
            foreach (MissionDef def in DailyMissions.All)
            {
                Assert.That(keys.Add(def.Key), Is.True, $"ミッションの鍵が重なっている: {def.Key}");
                Assert.That(def.Goal, Is.GreaterThan(0), def.Key);
                Assert.That((int)def.Tier, Is.InRange(0, DailyMissions.SlotCount - 1), def.Key);
                perTier[(int)def.Tier]++;
                var slot = new MissionSlot { Key = def.Key, Character = def.NeedsCharacter ? "Thief" : string.Empty };
                Assert.That(DailyMissions.TextOf(def, slot, false), Is.Not.Empty.And.Not.Contain("{"), def.Key);
                Assert.That(DailyMissions.TextOf(def, slot, true), Is.Not.Empty.And.Not.Contain("{"), def.Key);
                if (def.NeedsCharacter)
                {
                    Assert.That(DailyMissions.TextOf(def, slot, false, key => key.ToUpperInvariant()), Does.Contain("THIEF"), def.Key);
                }
            }
            for (int tier = 0; tier < perTier.Length; tier++)
            {
                Assert.That(perTier[tier], Is.GreaterThanOrEqualTo(2), $"難しさ {tier} が 1 種類しかないと引き直しで変わらない");
            }
            Assert.That(DailyMissions.PointsByTier.Length, Is.EqualTo(DailyMissions.SlotCount));
        }

        [Test]
        public void Refresh_GivesOneMissionPerTier_AndKeepsThemForTheDay()
        {
            PlayerProfile profile = NewProfile();
            Assert.That(DailyMissions.Refresh(profile, Day1), Is.True);
            Assert.That(profile.Missions.Count, Is.EqualTo(DailyMissions.SlotCount));
            for (int slot = 0; slot < DailyMissions.SlotCount; slot++)
            {
                MissionDef def = DailyMissions.Find(profile.Missions[slot].Key);
                Assert.That(def, Is.Not.Null);
                Assert.That((int)def.Tier, Is.EqualTo(slot), "枠の順に易・中・難");
                if (def.NeedsCharacter)
                {
                    Assert.That(profile.Missions[slot].Character, Is.Not.Empty);
                }
            }
            var keys = profile.Missions.ConvertAll(m => m.Key);

            // 同じ日（夜・朝 4 時の前）は変わらない。
            Assert.That(DailyMissions.Refresh(profile, Day1.AddHours(13)), Is.False);
            Assert.That(DailyMissions.Refresh(profile, Day1.Date.AddDays(1).AddHours(3).AddMinutes(59)), Is.False);
            Assert.That(profile.Missions.ConvertAll(m => m.Key), Is.EqualTo(keys));

            // 同じプロフィールを作り直しても同じミッション（種は日・枠・作った日時だけ）。
            PlayerProfile again = NewProfile();
            DailyMissions.Refresh(again, Day1.AddHours(1));
            Assert.That(again.Missions.ConvertAll(m => m.Key), Is.EqualTo(keys));
        }

        [Test]
        public void NewDay_ReplacesOnlyCompletedMissions()
        {
            PlayerProfile profile = NewProfile();
            DailyMissions.Refresh(profile, Day1);
            profile.Missions[0].Done = true;
            profile.Missions[0].Progress = 99;
            profile.Missions[1].Progress = 1;
            string done = profile.Missions[0].Key;
            string kept1 = profile.Missions[1].Key;
            string kept2 = profile.Missions[2].Key;

            DateTime day2 = Day1.Date.AddDays(1).AddHours(DailyMissions.DayStartHour);
            Assert.That(DailyMissions.Refresh(profile, day2), Is.True);
            Assert.That(profile.MissionDay, Is.EqualTo(DailyMissions.DayOf(day2)));
            Assert.That(profile.Missions[0].Key, Is.Not.EqualTo(done), "達成した枠は新しいミッションに");
            Assert.That(profile.Missions[0].Done, Is.False);
            Assert.That(profile.Missions[0].Progress, Is.EqualTo(0));
            Assert.That(profile.Missions[1].Key, Is.EqualTo(kept1), "やり残しは次の日も残る");
            Assert.That(profile.Missions[1].Progress, Is.EqualTo(1));
            Assert.That(profile.Missions[2].Key, Is.EqualTo(kept2));
        }

        [Test]
        public void BrokenSlots_AreRebuilt()
        {
            PlayerProfile profile = NewProfile();
            profile.Missions = new List<MissionSlot>
            {
                new MissionSlot { Key = "no.such.mission" },
                new MissionSlot { Key = "easy.play2" }, // 枠 1 は中の難しさの物でなければならない
                null,
                new MissionSlot { Key = "hard.win2" },
            };
            profile.MissionDay = DailyMissions.DayOf(Day1);
            Assert.That(DailyMissions.Refresh(profile, Day1), Is.True);
            Assert.That(profile.Missions.Count, Is.EqualTo(DailyMissions.SlotCount));
            for (int slot = 0; slot < DailyMissions.SlotCount; slot++)
            {
                Assert.That((int)DailyMissions.Find(profile.Missions[slot].Key).Tier, Is.EqualTo(slot));
            }
        }

        [Test]
        public void Reroll_OncePerDay_AndNeverACompletedMission()
        {
            PlayerProfile profile = NewProfile();
            DailyMissions.Refresh(profile, Day1);
            string before = profile.Missions[1].Key;
            Assert.That(DailyMissions.TryReroll(profile, 1, Day1), Is.True);
            Assert.That(profile.Missions[1].Key, Is.Not.EqualTo(before));
            Assert.That((int)DailyMissions.Find(profile.Missions[1].Key).Tier, Is.EqualTo(1));
            Assert.That(DailyMissions.TryReroll(profile, 2, Day1.AddHours(5)), Is.False, "1 日 1 回");
            Assert.That(DailyMissions.CanReroll(profile, 2, Day1), Is.False);

            DateTime day2 = Day1.AddDays(1);
            profile.Missions[2].Done = true;
            Assert.That(DailyMissions.CanReroll(profile, 2, day2), Is.False, "達成した物は引き直さない");
            Assert.That(DailyMissions.CanReroll(profile, 0, day2), Is.True, "次の日はまた引き直せる");
            Assert.That(DailyMissions.CanReroll(profile, -1, day2), Is.False);
            Assert.That(DailyMissions.CanReroll(profile, DailyMissions.SlotCount, day2), Is.False);
        }

        [Test]
        public void Progress_AddsUpOrKeepsTheBest_AndPaysOnce()
        {
            PlayerProfile profile = NewProfile();
            SetMissions(profile, Day1, "easy.play2", "mid.combo5", "hard.timeattack");

            List<RewardNotice> first = DailyMissions.RecordMatch(profile, Match(maxCombo: 3), Day1);
            Assert.That(first, Is.Empty);
            Assert.That(profile.Missions[0].Progress, Is.EqualTo(1));
            Assert.That(profile.Missions[1].Progress, Is.EqualTo(3));

            List<RewardNotice> second = DailyMissions.RecordMatch(profile, Match(maxCombo: 2), Day1);
            Assert.That(profile.Missions[1].Progress, Is.EqualTo(3), "1 試合のいちばん良い値は足し合わせない");
            Assert.That(second.Count, Is.EqualTo(1));
            Assert.That(second[0].Kind, Is.EqualTo(RewardNoticeKind.Mission));
            Assert.That(second[0].Key, Is.EqualTo("easy.play2"));
            Assert.That(second[0].Points, Is.EqualTo(DailyMissions.PointsOf(MissionTier.Easy)));
            Assert.That(second[0].NameEn, Is.EqualTo("Play 2 matches"));
            Assert.That(second[0].NameJa, Is.EqualTo("試合を2回プレイする"));
            Assert.That(profile.Points, Is.EqualTo(100));
            Assert.That(profile.Missions[0].Done, Is.True);

            List<RewardNotice> third = DailyMissions.RecordMatch(profile, Match(maxCombo: 6), Day1);
            Assert.That(third.Count, Is.EqualTo(1), "達成した物は 2 回渡さない");
            Assert.That(third[0].Key, Is.EqualTo("mid.combo5"));
            Assert.That(profile.Missions[0].Progress, Is.EqualTo(2), "進み具合は目標で止める");
            Assert.That(profile.Points, Is.EqualTo(300));

            Assert.That(DailyMissions.RecordMatch(profile, Match(maxCombo: 9), Day1), Is.Empty);
            List<RewardNotice> clear = DailyMissions.RecordTimeAttackClear(profile, Day1);
            Assert.That(clear.Count, Is.EqualTo(1));
            Assert.That(clear[0].Points, Is.EqualTo(DailyMissions.PointsOf(MissionTier.Hard)));
            Assert.That(DailyMissions.RecordTimeAttackClear(profile, Day1), Is.Empty);
            Assert.That(profile.Points, Is.EqualTo(600), "全部こなすと 1 日 600 P");
        }

        [Test]
        public void OneBigMatch_DoesNotOverflowTheGoal()
        {
            PlayerProfile profile = NewProfile();
            SetMissions(profile, Day1, "easy.damage250", "mid.top2", "hard.ko3match");
            MatchSummary big = Match(place: 1, won: true);
            big.Damage = 100000;
            big.Knockouts = 2;
            List<RewardNotice> notices = DailyMissions.RecordMatch(profile, big, Day1);
            Assert.That(notices.Count, Is.EqualTo(1));
            Assert.That(profile.Missions[0].Progress, Is.EqualTo(250));
            Assert.That(profile.Missions[1].Progress, Is.EqualTo(1));
            Assert.That(profile.Missions[2].Progress, Is.EqualTo(2));

            // 2 人の試合の 1 位は「3 人以上で 2 位以内」に数えない。
            DailyMissions.RecordMatch(profile, Match(place: 1, won: true, players: 2), Day1);
            Assert.That(profile.Missions[1].Progress, Is.EqualTo(1));
        }

        [Test]
        public void CharacterMission_CountsOnlyThatCharacter()
        {
            PlayerProfile profile = NewProfile();
            SetMissions(profile, Day1, "easy.play2", "mid.char2", "hard.win2");
            profile.Missions[1].Character = "Thief";
            DailyMissions.RecordMatch(profile, Match(character: "Juggernaut"), Day1);
            Assert.That(profile.Missions[1].Progress, Is.EqualTo(0));
            DailyMissions.RecordMatch(profile, Match(character: "Thief"), Day1);
            List<RewardNotice> notices = DailyMissions.RecordMatch(profile, Match(character: "Thief"), Day1,
                key => key == "Thief" ? "THIEF" : key);
            RewardNotice mission = notices.Find(n => n.Key == "mid.char2");
            Assert.That(mission, Is.Not.Null);
            Assert.That(mission.NameEn, Is.EqualTo("Play 2 matches as THIEF"));
            Assert.That(mission.Character, Is.EqualTo("Thief"));
        }

        [Test]
        public void SpeedMission_ShowsMetersPerSecond()
        {
            MissionDef speed = DailyMissions.Find("hard.speed30");
            var slot = new MissionSlot { Key = speed.Key, Progress = 1234 };
            Assert.That(DailyMissions.TextOf(speed, slot, false), Is.EqualTo("Reach 30 m/s by your own movement"));
            Assert.That(DailyMissions.ProgressText(speed, slot), Is.EqualTo("12 / 30 m/s"));
            Assert.That(DailyMissions.ProgressText(DailyMissions.Find("easy.ko3"), new MissionSlot { Progress = 2 }), Is.EqualTo("2 / 3"));
        }

        [Test]
        public void TheDayChangesAtFourInTheMorning()
        {
            DateTime night = new DateTime(2026, 12, 18, 3, 59, 0, DateTimeKind.Local);
            Assert.That(DailyMissions.DayOf(night), Is.EqualTo("2026-12-17"));
            Assert.That(DailyMissions.DayOf(night.AddMinutes(1)), Is.EqualTo("2026-12-18"));
            Assert.That(DailyMissions.UntilNextDay(night), Is.EqualTo(TimeSpan.FromMinutes(1)));
            Assert.That(DailyMissions.UntilNextDay(night.AddMinutes(1)), Is.EqualTo(TimeSpan.FromHours(24)));
        }

        [Test]
        public void Shop_SellsPatternsTitlesAndMusic_ForPoints()
        {
            List<PatternDef> patterns = ShopCatalog.Patterns();
            List<TitleDef> titles = ShopCatalog.Titles();
            Assert.That(patterns.Count, Is.GreaterThanOrEqualTo(10));
            Assert.That(titles.Count, Is.GreaterThanOrEqualTo(8));
            foreach (PatternDef pattern in patterns)
            {
                Assert.That(ShopCatalog.TryPrice(pattern.Key, out ShopKind kind, out int price), Is.True, pattern.Key);
                Assert.That(kind, Is.EqualTo(ShopKind.Pattern));
                Assert.That(price, Is.EqualTo(ShopCatalog.PatternPrice));
                Assert.That(ProfileRewards.SourceText(pattern.Key, false), Does.Contain("800"));
                Assert.That(ProfileRewards.SourceText(pattern.Key, true), Does.Contain("800"));
            }
            foreach (TitleDef title in titles)
            {
                Assert.That(ShopCatalog.TryPrice(title.Key, out ShopKind kind, out int price), Is.True, title.Key);
                Assert.That(kind, Is.EqualTo(ShopKind.Title));
                Assert.That(price, Is.EqualTo(ShopCatalog.TitlePrice));
            }
            Assert.That(ShopCatalog.TryPrice(ShopCatalog.MusicKey("Stage_Manor"), out ShopKind music, out int musicPrice), Is.True);
            Assert.That(music, Is.EqualTo(ShopKind.MenuMusic));
            Assert.That(musicPrice, Is.EqualTo(ShopCatalog.MusicPrice));
            Assert.That(ShopCatalog.TryPrice(ShopCatalog.MusicKey(""), out _, out _), Is.False);
            Assert.That(ShopCatalog.TryPrice("title.veteran", out _, out _), Is.False, "実績の称号は売らない");
            Assert.That(ShopCatalog.TryPrice("pattern.shop.nothing", out _, out _), Is.False);
            Assert.That(ShopCatalog.TryPrice(null, out _, out _), Is.False);
        }

        [Test]
        public void Buying_SpendsPointsOnce_AndNeverGoesNegative()
        {
            PlayerProfile profile = NewProfile();
            string key = ShopCatalog.Patterns()[0].Key;
            Assert.That(ShopCatalog.TryBuy(profile, key), Is.False, "ポイントが足りない");
            Assert.That(profile.Owns(key), Is.False);

            profile.AddPoints(ShopCatalog.PatternPrice + 50);
            Assert.That(ShopCatalog.TryBuy(profile, key), Is.True);
            Assert.That(profile.Owns(key), Is.True);
            Assert.That(profile.Points, Is.EqualTo(50));
            Assert.That(ShopCatalog.TryBuy(profile, key), Is.False, "持っている物は買わない");
            Assert.That(profile.Points, Is.EqualTo(50));
            Assert.That(ShopCatalog.TryBuy(profile, "title.veteran"), Is.False);
            Assert.That(ShopCatalog.TryBuy(null, key), Is.False);
            Assert.That(profile.ChoosePattern(key), Is.True, "買った模様は付けられる");
        }

        [Test]
        public void MenuMusic_NeedsToBeBought_AndSurvivesSaving()
        {
            PlayerProfile profile = NewProfile();
            Assert.That(profile.ChooseMenuMusic("Stage_Manor"), Is.False);
            Assert.That(profile.ChooseMenuMusic(string.Empty), Is.True, "いつものタイトルの曲はいつでも");
            profile.AddPoints(ShopCatalog.MusicPrice);
            Assert.That(ShopCatalog.TryBuy(profile, ShopCatalog.MusicKey("Stage_Manor")), Is.True);
            Assert.That(profile.ChooseMenuMusic("Stage_Manor"), Is.True);
            DailyMissions.Refresh(profile, Day1);
            profile.Missions[0].Progress = 1;

            var store = new ProfileStore(_folder);
            Assert.That(store.Save(profile), Is.True);
            PlayerProfile loaded = store.Load();
            Assert.That(loaded.MenuMusic, Is.EqualTo("Stage_Manor"));
            Assert.That(loaded.Missions.Count, Is.EqualTo(DailyMissions.SlotCount));
            Assert.That(loaded.Missions[0].Key, Is.EqualTo(profile.Missions[0].Key));
            Assert.That(loaded.Missions[0].Progress, Is.EqualTo(1));
            Assert.That(loaded.MissionDay, Is.EqualTo(DailyMissions.DayOf(Day1)));

            // 手で書き換えられた: 交換していない曲・負の進み具合・負の引き直しの回数は正す。
            loaded.Owned.Remove(ShopCatalog.MusicKey("Stage_Manor"));
            loaded.Missions[1].Progress = -5;
            loaded.Rerolls = -3;
            Assert.That(store.Save(loaded), Is.True);
            PlayerProfile fixedUp = store.Load();
            Assert.That(fixedUp.MenuMusic, Is.Empty);
            Assert.That(fixedUp.Missions[1].Progress, Is.EqualTo(0));
            Assert.That(fixedUp.Rerolls, Is.EqualTo(0));
        }
    }
}
