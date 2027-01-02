using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Simulation;

namespace Airerage.Core.Tutorial
{
    /// <summary>チュートリアルが 1 ティックに見るもの（状態の写し。表示の側が毎ティック集めて渡す）。</summary>
    public struct TutorialObservation
    {
        /// <summary>自分。</summary>
        public CharacterState Player;

        /// <summary>自分の体の箱の半分の大きさ。</summary>
        public Vector3 PlayerHalf;

        /// <summary>的（ダミー）がいるか。</summary>
        public bool HasDummy;

        /// <summary>的（ダミー）。</summary>
        public CharacterState Dummy;

        /// <summary>フィールドのコイン（なければ null）。</summary>
        public IReadOnlyList<FieldCoin> Coins;
    }

    /// <summary>
    /// チュートリアルの進み具合（docs/23 T10-19。A-1）。状態を読むだけで、シミュレーションには何も書かない（ゲームの進み・チェックサムに
    /// 関係しない）。毎ティック Observe に状態の写しを渡し、今の手順の目標を満たしたら次の手順へ進む。
    /// - 数は手順を始めてからの分だけ数える（前の手順で当てた数・拾ったコインは持ち越さない）。
    /// - コインは「消えたコインのうち、最後にあった場所が自分の近く（CoinPickupReach）」を拾った数とする（ほかの理由で消えたコインを数えない）。
    /// - 撃破されて戦いの状態が元に戻っても、数が減ったら基準を取り直すだけで、手順は戻らない。
    /// </summary>
    public sealed class TutorialProgress
    {
        /// <summary>消えたコインを自分が拾ったとみなす距離（m。1 ティックに動く量とコインの拾える範囲より十分大きい）。</summary>
        public const float CoinPickupReach = 2.5f;

        private readonly IReadOnlyList<TutorialStep> _steps;
        private readonly Dictionary<int, Vector2> _coins = new Dictionary<int, Vector2>();
        private readonly List<int> _gone = new List<int>();
        private readonly HashSet<int> _present = new HashSet<int>();
        private bool _started;
        private int _lastDamagedTick;
        private int _guards;
        private int _banked;
        private bool _wasPulling;
        private int _sinceRelease = int.MaxValue;
        private int _skills;

        public TutorialProgress(IReadOnlyList<TutorialStep> steps)
        {
            if (steps == null || steps.Count == 0)
            {
                throw new ArgumentException("チュートリアルの手順がありません", nameof(steps));
            }
            _steps = steps;
        }

        /// <summary>手順の数。</summary>
        public int StepCount => _steps.Count;

        /// <summary>今の手順の番号（すべて終えたら StepCount）。</summary>
        public int StepIndex { get; private set; }

        /// <summary>すべての手順を終えたか。</summary>
        public bool Finished => StepIndex >= _steps.Count;

        /// <summary>今の手順（終えたら null）。</summary>
        public TutorialStep Current => Finished ? null : _steps[StepIndex];

        /// <summary>手順 index。</summary>
        public TutorialStep StepAt(int index) => _steps[index];

        /// <summary>今の手順までに出しておく物（手順を飛ばしても、飛ばした手順の物まで出る。終えたらすべて）。</summary>
        public TutorialProps Shown
        {
            get
            {
                if (Finished)
                {
                    return TutorialProps.All;
                }
                TutorialProps shown = TutorialProps.None;
                for (int i = 0; i <= StepIndex; i++)
                {
                    shown |= _steps[i].Reveals;
                }
                return shown;
            }
        }

        /// <summary>今の手順の数の進み（HitDummy・Guard・CollectCoins。UseSkills は出した技の数）。</summary>
        public int Count { get; private set; }

        /// <summary>今の手順を始めてからのティック（ヒントを出す時刻に使う）。</summary>
        public int StepTicks { get; private set; }

        /// <summary>始めてからのティック。</summary>
        public int TotalTicks { get; private set; }

        /// <summary>飛ばした手順の数。</summary>
        public int Skipped { get; private set; }

        /// <summary>今の手順で、特殊攻撃 1（Q）を出したか（UseSkills）。</summary>
        public bool UsedSpecial1 => (_skills & 1) != 0;

        /// <summary>今の手順で、特殊攻撃 2（E）を出したか（UseSkills）。</summary>
        public bool UsedSpecial2 => (_skills & 2) != 0;

        /// <summary>
        /// 1 ティック分の状態を見る。今の手順の目標を満たしたら次の手順へ進み、true を返す（終わった後は何もせず false）。
        /// </summary>
        public bool Observe(in TutorialObservation observation)
        {
            if (Finished)
            {
                return false;
            }
            if (!_started)
            {
                _started = true;
                TakeBaseline(observation);
            }
            StepTicks++;
            TotalTicks++;

            CharacterState player = observation.Player;
            int pickups = TrackCoins(observation);

            bool pulling = player.Wire.IsPulling;
            if (pulling)
            {
                _sinceRelease = int.MaxValue;
            }
            else if (_wasPulling)
            {
                _sinceRelease = 0;
            }
            else if (_sinceRelease < int.MaxValue)
            {
                _sinceRelease++;
            }
            _wasPulling = pulling;

            int hits = 0;
            if (observation.HasDummy)
            {
                // 当てられた時刻が後ろへ進んだときだけ数える（撃破や、的を出した・隠したときは時刻が 0 に戻る。それは当てた数ではない）。
                int damaged = observation.Dummy.Combat.LastDamagedTick;
                hits = damaged > _lastDamagedTick ? 1 : 0;
                _lastDamagedTick = damaged;
            }
            int guards = player.Combat.GuardedCount + player.Combat.JustGuardCount;
            int guarded = Math.Max(0, guards - _guards);
            _guards = guards;
            bool banked = player.Coins.Banked > _banked;
            _banked = player.Coins.Banked;

            TutorialStep step = Current;
            switch (step.Goal)
            {
                case TutorialGoal.ReachRing:
                    if ((!step.RequireWire || pulling) && BankRules.Touches(player.Position, observation.PlayerHalf, step.Target, step.Radius))
                    {
                        return Advance();
                    }
                    return false;
                case TutorialGoal.AttachWire:
                    return pulling && Advance();
                case TutorialGoal.Swing:
                    if (!pulling && !player.Grounded && _sinceRelease <= TutorialCourse.SwingWindowTicks
                        && Speed(player) >= step.Speed)
                    {
                        return Advance();
                    }
                    return false;
                case TutorialGoal.HitDummy:
                    return AddCount(hits, step.Count);
                case TutorialGoal.Guard:
                    return AddCount(guarded, step.Count);
                case TutorialGoal.CollectCoins:
                    return AddCount(pickups, step.Count);
                case TutorialGoal.UseSkills:
                    if (player.Action.Kind == ActionKind.Attack)
                    {
                        if (player.Action.Attack == AttackSlot.Special1)
                        {
                            _skills |= 1;
                        }
                        else if (player.Action.Attack == AttackSlot.Special2)
                        {
                            _skills |= 2;
                        }
                    }
                    Count = (UsedSpecial1 ? 1 : 0) + (UsedSpecial2 ? 1 : 0);
                    return _skills == 3 && Advance();
                case TutorialGoal.Bank:
                    return banked && Advance();
                default:
                    return false;
            }
        }

        /// <summary>今の手順を飛ばす（終えたことにして次へ）。終わった後は何もしない。</summary>
        public void Skip()
        {
            if (Finished)
            {
                return;
            }
            Skipped++;
            Advance();
        }

        /// <summary>空中の速さ（m/s。横と縦。奥行きは使わない）。</summary>
        public static float Speed(in CharacterState state)
        {
            return new Vector2(state.Velocity.X, state.Velocity.Y).Length();
        }

        private bool AddCount(int amount, int required)
        {
            if (amount <= 0)
            {
                return false;
            }
            Count = Math.Min(required, Count + amount);
            return Count >= required && Advance();
        }

        private bool Advance()
        {
            StepIndex++;
            StepTicks = 0;
            Count = 0;
            _skills = 0;
            return true;
        }

        private void TakeBaseline(in TutorialObservation observation)
        {
            _lastDamagedTick = observation.HasDummy ? observation.Dummy.Combat.LastDamagedTick : 0;
            _guards = observation.Player.Combat.GuardedCount + observation.Player.Combat.JustGuardCount;
            _banked = observation.Player.Coins.Banked;
            _wasPulling = observation.Player.Wire.IsPulling;
            _coins.Clear();
            if (observation.Coins != null)
            {
                foreach (FieldCoin coin in observation.Coins)
                {
                    _coins[coin.Id] = coin.Position;
                }
            }
        }

        // 前のティックにあって今はないコインのうち、最後にあった場所が自分の近くだったものの数。覚えている場所を今のティックの物にする。
        private int TrackCoins(in TutorialObservation observation)
        {
            IReadOnlyList<FieldCoin> coins = observation.Coins;
            _present.Clear();
            if (coins != null)
            {
                foreach (FieldCoin coin in coins)
                {
                    _present.Add(coin.Id);
                }
            }
            _gone.Clear();
            foreach (KeyValuePair<int, Vector2> pair in _coins)
            {
                if (!_present.Contains(pair.Key))
                {
                    _gone.Add(pair.Key);
                }
            }
            var center = new Vector2(observation.Player.Position.X, observation.Player.Position.Y);
            int picked = 0;
            foreach (int id in _gone)
            {
                if (Vector2.DistanceSquared(_coins[id], center) <= CoinPickupReach * CoinPickupReach)
                {
                    picked++;
                }
                _coins.Remove(id);
            }
            if (coins != null)
            {
                foreach (FieldCoin coin in coins)
                {
                    _coins[coin.Id] = coin.Position;
                }
            }
            return picked;
        }
    }
}
