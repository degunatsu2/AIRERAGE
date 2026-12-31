using System;
using System.Collections.Generic;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>画面の切り替えの演出の種類（D-87。ユーザーの決定、2026-11-07）。</summary>
    public enum TransitionKind
    {
        /// <summary>
        /// T1 ガストアウト: 斜めの帯が画面を横切り、その縁で前の画面と次の画面が入れ替わる。札は風に吹かれたように流れ、次の札が反対側から
        /// 入る（ほとんどの画面。戻るときは向きが逆）。
        /// </summary>
        Gust,

        /// <summary>
        /// T2 スラントワイプ → T9 ロスターカスケード: 決めた札が、その場所から伸びて画面を覆い、行き先の名前が打ち込まれ、名前ごと斜めの柱に
        /// 切り分かれて抜ける。その後ろで、キャラクター選択のアイコンが順にめくれて並ぶ。キャラクター選択からメインメニューへ戻るときも
        /// （「MAIN MENU」、水色、逆向き。2026-11-07）。
        /// </summary>
        SlantCascade,

        /// <summary>
        /// T4 スカイダイブ: タイトルのロゴのアンカーへ飛び込み、広がった菱形の最後の白が、そのままメインメニューの白い背景になる。
        /// </summary>
        SkyDive,
    }

    /// <summary>
    /// メニューの画面の切り替えの演出（D-87。形は ScreenCuts。薄く重ねて混ぜる所はなく、形の縁で前と次の画面を分ける。docs/15 6.80）。
    /// 画面を入れ替える処理（swap）はすぐに行い、見た目だけを動かす:
    /// 1. 出ていく画面の写しを作り（操作に反応する部品を外した、絵と文字だけの写し）、写しを動かして消す。
    /// 2. 出てくる画面は、動きが終わるまで透明にしておき、その写しを動かして出す。終わったら写しを消して本物を見せる。
    ///    出てくる画面の写しは、動いている本物に毎フレーム合わせる（札の位置・濃さ・色・演出の状態。選んだ項目が変わったときや、ほかの項目が
    ///    暗く下がる B13 が、切り替えの途中でも見えるように。2026-11-08）。
    /// 出てくる画面は入れ替えた瞬間から操作できる（演出で待たせない。今までの切り替えと同じ）。動いている間にキー・ボタンを押すと、
    /// 演出を最後まで早送りして本物の画面を見せる（押した入力は、今までどおり画面が受け取る）。
    /// 動かす単位は、画面の直下の子（TransitionGroup の印のある入れ物は、その子を 1 つずつ）。画面の 35% より大きい背景は動かさない。
    /// メニューの Canvas の最後の子（いちばん手前）に置く。写しはこの直前に置く。
    /// </summary>
    public sealed class ScreenTransition : MonoBehaviour
    {
        private const float BackdropArea = 0.35f;
        private static readonly Color BandCyan = new Color(0.35f, 0.85f, 1f);

        [Tooltip("画面の親（メニューの Canvas）。直下の子が画面")]
        [SerializeField] private RectTransform _screens;
        [Tooltip("入れ替えの対象にしない子（終了の確認など）")]
        [SerializeField] private GameObject[] _ignore = new GameObject[0];
        [Tooltip("背景のカメラ（切り替えでは動かさない。なくてもよい）")]
        [SerializeField] private MenuCameraDrift _camera;

        private sealed class Part
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Vector2 Home;
            public Vector3 Scale;
            public float BaseAlpha;
            public Vector2 Center;
            public float HalfWidth;
            public bool Tile;
            public bool Backdrop;
            // 写した元の本物（出てくる画面の写しは、本物の動きに合わせる。2026-11-08）。
            public RectTransform Source;
            public Vector2 SourceHome;
            public CanvasGroup SourceGroup;
            public bool Live;
            public bool Posed;
            public Vector2 LastOffset;
            public Vector2 LastScale;
            public float LastAlpha;
        }

        // 写しの中の物と、その元の本物（出てくる画面の写しを、本物に合わせ続けるため）。
        private sealed class Mirror
        {
            public RectTransform Source;
            public RectTransform Copy;
            public CanvasGroup SourceGroup;
            public CanvasGroup CopyGroup;
            public Graphic SourceGraphic;
            public Graphic CopyGraphic;
        }

        private sealed class Ghost
        {
            public RectTransform Source;
            public RectTransform Root;
            public CanvasGroup Group;
            public readonly List<Part> Parts = new List<Part>();
            public readonly List<Mirror> Mirrors = new List<Mirror>();
        }

        private sealed class Track
        {
            public float Start;
            public float Duration;
            public bool Hold;
            public bool Done;
            public Action<float> Apply;
        }

        private sealed class Cue
        {
            public float Time;
            public Action Action;
            public bool Fired;
        }

        private sealed class Hidden
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public bool Added;
        }

        private readonly List<Track> _tracks = new List<Track>();
        private readonly List<Cue> _cues = new List<Cue>();
        private readonly List<Ghost> _outgoing = new List<Ghost>();
        private readonly List<Ghost> _incoming = new List<Ghost>();
        private readonly List<GameObject> _temps = new List<GameObject>();
        private readonly List<Hidden> _hidden = new List<Hidden>();
        private readonly List<RectTransform> _before = new List<RectTransform>();

        private RectTransform _layer;
        private RectTransform _workshop;
        private float _t0;
        private int _startFrame;
        private bool _running;
        private bool _inSwap;
        private bool _incomingPending;
        private bool _skip;
        private int _dir = 1;
        private string _label;
        private Color _accent = BandCyan;
        private IDisposable _anyButton;
        private bool _frozen;
        // 演出が始まってからの秒（形を描く部品が読む）と、出てくる画面の写しができるまで時間を止めておく所。
        private float _time;
        private float _holdAt;
        private RectTransform _origin;
        private ShapeCanvas _dive;
        private MainMenuPanel _divePanel;

        /// <summary>演出の途中か。</summary>
        public bool Running => _running;

        /// <summary>
        /// 画面は入れ替わったが、前の画面がまだ見えているか（タイトルとキャラクター選択の切り替えで、菱形か札が画面を覆うまで）。この間は、後ろのステージの
        /// 色と主役を次の画面の物に変えない（MenuScreens。先に見えてしまう）。
        /// </summary>
        public bool Covering => _running && ((LastKind == TransitionKind.SkyDive && _time < DiveCut.Covered)
            || (LastKind == TransitionKind.SlantCascade && _time < CascadeCut.Covered));

        /// <summary>画面を入れ替える処理の途中か（その中から Run が呼ばれたら、演出を重ねずにそのまま入れ替える）。</summary>
        public bool InSwap => _inSwap;

        /// <summary>最後に始めた演出の種類（テスト用）。</summary>
        public TransitionKind LastKind { get; private set; }

        /// <summary>最後に始めた演出の向き（1: 進む、-1: 戻る。テスト用）。</summary>
        public int LastDirection => _dir;

        /// <summary>最後に始めた切り替えの色（行き先のイメージカラー。テスト用）。</summary>
        public Color LastAccent => _accent;

        /// <summary>最後に始めた切り替えの図形に入れる行き先の名前（テスト用）。</summary>
        public string LastLabel => _label;

        /// <summary>今動いている写しの数（テスト用）。</summary>
        public int GhostCount => _outgoing.Count + _incoming.Count;

        /// <summary>背景のステージを映すカメラ（切り替えでも動かさない。テスト用）。</summary>
        public MenuCameraDrift BackdropCamera => _camera;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(RectTransform screens, GameObject[] ignore, MenuCameraDrift camera)
        {
            _screens = screens;
            _ignore = ignore ?? new GameObject[0];
            _camera = camera;
        }

        private void Awake()
        {
            _layer = (RectTransform)transform;
            var go = new GameObject("Workshop", typeof(RectTransform));
            go.SetActive(false);
            _workshop = (RectTransform)go.transform;
            _workshop.SetParent(_layer, false);
            Stretch(_workshop);
        }

        private void OnDisable()
        {
            Complete();
        }

        /// <summary>
        /// 画面を入れ替え、kind の演出をする。direction は 1 なら進む（右から入る）、-1 なら戻る（左から入る）。origin は決定した札
        /// （B10 の衝撃を出してから写す）。label は斜めの札に出す行き先の名前（SlantCascade）。accent は斜めの札の 1 枚目の色（なければ
        /// 決定した札の項目の色、それもなければ水色。選んだモードのイメージカラー。2026-11-07）。
        /// </summary>
        public void Run(TransitionKind kind, int direction, RectTransform origin, Action swap, string label = null, Color? accent = null)
        {
            if (_inSwap)
            {
                swap?.Invoke();
                return;
            }
            Complete();
            if (_screens == null || _layer == null || !isActiveAndEnabled)
            {
                swap?.Invoke();
                return;
            }
            LastKind = kind;
            _dir = direction >= 0 ? 1 : -1;
            _label = label;
            // 切り替えの音。どれも、絵が画面を覆う・真ん中を通る瞬間に音の山が来るように作ってある（ScreenCuts の時刻。docs/18 4.22）。スカイダイブは、
            // タイトルの決定の音（UiTitleStart）がその役をするので鳴らさない。
            if (kind == TransitionKind.SlantCascade)
            {
                UiSounds.Find().Play(_dir > 0 ? SoundId.UiCascade : SoundId.UiCascadeBack);
            }
            else if (kind != TransitionKind.SkyDive)
            {
                UiSounds.Find().Play(_dir > 0 ? SoundId.UiWhoosh : SoundId.UiWhooshBack);
            }
            MenuOption decided = origin != null ? origin.GetComponent<MenuOption>() : null;
            if (decided != null)
            {
                decided.Punch();
            }
            _accent = accent ?? (decided != null ? decided.Accent : BandCyan);
            _origin = decided != null && decided.Plate != null ? decided.Plate.rectTransform : origin;
            _dive = null;
            _divePanel = null;
            _time = 0f;

            _before.Clear();
            CollectActive(_before);
            foreach (RectTransform root in _before)
            {
                _outgoing.Add(MakeGhost(root));
            }

            _inSwap = true;
            try
            {
                swap?.Invoke();
            }
            finally
            {
                _inSwap = false;
            }

            var after = new List<RectTransform>();
            CollectActive(after);
            for (int i = _outgoing.Count - 1; i >= 0; i--)
            {
                // 入れ替えの後も出ている画面（同じ画面を出し直した、ずっと出ている物）は動かさない。
                if (after.Contains(_outgoing[i].Source))
                {
                    DestroyGhost(_outgoing[i]);
                    _outgoing.RemoveAt(i);
                }
            }
            foreach (RectTransform root in after)
            {
                if (!_before.Contains(root))
                {
                    Hide(root);
                }
            }
            _t0 = Time.unscaledTime;
            _startFrame = Time.frameCount;
            _running = true;
            _incomingPending = true;
            _skip = false;
            BuildOutgoing();
            _anyButton = InputSystem.onAnyButtonPress.Call(_ => _skip = true);
            Step(0f);
        }

        /// <summary>
        /// 演出の進みを t 秒の所に合わせて止める（途中のコマの画像を撮るテスト用。進める向きにだけ使う。出てくる画面の写しがまだなら
        /// 作る。Complete で終える）。
        /// </summary>
        public void SeekForTest(float t)
        {
            if (!_running)
            {
                return;
            }
            _frozen = true;
            _t0 = Time.unscaledTime - t;
            if (_incomingPending && t > 0.02f)
            {
                _incomingPending = false;
                BuildIncoming();
            }
            Step(t);
        }

        /// <summary>演出を最後まで飛ばして終える（途中に押されたとき、次の演出を始めるとき）。</summary>
        public void Complete()
        {
            if (!_running)
            {
                return;
            }
            _incomingPending = false;
            Step(float.MaxValue);
            Finish();
        }

        private void Update()
        {
            if (!_running)
            {
                return;
            }
            if (_skip)
            {
                Complete();
                return;
            }
            if (_frozen)
            {
                return;
            }
            float t = Time.unscaledTime - _t0;
            if (_incomingPending && Time.frameCount >= _startFrame + 2)
            {
                // 出てくる画面は、最初の項目を選ぶなどの用意が済んでから写す（入れ替えの 2 フレーム後）。
                _incomingPending = false;
                BuildIncoming();
            }
            if (_incomingPending && t > _holdAt)
            {
                // コマが遅いときは、覆う直前で待つ（次の画面がないまま、前の画面を消さない）。
                _t0 += t - _holdAt;
                t = _holdAt;
            }
            Step(t);
            if (!_incomingPending && t >= EndTime())
            {
                Finish();
            }
        }

        // ---- 演出の組み立て -----------------------------------------------------------------------------------------------

        // 形（ScreenCuts）を描く部品の、画面の高さを 1080 としたときの座標に直す。
        private Vector2 ToShape(Vector2 local) => (local - _screens.rect.center) * (ShapeGraphic.Height / _screens.rect.height);

        // 演出の形を、いちばん手前に重ねる。
        private ShapeCanvas AddShape(string name, float seconds, Action<ShapeBrush, float> painter)
        {
            ShapeCanvas canvas = ShapeCanvas.Create(_layer, name, painter);
            _temps.Add(canvas.gameObject);
            AddTrack(0f, seconds, false, _ => canvas.Repaint());
            AddCue(seconds, () => canvas.Painter = null);
            return canvas;
        }

        private void BuildOutgoing()
        {
            bool flash = AccessibilitySettings.Current.Flash01 > 0.5f;
            switch (LastKind)
            {
                case TransitionKind.SkyDive:
                {
                    // ロゴのアンカーへ寄りながら、アンカーの菱形が画面いっぱいに広がる。背景のステージはズームしない（突進した後に
                    // メインメニューで元の距離へ戻るのが不自然。2026-11-18 の要望）。
                    Vector2 anchor = Vector2.zero;
                    foreach (Ghost ghost in _outgoing)
                    {
                        TitleLogo logo = ghost.Root.GetComponentInChildren<TitleLogo>();
                        if (logo != null)
                        {
                            anchor = logo.AnchorIn(_screens);
                        }
                    }
                    foreach (Ghost ghost in _outgoing)
                    {
                        Ghost g = ghost;
                        Vector2 at = anchor - _screens.rect.center;
                        AddTrack(0f, DiveCut.Covered, false, p =>
                        {
                            float scale = 1f + 0.5f * UiEase.InCubic(p);
                            g.Root.localScale = Vector3.one * scale;
                            g.Root.anchoredPosition = at * (1f - scale);
                        });
                    }
                    var cut = new DiveCut();
                    Vector2 from = ToShape(anchor);
                    _dive = AddShape("Dive", DiveCut.Handover, (brush, width) =>
                    {
                        float t = _time;
                        if (t < DiveCut.Covered)
                        {
                            cut.PaintGrow(brush, width, t, from);
                            return;
                        }
                        MainMenuPanel panel = _divePanel;
                        if (panel == null)
                        {
                            return;
                        }
                        panel.EdgesIn(_screens, out float band, out float edge);
                        cut.PaintSheet(brush, width, t, ToShape(new Vector2(band, 0f)).x, ToShape(new Vector2(edge, 0f)).x, panel.BandColor);
                    });
                    _holdAt = DiveCut.Covered - 0.01f;
                    AddCue(DiveCut.Covered, DestroyOutgoing);
                    break;
                }
                case TransitionKind.SlantCascade:
                {
                    // 決めた札が、その場所から伸びて画面を覆う。前の画面は動かさずに、覆われてから消す。
                    var cut = new CascadeCut();
                    float half = _screens.rect.width / _screens.rect.height * ShapeGraphic.Height * 0.5f;
                    var plate = new Rect(_dir * (half + 200f), -36f, 0f, 72f);
                    if (_origin != null)
                    {
                        Rect r = _origin.rect;
                        Vector2 min = ToShape(_screens.InverseTransformPoint(_origin.TransformPoint(new Vector3(r.xMin, r.yMin))));
                        Vector2 max = ToShape(_screens.InverseTransformPoint(_origin.TransformPoint(new Vector3(r.xMax, r.yMax))));
                        plate = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                    }
                    AddShape("Cascade", CascadeCut.Seconds, (brush, width) => cut.Paint(brush, width, _time, plate, _dir, _label, _accent, flash));
                    _holdAt = CascadeCut.Covered;
                    AddCue(CascadeCut.Covered, DestroyOutgoing);
                    break;
                }
                default:
                {
                    // 斜めの帯の縁で、前の画面と次の画面を分ける（前の画面は、縁の手前だけに見えるマスクの中へ入れる）。
                    foreach (Ghost ghost in _outgoing)
                    {
                        Mask(ghost, true);
                        int moving = 0;
                        foreach (Part part in ghost.Parts)
                        {
                            Part q = part;
                            if (q.Backdrop)
                            {
                                continue;
                            }
                            AddTrack(moving++ * 0.008f, 0.26f, false, p => Pose(q, new Vector2(-_dir * 260f * UiEase.InCubic(p), 0f), Vector2.one, 1f));
                        }
                    }
                    var cut = new GustCut();
                    AddShape("Gust", GustCut.Seconds, (brush, width) => cut.Paint(brush, width, _time, _dir, _accent));
                    _holdAt = 0.05f;
                    AddCue(GustCut.Seconds, DestroyOutgoing);
                    break;
                }
            }
        }

        private void BuildIncoming()
        {
            var after = new List<RectTransform>();
            CollectActive(after);
            foreach (RectTransform root in after)
            {
                // 入れ替えの次のフレームに出てきた画面も隠す。
                if (!_before.Contains(root) && _hidden.Find(h => h.Root == root) == null)
                {
                    Hide(root);
                }
            }
            foreach (Hidden hidden in _hidden)
            {
                if (hidden.Root != null && hidden.Root.gameObject.activeInHierarchy)
                {
                    _incoming.Add(MakeGhost(hidden.Root));
                }
            }
            float half = _screens.rect.height * 0.5f;
            float halfWidth = _screens.rect.width * 0.5f;
            foreach (Ghost ghost in _incoming)
            {
                Ghost g = ghost;
                foreach (Part part in g.Parts)
                {
                    part.Live = part.Source != null;
                }
                switch (LastKind)
                {
                    case TransitionKind.SkyDive:
                    {
                        g.Group.alpha = 0f;
                        AddCue(DiveCut.Covered, () => g.Group.alpha = 1f);
                        MainMenuPanel panel = g.Root.GetComponentInChildren<MainMenuPanel>();
                        HeadingSlab slab = g.Root.GetComponentInChildren<HeadingSlab>();
                        if (panel != null && _dive != null)
                        {
                            // 白い紙は、白い背景の手前・項目の札の奥に入れる。
                            _divePanel = panel;
                            RectTransform sheet = _dive.rectTransform;
                            AddCue(DiveCut.Covered, () =>
                            {
                                if (!isActiveAndEnabled)
                                {
                                    // メニューごと片付ける途中（OnDisable）では、親を変えられない。写しはこの後すぐ消える。
                                    return;
                                }
                                int index = 0;
                                foreach (Part part in g.Parts)
                                {
                                    if (part.Backdrop && part.Rect != null && (slab == null || part.Rect != slab.rectTransform))
                                    {
                                        index = Mathf.Max(index, part.Rect.GetSiblingIndex() + 1);
                                    }
                                }
                                sheet.SetParent(g.Root, false);
                                sheet.SetSiblingIndex(index);
                            });
                        }
                        int j = 0;
                        foreach (Part part in g.Parts)
                        {
                            if (part.Backdrop)
                            {
                                continue;
                            }
                            float start = DiveCut.Covered + 0.03f + j++ * 0.022f;
                            Vector2 from = OutsideOf(part, halfWidth, half);
                            Enter(part, start, 0.42f, from);
                            if (slab != null && slab.Title != null && part.Rect == slab.Title.rectTransform)
                            {
                                // 見出しの面は、見出しの文字と一緒に入る（白い字だけが白い紙の上に出ない）。
                                Enter(g.Parts.Find(p => p.Rect == slab.rectTransform), start, 0.42f, from);
                            }
                        }
                        break;
                    }
                    case TransitionKind.SlantCascade:
                    {
                        g.Group.alpha = 0f;
                        AddCue(CascadeCut.Covered, () => g.Group.alpha = 1f);
                        const float open = CascadeCut.Opens + 0.08f;
                        bool cascade = g.Parts.Exists(part => part.Tile);
                        int corner = 0;
                        int j = 0;
                        foreach (Part part in g.Parts)
                        {
                            Part q = part;
                            if (q.Backdrop)
                            {
                                continue;
                            }
                            if (!cascade)
                            {
                                Enter(q, open + j++ * 0.02f, 0.4f, OutsideOf(q, halfWidth, half) * 0.6f);
                            }
                            else if (q.Tile)
                            {
                                // アイコン: 上から順に、横にめくれて並ぶ。
                                AddTrack(open + (half - q.Center.y) * 0.00032f, 0.36f, true, p => Pose(q, new Vector2(0f, -30f * (1f - UiEase.Glide(p))),
                                    new Vector2(Mathf.Max(0.001f, UiEase.OutBack(p, 1.3f)), 1f), p > 0f ? 1f : 0f));
                            }
                            else if (Mathf.Abs(q.Center.x) > halfWidth * 0.6f && Mathf.Abs(q.Center.y) > half * 0.6f)
                            {
                                // 四隅の札: 画面の外から勢いよくはまる。
                                Enter(q, open + 0.02f + corner++ * 0.05f, 0.44f, new Vector2(Mathf.Sign(q.Center.x) * 520f, 0f));
                            }
                            else if (q.Center.y > half * 0.7f)
                            {
                                // 見出し: 上から下りてくる。
                                Enter(q, open, 0.4f, new Vector2(0f, 200f));
                            }
                            else
                            {
                                Enter(q, open + 0.05f + j++ * 0.02f, 0.42f, OutsideOf(q, halfWidth, half) * 0.5f);
                            }
                        }
                        break;
                    }
                    default:
                    {
                        Mask(g, false);
                        int j = 0;
                        foreach (Part part in g.Parts)
                        {
                            if (!part.Backdrop)
                            {
                                Enter(part, 0.06f + j++ * 0.014f, 0.4f, new Vector2(_dir * 340f, 0f));
                            }
                        }
                        break;
                    }
                }
            }
        }

        // 札が from ずれた所から、出だしを速く、長く減速して入る（薄くはしない。始まるまでは見せない）。
        private void Enter(Part part, float start, float seconds, Vector2 from)
        {
            AddTrack(start, seconds, true, p => Pose(part, from * (1f - UiEase.Glide(p)), Vector2.one, p > 0f ? 1f : 0f));
        }

        // 札がすっかり画面の外へ出る、いちばん近い向きのずれ（左右。いちばん下の案内は下から）。
        private static Vector2 OutsideOf(Part part, float halfWidth, float half)
        {
            if (part.Center.y < -half * 0.86f)
            {
                return new Vector2(0f, -110f);
            }
            float side = part.Center.x < 0f ? -1f : 1f;
            return new Vector2(side * (halfWidth - Mathf.Abs(part.Center.x) + part.HalfWidth + 60f), 0f);
        }

        // 写しを、斜めの縁の片側だけが見えるマスクの中へ入れる（leaving なら、縁がまだ通っていない側）。
        private void Mask(Ghost ghost, bool leaving)
        {
            int index = ghost.Root.GetSiblingIndex();
            ShapeCanvas mask = ShapeCanvas.Create(_screens, leaving ? "Leaving" : "Arriving", (brush, width) =>
            {
                float x = GustCut.Front(width, _time, _dir);
                float side = leaving ? -_dir : _dir;
                float far = side * (width + ScreenCuts.Reach * 2f + 400f);
                const float y = 560f;
                const float r = y * ScreenCuts.Slant;
                brush.Quad(new Vector2(x - r, -y), new Vector2(far - r, -y), new Vector2(far + r, y), new Vector2(x + r, y), Color.white);
            });
            mask.rectTransform.SetSiblingIndex(index);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _temps.Add(mask.gameObject);
            ghost.Root.SetParent(mask.transform, false);
            Stretch(ghost.Root);
            AddTrack(0f, GustCut.Seconds, false, _ => mask.Repaint());
        }

        // ---- 時間の進み ----------------------------------------------------------------------------------------------------

        private void Step(float t)
        {
            _time = t;
            for (int i = 0; i < _cues.Count; i++)
            {
                Cue cue = _cues[i];
                if (!cue.Fired && t >= cue.Time)
                {
                    cue.Fired = true;
                    cue.Action();
                }
            }
            foreach (Track track in _tracks)
            {
                // 終わった動きは、最後の形を 1 回当てたらもう触らない（写しを消した後に、消した物を動かさないように）。
                if (track.Done || (t < track.Start && !track.Hold))
                {
                    continue;
                }
                float p = track.Duration <= 0f ? 1f : UiEase.Clamp01((t - track.Start) / track.Duration);
                track.Apply(p);
                if (p >= 1f)
                {
                    track.Done = true;
                }
            }
            foreach (Ghost ghost in _incoming)
            {
                Follow(ghost);
            }
        }

        // 出てくる画面の写しを、動いている本物に合わせる（札は今の演出の形のまま、本物の動いた分・濃さ・色・演出の状態を当てる）。
        private static void Follow(Ghost ghost)
        {
            foreach (Part part in ghost.Parts)
            {
                if (part.Live && part.Posed)
                {
                    Pose(part, part.LastOffset, part.LastScale, part.LastAlpha);
                }
            }
            foreach (Mirror mirror in ghost.Mirrors)
            {
                if (mirror.Source != null && mirror.Copy != null)
                {
                    bool active = mirror.Source.gameObject.activeSelf;
                    if (mirror.Copy.gameObject.activeSelf != active)
                    {
                        mirror.Copy.gameObject.SetActive(active);
                    }
                    if (!active)
                    {
                        continue;
                    }
                    FollowTransform(mirror);
                }
                FollowGraphic(mirror.SourceGraphic, mirror.CopyGraphic);
            }
        }

        private static void FollowTransform(Mirror mirror)
        {
            if (mirror.Copy.anchoredPosition != mirror.Source.anchoredPosition)
            {
                mirror.Copy.anchoredPosition = mirror.Source.anchoredPosition;
            }
            if (mirror.Copy.sizeDelta != mirror.Source.sizeDelta)
            {
                mirror.Copy.sizeDelta = mirror.Source.sizeDelta;
            }
            if (mirror.Copy.localScale != mirror.Source.localScale)
            {
                mirror.Copy.localScale = mirror.Source.localScale;
            }
            if (mirror.Copy.localRotation != mirror.Source.localRotation)
            {
                mirror.Copy.localRotation = mirror.Source.localRotation;
            }
            if (mirror.SourceGroup != null && mirror.CopyGroup != null && mirror.CopyGroup.alpha != mirror.SourceGroup.alpha)
            {
                mirror.CopyGroup.alpha = mirror.SourceGroup.alpha;
            }
        }

        private static void FollowGraphic(Graphic source, Graphic copy)
        {
            if (source == null || copy == null)
            {
                return;
            }
            if (copy.enabled != source.enabled)
            {
                copy.enabled = source.enabled;
            }
            switch (source)
            {
                case SlantedPlate plate:
                    ((SlantedPlate)copy).CopyEffects(plate);
                    break;
                case MenuIcon icon:
                    ((MenuIcon)copy).Selected = icon.Selected;
                    copy.color = icon.color;
                    break;
                case MainMenuPanel panel:
                    ((MainMenuPanel)copy).CopyState(panel);
                    break;
                case HeadingSlab slab:
                    ((HeadingSlab)copy).CopyState(slab);
                    break;
                case WireCursor cursor:
                    ((WireCursor)copy).CopyState(cursor);
                    break;
                case ChevronMarks marks:
                    ((ChevronMarks)copy).CopyState(marks);
                    break;
                case CastWall wall:
                    ((CastWall)copy).CopyState(wall);
                    break;
                case Text text:
                    var copyText = (Text)copy;
                    // 文字の演出（W1 の濃さ・W16 の説明の濃さ・W2 のはね。2026-11-08）。
                    float alpha = text.canvasRenderer.GetAlpha();
                    if (!Mathf.Approximately(copyText.canvasRenderer.GetAlpha(), alpha))
                    {
                        copyText.canvasRenderer.SetAlpha(alpha);
                    }
                    LetterRise rise = text.GetComponent<LetterRise>();
                    if (rise != null)
                    {
                        LetterRise copyRise = copyText.GetComponent<LetterRise>();
                        if (copyRise != null)
                        {
                            copyRise.CopyState(rise);
                        }
                    }
                    if (copyText.text != text.text)
                    {
                        copyText.text = text.text;
                    }
                    if (copyText.color != text.color)
                    {
                        copyText.color = text.color;
                    }
                    break;
                case RawImage image:
                    var copyImage = (RawImage)copy;
                    if (copyImage.texture != image.texture)
                    {
                        copyImage.texture = image.texture;
                    }
                    if (copyImage.color != image.color)
                    {
                        copyImage.color = image.color;
                    }
                    break;
                default:
                    if (copy.color != source.color)
                    {
                        copy.color = source.color;
                    }
                    break;
            }
        }

        private float EndTime()
        {
            float end = 0f;
            foreach (Track track in _tracks)
            {
                end = Mathf.Max(end, track.Start + track.Duration);
            }
            foreach (Cue cue in _cues)
            {
                end = Mathf.Max(end, cue.Time);
            }
            return end;
        }

        private void AddTrack(float start, float duration, bool hold, Action<float> apply)
        {
            _tracks.Add(new Track { Start = start, Duration = duration, Hold = hold, Apply = apply });
        }

        private void AddCue(float time, Action action)
        {
            _cues.Add(new Cue { Time = time, Action = action });
        }

        private void Finish()
        {
            DestroyOutgoing();
            foreach (Ghost ghost in _incoming)
            {
                DestroyGhost(ghost);
            }
            _incoming.Clear();
            foreach (GameObject temp in _temps)
            {
                if (temp != null)
                {
                    Destroy(temp);
                }
            }
            _temps.Clear();
            foreach (Hidden hidden in _hidden)
            {
                Reveal(hidden);
            }
            _hidden.Clear();
            _tracks.Clear();
            _cues.Clear();
            _anyButton?.Dispose();
            _anyButton = null;
            _running = false;
            _frozen = false;
        }

        // ---- 写し ----------------------------------------------------------------------------------------------------------

        // 画面（root）の写し: 操作に反応する部品と画面の仕組みを外し、絵と文字と並べ方だけを残す。この部品の直前に置く。
        private Ghost MakeGhost(RectTransform source)
        {
            GameObject copy = Instantiate(source.gameObject, _workshop, false);
            copy.name = source.name + " (Transition)";
            Strip(copy);
            var root = (RectTransform)copy.transform;
            root.SetParent(_screens, false);
            root.SetSiblingIndex(_layer.GetSiblingIndex());
            CanvasGroup group = copy.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = copy.AddComponent<CanvasGroup>();
            }
            // 無効のまま写った部品では濃さが効かない（白い背景が不透明のまま残る。2026-11-16 の指摘）。
            group.enabled = true;
            group.alpha = 1f;
            group.interactable = false;
            group.blocksRaycasts = false;
            var ghost = new Ghost { Source = source, Root = root, Group = group };
            float screenArea = Mathf.Max(1f, _screens.rect.width * _screens.rect.height);
            CollectParts(root, source, ghost.Parts, false, screenArea);
            foreach (Part part in ghost.Parts)
            {
                AddMirrors(ghost, part.Source, part.Rect);
            }
            ghost.Parts.Sort((a, b) =>
            {
                int rowA = Mathf.RoundToInt(-a.Center.y / 30f);
                int rowB = Mathf.RoundToInt(-b.Center.y / 30f);
                return rowA != rowB ? rowA.CompareTo(rowB) : a.Center.x.CompareTo(b.Center.x);
            });
            return ghost;
        }

        private void CollectParts(RectTransform node, RectTransform sourceNode, List<Part> parts, bool tiles, float screenArea)
        {
            for (int i = 0; i < node.childCount; i++)
            {
                if (!(node.GetChild(i) is RectTransform child) || !child.gameObject.activeSelf)
                {
                    continue;
                }
                // 写しは本物と同じ並び（写した直後）。同じ順の子が元の本物。
                RectTransform sourceChild = sourceNode != null && i < sourceNode.childCount ? sourceNode.GetChild(i) as RectTransform : null;
                if (child.GetComponent<TransitionGroup>() != null)
                {
                    CollectParts(child, sourceChild, parts, true, screenArea);
                    continue;
                }
                CanvasGroup group = child.GetComponent<CanvasGroup>();
                if (group == null)
                {
                    group = child.gameObject.AddComponent<CanvasGroup>();
                }
                Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_screens, child);
                parts.Add(new Part
                {
                    Rect = child,
                    Group = group,
                    Home = child.anchoredPosition,
                    Scale = child.localScale,
                    BaseAlpha = group.alpha,
                    Center = bounds.center,
                    HalfWidth = bounds.extents.x,
                    Tile = tiles,
                    Backdrop = !tiles && bounds.size.x * bounds.size.y >= screenArea * BackdropArea,
                    Source = sourceChild,
                    SourceHome = sourceChild != null ? sourceChild.anchoredPosition : Vector2.zero,
                    SourceGroup = sourceChild != null ? sourceChild.GetComponent<CanvasGroup>() : null,
                });
            }
        }

        // 札（part）の中の物を、元の本物と組にする（同じ並びの子どうし）。
        private static void AddMirrors(Ghost ghost, RectTransform source, RectTransform copy)
        {
            if (source == null || copy == null)
            {
                return;
            }
            Graphic sourceGraphic = source.GetComponent<Graphic>();
            Graphic copyGraphic = copy.GetComponent<Graphic>();
            if (sourceGraphic != null && copyGraphic != null && sourceGraphic.GetType() == copyGraphic.GetType())
            {
                // 札そのもの（part の根）は位置と濃さを Pose が決めるので、絵と演出の状態だけを合わせる。
                ghost.Mirrors.Add(new Mirror { SourceGraphic = sourceGraphic, CopyGraphic = copyGraphic });
            }
            AddDescendants(ghost, source, copy);
        }

        // 中の物を、同じ並びの子どうしで組にする（孫より下も）。
        private static void AddDescendants(Ghost ghost, RectTransform source, RectTransform copy)
        {
            int count = Mathf.Min(source.childCount, copy.childCount);
            for (int i = 0; i < count; i++)
            {
                if (!(source.GetChild(i) is RectTransform s) || !(copy.GetChild(i) is RectTransform c))
                {
                    continue;
                }
                Graphic sg = s.GetComponent<Graphic>();
                Graphic cg = c.GetComponent<Graphic>();
                bool sameGraphic = sg != null && cg != null && sg.GetType() == cg.GetType();
                ghost.Mirrors.Add(new Mirror
                {
                    Source = s,
                    Copy = c,
                    SourceGroup = s.GetComponent<CanvasGroup>(),
                    CopyGroup = c.GetComponent<CanvasGroup>(),
                    SourceGraphic = sameGraphic ? sg : null,
                    CopyGraphic = sameGraphic ? cg : null,
                });
                AddDescendants(ghost, s, c);
            }
        }

        // 札を、置き場所から offset だけずらし、scale 倍・alpha 倍にする。出てくる画面の写しは、本物の今の位置のずれ（選んで右へ出る・
        // ほかを選んで下がる）と大きさ・濃さを元にする（2026-11-08）。
        private static void Pose(Part part, Vector2 offset, Vector2 scale, float alpha)
        {
            if (part.Rect == null)
            {
                return;
            }
            part.Posed = true;
            part.LastOffset = offset;
            part.LastScale = scale;
            part.LastAlpha = alpha;
            Vector2 live = Vector2.zero;
            Vector3 baseScale = part.Scale;
            float baseAlpha = part.BaseAlpha;
            if (part.Live && part.Source != null)
            {
                live = part.Source.anchoredPosition - part.SourceHome;
                baseScale = part.Source.localScale;
                if (part.SourceGroup != null)
                {
                    baseAlpha = part.SourceGroup.alpha;
                }
            }
            part.Rect.anchoredPosition = part.Home + live + offset;
            part.Rect.localScale = new Vector3(baseScale.x * scale.x, baseScale.y * scale.y, baseScale.z);
            part.Group.alpha = baseAlpha * alpha;
        }

        // 写しから外す部品（画面の仕組み・操作に反応する部品）。残すのは絵・文字・マスク・並べ方と、この演出の印だけ。
        private static void Strip(GameObject root)
        {
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
            {
                Component[] components = node.GetComponents<Component>();
                // 後から足した部品ほど、先に足した部品に頼っている（RequireComponent）ので、後ろから外す。
                for (int i = components.Length - 1; i >= 0; i--)
                {
                    if (components[i] is WireCursor cursor)
                    {
                        cursor.Detach();
                    }
                    else if (components[i] is MonoBehaviour behaviour && !Keep(behaviour))
                    {
                        DestroyImmediate(behaviour);
                    }
                }
            }
        }

        private static bool Keep(MonoBehaviour behaviour)
        {
            if (behaviour is Selectable || behaviour is ScrollRect)
            {
                return false;
            }
            return behaviour is Graphic || behaviour is Mask || behaviour is RectMask2D || behaviour is BaseMeshEffect
                || behaviour is ILayoutElement || behaviour is ILayoutController || behaviour is TransitionGroup;
        }

        private void DestroyOutgoing()
        {
            foreach (Ghost ghost in _outgoing)
            {
                DestroyGhost(ghost);
            }
            _outgoing.Clear();
        }

        private static void DestroyGhost(Ghost ghost)
        {
            if (ghost.Root != null)
            {
                ghost.Root.gameObject.SetActive(false);
                Destroy(ghost.Root.gameObject);
            }
        }

        // ---- 本物の画面 ----------------------------------------------------------------------------------------------------

        private void CollectActive(List<RectTransform> roots)
        {
            for (int i = 0; i < _screens.childCount; i++)
            {
                if (!(_screens.GetChild(i) is RectTransform child) || !child.gameObject.activeSelf || child == _layer)
                {
                    continue;
                }
                // クリックの火花の層は画面ではない（ずっと出ている）。
                if (IsGhost(child) || _temps.Contains(child.gameObject) || Array.IndexOf(_ignore, child.gameObject) >= 0 || child.GetComponent<ClickSparks>() != null)
                {
                    continue;
                }
                roots.Add(child);
            }
        }

        private bool IsGhost(RectTransform root)
        {
            return _outgoing.Exists(g => g.Root == root) || _incoming.Exists(g => g.Root == root);
        }

        // 見た目だけ透明にする（操作はそのまま受け付ける）。
        private void Hide(RectTransform root)
        {
            CanvasGroup group = root.GetComponent<CanvasGroup>();
            bool added = false;
            if (group == null)
            {
                group = root.gameObject.AddComponent<CanvasGroup>();
                added = true;
            }
            group.alpha = 0f;
            _hidden.Add(new Hidden { Root = root, Group = group, Added = added });
        }

        private static void Reveal(Hidden hidden)
        {
            if (hidden.Group == null)
            {
                return;
            }
            hidden.Group.alpha = 1f;
            if (hidden.Added)
            {
                // すぐに消す。Destroy（フレームの終わりに消す）だと、消すまでの間その部品は無効になり、同じフレームに次の切り替えが始まると
                // （前の切り替えの途中で戻った）、写しにも無効のまま写って濃さが効かなかった（ネットワーク対戦の画面を開いてすぐ戻ると、
                // 白い背景がフェードアウトせずに残る。2026-11-16 の指摘）。隠し直すときも、無効の部品の濃さを 0 にしてしまっていた。
                DestroyImmediate(hidden.Group);
            }
        }

        // ---- 演出の部品 ----------------------------------------------------------------------------------------------------

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
