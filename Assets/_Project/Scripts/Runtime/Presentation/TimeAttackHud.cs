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
        private Texture2D _coinIcon;
        private int _attempt = -1;
        private int _lastSplit = -1;
        private bool _savedSeen;
        private float _splitAt = float.NegativeInfinity;
        private GUIStyle _bigStyle;
        private GUIStyle _plateStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _rightStyle;
        private GUIStyle _resultTimeStyle;
        private GUIStyle _rowStyle;
        private GUIStyle _rowRightStyle;
        private GUIStyle _rankStyle;
        private GUIStyle _rankRightStyle;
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
            _coinIcon = GuideIcons.Coin(64);
        }

        private void OnDestroy()
        {
            if (_coinIcon != null)
            {
                Destroy(_coinIcon);
            }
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
                if (_guides.Add(world, Gold, _coinIcon, remaining == 1 ? Loc.T("LAST", "ラスト") : "COIN", announce: "tacoin",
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
                return Loc.T("RANKING ...", "ランキングに送っています……");
            }
            if (run.Ranking.Status != System.Threading.Tasks.TaskStatus.RanToCompletion)
            {
                // Load は例外を投げない約束なので、ここに来るのは不具合（理由はログに出る）。
                return Loc.T("Could not load the ranking", "ランキングを読めませんでした");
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
            return Loc.T($"RANKING  #{view.Own.Rank} / {Math.Max(view.Total, view.Own.Rank)}", $"ランキング  {view.Own.Rank} 位 / {Math.Max(view.Total, view.Own.Rank)} 人");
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
            EnsureStyles();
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
                GuidePlate.DrawText(new Rect(0f, Screen.height - 138f, Screen.width, 30f),
                    Loc.T("BACKSPACE / PAUSE → RETRY: START OVER", "Backspace ／ 一時停止の RETRY: やり直す"), _smallStyle,
                    new Color(1f, 1f, 1f, 0.85f));
            }
            GUI.color = previous;
        }

        // タイマーの下の札: 左に集めた数と 4 つの区切りの目盛りのバー、右に自己ベスト。下の端の y を返す。
        private float DrawPlate(TimeAttackRun run, float y)
        {
            const float width = 520f;
            const float height = 58f;
            var rect = new Rect(Screen.width * 0.5f - width * 0.5f, y, width, height);
            GUI.color = HudFade.Apply(new Color(0.02f, 0.03f, 0.07f, 0.78f));
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = HudFade.Apply(Gold);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 6f, rect.height), Texture2D.whiteTexture);

            GUI.color = HudFade.Apply(Color.white);
            GUI.DrawTexture(new Rect(rect.x + 18f, rect.y + 13f, 26f, 26f), _coinIcon);
            GuidePlate.DrawText(new Rect(rect.x + 52f, rect.y + 2f, 220f, 40f), CoinsText, _plateStyle, Color.white);
            GuidePlate.DrawText(new Rect(rect.xMax - 236f, rect.y + 2f, 220f, 40f), BestText, _rightStyle,
                run.Best != null ? Gold : new Color(1f, 1f, 1f, 0.5f));

            // バー: 集めた割合。区切り（25%・50%・75%）に目盛り、届いた区切りは金色。
            var bar = new Rect(rect.x + 18f, rect.yMax - 13f, rect.width - 36f, 5f);
            GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, 0.18f));
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            float fill = run.Total > 0 ? (float)run.Collected / run.Total : 0f;
            GUI.color = HudFade.Apply(Gold);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * fill, bar.height), Texture2D.whiteTexture);
            for (int i = 0; i < TimeAttackRecord.SplitCount - 1; i++)
            {
                float x = bar.x + bar.width * (i + 1) / TimeAttackRecord.SplitCount;
                GUI.color = HudFade.Apply(run.SplitAt(i) >= 0 ? Gold : new Color(1f, 1f, 1f, 0.6f));
                GUI.DrawTexture(new Rect(x - 1.5f, bar.y - 4f, 3f, bar.height + 8f), Texture2D.whiteTexture);
            }
            return rect.yMax;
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
            GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), rect.center);
            int quarter = (_lastSplit + 1) * 25;
            GuidePlate.DrawText(rect, $"{quarter}%  {SplitText}", _bigStyle, HudFade.Apply(color));
            GUI.matrix = matrix;
        }

        // 結果: ステージとキャラクター、クリアの時間、NEW RECORD! か自己ベストとの差、区切りごとの時間と差。
        private void DrawResult(TimeAttackRun run)
        {
            const float width = 640f;
            float height = RankingText.Length > 0 ? 530f : 470f;
            Matrix4x4 matrix = HudScale.Begin(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            var rect = new Rect(Screen.width * 0.5f - width * 0.5f, Screen.height * 0.5f - 320f, width, height);
            GUI.color = new Color(0.02f, 0.03f, 0.07f, 0.86f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Gold;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 4f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 4f, rect.width, 4f), Texture2D.whiteTexture);

            GameFlow flow = FindFirstObjectByType<GameFlow>();
            string stage = flow != null && flow.TargetStage != null ? flow.TargetStage.DisplayName : string.Empty;
            string character = _feed.CharacterOf(0) != null ? _feed.CharacterOf(0).DisplayName : string.Empty;
            GuidePlate.DrawText(new Rect(rect.x, rect.y + 14f, rect.width, 28f), $"TIME ATTACK  ·  {stage}  ·  {character}", _smallStyle,
                new Color(1f, 1f, 1f, 0.75f));
            GuidePlate.DrawText(new Rect(rect.x, rect.y + 46f, rect.width, 96f), TimeAttackRecord.Format(run.ClearTicks), _resultTimeStyle, Color.white);
            Color headline = run.NewRecord ? Color.HSVToRGB(Mathf.Repeat(Time.time * 0.6f, 1f), 0.65f, 1f) : Even;
            GuidePlate.DrawText(new Rect(rect.x, rect.y + 142f, rect.width, 48f), ResultHeadline, _bigStyle, headline);

            // 区切りごと: 割合・時間・自己ベストとの差（自己ベストを更新したときは、更新する前の自己ベストと比べる）。
            float rowY = rect.y + 206f;
            for (int i = 0; i < TimeAttackRecord.SplitCount; i++)
            {
                var row = new Rect(rect.x + 70f, rowY + i * 52f, rect.width - 140f, 44f);
                GUI.color = new Color(1f, 1f, 1f, i % 2 == 0 ? 0.06f : 0.02f);
                GUI.DrawTexture(row, Texture2D.whiteTexture);
                GuidePlate.DrawText(new Rect(row.x + 16f, row.y, 120f, row.height), $"{(i + 1) * 25}%", _rowStyle, Gold);
                GuidePlate.DrawText(new Rect(row.x + 130f, row.y, 200f, row.height), TimeAttackRecord.Format(run.SplitAt(i)), _rowStyle, Color.white);
                if (run.TryDelta(i, out int delta))
                {
                    Color color = delta < 0 ? Faster : delta > 0 ? Slower : Even;
                    GuidePlate.DrawText(new Rect(row.xMax - 196f, row.y, 180f, row.height), TimeAttackRecord.FormatDelta(delta), _rowRightStyle, color);
                }
            }
            // ネットワークのランキング: 左に順位（1〜3 位は金・銀・銅）、右にすぐ上の順位までの差（docs/23 6.25）。
            if (RankingText.Length > 0)
            {
                var row = new Rect(rect.x + 30f, rowY + TimeAttackRecord.SplitCount * 52f + 8f, rect.width - 60f, 48f);
                Color color = _rankingRank > 0 ? RankColor(_rankingRank) : Even;
                GUI.color = new Color(color.r, color.g, color.b, 0.16f);
                GUI.DrawTexture(row, Texture2D.whiteTexture);
                GUI.color = color;
                GUI.DrawTexture(new Rect(row.x, row.y, 5f, row.height), Texture2D.whiteTexture);
                bool hasGap = _rankingGap.Length > 0;
                GuidePlate.DrawText(new Rect(row.x + 18f, row.y, hasGap ? 320f : row.width - 30f, row.height), RankingText, _rankStyle,
                    _rankingRank > 0 ? Color.white : Even);
                if (hasGap)
                {
                    GuidePlate.DrawText(new Rect(row.xMax - 276f, row.y, 264f, row.height), _rankingGap, _rankRightStyle, color);
                }
            }
            GUI.matrix = matrix;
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

        private void EnsureStyles()
        {
            if (_bigStyle != null)
            {
                return;
            }
            _bigStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter });
            _plateStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
            _rightStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight });
            _smallStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
            _resultTimeStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 84, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
            _rowStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
            _rowRightStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight });
            _rankStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
            _rankRightStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight });
            foreach (GUIStyle style in new[] { _bigStyle, _plateStyle, _rightStyle, _smallStyle, _resultTimeStyle, _rowStyle, _rowRightStyle, _rankStyle, _rankRightStyle })
            {
                style.normal.textColor = Color.white;
                style.wordWrap = false;
                style.clipping = TextClipping.Overflow;
            }
        }
    }
}
