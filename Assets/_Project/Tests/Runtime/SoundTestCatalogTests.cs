using System;
using System.Collections.Generic;
using Airerage.Runtime.Audio;
using NUnit.Framework;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// サウンドテストの一覧と流し方（L-5。docs/23 6.29）。効果音を足したら一覧にも足す（足し忘れるとここで失敗する）。
    /// </summary>
    public class SoundTestCatalogTests
    {
        [Test]
        public void EverySound_IsListedOnce_ExceptTheRetiredOnes()
        {
            var seen = new HashSet<SoundId>();
            foreach (SoundEntry entry in SoundTestCatalog.Sounds)
            {
                Assert.That(seen.Add(entry.Id), Is.True, $"{entry.Id} が 2 回ある");
                Assert.That(SoundTestCatalog.Retired, Has.No.Member(entry.Id), $"使わなくなった {entry.Id} が一覧にある");
            }
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                if (Array.IndexOf(SoundTestCatalog.Retired, id) >= 0)
                {
                    continue;
                }
                Assert.That(seen.Contains(id), Is.True, $"{id} がサウンドテストの一覧にない（SoundTestCatalog.Sounds に足す）");
            }
        }

        [Test]
        public void Names_AreFilled_AndGroupsComeInOrder()
        {
            SoundGroup previous = SoundGroup.Battle;
            foreach (SoundEntry entry in SoundTestCatalog.Sounds)
            {
                Assert.That(entry.NameJa, Is.Not.Null.And.Not.Empty, $"{entry.Id} の日本語の名前");
                string english = SoundTestCatalog.NameEn(entry.Id);
                Assert.That(english, Is.Not.Empty);
                Assert.That(english, Is.EqualTo(english.ToUpperInvariant()), $"{entry.Id} の英語の名前が大文字でない");
                Assert.That((int)entry.Group, Is.GreaterThanOrEqualTo((int)previous), $"{entry.Id} の分類が並びの順でない");
                previous = entry.Group;
                Assert.That(SoundTestCatalog.GroupName(entry.Group, true), Is.Not.Empty);
                Assert.That(SoundTestCatalog.GroupName(entry.Group, false), Is.Not.Empty);
            }
            Dictionary<SoundGroup, int> counts = SoundTestCatalog.CountByGroup();
            foreach (SoundGroup group in Enum.GetValues(typeof(SoundGroup)))
            {
                Assert.That(counts.ContainsKey(group), Is.True, $"{group} の効果音がない");
            }
        }

        [Test]
        public void EnglishNames_SplitWords_AndMenuSoundsSayMenu()
        {
            Assert.That(SoundTestCatalog.NameEn(SoundId.WireFire), Is.EqualTo("WIRE FIRE"));
            Assert.That(SoundTestCatalog.NameEn(SoundId.UiConfirm), Is.EqualTo("MENU CONFIRM"));
            Assert.That(SoundTestCatalog.NameEn(SoundId.Hit), Is.EqualTo("HIT"));
        }

        [Test]
        public void NextTrack_RepeatsOne_PlaysAllInOrder_AndShufflesToAnotherTrack()
        {
            Assert.That(SoundTestCatalog.NextTrack(2, 5, SoundTestMode.RepeatOne, null), Is.EqualTo(2));
            Assert.That(SoundTestCatalog.NextTrack(2, 5, SoundTestMode.PlayAll, null), Is.EqualTo(3));
            Assert.That(SoundTestCatalog.NextTrack(4, 5, SoundTestMode.PlayAll, null), Is.EqualTo(0), "最後の次は最初");
            Assert.That(SoundTestCatalog.NextTrack(0, 0, SoundTestMode.PlayAll, null), Is.EqualTo(-1), "曲がない");
            Assert.That(SoundTestCatalog.NextTrack(-1, 3, SoundTestMode.RepeatOne, null), Is.EqualTo(0), "鳴らしていなければ最初");
            Assert.That(SoundTestCatalog.NextTrack(0, 1, SoundTestMode.Shuffle, new Random(1)), Is.EqualTo(0), "1 曲しかない");
            var random = new Random(7);
            var reached = new HashSet<int>();
            for (int i = 0; i < 200; i++)
            {
                int next = SoundTestCatalog.NextTrack(1, 4, SoundTestMode.Shuffle, random);
                Assert.That(next, Is.Not.EqualTo(1), "シャッフルで同じ曲が続く");
                Assert.That(next, Is.InRange(0, 3));
                reached.Add(next);
            }
            Assert.That(reached.Count, Is.EqualTo(3), "シャッフルでほかの曲に行かない");
        }

        [Test]
        public void Clock_AndSeconds()
        {
            Assert.That(SoundTestCatalog.Clock(0), Is.EqualTo("0:00"));
            Assert.That(SoundTestCatalog.Clock(59.9), Is.EqualTo("0:59"));
            Assert.That(SoundTestCatalog.Clock(151.2), Is.EqualTo("2:31"));
            Assert.That(SoundTestCatalog.Clock(-3), Is.EqualTo("0:00"));
            Assert.That(SoundTestCatalog.Seconds(96000, 48000), Is.EqualTo(2.0));
            Assert.That(SoundTestCatalog.Seconds(100, 0), Is.EqualTo(0.0));
        }

        [Test]
        public void Wrapped_CountsOnlyAJumpBackOfMoreThanHalfTheLoop()
        {
            Assert.That(SoundTestCatalog.Wrapped(-1, 100, 1000), Is.False, "前回の位置がない");
            Assert.That(SoundTestCatalog.Wrapped(990, 520, 1000), Is.False, "半分より小さい戻り");
            Assert.That(SoundTestCatalog.Wrapped(990, 410, 1000), Is.True);
            Assert.That(SoundTestCatalog.Wrapped(500, 510, 1000), Is.False, "進んだだけ");
            Assert.That(SoundTestCatalog.Wrapped(990, 10, 0), Is.False, "ループの長さがない");
        }
    }
}
