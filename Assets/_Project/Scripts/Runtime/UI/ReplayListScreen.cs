using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Airerage.Core.Common;
using Airerage.Core.Items;
using Airerage.Core.Match;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// リプレイの一覧（docs/23_quality_up_plan.md T10-10。SINGLE の下の REPLAYS）。
    /// - 上のタブ: RECENT（自動で残した最近の 20 試合）・SAVED（自分で残したリプレイと切り抜き）・TIME ATTACK（自己ベストの走り）・
    ///   RECEIVED（友だちから受け取ったリプレイ。T10-12）。← → ／ LB RB とクリックで切り替える。
    /// - 左の行（新しい順）: 日時とステージ、札の右にモードと長さ。右にステージの名前の見出しと、人・キャラクター・ルール・再生できるかの説明。
    ///   カーソルの行のステージを、メニューの背景に映す（ステージ選択と同じ）。
    /// - Enter ／ A で再生、S ／ Y で SAVED に残す（自動で消されなくなる）、Del ／ X を 2 回で消す（間違えて消さないように）。
    ///   読めない・この版で再生できない記録も出して、理由を見せる（消せる）。
    /// - 送るリプレイを選ぶ形（ShowPicker。NETWORK の下の REPLAY SHARE から。T10-12）: Enter ／ A で Picked、残す・消すはしない。
    /// 手本: SC2・Smash Bros.・Street Fighter 6 のリプレイの一覧（日時・ステージ・キャラクター・長さを 1 行に、詳しくは選んだときに）。
    /// </summary>
    public sealed class ReplayListScreen : MonoBehaviour
    {
        /// <summary>行の左の端（見出しの 1 文字目の線）。</summary>
        public const float RowLeft = 66f;

        /// <summary>行の間隔。</summary>
        public const float RowStep = 78f;

        /// <summary>タブの置き場所のフォルダ（RECENT・SAVED・TIME ATTACK・INBOX の順）。</summary>
        public static readonly string[] TabKinds =
        {
            ReplayStore.RecentFolder, ReplayStore.SavedFolder, ReplayStore.TimeAttackFolder, ReplayStore.ReceivedFolder,
        };

        // 操作の説明（ふだん・送るリプレイを選ぶとき）。
        public const string HintEnglish =
            "↑↓: select     ← → / LB RB: tab     Enter / A: play     S / Y: keep     Del / X: delete     Esc / B: back";
        public const string HintJapanese =
            "↑↓:選択　　← → ／ LB RB: タブ　　Enter ／ A: 再生　　S ／ Y: 残す　　Del ／ X: 消す　　Esc ／ B: 戻る";
        private const string PickHintEnglish = "↑↓: select     ← → / LB RB: tab     Enter / A: send this replay     Esc / B: back";
        private const string PickHintJapanese = "↑↓:選択　　← → ／ LB RB: タブ　　Enter ／ A: このリプレイを送る　　Esc ／ B: 戻る";

        // 消すときに、もう一度押すのを待つ秒数。
        private const float DeleteConfirmSeconds = 3f;

        [Tooltip("行の札の元（隠しておき、実行中に行の数だけ複製する）")]
        [SerializeField] private MenuOption _template;
        [Tooltip("行を並べるスクロールの中身")]
        [SerializeField] private RectTransform _content;
        [Tooltip("タブの名前（RECENT・SAVED・TIME ATTACK・RECEIVED の順。押すと切り替える）")]
        [SerializeField] private Text[] _tabs = new Text[0];
        [Tooltip("今のタブの下の線")]
        [SerializeField] private RectTransform _tabLine;
        [Tooltip("右の見出しの札（ステージの名前）")]
        [SerializeField] private HeadingPlate _heading;
        [Tooltip("右の説明の札（人・キャラクター・ルール・再生できるか）")]
        [SerializeField] private DescriptionPlate _description;
        [Tooltip("左の白い背景（帯をカーソルのステージの色に）")]
        [SerializeField] private MainMenuPanel _panel;
        [Tooltip("案内（空・消す確認・残した、など）")]
        [SerializeField] private Text _note;
        [Tooltip("キャラクターの一覧（説明のキャラクターの名前）")]
        [SerializeField] private CharacterRoster _roster;
        [Tooltip("操作の説明（送るリプレイを選ぶときに書き換える。なくてもよい）")]
        [SerializeField] private Text _hint;

        private readonly List<MenuOption> _rows = new List<MenuOption>();
        private readonly List<ReplayEntry> _entries = new List<ReplayEntry>();
        private readonly List<StageDefinition> _stages = new List<StageDefinition>();
        private ReplayStore _store;
        private GameFlow _flow;
        private int _tab;
        private int _selected = -1;
        private string _armedPath;
        private float _armedAt;
        private int _shownAtFrame = -1;
        private Color _tabColor = Color.black;
        private bool _picking;

        /// <summary>再生を選んだ（行とステージ）。</summary>
        public event Action<ReplayEntry, StageDefinition> PlayRequested;

        /// <summary>送るリプレイを選んだ（ShowPicker で出したとき。T10-12）。</summary>
        public event Action<ReplayEntry> Picked;

        /// <summary>送るリプレイを選ぶ形で出しているか。</summary>
        public bool Picking => _picking;

        /// <summary>戻る操作をした。</summary>
        public event Action Cancelled;

        public bool IsShowing => gameObject.activeSelf;

        /// <summary>リプレイの置き場所（初めは ReplayStore.Default。テストで一時的なフォルダにする）。</summary>
        public ReplayStore Store
        {
            get => _store ?? (_store = ReplayStore.Default);
            set => _store = value;
        }

        /// <summary>今のタブ（0 RECENT・1 SAVED・2 TIME ATTACK・3 INBOX）。</summary>
        public int Tab => _tab;

        /// <summary>今のタブの行（新しい順。テスト用）。</summary>
        public IReadOnlyList<ReplayEntry> Entries => _entries;

        /// <summary>行の札（テスト用。表示しているのは Entries の数だけ）。</summary>
        public IReadOnlyList<MenuOption> Rows => _rows;

        /// <summary>カーソルの行（なければ -1）。</summary>
        public int SelectedIndex => _selected;

        public string NoteText => _note != null ? _note.text : string.Empty;

        public string DescriptionText => _description != null && _description.Text != null ? _description.Text.text : string.Empty;

        private void Awake()
        {
            if (_template == null || _content == null)
            {
                Debug.LogError($"{name}: 行の札の元かスクロールの中身が設定されていません", this);
                enabled = false;
                return;
            }
            _template.gameObject.SetActive(false);
            if (_tabs.Length > 0 && _tabs[0] != null)
            {
                _tabColor = _tabs[0].color;
            }
            for (int i = 0; i < _tabs.Length; i++)
            {
                int tab = i;
                if (_tabs[i] != null && _tabs[i].TryGetComponent(out Button button))
                {
                    button.onClick.AddListener(() => SwitchTab(tab));
                }
            }
        }

        /// <summary>出す。focusPath のファイルがあれば、そのタブとその行を選ぶ（再生から戻ったとき）。</summary>
        public void Show(string focusPath = null)
        {
            Open(focusPath, false);
        }

        /// <summary>送るリプレイを選ぶ形で出す（Enter ／ A で Picked。残す・消すはしない。T10-12）。</summary>
        public void ShowPicker(string focusPath = null)
        {
            Open(focusPath, true);
        }

        private void Open(string focusPath, bool picking)
        {
            _picking = picking;
            if (_hint != null)
            {
                LocalizedText.Attach(_hint, picking ? PickHintEnglish : HintEnglish, picking ? PickHintJapanese : HintJapanese);
            }
            gameObject.SetActive(true);
            _flow = _flow != null ? _flow : FindFirstObjectByType<GameFlow>();
            string kind = Store.KindOf(focusPath);
            int tab = kind != null ? Array.IndexOf(TabKinds, kind) : -1;
            _tab = tab >= 0 ? tab : 0;
            _shownAtFrame = Time.frameCount;
            Refresh(focusPath);
        }

        public void Hide()
        {
            _armedPath = null;
            gameObject.SetActive(false);
        }

        /// <summary>タブ tab（0〜3）に切り替える。</summary>
        public void SwitchTab(int tab)
        {
            tab = Mathf.Clamp(tab, 0, TabKinds.Length - 1);
            if (tab == _tab)
            {
                return;
            }
            _tab = tab;
            _armedPath = null;
            UiSounds.Find()?.Play(SoundId.UiMove);
            Refresh(null);
        }

        // 今のタブのファイルを読み直して、行を作り直す（focusPath の行か、前と同じ番号の行を選ぶ）。
        private void Refresh(string focusPath)
        {
            _entries.Clear();
            _stages.Clear();
            // 札の元は隠しておく（エディタで画面を撮るときは Awake が呼ばれないので、ここでも）。
            _template.gameObject.SetActive(false);
            string kind = TabKinds[_tab];
            string build = BuildFingerprint.Value;
            foreach (string path in Store.List(kind))
            {
                ReplayEntry entry = ReplayEntry.Read(path, kind, build);
                StageDefinition stage = entry.Setup != null && _flow != null ? _flow.FindStage(entry.Setup.StageScene) : null;
                if (entry.Setup != null && stage == null && _flow != null)
                {
                    entry.MarkUnplayable(Loc.T("The stage of this replay is not in this version.", "このリプレイのステージがこの版にありません。"));
                }
                _entries.Add(entry);
                _stages.Add(stage);
            }
            while (_rows.Count < _entries.Count)
            {
                _rows.Add(CreateRow(_rows.Count));
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                bool shown = i < _entries.Count;
                _rows[i].gameObject.SetActive(shown);
                if (shown)
                {
                    FillRow(_rows[i], _entries[i], _stages[i]);
                    _rows[i].SetHome(new Vector2(RowLeft, -i * RowStep));
                }
            }
            _content.sizeDelta = new Vector2(_content.sizeDelta.x, _entries.Count * RowStep + 12f);
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, 0f);
            LinkRows();
            RefreshTabs();
            int focus = -1;
            if (!string.IsNullOrEmpty(focusPath))
            {
                focus = _entries.FindIndex(e => string.Equals(e.Path, focusPath, StringComparison.Ordinal));
            }
            if (focus < 0)
            {
                focus = _entries.Count == 0 ? -1 : Mathf.Clamp(_selected, 0, _entries.Count - 1);
            }
            _selected = -1;
            if (focus >= 0)
            {
                _rows[focus].SelectQuietly();
                Describe(focus);
            }
            else
            {
                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
                Describe(-1);
            }
        }

        private MenuOption CreateRow(int index)
        {
            MenuOption row = Instantiate(_template, _content);
            row.name = $"Replay{index + 1}";
            row.gameObject.SetActive(true);
            row.Clicked.AddListener(() => Play(index));
            row.Selected += () => Describe(index);
            row.Cancelled += () => Cancelled?.Invoke();
            return row;
        }

        // 行の名前（日時とステージ）と、札の右の小さな説明（モードと長さ。タイムアタックは記録）。
        private void FillRow(MenuOption row, ReplayEntry entry, StageDefinition stage)
        {
            DateTime? date = entry.LocalDate;
            string when = date.HasValue ? date.Value.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture) : "--/-- --:--";
            string where = stage != null ? stage.DisplayName : entry.Setup != null ? entry.Setup.StageScene : System.IO.Path.GetFileNameWithoutExtension(entry.Path);
            if (entry.Recording != null && entry.Recording.ViewStart > 0)
            {
                where += " ✂";
            }
            row.SetLabel(entry.Playable ? $"{when}  {where}" : $"× {when}  {where}");
            string mode = entry.Setup != null ? ReplayRunner.ModeName(entry.Setup.Mode) : "?";
            string length = TimeAttackTime(entry) ?? ReplayEntry.FormatLength(ClipSeconds(entry));
            row.SetSub($"{mode} {length}", $"{mode} {length}");
            if (stage != null)
            {
                row.SetAccent(new Color(stage.Color.r, stage.Color.g, stage.Color.b, 1f), true);
            }
        }

        // 切り抜いたリプレイは、見始めからの長さ。
        private static float ClipSeconds(ReplayEntry entry)
        {
            if (entry.Recording == null)
            {
                return 0f;
            }
            return (entry.Recording.TickCount - entry.Recording.ViewStart) * SimTime.DeltaTime;
        }

        // タイムアタックの行は、プロフィールの自己ベストの時間（なければ null）。
        private static string TimeAttackTime(ReplayEntry entry)
        {
            if (entry.Kind != ReplayStore.TimeAttackFolder || entry.Setup == null || entry.Setup.PlayerCount < 1)
            {
                return null;
            }
            TimeAttackRecord best = ProfileStore.Default.Load().BestTime(entry.Setup.StageScene, entry.Setup.CharacterKeys[0]);
            return best != null ? TimeAttackRecord.Format(best.Ticks) : null;
        }

        // 上下の移動（明示的に。いちばん上と下ではそれ以上動かない）。
        private void LinkRows()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                Button button = _rows[i].Button;
                var navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? _rows[i - 1].Button : null,
                    selectOnDown = i + 1 < _entries.Count ? _rows[i + 1].Button : null,
                };
                button.navigation = navigation;
            }
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i] != null)
                {
                    // 今のタブはシーンで付けた墨色のまま、ほかは薄く。
                    _tabs[i].color = i == _tab ? _tabColor : new Color(_tabColor.r, _tabColor.g, _tabColor.b, _tabColor.a * 0.42f);
                }
            }
            if (_tabLine != null && _tab < _tabs.Length && _tabs[_tab] != null)
            {
                var tabRect = (RectTransform)_tabs[_tab].transform;
                _tabLine.anchoredPosition = new Vector2(tabRect.anchoredPosition.x, _tabLine.anchoredPosition.y);
                _tabLine.sizeDelta = new Vector2(Mathf.Min(tabRect.sizeDelta.x, _tabs[_tab].preferredWidth), _tabLine.sizeDelta.y);
            }
        }

        // 右の見出しと説明、背景のステージ、左の白い背景の帯。
        private void Describe(int index)
        {
            if (index != _selected)
            {
                _armedPath = null;
            }
            _selected = index;
            if (index < 0 || index >= _entries.Count)
            {
                _heading?.Show(_picking ? "REPLAY SHARE" : "REPLAYS", _picking ? MenuAccents.Network : MenuAccents.Single);
                _description?.Show(EmptyText(), _picking ? MenuAccents.Network : MenuAccents.Single);
                SetNote(DefaultNote());
                return;
            }
            ReplayEntry entry = _entries[index];
            StageDefinition stage = _stages[index];
            Color accent = stage != null ? new Color(stage.Color.r, stage.Color.g, stage.Color.b, 1f) : MenuAccents.Single;
            _heading?.Show(stage != null ? stage.DisplayName : entry.Setup != null ? entry.Setup.StageScene : "?", accent);
            _description?.Show(Details(entry, stage), accent);
            _panel?.SetAccent(accent);
            if (stage != null && _flow != null)
            {
                _flow.PreviewStage(stage);
            }
            SetNote(DefaultNote());
        }

        // 案内の初めの文（送るリプレイを選ぶときは、そう書く）。
        private string DefaultNote()
        {
            return _picking ? Loc.T("CHOOSE A REPLAY TO SEND", "送るリプレイを選んでください") : string.Empty;
        }

        private string EmptyText()
        {
            switch (TabKinds[_tab])
            {
                case ReplayStore.SavedFolder:
                    return Loc.T("No saved replays. Press S / Y on a recent replay, or save a clip while watching.",
                        "残したリプレイはありません。最近の試合で S ／ Y を押すか、再生中に切り抜いて保存すると、ここに入ります。");
                case ReplayStore.TimeAttackFolder:
                    return Loc.T("No time attack runs. Your best run on each stage and character is kept here.",
                        "タイムアタックの走りはありません。ステージとキャラクターごとに、自己ベストの走りがここに残ります。");
                case ReplayStore.ReceivedFolder:
                    return Loc.T("No received replays. Enter a friend's share code in NETWORK > REPLAY SHARE, or put .airreplay files in the Received folder (REPLAY SHARE > OPEN FOLDER).",
                        "受け取ったリプレイはありません。NETWORK ＞ REPLAY SHARE で友だちの共有コードを入れるか、REPLAY SHARE の OPEN FOLDER で開く Received のフォルダに .airreplay のファイルを入れると、ここに入ります。");
                default:
                    return Loc.T("No replays yet. Your last 20 matches are kept here automatically.",
                        "リプレイはまだありません。試合をすると、最近の 20 試合が自動でここに残ります。");
            }
        }

        // 説明: モード・長さ・日時、人とキャラクター、ルール、再生できるか。
        private string Details(ReplayEntry entry, StageDefinition stage)
        {
            var text = new StringBuilder();
            if (entry.Setup == null)
            {
                text.Append(entry.Problem ?? string.Empty);
                text.Append('\n').Append(System.IO.Path.GetFileName(entry.Path));
                return text.ToString();
            }
            ReplaySetup setup = entry.Setup;
            DateTime? date = entry.LocalDate;
            text.Append(ReplayRunner.ModeName(setup.Mode)).Append("   ").Append(TimeAttackTime(entry) ?? ReplayEntry.FormatLength(ClipSeconds(entry)));
            if (date.HasValue)
            {
                text.Append("   ").Append(date.Value.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture));
            }
            if (stage != null && Loc.Japanese && !string.IsNullOrEmpty(stage.NameJa))
            {
                text.Append("\n").Append(stage.NameJa);
            }
            for (int p = 0; p < setup.PlayerCount; p++)
            {
                string who = setup.Mode == ReplaySetup.Modes.Online && !string.IsNullOrEmpty(setup.NameOf(p))
                    ? setup.NameOf(p)
                    : setup.IsCpu(p) ? $"CPU{p + 1}" : $"P{p + 1}";
                text.Append('\n').Append(who).Append("  ").Append(CharacterName(setup, p));
                if (setup.Teams[p] > 0)
                {
                    text.Append("  (").Append(TeamColors.NameOf(setup.Teams[p])).Append(')');
                }
            }
            text.Append('\n').Append(RulesText(setup.Match));
            if (entry.Kind == ReplayStore.ReceivedFolder)
            {
                text.Append('\n').Append(Loc.T("Received from a friend.", "友だちから受け取ったリプレイ。"));
            }
            if (!entry.Playable)
            {
                text.Append("\n× ").Append(entry.Problem);
            }
            else if (!entry.SameBuild)
            {
                text.Append('\n').Append(Loc.T("Recorded by another version. You will be told if playback stops matching.",
                    "別の版の記録です。再生がずれたら、そこでお知らせします。"));
            }
            return text.ToString();
        }

        private string CharacterName(ReplaySetup setup, int p)
        {
            string key = setup.CharacterKeys != null && p < setup.CharacterKeys.Length ? setup.CharacterKeys[p] : string.Empty;
            if (_roster != null)
            {
                foreach (CharacterConfigAsset character in _roster.Characters)
                {
                    if (character != null && character.name == key)
                    {
                        return character.DisplayName;
                    }
                }
            }
            return string.IsNullOrEmpty(key) ? "?" : key;
        }

        private static string RulesText(MatchRules rules)
        {
            if (rules == null)
            {
                return string.Empty;
            }
            string game = rules.IsTimeAttack ? "TIME ATTACK" : rules.IsMissions ? "MISSION SURVIVAL" : "COINS";
            string time = rules.DurationTicks > 0
                ? ReplayEntry.FormatLength(rules.DurationTicks * SimTime.DeltaTime)
                : Loc.T("NO LIMIT", "時間無制限");
            string items = rules.ItemMode == ItemMode.ItemDrop ? "ITEMS: DROP" : rules.ItemMode == ItemMode.PreItem ? "ITEMS: PRESET" : "ITEMS: NONE";
            return $"{game}   {time}   {items}{(rules.StageHazards ? string.Empty : Loc.T("   HAZARDS OFF", "   危険なし"))}";
        }

        private void SetNote(string text)
        {
            if (_note != null)
            {
                _note.text = text;
            }
        }

        // 再生する（再生できなければ理由を出す）。送るリプレイを選ぶ形なら、選んだと知らせる。
        private void Play(int index)
        {
            if (index < 0 || index >= _entries.Count)
            {
                return;
            }
            ReplayEntry entry = _entries[index];
            if (_picking)
            {
                // この版で再生できない記録も送れる（相手の版なら見られることがある）。読めない（壊れた）ファイルは送らない。
                if (entry.Recording == null)
                {
                    SetNote(Loc.T("This file cannot be read, so it cannot be sent.", "このファイルは読めないので、送れません。"));
                    return;
                }
                Picked?.Invoke(entry);
                return;
            }
            if (!entry.Playable || _stages[index] == null)
            {
                SetNote(entry.Problem ?? Loc.T("This replay cannot be played.", "このリプレイは再生できません。"));
                return;
            }
            PlayRequested?.Invoke(entry, _stages[index]);
        }

        /// <summary>カーソルの行を SAVED に残す（RECENT と TIME ATTACK の行だけ）。残したファイルのパス（残さなければ null）。</summary>
        public string KeepSelected()
        {
            if (_selected < 0 || _selected >= _entries.Count)
            {
                return null;
            }
            if (TabKinds[_tab] == ReplayStore.SavedFolder)
            {
                SetNote(Loc.T("Already in SAVED.", "SAVED に保存済みです。"));
                return null;
            }
            string saved = Store.Keep(_entries[_selected].Path);
            SetNote(saved != null ? Loc.T("KEPT IN SAVED", "SAVED に残しました") : Loc.T("Could not keep it.", "残せませんでした。"));
            if (saved != null)
            {
                UiSounds.Find()?.Play(SoundId.UiConfirm);
            }
            return saved;
        }

        /// <summary>カーソルの行を消す（1 回目は確かめる。3 秒以内にもう一度で消す）。消したら true。</summary>
        public bool DeleteSelected()
        {
            if (_selected < 0 || _selected >= _entries.Count)
            {
                return false;
            }
            if (TabKinds[_tab] == ReplayStore.TimeAttackFolder)
            {
                SetNote(Loc.T("Best runs are replaced by new records. They cannot be deleted.",
                    "自己ベストの走りは、新しい記録で置き換わります（消せません）。"));
                return false;
            }
            string path = _entries[_selected].Path;
            if (_armedPath != path || Time.unscaledTime - _armedAt > DeleteConfirmSeconds)
            {
                _armedPath = path;
                _armedAt = Time.unscaledTime;
                SetNote(Loc.T("Press Del / X again to delete.", "もう一度 Del ／ X で消します。"));
                return false;
            }
            _armedPath = null;
            if (!Store.Delete(path))
            {
                SetNote(Loc.T("Could not delete it.", "消せませんでした。"));
                return false;
            }
            UiSounds.Find()?.Play(SoundId.UiMove);
            Refresh(null);
            SetNote(Loc.T("DELETED", "消しました"));
            return true;
        }

        private void Update()
        {
            if (Time.frameCount == _shownAtFrame)
            {
                // 開いたフレームの決定・戻るのキーで、すぐ動かない。
                return;
            }
            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool Pressed(Key key) => keyboard != null && keyboard[key].wasPressedThisFrame;
            if (Pressed(Key.LeftArrow) || Pressed(Key.Q) || (pad != null && pad.leftShoulder.wasPressedThisFrame))
            {
                SwitchTab(_tab - 1);
            }
            if (Pressed(Key.RightArrow) || Pressed(Key.E) || (pad != null && pad.rightShoulder.wasPressedThisFrame))
            {
                SwitchTab(_tab + 1);
            }
            if (!_picking && (Pressed(Key.S) || (pad != null && pad.buttonNorth.wasPressedThisFrame)))
            {
                KeepSelected();
            }
            if (!_picking && (Pressed(Key.Delete) || (pad != null && pad.buttonWest.wasPressedThisFrame)))
            {
                DeleteSelected();
            }
            if (_entries.Count == 0 && (Pressed(Key.Escape) || (pad != null && pad.buttonEast.wasPressedThisFrame)))
            {
                // 行がないとき（戻る操作を受ける札がない）。
                Cancelled?.Invoke();
            }
        }
    }
}
