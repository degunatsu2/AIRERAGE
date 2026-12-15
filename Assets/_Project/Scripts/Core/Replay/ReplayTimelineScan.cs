using System;
using System.Collections.Generic;
using Airerage.Core.Match;
using Airerage.Core.Simulation;

namespace Airerage.Core.Replay
{
    /// <summary>リプレイのタイムラインの印の種類（docs/23_quality_up_plan.md T10-10）。</summary>
    public enum ReplayMarkKind : byte
    {
        /// <summary>カウントダウンが終わって試合が始まった。</summary>
        Start = 0,

        /// <summary>だれかが撃破された（Player が撃破された人、Attacker が手柄の人。分からなければ -1）。</summary>
        Knockout = 1,

        /// <summary>アディショナルタイムに入った。</summary>
        Overtime = 2,

        /// <summary>試合が終わった。</summary>
        Finish = 3,
    }

    /// <summary>リプレイのタイムラインの印（再生の位置と、だれの出来事か）。</summary>
    public struct ReplayMark : IEquatable<ReplayMark>
    {
        /// <summary>出来事が起きた後の再生の位置（記録の始めからのティックの数）。</summary>
        public int Position;

        public ReplayMarkKind Kind;

        /// <summary>出来事の人（撃破された人。なければ -1）。</summary>
        public int Player;

        /// <summary>撃破の手柄の人（分からなければ -1）。</summary>
        public int Attacker;

        public ReplayMark(int position, ReplayMarkKind kind, int player = -1, int attacker = -1)
        {
            Position = position;
            Kind = kind;
            Player = player;
            Attacker = attacker;
        }

        public bool Equals(ReplayMark other)
        {
            return Position == other.Position && Kind == other.Kind && Player == other.Player && Attacker == other.Attacker;
        }

        public override bool Equals(object obj) => obj is ReplayMark other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Position, (int)Kind, Player, Attacker);

        public override string ToString() => $"{Kind}@{Position}(P{Player + 1}<-P{Attacker + 1})";
    }

    /// <summary>
    /// リプレイを先に終わりまで読み進める（docs/23_quality_up_plan.md T10-10）。見ている再生とは別のワールドで、フレームごとに少しずつ:
    /// - タイムラインの印（試合の始まり・撃破・アディショナルタイム・終わり）を集める（SC2 や Overwatch のリプレイのように、見どころへ飛べる）。
    /// - 見ている再生（viewer）のキーフレームの間隔ごとに、その位置の状態を viewer に渡す（まだ見ていない所へも、すぐ飛べる）。
    /// - チェックサムを終わりまで照らし合わせ、この版で結果が合わない記録を、見ている所まで来る前に知らせる。
    /// 状態を読むだけで、見ている再生のワールドには触れない（キーフレームは写しを渡す）。
    /// </summary>
    public sealed class ReplayTimelineScan
    {
        private readonly MatchPlayback _scan;
        private readonly MatchPlayback _viewer;
        private readonly List<ReplayMark> _marks = new List<ReplayMark>();
        private readonly int[] _falls;
        private readonly int[] _knockouts;
        private readonly List<int> _fallen = new List<int>();
        private readonly List<int> _scorers = new List<int>();
        private MatchPhase _phase;

        /// <param name="scan">見ている再生とは別に、同じ記録を同じ設定で作ったワールドの再生（まだ進めていない）。</param>
        /// <param name="viewer">キーフレームを渡す、見ている再生（なくてもよい）。</param>
        public ReplayTimelineScan(MatchPlayback scan, MatchPlayback viewer = null)
        {
            _scan = scan ?? throw new ArgumentNullException(nameof(scan));
            if (viewer != null)
            {
                if (ReferenceEquals(viewer, scan) || ReferenceEquals(viewer.World, scan.World))
                {
                    throw new ArgumentException("先読みは、見ている再生とは別のワールドで行います", nameof(viewer));
                }
                if (!ReferenceEquals(viewer.Recording, scan.Recording))
                {
                    throw new ArgumentException("先読みと見ている再生の記録が違います", nameof(viewer));
                }
            }
            if (scan.Position != 0)
            {
                throw new ArgumentException("先読みは記録の始めから行います", nameof(scan));
            }
            _viewer = viewer;
            int count = scan.World.CharacterCount;
            _falls = new int[count];
            _knockouts = new int[count];
            for (int p = 0; p < count; p++)
            {
                CharacterState state = scan.World.GetState(p);
                _falls[p] = state.Combat.Falls;
                _knockouts[p] = state.Combat.Knockouts;
            }
            _phase = scan.World.Phase;
        }

        /// <summary>集めた印（再生の位置の順）。</summary>
        public IReadOnlyList<ReplayMark> Marks => _marks;

        /// <summary>読み進めた位置（0〜TickCount）。</summary>
        public int Position => _scan.Position;

        /// <summary>終わりまで読んだか。</summary>
        public bool Done => _scan.IsAtEnd;

        /// <summary>読み進めた割合（0〜1）。</summary>
        public float Progress => _scan.Recording.TickCount == 0 ? 1f : (float)_scan.Position / _scan.Recording.TickCount;

        /// <summary>この版で結果が合わなかった位置（合っていれば -1）。</summary>
        public int DivergedAt => _scan.DivergedAt;

        /// <summary>最大 maxTicks ティック読み進める。終わりまで読んだら true。</summary>
        public bool Advance(int maxTicks)
        {
            for (int i = 0; i < maxTicks && _scan.Step(); i++)
            {
                Observe();
                if (_viewer != null && _scan.Position % _viewer.KeyframeInterval == 0 && !_viewer.HasKeyframe(_scan.Position))
                {
                    _viewer.AddKeyframe(_scan.Position, _scan.World);
                }
            }
            return Done;
        }

        // 1 ティック進んだ後の様子を見て、印を加える。
        private void Observe()
        {
            SimWorld world = _scan.World;
            int position = _scan.Position;
            MatchPhase phase = world.Phase;
            if (phase != _phase)
            {
                if (_phase == MatchPhase.Countdown && phase != MatchPhase.Countdown)
                {
                    _marks.Add(new ReplayMark(position, ReplayMarkKind.Start));
                }
                if (phase == MatchPhase.Overtime)
                {
                    _marks.Add(new ReplayMark(position, ReplayMarkKind.Overtime));
                }
                if (phase == MatchPhase.Finished)
                {
                    _marks.Add(new ReplayMark(position, ReplayMarkKind.Finish));
                }
                _phase = phase;
            }
            _fallen.Clear();
            _scorers.Clear();
            for (int p = 0; p < _falls.Length; p++)
            {
                CharacterState state = world.GetState(p);
                if (state.Combat.Falls > _falls[p])
                {
                    _fallen.Add(p);
                }
                if (state.Combat.Knockouts > _knockouts[p])
                {
                    _scorers.Add(p);
                }
                _falls[p] = state.Combat.Falls;
                _knockouts[p] = state.Combat.Knockouts;
            }
            // 同じティックに 1 人だけ撃破され、1 人だけ手柄が増えたら、その 2 人の出来事（同じティックに何人もなら、手柄の人は分からない）。
            int attacker = _fallen.Count == 1 && _scorers.Count == 1 ? _scorers[0] : -1;
            foreach (int p in _fallen)
            {
                _marks.Add(new ReplayMark(position, ReplayMarkKind.Knockout, p, attacker));
            }
        }
    }
}
