using System;
using System.IO;
using System.Text.RegularExpressions;
using Airerage.Runtime.Profile;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// プロフィールの保存（docs/23 T10-3）: 読み書き、壊れたファイルからの立ち直り（消さずに残して前の版から読む）、新しい版のファイルを
    /// 上書きしない、ポイントと持ち物の規則。
    /// </summary>
    public sealed class ProfileStoreTests
    {
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "airerage-profile-" + Guid.NewGuid().ToString("N"));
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
        public void WithoutAFile_LoadsANewProfile_AndWritesNothingUntilSaved()
        {
            var store = new ProfileStore(_folder);
            PlayerProfile profile = store.Load();
            Assert.That(profile.Points, Is.EqualTo(0));
            Assert.That(profile.Owned, Is.Empty);
            Assert.That(profile.Version, Is.EqualTo(PlayerProfile.CurrentVersion));
            Assert.That(profile.Created, Is.Not.Empty, "作った日時がない");
            Assert.That(Directory.Exists(_folder), Is.False, "読んだだけでファイルを作った");
        }

        [Test]
        public void SavedValues_ComeBack_AndTheOldFileIsKeptAsBackup()
        {
            var store = new ProfileStore(_folder);
            store.Update(p =>
            {
                p.AddPoints(120);
                p.Grant("color.storm.2");
            });
            store.Update(p => p.AddPoints(30));

            PlayerProfile loaded = store.Load();
            Assert.That(loaded.Points, Is.EqualTo(150));
            Assert.That(loaded.Owned, Is.EquivalentTo(new[] { "color.storm.2" }));
            Assert.That(File.Exists(store.BackupPath), Is.True, "前のファイルを残していない");
            Assert.That(File.ReadAllText(store.BackupPath), Does.Contain("120"), "前の版の中身が前の値でない");
            Assert.That(File.Exists(store.FilePath + ".tmp"), Is.False, "一時ファイルが残った");
        }

        [Test]
        public void ABrokenFile_IsKept_AndTheBackupIsRead()
        {
            var store = new ProfileStore(_folder);
            store.Update(p => p.AddPoints(40));
            store.Update(p => p.AddPoints(10));
            // 書いている途中で切れたファイル。
            File.WriteAllText(store.FilePath, "{\"Version\":1,\"Points\":50,\"Owned\":[\"a\"");

            LogAssert.Expect(LogType.Warning, new Regex("前の版 .* から読みました"));
            PlayerProfile loaded = store.Load();
            Assert.That(loaded.Points, Is.EqualTo(40), "前の版から読んでいない");
            Assert.That(Directory.GetFiles(_folder, "profile.bad-*.json"), Has.Length.EqualTo(1), "読めなかったファイルを残していない");
        }

        [Test]
        public void WhenNothingCanBeRead_StartsANewProfile_WithAnError()
        {
            var store = new ProfileStore(_folder);
            Directory.CreateDirectory(_folder);
            File.WriteAllText(store.FilePath, "not json");

            LogAssert.Expect(LogType.Error, new Regex("読めませんでした"));
            PlayerProfile loaded = store.Load();
            Assert.That(loaded.Points, Is.EqualTo(0));
            Assert.That(Directory.GetFiles(_folder, "profile.bad-*.json"), Has.Length.EqualTo(1), "読めなかったファイルを消した");
        }

        [Test]
        public void AFileFromANewerBuild_IsReadButNeverOverwritten()
        {
            var store = new ProfileStore(_folder);
            Directory.CreateDirectory(_folder);
            string newer = "{\"Version\":" + (PlayerProfile.CurrentVersion + 1) + ",\"Points\":7,\"Owned\":[\"x\"],\"FutureThing\":3}";
            File.WriteAllText(store.FilePath, newer);

            PlayerProfile loaded = store.Load();
            Assert.That(loaded.FromNewerVersion, Is.True);
            Assert.That(loaded.Points, Is.EqualTo(7));
            loaded.AddPoints(1);
            LogAssert.Expect(LogType.Warning, new Regex("新しい版"));
            Assert.That(store.Save(loaded), Is.False, "新しい版のファイルを上書きした");
            Assert.That(File.ReadAllText(store.FilePath), Is.EqualTo(newer));
        }

        [Test]
        public void AHandEditedFile_IsCorrected()
        {
            var store = new ProfileStore(_folder);
            Directory.CreateDirectory(_folder);
            File.WriteAllText(store.FilePath, "{\"Version\":1,\"Points\":-5,\"Owned\":[\"a\",\"a\",\"\",\"b\"]}");

            PlayerProfile loaded = store.Load();
            Assert.That(loaded.Points, Is.EqualTo(0), "負のポイントを読んだ");
            Assert.That(loaded.Owned, Is.EqualTo(new[] { "a", "b" }), "重なった・空の持ち物を読んだ");
        }

        [Test]
        public void Spending_NeedsEnoughPoints_AndNeverBuysTwice()
        {
            var profile = new PlayerProfile();
            profile.AddPoints(100);
            Assert.That(profile.TrySpend(150, "bgm.athletic"), Is.False, "足りないのに交換した");
            Assert.That(profile.Points, Is.EqualTo(100));
            Assert.That(profile.TrySpend(60, "bgm.athletic"), Is.True);
            Assert.That(profile.Points, Is.EqualTo(40));
            Assert.That(profile.TrySpend(10, "bgm.athletic"), Is.False, "持っている物をもう一度交換した");
            Assert.That(profile.Points, Is.EqualTo(40));
            Assert.That(profile.Grant("bgm.athletic"), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => profile.AddPoints(-1));
            profile.AddPoints(int.MaxValue);
            Assert.That(profile.Points, Is.EqualTo(int.MaxValue), "上限を超えて負になった");
        }
    }
}
