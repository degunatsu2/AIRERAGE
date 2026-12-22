using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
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
    /// 拠点までの距離と確定したら何位か（U-6）、左上のミニマップ（U-7）。docs/23 T10-17。どれも状態を読むだけ。
    /// </summary>
    public sealed class MapGuideTests
    {
        // 状態を手で書き換える読み取り口（毎フレーム 1 ティック進んだことにする）。Locals がこの PC で操作している人。
        private sealed class ManualFeed : MonoBehaviour, ISimulationFeed, ILocalAimSource
        {
            public CharacterState[] States = new CharacterState[0];
            public MatchRules MatchRules = new MatchRules { CountdownTicks = 0, DurationTicks = 36000 };
            public int Tick = 100;
            public bool Advance = true;
            public List<int> Locals = new List<int> { 0 };
            public StageBounds? StageBounds = new StageBounds(-60f, -30f, 60f, 40f);
            public readonly CoinField CoinField = new CoinField();
            public readonly WorldObjects WorldObjects = new WorldObjects();
            public readonly List<StagePlatform> PlatformList = new List<StagePlatform>();
            public readonly StageState StageState = new StageState();
            public readonly List<BankSpot> Spots = new List<BankSpot>();
            public readonly Dictionary<int, CharacterState> Clones = new Dictionary<int, CharacterState>();

            public int CharacterCount => States.Length;
            public int LocalCharacter => Locals.Count == 1 ? Locals[0] : -1;
            public CharacterState GetState(int index) => States[index];
            public CharacterConfig GetConfig(int index) => new CharacterConfig();
            public CharacterConfigAsset CharacterOf(int index) => null;
            public string LabelOf(int index) => $"P{index + 1}";
            public Color ColorOf(int index) => Color.HSVToRGB(index / 8f, 0.7f, 1f);
            public int CurrentTick => Tick;
            public MatchRules Rules => MatchRules;
            public MatchState Match => MatchState.None;
            public CoinField Coins => CoinField;
            public WorldObjects Objects => WorldObjects;
            public IReadOnlyList<StagePlatform> Platforms => PlatformList;
            public IReadOnlyList<StageTrap> Traps => new StageTrap[0];
            public StageState Stage => StageState;
            public readonly List<StageZone> ZoneList = new List<StageZone>();
            public IReadOnlyList<StageZone> Zones => ZoneList;
            public IReadOnlyList<StageZone> ActiveZones => ZoneList;
            public bool TryGetClone(int index, out CharacterState clone) => Clones.TryGetValue(index, out clone);
            public PlayerStats StatsOf(int index) => default;
            public IReadOnlyList<CoinSpawnPoint> CoinSpawns => new CoinSpawnPoint[0];
            public IReadOnlyList<BankSpot> BankSpots => Spots;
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

        private static System.Numerics.Vector3 At(float x, float y)
        {
            return new System.Numerics.Vector3(x, y, 0f);
        }

        private static Camera CreateCamera(float distance)
        {
            var camera = new GameObject("TestCamera").AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -distance);
            return camera;
        }

        private sealed class Rig : IDisposable
        {
            public GameObject Root;
            public ManualFeed Feed;
            public Camera Camera;
            public MinimapHud Map;

            public void Dispose()
            {
                Object.Destroy(Root);
                Object.Destroy(Camera.gameObject);
            }
        }

        // 4 人（P1 がこの PC の人）とミニマップ。
        private static Rig CreateMap(float cameraDistance = 30f)
        {
            var rig = new Rig { Camera = CreateCamera(cameraDistance), Root = new GameObject("MapGuideTest") };
            rig.Root.SetActive(false);
            rig.Feed = rig.Root.AddComponent<ManualFeed>();
            rig.Feed.States = new CharacterState[4];
            rig.Map = rig.Root.AddComponent<MinimapHud>();
            rig.Map.Configure(rig.Feed, rig.Camera);
            rig.Root.SetActive(true);
            return rig;
        }

        [UnityTest]
        public IEnumerator Minimap_ShowsPlayersCoinsTheBankAndPlatforms()
        {
            AccessibilitySettings.DeleteSaved();
            using (Rig rig = CreateMap())
            {
                ManualFeed feed = rig.Feed;
                feed.States[0].Position = At(-60f, -30f);
                feed.States[1].Position = At(60f, 40f);
                feed.States[2].Position = At(0f, 5f);
                feed.States[3].Position = At(20f, 0f);
                var ledger = new CoinLedger(feed.CoinField);
                ledger.BeginTick(1);
                ledger.Spawn(new CoinEventId(1, CoinEventKind.Spawn, 0, 0), new System.Numerics.Vector2(10f, 20f), 1, 1, 0);
                ledger.Spawn(new CoinEventId(1, CoinEventKind.Spawn, 1, 0), new System.Numerics.Vector2(-10f, 20f), 5, 1, 0);
                feed.Spots.Add(new BankSpot(new System.Numerics.Vector2(0f, 10f), true));
                feed.Spots.Add(new BankSpot(new System.Numerics.Vector2(30f, 10f)));
                feed.PlatformList.Add(StagePlatform.Path(new System.Numerics.Vector2(-20f, 0f), new System.Numerics.Vector2(2f, 0.5f), true,
                    new[] { new PlatformKey(0, System.Numerics.Vector2.Zero), new PlatformKey(120, new System.Numerics.Vector2(10f, 0f)) }, 240));
                yield return Frames(3);

                MinimapHud map = rig.Map;
                Assert.That(map.Shown, Is.True, "ミニマップが出ない");
                Assert.That(map.PlayerMarks, Is.EqualTo(4), "人の印の数が違う");
                Assert.That(map.CoinMarks, Is.EqualTo(2), "コインの印の数が違う");
                Assert.That(map.BankShown, Is.True, "拠点の印がない");
                Assert.That(map.NextBankShown, Is.False, "予告の前なのに次の拠点を出した");
                Assert.That(map.PlatformMarks, Is.EqualTo(1), "動く足場の印がない");
                Assert.That(map.MapRect.width, Is.GreaterThan(100f));
                Assert.That(map.MapRect.x, Is.LessThan(40f), "左上に出ていない");
                Assert.That(map.MapRect.y, Is.LessThan(40f), "左上に出ていない");

                // 印の位置はステージの中の位置（左下が 0、右上が 1）。
                Assert.That(map.TryGetPlayerMark(0, out Vector2 lowerLeft), Is.True);
                Assert.That(lowerLeft.x, Is.EqualTo(0f).Within(0.02f));
                Assert.That(lowerLeft.y, Is.EqualTo(0f).Within(0.02f));
                Assert.That(map.TryGetPlayerMark(1, out Vector2 upperRight), Is.True);
                Assert.That(upperRight.x, Is.EqualTo(1f).Within(0.02f));
                Assert.That(upperRight.y, Is.EqualTo(1f).Within(0.02f));

                // 予告が始まると次の拠点も出す。
                feed.Tick = feed.MatchRules.BankMoveIntervalTicks - feed.MatchRules.BankNoticeTicks + 10;
                yield return Frames(2);
                Assert.That(map.NextBankShown, Is.True, "予告中なのに次の拠点を出さない");

                // 復帰を待っている人・抜けた人は出さない。
                CharacterState waiting = feed.States[3];
                waiting.Combat.RespawnTicksLeft = 60;
                feed.States[3] = waiting;
                yield return Frames(2);
                Assert.That(map.PlayerMarks, Is.EqualTo(3), "復帰を待っている人を出した");
            }
        }

        [UnityTest]
        public IEnumerator Minimap_ShowsDroppedItemsAndGimmicks_AndPaintsTheDangerOnlyWhileItMatters()
        {
            AccessibilitySettings.DeleteSaved();
            using (Rig rig = CreateMap())
            {
                ManualFeed feed = rig.Feed;
                MinimapHud map = rig.Map;
                feed.Advance = false;
                yield return Frames(2);
                Assert.That(map.ItemMarks + map.GimmickMarks + map.DangerAreas, Is.Zero);

                feed.WorldObjects.Add(new WorldObject { Kind = WorldObjectKind.DroppedItem, Owner = -1, Position = new System.Numerics.Vector2(5f, 5f), Variant = 1 });
                feed.WorldObjects.Add(new WorldObject { Kind = WorldObjectKind.Portal, Owner = 0, Position = new System.Numerics.Vector2(8f, 5f) });
                feed.ZoneList.Add(new StageZone(StageZoneKind.JumpPad, -10f, 0f, -7f, 1f, new System.Numerics.Vector2(0f, 1f), 30f, 0f));
                // 10 秒ごとに 1 秒だけ効き、2 秒前から予告する危険。
                feed.ZoneList.Add(new StageZone(StageZoneKind.Hazard, 10f, 0f, 20f, 20f, new System.Numerics.Vector2(0f, 1f), 10f, 0f,
                    new StageZoneTiming(600, 60, 0, 0, 120), default, 4f));
                feed.Tick = 200;
                yield return Frames(2);
                Assert.That(map.ItemMarks, Is.EqualTo(1), "落ちているアイテムだけを出す");
                Assert.That(map.GimmickMarks, Is.EqualTo(2), "ジャンプ台と危険の記号がない");
                Assert.That(map.DangerAreas, Is.Zero, "休んでいる危険の範囲を塗った");
                feed.Tick = 520;
                yield return Frames(2);
                Assert.That(map.DangerAreas, Is.EqualTo(1), "予告の間に範囲を塗らない");
                feed.Tick = 630;
                yield return Frames(2);
                Assert.That(map.DangerAreas, Is.EqualTo(1), "効いている間に範囲を塗らない");
            }
        }

        [UnityTest]
        public IEnumerator Minimap_HidesEnemiesInSmokeOrInvisible_ButNotAllies_AndRingsTheWanted()
        {
            AccessibilitySettings.DeleteSaved();
            using (Rig rig = CreateMap())
            {
                ManualFeed feed = rig.Feed;
                MinimapHud map = rig.Map;
                feed.States[0].Position = At(0f, 0f);
                feed.States[1].Position = At(10f, 0f);
                feed.States[2].Position = At(-10f, 0f);
                feed.States[3].Position = At(20f, 10f);
                yield return Frames(2);
                Assert.That(map.PlayerMarks, Is.EqualTo(4));

                // 透明（THIEF の E）の敵と煙の中の敵は地図にも出さない。分身は出す（見分けられないように同じ印）。
                feed.States[1].Combat.InvisibleTicksLeft = 120;
                feed.Clones[1] = feed.States[1];
                feed.WorldObjects.Add(new WorldObject { Kind = WorldObjectKind.Smoke, Owner = 3, Position = new System.Numerics.Vector2(-10f, 0f),
                    End = new System.Numerics.Vector2(3f, 0f) });
                yield return Frames(2);
                Assert.That(map.ConcealedPlayers, Is.EqualTo(2), "透明・煙の中の敵を地図に出した");
                Assert.That(map.PlayerMarks, Is.EqualTo(2));
                Assert.That(map.TryGetPlayerMark(1, out _), Is.False);

                // 自分は煙の中でも出す。
                feed.States[0].Position = At(-10f, 0.5f);
                yield return Frames(2);
                Assert.That(map.TryGetPlayerMark(0, out _), Is.True, "煙の中の自分を隠した");

                // チーム対戦では、味方は透明でも煙の中でも出す。
                feed.MatchRules = new MatchRules { CountdownTicks = 0, DurationTicks = 36000 };
                feed.States[0].Combat.Team = 1;
                feed.States[1].Combat.Team = 1;
                feed.States[2].Combat.Team = 2;
                feed.States[3].Combat.Team = 2;
                yield return Frames(2);
                Assert.That(map.TryGetPlayerMark(1, out _), Is.True, "透明な味方を隠した");
                Assert.That(map.TryGetPlayerMark(2, out _), Is.False, "煙の中の敵を出した");

                // WANTED（所持が多い人）は赤い輪。
                Assert.That(map.WantedMarks, Is.Zero);
                feed.States[3].Coins.Held = feed.MatchRules.WantedHeldCoins;
                yield return Frames(2);
                Assert.That(map.WantedMarks, Is.EqualTo(1), "WANTED の人に輪がない");
            }
        }

        [UnityTest]
        public IEnumerator Minimap_HidesWhenTurnedOff_OrWhenTheViewAlreadyShowsTheWholeStage()
        {
            AccessibilitySettings.DeleteSaved();
            try
            {
                using (Rig rig = CreateMap())
                {
                    yield return Frames(2);
                    Assert.That(rig.Map.Shown, Is.True);
                    new AccessibilitySettings { Minimap = false }.Save();
                    yield return Frames(2);
                    Assert.That(rig.Map.Shown, Is.False, "OFF にしても出ている");
                }
                AccessibilitySettings.DeleteSaved();
                // ステージ全体が映っているなら地図は要らない（ローカル対戦の全体を映すカメラなど）。
                using (Rig rig = CreateMap(400f))
                {
                    yield return Frames(2);
                    Assert.That(rig.Map.Shown, Is.False, "ステージ全体が映っているのに地図を出した");
                    Assert.That(rig.Map.CoveredByView, Is.True);
                }
                // 試合が終わったら出さない。
                using (Rig rig = CreateMap())
                {
                    rig.Feed.MatchRules = new MatchRules { CountdownTicks = 0, DurationTicks = 60 };
                    yield return Frames(2);
                    Assert.That(rig.Map.Shown, Is.False, "試合が終わったのに地図を出した");
                }
            }
            finally
            {
                AccessibilitySettings.DeleteSaved();
            }
        }

        // U-6: 画面の外の拠点の札に距離と、今の所持を確定したら何位か。
        private sealed class BankRig : IDisposable
        {
            public GameObject Root;
            public ManualFeed Feed;
            public Camera Camera;
            public BankView View;
            public EdgeGuideLayer Guides;

            public void Dispose()
            {
                Object.Destroy(Root);
                Object.Destroy(Guides.gameObject);
                Object.Destroy(Camera.gameObject);
            }
        }

        private static BankRig CreateBank()
        {
            var rig = new BankRig { Camera = CreateCamera(30f), Root = new GameObject("BankGuideTest") };
            var guideObject = new GameObject("EdgeGuides");
            guideObject.SetActive(false);
            rig.Guides = guideObject.AddComponent<EdgeGuideLayer>();
            rig.Guides.Configure(rig.Camera);
            guideObject.SetActive(true);

            rig.Root.SetActive(false);
            rig.Feed = rig.Root.AddComponent<ManualFeed>();
            rig.Feed.States = new CharacterState[4];
            rig.Feed.Spots.Add(new BankSpot(new System.Numerics.Vector2(40f, 0f), true));
            rig.Feed.Spots.Add(new BankSpot(new System.Numerics.Vector2(-40f, 0f)));
            rig.View = rig.Root.AddComponent<BankView>();
            Set(rig.View, "_source", rig.Feed);
            Set(rig.View, "_camera", rig.Camera);
            Set(rig.View, "_guides", rig.Guides);
            foreach (string field in new[] { "_ring", "_sweep", "_beam", "_next" })
            {
                var line = new GameObject(field).AddComponent<LineRenderer>();
                line.transform.SetParent(rig.Root.transform, false);
                Set(rig.View, field, line);
            }
            rig.Root.SetActive(true);
            return rig;
        }

        [UnityTest]
        public IEnumerator BankGuide_ShowsTheDistance_AndTheRankIfBankedNow()
        {
            using (BankRig rig = CreateBank())
            {
                ManualFeed feed = rig.Feed;
                feed.States[0].Position = At(0f, 0f);
                feed.States[0].Coins.Banked = 10;
                feed.States[0].Coins.Held = 25;
                feed.States[1].Coins.Banked = 30;
                feed.States[2].Coins.Banked = 50;
                feed.States[3].Coins.Banked = 5;
                yield return Frames(2);

                BankView view = rig.View;
                Assert.That(view.BankOffscreen, Is.True, "前提: 拠点が画面の外");
                // 中心まで 40m、輪の半径 1.7m → 縁まで 38m。
                Assert.That(view.BankDistance, Is.EqualTo(38), "拠点までの距離が違う");
                Assert.That(view.CurrentRank, Is.EqualTo(3));
                Assert.That(view.ProjectedRank, Is.EqualTo(2), "確定したら何位かが違う（10 + 25 = 35 で 30 を抜く）");
                Assert.That(rig.Guides.Subs.ToList(), Has.Member("38m →2ND"), "誘導表示の札の 2 行目に距離と順位がない");
                Assert.That(view.NextDistance, Is.EqualTo(-1), "予告の前なのに次の拠点までの距離を出した");

                // 所持が 0 なら順位は出さない（距離だけ）。
                feed.States[0].Coins.Held = 0;
                yield return Frames(2);
                Assert.That(view.ProjectedRank, Is.Zero);
                Assert.That(rig.Guides.Subs.ToList(), Has.Member("38m"));

                // 予告中は次の地点までの距離も。
                feed.States[0].Coins.Held = 25;
                feed.Tick = feed.MatchRules.BankMoveIntervalTicks - feed.MatchRules.BankNoticeTicks + 10;
                yield return Frames(2);
                Assert.That(view.NextSpot, Is.GreaterThanOrEqualTo(0), "前提: 予告中");
                Assert.That(view.NextDistance, Is.GreaterThanOrEqualTo(0), "予告中なのに次の拠点までの距離がない");

                // ミッションサバイバル（コインで競わない）では順位を出さない。
                feed.MatchRules = new MatchRules { CountdownTicks = 0, DurationTicks = 36000, Game = MatchGame.Missions };
                feed.Tick = 100;
                yield return Frames(2);
                Assert.That(view.BankDistance, Is.EqualTo(38));
                Assert.That(view.ProjectedRank, Is.Zero, "ミッションサバイバルなのに順位を出した");
            }
        }

        [UnityTest]
        public IEnumerator BankGuide_SkipsTheDistance_WhenSeveralPlayersShareThisPc()
        {
            using (BankRig rig = CreateBank())
            {
                ManualFeed feed = rig.Feed;
                feed.Locals.Add(1);
                feed.States[0].Coins.Held = 25;
                yield return Frames(2);
                Assert.That(rig.View.BankOffscreen, Is.True);
                Assert.That(rig.View.BankDistance, Is.EqualTo(-1), "ローカル対戦（何人も）なのに距離を出した");
                Assert.That(rig.Guides.Subs.ToList(), Has.Member(string.Empty));

                // 復帰を待っている間も出さない。
                feed.Locals.Remove(1);
                feed.States[0].Combat.RespawnTicksLeft = 60;
                yield return Frames(2);
                Assert.That(rig.View.BankDistance, Is.EqualTo(-1), "復帰を待っている間に距離を出した");
            }
        }
    }
}
