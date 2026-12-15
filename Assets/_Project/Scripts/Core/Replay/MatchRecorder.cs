using System;
using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Input;

namespace Airerage.Core.Replay
{
    /// <summary>
    /// 試合の記録を作る（docs/23_quality_up_plan.md T10-9）。ティックの順に、全員の「確定した」入力を加える
    /// （ローカルの試合は毎ティックの全員の入力、ネットワーク対戦は RollbackSession.TickConfirmed の入力、観戦は SpectatorSession が
    /// 進めた入力）。予測で動いた入力は加えない（巻き戻しで消える場面を記録しない。docs/23 2 章の C）。
    /// 決まったティックごとに WantsCheckpoint が true になるので、そのティックを進めた後のワールドのチェックサムを Checkpoint で渡す。
    /// 上限（MatchRecording.MaxTicks）を超えた分は加えない（IsFull）。
    /// </summary>
    public sealed class MatchRecorder
    {
        /// <summary>チェックサムを残す間隔の初めの値（1 秒）。</summary>
        public const int DefaultCheckpointInterval = SimTime.TicksPerSecond;

        private readonly List<PlayerInput> _inputs = new List<PlayerInput>();
        private readonly List<KeyValuePair<int, ulong>> _checkpoints = new List<KeyValuePair<int, ulong>>();
        private readonly int _maxTicks;

        /// <param name="startTick">最初に加える入力を処理する前のワールドのティック。</param>
        /// <param name="maxTicks">加えるティックの上限（MatchRecording.MaxTicks 以下）。</param>
        public MatchRecorder(int playerCount, int startTick, int checkpointInterval = DefaultCheckpointInterval, int maxTicks = MatchRecording.MaxTicks)
        {
            if (playerCount < 1 || playerCount > MatchRecording.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(playerCount), playerCount, $"人数は 1〜{MatchRecording.MaxPlayers} 人です");
            }
            if (startTick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(startTick), startTick, "始めのティックは 0 以上です");
            }
            if (checkpointInterval < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(checkpointInterval), checkpointInterval, "チェックサムの間隔は 1 ティック以上です");
            }
            if (maxTicks < 1 || maxTicks > MatchRecording.MaxTicks)
            {
                throw new ArgumentOutOfRangeException(nameof(maxTicks), maxTicks, $"上限は 1〜{MatchRecording.MaxTicks} ティックです");
            }
            PlayerCount = playerCount;
            StartTick = startTick;
            CheckpointInterval = checkpointInterval;
            _maxTicks = maxTicks;
        }

        public int PlayerCount { get; }

        public int StartTick { get; }

        public int CheckpointInterval { get; }

        /// <summary>加えたティックの数。</summary>
        public int TickCount => _inputs.Count / PlayerCount;

        /// <summary>次に加える入力のワールドのティック。</summary>
        public int NextTick => StartTick + TickCount;

        /// <summary>上限に届いて、もう加えないか。</summary>
        public bool IsFull => TickCount >= _maxTicks;

        /// <summary>最後に加えたティックを進めた後のチェックサムを、まだ持っていなくて、残す間隔に当たるか。</summary>
        public bool WantsCheckpoint => TickCount > 0 && TickCount % CheckpointInterval == 0 && !HasCheckpointAtEnd;

        /// <summary>最後に加えたティックのチェックサムを持っているか。</summary>
        public bool HasCheckpointAtEnd => _checkpoints.Count > 0 && _checkpoints[_checkpoints.Count - 1].Key == TickCount;

        /// <summary>
        /// ワールドのティック tick の全員の入力を加える（NextTick と違うティックなら InvalidOperationException。飛ばしたり重ねたりしない）。
        /// 上限に届いていたら加えずに false。
        /// </summary>
        public bool Add(int tick, IReadOnlyList<PlayerInput> inputs)
        {
            if (inputs == null)
            {
                throw new ArgumentNullException(nameof(inputs));
            }
            if (inputs.Count < PlayerCount)
            {
                throw new ArgumentException($"入力の数（{inputs.Count}）が人数（{PlayerCount}）より少ない", nameof(inputs));
            }
            if (tick != NextTick)
            {
                throw new InvalidOperationException($"記録するティックが続いていません（次は {NextTick}、渡されたのは {tick}）");
            }
            if (IsFull)
            {
                return false;
            }
            for (int p = 0; p < PlayerCount; p++)
            {
                _inputs.Add(inputs[p]);
            }
            return true;
        }

        /// <summary>最後に加えたティックを進めた後のワールドのチェックサムを残す（同じティックに 2 回は残さない）。</summary>
        public void Checkpoint(ulong checksum)
        {
            if (TickCount == 0 || HasCheckpointAtEnd)
            {
                return;
            }
            _checkpoints.Add(new KeyValuePair<int, ulong>(TickCount, checksum));
        }

        /// <summary>ここまでの記録を作る（記録はそのまま続けられる）。</summary>
        public MatchRecording Build(string build, string setup)
        {
            return new MatchRecording(build, setup, PlayerCount, StartTick, _inputs, _checkpoints);
        }
    }
}
