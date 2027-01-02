using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 試合の演出（docs/23 T10-16）: V-7 大逆転（右上の札の追い抜きと首位の交代の告知）、V-8 撃破の線が近いときの画面の縁、V-9 速さの線と
    /// 風の音、V-10 ぶつかった所のひび・土ぼこり・画面の揺れと着水のしぶき。どれも状態を読むだけ。
    /// </summary>
    public sealed class MatchReactionsTests
    {
        // 状態を手で書き換える読み取り口（毎フレーム 1 ティック進んだことにする）。Locals がこの PC で操作している人。MatchActsTests も使う。
        internal sealed class ManualFeed : MonoBehaviour, ISimulationFeed, ILocalAimSource
        {
            public CharacterState[] States = new CharacterState[0];
            public MatchRules MatchRules = new MatchRules { CountdownTicks = 0, DurationTicks = 36000 };
            public int Tick = 100;
            public bool Advance = true;
            public List<int> Locals = new List<int>();
            public StageBounds? StageBounds = new StageBounds(-30f, -20f, 30f, 40f);
            public List<StageZone> ZoneList = new List<StageZone>();

            public int CharacterCount => States.Length;
            public int LocalCharacter => Locals.Count == 1 ? Locals[0] : -1;
            public CharacterState GetState(int index) => States[index];
            public CharacterConfig GetConfig(int index) => new CharacterConfig();
            public CharacterConfigAsset CharacterOf(int index) => null;
            public string LabelOf(int index) => $"CPU{index + 1}";
            public Color ColorOf(int index) => Color.white;
            public int CurrentTick => Tick;
            public MatchRules Rules => MatchRules;
            public MatchState Match => MatchState.None;
            public CoinField CoinList;
            public CoinField Coins => CoinList;
            public Airerage.Core.Objects.WorldObjects Objects => null;
            public IReadOnlyList<StagePlatform> Platforms => null;
            public IReadOnlyList<StageTrap> Traps => null;
            public StageState Stage => null;
            public IReadOnlyList<StageZone> Zones => ZoneList;
            public IReadOnlyList<StageZone> ActiveZones => ZoneList;
            public bool TryGetClone(int index, out CharacterState clone)
            {
                clone = default;
                return false;
            }
            public PlayerStats StatsOf(int index) => default;
            public IReadOnlyList<CoinSpawnPoint> CoinSpawns => new CoinSpawnPoint[0];
            public IReadOnlyList<BankSpot> BankSpots => new BankSpot[0];
            public event Action Ticked;

            public bool TryPeekAim(int index, out System.Numerics.Vector2 aim)
            {
                aim = default;
                return Locals.Contains(index);
            }

            public bool TryGetTargetCursor(int index, out System.Numerics.Vector2 cursor)
            {
                cursor = default;
                return false;
            }

            public ICollisionQuery Collision => null;
            public StageBounds? Bounds => StageBounds;

            private void Update()
            {
                if (Advance)
                {
                    Tick++;
                    Ticked?.Invoke();
                }
            }
        }

        private static void Set(object target, string field, object value)
        {
            FieldInfo info = target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(info, Is.Not.Null, $"{target.GetType().Name}.{field} がない");
            info.SetValue(target, value);
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private static IEnumerator Seconds(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Scoreboard_Overtake_LiftsThePasser_AndMarksThoseItPassed()
        {
            var root = new GameObject("OvertakeTest");
            root.SetActive(false);
            var feed = root.AddComponent<ManualFeed>();
            feed.States = new CharacterState[4];
            var board = root.AddComponent<ScoreboardHud>();
            Set(board, "_source", feed);
            root.SetActive(true);
            try
            {
                feed.States[0].Coins.Banked = 80;
                feed.States[1].Coins.Banked = 50;
                feed.States[2].Coins.Banked = 30;
                feed.States[3].Coins.Banked = 10;
                yield return Frames(2);
                Assert.That(board.Overtakes, Is.Zero, "前提: まだだれも抜いていない");

                // 4 位の CPU4 が拠点で 50 枚を確定して、CPU2 と CPU3 を抜いた（CPU1 にはまだ届かない）。
                feed.States[3].Coins.Banked = 60;
                yield return null;
                Assert.That(board.Overtakes, Is.EqualTo(1));
                Assert.That(board.IsOvertaking(3), Is.True, "抜いた札が強調されない");
                Assert.That(board.OvertakeJumpOf(3), Is.EqualTo(2), "抜いた数が違う");
                Assert.That(board.IsOvertaken(1) && board.IsOvertaken(2), Is.True, "抜かれた札が赤くならない");
                Assert.That(board.IsOvertaken(0), Is.False, "抜かれていない首位が赤くなった");

                // 並んだだけでは抜いたことにしない（CPU3 が CPU2 と同じ 50 枚に）。
                feed.States[2].Coins.Banked = 50;
                yield return null;
                Assert.That(board.Overtakes, Is.EqualTo(1), "並んだだけで抜いたことになった");

                // 強調は時間で終わる。
                yield return Seconds(1.8f);
                Assert.That(board.IsOvertaking(3), Is.False, "強調が終わらない");
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator Notices_LeadChange_ShowsTheNewLeader_AndComebackFromThirdOrWorse()
        {
            var root = new GameObject("LeadChangeTest");
            root.SetActive(false);
            var feed = root.AddComponent<ManualFeed>();
            feed.States = new CharacterState[4];
            var notices = root.AddComponent<NoticeHud>();
            Set(notices, "_source", feed);
            root.SetActive(true);
            try
            {
                // 初めての首位は知らせない。
                feed.States[0].Coins.Banked = 10;
                yield return Frames(2);
                Assert.That(notices.LeadChanges, Is.Zero, "初めての首位を知らせた");

                // 2 位の CPU2 が首位に。
                feed.States[1].Coins.Banked = 20;
                yield return null;
                Assert.That(notices.LeadChanges, Is.EqualTo(1));
                Assert.That(notices.ChipTitles, Has.Member("CPU2 TAKES THE LEAD"));

                // すぐに 3 位以下の CPU4 が首位に（大逆転）。札は足さずに見出しを変える。
                feed.States[3].Coins.Banked = 30;
                yield return null;
                Assert.That(notices.LeadChanges, Is.EqualTo(2));
                Assert.That(notices.Comebacks, Is.EqualTo(1), "3 位以下からの首位なのに COMEBACK にならない");
                Assert.That(notices.ChipTitles, Has.Member("COMEBACK! CPU4"));
                Assert.That(notices.ChipTitles, Has.No.Member("CPU2 TAKES THE LEAD"), "抜きつ抜かれつで札が積み重なった");

                // 首位に並んだだけでは知らせない。
                feed.States[0].Coins.Banked = 30;
                yield return null;
                Assert.That(notices.LeadChanges, Is.EqualTo(2), "並んだだけで知らせた");
                // 並んでいた前の首位が抜け出しても、首位は替わっていない。
                feed.States[3].Coins.Banked = 35;
                yield return null;
                Assert.That(notices.LeadChanges, Is.EqualTo(2), "同じ人が抜け出しただけで知らせた");
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator Notices_LeadChange_IsNotShownInMissionSurvival()
        {
            var root = new GameObject("LeadChangeMissionTest");
            root.SetActive(false);
            var feed = root.AddComponent<ManualFeed>();
            feed.States = new CharacterState[3];
            feed.MatchRules = new MatchRules { CountdownTicks = 0, DurationTicks = 36000, Game = MatchGame.Missions };
            var notices = root.AddComponent<NoticeHud>();
            Set(notices, "_source", feed);
            root.SetActive(true);
            try
            {
                feed.States[0].Mission.Points = 1;
                yield return Frames(2);
                feed.States[1].Mission.Points = 2;
                yield return null;
                Assert.That(notices.LeadChanges, Is.Zero, "ミッションサバイバルで首位の交代を知らせた");
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator ScreenEdges_TurnRedNearTheKillLine_OnlyForThisPcsPlayers()
        {
            var root = new GameObject("DangerEdgeTest");
            root.SetActive(false);
            var feed = root.AddComponent<ManualFeed>();
            feed.States = new CharacterState[2];
            feed.MatchRules = null;
            feed.Locals.Add(0);
            var fx = root.AddComponent<MatchScreenFx>();
            Set(fx, "_source", feed);
            root.SetActive(true);
            try
            {
                // 自分は左の撃破の線の 1m 手前。CPU は右の線のすぐ手前（CPU の危なさは出さない）。
                feed.States[0].Position = new System.Numerics.Vector3(-29f, 0f, 0f);
                feed.States[1].Position = new System.Numerics.Vector3(29.5f, 0f, 0f);
                yield return Seconds(0.3f);
                Assert.That(fx.DangerOf(MatchScreenFx.Side.Left), Is.GreaterThan(0.8f), "撃破の線の近くなのに左の縁が赤くならない");
                Assert.That(fx.DangerOf(MatchScreenFx.Side.Right), Is.Zero, "CPU の危なさで右の縁が赤くなった");

                // 真ん中へ戻ると消える。
                feed.States[0].Position = new System.Numerics.Vector3(0f, 10f, 0f);
                yield return Seconds(0.6f);
                Assert.That(fx.DangerOf(MatchScreenFx.Side.Left), Is.Zero, "離れても赤いまま");

                // 遠くても（下の線まで 20m）、このままでは越えそうな速さで落ちていれば染める。
                feed.States[0].Position = new System.Numerics.Vector3(0f, 0f, 0f);
                feed.States[0].Velocity = new System.Numerics.Vector3(0f, -60f, 0f);
                yield return Seconds(0.3f);
                Assert.That(fx.DangerOf(MatchScreenFx.Side.Bottom), Is.GreaterThan(0.3f), "速く落ちているのに下の縁が赤くならない");

                // 一時停止（ティックが止まる）の間は出さない。
                feed.Advance = false;
                yield return Seconds(0.8f);
                Assert.That(fx.DangerOf(MatchScreenFx.Side.Bottom), Is.Zero, "一時停止の間も赤い");
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator SpeedLines_AndWind_GrowWithSpeed_AndFollowTheShakeSetting()
        {
            var root = new GameObject("SpeedLinesTest");
            root.SetActive(false);
            var feed = root.AddComponent<ManualFeed>();
            feed.States = new CharacterState[2];
            feed.MatchRules = null;
            feed.Locals.Add(0);
            var audio = root.AddComponent<GameAudio>();
            Set(audio, "_playBgmOnStart", false);
            var fx = root.AddComponent<MatchScreenFx>();
            Set(fx, "_source", feed);
            Set(fx, "_audio", audio);
            root.SetActive(true);
            try
            {
                yield return Seconds(0.3f);
                Assert.That(fx.LinesSpawned, Is.Zero, "止まっているのに速さの線が出た");
                Assert.That(fx.WindVolume, Is.Zero);

                feed.States[0].Velocity = new System.Numerics.Vector3(38f, 4f, 0f);
                yield return Seconds(0.6f);
                Assert.That(fx.Speed01, Is.GreaterThan(0.9f));
                Assert.That(fx.LinesSpawned, Is.GreaterThan(5), "速いのに速さの線が出ない");
                Assert.That(fx.WindVolume, Is.GreaterThan(0.05f), "速いのに風の音が鳴らない");

                // 揺れの設定を 0 にすると、線は出さない（風の音は鳴る）。
                new AccessibilitySettings { Shake = 0 }.Save();
                int before = fx.LinesSpawned;
                yield return Seconds(0.4f);
                Assert.That(fx.LinesSpawned, Is.EqualTo(before), "揺れの設定が 0 なのに速さの線が出た");
                Assert.That(fx.WindVolume, Is.GreaterThan(0.05f));
                AccessibilitySettings.DeleteSaved();

                // ローカル対戦で何人も操作しているときは出さない（だれの速さか分からない）。
                feed.Locals.Add(1);
                feed.States[1].Velocity = new System.Numerics.Vector3(-38f, 0f, 0f);
                before = fx.LinesSpawned;
                yield return Seconds(0.6f);
                Assert.That(fx.LinesSpawned, Is.EqualTo(before), "何人も操作しているのに速さの線が出た");
                Assert.That(fx.Speed01, Is.LessThan(0.2f));
            }
            finally
            {
                AccessibilitySettings.DeleteSaved();
                Object.Destroy(root);
            }
        }

        private static ImpactReactionView CreateReactions(GameObject root, ManualFeed feed)
        {
            var view = root.AddComponent<ImpactReactionView>();
            Set(view, "_source", feed);
            var sprite = new GameObject("ImpactSpriteTemplate").AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(root.transform, false);
            sprite.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            Set(view, "_spriteTemplate", sprite);
            return view;
        }

        [UnityTest]
        public IEnumerator ImpactReactions_BounceOnTheFloor_CracksTheFrontFace_RaisesDust_AndShakes()
        {
            // 床（上の面 y = 0、手前の面 z = -2）と、左の壁（右の面 x = X - 10）。前のテストのステージが残っていても重ならないように、遠くに置く。
            const float X = 1000f;
            var floor = new GameObject("TestFloor").AddComponent<BoxCollider>();
            floor.transform.position = new Vector3(X, -0.5f, 0f);
            floor.transform.localScale = new Vector3(20f, 1f, 4f);
            var wall = new GameObject("TestWall").AddComponent<BoxCollider>();
            wall.transform.position = new Vector3(X - 11f, 6f, 0f);
            wall.transform.localScale = new Vector3(2f, 12f, 4f);
            var root = new GameObject("ImpactReactionTest");
            root.SetActive(false);
            var feed = root.AddComponent<ManualFeed>();
            feed.States = new CharacterState[2];
            feed.Locals.Add(0);
            ImpactReactionView view = CreateReactions(root, feed);
            root.SetActive(true);
            try
            {
                // 吹き飛んで床へ落ちてくる。
                feed.States[0].Position = new System.Numerics.Vector3(X + 3f, 1.4f, 0f);
                feed.States[0].Velocity = new System.Numerics.Vector3(2f, -24f, 0f);
                yield return Frames(2);
                Assert.That(view.CracksMade, Is.Zero);

                // 床で跳ね返った。
                feed.States[0].Position = new System.Numerics.Vector3(X + 3.03f, 1.1f, 0f);
                feed.States[0].Velocity = new System.Numerics.Vector3(2f, 14f, 0f);
                feed.States[0].Combat.BounceCount = 1;
                yield return null;
                Assert.That(view.CracksMade, Is.EqualTo(1), "床で跳ね返ったのにひびが入らない");
                Assert.That(view.LastCrackNormal, Is.EqualTo(Vector2.up));
                Assert.That(view.LastCrackPoint.y, Is.EqualTo(0f).Within(1e-4f), "ひびが床の上の縁にない");
                Assert.That(view.LastCrackPoint.z, Is.LessThan(-2f), "ひびが手前の面より奥にある");
                Assert.That(view.LastCrackPoint.z, Is.GreaterThan(-2.2f), "ひびが手前の面から離れすぎ");
                Assert.That(view.ActiveParticles, Is.GreaterThan(5), "土ぼこりとかけらが出ない");
                yield return null;
                Assert.That(ScreenShockwaves.SubmittedJitter, Is.GreaterThan(0f), "画面が揺れない");

                // 左の壁で跳ね返った（CPU。揺れは弱い）。
                feed.States[1].Position = new System.Numerics.Vector3(X - 9.4f, 5f, 0f);
                feed.States[1].Velocity = new System.Numerics.Vector3(-26f, 3f, 0f);
                yield return null;
                feed.States[1].Velocity = new System.Numerics.Vector3(15f, 3f, 0f);
                feed.States[1].Combat.BounceCount = 1;
                yield return null;
                Assert.That(view.CracksMade, Is.EqualTo(2), "壁で跳ね返ったのにひびが入らない");
                Assert.That(view.LastCrackNormal, Is.EqualTo(Vector2.right));
                Assert.That(view.LastCrackPoint.x, Is.EqualTo(X - 10f).Within(1e-3f), "ひびが壁の縁にない");

                // 地形の箱のない所（動く足場など）では、ひびは入れず土ぼこりだけ。
                feed.States[0].Position = new System.Numerics.Vector3(X + 3f, 20f, 0f);
                feed.States[0].Velocity = new System.Numerics.Vector3(0f, -20f, 0f);
                yield return null;
                feed.States[0].Velocity = new System.Numerics.Vector3(0f, 12f, 0f);
                feed.States[0].Combat.BounceCount = 2;
                yield return null;
                Assert.That(view.BouncesShown, Is.EqualTo(3));
                Assert.That(view.CracksMade, Is.EqualTo(2), "地形のない所にひびが入った");

                // ひびは数秒で消える。
                yield return Seconds(3f);
                Assert.That(view.ActiveCracks, Is.Zero, "ひびが消えない");
                Assert.That(view.ActiveParticles, Is.Zero, "粒が残る");
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(floor.gameObject);
                Object.Destroy(wall.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator ImpactReactions_WaterEntry_SplashesAtTheSurface_AndTickJumpsShowNothing()
        {
            var root = new GameObject("SplashTest");
            root.SetActive(false);
            var feed = root.AddComponent<ManualFeed>();
            feed.States = new CharacterState[1];
            feed.ZoneList.Add(new StageZone(StageZoneKind.Water, -10f, -8f, 10f, -1f, System.Numerics.Vector2.Zero, 5f, 30f));
            ImpactReactionView view = CreateReactions(root, feed);
            root.SetActive(true);
            try
            {
                feed.States[0].Position = new System.Numerics.Vector3(2f, 0.5f, 0f);
                feed.States[0].Velocity = new System.Numerics.Vector3(0f, -22f, 0f);
                yield return Frames(2);
                // 水面（y = -1）の下へ入った。
                feed.States[0].Position = new System.Numerics.Vector3(2f, -1.3f, 0f);
                feed.States[0].Combat.SplashCount = 1;
                yield return null;
                Assert.That(view.SplashesShown, Is.EqualTo(1), "水に入ったのにしぶきが出ない");
                Assert.That(view.LastSplashSurface, Is.EqualTo(-1f).Within(1e-4f), "しぶきが水面にない");
                Assert.That(view.ActiveParticles, Is.GreaterThan(10), "水滴と泡が出ない");

                // リプレイで遠くへ飛んだ（ティックがとんだ）ときは、増えた数を出来事と見なさない。
                feed.Tick += 600;
                feed.States[0].Combat.SplashCount = 5;
                feed.States[0].Combat.BounceCount = 3;
                yield return Frames(2);
                Assert.That(view.SplashesShown, Is.EqualTo(1), "ティックがとんだのにしぶきを出した");
                Assert.That(view.BouncesShown, Is.Zero, "ティックがとんだのに跳ね返りを出した");
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator ScreenShockwaves_Kick_ShakesBriefly_AndFollowsTheShakeSetting()
        {
            ScreenShockwaves.Kick(1f);
            yield return null;
            yield return null;
            Assert.That(ScreenShockwaves.SubmittedJitter, Is.GreaterThan(0f), "揺れない");
            yield return Seconds(0.35f);
            Assert.That(ScreenShockwaves.SubmittedJitter, Is.Zero, "揺れが止まらない");

            new AccessibilitySettings { Shake = 0 }.Save();
            try
            {
                ScreenShockwaves.Kick(1f);
                yield return null;
                yield return null;
                Assert.That(ScreenShockwaves.SubmittedJitter, Is.Zero, "揺れの設定が 0 なのに揺れた");
            }
            finally
            {
                AccessibilitySettings.DeleteSaved();
            }
        }
    }
}
