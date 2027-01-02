using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メインメニューの項目の小さな絵（D-88 の B12。ユーザーの選択、2026-11-07）。線で描き、項目を選んでいる間だけ動く:
    /// SINGLE は人が跳ね、LOCAL は 2 つのコントローラーが交互に揺れ、NETWORK は地球が回り、TRAINING は的から輪が広がり、
    /// OPTIONS は歯車が回り、QUIT は扉が開いて矢印が入っていく。色は項目のイメージカラー（SetColors。選んでいないときは少し薄く。
    /// 2026-11-07。設定しなければ、選んでいる間は水色、選んでいないときは白）。
    /// 札（MenuOption）が Selected を決める（画面の切り替えで写しを動かしている間も、写しのまま動き続ける）。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuIcon : MaskableGraphic
    {
        public enum Shape
        {
            Person,
            Pads,
            Globe,
            Target,
            Gear,
            Door,

            /// <summary>CPU の顔（SINGLE の下の VS CPU。docs/23 T10-2）。</summary>
            Robot,

            /// <summary>電波（NETWORK の下の ONLINE MATCH。docs/23 T10-2）。</summary>
            Signal,

            /// <summary>ストップウォッチ（SINGLE の下の TIME ATTACK。docs/23 T10-8）。</summary>
            Stopwatch,

            /// <summary>フィルムと再生の三角（SINGLE の下の REPLAYS。docs/23 T10-10）。</summary>
            Film,

            /// <summary>共有の印（3 つの点を線でつなぐ。NETWORK の下の REPLAY SHARE。docs/23 T10-12）。</summary>
            Share,

            /// <summary>はためく旗（SINGLE の下の TUTORIAL。docs/23 T10-19）。</summary>
            Flag,

            /// <summary>稲妻（NETWORK の下の QUICK MATCH。docs/23 T10-24）。</summary>
            Bolt,

            /// <summary>部屋の札の一覧（NETWORK の下の ROOM LIST。docs/23 T10-24）。</summary>
            List,

            /// <summary>買い物袋（NETWORK の下の MISSIONS &amp; SHOP。docs/23 T10-28）。</summary>
            Bag,

            /// <summary>表彰台（RANKING。真ん中が高い 3 つの段と、上の星。選ぶと段が順に伸びる）。</summary>
            Podium,
        }

        private static readonly Color IdleColor = new Color(1f, 1f, 1f, 0.8f);
        private static readonly Color ActiveColor = new Color(0.35f, 0.85f, 1f);
        // 絵は 28 × 28 の枠で決めた座標（真ん中が 0。上が +）を、Graphic の大きさに合わせて広げる。
        private const float DesignSize = 28f;

        [SerializeField] private Shape _shape;
        [SerializeField] private Color _idleColor = IdleColor;
        [SerializeField] private Color _activeColor = ActiveColor;
        [SerializeField, HideInInspector] private bool _selected;
        [SerializeField, HideInInspector] private float _selectedAt;

        public Shape Kind => _shape;

        /// <summary>選んでいるか（選んでいる間だけ動く）。</summary>
        public bool Selected
        {
            get => _selected;
            set
            {
                if (_selected != value)
                {
                    _selected = value;
                    _selectedAt = Time.unscaledTime;
                    SetVerticesDirty();
                }
            }
        }

        /// <summary>選んでいないとき・選んでいるときの色を変える（項目のイメージカラー）。</summary>
        public void SetColors(Color idle, Color active)
        {
            _idleColor = idle;
            _activeColor = active;
            SetVerticesDirty();
        }

        /// <summary>今の線の色（テスト用）。</summary>
        public Color Ink => _selected ? _activeColor : _idleColor;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Shape shape)
        {
            _shape = shape;
            raycastTarget = false;
            SetVerticesDirty();
        }

        private void Update()
        {
            if (_selected)
            {
                SetVerticesDirty();
            }
        }

        private float _unit;
        private Vector2 _center;
        private Color _ink;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            Populate(vh);
            // 斜めの辺のギザギザを消す（形の外周に画面の 1 ピクセルのぼかし。UiEdgeSmoothing。2026-11-16 のユーザーの要望）。
            UiEdgeSmoothing.Apply(vh, this);
        }

        private void Populate(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            _unit = Mathf.Min(r.width, r.height) / DesignSize;
            _center = r.center;
            _ink = _selected ? _activeColor : _idleColor;
            _ink.a *= color.a;
            float t = _selected && Application.isPlaying ? Time.unscaledTime - _selectedAt : 0f;
            const float w = 1.9f;
            switch (_shape)
            {
                case Shape.Person:
                {
                    // 跳ねる（0.62 秒ごとに上へ 5 跳んで戻る）。
                    float phase = Mathf.Repeat(t, 0.62f) / 0.62f;
                    float hop = !_selected ? 0f : phase < 0.3f ? UiEase.OutCubic(phase / 0.3f) : 1f - UiEase.InCubic((phase - 0.3f) / 0.7f);
                    var o = new Vector2(0f, 5f * hop);
                    Circle(vh, o + new Vector2(0f, 7.5f), 3.2f, w, 20);
                    Line(vh, o + new Vector2(0f, 3.5f), o + new Vector2(0f, -4.5f), w);
                    Line(vh, o + new Vector2(-5.5f, 0.5f), o + new Vector2(5.5f, 0.5f), w);
                    Line(vh, o + new Vector2(0f, -4.5f), o + new Vector2(-4.5f, -11f), w);
                    Line(vh, o + new Vector2(0f, -4.5f), o + new Vector2(4.5f, -11f), w);
                    break;
                }
                case Shape.Pads:
                {
                    // 2 つのコントローラーが交互に ±12° 揺れる。
                    float swing = _selected ? 12f * Mathf.Sin(t * Mathf.PI * 2f / 1f) : 0f;
                    Pad(vh, new Vector2(-7.7f, 0f), swing, true, w);
                    Pad(vh, new Vector2(7.7f, 0f), -swing, false, w);
                    break;
                }
                case Shape.Globe:
                {
                    // 経線の楕円が細くなって太くなる（回って見える）。
                    float spin = _selected ? Mathf.Abs(Mathf.Cos(t * Mathf.PI / 1.3f)) : 1f;
                    Circle(vh, Vector2.zero, 10.5f, w, 36);
                    Ellipse(vh, Vector2.zero, Mathf.Max(0.4f, 4.6f * spin), 10.5f, w, 36);
                    Line(vh, new Vector2(-10.5f, 0f), new Vector2(10.5f, 0f), w);
                    Line(vh, new Vector2(-8.6f, 5.5f), new Vector2(8.6f, 5.5f), w);
                    Line(vh, new Vector2(-8.6f, -5.5f), new Vector2(8.6f, -5.5f), w);
                    break;
                }
                case Shape.Target:
                {
                    Circle(vh, Vector2.zero, 10.5f, w, 36);
                    Circle(vh, Vector2.zero, 5.8f, w, 28);
                    Disc(vh, Vector2.zero, 1.7f, 12);
                    if (_selected)
                    {
                        // 的から広がって消える輪（1.1 秒ごと）。
                        float p = Mathf.Repeat(t, 1.1f) / 1.1f;
                        Color keep = _ink;
                        _ink.a *= 1f - p;
                        Circle(vh, Vector2.zero, 10.5f * (0.4f + 1.1f * UiEase.OutCubic(p)), w, 36);
                        _ink = keep;
                    }
                    break;
                }
                case Shape.Gear:
                {
                    // 0.9 秒ごとに 45° 回る（8 本の歯なので、元と同じ形に戻る）。
                    float step = Mathf.Repeat(t, 0.9f) / 0.9f;
                    float angle = _selected ? 45f * UiEase.OutBack(step / 0.45f, 1.5f) : 0f;
                    Circle(vh, Vector2.zero, 4.2f, w, 20);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = (angle + i * 45f) * Mathf.Deg2Rad;
                        var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        Line(vh, dir * 6.6f, dir * 11.5f, w * 1.15f);
                    }
                    break;
                }
                case Shape.Door:
                {
                    // 扉の枠と、開いていく扉（1.4 秒ごと）と、扉へ入っていく矢印。
                    float cycle = Mathf.Repeat(t, 1.4f) / 1.4f;
                    float open = !_selected ? 0f
                        : cycle < 0.15f ? 0f
                        : cycle < 0.5f ? UiEase.InOutCubic((cycle - 0.15f) / 0.35f)
                        : cycle < 0.65f ? 1f
                        : 1f - UiEase.InOutCubic((cycle - 0.65f) / 0.35f);
                    var a = new Vector2(-5f, -11f);
                    var b = new Vector2(10f, 11f);
                    Rectangle(vh, a, b, w);
                    float panel = Mathf.Lerp(b.x - a.x, (b.x - a.x) * 0.3f, open);
                    Color keep = _ink;
                    _ink.a *= 0.28f;
                    Fill(vh, a, new Vector2(a.x + panel, b.y));
                    _ink = keep;
                    // 矢印は扉が開くと少し扉の中へ進む。
                    float push = 2.5f * open;
                    Line(vh, new Vector2(-12.5f + push, 0f), new Vector2(-3.5f + push, 0f), w);
                    Line(vh, new Vector2(-6.5f + push, 3.5f), new Vector2(-3f + push, 0f), w);
                    Line(vh, new Vector2(-6.5f + push, -3.5f), new Vector2(-3f + push, 0f), w);
                    break;
                }
                case Shape.Robot:
                {
                    // 四角い顔とアンテナ。選ぶと 1.6 秒ごとにまばたきし、アンテナの先が光る。
                    float cycle = Mathf.Repeat(t, 1.6f) / 1.6f;
                    bool blink = _selected && cycle > 0.86f && cycle < 0.94f;
                    Rectangle(vh, new Vector2(-9f, -8f), new Vector2(9f, 6f), w);
                    Line(vh, new Vector2(0f, 6f), new Vector2(0f, 10f), w);
                    Color keep = _ink;
                    _ink.a *= _selected ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * Mathf.PI / 0.8f)) : 1f;
                    Disc(vh, new Vector2(0f, 11.5f), 1.9f, 12);
                    _ink = keep;
                    if (blink)
                    {
                        Line(vh, new Vector2(-6f, 0f), new Vector2(-2.6f, 0f), w);
                        Line(vh, new Vector2(2.6f, 0f), new Vector2(6f, 0f), w);
                    }
                    else
                    {
                        Disc(vh, new Vector2(-4.3f, 0f), 1.9f, 12);
                        Disc(vh, new Vector2(4.3f, 0f), 1.9f, 12);
                    }
                    Line(vh, new Vector2(-4f, -4.5f), new Vector2(4f, -4.5f), w * 0.85f);
                    Line(vh, new Vector2(-12f, -3f), new Vector2(-9f, -3f), w);
                    Line(vh, new Vector2(9f, -3f), new Vector2(12f, -3f), w);
                    break;
                }
                case Shape.Signal:
                {
                    // 下の点から広がる 3 本の弧。選ぶと内側から順に光る（1.2 秒ごと）。
                    var origin = new Vector2(0f, -9f);
                    Disc(vh, origin, 2.2f, 14);
                    float phase = Mathf.Repeat(t, 1.2f) / 1.2f;
                    for (int i = 0; i < 3; i++)
                    {
                        Color keep = _ink;
                        if (_selected)
                        {
                            float lit = Mathf.Clamp01(1f - Mathf.Abs(phase * 4f - (i + 1)) );
                            _ink.a *= 0.35f + 0.65f * lit;
                        }
                        Arc(vh, origin, 6.5f + i * 5.5f, 45f, 135f, w, 14);
                        _ink = keep;
                    }
                    break;
                }
                case Shape.Stopwatch:
                {
                    // 丸い文字盤と上の竜頭とボタン。選ぶと針が 1.2 秒で 1 周し、竜頭が押し込まれる（1.2 秒ごと）。
                    var c = new Vector2(0f, -2f);
                    float phase = Mathf.Repeat(t, 1.2f) / 1.2f;
                    float press = _selected && phase < 0.12f ? 1.2f * (1f - phase / 0.12f) : 0f;
                    Circle(vh, c, 9.5f, w, 36);
                    Line(vh, new Vector2(0f, 7.5f), new Vector2(0f, 10.5f - press), w);
                    Line(vh, new Vector2(-3f, 11.5f - press), new Vector2(3f, 11.5f - press), w * 1.2f);
                    Line(vh, new Vector2(6.6f, 6.6f), new Vector2(8.6f, 8.6f), w);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI * 0.5f;
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        Line(vh, c + d * 6.8f, c + d * 8.2f, w * 0.8f);
                    }
                    float hand = (_selected ? phase : 0.125f) * Mathf.PI * 2f;
                    Line(vh, c, c + new Vector2(Mathf.Sin(hand), Mathf.Cos(hand)) * 6.2f, w);
                    Disc(vh, c, 1.5f, 10);
                    break;
                }
                case Shape.Film:
                {
                    // フィルムの枠と、上下の送り穴と、真ん中の再生の三角。選ぶと送り穴が横へ流れ、三角が少し大きく脈打つ。
                    Rectangle(vh, new Vector2(-11f, -8.5f), new Vector2(11f, 8.5f), w);
                    float shift = _selected ? Mathf.Repeat(t * 9f, 5f) : 0f;
                    for (int i = -3; i <= 3; i++)
                    {
                        float x = -10f + i * 5f + shift + 10f;
                        if (x < -9.6f || x > 8.2f)
                        {
                            continue;
                        }
                        Fill(vh, new Vector2(x, 5.6f), new Vector2(x + 1.6f, 7.2f));
                        Fill(vh, new Vector2(x, -7.2f), new Vector2(x + 1.6f, -5.6f));
                    }
                    float pulse = _selected ? 1f + 0.12f * Mathf.Sin(t * 6f) : 1f;
                    Quad(vh, P(new Vector2(-3f, -3.6f) * pulse), P(new Vector2(-3f, 3.6f) * pulse), P(new Vector2(4.2f, 0f) * pulse),
                        P(new Vector2(4.2f, 0f) * pulse));
                    break;
                }
                case Shape.Flag:
                {
                    // 旗竿と、はためく三角の旗（最初の一歩の印）。選ぶと旗が波打ち、竿の先の玉が光る。
                    var foot = new Vector2(-8f, -11f);
                    var top = new Vector2(-8f, 11f);
                    Line(vh, foot, top, w);
                    Disc(vh, top + new Vector2(0f, 1.2f), _selected ? 2.2f : 1.6f, 12);
                    Line(vh, foot + new Vector2(-4f, 0f), foot + new Vector2(4f, 0f), w);
                    const int folds = 6;
                    float wave = _selected ? t * 6f : 0f;
                    Vector2 prevTop = new Vector2(-8f, 10f);
                    Vector2 prevBottom = new Vector2(-8f, 0f);
                    for (int i = 1; i <= folds; i++)
                    {
                        float u = (float)i / folds;
                        float x = -8f + 18f * u;
                        float sway = Mathf.Sin(wave - u * 3.2f) * 1.6f * u;
                        float half = 5f * (1f - u);
                        var nowTop = new Vector2(x, 5f + half + sway);
                        var nowBottom = new Vector2(x, 5f - half + sway);
                        Quad(vh, P(prevBottom), P(prevTop), P(nowTop), P(nowBottom));
                        prevTop = nowTop;
                        prevBottom = nowBottom;
                    }
                    break;
                }
                case Shape.Share:
                {
                    // 左の点から右上・右下の点へ線を引いた共有の印。選ぶと、左の点から右の 2 つへ小さな光の粒が流れる（送る様子）。
                    var from = new Vector2(-7.5f, 0f);
                    var up = new Vector2(7f, 7f);
                    var down = new Vector2(7f, -7f);
                    Line(vh, from, up, w);
                    Line(vh, from, down, w);
                    Disc(vh, from, 3.6f, 16);
                    Disc(vh, up, 3.6f, 16);
                    Disc(vh, down, 3.6f, 16);
                    if (_selected)
                    {
                        float k = Mathf.Repeat(t * 1.4f, 1f);
                        Disc(vh, Vector2.Lerp(from, up, k), 1.5f, 10);
                        Disc(vh, Vector2.Lerp(from, down, k), 1.5f, 10);
                    }
                    break;
                }
                case Shape.Bolt:
                {
                    // 斜めに折れた稲妻（すぐ始まる印）。選ぶと、稲妻の周りに小さな火花が瞬く。
                    var a = new Vector2(3.5f, 12f);
                    var b = new Vector2(-6f, -1f);
                    var c = new Vector2(1.5f, -1f);
                    var d = new Vector2(-3.5f, -12f);
                    var e = new Vector2(6f, 1.5f);
                    var f = new Vector2(-1.5f, 1.5f);
                    // 上の三角（a・b・c の間を f で太らせる）と下の三角。
                    Quad(vh, P(a), P(b), P(f), P(f));
                    Quad(vh, P(b), P(c), P(f), P(f));
                    Quad(vh, P(c), P(e), P(d), P(d));
                    Quad(vh, P(f), P(e), P(c), P(c));
                    if (_selected)
                    {
                        float k = Mathf.Repeat(t * 2.2f, 1f);
                        float spark = Mathf.Sin(k * Mathf.PI) * 1.6f;
                        Disc(vh, new Vector2(-9f, 8f), spark, 8);
                        Disc(vh, new Vector2(9f, -7f), Mathf.Sin(Mathf.Repeat(k + 0.5f, 1f) * Mathf.PI) * 1.6f, 8);
                    }
                    break;
                }
                case Shape.List:
                {
                    // 3 枚の斜めの札が並んだ一覧（左に小さな点）。選ぶと、札が上から順に少し右へ出る。
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 7.5f - i * 7.5f;
                        float shift = _selected ? Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(t * 3f - i * 0.25f) * Mathf.PI)) * 2.2f : 0f;
                        Disc(vh, new Vector2(-10f, y), 1.8f, 10);
                        Quad(vh, P(new Vector2(-6f + shift, y - 2.2f)), P(new Vector2(-4.5f + shift, y + 2.2f)),
                            P(new Vector2(11f + shift, y + 2.2f)), P(new Vector2(9.5f + shift, y - 2.2f)));
                    }
                    break;
                }
                case Shape.Podium:
                {
                    // 3 つの段（左が 2 位、真ん中が 1 位、右が 3 位）。選ぶと 1.6 秒ごとに 3 位 → 2 位 → 1 位の順に伸び、最後に星がはずむ。
                    float phase = _selected ? Mathf.Repeat(t, 1.6f) : 1.6f;
                    float Grow(float start) => UiEase.OutCubic(Mathf.Clamp01((phase - start) / 0.28f));
                    float[] left = { -12f, -4f, 4f };
                    float[] tall = { 11f * Grow(0.18f), 16f * Grow(0.36f), 7f * Grow(0f) };
                    for (int i = 0; i < 3; i++)
                    {
                        float inset = 0.7f;
                        Quad(vh, P(new Vector2(left[i] + inset, -12f)), P(new Vector2(left[i] + inset, -12f + tall[i])),
                            P(new Vector2(left[i] + 8f - inset, -12f + tall[i])), P(new Vector2(left[i] + 8f - inset, -12f)));
                    }
                    float hop = _selected ? Mathf.Sin(Mathf.Clamp01((phase - 0.6f) / 0.35f) * Mathf.PI) * 2.4f : 0f;
                    var star = new Vector2(0f, 9.5f + hop);
                    Quad(vh, P(star + new Vector2(0f, 4.6f)), P(star + new Vector2(1.5f, 0f)), P(star + new Vector2(0f, -4.6f)), P(star + new Vector2(-1.5f, 0f)));
                    Quad(vh, P(star + new Vector2(4.6f, 0f)), P(star + new Vector2(0f, -1.5f)), P(star + new Vector2(-4.6f, 0f)), P(star + new Vector2(0f, 1.5f)));
                    break;
                }
                case Shape.Bag:
                {
                    // 下が広い買い物袋と持ち手、中に金貨。選ぶと、1.1 秒ごとに上から金貨が袋へ落ち、袋が小さく弾む。
                    float phase = _selected ? Mathf.Repeat(t, 1.1f) / 1.1f : 1f;
                    float squash = _selected && phase > 0.55f ? Mathf.Sin(Mathf.Clamp01((phase - 0.55f) / 0.3f) * Mathf.PI) * 1.2f : 0f;
                    var bl = new Vector2(-9f, -11f);
                    var br = new Vector2(9f, -11f);
                    var tr = new Vector2(7.5f, 4f - squash);
                    var tl = new Vector2(-7.5f, 4f - squash);
                    Line(vh, bl, br, w);
                    Line(vh, br, tr, w);
                    Line(vh, tr, tl, w);
                    Line(vh, tl, bl, w);
                    Arc(vh, new Vector2(0f, 4f - squash), 4.2f, 0f, 180f, w, 12);
                    Circle(vh, new Vector2(0f, -4f), 3f, w * 0.8f, 16);
                    if (_selected && phase < 0.55f)
                    {
                        float fall = UiEase.InCubic(phase / 0.55f);
                        Disc(vh, new Vector2(0f, Mathf.Lerp(15f, 1f, fall)), 2.2f, 10);
                    }
                    break;
                }
            }
        }

        // 中心 c・半径 radius の弧（from から to の度。反時計回り）。
        private void Arc(VertexHelper vh, Vector2 c, float radius, float from, float to, float width, int segments)
        {
            float h = width * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.Lerp(from, to, (float)i / segments) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(from, to, (float)(i + 1) / segments) * Mathf.Deg2Rad;
                var u0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var u1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Quad(vh, P(c + u0 * (radius - h)), P(c + u1 * (radius - h)), P(c + u1 * (radius + h)), P(c + u0 * (radius + h)));
            }
        }

        private void Pad(VertexHelper vh, Vector2 center, float degrees, bool cross, float w)
        {
            float rad = degrees * Mathf.Deg2Rad;
            Vector2 Rot(Vector2 p) => center + new Vector2(p.x * Mathf.Cos(rad) - p.y * Mathf.Sin(rad), p.x * Mathf.Sin(rad) + p.y * Mathf.Cos(rad));
            var c = new[] { new Vector2(-5.7f, -4.7f), new Vector2(5.7f, -4.7f), new Vector2(5.7f, 4.7f), new Vector2(-5.7f, 4.7f) };
            for (int i = 0; i < 4; i++)
            {
                Line(vh, Rot(c[i]), Rot(c[(i + 1) % 4]), w);
            }
            if (cross)
            {
                Line(vh, Rot(new Vector2(-3f, 0f)), Rot(new Vector2(1f, 0f)), w * 0.9f);
                Line(vh, Rot(new Vector2(-1f, -2f)), Rot(new Vector2(-1f, 2f)), w * 0.9f);
            }
            else
            {
                Disc(vh, Rot(new Vector2(1.6f, 0.3f)), 1.4f, 10);
            }
        }

        private Vector2 P(Vector2 design) => _center + design * _unit;

        private void Line(VertexHelper vh, Vector2 a, Vector2 b, float width)
        {
            Vector2 pa = P(a);
            Vector2 pb = P(b);
            Vector2 d = pb - pa;
            if (d.sqrMagnitude < 0.0001f)
            {
                return;
            }
            Vector2 n = new Vector2(-d.y, d.x).normalized * width * _unit * 0.5f;
            // 端を少し伸ばして、つなぎ目の隙間をなくす。
            Vector2 e = d.normalized * width * _unit * 0.5f;
            Quad(vh, pa - e - n, pb + e - n, pb + e + n, pa - e + n);
        }

        private void Circle(VertexHelper vh, Vector2 c, float radius, float width, int segments)
        {
            Ellipse(vh, c, radius, radius, width, segments);
        }

        private void Ellipse(VertexHelper vh, Vector2 c, float rx, float ry, float width, int segments)
        {
            float h = width * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * 2f * i / segments;
                float a1 = Mathf.PI * 2f * (i + 1) / segments;
                var u0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var u1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Quad(vh,
                    P(c + new Vector2(u0.x * (rx - h), u0.y * (ry - h))), P(c + new Vector2(u1.x * (rx - h), u1.y * (ry - h))),
                    P(c + new Vector2(u1.x * (rx + h), u1.y * (ry + h))), P(c + new Vector2(u0.x * (rx + h), u0.y * (ry + h))));
            }
        }

        private void Disc(VertexHelper vh, Vector2 c, float radius, int segments)
        {
            int start = vh.currentVertCount;
            vh.AddVert(P(c), _ink, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.PI * 2f * i / segments;
                vh.AddVert(P(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius), _ink, Vector2.zero);
            }
            for (int i = 0; i < segments; i++)
            {
                vh.AddTriangle(start, start + 1 + i, start + 2 + i);
            }
        }

        private void Rectangle(VertexHelper vh, Vector2 min, Vector2 max, float width)
        {
            Line(vh, new Vector2(min.x, min.y), new Vector2(max.x, min.y), width);
            Line(vh, new Vector2(max.x, min.y), new Vector2(max.x, max.y), width);
            Line(vh, new Vector2(max.x, max.y), new Vector2(min.x, max.y), width);
            Line(vh, new Vector2(min.x, max.y), new Vector2(min.x, min.y), width);
        }

        private void Fill(VertexHelper vh, Vector2 min, Vector2 max)
        {
            Quad(vh, P(min), P(new Vector2(max.x, min.y)), P(max), P(new Vector2(min.x, max.y)));
        }

        private void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            int start = vh.currentVertCount;
            vh.AddVert(a, _ink, Vector2.zero);
            vh.AddVert(b, _ink, Vector2.zero);
            vh.AddVert(c, _ink, Vector2.zero);
            vh.AddVert(d, _ink, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
