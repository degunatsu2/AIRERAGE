using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 自分の戦績（docs/23_quality_up_plan.md T10-15。U-4）:
    /// - 結果の画面が出たら、CareerRecorder が自分の試合を 1 回だけプロフィールに足す（順位・勝ち・成績・技の回数・称号）。
    /// - 数えない試合（自分がいない＝観戦・CPU だけ・タイムアタック）は足さない。
    /// - ゲームの流れの試合のシーン（ローカル・ネットワーク）に記録係があり、NETWORK の下の PROFILE で戦績の画面を開いて戻れる。
    /// </summary>
    public sealed class CareerFlowTests
    {
        private const float GroundY = 0.91f;
        private string _folder;
        private readonly List<Object> _created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "airerage-career-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
            {
                if (created != null)
                {
                    Object.Destroy(created);
                }
            }
            _created.Clear();
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        // 2 人の SimWorld を毎フレーム 1 ティック進める、試験用の読み取り口（戦績の数え方も持つ）。
        private sealed class CareerFeed : MonoBehaviour, ISimulationFeed, ICareerSource
        {
            public SimWorld World;
            public CharacterConfigAsset Character;
            public int Me;
            public ProfileStore Store;

            public int CareerPlayer => Me;
            public CareerMode CareerMode => CareerMode.VsCpu;
            public string CareerStage => "Stage_Athletic";
            public ProfileStore CareerStore => Store;

            public int CharacterCount => World.CharacterCount;
            public int LocalCharacter => 0;
            public CharacterState GetState(int index) => World.GetState(index);
            public CharacterConfig GetConfig(int index) => World.GetConfig(index);
            public CharacterConfigAsset CharacterOf(int index) => Character;
            public string LabelOf(int index) => $"P{index + 1}";
            public Color ColorOf(int index) => Color.white;
            public int CurrentTick => World.Tick;
            public MatchRules Rules => World.Rules;
            public MatchState Match => World.Match;
            public CoinField Coins => World.Coins.Field;
            public Airerage.Core.Objects.WorldObjects Objects => World.Objects;
            public IReadOnlyList<StagePlatform> Platforms => World.Platforms;
            public IReadOnlyList<StageTrap> Traps => World.Traps;
            public StageState Stage => World.Stage;
            public IReadOnlyList<StageZone> Zones => World.Zones;
            public IReadOnlyList<StageZone> ActiveZones => World.ActiveZones;
            public bool TryGetClone(int index, out CharacterState clone) => SimWorldFeed.TryGetClone(World, index, out clone);
            public PlayerStats StatsOf(int index) => SimWorldFeed.StatsOf(World, index);
            public IReadOnlyList<CoinSpawnPoint> CoinSpawns => World.CoinSpawns;
            public IReadOnlyList<BankSpot> BankSpots => World.BankSpots;
            public event Action Ticked;

            private void Update()
            {
                // 1 人目は最初のティックに地上技を 1 回出す（技の回数を数える）。
                var inputs = new PlayerInput[World.CharacterCount];
                if (World.Tick == 1)
                {
                    inputs[0] = new PlayerInput(0, 0, InputButtons.Attack);
                }
                World.Step(inputs);
                Ticked?.Invoke();
            }
        }

        // 2 人の短い試合（1 人目が確定コインで勝つ）を作り、記録係を付ける。
        private (CareerFeed feed, MatchHud hud, CareerRecorder recorder) CreateMatch(int me)
        {
            var rules = new MatchRules { CountdownTicks = 0, DurationTicks = 90, OvertimeTicks = 0, BankMoveIntervalTicks = 100000 };
            var terrain = new BoxTerrain().AddBox(-30f, -1f, 30f, 0f);
            var world = new SimWorld(terrain, null, null, rules, null, new[] { new BankSpot(new System.Numerics.Vector2(0f, 30f), true) });
            world.AddCharacter(new CharacterConfig(), new System.Numerics.Vector3(-5f, GroundY, 0f));
            world.AddCharacter(new CharacterConfig(), new System.Numerics.Vector3(5f, GroundY, 0f));
            CharacterState winner = world.GetState(0);
            winner.Coins.Banked = 30;
            world.SetState(0, winner);

            var character = ScriptableObject.CreateInstance<CharacterConfigAsset>();
            character.name = "STANDARD";
            _created.Add(character);
            var root = new GameObject("CareerTest");
            _created.Add(root);
            root.SetActive(false);
            var feed = root.AddComponent<CareerFeed>();
            feed.World = world;
            feed.Character = character;
            feed.Me = me;
            feed.Store = new ProfileStore(_folder);
            var hud = root.AddComponent<MatchHud>();
            typeof(MatchHud).GetField("_source", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(hud, feed);
            var recorder = root.AddComponent<CareerRecorder>();
            typeof(CareerRecorder).GetField("_source", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(recorder, feed);
            typeof(CareerRecorder).GetField("_hud", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(recorder, hud);
            root.SetActive(true);
            return (feed, hud, recorder);
        }

        private static IEnumerator WaitForResults(MatchHud hud)
        {
            float start = Time.realtimeSinceStartup;
            while (!hud.ShowingResults)
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(30f), "結果が出ない");
                yield return null;
            }
            // 記録係は結果が出たフレームの LateUpdate で数える。何フレームか進めても 2 回目は数えない。
            for (int i = 0; i < 10; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AtTheResults_MyMatchIsAdded_Once()
        {
            (CareerFeed feed, MatchHud hud, CareerRecorder recorder) = CreateMatch(0);
            yield return WaitForResults(hud);

            Assert.That(recorder.LastRecorded, Is.Not.Null, "結果の画面で戦績に足さない");
            CareerRecord career = new ProfileStore(_folder).Load().Career;
            Assert.That(career.All.Matches, Is.EqualTo(1), "1 回だけ足す");
            Assert.That(career.Of(CareerMode.VsCpu).Matches, Is.EqualTo(1), "試合の種類");
            Assert.That(career.Of(CareerMode.Network).Matches, Is.EqualTo(0));
            Assert.That(career.All.Wins, Is.EqualTo(1), "確定コインで 1 位なのに勝ちにならない");
            MatchSummary match = career.Recent[0];
            Assert.That(match.Place, Is.EqualTo(1));
            Assert.That(match.Players, Is.EqualTo(2));
            Assert.That(match.Stage, Is.EqualTo("Stage_Athletic"));
            Assert.That(match.Character, Is.EqualTo("STANDARD"));
            Assert.That(match.Ticks, Is.InRange(90, 92), "試合の時間（始まりから時間切れまで）");
            CharacterCareer standard = career.CharacterOf("STANDARD");
            Assert.That(standard, Is.Not.Null, "キャラクターごとの戦績がない");
            Assert.That(standard.Uses[(int)AttackSlot.Ground], Is.EqualTo(feed.World.GetStats(0).UsesGround), "技の回数が成績と違う");
            Assert.That(standard.Uses[(int)AttackSlot.Ground], Is.EqualTo(1), "地上技を 1 回出したのに数えない");
        }

        [UnityTest]
        public IEnumerator WithoutMe_NothingIsAdded()
        {
            (CareerFeed _, MatchHud hud, CareerRecorder recorder) = CreateMatch(-1);
            yield return WaitForResults(hud);
            Assert.That(recorder.LastRecorded, Is.Null, "自分のいない試合（観戦・CPU だけ）を数えた");
            Assert.That(File.Exists(new ProfileStore(_folder).FilePath), Is.False, "数えない試合でプロフィールを書いた");
        }

        [UnityTest]
        public IEnumerator TheMatchScenes_HaveTheRecorder_AndProfileOpensFromNetwork()
        {
            // 前のテストの試合の分を混ぜないように、PlayMode のテストの一時的なプロフィールに 1 試合だけ入れておく。
            var summary = new MatchSummary
            {
                Date = DateTime.UtcNow.ToString("o"), Mode = (int)CareerMode.Network, Stage = "Stage_Athletic", Character = "DefaultCharacter", Place = 1,
                Players = 4, Won = true, Knockouts = 3, Damage = 120, Ticks = 3 * 60 * 60,
                Uses = new[] { 5, 1, 2, 0, 0, 7, 3, 1 },
            };
            ProfileStore.Default.Update(profile =>
            {
                profile.Career = new CareerRecord();
                Assert.That(profile.Career.Record(summary), Is.True, "前提: 試合を足せる");
            });

            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            float start = Time.realtimeSinceStartup;
            while (flow.Current != GameFlow.FlowScreen.Menu || flow.IsLoading)
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(10f), "メニューにならない");
                yield return null;
            }
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            menu.Transition.Complete();
            yield return null;
            menu.Network.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            Assert.That(menu.ShowingNetworkMenu, Is.True, "NETWORK で下のページを出さない");
            Assert.That(menu.NetworkMenu.Has(SubMenuScreen.Profile), Is.True, "NETWORK の下に PROFILE がない");
            menu.NetworkMenu.Option(SubMenuScreen.Profile).Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            ProfileScreen screen = menu.Profile;
            Assert.That(screen, Is.Not.Null, "メニューに戦績の画面がない");
            Assert.That(screen.IsShowing, Is.True, "PROFILE で戦績の画面を出さない");
            Assert.That(menu.ShowingNetworkMenu, Is.False, "戦績の画面の後ろに下のページが残っている");
            Assert.That(screen.Tab, Is.EqualTo(0), "初めは OVERVIEW");
            Assert.That(screen.RowCount, Is.EqualTo(4), "OVERVIEW は ALL・VS CPU・LOCAL・NETWORK");
            Assert.That(screen.DescriptionText, Does.Contain("1"), "通算の試合の数を出さない");
            Assert.That(screen.BarsShown, Is.True, "よく使うキャラクターの横棒を出さない");

            screen.SwitchTab(1);
            yield return null;
            Assert.That(screen.RowCount, Is.GreaterThanOrEqualTo(8), "CHARACTERS にロスターの全員を出さない");
            Assert.That(screen.BarsShown, Is.True, "よく使う技の横棒を出さない");
            Assert.That(screen.BarLabel(0), Is.Not.Empty, "よく使う技の横棒の名前がない（いちばん遊んだ STANDARD が先頭）");

            screen.SwitchTab(2);
            yield return null;
            Assert.That(screen.RowCount, Is.EqualTo(1), "HISTORY に最近の試合を出さない");

            ExecuteEvents.Execute(screen.Rows[0].gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            menu.Transition.Complete();
            yield return null;
            Assert.That(screen.IsShowing, Is.False, "戻っても戦績の画面が残っている");
            Assert.That(menu.ShowingNetworkMenu, Is.True, "戻ると NETWORK の下のページに戻らない");

            // 試合のシーン（ローカル・ネットワーク）には記録係がある（シーンのファイルに CareerRecorder のスクリプトの参照がある。
            // シーンを読むと試合が始まるので、ファイルを調べる）。
            string meta = File.ReadAllText("Assets/_Project/Scripts/Runtime/Profile/CareerRecorder.cs.meta");
            int at = meta.IndexOf("guid: ", StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "前提: スクリプトの GUID");
            string guid = meta.Substring(at + 6, 32);
            foreach (string scene in new[] { "Assets/_Project/Scenes/Modes/Match_Local.unity", "Assets/_Project/Scenes/Modes/Match_Online.unity" })
            {
                Assert.That(File.ReadAllText(scene), Does.Contain("guid: " + guid), $"{scene} に戦績の記録係がない");
            }
        }
    }
}
