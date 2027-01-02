using Airerage.Core.Objects;
using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 拠点までの距離と確定したら何位か（U-6）、ミニマップ（U-7）の決め方（docs/23 T10-17）。どれも表示だけ（状態を読むだけ）。
    /// </summary>
    public class MapGuideRulesTests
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
        public void RankIfBanked_AddsTheHeldCoins_ToTheBankedOnes()
        {
            CharacterState[] states = Players(0, 0, 0, 0);
            states[0].Coins.Banked = 10;
            states[1].Coins.Banked = 30;
            states[2].Coins.Banked = 50;
            states[3].Coins.Banked = 5;
            // ほかの人の所持は数えない（確定していない）。
            states[1].Coins.Held = 99;
            Assert.That(ScoreboardHud.RankOf(states, 0), Is.EqualTo(3));
            Assert.That(ScoreboardHud.RankIfBanked(states, 0), Is.EqualTo(3), "所持がなければ今の順位のまま");
            states[0].Coins.Held = 25;
            Assert.That(ScoreboardHud.RankIfBanked(states, 0), Is.EqualTo(2), "10 + 25 = 35 で 2 位");
            states[0].Coins.Held = 40;
            Assert.That(ScoreboardHud.RankIfBanked(states, 0), Is.EqualTo(1), "50 に並ぶと 1 位（同じ数は同じ順位）");
            Assert.That(ScoreboardHud.RankOf(states, 0), Is.EqualTo(3), "今の順位は変わらない");
        }

        [Test]
        public void RankIfBanked_CountsTheChainBonus_ReceivedAtTheBank()
        {
            var states = new CharacterState[2];
            states[0].Coins.Banked = 10;
            states[0].Coins.Held = 5;
            states[1].Coins.Banked = 20;
            Assert.That(ScoreboardHud.RankIfBanked(states, 0), Is.EqualTo(2), "15 では 20 に届かない");
            Assert.That(ScoreboardHud.RankIfBanked(states, 0, null, 5), Is.EqualTo(1), "連鎖のボーナス 5 を足して 20 に並ぶ");
        }

        [Test]
        public void RankIfBanked_InTeams_AddsToTheTeamSum_AndCountsEachTeamOnce()
        {
            // 赤（1）: P1 10・P2 15、青（2）: P3 20・P4 20、緑（3）: P5 30。
            CharacterState[] states = Players(1, 1, 2, 2, 3);
            states[0].Coins.Banked = 10;
            states[1].Coins.Banked = 15;
            states[2].Coins.Banked = 20;
            states[3].Coins.Banked = 20;
            states[4].Coins.Banked = 30;
            Assert.That(ScoreboardHud.RankOf(states, 0), Is.EqualTo(3), "赤 25 は青 40・緑 30 の下");
            states[0].Coins.Held = 10;
            Assert.That(ScoreboardHud.RankIfBanked(states, 0), Is.EqualTo(2), "赤 35 は青 40 の下で、青を 1 つに数える");
            states[0].Coins.Held = 20;
            Assert.That(ScoreboardHud.RankIfBanked(states, 0), Is.EqualTo(1), "赤 45 で首位");
        }

        [Test]
        public void DistanceToRing_MeasuresToTheEdge_AndIsZeroInside()
        {
            Assert.That(BankView.DistanceToRing(new Vector2(10f, 0f), Vector2.zero, 1.7f), Is.EqualTo(8));
            Assert.That(BankView.DistanceToRing(new Vector2(0f, -40.6f), Vector2.zero, 1.7f), Is.EqualTo(39));
            Assert.That(BankView.DistanceToRing(new Vector2(1f, 1f), Vector2.zero, 1.7f), Is.EqualTo(0), "輪の中は 0");
        }

        [Test]
        public void MapSize_KeepsTheStageShape_WithinTheLimits()
        {
            // 横長（120 × 60）: 幅 230、高さ 115 は上限 112 を超えるので、比を保って幅を縮める。
            Vector2 wide = MinimapHud.MapSize(new StageBounds(-60f, -20f, 60f, 40f), 230f, 112f, 64f);
            Assert.That(wide.y, Is.EqualTo(112f).Within(1e-3f));
            Assert.That(wide.x, Is.EqualTo(224f).Within(1e-3f));
            // とても横長（200 × 40）: 高さ 46 は下限 64 まで上げる。
            Vector2 flat = MinimapHud.MapSize(new StageBounds(-100f, 0f, 100f, 40f), 230f, 112f, 64f);
            Assert.That(flat, Is.EqualTo(new Vector2(230f, 64f)));
            // 縦長（40 × 80）: 高さの上限 112 で、幅 56。
            Vector2 tall = MinimapHud.MapSize(new StageBounds(-20f, 0f, 20f, 80f), 230f, 112f, 64f);
            Assert.That(tall.x, Is.EqualTo(56f).Within(1e-3f));
        }

        [Test]
        public void ToMap_PutsTheStageCornersOnTheMapCorners()
        {
            var bounds = new StageBounds(-60f, -20f, 60f, 40f);
            var map = new Rect(16f, 16f, 224f, 112f);
            Assert.That(MinimapHud.ToMap(map, bounds, new Vector2(-60f, -20f)), Is.EqualTo(new Vector2(16f, 128f)), "左下は地図の左下（OnGUI は下が大きい）");
            Assert.That(MinimapHud.ToMap(map, bounds, new Vector2(60f, 40f)), Is.EqualTo(new Vector2(240f, 16f)), "右上は地図の右上");
            Assert.That(MinimapHud.ToMap(map, bounds, new Vector2(0f, 10f)), Is.EqualTo(new Vector2(128f, 72f)), "真ん中");
        }

        [Test]
        public void CoverOf_IsTheShareOfTheStageInView()
        {
            var bounds = new StageBounds(-60f, -20f, 60f, 40f);
            Assert.That(MinimapHud.CoverOf(Rect.MinMaxRect(-80f, -30f, 80f, 50f), bounds), Is.EqualTo(1f), "全体が映っている");
            Assert.That(MinimapHud.CoverOf(Rect.MinMaxRect(0f, -20f, 60f, 40f), bounds), Is.EqualTo(0.5f).Within(1e-5f), "右半分");
            Assert.That(MinimapHud.CoverOf(Rect.MinMaxRect(100f, 0f, 120f, 10f), bounds), Is.EqualTo(0f), "外");
        }

        [Test]
        public void InSmoke_HidesOnlyThoseInsideASmokeCloud()
        {
            var objects = new WorldObjects();
            Assert.That(MinimapHud.InSmoke(objects, new System.Numerics.Vector2(0f, 0f)), Is.False);
            objects.Add(new WorldObject { Kind = WorldObjectKind.Smoke, Owner = 1, Position = new System.Numerics.Vector2(5f, 0f), End = new System.Numerics.Vector2(3f, 0f) });
            Assert.That(MinimapHud.InSmoke(objects, new System.Numerics.Vector2(6f, 1f)), Is.True, "煙の中");
            Assert.That(MinimapHud.InSmoke(objects, new System.Numerics.Vector2(9f, 0f)), Is.False, "煙の外");
            Assert.That(MinimapHud.InSmoke(null, new System.Numerics.Vector2(5f, 0f)), Is.False);
        }

        [Test]
        public void CoinSize_GrowsWithValue_AndPicksTheLook()
        {
            // 見た目の分け方はコインの表示（CoinView）と同じ: 1 枚・3 枚・赤いコイン（20 枚）・100 枚。重いほど大きい。
            float one = MinimapHud.CoinSize(1, out CoinLook lookOne);
            float three = MinimapHud.CoinSize(3, out CoinLook lookThree);
            float red = MinimapHud.CoinSize(20, out CoinLook lookRed);
            float jackpot = MinimapHud.CoinSize(100, out CoinLook lookJackpot);
            Assert.That(one, Is.LessThan(three));
            Assert.That(three, Is.LessThan(red));
            Assert.That(red, Is.LessThan(jackpot));
            Assert.That(new[] { lookOne, lookThree, lookRed, lookJackpot },
                Is.EqualTo(new[] { CoinLook.Single, CoinLook.Triple, CoinLook.Red, CoinLook.Rainbow }));
        }
    }
}
