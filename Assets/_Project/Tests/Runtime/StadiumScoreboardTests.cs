using System.Linq;
using Airerage.Runtime.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 陸上競技場の得点板の LED の表（StadiumScoreboardView。2026-12-14 の要望: 各プレイヤーの順位とバンクコイン）の描き方:
    /// 名前は点の字で描ける字だけ（日本語の名前は番号）、4 人までは 2 倍の字、行の色の印・順位・数の位置。
    /// </summary>
    public sealed class StadiumScoreboardTests
    {
        [Test]
        public void LedName_KeepsDrawableCharacters_AndFallsBackToTheNumber()
        {
            Assert.That(StadiumScoreboardView.LedName("neo_01", 0), Is.EqualTo("NEO_01"));
            Assert.That(StadiumScoreboardView.LedName("  Kei  Ito ", 1), Is.EqualTo("KEI ITO"));
            Assert.That(StadiumScoreboardView.LedName("たろう", 2), Is.EqualTo("P3"), "描けない名前は番号にする");
            Assert.That(StadiumScoreboardView.LedName("ミカ2号", 3), Is.EqualTo("2"), "数字だけでも残す");
            Assert.That(StadiumScoreboardView.LedName(null, 4), Is.EqualTo("P5"));
            Assert.That(StadiumScoreboardView.LedName("CPU7", 6), Is.EqualTo("CPU7"));
        }

        [Test]
        public void LedFont_HasEveryLetterAndDigit()
        {
            for (char c = 'A'; c <= 'Z'; c++)
            {
                Assert.That(LedFont.TryGet(c, out string[] rows), Is.True, $"{c} の字がない");
                Assert.That(rows.Length, Is.EqualTo(LedFont.Height));
                Assert.That(rows.All(r => r.Length == LedFont.Width), Is.True, $"{c} の字の幅が 5 でない");
            }
            for (char c = '0'; c <= '9'; c++)
            {
                Assert.That(LedFont.TryGet(c, out _), Is.True, $"{c} の字がない");
            }
            Assert.That(LedFont.TryGet('k', out _), Is.True, "小文字は大文字で描く");
        }

        [Test]
        public void Draw_FourPlayers_UsesBigLetters_SwatchRankAndRightAlignedValue()
        {
            StadiumScoreboardView.LayoutFor(4, out int bigScale, out int bigRow);
            StadiumScoreboardView.LayoutFor(8, out int smallScale, out int smallRow);
            Assert.That(bigScale, Is.EqualTo(2));
            Assert.That(smallScale, Is.EqualTo(1));
            Assert.That(11 + bigRow * 4, Is.LessThanOrEqualTo(StadiumScoreboardView.Rows), "4 人の行が面に収まらない");
            Assert.That(11 + smallRow * 8, Is.LessThanOrEqualTo(StadiumScoreboardView.Rows), "8 人の行が面に収まらない");

            var swatch = new Color32(250, 20, 30, 255);
            var lines = new StadiumScoreboardView.Line[4];
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = new StadiumScoreboardView.Line
                {
                    Rank = (i + 1).ToString(),
                    RankColor = StadiumScoreboardView.RankColor(i + 1),
                    Swatch = swatch,
                    Name = "P" + (i + 1),
                    NameColor = StadiumScoreboardView.White,
                    Value = "1",
                    ValueColor = StadiumScoreboardView.White,
                    Band = i == 0,
                };
            }
            var pixels = new Color32[StadiumScoreboardView.Columns * StadiumScoreboardView.Rows];
            StadiumScoreboardView.Draw(pixels, "STANDINGS", StadiumScoreboardView.Amber, "BANK", StadiumScoreboardView.Amber, lines);
            // 1 行目（上から 11 行目〜）: 帯・色の印・金の順位・右の端の数。
            Color32 At(int x, int rowFromTop) => pixels[(StadiumScoreboardView.Rows - 1 - rowFromTop) * StadiumScoreboardView.Columns + x];
            int glyphTop = 11 + 2;
            Assert.That(At(2, glyphTop + 3), Is.EqualTo(swatch), "行の左に色の印がない");
            Assert.That(At(StadiumScoreboardView.Columns - 1, 11), Is.EqualTo(StadiumScoreboardView.Band), "1 位の行に帯がない");
            bool gold = false;
            for (int x = 8; x < 20; x++)
            {
                for (int y = glyphTop; y < glyphTop + 14; y++)
                {
                    gold |= At(x, y).Equals(StadiumScoreboardView.Gold);
                }
            }
            Assert.That(gold, Is.True, "1 位の順位が金の字で描かれていない");
            bool value = false;
            for (int x = StadiumScoreboardView.Columns - 12; x < StadiumScoreboardView.Columns - 1; x++)
            {
                for (int y = glyphTop; y < glyphTop + 14; y++)
                {
                    value |= At(x, y).Equals(StadiumScoreboardView.White);
                }
            }
            Assert.That(value, Is.True, "数が右の端に寄っていない");
            Assert.That(At(StadiumScoreboardView.Columns - 1, 11 + bigRow), Is.Not.EqualTo(StadiumScoreboardView.Band), "2 行目にも帯がある");
        }
    }
}
