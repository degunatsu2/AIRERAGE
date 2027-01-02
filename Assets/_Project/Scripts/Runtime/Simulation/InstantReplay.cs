using System;
using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Input;
using Airerage.Core.Match;
using Airerage.Core.Replay;
using Airerage.Core.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Simulation
{
    /// <summary>試合の後のリプレイの段階（docs/23_quality_up_plan.md T10-11）。</summary>
    public enum InstantReplayStage
    {
        /// <summary>試合中（影のワールドを確定した入力で進め、名場面を集めている）。</summary>
        Watching,

        /// <summary>試合が終わった。決着の場面の後ろまで、確定した入力がそろうのを待っている。</summary>
        Collecting,

        /// <summary>決着の場面（V-1）をスローで見せている。</summary>
        FinalBlow,

        /// <summary>FINISH の札を出している（いつもの試合の画面）。</summary>
        Banner,

        /// <summary>ハイライト（V-2）を見せている。</summary>
        Highlight,

        /// <summary>見せ終わった（結果の画面へ）。</summary>
        Done,
    }

    /// <summary>試合の後のリプレイを持つ試合の進め役（LocalMatchRunner・OnlineRunner。docs/23 T10-11）。</summary>
    public interface IInstantReplaySource
    {
        /// <summary>今の試合の後のリプレイ（ない試合は null）。</summary>
        InstantReplay InstantReplay { get; }
    }

    /// <summary>
    /// 試合の後のリプレイ（docs/23_quality_up_plan.md T10-11。V-1 決着の場面のスロー・V-2 ハイライト）。
    /// - 試合の間: 記録係（ReplayCapture）が確定した入力を加えるたびに、同じ設定で作った影のワールドを進め（MatchWorldFactory）、名場面を集め
    ///   （MatchMomentScanner）、2 秒ごとに状態の写しを残す。ネットワーク対戦でも確定した入力だけで進めるので、巻き戻しで消える場面は出ない。
    /// - 試合の後: 決着の場面（終わりの直前の撃破・アディショナルタイムに拠点へたどり着いた場面）をスローで、FINISH の札の後にハイライトを、
    ///   別の見せるワールドで再生する（MatchPlayback。チェックサムがずれたらやめる）。
    /// 試合のワールドには何も書かない（読むだけ）ので、試合の進み方・結果・ネットワークに影響しない。ボタンで飛ばせる（Skip）。
    /// 長さと速さは【仮】。
    /// </summary>
    public sealed class InstantReplay : IDisposable
    {
        /// <summary>状態の写しを残す間隔（2 秒）と、残す数の上限（超えたら 1 つおきに減らして間隔を倍にする）【仮】。</summary>
        public const int SnapshotInterval = 120;
        public const int MaxSnapshots = 300;

        /// <summary>試合の終わりから、確定した入力がそろうのを待つ長さの上限（秒。超えたら見せずに結果へ）。</summary>
        public const float WaitTimeoutSeconds = 3f;

        /// <summary>決着の場面の後に FINISH の札を出す長さ（秒。MatchHud の札と同じ）。</summary>
        public const float BannerSeconds = 2f;

        /// <summary>スローの速さ（決着の場面 0.3 倍・ハイライトの決め手 0.45 倍）【仮】。</summary>
        public const float FinalSlowSpeed = 0.3f;
        public const float HighlightSlowSpeed = 0.45f;

        /// <summary>ハイライトのスローの範囲（決め手の前 4 ティックから後 14 ティック）【仮】。</summary>
        public const int HighlightSlowBefore = 4;
        public const int HighlightSlowAfter = 14;

        /// <summary>飛ばしてから結果の画面を出すまでの間（秒。飛ばしたボタンで結果のボタンを押さないように）。</summary>
        public const float SkipGraceSeconds = 0.3f;

        /// <summary>見せ始めの位置へ移るときに 1 フレームで進める上限（ティック。写しから 2 秒以内なので、たいてい 1〜2 フレーム）。</summary>
        public const int SeekStepsPerFrame = 90;

        // 決着の場面の後ろまでそろうのを待つ長さ（MatchMomentScanner の決着の場面の終わりの最大）。
        private const int CollectTailTicks = MatchMomentScanner.SlowAfterTicks + MatchMomentScanner.FinalTailTicks;

        private readonly ReplayCapture _capture;
        private readonly SimWorld _shadow;
        private readonly SimWorld _view;
        private readonly MatchMomentScanner _scanner;
        private readonly List<KeyValuePair<int, WorldSnapshot>> _snapshots = new List<KeyValuePair<int, WorldSnapshot>>();
        private readonly int _startTick;
        private int _snapshotInterval = SnapshotInterval;
        private MatchPlayback _playback;
        private CharacterState[] _previous = new CharacterState[0];
        private float _accumulator;
        private float _waited;
        // 飛ばした後、結果の画面を出すまでの残りの秒（飛ばしたボタンで結果のボタンを押さないように）。
        private float _grace;
        private int _endTick = -1;
        private bool _collected;
        private bool _seeking;
        private int _segmentStart;
        private int _segmentEnd;

        private InstantReplay(ReplayCapture capture, SimWorld shadow, SimWorld view)
        {
            _capture = capture;
            _shadow = shadow;
            _view = view;
            _startTick = capture.StartTick;
            _scanner = new MatchMomentScanner(shadow.CharacterCount);
            _scanner.Observe(_shadow);
            SaveSnapshot(0);
        }

        /// <summary>
        /// 記録係 capture の試合の後のリプレイを用意する（影のワールドと見せるワールドを、記録と同じ設定で stage から作る）。タイムアタック
        /// （クリアの演出は別）と、記録がない試合は null。capture がもう入力を加えていれば、その分を影のワールドで追いかける。
        /// </summary>
        public static InstantReplay TryCreate(MatchStage stage, ReplayCapture capture)
        {
            if (stage == null || capture == null || capture.Setup.Mode == ReplaySetup.Modes.TimeAttack || capture.Setup.Match == null
                || capture.Setup.Match.IsTimeAttack)
            {
                return null;
            }
            SimWorld shadow = MatchWorldFactory.Create(stage, capture.Setup);
            SimWorld view = MatchWorldFactory.Create(stage, capture.Setup);
            if (shadow.Tick != capture.StartTick)
            {
                Debug.LogError($"InstantReplay: 作ったワールドのティック（{shadow.Tick}）が記録の始め（{capture.StartTick}）と違うので、試合の後のリプレイを出しません");
                return null;
            }
            var replay = new InstantReplay(capture, shadow, view);
            if (capture.TickCount > 0)
            {
                // 作るより前に確定した分（ネットワーク対戦で、試合のワールドができたフレームの間に確定したティック）を追いかける。
                MatchRecording recorded = capture.ToRecording();
                var inputs = new PlayerInput[recorded.PlayerCount];
                for (int position = 0; position < recorded.TickCount; position++)
                {
                    recorded.CopyInputs(position, inputs);
                    replay.OnRecorded(recorded.StartTick + position, inputs);
                }
            }
            capture.Recorded += replay.OnRecorded;
            return replay;
        }

        /// <summary>読み取り口 feed の試合の後のリプレイ（持たない読み取り口・ない試合は null）。</summary>
        public static InstantReplay Of(object feed) => (feed as IInstantReplaySource)?.InstantReplay;

        /// <summary>読み取り口 feed が、試合のワールドの代わりにリプレイの見せるワールドを映しているか（画面の表示は知らせを出さない）。</summary>
        public static bool ShowingOn(object feed)
        {
            InstantReplay replay = Of(feed);
            return replay != null && replay.Showing;
        }

        public InstantReplayStage Stage { get; private set; } = InstantReplayStage.Watching;

        /// <summary>続けられなくなった理由（続けられれば空）。続けられなければ何も見せない。</summary>
        public string Failure { get; private set; } = string.Empty;

        public bool Failed => Failure.Length > 0;

        /// <summary>決着の場面（試合が終わって入力がそろうまでは None）。</summary>
        public FinalMoment Final { get; private set; } = FinalMoment.None;

        /// <summary>ハイライト（試合が終わって入力がそろうまでは None）。</summary>
        public MatchHighlight Highlight { get; private set; } = MatchHighlight.None;

        /// <summary>集めた名場面（テスト用）。</summary>
        public IReadOnlyList<MatchMoment> Moments => _scanner.Moments;

        /// <summary>見せるワールドを映しているか（このときは試合のワールドの代わりにこのワールドを描く）。</summary>
        public bool Showing => !_seeking && _playback != null && (Stage == InstantReplayStage.FinalBlow || Stage == InstantReplayStage.Highlight);

        /// <summary>見せるワールド。</summary>
        public SimWorld World => _view;

        /// <summary>影のワールド（確定した入力で進めた試合。テスト用）。</summary>
        public SimWorld Shadow => _shadow;

        /// <summary>見せるワールドの、直前のティックの人の状態（表示の補間用）。</summary>
        public CharacterState PreviousOf(int index) => index >= 0 && index < _previous.Length ? _previous[index] : _view.GetState(index);

        /// <summary>直前のティックから今のティックまでの補間の割合（0〜1）。</summary>
        public float Alpha => Mathf.Clamp01(_accumulator / SimTime.DeltaTime);

        /// <summary>今の再生の速さ（1 が等速。スローの間は小さい）。</summary>
        public float Speed => Showing ? SpeedAt(_view.Tick) : 1f;

        /// <summary>今の段階に入ってからの秒。</summary>
        public float StageTime { get; private set; }

        /// <summary>見せている場面の中の進み具合（0〜1）。</summary>
        public float Progress => _segmentEnd > _segmentStart ? Mathf.Clamp01((float)(_view.Tick - _segmentStart) / (_segmentEnd - _segmentStart)) : 0f;

        /// <summary>映す人と、一緒に映す人（いなければ -1）。</summary>
        public int Focus => Stage == InstantReplayStage.FinalBlow ? Final.Focus : Stage == InstantReplayStage.Highlight ? Highlight.Player : -1;
        public int Other => Stage == InstantReplayStage.FinalBlow ? Final.Other : Stage == InstantReplayStage.Highlight ? Highlight.Other : -1;

        /// <summary>決め手のティック（スローの中心。なければ -1）。</summary>
        public int Impact => Stage == InstantReplayStage.FinalBlow ? Final.Impact : Stage == InstantReplayStage.Highlight ? Highlight.SlowAnchor : -1;

        /// <summary>試合の FINISH の札を、まだ出さずに待つか（決着の場面を見せ終わるまで）。</summary>
        public bool HoldsFinish => !Failed && (Stage == InstantReplayStage.Watching || Stage == InstantReplayStage.Collecting
            || Stage == InstantReplayStage.FinalBlow);

        /// <summary>結果の画面を、まだ出さずに待つか（ハイライトを見せ終わるまで。飛ばした直後の少しの間も）。</summary>
        public bool HoldsResults => !Failed && (Stage != InstantReplayStage.Done || _grace > 0f);

        /// <summary>飛ばせる段階か（決着の場面・FINISH の札・ハイライト）。</summary>
        public bool CanSkip => !Failed && (Stage == InstantReplayStage.FinalBlow || Stage == InstantReplayStage.Banner
            || Stage == InstantReplayStage.Highlight);

        /// <summary>見せるワールドを 1 ティック進めたとき（表示が音と効果を出す。試合の Ticked の代わり）。</summary>
        public event Action Stepped;

        /// <summary>映すワールドが試合のワールドと見せるワールドの間で入れ替わったとき（表示の前のティックの覚えを入れ替える）。</summary>
        public event Action Switched;

        /// <summary>
        /// 毎フレーム呼ぶ。deltaTime は実時間の秒（一時停止の間は 0）。liveFinished は試合のワールドが終わっているか（ネットワーク対戦では
        /// 予測で先に終わる。確定した入力がそろうのを待つ長さの上限を数えるのに使う）。
        /// </summary>
        public void Update(float deltaTime, bool liveFinished)
        {
            if (Failed)
            {
                return;
            }
            try
            {
                Advance(deltaTime, liveFinished);
            }
            catch (Exception e)
            {
                // 試合の画面を止めない。原因を残して、このリプレイだけやめる（結果の画面へ）。
                Debug.LogException(e);
                Fail($"試合の後のリプレイを進められません（{e.GetType().Name}）");
            }
        }

        /// <summary>今見せている場面を飛ばす（決着の場面 → FINISH の札、札かハイライト → 結果）。</summary>
        public void Skip()
        {
            switch (Stage)
            {
                case InstantReplayStage.FinalBlow:
                    EndShowing(InstantReplayStage.Banner);
                    break;
                case InstantReplayStage.Banner:
                    Enter(InstantReplayStage.Done);
                    _grace = SkipGraceSeconds;
                    break;
                case InstantReplayStage.Highlight:
                    EndShowing(InstantReplayStage.Done);
                    _grace = SkipGraceSeconds;
                    break;
            }
        }

        private void Advance(float deltaTime, bool liveFinished)
        {
            StageTime += deltaTime;
            switch (Stage)
            {
                case InstantReplayStage.Watching:
                    if (_endTick >= 0)
                    {
                        // 試合が終わった: 終わりの直前の撃破（アディショナルタイムに拠点へたどり着いた場面）があれば、その後ろまで待って
                        // 見せる。なければすぐ FINISH の札へ（待たせない）。
                        Final = _scanner.FindFinal(_shadow.Rules, _shadow.Match, int.MaxValue - 1);
                        Enter(Final.IsValid ? InstantReplayStage.Collecting : InstantReplayStage.Banner);
                        if (Stage == InstantReplayStage.Collecting)
                        {
                            goto case InstantReplayStage.Collecting;
                        }
                        break;
                    }
                    if (liveFinished)
                    {
                        Wait(deltaTime, "試合の終わりまでの確定した入力が届きません");
                    }
                    break;
                case InstantReplayStage.Collecting:
                    if (!Collected)
                    {
                        Wait(deltaTime, "決着の場面の後ろまでの確定した入力が届きません");
                        break;
                    }
                    Prepare();
                    if (Final.IsValid)
                    {
                        BeginSegment(InstantReplayStage.FinalBlow, Final.Start, Final.End);
                    }
                    else
                    {
                        Enter(InstantReplayStage.Banner);
                    }
                    break;
                case InstantReplayStage.FinalBlow:
                case InstantReplayStage.Highlight:
                    if (_seeking)
                    {
                        Seek();
                    }
                    else
                    {
                        Play(deltaTime);
                    }
                    break;
                case InstantReplayStage.Banner:
                    if (StageTime < BannerSeconds)
                    {
                        break;
                    }
                    if (_playback == null)
                    {
                        // 決着の場面がなかった試合: ハイライトを選ぶのに、試合の終わりの後ろまでそろうのを待つ。
                        if (!Collected)
                        {
                            Wait(deltaTime, "試合の終わりまでの確定した入力が届きません");
                            break;
                        }
                        Prepare();
                    }
                    if (Highlight.IsValid)
                    {
                        BeginSegment(InstantReplayStage.Highlight, Highlight.Start, Highlight.End);
                    }
                    else
                    {
                        Enter(InstantReplayStage.Done);
                    }
                    break;
                case InstantReplayStage.Done:
                    // 一時停止の間も数える（飛ばしたボタンの押し続けを待つだけなので）。
                    _grace = Math.Max(0f, _grace - Math.Max(deltaTime, 1f / 60f));
                    break;
            }
        }

        public void Dispose()
        {
            _capture.Recorded -= OnRecorded;
        }

        // 記録係が確定した入力を加えた: 影のワールドを進めて、名場面を集める。
        private void OnRecorded(int tick, IReadOnlyList<PlayerInput> inputs)
        {
            if (Failed || _collected)
            {
                return;
            }
            try
            {
                Follow(tick, inputs);
            }
            catch (Exception e)
            {
                // 試合を止めない（記録係の呼び出し元は試合を進めている途中）。原因を残して、このリプレイだけやめる。
                Debug.LogException(e);
                Fail($"影のワールドを進められません（{e.GetType().Name}）");
            }
        }

        private void Follow(int tick, IReadOnlyList<PlayerInput> inputs)
        {
            if (tick != _shadow.Tick)
            {
                Fail($"確定した入力のティック（{tick}）が影のワールドのティック（{_shadow.Tick}）と合いません");
                return;
            }
            _shadow.Step(inputs);
            _scanner.Observe(_shadow);
            int position = _shadow.Tick - _startTick;
            if (position % _snapshotInterval == 0)
            {
                SaveSnapshot(position);
            }
            if (_endTick < 0 && _shadow.Phase == MatchPhase.Finished)
            {
                int end = MatchMomentScanner.EndTickOf(_shadow.Rules, _shadow.Match);
                _endTick = end >= 0 ? end : _shadow.Tick - 1;
            }
            if (_endTick >= 0 && _shadow.Tick >= _endTick + CollectTailTicks)
            {
                _collected = true;
            }
        }

        private void SaveSnapshot(int position)
        {
            var snapshot = new WorldSnapshot();
            _shadow.SaveTo(snapshot);
            _snapshots.Add(new KeyValuePair<int, WorldSnapshot>(position, snapshot));
            if (_snapshots.Count > MaxSnapshots)
            {
                // 長い試合（時間の制限なし）: 1 つおきに減らして、間隔を倍にする（始めの写しは残す）。
                _snapshotInterval *= 2;
                _snapshots.RemoveAll(pair => pair.Key % _snapshotInterval != 0);
            }
        }

        // 決着の場面の後ろまでそろった（試合の終わりの後ろまで影のワールドを進めた）か。
        private bool Collected => _collected || _capture.IsComplete;

        // 入力がそろった: 決着の場面とハイライトを、記録のある範囲で選び直して、見せる再生を用意する。
        private void Prepare()
        {
            MatchRecording recording = _capture.ToRecording();
            int latest = Math.Min(recording.StartTick + recording.TickCount, _shadow.Tick);
            MatchRules rules = _shadow.Rules;
            Final = _scanner.FindFinal(rules, _shadow.Match, latest);
            // ハイライトは、勝った人（チーム対戦なら勝ったチーム）のプレイから選ぶ（ユーザーの決定、2026-12-22）。
            var states = new CharacterState[_shadow.CharacterCount];
            for (int i = 0; i < states.Length; i++)
            {
                states[i] = _shadow.GetState(i);
            }
            Highlight = _scanner.BestHighlight(rules.CountdownTicks, latest, MatchResults.Winners(states, _shadow.Match.Winner, rules));
            // 写しの間隔をキーフレームの間隔にする（前へ大きく飛ぶときも、いちばん近い写しから進める）。
            _playback = new MatchPlayback(recording, _view, _snapshotInterval);
            foreach (KeyValuePair<int, WorldSnapshot> pair in _snapshots)
            {
                if (pair.Key > 0 && pair.Key <= recording.TickCount)
                {
                    _playback.AddKeyframe(pair.Key, pair.Value);
                }
            }
        }

        private void BeginSegment(InstantReplayStage stage, int startTick, int endTick)
        {
            Enter(stage);
            _segmentStart = startTick;
            _segmentEnd = endTick;
            _seeking = true;
            Seek();
        }

        private void Seek()
        {
            bool reached = _playback.SeekStep(_segmentStart - _startTick, SeekStepsPerFrame);
            if (_playback.Diverged)
            {
                Fail($"見せるワールドが記録とずれました（記録の位置 {_playback.DivergedAt}）");
                return;
            }
            if (!reached)
            {
                return;
            }
            _seeking = false;
            _accumulator = 0f;
            CopyPrevious();
            Switched?.Invoke();
        }

        private void Play(float deltaTime)
        {
            _accumulator += deltaTime * SpeedAt(_view.Tick);
            while (_accumulator >= SimTime.DeltaTime && _view.Tick < _segmentEnd && !_playback.IsAtEnd)
            {
                _accumulator -= SimTime.DeltaTime;
                CopyPrevious();
                _playback.Step();
                if (_playback.Diverged)
                {
                    Fail($"見せるワールドが記録とずれました（記録の位置 {_playback.DivergedAt}）");
                    return;
                }
                Stepped?.Invoke();
            }
            if (_view.Tick >= _segmentEnd || _playback.IsAtEnd)
            {
                EndShowing(Stage == InstantReplayStage.FinalBlow ? InstantReplayStage.Banner : InstantReplayStage.Done);
            }
        }

        // 見せる場面の速さ（スローの範囲だけ遅い）。
        private float SpeedAt(int tick)
        {
            if (Stage == InstantReplayStage.FinalBlow && tick >= Final.SlowFrom && tick < Final.SlowTo)
            {
                return FinalSlowSpeed;
            }
            if (Stage == InstantReplayStage.Highlight && Highlight.SlowAnchor >= 0 && tick >= Highlight.SlowAnchor - HighlightSlowBefore
                && tick < Highlight.SlowAnchor + HighlightSlowAfter)
            {
                return HighlightSlowSpeed;
            }
            return 1f;
        }

        private void EndShowing(InstantReplayStage next)
        {
            bool wasShowing = Showing;
            _seeking = false;
            Enter(next);
            if (wasShowing)
            {
                Switched?.Invoke();
            }
        }

        private void Enter(InstantReplayStage stage)
        {
            Stage = stage;
            StageTime = 0f;
            _waited = 0f;
            _grace = 0f;
        }

        private void Wait(float deltaTime, string reason)
        {
            _waited += deltaTime;
            if (_waited > WaitTimeoutSeconds)
            {
                Debug.LogWarning($"InstantReplay: {reason}（{WaitTimeoutSeconds} 秒）。試合の後のリプレイを出さずに結果へ進みます");
                Enter(InstantReplayStage.Done);
            }
        }

        private void Fail(string reason)
        {
            bool wasShowing = Showing;
            Failure = reason;
            Debug.LogError($"InstantReplay: {reason}。試合の後のリプレイを出しません（試合と結果には影響しません）");
            Stage = InstantReplayStage.Done;
            _grace = 0f;
            _seeking = false;
            if (wasShowing)
            {
                Switched?.Invoke();
            }
        }

        private void CopyPrevious()
        {
            if (_previous.Length != _view.CharacterCount)
            {
                _previous = new CharacterState[_view.CharacterCount];
            }
            for (int p = 0; p < _previous.Length; p++)
            {
                _previous[p] = _view.GetState(p);
            }
        }
    }
}
