using Airerage.Runtime.Audio;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// タイトルの画面の、ロゴの後ろの舞台（docs/15 6.80）。画面いっぱいに置き、ロゴ（<see cref="TitleLogo"/>）はこの手前に重ねる。
    /// - ゲームを始めたとき（<see cref="PlayOpening"/>）: タイトルの曲の前奏に合わせて <see cref="TitleOpening"/> を見せ、つながった瞬間
    ///   （曲の本編の頭）にロゴへ引き継ぐ。曲がまだ鳴っていない間は最初の色のまま待ち、鳴らせないときは仮の拍で進める。
    /// - メインメニューから戻ったとき（<see cref="PlayShort"/>）: ロゴの短い演出と一緒に、帯と「PRESS ANY BUTTON」を出す。
    /// どちらも、いつ押されてもメインメニューへ進める（演出で待たせない）。
    /// 状態はシリアライズしてあるので、画面の切り替えの写し（Instantiate）も同じ所から続く。
    /// </summary>
    public sealed class TitleStage : ShapeGraphic
    {
        // 曲が鳴り始めるのを待つ長さ（秒）。過ぎたら仮の拍（1 分 120 拍）で進める。
        private const float SilentWait = 1.2f;
        private const float SilentBeat = 0.5f;
        // 曲の途中から始まったとき、ここまでの遅れなら、過ぎた分を飛ばして曲に合わせる（拍）。
        private const double LateBeats = 2.5;

        [SerializeField] private TitleLogo _logo;
        [Tooltip("つながって窓が開くときに、少し寄った所から引く背景のカメラ（なくてもよい）")]
        [SerializeField] private MenuCameraDrift _camera;

        [SerializeField, HideInInspector] private bool _opening;
        [SerializeField, HideInInspector] private bool _aligned;
        [SerializeField, HideInInspector] private double _shift;
        [SerializeField, HideInInspector] private float _startedAt;
        [SerializeField, HideInInspector] private bool _silent;
        // 帯と案内が出始めた時刻（最初の演出の間は使わない）。
        [SerializeField, HideInInspector] private float _shownAt = -1000f;
        [SerializeField, HideInInspector] private bool _connected;

        // 最初の演出の音: 拍・音・大きさ・高さ（半音）・音の頭から山までの秒（山を拍に合わせる）。曲の強い音に、絵の材質の音を重ねる（docs/18 4.22）。
        private readonly struct Sound
        {
            public readonly float Beat;
            public readonly SoundId Id;
            public readonly float Volume;
            public readonly float Semitones;
            public readonly float Peak;

            public Sound(float beat, SoundId id, float volume, float semitones = 0f, float peak = 0f)
            {
                Beat = beat;
                Id = id;
                Volume = volume;
                Semitones = semitones;
                Peak = peak;
            }
        }

        // 切り替わりの音（TitleCut）の山までの秒（tools/audio/sounds/match.py の title_cut）。
        private const float CutPeak = 0.09f;
        // 音を予約する早さ（秒）。
        private const double SoundAhead = 0.4;

        private static readonly Sound[] Sounds = BuildSounds();

        // この部品が音を鳴らすか。画面の切り替えの写し（Instantiate）では鳴らさないように、写らない値にしておく。
        [System.NonSerialized] private bool _sounding;
        [System.NonSerialized] private int _nextSound;

        private TitleOpening _painter;
        private TitleIdle _idle;

        private static Sound[] BuildSounds()
        {
            var sounds = new System.Collections.Generic.List<Sound>();
            for (int i = 0; i < TitleOpening.Cuts.Length; i++)
            {
                // 後半（RAGE）へ向けて、少しずつ強く。
                sounds.Add(new Sound(TitleOpening.Cuts[i], SoundId.TitleCut, 0.7f + 0.04f * i, 0f, CutPeak));
            }
            sounds.Add(new Sound(TitleOpening.WordAt, SoundId.TitleSlam, 1f));
            sounds.Add(new Sound(TitleOpening.SwapAt, SoundId.TitleCut, 0.8f, -3f, CutPeak));
            // ワイヤーが角に掛かるたびに、五音音階で上がる（最後のアンカーは、つながる音）。
            float[] steps = { 0f, 2f, 4f, 7f, 9f };
            for (int i = 0; i < steps.Length; i++)
            {
                sounds.Add(new Sound(TitleOpening.Arrivals[i], SoundId.TitlePin, 0.8f + 0.05f * i, steps[i]));
            }
            sounds.Add(new Sound(TitleOpening.ConnectAt, SoundId.TitleConnect, 1f));
            return sounds.ToArray();
        }

        /// <summary>最初の演出の途中か。</summary>
        public bool Opening => _opening;

        /// <summary>最初の演出の、今の拍（途中でなければ終わりの拍）。</summary>
        public float OpeningBeat { get; private set; } = TitleOpening.EndAt;

        /// <summary>ロゴと背景のカメラを決める（シーンのビルダー用）。</summary>
        public void Configure(TitleLogo logo, MenuCameraDrift camera)
        {
            _logo = logo;
            _camera = camera;
            raycastTarget = false;
        }

        /// <summary>ゲームを始めたときの演出（曲の前奏に合わせて約 7 秒）。</summary>
        public void PlayOpening()
        {
            _opening = true;
            _aligned = false;
            _silent = false;
            _connected = false;
            _startedAt = Time.unscaledTime;
            _sounding = true;
            _nextSound = 0;
            OpeningBeat = -TitleOpening.Lead;
            if (_logo != null)
            {
                _logo.Hide();
            }
            SetVerticesDirty();
        }

        /// <summary>短い演出（メインメニューから戻ったとき）。</summary>
        public void PlayShort()
        {
            StopSounds();
            _opening = false;
            _shownAt = Time.unscaledTime;
            OpeningBeat = TitleOpening.EndAt;
            if (_logo != null)
            {
                _logo.Play();
            }
            SetVerticesDirty();
        }

        /// <summary>最初の演出を beat 拍目の所にする（途中のコマを撮るテスト用。そこから仮の拍で進む）。</summary>
        public void SeekOpening(float beat)
        {
            PlayOpening();
            _silent = true;
            _startedAt = Time.unscaledTime - (beat + TitleOpening.Lead) * SilentBeat - SilentWait;
            Step();
        }

        protected override void OnDisable()
        {
            // 途中で押されてメインメニューへ進んだら、まだ鳴っていない音を取り消す。
            StopSounds();
            base.OnDisable();
        }

        private void Update()
        {
            Step();
            SetVerticesDirty();
        }

        private void StopSounds()
        {
            if (!_sounding)
            {
                return;
            }
            _sounding = false;
            var sounds = FindFirstObjectByType<UiSounds>();
            if (sounds != null)
            {
                sounds.CancelScheduled();
            }
        }

        // これから SoundAhead 秒の間に来る音を予約する。曲が鳴っていれば、曲のその拍が鳴る時刻ちょうどに。
        private void ScheduleSounds()
        {
            if (!_sounding || (!_aligned && !_silent))
            {
                return;
            }
            MusicClock clock = MusicClock.Find();
            while (_nextSound < Sounds.Length)
            {
                Sound sound = Sounds[_nextSound];
                double until = _silent ? (sound.Beat - OpeningBeat) * SilentBeat : clock.SecondsUntil(sound.Beat + _shift);
                if (until - sound.Peak > SoundAhead)
                {
                    return;
                }
                _nextSound++;
                if (until < -0.1)
                {
                    // 途中から始まって、もう過ぎた所。
                    continue;
                }
                if (_silent || !clock.TryGetDspTime(sound.Beat + _shift, out double at))
                {
                    at = AudioSettings.dspTime + until - clock.Latency;
                }
                UiSounds.Find().PlayAt(sound.Id, at - sound.Peak, sound.Volume, sound.Semitones);
            }
        }

        private void Step()
        {
            if (!_opening || !Application.isPlaying)
            {
                return;
            }
            OpeningBeat = ReadBeat();
            ScheduleSounds();
            if (!_connected && OpeningBeat >= TitleOpening.ConnectAt)
            {
                _connected = true;
                float since = (OpeningBeat - TitleOpening.ConnectAt) * BeatSeconds;
                if (_logo != null)
                {
                    _logo.Connect(since);
                }
                if (_camera != null)
                {
                    _camera.PullBack(since);
                }
            }
            if (OpeningBeat >= TitleOpening.EndAt)
            {
                _opening = false;
                _shownAt = Time.unscaledTime - (TitleOpening.EndAt - TitleOpening.BandAt) * BeatSeconds;
            }
        }

        private float BeatSeconds => _silent ? SilentBeat : MusicClock.Find().BeatSeconds;

        // 今が、演出の何拍目か。曲の拍に合わせる（曲の頭に余白が長い曲では、拍をずらして早めに始める）。
        private float ReadBeat()
        {
            MusicClock clock = MusicClock.Find();
            float waited = Time.unscaledTime - _startedAt;
            if (!_silent && clock.Playing)
            {
                if (!_aligned)
                {
                    _aligned = true;
                    double at = clock.Beat;
                    double wanted = System.Math.Ceiling(at + TitleOpening.Lead);
                    _shift = at > -TitleOpening.Lead && at <= LateBeats ? 0.0 : wanted;
                }
                return (float)(clock.Beat - _shift);
            }
            if (_aligned && !_silent)
            {
                // 鳴っていた曲が止まった（音の設定を変えたなど）: 今の所から仮の拍で続ける。
                _silent = true;
                _startedAt = Time.unscaledTime - (OpeningBeat + TitleOpening.Lead) * SilentBeat - SilentWait;
                return OpeningBeat;
            }
            _silent |= waited > SilentWait;
            return waited <= SilentWait ? -TitleOpening.Lead : -TitleOpening.Lead + (waited - SilentWait) / SilentBeat;
        }

        // 案内が出始めるのは、帯の少し後（拍）。
        private const float PromptAfter = TitleOpening.PromptAt - TitleOpening.BandAt;

        protected override void Paint(ShapeBrush brush, float width)
        {
            TitleOpening.Placement at = LogoPlace();
            _idle ??= new TitleIdle();
            float anchor = at.Center.x + (TitleLogoShape.AnchorCenter.x - TitleLogoShape.Bounds.center.x) * at.Scale;
            float beat = Application.isPlaying ? Mathf.Max(0f, (float)MusicClock.Find().Beat) : 0f;
            if (_opening)
            {
                _painter ??= new TitleOpening();
                float now = OpeningBeat;
                _idle.Paint(brush, width, now - TitleOpening.BandAt, now - TitleOpening.PromptAt, beat, at.Center.y, anchor);
                _painter.PaintStage(brush, width, now, at, AccessibilitySettings.Current.Flash01 > 0.5f);
                return;
            }
            float shown = Application.isPlaying ? (Time.unscaledTime - _shownAt) / SilentBeat : 100f;
            _idle.Paint(brush, width, shown, shown - PromptAfter, beat, at.Center.y, anchor);
        }

        // ロゴの部品が置かれている所（この部品の描く座標で）。
        private TitleOpening.Placement LogoPlace()
        {
            if (_logo == null)
            {
                return new TitleOpening.Placement(new Vector2(0f, 108f), 1.356f);
            }
            float unit = Unit(rectTransform.rect);
            RectTransform logo = _logo.rectTransform;
            Vector2 center = rectTransform.InverseTransformPoint(logo.TransformPoint(logo.rect.center));
            Vector2 edge = rectTransform.InverseTransformPoint(logo.TransformPoint(logo.rect.center + Vector2.right));
            return new TitleOpening.Placement((center - rectTransform.rect.center) / unit, _logo.LogoScale * (edge - center).magnitude / unit);
        }
    }
}
