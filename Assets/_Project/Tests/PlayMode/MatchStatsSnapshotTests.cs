using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 結果の画面の 2 ページ（docs/23 6.30）を撮る（名前で選んだときだけ）。OnGUI は OnGuiCapture で絵に描くので、画面のない
    /// バッチモードでも撮れる（xvfb と -force-glcore。-nographics では飛ばす）。表示だけを試験用の読み取り口（成績は作り物）で出す。
    /// 個人戦の 4 人と 8 人、チーム対戦の 8 人、ランク戦。Logs/Snapshots/Results_*.png。
    /// </summary>
    [Explicit("画像を撮るときだけ")]
    public sealed class MatchStatsSnapshotTests
    {
        private const string Folder = "Logs/Snapshots";
        private const float GroundY = 0.91f;

        // ランク戦の結果（O-3。docs/23 6.25）: 自分（1P）は SILVER I → GOLD III に上がる。
        private sealed class RankedSnapshotFeed : SnapshotFeed, IRankedFeed
        {
            private RankInfo[] _ranks;

            private void Prepare()
            {
                if (_ranks != null)
                {
                    return;
                }
                int[] ratings = { 1036, 1210, 1580, 1702 };
                _ranks = new RankInfo[World.CharacterCount];
                var places = new int[_ranks.Length];
                for (int i = 0; i < _ranks.Length; i++)
                {
                    _ranks[i] = new RankInfo(ratings[i % ratings.Length], 8 + i * 9);
                    places[i] = i + 1;
                }
                RankedOutcome = RankedOutcome.Of(1, _ranks, places, true);
            }

            public bool RankedMatch => true;
            public RankedOutcome RankedOutcome { get; private set; }
            public int RankedLocalPlayer => 0;

            public RankInfo RankOf(int index)
            {
                Prepare();
                return _ranks[index];
            }
        }

        private class SnapshotFeed : MonoBehaviour, ISimulationFeed
        {
            public SimWorld World;
            public PlayerStats[] Stats;

            public int CharacterCount => World.CharacterCount;
            public int LocalCharacter => 0;
            public CharacterState GetState(int index) => World.GetState(index);
            public CharacterConfig GetConfig(int index) => World.GetConfig(index);
            public CharacterRoster Roster;
            public CharacterConfigAsset CharacterOf(int index) => Roster != null ? Roster.Get(index % Roster.Count) : null;
            public string LabelOf(int index) => index % 3 == 2 ? $"LongPlayerName{index + 1}" : $"PLAYER{index + 1}";
            public Color ColorOf(int index) => Color.HSVToRGB(index / 8f, 0.7f, 1f);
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
            public PlayerStats StatsOf(int index) => Stats[index];
            public IReadOnlyList<CoinSpawnPoint> CoinSpawns => World.CoinSpawns;
            public IReadOnlyList<BankSpot> BankSpots => World.BankSpots;
            public event Action Ticked;

            private void Update()
            {
                World.Step(new PlayerInput[World.CharacterCount]);
                Ticked?.Invoke();
            }
        }

        [UnityTest]
        public IEnumerator CaptureResultsWithStats()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.Ignore("-nographics では撮れない（xvfb と -force-glcore で動かす）");
            }
            OnGuiCapture.SetScreen(1920, 1080);
            yield return null;
            LogAssert.ignoreFailingMessages = true;
            yield return Shoot(4, false, "Results_4");
            yield return Shoot(8, true, "Results_8Teams");
            yield return Shoot(8, false, "Results_8");
            yield return Shoot(4, false, "Results_Ranked", true);
        }

        // エディタの中のキャラクターの一覧（ロゴを出すため）。
        private static CharacterRoster Roster()
        {
            Type database = Type.GetType("UnityEditor.AssetDatabase,UnityEditor", true);
            var guids = (string[])database.GetMethod("FindAssets", new[] { typeof(string) }).Invoke(null, new object[] { "t:CharacterRoster" });
            var path = (string)database.GetMethod("GUIDToAssetPath", new[] { typeof(string) }).Invoke(null, new object[] { guids[0] });
            return (CharacterRoster)database.GetMethod("LoadAssetAtPath", new[] { typeof(string), typeof(Type) }).Invoke(null, new object[] { path, typeof(CharacterRoster) });
        }

        private static IEnumerator Shoot(int count, bool teams, string name, bool ranked = false)
        {
            var rules = new MatchRules { CountdownTicks = 0, DurationTicks = 10, OvertimeTicks = 0, BankMoveIntervalTicks = 100000 };
            var terrain = new BoxTerrain().AddBox(-60f, -1f, 60f, 0f);
            var world = new SimWorld(terrain, null, null, rules, null, new[] { new BankSpot(new System.Numerics.Vector2(0f, 30f), true) });
            var stats = new PlayerStats[count];
            for (int i = 0; i < count; i++)
            {
                world.AddCharacter(new CharacterConfig(), new System.Numerics.Vector3(-20f + i * 5f, GroundY, 0f));
                if (teams)
                {
                    world.SetTeam(i, (byte)(i % 4 + 1));
                }
                CharacterState state = world.GetState(i);
                state.Coins.Banked = 40 + (count - i) * 23;
                state.Coins.Held = 7 * i;
                state.Combat.Knockouts = (count - i) % 4;
                state.Combat.Falls = i % 3;
                world.SetState(i, state);
                stats[i] = new PlayerStats
                {
                    Hits = 12 + i * 5,
                    Damage = 140 + i * 37,
                    MaxCombo = 2 + i,
                    Wires = 30 + i * 9,
                    CoinsEarned = 60 + i * 21,
                    CoinsBanked = 40 + (count - i) * 23,
                    TopSpeedCm = 2400 + i * 310,
                    Guards = i,
                    JustGuards = i % 2,
                    DamageTaken = 90 + ((i * 53) % 170),
                    Assists = (i * 3) % 4,
                };
            }

            var cameraObject = new GameObject("SnapshotCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.18f, 0.24f, 0.32f);
            var root = new GameObject("ResultsSnapshot");
            root.SetActive(false);
            SnapshotFeed feed = ranked ? root.AddComponent<RankedSnapshotFeed>() : root.AddComponent<SnapshotFeed>();
            feed.World = world;
            feed.Stats = stats;
            feed.Roster = Roster();
            var hud = root.AddComponent<MatchHud>();
            typeof(MatchHud).GetField("_source", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(hud, feed);
            root.SetActive(true);
            try
            {
                float start = Time.realtimeSinceStartup;
                while (!hud.ShowingResults && Time.realtimeSinceStartup - start < 30f)
                {
                    yield return null;
                }
                Assert.That(hud.ShowingResults, Is.True, "結果が出ない");
                // 札が出そろうまで待つ。
                start = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - start < 3f)
                {
                    yield return null;
                }
                OnGuiCapture.Save($"{Folder}/{name}_1.png", camera, Color.clear, hud);
                hud.Results.Turn(1);
                start = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - start < 0.6f)
                {
                    yield return null;
                }
                OnGuiCapture.Save($"{Folder}/{name}_2.png", camera, Color.clear, hud);
                Debug.Log($"MatchStatsSnapshotTests: {name} 縮めた倍率 {hud.ResultsScale}");
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(cameraObject);
            }
        }
    }
}
