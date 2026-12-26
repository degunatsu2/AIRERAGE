using Airerage.Runtime.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>試合の後の再生（FINAL BLOW・HIGHLIGHT）で、見せたい人が黒い帯の下や画面の外に入らないかを確かめる。</summary>
    public sealed class ReplayFramingTests
    {
        private const float FieldOfView = 40f;
        private const float Aspect = 16f / 9f;
        private const float Bars = 0.8f;

        [TestCase(0f, 9f)]
        [TestCase(0f, -9f)]
        [TestCase(14f, 2f)]
        [TestCase(-18f, 0f)]
        public void DistanceToFit_ShowsBothBetweenTheBars(float x, float y)
        {
            var offset = new Vector2(x, y);
            Vector2 seen = OnScreen(offset, InstantReplayView.DistanceToFit(offset, FieldOfView, Aspect));
            Assert.That(Mathf.Abs(seen.x), Is.LessThan(1f));
            Assert.That(Mathf.Abs(seen.y), Is.LessThan(Bars));
        }

        [Test]
        public void KeepInside_FollowsAFastPersonBeforeTheBarHidesThem()
        {
            var at = new Vector3(10f, 30f, 0f);
            Vector3 target = InstantReplayView.KeepInside(new Vector3(10f, 12f, 0f), at, 17f, FieldOfView, Aspect);
            Assert.That(Mathf.Abs(OnScreen(at - target, 17f).y), Is.LessThan(Bars));

            target = InstantReplayView.KeepInside(new Vector3(-30f, 30f, 0f), at, 17f, FieldOfView, Aspect);
            Assert.That(Mathf.Abs(OnScreen(at - target, 17f).x), Is.LessThan(1f));
        }

        [Test]
        public void KeepInside_LeavesTheCameraAloneWhileThePersonIsInView()
        {
            var target = new Vector3(11f, 29f, 0f);
            Assert.That(InstantReplayView.KeepInside(target, new Vector3(10f, 30f, 0f), 17f, FieldOfView, Aspect), Is.EqualTo(target));
        }

        // カメラの狙いから offset（m）離れた点の、画面の上の位置（真ん中が 0、端が ±1）。
        private static Vector2 OnScreen(Vector2 offset, float distance)
        {
            float slope = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
            return new Vector2(offset.x / (distance * slope * Aspect), offset.y / (distance * slope));
        }
    }
}
