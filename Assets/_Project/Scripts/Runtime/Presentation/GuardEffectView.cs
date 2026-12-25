using Airerage.Runtime.Presentation.Vfx;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// ガードとジャストガードの表示（D-21。docs/11 T3-5、見た目は docs/28 4 章）。色はどれも、ストックホルダーのコアと同じ色。
    /// - ガード中: 体を包む半透明の光の膜。前から升目が並んで閉じ、上に「GUARD!」。攻撃を受けると、受けた側から光の輪が膜に広がる。
    /// - ジャストガードに成功した瞬間: 膜が白く光って弾け、魔法陣が広がり、かけらが散る。上に「PARRY!」。
    /// CharacterView が毎フレーム Render を呼び、ガードした数・ジャストガードした数の増加を伝える。状態は読むだけ。
    /// </summary>
    public sealed class GuardEffectView : MonoBehaviour
    {
        public const string GuardLabel = "GUARD!";
        public const string ParryLabel = "PARRY!";

        // 膜が閉じる・消える・受けた輪が広がる時間（秒）。
        private const float OpenSeconds = 0.13f;
        private const float CloseSeconds = 0.16f;
        private const float HitSeconds = 0.42f;

        [Tooltip("文字の位置を画面に写すカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("「PARRY!」の文字の色")]
        [SerializeField] private Color _parryColor = new Color(1f, 0.8f, 0.1f);
        [Tooltip("ジャストガードの光を出す時間（秒）")]
        [SerializeField] private float _parryDuration = 0.6f;
        [SerializeField] private int _fontSize = 30;

        private GUIStyle _style;
        private VfxPool _pool;
        private Vector3 _center;
        private Vector3 _parryCenter;
        private Color _color = Color.white;
        private float _parryAt = -10f;
        private float _guardShownAt = -10f;
        private float _guardEndedAt = -10f;
        private float _hitAt = -10f;

        /// <summary>ガードの膜と「GUARD!」を出しているか。</summary>
        public bool ShowingGuard { get; private set; }

        /// <summary>ジャストガードの光と「PARRY!」を出しているか。</summary>
        public bool ShowingParry => Time.time - _parryAt < _parryDuration;

        /// <summary>膜と光の色（テスト用）。</summary>
        public Color Light => _color;

        /// <summary>ジャストガードに成功した（光と「PARRY!」を出し始める）。</summary>
        public void OnJustGuard()
        {
            _parryAt = Time.time;
            _parryCenter = _center;
        }

        /// <summary>ふつうのガードで攻撃を受けた（膜に光の輪を広げる）。</summary>
        public void OnGuarded()
        {
            _hitAt = Time.time;
        }

        /// <summary>毎フレーム呼ぶ。guarding はガード中か。center は体の真ん中、half は体の大きさの半分、facing は向き（±1）、color はコアの色。</summary>
        public void Render(Vector3 center, Vector3 half, int facing, bool guarding, Color color)
        {
            float time = Time.time;
            _center = center;
            _color = color;
            if (guarding && !ShowingGuard)
            {
                _guardShownAt = time;
            }
            else if (!guarding && ShowingGuard)
            {
                _guardEndedAt = time;
            }
            ShowingGuard = guarding;

            float parry = (time - _parryAt) / _parryDuration;
            bool bursting = parry >= 0f && parry < 1f;
            float closing = (time - _guardEndedAt) / CloseSeconds;
            if (!guarding && closing >= 1f && !bursting)
            {
                _pool?.Hide();
                return;
            }
            _pool ??= new VfxPool(name + "Light");
            VfxKit kit = VfxKit.Load();
            _pool.Begin();
            var radii = new Vector3(Mathf.Max(half.x * 2.05f, 1.02f), Mathf.Max(half.y * 1.26f, 1.02f), Mathf.Max(half.x * 1.9f, 0.95f));
            var front = new Vector3(facing, 0.15f, -0.25f);
            if (guarding || (closing < 1f && !bursting))
            {
                // 1 で閉じきり、1.6 までに新しい升目の光が収まる。
                float open = guarding ? Mathf.Clamp((time - _guardShownAt) / OpenSeconds, 0f, 1.6f) : 1f - closing;
                float hit = Mathf.Clamp01((time - _hitAt) / HitSeconds);
                float breath = 1f + 0.012f * Mathf.Sin(time * 7f);
                float pushed = 1f + 0.05f * Mathf.Sin(Mathf.Min(hit * 3f, 1f) * Mathf.PI);
                ResonancePainter.Film(_pool, kit, center, radii * (breath * pushed), open, front, new Vector3(facing, 0.1f, -0.55f), hit, 0f, color);
            }
            if (bursting)
            {
                DrawParry(kit, radii, front, parry, color, time);
            }
            _pool.End();
        }

        // ジャストガード: 膜が白く光って弾け（0〜0.25）、大きな魔法陣と 2 つの輪が広がり、かけらが散る。
        private void DrawParry(VfxKit kit, Vector3 radii, Vector3 front, float t, Color color, float time)
        {
            Vector3 at = _parryCenter + Vector3.back * 0.6f;
            float burst = Mathf.Clamp01(t / 0.3f);
            if (burst < 1f)
            {
                ResonancePainter.Film(_pool, kit, _parryCenter, radii * (1f + 0.55f * ResonancePainter.EaseOut(burst)), 1f - burst * 0.75f, front, front, 1f, 1f - burst, color);
            }
            float wide = ResonancePainter.EaseOut(t);
            Quaternion toCamera = Quaternion.Euler(0f, 0f, time * 60f);
            ResonancePainter.Circle(_pool, kit, at, toCamera, Mathf.Lerp(0.9f, 2.3f, wide), Mathf.Clamp01(t / 0.18f), Mathf.Clamp01(1.5f - 1.5f * t), time * 1.6f, color, 3, 3);
            ResonancePainter.Glow(_pool, kit, at, Quaternion.identity, Mathf.Lerp(2.6f, 1.6f, t), 1.9f * (1f - t) * (1f - t), 1f, color, 0.3f, 4);
            WindTone tone = WindTone.From(color);
            for (int i = 0; i < 2; i++)
            {
                float own = Mathf.Clamp01((t - 0.10f * i) / (0.72f + 0.18f * i));
                if (own > 0f && own < 1f)
                {
                    WindSheet ring = WindSheet.Default;
                    ring.Flow = new Vector4(2f, 0.5f, 0.6f, 0.37f * i);
                    ring.TailSoft = 0.01f;
                    ring.Inner = 0.85f;
                    ring.Rough = 0.25f + 0.5f * own;
                    ring.Cut = own * own;
                    ring.Order = 3;
                    float size = Mathf.Lerp(0.7f, 3.1f - 0.7f * i, ResonancePainter.EaseOut(own));
                    WindPainter.Draw(_pool, kit, kit.Ring, ring, tone, at, Quaternion.Euler(0f, 0f, 70f * i), Vector3.one * size);
                }
            }
            WindPainter.Shards(_pool, kit, tone, at, Quaternion.identity, t, 3.0f, 0.26f, 0.7f, 0f, Vector3.zero);
        }

        private void OnDisable()
        {
            ShowingGuard = false;
            _parryAt = -10f;
            _pool?.Hide();
        }

        private void OnDestroy()
        {
            _pool?.Dispose();
        }

        private void OnGUI()
        {
            bool parry = ShowingParry;
            if ((!ShowingGuard && !parry) || _camera == null || OffscreenView.Skips(_camera))
            {
                return;
            }
            Vector3 screen = _camera.WorldToScreenPoint(_center + new Vector3(0f, 2.3f, 0f));
            if (screen.z <= 0f)
            {
                return;
            }
            if (_style == null)
            {
                _style = TextFlash.Style(_fontSize, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            string label = parry ? ParryLabel : GuardLabel;
            float scale = parry ? 1.4f - 0.3f * Mathf.Clamp01((Time.time - _parryAt) / _parryDuration) : 1f;
            _style.fontSize = Mathf.RoundToInt(_fontSize * scale);
            Color color = parry ? _parryColor : Color.Lerp(_color, Color.white, 0.3f);
            var rect = new Rect(screen.x - 150f, Screen.height - screen.y - 30f, 300f, 60f);

            // 出た瞬間は白く光り、すぐに本来の色へ（TextFlash）。
            float age = Time.time - (parry ? _parryAt : _guardShownAt);
            TextFlash.Draw(rect, label, _style, TextFlash.Apply(color, age));
        }
    }
}
