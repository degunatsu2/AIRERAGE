using System.Collections.Generic;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Social;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Airerage.Net
{
    /// <summary>
    /// ネットワーク対戦のメニュー（docs/15 T6-7。ユーザーの要望、2026-10-19）。メニューのシーンに置き、メインメニューの NETWORK から開く
    /// （IOnlineMenu）。接続は App のシーンの OnlineConnection が持ち、ここは画面だけを受け持つ。接続の段階に合わせて画面を出す:
    /// - 接続: 名前・参加コード・アドレス・ポートの入力と、HOST ONLINE ／ JOIN WITH CODE（Unity の Relay の参加コード。docs/15 T6-10）、
    ///   HOST (LAN) ／ JOIN (LAN)（IP アドレスとポート）、BACK。参加コードのサービスに問い合わせている間はボタンを押せない。
    /// - 待機所: 1P〜8P の札（名前と準備完了。ホストと自分は名前の前の印で示す）、参加コード（コピーできる）、READY（もう一度で取り消し）、時間の制限（ホストだけ）、LEAVE。
    ///   2 人以上が全員 READY で、全員がキャラクター選択へ進む。チーム対戦（docs/19 T9-5。D-78〜D-79）: ホストが MODE で個人戦（4 人まで）と
    ///   チーム対戦（8 人まで）を切り替える。チーム対戦では札を 4 色の列（RED・BLUE・GREEN・YELLOW）に並べ、各自が MY TEAM で自分の
    ///   チームを選ぶ。ホストは札を選んで決定すると、その人を次のチームへ移せる。SPLIT で人数配分を選び、RANDOM SPLIT でその配分のとおりに
    ///   ランダムに分ける。チームが 2 つに満たないと進めない（個人戦で 5 人以上も）。
    /// - キャラクター選択: アイコンを選ぶ画面（CharacterSelectScreen のネットワーク対戦の使い方）。自分の枠をこの PC の機器で動かし、
    ///   ほかの人の枠は届いた値で出す。全員が決定でステージ選択へ。READY でないときの戻るで抜ける。
    /// - ステージ選択: ホストが選ぶ（カーソルを全員へ送る）。ほかの人はホストのカーソルを見る。ホストの決定で全員が読み込んで始まる。
    /// 切れたら接続の画面に戻り、理由を出す。
    /// </summary>
    public sealed class OnlineMenu : MonoBehaviour, IOnlineMenu
    {
        private enum Panel
        {
            None,
            Connect,
            Waiting,
            CharacterSelect,
            StageSelect,
            Loading,

            // アイテムを選ぶ画面（待機所に入ったまま。docs/20_item_plan.md）。
            Items,
        }

        [SerializeField] private MenuScreens _menu;
        [Tooltip("画面の切り替えの演出（D-87。なければすぐ切り替える）")]
        [SerializeField] private ScreenTransition _transition;
        [SerializeField] private CharacterSelectScreen _characterSelect;
        [SerializeField] private StageSelectScreen _stageSelect;
        [SerializeField] private StageCatalog _stages;
        [Header("接続")]
        [SerializeField] private GameObject _connectPanel;
        [SerializeField] private InputField _name;
        [SerializeField] private InputField _code;
        [SerializeField] private InputField _address;
        [SerializeField] private InputField _port;
        [SerializeField] private MenuOption _hostOnline;
        [SerializeField] private MenuOption _joinOnline;
        [SerializeField] private MenuOption _host;
        [SerializeField] private MenuOption _join;
        [SerializeField] private MenuOption _back;
        [Tooltip("接続の画面の右側（主役と説明の札。知らせもここに出す）")]
        [SerializeField] private MainMenuBackdrop _connectBackdrop;
        [Header("待機所")]
        [SerializeField] private GameObject _waitingPanel;
        [SerializeField] private Text _waitingInfo;
        [SerializeField] private SlantedPlate[] _slotPlates = new SlantedPlate[0];
        [SerializeField] private PlateButton[] _slotButtons = new PlateButton[0];
        [SerializeField] private Text[] _slotNumbers = new Text[0];
        [SerializeField] private Text[] _slotNames = new Text[0];
        [SerializeField] private Text[] _slotStates = new Text[0];
        [Tooltip("札の名前の前の印: ホスト（金色の王冠）と自分（水色の人の形）。文字の「(HOST)」「(YOU)」の代わり（2026-11-03 の要望）")]
        [SerializeField] private RawImage[] _slotHostIcons = new RawImage[0];
        [SerializeField] private RawImage[] _slotYouIcons = new RawImage[0];
        [Tooltip("列の見出し（チーム対戦は RED・BLUE・GREEN・YELLOW。個人戦は 1 つ目を PLAYERS に。決定でそこに入る）")]
        [SerializeField] private GameObject[] _teamHeaders = new GameObject[0];
        [SerializeField] private SlantedPlate[] _teamHeaderPlates = new SlantedPlate[0];
        [SerializeField] private PlateButton[] _teamHeaderButtons = new PlateButton[0];
        [SerializeField] private Text[] _teamHeaderTexts = new Text[0];
        [Tooltip("観戦の待機所の見出し（右の端の列。決定でそこへ移る）")]
        [SerializeField] private PlateButton _spectatorHeader;
        [SerializeField] private Text _spectatorHeaderText;
        [Tooltip("参加する人の札と見出しを並べる、縦にスクロールする場所の中身と、そのスクロール")]
        [SerializeField] private RectTransform _slotContent;
        [SerializeField] private ScrollRect _slotScroll;
        [SerializeField] private MenuOption _ready;
        [SerializeField] private MenuOption _team;
        [SerializeField] private MenuOption _mode;
        [SerializeField] private MenuOption _split;
        [SerializeField] private MenuOption _shuffle;
        [SerializeField] private MenuOption _timeLimit;
        [Tooltip("試合のルールのプリセット（STANDARD ／ CUSTOM 1〜3。ホストが決める。docs/23_quality_up_plan.md 6.5）")]
        [SerializeField] private MenuOption _rules;
        [Tooltip("アイテムのルール（ホストが決める。docs/20_item_plan.md）: モード、初期アイテム数・初期アイテム選択（プリアイテム）、ドロップ頻度・ドロップアイテム選択（アイテムドロップ）")]
        [SerializeField] private MenuOption _itemMode;
        [SerializeField] private MenuOption _itemCount;
        [SerializeField] private MenuOption _itemPick;
        [SerializeField] private MenuOption _dropRate;
        [SerializeField] private MenuOption _dropPool;
        [Tooltip("アイテムを選ぶ画面（メニューの画面のものを使う）")]
        [SerializeField] private ItemSelectScreen _itemSelect;
        [Tooltip("ホスト: 部屋を公開の一覧に載せるか（ROOM: PRIVATE ／ PUBLIC。参加コードの部屋だけ。docs/23 T10-24）")]
        [SerializeField] private MenuOption _visibility;
        [SerializeField] private MenuOption _copyCode;
        [Tooltip("参加コード・入り方・版を書いた招待の文をコピーする（docs/23 T10-26。O-6【仮】）")]
        [SerializeField] private MenuOption _copyInvite;
        [SerializeField] private MenuOption _leave;
        [SerializeField] private Text _waitingMessage;
        [Tooltip("プレイヤーごとの色（1P〜4P）")]
        [SerializeField] private Color[] _colors = new Color[0];
        [SerializeField] private GameObject _loadingPanel;

        // 札の中は不透明（白い背景の上でも名前が読めるように。空いている札は少し明るい灰色。2026-11-08）。
        private static readonly Color EmptyFill = Skin.PaperDim;
        private static readonly Color JoinedFill = Skin.Ink;

        /// <summary>白い背景の上の知らせ（問題があるとき）の色（濃い橙。2026-11-08）。</summary>
        public static readonly Color ProblemOnWhite = new Color(0.78f, 0.33f, 0.02f);

        // 知らせの札の後ろの面の色。
        private static readonly Color Problem = new Color(1f, 0.55f, 0.12f);

        // 白い背景の上の説明の文の色（D-92 の T1。灰色に寄せた墨色。MenuUiBuilder.InkSoft と同じ。2026-11-09）。
        private static readonly Color Ink = new Color(0.373f, 0.392f, 0.502f);
        private static readonly Color EmptyBorder = Color.clear;
        // 空いた札の、左の帯の色。
        private static readonly Color EmptySpine = new Color(0.66f, 0.7f, 0.79f, 1f);

        private OnlineConnection _connection;
        private bool _open;
        // 待機所の定型文とエモート（docs/23 T10-21）。
        private WaitingRoomComms _comms;
        private GraphicRaycaster _raycaster;
        private readonly Vector3[] _corners = new Vector3[4];
        private readonly Vector3[] _viewCorners = new Vector3[4];
        private Panel _shown = Panel.None;
        private string _lastStatus = string.Empty;
        private int _selectAtFrame = -1;
        private MenuOption _focus;
        private string _copiedCode = string.Empty;
        // 招待の文（docs/23 T10-26）: コピーした部屋の参加コード、クリップボードから最後に読んだ招待の文、貼った招待の文から取り出した参加コード。
        private string _copiedInvite = string.Empty;
        private string _lastClipboardInvite = string.Empty;
        private string _pasteCode = string.Empty;
        private int _pasteFrames;
        private int _splitIndex;
        private bool _shownTeamMode;
        private bool _shownRanked;
        private bool _shownHost;
        private bool _shownSpectator;
        private bool _shownLate;
        private LobbyPhase _shownPhase;
        private Airerage.Core.Items.ItemMode _shownItemMode;
        // アイテムを選ぶ画面を開いているか（ドロップするアイテムか、初期アイテムか）と、閉じた後に選ぶ項目。
        private bool _itemsOpen;
        private bool _itemsPool;
        private MenuOption _focusAfterItems;

        // 待機所の札の並べ方（基準の画面 1920×1080）。参加する人の札と見出しはスクロールの中身の座標（左上が 0）、観戦の列は待機所の座標。
        private const float SlotTop = -200f;

        // 待機所の右の列の項目の高さと間隔（多いときは OptionArea に収まるように詰める）。
        private const float OptionHeight = 64f;
        private const float OptionStep = 74f;
        private const float OptionArea = 590f;
        private const float RowWidth = 780f;
        private const float HeaderHeight = 46f;
        private const float RowHeight = 58f;
        private const float RowGap = 8f;
        private const float TeamGap = 14f;
        private const float LaneHeaderHeight = 50f;
        private const float LaneSlotHeight = 58f;
        private const float SpectatorLaneLeft = 1600f;
        private const float SpectatorLaneWidth = 280f;
        // 個人戦の見出しは NETWORK のイメージカラー（以前は水色。2026-11-08）。
        private Color PlayersColor => NetworkAccent;

        // NETWORK のイメージカラー（メインメニューの NETWORK の項目の色。この画面と、ここから出すキャラクター選択・ステージ選択・アイテムを
        // 選ぶ画面の文字の色。2026-11-08）。
        private Color NetworkAccent => _menu != null && _menu.Network != null ? _menu.Network.Accent : Airerage.Runtime.UI.MenuAccents.Network;
        private static readonly Color SpectatorColor = new Color(0.75f, 0.75f, 0.8f);
        private static readonly Color YouColor = new Color(0.35f, 0.85f, 1f);
        private Texture2D _hostTexture;
        private Texture2D _youTexture;

        /// <summary>開いているか（テスト用）。</summary>
        public bool IsOpen => _open;

        /// <summary>今出している画面（テスト用）。</summary>
        public string ShownPanel => _shown.ToString();

        public bool IsConnected => Connection != null && Connection.IsConnected;

        // App のシーンの接続（メインメニューの Start から先に聞かれることがあるので、使うときに探す）。
        private OnlineConnection Connection => _connection != null ? _connection : _connection = FindFirstObjectByType<OnlineConnection>();

        public MenuOption HostButton => _host;
        public MenuOption JoinButton => _join;
        public MenuOption HostOnlineButton => _hostOnline;
        public MenuOption JoinOnlineButton => _joinOnline;
        public MenuOption CopyCodeButton => _copyCode;

        /// <summary>待機所の COPY INVITE（docs/23 T10-26。テスト用）。</summary>
        public MenuOption CopyInviteButton => _copyInvite;

        /// <summary>待機所の ROOM: PRIVATE ／ PUBLIC（docs/23 T10-24。テスト用）。</summary>
        public MenuOption VisibilityButton => _visibility;

        /// <summary>抜けたときに戻る NETWORK の下のページの項目（docs/23 T10-24）。</summary>
        public string ReturnKey { get; set; } = SubMenuScreen.OnlineMatch;

        /// <summary>接続の画面の BACK（テスト用）。</summary>
        public MenuOption BackButton => _back;

        /// <summary>待機所の LEAVE（テスト用）。</summary>
        public MenuOption LeaveButton => _leave;
        public InputField CodeField => _code;

        /// <summary>今の接続の画面の文（テスト用）。</summary>
        public string ConnectMessage => _connectBackdrop != null ? _connectBackdrop.Notice : string.Empty;

        /// <summary>つなぐ前の画面を出しているか。</summary>
        public bool ShowingConnect => _connectPanel != null && _connectPanel.activeSelf;

        /// <summary>待機所の上の文（参加コードなど。テスト用）。</summary>
        public string WaitingInfo => _waitingInfo != null ? _waitingInfo.text : string.Empty;
        public MenuOption ReadyButton => _ready;
        public MenuOption TeamButton => _team;
        public MenuOption ModeButton => _mode;
        public MenuOption SplitButton => _split;
        public MenuOption ShuffleButton => _shuffle;
        public MenuOption ItemModeButton => _itemMode;
        public MenuOption ItemCountButton => _itemCount;
        public MenuOption ItemPickButton => _itemPick;
        public MenuOption DropRateButton => _dropRate;
        public MenuOption DropPoolButton => _dropPool;

        /// <summary>待機所の右の列の項目（上から順。出していない項目も含む。テスト用）。</summary>
        public IEnumerable<MenuOption> WaitingButtons => WaitingOptions();

        /// <summary>列の見出し（t 番目。決定でそのチームに入る。個人戦は 0 番が PLAYERS。テスト用）と、観戦の待機所の見出し。</summary>
        public PlateButton TeamHeader(int t) => _teamHeaderButtons[t];
        public PlateButton SpectatorHeader => _spectatorHeader;

        /// <summary>待機所の p 番の札（チーム対戦で選んで決定すると次のチームへ。テスト用）。</summary>
        public PlateButton SlotButton(int p) => _slotButtons[p];

        /// <summary>待機所の p 番の札の左上の位置（基準の画面の座標。テスト用）。</summary>
        public Vector2 SlotPosition(int p) => ((RectTransform)_slotPlates[p].transform).anchoredPosition;

        /// <summary>待機所の下の文（進めない理由など。テスト用）。</summary>
        public string WaitingMessage => _waitingMessage != null ? _waitingMessage.text : string.Empty;
        public InputField NameField => _name;
        public InputField AddressField => _address;
        public InputField PortField => _port;

        private OnlineSession Session => Connection != null ? Connection.Session : null;

        private void Awake()
        {
            if (_menu == null || _characterSelect == null || _stageSelect == null || _stages == null || _connectPanel == null || _connectBackdrop == null
                || _name == null || _code == null || _address == null || _port == null || _hostOnline == null || _joinOnline == null
                || _host == null || _join == null || _back == null
                || _waitingPanel == null || _ready == null || _timeLimit == null || _rules == null || _copyCode == null || _leave == null
                || _team == null || _mode == null || _split == null || _shuffle == null
                || _slotPlates.Length != OnlineSession.MaxPlayers || _slotNames.Length != OnlineSession.MaxPlayers
                || _slotStates.Length != OnlineSession.MaxPlayers || _slotButtons.Length != OnlineSession.MaxPlayers
                || _slotNumbers.Length != OnlineSession.MaxPlayers
                || _slotHostIcons.Length != OnlineSession.MaxPlayers || _slotYouIcons.Length != OnlineSession.MaxPlayers
                || _teamHeaders.Length != Airerage.Core.Match.TeamRules.MaxTeams || _teamHeaderTexts.Length != _teamHeaders.Length
                || _teamHeaderPlates.Length != _teamHeaders.Length || _teamHeaderButtons.Length != _teamHeaders.Length
                || _spectatorHeader == null || _spectatorHeaderText == null || _slotContent == null || _slotScroll == null
                || _itemMode == null || _itemCount == null || _itemPick == null || _dropRate == null || _dropPool == null || _itemSelect == null)
            {
                Debug.LogError($"{name}: ネットワーク対戦のメニューの部品がそろっていません", this);
                enabled = false;
                return;
            }
            // ホスト・自分の印の絵（コードで描く）。
            _hostTexture = Airerage.Runtime.Presentation.GuideIcons.Crown(64);
            _youTexture = Airerage.Runtime.Presentation.GuideIcons.Person(64, YouColor);
            for (int p = 0; p < OnlineSession.MaxPlayers; p++)
            {
                _slotHostIcons[p].texture = _hostTexture;
                _slotYouIcons[p].texture = _youTexture;
                _slotHostIcons[p].gameObject.SetActive(false);
                _slotYouIcons[p].gameObject.SetActive(false);
            }
            CreateCardParts();
            // 参加コードは英数字の大文字で入れる（小文字で打っても大文字にする）。
            _code.onValidateInput = (text, index, c) => char.IsLetterOrDigit(c) && c < 128 ? char.ToUpperInvariant(c) : '\0';
            _hostOnline.Clicked.AddListener(HostOnline);
            _joinOnline.Clicked.AddListener(JoinOnline);
            _host.Clicked.AddListener(Host);
            _join.Clicked.AddListener(Join);
            _back.Clicked.AddListener(Close);
            foreach (MenuOption option in new[] { _hostOnline, _joinOnline, _host, _join, _back })
            {
                option.Cancelled += Close;
            }
            _ready.Clicked.AddListener(() =>
            {
                if (Session != null)
                {
                    Session.LocalReady = !Session.LocalReady;
                }
            });
            _timeLimit.Clicked.AddListener(() =>
            {
                if (Connection != null)
                {
                    Connection.Timed = !Connection.Timed;
                }
            });
            _rules.Clicked.AddListener(() =>
            {
                if (Session != null && Session.IsHost)
                {
                    // オプションの RULES と同じ設定を回す（選んだプリセットは保存され、次に部屋を作るときの初めの値にもなる）。
                    RuleSettings settings = RuleSettings.Load();
                    settings.StepPreset(1);
                    Session.Rules = LobbyRules.From(settings);
                }
            });
            _copyCode.Clicked.AddListener(() =>
            {
                if (Session != null && Session.JoinCode.Length > 0)
                {
                    GUIUtility.systemCopyBuffer = Session.JoinCode;
                    _copiedCode = Session.JoinCode;
                }
            });
            _copyInvite?.Clicked.AddListener(CopyInvite);
            if (_visibility != null)
            {
                _visibility.Clicked.AddListener(() =>
                {
                    if (Connection != null && Session != null && Session.IsHost && Session.JoinCode.Length > 0)
                    {
                        Connection.PublicRoomWanted = !Connection.PublicRoomWanted;
                    }
                });
            }
            _leave.Clicked.AddListener(Leave);
            _team.Clicked.AddListener(() =>
            {
                if (Session != null && Session.TeamMode)
                {
                    Session.LocalTeam = NextTeam(Session.LocalTeam);
                }
            });
            _mode.Clicked.AddListener(() =>
            {
                if (Session != null && Session.IsHost)
                {
                    // SOLO → TEAM → RANKED → SOLO（ランク戦は O-3。docs/23 6.25）。
                    if (Session.Ranked)
                    {
                        Session.Ranked = false;
                    }
                    else if (Session.TeamMode)
                    {
                        Session.Ranked = true;
                    }
                    else
                    {
                        Session.TeamMode = true;
                    }
                }
            });
            _split.Clicked.AddListener(() =>
            {
                if (Session != null && Session.IsHost)
                {
                    int count = Airerage.Core.Match.TeamRules.SizePatterns(Session.LobbyParticipantCount).Count;
                    _splitIndex = count > 0 ? (_splitIndex + 1) % count : 0;
                }
            });
            _shuffle.Clicked.AddListener(ShuffleTeams);
            WireItems();
            System.Action cancel = () =>
            {
                // 戻る操作: READY なら取り消し、そうでなければ抜ける。
                if (Session != null && Session.LocalReady)
                {
                    Session.LocalReady = false;
                }
                else
                {
                    Leave();
                }
            };
            foreach (MenuOption option in WaitingOptions())
            {
                option.Cancelled += cancel;
            }
            for (int p = 0; p < _slotButtons.Length; p++)
            {
                int player = p;
                _slotButtons[p].Cancelled += cancel;
                _slotButtons[p].Clicked.AddListener(() => MoveToNextTeam(player));
            }
            for (int t = 0; t < _teamHeaderButtons.Length; t++)
            {
                int team = t + 1;
                _teamHeaderButtons[t].Cancelled += cancel;
                _teamHeaderButtons[t].Clicked.AddListener(() => JoinFromHeader(team));
            }
            _spectatorHeader.Cancelled += cancel;
            _spectatorHeader.Clicked.AddListener(() =>
            {
                if (Session != null && Session.Phase == LobbyPhase.Waiting)
                {
                    Session.LocalSpectator = true;
                }
            });
            _characterSelect.NetworkHovered += character =>
            {
                if (_open && Session != null)
                {
                    Session.LocalCharacter = character;
                    PlayerPrefs.SetInt(CharacterRoster.SelectedPreferenceKey, character);
                }
            };
            _characterSelect.NetworkPaletteChanged += palette =>
            {
                if (_open && Session != null)
                {
                    Session.LocalPalette = palette;
                }
            };
            _characterSelect.NetworkReadyChanged += ready =>
            {
                if (_open && Session != null)
                {
                    Session.LocalReady = ready;
                }
            };
            _characterSelect.Cancelled += () =>
            {
                if (_open && _characterSelect.Mode == CharacterSelectScreen.SelectMode.Network)
                {
                    Leave();
                }
            };
            _stageSelect.HighlightedIndexChanged += index =>
            {
                if (_open && Session != null && Session.IsHost)
                {
                    Session.StageCursor = index;
                }
            };
            _stageSelect.Confirmed += stage =>
            {
                if (_open && _stageSelect.NetworkMode && Session != null && Session.IsHost && Session.State == OnlineSession.SessionState.Lobby)
                {
                    Connection.StartMatch(_stages.IndexOf(stage));
                }
            };
            _stageSelect.Cancelled += () =>
            {
                if (_open && _stageSelect.NetworkMode && Session != null && Session.IsHost)
                {
                    Session.BackToCharacterSelect();
                }
            };
            HidePanels();
        }

        // 待機所の右の列の項目（上からの順）。
        private MenuOption[] WaitingOptions()
        {
            var options = new List<MenuOption> { _ready, _team, _mode, _split, _shuffle, _itemMode, _itemCount, _itemPick, _dropRate, _dropPool, _rules, _timeLimit };
            if (_visibility != null)
            {
                options.Add(_visibility);
            }
            options.Add(_copyCode);
            if (_copyInvite != null)
            {
                options.Add(_copyInvite);
            }
            options.Add(_leave);
            return options.ToArray();
        }

        // アイテムの項目と、アイテムを選ぶ画面の操作をつなぐ（docs/20_item_plan.md）。
        private void WireItems()
        {
            _itemMode.Clicked.AddListener(() =>
            {
                if (Session != null && Session.IsHost)
                {
                    LobbyItems items = Session.Items;
                    Session.Items = items.WithMode((Airerage.Core.Items.ItemMode)(((int)items.Mode + 1) % 3));
                }
            });
            _itemCount.Clicked.AddListener(() =>
            {
                if (Session != null && Session.IsHost)
                {
                    LobbyItems items = Session.Items;
                    Session.Items = items.WithStartCount(items.StartCount % Airerage.Core.Items.ItemCatalog.BagSlots + 1);
                }
            });
            _dropRate.Clicked.AddListener(() =>
            {
                if (Session != null && Session.IsHost)
                {
                    LobbyItems items = Session.Items;
                    Session.Items = items.WithDropRate((items.DropRate + 1) % 3);
                }
            });
            _itemPick.Clicked.AddListener(() => OpenItems(false));
            _dropPool.Clicked.AddListener(() =>
            {
                if (Session != null && Session.IsHost)
                {
                    OpenItems(true);
                }
            });
            _itemSelect.PicksChanged += picks =>
            {
                if (!_itemsOpen || Session == null)
                {
                    return;
                }
                Session.LocalStartItems = picks;
                // 次の初めの値にもする（オプションの START ITEMS と同じ設定）。
                ItemSettings saved = ItemSettings.Load();
                saved.StartItems = new Airerage.Core.Items.ItemId[Airerage.Core.Items.ItemCatalog.BagSlots];
                System.Array.Copy(picks, saved.StartItems, Mathf.Min(picks.Length, saved.StartItems.Length));
                saved.Save();
            };
            _itemSelect.PoolChanged += pool =>
            {
                if (!_itemsOpen || Session == null || !Session.IsHost)
                {
                    return;
                }
                Session.Items = Session.Items.WithPool(pool);
                ItemSettings saved = ItemSettings.Load();
                saved.DropPool = pool;
                saved.Save();
            };
            _itemSelect.Closed += () =>
            {
                if (!_itemsOpen)
                {
                    return;
                }
                CloseItems();
                // 待機所を出し直して、開いた項目を選ぶ。
                _shown = Panel.None;
            };
        }

        // アイテムを選ぶ画面を開く（待機所に入ったまま。状態は「アイテム選択中……」）。
        private void OpenItems(bool pool)
        {
            OnlineSession session = Session;
            if (session == null || session.Phase != LobbyPhase.Waiting)
            {
                return;
            }
            _itemsOpen = true;
            _itemsPool = pool;
            _focusAfterItems = pool ? _dropPool : _itemPick;
            session.LocalItemSelecting = true;
        }

        private void CloseItems()
        {
            _itemsOpen = false;
            if (Session != null)
            {
                Session.LocalItemSelecting = false;
            }
        }

        private void OnDestroy()
        {
            _comms?.Close();
            if (_hostTexture != null)
            {
                Destroy(_hostTexture);
            }
            if (_youTexture != null)
            {
                Destroy(_youTexture);
            }
        }

        private void Start()
        {
            _name.characterLimit = OnlineSession.MaxNameLength;
            _name.text = PlayerPrefs.GetString(OnlineConnection.PlayerNameKey, string.Empty);
            _address.text = PlayerPrefs.GetString(OnlineConnection.AddressKey, "127.0.0.1");
            _port.text = PlayerPrefs.GetInt(OnlineConnection.PortKey, OnlineConnection.DefaultPort).ToString();
        }

        /// <summary>開く（つながっていなければ接続の画面、つながっていれば今の段階の画面）。</summary>
        public void Open()
        {
            _open = true;
            _shown = Panel.None;
            // 接続の画面・待機所の印と白い背景の帯は NETWORK のイメージカラー（2026-11-08）。ほかの画面（オプションなど。同じ Canvas の中）の
            // 色は変えない（キャラクター選択・ステージ選択・アイテムを選ぶ画面は、出すときにそれぞれ SetAccent で決める）。
            foreach (GameObject root in new[] { _connectPanel, _waitingPanel, _loadingPanel })
            {
                if (root != null)
                {
                    Airerage.Runtime.UI.AccentTint.Apply(root.transform, NetworkAccent);
                }
            }
            _menu.HideMenus();
            UpdatePanels();
        }

        // メインメニューの NETWORK へ戻る（接続はしない・もうない）。
        private void Close()
        {
            Connection?.Leave();
            _open = false;
            // 画面は切り替えの入れ替えの瞬間に隠す（逆向きの風で戻る。2026-11-08 の指摘）。
            _menu.ShowMainFromOnline(() =>
            {
                HidePanels();
                _shown = Panel.None;
            });
        }

        /// <summary>参加コードでホストになる（Relay。docs/15 T6-10。テスト用にも公開）。</summary>
        public async void HostOnline()
        {
            if (!CanConnect())
            {
                return;
            }
            SavePreferences();
            if (!await Connection.HostOnline(_name.text, PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0)))
            {
                _lastStatus = Connection.Message;
            }
        }

        /// <summary>入力欄の参加コードのホストに参加する（Relay。docs/15 T6-10。テスト用にも公開）。</summary>
        public async void JoinOnline()
        {
            if (!CanConnect())
            {
                return;
            }
            SavePreferences();
            if (!await Connection.JoinOnline(_code.text, _name.text, PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0)))
            {
                _lastStatus = Connection.Message;
            }
        }

        // 招待の文をコピーする（docs/23 T10-26。O-6【仮】）: 参加コード・入り方・部屋の持ち主の名前・版。設定の言語で書く。
        private void CopyInvite()
        {
            OnlineSession session = Session;
            if (session == null || session.JoinCode.Length == 0)
            {
                return;
            }
            GUIUtility.systemCopyBuffer = InviteText.Compose(session.JoinCode, HostNameOf(session), BuildFingerprint.Short(BuildFingerprint.Value), Loc.Japanese);
            _copiedInvite = session.JoinCode;
        }

        // 部屋の持ち主（ホスト）の名前（待機所の札と同じ。まだ届いていなければ空）。
        private static string HostNameOf(OnlineSession session)
        {
            IReadOnlyList<LobbySlot> roster = session.Roster;
            int host = session.HostSlot;
            return host >= 0 && host < roster.Count ? roster[host].Name ?? string.Empty : string.Empty;
        }

        /// <summary>
        /// クリップボードに招待の文があれば、参加コードの欄に入れる（接続の画面を出したとき・ゲームに戻ってきたとき。欄が空で、同じ文を
        /// まだ読んでいないときだけ。ただの英数字はパスワードなどかもしれないので入れない。docs/23 T10-26）。入れたら true（テスト用にも公開）。
        /// </summary>
        public bool PrefillFromClipboard()
        {
            if (_code == null || _code.isFocused || _code.text.Length > 0 || Session != null || (Connection != null && Connection.Busy))
            {
                return false;
            }
            string clipboard = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrEmpty(clipboard) || clipboard == _lastClipboardInvite)
            {
                return false;
            }
            if (!InviteText.TryReadInvite(clipboard, out string code, out string version))
            {
                return false;
            }
            _lastClipboardInvite = clipboard;
            _code.text = code;
            string note = Loc.T($"Join code {code} was entered from your clipboard.",
                $"クリップボードの招待文から参加コード {code} を入力しました");
            string mine = BuildFingerprint.Short(BuildFingerprint.Value);
            if (version.Length > 0 && !string.Equals(version, mine, System.StringComparison.OrdinalIgnoreCase))
            {
                note += Loc.T($" (Different version. Invite: {version}, yours: {mine}. Update the game to join.)",
                    $"（バージョンが異なります。招待: {version}、自分: {mine}。参加するにはゲームを更新してください）");
            }
            _lastStatus = string.IsNullOrEmpty(_lastStatus) ? note : _lastStatus + "\n" + note;
            return true;
        }

        /// <summary>
        /// 参加コードの欄に貼られた文が招待の文などなら、取り出した参加コードに置き換える（欄は 1 文字ずつ英数字だけを受け取るので、
        /// 文をまるごと貼ると余計な文字が混ざる。置き換えは数フレーム続け、欄が貼り付けを受け取るのがこの後のフレームでも直す）。
        /// 置き換えるなら true（テスト用にも公開）。
        /// </summary>
        public bool ApplyPastedText(string pasted)
        {
            if (_code == null || !InviteText.NeedsExtraction(pasted, out string code))
            {
                return false;
            }
            _pasteCode = code;
            _pasteFrames = 3;
            SetCodeText(code);
            _lastStatus = Loc.T($"Join code {code} was entered from the invite.", $"招待文から参加コード {code} を入力しました");
            return true;
        }

        private void SetCodeText(string code)
        {
            if (_code.text != code)
            {
                _code.text = code;
            }
            _code.caretPosition = code.Length;
        }

        private void LateUpdate()
        {
            if (!_open || _shown != Panel.Connect || _code == null)
            {
                _pasteFrames = 0;
                return;
            }
            // 貼り付け（Ctrl+V ／ Command+V ／ Shift+Insert）。欄の処理（EventSystem の Update）の後に読む。
            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (_code.isFocused && keyboard != null
                && ((keyboard.vKey.wasPressedThisFrame && (keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed))
                    || (keyboard.insertKey.wasPressedThisFrame && keyboard.shiftKey.isPressed)))
            {
                ApplyPastedText(GUIUtility.systemCopyBuffer);
            }
            else if (_pasteFrames > 0)
            {
                _pasteFrames--;
                SetCodeText(_pasteCode);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // ほかのアプリ（チャット）で招待の文をコピーして戻ってきた。
            if (hasFocus && _open && _shown == Panel.Connect)
            {
                PrefillFromClipboard();
            }
        }

        // 接続の画面の知らせ（空なら、選んでいる項目の説明に戻す）。
        private void ShowConnectNotice(string text) => _connectBackdrop.SetNotice(text, Problem);

        // 接続を始められるか（App のシーンから始めていて、参加コードのサービスに問い合わせていない）。
        private bool CanConnect()
        {
            if (Connection == null)
            {
                ShowConnectNotice(Loc.T("Start from the App scene to play online.", "ネットワーク対戦は App シーンから開始してください"));
                return false;
            }
            return !Connection.Busy;
        }

        /// <summary>ホストとして待ち受ける（ポートは入力欄。テスト用にも公開）。</summary>
        public void Host()
        {
            if (!TryReadPort(out ushort port))
            {
                return;
            }
            SavePreferences();
            if (!Connection.Host(port, _name.text, PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0)))
            {
                ShowConnectNotice(Connection.Message);
            }
        }

        /// <summary>入力欄のアドレスとポートのホストに参加する（テスト用にも公開）。</summary>
        public void Join()
        {
            if (!TryReadPort(out ushort port))
            {
                return;
            }
            SavePreferences();
            if (!Connection.Join(_address.text.Trim(), port, _name.text, PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0)))
            {
                ShowConnectNotice(Connection.Message);
            }
        }

        // 接続を閉じて、接続の画面へ。
        private void Leave()
        {
            _lastStatus = string.Empty;
            if (ReturnKey != SubMenuScreen.OnlineMatch)
            {
                // QUICK MATCH・ROOM LIST から来た人は、接続の画面（参加コード・LAN）でなく、来た NETWORK の下のページの項目へ戻る
                // （docs/23 T10-24）。
                Close();
                return;
            }
            Connection?.Leave();
        }

        private bool TryReadPort(out ushort port)
        {
            if (!CanConnect())
            {
                port = 0;
                return false;
            }
            if (!ushort.TryParse(_port.text.Trim(), out port))
            {
                ShowConnectNotice(Loc.T("PORT MUST BE 0-65535", "ポートは0〜65535の範囲で入力してください"));
                return false;
            }
            return true;
        }

        private void SavePreferences()
        {
            PlayerPrefs.SetString(OnlineConnection.PlayerNameKey, OnlineSession.SanitizeName(_name.text));
            PlayerPrefs.SetString(OnlineConnection.AddressKey, _address.text.Trim());
            if (ushort.TryParse(_port.text.Trim(), out ushort port))
            {
                PlayerPrefs.SetInt(OnlineConnection.PortKey, port);
            }
        }

        private void Update()
        {
            if (!_open)
            {
                _comms?.Close();
                return;
            }
            if (_selectAtFrame >= 0 && Time.frameCount >= _selectAtFrame)
            {
                _selectAtFrame = -1;
                if (_focus != null && _focus.isActiveAndEnabled)
                {
                    _focus.SelectQuietly();
                }
            }
            UpdatePanels();
            if (_comms == null)
            {
                _comms = new WaitingRoomComms(this);
                _raycaster = _waitingPanel.GetComponentInParent<GraphicRaycaster>();
            }
            _comms.Update(Session, _shown == Panel.Waiting, _raycaster);
        }

        /// <summary>待機所の定型文とエモート（テスト用）。</summary>
        public WaitingRoomComms Comms => _comms;

        // 番号 p の人の札の上の、エモートの吹き出しの尾の先（OnGUI の座標。札が見えていなければ null）。
        private Vector2? SlotAnchor(int p)
        {
            if (p < 0 || p >= _slotPlates.Length || _slotPlates[p] == null || !_slotPlates[p].gameObject.activeInHierarchy)
            {
                return null;
            }
            var rect = (RectTransform)_slotPlates[p].transform;
            // 画面に重ねるキャンバス（ScreenSpaceOverlay）なので、ワールドの角が画面の座標。
            rect.GetWorldCorners(_corners);
            var top = new Vector2(Mathf.Lerp(_corners[1].x, _corners[2].x, 0.7f), _corners[1].y);
            if (rect.parent == _slotContent)
            {
                // スクロールの外に隠れた札には出さない。
                ((RectTransform)_slotScroll.transform).GetWorldCorners(_viewCorners);
                if (top.y > _viewCorners[1].y + 1f || _corners[0].y < _viewCorners[0].y - 1f)
                {
                    return null;
                }
            }
            return new Vector2(top.x, Screen.height - top.y);
        }

        private Color SlotColor(int p)
        {
            return p >= 0 && p < _colors.Length ? Airerage.Runtime.Presentation.TeamColors.Player(p, _colors[p]) : Color.white;
        }

        private void UpdatePanels()
        {
            OnlineSession session = Session;
            if (session != null && session.State == OnlineSession.SessionState.Ended)
            {
                // 切れた（ホストが抜けた、満員、など）。理由を残して接続の画面へ。
                _lastStatus = session.Status;
                Connection.Leave();
                session = null;
            }
            Panel want = Desired(session);
            if (_itemsOpen)
            {
                if (want == Panel.Waiting && session != null && session.Phase == LobbyPhase.Waiting && !session.LocalLate)
                {
                    want = Panel.Items;
                }
                else
                {
                    // 待機所の段階でなくなった（全員の準備完了など）: アイテムを選ぶ画面を閉じる。
                    CloseItems();
                }
            }
            if (want != _shown)
            {
                Show(want, session);
            }
            switch (_shown)
            {
                case Panel.Connect:
                    bool busy = Connection != null && Connection.Busy;
                    ShowConnectNotice(busy ? Connection.Message : session != null ? session.Status : _lastStatus);
                    foreach (MenuOption option in new[] { _hostOnline, _joinOnline, _host, _join })
                    {
                        if (option.Button.interactable == busy)
                        {
                            option.SetAvailable(!busy);
                        }
                    }
                    break;
                case Panel.Waiting:
                    RefreshWaitingRoom(session);
                    break;
                case Panel.CharacterSelect:
                    RefreshCharacterSelect(session);
                    break;
                case Panel.StageSelect:
                    if (!session.IsHost)
                    {
                        _stageSelect.ShowRemoteCursor(session.StageCursor);
                    }
                    break;
            }
        }

        private void OnGUI()
        {
            // キャラクター選択・ステージ選択・待機所の間に、途中から人が入った知らせ（左下の黄色い文字。2026-11-03）。
            if (_open && Session != null)
            {
                JoinNoticeHud.Draw(Session.JoinNotices);
            }
            // 待機所の定型文・エモート（docs/23 T10-21）。
            _comms?.Draw(Session, _open && _shown == Panel.Waiting, SlotAnchor, SlotColor);
        }

        private static Panel Desired(OnlineSession session)
        {
            if (session == null || session.State == OnlineSession.SessionState.Connecting)
            {
                return Panel.Connect;
            }
            if (session.State != OnlineSession.SessionState.Lobby)
            {
                return Panel.Loading;
            }
            if (session.LocalSpectator || session.LocalLate)
            {
                // 観戦の人と、途中から入って待っている人は、キャラクター選択とステージ選択の間も待機所で待つ（docs/19）。
                return Panel.Waiting;
            }
            switch (session.Phase)
            {
                case LobbyPhase.CharacterSelect:
                    return Panel.CharacterSelect;
                case LobbyPhase.StageSelect:
                    return Panel.StageSelect;
                default:
                    return Panel.Waiting;
            }
        }

        // 画面の切り替え（D-87。2026-11-07）: 待機所からキャラクター選択へは斜めの札とアイコンのめくれ、ほかは風。前の段階へ戻るときは
        // 向きが逆。メインメニューから開いたとき（前の画面がない）は、メインメニューの切り替えの中で出す。
        private void Show(Panel panel, OnlineSession session)
        {
            Panel previous = _shown;
            if (_transition != null && previous != Panel.None && previous != panel && !_transition.InSwap)
            {
                TransitionKind kind = previous == Panel.Waiting && panel == Panel.CharacterSelect ? TransitionKind.SlantCascade : TransitionKind.Gust;
                int direction = Order(panel) >= Order(previous) ? 1 : -1;
                // 斜めの札の 1 枚目は NETWORK のイメージカラー（メインメニューの NETWORK の項目の色。2026-11-07）。
                Color? accent = NetworkAccent;
                _transition.Run(kind, direction, null, () => ShowNow(panel, session), "CHARACTER SELECT", accent);
                return;
            }
            ShowNow(panel, session);
        }

        // 画面の流れの順（進むか戻るかを決める）。
        private static int Order(Panel panel)
        {
            switch (panel)
            {
                case Panel.Connect:
                    return 0;
                case Panel.Waiting:
                    return 1;
                case Panel.Items:
                    return 2;
                case Panel.CharacterSelect:
                    return 3;
                case Panel.StageSelect:
                    return 4;
                case Panel.Loading:
                    return 5;
                default:
                    return 0;
            }
        }

        private void ShowNow(Panel panel, OnlineSession session)
        {
            HidePanels();
            _shown = panel;
            switch (panel)
            {
                case Panel.Connect:
                    _connectPanel.SetActive(true);
                    Focus(session != null ? _back : _hostOnline);
                    // コピーしておいた招待の文があれば、参加コードを入れておく（docs/23 T10-26）。
                    PrefillFromClipboard();
                    break;
                case Panel.Waiting:
                    _waitingPanel.SetActive(true);
                    _copiedCode = string.Empty;
                    _copiedInvite = string.Empty;
                    _splitIndex = 0;
                    ShowWaitingOptions(session);
                    MenuOption back = _focusAfterItems;
                    _focusAfterItems = null;
                    Focus(back != null && back.gameObject.activeSelf ? back : _ready.gameObject.activeSelf ? _ready : _leave);
                    break;
                case Panel.Items:
                    if (_itemsPool)
                    {
                        _itemSelect.SetAccent(NetworkAccent);
                        _itemSelect.ShowPool(session.Items.Pool);
                    }
                    else
                    {
                        _itemSelect.SetAccent(NetworkAccent);
                        _itemSelect.ShowPick(session.Items.StartCount, session.LocalStartItems);
                    }
                    break;
                case Panel.CharacterSelect:
                    _characterSelect.SetAccent(NetworkAccent);
                    _characterSelect.ShowNetwork(session.LocalPlayer, session.LocalCharacter);
                    break;
                case Panel.StageSelect:
                    _stageSelect.SetAccent(NetworkAccent);
                    _stageSelect.ShowNetwork(session.IsHost, session.StageCursor, session.IsHost ? session.CommonStagePool : ulong.MaxValue);
                    break;
                case Panel.Loading:
                    if (_loadingPanel != null)
                    {
                        _loadingPanel.SetActive(true);
                    }
                    break;
            }
        }

        private void HidePanels()
        {
            _connectPanel.SetActive(false);
            _waitingPanel.SetActive(false);
            if (_loadingPanel != null)
            {
                _loadingPanel.SetActive(false);
            }
            if (_characterSelect.Mode == CharacterSelectScreen.SelectMode.Network)
            {
                _characterSelect.Hide();
            }
            if (_stageSelect.NetworkMode)
            {
                _stageSelect.Hide();
            }
            if (_itemSelect.IsShowing && !_menu.ShowingItemSelectFromOptions)
            {
                _itemSelect.Hide();
            }
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        // 開いたボタンでそのまま決まらないよう、項目を選ぶのは次のフレーム。
        private void Focus(MenuOption option)
        {
            _focus = option;
            _selectAtFrame = Time.frameCount + 1;
        }

        // 待機所の右の列の、ホストだけ・チーム対戦だけ・参加する人だけの項目を出し入れする（選んでいた項目が消えたら READY を選ぶ）。
        // 待機所の段階でなければ（観戦の人が、キャラクター選択の間に見ている）、LEAVE だけ。
        private void ShowWaitingOptions(OnlineSession session)
        {
            bool team = session.TeamMode;
            // ランク戦はいつも STANDARD・アイテムなし・時間の制限ありなので、その項目は出さない（O-3）。
            bool ranked = session.Ranked;
            _shownRanked = ranked;
            bool waiting = session.Phase == LobbyPhase.Waiting && !session.LocalLate;
            bool spectator = session.LocalSpectator;
            _shownLate = session.LocalLate;
            _shownTeamMode = team;
            _shownHost = session.IsHost;
            _shownSpectator = spectator;
            _shownPhase = session.Phase;
            Airerage.Core.Items.ItemMode itemMode = session.Items.Mode;
            _shownItemMode = itemMode;
            _ready.gameObject.SetActive(waiting && !spectator);
            // アイテムのルール（docs/20_item_plan.md）: モードはだれでも見える（決めるのはホスト）。プリアイテムなら初期アイテム数と
            // 初期アイテム選択、アイテムドロップならドロップ頻度とドロップアイテム選択。
            _itemMode.gameObject.SetActive(waiting && !ranked);
            _itemCount.gameObject.SetActive(waiting && itemMode == Airerage.Core.Items.ItemMode.PreItem);
            _itemPick.gameObject.SetActive(waiting && itemMode == Airerage.Core.Items.ItemMode.PreItem && !spectator);
            _dropRate.gameObject.SetActive(waiting && itemMode == Airerage.Core.Items.ItemMode.ItemDrop);
            _dropPool.gameObject.SetActive(waiting && itemMode == Airerage.Core.Items.ItemMode.ItemDrop);
            _team.gameObject.SetActive(waiting && team);
            _mode.gameObject.SetActive(waiting && session.IsHost);
            _split.gameObject.SetActive(waiting && session.IsHost && team);
            _shuffle.gameObject.SetActive(waiting && session.IsHost && team);
            _timeLimit.gameObject.SetActive(waiting && session.IsHost && !ranked);
            // 試合のルール（docs/23 6.5）: だれでも見える（決めるのはホスト）。
            _rules.gameObject.SetActive(waiting && !ranked);
            _copyCode.gameObject.SetActive(session.JoinCode.Length > 0);
            // 招待の文（参加コードの部屋だけ。ホストでなくても、ほかの友だちを誘える。docs/23 T10-26）。
            _copyInvite?.gameObject.SetActive(session.JoinCode.Length > 0);
            // 公開の一覧に載せるか（ホストの参加コードの部屋だけ。docs/23 T10-24）。
            _visibility?.gameObject.SetActive(session.IsHost && session.JoinCode.Length > 0);
            // 出ている項目だけを上から詰めて並べる（項目の位置は MenuOption が覚えているので、作り直さずに y だけ変える）。項目が多いときは、
            // 下の文に重ならないように、項目を低くして詰める（アイテムの項目を足して最大 13、招待の文のコピーを足して最大 14。2026-12-18）。
            int shown = 0;
            foreach (MenuOption option in WaitingOptions())
            {
                shown += option.gameObject.activeSelf ? 1 : 0;
            }
            float step = Mathf.Min(OptionStep, OptionArea / Mathf.Max(1, shown));
            float height = Mathf.Min(OptionHeight, step - 8f);
            float y = SlotTop;
            foreach (MenuOption option in WaitingOptions())
            {
                if (!option.gameObject.activeSelf)
                {
                    continue;
                }
                var rect = (RectTransform)option.transform;
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
                option.SetHome(new Vector2(990f, y));
                y -= step;
            }
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null || !selected.activeInHierarchy)
            {
                Focus(_ready.gameObject.activeSelf ? _ready : _leave);
            }
        }

        // 札を決定した: その人を次の席へ（ホストはだれでも、ほかの人は自分だけ。D-78）。チーム対戦は RED → BLUE → GREEN → YELLOW →
        // 観戦 → RED、個人戦は参加 ↔ 観戦（ホスト自身も観戦にできる。2026-11-03）。
        private void MoveToNextTeam(int player)
        {
            OnlineSession session = Session;
            if (session == null || session.Phase != LobbyPhase.Waiting)
            {
                return;
            }
            IReadOnlyList<LobbySlot> roster = session.Roster;
            if (player >= roster.Count || !roster[player].Connected || (!session.IsHost && player != session.LocalPlayer))
            {
                return;
            }
            LobbySlot slot = roster[player];
            if (!session.TeamMode)
            {
                SetSpectator(session, player, !slot.Spectator);
                return;
            }
            if (slot.Spectator)
            {
                SetTeam(session, player, 1);
            }
            else if (slot.Team >= Airerage.Core.Match.TeamRules.MaxTeams)
            {
                SetSpectator(session, player, true);
            }
            else
            {
                SetTeam(session, player, NextTeam(slot.Team));
            }
        }

        // 見出しを決定した: 自分がそのチームに入る（個人戦の PLAYERS なら、観戦から参加へ）。
        private void JoinFromHeader(int team)
        {
            OnlineSession session = Session;
            if (session == null || session.Phase != LobbyPhase.Waiting)
            {
                return;
            }
            if (session.TeamMode)
            {
                session.LocalTeam = team;
            }
            else if (team == 1)
            {
                session.LocalSpectator = false;
            }
        }

        private static void SetTeam(OnlineSession session, int player, int team)
        {
            if (session.IsHost)
            {
                session.SetTeamOf(player, team);
            }
            else
            {
                session.LocalTeam = team;
            }
        }

        private static void SetSpectator(OnlineSession session, int player, bool spectate)
        {
            if (session.IsHost)
            {
                session.SetSpectatorOf(player, spectate);
            }
            else
            {
                session.LocalSpectator = spectate;
            }
        }

        // ホスト: 選んだ人数配分のとおりに、ランダムに分ける（D-78。観戦の人は分けない）。
        private void ShuffleTeams()
        {
            OnlineSession session = Session;
            if (session == null || !session.IsHost || !session.TeamMode)
            {
                return;
            }
            List<int[]> patterns = Airerage.Core.Match.TeamRules.SizePatterns(session.LobbyParticipantCount);
            if (patterns.Count == 0)
            {
                return;
            }
            // 分け方の種は、押すたびに変わればよい（結果はロビーのメッセージで全員へ送るので、全員で同じ値を使う必要はない）。
            session.SplitTeams(patterns[_splitIndex % patterns.Count], System.Environment.TickCount ^ Time.frameCount);
        }

        private static int NextTeam(int team)
        {
            return team % Airerage.Core.Match.TeamRules.MaxTeams + 1;
        }

        private void RefreshWaitingRoom(OnlineSession session)
        {
            IReadOnlyList<LobbySlot> roster = session.Roster;
            bool teamMode = session.TeamMode;
            bool late = session.LocalLate;
            bool waiting = session.Phase == LobbyPhase.Waiting && !late;
            bool running = session.MatchRunning;
            if (teamMode != _shownTeamMode || session.Ranked != _shownRanked || session.IsHost != _shownHost || session.LocalSpectator != _shownSpectator
                || session.Phase != _shownPhase || late != _shownLate || session.Items.Mode != _shownItemMode)
            {
                ShowWaitingOptions(session);
            }
            int players = 0;
            int spectators = 0;
            var teamMembers = new List<int>[Airerage.Core.Match.TeamRules.MaxTeams + 1];
            for (int t = 0; t < teamMembers.Length; t++)
            {
                teamMembers[t] = new List<int>();
            }
            var playerSlots = new List<int>();
            var emptySlots = new List<int>();
            for (int p = 0; p < OnlineSession.MaxPlayers; p++)
            {
                LobbySlot slot = p < roster.Count ? roster[p] : default;
                bool movable = waiting && slot.Connected && !slot.Late && (session.IsHost || p == session.LocalPlayer);
                if (_slotButtons[p].Button.interactable != movable)
                {
                    _slotButtons[p].Button.interactable = movable;
                }
                if (!slot.Connected)
                {
                    _slotPlates[p].gameObject.SetActive(false);
                    emptySlots.Add(p);
                    continue;
                }
                _slotPlates[p].gameObject.SetActive(true);
                if (slot.Spectator)
                {
                    // 観戦の待機所（右の端の列。スクロールの外）。
                    LayoutSlot(p, (RectTransform)_waitingPanel.transform,
                        new Vector2(SpectatorLaneLeft, SlotTop - LaneHeaderHeight - 8f - spectators * (LaneSlotHeight + 6f)),
                        new Vector2(SpectatorLaneWidth, LaneSlotHeight), true);
                    spectators++;
                    StyleSlot(session, slot, p, SpectatorColor, compact: true);
                    continue;
                }
                players += slot.Late ? 0 : 1;
                if (teamMode)
                {
                    teamMembers[Mathf.Clamp(slot.Team, 1, Airerage.Core.Match.TeamRules.MaxTeams)].Add(p);
                }
                else
                {
                    playerSlots.Add(p);
                }
            }

            // 参加する人の札と見出しを、スクロールの中身に上から並べる。
            float y = 0f;
            var layoutWaiting = new List<int>();
            if (teamMode)
            {
                // チーム対戦: RED・BLUE・GREEN・YELLOW を縦に。人が入ったチームは、その人数分だけ下へ広がる（2026-11-03 の要望）。
                for (int t = 1; t <= Airerage.Core.Match.TeamRules.MaxTeams; t++)
                {
                    PlaceHeader(t - 1, y, Airerage.Runtime.Presentation.TeamColors.Of(t),
                        $"{Airerage.Runtime.Presentation.TeamColors.NameOf(t)}  {teamMembers[t].Count}", true);
                    y -= HeaderHeight + RowGap;
                    foreach (int p in teamMembers[t])
                    {
                        LayoutSlot(p, _slotContent, new Vector2(0f, y), new Vector2(RowWidth, RowHeight), false);
                        StyleSlot(session, roster[p], p, Airerage.Runtime.Presentation.TeamColors.Of(t), compact: false);
                        y -= RowHeight + RowGap;
                    }
                    y -= TeamGap;
                }
            }
            else
            {
                // 個人戦: PLAYERS の見出しの下に 1 列。4 人の枠まで、空いた番号の札で「WAITING...」を出す。
                PlaceHeader(0, y, PlayersColor, $"PLAYERS  {players} / {OnlineSession.MaxFreeForAllPlayers}", false);
                for (int t = 1; t < _teamHeaders.Length; t++)
                {
                    _teamHeaders[t].SetActive(false);
                }
                y -= HeaderHeight + RowGap;
                foreach (int p in playerSlots)
                {
                    LayoutSlot(p, _slotContent, new Vector2(0f, y), new Vector2(RowWidth, RowHeight), false);
                    StyleSlot(session, roster[p], p, p < _colors.Length ? Airerage.Runtime.Presentation.TeamColors.Player(p, _colors[p]) : Color.white, compact: false);
                    y -= RowHeight + RowGap;
                }
                for (int i = 0; i < emptySlots.Count && playerSlots.Count + i < OnlineSession.MaxFreeForAllPlayers; i++)
                {
                    int p = emptySlots[i];
                    _slotPlates[p].gameObject.SetActive(true);
                    LayoutSlot(p, _slotContent, new Vector2(0f, y), new Vector2(RowWidth, RowHeight), false);
                    _slotPlates[p].color = EmptyFill;
                    _slotPlates[p].BorderColor = EmptyBorder;
                    _slotPlates[p].SpineColor = EmptySpine;
                    _slotNumbers[p].color = Skin.Ink;
                    _slotNames[p].text = Loc.T("WAITING...", "待機中……");
                    _slotNames[p].color = Ink;
                    ApplyCard(p, Airerage.Runtime.Profile.PlayerCard.None, compact: false);
                    PlaceMarks(p, false, false, false);
                    _slotStates[p].text = string.Empty;
                    y -= RowHeight + RowGap;
                }
            }
            // 中身の高さ（はみ出したらスクロールできる）と、選んでいる札・見出しを見える所へ。
            _slotContent.sizeDelta = new Vector2(_slotContent.sizeDelta.x, -y);
            KeepSelectedVisible();

            // 選んでいた札が消えた（その人が抜けた）ら、READY を選び直す（ゲームパッドで操作できなくならないように）。
            GameObject current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if ((current == null || !current.activeInHierarchy) && _selectAtFrame < 0)
            {
                Focus(_ready.gameObject.activeSelf ? _ready : _leave);
            }
            RefreshHeaderButtons(session, teamMode, waiting, spectators);
            _ready.SetLabel(session.LocalReady ? "CANCEL READY" : "READY");
            if (session.LocalReady)
            {
                _ready.SetSub(CancelReadySubEnglish, CancelReadySubJapanese);
            }
            else
            {
                _ready.SetSub(ReadySubEnglish, ReadySubJapanese);
            }
            _team.SetLabel(session.LocalSpectator ? "MY TEAM: -" : $"MY TEAM: {Airerage.Runtime.Presentation.TeamColors.NameOf(session.LocalTeam)}");
            _mode.SetLabel(session.Ranked ? "MODE: RANKED" : teamMode ? "MODE: TEAM" : "MODE: SOLO");
            List<int[]> patterns = Airerage.Core.Match.TeamRules.SizePatterns(players);
            if (patterns.Count == 0)
            {
                _split.SetLabel("SPLIT: -");
                if (_shuffle.Button.interactable)
                {
                    _shuffle.SetAvailable(false, "2+ PLAYERS");
                }
            }
            else
            {
                int[] sizes = patterns[_splitIndex % patterns.Count];
                _split.SetLabel($"SPLIT: {string.Join(" VS ", sizes)}");
                if (!_shuffle.Button.interactable)
                {
                    _shuffle.SetAvailable(true);
                }
            }
            _timeLimit.SetLabel($"TIME LIMIT: {(Connection.Timed ? "ON" : "OFF")}");
            _rules.SetLabel(RulesLabel(session.Rules));
            if (_rules.Button.interactable != session.IsHost)
            {
                _rules.SetAvailable(session.IsHost, "HOST");
            }
            RefreshItemOptions(session);
            if (session.JoinCode.Length > 0)
            {
                _waitingInfo.text = session.IsHost
                    ? Loc.T($"JOIN CODE: {session.JoinCode}   SHARE THIS CODE TO INVITE PLAYERS",
                        $"参加コード: {session.JoinCode}　招待する相手に伝えてください")
                    : Loc.T($"CONNECTED AS {session.LocalPlayer + 1}P.   JOIN CODE: {session.JoinCode}",
                        $"{session.LocalPlayer + 1}P として参加中　参加コード: {session.JoinCode}");
                _copyCode.SetLabel(_copiedCode == session.JoinCode ? "CODE COPIED!" : "COPY JOIN CODE");
                _copyInvite?.SetLabel(_copiedInvite == session.JoinCode ? "INVITE COPIED!" : "COPY INVITE");
                if (session.IsHost && Connection != null)
                {
                    _waitingInfo.text += PublicRoomNote(Connection);
                    _visibility?.SetLabel(Connection.PublicRoomWanted ? "ROOM: PUBLIC" : "ROOM: PRIVATE");
                }
            }
            else
            {
                _waitingInfo.text = session.IsHost
                    ? Loc.T($"HOSTING ON PORT {session.Port}   PLAYERS JOIN WITH YOUR ADDRESS",
                        $"ポート {session.Port} で待機中　参加にはこのPCのアドレスが必要です")
                    : Loc.T($"CONNECTED AS {session.LocalPlayer + 1}P.", $"{session.LocalPlayer + 1}P として参加中");
            }
            _waitingMessage.text = ComposeWaitingMessage(session, teamMode, waiting, running, players, out bool problem);
            _waitingMessage.color = problem ? ProblemOnWhite : Ink;
        }

        // 公開の部屋の様子（待機所の上の行の後ろ。docs/23 T10-24）。
        private static string PublicRoomNote(OnlineConnection connection)
        {
            if (!connection.PublicRoomWanted)
            {
                return string.Empty;
            }
            if (connection.PublicRoomProblem.Length > 0 && !connection.PublicRoomListed)
            {
                return Loc.T($"   PUBLIC: NOT LISTED YET ({connection.PublicRoomProblem})", $"　公開: 一覧に未掲載（{connection.PublicRoomProblem}）");
            }
            if (!connection.PublicRoomListed)
            {
                return Loc.T("   PUBLIC: LISTING...", "　公開: 一覧に登録中……");
            }
            return connection.QuickMatchHost
                ? Loc.T("   QUICK MATCH: WAITING FOR PLAYERS", "　QUICK MATCH: 参加者を待機中")
                : Loc.T("   PUBLIC: LISTED IN ROOM LIST", "　公開: 一覧に掲載中");
        }

        // アイテムの項目の文字と、ホストだけが選べる項目（ほかの人は見るだけ）。
        private void RefreshItemOptions(OnlineSession session)
        {
            LobbyItems items = session.Items;
            // 名前は「›››」と札の右の説明の分も収まるように短い英語（日本語の設定でも。説明は日本語。2026-11-09 のユーザーの要望）。
            _itemMode.SetLabel($"ITEM: {ItemModeLabel(items.Mode)}");
            _itemCount.SetLabel($"QTY: {items.StartCount}");
            int picked = Mathf.Min(session.LocalStartItems.Count, items.StartCount);
            _itemPick.SetLabel($"CUSTOM ({picked}/{items.StartCount})");
            _dropRate.SetLabel($"DROP: {DropRateLabel(items.DropRate)}");
            int pool = Airerage.Core.Items.ItemCatalog.CountIn(items.Pool);
            _dropPool.SetLabel($"CUSTOM ({pool}/{Airerage.Core.Items.ItemCatalog.Count})");
            foreach (MenuOption hostOnly in new[] { _itemMode, _itemCount, _dropRate, _dropPool })
            {
                if (hostOnly.Button.interactable != session.IsHost)
                {
                    hostOnly.SetAvailable(session.IsHost, "HOST");
                }
            }
        }

        /// <summary>待機所の READY の札の右の小さな説明（W16。英語と日本語）。準備完了の後は CANCEL READY の説明に変える。</summary>
        public const string ReadySubEnglish = "I'M SET";
        public const string ReadySubJapanese = "準備完了";
        public const string CancelReadySubEnglish = "UNDO";
        public const string CancelReadySubJapanese = "取り消し";

        /// <summary>
        /// 待機所の試合のルールの項目の名前（RULES: STANDARD、CUSTOM なら今の遊び方と違う項目の数。例: RULES: CUSTOM 1 (3)）。
        /// </summary>
        public static string RulesLabel(LobbyRules rules)
        {
            string name = RuleSettings.NameOf(rules.Preset);
            int changed = rules.Preset == 0 ? 0 : rules.Values.ChangedCount();
            return changed > 0 ? $"RULES: {name} ({changed})" : $"RULES: {name}";
        }

        /// <summary>待機所のアイテムのモードの短い名前（NONE ／ DROP ／ PRESET。2026-11-09）。</summary>
        public static string ItemModeLabel(Airerage.Core.Items.ItemMode mode)
        {
            switch (mode)
            {
                case Airerage.Core.Items.ItemMode.ItemDrop:
                    return "DROP";
                case Airerage.Core.Items.ItemMode.PreItem:
                    return "PRESET";
                default:
                    return "NONE";
            }
        }

        /// <summary>待機所のドロップ頻度の短い名前（FEW ／ MID ／ MANY。2026-11-09）。</summary>
        public static string DropRateLabel(int rate)
        {
            switch (Mathf.Clamp(rate, 0, 2))
            {
                case 0:
                    return "FEW";
                case 2:
                    return "MANY";
                default:
                    return "MID";
            }
        }

        // 待機所の下の文（進めない理由、待っている人数、観戦・途中から入った人の案内）。
        private static string ComposeWaitingMessage(OnlineSession session, bool teamMode, bool waiting, bool running, int players, out bool problem)
        {
            problem = false;
            if (session.LocalLate)
            {
                return running
                    ? Loc.T("MATCH IN PROGRESS. YOU CAN JOIN WHEN IT ENDS",
                        "対戦中です。終了後に参加できます")
                    : Loc.T("MATCH STARTING. YOU CAN JOIN WHEN IT ENDS",
                        "対戦の準備中です。終了後に参加できます");
            }
            if (!waiting)
            {
                // 観戦の人が、キャラクター選択・ステージ選択の間に見ている。
                return session.Phase == LobbyPhase.CharacterSelect
                    ? Loc.T("SPECTATING: CHARACTER SELECT IN PROGRESS", "観戦中: キャラクターを選択中")
                    : Loc.T("SPECTATING: STAGE SELECT IN PROGRESS", "観戦中: ステージを選択中");
            }
            string reason = session.WaitingProblem;
            if (reason != null)
            {
                problem = true;
                return reason.StartsWith("RANKED")
                    ? Loc.T(reason, $"ランク戦は{OnlineSession.MaxFreeForAllPlayers}人までです。観戦に移るプレイヤーを決めてください")
                    : reason.StartsWith("SOLO")
                    ? Loc.T(reason, $"個人戦は{OnlineSession.MaxFreeForAllPlayers}人までです。MODE をチーム対戦に変更してください")
                    : Loc.T(reason, "チームを2つ以上に分けてください");
            }
            if (players < 2)
            {
                int max = teamMode ? OnlineSession.MaxPlayers : OnlineSession.MaxFreeForAllPlayers;
                return Loc.T($"WAITING FOR PLAYERS (2-{max})", $"プレイヤーを待っています（2〜{max}人）");
            }
            if (session.LocalSpectator)
            {
                return Loc.T("SPECTATING. SELECT A TEAM OR PLAYERS TO JOIN", "観戦中です。チームか PLAYERS を選ぶと参加できます");
            }
            if (session.Ranked)
            {
                return Loc.T("RANKED: PLACEMENT CHANGES YOUR RATING. LEAVING COUNTS AS LAST PLACE",
                    "ランク戦: 順位でレートが変動します。途中退出は最下位になります");
            }
            return teamMode && session.IsHost
                ? Loc.T("STARTS WHEN EVERYONE IS READY   SELECT A PLAYER TO CHANGE THEIR TEAM",
                    "全員の準備が完了すると開始します。プレイヤーを選ぶとチームを変更できます")
                : Loc.T("STARTS WHEN EVERYONE IS READY   SELECT A TEAM TO JOIN IT",
                    "全員の準備が完了すると開始します。チームを選ぶと所属を変更できます");
        }

        // 札 p の色と文字（名前の行、状態の行）。状態は、試合中なら「対戦中……」、選択中なら「選択中……」、途中から入った人は「待機中」、
        // 観戦の人は「観戦」、待機所では READY（2026-11-03 の要望）。
        private void StyleSlot(OnlineSession session, LobbySlot slot, int p, Color color, bool compact)
        {
            bool selected = _slotButtons[p].IsSelected;
            _slotPlates[p].color = JoinedFill;
            // 左の帯は番号の人の色（チーム対戦ではチームの色）、番号はその上に墨か白。
            _slotPlates[p].SpineColor = new Color(color.r, color.g, color.b, 1f);
            _slotNumbers[p].color = Skin.On(color);
            _slotNames[p].text = SlotLabel(slot, p);
            _slotNames[p].color = Color.white;
            ApplyCard(p, slot.Card, compact);
            ApplyRank(p, slot, session.Ranked && slot.Plays && !compact);
            PlaceMarks(p, p == session.HostSlot, p == session.LocalPlayer, compact);
            string state;
            bool bright;
            if (slot.Late)
            {
                state = Loc.T("WAITING", "待機中");
                bright = false;
            }
            else if (slot.Spectator)
            {
                state = session.MatchRunning ? Loc.T("WATCHING...", "観戦中……") : Loc.T("WATCHING", "観戦");
                bright = false;
            }
            else if (session.MatchRunning)
            {
                state = Loc.T("IN MATCH...", "対戦中……");
                bright = true;
            }
            else if (session.Phase != LobbyPhase.Waiting)
            {
                state = Loc.T("SELECTING...", "選択中……");
                bright = true;
            }
            else if (slot.ItemSelecting)
            {
                // アイテムを選ぶ画面を開いている（待機所に入ったまま。docs/20_item_plan.md）。
                state = Loc.T("CHOOSING ITEMS...", "アイテム選択中……");
                bright = true;
            }
            else
            {
                state = slot.Ready ? "READY!" : compact ? string.Empty : "NOT READY";
                bright = slot.Ready;
            }
            // 選んでいる札だけ、後ろに画面の色を出す。
            _slotPlates[p].BorderColor = selected ? MenuAccents.Network : Color.clear;
            _slotStates[p].text = state;
            _slotStates[p].color = bright ? Color.Lerp(color, Color.white, 0.25f) : new Color(1f, 1f, 1f, 0.7f);
        }

        // プレイヤーの札（L-2。docs/23 6.27）の部品: 札の模様と称号の文字。シーンを作り直さずに済むように、始めに札ごとに作る。
        private CardPatternGraphic[] _slotPatterns = new CardPatternGraphic[0];
        private Text[] _slotTitles = new Text[0];
        private RawImage[] _slotEmblems = new RawImage[0];
        private Text[] _slotRatings = new Text[0];

        private void CreateCardParts()
        {
            _slotPatterns = new CardPatternGraphic[OnlineSession.MaxPlayers];
            _slotTitles = new Text[OnlineSession.MaxPlayers];
            _slotEmblems = new RawImage[OnlineSession.MaxPlayers];
            _slotRatings = new Text[OnlineSession.MaxPlayers];
            for (int p = 0; p < OnlineSession.MaxPlayers; p++)
            {
                var plate = (RectTransform)_slotPlates[p].transform;
                var patternObject = new GameObject("CardPattern", typeof(RectTransform), typeof(CanvasRenderer), typeof(CardPatternGraphic));
                var patternRect = (RectTransform)patternObject.transform;
                patternRect.SetParent(plate, false);
                patternRect.anchorMin = Vector2.zero;
                patternRect.anchorMax = Vector2.one;
                // 左の番号の帯にはかけない。
                patternRect.offsetMin = new Vector2(_slotPlates[p].Spine, 0f);
                patternRect.offsetMax = Vector2.zero;
                // 札の面の上・文字の下に。
                patternRect.SetAsFirstSibling();
                var pattern = patternObject.GetComponent<CardPatternGraphic>();
                pattern.raycastTarget = false;
                pattern.Configure(_slotPlates[p].Slant, 0f, CardPatternUnit);
                pattern.SetPattern(null, 0f);
                _slotPatterns[p] = pattern;

                var titleObject = new GameObject("CardTitle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                var titleRect = (RectTransform)titleObject.transform;
                titleRect.SetParent(plate, false);
                titleRect.anchorMin = titleRect.anchorMax = titleRect.pivot = new Vector2(0f, 0.5f);
                titleRect.anchoredPosition = new Vector2(134f, -16f);
                titleRect.sizeDelta = new Vector2(380f, 20f);
                var title = titleObject.GetComponent<Text>();
                title.fontSize = 15;
                title.fontStyle = FontStyle.Bold;
                title.alignment = TextAnchor.MiddleLeft;
                title.horizontalOverflow = HorizontalWrapMode.Overflow;
                title.verticalOverflow = VerticalWrapMode.Overflow;
                title.raycastTarget = false;
                title.color = new Color(1f, 0.86f, 0.45f, 0.95f);
                GameFonts.Use(title);
                title.text = string.Empty;
                titleObject.SetActive(false);
                _slotTitles[p] = title;

                // ランク戦（O-3）の段位の紋章とレート（状態の文字の左）。
                var emblemObject = new GameObject("RankEmblem", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                var emblemRect = (RectTransform)emblemObject.transform;
                emblemRect.SetParent(plate, false);
                emblemRect.anchorMin = emblemRect.anchorMax = new Vector2(0f, 0.5f);
                emblemRect.pivot = new Vector2(0.5f, 0.5f);
                emblemRect.anchoredPosition = new Vector2(452f, 0f);
                emblemRect.sizeDelta = new Vector2(56f, 56f);
                var emblem = emblemObject.GetComponent<RawImage>();
                emblem.raycastTarget = false;
                emblemObject.SetActive(false);
                _slotEmblems[p] = emblem;
                var ratingObject = new GameObject("RankRating", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                var ratingRect = (RectTransform)ratingObject.transform;
                ratingRect.SetParent(plate, false);
                ratingRect.anchorMin = ratingRect.anchorMax = ratingRect.pivot = new Vector2(0f, 0.5f);
                ratingRect.anchoredPosition = new Vector2(486f, 0f);
                ratingRect.sizeDelta = new Vector2(80f, 30f);
                var rating = ratingObject.GetComponent<Text>();
                rating.fontSize = 20;
                rating.fontStyle = FontStyle.Bold;
                rating.alignment = TextAnchor.MiddleLeft;
                rating.horizontalOverflow = HorizontalWrapMode.Overflow;
                rating.verticalOverflow = VerticalWrapMode.Overflow;
                rating.raycastTarget = false;
                GameFonts.Use(rating);
                rating.text = string.Empty;
                ratingObject.SetActive(false);
                _slotRatings[p] = rating;
            }
        }

        // 札 p に、ランク戦の段位の紋章とレートを出す（名前の欄を狭くする）。
        private void ApplyRank(int p, LobbySlot slot, bool shown)
        {
            if (p >= _slotEmblems.Length)
            {
                return;
            }
            if (_slotEmblems[p].gameObject.activeSelf != shown)
            {
                _slotEmblems[p].gameObject.SetActive(shown);
                _slotRatings[p].gameObject.SetActive(shown);
            }
            if (!shown)
            {
                return;
            }
            Airerage.Core.Match.RankStep step = slot.Rank.Step;
            _slotEmblems[p].texture = RankEmblems.Texture(step);
            _slotRatings[p].text = slot.Rank.RatingOrInitial.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _slotRatings[p].color = Color.Lerp(RankEmblems.ColorOf(step.Tier), Color.white, 0.35f);
            var name = (RectTransform)_slotNames[p].transform;
            name.sizeDelta = new Vector2(Mathf.Min(name.sizeDelta.x, 284f), name.sizeDelta.y);
        }

        /// <summary>札の模様の 1 単位のピクセル（待機所の札）。</summary>
        private const float CardPatternUnit = 9f;

        /// <summary>待機所の札の模様の濃さ。</summary>
        private const float CardPatternAlpha = 0.3f;

        // 札 p に、プレイヤーの札の模様と称号を出す（compact の観戦の列は模様だけ。称号があるときは名前を少し上へ）。
        private void ApplyCard(int p, Airerage.Runtime.Profile.PlayerCard card, bool compact)
        {
            if (p >= _slotPatterns.Length)
            {
                return;
            }
            Airerage.Runtime.Profile.PatternDef pattern = card.Pattern != 0 ? card.PatternDef : null;
            if (_slotPatterns[p].Pattern != pattern)
            {
                _slotPatterns[p].SetPattern(pattern, CardPatternAlpha);
            }
            bool japanese = Loc.Japanese;
            string title = !compact && card.Title != 0 ? Airerage.Runtime.Profile.CardCatalog.TitleText(card.TitleDef, japanese) : string.Empty;
            bool shown = title.Length > 0;
            if (_slotTitles[p].gameObject.activeSelf != shown)
            {
                _slotTitles[p].gameObject.SetActive(shown);
            }
            if (shown)
            {
                if (_slotTitles[p].text != title)
                {
                    _slotTitles[p].text = title;
                    _slotTitles[p].font = GameFonts.Switch(_slotTitles[p].font, japanese);
                }
                // 名前を上の段へ（称号が下の段）。
                var name = (RectTransform)_slotNames[p].transform;
                name.anchoredPosition = new Vector2(130f, 9f);
                name.sizeDelta = new Vector2(420f, 34f);
            }
        }

        // 見出し index（スクロールの中身の y に置く）の色・文字・大きさ。
        private void PlaceHeader(int index, float y, Color color, string text, bool shown)
        {
            _teamHeaders[index].SetActive(true);
            var rect = (RectTransform)_teamHeaders[index].transform;
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(RowWidth, HeaderHeight);
            bool selected = _teamHeaderButtons[index].IsSelected;
            _teamHeaderPlates[index].color = new Color(color.r, color.g, color.b, 1f);
            _teamHeaderPlates[index].BorderColor = selected ? Skin.Ink : Color.clear;
            _teamHeaderTexts[index].color = Skin.On(color);
            ((RectTransform)_teamHeaderTexts[index].transform).sizeDelta = new Vector2(RowWidth - 20f, HeaderHeight - 4f);
            _teamHeaderTexts[index].text = text;
        }

        // 見出しを選べるか: 自分が入れるチーム・PLAYERS（今いる所は選べない）と、観戦の列（待機所の段階だけ）。
        private void RefreshHeaderButtons(OnlineSession session, bool teamMode, bool waiting, int spectators)
        {
            for (int t = 0; t < _teamHeaders.Length; t++)
            {
                bool here = teamMode ? !session.LocalSpectator && session.LocalTeam == t + 1 : !session.LocalSpectator;
                bool usable = waiting && !here && (teamMode || t == 0);
                if (_teamHeaderButtons[t].Button.interactable != usable)
                {
                    _teamHeaderButtons[t].Button.interactable = usable;
                }
            }
            bool spectatorSelected = _spectatorHeader.IsSelected;
            var spectatorPlate = _spectatorHeader.GetComponent<SlantedPlate>();
            if (spectatorPlate != null)
            {
                spectatorPlate.BorderColor = spectatorSelected ? Skin.Ink : Color.clear;
            }
            _spectatorHeaderText.text = $"SPECTATORS  {spectators}";
            bool canWatch = waiting && !session.LocalSpectator;
            if (_spectatorHeader.Button.interactable != canWatch)
            {
                _spectatorHeader.Button.interactable = canWatch;
            }
        }

        // 選んでいる札・見出しがスクロールの中身にあれば、見える所までスクロールする（ゲームパッドで下のチームへ動いたとき）。
        private void KeepSelectedVisible()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null || selected.transform.parent != _slotContent)
            {
                return;
            }
            var item = (RectTransform)selected.transform;
            float view = ((RectTransform)_slotScroll.transform).rect.height;
            float top = -item.anchoredPosition.y;
            float bottom = top + item.rect.height;
            Vector2 position = _slotContent.anchoredPosition;
            if (top < position.y)
            {
                position.y = top;
            }
            else if (bottom > position.y + view)
            {
                position.y = bottom - view;
            }
            _slotContent.anchoredPosition = position;
        }

        // 札の名前の行（名前。ホスト・自分は文字ではなく、名前の前の印 PlaceMarks で示す）。
        private static string SlotLabel(LobbySlot slot, int p)
        {
            return string.IsNullOrEmpty(slot.Name) ? $"P{p + 1}" : slot.Name;
        }

        /// <summary>札 p の名前の前に出しているホストの印・自分の印（テスト用）。</summary>
        public bool HostMarkShown(int p) => _slotHostIcons[p].gameObject.activeSelf;
        public bool YouMarkShown(int p) => _slotYouIcons[p].gameObject.activeSelf;

        // 札 p の名前の前にホストの印（王冠）・自分の印（人の形）を並べ、その分だけ名前を右へずらす（LayoutSlot の後に呼ぶ。
        // 「(HOST)」「(YOU)」の文字が札を圧迫していた。2026-11-03 のユーザーの要望）。
        private void PlaceMarks(int p, bool host, bool you, bool lane)
        {
            float size = lane ? 22f : 32f;
            float gap = lane ? 4f : 6f;
            var name = (RectTransform)_slotNames[p].transform;
            float x = name.anchoredPosition.x;
            float y = name.anchoredPosition.y;
            foreach ((RawImage icon, bool shown) in new[] { (_slotHostIcons[p], host), (_slotYouIcons[p], you) })
            {
                if (icon.gameObject.activeSelf != shown)
                {
                    icon.gameObject.SetActive(shown);
                }
                if (!shown)
                {
                    continue;
                }
                var rect = (RectTransform)icon.transform;
                rect.anchoredPosition = new Vector2(x, y);
                rect.sizeDelta = new Vector2(size, size);
                x += size + gap;
            }
            float shift = x - name.anchoredPosition.x;
            if (shift > 0f)
            {
                name.anchoredPosition = new Vector2(x, y);
                name.sizeDelta = new Vector2(Mathf.Max(40f, name.sizeDelta.x - shift), name.sizeDelta.y);
            }
        }

        // 札の左の、番号の帯の幅（1 列のとき・チームの列のとき）。
        private const float SlotSpine = 88f;
        private const float LaneSpine = 46f;

        // 札 p を parent の中の topLeft に、大きさ size で置く（列の札 lane は番号を小さく、名前を上の段、状態を下の段に）。
        private void LayoutSlot(int p, RectTransform parent, Vector2 topLeft, Vector2 size, bool lane)
        {
            var rect = (RectTransform)_slotPlates[p].transform;
            if (rect.parent != parent)
            {
                rect.SetParent(parent, false);
            }
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = topLeft;
            rect.sizeDelta = size;
            var number = (RectTransform)_slotNumbers[p].transform;
            var name = (RectTransform)_slotNames[p].transform;
            var state = (RectTransform)_slotStates[p].transform;
            if (lane)
            {
                _slotNumbers[p].fontSize = 24;
                number.anchoredPosition = new Vector2(8f, 0f);
                number.sizeDelta = new Vector2(LaneSpine, 40f);
                _slotPlates[p].ConfigureItem(LaneSpine, Vector2.zero, string.Empty);
                name.anchoredPosition = new Vector2(60f, 9f);
                name.sizeDelta = new Vector2(size.x - 72f, 30f);
                _slotNames[p].resizeTextMaxSize = 20;
                _slotStates[p].fontSize = 16;
                state.anchoredPosition = new Vector2(-14f, -14f);
                state.sizeDelta = new Vector2(size.x - 72f, 22f);
            }
            else
            {
                _slotNumbers[p].fontSize = 34;
                number.anchoredPosition = new Vector2(10f, 0f);
                number.sizeDelta = new Vector2(SlotSpine, 54f);
                _slotPlates[p].ConfigureItem(SlotSpine, Vector2.zero, string.Empty);
                name.anchoredPosition = new Vector2(130f, 0f);
                name.sizeDelta = new Vector2(420f, 54f);
                _slotNames[p].resizeTextMaxSize = 28;
                _slotStates[p].fontSize = 26;
                state.anchoredPosition = new Vector2(-40f, 0f);
                state.sizeDelta = new Vector2(240f, 54f);
            }
        }

        private void RefreshCharacterSelect(OnlineSession session)
        {
            IReadOnlyList<LobbySlot> roster = session.Roster;
            // だれを待っているかは下の札の状態（SELECTING ／ READY!）で分かるので、文では出さない（2026-11-16）。
            for (int p = 0; p < OnlineSession.MaxPlayers && p < roster.Count; p++)
            {
                LobbySlot slot = roster[p];
                // 観戦の人は、キャラクター選択の枠に出さない。
                _characterSelect.SetRemote(p, slot.Plays, slot.Name, slot.Character, slot.Ready);
            }
            _characterSelect.SetLocalReady(session.LocalReady);
        }
    }
}
