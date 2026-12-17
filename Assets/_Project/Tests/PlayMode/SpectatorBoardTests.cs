using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// O-5 観戦の表示（docs/23 T10-22）: 観戦の人の画面の下の、全員の札の帯（SpectatorBoardHud）。順位の順に並べ、技のクールタイムと
    /// 必殺技のゲージを全員分出す。帯を出している間は、下の技の札（SkillHud）を出さない。状態を読むだけ。
    /// </summary>
    public sealed class SpectatorBoardTests
    {
        // 状態を手で書き換える読み取り口。観戦の帯の相手（ISpectatorBoard）も兼ねる。
        private sealed class BoardFeed : MonoBehaviour, ISimulationFeed, ISpectatorBoard
        {
            public CharacterState[] States = new CharacterState[0];
            public MatchRules MatchRules = new MatchRules { CountdownTicks = 0, DurationTicks = 36000 };
            public int Tick = 100;
            public bool BoardShown = true;
            public int Viewed;

            public int CharacterCount => States.Length;
            public int LocalCharacter => Viewed;
            public CharacterState GetState(int index) => States[index];
            public CharacterConfig GetConfig(int index) => new CharacterConfig();
            public CharacterConfigAsset CharacterOf(int index) => null;
            public string LabelOf(int index) => $"P{index + 1}";
            public Color ColorOf(int index) => Color.white;
            public int CurrentTick => Tick;
            public MatchRules Rules => MatchRules;
            public MatchState Match => MatchState.None;
            public CoinField Coins => null;
            public Airerage.Core.Objects.WorldObjects Objects => null;
            public IReadOnlyList<StagePlatform> Platforms => null;
            public IReadOnlyList<StageTrap> Traps => null;
            public StageState Stage => null;
            public IReadOnlyList<StageZone> Zones => new StageZone[0];
            public IReadOnlyList<StageZone> ActiveZones => new StageZone[0];
            public bool TryGetClone(int index, out CharacterState clone)
            {
                clone = default;
                return false;
            }
            public PlayerStats StatsOf(int index) => default;
            public IReadOnlyList<CoinSpawnPoint> CoinSpawns => new CoinSpawnPoint[0];
            public IReadOnlyList<BankSpot> BankSpots => new BankSpot[0];
            public event Action Ticked;
            public ICollisionQuery Collision => null;
            public StageBounds? Bounds => new StageBounds(-30f, -20f, 30f, 40f);

            public bool SpectatorBoardShown => BoardShown;
            public int ViewedPlayer => Viewed;

            public void ViewPlayer(int index)
            {
                Viewed = index;
            }

            private void Update()
            {
                Tick++;
                Ticked?.Invoke();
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

        private static CharacterState Player(int banked)
        {
            var state = new CharacterState();
            state.Coins.Banked = banked;
            return state;
        }

        [UnityTest]
        public IEnumerator Board_ListsEveryoneInRankOrder_WithTheirSkills_AndReplacesTheSkillPlates()
        {
            var root = new GameObject("SpectatorBoardTest");
            root.SetActive(false);
            var feed = root.AddComponent<BoardFeed>();
            feed.States = new[] { Player(10), Player(50), Player(0), Player(30) };
            // 2 番の人は必殺技のゲージがいっぱい、4 番の人は Q のクールタイムが 2 秒残っている。
            feed.States[1].Combat.Gauge = CombatTuning.MaxGauge;
            int cooldown = 2 * Airerage.Core.Common.SimTime.TicksPerSecond;
            feed.States[3].Combat.Special1CooldownTicksLeft = cooldown;
            feed.Viewed = 2;
            var board = root.AddComponent<SpectatorBoardHud>();
            Set(board, "_source", feed);
            var skills = root.AddComponent<SkillHud>();
            Set(skills, "_source", feed);
            try
            {
                root.SetActive(true);
                yield return Frames(3);

                Assert.That(board.Shown, Is.True, "観戦の帯が出ていない");
                CollectionAssert.AreEqual(new[] { 1, 3, 0, 2 }, board.Order, "確定コインの多い順に並んでいない");
                SkillHud.Slot super = board.SlotOf(1, 2);
                Assert.That(super, Is.Not.Null);
                Assert.That(super.Fill, Is.EqualTo(1f).Within(0.001f), "必殺技のゲージがいっぱいに出ていない");
                Assert.That(super.Text, Is.EqualTo(SkillHud.PercentText(CombatTuning.MaxGauge)));
                Assert.That(super.Line, Is.GreaterThan(0f), "必殺技を出せるゲージの量の線がない");
                SkillHud.Slot q = board.SlotOf(3, 0);
                Assert.That(q.Ready, Is.False, "クールタイムの間に使えることになっている");
                Assert.That(q.Text, Is.EqualTo((cooldown * Airerage.Core.Common.SimTime.DeltaTime).ToString("0.0")), "Q の残りの秒数が出ていない");
                Assert.That(q.Fill, Is.LessThan(1f), "クールタイムのたまった分が出ていない");
                Assert.That(board.SlotOf(0, 0).Ready, Is.True, "クールタイムのない Q が使えることになっていない");
                Assert.That(skills.SlotOf(0).Shown, Is.False, "帯を出している間に下の技の札が出ている");

                // 順位が変わると並べ直す。
                feed.States[2].Coins.Banked = 80;
                yield return Frames(2);
                CollectionAssert.AreEqual(new[] { 2, 1, 3, 0 }, board.Order, "順位が変わっても並べ直していない");

                // 帯を隠すと、元の下の技の札（追っている人の札）に戻る。
                feed.BoardShown = false;
                yield return Frames(2);
                Assert.That(board.Shown, Is.False);
                Assert.That(skills.SlotOf(0).Shown, Is.True, "帯を隠しても下の技の札が戻らない");
                Assert.That(skills.SlotOf(2).Text, Is.EqualTo(SkillHud.PercentText(0)), "追っている人（3 番）の札になっていない");
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        [Test]
        public void FitScale_GrowsAFewCards_AndShrinksEight_ToTheBandWidth()
        {
            Assert.That(SpectatorBoardHud.FitScale(1880f, 2, 0), Is.EqualTo(1.15f).Within(0.0001f), "2 人なら少し大きくする（上限まで）");
            float eight = SpectatorBoardHud.FitScale(1880f, 8, 1);
            float used = 8 * SpectatorBoardHud.BaseWidth * eight + 7 * 8f + 22f;
            Assert.That(used, Is.LessThanOrEqualTo(1880f + 0.01f), "8 人の札が帯の幅に収まらない");
            Assert.That(eight, Is.LessThan(1f), "8 人の札を縮めていない");
            Assert.That(SpectatorBoardHud.FitScale(1880f, 0, 0), Is.EqualTo(1f));
        }

        [Test]
        public void Enabled_IsRemembered_AndStartsOn()
        {
            const string key = "Airerage.Spectator.Board";
            bool had = PlayerPrefs.HasKey(key);
            int saved = PlayerPrefs.GetInt(key, 1);
            try
            {
                PlayerPrefs.DeleteKey(key);
                Assert.That(SpectatorBoardHud.Enabled, Is.True, "初めは帯を出す");
                SpectatorBoardHud.Enabled = false;
                Assert.That(SpectatorBoardHud.Enabled, Is.False);
                SpectatorBoardHud.Enabled = true;
                Assert.That(SpectatorBoardHud.Enabled, Is.True);
            }
            finally
            {
                if (had)
                {
                    PlayerPrefs.SetInt(key, saved);
                }
                else
                {
                    PlayerPrefs.DeleteKey(key);
                }
                PlayerPrefs.Save();
            }
        }
    }
}
