using System;
using System.Collections.Generic;
using Airerage.Core.Input;
using Airerage.Core.Simulation;

namespace Airerage.Core.Replay
{
    /// <summary>
    /// 試合の記録を再生する（docs/23_quality_up_plan.md T10-9）。記録の始めの設定で作ったワールドに、記録の入力を 1 ティックずつ流す。
    /// - 記録のチェックサムのティックに来たら、ワールドのチェックサムと比べる。違えば DivergedAt にそのティックを残す（違う試合を黙って見せない。
    ///   違う版のビルドや、違うステージのシーンで再生したとき）。
    /// - 決まったティックごとにワールドの写し（キーフレーム）を残し、SeekTo で前のキーフレームから進め直して好きな位置へ移れる
    ///   （巻き戻し・コマ送り・ハイライト。記録の入力だけでは後ろへ戻れないため）。
    /// </summary>
    public sealed class MatchPlayback
    {
        /// <summary>キーフレームを残す間隔の初めの値（5 秒）。</summary>
        public const int DefaultKeyframeInterval = 300;

        private readonly SimWorld _world;
        private readonly PlayerInput[] _inputs;
        private readonly SortedDictionary<int, WorldSnapshot> _keyframes = new SortedDictionary<int, WorldSnapshot>();

        /// <param name="world">記録の始めの設定で作り、まだ進めていないワールド（ティックは記録の始めのティック、人数は記録と同じ）。</param>
        public MatchPlayback(MatchRecording recording, SimWorld world, int keyframeInterval = DefaultKeyframeInterval)
        {
            Recording = recording ?? throw new ArgumentNullException(nameof(recording));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            if (world.CharacterCount != recording.PlayerCount)
            {
                throw new ArgumentException($"ワールドの人数（{world.CharacterCount}）が記録（{recording.PlayerCount}）と違います", nameof(world));
            }
            if (world.Tick != recording.StartTick)
            {
                throw new ArgumentException($"ワールドのティック（{world.Tick}）が記録の始め（{recording.StartTick}）と違います", nameof(world));
            }
            if (keyframeInterval < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(keyframeInterval), keyframeInterval, "キーフレームの間隔は 1 ティック以上です");
            }
            KeyframeInterval = keyframeInterval;
            _inputs = new PlayerInput[recording.PlayerCount];
            SaveKeyframe();
        }

        public MatchRecording Recording { get; }

        public SimWorld World => _world;

        public int KeyframeInterval { get; }

        /// <summary>再生したティックの数（記録の始めから。0〜TickCount）。</summary>
        public int Position { get; private set; }

        public bool IsAtEnd => Position >= Recording.TickCount;

        /// <summary>チェックサムが初めて違ったときの Position（違っていなければ -1）。</summary>
        public int DivergedAt { get; private set; } = -1;

        public bool Diverged => DivergedAt >= 0;

        /// <summary>照らし合わせたチェックサムの数（重ねて再生した分も数える）。</summary>
        public int VerifiedCheckpoints { get; private set; }

        /// <summary>最後に Step で流した全員の入力（表示用。写さずに読む）。</summary>
        public IReadOnlyList<PlayerInput> LastInputs => _inputs;

        /// <summary>1 ティック進める。終わりなら何もせずに false。</summary>
        public bool Step()
        {
            if (IsAtEnd)
            {
                return false;
            }
            Recording.CopyInputs(Position, _inputs);
            _world.Step(_inputs);
            Position++;
            if (Recording.TryGetCheckpoint(Position, out ulong expected))
            {
                VerifiedCheckpoints++;
                if (DivergedAt < 0 && _world.Checksum() != expected)
                {
                    DivergedAt = Position;
                }
            }
            if (Position % KeyframeInterval == 0 && !_keyframes.ContainsKey(Position))
            {
                SaveKeyframe();
            }
            return true;
        }

        /// <summary>終わりまで進めて、チェックサムがすべて合ったかを返す。</summary>
        public bool RunToEnd()
        {
            while (Step())
            {
            }
            return !Diverged;
        }

        /// <summary>
        /// position（0〜TickCount）へ移る。後ろへ戻るときは、その前のいちばん近いキーフレームから進め直す。
        /// </summary>
        public void SeekTo(int position)
        {
            position = Math.Max(0, Math.Min(Recording.TickCount, position));
            if (position < Position || position - Position > KeyframeInterval)
            {
                int best = 0;
                foreach (int key in _keyframes.Keys)
                {
                    if (key > position)
                    {
                        break;
                    }
                    best = key;
                }
                // 後ろへ戻るときと、今の位置より先のキーフレームがあるときだけ写しを戻す（前へ少し進むだけなら、そのまま進める）。
                if (position < Position || best > Position)
                {
                    _world.LoadFrom(_keyframes[best]);
                    Position = best;
                }
            }
            while (Position < position)
            {
                Step();
            }
        }

        private void SaveKeyframe()
        {
            var snapshot = new WorldSnapshot();
            _world.SaveTo(snapshot);
            _keyframes[Position] = snapshot;
        }
    }
}
