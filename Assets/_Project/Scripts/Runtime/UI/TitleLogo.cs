using Airerage.Runtime.Audio;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// タイトルロゴ「AIRERAGE」（D-96。ユーザーの決定、2026-11-16: 案の I2 アンカー × F2 ラムダ × シアンを手直し）。
    /// 文字・アンカーの枠・ワイヤーを図形のメッシュで描く（大きくしてもぼやけない）。形は <see cref="TitleLogoShape"/>、時間の流れは
    /// <see cref="TitleLogoTimeline"/>、描く処理は <see cref="TitleLogoPainter"/>。
    /// - 文字（横棒のない Λ・3 本線の E）とアンカーの枠は白黒の色（<see cref="Ink"/>）、ワイヤー（フック）とアンカーの中の菱形はシアン
    ///   （<see cref="Accent"/>）。アンカーは文字の右。
    /// - ワイヤーは文字とアンカーの枠の後ろを通り、最初の A の横棒の位置を通って、2 つの E の縦線になり、アンカーの中心へつながる。E の横線は
    ///   ワイヤーの斜めの線から始まる（イタリック体の E のような見た目）。
    /// - 出したとき（<see cref="Play"/>）: 文字が字の下の線から 1 文字ずつせり上がり、ワイヤーが角ごとに止まりながら（角ごとのイーズアウト）
    ///   伸びる。曲がる瞬間に角に小さな菱形の輪、アンカーにつながる瞬間に中の菱形がはねて枠が少しふくらむ。
    /// - 起動して最初の演出（<see cref="TitleStage"/>）では、つながる瞬間まで隠しておき（<see cref="Hide"/>）、つながった所から続ける
    ///   （<see cref="Connect"/>）。
    /// - 出した後は、曲の拍に合わせて中の菱形が息をし、小節の頭で輪が広がる（<see cref="MusicClock"/>）。
    /// 演出を始めた時刻はシリアライズしてあるので、画面の切り替えの写し（Instantiate）も同じ所から続く。
    /// </summary>
    public sealed class TitleLogo : ShapeGraphic
    {
        // 隠しているときの、演出を始めた時刻（ずっと先）。
        private const float Never = 1e9f;

        [Tooltip("文字とアンカーの枠の色（暗い背景では白、白い背景では黒）")]
        [SerializeField] private Color _ink = Color.white;
        [Tooltip("ワイヤー（フック）とアンカーの中の菱形の色")]
        [SerializeField] private Color _accent = new Color(0.22f, 0.78f, 1f, 1f);
        [SerializeField, HideInInspector] private float _playedAt = -1000f;

        private TitleLogoPainter _painter;

        public Color Ink => _ink;
        public Color Accent => _accent;

        /// <summary>演出を始めてからの秒数（テスト用。隠している間は負、演出を始めていなければとても大きい数）。</summary>
        public float Elapsed => Application.isPlaying ? Time.unscaledTime - _playedAt : float.MaxValue;

        /// <summary>隠しているか（最初の演出で、つながるのを待っている）。</summary>
        public bool Hidden => _playedAt >= Never;

        /// <summary>演出の途中か（隠している間も含む）。</summary>
        public bool Playing => Elapsed < TitleLogoTimeline.Duration;

        /// <summary>色を決める（シーンのビルダー用）。</summary>
        public void Configure(Color ink, Color accent)
        {
            _ink = ink;
            _accent = accent;
            raycastTarget = false;
            SetVerticesDirty();
        }

        /// <summary>出す演出を始めからする。</summary>
        public void Play()
        {
            _playedAt = Time.unscaledTime;
            SetVerticesDirty();
        }

        /// <summary>隠す（Connect か Play まで何も描かない）。</summary>
        public void Hide()
        {
            _playedAt = Never;
            SetVerticesDirty();
        }

        /// <summary>ワイヤーがアンカーにつながってから since 秒の所にする（最初の演出から引き継ぐ）。</summary>
        public void Connect(float since)
        {
            Seek(TitleLogoTimeline.ConnectAt + since);
        }

        /// <summary>演出を t 秒の所にする（途中のコマを撮るテスト用。そこから時間は進む）。</summary>
        public void Seek(float t)
        {
            _playedAt = Time.unscaledTime - t;
            SetVerticesDirty();
        }

        /// <summary>演出を終わりにする。</summary>
        public void Complete()
        {
            _playedAt = -1000f;
            SetVerticesDirty();
        }

        private void Update()
        {
            // 出した後も、曲の拍に合わせて動き続ける。
            if (!Hidden)
            {
                SetVerticesDirty();
            }
        }

        /// <summary>ロゴの座標の 1 が、この部品の座標でいくつか（四角に収まる大きさ）。</summary>
        public float LogoScale
        {
            get
            {
                Rect r = rectTransform.rect;
                Rect b = TitleLogoShape.Bounds;
                return Mathf.Min(r.width / b.width, r.height / b.height);
            }
        }

        /// <summary>アンカーの中心（space の座標）。隠している間は、space の真ん中。</summary>
        public Vector2 AnchorIn(RectTransform space)
        {
            if (Hidden)
            {
                return space.rect.center;
            }
            Vector2 local = rectTransform.rect.center +
                Vector2.Scale(TitleLogoShape.AnchorCenter - TitleLogoShape.Bounds.center, new Vector2(1f, -1f)) * LogoScale;
            return space.InverseTransformPoint(rectTransform.TransformPoint(local));
        }

        // 輪は四角の外へ広がるので、広めに描く。
        protected override Rect View(Rect rect) => new Rect(rect.x - rect.height, rect.y - rect.height, rect.width + rect.height * 2f, rect.height * 3f);

        protected override float Unit(Rect rect) => LogoScale;

        protected override void Paint(ShapeBrush brush, float width)
        {
            float t = Elapsed;
            if (t < 0f)
            {
                return;
            }
            _painter ??= new TitleLogoPainter(Brush);
            // ロゴの座標（字の高さ 100、y は下向き）から、画面の座標（y は上向き）へ。
            brush.Scale(1f, -1f);
            brush.Move(-TitleLogoShape.Bounds.center);
            float beat = Application.isPlaying ? Mathf.Max(0f, (float)MusicClock.Find().Beat) : -1f;
            Color tint = color;
            _painter.Paint(t, beat, _ink * tint, _accent * tint);
        }
    }
}
