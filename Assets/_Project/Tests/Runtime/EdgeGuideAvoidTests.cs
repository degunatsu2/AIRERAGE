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
            Avoid(new List<Rect> { Timer }, false, edge, ref edge, ref plate);
            Assert.That(edge.y - Arrow * 0.5f, Is.EqualTo(Timer.yMax + Gap).Within(0.01f), "矢印がタイマーに重なっている");
            Assert.That(plate.Overlaps(Timer), Is.False, "札がタイマーに重なっている");
            Assert.That(plate.yMin, Is.GreaterThan(edge.y), "矢印と札の並びが崩れた");
        }

        [Test]
        public void OnscreenUnderTheTimer_OnlyThePlateMovesBesideTheArrow()
        {
            var edge = new Vector2(960f, 140f);
            var plate = new Rect(870f, 20f, 180f, 48f);
            float angle = Avoid(new List<Rect> { Timer }, true, new Vector2(960f, 190f), ref edge, ref plate);
            Assert.That(angle, Is.EqualTo(90f), "画面の中の物の印は、物を指したまま");
            Assert.That(edge, Is.EqualTo(new Vector2(960f, 140f)), "画面の中の物の印は動かさない");
            Assert.That(plate.Overlaps(Timer), Is.False, "札がタイマーに重なっている");
            Assert.That(plate.xMin, Is.GreaterThanOrEqualTo(edge.x + Arrow * 0.5f), "札は矢印の横");
        }

        [Test]
        public void OffscreenAtTheScoreboard_GoesBelowTheLastRow()
        {
            List<Rect> rows = Rows();
            var edge = new Vector2(1864f, 60f);
            var plate = new Rect(1650f, 36f, 180f, 48f);
            Avoid(rows, false, edge, ref edge, ref plate);
            Assert.That(plate.yMin, Is.GreaterThanOrEqualTo(rows[3].yMax + Gap - 0.01f), "4 枚目の札より下へよける");
            Assert.That(edge.x, Is.EqualTo(1864f).Within(0.01f), "端に沿って、縦にだけずらす");
        }

        [Test]
        public void OffscreenBelowTheSkillPlates_GoesAboveThem()
        {
            var skills = new Rect(770f, 996f, 380f, 80f);
            var edge = new Vector2(960f, 1024f);
            var plate = new Rect(870f, 948f, 180f, 48f);
            Avoid(new List<Rect> { skills }, false, edge, ref edge, ref plate);
            Assert.That(edge.y + Arrow * 0.5f, Is.LessThanOrEqualTo(skills.yMin - Gap + 0.01f), "矢印が技の札に重なっている");
            Assert.That(plate.yMax, Is.LessThan(edge.y), "矢印と札の並びが崩れた");
        }

        [Test]
        public void AwayFromTheHud_NothingMoves()
        {
            var edge = new Vector2(1864f, 600f);
            var plate = new Rect(1650f, 576f, 180f, 48f);
            Avoid(new List<Rect> { Timer }, false, edge, ref edge, ref plate);
            Assert.That(edge, Is.EqualTo(new Vector2(1864f, 600f)));
            Assert.That(plate, Is.EqualTo(new Rect(1650f, 576f, 180f, 48f)));
        }

        [Test]
        public void OnscreenBehindTheScoreboard_ComesOutBesideIt_PointingAtTheObject()
        {
            // 右上の札の列（4 枚）の後ろに隠れたホットエリア。札の数字の上に、案内を重ねない。
            List<Rect> rows = Rows();
            var target = new Vector2(1700f, 100f);
            var edge = new Vector2(1700f, 60f);
            var plate = new Rect(1610f, 8f, 180f, 48f);
            float angle = Avoid(rows, true, target, ref edge, ref plate);
            Assert.That(angle, Is.EqualTo(0f), "右を指す");
            Assert.That(edge.x + Arrow * 0.5f, Is.LessThanOrEqualTo(rows[0].xMin), "矢印が右上の札に重なる");
            Assert.That(edge.y, Is.EqualTo(target.y).Within(0.01f), "矢印が、物と違う高さ");
            Assert.That(plate.xMax, Is.LessThan(edge.x), "札は矢印の左");
            // その左に知らせの札が出ていれば、その下へ。
            rows.Add(new Rect(1120f, 8f, 400f, 120f));
            edge = new Vector2(1700f, 60f);
            plate = new Rect(1610f, 8f, 180f, 48f);
            Avoid(rows, true, target, ref edge, ref plate);
            foreach (Rect hud in rows)
            {
                Assert.That(plate.Overlaps(hud), Is.False, $"札が {hud} に重なる");
                Assert.That(new Rect(edge.x - Arrow * 0.5f, edge.y - Arrow * 0.5f, Arrow, Arrow).Overlaps(hud), Is.False, $"矢印が {hud} に重なる");
            }
        }

        [Test]
        public void OnscreenBehindTheTimer_ComesOutBelowIt_PointingUp()
        {
            var target = new Vector2(960f, 50f);
            var edge = new Vector2(960f, 20f);
            var plate = new Rect(870f, 8f, 180f, 48f);
            float angle = Avoid(new List<Rect> { Timer }, true, target, ref edge, ref plate);
            Assert.That(angle, Is.EqualTo(-90f), "上を指す");
            Assert.That(edge.y - Arrow * 0.5f, Is.GreaterThanOrEqualTo(Timer.yMax), "矢印がタイマーに重なる");
            Assert.That(plate.yMin, Is.GreaterThan(edge.y), "札は矢印の下");
        }

        [Test]
        public void OnscreenAtTheTopOfTheScreen_ThePlateGoesBesideTheArrow()
        {
            // 札を上に置く所がなく、画面の端で止まって矢印に重なっている。
            var edge = new Vector2(300f, 60f);
            var plate = new Rect(210f, 8f, 180f, 48f);
            Avoid(new List<Rect> { Timer }, true, new Vector2(300f, 110f), ref edge, ref plate);
            Assert.That(edge, Is.EqualTo(new Vector2(300f, 60f)), "画面の中の物の印は動かさない");
            Assert.That(plate.xMin, Is.GreaterThanOrEqualTo(edge.x + Arrow * 0.5f), "札が矢印に重なる");
        }

        [Test]
        public void ThePlate_SitsRightNextToTheArrow_InEveryDirection()
        {
            var size = new Vector2(180f, 48f);
            // 横向きの矢印は札の幅、縦向きは札の高さの分だけ離れる。
            Assert.That(EdgeGuideLayer.DistanceFrom(size, 0f, Arrow), Is.EqualTo(90f + 20f + 4f).Within(0.01f));
            Assert.That(EdgeGuideLayer.DistanceFrom(size, 90f, Arrow), Is.EqualTo(24f + 20f + 4f).Within(0.01f));
            for (int angle = 0; angle < 360; angle += 5)
            {
                float d = EdgeGuideLayer.DistanceFrom(size, angle, Arrow);
                float c = Mathf.Cos(angle * Mathf.Deg2Rad);
                float s = Mathf.Sin(angle * Mathf.Deg2Rad);
                var plate = new Rect(-c * d - size.x * 0.5f, -s * d - size.y * 0.5f, size.x, size.y);
                // 矢印の三角（右を向いた形を angle だけ回す）の 3 つの角が、札にかからない。
                foreach (Vector2 corner in new[] { new Vector2(-20f, -20f), new Vector2(-20f, 20f), new Vector2(20f, 0f) })
                {
                    var at = new Vector2(corner.x * c - corner.y * s, corner.x * s + corner.y * c);
                    Assert.That(plate.Contains(at), Is.False, $"{angle} 度で、矢印の角が札に重なる");
                }
            }
        }

        // 矢印の向き（画面の中の物は下を指す）を返す。
        private static float Avoid(List<Rect> huds, bool onScreen, Vector2 target, ref Vector2 edge, ref Rect plate)
        {
            float angle = 90f;
            EdgeGuideLayer.Avoid(huds, Screen1080, onScreen, target, Arrow, Gap, ref edge, ref angle, ref plate);
            return angle;
        }

        // 右上の札（4 人分）。
        private static List<Rect> Rows()
        {
            var rows = new List<Rect>();
            for (int i = 0; i < 4; i++)
            {
                rows.Add(new Rect(1560f, 8f + i * 84f, 352f, 78f));
            }
            return rows;
        }
    }
}
