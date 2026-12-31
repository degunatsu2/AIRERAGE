using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 右へ傾いた札（uGUI。D-65、D-69）。演出（○○Act）と同じ絵柄で描く（docs/15 6.84）: 平らな面と、後ろにずらした画面の色の面（裏の札）だけで、
    /// 細い枠はない。面の色は Graphic の color。上の辺が下の辺より Slant（高さに対する割合）だけ右にずれ、右下の角を少し落とす。
    /// BorderColor に色があって裏の札を出していない札（一覧の行・カード）は、その色の面を左下に少しずらして敷く（太い縁に見える）。
    /// 選んだときと決定したときの動き（D-88 の B1・B2・B3・B9・B10）も、この札が自分で描いて動かす
    /// （画面の切り替えで札の写しを動かすときも、演出が途中で止まらないように。動きの時刻は写しにも引き継ぐ）:
    /// - 塗り替え（Repaint）: 選んだ瞬間、新しい色の面が左から右へ斜めに走って、札が少し大きくなる。
    /// - 導火線（B1）: 選んだ瞬間、光（FuseColor）が札のふちを 1 周する（RunFuse）。選んでいる間は裏の札の色がゆっくり明滅する（Glow）。
    /// - 残像（B2）: 札が動いたとき、2 枚の画面の色の札が遅れて追いかけて消える（Trail）。
    /// - 裏の札（B3）: 選んでいる間、画面の色の札が左下へずれて、表の札から少し時計回りに回って出る（BackTarget）。札の左から 20%・上から 60% の
    ///   点を中心に、横に縮んだ所から 0.26 秒で伸び、少し行きすぎて戻る。0.3 秒たったら 2.3 秒の周期でゆっくり揺れる。
    /// - 光（B9）: マウスの位置へ光の反射が付いてくる（SetLean）。
    /// - 決定の光（B10）: 決定した瞬間、札が白く光ってから本来の色へ戻る（Flash）。
    /// 札の上の文字の色は、面の明るさに合わせて PlateInk が直す（面が変わると、ここから知らせる）。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SlantedPlate : ShapeGraphic
    {
        /// <summary>導火線の光が 1 周する秒数。</summary>
        public const float FuseSeconds = 0.46f;
        /// <summary>決定の白い光が消えるまでの秒数。</summary>
        public const float FlashSeconds = 0.24f;
        /// <summary>選んで札が動く秒数（MenuOption の動きと同じ。残像はこの動きから遅れる）。</summary>
        public const float MoveSeconds = 0.3f;
        /// <summary>選んで札が動くときの行きすぎの大きさ（UiEase.OutBack）。</summary>
        public const float MoveOvershoot = 1.8f;
        /// <summary>新しい色の面が札を塗り替える秒数。</summary>
        public const float RepaintSeconds = 0.13f;

        private const float TrailSeconds = 0.42f;
        private const float TrailLag = 0.045f;
        private const float GlowPeriod = 1.8f;
        /// <summary>裏の札が出る・引っ込む秒数。</summary>
        public const float BackSeconds = 0.26f;
        /// <summary>裏の札がゆっくり揺れる周期（秒）。</summary>
        public const float SwayPeriod = 2.3f;
        // 濃さが変わる秒数、揺れ始めるまでの秒数、縮んだときの横の大きさ、揺れの角度（出きった角度に対する割合）とずれ。
        private const float BackFadeSeconds = 0.1f;
        private const float SwayDelay = 0.3f;
        private const float BackStartScale = 0.4f;
        private const float SwayAngleRatio = 0.44f;
        private static readonly Vector2 SwayShift = new Vector2(1.2f, -1.2f);
        // 角を落とす大きさ（高さに対する割合と、ピクセルの上限）、枠の色を敷く札の、縁の太さに対するずれ。
        private const float CutRatio = 0.24f;
        private const float CutMax = 24f;
        private const float EdgeShift = 1.9f;
        // 面の中に敷く文字の大きさ（札の高さに対する割合）と、流れる速さ（ピクセル／秒）。
        private const float WordSize = 1.25f;
        private const float WordSpeed = 14f;
        private const int FuseSteps = 14;

        [Tooltip("傾き（高さに対する、上の辺の右へのずれの割合）")]
        [SerializeField] private float _slant = 0.35f;
        [Tooltip("縁の太さ（ピクセル）。0 なら縁なし。縁は、縁の色の面を左下にずらして敷いて見せる")]
        [SerializeField] private float _borderWidth = 3f;
        [SerializeField] private Color _borderColor = new Color(1f, 1f, 1f, 0.6f);
        [Tooltip("裏の札・残像・縁の明滅の色")]
        [SerializeField] private Color _accentColor = new Color(0.35f, 0.85f, 1f);
        [Tooltip("裏の札の色（濃さ 0 なら上の色）")]
        [SerializeField] private Color _backColor = Color.clear;
        [Tooltip("導火線の光の色（ふつうは白。メインメニューは項目の色）")]
        [SerializeField] private Color _fuseColor = Color.white;
        [Tooltip("裏の札を表の札から時計回りに回す角度（度）")]
        [SerializeField] private float _backAngle = 1f;
        [Tooltip("裏の札のずれ（ピクセル。左下へ）")]
        [SerializeField] private Vector2 _backOffset = new Vector2(-9f, -8f);
        [Tooltip("選んだときに大きくなる量（ピクセル。x は右へ、y は上下へ）")]
        [SerializeField] private Vector2 _grow = Vector2.zero;
        [Tooltip("選んでいないときの、左の端の墨の帯の幅（ピクセル。0 なら出さない）")]
        [SerializeField] private float _spine;
        [SerializeField] private Color _spineColor = Color.clear;
        [Tooltip("選んでいる間、面の中に敷く文字（英字と数字。空なら敷かない）")]
        [SerializeField] private string _word = string.Empty;

        // 演出の状態（写しにも引き継ぐため保存する値にする。時刻は Time.unscaledTime）。
        [SerializeField, HideInInspector] private float _fuseAt = -10f;
        [SerializeField, HideInInspector] private float _flashAt = -10f;
        [SerializeField, HideInInspector] private float _trailAt = -10f;
        [SerializeField, HideInInspector] private Vector2 _trailDelta;
        [SerializeField, HideInInspector] private bool _glow;
        [SerializeField, HideInInspector] private float _backTarget;
        [SerializeField, HideInInspector] private float _backSetAt = -10f;
        [SerializeField, HideInInspector] private float _backFromPose;
        [SerializeField, HideInInspector] private float _backFromShown;
        [SerializeField, HideInInspector] private float _backFromSway;
        [SerializeField, HideInInspector] private Color _faceFrom = Color.white;
        [SerializeField, HideInInspector] private float _faceAt = -10f;
        [SerializeField, HideInInspector] private Vector3 _sheen;

        private static readonly Vector2[] Path = new Vector2[5];
        private int _inkKind = -1;

        /// <summary>傾き（高さに対する、上の辺の右へのずれの割合）。</summary>
        public float Slant => _slant;

        /// <summary>縁の太さ。</summary>
        public float BorderWidth => _borderWidth;

        /// <summary>縁の内側の形の、左右の辺の横のずれ（縁の太さが d の斜めの辺の内側。中に重ねる塗りを縁の内側に収めるときに使う）。</summary>
        public static float InsetSide(float slant, float d) => d * (slant + Mathf.Sqrt(1f + slant * slant));

        public Color BorderColor
        {
            get => _borderColor;
            set
            {
                if (_borderColor != value)
                {
                    _borderColor = value;
                    SetVerticesDirty();
                }
            }
        }

        public Color AccentColor
        {
            get => _accentColor;
            set
            {
                _accentColor = value;
                SetVerticesDirty();
            }
        }

        /// <summary>裏の札の色（濃さ 0 なら AccentColor）。</summary>
        public Color BackColor
        {
            get => _backColor.a > 0f ? _backColor : _accentColor;
            set
            {
                _backColor = value;
                SetVerticesDirty();
            }
        }

        /// <summary>導火線の光の色（B1）。</summary>
        public Color FuseColor
        {
            get => _fuseColor;
            set
            {
                _fuseColor = value;
                SetVerticesDirty();
            }
        }

        /// <summary>選んでいる間、裏の札の色をゆっくり明滅させるか（B1）。</summary>
        public bool Glow
        {
            get => _glow;
            set
            {
                if (_glow != value)
                {
                    _glow = value;
                    SetVerticesDirty();
                }
            }
        }

        /// <summary>面の中に敷く文字（選んでいる間だけ見せる）。</summary>
        public string Word
        {
            get => _word;
            set
            {
                string word = value ?? string.Empty;
                if (_word != word)
                {
                    _word = word;
                    SetVerticesDirty();
                }
            }
        }

        /// <summary>左の端の墨の帯の幅（テスト用）。</summary>
        public float Spine => _spine;

        /// <summary>左の端の帯の色（透明なら墨）。プレイヤーの色の帯を付ける札で使う。</summary>
        public Color SpineColor
        {
            get => _spineColor;
            set
            {
                if (_spineColor != value)
                {
                    _spineColor = value;
                    SetVerticesDirty();
                }
            }
        }

        /// <summary>裏の札を出すか（0 か 1。B3）。</summary>
        public float BackTarget
        {
            get => _backTarget;
            set
            {
                float target = Mathf.Clamp01(value);
                if (target == _backTarget)
                {
                    return;
                }
                StartBack(Now);
                _backTarget = target;
            }
        }

        /// <summary>裏の札の今の濃さ（0〜1。テスト用）。</summary>
        public float Back
        {
            get
            {
                BackPose(Now, out _, out float shown, out _);
                return shown;
            }
        }

        /// <summary>裏の札の今の角度（度。左回りが正なので、時計回りに回った裏の札は負。表の札との角度の差。テスト用）。</summary>
        public float BackAngle
        {
            get
            {
                BackPose(Now, out float pose, out _, out float sway);
                return -BackDegrees(pose, sway);
            }
        }

        /// <summary>裏の札が出る・引っ込む動きの途中か（テスト用）。</summary>
        public bool Swinging => Now - _backSetAt >= 0f && Now - _backSetAt < BackSeconds;

        /// <summary>導火線の光が縁を回っている途中か（テスト用）。</summary>
        public bool FuseRunning => Now - _fuseAt < FuseSeconds;

        /// <summary>決定の白い光の途中か（テスト用）。</summary>
        public bool Flashing => Now - _flashAt < FlashSeconds;

        /// <summary>塗り替えの途中か（テスト用）。</summary>
        public bool Repainting => Now - _faceAt < RepaintSeconds;

        private static float Now => Time.unscaledTime;

        protected override float Unit(Rect rect) => 1f;

        // 裏の札・残像は、札の四角の外にもはみ出す。
        protected override Rect View(Rect rect)
        {
            float room = 80f + _trailDelta.magnitude;
            return new Rect(rect.x - room, rect.y - room, rect.width + room * 2f, rect.height + room * 2f);
        }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(float slant, float borderWidth, Color fill, Color border)
        {
            _slant = slant;
            _borderWidth = borderWidth;
            color = fill;
            _borderColor = border;
            SetVerticesDirty();
        }

        /// <summary>裏の札の角度（度。時計回り）と、ずれ（シーンのビルダー・見出しの札用）。</summary>
        public void ConfigureBack(float angle, Vector2 offset)
        {
            _backAngle = angle;
            _backOffset = offset;
            SetVerticesDirty();
        }

        /// <summary>項目の札の飾り（シーンのビルダー用）: 選んでいないときの左の墨の帯の幅、選んだときに大きくなる量、面の中に敷く文字。</summary>
        public void ConfigureItem(float spine, Vector2 grow, string word)
        {
            _spine = spine;
            _grow = grow;
            Word = word;
            SetVerticesDirty();
        }

        /// <summary>裏の札を、動かさずにすぐ target の出かたにする（画面を撮る道具など、再生していないときに見せる）。</summary>
        public void SetBackNow(float target)
        {
            _backTarget = Mathf.Clamp01(target);
            _backFromPose = _backTarget;
            _backFromShown = _backTarget;
            _backFromSway = 0f;
            _backSetAt = -10f;
            SetVerticesDirty();
        }

        /// <summary>裏の札の出る動きを、今の形から delay 秒後にやり直す（選んだ瞬間。見出しの札は札が入ってくるのに合わせて遅らせる）。</summary>
        public void SwingBack(float delay = 0f)
        {
            StartBack(Now + delay);
        }

        // 今の形を出発点にして、at から出る・引っ込む動きを始める。
        private void StartBack(float at)
        {
            BackPose(Now, out float pose, out float shown, out float sway);
            _backFromPose = pose;
            _backFromShown = shown;
            _backFromSway = sway;
            _backSetAt = at;
            SetVerticesDirty();
        }

        /// <summary>
        /// 裏の札の形（now の時刻）。pose は 0（横に縮んで重なった所）〜1（出きった所。少し行きすぎることもある）、shown は濃さ 0〜1、
        /// sway はゆっくりした揺れ 0〜1。
        /// </summary>
        private void BackPose(float now, out float pose, out float shown, out float sway)
        {
            float t = now - _backSetAt;
            if (t < 0f)
            {
                pose = _backFromPose;
                shown = _backFromShown;
                sway = _backFromSway;
                return;
            }
            float k = t >= BackSeconds ? 1f : UiEase.CubicBezier(0.34f, 1.7f, 0.5f, 1f, t / BackSeconds);
            pose = _backFromPose + (_backTarget - _backFromPose) * k;
            float f = t >= BackFadeSeconds ? 1f : UiEase.CssEase(t / BackFadeSeconds);
            shown = _backFromShown + (_backTarget - _backFromShown) * f;
            sway = _backFromSway * (1f - UiEase.Clamp01(t / BackSeconds));
            if (_backTarget > 0.5f && t >= SwayDelay)
            {
                sway += SwayAt(t - SwayDelay);
            }
        }

        /// <summary>ゆっくりした揺れ（t は揺れ始めてからの秒数）: 0 から SwayPeriod の半分で 1 へ、残りの半分で 0 へ（CSS の ease-in-out）。</summary>
        public static float SwayAt(float t)
        {
            float phase = Mathf.Repeat(t, SwayPeriod) / SwayPeriod;
            return phase < 0.5f ? UiEase.CssEaseInOut(phase * 2f) : 1f - UiEase.CssEaseInOut((phase - 0.5f) * 2f);
        }

        // 裏の札の角度（度。時計回り）。
        private float BackDegrees(float pose, float sway) => _backAngle * (pose + SwayAngleRatio * sway);

        /// <summary>
        /// other の色と演出の状態をそのまま写す（画面の切り替えの写しを、動いている本物に合わせ続ける。選んだ項目が変わって札が
        /// 下がる B13 が、切り替えの途中でも見えるように。2026-11-08）。
        /// </summary>
        public void CopyEffects(SlantedPlate other)
        {
            if (other == null)
            {
                return;
            }
            color = other.color;
            _borderColor = other._borderColor;
            _accentColor = other._accentColor;
            _backColor = other._backColor;
            _fuseColor = other._fuseColor;
            _fuseAt = other._fuseAt;
            _flashAt = other._flashAt;
            _trailAt = other._trailAt;
            _trailDelta = other._trailDelta;
            _glow = other._glow;
            _backTarget = other._backTarget;
            _backSetAt = other._backSetAt;
            _backFromPose = other._backFromPose;
            _backFromShown = other._backFromShown;
            _backFromSway = other._backFromSway;
            _faceFrom = other._faceFrom;
            _faceAt = other._faceAt;
            _sheen = other._sheen;
            _backAngle = other._backAngle;
            _backOffset = other._backOffset;
            _grow = other._grow;
            _spine = other._spine;
            _spineColor = other._spineColor;
            _word = other._word;
            SetVerticesDirty();
        }

        /// <summary>面を face の色に変える。wipe なら、新しい色が左から斜めに走って塗り替わる。</summary>
        public void Repaint(Color face, bool wipe)
        {
            if (face == color)
            {
                return;
            }
            _faceFrom = color;
            _faceAt = wipe && Application.isPlaying ? Now : -10f;
            color = face;
        }

        /// <summary>光に縁を 1 周させる（B1。選んだ瞬間）。</summary>
        public void RunFuse()
        {
            _fuseAt = Now;
            SetVerticesDirty();
        }

        /// <summary>白く光ってから本来の色へ戻る（B10。決定した瞬間）。</summary>
        public void Flash()
        {
            _flashAt = Now;
            SetVerticesDirty();
        }

        /// <summary>札が delta だけ動き始めた（B2。残像が遅れて追いかける）。</summary>
        public void Trail(Vector2 delta)
        {
            _trailAt = Now;
            _trailDelta = delta;
            SetVerticesDirty();
        }

        /// <summary>光の反射（B9。x は札の左端 0〜右端 1、strength は 0〜1）。札は傾けない。</summary>
        public void SetSheen(float x, float strength)
        {
            var sheen = new Vector3(x, strength, 0f);
            if (sheen != _sheen)
            {
                _sheen = sheen;
                SetVerticesDirty();
            }
        }

        /// <summary>演出を全部止めて元に戻す（画面を閉じたとき）。</summary>
        public void ResetEffects()
        {
            _fuseAt = -10f;
            _flashAt = -10f;
            _trailAt = -10f;
            _glow = false;
            _backTarget = 0f;
            _backSetAt = -10f;
            _backFromPose = 0f;
            _backFromShown = 0f;
            _backFromSway = 0f;
            _faceAt = -10f;
            _sheen = Vector3.zero;
            SetVerticesDirty();
        }

        /// <summary>面の色の種類が変わったら、上の文字の色を直してもらう（PlateInk）。描き直しの最中には呼ばれない。</summary>
        public override void SetVerticesDirty()
        {
            base.SetVerticesDirty();
            int kind = (int)PlateInk.KindOf(color);
            if (kind == _inkKind)
            {
                return;
            }
            _inkKind = kind;
            PlateInk.Refresh(this);
        }

        private void Update()
        {
            float now = Now;
            // 裏の札は、出ている間はいつも揺れているので毎フレーム描き直す。
            bool dirty = _glow || now - _fuseAt < FuseSeconds + 0.05f || now - _flashAt < FlashSeconds + 0.05f || now - _faceAt < RepaintSeconds + 0.05f
                || now - _trailAt < TrailSeconds + 0.05f || now - _backSetAt < BackSeconds + 0.05f || _backTarget > 0f;
            if (dirty)
            {
                SetVerticesDirty();
            }
        }

        // 選んで札が動く曲線（MenuOption も同じものを使う）。
        public static float MoveEase(float t) => UiEase.OutBack(t, MoveOvershoot);

        protected override void Paint(ShapeBrush b, float width)
        {
            float h = rectTransform.rect.height;
            float w = width - h * _slant;
            float now = Application.isPlaying ? Now : -100f;
            BackPose(now, out float pose, out float shown, out float sway);

            // 選んでいる間は、右と上下へ少し大きくなる。
            float wide = _grow.x * pose;
            float tall = _grow.y * pose;
            b.Move(wide * 0.5f, 0f);
            w += wide;
            h += tall * 2f;
            float cut = Mathf.Min(CutRatio, CutMax / Mathf.Max(1f, h));

            // 残像（B2）: 札の動きから遅れた位置に、画面の色の札を 2 枚。
            float trail = now - _trailAt;
            if (trail >= 0f && trail < TrailSeconds && _trailDelta != Vector2.zero)
            {
                float self = MoveEase(trail / MoveSeconds);
                for (int k = 1; k >= 0; k--)
                {
                    float lagged = MoveEase(Mathf.Max(0f, trail - TrailLag * (k + 1)) / MoveSeconds);
                    b.Save();
                    b.Move((lagged - self) * _trailDelta);
                    Skin.Blade(b, w, h, ActParts.Fade(_accentColor, (0.5f - 0.18f * k) * (1f - trail / TrailSeconds)), cut, _slant);
                    b.Restore();
                }
            }

            // 縁の色の面（裏の札を出していない札だけ）。
            if (shown <= 0.001f && _borderWidth > 0f && _borderColor.a > 0.5f)
            {
                b.Save();
                b.Move(-_borderWidth * EdgeShift, -_borderWidth * EdgeShift);
                Skin.Blade(b, w, h, Opaque(_borderColor), cut, _slant);
                b.Restore();
            }

            // 裏の札（B3）。
            if (shown > 0.001f)
            {
                var origin = new Vector2(-width * 0.3f, -h * 0.1f);
                Color back = Opaque(BackColor);
                if (_glow && Application.isPlaying)
                {
                    back = Color.Lerp(back, Color.white, 0.22f * (0.5f + 0.5f * Mathf.Sin(now * Mathf.PI * 2f / GlowPeriod)));
                }
                back.a = Mathf.Clamp01(shown);
                b.Save();
                b.Move(_backOffset * pose + SwayShift * sway);
                b.Move(origin);
                b.Rotate(-BackDegrees(pose, sway));
                b.Scale(BackStartScale + (1f - BackStartScale) * pose, 1f);
                b.Move(-origin);
                Skin.Blade(b, w, h, back, cut, _slant);
                b.Restore();
            }

            // 面（塗り替えの途中は、前の色の上を新しい色が左から走る）。
            float wipe = (now - _faceAt) / RepaintSeconds;
            if (wipe >= 0f && wipe < 1f)
            {
                Face(b, w, h, cut, _faceFrom, now, false);
                b.Save();
                float edge = Mathf.Lerp(-w * 0.35f, w * 0.5f + h, UiEase.OutCubic(wipe));
                b.ClipHalf(new Vector2(edge, 0f), new Vector2(-1f, _slant));
                Face(b, w, h, cut, color, now, shown > 0.001f);
                b.Restore();
            }
            else
            {
                Face(b, w, h, cut, color, now, shown > 0.001f);
            }

            // 導火線の光（B1）: 左上から時計回りに、尾の消える光がふちを 1 周する。
            float fuse = now - _fuseAt;
            if (fuse >= 0f && fuse < FuseSeconds)
            {
                Fuse(b, w, h, fuse / FuseSeconds);
            }
        }

        // 面 1 枚と、その中の模様（選んだ面には文字、選んでいない面には左の墨の帯）・光。
        private void Face(ShapeBrush b, float w, float h, float cut, Color face, float now, bool lifted)
        {
            float flash = now - _flashAt;
            if (flash >= 0f && flash < FlashSeconds)
            {
                float f = 1f - flash / FlashSeconds;
                float amount = f * f * 0.95f;
                float a = face.a;
                face = Color.Lerp(face, Color.white, amount);
                face.a = Mathf.Max(a, amount);
            }
            Skin.Blade(b, w, h, face, cut, _slant);
            if (lifted && _word.Length > 0)
            {
                Lay(b, w, h, cut, face, now);
            }
            if (!lifted && _spine > 0f)
            {
                b.Slant(-w * 0.5f + _spine * 0.5f, 0f, _spine, h, _slant, _spineColor.a > 0f ? _spineColor : Skin.Ink);
            }
            if (_sheen.y > 0.01f && face.a > 0.5f)
            {
                // 光の反射（B9）: マウスの位置を中心に、左右へ消える斜めの帯。
                float x = Mathf.Lerp(-w * 0.5f, w * 0.5f, _sheen.x);
                float half = w * 0.26f;
                float lean = h * 0.5f * _slant;
                var on = new Color(1f, 1f, 1f, 0.17f * _sheen.y);
                Color off = ActParts.Fade(on, 0f);
                b.Save();
                Skin.ClipBlade(b, w, h, _slant, cut);
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Quad(new Vector2(x - lean, -h * 0.5f), new Vector2(x - lean + side * half, -h * 0.5f), new Vector2(x + lean + side * half, h * 0.5f), new Vector2(x + lean, h * 0.5f),
                        on, off, off, on);
                }
                b.Restore();
            }
        }

        // 面の中に、大きな文字を敷いてゆっくり流す（面と同じ色みで、少しだけ明るく・暗く）。右下の落とした角の外へは、はみ出させない。
        private void Lay(ShapeBrush b, float w, float h, float cut, Color face, float now)
        {
            float size = h * WordSize;
            float run = ShapeBrush.Width(_word, size, 0.03f) + size * 0.6f;
            if (run <= size)
            {
                return;
            }
            PlateInk.Face kind = PlateInk.KindOf(face);
            Color tone = kind == PlateInk.Face.Dark ? Skin.InkLift : kind == PlateInk.Face.Paper ? Skin.PaperDim : Color.Lerp(face, Color.white, 0.24f);
            float start = -w * 0.5f + h * 0.9f - Mathf.Repeat(Mathf.Max(0f, now) * WordSpeed, run);
            b.Save();
            Skin.ClipBlade(b, w, h, _slant, cut);
            b.Lean(0.2f);
            for (float x = start; x < w * 0.5f + h; x += run)
            {
                b.Text(_word, x, -h * 0.5f - size * 0.16f, size, 0f, tone, 0.03f);
            }
            b.Restore();
        }

        private void Fuse(ShapeBrush b, float w, float h, float t)
        {
            float s = h * 0.5f * _slant;
            Path[0] = new Vector2(-w * 0.5f + s, h * 0.5f);
            Path[1] = new Vector2(w * 0.5f + s, h * 0.5f);
            Path[2] = new Vector2(w * 0.5f - s, -h * 0.5f);
            Path[3] = new Vector2(-w * 0.5f - s, -h * 0.5f);
            Path[4] = Path[0];
            float total = 0f;
            for (int i = 0; i < 4; i++)
            {
                total += Vector2.Distance(Path[i], Path[i + 1]);
            }
            const float length = 0.16f;
            float head = UiEase.InOutCubic(t) * (1f + length);
            float fade = t < 0.86f ? 1f : (1f - t) / 0.14f;
            for (int i = 0; i < FuseSteps; i++)
            {
                float a = Mathf.Clamp01(head - length + length * i / FuseSteps) * total;
                float c = Mathf.Clamp01(head - length + length * (i + 1) / FuseSteps) * total;
                if (c - a < 0.01f)
                {
                    continue;
                }
                float bright = (i + 1f) / FuseSteps;
                b.Line(On(a), On(c), 2f + 3f * bright, ActParts.Fade(_fuseColor, bright * fade));
            }
        }

        // ふちに沿って左上から時計回りに distance だけ進んだ所。
        private static Vector2 On(float distance)
        {
            for (int i = 0; i < 4; i++)
            {
                float side = Vector2.Distance(Path[i], Path[i + 1]);
                if (distance <= side)
                {
                    return Vector2.Lerp(Path[i], Path[i + 1], side > 0f ? distance / side : 0f);
                }
                distance -= side;
            }
            return Path[4];
        }

        private static Color Opaque(Color c) => new Color(c.r, c.g, c.b, 1f);
    }
}
