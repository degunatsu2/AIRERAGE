using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Airerage.Runtime
{
    /// <summary>
    /// 画面の動きを撮るときだけの時計（tools/video/film_ui）。写しのプロジェクトで、Time.unscaledTime・unscaledDeltaTime・AudioSettings.dspTime の
    /// 代わりに使う。1 コマごとに決まった秒数だけ進むので、描くのが遅い PC でも、遊んでいるときと同じ動きを 1 コマずつ撮れる。
    /// 鳴らした音は、いつ・どの音を・どの大きさで鳴らしたかを記録する（後で映像に合わせて混ぜる）。
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class FilmClock : MonoBehaviour
    {
        private static double _now;
        private static float _delta;
        private static double _zero;
        private static string _folder;
        private static readonly HashSet<string> Exported = new HashSet<string>();
        private static readonly List<string> Lines = new List<string>();

        public static bool On { get; private set; }
        public static float Now => On ? (float)_now : Time.unscaledTime;
        public static float Delta => On ? _delta : Time.unscaledDeltaTime;
        public static double Dsp => On ? _now : AudioSettings.dspTime;

        public static void Begin(float delta, string folder)
        {
            _now = 100.0;
            _delta = delta;
            _folder = folder;
            On = true;
            Time.captureDeltaTime = delta;
            DontDestroyOnLoad(new GameObject("FilmClock").AddComponent<FilmClock>().gameObject);
            Directory.CreateDirectory(Path.Combine(folder, "sounds"));
        }

        /// <summary>
        /// 場面 take を今から、every コマごとに撮る。音の時刻は撮り始めからの通しで残し、混ぜるとき（film_ui.py の mix）に場面の始まりから数え直す。
        /// </summary>
        public static void Take(string take, int every)
        {
            _zero = _now;
            Add("take", _now, take, every);
        }

        public static double Elapsed => _now - _zero;

        public static void End()
        {
            On = false;
            Time.captureDeltaTime = 0f;
        }

        public static void Write(string path) => File.WriteAllLines(path, Lines);

        private void Update()
        {
            if (On)
            {
                _now += _delta;
            }
        }

        /// <summary>効果音 1 つ（at は鳴る時刻。予約した音は、記録した時刻も残す）。</summary>
        public static void Sound(string id, AudioClip clip, float volume, float pitch, double at)
        {
            if (!On || clip == null)
            {
                return;
            }
            if (Exported.Add(id))
            {
                Export(Path.Combine(_folder, "sounds", id + ".f32"), clip);
            }
            Add("sound", at, id, volume, pitch, _now);
        }

        /// <summary>まだ鳴っていない予約を取り消した。</summary>
        public static void SoundCancel(int voices)
        {
            if (On)
            {
                Add("cancel", _now, voices);
            }
        }

        public static void Music(int host, int source, string clip, double at, double end, int from, float speed)
        {
            if (On)
            {
                Add("music", _now, host, source, clip, at, end, from, speed);
            }
        }

        public static void MusicVolume(int host, float volume)
        {
            if (On)
            {
                Add("volume", _now, host, volume);
            }
        }

        public static void MusicStop(int host)
        {
            if (On)
            {
                Add("stop", _now, host);
            }
        }

        private static void Add(string kind, double now, params object[] values)
        {
            var parts = new List<string> { kind, now.ToString("F5", CultureInfo.InvariantCulture) };
            foreach (object value in values)
            {
                parts.Add(System.Convert.ToString(value, CultureInfo.InvariantCulture));
            }
            Lines.Add(string.Join("\t", parts));
        }

        // 音の中身を、左右を混ぜた 32 ビットの小数のまま書き出す（先頭の 4 バイトがサンプリング周波数）。
        private static void Export(string path, AudioClip clip)
        {
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0))
            {
                Debug.LogWarning($"音の中身を読めない: {clip.name}");
                return;
            }
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(clip.frequency);
                for (int i = 0; i < clip.samples; i++)
                {
                    float sum = 0f;
                    for (int c = 0; c < clip.channels; c++)
                    {
                        sum += data[i * clip.channels + c];
                    }
                    writer.Write(sum / clip.channels);
                }
            }
        }
    }
}
