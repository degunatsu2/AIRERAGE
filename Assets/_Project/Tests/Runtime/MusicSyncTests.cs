using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Airerage.Runtime.Audio;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 絵と音を曲の拍に合わせる仕組み（docs/29 1.2・docs/18 4.22）: 拍の目盛り（BeatGrid）、どの曲でも ROLL! に拍の頭が来る鳴らし始め方（MusicStart）、
    /// 効果音の一覧（SoundBank）と、続けて同じ録りにならない選び方（SoundPicker）。
    /// </summary>
    public sealed class MusicSyncTests
    {
        private static IEnumerable<MusicCue> Cues()
        {
            return AssetDatabase.FindAssets("t:MusicCue").Select(id => AssetDatabase.LoadAssetAtPath<MusicCue>(AssetDatabase.GUIDToAssetPath(id)));
        }

        [Test]
        public void BeatGrid_GoesBothWays_AndExtendsPastTheEnds()
        {
            // 少しずつ速くなる曲（人が弾いた曲）。
            var bars = new List<float>();
            float t = 0.4f;
            for (int i = 0; i < 12; i++)
            {
                bars.Add(t);
                t += 2f - i * 0.02f;
            }
            var grid = new BeatGrid(bars, 0.47);
            double before = double.MinValue;
            for (double s = -1.0; s < 40.0; s += 0.013)
            {
                double beat = grid.BeatAt(s);
                Assert.That(beat, Is.GreaterThan(before), $"{s:0.000} 秒で拍が戻った");
                Assert.That(grid.TimeOf(beat), Is.EqualTo(s).Within(1e-6), $"{s:0.000} 秒が、行って戻ると変わる");
                before = beat;
            }
            Assert.That(grid.BeatAt(bars[3]), Is.EqualTo(12.0).Within(1e-6), "小節の頭が 4 の倍数の拍でない");
        }

        [Test]
        public void BeatGrid_RefusesATableOutOfOrder()
        {
            Assert.Throws<ArgumentException>(() => new BeatGrid(new[] { 0.5f, 2.5f, 2.4f }, 0.5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BeatGrid(new[] { 0.5f }, 0.0));
        }

        [Test]
        public void EverySong_HasABeatTableThatMatchesItsTempo()
        {
            int songs = 0;
            foreach (MusicCue cue in Cues())
            {
                Assert.That(cue.Grid, Is.Not.Null, $"{cue.name} に拍のデータがない（Audio/Music/beats.json）");
                Assert.That(cue.Bpm, Is.InRange(80f, 180f), $"{cue.name} の速さがおかしい");
                double average = (cue.Grid.TimeOf(cue.Grid.BarCount * 4 - 4) - cue.Grid.TimeOf(0)) / (cue.Grid.BarCount * 4 - 4);
                Assert.That(average, Is.EqualTo(60.0 / cue.Bpm).Within(0.01), $"{cue.name} の小節の表と、速さが合わない");
                Assert.That(cue.Grid.TimeOf(cue.Grid.BarCount * 4 - 4), Is.GreaterThan(cue.Clip.length * 0.8), $"{cue.name} の表が曲の途中で終わっている");
                songs++;
            }
            Assert.That(songs, Is.GreaterThanOrEqualTo(12));
        }

        [Test]
        public void MusicStart_PutsABeat_OnTheStartOfTheMatch_ForEverySong()
        {
            foreach (MusicCue cue in Cues())
            {
                int heads = 0;
                int tries = 0;
                for (double until = 4.0; until < 7.0; until += 0.037)
                {
                    MusicStart start = MusicStart.For(cue.Grid, until);
                    Assert.That(start.Beat, Is.GreaterThanOrEqualTo(0), $"{cue.name} を {until:0.00} 秒後の始まりに合わせられない");
                    Assert.That(start.Delay, Is.InRange(MusicStart.Lead - 1e-6, MusicStart.Lead + MusicStart.MaxWait + 1e-6), $"{cue.name} の待ちが長すぎる");
                    Assert.That(start.From, Is.InRange(0.0, MusicStart.MaxSkip + 1e-6), $"{cue.name} の頭を飛ばしすぎる");
                    double heard = start.Delay + (cue.Grid.TimeOf(start.Beat) - start.From);
                    Assert.That(heard, Is.EqualTo(until).Within(1e-6), $"{cue.name} の拍が始まりに来ない");
                    heads += start.Beat % 2 == 0 ? 1 : 0;
                    tries++;
                }
                Assert.That(heads, Is.EqualTo(tries), $"{cue.name} で、2 拍目か 4 拍目を始まりに合わせた");
            }
        }

        [Test]
        public void MusicStart_WithoutABeatTable_PlaysFromTheTop()
        {
            MusicStart start = MusicStart.For(null, 5.0);
            Assert.That(start.Beat, Is.EqualTo(-1));
            Assert.That(start.From, Is.Zero);
            Assert.That(start.Delay, Is.EqualTo(MusicStart.Lead));
        }

        [Serializable]
        private sealed class SoundTable
        {
            [Serializable]
            public sealed class Row
            {
                public string id;
                public string[] clips;
                public bool tuned;
            }

            public Row[] sounds;
        }

        [Test]
        public void SoundBank_MatchesTheTable_AndEverySoundIsShort()
        {
            SoundBank bank = SoundBank.Load();
            Assert.That(bank, Is.Not.Null, "効果音の一覧がない（SoundBankBuilder.Build が作る）");
            // render_se.py --install が書く表。SoundId を足した後に一覧を作り直していないと、番号がずれて別の音になる。
            SoundTable table = JsonUtility.FromJson<SoundTable>(File.ReadAllText("Assets/_Project/Audio/Se/se.json"));
            Assert.That(bank.Entries.Count, Is.EqualTo(table.sounds.Length));
            Dictionary<string, SoundTable.Row> rows = table.sounds.ToDictionary(row => row.id);
            var seen = new HashSet<SoundId>();
            foreach (SoundBank.Entry entry in bank.Entries)
            {
                Assert.That(seen.Add(entry.Id), Is.True, $"{entry.Id} が 2 つある");
                Assert.That(bank.TryGet(entry.Id, out _), Is.True, $"{entry.Id} の音声ファイルを読み込めない");
                Assert.That(rows.TryGetValue(entry.Id.ToString(), out SoundTable.Row row), Is.True, $"{entry.Id} が表にない");
                Assert.That(entry.Clips.Select(clip => clip.name), Is.EqualTo(row.clips), $"{entry.Id} に別の音が入っている（一覧を作り直していない）");
                Assert.That(entry.Tuned, Is.EqualTo(row.tuned), $"{entry.Id} の、曲の調に合わせるかの設定が表と違う");
                foreach (AudioClip clip in entry.Clips)
                {
                    Assert.That(clip.length, Is.InRange(0.03f, 4f), $"{clip.name} の長さがおかしい");
                    Assert.That(clip.loadType, Is.Not.EqualTo(AudioClipLoadType.Streaming), $"{clip.name} は鳴らし始めが遅れる読み込み方になっている");
                }
            }
        }

        [Test]
        public void SoundPicker_NeverRepeatsATake_AndFallsBackToTheSynthesizedSound()
        {
            var picker = new SoundPicker(SoundBank.Load());
            AudioClip last = null;
            var used = new HashSet<AudioClip>();
            for (int i = 0; i < 60; i++)
            {
                AudioClip clip = picker.Next(SoundId.Hit, out float pitch);
                Assert.That(clip, Is.Not.SameAs(last), "同じ録りが続いた");
                Assert.That(pitch, Is.EqualTo(1f), "音の高さのない音を、曲の調に合わせた");
                used.Add(last = clip);
            }
            Assert.That(used.Count, Is.EqualTo(3), "使われない録りがある");
            AudioClip synthesized = picker.Next(SoundId.MineSet, out _);
            Assert.That(synthesized, Is.Not.Null);
            Assert.That(picker.Next(SoundId.MineSet, out _), Is.SameAs(synthesized), "合成した音を毎回作り直している");
        }
    }
}
