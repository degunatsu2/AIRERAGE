using System;
using System.Collections.Generic;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メニューのシーンの画面（docs/15 T6-1。D-54、D-65、D-69）:
    /// - タイトル: 「AIRERAGE」と「PRESS ANY BUTTON」（どれかのキー・ボタンでメインメニューへ。最初の 1 回だけ）。Esc では終了の確認
    ///   （ConfirmDialog。ユーザーの要望、2026-10-20）を出す。メインメニューの QUIT も、終了の確認で「はい」を選んだら終える。
    /// - メインメニュー: SINGLE、LOCAL、NETWORK、TRAINING、OPTIONS、QUIT（LOCAL ・ NETWORK は 2026-11-07 まで LOCAL VS ・ NETWORK VS）。キーボード（矢印・Enter・Esc）、ゲームパッド（スティック・十字キー・A・B）、マウスで選ぶ。戻るとタイトル。
    /// - TRAINING → キャラクター選択（T6-3）→ ステージ選択（T6-4）→ トレーニング。戻る操作で 1 つ前の画面へ。選んだキャラクターは
    ///   覚えておき（PlayerPrefs。オンラインの待機所と同じ）、トレーニングの試合の仕組みがそのキャラクターで始める。
    /// - キャラクター選択はアイコンを選ぶ形（CharacterSelectScreen。トレーニングは 1P だけ、ローカル対戦は機器ごとに参加。docs/15 6.9）。
    /// - NETWORK → ネットワーク対戦のメニュー（IOnlineMenu。Net のアセンブリにある。ホスト・参加 → 待機所 → キャラクター選択 →
    ///   ステージ選択 → 試合。docs/15 T6-7）。つながったまま試合から戻ったときは、最初からネットワーク対戦のメニューを開く。
    /// - LOCAL → 参加とキャラクター選択（T6-5）→ ステージ選択 → ローカル対戦。ステージ選択から戻ると、参加した人は
    ///   そのまま（READY だけ外す）。
    /// - OPTIONS → オプションの画面（OptionsScreen。音量・画面・キーの割り当て。docs/15 T6-9）。閉じるとメインメニューの OPTIONS へ。
    ///   RANDOM STAGES → ステージ選択の画面で、RANDOM で選ぶステージのチェックを付け外し（閉じるとオプションへ）。
    ///   ITEMS の START ITEMS ／ DROP ITEMS → アイテムを選ぶ画面（ItemSelectScreen。選ぶたびに ItemSettings に保存し、閉じるとオプションへ。
    ///   docs/20_item_plan.md）。
    /// - SINGLE（docs/16 T7-2。D-72【仮】）→ キャラクター選択（トレーニングと同じ 1 人の画面）→ CPU の強さ（CpuLevelScreen）→ ステージ選択 →
    ///   自分＋CPU 3 体のローカル対戦（CPU のキャラクターはランダム。なるべく自分と違うキャラクター）。自分はキーボード＋マウスとどの
    ///   ゲームパッドでも操作できる。
    /// - SINGLE の下の TIME ATTACK（docs/23 T10-8）→ キャラクター選択 → ステージ選択（説明に自己ベスト）→ 1 人のタイムアタック。
    /// 画面の移り変わりは App のシーンの GameFlow に頼む（App のシーンから始めないと、試合へは移らない）。
    /// 流す曲（Music）は出している画面で決まる: キャラクター選択・CPU の強さ・ステージ選択は選択の曲、ほかはタイトルの曲（docs/18 6 章）。
    /// </summary>
    public sealed class MenuScreens : MonoBehaviour
    {
        [SerializeField] private GameObject _title;
        [Tooltip("タイトルロゴ（D-96。タイトルを出すたびに演出を始める）")]
        [SerializeField] private TitleLogo _titleLogo;
        [Tooltip("タイトルの、ロゴの後ろの舞台（起動したときの演出・帯・案内）")]
        [SerializeField] private TitleStage _titleStage;
        [SerializeField] private GameObject _main;
        [SerializeField] private MenuOption _single;
        [SerializeField] private MenuOption _local;
        [SerializeField] private MenuOption _network;
        [SerializeField] private MenuOption _training;
        [SerializeField] private MenuOption _options;
        [SerializeField] private MenuOption _quit;
        [SerializeField] private CharacterSelectScreen _characterSelect;
        [SerializeField] private StageSelectScreen _stageSelect;
        [SerializeField] private OptionsScreen _optionsScreen;
        [SerializeField] private ConfirmDialog _quitDialog;
        [SerializeField] private CpuLevelScreen _cpuLevel;
        [Tooltip("アイテムを選ぶ画面（オプションの START ITEMS ／ DROP ITEMS と、ネットワーク対戦の待機所。なくてもよい）")]
        [SerializeField] private ItemSelectScreen _itemSelect;
        [Tooltip("ネットワーク対戦のメニュー（IOnlineMenu。なければ、NETWORK は今のオンラインの検証用のシーンを開く）")]
        [SerializeField] private MonoBehaviour _online;
        [Tooltip("画面の切り替えの演出（D-87。なければすぐ切り替える）")]
        [SerializeField] private ScreenTransition _transition;
        [Tooltip("SINGLE の下のページ（docs/23 T10-2。項目が 2 つ以上あるときだけ出す。なくてもよい）")]
        [SerializeField] private SubMenuScreen _singleMenu;
        [Tooltip("NETWORK の下のページ（docs/23 T10-2。項目が 2 つ以上あるときだけ出す。なくてもよい）")]
        [SerializeField] private SubMenuScreen _networkMenu;
        [Tooltip("リプレイの一覧（docs/23 T10-10。SINGLE の下の REPLAYS。なくてもよい）")]
        [SerializeField] private ReplayListScreen _replays;
        [Tooltip("リプレイの共有の画面（IReplayShareMenu。docs/23 T10-12。NETWORK の下の REPLAY SHARE。なくてもよい）")]
        [SerializeField] private MonoBehaviour _replayShare;
        [Tooltip("自分の戦績の画面（docs/23 T10-15。NETWORK の下の PROFILE。なくてもよい）")]
        [SerializeField] private ProfileScreen _profile;
        [Tooltip("日替わりのミッションとショップ（docs/23 T10-28。NETWORK の下の MISSIONS & SHOP。なくてもよい）")]
        [SerializeField] private MissionShopScreen _shop;
        [Tooltip("ネットワークのランキング（docs/23 T10-25。NETWORK の下の RANKING。なくてもよい）")]
        [SerializeField] private RankingScreen _ranking;
        [Tooltip("サウンドテスト（docs/23 T10-29。オプションの GENERAL の SOUND TEST。なくてもよい）")]
        [SerializeField] private SoundTestScreen _soundTest;
        [Tooltip("公開の部屋の一覧と QUICK MATCH の画面（IRoomListMenu。docs/23 T10-24。NETWORK の下の QUICK MATCH・ROOM LIST。なくてもよい）")]
        [SerializeField] private MonoBehaviour _roomList;

        [Tooltip("メインメニューの主役（右の大きな名前とキャラクター。docs/15 6.84。なくてもよい）")]
        [SerializeField] private MenuHero _hero;
        [Tooltip("後ろのステージを、画面の色 1 色で写す処理（docs/15 6.84。なくてもよい）")]
        [SerializeField] private MenuGrade _grade;
        private bool _heroStood;

        private GameFlow _flow;
        private IDisposable _anyButton;
        // リプレイの一覧を、リプレイの共有の画面から開いたか（戻る先。docs/23 T10-12）。
        private bool _replaysFromShare;
        private int _selectAtFrame = -1;
        private MenuOption _focus;
        // ステージ選択の後に始めるもの（トレーニング・ローカル対戦・シングルモード）と、ローカル対戦に参加した人、シングルモードの CPU の強さ。
        private enum PlayMode
        {
            Training,
            Local,
            Single,
            TimeAttack,
        }

        private PlayMode _mode;
        private IReadOnlyList<LocalPlayerSetup> _localPlayers;
        private bool _localTimed = true;
        private Airerage.Core.Ai.CpuLevel _level = Airerage.Core.Ai.CpuLevel.Normal;
        private bool _started;
        // アイテムを選ぶ画面を、オプションから開いているか。
        private bool _itemsFromOptions;

        /// <summary>タイトルを出しているか（テスト用）。</summary>
        public bool ShowingTitle => _title != null && _title.activeSelf;

        /// <summary>
        /// 今の画面で流す曲（App のシーンの MusicPlayer が見る）。キャラクター選択・CPU の強さ・ステージ選択（オプションの RANDOM STAGES は
        /// 除く）は選択の曲、ほかはタイトルの曲。最初の画面を出すまでは None（読み込んだ直後に、違う曲が一瞬鳴り始めないように）。
        /// </summary>
        public MusicPlayer.MenuTrack Music
        {
            get
            {
                if (!_started)
                {
                    return MusicPlayer.MenuTrack.None;
                }
                bool selecting = ShowingCharacterSelect || ShowingCpuLevel || (ShowingStageSelect && !_stageSelect.PoolMode);
                return selecting ? MusicPlayer.MenuTrack.Select : MusicPlayer.MenuTrack.Title;
            }
        }

        /// <summary>メインメニューを出しているか（テスト用）。</summary>
        public bool ShowingMain => _main != null && _main.activeSelf;

        /// <summary>キャラクター選択・ステージ選択を出しているか（テスト用）。</summary>
        public bool ShowingCharacterSelect => _characterSelect != null && _characterSelect.gameObject.activeSelf;
        public bool ShowingStageSelect => _stageSelect != null && _stageSelect.gameObject.activeSelf;

        /// <summary>CPU の強さの画面を出しているか（テスト用）。</summary>
        public bool ShowingCpuLevel => _cpuLevel != null && _cpuLevel.IsShowing;

        public CpuLevelScreen CpuLevel => _cpuLevel;

        /// <summary>アイテムを選ぶ画面（なければ null）。</summary>
        public ItemSelectScreen ItemSelect => _itemSelect;

        /// <summary>アイテムを選ぶ画面を、オプションから開いて出しているか（ネットワーク対戦のメニューは、このときは画面を隠さない）。</summary>
        public bool ShowingItemSelectFromOptions => _itemsFromOptions && ShowingItemSelect;

        /// <summary>アイテムを選ぶ画面を出しているか（テスト用）。</summary>
        public bool ShowingItemSelect => _itemSelect != null && _itemSelect.IsShowing;

        /// <summary>オプションの画面を出しているか（テスト用）。</summary>
        public bool ShowingOptions => _optionsScreen != null && _optionsScreen.IsShowing;

        /// <summary>サウンドテストを出しているか（テスト用）。</summary>
        public bool ShowingSoundTest => _soundTest != null && _soundTest.IsShowing;

        /// <summary>サウンドテスト（なければ null）。</summary>
        public SoundTestScreen SoundTest => _soundTest;

        public OptionsScreen OptionsScreen => _optionsScreen;

        /// <summary>終了の確認を出しているか（テスト用）。</summary>
        public bool ShowingQuitDialog => _quitDialog != null && _quitDialog.IsShowing;

        public ConfirmDialog QuitDialog => _quitDialog;

        public CharacterSelectScreen CharacterSelect => _characterSelect;
        public StageSelectScreen StageSelect => _stageSelect;

        public MenuOption Single => _single;
        public MenuOption Local => _local;
        public MenuOption Network => _network;
        public MenuOption Training => _training;
        public MenuOption Options => _options;
        public MenuOption Quit => _quit;

        private void Awake()
        {
            if (_title == null || _main == null || _single == null || _local == null || _network == null || _training == null
                || _options == null || _quit == null || _characterSelect == null || _stageSelect == null || _optionsScreen == null
                || _quitDialog == null || _cpuLevel == null)
            {
                Debug.LogError($"{name}: 画面か項目が設定されていません", this);
                enabled = false;
                return;
            }
            // 画面の切り替えの演出（D-87。ユーザーの決定、2026-11-07）: キャラクター選択へは斜めの札とアイコンのめくれ（SlantCascade）、
            // ほかは風（Gust。戻るときは向きが逆）。タイトルからはスカイダイブ（ContinueFromTitle）。
            // SINGLE・NETWORK は、下のページに項目が 2 つ以上あればそのページへ、なければ今までどおりその項目へ（docs/23 T10-2）。
            _single.Clicked.AddListener(() =>
            {
                if (UsesPage(_singleMenu))
                {
                    Go(TransitionKind.Gust, 1, _single, () => ShowPage(_singleMenu, SingleFocus()));
                }
                else
                {
                    StartVsCpu(_single);
                }
            });
            if (_singleMenu != null)
            {
                _singleMenu.Chosen += key => ChooseSingle(key);
                _singleMenu.Cancelled += () => Go(TransitionKind.Gust, -1, null, () => ShowMain(_single));
            }
            if (_replays != null)
            {
                // 一覧から戻る: 共有の画面から開いた（送るリプレイを選ぶ・受け取ったリプレイを見る）ならそこへ、ほかは SINGLE の下のページへ。
                _replays.Cancelled += () => Go(TransitionKind.Gust, -1, null, () =>
                {
                    if (_replaysFromShare && ReplayShare != null)
                    {
                        HideAll();
                        ReplayShare.Open();
                    }
                    else
                    {
                        ShowPage(_singleMenu, SubMenuScreen.Replays);
                    }
                });
                _replays.PlayRequested += (entry, stage) => Run(flow => flow.StartReplay(stage, entry.Path));
                _replays.Picked += entry => Go(TransitionKind.Gust, 1, null, () =>
                {
                    HideAll();
                    ReplayShare?.Send(entry.Path);
                });
            }
            if (_profile != null)
            {
                // 戦績（docs/23 T10-15）から戻る → NETWORK の下のページ。
                _profile.Cancelled += () => Go(TransitionKind.Gust, -1, null, () => ShowPage(_networkMenu, SubMenuScreen.Profile));
            }
            if (_shop != null)
            {
                // ミッションとショップ（docs/23 T10-28）から戻る → NETWORK の下のページ。
                _shop.Cancelled += () => Go(TransitionKind.Gust, -1, null, () => ShowPage(_networkMenu, SubMenuScreen.Shop));
            }
            if (_ranking != null)
            {
                // ランキング（docs/23 T10-25）から戻る → NETWORK の下のページ。
                _ranking.Cancelled += () => Go(TransitionKind.Gust, -1, null, () => ShowPage(_networkMenu, SubMenuScreen.Ranking));
            }
            if (RoomList != null)
            {
                // 部屋の一覧・QUICK MATCH（docs/23 T10-24）から戻る → NETWORK の下のページのその項目。
                RoomList.BackRequested += key => Go(TransitionKind.Gust, -1, null, () => ShowPage(_networkMenu, key));
            }
            if (ReplayShare != null)
            {
                // リプレイの共有（docs/23 T10-12）: 戻る → NETWORK の下のページ、SEND → 送るリプレイを選ぶ一覧、受け取ったリプレイを見る → 一覧。
                ReplayShare.BackRequested += () => Go(TransitionKind.Gust, -1, null, () => ShowPage(_networkMenu, SubMenuScreen.ReplayShare));
                ReplayShare.PickRequested += () => Go(TransitionKind.Gust, 1, null, () =>
                {
                    HideAll();
                    _replaysFromShare = true;
                    _replays?.ShowPicker();
                });
                ReplayShare.WatchRequested += path => Go(TransitionKind.Gust, 1, null, () =>
                {
                    HideAll();
                    _replaysFromShare = true;
                    _replays?.Show(path);
                });
            }
            if (_networkMenu != null)
            {
                _networkMenu.Chosen += key => ChooseNetwork(key);
                _networkMenu.Cancelled += () => Go(TransitionKind.Gust, -1, null, () => ShowMain(_network));
            }
            _cpuLevel.Confirmed += level => Go(TransitionKind.Gust, 1, null, () =>
            {
                _level = level;
                ShowStageSelect();
            });
            _cpuLevel.Cancelled += () => Go(TransitionKind.Gust, -1, null, ShowCharacterSelect);
            _options.Clicked.AddListener(() => Go(TransitionKind.Gust, 1, _options, () =>
            {
                HideAll();
                _optionsScreen.Show();
            }));
            _optionsScreen.Closed += () => Go(TransitionKind.Gust, -1, null, () => ShowMain(_options));
            // RANDOM で選ぶステージ（ステージ選択と同じ画面。閉じたらオプションの RANDOM STAGES へ戻る。ユーザーの要望、2026-10-26）。
            _optionsScreen.RandomStagesRequested += () => Go(TransitionKind.Gust, 1, null, () =>
            {
                HideAll();
                _stageSelect.SetAccent(_options.Accent);
                _stageSelect.ShowRandomPool();
            });
            _stageSelect.PoolClosed += () => Go(TransitionKind.Gust, -1, null, () =>
            {
                HideAll();
                _optionsScreen.ShowAtRandomStages();
            });
            if (_soundTest != null)
            {
                // サウンドテスト（L-5。docs/23 6.29。閉じたらオプションの SOUND TEST へ戻る）。
                _optionsScreen.SoundTestRequested += () => Go(TransitionKind.Gust, 1, null, () =>
                {
                    HideAll();
                    _soundTest.Show();
                });
                _soundTest.Cancelled += () => Go(TransitionKind.Gust, -1, null, () =>
                {
                    HideAll();
                    _optionsScreen.ShowAtSoundTest();
                });
            }
            if (_itemSelect != null)
            {
                // 初期アイテムとドロップするアイテム（オプションの ITEMS。ユーザーの要望、2026-11-05）。
                _optionsScreen.StartItemsRequested += () => Go(TransitionKind.Gust, 1, null, () =>
                {
                    HideAll();
                    Airerage.Runtime.Settings.ItemSettings items = Airerage.Runtime.Settings.ItemSettings.Load();
                    _itemsFromOptions = true;
                    _itemSelect.SetAccent(_options.Accent);
                    _itemSelect.ShowPick(items.StartCount, items.StartItems);
                });
                _optionsScreen.DropItemsRequested += () => Go(TransitionKind.Gust, 1, null, () =>
                {
                    HideAll();
                    _itemsFromOptions = true;
                    _itemSelect.SetAccent(_options.Accent);
                    _itemSelect.ShowPool(Airerage.Runtime.Settings.ItemSettings.Load().DropPool);
                });
                _itemSelect.PicksChanged += picks =>
                {
                    if (_itemsFromOptions)
                    {
                        Airerage.Runtime.Settings.ItemSettings items = Airerage.Runtime.Settings.ItemSettings.Load();
                        items.StartItems = new Airerage.Core.Items.ItemId[Airerage.Core.Items.ItemCatalog.BagSlots];
                        System.Array.Copy(picks, items.StartItems, Mathf.Min(picks.Length, items.StartItems.Length));
                        items.Save();
                    }
                };
                _itemSelect.PoolChanged += pool =>
                {
                    if (_itemsFromOptions)
                    {
                        Airerage.Runtime.Settings.ItemSettings items = Airerage.Runtime.Settings.ItemSettings.Load();
                        items.DropPool = pool;
                        items.Save();
                    }
                };
                _itemSelect.Closed += () =>
                {
                    if (!_itemsFromOptions)
                    {
                        return;
                    }
                    bool start = _itemSelect.LastMode == ItemSelectScreen.SelectMode.Pick;
                    Go(TransitionKind.Gust, -1, null, () =>
                    {
                        _itemsFromOptions = false;
                        HideAll();
                        _optionsScreen.ShowAtItems(start);
                    });
                };
            }
            _network.Clicked.AddListener(() =>
            {
                if (UsesPage(_networkMenu))
                {
                    Go(TransitionKind.Gust, 1, _network, () => ShowPage(_networkMenu, null));
                }
                else
                {
                    OpenOnline(_network);
                }
            });
            _training.Clicked.AddListener(() => Go(TransitionKind.SlantCascade, 1, _training, () =>
            {
                _mode = PlayMode.Training;
                ShowCharacterSelect();
            }, CharacterSelectLabel));
            _local.Clicked.AddListener(() => Go(TransitionKind.SlantCascade, 1, _local, () =>
            {
                _mode = PlayMode.Local;
                ShowLocalJoin(true);
            }, CharacterSelectLabel));
            _characterSelect.LocalConfirmed += (players, timed) => Go(TransitionKind.Gust, 1, null, () =>
            {
                _localPlayers = players;
                _localTimed = timed;
                ShowStageSelect();
            });
            _characterSelect.Confirmed += index => Go(TransitionKind.Gust, 1, null, () =>
            {
                PlayerPrefs.SetInt(CharacterRoster.SelectedPreferenceKey, index);
                if (_mode == PlayMode.Single)
                {
                    ShowCpuLevel();
                }
                else
                {
                    ShowStageSelect();
                }
            });
            _characterSelect.Cancelled += () =>
            {
                // ネットワーク対戦のキャラクター選択の「戻る」は、ネットワーク対戦のメニューが受け持つ。
                // メインメニューへ戻るときも、入ってきたときと同じ斜めの札（「MAIN MENU」、水色、逆向き。2026-11-07）。
                bool singlePage = _mode == PlayMode.Single || _mode == PlayMode.TimeAttack;
                if (_characterSelect.Mode == CharacterSelectScreen.SelectMode.Single && singlePage && UsesPage(_singleMenu))
                {
                    // SINGLE の下のページから来たときは、そのページの VS CPU ／ TIME ATTACK へ戻る（docs/23 T10-2）。
                    string key = _mode == PlayMode.TimeAttack ? SubMenuScreen.TimeAttack : SubMenuScreen.VsCpu;
                    Go(TransitionKind.SlantCascade, -1, null, () => ShowPage(_singleMenu, key), SingleLabel);
                }
                else if (_characterSelect.Mode == CharacterSelectScreen.SelectMode.Single)
                {
                    Go(TransitionKind.SlantCascade, -1, null, () => ShowMain(singlePage ? _single : _training), MainMenuLabel);
                }
                else if (_characterSelect.Mode == CharacterSelectScreen.SelectMode.Local)
                {
                    Go(TransitionKind.SlantCascade, -1, null, () => ShowMain(_local), MainMenuLabel);
                }
            };
            // カーソルのあるステージをメニューの背景に映す（ユーザーの要望、2026-10-19）。
            _stageSelect.HighlightedStageChanged += stage => _flow?.PreviewStage(stage);
            _stageSelect.Confirmed += stage => Run(flow =>
            {
                // ネットワーク対戦のステージ選択は、ネットワーク対戦のメニューが受け持つ。
                if (_stageSelect.NetworkMode)
                {
                    return;
                }
                switch (_mode)
                {
                    case PlayMode.Local:
                        flow.StartLocal(stage, _localPlayers, _localTimed);
                        break;
                    case PlayMode.Single:
                        flow.StartLocal(stage, SinglePlayers(PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0)), true, single: true);
                        break;
                    case PlayMode.TimeAttack:
                        flow.StartLocal(stage, TimeAttackPlayers(PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0)), false,
                            timeAttack: true);
                        break;
                    default:
                        flow.StartTraining(stage);
                        break;
                }
            });
            _stageSelect.Cancelled += () =>
            {
                if (_stageSelect.NetworkMode)
                {
                    return;
                }
                Go(TransitionKind.Gust, -1, null, () =>
                {
                    switch (_mode)
                    {
                        case PlayMode.Local:
                            ShowLocalJoin(false);
                            break;
                        case PlayMode.Single:
                            ShowCpuLevel();
                            break;
                        default:
                            ShowCharacterSelect();
                            break;
                    }
                });
            };
            _quit.Clicked.AddListener(() => ConfirmQuit(() => ShowMain(_quit)));
            foreach (MenuOption item in new[] { _single, _local, _network, _training, _options, _quit })
            {
                item.Cancelled += () => Go(TransitionKind.Gust, -1, null, ShowTitle);
            }
        }

        private void Start()
        {
            _flow = FindFirstObjectByType<GameFlow>();
            if (_flow == null)
            {
                Debug.LogWarning($"{name}: GameFlow がありません（App のシーンから始めてください）。項目を選んでも画面は移りません", this);
            }
            bool selectReturn = _flow != null && _flow.ConsumeLocalSelectReturn();
            bool replaysReturn = _flow != null && _flow.ConsumeReplaysReturn();
            bool tutorialReturn = _flow != null && _flow.ConsumeTutorialReturn();
            if (Online != null && Online.IsConnected)
            {
                // つながったまま試合から戻った（ネットワーク対戦のメニューが、今の段階の画面を出す）。
                HideAll();
                _flow?.MarkTitlePassed();
                Online.Open();
            }
            else if (replaysReturn && _replays != null && _singleMenu != null)
            {
                // リプレイの再生から戻った: 一覧の、見ていたリプレイの行へ（docs/23 T10-10）。
                _flow.MarkTitlePassed();
                HideAll();
                _replays.Show(_flow.ReplayPath);
            }
            else if (tutorialReturn && UsesPage(_singleMenu))
            {
                // チュートリアルから戻った: SINGLE の下のページへ（終えていれば VS CPU、まだなら TUTORIAL を選んで。docs/23 T10-19）。
                _flow.MarkTitlePassed();
                ShowPage(_singleMenu, SingleFocus());
            }
            else if (selectReturn && _flow.LocalTimeAttack)
            {
                // タイムアタックの結果の「キャラクター選択へ」（docs/23 T10-8）。
                _flow.MarkTitlePassed();
                _mode = PlayMode.TimeAttack;
                ShowCharacterSelect();
            }
            else if (selectReturn && _flow.LocalSingle)
            {
                // シングルモードの結果の「キャラクター選択へ」（docs/16 T7-2）。
                _flow.MarkTitlePassed();
                _mode = PlayMode.Single;
                ShowCharacterSelect();
            }
            else if (selectReturn)
            {
                // ローカル対戦の結果の「キャラクター選択へ」（同じ人とキャラクターで。docs/15 T6-8）。
                _flow.MarkTitlePassed();
                _mode = PlayMode.Local;
                HideAll();
                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
                _characterSelect.SetAccent(ModeAccent);
                _characterSelect.ShowLocal(_flow.LocalPlayers, _flow.LocalTimed);
            }
            else if (_flow != null && _flow.TitlePassed)
            {
                ShowMain();
            }
            else
            {
                ShowTitle();
            }
            _started = true;
        }

        private void OnDestroy()
        {
            _anyButton?.Dispose();
            _anyButton = null;
        }

        private void Update()
        {
            if (_selectAtFrame >= 0 && Time.frameCount >= _selectAtFrame)
            {
                _selectAtFrame = -1;
                SelectFirst();
            }
        }

        private void LateUpdate()
        {
            RefreshWorld();
        }

        /// <summary>
        /// 今の画面に合わせて、後ろのステージの色（タイトルとステージ選択は本当の色、ほかは画面の色 1 色）と、主役を出すかを決める（docs/15 6.84。
        /// 撮影の道具も呼ぶ）。
        /// </summary>
        public void RefreshWorld()
        {
            // 切り替えの幕が画面を覆うまでは、前の画面の見え方のまま（次の画面の主役と色を先に見せない。立っていた主役も、覆われるまで立たせておく）。
            bool covering = _transition != null && _transition.Covering;
            if (_hero != null)
            {
                _hero.Veiled = covering && !_heroStood;
            }
            if (covering)
            {
                return;
            }
            bool hero = ShowingMain || ShowingCpuLevel || Showing(_singleMenu) || Showing(_networkMenu) || (Online != null && Online.ShowingConnect);
            if (!hero && _hero != null)
            {
                _hero.Hide();
            }
            _heroStood = _hero != null && _hero.Showing;
            if (_grade != null)
            {
                bool natural = ShowingTitle || ShowingStageSelect;
                _grade.Set(WorldAccent(), natural ? 0f : 1f);
            }
        }

        private static bool Showing(Component page) => page != null && page.gameObject.activeSelf;

        // 今の画面の色。
        private Color WorldAccent()
        {
            if (ShowingMain)
            {
                MainMenuBackdrop backdrop = _main.GetComponent<MainMenuBackdrop>();
                return backdrop != null ? backdrop.Accent : MenuAccents.Default;
            }
            if (ShowingCharacterSelect)
            {
                return _characterSelect.Accent;
            }
            if (ShowingCpuLevel || Showing(_singleMenu) || (Showing(_replays) && !_replaysFromShare))
            {
                return MenuAccents.Single;
            }
            if (Showing(_optionsScreen) || Showing(_soundTest) || (Showing(_itemSelect) && _itemsFromOptions))
            {
                return MenuAccents.Options;
            }
            return MenuAccents.Network;
        }

        /// <summary>タイトルを出す（どれかのキー・ボタンでメインメニューへ）。ロゴの演出を始めからする。</summary>
        public void ShowTitle()
        {
            ShowTitle(true);
        }

        /// <summary>タイトルロゴ（テスト用）。</summary>
        public TitleLogo TitleLogo => _titleLogo;

        /// <summary>タイトルの舞台（テスト用）。</summary>
        public TitleStage TitleStage => _titleStage;

        // replayLogo: ロゴの演出を始めからするか（終了の確認を閉じて戻ったときは、タイトルが出たままなのでしない）。
        // ゲームを始めて最初のタイトルだけ、曲の前奏に合わせた長い演出にする（docs/15 6.80）。
        private void ShowTitle(bool replayLogo)
        {
            HideAll();
            _title.SetActive(true);
            if (replayLogo && _titleStage != null)
            {
                if (_flow == null || !_flow.TitlePassed)
                {
                    _titleStage.PlayOpening();
                }
                else
                {
                    _titleStage.PlayShort();
                }
            }
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
            _anyButton?.Dispose();
            _anyButton = InputSystem.onAnyButtonPress.CallOnce(OnTitleButton);
        }

        // タイトルで押したボタン: Esc なら終了の確認（いいえでタイトルへ戻る）、ほかはメインメニューへ。
        private void OnTitleButton(InputControl control)
        {
            if (control is KeyControl key && key.keyCode == Key.Escape)
            {
                _anyButton?.Dispose();
                _anyButton = null;
                ConfirmQuit(() => ShowTitle(false));
                return;
            }
            ContinueFromTitle();
        }

        // ゲームを終了する前の確認。いいえ・戻るなら onCancel へ。
        private void ConfirmQuit(System.Action onCancel)
        {
            _quitDialog.Show(ConfirmDialog.QuitEnglish, ConfirmDialog.QuitJapanese, () => Run(flow => flow.QuitGame()), onCancel);
        }

        /// <summary>タイトルからメインメニューへ（テスト用にも公開）。</summary>
        public void ContinueFromTitle()
        {
            _anyButton?.Dispose();
            _anyButton = null;
            UiSounds.Find().Play(SoundId.UiTitleStart);
            Go(TransitionKind.SkyDive, 1, null, () => ShowMain());
        }

        // 画面の切り替えの見出し（キャラクター選択へ入るときの、斜めの札の文字）。
        private const string CharacterSelectLabel = "CHARACTER SELECT";
        private const string MainMenuLabel = "MAIN MENU";
        private const string SingleLabel = "SINGLE";

        /// <summary>SINGLE の下のページ（なければ null）。</summary>
        public SubMenuScreen SingleMenu => _singleMenu;

        /// <summary>NETWORK の下のページ（なければ null）。</summary>
        public SubMenuScreen NetworkMenu => _networkMenu;

        /// <summary>SINGLE・NETWORK の下のページを出しているか（テスト用）。</summary>
        public bool ShowingSingleMenu => _singleMenu != null && _singleMenu.IsShowing;
        public bool ShowingNetworkMenu => _networkMenu != null && _networkMenu.IsShowing;

        /// <summary>リプレイの一覧（なければ null）。</summary>
        public ReplayListScreen Replays => _replays;

        /// <summary>自分の戦績の画面（docs/23 T10-15。なければ null）。</summary>
        public ProfileScreen Profile => _profile;

        /// <summary>日替わりのミッションとショップ（なければ null）。</summary>
        public MissionShopScreen Shop => _shop;

        /// <summary>ネットワークのランキング（docs/23 T10-25。なければ null）。</summary>
        public RankingScreen Ranking => _ranking;

        // 下のページを出すか（項目が 2 つ以上あるときだけ。1 つならメインメニューの項目からその項目へ直接進む）。
        private static bool UsesPage(SubMenuScreen page) => page != null && page.Count > 1;

        // 下のページを出す（focus の鍵の項目を選ぶ。なければ最初の項目）。
        private void ShowPage(SubMenuScreen page, string focus)
        {
            HideAll();
            _flow?.MarkTitlePassed();
            page.Show(focus);
        }

        // SINGLE の下のページを開いたときに選んでおく項目: チュートリアルをまだ終えていなければ TUTORIAL、終えていれば VS CPU（docs/23 T10-19）。
        private string SingleFocus()
        {
            if (_singleMenu == null)
            {
                return null;
            }
            if (!Airerage.Runtime.Tutorial.TutorialRecord.Completed && _singleMenu.Has(SubMenuScreen.Tutorial))
            {
                return SubMenuScreen.Tutorial;
            }
            return _singleMenu.Has(SubMenuScreen.VsCpu) ? SubMenuScreen.VsCpu : null;
        }

        // SINGLE の下のページの項目を決めた。
        private void ChooseSingle(string key)
        {
            switch (key)
            {
                case SubMenuScreen.Tutorial:
                    Run(flow => flow.StartTutorial());
                    break;
                case SubMenuScreen.VsCpu:
                    StartVsCpu(_singleMenu.Option(key));
                    break;
                case SubMenuScreen.TimeAttack:
                    StartTimeAttack(_singleMenu.Option(key));
                    break;
                case SubMenuScreen.Replays when _replays != null:
                    Go(TransitionKind.Gust, 1, _singleMenu.Option(key), () =>
                    {
                        HideAll();
                        _flow?.MarkTitlePassed();
                        _replays.Show();
                    });
                    break;
                default:
                    Debug.LogError($"{name}: SINGLE の下の項目 {key} の行き先がありません", this);
                    break;
            }
        }

        // NETWORK の下のページの項目を決めた。
        private void ChooseNetwork(string key)
        {
            switch (key)
            {
                case SubMenuScreen.OnlineMatch:
                    OpenOnline(_networkMenu.Option(key));
                    break;
                case SubMenuScreen.QuickMatch when RoomList != null:
                case SubMenuScreen.RoomList when RoomList != null:
                    Go(TransitionKind.Gust, 1, _networkMenu.Option(key), () =>
                    {
                        HideAll();
                        _flow?.MarkTitlePassed();
                        RoomList.Open(key == SubMenuScreen.QuickMatch);
                    });
                    break;
                case SubMenuScreen.ReplayShare when ReplayShare != null:
                    Go(TransitionKind.Gust, 1, _networkMenu.Option(key), () =>
                    {
                        HideAll();
                        _flow?.MarkTitlePassed();
                        ReplayShare.Open();
                    });
                    break;
                case SubMenuScreen.Profile when _profile != null:
                    Go(TransitionKind.Gust, 1, _networkMenu.Option(key), () =>
                    {
                        HideAll();
                        _flow?.MarkTitlePassed();
                        _profile.Show();
                    });
                    break;
                case SubMenuScreen.Shop when _shop != null:
                    Go(TransitionKind.Gust, 1, _networkMenu.Option(key), () =>
                    {
                        HideAll();
                        _flow?.MarkTitlePassed();
                        _shop.Show();
                    });
                    break;
                case SubMenuScreen.Ranking when _ranking != null:
                    Go(TransitionKind.Gust, 1, _networkMenu.Option(key), () =>
                    {
                        HideAll();
                        _flow?.MarkTitlePassed();
                        _ranking.Show();
                    });
                    break;
                default:
                    Debug.LogError($"{name}: NETWORK の下の項目 {key} の行き先がありません", this);
                    break;
            }
        }

        // CPU との対戦（シングルモード）を始める: キャラクター選択へ。origin は決定した項目。
        private void StartVsCpu(MenuOption origin)
        {
            Go(TransitionKind.SlantCascade, 1, origin, () =>
            {
                _mode = PlayMode.Single;
                ShowCharacterSelect();
            }, CharacterSelectLabel);
        }

        // タイムアタック（docs/23 T10-8）を始める: キャラクター選択へ。origin は決定した項目。
        private void StartTimeAttack(MenuOption origin)
        {
            Go(TransitionKind.SlantCascade, 1, origin, () =>
            {
                _mode = PlayMode.TimeAttack;
                ShowCharacterSelect();
            }, CharacterSelectLabel);
        }

        // ネットワーク対戦のメニュー（参加コード・LAN）を開く。origin は決定した項目。
        private void OpenOnline(MenuOption origin)
        {
            if (Online != null)
            {
                Go(TransitionKind.Gust, 1, origin, () =>
                {
                    HideAll();
                    Online.ReturnKey = SubMenuScreen.OnlineMatch;
                    Online.Open();
                });
            }
            else
            {
                Run(flow => flow.StartOnline());
            }
        }

        /// <summary>画面の切り替えの演出（なければ null）。</summary>
        public ScreenTransition Transition => _transition;

        // swap（画面を入れ替える処理）を、kind の演出つきで行う（演出がなければすぐ）。origin は決定した項目。
        private void Go(TransitionKind kind, int direction, MenuOption origin, Action swap, string label = null)
        {
            if (_transition != null)
            {
                _transition.Run(kind, direction, origin != null ? (RectTransform)origin.transform : null, swap, label);
            }
            else
            {
                swap();
            }
        }

        // メインメニューを出す（focus の項目、なければ使える最初の項目を選ぶ）。
        private void ShowMain(MenuOption focus = null)
        {
            HideAll();
            _main.SetActive(true);
            _flow?.MarkTitlePassed();
            _focus = focus;
            // タイトルを抜けたボタン（Enter や A）で、そのまま最初の項目まで決まらないよう、項目を選ぶのは次のフレーム。
            _selectAtFrame = Time.frameCount + 1;
        }

        // 今のモード（ステージ選択の後に始めるもの）のイメージカラー。キャラクター選択・ステージ選択の文字をこの色にする（2026-11-08）。
        private Color ModeAccent
        {
            get
            {
                switch (_mode)
                {
                    case PlayMode.Local:
                        return _local.Accent;
                    case PlayMode.Single:
                    case PlayMode.TimeAttack:
                        return _single.Accent;
                    default:
                        return _training.Accent;
                }
            }
        }

        private void ShowCharacterSelect()
        {
            HideAll();
            _characterSelect.SetAccent(ModeAccent);
            _characterSelect.ShowSingle(PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0));
        }

        private IOnlineMenu Online => _online as IOnlineMenu;

        /// <summary>リプレイの共有の画面（なければ null。docs/23 T10-12）。</summary>
        public IReplayShareMenu ReplayShare => _replayShare as IReplayShareMenu;

        /// <summary>公開の部屋の一覧と QUICK MATCH の画面（なければ null。docs/23 T10-24）。</summary>
        public IRoomListMenu RoomList => _roomList as IRoomListMenu;

        /// <summary>
        /// ネットワーク対戦のメニューから、メインメニューの NETWORK へ戻る。ほかの画面から戻るときと同じ逆向きの風で切り替える（hideOnline は
        /// 入れ替えの瞬間にネットワーク対戦の画面を隠す処理。切り替えの前に隠すと、出ていく画面の写しが作れない。2026-11-08 の指摘）。
        /// </summary>
        public void ShowMainFromOnline(Action hideOnline = null)
        {
            Go(TransitionKind.Gust, -1, null, () =>
            {
                hideOnline?.Invoke();
                if (UsesPage(_networkMenu))
                {
                    // NETWORK の下のページから来たので、そのページの入ってきた項目（ONLINE MATCH・QUICK MATCH・ROOM LIST）へ戻る
                    // （docs/23 T10-2・T10-24）。
                    string key = Online != null && !string.IsNullOrEmpty(Online.ReturnKey) && _networkMenu.Has(Online.ReturnKey)
                        ? Online.ReturnKey
                        : SubMenuScreen.OnlineMatch;
                    ShowPage(_networkMenu, key);
                }
                else
                {
                    ShowMain(_network);
                }
            });
        }

        /// <summary>ほかの画面（ネットワーク対戦のメニュー）が使う前に、メニューの画面を全部隠す。</summary>
        public void HideMenus()
        {
            HideAll();
        }

        private void ShowLocalJoin(bool reset)
        {
            HideAll();
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
            _characterSelect.SetAccent(ModeAccent);
            _characterSelect.ShowLocal(reset);
        }

        private void ShowCpuLevel()
        {
            HideAll();
            _cpuLevel.Show();
        }

        /// <summary>
        /// シングルモードの参加者（docs/16 T7-2）: 自分（キーボード＋マウスとすべてのゲームパッド。キャラクター character）と CPU 3 体
        /// （今の強さ。キャラクターはランダムで、なるべく自分とも互いとも違うもの）。
        /// </summary>
        public List<LocalPlayerSetup> SinglePlayers(int character)
        {
            List<LocalPlayerSetup> players = TimeAttackPlayers(character);
            int count = Math.Max(1, _characterSelect.Count);
            var pool = new List<int>();
            for (int i = 0; i < count; i++)
            {
                if (i != character)
                {
                    pool.Add(i);
                }
            }
            for (int k = 0; k < 3; k++)
            {
                if (pool.Count == 0)
                {
                    pool.Add(UnityEngine.Random.Range(0, count));
                }
                int pick = UnityEngine.Random.Range(0, pool.Count);
                players.Add(LocalPlayerSetup.Cpu(pool[pick], _level));
                pool.RemoveAt(pick);
            }
            return players;
        }

        /// <summary>
        /// タイムアタックの参加者（docs/23 T10-8。シングルモードの自分と同じ）: 自分だけ（キーボード＋マウスとすべてのゲームパッド。キャラクター
        /// character）。
        /// </summary>
        public List<LocalPlayerSetup> TimeAttackPlayers(int character)
        {
            var devices = new List<InputDevice>();
            if (Keyboard.current != null)
            {
                devices.Add(Keyboard.current);
            }
            if (Mouse.current != null)
            {
                devices.Add(Mouse.current);
            }
            devices.AddRange(Gamepad.all);
            // 衣装の色違いは、キャラクター選択で決めてプロフィールに残した色（V-14）。
            return new List<LocalPlayerSetup>
            {
                new LocalPlayerSetup(devices.ToArray(), "KEYBOARD / GAMEPAD", character) { Palette = _characterSelect.SavedPaletteOf(character) },
            };
        }

        private void ShowStageSelect()
        {
            HideAll();
            _stageSelect.SetAccent(ModeAccent);
            // タイムアタックは、説明の下に選んだキャラクターの自己ベスト（docs/23 T10-8）。
            _stageSelect.SetStageNote(_mode == PlayMode.TimeAttack ? TimeAttackNote : (Func<StageDefinition, string>)null);
            _stageSelect.Show();
        }

        // ステージ stage の、今のキャラクターのタイムアタックの自己ベストの文。
        private string TimeAttackNote(StageDefinition stage)
        {
            if (stage == null)
            {
                return string.Empty;
            }
            CharacterConfigAsset character = _characterSelect.CharacterAt(PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0));
            // カーソルを動かすたびに読む（小さなファイル。試合の後に更新した記録をそのまま出す）。
            Airerage.Runtime.Profile.PlayerProfile profile = Airerage.Runtime.Profile.ProfileStore.Default.Load();
            Airerage.Runtime.Profile.TimeAttackRecord best = character != null ? profile.BestTime(stage.SceneName, character.name) : null;
            string time = best != null ? Airerage.Runtime.Profile.TimeAttackRecord.Format(best.Ticks) : "-:--.--";
            return Airerage.Runtime.Settings.Loc.T($"BEST  {time}", $"自己ベスト  {time}");
        }

        private void HideAll()
        {
            _title.SetActive(false);
            _main.SetActive(false);
            _characterSelect.Hide();
            _stageSelect.Hide();
            _cpuLevel.Hide();
            _optionsScreen.Hide();
            _quitDialog.Hide();
            if (_singleMenu != null)
            {
                _singleMenu.Hide();
            }
            if (_networkMenu != null)
            {
                _networkMenu.Hide();
            }
            if (_replays != null)
            {
                _replays.Hide();
            }
            if (_profile != null)
            {
                _profile.Hide();
            }
            if (_shop != null)
            {
                _shop.Hide();
            }
            if (_ranking != null)
            {
                _ranking.Hide();
            }
            if (_soundTest != null)
            {
                _soundTest.Hide();
            }
            _replaysFromShare = false;
            if (ReplayShare != null && ReplayShare.IsShowing)
            {
                ReplayShare.Close();
            }
            if (RoomList != null && RoomList.IsShowing)
            {
                RoomList.Close();
            }
            if (_itemSelect != null && _itemsFromOptions)
            {
                _itemSelect.Hide();
            }
            _selectAtFrame = -1;
        }

        private void SelectFirst()
        {
            MenuOption first = _focus != null && _focus.Button.interactable
                ? _focus
                : Array.Find(new[] { _single, _local, _network, _training, _options, _quit }, item => item.Button.interactable);
            _focus = null;
            if (first != null)
            {
                first.SelectQuietly();
            }
        }

        private void Run(Action<GameFlow> action)
        {
            if (_flow == null || _flow.IsLoading)
            {
                return;
            }
            action(_flow);
        }
    }
}
