using System;
using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 平らな色の図形で画面の演出を描く筆（docs/29 6 章）。多角形・輪・帯・縞・点の並び・文字（<see cref="GlyphShapes"/>）を、動かす・回す・
    /// 傾ける・切り抜くを重ねながら UI のメッシュに描く。絵（テクスチャ）を使わないので、画面いっぱいに広げてもぼやけない。
    /// - 座標は、上が正。<see cref="Save"/> と <see cref="Restore"/> で、動かし方・切り抜き・濃さをまとめて戻す（呼んだ順に重なる）。
    /// - 切り抜き（<see cref="ClipHalf"/> など）は、直線の片側だけを残す。いくつも重ねれば凸の形の窓になる。斜めに払う切り替え・文字を線の
    ///   下から出す・円や菱形の窓は、これで作る。
    /// - 図形の外側の縁には、画面の 1 ピクセル幅で溶ける帯を付ける（ギザギザを出さない。<see cref="UiEdgeSmoothing"/> と同じ考え）。
    /// 毎フレーム、今の時刻だけから描き直す（前のフレームの状態を持たない）ので、途中から出しても飛ばしても同じ絵になる。
    /// 描いた形は、自分の配列（<see cref="Vertices"/>・<see cref="Colors"/>・<see cref="Indices"/>）に貯める。画面の外の形は貯めない。
    /// </summary>
    public sealed class ShapeBrush
    {
        private const int MaxCorners = 128;

        // 2 × 3 の行列（x' = A x + B y + Tx、y' = C x + D y + Ty）。
        private struct Affine
        {
            public float A;
            public float B;
            public float C;
            public float D;
            public float Tx;
            public float Ty;

            public static Affine Identity => new Affine { A = 1f, D = 1f };

            public Vector2 Apply(float x, float y) => new Vector2(A * x + B * y + Tx, C * x + D * y + Ty);

            // この変換の内側に inner を重ねる（inner を先に当てる）。
            public Affine Then(float a, float b, float c, float d, float tx, float ty)
            {
                return new Affine
                {
                    A = A * a + B * c,
                    B = A * b + B * d,
                    C = C * a + D * c,
                    D = C * b + D * d,
                    Tx = A * tx + B * ty + Tx,
                    Ty = C * tx + D * ty + Ty,
                };
            }
        }

        private struct State
        {
            public Affine Matrix;
            public int Clips;
            public float Alpha;
        }

        private struct Corner
        {
            public Vector2 P;
            public Color C;
            // この頂点から次の頂点への辺が、図形の外側の縁か。
            public bool Outer;
        }

        private readonly List<State> _states = new List<State>();
        // 残す側が正になる直線（x・y の係数と定数。出力の座標）。
        private readonly List<Vector3> _clips = new List<Vector3>();
        private Corner[] _work = new Corner[MaxCorners];
        private Corner[] _spare = new Corner[MaxCorners];
        private Affine _matrix = Affine.Identity;
        private float _pixel = 1f;
        private Vector2 _viewMin;
        private Vector2 _viewMax;
        private Vector2[] _points = new Vector2[128];
        private Vector3[] _vertices = new Vector3[4096];
        private Color32[] _colors = new Color32[4096];
        private int[] _indices = new int[8192];

        /// <summary>描いた頂点・色・三角形の番号と、その数（先頭から）。</summary>
        public Vector3[] Vertices => _vertices;
        public Color32[] Colors => _colors;
        public int[] Indices => _indices;
        public int VertexCount { get; private set; }
        public int IndexCount { get; private set; }

        /// <summary>全体の濃さ（描く色の濃さに掛ける。Save と Restore で戻る）。</summary>
        public float Alpha { get; set; } = 1f;

        /// <summary>描いた多角形の数（重さの確認用）。</summary>
        public int Count { get; private set; }

        /// <summary>
        /// 描き始める。pixel は、描く座標での画面の 1 ピクセルの長さ（縁をぼかす幅。0 ならぼかさない）。view は、見える範囲（外の形は捨てる）。
        /// </summary>
        public void Begin(float pixel, Rect view)
        {
            VertexCount = 0;
            IndexCount = 0;
            _pixel = pixel;
            _viewMin = new Vector2(view.xMin, view.yMin);
            _viewMax = new Vector2(view.xMax, view.yMax);
            _states.Clear();
            _clips.Clear();
            _matrix = Affine.Identity;
            Alpha = 1f;
            Count = 0;
        }

        // ---- 動かす・切り抜く ----

        public void Save()
        {
            _states.Add(new State { Matrix = _matrix, Clips = _clips.Count, Alpha = Alpha });
        }

        public void Restore()
        {
            if (_states.Count == 0)
            {
                throw new InvalidOperationException("Save より Restore が多い");
            }
            State state = _states[_states.Count - 1];
            _states.RemoveAt(_states.Count - 1);
            _matrix = state.Matrix;
            _clips.RemoveRange(state.Clips, _clips.Count - state.Clips);
            Alpha = state.Alpha;
        }

        public void Move(float x, float y) => _matrix = _matrix.Then(1f, 0f, 0f, 1f, x, y);

        public void Move(Vector2 by) => Move(by.x, by.y);

        public void Scale(float s) => _matrix = _matrix.Then(s, 0f, 0f, s, 0f, 0f);

        public void Scale(float x, float y) => _matrix = _matrix.Then(x, 0f, 0f, y, 0f, 0f);

        /// <summary>反時計回りに degrees 度回す。</summary>
        public void Rotate(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r);
            float s = Mathf.Sin(r);
            _matrix = _matrix.Then(c, -s, s, c, 0f, 0f);
        }

        /// <summary>右へ傾ける（高さ 1 につき lean だけ右へ）。</summary>
        public void Lean(float lean) => _matrix = _matrix.Then(1f, lean, 0f, 1f, 0f, 0f);

        /// <summary>今の座標の点を、出力の座標にする。</summary>
        public Vector2 ToOutput(Vector2 p) => _matrix.Apply(p.x, p.y);

        /// <summary>点 at を通り、向き inside の側だけを残す（今の座標で）。</summary>
        public void ClipHalf(Vector2 at, Vector2 inside)
        {
            // 直線の上の 2 点と、残す側の 1 点を出力の座標に移して、直線の式を作る（傾けた座標でも正しく切れる）。
            Vector2 along = new Vector2(-inside.y, inside.x);
            Vector2 a = ToOutput(at);
            Vector2 b = ToOutput(at + along);
            Vector2 keep = ToOutput(at + inside);
            Vector2 d = b - a;
            var n = new Vector2(-d.y, d.x);
            float length = n.magnitude;
            if (length < 1e-9f)
            {
                return;
            }
            n /= length;
            if (Vector2.Dot(n, keep - a) < 0f)
            {
                n = -n;
            }
            _clips.Add(new Vector3(n.x, n.y, -Vector2.Dot(n, a)));
        }

        /// <summary>四角（中心 x・y、幅 w、高さ h）の中だけを残す。</summary>
        public void ClipRect(float x, float y, float w, float h)
        {
            ClipHalf(new Vector2(x - w * 0.5f, y), Vector2.right);
            ClipHalf(new Vector2(x + w * 0.5f, y), Vector2.left);
            ClipHalf(new Vector2(x, y - h * 0.5f), Vector2.up);
            ClipHalf(new Vector2(x, y + h * 0.5f), Vector2.down);
        }

        /// <summary>正多角形（中心 center、中心から角まで radius、角の数 sides、最初の角の向き degrees）の中だけを残す。</summary>
        public void ClipRegular(Vector2 center, float radius, int sides, float degrees)
        {
            for (int i = 0; i < sides; i++)
            {
                float r = (degrees + 360f * (i + 0.5f) / sides) * Mathf.Deg2Rad;
                var outward = new Vector2(Mathf.Cos(r), Mathf.Sin(r));
                ClipHalf(center + outward * (radius * Mathf.Cos(Mathf.PI / sides)), -outward);
            }
        }

        // ---- 塗る ----

        /// <summary>凸の多角形を 1 色で塗る。</summary>
        public void Fill(Color color, params Vector2[] points)
        {
            Fill(points, points.Length, color, -1);
        }

        /// <summary>凸の多角形 points（先頭の count 個）を塗る。outer の i ビット目が、頂点 i から次への辺を外側の縁とみなすか。</summary>
        public void Fill(Vector2[] points, int count, Color color, int outer)
        {
            color.a *= Alpha;
            if (count < 3 || color.a <= 0.001f)
            {
                return;
            }
            for (int i = 0; i < count; i++)
            {
                _work[i] = new Corner { P = _matrix.Apply(points[i].x, points[i].y), C = color, Outer = outer == -1 || (outer >> i & 1) != 0 };
            }
            Emit(count);
        }

        /// <summary>4 つの角ごとに色を変えて塗る（色は間でなめらかに変わる）。</summary>
        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            ca.a *= Alpha;
            cb.a *= Alpha;
            cc.a *= Alpha;
            cd.a *= Alpha;
            _work[0] = new Corner { P = ToOutput(a), C = ca, Outer = true };
            _work[1] = new Corner { P = ToOutput(b), C = cb, Outer = true };
            _work[2] = new Corner { P = ToOutput(c), C = cc, Outer = true };
            _work[3] = new Corner { P = ToOutput(d), C = cd, Outer = true };
            Emit(4);
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            _points[0] = a;
            _points[1] = b;
            _points[2] = c;
            _points[3] = d;
            Fill(_points, 4, color, -1);
        }

        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            _points[0] = a;
            _points[1] = b;
            _points[2] = c;
            Fill(_points, 3, color, -1);
        }

        /// <summary>四角（中心 x・y、幅 w、高さ h）。</summary>
        public void Rect(float x, float y, float w, float h, Color color)
        {
            float l = x - w * 0.5f;
            float b = y - h * 0.5f;
            Quad(new Vector2(l, b), new Vector2(l + w, b), new Vector2(l + w, b + h), new Vector2(l, b + h), color);
        }

        /// <summary>左右の辺が傾いた四角（中心 x・y、幅 w、高さ h。高さ 1 につき lean だけ右へ）。</summary>
        public void Slant(float x, float y, float w, float h, float lean, Color color)
        {
            float s = lean * h * 0.5f;
            float l = x - w * 0.5f;
            float r = x + w * 0.5f;
            Quad(new Vector2(l - s, y - h * 0.5f), new Vector2(r - s, y - h * 0.5f), new Vector2(r + s, y + h * 0.5f), new Vector2(l + s, y + h * 0.5f), color);
        }

        /// <summary>正多角形（中心から角まで radius。degrees は最初の角の向き。角が多ければ円に見える）。</summary>
        public void Regular(Vector2 center, float radius, int sides, float degrees, Color color)
        {
            for (int i = 0; i < sides; i++)
            {
                _points[i] = center + Direction(degrees + 360f * i / sides) * radius;
            }
            Fill(_points, sides, color, -1);
        }

        /// <summary>菱形（中心から角まで half）。</summary>
        public void Diamond(Vector2 center, float half, Color color)
        {
            Quad(new Vector2(center.x, center.y + half), new Vector2(center.x - half, center.y), new Vector2(center.x, center.y - half), new Vector2(center.x + half, center.y), color);
        }

        /// <summary>輪（正多角形の縁。radius は中心から角までの、線の真ん中。width は線の太さ）。</summary>
        public void Ring(Vector2 center, float radius, float width, int sides, float degrees, Color color)
        {
            float half = width * 0.5f / Mathf.Cos(Mathf.PI / sides);
            float outer = radius + half;
            float inner = Mathf.Max(0f, radius - half);
            for (int i = 0; i < sides; i++)
            {
                Vector2 a = Direction(degrees + 360f * i / sides);
                Vector2 b = Direction(degrees + 360f * (i + 1) / sides);
                _points[0] = center + a * inner;
                _points[1] = center + a * outer;
                _points[2] = center + b * outer;
                _points[3] = center + b * inner;
                // 隣の区間と接する辺（1 → 0 の側と 2 → 3 の側）は、縁にしない。
                Fill(_points, 4, color, 0b1010);
            }
        }

        /// <summary>輪の一部（degrees の向きから、反時計回りに sweep 度。steps は折れ線の数）。</summary>
        public void Arc(Vector2 center, float radius, float width, float degrees, float sweep, int steps, Color color)
        {
            for (int i = 0; i < steps; i++)
            {
                Vector2 a = Direction(degrees + sweep * i / steps);
                Vector2 b = Direction(degrees + sweep * (i + 1) / steps);
                _points[0] = center + a * (radius - width * 0.5f);
                _points[1] = center + a * (radius + width * 0.5f);
                _points[2] = center + b * (radius + width * 0.5f);
                _points[3] = center + b * (radius - width * 0.5f);
                Fill(_points, 4, color, 0b1010 | (i == 0 ? 1 : 0) | (i == steps - 1 ? 4 : 0));
            }
        }

        /// <summary>
        /// 真ん中に正多角形の穴が空いた、画面を覆う面（窓が開く・閉じる切り替え）。far は、穴の中心からどこまで塗るか。
        /// </summary>
        public void Hole(Vector2 center, float radius, int sides, float degrees, float far, Color color)
        {
            for (int i = 0; i < sides; i++)
            {
                Vector2 a = Direction(degrees + 360f * i / sides);
                Vector2 b = Direction(degrees + 360f * (i + 1) / sides);
                _points[0] = center + a * radius;
                _points[1] = center + a * (far * 1.5f);
                _points[2] = center + b * (far * 1.5f);
                _points[3] = center + b * radius;
                Fill(_points, 4, color, 0b1000);
            }
        }

        /// <summary>まっすぐな線（端は切り落とし）。</summary>
        public void Line(Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 d = b - a;
            float length = d.magnitude;
            if (length < 1e-5f)
            {
                return;
            }
            Vector2 n = new Vector2(-d.y, d.x) * (width * 0.5f / length);
            Quad(a - n, b - n, b + n, a + n, color);
        }

        /// <summary>
        /// 折れ線（points の先頭の count 個。角は尖らせて継ぐ。鋭すぎる角は miter 倍で止める）。区間ごとの四角どうしは重ならない。
        /// </summary>
        public void Polyline(IReadOnlyList<Vector2> points, int count, bool closed, float width, Color color, float miter = 2.5f)
        {
            if (count < 2)
            {
                return;
            }
            float half = width * 0.5f;
            int segments = closed ? count : count - 1;
            for (int i = 0; i < segments; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % count];
                Vector2 na = Joint(points, count, closed, i, half, miter);
                Vector2 nb = Joint(points, count, closed, (i + 1) % count, half, miter);
                _points[0] = a - na;
                _points[1] = b - nb;
                _points[2] = b + nb;
                _points[3] = a + na;
                bool first = !closed && i == 0;
                bool last = !closed && i == segments - 1;
                Fill(_points, 4, color, 0b0101 | (last ? 2 : 0) | (first ? 8 : 0));
            }
        }

        /// <summary>
        /// 折れ線（points の先頭の count 個。角の外側は斜めに平らに切る）。鋭い角が尖って飛び出さない（ロゴのワイヤー）。
        /// </summary>
        public void Bevel(IReadOnlyList<Vector2> points, int count, float width, Color color)
        {
            float half = width * 0.5f;
            Vector2 before = Vector2.zero;
            for (int i = 0; i < count - 1; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[i + 1];
                Vector2 d = (b - a).normalized;
                if (d == Vector2.zero)
                {
                    continue;
                }
                Vector2 n = new Vector2(-d.y, d.x) * half;
                if (before != Vector2.zero)
                {
                    // 曲がる向きの反対側（外側）の、2 つの区間の縁の端を結ぶ。
                    float turn = before.x * d.y - before.y * d.x;
                    if (Mathf.Abs(turn) > 1e-4f)
                    {
                        float side = turn > 0f ? -1f : 1f;
                        _points[0] = a;
                        _points[1] = a + new Vector2(-before.y, before.x) * (half * side);
                        _points[2] = a + n * side;
                        Fill(_points, 3, color, 0b010);
                    }
                }
                Quad(a - n, b - n, b + n, a + n, color);
                before = d;
            }
        }

        // 折れ線の i 番目の点での、線の左の縁までのずれ。
        internal static Vector2 Joint(IReadOnlyList<Vector2> points, int count, bool closed, int i, float half, float miter)
        {
            Vector2 p = points[i];
            bool hasBefore = closed || i > 0;
            bool hasAfter = closed || i < count - 1;
            Vector2 before = hasBefore ? (p - points[(i - 1 + count) % count]).normalized : Vector2.zero;
            Vector2 after = hasAfter ? (points[(i + 1) % count] - p).normalized : Vector2.zero;
            if (!hasBefore || !hasAfter)
            {
                Vector2 d = hasBefore ? before : after;
                return new Vector2(-d.y, d.x) * half;
            }
            var na = new Vector2(-before.y, before.x);
            var nb = new Vector2(-after.y, after.x);
            Vector2 sum = na + nb;
            float length = sum.magnitude;
            if (length < 1e-4f)
            {
                return na * half;
            }
            sum /= length;
            float cos = Mathf.Max(1f / miter, Vector2.Dot(sum, na));
            return sum * (half / cos);
        }

        /// <summary>
        /// 縞（今の座標で、向き degrees に並ぶ帯。area の範囲を埋める）。period は帯の間隔、duty は帯の太さの割合（0〜1）、offset は帯を送る量。
        /// </summary>
        public void Stripes(Rect area, float degrees, float period, float duty, float offset, Color color)
        {
            if (duty <= 0f || period <= 0f)
            {
                return;
            }
            Vector2 along = Direction(degrees);
            var across = new Vector2(-along.y, along.x);
            Vector2 middle = area.center;
            float reach = (Mathf.Abs(along.x) * area.width + Mathf.Abs(along.y) * area.height) * 0.5f;
            float side = (Mathf.Abs(across.x) * area.width + Mathf.Abs(across.y) * area.height) * 0.5f;
            Save();
            ClipRect(middle.x, middle.y, area.width, area.height);
            float start = Mathf.Repeat(offset, period) - reach - period;
            for (float s = start; s < reach; s += period)
            {
                Vector2 a = middle + along * s;
                Vector2 b = middle + along * (s + period * duty);
                Quad(a - across * side, b - across * side, b + across * side, a + across * side, color);
            }
            Restore();
        }

        /// <summary>
        /// 点の並び（菱形。1 段ごとに半分ずらす）。size は、点の中心の位置（area の中の 0〜1）から点の大きさ（中心から角まで）を決める
        /// （端に向かって小さくする・波のように膨らませる）。
        /// </summary>
        public void Dots(Rect area, float spacing, Func<Vector2, float> size, Color color)
        {
            float row = spacing * 0.5f;
            int rows = Mathf.CeilToInt(area.height / row) + 1;
            int columns = Mathf.CeilToInt(area.width / spacing) + 1;
            for (int j = 0; j < rows; j++)
            {
                for (int i = 0; i < columns; i++)
                {
                    var p = new Vector2(area.xMin + (i + (j & 1) * 0.5f) * spacing, area.yMin + j * row);
                    float half = size(new Vector2((p.x - area.xMin) / area.width, (p.y - area.yMin) / area.height));
                    if (half > 0.2f)
                    {
                        Diamond(p, half, color);
                    }
                }
            }
        }

        // ---- 文字 ----

        /// <summary>1 文字（字の下の線の左端が原点。size は大文字の高さ）。</summary>
        public void Letter(char letter, float size, Color color)
        {
            GlyphShapes.Glyph glyph = GlyphShapes.Black.Find(letter);
            if (glyph != null)
            {
                Parts(glyph, glyph.Parts, size, 0f, color);
            }
        }

        /// <summary>1 文字の縁だけ（width は線の太さ）。</summary>
        public void LetterOutline(char letter, float size, float width, Color color)
        {
            GlyphShapes.Glyph glyph = GlyphShapes.Black.Find(letter);
            if (glyph != null)
            {
                Parts(glyph, glyph.Outline(width / size), size, width / size, color);
            }
        }

        private void Parts(GlyphShapes.Glyph glyph, GlyphShapes.Part[] parts, float size, float margin, Color color)
        {
            if (Hidden((glyph.Left - margin) * size, (glyph.Bottom - margin) * size, (glyph.Right + margin) * size, (glyph.Top + margin) * size))
            {
                return;
            }
            Affine before = _matrix;
            Scale(size);
            foreach (GlyphShapes.Part part in parts)
            {
                Fill(part.Points, part.Points.Length, color, part.Outer);
            }
            _matrix = before;
        }

        // 今の座標の四角が、画面の外か、切り抜きの外に全部あるか（中の形を 1 つずつ調べるのを省く）。
        private bool Hidden(float x0, float y0, float x1, float y1)
        {
            Vector2 a = _matrix.Apply(x0, y0);
            Vector2 b = _matrix.Apply(x1, y0);
            Vector2 c = _matrix.Apply(x1, y1);
            Vector2 d = _matrix.Apply(x0, y1);
            if (Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x)) > _viewMax.x || Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x)) < _viewMin.x ||
                Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y)) > _viewMax.y || Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y)) < _viewMin.y)
            {
                return true;
            }
            for (int i = 0; i < _clips.Count; i++)
            {
                Vector3 line = _clips[i];
                if (line.x * a.x + line.y * a.y + line.z < 0f && line.x * b.x + line.y * b.y + line.z < 0f &&
                    line.x * c.x + line.y * c.y + line.z < 0f && line.x * d.x + line.y * d.y + line.z < 0f)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>1 行の文字の並べ方（1 文字ずつ、左端の x と文字の幅の真ん中を返す）。</summary>
        public static void Layout(string text, float size, float anchor, float tracking, List<float> lefts)
        {
            GlyphShapes font = GlyphShapes.Black;
            lefts.Clear();
            float x = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                GlyphShapes.Glyph glyph = font.Find(text[i]);
                if (i > 0)
                {
                    x += font.Kern(text[i - 1], text[i]) + tracking;
                }
                lefts.Add(x);
                x += glyph != null ? glyph.Advance : 0f;
            }
            if (lefts.Count == 0)
            {
                return;
            }
            GlyphShapes.Glyph first = font.Find(text[0]);
            float left = first != null ? first.Left : 0f;
            float shift = -left - font.Measure(text, tracking) * anchor;
            for (int i = 0; i < lefts.Count; i++)
            {
                lefts[i] = (lefts[i] + shift) * size;
            }
        }

        private readonly List<float> _lefts = new List<float>();

        /// <summary>
        /// 1 行の文字（size は大文字の高さ。(x, y) は字の下の線の上で、anchor が 0 なら左端・0.5 なら真ん中・1 なら右端。tracking は字間に足す量
        /// 〈大文字の高さの割合〉）。
        /// </summary>
        public void Text(string text, float x, float y, float size, float anchor, Color color, float tracking = 0f)
        {
            Layout(text, size, anchor, tracking, _lefts);
            for (int i = 0; i < text.Length; i++)
            {
                Save();
                Move(x + _lefts[i], y);
                Letter(text[i], size, color);
                Restore();
            }
        }

        /// <summary>1 行の文字の縁だけ。</summary>
        public void TextOutline(string text, float x, float y, float size, float anchor, float width, Color color, float tracking = 0f)
        {
            Layout(text, size, anchor, tracking, _lefts);
            for (int i = 0; i < text.Length; i++)
            {
                Save();
                Move(x + _lefts[i], y);
                LetterOutline(text[i], size, width, color);
                Restore();
            }
        }

        /// <summary>1 行の文字の幅（size は大文字の高さ）。</summary>
        public static float Width(string text, float size, float tracking = 0f) => GlyphShapes.Black.Measure(text, tracking) * size;

        /// <summary>向き degrees（0 が右、90 が上）の単位の長さの点。</summary>
        public static Vector2 Direction(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        }

        // ---- 出す ----

        // _work の先頭 count 個の頂点（出力の座標）を切り抜き、三角形と縁の帯にして出す。
        private void Emit(int count)
        {
            // 画面の外の形は捨てる。
            float x0 = float.MaxValue;
            float x1 = float.MinValue;
            float y0 = float.MaxValue;
            float y1 = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = _work[i].P;
                x0 = p.x < x0 ? p.x : x0;
                x1 = p.x > x1 ? p.x : x1;
                y0 = p.y < y0 ? p.y : y0;
                y1 = p.y > y1 ? p.y : y1;
            }
            if (x0 > _viewMax.x || x1 < _viewMin.x || y0 > _viewMax.y || y1 < _viewMin.y)
            {
                return;
            }
            for (int c = 0; c < _clips.Count && count >= 3; c++)
            {
                count = Cut(count, _clips[c]);
            }
            if (count < 3)
            {
                return;
            }
            // 面積の向き（縁の外側がどちらか）。ほとんど潰れた形は描かない。
            float area = 0f;
            int edges = 0;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = _work[i].P;
                Vector2 b = _work[i + 1 == count ? 0 : i + 1].P;
                area += a.x * b.y - b.x * a.y;
                edges += _work[i].Outer ? 1 : 0;
            }
            if (Mathf.Abs(area) < 1e-4f)
            {
                return;
            }
            edges = _pixel > 0f ? edges : 0;
            if (VertexCount + count + edges * 4 > MaxVertices)
            {
                return;
            }
            Reserve(count + edges * 4, (count - 2) * 3 + edges * 6);
            float side = area > 0f ? 1f : -1f;
            int start = VertexCount;
            for (int i = 0; i < count; i++)
            {
                _vertices[start + i] = _work[i].P;
                _colors[start + i] = _work[i].C;
            }
            VertexCount += count;
            int at = IndexCount;
            for (int i = 2; i < count; i++)
            {
                _indices[at++] = start;
                _indices[at++] = start + i - 1;
                _indices[at++] = start + i;
            }
            Count++;
            for (int i = 0; i < count && edges > 0; i++)
            {
                if (!_work[i].Outer)
                {
                    continue;
                }
                int j = i + 1 == count ? 0 : i + 1;
                Vector2 a = _work[i].P;
                Vector2 b = _work[j].P;
                float dx = b.x - a.x;
                float dy = b.y - a.y;
                float length = Mathf.Sqrt(dx * dx + dy * dy);
                if (length < 1e-4f)
                {
                    continue;
                }
                float k = side * _pixel / length;
                int v = VertexCount;
                Color32 ca = _colors[start + i];
                Color32 cb = _colors[start + j];
                _vertices[v] = a;
                _colors[v] = ca;
                _vertices[v + 1] = b;
                _colors[v + 1] = cb;
                ca.a = 0;
                cb.a = 0;
                _vertices[v + 2] = new Vector3(b.x + dy * k, b.y - dx * k, 0f);
                _colors[v + 2] = cb;
                _vertices[v + 3] = new Vector3(a.x + dy * k, a.y - dx * k, 0f);
                _colors[v + 3] = ca;
                VertexCount += 4;
                _indices[at++] = v;
                _indices[at++] = v + 1;
                _indices[at++] = v + 2;
                _indices[at++] = v;
                _indices[at++] = v + 2;
                _indices[at++] = v + 3;
            }
            IndexCount = at;
        }

        // UI のメッシュの頂点の番号は 16 ビットなので、これより多くは描かない。
        private const int MaxVertices = 65000;

        private void Reserve(int vertices, int indices)
        {
            if (VertexCount + vertices > _vertices.Length)
            {
                int size = Mathf.Max(_vertices.Length * 2, VertexCount + vertices);
                Array.Resize(ref _vertices, size);
                Array.Resize(ref _colors, size);
            }
            if (IndexCount + indices > _indices.Length)
            {
                Array.Resize(ref _indices, Mathf.Max(_indices.Length * 2, IndexCount + indices));
            }
        }

        // 直線 line の正の側だけを残す（Sutherland–Hodgman）。切り口の辺は、図形の外側の縁になる。
        private int Cut(int count, Vector3 line)
        {
            int inside = 0;
            for (int i = 0; i < count; i++)
            {
                if (line.x * _work[i].P.x + line.y * _work[i].P.y + line.z >= 0f)
                {
                    inside++;
                }
            }
            if (inside == count || inside == 0)
            {
                return inside;
            }
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                Corner a = _work[i];
                Corner b = _work[(i + 1) % count];
                float da = line.x * a.P.x + line.y * a.P.y + line.z;
                float db = line.x * b.P.x + line.y * b.P.y + line.z;
                if (da >= 0f)
                {
                    _spare[kept++] = a;
                }
                if (da >= 0f != db >= 0f && kept < MaxCorners)
                {
                    float t = da / (da - db);
                    // 外へ出る点から先は切り口、中へ戻る点から先は元の辺の続き。
                    _spare[kept++] = new Corner { P = a.P + (b.P - a.P) * t, C = Color.Lerp(a.C, b.C, t), Outer = da >= 0f || a.Outer };
                }
                if (kept >= MaxCorners)
                {
                    break;
                }
            }
            Corner[] swap = _work;
            _work = _spare;
            _spare = swap;
            return kept;
        }
    }
}
