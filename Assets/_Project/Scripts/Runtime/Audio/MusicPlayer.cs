using System.Collections.Generic;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using UnityEngine;

namespace Airerage.Runtime.Audio
{
    /// <summary>
    /// メニューの BGM（docs/18 6 章）。いつも読み込む App のシーンに置き、GameFlow がメニューへ向かうと曲を鳴らし、試合へ向かうと
    /// 小さくして止める（試合の BGM は試合のシーンの GameAudio が鳴らす）。メニューの中では、出している画面（MenuScreens.Music）で
    /// 曲を選ぶ: タイトル・メインメニュー・オプション・ネットワーク対戦の接続と待機所はタイトルの曲、キャラクター選択・CPU の強さ・
    /// ステージ選択は選択の曲。曲が変わるときは今の曲を小さくして止めてから、次の曲を頭から鳴らす（小さくしている途中で元の画面へ
    /// 戻ったら、止めずに大きさを戻す）。
    /// ただし、キャラクター選択からメインメニューへ戻ったときだけは、タイトルの曲を止めた所の続きから、少しずつ大きくして鳴らす
    /// （ユーザーの要望、2026-11-07）。メニューの外へ出たときや、ほかの画面（ネットワーク対戦の待機所など）で頭から鳴らしたときは、
    /// 止めた所を忘れる。
    /// ループは LoopingMusic が、サンプルの単位でつなぐ（前奏は 1 回だけ）。音量はオプションの BGM の音量（GameSettings）を掛ける。
    /// タイトルの曲は、ショップで交換したステージの曲に替えられる（L-4。docs/23 6.28。MenuStage。ショップの MUSIC のタブでカーソルを
    /// 合わせている間は、その曲を試しに流す PreviewStage）。曲のないステージ・鳴らせない曲なら、いつものタイトルの曲。
    /// サウンドテスト（L-5。docs/23 6.29）で聞いている間は、画面の曲の代わりにその曲を鳴らす（Audition。速さも変えられる。null なら無音）。
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        /// <summary>メニューで流す曲の種類（MenuScreens が今の画面から決める）。</summary>
        public enum MenuTrack
        {
            /// <summary>まだ画面を出していない（メニューのシーンを読み込んだ直後）。何も鳴らし始めない。</summary>
            None,
            Title,
            Select,
        }

        [Tooltip("タイトル・メインメニューの曲")]
        [SerializeField] private MusicCue _menuMusic;
        [Tooltip("キャラクター選択・CPU の強さ・ステージ選択の曲（なければタイトルの曲）")]
        [SerializeField] private MusicCue _selectMusic;
        [Range(0f, 1f)] [SerializeField] private float _volume = 0.8f;
        [SerializeField] private float _fadeOutSeconds = 0.8f;

        private LoopingMusic _music;
        private GameFlow _flow;
        private MenuScreens _menus;
        private MusicCue _cue;
        private MusicCue _wanted;
        // 鳴らせないことを知らせた曲（毎フレーム同じエラーを出さない）。
        private readonly HashSet<MusicCue> _reported = new HashSet<MusicCue>();
        private float _scale = 1f;
        private float _fade = 1f;
        // キャラクター選択へ移るときにタイトルの曲を止めた位置（サンプル。なければ -1）と、選択の曲の画面のうち最後に出していたのが
        // キャラクター選択か。
        private int _resumeAt = -1;
        private bool _lastSelectWasCharacter;
        // 今のタイトルの曲（いつもの曲か、ショップで選んだステージの曲）。
        private MusicCue _titleCue;
        // サウンドテストで聞いている曲（null なら無音）と速さ。
        private MusicCue _audition;
        private float _auditionSpeed = 1f;

        /// <summary>タイトルとメニューで流すステージの曲（ステージのシーンの名前。空ならいつもの曲。起動時にプロフィールから読む）。</summary>
        public string MenuStage { get; set; } = string.Empty;

        /// <summary>ショップで試しに流しているか（MenuStage より先に PreviewStage を使う）。</summary>
        public bool Previewing { get; private set; }

        /// <summary>ショップで試しに流しているステージの曲（試していない・いつものタイトルの曲を試しているときは空）。</summary>
        public string PreviewStage { get; private set; } = string.Empty;

        /// <summary>今のタイトルの曲（テスト用）。</summary>
        public MusicCue TitleCue => _titleCue;

        /// <summary>今鳴らしている曲（止めているあいだ、小さくして止める途中は null）。</summary>
        public MusicCue Current => _cue != null && _cue == _wanted ? _cue : null;

        /// <summary>タイトル・メインメニューの曲（テスト用）。</summary>
        public MusicCue MenuMusic => _menuMusic;

        /// <summary>キャラクター選択・ステージ選択の曲（テスト用）。</summary>
        public MusicCue SelectMusic => _selectMusic;

        /// <summary>曲を頭から鳴らした回数（テスト用。画面を移っても同じ曲なら続けて鳴らすことを確かめる）。</summary>
        public int PlayCount { get; private set; }

        /// <summary>タイトルの曲を続きから鳴らした回数（テスト用）。</summary>
        public int ResumeCount { get; private set; }

        /// <summary>最後に続きから鳴らした位置（サンプル。テスト用）。</summary>
        public int LastResumeFrom { get; private set; } = -1;

        /// <summary>曲を鳴らしている部品（拍の時計 MusicClock と、曲に合わせて鳴らす効果音が、鳴っている所を読む）。</summary>
        public LoopingMusic Music => _music;

        /// <summary>今鳴っている位置（サンプル。止めていれば -1。テスト用）。</summary>
        public int Position => _music != null ? _music.Position : -1;

        /// <summary>サウンドテストで聞いているか（画面の曲の代わりに AuditionCue を鳴らす。StopAudition まで）。</summary>
        public bool Auditioning { get; private set; }

        /// <summary>サウンドテストで聞いている曲（無音にしているときは null）。</summary>
        public MusicCue AuditionCue => _audition;

        /// <summary>今の曲の速さ（1 で元の速さ。テスト用）。</summary>
        public float Speed => _music != null ? _music.Speed : 1f;

        /// <summary>
        /// サウンドテストで聞く曲の速さ（1 か、残り 1 分の速さ SoundTestCatalog.LastMinuteSpeed。音の高さも変わる）。聞いている曲には
        /// すぐに当てる。
        /// </summary>
        public float AuditionSpeed
        {
            get => _auditionSpeed;
            set
            {
                _auditionSpeed = Mathf.Clamp(value, 0.5f, 2f);
                if (Auditioning && _music != null && _cue != null && _cue == _audition)
                {
                    _music.Speed = _auditionSpeed;
                }
            }
        }

        private void Awake()
        {
            _music = new LoopingMusic(gameObject, this);
            ApplySettings(GameSettings.Load());
            // ショップで選んだメニューの曲（読めなければいつもの曲。読み込みの失敗は ProfileStore がログに書く）。
            MenuStage = Profile.ProfileStore.Default.Load().MenuMusic ?? string.Empty;
        }

        private void Update()
        {
            if (_flow == null)
            {
                _flow = FindFirstObjectByType<GameFlow>();
            }
            _wanted = Wanted();
            if (_wanted == null)
            {
                // メニューの外: 止めた所は忘れる。
                _resumeAt = -1;
            }
            else if (_menus != null && _menus.Music == MenuTrack.Select)
            {
                _lastSelectWasCharacter = _menus.ShowingCharacterSelect;
            }
            // 違う曲にする（止める）ときは小さくしてから止める。元の曲に戻ったら大きさを戻す。
            bool leaving = _cue != null && _cue != _wanted;
            _fade = Mathf.MoveTowards(_fade, leaving ? 0f : 1f, Time.unscaledDeltaTime / Mathf.Max(0.01f, _fadeOutSeconds));
            if (leaving && _fade <= 0f)
            {
                // タイトルの曲から選択の曲へ移るときは、止めた位置を覚える（キャラクター選択から戻ったら続きから鳴らす）。選択の曲を
                // 止めるときは、覚えた位置をそのまま残す。
                if (_cue == _titleCue)
                {
                    _resumeAt = _wanted != null ? _music.Position : -1;
                }
                Stop();
            }
            if (_cue == null && _wanted != null)
            {
                if (_wanted == _titleCue && _resumeAt >= 0 && _lastSelectWasCharacter && _menus != null && _menus.ShowingMain)
                {
                    Resume(_titleCue, _resumeAt);
                }
                else
                {
                    if (_wanted == _titleCue)
                    {
                        _resumeAt = -1;
                    }
                    Play(_wanted);
                }
            }
            ApplyVolume();
            _music.Update();
        }

        // 曲を from のサンプルから、小さい音から大きくしながら鳴らす（続きから）。
        private void Resume(MusicCue cue, int from)
        {
            Stop();
            if (cue == null || cue.Clip == null)
            {
                return;
            }
            _cue = cue;
            _fade = 0f;
            _resumeAt = -1;
            ResumeCount++;
            LastResumeFrom = from;
            ApplyVolume();
            _music.Speed = 1f;
            _music.PlayFrom(cue, from);
        }

        // 今の画面で流したい曲（メニューの外と、メニューの画面を出す前は null）。
        private MusicCue Wanted()
        {
            if (_flow == null || _flow.Target != GameFlow.FlowScreen.Menu)
            {
                return null;
            }
            if (Auditioning)
            {
                return Playable(_audition);
            }
            if (_menus == null)
            {
                // メニューのシーンを読み込んでいる途中は見つからない（試合から戻るたびに新しいものを探す）。
                _menus = FindFirstObjectByType<MenuScreens>();
            }
            MenuTrack track = _menus != null ? _menus.Music : MenuTrack.None;
            _titleCue = ChooseTitleCue();
            switch (track)
            {
                case MenuTrack.Title:
                    return _titleCue;
                case MenuTrack.Select:
                    MusicCue select = Playable(_selectMusic);
                    return select != null ? select : _titleCue;
                default:
                    return null;
            }
        }

        /// <summary>
        /// ショップの MUSIC のタブで、ステージ stage の曲を試しに流す（空ならいつものタイトルの曲。選んでいる曲が別でも）。StopPreview まで続く。
        /// </summary>
        public void Preview(string stage)
        {
            Previewing = true;
            PreviewStage = stage ?? string.Empty;
        }

        /// <summary>試しに流すのをやめる（選んでいるタイトルの曲に戻る）。</summary>
        public void StopPreview()
        {
            Previewing = false;
            PreviewStage = string.Empty;
        }

        /// <summary>
        /// サウンドテストで曲 cue を聞く（null なら無音にする）。immediate なら今の曲をすぐに止めて頭（前奏）から鳴らす（同じ曲でも頭から）。
        /// そうでなければ、今の曲を小さくして止めてから次の曲を鳴らす（順に・ランダムに流すときの曲のつなぎ）。StopAudition まで続く。
        /// </summary>
        public void Audition(MusicCue cue, bool immediate = true)
        {
            Auditioning = true;
            _audition = cue;
            _resumeAt = -1;
            if (!immediate)
            {
                return;
            }
            Stop();
            MusicCue playable = Playable(cue);
            if (playable != null && _flow != null && _flow.Target == GameFlow.FlowScreen.Menu)
            {
                Play(playable);
            }
        }

        /// <summary>サウンドテストで聞くのをやめる（画面の曲へ戻る。速さも元に戻す）。</summary>
        public void StopAudition()
        {
            if (!Auditioning)
            {
                return;
            }
            Auditioning = false;
            _audition = null;
            _auditionSpeed = 1f;
            // 聞いていた曲がそのまま画面の曲になるとき（タイトルの曲）は、止めずに元の速さへ戻す。
            if (_music != null)
            {
                _music.Speed = 1f;
            }
        }

        // タイトルの曲: 試している曲 → ショップで選んだ曲 → いつもの曲（曲のないステージ・鳴らせない曲は飛ばす）。
        private MusicCue ChooseTitleCue()
        {
            MusicCue chosen = Previewing ? StageMusic(PreviewStage) : StageMusic(MenuStage);
            return chosen != null ? chosen : Playable(_menuMusic);
        }

        private MusicCue StageMusic(string stage)
        {
            if (string.IsNullOrEmpty(stage) || _flow == null)
            {
                return null;
            }
            StageDefinition definition = _flow.FindStage(stage);
            return definition != null ? Playable(definition.Music) : null;
        }

        // 鳴らせる曲ならそのまま、鳴らせない（曲のファイルを読み込めていない）ならエラーを 1 回出して null。
        private MusicCue Playable(MusicCue cue)
        {
            if (cue == null || cue.IsPlayable)
            {
                return cue;
            }
            if (_reported.Add(cue))
            {
                Debug.LogError($"{name}: {cue.UnplayableMessage}", this);
            }
            return null;
        }

        /// <summary>曲を頭から鳴らす（前奏から）。</summary>
        public void Play(MusicCue cue)
        {
            Stop();
            if (cue == null || cue.Clip == null)
            {
                return;
            }
            _cue = cue;
            _fade = 1f;
            PlayCount++;
            ApplyVolume();
            // サウンドテストの曲だけ速さを変えられる（ほかの曲はいつも元の速さ）。
            _music.Speed = Auditioning && cue == _audition ? _auditionSpeed : 1f;
            _music.Play(cue);
        }

        /// <summary>すぐに止める。</summary>
        public void Stop()
        {
            _music.Stop();
            _cue = null;
            _fade = 1f;
        }

        /// <summary>オプションの BGM の音量を当てる（docs/15 T6-9）。</summary>
        public void ApplySettings(GameSettings settings)
        {
            _scale = settings.Bgm01;
            ApplyVolume();
        }

        private void ApplyVolume()
        {
            if (_music != null)
            {
                _music.Volume = _volume * _scale * _fade;
            }
        }
    }
}
