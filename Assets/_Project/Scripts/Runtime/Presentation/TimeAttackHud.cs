using System;
using System.Collections.Generic;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// タイムアタック（M-4。docs/23 T10-8）の表示。状態を読むだけで、書き換えない。
    /// - タイマー（MatchHud の TimerPlate）は「TIME」と始まってからの時間（分:秒.百分の一）、バーは残りのコイン。その下の札に、集めた数
    ///   （「12 / 40」と 4 つの区切りの目盛り）と自己ベスト。
    /// - 区切り（集めた地点の 25%・50%・75%）に届いたら、札の下に自己ベストとの差（速い 青・遅い 赤・同じ 灰色）を出す
    ///   （トラックマニアのチェックポイントの差と、Openplanet の Split Times の色分けにならった）。
    /// - 残りが少なくなったら（初めは 5 枚以下）、残りのコインへ画面の端の誘導表示（EdgeGuideLayer。最後の 1 枚は光らせる）。
    ///   取り残しを探し回る時間を減らす（Polytrack・トラックマニアの「すぐやり直せる」と同じく、記録に関係ない待ち時間を削る考え）。
    /// - カウントダウンの間は、下の真ん中に「Backspace ／ 一時停止の RETRY でやり直す」。
    /// - 結果: ネットワークのランキングの順位と、すぐ上の順位までの差（T10-25。TimeAttackRun.Ranking）。クリアの時間、NEW RECORD!（自己ベストの更新）か自己ベストとの差、区切りごとの時間と差。ボタンは結果の画面（ResultsMenu）の
    ///   RETRY・CHARACTER SELECT・MAIN MENU。
    /// </summary>
    public sealed class TimeAttackHud : MonoBehaviour
    {
        [Tooltip("状態を読む相手（LocalMatchRunner。ISimulationFeed と ITimeAttackFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("結果を出しているかを見る（MatchHud.ShowingResults）")]
        [SerializeField] private MatchHud _matchHud;
        [Tooltip("画面の端の誘導表示（なくてもよい）")]
        [SerializeField] private EdgeGuideLayer _guides;
        [Tooltip("音（なくてもよい）")]
        [SerializeField] private GameAudio _audio;
        [Tooltip("残りのコインへ誘導表示を出す枚数（地点の数。これ以下で出す）")]
        [SerializeField] private int _guideRemaining = 5;
        [Tooltip("区切りの差を出す秒数")]
        [SerializeField] private float _splitSeconds = 2.5f;

        private static readonly Color Gold = new Color(1f, 0.85f, 0.3f);
        private static readonly Color Faster = new Color(0.35f, 0.7f, 1f);
        private static readonly Color Slower = new Color(1f, 0.38f, 0.32f);
        private static readonly Color Even = new Color(0.75f, 0.75f, 0.78f);

        private ISimulationFeed _feed;
        private ITimeAttackFeed _timeAttack;
        private readonly HudSheet _plate = new HudSheet();
        private int _attempt = -1;
        private int _lastSplit = -1;
        private bool _savedSeen;
        private float _splitAt = float.NegativeInfinity;
        private ActLayer _acts;
        private Action<ShapeBrush, float> _paint;
        private readonly TimeResultAct _result = new TimeResultAct();
        private float _resultAt = -1f;
        private string _rankingGap = string.Empty;
        private int _rankingRank;

        /// <summary>札の集めた数（「12 / 40」。テスト用）。</summary>
        public string CoinsText { get; private set; } = string.Empty;

        /// <summary>札の自己ベスト（「BEST 1:02.35」。テスト用）。</summary>
        public string BestText { get; private set; } = string.Empty;

        /// <summary>最後に出した区切りの差（「-0.42」。テスト用）。</summary>
        public string SplitText { get; private set; } = string.Empty;

        /// <summary>このフレームに出した、残りのコインへの誘導表示の数（テスト用）。</summary>
        public int GuidesShown { get; private set; }

        /// <summary>結果の見出し（「NEW RECORD!」か自己ベストとの差。結果を出していなければ空。テスト用）。</summary>
        public string ResultHeadline { get; private set; } = string.Empty;

        /// <summary>結果のランキングの行（「RANKING #5 / 23」。結果を出していないか、ランキングを使わなければ空。テスト用）。</summary>
        public string RankingText { get; private set; } = string.Empty;

        /// <summary>結果を出しているか（テスト用）。</summary>
        public bool ShowingResult { get; private set; }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _timeAttack = _source as ITimeAttackFeed;
            if (_feed == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）が設定されていません", this);
                enabled = false;
                return;
            }
        }

        private void OnDestroy()
        {
            _plate.Dispose();
        }

        private TimeAttackRun Run => _timeAttack != null ? _timeAttack.TimeAttack : null;

        private void Update()
        {
            GuidesShown = 0;
            TimeAttackRun run = Run;
            if (run == null || _feed.Rules == null || !_feed.Rules.IsTimeAttack)
            {
                CoinsText = BestText = SplitText = ResultHeadline = RankingText = string.Empty;
                ShowingResult = false;
                _resultAt = -1f;
                return;
            }
            if (run.Attempt != _attempt)
            {
                // やり直した（前の挑戦の演出を捨てる）。
                _attempt = run.Attempt;
                _lastSplit = -1;
                _savedSeen = false;
                _splitAt = float.NegativeInfinity;
                SplitText = string.Empty;
            }
            CoinsText = $"{run.Collected} / {run.Total}";
            BestText = run.Best != null ? $"BEST  {TimeAttackRecord.Format(run.Best.Ticks)}" : "BEST  -:--.--";
            if (run.LastSplit != _lastSplit)
            {
                _lastSplit = run.LastSplit;
                // 最後の区切り（クリア）は結果で見せる。途中の区切りだけ、札の下に差を出す。
                if (run.LastSplit >= 0 && run.LastSplit < TimeAttackRecord.SplitCount - 1)
                {
                    _splitAt = Time.time;
                    SplitText = run.TryDelta(run.LastSplit, out int delta) ? TimeAttackRecord.FormatDelta(delta)
                        : TimeAttackRecord.Format(run.SplitAt(run.LastSplit));
                    Play(SoundId.SkillReady);
                }
            }
            if (run.Saved && !_savedSeen)
            {
                _savedSeen = true;
                if (run.NewRecord)
                {
                    Play(SoundId.JackpotGet);
                }
            }
            ShowingResult = run.Cleared && _matchHud != null && _matchHud.ShowingResults;
            ResultHeadline = !ShowingResult ? string.Empty : Headline(run);
            RankingText = !ShowingResult ? string.Empty : RankingLine(run, out _rankingGap, out _rankingRank);
            UpdateResultAct(run);
            UpdateGuides(run);
        }

        // 残りが少なくなったら、残りのコインへの誘導表示（画面の外のときだけ。最後の 1 枚は光らせる）。
        private void UpdateGuides(TimeAttackRun run)
        {
            int remaining = run.Total - run.Collected;
            if (_guides == null || run.Cleared || remaining <= 0 || remaining > _guideRemaining)
            {
                return;
            }
            IReadOnlyList<CoinSpawnPoint> spawns = _feed.CoinSpawns;
            foreach (FieldCoin coin in _feed.Coins.Coins)
            {
                if (coin.Source < 0 || coin.Source >= spawns.Count || spawns[coin.Source].Kind != CoinSpawnKind.Regular)
                {
                    continue;
                }
                var world = new Vector3(coin.Position.X, coin.Position.Y, 0f);
                if (_guides.Add(world, Gold, GuideMark.Coin, remaining == 1 ? Loc.T("LAST", "ラスト") : "COIN", announce: "tacoin",
                    pulse: remaining == 1))
                {
                    GuidesShown++;
                }
            }
        }

        private static string Headline(TimeAttackRun run)
        {
            if (run.NewRecord)
            {
                return "NEW RECORD!";
            }
            if (run.Best != null)
            {
                return $"BEST  {TimeAttackRecord.Format(run.Best.Ticks)}  ({TimeAttackRecord.FormatDelta(run.ClearTicks - run.Best.Ticks)})";
            }
            return string.Empty;
        }

        // ランキングの行（送っている間・順位・できなかった理由）。gap はすぐ上の順位までの差、rank は順位（出せなければ 0）。
        private static string RankingLine(TimeAttackRun run, out string gap, out int rank)
        {
            gap = string.Empty;
            rank = 0;
            if (run.Ranking == null)
            {
                return string.Empty;
            }
            if (!run.Ranking.IsCompleted)
            {
                return Loc.T("RANKING ...", "ランキングに登録中……");
            }
            if (run.Ranking.Status != System.Threading.Tasks.TaskStatus.RanToCompletion)
            {
                // Load は例外を投げない約束なので、ここに来るのは不具合（理由はログに出る）。
                return Loc.T("Could not load the ranking", "ランキングを取得できませんでした");
            }
            RankingView view = run.Ranking.Result;
            if (!view.Succeeded)
            {
                return view.ProblemText;
            }
            if (view.Own == null)
            {
                return string.Empty;
            }
            gap = view.GapText();
            rank = view.Own.Rank;
            return Loc.T($"RANKING  #{view.Own.Rank} / {Math.Max(view.Total, view.Own.Rank)}", $"ランキング  {view.Own.Rank}位 / {Math.Max(view.Total, view.Own.Rank)}人");
        }

        private void Play(SoundId id)
        {
            if (_audio != null)
            {
                _audio.Play(id);
            }
        }

        private void OnGUI()
        {
            TimeAttackRun run = Run;
            if (run == null || _feed.Rules == null || !_feed.Rules.IsTimeAttack)
            {
                return;
            }
            Color previous = GUI.color;
            if (ShowingResult)
            {
                DrawResult(run);
            }
            else if (HudFade.Revealed && !run.Cleared)
            {
                Matrix4x4 matrix = HudScale.Begin(new Vector2(Screen.width * 0.5f, 0f));
                float bottom = DrawPlate(run, TimerPlate.Height + 10f);
                DrawSplit(bottom + 8f);
                GUI.matrix = matrix;
            }
            if (MatchFlow.PhaseAt(_feed.Rules, _feed.Match, _feed.CurrentTick) == MatchPhase.Countdown)
            {
                HudCanvas.Word(Loc.T("BACKSPACE / PAUSE > RETRY: START OVER", "Backspace ／ 一時停止の RETRY: やり直す"),
                    new Vector2(Screen.width * 0.5f, Screen.height - 123f * HudScale.Fit), 14f * HudScale.World, Color.white);
            }
            GUI.color = previous;
        }

        // タイマーの下の札: 左に集めた数と 4 つの区切りの目盛りのバー、右に自己ベスト。下の端の y を返す。
        private float DrawPlate(TimeAttackRun run, float y)
        {
            const float width = 540f;
            const float height = 62f;
            var rect = new Rect(Screen.width * 0.5f - width * 0.5f, y, width, height);
            if (!HudCanvas.Painting)
            {
                return rect.yMax;
            }
            float fill = run.Total > 0 ? (float)run.Collected / run.Total : 0f;
            HudKey key = new HudKey().Add(CoinsText).Add(BestText).Add(fill);
            for (int i = 0; i < TimeAttackRecord.SplitCount - 1; i++)
            {
                key = key.Add(run.SplitAt(i) >= 0);
            }
            if (HudCanvas.Begin(_plate, key, rect.center, out ShapeBrush b))
            {
                PaintPlate(b, run, width, height, fill);
            }
            HudCanvas.End();
            return rect.yMax;
        }

        private void PaintPlate(ShapeBrush b, TimeAttackRun run, float width, float height, float fill)
        {
            HudPlate.Paint(b, width, height, Skin.Ink, Gold, 0.18f, HudPlate.Edge);
            const float row = 12f;
            float left = -width * 0.5f + HudPlate.Edge + (height * 0.5f + row) * Skin.Lean + 24f;
            float right = width * 0.5f - (height * 0.5f - row) * Skin.Lean - 16f;
            HudGlyphs.Coin(b, left, row, 26f);
            b.Text(CoinsText, left + 22f, row - 10f, 20f, 0f, Color.white, 0.02f);
            b.Text(BestText, right, row - 7.5f, 15f, 1f, run.Best != null ? Gold : new Color(1f, 1f, 1f, 0.55f), 0.02f);

            // バー: 集めた割合。4 つの区切りごとに分け、届いた区切りは金色で埋まる。
            const float line = -15f;
            const float gap = 5f;
            float from = -width * 0.5f + HudPlate.Edge + (height * 0.5f + line) * Skin.Lean + 12f;
            float to = width * 0.5f - (height * 0.5f - line) * Skin.Lean - 14f;
            float cell = (to - from - gap * (TimeAttackRecord.SplitCount - 1)) / TimeAttackRecord.SplitCount;
            for (int i = 0; i < TimeAttackRecord.SplitCount; i++)
            {
                float x = from + i * (cell + gap);
                b.Slant(x + cell * 0.5f, line, cell, 9f, Skin.Lean, Skin.InkLift);
                float on = cell * Mathf.Clamp01(fill * TimeAttackRecord.SplitCount - i);
                if (on > 0.5f)
                {
                    b.Slant(x + on * 0.5f, line, on, 9f, Skin.Lean, on >= cell - 0.01f ? Gold : Color.Lerp(Gold, Color.white, 0.35f));
                }
            }
        }

        // 区切りの差（届いてから _splitSeconds の間。出た瞬間に少し大きく）。
        private void DrawSplit(float y)
        {
            float age = (Time.time - _splitAt) / Mathf.Max(0.1f, _splitSeconds);
            if (age < 0f || age >= 1f || SplitText.Length == 0)
            {
                return;
            }
            Color color = SplitText.StartsWith("-") ? Faster : SplitText.StartsWith("+") ? Slower : Even;
            color.a = age > 0.75f ? 1f - (age - 0.75f) / 0.25f : 1f;
            float pop = age < 0.08f ? Mathf.Lerp(1.35f, 1f, age / 0.08f) : 1f;
            var rect = new Rect(Screen.width * 0.5f - 200f, y, 400f, 44f);
            Matrix4x4 matrix = GUI.matrix;
            GUI.matrix *= HudScale.Around(rect.center, pop);
            int quarter = (_lastSplit + 1) * 25;
            HudCanvas.Word($"{quarter}%  {SplitText}", rect.center, 24f, color);
            GUI.matrix = matrix;
        }

        // 結果: ステージとキャラクター、クリアの時間、NEW RECORD! か自己ベストとの差、区切りごとの時間と差。後ろの絵・時間の数字・NEW RECORD! の札は
        // TimeResultAct（ActLayer）が描き、文字はそのレーンの傾きに合わせて置く（1920×1080 の基準の大きさを、画面の高さに合わせて拡大する）。
        private void DrawResult(TimeAttackRun run)
        {
            float t = Time.time - _resultAt;
            if (t < ResultAct.Covered || !HudCanvas.Painting)
            {
                return;
            }
            // 画面の真ん中が原点、高さが 1080（TimeResultAct と同じ座標）。
            ShapeBrush b = HudCanvas.Begin(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            b.Scale(Screen.height / ShapeGraphic.Height * HudScale.Option);

            GameFlow flow = FindFirstObjectByType<GameFlow>();
            string stage = flow != null && flow.TargetStage != null ? flow.TargetStage.DisplayName : string.Empty;
            string character = _feed.CharacterOf(0) != null ? _feed.CharacterOf(0).DisplayName : string.Empty;
            float show = Mathf.Clamp01((t - ResultAct.Impact) / 0.15f);
            HudCanvas.Text($"TIME ATTACK  //  {stage}  //  {character}", TimeResultAct.Shift(372f), 365f, 14f, 0.5f, new Color(1f, 1f, 1f, 0.85f * show), 760f, 0.05f);
            if (!run.NewRecord)
            {
                HudCanvas.Text(ResultHeadline, TimeResultAct.Shift(TimeResultAct.HeadlineY), TimeResultAct.HeadlineY - 12f, 24f, 0.5f, new Color(1f, 1f, 1f, show), 760f, 0.04f);
            }

            // 区切りごと: 割合・時間・自己ベストとの差（自己ベストを更新したときは、更新する前の自己ベストと比べる）。
            for (int i = 0; i < TimeAttackRecord.SplitCount; i++)
            {
                const float width = 560f;
                const float height = 46f;
                const float block = 112f;
                float y = TimeResultAct.RowY - i * TimeResultAct.RowStep;
                b.Save();
                b.Move(ResultAct.RowOffset(i, t) + TimeResultAct.Shift(y), y);
                TimeResultAct.Row(b, width, height, block, Gold);
                float left = -(width - height * Skin.Lean) * 0.5f;
                HudCanvas.Text($"{(i + 1) * 25}%", left + block * 0.5f, -7.5f, 15f, 0.5f, Skin.Ink, 0f, 0.02f);
                HudCanvas.Text(TimeAttackRecord.Format(run.SplitAt(i)), left + block + 34f, -10f, 20f, 0f, Color.white, 0f, 0.03f);
                if (run.TryDelta(i, out int delta))
                {
                    HudCanvas.Text(TimeAttackRecord.FormatDelta(delta), -left - 30f, -8.5f, 17f, 1f, delta < 0 ? Faster : delta > 0 ? Slower : Even, 0f, 0.03f);
                }
                b.Restore();
            }
            // ネットワークのランキング: 左に順位（1〜3 位は金・銀・銅）、右にすぐ上の順位までの差（docs/23 6.25）。
            if (RankingText.Length > 0)
            {
                const float width = 660f;
                const float height = 52f;
                const float block = 26f;
                int last = TimeAttackRecord.SplitCount;
                float y = TimeResultAct.RowY - last * TimeResultAct.RowStep - 12f;
                Color color = _rankingRank > 0 ? RankColor(_rankingRank) : Even;
                b.Save();
                b.Move(ResultAct.RowOffset(last, t) + TimeResultAct.Shift(y), y);
                TimeResultAct.Row(b, width, height, block, color);
                float left = -(width - height * Skin.Lean) * 0.5f;
                bool hasGap = _rankingGap.Length > 0;
                HudCanvas.Text(RankingText, left + block + 24f, -7.5f, 15f, 0f, Color.white, hasGap ? 310f : 560f, 0.03f);
                if (hasGap)
                {
                    HudCanvas.Text(_rankingGap, -left - 30f, -6.5f, 13f, 1f, color, 220f, 0.03f);
                }
                b.Restore();
            }
            HudCanvas.End();
        }

        // 結果の後ろの絵と、止まる瞬間の音。
        private void UpdateResultAct(TimeAttackRun run)
        {
            if (!ShowingResult)
            {
                _resultAt = -1f;
                return;
            }
            if (_resultAt < 0f)
            {
                _resultAt = Time.time;
                _acts ??= ActLayer.Create(this, "TimeResultActs", ActOrder.TimeResult);
                _paint ??= PaintResult;
                if (_audio != null)
                {
                    // 風と、行が滑り込む音は、山が音の頭から少し後にある（MatchHud.PlayResultSounds と同じ）。
                    _audio.PlayIn(SoundId.UiWhoosh, ResultAct.Covered - 0.108f, 0.8f);
                    _audio.PlayIn(SoundId.ResultSlam, ResultAct.Impact);
                    for (int i = 0; i < TimeAttackRecord.SplitCount; i++)
                    {
                        _audio.PlayIn(SoundId.ResultRow, ResultAct.RowAt(i) - 0.115f);
                    }
                    if (run.NewRecord)
                    {
                        _audio.PlayIn(SoundId.ResultStamp, TimeResultAct.Stamp);
                    }
                }
            }
            _acts.Draw(_paint);
        }

        private void PaintResult(ShapeBrush brush, float width)
        {
            TimeAttackRun run = Run;
            if (run == null || _resultAt < 0f)
            {
                return;
            }
            float t = Time.time - _resultAt;
            brush.Save();
            brush.Scale(HudScale.Option);
            _result.Paint(brush, width / HudScale.Option, new TimeResultAct.Look
            {
                Time = t,
                // 数え上げの途中の値（最後は、保存した時間そのもの）。
                Text = TimeAttackRecord.Format(t < ResultAct.Impact ? Mathf.FloorToInt(run.ClearTicks * TimeResultAct.Count(t)) : run.ClearTicks),
                NewRecord = run.NewRecord,
                Color = Gold,
                Flash = AccessibilitySettings.Current.Flash01,
            });
            brush.Restore();
        }

        /// <summary>順位の色（1 位 金・2 位 銀・3 位 銅・ほかは水色）。</summary>
        public static Color RankColor(int rank)
        {
            switch (rank)
            {
                case 1:
                    return new Color(1f, 0.82f, 0.28f);
                case 2:
                    return new Color(0.82f, 0.87f, 0.94f);
                case 3:
                    return new Color(0.93f, 0.6f, 0.36f);
                default:
                    return Faster;
            }
        }
    }
}
