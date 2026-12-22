using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Core.Tests.Support;
using Airerage.Core.Wire;
using NUnit.Framework;

namespace Airerage.Core.Tests.Match
{
    /// <summary>
    /// 試合の成績と称号（U-3。docs/23_quality_up_plan.md 6.14）: 成績は試合の間だけ、命中・コインの取引・状態から数える。巻き戻しで一緒に戻り、
    /// 二重に数えない。称号は成績と撃破の数だけから決まり、同点は全員、全員が同じなら出さない、1 人 2 つまで、抜けた人は除く。
    /// </summary>
    public class MatchStatsTests
    {
        private const float GroundY = 0.91f;
        private static readonly PlayerInput Attack = new PlayerInput(0, 0, InputButtons.Attack);
        private static readonly StageBounds Bounds = new StageBounds(-20f, -10f, 20f, 30f);

        private static SimWorld World(MatchRules rules = null)
        {
            var world = new SimWorld(TestArenas.Ground(), Bounds, null, rules ?? MatchRules.FreePlay());
            world.AddCharacter(new CharacterConfig(), new Vector3(0f, GroundY, 0f), 1);
            world.AddCharacter(new CharacterConfig(), new Vector3(1.6f, GroundY, 0f), -1);
            world.Step(new PlayerInput[2]);
            return world;
        }

        private static HitRecord Hit(int attacker, int victim, int damage, HitResult result = HitResult.Hit)
        {
            var data = new AttackHit { Damage = damage };
            return new HitRecord(attacker, victim, AttackSlot.Ground, 0, data, 1, new AttackPower(1f, 0), result);
        }

        private static CoinEvent Coin(CoinEventKind kind, int character, int amount)
        {
            return new CoinEvent(new CoinEventId(1, kind, character), character, -1, amount, Vector2.Zero);
        }

        private static List<PlayerStats> Empty(int count)
        {
            var stats = new List<PlayerStats>();
            for (int i = 0; i < count; i++)
            {
                stats.Add(default);
            }
            return stats;
        }

        [Test]
        public void AHit_CountsForTheAttacker_WithTheDamageAndTheCombo()
        {
            SimWorld world = World();
            world.Step(new[] { Attack, default });
            int damage = 0;
            for (int t = 0; t < 60; t++)
            {
                world.Step(new PlayerInput[2]);
                foreach (HitRecord hit in world.LastHits)
                {
                    damage += hit.Result == HitResult.Hit ? hit.Damage : 0;
                }
            }
            Assert.That(damage, Is.GreaterThan(0), "前提: 地上技が当たる");
            PlayerStats attacker = world.GetStats(0);
            Assert.That(attacker.Hits, Is.GreaterThanOrEqualTo(1));
            Assert.That(attacker.Damage, Is.EqualTo(damage), "威力の合計");
            Assert.That(attacker.MaxCombo, Is.EqualTo(attacker.Hits), "地上技の段はつながってコンボになる");
            Assert.That(world.GetStats(1).Hits, Is.EqualTo(0), "当たった人に数えた");
            Assert.That(world.Stats.Count, Is.EqualTo(2));
        }

        [Test]
        public void GuardsAndJustGuards_CountForTheDefender()
        {
            List<PlayerStats> stats = Empty(2);
            var states = new CharacterState[2];
            MatchStatsRules.Step(stats, states, null, new[] { Hit(0, 1, 5, HitResult.Guarded), Hit(0, 1, 5, HitResult.JustGuarded) }, null, 100, true);
            Assert.That(stats[1].Guards, Is.EqualTo(1));
            Assert.That(stats[1].JustGuards, Is.EqualTo(1));
            Assert.That(stats[0].Hits, Is.EqualTo(0), "ガードされた攻撃を当てた数に入れた");
            Assert.That(stats[0].Damage, Is.EqualTo(0));
        }

        [Test]
        public void Hits_FromOutsideOrOnSelf_AreIgnored()
        {
            List<PlayerStats> stats = Empty(2);
            var states = new CharacterState[2];
            // 地面に立たせる（飛び続けた時間を数えないように）。
            states[0].Grounded = true;
            states[1].Grounded = true;
            MatchStatsRules.Step(stats, states, null, new[] { Hit(-1, 1, 5), Hit(1, 1, 5), Hit(0, 7, 5), Hit(5, 0, 5) }, null, 100, true);
            Assert.That(stats[0], Is.EqualTo(default(PlayerStats)));
            Assert.That(stats[1], Is.EqualTo(default(PlayerStats)));
        }

        [Test]
        public void FatalHits_CountForTheAttacker_ButNotWhenGuarded()
        {
            List<PlayerStats> stats = Empty(2);
            var states = new CharacterState[2];
            var data = new AttackHit { Damage = 12 };
            var fatal = new AttackPower(1.5f, 0, 0, true);
            MatchStatsRules.Step(stats, states, null, new[]
            {
                new HitRecord(0, 1, AttackSlot.AirSide, 0, data, 1, fatal),
                new HitRecord(0, 1, AttackSlot.AirSide, 0, data, 1, fatal, HitResult.Guarded),
                Hit(0, 1, 5),
            }, null, 100, true);
            Assert.That(stats[0].Fatals, Is.EqualTo(1), "ガードされた FATAL を数えた");
            Assert.That(stats[0].Hits, Is.EqualTo(2));
            Assert.That(stats[1].Fatals, Is.EqualTo(0));
        }

        [Test]
        public void AirTime_CountsWhileOffTheGround_AndKeepsTheLongest()
        {
            List<PlayerStats> stats = Empty(1);
            var states = new CharacterState[1];
            for (int t = 0; t < 30; t++)
            {
                MatchStatsRules.Step(stats, states, null, null, null, 100 + t, true);
            }
            Assert.That(stats[0].AirTicks, Is.EqualTo(30));
            Assert.That(stats[0].LongestAirTicks, Is.EqualTo(30));
            // のけぞりと壁の張り付きの間は続ける。
            states[0].Action.Kind = ActionKind.Hitstun;
            states[0].WallSide = 1;
            MatchStatsRules.Step(stats, states, null, null, null, 200, true);
            Assert.That(stats[0].AirTicks, Is.EqualTo(31), "のけぞり・壁で途切れた");
            // 地面に立つと 0 から。いちばん長い値は残る。
            states[0] = default;
            states[0].Grounded = true;
            MatchStatsRules.Step(stats, states, null, null, null, 201, true);
            Assert.That(stats[0].AirTicks, Is.EqualTo(0));
            Assert.That(stats[0].LongestAirTicks, Is.EqualTo(31));
            for (int t = 0; t < 5; t++)
            {
                states[0].Grounded = false;
                MatchStatsRules.Step(stats, states, null, null, null, 202 + t, true);
            }
            Assert.That(stats[0].AirTicks, Is.EqualTo(5));
            Assert.That(stats[0].LongestAirTicks, Is.EqualTo(31), "短い記録で上書きした");
            // 梯子・復帰待ち・捕まっている間は続けない。
            states[0].OnLadder = true;
            MatchStatsRules.Step(stats, states, null, null, null, 300, true);
            Assert.That(stats[0].AirTicks, Is.EqualTo(0), "梯子");
            states[0].OnLadder = false;
            states[0].Combat.RespawnTicksLeft = 10;
            MatchStatsRules.Step(stats, states, null, null, null, 301, true);
            Assert.That(stats[0].AirTicks, Is.EqualTo(0), "復帰待ち");
            states[0].Combat.RespawnTicksLeft = 0;
            states[0].Combat.CaptureTicks = 4;
            MatchStatsRules.Step(stats, states, null, null, null, 302, true);
            Assert.That(stats[0].AirTicks, Is.EqualTo(0), "捕まっている");
            // 試合の外は数えない。
            states[0].Combat.CaptureTicks = 0;
            MatchStatsRules.Step(stats, states, null, null, null, 303, false);
            Assert.That(stats[0].AirTicks, Is.EqualTo(0));
        }

        [Test]
        public void Coins_CountEarningsAndBanking_ButNotMovesOrDrops()
        {
            List<PlayerStats> stats = Empty(2);
            var states = new CharacterState[2];
            var events = new[]
            {
                Coin(CoinEventKind.Pickup, 0, 5), Coin(CoinEventKind.DamageReward, 0, 3), Coin(CoinEventKind.ChainBonus, 0, 2),
                Coin(CoinEventKind.Bank, 0, 7), Coin(CoinEventKind.HitDrop, 0, 4), Coin(CoinEventKind.Deposit, 0, 1),
                Coin(CoinEventKind.Spawn, -1, 9), Coin(CoinEventKind.KoReward, 1, 20), Coin(CoinEventKind.RayBank, 1, 6),
            };
            MatchStatsRules.Step(stats, states, null, null, events, 100, true);
            Assert.That(stats[0].CoinsEarned, Is.EqualTo(10), "拾った・報酬・連鎖");
            Assert.That(stats[0].ChainCoins, Is.EqualTo(2), "連鎖のボーナス");
            Assert.That(stats[0].CoinsBanked, Is.EqualTo(7));
            Assert.That(stats[1].CoinsEarned, Is.EqualTo(20));
            Assert.That(stats[1].CoinsBanked, Is.EqualTo(6), "コズミックレイの確定");
        }

        [Test]
        public void DamageTaken_AndAssists_AreCounted()
        {
            List<PlayerStats> stats = Empty(4);
            var states = new CharacterState[4];
            MatchStatsRules.Step(stats, states, null, new[] { Hit(1, 0, 6), Hit(2, 0, 4), Hit(3, 0, 9, HitResult.Guarded) }, null, 100, true);
            Assert.That(stats[0].DamageTaken, Is.EqualTo(10), "ガードした攻撃は数えない");
            Assert.That(stats[1].DamageTaken, Is.EqualTo(0));

            // 手柄は 1。10 秒以内に当てていた 2 はアシスト、ガードされた 3 は数えない。
            var knockout = new[] { new KnockoutRecord(0, 1, Vector2.Zero) };
            MatchStatsRules.Step(stats, states, null, null, null, 100 + MatchStatsRules.AssistWindowTicks, true, knockout);
            Assert.That(stats[2].Assists, Is.EqualTo(1));
            Assert.That(stats[1].Assists, Is.EqualTo(0), "手柄の人にアシストも付いた");
            Assert.That(stats[3].Assists, Is.EqualTo(0));

            // 前の撃破の前に当てた攻撃は、次の撃破には数えない。
            MatchStatsRules.Step(stats, states, null, null, null, 101 + MatchStatsRules.AssistWindowTicks, true, knockout);
            Assert.That(stats[2].Assists, Is.EqualTo(1), "1 回の攻撃で 2 回アシストした");

            // 10 秒より前の攻撃は数えない。
            MatchStatsRules.Step(stats, states, null, new[] { Hit(2, 0, 4) }, null, 2000, true);
            MatchStatsRules.Step(stats, states, null, null, null, 2001 + MatchStatsRules.AssistWindowTicks, true, knockout);
            Assert.That(stats[2].Assists, Is.EqualTo(1), "10 秒より前の攻撃を数えた");
        }

        [Test]
        public void Wires_CountOnlyWhenTheyAttach()
        {
            List<PlayerStats> stats = Empty(2);
            var states = new CharacterState[2];
            states[0].Wire.Phase = WirePhase.Attached;
            states[1].Wire.Phase = WirePhase.Attached;
            var before = new CharacterState[2];
            before[0].Wire.Phase = WirePhase.Firing;
            before[1].Wire.Phase = WirePhase.Attached;
            MatchStatsRules.Step(stats, states, before, null, null, 100, true);
            Assert.That(stats[0].Wires, Is.EqualTo(1), "つないだ");
            Assert.That(stats[1].Wires, Is.EqualTo(0), "つないだままを数えた");
        }

        [Test]
        public void Moves_CountWhenAnAttackStarts()
        {
            List<PlayerStats> stats = Empty(4);
            var before = new CharacterState[4];
            var states = new CharacterState[4];
            // 0: 技を始めた。1: 同じ攻撃の続き（数えない）。2: 攻撃→攻撃のキャンセルで同じ種類を出し直した。3: 番号だけ進んで攻撃していない。
            for (int i = 0; i < 4; i++)
            {
                before[i].Combat.AttackSerial = 5;
                states[i].Combat.AttackSerial = 6;
                states[i].Action.Kind = ActionKind.Attack;
            }
            states[0].Action.Attack = AttackSlot.Special1;
            states[1].Combat.AttackSerial = 5;
            before[1].Action.Kind = ActionKind.Attack;
            states[1].Action.Attack = AttackSlot.Ground;
            before[2].Action.Kind = ActionKind.Attack;
            before[2].Action.Attack = AttackSlot.AirSide;
            states[2].Action.Attack = AttackSlot.AirSide;
            states[3].Action.Kind = ActionKind.Free;
            MatchStatsRules.Step(stats, states, before, null, null, 100, true);
            Assert.That(stats[0].UsesSpecial1, Is.EqualTo(1), "技を始めた");
            Assert.That(stats[0].UsesOf(AttackSlot.Special1), Is.EqualTo(1));
            Assert.That(stats[1].UsesOf(AttackSlot.Ground), Is.EqualTo(0), "攻撃の続きを数えた");
            Assert.That(stats[2].UsesAirSide, Is.EqualTo(1), "出し直しを数えない");
            for (int slot = 0; slot < PlayerStats.MoveSlots; slot++)
            {
                Assert.That(stats[3].UsesOf((AttackSlot)slot), Is.EqualTo(0), "攻撃していないのに数えた");
            }
        }

        [Test]
        public void Moves_AreCounted_InTheWorld_OncePerAttack()
        {
            SimWorld world = World();
            world.Step(new[] { Attack, default });
            for (int t = 0; t < 90; t++)
            {
                world.Step(new PlayerInput[2]);
            }
            Assert.That(world.GetStats(0).UsesGround, Is.EqualTo(1), "地上技を 1 回出した");
            Assert.That(world.GetStats(1).UsesGround, Is.EqualTo(0));
        }

        [Test]
        public void TopSpeed_CountsOwnMovement_ButNotKnockback()
        {
            List<PlayerStats> stats = Empty(3);
            var states = new CharacterState[3];
            states[0].Velocity = new Vector3(30f, 40f, 0f);
            states[1].Velocity = new Vector3(40f, 0f, 0f);
            states[1].Action.Kind = ActionKind.Hitstun;
            states[2].Velocity = new Vector3(40f, 0f, 0f);
            states[2].Combat.HasLastAttacker = true;
            states[2].Combat.LastDamagedTick = 100 - MatchStatsRules.SpeedGraceTicks + 1;
            MatchStatsRules.Step(stats, states, null, null, null, 100, true);
            Assert.That(stats[0].TopSpeedCm, Is.EqualTo(5000));
            Assert.That(stats[0].TopSpeed, Is.EqualTo(50f).Within(1e-4f));
            Assert.That(stats[1].TopSpeedCm, Is.EqualTo(0), "のけぞりの速さを数えた");
            Assert.That(stats[2].TopSpeedCm, Is.EqualTo(0), "攻撃を受けた直後の速さを数えた");

            states[2].Combat.LastDamagedTick = 100 - MatchStatsRules.SpeedGraceTicks;
            states[0].Velocity = new Vector3(1f, 0f, 0f);
            MatchStatsRules.Step(stats, states, null, null, null, 100, true);
            Assert.That(stats[2].TopSpeedCm, Is.EqualTo(4000), "しばらくたてば数える");
            Assert.That(stats[0].TopSpeedCm, Is.EqualTo(5000), "いちばん速い速さを遅い速さで上書きした");
        }

        [Test]
        public void NothingIsCounted_OutsideTheMatch()
        {
            List<PlayerStats> stats = Empty(2);
            var states = new CharacterState[2];
            states[0].Velocity = new Vector3(10f, 0f, 0f);
            MatchStatsRules.Step(stats, states, null, new[] { Hit(0, 1, 5) }, new[] { Coin(CoinEventKind.Pickup, 0, 5) }, 100, false);
            Assert.That(stats[0], Is.EqualTo(default(PlayerStats)));

            // カウントダウンの間（入力を無視する）は 0 のまま。
            var rules = new MatchRules { CountdownTicks = 120, DurationTicks = 600, Seed = 3 };
            SimWorld world = World(rules);
            for (int t = 0; t < 100; t++)
            {
                world.Step(new[] { Attack, default });
            }
            Assert.That(world.GetStats(0), Is.EqualTo(default(PlayerStats)));
        }

        [Test]
        public void Rollback_RestoresTheStats_WithoutCountingTwice()
        {
            SimWorld straight = World();
            SimWorld rolled = World();
            var saved = new WorldSnapshot();
            PlayerInput[][] script = Script(240);
            for (int t = 0; t < script.Length; t++)
            {
                straight.Step(script[t]);
            }
            for (int t = 0; t < 60; t++)
            {
                rolled.Step(script[t]);
            }
            rolled.SaveTo(saved);
            PlayerStats atSave = rolled.GetStats(0);
            // 違う入力で進めてから巻き戻す（予測が外れた）。
            for (int t = 60; t < 150; t++)
            {
                rolled.Step(new[] { Attack, Attack });
            }
            rolled.LoadFrom(saved);
            Assert.That(rolled.GetStats(0), Is.EqualTo(atSave), "巻き戻しで成績が戻らない");
            Assert.That(saved.GetStats(0), Is.EqualTo(atSave));
            for (int t = 60; t < script.Length; t++)
            {
                rolled.Step(script[t]);
            }
            Assert.That(straight.GetStats(0).Hits, Is.GreaterThan(0), "前提: 当たる");
            for (int i = 0; i < 2; i++)
            {
                Assert.That(rolled.GetStats(i), Is.EqualTo(straight.GetStats(i)), $"{i}: 巻き戻して計算し直すと成績が変わる（二重に数えた）");
            }
            Assert.That(rolled.Checksum(), Is.EqualTo(straight.Checksum()));
        }

        // 0 が攻撃とジャンプをくり返し、1 はときどき攻撃する台本。
        private static PlayerInput[][] Script(int ticks)
        {
            var script = new PlayerInput[ticks][];
            for (int t = 0; t < ticks; t++)
            {
                PlayerInput a = t % 40 == 0 ? Attack : t % 40 == 20 ? new PlayerInput(1, 0, InputButtons.Jump) : default;
                PlayerInput b = t % 90 == 45 ? Attack : default;
                script[t] = new[] { a, b };
            }
            return script;
        }

        private static CharacterState Player(int knockouts = 0, int falls = 0, bool left = false)
        {
            var state = new CharacterState();
            state.Combat.Knockouts = knockouts;
            state.Combat.Falls = falls;
            state.Combat.HasLeft = left;
            return state;
        }

        [Test]
        public void Awards_GoToTheBest_AndTiesShare()
        {
            var stats = new[]
            {
                new PlayerStats { Damage = 50, CoinsEarned = 10, Hits = 9, Wires = 3 },
                new PlayerStats { Damage = 20, CoinsEarned = 40, Hits = 2, Wires = 8 },
                new PlayerStats { Damage = 20, CoinsEarned = 0, Hits = 2, Wires = 8 },
            };
            var states = new[] { Player(knockouts: 2), Player(), Player(falls: 1) };
            MatchAward[][] awards = MatchAwards.Decide(stats, states);
            Assert.That(awards[0], Is.EqualTo(new[] { MatchAward.Mvp, MatchAward.KoKing }), "MVP（50 + 40 + 10）と撃破");
            Assert.That(awards[1], Is.EqualTo(new[] { MatchAward.CoinKing, MatchAward.WireMaster }), "コインと、同点のワイヤー");
            Assert.That(awards[2], Is.EqualTo(new[] { MatchAward.WireMaster }), "同点のワイヤーは 2 人とも");
            Assert.That(MatchAwards.MvpScore(stats[0], states[0]), Is.EqualTo(50 + 2 * MatchAwards.KoPoints + 10));
        }

        [Test]
        public void Awards_AreLimitedPerPlayer_AndSkipEveryoneTied()
        {
            var stats = new[]
            {
                new PlayerStats { Damage = 90, CoinsEarned = 90, CoinsBanked = 90, MaxCombo = 9, TopSpeedCm = 900, Wires = 5, Hits = 9 },
                new PlayerStats { Damage = 1, CoinsEarned = 1, CoinsBanked = 1, MaxCombo = 1, TopSpeedCm = 100, Wires = 5, Hits = 1 },
            };
            var states = new[] { Player(knockouts: 3), Player() };
            MatchAward[][] awards = MatchAwards.Decide(stats, states);
            Assert.That(awards[0].Length, Is.EqualTo(MatchAwards.MaxPerPlayer), "上限を超えた");
            Assert.That(awards[0], Is.EqualTo(new[] { MatchAward.Mvp, MatchAward.KoKing }), "大事な順");
            Assert.That(awards[1], Is.Empty, "全員が同じワイヤーの数で称号を出した、または上限で外れた称号を次の人に回した");
        }

        [Test]
        public void Awards_NeedMinimums_AndActivityForSurvivor()
        {
            var stats = new[]
            {
                new PlayerStats { MaxCombo = 2, Hits = 3 },
                new PlayerStats { MaxCombo = 1, Hits = 1 },
                new PlayerStats(),
            };
            var states = new[] { Player(falls: 2), Player(falls: 1), Player(falls: 0) };
            MatchAward[][] awards = MatchAwards.Decide(stats, states);
            Assert.That(awards[0], Has.No.Member(MatchAward.ComboArtist), "コンボの数が足りないのに出した");
            Assert.That(awards[0], Has.No.Member(MatchAward.Skydiver), "撃破された数が足りないのに出した");
            Assert.That(awards[2], Has.No.Member(MatchAward.Survivor), "何もしなかった人に SURVIVOR");
            Assert.That(awards[1], Has.Member(MatchAward.Survivor), "動いた人の中でいちばん撃破されなかった");

            stats[0].MaxCombo = MatchAwards.MinimumCombo;
            states[0].Combat.Falls = MatchAwards.MinimumFalls;
            awards = MatchAwards.Decide(stats, states);
            Assert.That(awards[0], Has.Member(MatchAward.Skydiver));
        }

        [Test]
        public void Awards_SkipPlayersWhoLeft_AndNeedTwoPlayers()
        {
            var stats = new[] { new PlayerStats { Damage = 90, Hits = 3 }, new PlayerStats { Damage = 10, Hits = 1 } };
            var states = new[] { Player(left: true), Player() };
            MatchAward[][] awards = MatchAwards.Decide(stats, states);
            Assert.That(awards[0], Is.Empty, "抜けた人に称号");
            Assert.That(awards[1], Is.Empty, "1 人しかいないのに称号");

            stats = new[] { new PlayerStats { Damage = 90, Hits = 3 }, new PlayerStats { Damage = 10, Hits = 1 }, new PlayerStats { Damage = 50, Hits = 2 } };
            states = new[] { Player(left: true), Player(), Player() };
            awards = MatchAwards.Decide(stats, states);
            Assert.That(awards[2], Has.Member(MatchAward.HeavyHitter), "抜けた人を除いて、いちばん");
            Assert.That(awards[0], Is.Empty);
        }
    }
}
