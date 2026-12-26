using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// メニューの演出（D-87・D-88。2026-11-07）の動きの曲線と、タイトルからの切り替えのカメラの突進の量。
    /// </summary>
    public class MenuMotionTests
    {
        [Test]
        public void Ease_StartsAtZero_EndsAtOne_AndOutBackOvershoots()
        {
            System.Func<float, float>[] curves = { UiEase.OutCubic, UiEase.InCubic, UiEase.InOutCubic, t => UiEase.OutBack(t), SlantedPlate.MoveEase };
            foreach (System.Func<float, float> curve in curves)
            {
                Assert.That(curve(0f), Is.EqualTo(0f).Within(0.0001f));
                Assert.That(curve(1f), Is.EqualTo(1f).Within(0.0001f));
                Assert.That(curve(-1f), Is.EqualTo(curve(0f)), "範囲の外を切らない");
                Assert.That(curve(2f), Is.EqualTo(curve(1f)), "範囲の外を切らない");
            }
            Assert.That(UiEase.OutCubic(0.5f), Is.GreaterThan(0.5f), "だんだん遅く止まらない");
            Assert.That(UiEase.InCubic(0.5f), Is.LessThan(0.5f), "だんだん速くならない");
            float peak = 0f;
            for (int i = 0; i <= 100; i++)
            {
                peak = System.Math.Max(peak, SlantedPlate.MoveEase(i / 100f));
            }
            Assert.That(peak, Is.GreaterThan(1.05f), "選んだ札が行きすぎてから戻らない（B2）");
        }

        /// <summary>動きの曲線（docs/29 4 章）: どれも 0 から 1 へ、行きすぎるのは Spring と OutBack だけ。</summary>
        [Test]
        public void MotionCurves_GoFromZeroToOne_AndOnlyTheSpringOvershoots()
        {
            System.Func<float, float>[] curves = { UiEase.Glide, UiEase.Sweep, UiEase.Flick, UiEase.Expo, UiEase.InQuint, UiEase.SnapOut };
            foreach (System.Func<float, float> curve in curves)
            {
                Assert.That(curve(0f), Is.EqualTo(0f).Within(0.002f), curve.Method.Name);
                Assert.That(curve(1f), Is.EqualTo(1f).Within(0.002f), curve.Method.Name);
                float before = -0.001f;
                for (int i = 0; i <= 60; i++)
                {
                    float value = curve(i / 60f);
                    Assert.That(value, Is.GreaterThanOrEqualTo(before - 0.001f), $"{curve.Method.Name} が途中で戻る");
                    Assert.That(value, Is.LessThanOrEqualTo(1.001f), $"{curve.Method.Name} が行きすぎる");
                    before = value;
                }
            }
            Assert.That(UiEase.Spring(1f, 2f, 5f), Is.EqualTo(1f).Within(0.02f), "ばねが止まらない");
            Assert.That(UiEase.Span(0.5f, 0.4f, 0.2f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(UiEase.Span(0.1f, 0.4f, 0.2f), Is.Zero, "始まる前に動いた");
        }

        /// <summary>
        /// HUD SIZE で大きくした表示の中でも、軸が動かずに拡大・回転する（HudScale.Around。GUIUtility.ScaleAroundPivot・RotateAroundPivot は、軸を画面の
        /// 座標で数えるので、拡大した中ではずれる）。
        /// </summary>
        [Test]
        public void HudScaleAround_KeepsThePivot_InsideAScaledHud()
        {
            Matrix4x4 hud = Matrix4x4.TRS(new Vector3(-300f, 40f, 0f), Quaternion.identity, new Vector3(1.5f, 1.5f, 1f));
            var pivot = new Vector2(420f, 260f);
            Matrix4x4 turned = hud * HudScale.Around(pivot, 1.8f, -30f);
            Vector3 moved = turned.MultiplyPoint3x4(pivot) - hud.MultiplyPoint3x4(pivot);
            Assert.That(moved.magnitude, Is.LessThan(0.01f), "軸がずれた");
            float along = ((Vector2)turned.MultiplyVector(Vector2.right)).magnitude;
            Assert.That(along, Is.EqualTo(1.5f * 1.8f).Within(0.001f), "大きさが違う");
        }

        /// <summary>キャラクター選択の後ろの帯（CastWall）: 替わる・決める・取り消すを覚え、画面の切り替えの写しが同じ状態になる。</summary>
        [Test]
        public void CastWall_RemembersTheChoice_AndCopiesItsState()
        {
            var root = new GameObject("CastWallTest", typeof(Canvas));
            try
            {
                CastWall wall = CastWall.Create(root.transform, 0);
                CastWall copy = CastWall.Create(root.transform, 1);
                wall.Show("STANDARD", Color.cyan);
                Assert.That(wall.ShownName, Is.EqualTo("STANDARD"));
                Assert.That(wall.Decided, Is.False);
                wall.Decide("STANDARD", Color.cyan);
                Assert.That(wall.Decided && wall.Deciding, Is.True, "決めた演出を始めない");
                wall.Show("RISK TAKER", Color.yellow);
                Assert.That(wall.ShownName, Is.EqualTo("STANDARD"), "決めた演出の途中で名前が替わった");
                copy.CopyState(wall);
                Assert.That(copy.ShownName, Is.EqualTo("STANDARD"), "写しの名前が違う");
                Assert.That(copy.Decided, Is.True, "写しが、決めた後の見た目にならない");
                wall.Release();
                Assert.That(wall.Decided, Is.False, "取り消しても決めたまま");
                wall.Show(string.Empty, Color.white);
                Assert.That(wall.ShownName, Is.Empty, "何も選んでいないのに名前が残る");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>コンボの音は、当てるたびに 5 音の音階を上がり、2 オクターブで止まる。</summary>
        [Test]
        public void ComboPitch_ClimbsTheScale_ThenStops()
        {
            Assert.That(ComboHud.Pitch(2), Is.EqualTo(1f).Within(0.0001f));
            for (int count = 3; count <= 12; count++)
            {
                Assert.That(ComboHud.Pitch(count), Is.GreaterThan(ComboHud.Pitch(count - 1)), $"{count} 回目で高くならない");
            }
            Assert.That(ComboHud.Pitch(12), Is.EqualTo(4f).Within(0.001f), "2 オクターブ上で終わらない");
            Assert.That(ComboHud.Pitch(40), Is.EqualTo(4f).Within(0.001f), "高くなりすぎる");
        }
    }
}
