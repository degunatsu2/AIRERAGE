using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI.Shapes;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 右上の札（2026-11-06 にユーザーが選んだ案 A + C + F + B の中身を、演出と同じ図形で描く。docs/15 6.84）: 数の短い書き方、上の段と
    /// 下の段の物が刃の中に収まって重ならないこと、図形がはみ出さないこと、順位の数え方。
    /// </summary>
    public class PlayerStatusPlateTests
    {
        [Test]
        public void FormatCount_WritesLargeNumbersShort_FromTenThousand()
        {
            Assert.That(PlayerStatusPlate.FormatCount(0, true), Is.EqualTo("0"));
            Assert.That(PlayerStatusPlate.FormatCount(9860, true), Is.EqualTo("9,860"));
            Assert.That(PlayerStatusPlate.FormatCount(12480, true), Is.EqualTo("12.4K"));
            Assert.That(PlayerStatusPlate.FormatCount(99999, true), Is.EqualTo("99.9K"), "境目で 100.0K に繰り上がった");
            Assert.That(PlayerStatusPlate.FormatCount(124500, true), Is.EqualTo("124K"));
            Assert.That(PlayerStatusPlate.FormatCount(1250000, true), Is.EqualTo("1.2M"));
            Assert.That(PlayerStatusPlate.FormatCount(12480, false), Is.EqualTo("12,480"), "結果の画面は正確な数");
        }

        // アイテムバッグの枠とロゴは同じ大きさで、上の段に収まり、右の斜めの辺にかからない。バッグがなければ名前を広く使う。
        [Test]
        public void TopRow_KeepsTheLogoTheNameAndTheBagInsideTheBlade()
        {
            PlayerBlade.Layout bag = PlayerBlade.LayoutOf(true);
            Assert.That(bag.Slots.Length, Is.EqualTo(3));
            foreach (Rect slot in bag.Slots)
            {
                Assert.That(slot.width, Is.EqualTo(bag.Logo.width).Within(0.01f));
                Assert.That(slot.yMin, Is.GreaterThan(0f));
                Assert.That(slot.yMax, Is.LessThan(PlayerBlade.DividerY));
                Assert.That(slot.xMax, Is.LessThan(PlayerBlade.RightAt(slot.yMax)));
            }
            Assert.That(bag.Name.xMax, Is.LessThan(bag.Slots[0].xMin), "名前がバッグにかかる");
            Assert.That(bag.Logo.xMin, Is.GreaterThan(PlayerBlade.LeftAt(bag.Logo.yMin) + PlayerBlade.RankWidth + PlayerBlade.StripWidth), "ロゴが順位の面にかかる");
            Assert.That(bag.Name.xMin, Is.GreaterThan(bag.Logo.xMax));

            PlayerBlade.Layout plain = PlayerBlade.LayoutOf(false);
            Assert.That(plain.Slots.Length, Is.Zero, "アイテムのモードでなければバッグを出さない");
            Assert.That(plain.Name.width, Is.GreaterThan(bag.Name.width), "バッグがなければ名前を広く");
            Assert.That(plain.Name.xMax, Is.LessThan(PlayerBlade.RightAt(plain.Name.yMax)));
        }

        // 下の段の 4 つの欄は、左から順に重ならずに並び、順位の面と、右下の落とした角にかからない。確定コインの欄がいちばん広い。
        [Test]
        public void BottomRow_KeepsTheFourValuesApart_AndInsideTheBlade()
        {
            PlayerBlade.Layout layout = PlayerBlade.LayoutOf(true);
            Assert.That(layout.Cells.Length, Is.EqualTo(4));
            float middle = layout.BottomRow.center.y;
            for (int i = 0; i < layout.Cells.Length; i++)
            {
                Rect cell = layout.Cells[i];
                Assert.That(cell.yMin, Is.GreaterThanOrEqualTo(PlayerBlade.DividerY));
                Assert.That(cell.yMax, Is.LessThanOrEqualTo(PlayerBlade.Height));
                if (i > 0)
                {
                    Assert.That(cell.xMin, Is.GreaterThan(layout.Cells[i - 1].xMax), $"欄 {i} が前の欄にかかる");
                    Assert.That(cell.width, Is.LessThan(layout.Cells[0].width), "確定コインの欄がいちばん広い");
                }
            }
            // 数の高さは、段の真ん中から上下 10 ピクセルまで。
            Assert.That(layout.Cells[0].xMin, Is.GreaterThan(PlayerBlade.LeftAt(middle - 10f) + PlayerBlade.RankWidth + PlayerBlade.StripWidth));
            Assert.That(layout.Cells[3].xMax, Is.LessThan(PlayerBlade.RightAt(middle + 10f)));
        }

        // 札の図形は、どの値でも札の大きさ（左と下の縁、左の王冠を含む）からはみ出さない。
        [Test]
        public void Blade_StaysInsideItsArea()
        {
            var brush = new ShapeBrush();
            brush.Begin(1f, new Rect(-2000f, -2000f, 4000f, 4000f));
            var face = new PlayerBlade.Face
            {
                Rank = 8, Scored = true, Color = Color.red, BankColor = Color.yellow, Bank = "123.4K", Coins = "12,345", Kills = "123", Falls = "123", Bag = true, Crown = true,
            };
            PlayerBlade.PaintPlate(brush, face);
            PlayerBlade.PaintContent(brush, face);
            float half = PlayerBlade.Width * 0.5f;
            for (int i = 0; i < brush.VertexCount; i++)
            {
                Vector3 p = brush.Vertices[i];
                Assert.That(p.x, Is.InRange(-half - 44f, half + 1f));
                Assert.That(p.y, Is.InRange(-PlayerBlade.Height * 0.5f - PlayerBlade.Edge - 1f, PlayerBlade.Height * 0.5f + 1f));
                if (p.y > -20f && p.y < -6f)
                {
                    // 数の高さでは、右の辺の中（2 px は、ふちのぼかしの分）。
                    Assert.That(p.x, Is.LessThan(PlayerBlade.X(PlayerBlade.RightAt(PlayerBlade.Height * 0.5f - p.y)) + 2f));
                }
            }
        }

        // 順位: 確定コインが多い人の数 + 1（同じ数は同じ順位）。チーム対戦はチームの順位。
        [Test]
        public void RankOf_CountsHigherScores_AndTeamsAsOne()
        {
            var states = new CharacterState[4];
            int[] banked = { 100, 300, 300, 0 };
            for (int i = 0; i < states.Length; i++)
            {
                states[i].Coins.Banked = banked[i];
            }
            Assert.That(ScoreboardHud.RankOf(states, 1), Is.EqualTo(1));
            Assert.That(ScoreboardHud.RankOf(states, 2), Is.EqualTo(1));
            Assert.That(ScoreboardHud.RankOf(states, 0), Is.EqualTo(3));
            Assert.That(ScoreboardHud.RankOf(states, 3), Is.EqualTo(4));

            // チーム対戦: 赤（0 と 1。合計 400）と青（2 と 3。合計 300）。青の人はチームの順位で 2 位。
            byte[] teams = { 1, 1, 2, 2 };
            for (int i = 0; i < states.Length; i++)
            {
                states[i].Combat.Team = teams[i];
            }
            Assert.That(ScoreboardHud.RankOf(states, 0), Is.EqualTo(1));
            Assert.That(ScoreboardHud.RankOf(states, 1), Is.EqualTo(1));
            Assert.That(ScoreboardHud.RankOf(states, 2), Is.EqualTo(2));
            Assert.That(ScoreboardHud.RankOf(states, 3), Is.EqualTo(2));
        }
    }
}
