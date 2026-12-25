using System;
using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Audio
{
    /// <summary>
    /// 録音と計算から作った効果音（tools/audio の render_se.py --install が書き出す WAV）の一覧（docs/18 4.22）。Resources に 1 つ置き、
    /// メニューの効果音（<see cref="UiSounds"/>）と試合の効果音（<see cref="GameAudio"/>）が、合成の音（ProceduralAudio）より先に使う。
    /// 1 つの SoundId に録りがいくつかあれば、続けて同じ録りにならないように選ぶ（<see cref="SoundPicker"/>）。
    /// 音の高さのある音（Tuned）は C の五音音階で作ってあり、鳴っている曲の調に合わせて高さをずらして鳴らす（MusicClock.TunedPitch）。
    /// </summary>
    public sealed class SoundBank : ScriptableObject
    {
        public const string ResourcePath = "Audio/SoundBank";

        /// <summary>1 つの効果音。</summary>
        [Serializable]
        public sealed class Entry
        {
            public SoundId Id;
            public AudioClip[] Clips = new AudioClip[0];
            [Tooltip("音の高さのある音（鳴っている曲の調に合わせる）")]
            public bool Tuned;
        }

        [SerializeField] private Entry[] _entries = new Entry[0];

        private Dictionary<SoundId, Entry> _byId;

        /// <summary>ゲームが使う一覧（なければ null。その場合は合成の音だけで鳴らす）。</summary>
        public static SoundBank Load() => Resources.Load<SoundBank>(ResourcePath);

        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>一覧を入れ直す（ビルダー用）。</summary>
        public void Configure(Entry[] entries)
        {
            _entries = entries ?? new Entry[0];
            _byId = null;
        }

        /// <summary>id の録り。一覧にない・音声ファイルを読み込めていないときは false。</summary>
        public bool TryGet(SoundId id, out Entry entry)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<SoundId, Entry>();
                foreach (Entry each in _entries)
                {
                    if (each != null && each.Clips != null && Array.TrueForAll(each.Clips, clip => clip != null) && each.Clips.Length > 0)
                    {
                        _byId[each.Id] = each;
                    }
                }
            }
            return _byId.TryGetValue(id, out entry);
        }
    }

    /// <summary>
    /// 効果音を鳴らすたびに、どの録りをどの高さで鳴らすかを決める。一覧（SoundBank）→ 差し替え → 合成の順に探す。録りが 2 つ以上ある音は、
    /// 直前と違う録りを選ぶ。表示だけのもの（シミュレーションには使わない）。
    /// </summary>
    public sealed class SoundPicker
    {
        private readonly SoundBank _bank;
        private readonly Dictionary<SoundId, AudioClip> _others = new Dictionary<SoundId, AudioClip>();
        private readonly Dictionary<SoundId, int> _last = new Dictionary<SoundId, int>();
        private readonly System.Random _random = new System.Random(7);

        public SoundPicker(SoundBank bank)
        {
            _bank = bank;
        }

        /// <summary>一覧にないときに使う音（差し替えの音声ファイル）。</summary>
        public void SetOther(SoundId id, AudioClip clip)
        {
            _others[id] = clip;
        }

        /// <summary>id の音（一覧の 1 つ目の録り。なければ差し替え・合成した音）。</summary>
        public AudioClip ClipOf(SoundId id)
        {
            if (_bank != null && _bank.TryGet(id, out SoundBank.Entry entry))
            {
                return entry.Clips[0];
            }
            if (!_others.TryGetValue(id, out AudioClip clip) || clip == null)
            {
                clip = ProceduralAudio.CreateClip(id);
                _others[id] = clip;
            }
            return clip;
        }

        /// <summary>次に鳴らす録りと、曲の調に合わせる高さ（合わせない音は 1）。</summary>
        public AudioClip Next(SoundId id, out float pitch)
        {
            pitch = 1f;
            if (_bank == null || !_bank.TryGet(id, out SoundBank.Entry entry))
            {
                return ClipOf(id);
            }
            if (entry.Tuned)
            {
                pitch = MusicClock.Find().TunedPitch;
            }
            int count = entry.Clips.Length;
            if (count == 1)
            {
                return entry.Clips[0];
            }
            int index = _last.TryGetValue(id, out int last) ? (last + 1 + _random.Next(count - 1)) % count : _random.Next(count);
            _last[id] = index;
            return entry.Clips[index];
        }
    }

    /// <summary>
    /// 効果音を鳴らす音源の並び。空いている音源から使い、鳴り終わっていない音の高さを変えない。決まった時刻（音の処理の時計）に鳴らす予約もできる
    /// （曲の拍ちょうどに重ねる音・これから止まる絵に合わせる音）。
    /// </summary>
    public sealed class SoundVoices
    {
        private readonly AudioSource[] _sources;
        private readonly double[] _until;
        private int _next;

        public SoundVoices(GameObject host, int count)
        {
            _sources = new AudioSource[count];
            _until = new double[count];
            for (int i = 0; i < count; i++)
            {
                _sources[i] = host.AddComponent<AudioSource>();
                _sources[i].playOnAwake = false;
            }
        }

        /// <summary>すぐに鳴らす。</summary>
        public void Play(AudioClip clip, float volume, float pitch)
        {
            AudioSource source = Take(clip, AudioSettings.dspTime, pitch);
            source.pitch = pitch;
            source.volume = 1f;
            source.PlayOneShot(clip, volume);
        }

        /// <summary>dspTime（AudioSettings.dspTime の時刻）ちょうどに鳴らす。過ぎていれば、すぐに鳴らす。</summary>
        public void PlayAt(AudioClip clip, float volume, float pitch, double dspTime)
        {
            double at = Math.Max(dspTime, AudioSettings.dspTime);
            AudioSource source = Take(clip, at, pitch);
            source.pitch = pitch;
            source.volume = volume;
            source.clip = clip;
            source.PlayScheduled(at);
        }

        /// <summary>まだ鳴り始めていない予約を取り消す（演出を飛ばしたとき）。</summary>
        public void CancelScheduled()
        {
            double now = AudioSettings.dspTime;
            for (int i = 0; i < _sources.Length; i++)
            {
                if (_sources[i].clip != null && _until[i] - Length(_sources[i].clip, _sources[i].pitch) > now)
                {
                    _sources[i].Stop();
                    _until[i] = now;
                }
            }
        }

        private static double Length(AudioClip clip, float pitch) => clip.length / Math.Max(0.05f, Mathf.Abs(pitch));

        // 空いている音源（なければ、いちばん先に鳴り終わるもの）。
        private AudioSource Take(AudioClip clip, double start, float pitch)
        {
            double now = AudioSettings.dspTime;
            int best = -1;
            for (int i = 0; i < _sources.Length; i++)
            {
                int index = (_next + i) % _sources.Length;
                if (_until[index] <= now)
                {
                    best = index;
                    break;
                }
                if (best < 0 || _until[index] < _until[best])
                {
                    best = index;
                }
            }
            _next = (best + 1) % _sources.Length;
            _until[best] = Math.Max(start, now) + Length(clip, pitch);
            if (_sources[best].clip != null)
            {
                // 予約で使った後の音源を、PlayOneShot で使い直せるようにする。
                _sources[best].Stop();
                _sources[best].clip = null;
            }
            return _sources[best];
        }
    }
}
