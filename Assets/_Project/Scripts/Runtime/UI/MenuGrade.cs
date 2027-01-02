using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メニューの後ろの世界（ステージ）を、画面のイメージカラーの 1 色で写す（docs/15 6.84）: 明るさだけを残して、暗い所は墨、中くらいは画面の色、明るい所は白にする。
    /// 色が付いているのは、選んでいる物（主役のモデル・札）だけになる。ステージ選択とタイトルでは、ステージの本当の色を見せる（濃さ 0）。
    /// メニューのカメラの画面全体の処理（Volume の ChannelMixer）で行うので、UI の色は変わらない。
    /// </summary>
    [RequireComponent(typeof(Volume))]
    public sealed class MenuGrade : MonoBehaviour
    {
        /// <summary>色と濃さが移る秒数。</summary>
        public const float Seconds = 0.28f;

        // 明るさ（人の目の感じ方の割合）と、画面の色に掛ける倍率。
        private static readonly Vector3 Luma = new Vector3(0.2126f, 0.7152f, 0.0722f);
        private const float Gain = 1.7f;

        // 明るい所の色の濃さ（0.5 = そのまま）。画面の色のまま明るくすると、NETWORK の空と街が目に痛い水色（赤が 0）になる。明るい所だけを淡くする。
        private const float DeepUntil = 0.35f;
        private const float PaleAt = 0.9f;
        private const float Pale = 0.36f;

        private Volume _volume;
        private VolumeProfile _profile;
        private ChannelMixer _mixer;
        private TextureCurve _paleness;
        private Color _from = MenuAccents.Default;
        private Color _to = MenuAccents.Default;
        private float _weightFrom;
        private float _weightTo;
        private float _at = -10f;

        /// <summary>画面の色と濃さ（移っている途中なら行き先。テスト用）。</summary>
        public Color Accent => _to;
        public float Weight => _weightTo;

        /// <summary>画面の色と濃さ（0 = ステージの本当の色、1 = 1 色）にする。</summary>
        public void Set(Color accent, float weight)
        {
            accent.a = 1f;
            // 本当の色に戻る間は、今の色のまま薄くする。
            if (weight <= 0f)
            {
                accent = _to;
            }
            if (accent == _to && Mathf.Approximately(weight, _weightTo))
            {
                return;
            }
            float t = Progress();
            // 本当の色から 1 色になるときは、初めからその色で濃くする。
            _from = Mathf.Lerp(_weightFrom, _weightTo, t) > 0.01f ? Color.Lerp(_from, _to, t) : accent;
            _weightFrom = Mathf.Lerp(_weightFrom, _weightTo, t);
            _to = accent;
            _weightTo = weight;
            _at = Application.isPlaying ? Time.unscaledTime : -10f;
            Apply();
        }

        private float Progress() => Application.isPlaying ? UiEase.Glide(UiEase.Clamp01((Time.unscaledTime - _at) / Seconds)) : 1f;

        private void Update()
        {
            if (Time.unscaledTime - _at < Seconds + 0.1f)
            {
                Apply();
            }
        }

        private void Apply()
        {
            if (_profile == null)
            {
                _volume = GetComponent<Volume>();
                _profile = ScriptableObject.CreateInstance<VolumeProfile>();
                _profile.hideFlags = HideFlags.HideAndDontSave;
                _mixer = _profile.Add<ChannelMixer>(true);
                _paleness = new TextureCurve(new[] { new Keyframe(0f, 0.5f), new Keyframe(DeepUntil, 0.5f), new Keyframe(PaleAt, 0.5f) }, 0.5f, false,
                    new Vector2(0f, 1f));
                _profile.Add<ColorCurves>(true).lumVsSat.Override(_paleness);
                _volume.sharedProfile = _profile;
            }
            float t = Progress();
            Color tone = Color.Lerp(_from, _to, t).linear * (Gain * 100f);
            _mixer.redOutRedIn.value = tone.r * Luma.x;
            _mixer.redOutGreenIn.value = tone.r * Luma.y;
            _mixer.redOutBlueIn.value = tone.r * Luma.z;
            _mixer.greenOutRedIn.value = tone.g * Luma.x;
            _mixer.greenOutGreenIn.value = tone.g * Luma.y;
            _mixer.greenOutBlueIn.value = tone.g * Luma.z;
            _mixer.blueOutRedIn.value = tone.b * Luma.x;
            _mixer.blueOutGreenIn.value = tone.b * Luma.y;
            _mixer.blueOutBlueIn.value = tone.b * Luma.z;
            _volume.weight = Mathf.Lerp(_weightFrom, _weightTo, t);
            // 曲線は Volume の濃さで混ざらない（濃さが 0 より大きければ、そのまま効く）ので、曲線の方を濃さに合わせる。
            _paleness.MoveKey(2, new Keyframe(PaleAt, Mathf.Lerp(0.5f, Pale, _volume.weight)));
        }

        private void OnDestroy()
        {
            if (_profile == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                Destroy(_profile);
            }
            else
            {
                DestroyImmediate(_profile);
            }
        }
    }
}
