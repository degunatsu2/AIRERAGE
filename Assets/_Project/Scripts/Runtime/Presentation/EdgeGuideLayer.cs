using System.Collections.Generic;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using Airerage.Runtime.Audio;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 画面の外にある物の誘導表示（画面の端の矢印と札。絵は GuideBlade）を、まとめて描く（ユーザーの要望、2026-10-14）。
    /// 拠点、100 枚のコイン、撃破ドロップのかたまり、ほかのプレイヤーなど、表示ごとの部品が毎フレームの Update で Add を呼び、
    /// ここが OnGUI でまとめて描く。札が重なるときは、画面の端に沿ってずらす。
    /// 札と矢印は、ほかの試合中の表示と同じ倍率（HudScale）で大きくする。
    /// 毎フレーム、ほかの部品の Update より先に（DefaultExecutionOrder）前のフレームの分を消す。
    /// 知らせたい誘導表示（撃破ドロップのかたまり、拠点の移動。Add の announce）は、出てきたときに軽く目立たせる（ユーザーの要望、2026-10-30）:
    /// 札が少し大きく出て縮み、白く光り、札の周りに縁の色の枠が広がって消える（AppearSeconds）。同じ種類の前のフレームの札と画面の上で近ければ
    /// 同じ札とみなし（かたまりのコインが拾われて少し動いた、カメラが動いた）、出直さない。拠点が移ると札が離れた所に出るので、出直す。
    /// 重要な出来事の札（ホットエリア・拠点の移動・100 枚のコイン・WANTED の人。Add の pulse）は、出てきた後も PulseBeats 拍 ごとに白く光って
    /// 枠が広がる（目につかせるため。ユーザーの要望、2026-11-02）。
    /// 画面の中の物にも札を出せる（Add の onScreen。ホットエリアと 100 枚のコイン）: 物の上に下向きの矢印と札を出す（画面の外のときの札を
    /// そのまま出し続ける形）。
    /// 札の文字は 2 行にもできる（Add の sub と accent。docs/23 T10-17 の U-6）: 上に名前、下に小さく sub（白）と accent（色つき）。
    /// 拠点の札の「BANK」と「42m  →2ND」（拠点までの距離と、今の所持を確定したら何位か）。
    /// 札と矢印は、ほかの表示（タイマー・右上の札・知らせの札・ミニマップ・技の札。<see cref="KeepClear"/> で知らせる）に重ならない所へ、
    /// なめらかによける。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class EdgeGuideLayer : MonoBehaviour
    {
        [Tooltip("位置を画面に写すカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("矢印を置く、画面の端からの距離（ピクセル）")]
        [SerializeField] private float _edgeMargin = 56f;
        [SerializeField] private int _plateWidth = 180;
        [SerializeField] private int _plateHeight = 48;
        [SerializeField] private float _arrowSize = 40f;
        [Tooltip("札どうしの間（ピクセル）")]
        [SerializeField] private float _gap = 6f;

        /// <summary>出てきたときに目立たせる時間（秒）【仮】。</summary>
        public const float AppearSeconds = 0.6f;

        /// <summary>重要な出来事の札が、出てきた後にくり返し光る間隔（秒）。</summary>
        public const int PulseBeats = 2;

        // 前のフレームの同じ種類の札と同じとみなす、画面の上の距離（ピクセル）。
        private const float SameGuideDistance = 160f;

        // よける場所へ寄る速さ（1 秒あたり。大きいほど速い）。
        private const float ShiftRate = 14f;

        // 1 枚の札の、よける前の矢印の場所と、よけた分（矢印と札）。次のフレームの同じ札へ引き継ぐ。
        private struct Shifted
        {
            public GuideMark Mark;
            public Vector2 Edge;
            public Vector2 Arrow;
            public Vector2 Plate;
        }

        // よける表示の場所（画面の四角と、知らせてきたフレーム）。
        private struct Kept
        {
            public Rect Rect;
            public int Frame;
        }

        private static readonly Dictionary<(int, int), Kept> s_kept = new Dictionary<(int, int), Kept>();
        private static readonly List<Rect> s_huds = new List<Rect>();

        /// <summary>owner の part 番目の表示が、画面の四角 rect に出ている（描く側が毎フレーム知らせる）。誘導表示の札は、ここをよける。</summary>
        public static void KeepClear(Object owner, int part, Rect rect)
        {
            s_kept[(owner.GetInstanceID(), part)] = new Kept { Rect = rect, Frame = Time.frameCount };
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<Entry> _previous = new List<Entry>();
        private readonly List<Rect> _rects = new List<Rect>();
        private readonly List<Vector2> _homes = new List<Vector2>();
        private List<Shifted> _shifts = new List<Shifted>();
        private List<Shifted> _lastShifts = new List<Shifted>();
        private int _laidOut = -1;
        // 札の図形（描く順の番号ごとに取っておき、中身が変わったときだけ描き直す）。
        private readonly List<HudSheet> _sheets = new List<HudSheet>();
        // 頭の上の言葉などが札をよけるための、札の持ち主（種類のない札は、印ごと）。
        private static readonly object[] s_signs = { new object(), new object(), new object(), new object(), new object(), new object(), new object(), new object() };

        // 秒を数える札の、今の残りの秒と、その数字に替わった時刻（種類ごと）。
        private readonly Dictionary<string, Counted> _counted = new Dictionary<string, Counted>();

        private struct Counted
        {
            public int Seconds;
            public float At;
        }

        private struct Entry
        {
            // 矢印の場所と、ほかの表示をよける前の場所（前のフレームの同じ札を見つけるのに使う）。
            public Vector2 Edge;
            public Vector2 From;
            public float Angle;
            // 画面の中の物の場所（OnScreen のとき）。
            public Vector2 Target;
            public Color Frame;
            public bool Rainbow;
            public GuideMark Mark;
            public string Text;
            public float Alpha;

            // 出てきたときに目立たせる種類（null なら目立たせない）と、出てきた時刻。
            public string Announce;
            public float AppearedAt;

            // 出てきた後も PulseBeats 拍 ごとに光るか。画面の中の物の上に出した札か。
            public bool Pulse;
            public bool OnScreen;

            // 2 行目（なければ 1 行）。
            public string Sub;
            public string Accent;
            public Color AccentColor;

            // 残りの秒（数えない札は -1）と、その数字に替わった時刻。
            public int Seconds;
            public float SecondsAt;
        }

        /// <summary>このフレームに描く誘導表示の数（テスト用）。</summary>
        public int Count => _entries.Count;

        /// <summary>このフレームに描く誘導表示のうち、出てきたばかりで目立たせているものの数（テスト用）。</summary>
        public int AppearingCount
        {
            get
            {
                int count = 0;
                foreach (Entry entry in _entries)
                {
                    count += Appear(entry) < 1f ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>このフレームに描く誘導表示のうち、くり返し光る札の数と、画面の中の物の上に出した札の数（テスト用）。</summary>
        public int PulsingCount
        {
            get
            {
                int count = 0;
                foreach (Entry entry in _entries)
                {
                    count += entry.Pulse ? 1 : 0;
                }
                return count;
            }
        }

        public int OnScreenCount
        {
            get
            {
                int count = 0;
                foreach (Entry entry in _entries)
                {
                    count += entry.OnScreen ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>このフレームに描く誘導表示の、矢印の場所（GUI の座標。テスト用）。</summary>
        public IEnumerable<Vector2> Arrows
        {
            get
            {
                foreach (Entry entry in _entries)
                {
                    yield return entry.Edge;
                }
            }
        }

        /// <summary>このフレームに描く誘導表示の文字（テスト用）。</summary>
        public IEnumerable<string> Texts
        {
            get
            {
                foreach (Entry entry in _entries)
                {
                    yield return entry.Seconds >= 0 ? $"{entry.Text} {entry.Seconds}" : entry.Text;
                }
            }
        }

        /// <summary>このフレームに描く誘導表示の 2 行目（sub と accent を空白でつないだ文字。1 行の札は空。テスト用）。</summary>
        public IEnumerable<string> Subs
        {
            get
            {
                foreach (Entry entry in _entries)
                {
                    yield return string.IsNullOrEmpty(entry.Accent) ? entry.Sub ?? string.Empty : $"{entry.Sub} {entry.Accent}".Trim();
                }
            }
        }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Camera camera)
        {
            _camera = camera;
        }

        /// <summary>
        /// world が画面の外なら、このフレームに誘導表示（矢印と札。左の frame の色の面に印 mark、右の墨の面に text。rainbow なら虹色）
        /// を出し、true を返す。画面の中なら false（onScreen なら、world から lift（m）だけ上に下向きの矢印と札を出す）。
        /// announce を渡すと、その種類の札が新しく出てきたときに目立たせ、pulse なら出てきた後も PulseBeats 拍 ごとに光らせる。
        /// sub か accent を渡すと、札の文字を 2 行にして、下の行に sub（白）と accent（accentColor）を並べる。
        /// seconds（0 以上）を渡すと、小さい名前の下に、残りの秒を大きく出す（announce も渡す）。
        /// </summary>
        public bool Add(Vector3 world, Color frame, GuideMark mark, string text, float alpha = 1f, bool rainbow = false, string announce = null,
            bool pulse = false, bool onScreen = false, float lift = 0f, string sub = null, string accent = null, Color accentColor = default, int seconds = -1)
        {
            if (_camera == null)
            {
                return false;
            }
            // 札・矢印・余白は、ほかの試合中の表示と同じ倍率で大きくする（HudScale）。
            float scale = HudScale.Factor;
            bool offscreen = ScreenEdgeMarker.Locate(_camera, world, _edgeMargin * scale, out Vector2 edge, out float angle);
            Vector2 target = edge;
            if (!offscreen)
            {
                if (!onScreen)
                {
                    return false;
                }
                // 画面の中: 物の上に、下向きの矢印（その上に札）。
                Vector3 p = _camera.WorldToScreenPoint(world + Vector3.up * lift);
                if (p.z <= 0f)
                {
                    return false;
                }
                edge = new Vector2(p.x, Screen.height - p.y - _arrowSize * scale * 0.5f);
                angle = 90f;
            }
            _entries.Add(new Entry
            {
                Edge = edge, From = edge, Angle = angle, Target = target, Frame = frame, Rainbow = rainbow, Mark = mark, Text = text, Alpha = alpha,
                Announce = announce, AppearedAt = announce != null ? AppearedAt(announce, edge) : float.NegativeInfinity,
                Pulse = pulse && announce != null, OnScreen = !offscreen, Sub = sub, Accent = accent, AccentColor = accentColor,
                Seconds = seconds, SecondsAt = seconds >= 0 ? CountedAt(announce, seconds) : 0f,
            });
            return offscreen;
        }

        // 種類 announce の札の残りの秒が、seconds に替わった時刻。
        private float CountedAt(string announce, int seconds)
        {
            if (!_counted.TryGetValue(announce, out Counted counted) || counted.Seconds != seconds)
            {
                counted = new Counted { Seconds = seconds, At = Time.time };
                _counted[announce] = counted;
            }
            return counted.At;
        }

        // 種類 announce の札が出てきた時刻（前のフレームに、同じ種類の札が近くにあれば、その時刻を引き継ぐ。なければ今）。
        private float AppearedAt(string announce, Vector2 edge)
        {
            int best = -1;
            float bestDistance = SameGuideDistance;
            for (int i = 0; i < _previous.Count; i++)
            {
                if (_previous[i].Announce != announce)
                {
                    continue;
                }
                float distance = Vector2.Distance(_previous[i].From, edge);
                if (distance <= bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }
            if (best < 0)
            {
                return Time.time;
            }
            float appearedAt = _previous[best].AppearedAt;
            // 同じ札を 2 つに引き継がない。
            _previous.RemoveAt(best);
            return appearedAt;
        }

        // 出てきてからの進み（0〜1。目立たせない札と、目立たせ終わった札は 1）。
        private static float Appear(Entry entry)
        {
            return entry.Announce == null ? 1f : Mathf.Clamp01((Time.time - entry.AppearedAt) / AppearSeconds);
        }

        // 白く光って枠が広がる動きの進み（0〜1。光っていなければ 1）。出てきたとき（Appear）と、くり返し光る札は PulseBeats 拍 ごと。
        private static float Flash(Entry entry)
        {
            float appear = Appear(entry);
            if (appear < 1f || !entry.Pulse)
            {
                return appear;
            }
            // 曲の拍に合わせるので、どの札も一緒に光る。出てきたときの光の途中から始まる区切りは飛ばす。
            float cycle = MusicClock.Find().Since(PulseBeats);
            return Time.time - cycle < entry.AppearedAt + AppearSeconds ? 1f : Mathf.Clamp01(cycle / AppearSeconds);
        }

        private void Awake()
        {
            if (_camera == null)
            {
                Debug.LogError($"{name}: カメラが設定されていません", this);
            }
        }

        /// <summary>このフレームの札の置き場所を決める（1 フレームに 1 回だけ。描くときに呼ぶ。テスト用にも）。</summary>
        public void Place()
        {
            if (_laidOut != Time.frameCount)
            {
                _laidOut = Time.frameCount;
                Layout();
            }
        }

        private void Update()
        {
            _previous.Clear();
            _previous.AddRange(_entries);
            _entries.Clear();
        }

        private void OnDestroy()
        {
            foreach (HudSheet sheet in _sheets)
            {
                sheet.Dispose();
            }
            _sheets.Clear();
        }

        private void OnGUI()
        {
            // 試合の始まりの演出の間は出さない（演出の後に、ほかの試合中の表示と一緒にフェードインする。HudFade.Reveal。2026-11-18）。
            if (!HudFade.Revealed)
            {
                return;
            }
            if (_entries.Count == 0)
            {
                return;
            }
            if (!HudCanvas.Painting)
            {
                return;
            }
            Place();
            float beat = 0.94f + 0.2f * MusicClock.Find().Pulse(3.5f);
            for (int i = 0; i < _entries.Count; i++)
            {
                if (!HudFade.ShowsLabelAt(_rects[i].center))
                {
                    // 画面を横切る帯の題に重なる札は、帯が去るまで出さない。
                    continue;
                }
                Draw(i, _entries[i], beat);
            }
        }

        // i 枚目の札と矢印。面と文字は取っておき（虹色の札だけは毎フレーム）、光と広がる枠を重ねる。
        private void Draw(int i, Entry entry, float beat)
        {
            while (_sheets.Count <= i)
            {
                _sheets.Add(new HudSheet());
            }
            Rect rect = _rects[i];
            float scale = rect.height / _plateHeight;
            Color color = entry.Rainbow ? Color.HSVToRGB(Mathf.Repeat(Time.time / 1.6f, 1f), 0.65f, 1f) : entry.Frame;
            float appear = Appear(entry);
            float flash = Flash(entry);
            // 出てきたばかりの札は、少し大きく出て縮む（矢印も）。
            float pop = 1f + 0.35f * (1f - Ease(appear));
            ShapeBrush b = HudCanvas.Begin(entry.Edge);
            GuideBlade.Pointer(b, Vector2.zero, _arrowSize * 0.8f * scale * beat * pop, -entry.Angle, ActParts.Fade(color, entry.Alpha));
            HudCanvas.End();

            Matrix4x4 matrix = GUI.matrix;
            if (appear < 1f)
            {
                GUI.matrix = matrix * HudScale.Around(rect.center, 1f + 0.22f * (1f - Ease(appear / 0.42f)));
            }
            float counted = entry.Seconds >= 0 ? Mathf.Exp(-9f * Mathf.Max(0f, Time.time - entry.SecondsAt)) : 0f;
            HudKey key = new HudKey().Add((int)entry.Mark).Add(entry.Frame).Add(entry.Rainbow ? Time.frameCount : -1).Add(entry.Text).Add(entry.Sub).Add(entry.Accent).Add(entry.AccentColor)
                .Add(entry.Seconds).Add(Mathf.Round(counted * 30f)).Add(entry.Alpha).Add(scale);
            if (HudCanvas.Begin(_sheets[i], key, rect.center, out b))
            {
                b.Scale(scale);
                b.Alpha *= entry.Alpha;
                GuideBlade.Paint(b, entry.Mark, entry.Frame, entry.Rainbow, Time.time);
                WriteText(b, entry, color, counted);
            }
            HudCanvas.End();
            if (flash < 1f)
            {
                // 白く光ってから、本来の札に戻る（くり返しの光は少し弱く）。同時に、縁の色の枠が広がって消える。
                b = HudCanvas.Begin(rect.center);
                b.Scale(scale);
                GuideBlade.Veil(b, new Color(1f, 1f, 1f, (appear < 1f ? 0.75f : 0.55f) * Mathf.Clamp01(1f - flash / 0.5f) * entry.Alpha));
                GuideBlade.Ripple(b, entry.Rainbow ? Color.white : entry.Frame, flash, entry.Alpha);
                HudCanvas.End();
            }
            GUI.matrix = matrix;
        }

        // 札の文字: 1 行の名前か、名前の下に sub（白）と accent（色つき）か、名前の下に残りの秒を大きく（数字が替わるたびに、色が付いて跳ねる）。
        private static void WriteText(ShapeBrush b, Entry entry, Color color, float counted)
        {
            const float room = GuideBlade.TextWidth;
            if (entry.Seconds >= 0)
            {
                HudCanvas.Text(entry.Text, GuideBlade.TextCenter(13f), 8.5f, 9f, 0.5f, Color.Lerp(color, Color.white, 0.55f), room, 0.03f);
                float size = 21f * (1f + 0.3f * counted);
                HudCanvas.Text(HudCanvas.Number(entry.Seconds), GuideBlade.TextCenter(-8f), -8f - size * 0.5f, size, 0.5f, Color.Lerp(Color.white, color, 0.65f * counted));
                return;
            }
            if (string.IsNullOrEmpty(entry.Sub) && string.IsNullOrEmpty(entry.Accent))
            {
                HudCanvas.Text(entry.Text, GuideBlade.TextCenter(0f), -6.5f, 13f, 0.5f, Color.white, room, 0.03f);
                return;
            }
            const float line = 10.5f;
            HudCanvas.Text(entry.Text, GuideBlade.TextCenter(10f), 3.5f, 12.5f, 0.5f, Color.white, room, 0.03f);
            // 順位の前の「→」は、筆の字にないので矢印の印で描く。
            bool arrow = !string.IsNullOrEmpty(entry.Accent) && entry.Accent[0] == '→';
            string rank = arrow ? entry.Accent.Substring(1) : entry.Accent;
            float lead = arrow ? line * 1.25f : 0f;
            float sub = HudCanvas.Width(entry.Sub, line);
            float accent = lead + HudCanvas.Width(rank, line);
            float gap = sub > 0f && accent > 0f ? 7f : 0f;
            float shrink = Mathf.Min(1f, room / Mathf.Max(1f, sub + gap + accent));
            float x = GuideBlade.TextCenter(-11f) - (sub + gap + accent) * 0.5f * shrink;
            HudCanvas.Text(entry.Sub, x, -16.5f, line * shrink, 0f, Color.white);
            if (arrow)
            {
                HudGlyphs.Arrow(b, x + (sub + gap + lead * 0.42f) * shrink, -11.2f, line * shrink * 1.1f, entry.AccentColor);
            }
            HudCanvas.Text(rank, x + (sub + gap + lead) * shrink, -16.5f, line * shrink, 0f, entry.AccentColor);
        }

        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        /// <summary>
        /// 矢印（真ん中が edge）と札 rect を、いつも出ている表示 huds からよける。画面の外の物の札は、矢印ごと、上の表示なら下へ・下の表示なら上へ
        /// ずらす。画面の中の物の札（onScreen）は、矢印を物の上に残したまま、札だけを矢印の横へ移す。物（target）が表示の後ろに隠れていたら、
        /// 矢印ごと、その表示の外（画面の真ん中の側の横か縦の、近いほう）へ出し、物の方を指す向き（angle）にする。
        /// </summary>
        public static void Avoid(List<Rect> huds, Vector2 screen, bool onScreen, Vector2 target, float arrow, float gap, ref Vector2 edge, ref float angle, ref Rect rect)
        {
            if (onScreen && TryFindCover(huds, target, gap, out Rect cover))
            {
                bool left = cover.center.x > screen.x * 0.5f;
                bool below = cover.center.y < screen.y * 0.5f;
                float across = left ? target.x - cover.xMin : cover.xMax - target.x;
                float along = below ? cover.yMax - target.y : target.y - cover.yMin;
                float reach = gap + arrow * 0.5f;
                if (across < along)
                {
                    angle = left ? 0f : 180f;
                    edge = new Vector2(left ? cover.xMin - reach : cover.xMax + reach, target.y);
                    rect.x = left ? edge.x - reach - rect.width : edge.x + reach;
                    rect.y = Mathf.Clamp(edge.y - rect.height * 0.5f, gap, screen.y - gap - rect.height);
                }
                else
                {
                    angle = below ? -90f : 90f;
                    edge = new Vector2(target.x, below ? cover.yMax + reach : cover.yMin - reach);
                    rect.x = Mathf.Clamp(edge.x - rect.width * 0.5f, gap, screen.x - gap - rect.width);
                    rect.y = below ? edge.y + reach : edge.y - reach - rect.height;
                }
                onScreen = false;
            }
            // 画面の上の端に近い物は、上に札を置く所がない。矢印に重ねずに、横へ出す。
            bool aside = onScreen && rect.Overlaps(new Rect(edge.x - arrow * 0.5f, edge.y - arrow * 0.5f, arrow, arrow));
            if (aside)
            {
                PlaceAside(screen, arrow, gap, edge, ref rect);
            }
            // 右上の札は 1 人 1 枚なので、下の札へ順によけていく。
            for (int pass = 0; pass <= huds.Count; pass++)
            {
                bool moved = false;
                foreach (Rect hud in huds)
                {
                    bool upper = hud.center.y < screen.y * 0.5f;
                    if (onScreen)
                    {
                        if (!rect.Overlaps(hud))
                        {
                            continue;
                        }
                        if (!aside)
                        {
                            aside = true;
                            PlaceAside(screen, arrow, gap, edge, ref rect);
                        }
                        // 横に出しても重なるなら、縦へ。横へは 1 回だけ（積まれた札の間で、行ったり来たりしない）。
                        if (rect.Overlaps(hud))
                        {
                            rect.y = upper ? hud.yMax + gap : hud.yMin - gap - rect.height;
                        }
                        moved = true;
                        continue;
                    }
                    var mark = new Rect(edge.x - arrow * 0.5f, edge.y - arrow * 0.5f, arrow, arrow);
                    if (!rect.Overlaps(hud) && !mark.Overlaps(hud))
                    {
                        continue;
                    }
                    float shift = upper ? hud.yMax + gap - Mathf.Min(mark.yMin, rect.yMin) : hud.yMin - gap - Mathf.Max(mark.yMax, rect.yMax);
                    edge.y += shift;
                    rect.y += shift;
                    moved = true;
                }
                if (!moved)
                {
                    return;
                }
            }
        }

        // 札を矢印の横に置く。画面の真ん中から見て、外へ出にくい側（右半分の物なら左）。真ん中の物は右。
        private static void PlaceAside(Vector2 screen, float arrow, float gap, Vector2 edge, ref Rect rect)
        {
            bool right = edge.x <= screen.x * 0.5f + 1f;
            rect.x = right ? edge.x + arrow * 0.5f + gap : edge.x - arrow * 0.5f - gap - rect.width;
            rect.y = Mathf.Max(gap, edge.y - rect.height * 0.5f);
        }

        // target を隠している表示があれば true と、その範囲。すぐ隣に並ぶ表示（1 人 1 枚の右上の札など）は、ひと続きのかたまりとみなす。
        private static bool TryFindCover(List<Rect> huds, Vector2 target, float gap, out Rect cover)
        {
            cover = default;
            bool found = false;
            foreach (Rect hud in huds)
            {
                if (new Rect(hud.x - gap, hud.y - gap, hud.width + gap * 2f, hud.height + gap * 2f).Contains(target))
                {
                    cover = hud;
                    found = true;
                    break;
                }
            }
            for (int pass = 0; found && pass < huds.Count; pass++)
            {
                Rect before = cover;
                var near = new Rect(cover.x, cover.y - gap * 2f, cover.width, cover.height + gap * 4f);
                foreach (Rect hud in huds)
                {
                    // 縦に並ぶ、幅の近い物だけ（知らせの札やタイマーまでは含めない）。
                    if (hud.Overlaps(near) && Mathf.Abs(hud.center.x - cover.center.x) < cover.width * 0.25f)
                    {
                        cover = Rect.MinMaxRect(Mathf.Min(cover.xMin, hud.xMin), Mathf.Min(cover.yMin, hud.yMin), Mathf.Max(cover.xMax, hud.xMax), Mathf.Max(cover.yMax, hud.yMax));
                    }
                }
                if (cover == before)
                {
                    break;
                }
            }
            return found;
        }

        // 札を矢印の内側に置き、重なるものは画面の端に沿ってずらす（左右の端なら上下へ、上下の端なら左右へ）。
        private void Layout()
        {
            float scale = HudScale.Factor;
            var size = new Vector2(_plateWidth, _plateHeight) * scale;
            float arrowSize = _arrowSize * scale;
            float spacing = _gap * scale;
            float margin = 8f * scale;
            (_shifts, _lastShifts) = (_lastShifts, _shifts);
            _shifts.Clear();
            _homes.Clear();
            _rects.Clear();
            s_huds.Clear();
            foreach (Kept kept in s_kept.Values)
            {
                if (Time.frameCount - kept.Frame <= 1)
                {
                    s_huds.Add(kept.Rect);
                }
            }
            var screen = new Vector2(Screen.width, Screen.height);
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                Rect rect = PlaceAtEdge(size, entry.Edge, entry.Angle, arrowSize, margin);
                _shifts.Add(new Shifted { Mark = entry.Mark, Edge = entry.Edge });
                _homes.Add(rect.position);
                if (entry.OnScreen)
                {
                    // 物に集まった人の番号の札・所持コインの上へ（矢印ごと）。
                    Rect arrow = ArrowBox(entry.Edge);
                    Rect both = Rect.MinMaxRect(Mathf.Min(rect.x, arrow.x), Mathf.Min(rect.y, arrow.y), Mathf.Max(rect.xMax, arrow.xMax), Mathf.Max(rect.yMax, arrow.yMax));
                    float rise = Mathf.Clamp(HeadLabels.ClearOfTags(both), 0f, Mathf.Max(0f, both.y - margin));
                    entry.Edge.y -= rise;
                    rect.y -= rise;
                }
                Avoid(s_huds, screen, entry.OnScreen, entry.Target, arrowSize, spacing, ref entry.Edge, ref entry.Angle, ref rect);
                _entries[i] = entry;
                _rects.Add(rect);
            }
            for (int pass = 0; pass < 4; pass++)
            {
                bool moved = false;
                for (int i = 0; i < _rects.Count; i++)
                {
                    for (int j = i + 1; j < _rects.Count; j++)
                    {
                        Rect a = _rects[i];
                        Rect b = _rects[j];
                        if (!a.Overlaps(b))
                        {
                            continue;
                        }
                        bool sideEdge = Mathf.Abs(Mathf.Cos(_entries[j].Angle * Mathf.Deg2Rad)) > 0.5f;
                        if (sideEdge)
                        {
                            b.y = b.center.y >= a.center.y ? a.yMax + spacing : a.y - spacing - b.height;
                        }
                        else
                        {
                            b.x = b.center.x >= a.center.x ? a.xMax + spacing : a.x - spacing - b.width;
                        }
                        b.x = Mathf.Clamp(b.x, margin, Screen.width - margin - b.width);
                        b.y = Mathf.Clamp(b.y, margin, Screen.height - margin - b.height);
                        _rects[j] = b;
                        moved = true;
                    }
                }
                if (!moved)
                {
                    break;
                }
            }
            for (int i = 0; i < _entries.Count; i++)
            {
                Settle(i);
                if (_entries[i].OnScreen)
                {
                    // 円形ゲージの名前（WIRE CANCEL など）と頭の上の言葉（CHARGE! など）が、札と矢印に重ならないように。
                    object owner = (object)_entries[i].Announce ?? s_signs[(int)_entries[i].Mark];
                    HeadLabels.TakeSign(owner, _rects[i], 0, true);
                    HeadLabels.TakeSign(owner, ArrowBox(_entries[i].Edge), 1, true);
                }
            }
        }

        private Rect ArrowBox(Vector2 edge)
        {
            float size = _arrowSize * HudScale.Factor;
            return new Rect(edge.x - size * 0.5f, edge.y - size * 0.5f, size, size);
        }

        /// <summary>大きさ size の札を、画面の外の物の方向の端に置く（矢印の内側。画面からはみ出さない）。</summary>
        public static Rect PlaceAtEdge(Vector2 size, Vector2 edge, float angle, float arrowSize, float margin)
        {
            Vector2 center = ScreenEdgeMarker.Inward(edge, angle, DistanceFrom(size, angle, arrowSize));
            float x = Mathf.Clamp(center.x - size.x * 0.5f, margin, Screen.width - margin - size.x);
            float y = Mathf.Clamp(center.y - size.y * 0.5f, margin, Screen.height - margin - size.y);
            return new Rect(x, y, size.x, size.y);
        }

        /// <summary>
        /// 大きさ size の札の真ん中を、angle を向く矢印（1 辺 arrowSize）の真ん中から離す距離。札は横に長いので、横向きの矢印なら幅、縦向きなら高さの
        /// 分だけ離す（どの向きでも幅の分だけ離すと、上下の矢印から遠くなり、間に人の番号の札などが入り込む）。
        /// </summary>
        public static float DistanceFrom(Vector2 size, float angle, float arrowSize)
        {
            float x = Mathf.Abs(Mathf.Cos(angle * Mathf.Deg2Rad));
            float y = Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad));
            float arrow = arrowSize * 0.5f * (x + y);
            return Mathf.Min((size.x * 0.5f + arrow) / Mathf.Max(1e-3f, x), (size.y * 0.5f + arrow) / Mathf.Max(1e-3f, y)) + 4f;
        }

        // i 番の札を、よけた場所へなめらかに寄せる（前のフレームにも出ていた札だけ。出てきたばかりの札は、初めからよけた場所に）。
        private void Settle(int i)
        {
            Entry entry = _entries[i];
            Rect rect = _rects[i];
            Shifted now = _shifts[i];
            now.Arrow = entry.Edge - now.Edge;
            now.Plate = rect.position - _homes[i];
            int best = -1;
            float bestDistance = SameGuideDistance;
            for (int k = 0; k < _lastShifts.Count; k++)
            {
                float distance = Vector2.Distance(_lastShifts[k].Edge, now.Edge);
                if (_lastShifts[k].Mark == now.Mark && distance <= bestDistance)
                {
                    best = k;
                    bestDistance = distance;
                }
            }
            if (best >= 0)
            {
                float keep = Mathf.Exp(-ShiftRate * Time.unscaledDeltaTime);
                now.Arrow = Vector2.Lerp(now.Arrow, _lastShifts[best].Arrow, keep);
                now.Plate = Vector2.Lerp(now.Plate, _lastShifts[best].Plate, keep);
                _lastShifts.RemoveAt(best);
            }
            entry.Edge = now.Edge + now.Arrow;
            rect.position = _homes[i] + now.Plate;
            _shifts[i] = now;
            _entries[i] = entry;
            _rects[i] = rect;
        }
    }
}
