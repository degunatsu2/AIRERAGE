using System;
using System.IO;
using Airerage.Core.Combat;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 自分の戦績（U-4。docs/23 T10-15）: 1 試合のまとめ（順位・チーム・成績・称号）、合計と自己最高、キャラクターごとのよく使う技、最近の 20 試合、
    /// 保存と読み込み（前の版のファイルからも読める）、おかしな値を正す。
    /// </summary>
    public sealed class CareerRecordTests
    {
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "airerage-career-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        private static readonly DateTime When = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

        // 4 人の試合: 撃破と落ちた数。
        private static CharacterState[] States(int count, params (int knockouts, int falls, byte team)[] values)
        {
            var states = new CharacterState[count];
            for (int i = 0; i < count && i < values.Length; i++)
            {
                states[i].Combat.Knockouts = values[i].knockouts;
                states[i].Combat.Falls = values[i].falls;
                states[i].Combat.Team = values[i].team;
            }
            return states;
        }

        private static MatchSummary Summary(string character, bool won, int knockouts = 1, int damage = 10, CareerMode mode = CareerMode.VsCpu)
        {
            var summary = new MatchSummary
            {
                Date = When.ToString("o"),
                Mode = (int)mode,
                Stage = "Stage_Athletic",
                Character = character,
                Place = won ? 1 : 2,
                Players = 4,
                Won = won,
                Knockouts = knockouts,
                Falls = 2,
                Damage = damage,
                MaxCombo = 3,
                CoinsBanked = 40,
                Ticks = 3600,
            };
            summary.Uses[(int)AttackSlot.AirSide] = 5;
            summary.Uses[(int)AttackSlot.Special1] = 2;
            return summary;
        }

        [Test]
        public void AMatch_IsSummarized_FromTheResultsScreen()
        {
            CharacterState[] states = States(4, (3, 1, 0), (0, 2, 0), (1, 0, 0), (0, 1, 0));
            var stats = new PlayerStats[4];
            stats[2].Hits = 7;
            stats[2].Damage = 55;
            stats[2].MaxCombo = 4;
            stats[2].CoinsBanked = 30;
            stats[2].TopSpeedCm = 2500;
            stats[2].Guards = 2;
            stats[2].JustGuards = 1;
            stats[2].AddUse(AttackSlot.Ground);
            stats[2].AddUse(AttackSlot.Ground);
            stats[2].AddUse(AttackSlot.Super);
            int[] ranking = { 0, 2, 3, 1 };
            var awards = new[] { new[] { MatchAward.KoKing }, new MatchAward[0], new[] { MatchAward.Mvp, MatchAward.Speedster }, new MatchAward[0] };

            MatchSummary summary = MatchSummary.From(states, stats, ranking, awards, 2, CareerMode.Local, false, "Stage_Athletic", "StormRunner", 1800, When);

            Assert.That(summary, Is.Not.Null);
            Assert.That(summary.Place, Is.EqualTo(2), "順位は結果の画面の並び");
            Assert.That(summary.Won, Is.False);
            Assert.That(summary.Players, Is.EqualTo(4));
            Assert.That(summary.Teams, Is.EqualTo(0));
            Assert.That(summary.Knockouts, Is.EqualTo(1));
            Assert.That(summary.Falls, Is.EqualTo(0));
            Assert.That(summary.Hits, Is.EqualTo(7));
            Assert.That(summary.Damage, Is.EqualTo(55));
            Assert.That(summary.Guards, Is.EqualTo(3), "ガードとジャストガードを合わせる");
            Assert.That(summary.Uses[(int)AttackSlot.Ground], Is.EqualTo(2));
            Assert.That(summary.Uses[(int)AttackSlot.Super], Is.EqualTo(1));
            Assert.That(summary.Awards, Is.EqualTo(new[] { (int)MatchAward.Mvp, (int)MatchAward.Speedster }));
            Assert.That(summary.Mode, Is.EqualTo((int)CareerMode.Local));
            Assert.That(summary.Ticks, Is.EqualTo(1800));
            Assert.That(summary.LocalDate.HasValue, Is.True, "日時を読み直せない");
        }

        [Test]
        public void TeamMatches_UseTheTeamsPlace()
        {
            // 赤（1）と青（2）が 2 人ずつ。順位は青・青・赤・赤。
            CharacterState[] states = States(4, (0, 0, 1), (0, 0, 2), (0, 0, 1), (0, 0, 2));
            int[] ranking = { 1, 3, 0, 2 };
            MatchSummary blue = MatchSummary.From(states, null, ranking, null, 3, CareerMode.Network, false, "S", "C", 60, When);
            MatchSummary red = MatchSummary.From(states, null, ranking, null, 2, CareerMode.Network, false, "S", "C", 60, When);
            Assert.That(blue.Place, Is.EqualTo(1));
            Assert.That(blue.Won, Is.True, "勝ったチームの 2 番目の人も勝ち");
            Assert.That(red.Place, Is.EqualTo(2));
            Assert.That(red.Won, Is.False);
            Assert.That(red.Teams, Is.EqualTo(2));
            Assert.That(red.Awards, Is.Empty);
        }

        [Test]
        public void WithoutMe_NothingIsSummarized()
        {
            CharacterState[] states = States(2, (0, 0, 0), (0, 0, 0));
            Assert.That(MatchSummary.From(states, null, new[] { 0, 1 }, null, -1, CareerMode.VsCpu, false, "S", "C", 60, When), Is.Null);
            Assert.That(MatchSummary.From(states, null, new[] { 0, 1 }, null, 2, CareerMode.VsCpu, false, "S", "C", 60, When), Is.Null);
            Assert.That(MatchSummary.From(states, null, new[] { 0 }, null, 1, CareerMode.VsCpu, false, "S", "C", 60, When), Is.Null,
                "順位にいない人を数えた");
        }

        [Test]
        public void Totals_AddUp_PerModeAndCharacter_WithBests()
        {
            var career = new CareerRecord();
            Assert.That(career.Record(Summary("StormRunner", true, knockouts: 4, damage: 80)), Is.True);
            Assert.That(career.Record(Summary("StormRunner", false, knockouts: 1, damage: 20, mode: CareerMode.Network)), Is.True);
            Assert.That(career.Record(Summary("Thief", true, knockouts: 2, damage: 30)), Is.True);

            Assert.That(career.All.Matches, Is.EqualTo(3));
            Assert.That(career.All.Wins, Is.EqualTo(2));
            Assert.That(career.All.Knockouts, Is.EqualTo(7));
            Assert.That(career.All.Damage, Is.EqualTo(130));
            Assert.That(career.All.MostKnockouts, Is.EqualTo(4));
            Assert.That(career.All.MostDamage, Is.EqualTo(80));
            Assert.That(career.All.PlayTicks, Is.EqualTo(3 * 3600));
            Assert.That(career.VsCpu.Matches, Is.EqualTo(2));
            Assert.That(career.Network.Matches, Is.EqualTo(1));
            Assert.That(career.Local.Matches, Is.EqualTo(0));
            CharacterCareer storm = career.CharacterOf("StormRunner");
            Assert.That(storm.Totals.Matches, Is.EqualTo(2));
            Assert.That(storm.Totals.Wins, Is.EqualTo(1));
            Assert.That(storm.Totals.WinRate, Is.EqualTo(0.5f));
            Assert.That(storm.Uses[(int)AttackSlot.AirSide], Is.EqualTo(10));
            Assert.That(storm.TopMoves(3), Is.EqualTo(new[] { (int)AttackSlot.AirSide, (int)AttackSlot.Special1 }), "1 回も出していない技は入れない");
            Assert.That(career.CharacterOf("Nobody"), Is.Null);
        }

        [Test]
        public void TopMoves_BreakTiesBySlot()
        {
            var character = new CharacterCareer { Character = "C" };
            character.Uses[(int)AttackSlot.Super] = 4;
            character.Uses[(int)AttackSlot.Ground] = 4;
            character.Uses[(int)AttackSlot.AirUp] = 9;
            character.Uses[(int)AttackSlot.AirDown] = 1;
            Assert.That(character.TopMoves(3), Is.EqualTo(new[] { (int)AttackSlot.AirUp, (int)AttackSlot.Ground, (int)AttackSlot.Super }));
            Assert.That(character.TotalUses, Is.EqualTo(18));
        }

        [Test]
        public void AwardsAndRecent_AreKept_UpToTheLimit()
        {
            var career = new CareerRecord();
            for (int i = 0; i < CareerRecord.RecentLimit + 5; i++)
            {
                MatchSummary match = Summary("StormRunner", i % 2 == 0);
                match.Damage = i;
                match.Awards = i == 0 ? new[] { (int)MatchAward.Mvp, (int)MatchAward.KoKing } : new[] { (int)MatchAward.Mvp };
                career.Record(match);
            }
            Assert.That(career.Recent.Count, Is.EqualTo(CareerRecord.RecentLimit));
            Assert.That(career.Recent[0].Damage, Is.EqualTo(CareerRecord.RecentLimit + 4), "新しい順でない");
            Assert.That(career.AwardCount((int)MatchAward.Mvp), Is.EqualTo(CareerRecord.RecentLimit + 5));
            Assert.That(career.AwardCount((int)MatchAward.KoKing), Is.EqualTo(1));
            Assert.That(career.AwardCount(-1), Is.EqualTo(0));
            Assert.That(career.AwardCount(999), Is.EqualTo(0));
        }

        [Test]
        public void StrangeMatches_AreNotCounted()
        {
            var career = new CareerRecord();
            Assert.That(career.Record(null), Is.False);
            MatchSummary noCharacter = Summary(string.Empty, true);
            Assert.That(career.Record(noCharacter), Is.False);
            MatchSummary noPlace = Summary("C", true);
            noPlace.Place = 0;
            Assert.That(career.Record(noPlace), Is.False);
            MatchSummary badMode = Summary("C", true);
            badMode.Mode = 7;
            Assert.That(career.Record(badMode), Is.False);
            Assert.That(career.All.Matches, Is.EqualTo(0));
        }

        [Test]
        public void TheCareer_IsSaved_AndLoaded()
        {
            var store = new ProfileStore(_folder);
            store.Update(profile => profile.Career.Record(Summary("StormRunner", true)));
            store.Update(profile => profile.Career.Record(Summary("Thief", false, mode: CareerMode.Local)));

            CareerRecord loaded = store.Load().Career;
            Assert.That(loaded.All.Matches, Is.EqualTo(2));
            Assert.That(loaded.All.Wins, Is.EqualTo(1));
            Assert.That(loaded.Local.Matches, Is.EqualTo(1));
            Assert.That(loaded.Characters.Count, Is.EqualTo(2));
            Assert.That(loaded.CharacterOf("StormRunner").Uses[(int)AttackSlot.AirSide], Is.EqualTo(5));
            Assert.That(loaded.Recent.Count, Is.EqualTo(2));
            Assert.That(loaded.Recent[0].Character, Is.EqualTo("Thief"));
        }

        [Test]
        public void AnOldProfileWithoutTheCareer_Loads_WithAnEmptyCareer()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Path.Combine(_folder, ProfileStore.FileName), "{\"Version\":1,\"Points\":5,\"Owned\":[\"a\"]}");
            PlayerProfile profile = new ProfileStore(_folder).Load();
            Assert.That(profile.Points, Is.EqualTo(5));
            Assert.That(profile.Career, Is.Not.Null);
            Assert.That(profile.Career.All.Matches, Is.EqualTo(0));
            Assert.That(profile.Career.Awards.Length, Is.EqualTo(CareerRecord.AwardSlots));
        }

        [Test]
        public void StrangeValues_AreCorrected_WhenLoaded()
        {
            Directory.CreateDirectory(_folder);
            const string json = "{\"Version\":1,\"Career\":{\"All\":{\"Matches\":2,\"Wins\":9,\"Knockouts\":-4},"
                + "\"Characters\":[{\"Character\":\"A\",\"Uses\":[1,-2]},{\"Character\":\"A\"},{\"Character\":\"\"}],"
                + "\"Awards\":[0,3]}}";
            File.WriteAllText(Path.Combine(_folder, ProfileStore.FileName), json);
            CareerRecord career = new ProfileStore(_folder).Load().Career;
            Assert.That(career.All.Wins, Is.EqualTo(2), "勝ちが試合より多い");
            Assert.That(career.All.Knockouts, Is.EqualTo(0));
            Assert.That(career.Characters.Count, Is.EqualTo(1), "同じキャラクターが 2 つ・名前のないキャラクター");
            Assert.That(career.Characters[0].Uses.Length, Is.EqualTo(CharacterCareer.MoveSlots));
            Assert.That(career.Characters[0].Uses[1], Is.EqualTo(0));
            Assert.That(career.Awards.Length, Is.EqualTo(CareerRecord.AwardSlots));
            Assert.That(career.AwardCount(1), Is.EqualTo(3));
        }

        [Test]
        public void Texts_ForTheScreen()
        {
            Assert.That(ProfileScreen.Ordinal(1), Is.EqualTo("1st"));
            Assert.That(ProfileScreen.Ordinal(2), Is.EqualTo("2nd"));
            Assert.That(ProfileScreen.Ordinal(3), Is.EqualTo("3rd"));
            Assert.That(ProfileScreen.Ordinal(4), Is.EqualTo("4th"));
            Assert.That(ProfileScreen.Ordinal(11), Is.EqualTo("11th"));
            Assert.That(ProfileScreen.Percent(0.5f), Is.EqualTo("50%"));
            Assert.That(ProfileScreen.Percent(2f / 3f), Is.EqualTo("66%"));
            Assert.That(ProfileScreen.Percent(1f), Is.EqualTo("100%"));
            Assert.That(ProfileScreen.PlayTime(60 * 75), Is.EqualTo("1:15"));
            Assert.That(ProfileScreen.PlayTime(60L * 3725), Is.EqualTo("1:02:05"));
            MatchSummary team = Summary("C", true);
            team.Teams = 2;
            Assert.That(ProfileScreen.PlaceShort(team), Is.EqualTo("1st/2T WIN"));
            Assert.That(ProfileScreen.PlaceShort(Summary("C", false)), Is.EqualTo("2nd/4"));
        }

        [Test]
        public void PlayedTicks_CountFromTheStartToTheEnd()
        {
            var rules = new MatchRules { CountdownTicks = 300, DurationTicks = 1800 };
            MatchState state = MatchState.None;
            Assert.That(CareerRecorder.PlayedTicks(rules, state), Is.EqualTo(1800), "時間切れ");
            state.EndTick = 300 + 1800 + 240;
            Assert.That(CareerRecorder.PlayedTicks(rules, state), Is.EqualTo(2040), "アディショナルタイムの後");
        }
    }
}
