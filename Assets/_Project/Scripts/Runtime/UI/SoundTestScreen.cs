using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// サウンドテスト（L-5。docs/23_quality_up_plan.md T10-29。オプションの GENERAL の SOUND TEST から）。
    /// - MUSIC: タイトルの曲・選択の曲・曲のあるステージの曲。決定で頭（前奏）から鳴らし、もう一度で止める。流し方は 1 曲リピート・順に流す・
    ///   シャッフル（Tab ／ Y。順に・シャッフルは前奏とループ 2 回で次の曲へ）。速さは ×1.0 と、試合の残り 1 分の ×1.2（F ／ X。D-75 と同じく
    ///   音の高さも上がる）。曲はメニューの BGM と同じ MusicPlayer で鳴らす（Audition。メニューの BGM の音量が効く）。
    /// - SOUNDS: ゲームの効果音（SoundTestCatalog の分類の順。使わなくなった音は除く）。決定で鳴らす（効果音の音量が効く）。
    /// 右下に再生中の札（曲の名前・時間・ループの回数・流し方と速さ・前奏とループの区間の帯・音の大きさの棒）。
    /// 手本: スマブラ SP の Sounds（オプションのサウンドからも入れる・1 曲リピート・順に・シャッフル）、Hades の音楽の一覧、東方の音楽室
    /// （曲ごとの説明）。表示と音だけで、試合・プロフィールには何も書かない。
    /// </summary>
    public sealed class SoundTestScreen : MonoBehaviour
    {
        public const float RowLeft = 66f;
        public const float RowStep = 78f;

        /// <summary>タブの名前。</summary>
        public static readonly string[] TabNames = { "MUSIC", "SOUNDS" };

        public const int MusicTab = 0;
        public const int SoundsTab = 1;

        public const string HintEnglish = "↑↓: select     Enter / A: play · stop     Tab / Y: play mode     F / X: speed     ← → / LB RB: tab     Esc / B: back";
        public const string HintJapanese = "↑↓:選択　　Enter ／ A: 再生・停止　　Tab ／ Y: 流し方　　F ／ X: 速さ　　← → ／ LB RB: タブ　　Esc ／ B: 戻る";

        // 効果音を鳴らす大きさ（試合の効果音とおよそ同じ。オプションの効果音の音量を掛ける）。
        private const float SoundVolume = 0.65f;

        private static readonly Color LockedAccent = new Color(0.55f, 0.58f, 0.66f);

        // 効果音の分類の色（SoundGroup の順）。
        private static readonly Color[] GroupAccents =
        {
            new Color(1f, 0.42f, 0.4f),
            new Color(0.3f, 0.82f, 1f),
            new Color(1f, 0.78f, 0.26f),
            new Color(0.76f, 0.5f, 1f),
            new Color(0.42f, 0.86f, 0.46f),
            new Color(1f, 0.6f, 0.3f),
            new Color(0.6f, 0.68f, 0.86f),
        };

        [SerializeField] private MenuOption _template;
        [SerializeField] private RectTransform _content;
        [SerializeField] private Text[] _tabs = new Text[0];
        [SerializeField] private RectTransform _tabLine;
        [SerializeField] private HeadingPlate _heading;
        [SerializeField] private DescriptionPlate _description;
        [SerializeField] private MainMenuPanel _panel;
        [Tooltip("タイトルの曲と選択の曲（App のシーンがなくても一覧を作れるように、MusicPlayer と同じ物を持つ）")]
        [SerializeField] private MusicCue _titleCue;
        [SerializeField] private MusicCue _selectCue;
        [SerializeField] private StageCatalog _stages;
        [Header("再生中の札")]
        [SerializeField] private Text _nowTitle;
        [SerializeField] private Text _nowTime;
        [SerializeField] private Text _nowInfo;
        [SerializeField] private TrackTimeline _timeline;
        [SerializeField] private SpectrumBars _spectrum;

        private readonly List<MenuOption> _rows = new List<MenuOption>();
        private readonly List<Track> _tracks = new List<Track>();
        private readonly Dictionary<SoundId, AudioClip> _clips = new Dictionary<SoundId, AudioClip>();
        private readonly List<AudioClip> _created = new List<AudioClip>();
        private readonly System.Random _shuffle = new System.Random(Environment.TickCount);
        private MusicPlayer _music;
        private AudioSource _se;
        private PlayerProfile _profile = new PlayerProfile();
        private float _seScale = 1f;
        private int _tab;
        private int _selected = -1;
        private int _playing = -1;
        private int _loops;
        private int _lastPosition = -1;
        private int _shownAtFrame = -1;
        private int _shownSecond = -1;
        private SoundId _lastSound;
        private bool _fast;
        private bool _warnedNoPlayer;
        private Color _tabColor = Color.black;
        private string _message = string.Empty;

        /// <summary>サウンドテストの曲（MUSIC のタブの 1 行）。</summary>
        public sealed class Track
        {
            public string NameEn;
            public string NameJa;
            public MusicCue Cue;
            public Color Accent;
            public string WhereEn;
            public string WhereJa;
            /// <summary>メニューの曲として交換する品の鍵（ステージの曲だけ。ほかは空）。</summary>
            public string ShopKey = string.Empty;
        }

        public event Action Cancelled;

        public bool IsShowing => gameObject.activeSelf;

        public int Tab => _tab;
        public int RowCount { get; private set; }
        public int SelectedIndex => _selected;
        public IReadOnlyList<MenuOption> Rows => _rows;
        public IReadOnlyList<Track> Tracks => _tracks;

        /// <summary>鳴らしている曲の行（止めていれば -1）。</summary>
        public int PlayingTrack => _playing;

        /// <summary>今の曲のループを聞き終えた回数（テスト用）。</summary>
        public int Loops => _loops;

        /// <summary>流し方。</summary>
        public SoundTestMode Mode { get; private set; } = SoundTestMode.RepeatOne;

        /// <summary>残り 1 分の速さで鳴らしているか。</summary>
        public bool Fast => _fast;

        /// <summary>最後に鳴らした効果音（テスト用）。</summary>
        public SoundId LastSound => _lastSound;

        /// <summary>効果音を鳴らしているか（テスト用）。</summary>
        public bool PlayingSound => _se != null && _se.isPlaying;

        /// <summary>右の見出しと説明（テスト用）。</summary>
        public string HeadingText { get; private set; } = string.Empty;
        public string DescriptionText { get; private set; } = string.Empty;

        /// <summary>再生中の札の文字（テスト用）。</summary>
        public string NowPlayingText => _nowTitle != null ? _nowTitle.text : string.Empty;
        public string NowInfoText => _nowInfo != null ? _nowInfo.text : string.Empty;

        private void Awake()
        {
            if (_template == null || _content == null)
            {
                Debug.LogError($"{name}: 行の札の元かスクロールの中身が設定されていません", this);
                enabled = false;
                return;
            }
            _template.gameObject.SetActive(false);
            _se = gameObject.AddComponent<AudioSource>();
            _se.playOnAwake = false;
            _se.loop = false;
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

        private void OnDestroy()
        {
            foreach (AudioClip clip in _created)
            {
                if (clip != null)
                {
                    Destroy(clip);
                }
            }
            _created.Clear();
        }

        /// <summary>出す（いつも MUSIC から。流し方は前回のまま、速さは ×1.0）。</summary>
        public void Show()
        {
            gameObject.SetActive(true);
            _music = _music != null ? _music : FindFirstObjectByType<MusicPlayer>();
            _profile = ProfileStore.Default.Load();
            _seScale = GameSettings.Load().Se01;
            _tab = MusicTab;
            _selected = -1;
            _playing = -1;
            _loops = 0;
            _lastPosition = -1;
            _fast = false;
            _message = string.Empty;
            _shownAtFrame = Time.frameCount;
            BuildTracks();
            Refresh();
            RefreshNowPlaying(true);
        }

        public void Hide()
        {
            StopAll();
            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            StopAll();
        }

        // 聞いている曲と効果音を止める（メニューの BGM はいつもの曲へ戻る）。
        private void StopAll()
        {
            if (_music != null)
            {
                _music.StopAudition();
            }
            if (_se != null)
            {
                _se.Stop();
            }
            _playing = -1;
            _loops = 0;
            _lastPosition = -1;
        }

        // 曲の一覧: タイトルの曲・選択の曲・曲のあるステージ（ステージの一覧の順）。
        private void BuildTracks()
        {
            _tracks.Clear();
            MusicCue title = _music != null && _music.MenuMusic != null ? _music.MenuMusic : _titleCue;
            MusicCue select = _music != null && _music.SelectMusic != null ? _music.SelectMusic : _selectCue;
            if (title != null)
            {
                _tracks.Add(new Track
                {
                    NameEn = "TITLE THEME",
                    NameJa = "タイトルの曲",
                    Cue = title,
                    Accent = MenuAccents.Options,
                    WhereEn = "Title screen, main menu, options and the network rooms.",
                    WhereJa = "タイトル・メインメニュー・オプション・ネットワーク対戦の画面で流れる。",
                });
            }
            if (select != null)
            {
                _tracks.Add(new Track
                {
                    NameEn = "CHARACTER SELECT",
                    NameJa = "キャラクター選択の曲",
                    Cue = select,
                    Accent = MenuAccents.Single,
                    WhereEn = "Character select, CPU level and stage select.",
                    WhereJa = "キャラクター選択・CPU の強さ・ステージ選択で流れる。",
                });
            }
            StageCatalog catalog = _stages;
            if (catalog == null)
            {
                GameFlow flow = FindFirstObjectByType<GameFlow>();
                catalog = flow != null ? flow.Stages : null;
            }
            if (catalog == null)
            {
                return;
            }
            foreach (StageDefinition stage in catalog.Stages)
            {
                if (stage == null || stage.Music == null)
                {
                    continue;
                }
                Color accent = stage.Color;
                accent.a = 1f;
                string nameJa = string.IsNullOrEmpty(stage.NameJa) ? stage.DisplayName : stage.NameJa;
                _tracks.Add(new Track
                {
                    NameEn = stage.DisplayName,
                    NameJa = nameJa,
                    Cue = stage.Music,
                    Accent = accent,
                    WhereEn = $"Matches on {stage.DisplayName}. From the last minute it plays {SoundTestCatalog.LastMinuteSpeed:0.0}× faster.",
                    WhereJa = $"{nameJa}の試合で流れる。残り 1 分からは {SoundTestCatalog.LastMinuteSpeed:0.0} 倍の速さ。",
                    ShopKey = ShopCatalog.MusicKey(stage.SceneName),
                });
            }
        }

        public void SwitchTab(int tab)
        {
            tab = Mathf.Clamp(tab, 0, TabNames.Length - 1);
            if (tab == _tab)
            {
                return;
            }
            _tab = tab;
            _selected = -1;
            _message = string.Empty;
            UiSounds.Find()?.Play(SoundId.UiMove);
            Refresh();
        }

        /// <summary>行 index を決定する（テスト用。クリック・Enter と同じ）。</summary>
        public void ActivateRow(int index)
        {
            Activate(index);
        }

        /// <summary>流し方を次へ（1 曲リピート → 順に流す → シャッフル）。</summary>
        public void CycleMode()
        {
            Mode = (SoundTestMode)(((int)Mode + 1) % 3);
            UiSounds.Find()?.Play(SoundId.UiMove);
            RefreshNowPlaying(true);
            Describe(_selected);
        }

        /// <summary>速さを ×1.0 と ×1.2（試合の残り 1 分）で切り替える。鳴らしている曲にもすぐに効く。</summary>
        public void ToggleSpeed()
        {
            _fast = !_fast;
            if (_music != null)
            {
                _music.AuditionSpeed = _fast ? SoundTestCatalog.LastMinuteSpeed : 1f;
            }
            UiSounds.Find()?.Play(SoundId.UiMove);
            RefreshNowPlaying(true);
        }

        private void Refresh()
        {
            _template.gameObject.SetActive(false);
            int count = _tab == MusicTab ? _tracks.Count : SoundTestCatalog.Sounds.Length;
            RowCount = count;
            while (_rows.Count < count)
            {
                _rows.Add(CreateRow(_rows.Count));
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                bool shown = i < count;
                _rows[i].gameObject.SetActive(shown);
                if (shown)
                {
                    FillRow(_rows[i], i);
                    _rows[i].SetHome(new Vector2(RowLeft, -i * RowStep));
                }
            }
            _content.sizeDelta = new Vector2(_content.sizeDelta.x, count * RowStep + 12f);
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, 0f);
            LinkRows(count);
            RefreshTabs();
            if (count > 0)
            {
                _rows[0].SelectQuietly();
                Describe(0);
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
            row.name = $"Row{index + 1}";
            row.gameObject.SetActive(true);
            row.Selected += () => Describe(index);
            row.Cancelled += () => Cancelled?.Invoke();
            row.Clicked.AddListener(() => Activate(index));
            return row;
        }

        private void FillRow(MenuOption row, int index)
        {
            bool japanese = Loc.Japanese;
            if (_tab == MusicTab)
            {
                Track track = _tracks[index];
                row.SetLabel(japanese ? track.NameJa : track.NameEn);
                if (index == _playing)
                {
                    row.SetSub("PLAYING", "再生中");
                }
                else
                {
                    string length = track.Cue.IsPlayable ? SoundTestCatalog.Clock(LengthSeconds(track.Cue)) : "--:--";
                    row.SetSub(length, length);
                }
                row.SetAccent(track.Cue.IsPlayable ? track.Accent : LockedAccent, true);
                return;
            }
            SoundEntry sound = SoundTestCatalog.Sounds[index];
            row.SetLabel(japanese ? sound.NameJa : SoundTestCatalog.NameEn(sound.Id));
            row.SetSub(SoundTestCatalog.GroupName(sound.Group, false), SoundTestCatalog.GroupName(sound.Group, true));
            row.SetAccent(GroupAccents[(int)sound.Group % GroupAccents.Length], true);
        }

        private void RefreshRows()
        {
            for (int i = 0; i < RowCount && i < _rows.Count; i++)
            {
                FillRow(_rows[i], i);
            }
        }

        private void Activate(int index)
        {
            if (index < 0 || index >= RowCount)
            {
                return;
            }
            if (_tab == SoundsTab)
            {
                PlaySound(SoundTestCatalog.Sounds[index].Id);
                Describe(index);
                return;
            }
            if (index == _playing)
            {
                // 鳴らしている曲をもう一度決定したら止める（無音。サウンドテストを出ている間は、いつもの曲へ戻さない）。
                _playing = -1;
                if (_music != null)
                {
                    _music.Audition(null);
                }
                _message = string.Empty;
                RefreshRows();
                RefreshNowPlaying(true);
                Describe(index);
                return;
            }
            Track track = _tracks[index];
            if (!track.Cue.IsPlayable)
            {
                _message = Loc.T("This music file is not loaded. Run git lfs pull and open the game again.",
                    "曲のファイルを読み込めていません。git lfs pull で取り込み直してから、もう一度開いてください。");
                Describe(index);
                return;
            }
            if (_music == null)
            {
                if (!_warnedNoPlayer)
                {
                    _warnedNoPlayer = true;
                    Debug.LogWarning($"{name}: 曲を鳴らす MusicPlayer がありません（App のシーンから開いたときだけ曲を鳴らせる）", this);
                }
                return;
            }
            StartTrack(index, true);
            Describe(index);
        }

        // 曲 index を鳴らす（immediate なら今の曲をすぐに止めて頭から。そうでなければ今の曲を小さくしてから）。
        private void StartTrack(int index, bool immediate)
        {
            _playing = index;
            _loops = 0;
            _lastPosition = -1;
            _message = string.Empty;
            _music.AuditionSpeed = _fast ? SoundTestCatalog.LastMinuteSpeed : 1f;
            _music.Audition(_tracks[index].Cue, immediate);
            RefreshRows();
            RefreshNowPlaying(true);
        }

        // 効果音を鳴らす（鳴っている効果音は止めてから。もう一度決定したら同じ音を頭から）。
        private void PlaySound(SoundId id)
        {
            AudioClip clip = ClipOf(id);
            if (clip == null)
            {
                return;
            }
            _se.Stop();
            _se.clip = clip;
            _se.volume = SoundVolume * _seScale;
            _se.Play();
            _lastSound = id;
        }

        private AudioClip ClipOf(SoundId id)
        {
            if (_clips.TryGetValue(id, out AudioClip clip) && clip != null)
            {
                return clip;
            }
            // メニューの効果音は、メニューで鳴らしている音声ファイル（差し替えがあればそれ）。ほかは試合と同じ合成の音。
            clip = UiSounds.Find()?.ClipOf(id);
            if (clip == null)
            {
                clip = ProceduralAudio.CreateClip(id);
                if (clip != null)
                {
                    _created.Add(clip);
                }
            }
            _clips[id] = clip;
            return clip;
        }

        private void LinkRows(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _rows[i].Button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? _rows[i - 1].Button : null,
                    selectOnDown = i + 1 < count ? _rows[i + 1].Button : null,
                };
            }
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i] != null)
                {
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

        private void Describe(int index)
        {
            if (index != _selected)
            {
                if (_selected >= 0)
                {
                    _message = string.Empty;
                }
                _selected = index;
            }
            if (index < 0 || index >= RowCount)
            {
                ShowHeading(TabNames[_tab], MenuAccents.Options);
                SetDescription(Loc.T("Nothing here.", "ありません。"), MenuAccents.Options);
                return;
            }
            bool japanese = Loc.Japanese;
            var text = new StringBuilder();
            Color accent;
            if (_tab == MusicTab)
            {
                Track track = _tracks[index];
                accent = track.Cue.IsPlayable ? track.Accent : LockedAccent;
                ShowHeading(track.NameEn, accent);
                text.Append(japanese ? track.WhereJa : track.WhereEn);
                if (track.Cue.IsPlayable)
                {
                    LoopRange(track.Cue, out int loopStart, out int loopEnd);
                    int frequency = track.Cue.Clip.frequency;
                    string intro = SoundTestCatalog.Clock(SoundTestCatalog.Seconds(loopStart, frequency));
                    string loop = SoundTestCatalog.Clock(SoundTestCatalog.Seconds(loopEnd - loopStart, frequency));
                    text.Append('\n').Append(Loc.T($"INTRO {intro}   LOOP {loop}", $"前奏 {intro}　ループ {loop}"));
                }
                if (track.ShopKey.Length > 0)
                {
                    text.Append('\n').Append(_profile.Owns(track.ShopKey)
                        ? Loc.T("Menu music: owned (choose it in MISSIONS & SHOP)", "メニューの曲: 交換済み（MISSIONS & SHOP で選べる）")
                        : Loc.T($"Menu music: {ShopCatalog.MusicPrice:N0} P in MISSIONS & SHOP", $"メニューの曲: MISSIONS & SHOP で {ShopCatalog.MusicPrice:N0} P"));
                }
                text.Append('\n').Append(index == _playing
                    ? Loc.T("Playing — press again to stop", "再生中 — もう一度押すと止める")
                    : Loc.T("Press to play from the intro", "決定で前奏から鳴らす"));
            }
            else
            {
                SoundEntry sound = SoundTestCatalog.Sounds[index];
                accent = GroupAccents[(int)sound.Group % GroupAccents.Length];
                ShowHeading(SoundTestCatalog.NameEn(sound.Id), accent);
                // 日本語では名前と分類、英語では分類だけ（英語の名前は見出しにある）。
                if (japanese)
                {
                    text.Append(sound.NameJa).Append('　');
                }
                text.Append(SoundTestCatalog.GroupName(sound.Group, japanese));
                AudioClip clip = _clips.TryGetValue(sound.Id, out AudioClip cached) ? cached : null;
                if (clip != null)
                {
                    string seconds = clip.length.ToString("0.00", CultureInfo.InvariantCulture);
                    text.Append('\n').Append(Loc.T($"LENGTH {seconds} s", $"長さ {seconds} 秒"));
                }
                text.Append('\n').Append(Loc.T("Press to play (sound effect volume)", "決定で鳴らす（効果音の音量）"));
            }
            if (_message.Length > 0)
            {
                text.Append('\n').Append(_message);
            }
            SetDescription(text.ToString(), accent);
            _panel?.SetAccent(accent);
        }

        private void ShowHeading(string word, Color accent)
        {
            HeadingText = word;
            _heading?.Show(word, accent);
        }

        private void SetDescription(string text, Color accent)
        {
            DescriptionText = text;
            _description?.Show(text, accent);
        }

        // 曲のループの区間（サンプル。ループが正しくなければ曲の全体）。
        private static void LoopRange(MusicCue cue, out int loopStart, out int loopEnd)
        {
            if (cue.HasValidLoop)
            {
                loopStart = cue.LoopStart;
                loopEnd = cue.LoopEnd;
                return;
            }
            loopStart = 0;
            loopEnd = cue.Clip != null ? cue.Clip.samples : 0;
        }

        // 曲の長さ（ループの終わりまで。秒）。
        private static double LengthSeconds(MusicCue cue)
        {
            if (cue == null || cue.Clip == null)
            {
                return 0;
            }
            LoopRange(cue, out _, out int loopEnd);
            return SoundTestCatalog.Seconds(loopEnd, cue.Clip.frequency);
        }

        private void Update()
        {
            FollowTrack();
            RefreshNowPlaying(false);
            if (Time.frameCount == _shownAtFrame)
            {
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
            if (Pressed(Key.Tab) || (pad != null && pad.buttonNorth.wasPressedThisFrame))
            {
                CycleMode();
            }
            if (Pressed(Key.F) || (pad != null && pad.buttonWest.wasPressedThisFrame))
            {
                ToggleSpeed();
            }
            if (RowCount == 0 && (Pressed(Key.Escape) || (pad != null && pad.buttonEast.wasPressedThisFrame)))
            {
                Cancelled?.Invoke();
            }
        }

        // 鳴らしている曲のループの回数を数え、順に・シャッフルなら決めた回数で次の曲へ。
        private void FollowTrack()
        {
            if (_playing < 0 || _music == null || _playing >= _tracks.Count)
            {
                return;
            }
            MusicCue cue = _tracks[_playing].Cue;
            if (_music.Current != cue)
            {
                // 鳴り始める前（前の曲を小さくしている途中）。
                _lastPosition = -1;
                return;
            }
            int position = _music.Position;
            LoopRange(cue, out int loopStart, out int loopEnd);
            if (SoundTestCatalog.Wrapped(_lastPosition, position, loopEnd - loopStart))
            {
                _loops++;
                if (Mode != SoundTestMode.RepeatOne && _loops >= SoundTestCatalog.LoopsBeforeNext)
                {
                    int next = SoundTestCatalog.NextTrack(_playing, _tracks.Count, Mode, _shuffle);
                    // 鳴らせない曲は飛ばす（全部鳴らせなければ今の曲のまま）。
                    for (int i = 0; i < _tracks.Count && next >= 0 && !_tracks[next].Cue.IsPlayable; i++)
                    {
                        next = SoundTestCatalog.NextTrack(next, _tracks.Count, SoundTestMode.PlayAll, _shuffle);
                    }
                    if (next >= 0 && next != _playing)
                    {
                        StartTrack(next, false);
                        Describe(_selected);
                        return;
                    }
                }
                RefreshNowPlaying(true);
            }
            _lastPosition = position;
        }

        /// <summary>
        /// 曲を鳴らさずに、再生中の札だけを曲 index の seconds 秒の所として出す（クラウドの画面の写し UiSnapshot 用。音の出ない所で
        /// 札の並びを確かめる）。
        /// </summary>
        public void PreviewNowPlaying(int index, double seconds)
        {
            if (index < 0 || index >= _tracks.Count)
            {
                return;
            }
            Track track = _tracks[index];
            int frequency = track.Cue.Clip != null ? track.Cue.Clip.frequency : 48000;
            int position = (int)(seconds * frequency);
            DrawNowPlaying(track, position, 1);
        }

        // 再生中の札（force なら秒が変わっていなくても書き直す）。
        private void RefreshNowPlaying(bool force)
        {
            bool playing = _playing >= 0 && _playing < _tracks.Count && _music != null;
            int position = playing && _music.Current == _tracks[_playing].Cue ? _music.Position : (playing ? 0 : -1);
            if (_timeline != null && playing)
            {
                LoopRange(_tracks[_playing].Cue, out int loopStart, out int loopEnd);
                _timeline.Set(loopEnd > 0 ? (float)loopStart / loopEnd : 0f, loopEnd > 0 ? Mathf.Clamp01((float)position / loopEnd) : 0f);
            }
            int frequency = playing && _tracks[_playing].Cue.Clip != null ? _tracks[_playing].Cue.Clip.frequency : 48000;
            int second = position >= 0 ? position / Mathf.Max(1, frequency) : -1;
            if (!force && second == _shownSecond)
            {
                return;
            }
            _shownSecond = second;
            if (playing)
            {
                DrawNowPlaying(_tracks[_playing], position, _loops);
                return;
            }
            if (_timeline != null)
            {
                _timeline.Set(-1f, -1f);
            }
            if (_nowTitle != null)
            {
                _nowTitle.text = Loc.T("— NOT PLAYING —", "— 停止中 —");
                _nowTitle.font = GameFonts.Switch(_nowTitle.font, Loc.Japanese);
            }
            if (_nowTime != null)
            {
                _nowTime.text = "0:00 / 0:00";
            }
            SetInfo(0);
        }

        private void DrawNowPlaying(Track track, int position, int loops)
        {
            bool japanese = Loc.Japanese;
            LoopRange(track.Cue, out int loopStart, out int loopEnd);
            int frequency = track.Cue.Clip != null ? track.Cue.Clip.frequency : 48000;
            if (_nowTitle != null)
            {
                _nowTitle.text = japanese ? track.NameJa : track.NameEn;
                _nowTitle.font = GameFonts.Switch(_nowTitle.font, japanese);
            }
            if (_nowTime != null)
            {
                _nowTime.text = $"{SoundTestCatalog.Clock(SoundTestCatalog.Seconds(position, frequency))} / "
                    + SoundTestCatalog.Clock(SoundTestCatalog.Seconds(loopEnd, frequency));
            }
            if (_timeline != null)
            {
                _timeline.Set(loopEnd > 0 ? (float)loopStart / loopEnd : 0f, loopEnd > 0 ? Mathf.Clamp01((float)position / loopEnd) : 0f);
            }
            SetInfo(loops);
        }

        // 流し方・速さ・ループの回数。
        private void SetInfo(int loops)
        {
            if (_nowInfo == null)
            {
                return;
            }
            bool japanese = Loc.Japanese;
            string speed = _fast
                ? Loc.T($"×{SoundTestCatalog.LastMinuteSpeed:0.0} LAST MINUTE", $"×{SoundTestCatalog.LastMinuteSpeed:0.0} 残り1分")
                : "×1.0";
            string loopText = Loc.T($"LOOP {loops}", $"ループ {loops} 回");
            _nowInfo.text = $"{SoundTestCatalog.ModeName(Mode, japanese)}　{speed}　{loopText}";
            _nowInfo.font = GameFonts.Switch(_nowInfo.font, japanese);
        }
    }
}
