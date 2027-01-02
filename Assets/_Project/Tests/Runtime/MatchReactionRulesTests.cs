using System.Collections.Generic;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 試合の演出の決め方（docs/23 T10-16）: V-7 順位で抜いた数と首位、V-8 撃破の線の危なさ、V-9 速さの強さ、V-10 ぶつかった面。
    /// どれも表示だけ（状態を読むだけ）。
    /// </summary>
    public class MatchReactionRulesTests
    {
        private static CharacterState[] Players(params int[] teams)
        {
            var states = new CharacterState[teams.Length];
            for (int i = 0; i < teams.Length; i++)
            {
                states[i].Combat.Team = (byte)teams[i];
            }
            return states;
        }

        [Test]
        public void Passed_CountsOnlyThoseWhoWereAheadAndAreNowBehind()
        {
            CharacterState[] states = Players(0, 0, 0, 0);
            // 4 位の P4 が、P2 と P3 を抜いた（P1 にはまだ届かない）。
            Assert.That(ScoreboardHud.Passed(states, new[] { 80, 50, 30, 10 }, new[] { 80, 50, 30, 60 }, 3), Is.EqualTo(2));
            // 並んだだけでは抜いたことにしない。
            Assert.That(ScoreboardHud.Passed(states, new[] { 80, 50, 30, 10 }, new[] { 80, 50, 30, 50 }, 3), Is.EqualTo(1));
            // 前から自分より下の人は数えない。
            Assert.That(ScoreboardHud.Passed(states, new[] { 10, 5, 0, 0 }, new[] { 10, 5, 0, 20 }, 0), Is.EqualTo(0));
        }

        [Test]
        public void Passed_CountsATeamOnce_AndNeverItsOwnTeam()
        {
            // チーム対戦（点数はチームの合計）: 赤（P1・P2）が 40、青（P3・P4）が 30。青が 50 になって赤を抜いた。
            CharacterState[] states = Players(1, 1, 2, 2);
            Assert.That(ScoreboardHud.Passed(states, new[] { 40, 40, 30, 30 }, new[] { 40, 40, 50, 50 }, 2), Is.EqualTo(1), "同じチームの 2 人を 2 つに数えた");
            Assert.That(ScoreboardHud.Passed(states, new[] { 40, 40, 30, 30 }, new[] { 40, 40, 50, 50 }, 3), Is.EqualTo(1));
        }

        [Test]
        public void LeaderKey_IsTheOnlyTopScorer_OrNoneWhenTiedOrEmpty()
        {
            CharacterState[] states = Players(0, 0, 0);
            Assert.That(NoticeHud.LeaderKey(states, new[] { 0, 0, 0 }), Is.EqualTo(-1), "だれも点数がないのに首位がいる");
            Assert.That(NoticeHud.LeaderKey(states, new[] { 5, 9, 2 }), Is.EqualTo(1));
            Assert.That(NoticeHud.LeaderKey(states, new[] { 9, 9, 2 }), Is.EqualTo(-1), "同点なのに首位が決まった");
            // チーム対戦は、同じチームの人の点数が同じでも 1 つのチーム。
            CharacterState[] teams = Players(1, 1, 2);
            Assert.That(NoticeHud.LeaderKey(teams, new[] { 9, 9, 4 }), Is.EqualTo(1001));
            Assert.That(NoticeHud.RankOfKey(teams, new[] { 9, 9, 4 }, 1002), Is.EqualTo(2), "同じチームの 2 人を 2 つに数えた");
            Assert.That(NoticeHud.RankOfKey(states, new[] { 9, 7, 2 }, 2), Is.EqualTo(3));
        }

        [Test]
        public void Danger_GrowsNearTheLine_AndWhenAboutToCrossIt()
        {
            Assert.That(MatchScreenFx.Danger(20f, 0f, 9f, 0.7f), Is.EqualTo(0f), "遠いのに危ない");
            Assert.That(MatchScreenFx.Danger(0f, 0f, 9f, 0.7f), Is.EqualTo(1f), "線の上なのに危なくない");
            float near = MatchScreenFx.Danger(3f, 0f, 9f, 0.7f);
            float nearer = MatchScreenFx.Danger(1f, 0f, 9f, 0.7f);
            Assert.That(nearer, Is.GreaterThan(near));
            // 遠くても、このままの速さで 0.7 秒以内に越えそうなら危ない（15m を 40 m/s で約 0.38 秒）。
            Assert.That(MatchScreenFx.Danger(15f, 40f, 9f, 0.7f), Is.GreaterThan(0.3f));
            Assert.That(MatchScreenFx.Danger(15f, -40f, 9f, 0.7f), Is.EqualTo(0f), "離れていくのに危ない");

            var bounds = new StageBounds(-30f, -20f, 30f, 40f);
            Assert.That(MatchScreenFx.DangerAt(MatchScreenFx.Side.Left, new Vector2(-29f, 0f), Vector2.zero, bounds, 9f, 0.7f), Is.GreaterThan(0.9f));
            Assert.That(MatchScreenFx.DangerAt(MatchScreenFx.Side.Right, new Vector2(-29f, 0f), Vector2.zero, bounds, 9f, 0.7f), Is.EqualTo(0f));
            Assert.That(MatchScreenFx.DangerAt(MatchScreenFx.Side.Bottom, new Vector2(0f, -18f), Vector2.zero, bounds, 9f, 0.7f), Is.GreaterThan(0.8f));
            Assert.That(MatchScreenFx.DangerAt(MatchScreenFx.Side.Top, new Vector2(0f, 10f), new Vector2(0f, 50f), bounds, 9f, 0.7f), Is.GreaterThan(0.1f));
        }

        [Test]
        public void SpeedStrength_StartsAboveTheOldCaps_AndIsFullNearTheTopSpeed()
        {
            Assert.That(MatchScreenFx.SpeedStrength(20f, 24f, 36f), Is.EqualTo(0f), "前の落下の上限の速さで線が出る");
            Assert.That(MatchScreenFx.SpeedStrength(30f, 24f, 36f), Is.InRange(0.3f, 0.7f));
            Assert.That(MatchScreenFx.SpeedStrength(40f, 24f, 36f), Is.EqualTo(1f));
        }

        [Test]
        public void SurfaceOf_ReadsTheFlippedVelocity()
        {
            Assert.That(ImpactReactionView.SurfaceOf(new Vector2(3f, -20f), new Vector2(3f, 12f)), Is.EqualTo(ImpactReactionView.Surface.Floor));
            Assert.That(ImpactReactionView.SurfaceOf(new Vector2(0f, 18f), new Vector2(0f, -10f)), Is.EqualTo(ImpactReactionView.Surface.Ceiling));
            Assert.That(ImpactReactionView.SurfaceOf(new Vector2(-25f, 2f), new Vector2(15f, 2f)), Is.EqualTo(ImpactReactionView.Surface.LeftWall));
            Assert.That(ImpactReactionView.SurfaceOf(new Vector2(25f, 2f), new Vector2(-15f, 2f)), Is.EqualTo(ImpactReactionView.Surface.RightWall));
            // 両方が逆になったら速かった向き。
            Assert.That(ImpactReactionView.SurfaceOf(new Vector2(-12f, -30f), new Vector2(7f, 18f)), Is.EqualTo(ImpactReactionView.Surface.Floor));
            Assert.That(ImpactReactionView.NormalOf(ImpactReactionView.Surface.LeftWall), Is.EqualTo(Vector2.right));
        }

        [Test]
        public void TryFindFace_PicksTheNearestMatchingFace()
        {
            var boxes = new List<Bounds>
            {
                new Bounds(new Vector3(0f, -0.5f, 0f), new Vector3(20f, 1f, 4f)), // 床（上の面 y = 0）
                new Bounds(new Vector3(-11f, 5f, 0f), new Vector3(2f, 12f, 4f)), // 左の壁（右の面 x = -10）
            };
            Assert.That(ImpactReactionView.TryFindFace(boxes, ImpactReactionView.Surface.Floor, new Vector2(3f, 0.1f), 0.9f, out Bounds floor), Is.True);
            Assert.That(floor.max.y, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(ImpactReactionView.TryFindFace(boxes, ImpactReactionView.Surface.LeftWall, new Vector2(-9.7f, 4f), 0.9f, out Bounds wall), Is.True);
            Assert.That(wall.max.x, Is.EqualTo(-10f).Within(1e-5f));
            Assert.That(ImpactReactionView.TryFindFace(boxes, ImpactReactionView.Surface.Floor, new Vector2(3f, 6f), 0.9f, out _), Is.False, "宙で床を見つけた");
            Assert.That(ImpactReactionView.TryFindFace(boxes, ImpactReactionView.Surface.Ceiling, new Vector2(3f, -1f), 0.9f, out _), Is.True, "箱の下の面を天井として見つけられない");
        }

        [Test]
        public void SpeedWind_LoopsWithoutASeam()
        {
            // 継ぎ目なく繰り返す（終わりから頭へのとびが、となりあう標本の差と同じくらい）。
            float[] wind = ProceduralAudio.Synthesize(SoundId.SpeedWind);
            Assert.That(wind.Length, Is.EqualTo(Mathf.RoundToInt(ProceduralAudio.WindLoopSeconds * ProceduralAudio.SeSampleRate)).Within(2));
            float typical = 0f;
            for (int i = 1; i < wind.Length; i++)
            {
                typical += Mathf.Abs(wind[i] - wind[i - 1]);
            }
            typical /= wind.Length - 1;
            float seam = Mathf.Abs(wind[0] - wind[wind.Length - 1]);
            Assert.That(seam, Is.LessThan(typical * 6f), "ループの継ぎ目でとぶ");
        }
    }
}
