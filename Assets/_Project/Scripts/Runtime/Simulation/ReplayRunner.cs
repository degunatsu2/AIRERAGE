using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Replay;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// リプレイの再生（docs/23_quality_up_plan.md T10-10。V-4）。記録の始めの設定（ReplaySetup）でワールドを作り、記録の入力を流す
    /// （Core の MatchPlayback）。試合の表示は今までの試合の部品をそのまま使う（ISimulationFeed）。記録は増やさない。
    /// - 操作（ほかのゲームのリプレイを参考にした。docs/23 6.10）: 再生と一時停止、±5 秒、撃破の印へ飛ぶ、コマ送りと戻し、速さ（×0.25〜×4）、
    ///   カメラ（ステージ全体 ／ 1 人を追う。ReplayCamera）、切り抜きの始めと終わりと保存（MatchRecording.Clip）、表示を隠す。
    ///   画面の下のタイムライン（ReplayHud）をクリック・ドラッグしても飛べる。
    /// - 遠くへ飛ぶときは、1 フレームで止まらないようにフレームごとに少しずつ進める。別のワールドで記録を先に読み（ReplayTimelineScan）、
    ///   撃破の印を集めて、見ている再生の先のキーフレームを作る（まだ見ていない所へもすぐ飛べる）。
    /// - チェックサムが合わなければ（別の版の記録など）、ずれた位置を知らせる（違う試合を黙って見せない）。
    /// - 抜けるとリプレイの一覧へ戻る（GameFlow.ShowMenu がリプレイの一覧から始める）。
    /// 表示だけで、記録もプロフィールも書き換えない（保存は自分で選んだときだけ、Saved に新しいファイルを足す）。
    /// </summary>
    public sealed class ReplayRunner : MonoBehaviour, ISimulationFeed, IMatchControls, IPauseTarget, ILocalAimSource, IReplayFeed
    {
        /// <summary>表示できる人数（記録できる人数と同じ）。</summary>
        public const int MaxPlayers = MatchRecording.MaxPlayers;

        /// <summary>見ている再生のキーフレームの間隔（2 秒。戻るときに進め直すのは最大でこの分）。</summary>
        public const int KeyframeInterval = 120;

        /// <summary>選べる再生の速さ（↑↓で切り替える）。</summary>
        public static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f, 4f };

        // 1 フレームで進める最大のティック数（×4 で 30 fps でも追いつく）。
        private const int MaxTicksPerFrame = 16;

        // カメラの追う人を直接選ぶキー（0 はステージ全体、1〜8 は P1〜P8）。
        private static readonly Key[] FollowKeys =
        {
            Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8,
        };

        // 先読みと遠くへ飛ぶ処理を、何ティックごとに時間を確かめながら進めるか。
        private const int BudgetChunk = 20;

        [Tooltip("キャラクターの一覧（記録のキャラクターのアセットの名前で探す）")]
        [SerializeField] private CharacterRoster _roster;
        [Tooltip("地形として読み込むコライダーの層")]
        [SerializeField] private LayerMask _terrainMask = 1;
        [Tooltip("プレイヤーごとの表示（8 人分。番号の順）")]
        [SerializeField] private CharacterView[] _characterViews = new CharacterView[0];
        [SerializeField] private WireView[] _wireViews = new WireView[0];
        [Tooltip("プレイヤーごとの色（P1〜P8）")]
        [SerializeField] private Color[] _playerColors = new Color[0];
        [Tooltip("←→・LB RB で飛ぶ秒数【仮】")]
        [SerializeField] private int _jumpSeconds = 5;
        [Tooltip("遠くへ飛ぶときに 1 フレームで使う時間（ミリ秒）【仮】")]
        [SerializeField] private float _seekBudgetMs = 8f;
        [Tooltip("先読みに 1 フレームで使う時間（ミリ秒）【仮】")]
        [SerializeField] private float _scanBudgetMs = 3f;
        [Tooltip("コマ送りのキーを押し続けたときに、くり返し始めるまでの秒数と、くり返しの間隔【仮】")]
        [SerializeField] private Vector2 _stepRepeat = new Vector2(0.35f, 1f / 15f);
        [Tooltip("読めなかったときに、知らせてから一覧へ戻るまでの秒数")]
        [SerializeField] private float _failReturnSeconds = 2.5f;

        private JackpotPickupWatch _jackpotWatch = new JackpotPickupWatch();
        private readonly Stopwatch _budget = new Stopwatch();
        private GameFlow _flow;
        private ReplayStore _store;
        private Airerage.Runtime.UI.ResultsMenu _results;
        private GameAudio _audio;
        private MatchRecording _recording;
        private ReplaySetup _setup;
        private SimWorld _world;
        private MatchPlayback _playback;
        private ReplayTimelineScan _scan;
        private CharacterState[] _previous = new CharacterState[0];
        private CharacterConfigAsset[] _characters = new CharacterConfigAsset[0];
        // 衣装の色違い（V-14。記録に色は入れていないので いつもの色から。同じキャラクターの人は見分けがつくように後ろの人を替える）。
        private int[] _palettes = new int[0];
        private string _path;
        private string _title = string.Empty;
        private string _failure;
        private float _failedAt;
        private bool _sameBuild = true;
        private bool _paused;
        private int _speedIndex = 2;
        private int _seekTarget = -1;
        private int _clipIn = -1;
        private int _clipOut = -1;
        private int _follow = -1;
        private bool _hudHidden;
        private string _message = string.Empty;
        private float _messageTime = -100f;
        private float _accumulator;
        private bool _inputBlocked;
        private int _stepHeld;
        private float _stepRepeatAt;

        /// <summary>1 ティック進めるたびと、飛んだ後に通知する（ISimulationFeed）。</summary>
        public event Action Ticked;

        /// <summary>
        /// 再生するファイル（App から始めたときは GameFlow.ReplayPath。テストやシーンを直接再生したときに使う。Awake の前に入れる）。
        /// </summary>
        public static string FileOverride { get; set; }

        /// <summary>保存する所（初めは ReplayStore.Default。テストで一時的なフォルダにする）。</summary>
        public ReplayStore Store
        {
            get => _store ?? (_store = ReplayStore.Default);
            set => _store = value;
        }

        /// <summary>読めずに一覧へ戻るときの理由（読めていれば null）。</summary>
        public string Failure => _failure;

        public SimWorld World => _world;

        public MatchPlayback Playback => _playback;

        public ReplayTimelineScan Scan => _scan;

        public ReplaySetup Setup => _setup;

        /// <summary>再生しているファイル。</summary>
        public string FilePath => _path;

        // ---- IReplayFeed ----

        public int Position => _playback != null ? _playback.Position : 0;
        public int Length => _recording != null ? _recording.TickCount : 0;
        public int ViewStart => _recording != null ? _recording.ViewStart : 0;
        public bool Paused => _paused;
        public float Speed => Speeds[_speedIndex];
        public bool Seeking => _seekTarget >= 0;
        public int ClipIn => _clipIn;
        public int ClipOut => _clipOut;
        public int FollowTarget => _follow;
        public IReadOnlyList<ReplayMark> Marks => _scan != null ? _scan.Marks : (IReadOnlyList<ReplayMark>)Array.Empty<ReplayMark>();
        public float ScanProgress => _scan != null ? _scan.Progress : 0f;
        public bool SameBuild => _sameBuild;
        public bool HudHidden => _hudHidden;
        public string Title => _title;
        public string Message => _message;
        public float MessageTime => _messageTime;
        public bool ControlsActive => _world != null && !_inputBlocked && (_results == null || !_results.IsOpen);

        public int DivergedAt
        {
            get
            {
                int scan = _scan != null ? _scan.DivergedAt : -1;
                int view = _playback != null ? _playback.DivergedAt : -1;
                return scan < 0 ? view : view < 0 ? scan : Math.Min(scan, view);
            }
        }

        // ---- IPauseTarget ----

        /// <summary>一時停止のメニューの止め具合（0 で止める）。再生の速さとは別。</summary>
        public float SpeedScale { get; set; } = 1f;

        bool IPauseTarget.CanResetPosition => false;

        void IPauseTarget.ResetPlayer()
        {
        }

        public bool InputBlocked
        {
            get => _inputBlocked;
            set => _inputBlocked = value;
        }

        // ---- ISimulationFeed ----

        public int CharacterCount => _world == null ? 0 : _world.CharacterCount;
        int ISimulationFeed.LocalCharacter => -1;
        public CharacterState GetState(int index) => _world.GetState(index);
        CharacterConfig ISimulationFeed.GetConfig(int index) => _world.GetConfig(index);
        public CharacterConfigAsset CharacterOf(int index) => index >= 0 && index < _characters.Length ? _characters[index] : null;
        public int CurrentTick => _world == null ? 0 : _world.Tick;
        MatchRules ISimulationFeed.Rules => _world?.Rules;
        MatchState ISimulationFeed.Match => _world != null ? _world.Match : MatchState.None;
        CoinField ISimulationFeed.Coins => _world?.Coins.Field;
        WorldObjects ISimulationFeed.Objects => _world?.Objects;
        IReadOnlyList<StagePlatform> ISimulationFeed.Platforms => _world?.Platforms;
        IReadOnlyList<StageTrap> ISimulationFeed.Traps => _world?.Traps;
        StageState ISimulationFeed.Stage => _world?.Stage;
        IReadOnlyList<StageZone> ISimulationFeed.Zones => _world?.Zones;
        IReadOnlyList<StageZone> ISimulationFeed.ActiveZones => _world?.ActiveZones;
        bool ISimulationFeed.TryGetClone(int index, out CharacterState clone) => SimWorldFeed.TryGetClone(_world, index, out clone);

        PlayerStats ISimulationFeed.StatsOf(int index) => SimWorldFeed.StatsOf(_world, index);
        IReadOnlyList<CoinSpawnPoint> ISimulationFeed.CoinSpawns => _world != null ? _world.CoinSpawns : (IReadOnlyList<CoinSpawnPoint>)Array.Empty<CoinSpawnPoint>();
        IReadOnlyList<BankSpot> ISimulationFeed.BankSpots => _world != null ? _world.BankSpots : (IReadOnlyList<BankSpot>)Array.Empty<BankSpot>();

        /// <summary>表示用の名前（ネットワーク対戦はプレイヤーネーム、ほかは P1・CPU2 など）。</summary>
        CharacterView ISimulationFeed.ViewOf(int index) => index >= 0 && index < _characterViews.Length ? _characterViews[index] : null;

        public string LabelOf(int index)
        {
            if (_setup == null || index < 0 || index >= _setup.PlayerCount)
            {
                return SlotLabels.Player(index);
            }
            if (_setup.Mode == ReplaySetup.Modes.Online)
            {
                string name = _setup.NameOf(index);
                return string.IsNullOrEmpty(name) ? SlotLabels.Player(index) : name;
            }
            return _setup.IsCpu(index) ? SlotLabels.Cpu(index) : SlotLabels.Player(index);
        }

        // チーム対戦ならチームの色（T9-6）。
        public Color ColorOf(int index)
        {
            Color player = index >= 0 && index < _playerColors.Length ? TeamColors.Player(index, _playerColors[index]) : Color.white;
            return _world != null && index >= 0 && index < _world.CharacterCount ? TeamColors.ForCharacter(_world.GetState(index), player) : player;
        }

        // ---- ILocalAimSource（照準は出さない。地形と範囲だけ） ----

        bool ILocalAimSource.TryPeekAim(int index, out System.Numerics.Vector2 aim)
        {
            aim = default;
            return false;
        }

        bool ILocalAimSource.TryGetTargetCursor(int index, out System.Numerics.Vector2 cursor)
        {
            cursor = default;
            return false;
        }

        Airerage.Core.Physics.ICollisionQuery ILocalAimSource.Collision => _world?.Collision;
        StageBounds? ILocalAimSource.Bounds => _world?.Bounds;

        // ---- IMatchControls（結果の画面: WATCH AGAIN と REPLAYS） ----

        public bool CanRestart => _world != null;

        /// <summary>見始めの位置から見直す。</summary>
        public void Restart()
        {
            if (_world == null)
            {
                return;
            }
            SeekTo(ViewStart);
            _paused = false;
        }

        bool IMatchControls.CanReturnToCharacterSelect => false;

        void IMatchControls.ReturnToCharacterSelect()
        {
        }

        bool IMatchControls.HasRoom => false;
        bool IMatchControls.CanBackToRoom => false;

        void IMatchControls.BackToRoom()
        {
        }

        bool IMatchControls.NewcomersWaiting => false;
        bool IMatchControls.TooFewPlayers => false;

        /// <summary>リプレイの一覧へ戻る（App から始めていなければ、再生を止める）。</summary>
        public void Quit()
        {
            if (_flow != null)
            {
                if (!_flow.IsLoading)
                {
                    _flow.ShowMenu();
                }
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Awake()
        {
            if (_roster == null || _roster.Count == 0)
            {
                Debug.LogError($"{name}: キャラクターの一覧が設定されていません", this);
                enabled = false;
                return;
            }
            if (_characterViews.Length < MaxPlayers || _wireViews.Length < MaxPlayers)
            {
                Debug.LogError($"{name}: キャラクター・ワイヤーの表示が {MaxPlayers} 人分ありません", this);
                enabled = false;
                return;
            }
            foreach (CharacterView view in _characterViews)
            {
                view.gameObject.SetActive(false);
            }
            foreach (WireView view in _wireViews)
            {
                view.gameObject.SetActive(false);
            }
            _flow = FindFirstObjectByType<GameFlow>();
            _path = !string.IsNullOrEmpty(FileOverride) ? FileOverride : _flow != null ? _flow.ReplayPath : null;
            if (string.IsNullOrEmpty(_path))
            {
                // シーンを直接再生したときは、いちばん新しい最近の試合。
                List<string> recent = Store.List(ReplayStore.RecentFolder);
                _path = recent.Count > 0 ? recent[0] : null;
            }
            if (string.IsNullOrEmpty(_path))
            {
                Fail(Loc.T("No replay to play.", "再生するリプレイがありません。"));
                return;
            }
            try
            {
                _recording = ReplayStore.Load(_path);
                _setup = ReplaySetup.FromJson(_recording.Setup);
            }
            catch (MatchRecordingException exception)
            {
                Fail(Loc.T("This replay cannot be played: ", "リプレイを再生できません: ") + exception.Message);
                return;
            }
            catch (FormatException exception)
            {
                Fail(Loc.T("The match settings cannot be read: ", "試合の設定を読み込めません: ") + exception.Message);
                return;
            }
            catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
            {
                Fail(Loc.T("The file cannot be read: ", "ファイルを読み込めません: ") + exception.Message);
                return;
            }
            string stageScene = _flow != null && _flow.TargetStage != null ? _flow.TargetStage.SceneName : null;
            if (stageScene != null && stageScene != _setup.StageScene)
            {
                Fail(Loc.T("Could not load the stage.", "ステージを読み込めませんでした。")
                    + $" ({_setup.StageScene} / {stageScene})");
                return;
            }
            var errors = new List<string>();
            MatchStage stage = MatchStage.FromScene(_terrainMask, errors);
            foreach (string error in errors)
            {
                Debug.LogError(error, this);
            }
            try
            {
                _world = MatchWorldFactory.Create(stage, _setup);
                _playback = new MatchPlayback(_recording, _world, KeyframeInterval);
                SimWorld scanWorld = MatchWorldFactory.Create(stage, _setup);
                _scan = new ReplayTimelineScan(new MatchPlayback(_recording, scanWorld, _recording.TickCount + 1), _playback);
            }
            catch (ArgumentException exception)
            {
                _world = null;
                Fail(Loc.T("This replay does not match the stage: ", "リプレイとステージの内容が一致しません: ") + exception.Message);
                return;
            }
            // ステージの危険を切った試合は、入れなかった危険の見た目と音も隠す（docs/23 6.5）。
            StageHazardVisibility.Apply(_setup.Match.StageHazards);
            _sameBuild = string.Equals(_recording.Build, BuildFingerprint.Value, StringComparison.Ordinal);
            int count = _world.CharacterCount;
            _characters = new CharacterConfigAsset[count];
            for (int p = 0; p < count; p++)
            {
                _characters[p] = FindCharacter(p);
            }
            var paletteNames = new string[count];
            for (int p = 0; p < count; p++)
            {
                paletteNames[p] = _characters[p] != null ? _characters[p].name : string.Empty;
            }
            _palettes = CharacterPalettes.Resolve(paletteNames, null);
            for (int p = 0; p < _characterViews.Length; p++)
            {
                _characterViews[p].gameObject.SetActive(p < count);
                _wireViews[p].gameObject.SetActive(p < count);
            }
            // ネットワーク対戦は記録した人を追う。ローカルの試合はステージ全体（遊んだときと同じ）。
            _follow = _setup.Mode == ReplaySetup.Modes.Online && _setup.Viewer >= 0 && _setup.Viewer < count ? _setup.Viewer : -1;
            _title = BuildTitle();
            if (_recording.ViewStart > 0)
            {
                // 切り抜いたリプレイは見始めの位置から（幕が閉じている間に進める）。
                _playback.SeekTo(_recording.ViewStart);
            }
            ResetPrevious();
        }

        private void Start()
        {
            _results = FindFirstObjectByType<Airerage.Runtime.UI.ResultsMenu>();
            _audio = FindFirstObjectByType<GameAudio>();
            if (_world != null)
            {
                Ticked?.Invoke();
            }
        }

        private void OnDestroy()
        {
            if (_audio != null)
            {
                _audio.EffectsMuted = false;
            }
        }

        // 記録のキャラクターのアセット（アセットの名前で探す。なければ番号）。
        private CharacterConfigAsset FindCharacter(int p)
        {
            string key = _setup.CharacterKeys != null && p < _setup.CharacterKeys.Length ? _setup.CharacterKeys[p] : null;
            if (!string.IsNullOrEmpty(key))
            {
                foreach (CharacterConfigAsset character in _roster.Characters)
                {
                    if (character != null && character.name == key)
                    {
                        return character;
                    }
                }
            }
            int id = _setup.CharacterIds != null && p < _setup.CharacterIds.Length ? _setup.CharacterIds[p] : 0;
            return _roster.Get(_roster.Clamp(id));
        }

        // 見出し: ステージの名前・モード・日時。
        private string BuildTitle()
        {
            StageDefinition stage = _flow != null ? _flow.FindStage(_setup.StageScene) : null;
            string stageName = stage != null ? (Loc.Japanese && !string.IsNullOrEmpty(stage.NameJa) ? stage.NameJa : stage.DisplayName) : _setup.StageScene;
            string date = string.Empty;
            if (DateTime.TryParse(_setup.Date, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime when))
            {
                date = when.ToLocalTime().ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
            }
            return $"{stageName}   {ModeName(_setup.Mode)}   {date}".Trim();
        }

        /// <summary>モードの表示の名前。</summary>
        public static string ModeName(string mode)
        {
            switch (mode)
            {
                case ReplaySetup.Modes.Single:
                    return "VS CPU";
                case ReplaySetup.Modes.TimeAttack:
                    return "TIME ATTACK";
                case ReplaySetup.Modes.Online:
                    return "NETWORK";
                default:
                    return "LOCAL";
            }
        }

        // 読めなかった: 理由を出して、少ししたら一覧へ戻る。
        private void Fail(string reason)
        {
            _failure = reason;
            _failedAt = Time.unscaledTime;
            ShowMessage(reason);
            Debug.LogError($"{name}: リプレイ {_path} を再生できません: {reason}", this);
        }

        private void ShowMessage(string message)
        {
            _message = message ?? string.Empty;
            _messageTime = Time.unscaledTime;
        }

        /// <summary>position（0〜Length）へ飛ぶ（フレームごとに少しずつ進める）。</summary>
        public void SeekTo(int position)
        {
            if (_playback == null)
            {
                return;
            }
            _seekTarget = Mathf.Clamp(position, 0, Length);
            _accumulator = 0f;
        }

        /// <summary>止める ／ 再生する（終わりで再生すると、見始めの位置から）。</summary>
        public void TogglePause()
        {
            if (_playback == null)
            {
                return;
            }
            if (_paused && _playback.IsAtEnd && _seekTarget < 0)
            {
                SeekTo(ViewStart);
                _paused = false;
                return;
            }
            _paused = !_paused;
        }

        /// <summary>速さを 1 段上げる（up）か下げる。</summary>
        public void ChangeSpeed(bool up)
        {
            _speedIndex = Mathf.Clamp(_speedIndex + (up ? 1 : -1), 0, Speeds.Length - 1);
            ShowMessage(SpeedLabel(Speed));
        }

        /// <summary>速さの表示（×0.25、×1 など）。</summary>
        public static string SpeedLabel(float speed)
        {
            return "×" + speed.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>止めて、1 ティック進める（forward）か戻す。</summary>
        public void StepFrame(bool forward)
        {
            if (_playback == null)
            {
                return;
            }
            _paused = true;
            int from = _seekTarget >= 0 ? _seekTarget : Position;
            SeekTo(from + (forward ? 1 : -1));
        }

        /// <summary>今の位置から seconds 秒（負なら前へ）飛ぶ。</summary>
        public void Jump(float seconds)
        {
            int from = _seekTarget >= 0 ? _seekTarget : Position;
            SeekTo(from + Mathf.RoundToInt(seconds * SimTime.TicksPerSecond));
        }

        /// <summary>次（forward）か前の撃破の印へ飛ぶ（印の少し前から。撃破の瞬間を見られるように）。</summary>
        public void JumpToMark(bool forward)
        {
            const int Lead = SimTime.TicksPerSecond * 2;
            int from = _seekTarget >= 0 ? _seekTarget : Position;
            int best = -1;
            IReadOnlyList<ReplayMark> marks = Marks;
            for (int i = 0; i < marks.Count; i++)
            {
                if (marks[i].Kind != ReplayMarkKind.Knockout)
                {
                    continue;
                }
                int at = Math.Max(0, marks[i].Position - Lead);
                if (forward ? at > from + 1 && (best < 0 || at < best) : at < from - SimTime.TicksPerSecond && at > best)
                {
                    best = at;
                }
            }
            if (best >= 0)
            {
                SeekTo(best);
            }
            else
            {
                ShowMessage(Loc.T(forward ? "No later KOs." : "No earlier KOs.",
                    forward ? "この先に撃破はありません。" : "この前に撃破はありません。"));
            }
        }

        /// <summary>カメラの追う人を次へ（ステージ全体 → P1 → …… → ステージ全体）。</summary>
        public void CycleCamera()
        {
            int count = CharacterCount;
            _follow = _follow + 1 >= count ? -1 : _follow + 1;
            ShowMessage(_follow < 0 ? Loc.T("CAMERA: WHOLE STAGE", "カメラ: ステージ全体") : Loc.T("CAMERA: ", "カメラ: ") + LabelOf(_follow));
        }

        /// <summary>カメラの追う人を決める（-1 はステージ全体）。</summary>
        public void Follow(int player)
        {
            if (player < CharacterCount)
            {
                _follow = Math.Max(-1, player);
            }
        }

        /// <summary>切り抜きの始め（start）か終わりを今の位置にする。</summary>
        public void MarkClip(bool start)
        {
            int at = _seekTarget >= 0 ? _seekTarget : Position;
            if (start)
            {
                _clipIn = Math.Min(at, Length - 1);
                if (_clipOut >= 0 && _clipOut <= _clipIn)
                {
                    _clipOut = -1;
                }
                ShowMessage(Loc.T("CLIP START ", "クリップの開始 ") + FormatTime(_clipIn));
            }
            else
            {
                _clipOut = Math.Max(at, 1);
                if (_clipIn >= 0 && _clipIn >= _clipOut)
                {
                    _clipIn = -1;
                }
                ShowMessage(Loc.T("CLIP END ", "クリップの終了 ") + FormatTime(_clipOut));
            }
        }

        public void ClearClip()
        {
            if (_clipIn < 0 && _clipOut < 0)
            {
                return;
            }
            _clipIn = -1;
            _clipOut = -1;
            ShowMessage(Loc.T("CLIP CLEARED", "クリップの範囲を解除しました"));
        }

        /// <summary>
        /// 保存する（切り抜きを決めていれば、その範囲を新しいリプレイとして SAVED へ。決めていなければ、このリプレイを SAVED へ写す）。
        /// 保存したファイルのパス（保存しなかったら null）。
        /// </summary>
        public string Save()
        {
            if (_recording == null)
            {
                return null;
            }
            string saved;
            if (_clipIn >= 0 || _clipOut >= 0)
            {
                int start = Math.Max(0, _clipIn);
                int end = _clipOut >= 0 ? _clipOut : Length;
                if (end <= start)
                {
                    ShowMessage(Loc.T("No clip range is set.", "クリップの範囲が指定されていません。"));
                    return null;
                }
                saved = Store.SaveClip(_recording.Clip(start, end), _path);
                ShowMessage(saved != null
                    ? Loc.T("CLIP SAVED ", "クリップを SAVED に保存しました ") + $"({FormatTime(end - start)})"
                    : Loc.T("Could not save the clip.", "クリップを保存できませんでした。"));
                return saved;
            }
            if (Store.KindOf(_path) == ReplayStore.SavedFolder)
            {
                ShowMessage(Loc.T("Already saved.", "保存済みです。"));
                return null;
            }
            saved = Store.Keep(_path);
            ShowMessage(saved != null ? Loc.T("SAVED", "SAVED に保存しました") : Loc.T("Could not save.", "保存できませんでした。"));
            return saved;
        }

        /// <summary>表示を隠す ／ 出す。</summary>
        public void ToggleHud()
        {
            _hudHidden = !_hudHidden;
        }

        /// <summary>「m:ss.cc」の時間（ティックの数から）。</summary>
        public static string FormatTime(int ticks)
        {
            int centi = Math.Max(0, ticks) * 100 / SimTime.TicksPerSecond;
            return $"{centi / 6000}:{centi / 100 % 60:00}.{centi % 100:00}";
        }

        private void Update()
        {
            if (_world == null)
            {
                // 読めなかった: 知らせてから一覧へ戻る。
                if (_failure != null && _flow != null && !_flow.IsLoading && Time.unscaledTime - _failedAt >= _failReturnSeconds)
                {
                    _failure = null;
                    _flow.ShowMenu();
                }
                return;
            }
            if (ControlsActive)
            {
                ReadControls();
            }
            AdvanceScan();
            if (_seekTarget >= 0)
            {
                ContinueSeek();
                Render(1f);
                return;
            }
            float rate = _paused || _playback.IsAtEnd ? 0f : Speed * SpeedScale;
            _accumulator += Time.deltaTime * rate;
            int ticks = 0;
            while (_accumulator >= SimTime.DeltaTime && ticks < MaxTicksPerFrame && !_playback.IsAtEnd)
            {
                for (int p = 0; p < _previous.Length; p++)
                {
                    _previous[p] = _world.GetState(p);
                }
                _playback.Step();
                _accumulator -= SimTime.DeltaTime;
                ticks++;
                Ticked?.Invoke();
            }
            if (ticks == MaxTicksPerFrame && _accumulator >= SimTime.DeltaTime)
            {
                _accumulator = 0f;
            }
            if (_playback.IsAtEnd && !_paused)
            {
                // 終わりで止める（もう一度再生すると見始めの位置から）。
                _paused = true;
                _accumulator = 0f;
            }
            Render(rate > 0f ? Mathf.Clamp01(_accumulator / SimTime.DeltaTime) : 1f);
        }

        // 先読みを少し進める（フレームごとに _scanBudgetMs まで）。
        private void AdvanceScan()
        {
            if (_scan == null || _scan.Done)
            {
                return;
            }
            _budget.Restart();
            while (!_scan.Advance(BudgetChunk) && _budget.Elapsed.TotalMilliseconds < _scanBudgetMs)
            {
            }
        }

        // 遠くへ飛ぶ途中: フレームごとに _seekBudgetMs まで進める。着いたら、効果音を 1 フレームだけ止めて表示に知らせる。
        private void ContinueSeek()
        {
            _budget.Restart();
            bool reached;
            do
            {
                reached = _playback.SeekStep(_seekTarget, BudgetChunk);
            }
            while (!reached && _budget.Elapsed.TotalMilliseconds < _seekBudgetMs);
            ResetPrevious();
            if (!reached)
            {
                return;
            }
            _seekTarget = -1;
            _accumulator = 0f;
            // 100 枚のコインの見張りは飛んだ所から見直す（飛んだ間に増えたコインを、取ったと見なさない）。
            _jackpotWatch = new JackpotPickupWatch();
            if (_audio != null)
            {
                _audio.EffectsMuted = true;
            }
            Ticked?.Invoke();
            if (_audio != null)
            {
                _audio.EffectsMuted = false;
            }
        }

        private void ResetPrevious()
        {
            if (_previous.Length != _world.CharacterCount)
            {
                _previous = new CharacterState[_world.CharacterCount];
            }
            for (int p = 0; p < _previous.Length; p++)
            {
                _previous[p] = _world.GetState(p);
            }
        }

        // キーボードとゲームパッドの再生の操作（docs/23 6.10）。マウスのタイムラインは ReplayHud。
        private void ReadControls()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool Pressed(Key key) => keyboard != null && keyboard[key].wasPressedThisFrame;
            bool PadPressed(Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> button) => pad != null && button(pad).wasPressedThisFrame;

            if (Pressed(Key.Space) || PadPressed(g => g.buttonSouth))
            {
                TogglePause();
            }
            if (Pressed(Key.LeftArrow) || PadPressed(g => g.leftShoulder))
            {
                Jump(-_jumpSeconds);
            }
            if (Pressed(Key.RightArrow) || PadPressed(g => g.rightShoulder))
            {
                Jump(_jumpSeconds);
            }
            if (Pressed(Key.Q) || PadPressed(g => g.leftTrigger))
            {
                JumpToMark(false);
            }
            if (Pressed(Key.E) || PadPressed(g => g.rightTrigger))
            {
                JumpToMark(true);
            }
            if (Pressed(Key.UpArrow) || PadPressed(g => g.dpad.up))
            {
                ChangeSpeed(true);
            }
            if (Pressed(Key.DownArrow) || PadPressed(g => g.dpad.down))
            {
                ChangeSpeed(false);
            }
            if (Pressed(Key.Tab) || PadPressed(g => g.buttonNorth))
            {
                CycleCamera();
            }
            for (int i = 0; i < FollowKeys.Length; i++)
            {
                if (Pressed(FollowKeys[i]))
                {
                    Follow(i - 1);
                }
            }
            if (Pressed(Key.I) || PadPressed(g => g.leftStickButton))
            {
                MarkClip(true);
            }
            if (Pressed(Key.O) || PadPressed(g => g.rightStickButton))
            {
                MarkClip(false);
            }
            if (Pressed(Key.Backspace) || PadPressed(g => g.buttonEast))
            {
                ClearClip();
            }
            if (Pressed(Key.S) || PadPressed(g => g.buttonWest))
            {
                Save();
            }
            if (Pressed(Key.H) || PadPressed(g => g.selectButton))
            {
                ToggleHud();
            }
            if (Pressed(Key.Home))
            {
                SeekTo(ViewStart);
            }

            // コマ送り（, . ・十字キーの左右）。押し続けるとくり返す。
            int step = 0;
            if ((keyboard != null && keyboard[Key.Period].isPressed) || (pad != null && pad.dpad.right.isPressed))
            {
                step = 1;
            }
            else if ((keyboard != null && keyboard[Key.Comma].isPressed) || (pad != null && pad.dpad.left.isPressed))
            {
                step = -1;
            }
            float now = Time.unscaledTime;
            if (step == 0)
            {
                _stepHeld = 0;
            }
            else if (step != _stepHeld)
            {
                _stepHeld = step;
                _stepRepeatAt = now + _stepRepeat.x;
                StepFrame(step > 0);
            }
            else if (now >= _stepRepeatAt)
            {
                _stepRepeatAt = now + _stepRepeat.y;
                StepFrame(step > 0);
            }
        }

        private void Render(float alpha)
        {
            foreach (int picker in _jackpotWatch.Observe(this))
            {
                if (picker < _characterViews.Length && _characterViews[picker] != null)
                {
                    _characterViews[picker].PlayJackpotPickup();
                }
            }
            for (int p = 0; p < _previous.Length; p++)
            {
                CharacterState current = _world.GetState(p);
                CharacterConfig config = _world.GetConfig(p);
                _characterViews[p].SetCostume(CharacterOf(p), p < _palettes.Length ? _palettes[p] : 0, ColorOf(p));
                _characterViews[p].Render(_previous[p], current, alpha, config.Movement.HalfExtents.ToUnity(), _world.Tick);
                _characterViews[p].RenderAction(current, config.Combat, _world.Rules.RespawnDelayTicks, config.Movement, config.Skills);
                _wireViews[p].Render(_previous[p], current, alpha, config.Wire, StageZones.IsWireCharged(current, _world.ActiveZones), _characterViews[p].WireOrigin);
                bool cloned = SimWorldFeed.TryGetClone(_world, p, out CharacterState clone);
                _characterViews[p].RenderClone(cloned, clone, config.Movement.HalfExtents.ToUnity(), _world.Tick, _wireViews[p]);
            }
        }
    }
}
