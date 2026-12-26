using System.Collections;
using System.Linq;
using System.Reflection;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI.Shapes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 試合の中の図形の演出（docs/15 6.80。BattleActs・AppearSignal・HeadLabels）: 出来事を見つけて 1 回ずつ出すか、命中の絵がヒットストップの間は溜めて
    /// 動き出した瞬間に解放するか、画面いっぱいの絵を続けて出さないか（光の点滅）、操作している人の出来事だけに出すか。
    /// </summary>
    public sealed class MatchActsTests
    {
        // 部品をそろえた場面。
        private sealed class Stage
        {
            public GameObject Root;
            public MatchReactionsTests.ManualFeed Feed;
            public GameAudio Audio;
            public MatchScreenFx Fx;
            public BattleActs Battle => Fx.Battle;
        }

        private static void Set(object target, string field, object value)
        {
            FieldInfo info = target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(info, Is.Not.Null, $"{target.GetType().Name}.{field} がない");
            info.SetValue(target, value);
        }

        private static IEnumerator Seconds(float seconds)
        {
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < seconds)
            {
                yield return null;
            }
        }

        // 2 人（0 番がこの PC の人）が、ステージの真ん中に 2m 離れて立つ。
        private static Stage Build()
        {
            var stage = new Stage { Root = new GameObject("BattleActsTest") };
            stage.Root.SetActive(false);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.SetParent(stage.Root.transform, false);
            camera.transform.position = new Vector3(0f, 5f, -40f);
            stage.Feed = stage.Root.AddComponent<MatchReactionsTests.ManualFeed>();
            stage.Feed.States = new CharacterState[2];
            stage.Feed.States[1].Position = new System.Numerics.Vector3(2f, 0f, 0f);
            stage.Feed.Locals.Add(0);
            stage.Audio = stage.Root.AddComponent<GameAudio>();
            Set(stage.Audio, "_playBgmOnStart", false);
            stage.Fx = stage.Root.AddComponent<MatchScreenFx>();
            Set(stage.Fx, "_source", stage.Feed);
            Set(stage.Fx, "_audio", stage.Audio);
            Set(stage.Fx, "_camera", camera);
            stage.Root.SetActive(true);
            return stage;
        }

        // 0 番が 1 番に当てた（速さ speed で右上へ飛ぶ。ヒットストップ stop ティック）。
        private static void Strike(Stage stage, float speed, int stop)
        {
            ref CharacterState victim = ref stage.Feed.States[1];
            victim.Action.Kind = ActionKind.Hitstun;
            victim.Combat.HasLastAttacker = true;
            victim.Combat.LastAttacker = 0;
            victim.Combat.LastDamagedTick = stage.Feed.Tick + 1;
            victim.Combat.HitstopTicksLeft = stop;
            victim.Velocity = new System.Numerics.Vector3(speed * 0.8f, speed * 0.6f, 0f);
        }

        [UnityTest]
        public IEnumerator Hit_IsHeldDuringTheHitstop_ThenReleased_WithTheLaunchSound()
        {
            Stage stage = Build();
            try
            {
                yield return Seconds(0.1f);
                Assert.That(stage.Battle.Hits, Is.Zero, "前提: まだ当たっていない");
                Strike(stage, 26f, 14);
                yield return null;
                yield return null;
                Assert.That(stage.Battle.Hits, Is.EqualTo(1), "命中の絵が出ない（または 2 回出た）");
                Assert.That(stage.Audio.History.Contains(SoundId.Launch), Is.False, "止まっている間に吹き飛び始めの音が鳴った");
                // 命中の絵は、キャラクターのすぐ後ろの層に描く（手前に描くと、どちらのキャラクターも見えなくなる）。
                Assert.That(stage.Root.GetComponentInChildren<ActBackdrop>().VertexCount, Is.GreaterThan(0), "命中の絵がキャラクターの後ろの層にない");

                // 止まっている間は、解放の長さ（HitAct.Release）を過ぎても残る（溜め）。
                yield return Seconds(HitAct.Release + 0.15f);
                Assert.That(stage.Battle.Active, Is.EqualTo(1), "止まっている間に絵が消えた");

                stage.Feed.States[1].Combat.HitstopTicksLeft = 0;
                yield return null;
                yield return null;
                Assert.That(stage.Audio.History.Contains(SoundId.Launch), Is.True, "強い命中の吹き飛び始めの音が鳴らない");
                yield return Seconds(HitAct.Release + 0.1f);
                Assert.That(stage.Battle.Active, Is.Zero, "動き出しても絵が消えない");
                Assert.That(stage.Battle.Hits, Is.EqualTo(1));

                // 弱い命中は、絵だけ（吹き飛び始めの音はない）。
                int launches = CountOf(stage.Audio, SoundId.Launch);
                Strike(stage, 9f, 0);
                yield return Seconds(0.1f);
                Assert.That(stage.Battle.Hits, Is.EqualTo(2));
                Assert.That(CountOf(stage.Audio, SoundId.Launch), Is.EqualTo(launches), "弱い命中でも吹き飛び始めの音が鳴った");
            }
            finally
            {
                Object.Destroy(stage.Root);
            }
        }

        // 後ろの層より手前に描くのは、キャラクターの不透明の部品だけ（透明の光は、いつも後から描かれる）。
        [Test]
        public void Backdrop_PutsOnlyOpaquePartsInFront()
        {
            var root = new GameObject("Parts");
            try
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                Renderer opaque = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
                Renderer glow = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
                opaque.transform.SetParent(root.transform, false);
                glow.transform.SetParent(root.transform, false);
                opaque.sharedMaterial = new Material(shader) { renderQueue = 2000 };
                glow.sharedMaterial = new Material(shader) { renderQueue = 3000 };
                ActBackdrop.PutInFront(root.GetComponentsInChildren<Renderer>());
                Assert.That(opaque.sortingOrder, Is.EqualTo(ActBackdrop.CharacterOrder), "キャラクターが命中の絵の後ろになる");
                Assert.That(glow.sortingOrder, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator Guard_ShowsNoHit_AndJustGuardShowsTheParry()
        {
            Stage stage = Build();
            try
            {
                yield return Seconds(0.1f);
                // ガードした（のけぞりと同じ状態でも、ガードの数が増えていれば命中ではない）。
                Strike(stage, 10f, 6);
                stage.Feed.States[1].Combat.GuardedCount++;
                yield return Seconds(0.05f);
                Assert.That(stage.Battle.Hits, Is.Zero, "ガードしたのに命中の絵が出た");

                stage.Feed.States[0].Combat.JustGuardCount++;
                yield return Seconds(0.05f);
                Assert.That(stage.Battle.Parries, Is.EqualTo(1), "ジャストガードの絵が出ない");
                yield return Seconds(HitAct.ParrySeconds + 0.1f);
                Assert.That(stage.Battle.Active, Is.Zero, "ジャストガードの絵が消えない");

                // 透明の人に当たっても、居場所が分かる絵は出さない。
                stage.Feed.States[1].Combat.InvisibleTicksLeft = 100;
                Strike(stage, 20f, 6);
                yield return Seconds(0.05f);
                Assert.That(stage.Battle.Hits, Is.Zero, "透明の人の居場所が、命中の絵で分かる");
            }
            finally
            {
                Object.Destroy(stage.Root);
            }
        }

        [UnityTest]
        public IEnumerator Knockout_FillsTheScreen_OnlyForThisPcsPlayer_AndNotTooOften()
        {
            Stage stage = Build();
            try
            {
                yield return Seconds(0.1f);
                // 操作している人が受けた FATAL → すぐ後の撃破 → もう一度の FATAL。
                Strike(stage, 38f, 10);
                stage.Feed.States[1].Combat.FatalHitCount++;
                yield return Seconds(0.05f);
                Assert.That(stage.Battle.FatalPictures, Is.EqualTo(1), "FATAL の絵が出ない");

                stage.Feed.States[1].Combat.HitstopTicksLeft = 0;
                stage.Feed.States[1].Position = new System.Numerics.Vector3(29f, 4f, 0f);
                yield return Seconds(0.5f);
                stage.Feed.States[1].Combat.Falls++;
                stage.Feed.States[1].Combat.RespawnTicksLeft = 60;
                yield return Seconds(0.05f);
                Assert.That(stage.Battle.Played, Is.EqualTo(1), "撃破の演出が出ない");
                Assert.That(stage.Battle.PlayedFull, Is.EqualTo(1), "自分が撃破したのに、画面いっぱいの絵が出ない");

                // 続けて起きた FATAL・撃破では、画面いっぱいの絵を出さない（1 秒に 3 回を超えて点滅させない）。
                stage.Feed.States[0].Combat.FatalHitCount++;
                stage.Feed.States[0].Combat.Falls++;
                yield return Seconds(0.05f);
                Assert.That(stage.Battle.FatalPictures, Is.EqualTo(1), "撃破のすぐ後に、また画面いっぱいの絵が出た");
                Assert.That(stage.Battle.Played, Is.EqualTo(2), "柱の演出は、2 人目にも出す");
                Assert.That(stage.Battle.PlayedFull, Is.EqualTo(1), "続けて画面いっぱいの絵が出た");

                // 復帰: 光の柱と音。
                stage.Feed.States[1].Combat.RespawnTicksLeft = 0;
                stage.Feed.States[1].Position = new System.Numerics.Vector3(2f, 0f, 0f);
                yield return Seconds(0.05f);
                Assert.That(stage.Battle.Returns, Is.EqualTo(1), "復帰の演出が出ない");
                Assert.That(stage.Audio.History.Contains(SoundId.Respawn), Is.True, "復帰の音が鳴らない");
                yield return Seconds(KnockoutAct.Seconds + 0.1f);
                Assert.That(stage.Battle.Active, Is.Zero, "演出が終わっても残っている");

                // 1 台を何人かで使うとき・CPU どうしの撃破では、柱だけ。
                yield return Seconds(0.4f);
                stage.Feed.Locals.Add(1);
                stage.Feed.States[1].Combat.Falls++;
                yield return Seconds(0.05f);
                Assert.That(stage.Battle.Played, Is.EqualTo(3));
                Assert.That(stage.Battle.PlayedFull, Is.EqualTo(1), "1 台を何人かで使っているのに、画面いっぱいの絵が出た");
            }
            finally
            {
                Object.Destroy(stage.Root);
            }
        }

        [Test]
        public void Knockout_Edge_IsTowardWhereTheyFlew_AndAlwaysPointsInside()
        {
            const float Width = 1920f;
            Assert.That(BattleActs.ToEdge(new Vector2(200f, -100f), Width), Is.EqualTo(new Vector2(200f, -100f)), "画面の中の点が動いた");
            Vector2 edge = BattleActs.ToEdge(new Vector2(4000f, 500f), Width);
            Assert.That(edge.x, Is.EqualTo(960f).Within(0.01f), "画面の右の端に寄らない");
            Assert.That(edge.y, Is.EqualTo(120f).Within(0.01f), "真ん中から見た方向がずれた");
            foreach (Vector2 velocity in new[] { new Vector2(39f, 0f), new Vector2(-20f, 5f), new Vector2(0f, -40f), Vector2.zero })
            {
                Vector2 inward = BattleActs.Inward(edge, velocity);
                Assert.That(inward.magnitude, Is.EqualTo(1f).Within(0.001f));
                Assert.That(Vector2.Dot(inward, -edge.normalized), Is.GreaterThan(0.3f), $"速度 {velocity} で、演出が画面の外を向いた");
            }
        }

        [UnityTest]
        public IEnumerator Coin_SparklesOnce_WhenSomeoneNearItGainsCoins()
        {
            Stage stage = Build();
            try
            {
                // 本物の台帳のコインを使う: 1 か所に 5 枚のコイン。取りに行く前と後の並びを見せる。
                var rules = new MatchRules { CountdownTicks = 0, DurationTicks = 3600 };
                var spot = new System.Numerics.Vector2(6f, 4f);
                var world = new SimWorld(new BoxTerrain().AddBox(-30f, -1f, 30f, 0f), null, null, rules, new[] { new CoinSpawnPoint(spot, 5) });
                world.AddCharacter(new CharacterConfig(), new System.Numerics.Vector3(-20f, 1f, 0f));
                world.Step(new Airerage.Core.Input.PlayerInput[1]);
                Assert.That(world.Coins.Field.Coins.Count, Is.EqualTo(1), "前提: コインが 1 つ出ている");
                stage.Feed.CoinList = world.Coins.Field;
                yield return Seconds(0.1f);
                Assert.That(stage.Battle.Picks, Is.Zero);

                CharacterState taker = world.GetState(0);
                taker.Position = new System.Numerics.Vector3(spot.X, spot.Y, 0f);
                world.SetState(0, taker);
                world.Step(new Airerage.Core.Input.PlayerInput[1]);
                Assert.That(world.Coins.Field.Coins.Count, Is.Zero, "前提: コインを拾った");
                stage.Feed.States[0].Position = taker.Position;
                stage.Feed.States[0].Coins.Held = 5;
                yield return Seconds(0.05f);
                Assert.That(stage.Battle.Picks, Is.EqualTo(1), "拾ったコインがきらめかない");
                yield return Seconds(0.8f);
                Assert.That(stage.Battle.Picks, Is.EqualTo(1), "同じコインが 2 回きらめいた");
                Assert.That(stage.Battle.Active, Is.Zero);
            }
            finally
            {
                Object.Destroy(stage.Root);
            }
        }

        [UnityTest]
        public IEnumerator Appear_StartsThreeSecondsBefore_SoundsOnce_AndEndsAfterItAppeared()
        {
            Stage stage = Build();
            Camera camera = stage.Root.GetComponentInChildren<Camera>();
            var signal = new AppearSignal(stage.Fx);
            try
            {
                int before = (int)(-AppearAct.Lead * 60f) - 2;
                signal.Show(camera, Vector3.zero, 2f, before, 1, Color.green, false, stage.Audio);
                Assert.That(signal.Running, Is.False, "3 秒より前から出た");
                float start = Time.time;
                float soundAt = float.NaN;
                bool ran = false;
                while (Time.time - start < 0.9f + AppearAct.Seconds)
                {
                    // 0.7 秒前から、時計どおりに進める。
                    int ticks = Mathf.FloorToInt((Time.time - start - 0.7f) * 60f);
                    signal.Show(camera, Vector3.zero, 2f, ticks, 1, Color.green, false, stage.Audio);
                    ran |= signal.Running;
                    if (signal.SoundCount > 0 && float.IsNaN(soundAt))
                    {
                        soundAt = signal.Clock;
                    }
                    yield return null;
                }
                Assert.That(ran, Is.True, "現れる前後の演出が出ない");
                Assert.That(signal.SoundCount, Is.EqualTo(1), "音が鳴らない（または 2 回以上鳴った）");
                Assert.That(soundAt, Is.EqualTo(-AppearSignal.SoundLead).Within(0.1f), "音の始まりが、現れる瞬間に山が重なる時刻でない");
                Assert.That(signal.Running, Is.False, "現れた後も演出が残っている");
            }
            finally
            {
                Object.Destroy(stage.Root);
            }
        }

        [UnityTest]
        public IEnumerator HeadLabels_GoAboveTheTag_WhenTagsAreShown()
        {
            Stage stage = Build();
            Camera camera = stage.Root.GetComponentInChildren<Camera>();
            try
            {
                yield return null;
                yield return null;
                yield return null;
                Assert.That(HeadLabels.TagsShown, Is.False, "前提: 番号の札が出ていない");
                var word = new object();
                var size = new Vector2(120f, 40f);
                Assert.That(HeadLabels.TryPlace(camera, Vector3.zero, 1.2f, size, word, out Vector2 plain), Is.True);
                HeadLabels.MarkTags();
                Assert.That(HeadLabels.TagsShown, Is.True);
                Assert.That(HeadLabels.TryPlace(camera, Vector3.zero, 1.2f, size, word, out Vector2 tagged), Is.True);
                Assert.That(tagged.y, Is.LessThanOrEqualTo(plain.y), "番号の札が出ているのに、言葉を上へ逃がさない");
                Assert.That(Screen.height - tagged.y - 20f, Is.GreaterThanOrEqualTo(HeadLabels.TopOf(camera, Vector3.zero)), "言葉が番号の札に重なる");
                Assert.That(HeadLabels.TryPlace(camera, new Vector3(0f, 0f, -80f), 1f, size, word, out _), Is.False, "カメラの後ろの人にも出した");
                // すぐ上に積まれた近くの人の番号の札も越える（新しく出た言葉は、出た瞬間から）。
                var neighbour = new Rect(tagged.x - 40f, tagged.y - 10f, 90f, 30f);
                HeadLabels.Take(neighbour);
                Assert.That(HeadLabels.TryPlace(camera, Vector3.zero, 1.2f, size, new object(), out Vector2 raised), Is.True);
                Assert.That(raised.y + 20f, Is.LessThanOrEqualTo(neighbour.y + 0.01f), "近くの人の番号の札に重なる");
                // 真ん中は帯の外でも、下の端が帯にかかる言葉は出さない。
                HudFade.CoverLabels(new Vector2(tagged.x, tagged.y + 16f), 400f, 10f);
                Assert.That(HudFade.ShowsLabelAt(tagged), Is.True, "前提: 真ん中は帯の外");
                Assert.That(HeadLabels.TryPlace(camera, Vector3.zero, 1.2f, size, word, out _), Is.False, "帯の題に、言葉の下の端がかかる");
            }
            finally
            {
                Object.Destroy(stage.Root);
            }
        }

        private static int CountOf(GameAudio audio, SoundId id)
        {
            int count = 0;
            foreach (SoundId each in audio.History)
            {
                count += each == id ? 1 : 0;
            }
            return count;
        }
    }
}
