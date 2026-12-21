using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Airerage.Runtime.Data;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Airerage.Net
{
    /// <summary>
    /// 公開の部屋の一覧と QUICK MATCH の画面（docs/23_quality_up_plan.md T10-24。O-1・O-2。NETWORK の下の QUICK MATCH・ROOM LIST）。
    /// - ROOM LIST: 同じ版の公開の部屋を、すぐ遊べる部屋・人の多い部屋から並べる（6 つまで。6 秒ごとに読み直す）。札の右に人数・個人戦か
    ///   チーム対戦か・今の段階、選んでいる部屋のルールとアイテムを右に出す。決定でその部屋に入る。部屋がなければ「部屋を立てると、QUICK MATCH
    ///   の人が入ってくる」と案内する（空の一覧で帰らせない）。HOST PUBLIC ROOM で公開の部屋を立てる。
    /// - QUICK MATCH: 開くとすぐ探し始め、見つかった部屋に入るか、なければ公開の部屋を立てる（OnlineConnection.QuickMatch）。CANCEL でやめる。
    /// 部屋に入れたら（待機所の知らせが届いたら）、ネットワーク対戦のメニュー（待機所）へ引き継ぐ。試合には関わらない（部屋に入る道が増えるだけ）。
    /// Smash Bros. Ultimate のバトルアリーナ（公開の部屋の一覧・形式で絞る・ID で入る）、Among Us の公開の部屋の一覧（マップ・人数・言語）を
    /// 参考にした。
    /// </summary>
    public sealed class RoomListScreen : MonoBehaviour, IRoomListMenu
    {
        /// <summary>一覧を読み直す間隔（一覧のサービスは探すのが 1 秒に 1 回まで）【仮】。</summary>
        public const float AutoRefreshSeconds = 6f;

        /// <summary>REFRESH を続けて押したときの最短の間隔。</summary>
        public const float RefreshCooldownSeconds = 1.5f;

        [SerializeField] private Text _title;
        [SerializeField] private InputField _nameField;
        [Tooltip("部屋の札（上から。足りない分は隠す）")]
        [SerializeField] private MenuOption[] _rows = new MenuOption[0];
        [SerializeField] private GameObject _listHeader;
        [SerializeField] private MenuOption _quick;
        [SerializeField] private MenuOption _hostPublic;
        [SerializeField] private MenuOption _refresh;
        [SerializeField] private MenuOption _back;
        [Tooltip("選んでいる部屋のくわしいこと（ルール・アイテム・今の段階）")]
        [SerializeField] private Text _detail;
        [Tooltip("今の様子（読み込み中・部屋の数・入れなかった理由）")]
        [SerializeField] private Text _status;
        [Tooltip("QUICK MATCH の大きな文字（探しています・入っています）")]
        [SerializeField] private Text _searching;
        [SerializeField] private OnlineMenu _online;
        [SerializeField] private ScreenTransition _transition;

        private readonly List<RoomListing> _rooms = new List<RoomListing>();
        private OnlineConnection _connection;
        private Task<IReadOnlyList<RoomListing>> _finding;
        private Task<bool> _connecting;
        private bool _quickMode;
        private bool _handedOff;
        private bool _wired;
        private bool _loadedOnce;
        private float _sinceRefresh;
        private float _openedAt;
        private string _note = string.Empty;
        private bool _noteIsProblem;
        private string _joiningHost = string.Empty;
        // 白い背景の上のふつうの文字の色（シーンで決めた様子の文の色）。
        private Color _ink = Color.black;

        public event Action<string> BackRequested;

        public bool IsShowing => gameObject.activeSelf;

        /// <summary>QUICK MATCH として開いているか（テスト用）。</summary>
        public bool QuickMode => _quickMode;

        /// <summary>一覧に出している部屋（テスト用）。</summary>
        public IReadOnlyList<RoomListing> Rooms => _rooms;

        /// <summary>部屋の札（テスト用）。</summary>
        public MenuOption Row(int index) => _rows[index];

        public MenuOption QuickButton => _quick;

        public MenuOption HostPublicButton => _hostPublic;

        public MenuOption RefreshButton => _refresh;

        public MenuOption BackButton => _back;

        public InputField NameField => _nameField;

        public string StatusText => _status != null ? _status.text : string.Empty;

        public string DetailText => _detail != null ? _detail.text : string.Empty;

        public string SearchingText => _searching != null ? _searching.text : string.Empty;

        private OnlineConnection Connection => _connection != null ? _connection : _connection = FindFirstObjectByType<OnlineConnection>();

        // 戻る先の NETWORK の下のページの項目。
        private string Key => _quickMode ? SubMenuScreen.QuickMatch : SubMenuScreen.RoomList;

        private void Awake()
        {
            Wire();
        }

        private void Wire()
        {
            if (_wired)
            {
                return;
            }
            _wired = true;
            if (_quick == null || _hostPublic == null || _refresh == null || _back == null || _rows.Length == 0 || _status == null || _online == null)
            {
                Debug.LogError($"{name}: 部屋の一覧の画面の部品が設定されていません", this);
                enabled = false;
                return;
            }
            for (int i = 0; i < _rows.Length; i++)
            {
                int index = i;
                _rows[i].Clicked.AddListener(() => JoinRow(index));
                _rows[i].Cancelled += Back;
            }
            _quick.Clicked.AddListener(StartQuickMatch);
            _hostPublic.Clicked.AddListener(HostPublic);
            _refresh.Clicked.AddListener(() => Refresh(false));
            _back.Clicked.AddListener(Back);
            foreach (MenuOption option in new[] { _quick, _hostPublic, _refresh, _back })
            {
                option.Cancelled += Back;
            }
            if (_nameField != null)
            {
                _nameField.characterLimit = OnlineSession.MaxNameLength;
            }
            _ink = _status.color;
        }

        public void Open(bool quick)
        {
            Wire();
            gameObject.SetActive(true);
            AccentTint.Apply(transform, MenuAccents.Network);
            _quickMode = quick;
            _handedOff = false;
            _rooms.Clear();
            _loadedOnce = false;
            _note = string.Empty;
            _noteIsProblem = false;
            _openedAt = Time.unscaledTime;
            if (_nameField != null)
            {
                _nameField.text = PlayerPrefs.GetString(OnlineConnection.PlayerNameKey, string.Empty);
            }
            if (_title != null)
            {
                _title.text = quick ? "QUICK MATCH" : "ROOM LIST";
            }
            Layout();
            if (quick)
            {
                StartQuickMatch();
            }
            else
            {
                Refresh(true);
                (_rows.Length > 0 && _rows[0].gameObject.activeSelf ? _rows[0] : _quick).SelectQuietly();
            }
        }

        public void Close()
        {
            if (!_handedOff)
            {
                CancelConnecting();
            }
            gameObject.SetActive(false);
        }

        // 戻る: 探している・入ろうとしている途中ならやめて、NETWORK の下のページへ。
        private void Back()
        {
            if (!IsShowing || _handedOff)
            {
                return;
            }
            CancelConnecting();
            BackRequested?.Invoke(Key);
        }

        private void CancelConnecting()
        {
            if (Connection != null && (Connection.QuickMatching || _connecting != null || (Connection.Session != null && !_handedOff)))
            {
                Connection.Leave();
            }
            _connecting = null;
        }

        /// <summary>QUICK MATCH を始める（開いたときと RETRY。テスト用にも公開）。</summary>
        public void StartQuickMatch()
        {
            if (Connection == null || Connection.QuickMatching || _connecting != null)
            {
                return;
            }
            SaveName();
            _quickMode = true;
            if (_title != null)
            {
                _title.text = "QUICK MATCH";
            }
            _note = string.Empty;
            _openedAt = Time.unscaledTime;
            Layout();
            _connecting = Connection.QuickMatch(PlayerName(), Character());
            _back.SelectQuietly();
        }

        // 公開の部屋を立てる（HOST PUBLIC ROOM）。
        private void HostPublic()
        {
            if (Connection == null || Connection.Busy || _connecting != null)
            {
                return;
            }
            SaveName();
            _joiningHost = string.Empty;
            _note = Loc.T("Opening a public room...", "公開の部屋を立てています……");
            _noteIsProblem = false;
            _connecting = Connection.HostPublic(PlayerName(), Character());
        }

        // 一覧の index 番目の部屋に入る。
        private void JoinRow(int index)
        {
            if (Connection == null || Connection.Busy || _connecting != null || index < 0 || index >= _rooms.Count)
            {
                return;
            }
            SaveName();
            RoomListing room = _rooms[index];
            _joiningHost = room.HostName;
            _note = Loc.T($"Joining {room.HostName}'s room...", $"{room.HostName} の部屋に入っています……");
            _noteIsProblem = false;
            _connecting = Connection.JoinRoom(room, PlayerName(), Character());
        }

        /// <summary>一覧を読み直す（force でなければ、続けて押したときは間を空ける。テスト用にも公開）。</summary>
        public void Refresh(bool force)
        {
            if (Connection == null || _finding != null || _quickMode || _connecting != null)
            {
                return;
            }
            if (!force && _sinceRefresh < RefreshCooldownSeconds)
            {
                return;
            }
            _sinceRefresh = 0f;
            try
            {
                _finding = Connection.FindRoomsAsync();
            }
            catch (InvalidOperationException e)
            {
                // サービスを使えない（プロジェクトの設定がないなど）。
                SetNote(Loc.T($"Could not load rooms: {e.Message}", $"部屋の一覧を読めませんでした: {e.Message}"), true);
                Debug.LogWarning($"{name}: 部屋の一覧を読めません: {e}", this);
            }
        }

        private void Update()
        {
            if (Connection == null)
            {
                _status.text = Loc.T("Start from the App scene to play online.", "ネットワーク対戦は App のシーンから始めてください");
                return;
            }
            _sinceRefresh += Time.unscaledDeltaTime;
            FinishFinding();
            WatchConnecting();
            if (_handedOff)
            {
                return;
            }
            if (!_quickMode && _connecting == null && _finding == null && _sinceRefresh >= AutoRefreshSeconds)
            {
                Refresh(true);
            }
            Layout();
            Describe();
        }

        // 一覧の読み込みが終わった。
        private void FinishFinding()
        {
            if (_finding == null || !_finding.IsCompleted)
            {
                return;
            }
            Task<IReadOnlyList<RoomListing>> task = _finding;
            _finding = null;
            _loadedOnce = true;
            if (task.Status != TaskStatus.RanToCompletion)
            {
                Exception error = task.Exception?.GetBaseException();
                SetNote(Loc.T($"Could not load rooms: {error?.Message}", $"部屋の一覧を読めませんでした: {error?.Message}"), true);
                Debug.LogWarning($"{name}: 部屋の一覧を読めません: {error}", this);
                return;
            }
            string selected = SelectedJoinCode();
            _rooms.Clear();
            foreach (RoomListing room in task.Result)
            {
                if (_rooms.Count >= _rows.Length)
                {
                    break;
                }
                _rooms.Add(room);
            }
            if (_note.Length > 0 && !_noteIsProblem)
            {
                _note = string.Empty;
            }
            Layout();
            // 選んでいた部屋が一覧に残っていれば、選んだままにする（読み直しで選びが飛ばないように）。
            for (int i = 0; i < _rooms.Count; i++)
            {
                if (_rooms[i].JoinCode == selected)
                {
                    _rows[i].SelectQuietly();
                    return;
                }
            }
            GameObject current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (current == null || !current.activeInHierarchy)
            {
                (_rooms.Count > 0 ? _rows[0] : _quick).SelectQuietly();
            }
        }

        // 部屋に入る・立てるの結果を見る。待機所の知らせが届いたら、待機所へ引き継ぐ。
        private void WatchConnecting()
        {
            OnlineSession session = Connection.Session;
            if (_connecting != null && _connecting.IsCompleted)
            {
                bool ok = _connecting.Status == TaskStatus.RanToCompletion && _connecting.Result;
                _connecting = null;
                if (!ok)
                {
                    if (session != null)
                    {
                        Connection.Leave();
                    }
                    SetNote(Connection.Message.Length > 0 ? Connection.Message : Loc.T("Could not join the room.", "部屋に入れませんでした。"), true);
                    _joiningHost = string.Empty;
                    if (!_quickMode)
                    {
                        Refresh(true);
                    }
                    return;
                }
            }
            session = Connection.Session;
            if (session == null || _handedOff)
            {
                return;
            }
            switch (session.State)
            {
                case OnlineSession.SessionState.Ended:
                    // 断られた（満員・版の違い・部屋が閉じた）。理由を出して一覧へ。
                    string reason = session.Status;
                    Connection.Leave();
                    _connecting = null;
                    _joiningHost = string.Empty;
                    SetNote(Loc.T($"Could not join: {reason}", $"入れませんでした: {reason}"), true);
                    if (!_quickMode)
                    {
                        Refresh(true);
                    }
                    break;
                case OnlineSession.SessionState.Lobby:
                case OnlineSession.SessionState.Loading:
                case OnlineSession.SessionState.Running:
                    if (_connecting == null && !Connection.QuickMatching)
                    {
                        HandOff();
                    }
                    break;
            }
        }

        // 待機所（ネットワーク対戦のメニュー）へ引き継ぐ。
        private void HandOff()
        {
            _handedOff = true;
            string key = Key;
            void Swap()
            {
                gameObject.SetActive(false);
                _online.ReturnKey = key;
                _online.Open();
            }
            if (_transition != null)
            {
                _transition.Run(TransitionKind.Gust, 1, null, Swap);
            }
            else
            {
                Swap();
            }
        }

        // 見せる項目（QUICK MATCH は大きな文字と CANCEL・RETRY、ROOM LIST は部屋の札と右の列）。
        private void Layout()
        {
            bool searching = Connection != null && (Connection.QuickMatching || _connecting != null);
            bool list = !_quickMode;
            if (_listHeader != null)
            {
                _listHeader.SetActive(list);
            }
            for (int i = 0; i < _rows.Length; i++)
            {
                bool shown = list && i < _rooms.Count;
                if (_rows[i].gameObject.activeSelf != shown)
                {
                    _rows[i].gameObject.SetActive(shown);
                }
                if (shown)
                {
                    RoomListing room = _rooms[i];
                    _rows[i].SetLabel(room.HostName);
                    _rows[i].SetSub(SummaryEnglish(room), SummaryJapanese(room));
                }
            }
            SetShown(_quick, !_quickMode || !searching);
            _quick.SetLabel(_quickMode ? "RETRY" : "QUICK MATCH");
            SetShown(_hostPublic, list);
            SetShown(_refresh, list);
            _back.SetLabel(_quickMode && searching ? "CANCEL" : "BACK");
            bool busy = searching || (Connection != null && Connection.Busy);
            foreach (MenuOption option in _rows)
            {
                if (option.gameObject.activeSelf && option.Button.interactable == busy)
                {
                    option.SetAvailable(!busy);
                }
            }
            foreach (MenuOption option in new[] { _hostPublic, _refresh })
            {
                if (option.gameObject.activeSelf && option.Button.interactable == busy)
                {
                    option.SetAvailable(!busy);
                }
            }
            if (_searching != null)
            {
                _searching.gameObject.SetActive(_quickMode);
            }
        }

        private static void SetShown(MenuOption option, bool shown)
        {
            if (option.gameObject.activeSelf != shown)
            {
                option.gameObject.SetActive(shown);
            }
        }

        // 様子の文と、選んでいる部屋のくわしいこと。
        private void Describe()
        {
            if (_quickMode)
            {
                bool searching = Connection.QuickMatching || _connecting != null;
                float elapsed = Time.unscaledTime - _openedAt;
                if (_searching != null)
                {
                    int dots = 1 + (int)(elapsed * 2f) % 3;
                    _searching.text = searching ? Loc.T("SEARCHING", "さがしています") + new string('.', dots) : Loc.T("NOT FOUND", "見つかりませんでした");
                }
                _status.text = searching
                    ? $"{Connection.Message}   {(int)elapsed / 60}:{(int)elapsed % 60:00}"
                    : _note;
                _status.color = !searching && _noteIsProblem ? OnlineMenu.ProblemOnWhite : _ink;
                if (_detail != null)
                {
                    _detail.text = Loc.T(
                        "Joins the public room that can start soonest. If there is none, opens a public room and waits for players.",
                        "すぐ遊べる公開の部屋に入ります。なければ公開の部屋を立てて、参加者を待ちます。");
                }
                return;
            }
            if (_connecting != null || (Connection.Session != null && !_handedOff))
            {
                _status.text = Connection.Busy ? Connection.Message : _note;
                _status.color = _ink;
            }
            else if (_note.Length > 0)
            {
                _status.text = _note;
                _status.color = _noteIsProblem ? OnlineMenu.ProblemOnWhite : _ink;
            }
            else if (!_loadedOnce)
            {
                _status.text = Loc.T("Loading rooms...", "部屋の一覧を読み込んでいます……");
                _status.color = _ink;
            }
            else if (_rooms.Count == 0)
            {
                _status.text = Loc.T(
                    "No public rooms right now. HOST PUBLIC ROOM, and players who choose QUICK MATCH or ROOM LIST will join you.",
                    "今は公開の部屋がありません。HOST PUBLIC ROOM で部屋を立てると、QUICK MATCH や ROOM LIST から参加者が入ってきます。");
                _status.color = _ink;
            }
            else
            {
                _status.text = Loc.T($"{_rooms.Count} ROOM(S)   Enter / A: join", $"{_rooms.Count} 部屋　Enter ／ A: 入る");
                _status.color = _ink;
            }
            if (_detail != null)
            {
                int index = SelectedRow();
                _detail.text = index >= 0 && index < _rooms.Count ? Details(_rooms[index]) : string.Empty;
            }
        }

        private int SelectedRow()
        {
            GameObject current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            for (int i = 0; i < _rows.Length; i++)
            {
                if (current == _rows[i].gameObject)
                {
                    return i;
                }
            }
            return -1;
        }

        private string SelectedJoinCode()
        {
            int index = SelectedRow();
            return index >= 0 && index < _rooms.Count ? _rooms[index].JoinCode : string.Empty;
        }

        private void SetNote(string text, bool problem)
        {
            _note = text ?? string.Empty;
            _noteIsProblem = problem;
        }

        private void SaveName()
        {
            if (_nameField != null)
            {
                PlayerPrefs.SetString(OnlineConnection.PlayerNameKey, OnlineSession.SanitizeName(_nameField.text));
            }
        }

        private string PlayerName()
        {
            return _nameField != null ? _nameField.text : PlayerPrefs.GetString(OnlineConnection.PlayerNameKey, string.Empty);
        }

        private static int Character()
        {
            return PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0);
        }

        /// <summary>部屋の札の右の短い説明（英語）: 人数・形式・段階。</summary>
        public static string SummaryEnglish(RoomListing room)
        {
            return $"{room.People}/{RoomListing.Capacity} {(room.Ranked ? "RANKED" : room.TeamMode ? "TEAM" : "SOLO")} {StageEnglish(room.Stage)}";
        }

        /// <summary>部屋の札の右の短い説明（日本語）。</summary>
        public static string SummaryJapanese(RoomListing room)
        {
            return $"{room.People}/{RoomListing.Capacity} {(room.Ranked ? "ランク戦" : room.TeamMode ? "チーム" : "個人戦")} {StageJapanese(room.Stage)}";
        }

        /// <summary>選んでいる部屋のくわしいこと（ルール・アイテム・入ったらどうなるか）。</summary>
        public static string Details(RoomListing room)
        {
            string rules = RuleSettings.NameOf(room.RulesPreset);
            string items = OnlineMenu.ItemModeLabel((Airerage.Core.Items.ItemMode)room.ItemMode);
            string wait = room.Stage == RoomStage.Waiting
                ? Loc.T("In the waiting room: you can play the next match.", "待機所: 次の試合から遊べます。")
                : Loc.T("A match is starting or running: you wait in the room until it ends.", "対戦の準備中か対戦中: 今の試合が終わるまで部屋で待ちます。");
            return Loc.T($"HOST: {room.HostName}\nRULES: {rules}\nITEMS: {items}\nMODE: {(room.Ranked ? "RANKED (UP TO 4)" : room.TeamMode ? "TEAM (UP TO 8)" : "SOLO (UP TO 4)")}\n{wait}",
                $"ホスト: {room.HostName}\nルール: {rules}\nアイテム: {items}\n形式: {(room.Ranked ? "ランク戦（4人まで）" : room.TeamMode ? "チーム対戦（8人まで）" : "個人戦（4人まで）")}\n{wait}");
        }

        private static string StageEnglish(RoomStage stage)
        {
            switch (stage)
            {
                case RoomStage.Selecting:
                    return "SELECTING";
                case RoomStage.InMatch:
                    return "IN MATCH";
                default:
                    return "WAITING";
            }
        }

        private static string StageJapanese(RoomStage stage)
        {
            switch (stage)
            {
                case RoomStage.Selecting:
                    return "選択中";
                case RoomStage.InMatch:
                    return "対戦中";
                default:
                    return "待機中";
            }
        }
    }
}
