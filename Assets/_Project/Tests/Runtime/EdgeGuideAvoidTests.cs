using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 誘導表示の札と矢印（EdgeGuideLayer）が、タイマー・右上の札・ミニマップ・技の札に重ならない所へよけること（docs/15 6.80。100 枚のコインの札が
    /// タイマーに重なって、残り時間が読めなかった）。
    /// </summary>
    public sealed class EdgeGuideAvoidTests
    {
        private const float Arrow = 40f;
        private const float Gap = 6f;
        private static readonly Vector2 Screen1080 = new Vector2(1920f, 1080f);
        private static readonly Rect Timer = new Rect(810f, 0f, 300f, 100f);

        [Test]
        public void OffscreenAboveTheTimer_TheArrowAndThePlateGoBelowIt()
        {
            var edge = new Vector2(960f, 56f);
            var plate = new Rect(870f, 80f, 180f, 48f);
            EdgeGuideLayer.Avoid(new List<Rect> { Timer }, Screen1080, false, Arrow, Gap, ref edge, ref plate);
            Assert.That(edge.y - Arrow * 0.5f, Is.EqualTo(Timer.yMax + Gap).Within(0.01f), "矢印がタイマーに重なっている");
            Assert.That(plate.Overlaps(Timer), Is.False, "札がタイマーに重なっている");
            Assert.That(plate.yMin, Is.GreaterThan(edge.y), "矢印と札の並びが崩れた");
        }

        [Test]
        public void OnscreenUnderTheTimer_OnlyThePlateMovesBesideTheArrow()
        {
            var edge = new Vector2(960f, 140f);
            var plate = new Rect(870f, 20f, 180f, 48f);
            EdgeGuideLayer.Avoid(new List<Rect> { Timer }, Screen1080, true, Arrow, Gap, ref edge, ref plate);
            Assert.That(edge, Is.EqualTo(new Vector2(960f, 140f)), "画面の中の物の印は動かさない");
            Assert.That(plate.Overlaps(Timer), Is.False, "札がタイマーに重なっている");
            Assert.That(plate.xMin, Is.GreaterThanOrEqualTo(edge.x + Arrow * 0.5f), "札は矢印の横");
        }

        [Test]
        public void OffscreenAtTheScoreboard_GoesBelowTheLastRow()
        {
            var rows = new List<Rect>();
            for (int i = 0; i < 4; i++)
            {
                rows.Add(new Rect(1560f, 8f + i * 84f, 352f, 78f));
            }
            var edge = new Vector2(1864f, 60f);
            var plate = new Rect(1650f, 36f, 180f, 48f);
            EdgeGuideLayer.Avoid(rows, Screen1080, false, Arrow, Gap, ref edge, ref plate);
            Assert.That(plate.yMin, Is.GreaterThanOrEqualTo(rows[3].yMax + Gap - 0.01f), "4 枚目の札より下へよける");
            Assert.That(edge.x, Is.EqualTo(1864f).Within(0.01f), "端に沿って、縦にだけずらす");
        }

        [Test]
        public void OffscreenBelowTheSkillPlates_GoesAboveThem()
        {
            var skills = new Rect(770f, 996f, 380f, 80f);
            var edge = new Vector2(960f, 1024f);
            var plate = new Rect(870f, 948f, 180f, 48f);
            EdgeGuideLayer.Avoid(new List<Rect> { skills }, Screen1080, false, Arrow, Gap, ref edge, ref plate);
            Assert.That(edge.y + Arrow * 0.5f, Is.LessThanOrEqualTo(skills.yMin - Gap + 0.01f), "矢印が技の札に重なっている");
            Assert.That(plate.yMax, Is.LessThan(edge.y), "矢印と札の並びが崩れた");
        }

        [Test]
        public void AwayFromTheHud_NothingMoves()
        {
            var edge = new Vector2(1864f, 600f);
            var plate = new Rect(1650f, 576f, 180f, 48f);
            EdgeGuideLayer.Avoid(new List<Rect> { Timer }, Screen1080, false, Arrow, Gap, ref edge, ref plate);
            Assert.That(edge, Is.EqualTo(new Vector2(1864f, 600f)));
            Assert.That(plate, Is.EqualTo(new Rect(1650f, 576f, 180f, 48f)));
        }
    }
}
