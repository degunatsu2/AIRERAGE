using System.Collections.Generic;
using Airerage.Core.Replay;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// リプレイの操作の表示（docs/23_quality_up_plan.md T10-10）。画面の下に:
    /// - タイムライン: 見た所（白）、先読みが済んだ所（薄い灰色）、切り抜きの範囲（黄色）、撃破の印（撃破された人の色の菱形。手柄の人が
    ///   分かれば、その色の縁）、試合の始まり・アディショナルタイム・終わりの目盛り、ずれた位置（赤）、今の位置。クリック・ドラッグで飛べる
    ///   （YouTube や Overwatch のリプレイのように、ドラッグの間は止める）。
    /// - その下の行: 再生の状態・時間 ／ 長さ・速さ・カメラ・切り抜き、右に操作の説明（キーボード ／ ゲームパッド。U-8）。
    /// - 左上に見出し（ステージ・モード・日時）。別の版の記録・ずれたときは注意の帯。操作の知らせは真ん中の下に 2 秒。
    /// 状態を読むだけで、書き換えない（飛ぶのは IReplayFeed.SeekTo）。H ／ SELECT で隠せる（知らせとずれの注意だけ残す）。
    /// </summary>
    public sealed class ReplayHud : MonoBehaviour
    {
        [Tooltip("状態を読む相手（ReplayRunner。ISimulationFeed・IReplayFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("知らせを出す秒数")]
        [SerializeField] private float _messageSeconds = 2.2f;

        private static readonly Color Panel = new Color(0.02f, 0.03f, 0.07f, 0.82f);
        private static readonly Color Track = new Color(1f, 1f, 1f, 0.16f);
        private static readonly Color Scanned = new Color(1f, 1f, 1f, 0.3f);
        private static readonly Color Played = new Color(0.35f, 0.85f, 1f, 1f);
        private static readonly Color ClipColor = new Color(1f, 0.82f, 0.2f, 0.55f);
        private static readonly Color Warning = new Color(1f, 0.38f, 0.32f, 1f);

        private ISimulationFeed _feed;
        private IReplayFeed _replay;
        private GUIStyle _style;
        private GUIStyle _smallStyle;
        private GUIStyle _rightStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _messageStyle;
        private GUIStyle _centerSmallStyle;
        private bool _dragging;
        private bool _resumeAfterDrag;

        /// <summary>下の行の状態の文字（テスト用）。</summary>
        public string StatusText { get; private set; } = string.Empty;

        /// <summary>このフレームに描いた撃破の印の数（テスト用）。</summary>
        public int MarksDrawn { get; private set; }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _replay = _source as IReplayFeed;
            if (_feed == null || _replay == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed・IReplayFeed）が設定されていません", this);
                enabled = false;
            }
        }

        private void Update()
        {
            StatusText = BuildStatus();
        }

        private string BuildStatus()
        {
            if (_replay.Length <= 0)
            {
                return string.Empty;
            }
            string state = _replay.Seeking ? "SEEK" : _replay.Paused ? "PAUSED" : "PLAY";
            string camera = _replay.FollowTarget < 0 ? Loc.T("WHOLE STAGE", "ステージ全体") : _feed.LabelOf(_replay.FollowTarget);
            string text = $"{state}   {ReplayRunner.FormatTime(_replay.Position)} / {ReplayRunner.FormatTime(_replay.Length)}   "
                + $"{ReplayRunner.SpeedLabel(_replay.Speed)}   {Loc.T("CAMERA", "カメラ")}: {camera}";
            if (_replay.ClipIn >= 0 || _replay.ClipOut >= 0)
            {
                string start = ReplayRunner.FormatTime(System.Math.Max(0, _replay.ClipIn));
                string end = ReplayRunner.FormatTime(_replay.ClipOut >= 0 ? _replay.ClipOut : _replay.Length);
                text += $"   CLIP {start} - {end}";
            }
            return text;
        }

        private void OnGUI()
        {
            MarksDrawn = 0;
            if (_replay.Length <= 0)
            {
                DrawMessage();
                return;
            }
            EnsureStyles();
            bool active = _replay.ControlsActive;
            if (active && !_replay.HudHidden)
            {
                Matrix4x4 matrix = HudScale.Begin(new Vector2(Screen.width * 0.5f, Screen.height));
                // 拡大しても横にはみ出さないように、見える幅の中に並べる。
                HudScale.VisibleSpan(Screen.width, HudScale.Factor, out float left, out float width);
                DrawBar(left, width);
                GUI.matrix = matrix;
                DrawTitle();
            }
            else if (_dragging)
            {
                EndDrag();
            }
            DrawWarning();
            DrawMessage();
        }

        private void EnsureStyles()
        {
            if (_style != null)
            {
                return;
            }
            _style = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
            _smallStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
            _rightStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight });
            _titleStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleLeft });
            _messageStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter });
            _centerSmallStyle = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        }

        // 画面の下の帯（タイムラインと状態の行と操作の説明）。
        private void DrawBar(float left, float width)
        {
            float height = 124f;
            var panel = new Rect(left, Screen.height - height, width, height);
            Fill(panel, Panel);
            Fill(new Rect(panel.x, panel.y, panel.width, 3f), Played);

            var bar = new Rect(left + 60f, Screen.height - 92f, width - 120f, 10f);
            int length = _replay.Length;
            float X(int position) => bar.x + bar.width * Mathf.Clamp01((float)position / length);

            Fill(bar, Track);
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(_replay.ScanProgress), bar.height), Scanned);
            if (_replay.ViewStart > 0)
            {
                // 見始めより前（切り抜きの前の部分）は暗く。
                Fill(new Rect(bar.x, bar.y, X(_replay.ViewStart) - bar.x, bar.height), new Color(0f, 0f, 0f, 0.5f));
            }
            Fill(new Rect(X(_replay.ViewStart), bar.y, Mathf.Max(0f, X(_replay.Position) - X(_replay.ViewStart)), bar.height), Played);
            if (_replay.ClipIn >= 0 || _replay.ClipOut >= 0)
            {
                float a = X(System.Math.Max(0, _replay.ClipIn));
                float b = X(_replay.ClipOut >= 0 ? _replay.ClipOut : length);
                Fill(new Rect(a, bar.y - 6f, Mathf.Max(2f, b - a), bar.height + 12f), ClipColor);
                Fill(new Rect(a - 1.5f, bar.y - 10f, 3f, bar.height + 20f), new Color(1f, 0.82f, 0.2f, 1f));
                Fill(new Rect(b - 1.5f, bar.y - 10f, 3f, bar.height + 20f), new Color(1f, 0.82f, 0.2f, 1f));
            }
            DrawMarks(bar, X);
            if (_replay.DivergedAt >= 0)
            {
                Fill(new Rect(X(_replay.DivergedAt) - 2f, bar.y - 12f, 4f, bar.height + 24f), Warning);
            }
            // 今の位置（縦の線と菱形）。
            float head = X(_replay.Position);
            Fill(new Rect(head - 1.5f, bar.y - 12f, 3f, bar.height + 24f), Color.white);
            Diamond(new Vector2(head, bar.y - 14f), 7f, Color.white);

            HandleMouse(bar, length);

            if (_replay.ScanProgress < 1f)
            {
                GuidePlate.DrawText(new Rect(bar.xMax - 400f, Screen.height - 120f, 400f, 22f),
                    Loc.T("SCANNING ", "読み込み中 ") + Mathf.RoundToInt(_replay.ScanProgress * 100f) + "%",
                    _rightStyle, new Color(1f, 1f, 1f, 0.7f));
            }
            GuidePlate.DrawText(new Rect(bar.x, Screen.height - 64f, bar.width, 32f), StatusText, _style, Color.white);
            GuidePlate.DrawText(new Rect(bar.x, Screen.height - 32f, bar.width, 26f), Help(), _smallStyle, new Color(1f, 1f, 1f, 0.72f));
        }

        // 撃破の印（撃破された人の色の菱形。手柄の人が分かれば、その色の縁）と、始まり・アディショナルタイム・終わりの目盛り。
        private void DrawMarks(Rect bar, System.Func<int, float> x)
        {
            IReadOnlyList<ReplayMark> marks = _replay.Marks;
            for (int i = 0; i < marks.Count; i++)
            {
                ReplayMark mark = marks[i];
                float at = x(mark.Position);
                switch (mark.Kind)
                {
                    case ReplayMarkKind.Knockout:
                    {
                        var center = new Vector2(at, bar.y + bar.height + 12f);
                        if (mark.Attacker >= 0 && mark.Attacker < _feed.CharacterCount)
                        {
                            Diamond(center, 8f, _feed.ColorOf(mark.Attacker));
                        }
                        Diamond(center, 5.5f, mark.Player >= 0 && mark.Player < _feed.CharacterCount ? _feed.ColorOf(mark.Player) : Color.white);
                        MarksDrawn++;
                        break;
                    }
                    case ReplayMarkKind.Overtime:
                        Fill(new Rect(at - 1f, bar.y - 6f, 2f, bar.height + 12f), new Color(1f, 0.55f, 0.2f, 1f));
                        break;
                    default:
                        Fill(new Rect(at - 1f, bar.y - 6f, 2f, bar.height + 12f), new Color(1f, 1f, 1f, 0.8f));
                        break;
                }
            }
        }

        // タイムラインのクリックとドラッグ（ドラッグの間は止め、離したら前の状態に戻す）。
        private void HandleMouse(Rect bar, int length)
        {
            Event e = Event.current;
            var hit = new Rect(bar.x - 8f, bar.y - 18f, bar.width + 16f, bar.height + 40f);
            int Position(Vector2 mouse) => Mathf.RoundToInt(Mathf.Clamp01((mouse.x - bar.x) / bar.width) * length);
            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0 && hit.Contains(e.mousePosition):
                    _dragging = true;
                    _resumeAfterDrag = !_replay.Paused;
                    if (_resumeAfterDrag && _source is ReplayRunner runner)
                    {
                        runner.TogglePause();
                    }
                    _replay.SeekTo(Position(e.mousePosition));
                    e.Use();
                    break;
                case EventType.MouseDrag when _dragging:
                    _replay.SeekTo(Position(e.mousePosition));
                    e.Use();
                    break;
                case EventType.MouseUp when _dragging:
                    EndDrag();
                    e.Use();
                    break;
            }
            if (!_dragging && hit.Contains(e.mousePosition))
            {
                // 指した所の時間。
                float hx = Mathf.Clamp(e.mousePosition.x, bar.x, bar.xMax);
                GuidePlate.DrawText(new Rect(hx - 80f, bar.y - 44f, 160f, 24f), ReplayRunner.FormatTime(Position(e.mousePosition)),
                    _centerSmallStyle, Color.white);
            }
        }

        private void EndDrag()
        {
            _dragging = false;
            if (_resumeAfterDrag && _replay.Paused && _source is ReplayRunner runner)
            {
                runner.TogglePause();
            }
            _resumeAfterDrag = false;
        }

        // 操作の説明（最後に触った機器か、オプションの BUTTON PROMPTS の機器の方だけ。U-8）。
        private static string Help()
        {
            string P(string key, string pad) => InputPrompts.Pick(key, pad);
            return string.Join("    ", new[]
            {
                P("Space", "A") + " " + Loc.T("play", "再生"),
                P("← →", "LB RB") + " " + Loc.T("±5s", "±5秒"),
                P("Q E", "LT RT") + " " + Loc.T("KO", "撃破へ"),
                P(", .", "D-PAD ← →") + " " + Loc.T("frame", "コマ送り"),
                P("↑ ↓", "D-PAD ↑ ↓") + " " + Loc.T("speed", "速さ"),
                P("Tab 0-8", "Y") + " " + Loc.T("camera", "カメラ"),
                P("I O", "L3 R3") + " " + Loc.T("clip", "切り抜き"),
                P("Backspace", "B") + " " + Loc.T("clear", "取り消し"),
                P("S", "X") + " " + Loc.T("save", "保存"),
                P("H", "SELECT") + " " + Loc.T("hide", "隠す"),
                P("Esc", "START") + " " + Loc.T("menu", "メニュー"),
            });
        }

        private void DrawTitle()
        {
            string title = _replay.Title;
            if (string.IsNullOrEmpty(title))
            {
                return;
            }
            Matrix4x4 matrix = HudScale.Begin(new Vector2(0f, 0f));
            var rect = new Rect(24f, 20f, 900f, 36f);
            Fill(new Rect(rect.x - 8f, rect.y, 12f + GameFonts.CalcSize(_titleStyle, new GUIContent("REPLAY   " + title)).x + 16f, rect.height), Panel);
            Fill(new Rect(rect.x - 8f, rect.y, 4f, rect.height), Played);
            GuidePlate.DrawText(rect, "REPLAY   " + title, _titleStyle, Color.white);
            GUI.matrix = matrix;
        }

        // 別の版の記録・ずれたときの注意（隠していても出す）。
        private void DrawWarning()
        {
            string text = null;
            if (_replay.DivergedAt >= 0)
            {
                text = Loc.T("This replay does not match this version from ", "この版では結果が合いません（")
                    + ReplayRunner.FormatTime(_replay.DivergedAt) + Loc.T(". What you see may differ from the real match.", " から。実際の試合と違う動きになります）");
            }
            else if (!_replay.SameBuild)
            {
                text = Loc.T("Recorded by another version. Playback stops being exact if a mismatch is found.",
                    "別の版の記録です。結果がずれたら、ここでお知らせします。");
            }
            if (text == null)
            {
                return;
            }
            EnsureStyles();
            // 左上の見出しの下（上の真ん中のタイマーと、右上の札に重ならない所）。
            Matrix4x4 matrix = HudScale.Begin(new Vector2(0f, 0f));
            float width = Mathf.Min(GameFonts.CalcSize(_smallStyle, new GUIContent(text)).x + 32f, Screen.width * 0.42f);
            var rect = new Rect(16f, 62f, width, 30f);
            Fill(rect, new Color(0.25f, 0.02f, 0.02f, 0.8f));
            GuidePlate.DrawText(new Rect(rect.x + 16f, rect.y, rect.width - 24f, rect.height), text, _smallStyle,
                _replay.DivergedAt >= 0 ? Warning : new Color(1f, 0.85f, 0.4f));
            GUI.matrix = matrix;
        }

        private void DrawMessage()
        {
            string message = _replay.Message;
            float age = Time.unscaledTime - _replay.MessageTime;
            if (string.IsNullOrEmpty(message) || age > _messageSeconds)
            {
                return;
            }
            EnsureStyles();
            float alpha = Mathf.Clamp01((_messageSeconds - age) / 0.4f);
            var rect = new Rect(Screen.width * 0.5f - 500f, Screen.height - 190f, 1000f, 44f);
            GuidePlate.DrawText(rect, message, _messageStyle, new Color(1f, 1f, 1f, alpha));
        }

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // 中心 c・半径 r の菱形（45° 回した四角）。
        private static void Diamond(Vector2 c, float r, Color color)
        {
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, c);
            float s = r * 1.414f;
            Fill(new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s), color);
            GUI.matrix = matrix;
        }
    }
}
