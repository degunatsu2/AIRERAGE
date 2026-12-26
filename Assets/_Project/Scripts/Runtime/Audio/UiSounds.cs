using System.Collections.Generic;
using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Runtime.Audio
{
    /// <summary>
    /// メニューの効果音（ユーザーの要望、2026-10-16。2026-12-25 に、新しい画面の動きに合わせて作り直した。docs/18 4.22）。音は、録音と計算で
    /// 作った一覧（<see cref="SoundBank"/>）から選ぶ。一覧にない音は、差し替え → 合成（ProceduralAudio）の順。音の高さのある音は、鳴っている曲の
    /// 調に合わせる。いつも読み込んでおく App のシーンに 1 つ置く（決定した直後に画面のシーンを外しても、音が途切れないように）。検証用の
    /// シーンを直接再生したときは、Find が今のシーンに作る。音量はオプションの効果音の音量（GameSettings。docs/15 T6-9）を掛ける。
    /// </summary>
    public sealed class UiSounds : MonoBehaviour
    {
        private const int HistoryLimit = 32;
        private const int Voices = 10;

        [Range(0f, 1f)] [SerializeField] private float _volume = 0.6f;
        [Tooltip("差し替えの音（一覧 SoundBank にない音だけ。なければ合成した仮の音）")]
        [SerializeField] private AudioClip _moveOverride;
        [SerializeField] private AudioClip _confirmOverride;
        [SerializeField] private AudioClip _pauseOverride;
        [SerializeField] private AudioClip _titleStartOverride;
        [SerializeField] private AudioClip _characterDecideOverride;
        [SerializeField] private AudioClip _whooshOverride;
        [SerializeField] private AudioClip _whooshBackOverride;

        private readonly List<SoundId> _history = new List<SoundId>();
        private SoundPicker _picker;
        private SoundVoices _voices;
        private float _scale = 1f;

        /// <summary>これまでに鳴らした音（古い順。最後の 32 個まで。テスト用）。</summary>
        public IReadOnlyList<SoundId> History => _history;

        /// <summary>読み込んでいるシーンのメニューの効果音（なければ今のシーンに作る）。</summary>
        public static UiSounds Find()
        {
            var sounds = FindFirstObjectByType<UiSounds>();
            return sounds != null ? sounds : new GameObject("UiSounds").AddComponent<UiSounds>();
        }

        private void Awake()
        {
            _picker = new SoundPicker(SoundBank.Load());
            _picker.SetOther(SoundId.UiMove, _moveOverride);
            _picker.SetOther(SoundId.UiConfirm, _confirmOverride);
            _picker.SetOther(SoundId.UiPause, _pauseOverride);
            _picker.SetOther(SoundId.UiTitleStart, _titleStartOverride);
            _picker.SetOther(SoundId.UiCharacterDecide, _characterDecideOverride);
            _picker.SetOther(SoundId.UiWhoosh, _whooshOverride);
            _picker.SetOther(SoundId.UiWhooshBack, _whooshBackOverride);
            _voices = new SoundVoices(gameObject, Voices);
            ApplySettings(GameSettings.Load());
        }

        /// <summary>オプションの効果音の音量を当てる（docs/15 T6-9）。</summary>
        public void ApplySettings(GameSettings settings)
        {
            _scale = settings.Se01;
        }

        /// <summary>鳴らす音（いくつかあれば 1 つ目。テスト用）。</summary>
        public AudioClip ClipOf(SoundId id) => _picker.ClipOf(id);

        /// <summary>効果音を鳴らす。</summary>
        public void Play(SoundId id) => Play(id, 1f, 0f);

        /// <summary>効果音を、大きさ volume（1 でそのまま）・高さ semitones（半音。五音音階の音の間を動かす）で鳴らす。</summary>
        public void Play(SoundId id, float volume, float semitones = 0f)
        {
            if (_picker == null)
            {
                return;                 // 再生していないエディタで画面だけを撮るとき（UiSnapshot）は、Awake を通らないので鳴らさない。
            }
            AudioClip clip = _picker.Next(id, out float pitch);
            _voices.Play(clip, _volume * _scale * volume, pitch * Mathf.Pow(2f, semitones / 12f));
            Remember(id);
        }

        /// <summary>
        /// 効果音を、音の処理の時計（AudioSettings.dspTime）の時刻 dspTime ちょうどに鳴らす（曲の拍に重ねる音。タイトルの演出）。少し前もって
        /// 呼ぶ。飛ばしたら <see cref="CancelScheduled"/>。
        /// </summary>
        public void PlayAt(SoundId id, double dspTime, float volume = 1f, float semitones = 0f)
        {
            AudioClip clip = _picker.Next(id, out float pitch);
            _voices.PlayAt(clip, _volume * _scale * volume, pitch * Mathf.Pow(2f, semitones / 12f), dspTime);
            Remember(id);
        }

        /// <summary>まだ鳴り始めていない予約（PlayAt）を取り消す。</summary>
        public void CancelScheduled() => _voices.CancelScheduled();

        private void Remember(SoundId id)
        {
            _history.Add(id);
            if (_history.Count > HistoryLimit)
            {
                _history.RemoveAt(0);
            }
        }
    }
}
