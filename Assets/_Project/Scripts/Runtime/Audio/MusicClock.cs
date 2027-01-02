using System;
using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Runtime.Audio
{
    /// <summary>
    /// 今鳴っている曲の拍の時計（docs/29 4.5 の 7。docs/18 4.22）。画面の動き（タイトルの演出・メニューの明滅・試合の合図など）を曲に合わせる
    /// ために、「今が何拍目か」を毎フレーム読めるようにする。試合ではステージの曲、メニューではメニューの曲を見る（曲と拍のデータがなければ、
    /// 1 分 120 拍の仮の拍で進む。Playing が false）。
    /// - 音の処理の時計（AudioSettings.dspTime）は約 21 ms ずつ進むので、そのまま読むと絵がかくつく。画面の時計で滑らかに進め、ずれを少しずつ
    ///   直す（大きくずれたとき＝曲が変わった・ループで戻ったときだけ、すぐに合わせる）。
    /// - 音は、混ぜてから耳に届くまでに少し遅れる（混ぜる単位と、ためておく数から計算する）。その分を引いて、聞こえている所を返す。
    /// 拍は画面の動きのためだけに使う。シミュレーションには使わない（同じ入力から同じ結果になることを壊さない）。
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class MusicClock : MonoBehaviour
    {
        // 曲がないときの仮の拍。
        private const double FallbackBeatSeconds = 0.5;
        // これより大きくずれたら、すぐに合わせる（秒）。小さいずれは、1 秒あたりこの割合で直す。
        private const double SnapSeconds = 0.08;
        private const double CorrectPerSecond = 6.0;
        // 鳴らしている部品を探し直す間隔（秒）。
        private const float SearchSeconds = 0.5f;

        private static MusicClock _instance;

        private GameAudio _match;
        private MusicPlayer _menu;
        private float _searchAt;
        private double _seconds;
        private double _free;
        private double _latency;
        private MusicCue _cue;
        private LoopingMusic _music;
        private BeatGrid _grid;
        private float _speed = 1f;

        /// <summary>読み込んでいるシーンの拍の時計（なければ作る。シーンをまたいで 1 つ）。</summary>
        public static MusicClock Find()
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<MusicClock>();
            }
            if (_instance == null)
            {
                var host = new GameObject("MusicClock");
                if (Application.isPlaying)
                {
                    DontDestroyOnLoad(host);
                }
                _instance = host.AddComponent<MusicClock>();
                _instance.Read(0.0);
            }
            return _instance;
        }

        /// <summary>曲の拍に合っているか（false なら仮の拍）。</summary>
        public bool Playing { get; private set; }

        /// <summary>見ている曲（なければ null）。</summary>
        public MusicCue Cue => _cue;

        /// <summary>曲の中の、今聞こえている所（秒。鳴らし始める前は負）。</summary>
        public double Seconds => Playing ? _seconds : _free;

        /// <summary>何拍目か（曲の最初の小節の頭が 0。それより前は負。仮の拍のときは、時計を作ってからの拍）。</summary>
        public double Beat { get; private set; }

        /// <summary>今の 1 拍の長さ（秒。曲の速さを変えていれば、その分短い）。</summary>
        public float BeatSeconds { get; private set; } = (float)FallbackBeatSeconds;

        /// <summary>今の拍の中の位置（0〜1）。</summary>
        public float Phase => (float)(Beat - Math.Floor(Beat));

        /// <summary>今の小節の中の拍（0〜4）。</summary>
        public float BarBeat => (float)(Beat - Math.Floor(Beat / BeatGrid.BeatsPerBar) * BeatGrid.BeatsPerBar);

        /// <summary>音が混ざってから耳に届くまでの、だいたいの遅れ（秒）。</summary>
        public double Latency => _latency;

        /// <summary>拍ごとに 1 へ跳ねて、decay（1 拍で減る速さ）で消えていく値（0〜1）。every は何拍ごとか。</summary>
        public float Pulse(float decay = 5f, int every = 1)
        {
            double beat = Beat / every;
            return Mathf.Exp(-decay * (float)(beat - Math.Floor(beat)) * every);
        }

        /// <summary>
        /// beats 拍ごとの区切りの、今の区切りが始まってからの秒。画面のくり返しの光（誘導の札・拠点の輪など）を曲に合わせるのに使う。
        /// </summary>
        public float Since(int beats) => (float)(Beat - Math.Floor(Beat / beats) * beats) * BeatSeconds;

        /// <summary>今から beat 拍目までの秒（過ぎていれば負）。</summary>
        public double SecondsUntil(double beat)
        {
            return Playing ? (_grid.TimeOf(beat) - _seconds) / _speed : beat * FallbackBeatSeconds - _free;
        }

        /// <summary>
        /// beat 拍目が鳴る、音の処理の時計（AudioSettings.dspTime）の時刻。曲にぴったり重ねる効果音の予約（UiSounds.PlayAt）に使う。曲が鳴って
        /// いない・仮の BGM のときは false。
        /// </summary>
        public bool TryGetDspTime(double beat, out double dspTime)
        {
            dspTime = 0.0;
            return Playing && _music != null && _music.TryGetTimeOf(_grid.TimeOf(beat), out dspTime);
        }

        /// <summary>今より後の、every 拍ごとの拍のうち最初のもの（lead 拍より近いものは飛ばす）。</summary>
        public double Next(int every = 1, double lead = 0.0) => Math.Floor((Beat + lead) / every + 1e-6) * every + every;

        /// <summary>
        /// 音程のある効果音の高さ（AudioSource.pitch）。今の曲の調に合わせる。曲を速く鳴らしている（残り 1 分は 1.2 倍）と曲の高さも上がるので、
        /// 効果音も同じだけ上げる。
        /// </summary>
        public float TunedPitch => _cue != null ? Mathf.Pow(2f, _cue.SeShift / 12f) * _speed : 1f;

        private void Awake()
        {
            AudioSettings.GetDSPBufferSize(out int length, out int count);
            int rate = AudioSettings.outputSampleRate;
            // FMOD の説明にある平均の遅れ（ためておく数 − 1.5 個分）。
            _latency = rate > 0 ? Math.Max(0.0, (count - 1.5) * length / rate) : 0.0;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            Read(Time.unscaledDeltaTime);
            // ステージの足場の光る線が、曲に合わせて真ん中から外へ流れる（StageSurface.shader）。x は拍（4 小節で一回り）、y は強さ。
            Shader.SetGlobalVector(BeatId, new Vector4((float)(Beat - Math.Floor(Beat / 16.0) * 16.0), AccessibilitySettings.Current.Flash01, 0f, 0f));
        }

        private static readonly int BeatId = Shader.PropertyToID("_MusicBeat");

        // 曲の位置を読み、滑らかに進めた時計を合わせる。
        private void Read(double delta)
        {
            _free += delta;
            LoopingMusic music = FindMusic();
            _music = null;
            BeatGrid grid = null;
            double playhead = 0.0;
            float speed = 1f;
            if (music != null && music.Cue != null && music.Cue.Grid != null && music.TryGetPlayhead(out playhead))
            {
                grid = music.Cue.Grid;
                speed = music.Speed;
                _music = music;
            }
            else if (_match != null)
            {
                _match.TryGetTemporaryBgm(out playhead, out grid);
            }
            _cue = music != null ? music.Cue : null;
            _speed = _cue != null ? speed : 1f;
            if (grid == null)
            {
                _grid = null;
                Playing = false;
                Beat = _free / FallbackBeatSeconds;
                BeatSeconds = (float)FallbackBeatSeconds;
                return;
            }
            double heard = playhead - _latency * speed;
            if (!Playing || grid != _grid)
            {
                _seconds = heard;
            }
            else
            {
                _seconds += delta * speed;
                double error = heard - _seconds;
                _seconds += Math.Abs(error) > SnapSeconds ? error : error * Math.Min(1.0, CorrectPerSecond * delta);
            }
            _grid = grid;
            Playing = true;
            Beat = grid.BeatAt(_seconds);
            BeatSeconds = (float)(grid.BeatSeconds / speed);
        }

        // 今鳴っている曲。試合のステージの曲があればそれ、なければメニューの曲。
        private LoopingMusic FindMusic()
        {
            if (Time.unscaledTime >= _searchAt || Time.unscaledTime < _searchAt - SearchSeconds * 2f)
            {
                _searchAt = Time.unscaledTime + SearchSeconds;
                if (_match == null)
                {
                    _match = FindFirstObjectByType<GameAudio>();
                }
                if (_menu == null)
                {
                    _menu = FindFirstObjectByType<MusicPlayer>();
                }
            }
            if (_match != null && _match.StageMusicPlaying)
            {
                return _match.StageMusicPlayer;
            }
            return _menu != null && _menu.Music != null && _menu.Music.Cue != null ? _menu.Music : null;
        }
    }
}
