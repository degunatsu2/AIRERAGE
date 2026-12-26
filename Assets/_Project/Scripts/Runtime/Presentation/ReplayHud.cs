using System.Collections.Generic;
using Airerage.Core.Replay;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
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

        private static readonly Color Played = new Color(0.35f, 0.85f, 1f, 1f);
        private static readonly Color Warning = new Color(1f, 0.38f, 0.32f, 1f);

        // 下の帯の高さと、タイムラインの上の縁までの高さ（画面の下から。基準の大きさ）。
        private const float BarHeight = 128f;
        private const float TrackY = 92f;
        private const float TrackHeight = 12f;

        private ISimulationFeed _feed;
        private IReplayFeed _replay;
        private readonly HudSheet _panel = new HudSheet();
        private readonly HudSheet _title = new HudSheet();
        private readonly HudSheet _warning = new HudSheet();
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

        private void OnDestroy()
        {
            _panel.Dispose();
            _title.Dispose();
            _warning.Dispose();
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

        // 画面の下の帯（タイムラインと状態の行と操作の説明）。
        private void DrawBar(float left, float width)
        {
            var bar = new Rect(left + 70f, Screen.height - TrackY, width - 140f, TrackHeight);
            int length = _replay.Length;
            HandleMouse(bar, length);
            if (!HudCanvas.Painting)
            {
                return;
            }
            DrawPanel(left, width);

            ShapeBrush b = HudCanvas.Begin(new Vector2(bar.x, bar.center.y));
            float X(int position) => bar.width * Mathf.Clamp01((float)position / length);
            const float h = TrackHeight;
            b.Slant(bar.width * 0.5f, 0f, bar.width, h, Skin.Lean, Skin.InkLift);
            Part(b, 0f, bar.width * Mathf.Clamp01(_replay.ScanProgress), h, new Color(0.3f, 0.35f, 0.48f));
            // 見始めより前（切り抜きの前の部分）は、地の色に沈める。
            Part(b, 0f, X(_replay.ViewStart), h, Skin.InkLift);
            Part(b, X(_replay.ViewStart), X(_replay.Position), h, Played);
            if (_replay.ClipIn >= 0 || _replay.ClipOut >= 0)
            {
                float from = X(System.Math.Max(0, _replay.ClipIn));
                float to = X(_replay.ClipOut >= 0 ? _replay.ClipOut : length);
                Part(b, from, Mathf.Max(from + 2f, to), h, Color.Lerp(Skin.Gold, Color.white, 0.1f));
                b.Slant(from, 0f, 4f, h + 20f, Skin.Lean, Skin.Gold);
                b.Slant(to, 0f, 4f, h + 20f, Skin.Lean, Skin.Gold);
            }
            DrawMarks(b, X);
            if (_replay.DivergedAt >= 0)
            {
                b.Slant(X(_replay.DivergedAt), 0f, 5f, h + 24f, Skin.Lean, Warning);
            }
            // 今の位置（斜めの線と、上の三角）。
            float head = X(_replay.Position);
            b.Slant(head, 0f, 9f, h + 16f, Skin.Lean, Skin.Ink);
            b.Slant(head, 0f, 4f, h + 14f, Skin.Lean, Color.white);
            float tip = head + (h * 0.5f + 7f) * Skin.Lean;
            b.Triangle(new Vector2(tip - 9f, h * 0.5f + 20f), new Vector2(tip + 9f, h * 0.5f + 20f), new Vector2(tip, h * 0.5f + 6f), Color.white);
            Vector2 mouse = Event.current.mousePosition;
            if (!_dragging && HitOf(bar).Contains(mouse))
            {
                // 指した所の時間。
                float at = Mathf.Clamp(mouse.x - bar.x, 0f, bar.width);
                b.Slant(at + 12f, 36f, 84f, 24f, Skin.Lean, Color.white);
                b.Text(ReplayRunner.FormatTime(PositionAt(bar, length, mouse)), at + 12f, 30f, 12f, 0.5f, Skin.Ink, 0.02f);
            }
            HudCanvas.End();
        }

        // タイムラインの from から to までを塗る。
        private static void Part(ShapeBrush b, float from, float to, float h, Color color)
        {
            if (to - from > 0.5f)
            {
                b.Slant((from + to) * 0.5f, 0f, to - from, h, Skin.Lean, color);
            }
        }

        // 画面の下の墨の帯。上の縁に水色の太い線、左から右へ状態の札と操作の説明（中身が変わったときだけ描き直す）。
        private void DrawPanel(float left, float width)
        {
            string help = Help();
            int scan = _replay.ScanProgress < 1f ? Mathf.RoundToInt(_replay.ScanProgress * 100f) : -1;
            string state = _replay.Seeking ? "SEEK" : _replay.Paused ? "PAUSED" : "PLAY";
            string rest = StatusText.StartsWith(state) ? StatusText.Substring(state.Length).TrimStart() : StatusText;
            HudKey key = new HudKey().Add(width).Add(state).Add(rest).Add(help).Add(scan);
            if (HudCanvas.Begin(_panel, key, new Vector2(left, Screen.height), out ShapeBrush b))
            {
                b.Rect(width * 0.5f, BarHeight * 0.5f - 6f, width + 20f, BarHeight + 12f, Skin.Ink);
                b.Rect(width * 0.5f, BarHeight + 2.5f, width + 20f, 5f, Played);
                Color face = _replay.Paused || _replay.Seeking ? Color.white : Played;
                float tag = ShapeBrush.Width(state, 14f, 0.03f) + 34f;
                b.Slant(70f + tag * 0.5f, 51f, tag, 30f, Skin.Lean, face);
                b.Text(state, 70f + tag * 0.5f, 44f, 14f, 0.5f, Skin.Ink, 0.03f);
                HudCanvas.Text(rest, 70f + tag + 22f, 44f, 14f, 0f, Color.white, width - tag - 170f, 0.03f);
                HudCanvas.Text(help, 70f, 13f, 9f, 0f, new Color(1f, 1f, 1f, 0.75f), width - 140f, 0.02f);
                if (scan >= 0)
                {
                    HudCanvas.Text(Loc.T("SCANNING ", "読み込み中 ") + scan + "%", width - 70f, BarHeight + 14f, 11f, 1f, Color.white);
                }
            }
            HudCanvas.End();
        }

        // 撃破の印（撃破された人の色の菱形。手柄の人が分かれば、その色の縁）と、始まり・アディショナルタイム・終わりの目盛り。
        private void DrawMarks(ShapeBrush b, System.Func<int, float> x)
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
                        var center = new Vector2(at - 5f, -TrackHeight * 0.5f - 11f);
                        bool known = mark.Attacker >= 0 && mark.Attacker < _feed.CharacterCount;
                        b.Diamond(center, 10f, known ? _feed.ColorOf(mark.Attacker) : Skin.Ink);
                        b.Diamond(center, 6f, mark.Player >= 0 && mark.Player < _feed.CharacterCount ? _feed.ColorOf(mark.Player) : Color.white);
                        MarksDrawn++;
                        break;
                    }
                    case ReplayMarkKind.Overtime:
                        b.Slant(at, 0f, 3.5f, TrackHeight + 12f, Skin.Lean, new Color(1f, 0.55f, 0.2f, 1f));
                        break;
                    default:
                        b.Slant(at, 0f, 3f, TrackHeight + 12f, Skin.Lean, new Color(1f, 1f, 1f, 0.85f));
                        break;
                }
            }
        }

        // タイムラインのクリックとドラッグ（ドラッグの間は止め、離したら前の状態に戻す）。
        private void HandleMouse(Rect bar, int length)
        {
            Event e = Event.current;
            Rect hit = HitOf(bar);
            int Position(Vector2 mouse) => PositionAt(bar, length, mouse);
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
        }

        // タイムラインの、押せる範囲と、指した所の位置。
        private static Rect HitOf(Rect bar) => new Rect(bar.x - 8f, bar.y - 18f, bar.width + 16f, bar.height + 40f);

        private static int PositionAt(Rect bar, int length, Vector2 mouse) => Mathf.RoundToInt(Mathf.Clamp01((mouse.x - bar.x) / bar.width) * length);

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
                P("Q E", "LT RT") + " " + Loc.T("KO", "撃破"),
                P(", .", "D-PAD ← →") + " " + Loc.T("frame", "コマ送り"),
                P("↑ ↓", "D-PAD ↑ ↓") + " " + Loc.T("speed", "速度"),
                P("Tab 0-8", "Y") + " " + Loc.T("camera", "カメラ"),
                P("I O", "L3 R3") + " " + Loc.T("clip", "クリップ"),
                P("Backspace", "B") + " " + Loc.T("clear", "解除"),
                P("S", "X") + " " + Loc.T("save", "保存"),
                P("H", "SELECT") + " " + Loc.T("hide", "非表示"),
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
            if (!HudCanvas.Painting)
            {
                return;
            }
            Matrix4x4 matrix = HudScale.Begin(Vector2.zero);
            if (HudCanvas.Begin(_title, new HudKey().Add(title), new Vector2(18f, 38f), out ShapeBrush b))
            {
                const float h = 38f;
                const float tag = 122f;
                float name = HudCanvas.Width(title, 13f, 0.03f) + 46f;
                b.Slant(tag + name * 0.5f, 0f, name, h, Skin.Lean, Skin.Ink);
                b.Slant(tag * 0.5f + 6f, 0f, tag, h, Skin.Lean, Played);
                b.Text("REPLAY", tag * 0.5f + 6f, -7f, 14f, 0.5f, Skin.Ink, 0.04f);
                HudCanvas.Text(title, tag + 24f, -6.5f, 13f, 0f, Color.white, 0f, 0.03f);
            }
            HudCanvas.End();
            GUI.matrix = matrix;
        }

        // 別の版の記録・ずれたときの注意（隠していても出す）。
        private void DrawWarning()
        {
            string text = null;
            if (_replay.DivergedAt >= 0)
            {
                text = Loc.T("Out of sync since ", "再生にずれが発生しています（")
                    + ReplayRunner.FormatTime(_replay.DivergedAt) + Loc.T(". The result may differ from the actual match.", " 以降）。実際の試合とは異なる場合があります");
            }
            else if (!_replay.SameBuild)
            {
                text = Loc.T("Recorded with another version. Playback may be inaccurate.",
                    "バージョンが異なるため、正しく再生されない場合があります。");
            }
            if (text == null)
            {
                return;
            }
            if (!HudCanvas.Painting)
            {
                return;
            }
            // 左上の見出しの下（上の真ん中のタイマーと、右上の札に重ならない所）。
            Matrix4x4 matrix = HudScale.Begin(Vector2.zero);
            Color face = _replay.DivergedAt >= 0 ? Warning : Skin.Gold;
            if (HudCanvas.Begin(_warning, new HudKey().Add(text).Add(face), new Vector2(12f, 78f), out ShapeBrush b))
            {
                float room = Screen.width / Mathf.Max(0.01f, HudScale.Factor) * 0.42f;
                float width = Mathf.Min(HudCanvas.Width(text, 10f) + 60f, room);
                b.Slant(width * 0.5f + 6f, 0f, width, 28f, Skin.Lean, face);
                HudGlyphs.Pointer(b, new Vector2(30f, -1f), 15f, 90f, Skin.Ink);
                HudCanvas.Text(text, 44f, -5f, 10f, 0f, Skin.Ink, width - 54f);
            }
            HudCanvas.End();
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
            float alpha = Mathf.Clamp01((_messageSeconds - age) / 0.4f);
            HudCanvas.Word(message, new Vector2(Screen.width * 0.5f, Screen.height - (BarHeight + 44f) * HudScale.Factor), 20f * HudScale.World, new Color(1f, 1f, 1f, alpha));
        }
    }
}
