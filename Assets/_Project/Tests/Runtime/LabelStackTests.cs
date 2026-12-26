using Airerage.Runtime.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>近い人どうしの頭上の札を重ねない（docs/15 6.80。<see cref="LabelStack"/>）。</summary>
    public sealed class LabelStackTests
    {
        private const float Step = 1f / 60f;

        // 札を 1 秒の間並べ続けて、落ち着いた後の四角を返す。
        private static Rect[] Settle(LabelStack stack, params Rect[] boxes)
        {
            for (int frame = 0; frame < 60; frame++)
            {
                Frame(stack, boxes);
            }
            return Shown(stack, boxes);
        }

        private static void Frame(LabelStack stack, Rect[] boxes)
        {
            stack.Begin(boxes.Length);
            for (int i = 0; i < boxes.Length; i++)
            {
                stack.Add(i, boxes[i]);
            }
            stack.Arrange(Step);
        }

        private static Rect[] Shown(LabelStack stack, Rect[] boxes)
        {
            var shown = new Rect[boxes.Length];
            for (int i = 0; i < boxes.Length; i++)
            {
                shown[i] = new Rect(boxes[i].x, boxes[i].y - stack.LiftOf(i), boxes[i].width, boxes[i].height);
            }
            return shown;
        }

        private static void AssertApart(Rect[] boxes)
        {
            for (int a = 0; a < boxes.Length; a++)
            {
                for (int b = a + 1; b < boxes.Length; b++)
                {
                    Assert.That(boxes[a].Overlaps(boxes[b]), Is.False, $"{a} の札 {boxes[a]} と {b} の札 {boxes[b]} が重なる");
                }
            }
        }

        [Test]
        public void FarLabels_StayWhereTheyAre()
        {
            var stack = new LabelStack();
            Settle(stack, new Rect(100f, 300f, 90f, 30f), new Rect(400f, 300f, 90f, 30f), new Rect(100f, 100f, 90f, 30f));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(stack.LiftOf(i), Is.EqualTo(0f).Within(0.01f), $"{i} の札が動いた");
            }
        }

        [Test]
        public void NearLabels_AreStackedWithoutOverlap()
        {
            var stack = new LabelStack();
            // 4 人が拠点に集まる。2 人は連鎖が出ていて背が高い。
            Rect[] shown = Settle(stack, new Rect(100f, 300f, 90f, 30f), new Rect(130f, 262f, 90f, 65f), new Rect(160f, 305f, 120f, 30f), new Rect(90f, 270f, 90f, 65f));
            AssertApart(shown);
            Assert.That(stack.LiftOf(2), Is.EqualTo(0f).Within(0.01f), "いちばん低い札は動かさない");
            foreach (Rect box in shown)
            {
                Assert.That(box.y, Is.GreaterThan(80f), "必要以上に高く積んでいる");
            }
        }

        [Test]
        public void StackedLabel_StaysAbove_UntilItsOwnerIsClearlyLower()
        {
            var stack = new LabelStack();
            var lower = new Rect(100f, 300f, 90f, 30f);
            Settle(stack, lower, new Rect(120f, 296f, 90f, 30f));
            Assert.That(stack.LiftOf(1), Is.GreaterThan(20f), "2 人目の札を上げていない");
            // 2 人目が少し低い所へ動いても、上のまま（入れ替わり続けない）。
            Settle(stack, lower, new Rect(120f, 312f, 90f, 30f));
            Assert.That(stack.LiftOf(0), Is.EqualTo(0f).Within(0.01f));
            Assert.That(stack.LiftOf(1), Is.GreaterThan(30f));
            // はっきり低い所まで動いたら、本来の高さへ戻る。
            Settle(stack, lower, new Rect(120f, 345f, 90f, 30f));
            Assert.That(stack.LiftOf(0), Is.EqualTo(0f).Within(0.01f));
            Assert.That(stack.LiftOf(1), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void Labels_MoveSmoothly_AndForgetWhoLeft()
        {
            var stack = new LabelStack();
            var boxes = new[] { new Rect(100f, 300f, 90f, 30f), new Rect(110f, 300f, 90f, 30f) };
            float last = 0f;
            for (int frame = 0; frame < 30; frame++)
            {
                Frame(stack, boxes);
                float lift = stack.LiftOf(1);
                Assert.That(lift - last, Is.InRange(0f, 12f), $"{frame} コマ目に跳んだ");
                last = lift;
            }
            Assert.That(last, Is.EqualTo(34f).Within(0.5f));
            // 札が消えた人（撃破・途中で抜けた）は、次に出たときに本来の高さから。
            stack.Begin(2);
            stack.Add(0, boxes[0]);
            stack.Arrange(Step);
            Assert.That(stack.LiftOf(1), Is.EqualTo(0f));
        }

        [Test]
        public void GaugeNames_YieldToHeadLabels_AndToNamesAlreadyShown()
        {
            var first = new object();
            var second = new object();
            HeadLabels.MarkTags();
            HeadLabels.Take(new Rect(100f, 100f, 160f, 30f));
            Assert.That(HeadLabels.TryTake(first, new Rect(240f, 110f, 120f, 26f)), Is.False, "ほかの人の番号・所持コインに重なる名前を出した");
            Assert.That(HeadLabels.TryTake(first, new Rect(270f, 110f, 120f, 26f)), Is.True, "空いている所の名前が出ない");
            Assert.That(HeadLabels.TryTake(first, new Rect(272f, 110f, 120f, 26f)), Is.True, "自分が取った場所に、自分が入れない（2 回描くと消える）");
            Assert.That(HeadLabels.TryTake(second, new Rect(300f, 120f, 120f, 26f)), Is.False, "先に出した名前に重なる名前を出した");
            Assert.That(HeadLabels.TryTake(first, new Rect(600f, 110f, 120f, 26f)), Is.True, "離れた所へ動けない");
            Assert.That(HeadLabels.TryTake(second, new Rect(300f, 120f, 120f, 26f)), Is.True, "空いた場所に入れない");
            HeadLabels.MarkTags();
            Assert.That(HeadLabels.TryTake(first, new Rect(110f, 100f, 120f, 26f)), Is.True, "番号の札がなくなった場所に入れない");
        }

        [Test]
        public void ShownAt_ReturnsTheLiftedBoxes()
        {
            var stack = new LabelStack();
            Rect[] boxes = { new Rect(100f, 200f, 120f, 30f), new Rect(140f, 196f, 120f, 30f) };
            Rect[] settled = Settle(stack, boxes);
            Assert.That(stack.Count, Is.EqualTo(2));
            for (int k = 0; k < stack.Count; k++)
            {
                Rect shown = stack.ShownAt(k);
                Assert.That(System.Array.Exists(settled, rect => Mathf.Approximately(rect.y, shown.y) && Mathf.Approximately(rect.x, shown.x)), Is.True, "上げた後の四角でない");
            }
        }
    }
}
