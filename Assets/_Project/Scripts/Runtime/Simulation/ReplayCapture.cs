using System;
using System.Collections.Generic;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Replay;
using Airerage.Core.Simulation;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// 1 つの試合の記録係（docs/23_quality_up_plan.md T10-9）。試合を進める部品（LocalMatchRunner・OnlineSession）が、確定した全員の入力を
    /// ティックの順に渡す。試合が終わってから TailTicks だけ記録を続けたら IsComplete になる（結果の前の決着の場面まで残す）。
    /// 記録はシミュレーションに何も書かない（読むだけ）ので、試合の進み方は変わらない。
    /// </summary>
    public sealed class ReplayCapture
    {
        /// <summary>試合が終わってから記録を続けるティックの数（2 秒。最後の撃破のスロー V-1 と結果までの間）。</summary>
        public const int TailTicks = 120;

        /// <summary>途中で抜けた試合を残す最短の長さ（30 秒）。それより短い試合は残さない。</summary>
        public const int MinimumIncompleteTicks = 30 * 60;

        private readonly MatchRecorder _recorder;
        private int _endedAt = -1;

        /// <param name="setupJson">記録に入れる始めの設定（MatchWorldFactory.FromStored の JSON）。</param>
        /// <param name="setup">setupJson を読んだ設定（表示とファイルの名前に使う）。</param>
        public ReplayCapture(string setupJson, ReplaySetup setup, int startTick, string build)
        {
            Setup = setup ?? throw new ArgumentNullException(nameof(setup));
            SetupJson = setupJson ?? throw new ArgumentNullException(nameof(setupJson));
            Build = build ?? string.Empty;
            _recorder = new MatchRecorder(setup.PlayerCount, startTick);
        }

        public ReplaySetup Setup { get; }

        public string SetupJson { get; }

        public string Build { get; }

        /// <summary>記録したティックの数。</summary>
        public int TickCount => _recorder.TickCount;

        /// <summary>次に記録するワールドのティック（ここより前は確定して記録した）。</summary>
        public int NextTick => _recorder.NextTick;

        /// <summary>試合が終わってから TailTicks 記録した（または長さの上限に届いた）か。</summary>
        public bool IsComplete => _recorder.IsFull || (_endedAt >= 0 && _recorder.NextTick >= _endedAt + TailTicks);

        /// <summary>試合が終わったティック（まだなら -1）。</summary>
        public int EndedAt => _endedAt;

        /// <summary>保存した（同じ記録を 2 回は保存しない）。</summary>
        public bool Saved { get; private set; }

        /// <summary>保存したファイル（まだなら null）。</summary>
        public string SavedPath { get; private set; }

        /// <summary>まだ記録を続けるか（終わってからの分を記録し終えたら、もう加えない）。</summary>
        public bool WantsInputs => !IsComplete;

        /// <summary>次のチェックサムを残すティックか（MatchRecorder.WantsCheckpoint）。</summary>
        public bool WantsCheckpoint => _recorder.WantsCheckpoint;

        /// <summary>
        /// 入力を加えるたびに、そのワールドのティックと確定した全員の入力を知らせる（docs/23 T10-11: 試合の後のリプレイが、確定した入力だけで
        /// 影のワールドを進める）。知らせを受けた側は入力を書き換えないこと（呼んだ側の配列のまま渡す）。
        /// </summary>
        public event Action<int, IReadOnlyList<PlayerInput>> Recorded;

        /// <summary>ワールドのティック tick の確定した全員の入力を加える（終わってからの分を記録し終えたら何もしない）。</summary>
        public void Record(int tick, IReadOnlyList<PlayerInput> inputs)
        {
            if (!WantsInputs)
            {
                return;
            }
            _recorder.Add(tick, inputs);
            Recorded?.Invoke(tick, inputs);
        }

        /// <summary>記録を始めたワールドのティック。</summary>
        public int StartTick => _recorder.StartTick;

        /// <summary>最後に加えたティックを進めた後のワールドのチェックサムを残す。</summary>
        public void Checkpoint(ulong checksum)
        {
            _recorder.Checkpoint(checksum);
        }

        /// <summary>
        /// 確定したティック（NextTick の手前）で試合が終わっているかを見る。match は確定したティックまでを含むワールドの試合の状態
        /// （ネットワーク対戦では予測で先へ進んだワールドでもよい。終わったティックが確定したティックより先なら、まだ終わっていないとみなす）。
        /// </summary>
        public void ObserveEnd(MatchRules rules, in MatchState match)
        {
            if (_endedAt >= 0 || rules == null || _recorder.TickCount == 0)
            {
                return;
            }
            int last = _recorder.NextTick - 1;
            if (MatchFlow.PhaseAt(rules, match, last) == MatchPhase.Finished)
            {
                _endedAt = match.HasEnded && match.EndTick <= last ? Math.Max(match.EndTick, _recorder.StartTick) : last;
            }
        }

        /// <summary>途中で抜けたときに残すほどの長さか。</summary>
        public bool LongEnoughToKeep => _recorder.TickCount >= MinimumIncompleteTicks;

        /// <summary>今の記録を作る（まだ記録を続けられる）。</summary>
        public MatchRecording ToRecording()
        {
            return _recorder.Build(Build, SetupJson);
        }

        /// <summary>保存したことにする（ReplayStore が保存したファイル）。</summary>
        public void MarkSaved(string path)
        {
            Saved = true;
            SavedPath = path;
        }
    }
}
