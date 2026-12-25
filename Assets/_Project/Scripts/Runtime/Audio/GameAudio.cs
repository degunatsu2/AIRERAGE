using System;
using System.Collections.Generic;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Runtime.Audio
{
    /// <summary>
    /// 試合の BGM と効果音を鳴らす。効果音は、録音と計算で作った一覧（SoundBank。2026-12-25。docs/18 4.22）から選び、一覧にない音は
    /// _overrides の差し替え → ProceduralAudio の合成（仮の音。2026-10-13）の順。音の高さのある音は、鳴っている曲の調に合わせる。
    /// ステージに曲（StageDefinition.Music。docs/18 6 章）があれば、BGM はその曲（前奏を 1 回鳴らしてからループ。LoopingMusic）。
    /// 100 枚のコインの予告（残り 1 分）からは、その曲を 1.2 倍の速さで鳴らす（音の高さも上がる。ユーザーの決定、2026-10-28。docs/18 4.12）。
    /// ステージは GameFlow の行き先から知る（App のシーンから始めたときだけ。検証用のシーンでは仮の BGM）。ステージの曲のファイルを
    /// 読み込めていない（Git LFS のファイルを取り込んでいない）ときは、エラーを出して仮の BGM を鳴らす（黙って無音にしない）。
    /// 試合の始まり（ROLL!）には曲の小節の頭を合わせる（StartMusicFor。2026-12-25）: MatchHud がゲートの開くまで曲を待たせ（HoldMusic）、始まりまでの
    /// 秒を渡す。
    /// 効果音は空いている音源から使い（SoundVoices）、重なっても切れないようにする。
    /// 音量はオプション（GameSettings の BGM と効果音。docs/15 T6-9）を掛ける。
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        private const int SePoolSize = 20;
        // ステージの曲を鳴らし始めるまでの余裕（秒）。試合のシーンを読み込んだ直後のフレームは長いことがあり、短いと前奏が遅れて
        // 始まって最初のつなぎ目が飛ぶ（クラウドの Unity で 1 度、約 7ms 遅れた。docs/18 4.12）。
        private const double StageMusicStartDelay = 0.5;

        // 始まりの合図に合わせるのを待つ間、曲を予約しておく先と、待つ長さの上限（秒。過ぎたら、合わせずに頭から鳴らす）。
        private const double HoldSeconds = 60.0;
        private const float HoldLimitSeconds = 8f;

        // 再戦で鳴らし直す前に小さくする長さと、曲の途中から鳴らすときに大きくする長さ（秒）。
        private const float FadeOutSeconds = 0.18f;
        private const float FadeInSeconds = 0.12f;

        [Serializable]
        public sealed class ClipOverride
        {
            public SoundId Id;
            public AudioClip Clip;
        }

        [Tooltip("BGM（空なら合成した仮の BGM）")]
        [SerializeField] private AudioClip _bgmOverride;
        [Tooltip("緊張感のある BGM（100 枚のコインの予告から。なければ合成する）")]
        [SerializeField] private AudioClip _tenseBgmOverride;
        [Tooltip("効果音の差し替え（一覧 SoundBank にない音だけ。設定がない効果音は合成する）")]
        [SerializeField] private ClipOverride[] _overrides = new ClipOverride[0];
        [Range(0f, 1f)] [SerializeField] private float _bgmVolume = 0.3f;
        [Tooltip("ステージの曲の音量（メニューの曲と同じ。曲ごとの音量 MusicCue.Volume を掛ける）")]
        [Range(0f, 1f)] [SerializeField] private float _stageMusicVolume = 0.8f;
        [Tooltip("100 枚のコインの予告（残り 1 分）からのステージの曲の速さ（音の高さも上がる）")]
        [Range(1f, 2f)] [SerializeField] private float _rushMusicSpeed = 1.2f;
        [Range(0f, 1f)] [SerializeField] private float _seVolume = 0.7f;
        [SerializeField] private bool _playBgmOnStart = true;

        private readonly List<SoundId> _history = new List<SoundId>();
        private AudioSource _bgm;
        private MusicCue _stageCue;
        private LoopingMusic _stageMusic;
        private AudioClip _normalClip;
        private AudioClip _tenseClip;
        private SoundPicker _picker;
        private SoundVoices _se;
        private System.Random _pitchRandom = new System.Random(1);
        private float _bgmScale = 1f;
        private float _seScale = 1f;
        private float _musicFade = 1f;
        private double _bgmStartAt;
        // 途中から鳴らす曲を、大きくし始める時刻（dspTime）。
        private double _fadeInAt;
        private bool _held;
        private float _holdUntil;
        // 小さくし終えたら鳴らし直す予定の、始まりの時刻（unscaledTime。なければ負）。
        private double _restartGoAt = -1.0;

        /// <summary>BGM の音源（仮の BGM。テスト用）。</summary>
        public AudioSource BgmSource => _bgm;

        /// <summary>ステージの曲（なければ null。仮の BGM を鳴らす）。</summary>
        public MusicCue StageMusic => _stageCue;

        /// <summary>ステージの曲を鳴らしているか（テスト用）。</summary>
        public bool StageMusicPlaying => _stageMusic != null && _stageMusic.Cue != null;

        /// <summary>ステージの曲の速さ（1 で元の速さ。ステージの曲がなければ 1。テスト用）。</summary>
        public float StageMusicSpeed => _stageMusic != null ? _stageMusic.Speed : 1f;

        /// <summary>ステージの曲を鳴らすもの（ステージの曲がなければ null。テスト用）。</summary>
        public LoopingMusic StageMusicPlayer => _stageMusic;

        /// <summary>
        /// ステージの曲がないときに鳴らしている仮の BGM の、今鳴っている所（秒）と拍の目盛り（鳴らしていなければ false）。仮の BGM は合成なので、
        /// 1 拍目がちょうど 0 秒で、速さも揺れない。
        /// </summary>
        public bool TryGetTemporaryBgm(out double seconds, out BeatGrid grid)
        {
            seconds = 0.0;
            grid = null;
            if (_stageMusic != null || _bgm == null || !_bgm.isPlaying || _bgmOverride != null)
            {
                return false;
            }
            double wait = _bgmStartAt - AudioSettings.dspTime;
            seconds = wait > 0.0 ? _bgm.time - wait : _bgm.time;
            grid = BgmTense ? TenseGrid : NormalGrid;
            return true;
        }

        private static readonly BeatGrid NormalGrid = new BeatGrid(new[] { 0f }, 60.0 / ProceduralAudio.BgmTempo);
        private static readonly BeatGrid TenseGrid = new BeatGrid(new[] { 0f }, 60.0 / ProceduralAudio.TenseBgmTempo);

        /// <summary>これまでに鳴らした効果音（古い順。最後の 64 個まで。テストと確認用）。</summary>
        public IReadOnlyList<SoundId> History => _history;

        /// <summary>BGM を鳴らしているか（F9 で切り替える）。</summary>
        public bool BgmOn
        {
            get => _stageMusic != null ? StageMusicPlaying : _bgm != null && _bgm.isPlaying;
            set
            {
                if (_stageMusic != null)
                {
                    if (value && !StageMusicPlaying)
                    {
                        _stageMusic.Play(_stageCue, _held ? HoldSeconds : StageMusicStartDelay);
                    }
                    else if (!value)
                    {
                        _stageMusic.Stop();
                    }
                    BgmEnabled = value;
                    return;
                }
                if (_bgm == null)
                {
                    return;
                }
                if (value && !_bgm.isPlaying)
                {
                    PlayTemporaryBgm(0.0, _held ? HoldSeconds : 0.0);
                }
                else if (!value && _bgm.isPlaying)
                {
                    _bgm.Stop();
                }
                BgmEnabled = value;
            }
        }

        /// <summary>BGM を鳴らす設定か（音の出る機器がない環境では isPlaying が false のままのことがあるので、設定を別に持つ）。</summary>
        public bool BgmEnabled { get; private set; }

        /// <summary>緊張感のある BGM にしているか（MatchAtmosphere が切り替える）。</summary>
        public bool BgmTense { get; private set; }

        /// <summary>
        /// BGM を、ふつうのものと緊張感のあるものとで切り替える（鳴らす設定なら、頭から鳴らし直す）。ステージの曲は切り替えずに、
        /// 鳴っている位置のまま速さだけを変える（緊張感のあるときは _rushMusicSpeed 倍）。
        /// </summary>
        public void SetBgmTense(bool tense)
        {
            if (_bgm == null || tense == BgmTense)
            {
                return;
            }
            BgmTense = tense;
            if (_stageMusic != null)
            {
                _stageMusic.Speed = tense ? _rushMusicSpeed : 1f;
                return;
            }
            _bgm.clip = tense ? _tenseClip : _normalClip;
            if (BgmEnabled)
            {
                PlayTemporaryBgm(0.0, _held ? HoldSeconds : 0.0);
            }
        }

        /// <summary>曲を鳴らすのを、始まりの合図に合わせるまで待っているか。</summary>
        public bool MusicHeld => _held;

        /// <summary>
        /// 曲を鳴らすのを待つ（試合の始まりの合図に合わせるため）。StartMusicFor か ReleaseMusic まで鳴らさない（待つのは長くて HoldLimitSeconds 秒）。
        /// Start より前（Awake）に呼ぶ。
        /// </summary>
        public void HoldMusic()
        {
            _held = true;
            _holdUntil = Time.unscaledTime + HoldLimitSeconds;
        }

        /// <summary>待つのをやめて、すぐに頭から鳴らす（始まりの合図のない場面）。</summary>
        public void ReleaseMusic()
        {
            if (!_held)
            {
                return;
            }
            _held = false;
            if (BgmEnabled)
            {
                Begin(new MusicStart());
            }
        }

        /// <summary>
        /// seconds 秒後の試合の始まり（ROLL!）に小節の頭が来るように、曲を頭から鳴らす（MusicStart）。待っていたのでなければ（再戦）、鳴っている曲を
        /// 短く小さくしてから鳴らし直す。曲の拍のデータがなければ、合わせずに頭から。
        /// </summary>
        public void StartMusicFor(float seconds)
        {
            bool held = _held;
            _held = false;
            if (!BgmEnabled)
            {
                return;
            }
            if (held)
            {
                Align(seconds);
                return;
            }
            _restartGoAt = Time.unscaledTime + (double)seconds;
        }

        // 音が耳に届くまでの遅れの分だけ早く、曲の拍を始まりに合わせる。
        private void Align(double seconds)
        {
            BeatGrid grid = _stageMusic != null ? _stageCue.Grid : _bgmOverride != null ? null : BgmTense ? TenseGrid : NormalGrid;
            Begin(MusicStart.For(grid, seconds - MusicClock.Find().Latency));
        }

        private void Begin(MusicStart start)
        {
            _restartGoAt = -1.0;
            _musicFade = start.From > 0.05 ? 0f : 1f;
            ApplyMusicVolume();
            double delay = start.Delay > 0.0 ? start.Delay : StageMusicStartDelay;
            _fadeInAt = AudioSettings.dspTime + delay;
            if (_stageMusic != null)
            {
                _stageMusic.PlayFrom(_stageCue, (int)Math.Round(start.From * _stageCue.Clip.frequency), delay);
                return;
            }
            PlayTemporaryBgm(start.From, delay);
        }

        private void PlayTemporaryBgm(double from, double delay)
        {
            _bgm.Stop();
            _bgm.time = (float)from;
            _bgmStartAt = AudioSettings.dspTime + delay;
            if (delay > 0.0)
            {
                _bgm.PlayScheduled(_bgmStartAt);
            }
            else
            {
                _bgm.Play();
            }
        }

        // 曲の出し入れ（再戦の前に小さくする・途中から鳴らすときに大きくする）と、待ちすぎたときの鳴らし始め。
        private void UpdateMusicStart()
        {
            if (_held && Time.unscaledTime > _holdUntil)
            {
                ReleaseMusic();
            }
            if (_restartGoAt >= 0.0)
            {
                _musicFade -= Time.unscaledDeltaTime / FadeOutSeconds;
                if (_musicFade <= 0f)
                {
                    Align(_restartGoAt - Time.unscaledTime);
                }
                ApplyMusicVolume();
                return;
            }
            // 途中から鳴らすときは、鳴り始めてから大きくする。
            if (_musicFade < 1f && AudioSettings.dspTime >= _fadeInAt)
            {
                _musicFade = Mathf.Min(1f, _musicFade + Time.unscaledDeltaTime / FadeInSeconds);
                ApplyMusicVolume();
            }
        }

        private void ApplyMusicVolume()
        {
            float fade = Mathf.Clamp01(_musicFade);
            if (_bgm != null)
            {
                _bgm.volume = _bgmVolume * _bgmScale * fade;
            }
            if (_stageMusic != null)
            {
                _stageMusic.Volume = _stageMusicVolume * _bgmScale * fade;
            }
        }

        private void Awake()
        {
            _picker = new SoundPicker(SoundBank.Load());
            foreach (ClipOverride entry in _overrides)
            {
                if (entry != null && entry.Clip != null)
                {
                    _picker.SetOther(entry.Id, entry.Clip);
                }
            }
            // 一覧にない音は、ここで合成しておく（試合の途中で合成すると、そのコマが重くなる）。
            foreach (SoundId id in (SoundId[])Enum.GetValues(typeof(SoundId)))
            {
                _picker.ClipOf(id);
            }

            _bgm = gameObject.AddComponent<AudioSource>();
            _normalClip = _bgmOverride != null ? _bgmOverride : ProceduralAudio.CreateBgm();
            _tenseClip = _tenseBgmOverride != null ? _tenseBgmOverride : ProceduralAudio.CreateTenseBgm();
            _bgm.clip = _normalClip;
            _bgm.loop = true;
            _bgm.playOnAwake = false;
            var flow = FindFirstObjectByType<GameFlow>();
            _stageCue = flow != null && flow.TargetStage != null ? flow.TargetStage.Music : null;
            if (_stageCue != null && !_stageCue.IsPlayable)
            {
                Debug.LogError($"{name}: ステージ {flow.TargetStage.DisplayName} の {_stageCue.UnplayableMessage}。代わりに仮の BGM を鳴らす", this);
                _stageCue = null;
            }
            if (_stageCue != null)
            {
                _stageMusic = new LoopingMusic(gameObject, this);
            }
            ApplySettings(GameSettings.Load());

            _se = new SoundVoices(gameObject, SePoolSize);
        }

        private void Start()
        {
            BgmOn = _playBgmOnStart;
        }

        private void Update()
        {
            _stageMusic?.Update();
            UpdateMusicStart();
        }

        /// <summary>オプションの BGM と効果音の音量を当てる（docs/15 T6-9。全体の音量は AudioListener）。</summary>
        public void ApplySettings(GameSettings settings)
        {
            _bgmScale = settings.Bgm01;
            _seScale = settings.Se01;
            ApplyMusicVolume();
        }

        /// <summary>今の BGM の音量（オプションを掛けたもの。ステージの曲なら曲ごとの音量も掛けたもの。テスト用）。</summary>
        public float BgmVolume => _stageMusic != null ? _stageMusic.Volume * _stageCue.Volume : _bgm != null ? _bgm.volume : 0f;

        /// <summary>今の効果音の音量の倍率（オプション。テスト用）。</summary>
        public float SeScale => _seScale;

        /// <summary>効果音の音量（効果音の音源の音量 × オプション）。自分で音源を持って鳴らし続ける音（速さの風。V-9）が掛ける。</summary>
        public float EffectsVolume => _seVolume * _seScale;

        /// <summary>効果音 id の音（録りがいくつかあれば 1 つ目。Awake の前なら null）。</summary>
        public AudioClip ClipOf(SoundId id) => _picker?.ClipOf(id);

        /// <summary>効果音を鳴らす。pitchJitter は音の高さの揺らぎ（0.05 なら ±5%。同じ音の連続を単調にしない）。</summary>
        public void Play(SoundId id, float volume = 1f, float pitchJitter = 0f)
        {
            PlayPitched(id, volume, 1f + pitchJitter * (float)(_pitchRandom.NextDouble() * 2.0 - 1.0));
        }

        /// <summary>
        /// 効果音を鳴らさないか（リプレイで遠くへ飛んだ直後。状態が一度に大きく変わるので、効果音がまとめて鳴らないように。docs/23 T10-10）。
        /// BGM は止めない。
        /// </summary>
        public bool EffectsMuted { get; set; }

        /// <summary>効果音を、音の高さ pitch（1 で元の高さ。2 で 1 オクターブ上）で鳴らす（コインの連鎖の音階など）。</summary>
        public void PlayPitched(SoundId id, float volume, float pitch)
        {
            if (_se == null || EffectsMuted)
            {
                return;
            }
            AudioClip clip = _picker.Next(id, out float tuned);
            _se.Play(clip, _seVolume * _seScale * volume, pitch * tuned);
            Remember(id);
        }

        /// <summary>
        /// 効果音を、今から seconds 秒後に聞こえるように鳴らす（これから止まる絵に合わせる音。音が耳に届くまでの遅れの分だけ早く鳴らす。間に合わなければ
        /// すぐに鳴らす）。
        /// </summary>
        public void PlayIn(SoundId id, float seconds, float volume = 1f)
        {
            if (_se == null || EffectsMuted)
            {
                return;
            }
            AudioClip clip = _picker.Next(id, out float tuned);
            _se.PlayAt(clip, _seVolume * _seScale * volume, tuned, AudioSettings.dspTime + seconds - MusicClock.Find().Latency);
            Remember(id);
        }

        private void Remember(SoundId id)
        {
            _history.Add(id);
            if (_history.Count > 64)
            {
                _history.RemoveAt(0);
            }
        }
    }
}
