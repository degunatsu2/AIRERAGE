using System;
using System.Collections.Generic;
using System.Globalization;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// キャラクター選択（docs/15 T6-3、6.9。配置は D-95 の L3 × G1。2026-11-14 のユーザーの決定）。
    /// - 左の白い背景にキャラクターの名前の札の縦の一覧（最後は RANDOM）。札の上には人ごとの色の枠と「1P」などの札（カーソル）。
    /// - 右に、選んでいる人（FocusSlot）のカーソルのキャラクターを大きく（番号と状態、ロゴ、名前、ハッシュタグ、Q・E・R の技の名前）。
    /// - 右下にプレイヤーの札（ロゴ、名前、ハッシュタグ、状態）を横に並べる。
    /// - 衣装の色違い（V-14。CharacterPalettes）は Z ／ X（ゲームパッドは LT ／ RT）で回す（右の大きな表示に色の見本）。使える色はこの PC の
    ///   プロフィールの物（0・1 番と、ショップで交換した色）。1P（ネットワーク対戦は自分）が決めた色はプロフィールに残し、次からの初めの色に
    ///   する。同じキャラクターで同じ色の人がいたら、試合の側が後ろの人の色を替える（CharacterPalettes.Resolve）。
    /// - 技の説明はふだんは出さず、F1（ゲームパッドは Select）を押すと下からせり出す（もう一度で引っ込む。押した人のカーソルの
    ///   キャラクター）。
    /// - 操作は機器を直接読む（同時に何人もが別のカーソルを動かすため）: 移動は 矢印・WASD ／ 十字キー・左スティック、決定は
    ///   Enter・Space ／ A・Start、戻るは Esc・Backspace ／ B。マウスはアイコンに乗せて選び、クリックで決定（キーボードの人）。
    /// 3 つの使い方:
    /// - Single（トレーニング）: 1P だけ。どの機器でも操作できる。決定で Confirmed、戻るで Cancelled。
    /// - Local（ローカル対戦。T6-5）: 機器ごとに参加（決定）して 1P〜4P。キャラクターは 1P から順に 1 人ずつ決める（右の大きな表示が
    ///   1 人分のため。2026-11-14 のユーザーの要望）: 番の人（ActiveSlot。READY でないいちばん若い番号の人）だけがカーソルを動かして
    ///   決め、ほかの人は順番待ち。決定で READY（次の人の番）。番の人の戻るは、前の人の決定を取り消す（前の人がいなければ抜ける）。
    ///   READY の人の戻るは自分の決定の取り消し、順番待ちの人の戻るは抜ける。だれも参加していなければ戻るで Cancelled。時間の制限は
    ///   T ／ Y。2 人以上で全員 READY なら LocalConfirmed。
    /// - Network（ネットワーク対戦。T6-7）: 自分の番号の枠をこの PC のどの機器でも操作する。ほかの人の枠は SetRemote で出す。カーソルを
    ///   動かすと NetworkHovered、決定・取り消しで NetworkReadyChanged、READY でないときの戻るで Cancelled（抜ける）。
    /// </summary>
    public sealed class CharacterSelectScreen : MonoBehaviour
    {
        public enum SelectMode
        {
            Single,
            Local,
            Network,
        }

        /// <summary>枠の数（ネットワーク対戦のチーム対戦は 8 人まで。docs/19 T9-4）。</summary>
        public const int MaxPlayers = 8;

        /// <summary>ローカル対戦で機器ごとに参加できる人数（D-85。CPU は別）。</summary>
        public const int MaxLocalPlayers = 4;

        /// <summary>プレイヤーの札の大きさ（作った大きさに対する割合。4 人までは右下に横に 1 列）。</summary>
        public const float PlateScale = 0.6f;

        /// <summary>5 人以上のときのプレイヤーの札の大きさ（右下に 4 枚ずつ 2 段。1P〜4P が上の段、5P〜8P が下の段）。</summary>
        public const float CompactCornerScale = 0.42f;

        // プレイヤーの札の間、画面の右の端と下の端からの余白（基準の画面のピクセル）。
        private const float PlateGap = 16f;
        private const float PlateRightMargin = 40f;
        private const float PlateBottom = 92f;

        // 右の大きな表示が変わったときの演出の秒数（ロゴが少し小さい所から伸び、名前が右から寄る）と、技の札の演出をずらす秒数。
        private const float ShowcaseSeconds = 0.24f;
        // 決めたとき、右の表示が画面の外へ退く長さ・戻る長さ（秒）と、退く距離。
        private const float AwaySeconds = 0.12f;
        private const float AwayBackSeconds = 0.26f;
        private const float AwayDistance = 1300f;
        private const float SkillReplayStagger = 0.05f;
        // カーソル（プレイヤーの印）: 選んでいる名前の札の左に置く、プレイヤーの色の小さな札（いちばん大きいとき）。札の左の縁からの間と、
        // 印どうしの間（2026-11-16 のユーザーの要望。それまでは札を囲む枠で、札の縁と重なって見えた）。
        public const float BadgeWidth = 58f;
        public const float BadgeHeight = 34f;
        private const float BadgeGap = 4f;
        private const float BadgeMargin = 10f;
        // 同じ札の印が 4 つを超えたら 2 列にする（縦 1 列だと小さすぎて番号が読めない）。
        private const int BadgeRowsMax = 4;

        /// <summary>技の説明に出す技の枠（左から Q、E、R）。</summary>
        public static readonly AttackSlot[] SkillSlots = { AttackSlot.Special1, AttackSlot.Special2, AttackSlot.Super };

        private const float DetailsSeconds = 0.2f;

        /// <summary>
        /// トレーニング・シングルモードで決めてから次の画面へ進むまでの秒数（決定の演出を見せる。D-89。その間にもう一度決定を押すと
        /// すぐ進み、戻るを押すと取り消す）。
        /// </summary>
        public const float SingleHoldSeconds = 0.55f;

        /// <summary>右のハッシュタグの後ろの札の、左右の余白（ピクセル）。</summary>
        public const float TagsPadding = 20f;

        /// <summary>右の名前の面が、名前の右の端から画面の外まで伸びる幅と、左の余白（傾きの分を含む。ピクセル）。</summary>
        public const float NameBleed = 100f;
        private const float NamePadding = 84f;

        /// <summary>モデルの決定の動きが終わってから、次の画面へ進むまでの余韻（秒）。</summary>
        public const float DecideTailSeconds = 0.25f;

        /// <summary>ローカル対戦で全員が READY になってから次の画面へ進むまでの秒数（全員そろった帯を見せる。D-89 の C17）。</summary>
        public const float AllReadyHoldSeconds = 1f;

        /// <summary>RANDOM のルーレットで、カーソルがアイコンを移る回数（D-89 の C18）。</summary>
        public const int RollHops = 12;

        [SerializeField] private CharacterRoster _roster;
        [Tooltip("キャラクターのアイコン（一覧と同じ順。左上から横に並べる）")]
        [SerializeField] private CharacterIcon[] _icons = new CharacterIcon[0];
        [Tooltip("アイコンの横の数（上下の移動に使う）")]
        [SerializeField] private int _columns = 4;
        [Tooltip("人ごとのカーソル（枠と札。1P〜4P）")]
        [SerializeField] private RectTransform[] _cursors = new RectTransform[0];
        [SerializeField] private Text[] _cursorTags = new Text[0];
        [Tooltip("四隅の枠（1P 左上、2P 右上、3P 左下、4P 右下）の表示")]
        [SerializeField] private GameObject[] _corners = new GameObject[0];
        [SerializeField] private SlantedPlate[] _cornerPlates = new SlantedPlate[0];
        [SerializeField] private Text[] _cornerDevices = new Text[0];
        [SerializeField] private RawImage[] _cornerLogos = new RawImage[0];
        [SerializeField] private Text[] _cornerNames = new Text[0];
        [SerializeField] private Text[] _cornerTags = new Text[0];
        [SerializeField] private Text[] _cornerStates = new Text[0];
        [Tooltip("下からせり出す技の説明（ロゴ、名前、ハッシュタグ、Q・E・R）")]
        [SerializeField] private RectTransform _details;
        [SerializeField] private RawImage _detailLogo;
        [SerializeField] private Text _detailName;
        [SerializeField] private Text _detailTags;
        [Tooltip("技の名前・説明・クールタイム（SkillSlots と同じ順。Q、E、R）")]
        [SerializeField] private Text[] _skillNames = new Text[0];
        [SerializeField] private Text[] _skillDescriptions = new Text[0];
        [SerializeField] private Text[] _skillCooldowns = new Text[0];
        [SerializeField] private Text _hint;
        [SerializeField] private Text _timeLimit;
        [SerializeField] private Text _message;
        [Tooltip("左の一覧の後ろの白い背景（メインメニューと同じ。帯はカーソルのキャラクターの位置で左右へ動く。2026-11-14）")]
        [SerializeField] private MainMenuPanel _backdrop;
        [Header("右の大きな表示（D-95 の L3。2026-11-14）")]
        [SerializeField] private RectTransform _showcase;
        [SerializeField] private Graphic _showDiamond;
        [SerializeField] private RawImage _showLogo;
        [SerializeField] private Text _showQuestion;
        [SerializeField] private Text _showName;
        [SerializeField] private SlantedPlate _showNamePlate;
        [SerializeField] private Text _showTags;
        [Tooltip("ハッシュタグの後ろの暗い札（幅は文字に合わせる。後ろの帯や空の色が何色でも読めるように）")]
        [SerializeField] private SlantedPlate _showTagsPlate;
        [Tooltip("Q・E・R のキーの四角（キャラクターの色）と技の名前（SkillSlots と同じ順）")]
        [SerializeField] private Graphic[] _showSkillKeys = new Graphic[0];
        [SerializeField] private Text[] _showSkillNames = new Text[0];
        [Tooltip("Q・E・R の技の札（メインメニューの札と同じ演出。いつも選んだ見た目で、キャラクターが変わると演出をやり直す）")]
        [SerializeField] private MenuOption[] _showSkillRows = new MenuOption[0];
        [Tooltip("右の技の名前の札の束（技の説明を出している間は薄くする。見本の画面と重なるため）")]
        [SerializeField] private CanvasGroup _showSkillGroup;
        [Tooltip("衣装の色違いの見本（V-14。色違いのあるキャラクターのときだけ）")]
        [SerializeField] private PaletteSwatch _showPalette;
        [Header("技の見本（docs/23 T10-13、A-2）")]
        [Tooltip("技の動きの見本を絵に写す部品（メニューのシーンの画面の外の部屋）")]
        [SerializeField] private SkillPreview _preview;

        [Tooltip("大きな 3D モデルの舞台（なければ出さない）")]
        [SerializeField] private SelectModelStage _stage;
        [Tooltip("見本の画面（技の説明の右上）")]
        [SerializeField] private RectTransform _previewFrame;
        [SerializeField] private RawImage _previewImage;
        [Tooltip("見本で見せている技のキーと名前")]
        [SerializeField] private Text _previewCaption;
        [Tooltip("見本の進み具合の線（横に伸びる）")]
        [SerializeField] private RectTransform _previewBar;
        [Tooltip("Q・E・R の印（見せている技だけ光る）")]
        [SerializeField] private Graphic[] _previewKeys = new Graphic[0];
        [Tooltip("技の説明の Q・E・R の列（見せている技の列の縁を光らせる）")]
        [SerializeField] private SlantedPlate[] _skillColumns = new SlantedPlate[0];

        /// <summary>左の設定の行の下の知らせ（チーム対戦でチームが 1 つしかないときの注意だけ。テスト用）。</summary>
        public string ShownMessage => _message != null ? _message.text : string.Empty;
        [Tooltip("プレイヤーごとの色（1P〜4P）")]
        [SerializeField] private Color[] _colors = new Color[0];

        private static readonly Color EmptyFill = Skin.InkLift;
        private static readonly Color JoinedFill = Skin.Ink;
        private static readonly Color EmptyBorder = Color.clear;
        // 技の見本: 見せていない技の印と、技の説明の列の縁（CharacterSelectUiBuilder と同じ色）。
        private static readonly Color PreviewKeyIdle = new Color(1f, 1f, 1f, 0.18f);
        public static readonly Color ColumnBorderIdle = Color.clear;
        /// <summary>技のキー（SkillSlots と同じ順）。</summary>
        public static readonly string[] SkillKeys = { "Q", "E", "R" };

        private Slot[] _slots = NewSlots();
        private int _activeFromFrame = int.MaxValue;
        private bool _timed = true;

        // ローカル対戦のチーム対戦と CPU（docs/19 T9-6。D-85: 人は 4 人まで、残りを CPU で、個人戦は合わせて 4 人・チーム対戦は 8 人まで）。
        private bool _teamMode;
        private int _cpuCount;
        private int _localSlot;
        private GameLanguage _language = GameLanguage.Japanese;
        private int _detailsSlot = -1;
        private float _detailsOpen;
        // 技の説明に出しているキャラクター（引っ込めている途中も、出していたキャラクター）。
        private int _detailsCharacter = -1;
        // 決定の演出の待ち（トレーニング・シングルモードの決定、ローカル対戦の全員 READY。D-89）。
        private float _confirmAt = -1f;

        // 決めた人のモデルの動きを見せ終わる時刻（ローカル対戦。ShowcaseSlot）。
        private int _lingerSlot = -1;
        private float _lingerUntil = -1f;
        private float _allReadySince = -1f;
        // アイコンの置き場所（演出で動かしても、カーソルはここに置く）と、四隅の枠に出している名前（文字の演出の途中でも本来の名前）。
        private Vector2[] _iconHomes = new Vector2[0];
        private readonly string[] _shownNames = new string[MaxPlayers];
        // 右の大きな表示に出しているアイコンと、変わった時刻（演出）。
        private int _showIndex = -1;
        private float _showChangedAt = -10f;
        private Vector2 _showNameHome;
        // 決めた後の、右の表示（名前・ハッシュタグ・ロゴ・技の札）の退き具合。
        private bool _showAway;
        private float _showAwayAt = -10f;
        private readonly List<RectTransform> _showParts = new List<RectTransform>();
        private readonly List<Vector2> _showHomes = new List<Vector2>();
        private int _skillReplayed = int.MaxValue;
        // 名前の札のメインメニューと同じ演出（画面が選ぶ MenuOption。なければ null）と、白い背景の帯の今の位置と色。
        private MenuOption[] _iconOptions = new MenuOption[0];
        private int _backdropIndex = -1;
        private Color _backdropAccent = Color.clear;

        /// <summary>トレーニング: 決定した（キャラクターの番号）。</summary>
        public event Action<int> Confirmed;

        /// <summary>ローカル対戦: 全員が READY になった（参加した人、時間の制限ありか）。</summary>
        public event Action<IReadOnlyList<LocalPlayerSetup>, bool> LocalConfirmed;

        /// <summary>ネットワーク対戦: 自分のカーソルのキャラクターが変わった。</summary>
        public event Action<int> NetworkHovered;

        /// <summary>ネットワーク対戦: 自分の衣装の色違い（CharacterPalettes の番号。V-14）が変わった。</summary>
        public event Action<int> NetworkPaletteChanged;

        /// <summary>ネットワーク対戦: 自分の READY が変わった。</summary>
        public event Action<bool> NetworkReadyChanged;

        /// <summary>戻る（トレーニング・ネットワーク: READY でないとき。ローカル: だれも参加していないとき）。</summary>
        public event Action Cancelled;

        public SelectMode Mode { get; private set; }

        /// <summary>アイコンの数（テスト用）。</summary>
        public int Count => _roster != null ? _roster.Count : 0;

        /// <summary>RANDOM のアイコンの番号（キャラクターの番号の後ろ。決めたときにランダムなキャラクターに変わる）。</summary>
        public int RandomIndex => Count;

        /// <summary>番号 index のアイコン（テスト用）。</summary>
        public CharacterIcon Icon(int index) => _icons[index];

        /// <summary>参加している人数（トレーニングは 1、ネットワークはつながっている人数）。</summary>
        public int JoinedCount
        {
            get
            {
                int count = 0;
                foreach (Slot slot in _slots)
                {
                    count += slot.Joined ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>時間の制限ありか（ローカル対戦）。</summary>
        public bool Timed => _timed;

        /// <summary>ローカル対戦をチーム対戦で始めるか（M ／ X で切り替える）。</summary>
        public bool TeamMode => _teamMode;

        /// <summary>ローカル対戦に入れる CPU の数（C ／ LB で 0 から上限まで回す）。</summary>
        public int CpuCount => _cpuCount;

        /// <summary>ローカル対戦の人と CPU を合わせた上限（個人戦 4 人、チーム対戦 8 人）。</summary>
        public int LocalCapacity => _teamMode ? MaxPlayers : MaxLocalPlayers;

        /// <summary>参加した人 slotIndex のチーム（チーム対戦のときだけ意味がある）。</summary>
        public int TeamOf(int slotIndex) => slotIndex >= 0 && slotIndex < _slots.Length ? _slots[slotIndex].Team : 0;

        /// <summary>CPU のチーム（チーム対戦で、人数の少ないチームから順に入れる。テスト用にも公開）。</summary>
        public byte[] CpuTeams()
        {
            var teams = new byte[_cpuCount];
            if (!_teamMode)
            {
                return teams;
            }
            var counts = new int[TeamColorsCount + 1];
            bool[] used = new bool[TeamColorsCount + 1];
            foreach (Slot slot in _slots)
            {
                if (slot.Joined)
                {
                    counts[slot.Team]++;
                    used[slot.Team] = true;
                }
            }
            // 人のチームが 1 つだけなら、CPU は別のチーム（RED なら BLUE、ほかなら RED）から入れる（2 チーム以上にする）。
            int distinct = 0;
            for (int t = 1; t <= TeamColorsCount; t++)
            {
                distinct += used[t] ? 1 : 0;
            }
            if (distinct < 2)
            {
                used[1] = true;
                used[2] = true;
            }
            for (int c = 0; c < teams.Length; c++)
            {
                int best = -1;
                for (int t = 1; t <= TeamColorsCount; t++)
                {
                    if (used[t] && (best < 0 || counts[t] < counts[best]))
                    {
                        best = t;
                    }
                }
                teams[c] = (byte)best;
                counts[best]++;
            }
            return teams;
        }

        private const int TeamColorsCount = 4;

        // ローカル対戦を始められるか（人が 1 人以上、人と CPU で 2 人以上、チーム対戦なら 2 チーム以上）。
        private bool CanStartLocal
        {
            get
            {
                int humans = JoinedCount;
                return humans >= 1 && humans + _cpuCount >= 2 && LocalProblem() == null;
            }
        }

        // ローカル対戦で始められない理由（なければ null）。
        private string LocalProblem()
        {
            if (!_teamMode)
            {
                return null;
            }
            int mask = 0;
            foreach (Slot slot in _slots)
            {
                if (slot.Joined)
                {
                    mask |= 1 << slot.Team;
                }
            }
            foreach (byte team in CpuTeams())
            {
                mask |= 1 << team;
            }
            int teams = 0;
            for (; mask != 0; mask &= mask - 1)
            {
                teams++;
            }
            return teams >= 2 ? null : Loc.T("MAKE AT LEAST 2 TEAMS", "チームを2つ以上に分けてください");
        }

        // ローカル対戦の試合に出る人（参加した人の順、その後に CPU。CPU のキャラクターはランダム、強さは CPU LEVEL の画面の値）。
        private List<LocalPlayerSetup> LocalPlayers()
        {
            var players = new List<LocalPlayerSetup>();
            foreach (Slot slot in _slots)
            {
                if (slot.Joined)
                {
                    players.Add(new LocalPlayerSetup(slot.Devices, slot.DeviceName, slot.Character)
                    {
                        Team = _teamMode ? slot.Team : (byte)0,
                        Palette = slot.Palette,
                    });
                }
            }
            var level = (Airerage.Core.Ai.CpuLevel)Mathf.Clamp(PlayerPrefs.GetInt(CpuLevelScreen.PreferenceKey, (int)Airerage.Core.Ai.CpuLevel.Normal),
                0, Enum.GetValues(typeof(Airerage.Core.Ai.CpuLevel)).Length - 1);
            byte[] teams = CpuTeams();
            for (int c = 0; c < _cpuCount; c++)
            {
                LocalPlayerSetup cpu = LocalPlayerSetup.Cpu(UnityEngine.Random.Range(0, Count), level);
                cpu.Team = teams[c];
                players.Add(cpu);
            }
            return players;
        }

        // ローカル対戦の設定（だれの機器でも）: M ／ X で個人戦とチーム対戦、C ／ LB で CPU の数、Q ／ RB で自分のチーム（チーム対戦のとき）。
        private void HandleLocalSettings(int slotIndex, Intent intent)
        {
            if (intent.ToggleMode)
            {
                _teamMode = !_teamMode;
                if (_teamMode)
                {
                    // チーム対戦にしたら、参加した順に RED と BLUE に分ける（各自が Q ／ RB で変えられる）。
                    int n = 0;
                    foreach (Slot slot in _slots)
                    {
                        if (slot.Joined)
                        {
                            slot.Team = (byte)(n++ % 2 + 1);
                        }
                    }
                }
                ClampCpus();
                UiSounds.Find().Play(SoundId.UiMove);
            }
            if (intent.CycleCpu)
            {
                int max = Mathf.Max(0, LocalCapacity - JoinedCount);
                _cpuCount = max == 0 ? 0 : (_cpuCount + 1) % (max + 1);
                UiSounds.Find().Play(SoundId.UiMove);
            }
            if (intent.CycleTeam && _teamMode && slotIndex >= 0)
            {
                Slot slot = _slots[slotIndex];
                slot.Team = (byte)(slot.Team % TeamColorsCount + 1);
                UiSounds.Find().Play(SoundId.UiMove);
            }
        }

        // CPU の数を、上限（人と合わせて個人戦 4 人・チーム対戦 8 人）に収める。
        private void ClampCpus()
        {
            _cpuCount = Mathf.Clamp(_cpuCount, 0, Mathf.Max(0, LocalCapacity - JoinedCount));
        }

        /// <summary>
        /// ローカル対戦で、今キャラクターを選ぶ番の人（READY でないいちばん若い番号の参加した人。いなければ -1。ほかのモードは -1）。
        /// </summary>
        public int ActiveSlot
        {
            get
            {
                if (Mode != SelectMode.Local)
                {
                    return -1;
                }
                for (int i = 0; i < _slots.Length; i++)
                {
                    if (_slots[i].Joined && !_slots[i].Ready)
                    {
                        return i;
                    }
                }
                return -1;
            }
        }

        /// <summary>
        /// 右の大きな表示に出す人（トレーニング・シングルは 1P、ネットワーク対戦は自分、ローカル対戦は番の人。全員決めたら最後に決めた人。
        /// だれも参加していなければ -1）。
        /// </summary>
        public int FocusSlot
        {
            get
            {
                switch (Mode)
                {
                    case SelectMode.Single:
                        return 0;
                    case SelectMode.Network:
                        return _localSlot;
                    default:
                        int active = ActiveSlot;
                        if (active >= 0)
                        {
                            return active;
                        }
                        int last = -1;
                        for (int i = 0; i < _slots.Length; i++)
                        {
                            last = _slots[i].Joined ? i : last;
                        }
                        return last;
                }
            }
        }

        /// <summary>
        /// 右の大きな表示に、今出している人。ローカル対戦で番が次の人へ移っても、決めた人のモデルの決定の動きが終わるまでは決めた人のまま
        /// （次の人が操作したら、すぐ次の人に替える）。
        /// </summary>
        public int ShowcaseSlot
        {
            get
            {
                bool lingers = Mode == SelectMode.Local && _lingerSlot >= 0 && Time.unscaledTime < _lingerUntil && _slots[_lingerSlot].Joined
                    && _slots[_lingerSlot].Ready;
                return lingers ? _lingerSlot : FocusSlot;
            }
        }

        /// <summary>ローカル対戦で、参加しているが順番を待っている人か。</summary>
        public bool IsWaiting(int slot) => Mode == SelectMode.Local && _slots[slot].Joined && !_slots[slot].Ready && slot != ActiveSlot;

        /// <summary>右の大きな表示を出しているか・出している名前・ハッシュタグ・技の名前（テスト用）。</summary>
        public bool ShowcaseShown => _showcase.gameObject.activeSelf;
        public string ShowcaseName => _showName.text;
        public string ShowcaseTags => _showTags.text;
        public string ShowcaseSkill(int index) => _showSkillNames[index].text;
        public Color ShowcaseTagsColor => _showTags.color;

        /// <summary>右のハッシュタグの後ろの札の幅と、文字の幅（テスト用）。</summary>
        public Vector2 ShowcaseTagsWidths => new Vector2(_showTagsPlate != null ? _showTagsPlate.rectTransform.sizeDelta.x : 0f, _showTags.preferredWidth);

        /// <summary>
        /// プレイヤーの札 slot の置き場所（画面の右下を基準にした、札の左下の位置。size は札を作った大きさ）。4 人までは横に 1 列、compact
        /// （5 人以上）なら小さくして 4 枚ずつ 2 段（1P〜4P が上の段）。
        /// </summary>
        public static Vector2 PlateHome(int slot, bool compact, Vector2 size, int columns = MaxLocalPlayers)
        {
            float scale = compact ? CompactCornerScale : PlateScale;
            float width = size.x * scale;
            float height = size.y * scale;
            columns = Mathf.Max(1, columns);
            int column = slot % columns;
            int row = compact && slot < columns ? 1 : 0;
            // 右寄せ（右の端は右の大きな表示と同じ縦の線。2026-11-14）。
            float left = -PlateRightMargin - columns * width - (columns - 1) * PlateGap;
            return new Vector2(left + column * (width + PlateGap), PlateBottom + row * (height + PlateGap));
        }

        /// <summary>slot の人のプレイヤーの札の今の置き場所（演出で揺らしても、ここへ戻す。トレーニング・シングルは 1P だけを右寄せ）。</summary>
        public Vector2 CornerHome(int slot) => PlateHome(slot, Compact, CornerRect(slot).sizeDelta, Mode == SelectMode.Single ? 1 : MaxLocalPlayers);

        /// <summary>番号 slot（1P が 0）の人のカーソルのキャラクター・READY か・参加しているか。</summary>
        public int CharacterOf(int slot) => _slots[slot].Character;
        public bool IsReady(int slot) => _slots[slot].Ready;
        public bool IsJoined(int slot) => _slots[slot].Joined;

        /// <summary>四隅の枠 slot に出している名前・ハッシュタグ・状態（テスト用）。</summary>
        public string ShownName(int slot) => _shownNames[slot] ?? _cornerNames[slot].text;
        public string ShownTags(int slot) => _cornerTags[slot].text;
        public string ShownState(int slot) => _cornerStates[slot].text;

        // ---- 演出（CharacterSelectMotion。D-89）が読む値 ----------------------------------------------------------------------

        /// <summary>アイコンの数（キャラクター＋RANDOM）。</summary>
        public int IconCount => _icons.Length;

        /// <summary>index のアイコンの置き場所（演出でずらしても変わらない）。</summary>
        public Vector2 IconHome(int index) => index < _iconHomes.Length ? _iconHomes[index] : _icons[index].Rect.anchoredPosition;

        /// <summary>index のアイコンのキャラクター（RANDOM なら null）。</summary>
        public CharacterConfigAsset CharacterAt(int index) => _roster != null && index < _roster.Count ? _roster.Get(index) : null;

        /// <summary>slot の人のカーソルが今いるアイコン（RANDOM のルーレットの途中は、ルーレットが今いるアイコン）。</summary>
        public int CursorIndex(int slot) => _slots[slot].Rolling ? _slots[slot].RollShown : _slots[slot].Character;

        /// <summary>slot の人が RANDOM のルーレットの途中か。</summary>
        public bool IsRolling(int slot) => _slots[slot].Rolling;

        /// <summary>slot の人のカーソルを出しているか。</summary>
        public bool CursorShown(int slot) => _cursors[slot].gameObject.activeSelf;

        /// <summary>slot の人の四隅の枠を出しているか。</summary>
        public bool CornerShown(int slot) => _corners[slot].activeSelf;

        public RectTransform CursorRect(int slot) => _cursors[slot];
        public RectTransform CornerRect(int slot) => (RectTransform)_corners[slot].transform;
        public SlantedPlate CornerPlate(int slot) => _cornerPlates[slot];
        public RawImage CornerLogo(int slot) => _cornerLogos[slot];
        public Text CornerName(int slot) => _cornerNames[slot];
        public Text CornerTags(int slot) => _cornerTags[slot];

        /// <summary>この画面のイメージカラー（入ってきた項目の色。2026-11-08）。</summary>
        public Color Accent { get; private set; } = MenuAccents.Default;

        /// <summary>
        /// この画面のイメージカラーを accent にする（以前は水色だった文字と線: 時間の制限、ハッシュタグ、技の説明の Q・E・R と見出しの線、
        /// RANDOM の「?」。入ってきた項目 SINGLE・LOCAL・NETWORK・TRAINING の色。2026-11-08 のユーザーの要望）。
        /// </summary>
        public void SetAccent(Color accent)
        {
            Accent = accent;
            AccentTint.Apply(this, accent);
            RefreshBackdrop();
        }

        /// <summary>左の白い背景の帯が今いる項目（カーソルのキャラクターの番号。テスト用）。</summary>
        public int BackdropIndex => _backdrop != null ? _backdrop.Index : -1;

        // 白い背景の帯: メインメニューと同じように、カーソルのキャラクターの位置で左右へ動く（色は画面のイメージカラーのまま）。
        private void RefreshBackdrop()
        {
            if (_backdrop == null)
            {
                return;
            }
            int index = Mathf.Max(0, HighlightedIcon());
            Color accent = Accent;
            accent.a = 1f;
            if (index == _backdropIndex && accent == _backdropAccent)
            {
                return;
            }
            _backdropIndex = index;
            _backdropAccent = accent;
            _backdrop.Select(index, accent);
        }

        // 右の大きな表示に出している人のカーソルのアイコン（なければ -1）。
        private int HighlightedIcon()
        {
            int focus = FocusSlot;
            return focus >= 0 && _slots[focus].Joined && !IsWaiting(focus) ? CursorIndex(focus) : -1;
        }

        /// <summary>slot の人の色（ローカル対戦のチーム対戦ならチームの色）。</summary>
        public Color PlayerColor(int slot)
        {
            if (Mode == SelectMode.Local && _teamMode && _slots[slot].Joined)
            {
                return Airerage.Runtime.Presentation.TeamColors.Of(_slots[slot].Team);
            }
            return slot < _colors.Length ? Airerage.Runtime.Presentation.TeamColors.Player(slot, _colors[slot]) : Color.white;
        }

        /// <summary>
        /// 全員そろったか（ローカル対戦・ネットワーク対戦で、参加している人が全員 READY。ローカル対戦は始められる人数のとき。D-89 の C17）。
        /// </summary>
        public bool AllReady
        {
            get
            {
                if (Mode == SelectMode.Single || JoinedCount == 0)
                {
                    return false;
                }
                return AllJoinedReady() && (Mode != SelectMode.Local || CanStartLocal);
            }
        }

        /// <summary>技の説明を出しているか（せり出している途中も含む）と、そのキャラクター（テスト用）。</summary>
        public bool DetailsOpen => _detailsSlot >= 0;
        public string ShownDetailName => _detailName.text;
        public string ShownSkillName(int index) => _skillNames[index].text;
        public string ShownSkillDescription(int index) => DescriptionOf(_skillDescriptions[index]);
        public string ShownSkillCooldown(int index) => _skillCooldowns[index].text;

        // 折り返しの決まりで出した文の、改行を入れる前の文（なければ出している文）。
        private static string DescriptionOf(Text text)
        {
            LineBreakText wrapper = text.GetComponent<LineBreakText>();
            return wrapper != null ? wrapper.Value : text.text;
        }

        // 1 人分の枠。
        private sealed class Slot
        {
            public bool Joined;
            public bool Remote;
            public InputDevice Key;
            public InputDevice[] Devices = new InputDevice[0];
            public string DeviceName = string.Empty;
            public int Character;
            public bool Ready;

            // RANDOM のルーレット（D-89 の C18）: 回っている途中か、行き先、今いるアイコン、移った回数、次に移る時刻。
            public bool Rolling;
            public int RollResult;
            public int RollShown;
            public int RollHop;
            public float RollNextAt;

            // チーム対戦のチーム（ローカル対戦。1〜4。T9-6）。
            public byte Team = 1;

            // 衣装の色違い（CharacterPalettes の番号。V-14）。
            public int Palette;
        }

        // 機器のまとまり 1 つの、このフレームの操作。
        private struct Intent
        {
            public bool Confirm;
            public bool Back;
            public bool Details;
            public bool ToggleTime;
            public bool ToggleMode;
            public bool CycleTeam;
            public bool CycleCpu;
            public int PaletteStep;
            public int Dx;
            public int Dy;

            public bool Any => Confirm || Back || Details || ToggleTime || ToggleMode || CycleTeam || CycleCpu || PaletteStep != 0 || Dx != 0 || Dy != 0;
        }

        private void Awake()
        {
            int skills = SkillSlots.Length;
            if (_roster == null || _icons.Length != _roster.Count + 1 || _columns < 1
                || _cursors.Length != MaxPlayers || _cursorTags.Length != MaxPlayers || _corners.Length != MaxPlayers
                || _cornerPlates.Length != MaxPlayers || _cornerDevices.Length != MaxPlayers || _cornerLogos.Length != MaxPlayers
                || _cornerNames.Length != MaxPlayers || _cornerTags.Length != MaxPlayers || _cornerStates.Length != MaxPlayers
                || _details == null || _detailName == null || _detailTags == null
                || _skillNames.Length != skills || _skillDescriptions.Length != skills || _skillCooldowns.Length != skills
                || _showcase == null || _showDiamond == null || _showLogo == null || _showQuestion == null
                || _showName == null || _showTags == null || _showSkillKeys.Length != skills || _showSkillNames.Length != skills)
            {
                Debug.LogError($"{name}: キャラクターの一覧・アイコン（{_icons.Length}）・カーソル・プレイヤーの札・技の説明・右の大きな表示がそろっていません", this);
                enabled = false;
                return;
            }
            foreach (CharacterIcon icon in _icons)
            {
                icon.Hovered += OnIconHovered;
                icon.Clicked += OnIconClicked;
            }
            _iconHomes = new Vector2[_icons.Length];
            for (int i = 0; i < _icons.Length; i++)
            {
                _iconHomes[i] = _icons[i].Rect.anchoredPosition;
            }
            _showNameHome = _showName.rectTransform.anchoredPosition;
            foreach (Transform part in _showcase)
            {
                // モデルの絵と名前（下の AnimateShowcase が自分で動かす）のほかは、まとめて動かす。
                if (part != _showName.transform && (_stage == null || part.name != "Model"))
                {
                    _showParts.Add((RectTransform)part);
                    _showHomes.Add(((RectTransform)part).anchoredPosition);
                }
            }
            _iconOptions = new MenuOption[_icons.Length];
            for (int i = 0; i < _icons.Length; i++)
            {
                _iconOptions[i] = _icons[i].GetComponent<MenuOption>();
            }
            UseJapaneseFont();
        }

        // ハッシュタグと技の名前・クールタイムを、日本語なら日本語の字体（M PLUS 1）で、英語なら英字の字体（Orbitron）で書く（太さは
        // そのまま。言語はオプションの LANGUAGE。2026-10-27）。技の説明は文なので、どちらの言語でも M PLUS 1（ビルダーが設定する）。
        private void UseJapaneseFont()
        {
            _language = GameSettings.LoadLanguage();
            bool ja = _language == GameLanguage.Japanese;
            _detailTags.font = GameFonts.Switch(_detailTags.font, ja);
            _showTags.font = GameFonts.Switch(_showTags.font, ja);
            foreach (Text skill in _showSkillNames)
            {
                skill.font = GameFonts.Switch(skill.font, ja);
            }
            foreach (Text tags in _cornerTags)
            {
                tags.font = GameFonts.Switch(tags.font, ja);
            }
            for (int i = 0; i < SkillSlots.Length; i++)
            {
                _skillNames[i].font = GameFonts.Switch(_skillNames[i].font, ja);
                _skillCooldowns[i].font = GameFonts.Switch(_skillCooldowns[i].font, ja);
            }
        }

        /// <summary>トレーニング: 1P だけで出す（カーソルは initial のキャラクター）。</summary>
        public void ShowSingle(int initial)
        {
            Open(SelectMode.Single);
            ClearSlots();
            Slot slot = _slots[0];
            slot.Joined = true;
            slot.Character = _roster.Clamp(initial);
            slot.Palette = InitialPalette(0, slot.Character);
            slot.DeviceName = "TRAINING";
            Refresh();
        }

        /// <summary>
        /// ローカル対戦: 出す。reset なら参加をやり直す（メインメニューから）。そうでなければ参加した人とキャラクターを残し、READY だけを
        /// 外す（ステージ選択から戻ったとき）。
        /// </summary>
        public void ShowLocal(bool reset)
        {
            Open(SelectMode.Local);
            if (reset)
            {
                ClearSlots();
                _timed = true;
                _teamMode = false;
                _cpuCount = 0;
            }
            foreach (Slot slot in _slots)
            {
                slot.Ready = false;
            }
            Refresh();
        }

        /// <summary>
        /// ローカル対戦: 試合の結果から戻ったときに出す（docs/15 T6-8）。players の人（機器）とキャラクターで参加した状態にし、READY は外す。
        /// 今はつながっていない機器の人は入れない。
        /// </summary>
        public void ShowLocal(IReadOnlyList<LocalPlayerSetup> players, bool timed)
        {
            Open(SelectMode.Local);
            ClearSlots();
            _timed = timed;
            _teamMode = false;
            _cpuCount = 0;
            int index = 0;
            foreach (LocalPlayerSetup player in players)
            {
                // 前の試合のチーム対戦と CPU の数を引き継ぐ。
                _teamMode |= player.Team != 0;
                if (player.IsCpu)
                {
                    _cpuCount++;
                    continue;
                }
                if (index >= MaxLocalPlayers || player.Devices.Length == 0 || !player.Devices[0].added)
                {
                    continue;
                }
                Slot slot = _slots[index++];
                slot.Joined = true;
                slot.Key = player.Devices[0];
                slot.Devices = player.Devices;
                slot.DeviceName = player.DeviceName;
                slot.Character = _roster.Clamp(player.Character);
                slot.Palette = CharacterPalettes.Clamp(player.Palette);
                slot.Team = player.Team != 0 ? player.Team : (byte)1;
                slot.Ready = false;
            }
            ClampCpus();
            Refresh();
        }

        /// <summary>ネットワーク対戦: 自分の番号 localSlot の枠を、この PC の機器で操作する（カーソルは initial のキャラクター）。</summary>
        public void ShowNetwork(int localSlot, int initial)
        {
            Open(SelectMode.Network);
            ClearSlots();
            _localSlot = Mathf.Clamp(localSlot, 0, MaxPlayers - 1);
            Slot slot = _slots[_localSlot];
            slot.Joined = true;
            slot.Character = _roster.Clamp(initial);
            slot.Palette = InitialPalette(_localSlot, slot.Character);
            slot.DeviceName = "YOU";
            NetworkPaletteChanged?.Invoke(slot.Palette);
            Refresh();
        }

        /// <summary>ネットワーク対戦: ほかの人の枠（つながっているか、名前、カーソルのキャラクター、READY か）。自分の枠は変えない。</summary>
        public void SetRemote(int slotIndex, bool connected, string playerName, int character, bool ready)
        {
            if (Mode != SelectMode.Network || slotIndex < 0 || slotIndex >= MaxPlayers || slotIndex == _localSlot)
            {
                return;
            }
            Slot slot = _slots[slotIndex];
            int clamped = connected ? _roster.Clamp(character) : 0;
            string deviceName = string.IsNullOrEmpty(playerName) ? $"P{slotIndex + 1}" : playerName;
            if (slot.Joined == connected && slot.Character == clamped && slot.Ready == ready && slot.DeviceName == deviceName)
            {
                return;
            }
            slot.Joined = connected;
            slot.Remote = true;
            slot.Character = clamped;
            slot.Ready = connected && ready;
            slot.DeviceName = deviceName;
            Refresh();
        }

        /// <summary>ネットワーク対戦: 自分の READY をそろえる（ホストが外したときなど。NetworkReadyChanged は出さない）。</summary>
        public void SetLocalReady(bool ready)
        {
            if (Mode != SelectMode.Network || _slots[_localSlot].Ready == ready)
            {
                return;
            }
            _slots[_localSlot].Ready = ready;
            Refresh();
        }

        public void Hide()
        {
            _activeFromFrame = int.MaxValue;
            _detailsSlot = -1;
            _detailsOpen = 0f;
            StopPreview();
            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            StopPreview();
            HideStage();
        }

        private void HideStage()
        {
            if (_stage != null)
            {
                _stage.Hide();
            }
        }

        /// <summary>大きな 3D モデルの舞台（テストと撮影用。なければ null）。</summary>
        public SelectModelStage ModelStage => _stage;

        // 決めてから次の画面へ進むまでの時間: 決定の動きのあるキャラクターは、見せ終わるまで（もう一度決定を押すと、すぐ進む）。
        private float DecideHold(int slotIndex)
        {
            int character = _slots[slotIndex].Character;
            float motion = _stage != null && character < Count ? _stage.DecideSeconds(_roster.Get(character)) : 0f;
            return motion > 0f ? Mathf.Max(SingleHoldSeconds, motion + DecideTailSeconds) : SingleHoldSeconds;
        }

        /// <summary>技の説明を出すか引っ込める（slot の人のカーソルのキャラクター。同じ人がもう一度押したら引っ込める）。</summary>
        public void ToggleDetails(int slot)
        {
            _detailsSlot = _detailsSlot == slot ? -1 : slot;
            if (_detailsSlot >= 0)
            {
                ShowDetails(_slots[_detailsSlot].Character);
            }
            UiSounds.Find().Play(SoundId.UiMove);
        }

        // 開いたボタンで決まらないよう、受け付けるのは次のフレームから。
        private void Open(SelectMode mode)
        {
            gameObject.SetActive(true);
            Mode = mode;
            _profile = ProfileStore.Default.Load();
            UseJapaneseFont();
            _detailsSlot = -1;
            _detailsOpen = 0f;
            _confirmAt = -1f;
            _lingerSlot = -1;
            _allReadySince = -1f;
            _activeFromFrame = Time.frameCount + 1;
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void ClearSlots()
        {
            foreach (Slot slot in _slots)
            {
                slot.Joined = false;
                slot.Remote = false;
                slot.Key = null;
                slot.Devices = new InputDevice[0];
                slot.DeviceName = string.Empty;
                slot.Character = 0;
                slot.Palette = 0;
                slot.Ready = false;
                slot.Rolling = false;
            }
        }

        // 操作の説明を出した機器（U-8）。
        private PromptDevice _hintDevice = PromptDevice.Auto;

        private void Update()
        {
            UpdateDetailsSlide();
            AnimateShowcase();
            // 機器を替えたら、操作の説明を出し直す（U-8。1 人で選ぶ画面だけ）。
            if (_hint != null && Mode != SelectMode.Local && _hintDevice != InputPrompts.Active)
            {
                ShowHint();
            }
            if (Time.frameCount < _activeFromFrame)
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                Handle(keyboard, ReadKeyboard(keyboard));
            }
            foreach (Gamepad gamepad in Gamepad.all)
            {
                Handle(gamepad, ReadGamepad(gamepad));
            }
            UpdateRolls();
            if (_lingerSlot >= 0 && Time.unscaledTime >= _lingerUntil)
            {
                StopLinger();
            }
            if (_confirmAt >= 0f && Time.unscaledTime >= _confirmAt)
            {
                FireSingle();
            }
            // ローカル対戦: 全員が READY になったら、全員そろった帯を見せてから進む（その間に戻ると取り消し。D-89 の C17）。
            if (isActiveAndEnabled && Mode == SelectMode.Local && CanStartLocal && AllJoinedReady())
            {
                if (_allReadySince < 0f)
                {
                    _allReadySince = Time.unscaledTime;
                }
                else if (Time.unscaledTime - _allReadySince >= AllReadyHoldSeconds && (_lingerSlot < 0 || Time.unscaledTime >= _lingerUntil))
                {
                    _allReadySince = -1f;
                    LocalConfirmed?.Invoke(LocalPlayers(), _timed);
                }
            }
            else
            {
                _allReadySince = -1f;
            }
        }

        // カーソル（プレイヤーの印）は、選んで右へ動いた札についていく（メインメニューと同じ札の動き）。
        private void LateUpdate()
        {
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (_cursors.Length > i && _cursors[i].gameObject.activeSelf)
                {
                    BadgeLayout(i, out Vector2 offset, out _);
                    _cursors[i].anchoredPosition = _icons[CursorIndex(i)].Rect.anchoredPosition + offset;
                }
            }
        }

        // RANDOM のルーレット（D-89 の C18）: カーソルがアイコンの上を速く回ってから、だんだん遅くなって、先に決めたキャラクターで止まる。
        private void UpdateRolls()
        {
            float now = Time.unscaledTime;
            bool changed = false;
            for (int i = 0; i < MaxPlayers; i++)
            {
                Slot slot = _slots[i];
                if (!slot.Rolling || now < slot.RollNextAt)
                {
                    continue;
                }
                slot.RollHop++;
                changed = true;
                if (slot.RollHop > RollHops)
                {
                    slot.Rolling = false;
                    SetCharacter(i, slot.RollResult, quiet: true);
                    Lock(i);
                    continue;
                }
                if (slot.RollHop == RollHops)
                {
                    slot.RollShown = slot.RollResult;
                }
                else
                {
                    int next = UnityEngine.Random.Range(0, Count - 1);
                    slot.RollShown = next >= slot.RollShown ? next + 1 : next;
                }
                float k = (float)slot.RollHop / RollHops;
                slot.RollNextAt = now + 0.05f + 0.19f * k * k;
                UiSounds.Find().Play(SoundId.UiMove);
            }
            if (changed)
            {
                Refresh();
            }
        }

        private void StopLinger()
        {
            _lingerSlot = -1;
            Refresh();
        }

        // トレーニング・シングルモード: 決定の演出を見せた後で（または、もう一度決定を押したら）次の画面へ。
        private void FireSingle()
        {
            _confirmAt = -1f;
            if (Mode == SelectMode.Single && _slots[0].Ready)
            {
                Confirmed?.Invoke(_slots[0].Character);
            }
        }

        private static Intent ReadKeyboard(Keyboard k)
        {
            return new Intent
            {
                Confirm = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame,
                Back = k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame,
                Details = k.f1Key.wasPressedThisFrame,
                ToggleTime = k.tKey.wasPressedThisFrame,
                ToggleMode = k.mKey.wasPressedThisFrame,
                CycleTeam = k.qKey.wasPressedThisFrame,
                CycleCpu = k.cKey.wasPressedThisFrame,
                PaletteStep = k.zKey.wasPressedThisFrame ? -1 : k.xKey.wasPressedThisFrame ? 1 : 0,
                Dx = Pressed(k.aKey, k.leftArrowKey) ? -1 : Pressed(k.dKey, k.rightArrowKey) ? 1 : 0,
                Dy = Pressed(k.wKey, k.upArrowKey) ? -1 : Pressed(k.sKey, k.downArrowKey) ? 1 : 0,
            };
        }

        private static Intent ReadGamepad(Gamepad g)
        {
            return new Intent
            {
                Confirm = g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame,
                Back = g.buttonEast.wasPressedThisFrame,
                Details = g.selectButton.wasPressedThisFrame,
                ToggleTime = g.buttonNorth.wasPressedThisFrame,
                ToggleMode = g.buttonWest.wasPressedThisFrame,
                CycleTeam = g.rightShoulder.wasPressedThisFrame,
                CycleCpu = g.leftShoulder.wasPressedThisFrame,
                PaletteStep = g.leftTrigger.wasPressedThisFrame ? -1 : g.rightTrigger.wasPressedThisFrame ? 1 : 0,
                Dx = Pressed(g.dpad.left, g.leftStick.left) ? -1 : Pressed(g.dpad.right, g.leftStick.right) ? 1 : 0,
                Dy = Pressed(g.dpad.up, g.leftStick.up) ? -1 : Pressed(g.dpad.down, g.leftStick.down) ? 1 : 0,
            };
        }

        private static bool Pressed(ButtonControl a, ButtonControl b)
        {
            return a.wasPressedThisFrame || b.wasPressedThisFrame;
        }

        // 機器のまとまり 1 つ（キーボード＋マウス、ゲームパッド）の操作を、その人の枠に効かせる。
        private void Handle(InputDevice key, Intent intent)
        {
            if (!isActiveAndEnabled || !intent.Any)
            {
                return;
            }
            int slotIndex;
            switch (Mode)
            {
                case SelectMode.Single:
                    slotIndex = 0;
                    break;
                case SelectMode.Network:
                    slotIndex = _localSlot;
                    break;
                default:
                    slotIndex = Array.FindIndex(_slots, s => s.Joined && s.Key == key);
                    if (slotIndex < 0)
                    {
                        if (intent.Confirm)
                        {
                            Join(key);
                        }
                        else if (intent.Back && JoinedCount == 0)
                        {
                            Cancelled?.Invoke();
                        }
                        return;
                    }
                    break;
            }
            Slot slot = _slots[slotIndex];
            // ローカル対戦は 1P から順に 1 人ずつ決める（番でない人はカーソルを動かせない。2026-11-14）。
            bool myTurn = Mode != SelectMode.Local || slotIndex == ActiveSlot;
            if (intent.Details)
            {
                ToggleDetails(Mode == SelectMode.Local && FocusSlot >= 0 ? FocusSlot : slotIndex);
            }
            if (intent.ToggleTime && Mode == SelectMode.Local)
            {
                _timed = !_timed;
                UiSounds.Find().Play(SoundId.UiMove);
            }
            if (Mode == SelectMode.Local)
            {
                HandleLocalSettings(slotIndex, intent);
            }
            if (myTurn || intent.Back)
            {
                // 次の人が動かしたら（または取り消したら）、決めた人の動きを見せるのをやめて、番の人の表示に替える。
                _lingerSlot = -1;
            }
            if (intent.Back)
            {
                Back(slotIndex);
            }
            else if (slot.Rolling)
            {
                // ルーレットの途中は、戻る（取り消し）だけ。
            }
            else if (!myTurn)
            {
                // 順番待ち（READY の人も、取り消すまでは動かせない）。
            }
            else if (intent.Confirm && !slot.Ready)
            {
                Confirm(slotIndex);
            }
            else if (intent.Confirm && Mode == SelectMode.Single && _confirmAt >= 0f)
            {
                // 決定の演出の途中にもう一度押したら、すぐ進む。
                FireSingle();
            }
            else if (intent.PaletteStep != 0 && !slot.Ready)
            {
                StepPalette(slotIndex, intent.PaletteStep);
            }
            else if ((intent.Dx != 0 || intent.Dy != 0) && !slot.Ready)
            {
                SetCharacter(slotIndex, Move(slot.Character, intent.Dx, intent.Dy));
            }
            Refresh();
        }

        private void Join(InputDevice key)
        {
            int free = Array.FindIndex(_slots, s => !s.Joined);
            if (free < 0 || free >= MaxLocalPlayers)
            {
                return;
            }
            var devices = new List<InputDevice> { key };
            if (key is Keyboard && Mouse.current != null)
            {
                devices.Add(Mouse.current);
            }
            Slot slot = _slots[free];
            slot.Joined = true;
            slot.Key = key;
            slot.Devices = devices.ToArray();
            slot.DeviceName = key is Keyboard ? "KEYBOARD" : $"GAMEPAD {GamepadNumber(key)}";
            // 最初の人は前に選んだキャラクター（トレーニングと同じ）、ほかは番号の順。
            slot.Character = JoinedCount == 1
                ? _roster.Clamp(PlayerPrefs.GetInt(CharacterRoster.SelectedPreferenceKey, 0))
                : free % _roster.Count;
            slot.Palette = InitialPalette(free, slot.Character);
            slot.Ready = false;
            // チーム対戦なら、人数の少ないほう（RED と BLUE）に入る。参加して人と CPU が上限を超えたら CPU を減らす。
            int red = 0;
            int blue = 0;
            foreach (Slot other in _slots)
            {
                if (other.Joined && other != slot)
                {
                    red += other.Team == 1 ? 1 : 0;
                    blue += other.Team == 2 ? 1 : 0;
                }
            }
            slot.Team = (byte)(red <= blue ? 1 : 2);
            ClampCpus();
            UiSounds.Find().Play(SoundId.UiConfirm);
            Refresh();
        }

        private static int GamepadNumber(InputDevice gamepad)
        {
            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                if (Gamepad.all[i] == gamepad)
                {
                    return i + 1;
                }
            }
            return 1;
        }

        private void Confirm(int slotIndex)
        {
            Slot slot = _slots[slotIndex];
            if (slot.Rolling)
            {
                return;
            }
            if (slot.Character == RandomIndex && Count > 1)
            {
                // RANDOM: 行き先をここで決めて、ルーレットを回す（D-89 の C18）。止まったら決める（ネットワーク対戦では、止まってから
                // 決めたキャラクターをほかの人へ知らせ、準備完了にする）。
                slot.Rolling = true;
                slot.RollResult = UnityEngine.Random.Range(0, Count);
                slot.RollHop = 0;
                slot.RollShown = RandomIndex;
                slot.RollNextAt = Time.unscaledTime;
                UiSounds.Find().Play(SoundId.UiConfirm);
                return;
            }
            if (slot.Character == RandomIndex)
            {
                SetCharacter(slotIndex, UnityEngine.Random.Range(0, Count), quiet: true);
            }
            Lock(slotIndex);
        }

        // 決める（READY）。トレーニング・シングルモードは、決定の演出を見せてから次の画面へ（SingleHoldSeconds）。
        private void Lock(int slotIndex)
        {
            Slot slot = _slots[slotIndex];
            UiSounds.Find().Play(SoundId.UiCharacterDecide);
            slot.Ready = true;
            RememberPalette(slotIndex);
            // 決めた札がつぶれて戻り、光って火花が散る（メインメニューの札と同じ決定の演出 B10）。
            if (slot.Character < _iconOptions.Length && _iconOptions[slot.Character] != null)
            {
                _iconOptions[slot.Character].Punch();
            }
            switch (Mode)
            {
                case SelectMode.Single:
                    _confirmAt = Time.unscaledTime + DecideHold(slotIndex);
                    break;
                case SelectMode.Local:
                    float hold = DecideHold(slotIndex);
                    _lingerSlot = hold > SingleHoldSeconds ? slotIndex : -1;
                    _lingerUntil = Time.unscaledTime + hold;
                    break;
                case SelectMode.Network:
                    NetworkReadyChanged?.Invoke(true);
                    break;
            }
            Refresh();
        }

        private void Back(int slotIndex)
        {
            Slot slot = _slots[slotIndex];
            UiSounds.Find().Play(SoundId.UiMove);
            if (slot.Rolling)
            {
                // ルーレットを止める（RANDOM のまま）。
                slot.Rolling = false;
                return;
            }
            if (slot.Ready)
            {
                slot.Ready = false;
                if (Mode == SelectMode.Single)
                {
                    _confirmAt = -1f;
                }
                if (Mode == SelectMode.Network)
                {
                    NetworkReadyChanged?.Invoke(false);
                }
                return;
            }
            if (Mode == SelectMode.Local && slotIndex == ActiveSlot)
            {
                // 番の人の戻る: 前の人の決定を取り消して、前の人の番に戻す（前の人がいなければ抜ける）。
                for (int j = slotIndex - 1; j >= 0; j--)
                {
                    if (_slots[j].Joined && _slots[j].Ready)
                    {
                        _slots[j].Ready = false;
                        return;
                    }
                }
            }
            if (Mode == SelectMode.Local)
            {
                // 抜ける（後ろの人の番号を詰める。試合の番号と同じになるように）。
                for (int j = slotIndex; j < MaxPlayers - 1; j++)
                {
                    _slots[j] = _slots[j + 1];
                }
                _slots[MaxPlayers - 1] = new Slot();
                _detailsSlot = _detailsSlot == slotIndex ? -1 : _detailsSlot > slotIndex ? _detailsSlot - 1 : _detailsSlot;
                return;
            }
            Cancelled?.Invoke();
        }

        private void SetCharacter(int slotIndex, int character, bool quiet = false)
        {
            Slot slot = _slots[slotIndex];
            if (slot.Character == character)
            {
                return;
            }
            slot.Character = character;
            // 色は、そのキャラクターで前に選んだ色（プロフィールの持ち主の枠だけ。ほかは いつもの色）から。
            slot.Palette = InitialPalette(slotIndex, character);
            if (!quiet)
            {
                UiSounds.Find().Play(SoundId.UiMove);
            }
            // RANDOM にいる間は、ほかの人には前のキャラクターのまま見せる（決めたときに知らせる）。
            if (Mode == SelectMode.Network && slotIndex == _localSlot && character != RandomIndex)
            {
                NetworkHovered?.Invoke(character);
                NetworkPaletteChanged?.Invoke(slot.Palette);
            }
            if (_detailsSlot == slotIndex)
            {
                ShowDetails(character);
            }
        }

        // プロフィール（色違いを使えるか。開くたびに読み直す）。
        private PlayerProfile _profile = new PlayerProfile();

        /// <summary>枠 slotIndex の衣装の色違い（CharacterPalettes の番号。テスト用）。</summary>
        public int PaletteOf(int slotIndex) => slotIndex >= 0 && slotIndex < _slots.Length ? _slots[slotIndex].Palette : 0;

        /// <summary>
        /// 色違いをプロフィールに残す枠か（トレーニング・シングルは 1P、ネットワーク対戦は自分、ローカル対戦は 1P。この PC の持ち主として扱う）。
        /// </summary>
        private bool ProfileSlot(int slotIndex)
        {
            return Mode == SelectMode.Network ? slotIndex == _localSlot : slotIndex == 0;
        }

        // キャラクター character にしたときの初めの色（プロフィールの持ち主の枠は前に選んだ色、ほかは いつもの色）。
        private int InitialPalette(int slotIndex, int character)
        {
            if (character < 0 || character >= Count || !ProfileSlot(slotIndex))
            {
                return 0;
            }
            CharacterConfigAsset asset = _roster.Get(character);
            return CharacterPalettes.HasColors(asset) ? _profile.ColorOf(asset.name) : 0;
        }

        /// <summary>
        /// 枠 slotIndex の色違いを、使える色の中で step（+1 ／ -1）だけ回す（RANDOM と色違いのないキャラクターでは何もしない）。
        /// </summary>
        public void StepPalette(int slotIndex, int step)
        {
            Slot slot = _slots[slotIndex];
            if (slot.Character < 0 || slot.Character >= Count || slot.Rolling)
            {
                return;
            }
            CharacterConfigAsset asset = _roster.Get(slot.Character);
            if (!CharacterPalettes.HasColors(asset))
            {
                return;
            }
            int next = CharacterPalettes.Step(_profile, asset.name, slot.Palette, step);
            if (next == slot.Palette)
            {
                return;
            }
            slot.Palette = next;
            UiSounds.Find().Play(SoundId.UiMove);
            if (Mode == SelectMode.Network && slotIndex == _localSlot)
            {
                NetworkPaletteChanged?.Invoke(next);
            }
            Refresh();
        }

        // 決めた色を、次からの初めの色としてプロフィールに残す（持ち主の枠だけ。変わったときだけ書く）。
        private void RememberPalette(int slotIndex)
        {
            Slot slot = _slots[slotIndex];
            if (!ProfileSlot(slotIndex) || slot.Character < 0 || slot.Character >= Count)
            {
                return;
            }
            CharacterConfigAsset asset = _roster.Get(slot.Character);
            if (!CharacterPalettes.HasColors(asset) || _profile.ColorOf(asset.name) == slot.Palette)
            {
                return;
            }
            ProfileStore store = ProfileStore.Default;
            PlayerProfile saved = store.Load();
            if (saved.ChooseColor(asset.name, slot.Palette))
            {
                store.Save(saved);
                _profile = saved;
            }
        }

        /// <summary>プロフィールに残した、キャラクター character の色（シングルモード・タイムアタックの自分の色）。</summary>
        public int SavedPaletteOf(int character)
        {
            if (character < 0 || character >= Count)
            {
                return 0;
            }
            CharacterConfigAsset asset = _roster.Get(character);
            return CharacterPalettes.HasColors(asset) ? ProfileStore.Default.Load().ColorOf(asset.name) : 0;
        }

        /// <summary>
        /// アイコンの並び（横に columns 個ずつ、count 個）で、index から (dx, dy) だけ動いた先（端は反対側へ回る。最後の行が短いときは、
        /// その行の中で回る）。
        /// </summary>
        public static int MoveInGrid(int index, int dx, int dy, int count, int columns)
        {
            if (count <= 0)
            {
                return 0;
            }
            columns = Mathf.Clamp(columns, 1, count);
            int rows = (count + columns - 1) / columns;
            int row = index / columns;
            int column = index % columns;
            if (dy != 0)
            {
                row = (row + dy + rows) % rows;
                int rowLength = Mathf.Min(columns, count - row * columns);
                column = Mathf.Min(column, rowLength - 1);
            }
            if (dx != 0)
            {
                int rowLength = Mathf.Min(columns, count - row * columns);
                column = (column + dx + rowLength) % rowLength;
            }
            return row * columns + column;
        }

        private int Move(int index, int dx, int dy)
        {
            // 縦 1 列の一覧（D-95 の L3）では、左右も前後へ動かす（右・下で次、左・上で前）。
            if (_columns == 1 && dy == 0)
            {
                dy = dx;
            }
            return MoveInGrid(index, 0, dy, _icons.Length, _columns);
        }

        // マウス: 乗せたアイコンへ、マウスを持つ人のカーソルを動かす。
        private void OnIconHovered(int character)
        {
            int slotIndex = MouseSlot();
            if (slotIndex < 0 || _slots[slotIndex].Ready || _slots[slotIndex].Rolling || Time.frameCount < _activeFromFrame || IsWaiting(slotIndex))
            {
                return;
            }
            SetCharacter(slotIndex, character);
            Refresh();
        }

        private void OnIconClicked(int character)
        {
            int slotIndex = MouseSlot();
            if (slotIndex < 0 || _slots[slotIndex].Ready || _slots[slotIndex].Rolling || Time.frameCount < _activeFromFrame || IsWaiting(slotIndex))
            {
                return;
            }
            SetCharacter(slotIndex, character);
            Confirm(slotIndex);
            Refresh();
        }

        // マウスで操作する枠（トレーニングは 1P、ネットワークは自分、ローカルはキーボードの人。いなければ -1）。
        private int MouseSlot()
        {
            switch (Mode)
            {
                case SelectMode.Single:
                    return 0;
                case SelectMode.Network:
                    return _localSlot;
                default:
                    return Array.FindIndex(_slots, s => s.Joined && s.Key is Keyboard);
            }
        }

        private bool AllJoinedReady()
        {
            foreach (Slot slot in _slots)
            {
                if (slot.Joined && !slot.Ready)
                {
                    return false;
                }
            }
            return true;
        }

        // 画面の下の操作の説明（ローカル対戦は参加の操作も。1 人で選ぶ画面は最後に触った機器のキー ／ ボタンだけ。U-8）。
        private void ShowHint()
        {
            if (_hint == null)
            {
                return;
            }
            if (Mode == SelectMode.Local)
            {
                LocalizedText.Show(_hint,
                    "ENTER / A: JOIN, READY     ESC / B: BACK     F1 / SELECT: DETAILS     T / Y: TIME LIMIT     Z X / LT RT: COLOR\n"
                    + "M / X: MODE (FREE FOR ALL / TEAM)     C / LB: CPU     Q / RB: MY TEAM",
                    "Enter ／ A: 参加・決定　　Esc ／ B: 戻る　　F1 ／ SELECT: 技の説明　　T ／ Y: 制限時間　　Z X ／ LT RT: 色\n"
                    + "M ／ X: 個人戦 ／ チーム対戦　　C ／ LB: CPU の数　　Q ／ RB: 自分のチーム");
            }
            else
            {
                // 1 人で選ぶ画面は、最後に触った機器のキー ／ ボタンだけを出す（U-8。ローカル対戦は機器が人ごとに違うので両方）。
                LocalizedText.ShowPrompt(_hint, "ENTER / A: OK     ESC / B: BACK     F1 / SELECT: DETAILS     Z X / LT RT: COLOR",
                    "Enter ／ A: 決定　　Esc ／ B: 戻る　　F1 ／ SELECT: 技の説明　　Z X ／ LT RT: 色");
                _hintDevice = InputPrompts.Active;
            }
        }

        private void Refresh()
        {
            bool compact = Compact;
            for (int i = 0; i < MaxPlayers; i++)
            {
                _corners[i].transform.localScale = Vector3.one * (compact ? CompactCornerScale : PlateScale);
                CornerRect(i).anchoredPosition = CornerHome(i);
                RefreshCorner(i);
                RefreshCursor(i);
            }
            // 名前の札: 右の大きな表示の人のカーソルの札を、メインメニューの札と同じように選んだ見た目にする。
            int highlighted = HighlightedIcon();
            for (int i = 0; i < _iconOptions.Length; i++)
            {
                if (_iconOptions[i] != null)
                {
                    _iconOptions[i].SetHighlighted(i == highlighted);
                }
            }
            RefreshBackdrop();
            RefreshShowcase();
            ShowHint();
            if (_timeLimit != null)
            {
                _timeLimit.text = Mode == SelectMode.Local ? LocalSettingsText() : string.Empty;
            }
            if (_message != null)
            {
                _message.text = MessageText();
            }
        }

        // ローカル対戦の設定の行（時間の制限・個人戦かチーム対戦か・CPU の数と、チーム対戦なら CPU のチーム）。
        private string LocalSettingsText()
        {
            string text = $"TIME LIMIT: {(_timed ? "ON" : "OFF")}     MODE: {(_teamMode ? "TEAM" : "FREE FOR ALL")}     CPU: {_cpuCount}";
            if (_teamMode && _cpuCount > 0)
            {
                byte[] teams = CpuTeams();
                var parts = new List<string>();
                for (int t = 1; t <= TeamColorsCount; t++)
                {
                    int n = Array.FindAll(teams, x => x == t).Length;
                    if (n > 0)
                    {
                        parts.Add($"{Airerage.Runtime.Presentation.TeamColors.NameOf(t)} {n}");
                    }
                }
                text += $" ({string.Join(" / ", parts)})";
            }
            return text;
        }

        // 知らせはチーム対戦の注意だけ。参加の案内・番の人・ネットワーク対戦のだれを待っているかは、下の札（Enter ／ A で参加・WAITING・
        // SELECTING・READY!）と下の帯の操作の説明にあるので出さない（右に浮いて見えた。2026-11-16 のユーザーの要望）。
        private string MessageText()
        {
            return Mode == SelectMode.Local ? LocalProblem() ?? string.Empty : string.Empty;
        }

        /// <summary>
        /// 5 人以上の枠を出しているか（ネットワーク対戦で 5P〜8P のだれかがいる）。そのときは四隅の枠を縮めて 2 枚ずつ並べる
        /// （1P〜4P の内側に 5P〜8P）。4 人までは今までと同じ 4 枚。
        /// </summary>
        public bool Compact
        {
            get
            {
                if (Mode != SelectMode.Network)
                {
                    return false;
                }
                for (int i = MaxLocalPlayers; i < MaxPlayers; i++)
                {
                    if (_slots[i].Joined)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        private static Slot[] NewSlots()
        {
            var slots = new Slot[MaxPlayers];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = new Slot();
            }
            return slots;
        }

        private void RefreshCorner(int i)
        {
            Slot slot = _slots[i];
            bool shown = (Mode != SelectMode.Single || i == 0) && (i < MaxLocalPlayers || Compact);
            _corners[i].SetActive(shown);
            if (!shown)
            {
                return;
            }
            Color color = i < _colors.Length ? Airerage.Runtime.Presentation.TeamColors.Player(i, _colors[i]) : Color.white;
            if (!slot.Joined)
            {
                _cornerPlates[i].color = EmptyFill;
                _cornerPlates[i].BorderColor = EmptyBorder;
                _cornerDevices[i].text = string.Empty;
                _cornerLogos[i].enabled = false;
                _cornerNames[i].text = string.Empty;
                _shownNames[i] = string.Empty;
                _cornerTags[i].text = string.Empty;
                _cornerStates[i].text = Mode == SelectMode.Local ? Loc.T("PRESS ENTER / A", "Enter ／ A で参加") : "EMPTY";
                _cornerStates[i].color = new Color(1f, 1f, 1f, 0.5f);
                return;
            }
            _cornerPlates[i].color = JoinedFill;
            if (Mode == SelectMode.Local && _teamMode)
            {
                // チーム対戦: 枠はチームの色、機器の名前の横にチームの名前（T9-6）。
                color = Airerage.Runtime.Presentation.TeamColors.Of(slot.Team);
            }
            // 決めた人の札だけ、後ろにプレイヤーの色を出す。
            _cornerPlates[i].BorderColor = slot.Ready ? color : Color.clear;
            _cornerDevices[i].text = Mode == SelectMode.Local && _teamMode
                ? $"{slot.DeviceName}  {Airerage.Runtime.Presentation.TeamColors.NameOf(slot.Team)}"
                : slot.DeviceName;
            if (slot.Character == RandomIndex)
            {
                _cornerLogos[i].enabled = false;
                _cornerNames[i].text = "RANDOM";
                _shownNames[i] = "RANDOM";
                _cornerTags[i].text = _language == GameLanguage.Japanese ? "#？？？" : "#???";
            }
            else
            {
                CharacterConfigAsset character = _roster.Get(slot.Character);
                _cornerLogos[i].texture = character.Logo;
                _cornerLogos[i].enabled = character.Logo != null;
                _cornerNames[i].text = character.DisplayName;
                _shownNames[i] = character.DisplayName;
                _cornerTags[i].text = TagsText(character.TagsIn(_language));
            }
            _cornerStates[i].text = slot.Ready ? "READY!" : IsWaiting(i) ? "WAITING" : "SELECTING";
            _cornerStates[i].color = slot.Ready ? color : new Color(1f, 1f, 1f, IsWaiting(i) ? 0.45f : 0.7f);
        }

        // カーソルを出すか（ローカル対戦の順番待ちの人は出さない。番の人と、決めた人だけ）。
        private bool CursorVisible(int i) => _slots[i].Joined && (Mode != SelectMode.Single || i == 0) && !IsWaiting(i);

        // カーソル: 参加している人の、選んでいる名前の札の左に、人ごとの色の小さな札（中に「1P」など）。同じ札を選んでいる人が何人もいれば、
        // 札の高さに収まるように縮めて番号の順に縦に並べる（BadgeLayout）。決めた人の札は白い縁。
        private void RefreshCursor(int i)
        {
            Slot slot = _slots[i];
            bool shown = CursorVisible(i);
            _cursors[i].gameObject.SetActive(shown);
            if (!shown)
            {
                return;
            }
            int index = CursorIndex(i);
            RectTransform icon = _icons[index].Rect;
            RectTransform cursor = _cursors[i];
            cursor.SetParent(icon.parent, false);
            cursor.SetAsLastSibling();
            cursor.anchorMin = icon.anchorMin;
            cursor.anchorMax = icon.anchorMax;
            cursor.pivot = new Vector2(0.5f, 0.5f);
            BadgeLayout(i, out Vector2 offset, out Vector2 size);
            cursor.anchoredPosition = icon.anchoredPosition + offset;
            cursor.sizeDelta = size;
            Color color = i < _colors.Length ? Airerage.Runtime.Presentation.TeamColors.Player(i, _colors[i]) : Color.white;
            Text tag = _cursorTags[i];
            tag.text = $"{i + 1}P";
            tag.color = Color.white;
            tag.fontSize = Mathf.Max(9, Mathf.RoundToInt(size.y * 0.62f));
            tag.rectTransform.sizeDelta = size;
            var badge = cursor.GetComponent<SlantedPlate>();
            if (badge != null)
            {
                badge.color = color;
                badge.BorderColor = slot.Ready ? Color.white : Skin.Ink;
            }
        }

        /// <summary>
        /// カーソル slot の印の、名前の札の中心からのずれと大きさ。札の左の縁（高さの真ん中）から BadgeMargin だけ左に、同じ札を選んでいる
        /// 人の印を番号の順に上から並べる（札の高さに収まるように縮める。4 つを超えたら 2 列）。
        /// </summary>
        public void BadgeLayout(int slot, out Vector2 offset, out Vector2 size)
        {
            int index = CursorIndex(slot);
            int count = 0;
            int order = 0;
            for (int p = 0; p < MaxPlayers; p++)
            {
                if (!CursorVisible(p) || CursorIndex(p) != index)
                {
                    continue;
                }
                if (p == slot)
                {
                    order = count;
                }
                count++;
            }
            count = Mathf.Max(1, count);
            RectTransform icon = _icons[index].Rect;
            Vector2 plate = icon.sizeDelta;
            SlantedPlate iconPlate = icon.GetComponent<SlantedPlate>();
            float slant = iconPlate != null ? iconPlate.Slant : 0f;
            int columns = count > BadgeRowsMax ? 2 : 1;
            int rows = (count + columns - 1) / columns;
            float h = Mathf.Min(BadgeHeight, (plate.y - (rows - 1) * BadgeGap) / rows);
            float w = h * BadgeWidth / BadgeHeight;
            int column = order / rows;
            int row = order % rows;
            float plateLeft = -plate.x * 0.5f + slant * plate.y * 0.5f;
            float x = plateLeft - BadgeMargin - w * 0.5f - (columns - 1 - column) * (w + BadgeGap);
            float total = rows * h + (rows - 1) * BadgeGap;
            float y = total * 0.5f - h * 0.5f - row * (h + BadgeGap);
            offset = new Vector2(x, y);
            size = new Vector2(w, h);
        }

        // 右の大きな表示（FocusSlot の人のカーソルのキャラクター。RANDOM のルーレットの途中は回っている顔）。
        private void RefreshShowcase()
        {
            int focus = ShowcaseSlot;
            bool shown = focus >= 0 && _slots[focus].Joined;
            _showcase.gameObject.SetActive(shown);
            if (!shown)
            {
                _showIndex = -1;
                HideStage();
                return;
            }
            int index = CursorIndex(focus);
            CharacterConfigAsset character = index < Count ? _roster.Get(index) : null;
            if (_stage != null)
            {
                // 3D モデル（モデルのあるキャラクターだけ。ルーレットの途中は出さない）。
                _stage.Show(_slots[focus].Rolling ? null : character, CharacterPalettes.Clamp(_slots[focus].Palette), _slots[focus].Ready);
            }
            Color theme = character != null ? character.ThemeColor : Accent;
            _showDiamond.color = new Color(theme.r, theme.g, theme.b, 0.92f);
            if (character != null)
            {
                _showLogo.texture = character.Logo;
                _showLogo.enabled = character.Logo != null;
                _showQuestion.enabled = false;
                _showName.text = character.DisplayName;
                _showTags.text = TagsText(character.TagsIn(_language));
                CombatTuning combat = character.Config.Combat;
                for (int k = 0; k < SkillSlots.Length; k++)
                {
                    SkillText text = character.TextOf(SkillSlots[k]);
                    string skillName = text != null ? text.NameIn(_language) : string.Empty;
                    _showSkillNames[k].text = !string.IsNullOrEmpty(skillName) ? skillName : combat.Get(SkillSlots[k]).Name;
                }
            }
            else
            {
                _showLogo.enabled = false;
                _showQuestion.enabled = true;
                _showName.text = "RANDOM";
                _showTags.text = _language == GameLanguage.Japanese ? "#？？？" : "#???";
                foreach (Text skill in _showSkillNames)
                {
                    skill.text = "???";
                }
            }
            if (_showTagsPlate != null)
            {
                RectTransform plate = _showTagsPlate.rectTransform;
                plate.sizeDelta = new Vector2(Mathf.Ceil(_showTags.preferredWidth) + TagsPadding * 2f, plate.sizeDelta.y);
            }
            foreach (Graphic key in _showSkillKeys)
            {
                key.color = theme;
            }
            foreach (MenuOption row in _showSkillRows)
            {
                if (row != null && row.Accent != theme)
                {
                    row.SetAccent(theme, true);
                }
            }
            if (_showNamePlate != null)
            {
                // 名前の面: 幅を名前に合わせ、後ろの面はキャラクターの色。
                RectTransform plate = _showNamePlate.rectTransform;
                float width = Mathf.Min(_showName.preferredWidth, _showName.rectTransform.rect.width);
                plate.sizeDelta = new Vector2(Mathf.Ceil(width) + NameBleed + NamePadding, plate.sizeDelta.y);
                _showNamePlate.AccentColor = theme;
                _showNamePlate.Word = MenuOption.WordOf(_showName.text);
            }
            RefreshPaletteSwatch(focus, index, character);
            if (!Application.isPlaying && _showNamePlate != null)
            {
                // 画面を撮る道具では、後ろの面を出した形で見せる。
                _showNamePlate.SetBackNow(1f);
            }
            if (index != _showIndex)
            {
                // キャラクターが変わった: ロゴが伸び、名前が右から寄って 1 文字ずつはねる。
                _showIndex = index;
                _showChangedAt = Time.unscaledTime;
                // 技の札は上から順に、選んだ瞬間の演出をやり直す。
                _skillReplayed = 0;
                LetterRise rise = _showName.GetComponent<LetterRise>();
                if (rise != null && isActiveAndEnabled)
                {
                    rise.Play();
                }
                if (_showNamePlate != null && isActiveAndEnabled)
                {
                    _showNamePlate.SetBackNow(0f);
                    _showNamePlate.BackTarget = 1f;
                }
            }
        }

        // 右の大きな表示の色違いの見本（色違いのあるキャラクターで、ルーレットの途中でないとき）。
        private void RefreshPaletteSwatch(int focus, int index, CharacterConfigAsset character)
        {
            if (_showPalette == null)
            {
                return;
            }
            Slot slot = _slots[focus];
            bool shown = character != null && index == slot.Character && CharacterPalettes.HasColors(character);
            if (_showPalette.gameObject.activeSelf != shown)
            {
                _showPalette.gameObject.SetActive(shown);
            }
            if (!shown)
            {
                return;
            }
            int palette = CharacterPalettes.Clamp(slot.Palette);
            string name = CharacterPalettes.All[palette].NameIn(_language == GameLanguage.Japanese);
            _showPalette.Show(character.Costume, palette, $"{Loc.T("COLOR", "カラー")} {palette + 1}/{CharacterPalettes.Count}  {name}");
        }

        private void AnimateShowcase()
        {
            // 技の札の演出のやり直し（Q・E・R を少しずつずらす）。
            while (_skillReplayed < _showSkillRows.Length
                && Time.unscaledTime >= _showChangedAt + _skillReplayed * SkillReplayStagger)
            {
                if (_showSkillRows[_skillReplayed] != null && _showcase.gameObject.activeInHierarchy)
                {
                    _showSkillRows[_skillReplayed].Replay();
                }
                _skillReplayed++;
            }
            float t = Mathf.Clamp01((Time.unscaledTime - _showChangedAt) / ShowcaseSeconds);
            float eased = UiEase.SnapOut(t);
            float scale = Mathf.LerpUnclamped(0.86f, 1f, eased);
            _showLogo.rectTransform.localScale = Vector3.one * scale;
            _showQuestion.rectTransform.localScale = Vector3.one * scale;
            _showDiamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f + (1f - eased) * 18f);
            float away = Away();
            _showName.rectTransform.anchoredPosition = _showNameHome + new Vector2((1f - eased) * 60f + away * AwayDistance, 0f);
            for (int i = 0; i < _showParts.Count; i++)
            {
                _showParts[i].anchoredPosition = _showHomes[i] + new Vector2(away * AwayDistance, 0f);
            }
        }

        // 決めたら、右の表示は画面の右の外へ退き、後ろの大きな名前とモデルだけを見せる（取り消す・ほかの人の番になると戻る。0 が元の所）。
        private float Away()
        {
            int focus = ShowcaseSlot;
            bool away = focus >= 0 && _slots[focus].Joined && _slots[focus].Ready && !_slots[focus].Rolling;
            if (away != _showAway)
            {
                _showAway = away;
                _showAwayAt = Time.unscaledTime;
            }
            float since = Time.unscaledTime - _showAwayAt;
            return away ? UiEase.InCubic(UiEase.Clamp01(since / AwaySeconds)) : 1f - UiEase.SnapOut(UiEase.Clamp01(since / AwayBackSeconds));
        }

        private void UpdateDetailsSlide()
        {
            if (_details == null)
            {
                return;
            }
            float target = _detailsSlot >= 0 ? 1f : 0f;
            float step = DetailsSeconds > 0f ? Time.unscaledDeltaTime / DetailsSeconds : 1f;
            _detailsOpen = Mathf.MoveTowards(_detailsOpen, target, step);
            if (_detailsSlot >= 0)
            {
                // ローカル対戦は、番が移ったら番の人のキャラクターの説明に変える。
                int shown = Mode == SelectMode.Local && FocusSlot >= 0 ? FocusSlot : _detailsSlot;
                _detailsCharacter = _slots[shown].Character;
                ShowDetails(_detailsCharacter);
            }
            float eased = 1f - (1f - _detailsOpen) * (1f - _detailsOpen);
            float height = _details.rect.height;
            _details.anchoredPosition = new Vector2(0f, Mathf.Lerp(-height - 20f, 0f, eased));
            _details.gameObject.SetActive(_detailsOpen > 0f);
            // 引っ込めている間も、引っ込めきるまでは同じ見本を流す。
            UpdatePreview(_detailsOpen > 0f ? _detailsCharacter : -1, eased);
            if (_hint != null)
            {
                // 技の説明を出している間は、下の操作の案内を隠す（説明に重なるため。説明の右上に閉じ方を出す）。
                _hint.enabled = _detailsOpen <= 0f;
            }
        }

        private void ShowDetails(int index)
        {
            if (index == RandomIndex)
            {
                _detailName.text = "RANDOM";
                _detailTags.text = _language == GameLanguage.Japanese ? "キャラクターをランダムに決定"
                    : "Becomes a random character when you decide.";
                if (_detailLogo != null)
                {
                    _detailLogo.enabled = false;
                }
                for (int s = 0; s < _skillNames.Length; s++)
                {
                    _skillNames[s].text = string.Empty;
                    LineBreakText.Set(_skillDescriptions[s], string.Empty);
                    _skillCooldowns[s].text = string.Empty;
                }
                return;
            }
            CharacterConfigAsset character = _roster.Get(index);
            if (character == null)
            {
                return;
            }
            _detailName.text = character.DisplayName;
            _detailTags.text = TagsText(character.TagsIn(_language));
            if (_detailLogo != null)
            {
                _detailLogo.texture = character.Logo;
                _detailLogo.enabled = character.Logo != null;
            }
            CombatTuning combat = character.Config.Combat;
            for (int i = 0; i < SkillSlots.Length; i++)
            {
                AttackSlot slot = SkillSlots[i];
                SkillText text = character.TextOf(slot);
                string skillName = text != null ? text.NameIn(_language) : string.Empty;
                _skillNames[i].text = !string.IsNullOrEmpty(skillName) ? skillName : combat.Get(slot).Name;
                // 説明は句読点を行の頭に置かずに折り返す（LineBreakText）。
                LineBreakText.Set(_skillDescriptions[i], text != null ? text.DescriptionIn(_language) : string.Empty);
                _skillCooldowns[i].text = CooldownText(combat, slot, text != null ? text.CooldownNoteIn(_language) : string.Empty, _language);
            }
        }

        /// <summary>技の見本で見せているキャラクター（見せていなければ null。テスト用）。</summary>
        public SkillPreview Preview => _preview;

        /// <summary>技の説明の slot 番目（Q が 0）の技から見本を見せ直す（列をクリックしたとき。続けて Q → E → R をくり返す）。</summary>
        public void PreviewSkill(int slot)
        {
            if (_preview == null || !_preview.Playing || slot < 0 || slot >= SkillSlots.Length)
            {
                return;
            }
            _preview.Play(_preview.Character, slot);
            UiSounds.Find().Play(SoundId.UiMove);
        }

        // 技の説明に、キャラクター index の技の見本を出す（index が負・RANDOM なら止める）。open は説明のせり出し具合（右の技の札を薄くする）。
        private void UpdatePreview(int index, float open)
        {
            if (_showSkillGroup != null)
            {
                _showSkillGroup.alpha = 1f - open;
            }
            if (_preview == null)
            {
                if (_previewFrame != null)
                {
                    _previewFrame.gameObject.SetActive(false);
                }
                return;
            }
            CharacterConfigAsset character = index >= 0 && index != RandomIndex ? _roster.Get(index) : null;
            if (character == null)
            {
                StopPreview();
                return;
            }
            if (!Application.isPlaying)
            {
                // エディタの画像（UiSnapshot）: 見本は動かさず、画面の枠と技の名前だけ出す（配置の確認）。
                if (_previewFrame != null)
                {
                    _previewFrame.gameObject.SetActive(true);
                }
                if (_previewImage != null)
                {
                    _previewImage.enabled = false;
                }
                if (_previewCaption != null && _skillNames.Length > 0)
                {
                    _previewCaption.text = $"{SkillKeys[0]}  {_skillNames[0].text}";
                }
                return;
            }
            if (_preview.Character != character)
            {
                _preview.Play(character);
            }
            if (!_preview.Playing)
            {
                // 見本を作れなかった（ログに出してある）: 説明だけを出す。
                StopPreview();
                return;
            }
            if (_previewFrame != null)
            {
                _previewFrame.gameObject.SetActive(true);
            }
            if (_previewImage != null)
            {
                _previewImage.texture = _preview.Texture;
                _previewImage.enabled = _preview.Texture != null;
            }
            int current = _preview.SlotIndex;
            if (_previewCaption != null && current < _skillNames.Length)
            {
                _previewCaption.text = $"{SkillKeys[current]}  {_skillNames[current].text}";
            }
            if (_previewBar != null)
            {
                _previewBar.anchorMax = new Vector2(Mathf.Clamp01(_preview.Progress), _previewBar.anchorMax.y);
            }
            for (int i = 0; i < _previewKeys.Length; i++)
            {
                if (_previewKeys[i] != null)
                {
                    _previewKeys[i].color = i == current ? Accent : PreviewKeyIdle;
                }
            }
            for (int i = 0; i < _skillColumns.Length; i++)
            {
                if (_skillColumns[i] != null)
                {
                    _skillColumns[i].BorderColor = i == current ? Accent : ColumnBorderIdle;
                }
            }
        }

        private void StopPreview()
        {
            if (_preview != null && _preview.Playing)
            {
                _preview.Stop();
            }
            if (_previewFrame != null && _previewFrame.gameObject.activeSelf)
            {
                _previewFrame.gameObject.SetActive(false);
            }
            for (int i = 0; i < _skillColumns.Length; i++)
            {
                if (_skillColumns[i] != null)
                {
                    _skillColumns[i].BorderColor = ColumnBorderIdle;
                }
            }
        }

        /// <summary>ハッシュタグを 1 行に並べる。</summary>
        public static string TagsText(string[] tags)
        {
            return tags == null ? string.Empty : string.Join("  ", tags);
        }

        /// <summary>
        /// 技の説明の下に出す行: 特殊攻撃はクールタイム（数え始めるときの注記と、2 回以上続けて使えるならスタック数）、必殺技は必要なゲージ
        /// （言語 language で）。
        /// </summary>
        public static string CooldownText(CombatTuning combat, AttackSlot slot, string cooldownNote, GameLanguage language = GameLanguage.Japanese)
        {
            bool ja = language == GameLanguage.Japanese;
            if (slot == AttackSlot.Super)
            {
                return (ja ? "必要ゲージ " : "GAUGE ") + GaugeText(combat.SuperGaugeCost);
            }
            string seconds = SecondsText(combat.CooldownTicksOf(slot));
            string text = ja ? $"クールタイム {seconds}秒" : $"COOLDOWN {seconds}s";
            if (!string.IsNullOrEmpty(cooldownNote))
            {
                text += ja ? $"（{cooldownNote}）" : $" ({cooldownNote})";
            }
            int charges = combat.MaxChargesOf(slot);
            if (charges >= 2)
            {
                text += ja ? $"  ／  スタック {charges}" : $"  /  STACKS {charges}";
            }
            return text;
        }

        // 秒の数（端数があれば小数 1 桁）。
        private static string SecondsText(int ticks)
        {
            return ticks % SimTime.TicksPerSecond == 0
                ? $"{ticks / SimTime.TicksPerSecond}"
                : ((float)ticks / SimTime.TicksPerSecond).ToString("0.0", CultureInfo.InvariantCulture);
        }

        // ゲージ（0.1% 単位）を % で（端数があれば小数 1 桁。D-60）。
        private static string GaugeText(int gauge)
        {
            int per = CombatTuning.GaugePerPercent;
            return gauge % per == 0 ? $"{gauge / per}%" : $"{gauge / per}.{gauge % per}%";
        }
    }
}
