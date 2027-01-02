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
        public void Words_RiseOverTheTags_AndOverWordsAlreadyShown()
        {
            var first = new object();
            var second = new object();
            var box = new Rect(3000f, 100f, 200f, 50f);
            HeadLabels.MarkTags();
            Assert.That(HeadLabels.RiseOver(first, 0, box), Is.EqualTo(0f), "何もない所で動いた");
            Assert.That(HeadLabels.RiseOver(second, 0, new Rect(3050f, 120f, 200f, 50f)), Is.EqualTo(70f).Within(0.01f), "先に出ている言葉の上に積まれない");
            Assert.That(HeadLabels.RiseOver(first, 0, box), Is.EqualTo(0f), "後から出た言葉が、先に出ている言葉を動かした");
            // 2 枚積まれた番号の札の、下の札に重なる所に出る言葉は、2 枚とも越える。
            HeadLabels.MarkTags();
            HeadLabels.Take(new Rect(4000f, 200f, 120f, 30f));
            HeadLabels.Take(new Rect(4010f, 166f, 120f, 30f));
            float rise = HeadLabels.RiseOver(new object(), 0, new Rect(3980f, 190f, 200f, 50f));
            Assert.That(190f + 50f - rise, Is.EqualTo(166f).Within(0.01f), "積まれた番号の札に重なった");
            Assert.That(HeadLabels.RiseOver(first, 1, new Rect(4400f, 200f, 200f, 50f)), Is.EqualTo(0f), "離れた所の札をよけた");
            // 言葉のすぐ下の、ちょうど入るだけのすき間には入らずに、上へ出る。大きく空いていれば、そのまま。
            Assert.That(HeadLabels.RiseOver(first, 2, new Rect(8000f, 100f, 200f, 50f)), Is.EqualTo(0f));
            Assert.That(HeadLabels.RiseOver(new object(), 0, new Rect(8000f, 155f, 200f, 50f)), Is.EqualTo(105f).Within(0.01f), "狭いすき間に入った");
            Assert.That(HeadLabels.RiseOver(new object(), 0, new Rect(8000f, 185f, 200f, 50f)), Is.EqualTo(0f), "離れているのに動いた");
        }

        [Test]
        public void Bands_CoverWhatIsInside_AlongTheirTilt()
        {
            HudFade.CoverLabels(new Vector2(9000f, 9000f), 400f, 50f, 45f);
            Assert.That(HudFade.InBand(new Vector2(9000f, 9040f)), Is.True);
            Assert.That(HudFade.InBand(new Vector2(9000f, 9060f)), Is.False);
            // 右が上がる傾き: 右へ 200 行くと、帯の真ん中は 200 上（OnGUI の座標では小さい値）。
            Assert.That(HudFade.InBand(new Vector2(9200f, 8800f)), Is.True);
            Assert.That(HudFade.InBand(new Vector2(9200f, 9000f)), Is.False);
            Assert.That(HudFade.InBand(new Vector2(9500f, 8500f)), Is.False, "帯の端より外まで隠した");
            // 札は、上か下の端が帯にかかるだけでも「帯の中」。
            Assert.That(HudFade.InBand(new Rect(8960f, 9040f, 80f, 40f)), Is.True);
            Assert.That(HudFade.InBand(new Rect(8960f, 9060f, 80f, 40f)), Is.False);
            // 画面の幅いっぱいの帯だけを「お知らせ」と数える。
            HudFade.CoverLabels(new Vector2(9000f, 7000f), Screen.width * 0.499f, 50f);
            Assert.That(HudFade.InBand(new Vector2(9000f, 7000f)), Is.True);
            Assert.That(HudFade.InNotice(new Vector2(9000f, 7000f)), Is.False);
            HudFade.CoverLabels(new Vector2(9000f, 6000f), Screen.width, 50f);
            Assert.That(HudFade.InNotice(new Vector2(9000f, 6000f)), Is.True);
        }

        [Test]
        public void StandingSigns_RiseOverTheTags_AndKnowWhenAWordIsOver()
        {
            var sign = new Rect(6000f, 100f, 80f, 40f);
            HeadLabels.MarkTags();
            Assert.That(HeadLabels.WordsOver(sign), Is.False);
            Assert.That(HeadLabels.RiseOver(new object(), 0, new Rect(5960f, 110f, 200f, 50f)), Is.EqualTo(0f), "いつも出ている案内の字が、言葉を押し上げた");
            Assert.That(HeadLabels.WordsOver(sign), Is.True, "言葉が重なっているのに、案内の字が消えない");
            Assert.That(HeadLabels.WordsOver(new Rect(6000f, 40f, 80f, 40f)), Is.False);
            // 番号の札の上の端まで上がったら、そこで止まる。
            HeadLabels.Take(new Rect(6100f, 120f, 90f, 30f));
            float rise = 20f;
            Assert.That(HeadLabels.RiseOverTags(ref rise, new Rect(6090f, 100f, 80f, 40f), false), Is.True);
            Assert.That(rise, Is.EqualTo(20f).Within(0.01f));
            // 離れた所へ移るときは、動かさずに知らせる。消してから呼ぶと、移った先に出る。
            rise = 0f;
            HeadLabels.Take(new Rect(6100f, 70f, 90f, 30f));
            Assert.That(HeadLabels.RiseOverTags(ref rise, new Rect(6090f, 100f, 80f, 40f), false), Is.False, "番号の札の間を通り抜けて動く");
            Assert.That(rise, Is.EqualTo(0f));
            Assert.That(HeadLabels.RiseOverTags(ref rise, new Rect(6090f, 100f, 80f, 40f), true), Is.True);
            Assert.That(rise, Is.EqualTo(70f).Within(0.01f));
            Assert.That(HeadLabels.ClearOfTags(new Rect(6090f, 100f, 80f, 40f)), Is.EqualTo(70f).Within(0.01f), "2 枚積まれた番号の札の上まで");
            Assert.That(HeadLabels.ClearOfTags(new Rect(6090f, 160f, 80f, 40f)), Is.EqualTo(0f));
            // 番号の札がない遊び方の所持コインも、同じようによける。
            HeadLabels.MarkCounts();
            HeadLabels.Take(new Rect(7000f, 200f, 60f, 28f));
            Assert.That(HeadLabels.RiseOver(new object(), 0, new Rect(6980f, 200f, 200f, 50f)), Is.EqualTo(50f).Within(0.01f), "所持コインに重なった");
        }

        [Test]
        public void GaugeNames_YieldToWords()
        {
            var gauge = new object();
            HeadLabels.MarkTags();
            Assert.That(HeadLabels.TryTake(gauge, new Rect(5000f, 100f, 120f, 26f)), Is.True);
            HeadLabels.RiseOver(new object(), 0, new Rect(4900f, 90f, 200f, 50f));
            Assert.That(HeadLabels.TryTake(gauge, new Rect(5000f, 100f, 120f, 26f)), Is.False, "ゲージの名前が、言葉に重なったまま");
            // 案内の字（「BANK」など）は、先に出ていた名前より優先する。
            Assert.That(HeadLabels.TryTake(gauge, new Rect(5000f, 300f, 120f, 26f)), Is.True);
            HeadLabels.TakeSign(this, new Rect(5050f, 310f, 60f, 40f));
            Assert.That(HeadLabels.TryTake(gauge, new Rect(5000f, 300f, 120f, 26f)), Is.False, "ゲージの名前が、案内の字に重なったまま");
            // 画面の中の物の案内の札は、頭の上の言葉と、ステージの物に付く字も、その上へよける。
            var word = new object();
            float rise = 0f;
            Assert.That(HeadLabels.RiseOver(word, 0, new Rect(5400f, 310f, 100f, 30f)), Is.EqualTo(0f), "ただの案内の字は、言葉をよけさせない");
            HeadLabels.TakeSign("plate", new Rect(5400f, 700f, 180f, 48f), 0, true);
            Assert.That(HeadLabels.RiseOver(new object(), 0, new Rect(5420f, 710f, 100f, 30f)), Is.EqualTo(40f).Within(0.01f));
            Assert.That(HeadLabels.RiseOverTags(ref rise, new Rect(5420f, 720f, 100f, 30f), true), Is.True);
            Assert.That(rise, Is.EqualTo(50f).Within(0.01f));
            Assert.That(HeadLabels.ClearOfTags(new Rect(5400f, 700f, 180f, 48f)), Is.EqualTo(0f), "案内の札が、自分の場所をよけて上がり続ける");
            // ルーレットの盤（close）は、先に出ている言葉の上に積まれず、その下に入る。盤どうしは積まれる。
            var wheel = new object();
            Assert.That(HeadLabels.RiseOver(new object(), 0, new Rect(5700f, 600f, 120f, 30f)), Is.EqualTo(0f));
            Assert.That(HeadLabels.RiseOver(new object(), 0, new Rect(5700f, 600f, 120f, 30f)), Is.EqualTo(30f).Within(0.01f), "言葉どうしは積まれる");
            Assert.That(HeadLabels.RiseOver(wheel, 0, new Rect(5700f, 560f, 100f, 100f), true), Is.EqualTo(0f), "盤が、言葉の上へ上がる");
            Assert.That(HeadLabels.RiseOver(new object(), 0, new Rect(5700f, 560f, 100f, 100f), true), Is.EqualTo(100f).Within(0.01f));
            // 出てきたばかりの字（「57 COINS」など）は、札に重なった所を見せずに、初めから上に出る。
            Assert.That(new HeadLabels.Sign().Place(new Rect(5420f, 720f, 100f, 30f)), Is.EqualTo(50f).Within(0.01f));
            // 1 つの持ち主が 2 か所（案内の札と矢印）を取れる。
            HeadLabels.TakeSign(this, new Rect(5050f, 400f, 60f, 40f));
            HeadLabels.TakeSign(this, new Rect(5050f, 500f, 60f, 40f), 1);
            Assert.That(HeadLabels.TryTake(gauge, new Rect(5000f, 300f, 120f, 26f)), Is.True, "案内の字が動いた後も、前の場所を取ったまま");
            Assert.That(HeadLabels.TryTake(gauge, new Rect(5000f, 400f, 120f, 26f)), Is.False);
            Assert.That(HeadLabels.TryTake(gauge, new Rect(5000f, 500f, 120f, 26f)), Is.False);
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
