using Airerage.Runtime.Audio;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// タイトルの画面の、ロゴの後ろの舞台（docs/15 6.82）。画面いっぱいに置き、ロゴ（<see cref="TitleLogo"/>）はこの手前に重ねる。
    /// - ゲームを始めたとき（<see cref="PlayOpening"/>）: 約 1 秒の演出 <see cref="TitleOpening"/> を見せ、ロゴがいつもの場所に落ち着いたら、
    ///   ロゴの部品へ引き継ぐ。効果音は付けない（ユーザーの要望、2027-01-01）。
    /// - メインメニューから戻ったとき（<see cref="PlayShort"/>）: ロゴの短い演出と一緒に、帯と「PRESS ANY BUTTON」を出す。
    /// どちらも、いつ押されてもメインメニューへ進める（演出で待たせない）。
    /// 状態はシリアライズしてあるので、画面の切り替えの写し（Instantiate）も同じ所から続く。
    /// </summary>
    public sealed class TitleStage : ShapeGraphic
    {
        // 帯と案内の動きの 1 拍の長さ（秒。TitleIdle は拍で数える）。
        private const float Beat = 0.5f;
        // 1 コマで進める時間の上限（読み込みの直後の重いコマで、演出が飛ばないように）。
        private const float MaxStep = 0.05f;
        // 始める前に、続けて軽いコマが来るのを待つ数と、待つ長さの上限（秒）。
        private const int CalmFrames = 3;
        private const float CalmLimit = 0.6f;

        [SerializeField] private TitleLogo _logo;
        [Tooltip("柱が割れて空が開くときに、少し寄った所から引く背景のカメラ（なくてもよい）")]
        [SerializeField] private MenuCameraDrift _camera;

        [SerializeField, HideInInspector] private bool _opening;
        [SerializeField, HideInInspector] private float _time;
        [SerializeField, HideInInspector] private bool _connected;
        [SerializeField, HideInInspector] private bool _handedOff;
        // 帯と案内が出始めた時刻（最初の演出の間は使わない）。
        [SerializeField, HideInInspector] private float _shownAt = -1000f;

        [System.NonSerialized] private int _calm;
        [System.NonSerialized] private float _waited;

        private TitleOpening _painter;
        private TitleIdle _idle;

        /// <summary>最初の演出の途中か。</summary>
        public bool Opening => _opening;

        /// <summary>最初の演出の、始まりからの秒（途中でなければ終わりの時刻）。</summary>
        public float OpeningTime => _opening ? _time : TitleOpening.EndAt;

        /// <summary>ロゴと背景のカメラを決める（シーンのビルダー用）。</summary>
        public void Configure(TitleLogo logo, MenuCameraDrift camera)
        {
            _logo = logo;
            _camera = camera;
            raycastTarget = false;
        }

        /// <summary>ゲームを始めたときの演出（約 1 秒）。</summary>
        public void PlayOpening()
        {
            _opening = true;
            _connected = false;
            _handedOff = false;
            _time = 0f;
            _calm = 0;
            _waited = 0f;
            if (_logo != null)
            {
                _logo.Hide();
            }
            SetVerticesDirty();
        }

        /// <summary>短い演出（メインメニューから戻ったとき）。</summary>
        public void PlayShort()
        {
            _opening = false;
            _shownAt = Time.unscaledTime;
            if (_logo != null)
            {
                _logo.Play();
            }
            SetVerticesDirty();
        }

        /// <summary>最初の演出を始まりから t 秒の所にする（途中のコマを撮るテスト用。そこから時間は進む）。</summary>
        public void SeekOpening(float t)
        {
            PlayOpening();
            _calm = CalmFrames;
            _time = t;
            Advance();
        }

        private void Update()
        {
            if (_opening && Application.isPlaying)
            {
                if (Ready())
                {
                    _time += Mathf.Min(Time.unscaledDeltaTime, MaxStep);
                }
                Advance();
            }
            SetVerticesDirty();
        }

        // 読み込みの直後の重いコマが落ち着いたか（最初の色のまま待つ）。
        private bool Ready()
        {
            if (_calm >= CalmFrames)
            {
                return true;
            }
            _waited += Time.unscaledDeltaTime;
            _calm = _waited >= CalmLimit ? CalmFrames : Time.unscaledDeltaTime <= MaxStep ? _calm + 1 : 0;
            return false;
        }

        private void Advance()
        {
            if (!_connected && _time >= TitleOpening.ConnectAt)
            {
                _connected = true;
                if (_camera != null)
                {
                    _camera.PullBack(_time - TitleOpening.ConnectAt);
                }
            }
            if (!_handedOff && _time >= TitleOpening.HandOffAt)
            {
                _handedOff = true;
                if (_logo != null)
                {
                    _logo.Connect(_time - TitleOpening.ConnectAt);
                }
            }
            if (_time >= TitleOpening.EndAt)
            {
                _opening = false;
                _shownAt = Time.unscaledTime - (_time - TitleOpening.BandAt);
            }
        }

        // 案内が出始めるのは、帯の少し後（秒）。
        private const float PromptAfter = TitleOpening.PromptAt - TitleOpening.BandAt;

        protected override void Paint(ShapeBrush brush, float width)
        {
            TitleOpening.Placement at = LogoPlace();
            _idle ??= new TitleIdle();
            float anchor = at.Center.x + (TitleLogoShape.AnchorCenter.x - TitleLogoShape.Bounds.center.x) * at.Scale;
            float beat = Application.isPlaying ? Mathf.Max(0f, (float)MusicClock.Find().Beat) : 0f;
            float shown = _opening ? _time - TitleOpening.BandAt : Application.isPlaying ? Time.unscaledTime - _shownAt : 100f;
            _idle.Paint(brush, width, shown / Beat, (shown - PromptAfter) / Beat, beat, at.Center.y, anchor);
            if (_opening)
            {
                _painter ??= new TitleOpening();
                _painter.Paint(brush, width, _time, at, AccessibilitySettings.Current.Flash01 > 0.5f);
            }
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
