using System;
using System.Globalization;
using System.IO;
using Airerage.Core.Replay;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Net
{
    /// <summary>
    /// リプレイの共有の画面（docs/23_quality_up_plan.md T10-12。O-4。NETWORK の下の REPLAY SHARE）。
    /// - SEND: リプレイの一覧（送るリプレイを選ぶ形）で選ぶと、共有コードを大きく出して待つ。友だちがコードを入れると届く（何人にでも。この画面を
    ///   開いている間だけ）。Overwatch のリプレイのコード（6 文字のコードを伝えると、相手が自分のゲームで見られる）を手本にし、サーバーを
    ///   持たないので、送る人が画面を開いている間だけ使えるコードにした（ネットワーク対戦の参加コードと同じ Relay）。
    /// - RECEIVE: 友だちのコードを入れて受け取る。中身のハッシュと試合の記録として読めるかを確かめてから、RECEIVED のフォルダに保存する。
    ///   受け取ったら WATCH で、そのリプレイを選んだ一覧へ。
    /// - OPEN FOLDER: RECEIVED のフォルダを開く（ファイルで送り合うとき: Rocket League・StarCraft II のように .airreplay のファイルを
    ///   このフォルダに入れると一覧に出る。自分のリプレイは一つ上の Replays のフォルダにある）。
    /// 試合には関わらない（ロールバックへの影響なし。docs/23 2 章の C）。
    /// </summary>
    public sealed class ReplayShareScreen : MonoBehaviour, IReplayShareMenu
    {
        [SerializeField] private MenuOption _send;
        [SerializeField] private InputField _codeField;
        [SerializeField] private MenuOption _receive;
        [SerializeField] private MenuOption _watch;
        [SerializeField] private MenuOption _openFolder;
        [SerializeField] private MenuOption _back;
        [Tooltip("共有コード（大きく）")]
        [SerializeField] private Text _code;
        [Tooltip("送っているリプレイ（日時とステージ）")]
        [SerializeField] private Text _replay;
        [Tooltip("今の様子（待っている・受け取っている・受け取った・うまくいかなかった理由）")]
        [SerializeField] private Text _status;
        [Tooltip("受け取りの進み具合の棒（横に伸ばす）")]
        [SerializeField] private RectTransform _progressFill;
        [Tooltip("進み具合の棒の枠（受け取っているときだけ出す）")]
        [SerializeField] private GameObject _progressFrame;

        private ReplayShareSession _session;
        private string _sendingPath = string.Empty;
        private string _sendingLabel = string.Empty;
        private string _note = string.Empty;
        private bool _noteIsProblem;
        private string _received = string.Empty;
        private ReplayStore _store;
        private int _lastDelivered;
        private bool _wired;

        public event Action BackRequested;
        public event Action PickRequested;
        public event Action<string> WatchRequested;

        public bool IsShowing => gameObject.activeSelf;

        /// <summary>つなぎ方（初めは Relay。テストで同じ PC の中の直接の接続に差し替える）。</summary>
        public IShareLinks Links { get; set; } = new RelayShareLinks(new UnityRelayBackend());

        /// <summary>リプレイの置き場所（初めは ReplayStore.Default）。</summary>
        public ReplayStore Store
        {
            get => _store ?? ReplayStore.Default;
            set => _store = value;
        }

        /// <summary>今の共有のセッション（何もしていなければ null。テスト用）。</summary>
        public ReplayShareSession Session => _session;

        /// <summary>受け取って保存したリプレイのパス（なければ空。テスト用）。</summary>
        public string ReceivedPath => _received;

        public string CodeText => _code != null ? _code.text : string.Empty;

        public string StatusText => _status != null ? _status.text : string.Empty;

        public InputField CodeField => _codeField;

        public MenuOption SendButton => _send;

        public MenuOption ReceiveButton => _receive;

        public MenuOption WatchButton => _watch;

        public MenuOption BackButton => _back;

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
            if (_send == null || _receive == null || _back == null || _codeField == null)
            {
                Debug.LogError($"{name}: リプレイの共有の画面の部品が設定されていません", this);
                enabled = false;
                return;
            }
            _send.Clicked.AddListener(() => PickRequested?.Invoke());
            _receive.Clicked.AddListener(Receive);
            _back.Clicked.AddListener(() => BackRequested?.Invoke());
            if (_watch != null)
            {
                _watch.Clicked.AddListener(() =>
                {
                    if (!string.IsNullOrEmpty(_received))
                    {
                        WatchRequested?.Invoke(_received);
                    }
                });
            }
            if (_openFolder != null)
            {
                _openFolder.Clicked.AddListener(OpenFolder);
            }
            foreach (MenuOption option in new[] { _send, _receive, _watch, _openFolder, _back })
            {
                if (option != null)
                {
                    option.Cancelled += () => BackRequested?.Invoke();
                }
            }
            _codeField.characterLimit = JoinCodes.MaxLength;
        }

        public void Open()
        {
            Wire();
            gameObject.SetActive(true);
            AccentTint.Apply(transform, MenuAccents.Network);
            Refresh();
            (_session != null && _session.IsSender ? _back : _send).SelectQuietly();
        }

        public void Send(string path)
        {
            Wire();
            gameObject.SetActive(true);
            AccentTint.Apply(transform, MenuAccents.Network);
            StartSending(path);
            _back.SelectQuietly();
        }

        public void Close()
        {
            StopSession();
            _note = string.Empty;
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            StopSession();
        }

        private void OnDisable()
        {
            // 画面を閉じたら、コードも閉じる（送る人が開いている間だけ使えるコード）。
            StopSession();
        }

        private async void StartSending(string path)
        {
            StopSession();
            _received = string.Empty;
            _sendingPath = path ?? string.Empty;
            _sendingLabel = Describe(path);
            byte[] file;
            try
            {
                file = File.ReadAllBytes(path);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException
                || exception is NotSupportedException)
            {
                Debug.LogError($"{name}: 送るリプレイ {path} を読めません: {exception}", this);
                SetNote(Loc.T("Could not load the replay.", "リプレイを読み込めませんでした。"), true);
                return;
            }
            if (file.Length == 0 || file.Length > ReplayShareProtocol.MaxFileBytes)
            {
                SetNote(Loc.T("This replay is too large to send.", "サイズが上限を超えているため、送信できません。"), true);
                return;
            }
            _note = string.Empty;
            var session = new ReplayShareSession(Links);
            _session = session;
            _lastDelivered = 0;
            Refresh();
            await session.Send(file, SenderName());
            if (_session == session)
            {
                Refresh();
            }
        }

        /// <summary>コードの欄のコードの相手から受け取る（RECEIVE。テスト用にも公開）。</summary>
        public async void Receive()
        {
            string code = JoinCodes.Normalize(_codeField.text);
            if (code.Length == 0)
            {
                SetNote(Loc.T("Enter a share code.", "共有コードを入力してください。"), true);
                return;
            }
            StopSession();
            _received = string.Empty;
            _sendingLabel = string.Empty;
            _note = string.Empty;
            var session = new ReplayShareSession(Links);
            ReplayStore store = Store;
            session.Store = (file, sender) => store.SaveReceived(file, sender, DateTime.UtcNow);
            _session = session;
            Refresh();
            await session.Receive(code);
            if (_session == session)
            {
                Refresh();
            }
        }

        // RECEIVED のフォルダを開く（なければ作る）。テストやクラウドのバッチモードでは開かずにパスを出す。
        private void OpenFolder()
        {
            string folder = Store.FolderOf(ReplayStore.ReceivedFolder);
            try
            {
                Directory.CreateDirectory(folder);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogError($"{name}: フォルダ {folder} を作れません: {exception}", this);
                if (_session == null)
                {
                    SetNote(Loc.T("Could not open the folder.", "フォルダを開けませんでした。"), true);
                }
                return;
            }
            if (_session == null)
            {
                // 共有の途中なら、様子の文はそのまま（コードを閉じない）。
                SetNote(Loc.T($"Folder for .airreplay files: {folder}", $".airreplay ファイルの保存先: {folder}"), false);
            }
            Debug.Log($"リプレイの共有: 受け取ったリプレイのフォルダ {folder}");
            if (!Application.isBatchMode)
            {
                Application.OpenURL(new Uri(folder).AbsoluteUri);
            }
        }

        private void Update()
        {
            if (_session == null)
            {
                return;
            }
            ReplayShareStatus before = _session.Status;
            _session.Update(Time.unscaledDeltaTime);
            if (_session == null)
            {
                return;
            }
            if (_session.Status == ReplayShareStatus.Received && before != ReplayShareStatus.Received)
            {
                _received = _session.SavedPath;
                UiSounds.Find()?.Play(SoundId.UiConfirm);
            }
            if (_session.IsSender && _session.Sender != null && _session.Sender.Delivered > _lastDelivered)
            {
                _lastDelivered = _session.Sender.Delivered;
                UiSounds.Find()?.Play(SoundId.UiConfirm);
            }
            Refresh();
        }

        private void StopSession()
        {
            if (_session != null)
            {
                _session.Dispose();
                _session = null;
            }
        }

        private void SetNote(string text, bool problem)
        {
            StopSession();
            _note = text;
            _noteIsProblem = problem;
            Refresh();
        }

        // 画面の文を今の様子に合わせる。
        private void Refresh()
        {
            string code = "------";
            string status;
            bool problem = false;
            float progress = -1f;
            if (_session == null)
            {
                status = !string.IsNullOrEmpty(_note)
                    ? _note
                    : Loc.T("Send a replay with a share code, or enter a code to receive one.",
                        "リプレイの送信には共有コードを使います。受信する側は、受け取ったコードを入力してください。");
                problem = _noteIsProblem && !string.IsNullOrEmpty(_note);
            }
            else if (_session.IsSender)
            {
                status = SenderStatus(ref code, ref problem);
            }
            else
            {
                status = ReceiverStatus(ref code, ref problem, ref progress);
            }
            if (_code != null)
            {
                _code.text = code;
            }
            if (_replay != null)
            {
                _replay.text = _session != null && _session.IsSender ? _sendingLabel : string.Empty;
            }
            if (_status != null)
            {
                _status.text = status;
                _status.color = problem ? OnlineMenu.ProblemOnWhite : MenuUiInk;
            }
            if (_progressFrame != null)
            {
                _progressFrame.SetActive(progress >= 0f);
            }
            if (_progressFill != null && progress >= 0f)
            {
                _progressFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            }
            if (_watch != null)
            {
                _watch.SetAvailable(!string.IsNullOrEmpty(_received), Loc.T("No received replay.", "受信したリプレイがありません。"));
            }
        }

        // 白い背景の上の文字の色（墨色）。
        private static readonly Color MenuUiInk = new Color(0.11f, 0.12f, 0.15f, 1f);

        private string SenderStatus(ref string code, ref bool problem)
        {
            switch (_session.Status)
            {
                case ReplayShareStatus.Requesting:
                    return Loc.T("Creating a share code...", "共有コードを発行中……");
                case ReplayShareStatus.Failed:
                    problem = true;
                    return ProblemText(_session.Problem, _session.Detail);
            }
            code = _session.Code;
            ReplayShareSender sender = _session.Sender;
            string text = Loc.T("Share this code. The replay can be received while this screen is open.",
                "コードを相手に伝えてください。受信できるのは、この画面を開いている間だけです。");
            text += "\n" + Loc.T($"SENT {sender.Delivered}   SENDING {sender.Sending}", $"送信済み {sender.Delivered}人　　送信中 {sender.Sending}人");
            if (sender.Failed > 0)
            {
                text += "\n" + Loc.T("Failed: ", "送信エラー: ") + ProblemText(sender.LastProblem, string.Empty);
            }
            return text;
        }

        private string ReceiverStatus(ref string code, ref bool problem, ref float progress)
        {
            code = _session.Code;
            ReplayShareReceiver receiver = _session.Receiver;
            switch (_session.Status)
            {
                case ReplayShareStatus.Requesting:
                    return Loc.T($"Looking for {code}...", $"{code} を検索中……");
                case ReplayShareStatus.Received:
                    return Loc.T($"Received a replay from {receiver.SenderName}. It is saved in REPLAYS > INBOX.",
                        $"{receiver.SenderName} からリプレイを受信しました。REPLAYS の INBOX に保存されています。");
                case ReplayShareStatus.Failed:
                    problem = true;
                    return ProblemText(_session.Problem, _session.Detail);
            }
            if (!_session.Connected || receiver.State == ReplayShareReceiveState.Waiting)
            {
                return Loc.T("Connecting...", "接続中……");
            }
            progress = receiver.Progress;
            int percent = Mathf.FloorToInt(receiver.Progress * 100f);
            return Loc.T($"Receiving from {receiver.SenderName}... {percent}%", $"{receiver.SenderName} から受信中…… {percent}%");
        }

        private static string ProblemText(ReplayShareProblem problem, string detail)
        {
            switch (problem)
            {
                case ReplayShareProblem.ProtocolMismatch:
                    return Loc.T("Your friend's game is a different version. Update to the same version.",
                        "相手とゲームのバージョンが異なります。同じバージョンに更新してください。");
                case ReplayShareProblem.TooLarge:
                    return Loc.T("The replay is too large.", "リプレイのサイズが上限を超えています。");
                case ReplayShareProblem.BadMessage:
                case ReplayShareProblem.HashMismatch:
                    return Loc.T("The replay was damaged on the way. Try again.", "データが破損しています。もう一度受信してください。");
                case ReplayShareProblem.NotARecording:
                    return Loc.T("What arrived was not a replay.", "受信したデータはリプレイではありません。");
                case ReplayShareProblem.Timeout:
                    return Loc.T("No answer. Check the code and try again.", "応答がありません。コードを確認して、もう一度お試しください。");
                case ReplayShareProblem.Disconnected:
                    return Loc.T("The connection was lost.", "接続が切断されました。");
                case ReplayShareProblem.Cancelled:
                    return Loc.T("The sender stopped sharing.", "送信側が共有を終了しました。");
                case ReplayShareProblem.SaveFailed:
                    return Loc.T("Could not save the replay. Check the free disk space.",
                        "リプレイを保存できませんでした。ディスクの空き容量を確認してください。");
                case ReplayShareProblem.ServiceFailed:
                    return Loc.T($"Could not connect: {detail}", $"接続できませんでした: {detail}");
                default:
                    return string.Empty;
            }
        }

        // 送るリプレイの説明（日時とステージ）。
        private string Describe(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return string.Empty;
            }
            ReplayEntry entry = ReplayEntry.Read(path, Store.KindOf(path), BuildFingerprint.Value);
            DateTime? date = entry.LocalDate;
            string when = date.HasValue ? date.Value.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture) : string.Empty;
            GameFlow flow = FindFirstObjectByType<GameFlow>();
            StageDefinition stage = entry.Setup != null && flow != null ? flow.FindStage(entry.Setup.StageScene) : null;
            string where = stage != null ? stage.DisplayName : entry.Setup != null ? entry.Setup.StageScene : Path.GetFileNameWithoutExtension(path);
            return $"{when}  {where}".Trim();
        }

        // 送る人の名前（ネットワーク対戦の名前。なければ PLAYER）。
        private static string SenderName()
        {
            string name = OnlineSession.SanitizeName(PlayerPrefs.GetString(OnlineConnection.PlayerNameKey, string.Empty));
            return string.IsNullOrEmpty(name) ? "PLAYER" : name;
        }
    }
}
