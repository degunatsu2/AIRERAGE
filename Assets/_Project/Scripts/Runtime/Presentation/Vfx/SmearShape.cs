using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Presentation.Vfx
{
    /// <summary>オバケの種類（動きの道具 tools/characters/kit/motion.py の SWEEPS と同じ順）。</summary>
    public enum SmearKind : byte
    {
        /// <summary>振り抜いた手足が 1 枚の面に見える（振っている 1 コマ）。</summary>
        Sheet = 0,

        /// <summary>通った跡の弧の線（振り終わって止まった絵）。</summary>
        Lines = 1,

        /// <summary>前の絵の手足から今の手足へ引き戻した跡。</summary>
        Ghost = 2,

        /// <summary>まっすぐな筋（体ごと突っ込む・突き出す・落ちる）。Degrees は、手足の向きから見て尾がどちらへ伸びるか（180 = 手足をさかのぼる、0 = 付け根から先の方へ）。</summary>
        Rush = 3,
    }

    /// <summary>手足 1 本の、画面の中での関節の位置（体の真ん中から。m）。</summary>
    public struct SmearLimb
    {
        public Vector2 Root;
        public Vector2 Joint;
        public Vector2 End;
        public Vector2 Tip;
        public Vector2 Heel;
    }

    /// <summary>オバケ 1 つの描き方（動きのデータが、絵ごとに持つ）。</summary>
    public struct SmearSweep
    {
        /// <summary>手足の番号（0 = 左脚、1 = 右脚、2 = 左腕、3 = 右腕）。</summary>
        public byte Limb;
        public SmearKind Kind;

        /// <summary>尾の側の角度（度。今の手足から見て、上が正）。</summary>
        public float Degrees;

        /// <summary>消えた割合（0 = 出たばかり、1 = なし）。</summary>
        public float Gone;

        /// <summary>届く長さの倍率。</summary>
        public float Reach;

        /// <summary>弧の面の縦の割合（1 = 画面の面で振る、0.2 くらい = 地面と平行に回る輪）。</summary>
        public float Flat;
        public byte Seed;
    }

    /// <summary>手足の長さに沿った色の帯 1 本。From と To は、付け根が 0、手首・足首が 1（To が 0 なら、つま先・指先まで）。</summary>
    public struct SmearBand
    {
        public float From;
        public float To;
        public Color Lit;
        public Color Shade;
        public Color Line;
    }

    /// <summary>
    /// 手描きのアニメの「オバケ」の形（docs/26 8.8）。速く振った手足が通った所を、その手足の色のまま、尾の先が毛羽立った平らな面にする。
    /// 対戦格闘のアニメ調の技と、手描きの格闘の絵に共通する形: 手足の色の帯が弧に沿って伸び、先へ行くほど遅れて細くとがる。輪郭は暗い線、
    /// 根もとに明るい面、尾に影の面の 2 段。いちばん外に、かすれた白い筆の線。
    /// 位置だけから形を作る（時間もカメラも見ない）ので、同じ絵なら、いつも同じ形になる。
    /// </summary>
    public sealed class SmearShape
    {
        /// <summary>層 1 枚の、カメラの側への間（m）。同じ面の三角がちらつかないようにする。</summary>
        public const float LayerGap = 0.002f;

        private const float StepDegrees = 8f;

        // 尾の側へ行くほど、弧の半径が縮む（蹴りは、たたんだ所から伸びながら出る）。
        private const float Whip = 0.62f;

        private const int LineLayer = 0;
        private const int ShadeLayer = 1;
        private const int LitLayer = 2;
        private const int GlintLayer = 3;

        private readonly List<Vector3> _vertices;
        private readonly List<Color32> _colors;
        private readonly List<Vector2> _push;
        private readonly List<int> _triangles;

        // 今作っているオバケ。
        private Vector2 _root;
        private float _head;
        private float _degrees;
        private float _shrink;
        private float _flat;
        private float _rise;

        /// <param name="capacity">初めに確保しておく頂点の数。</param>
        public SmearShape(int capacity = 0)
        {
            _vertices = new List<Vector3>(capacity);
            _colors = new List<Color32>(capacity);
            _push = new List<Vector2>(capacity);
            _triangles = new List<int>(capacity * 3);
        }

        public List<Vector3> Vertices => _vertices;
        public List<Color32> Colors => _colors;

        /// <summary>輪郭線の頂点を押し出す向き（長さ 1。線でない頂点は 0）。太さは描く側が決める。</summary>
        public List<Vector2> Push => _push;
        public List<int> Triangles => _triangles;

        public void Clear()
        {
            _vertices.Clear();
            _colors.Clear();
            _push.Clear();
            _triangles.Clear();
        }

        /// <summary>
        /// オバケ 1 つを足す。limb は今の絵の手足、before は前の絵の手足（Ghost だけが使う）、bands は付け根から先への色の帯、
        /// glint はかすれた線の色、z は手足の奥行き（ここから手前へ層を重ねる）。
        /// </summary>
        public void Add(in SmearSweep sweep, in SmearLimb limb, in SmearLimb before, IReadOnlyList<SmearBand> bands, Color glint, float z)
        {
            _root = limb.Root;
            Vector2 toEnd = limb.End - limb.Root;
            float end = toEnd.magnitude;
            if (end < 1e-3f || sweep.Gone >= 1f)
            {
                return;
            }
            float tip = Mathf.Max((limb.Tip - limb.Root).magnitude, (limb.Heel - limb.Root).magnitude);
            _head = Mathf.Atan2(toEnd.y, toEnd.x) * Mathf.Rad2Deg;
            _degrees = sweep.Degrees;
            _shrink = Whip;
            _flat = 1f;
            _rise = 0f;
            if (sweep.Flat < 1f && Mathf.Abs(toEnd.x) > 0.1f)
            {
                // 地面と平行に回る輪: 手足は輪の横の端にある。足の高さを通るように、付け根からの傾きのぶん持ち上げる。
                _flat = sweep.Flat;
                _rise = toEnd.y / Mathf.Abs(toEnd.x);
                _head = toEnd.x > 0f ? 0f : 180f;
                _shrink = 1f;
                tip *= Mathf.Abs(toEnd.x) / end;
                end = Mathf.Abs(toEnd.x);
            }
            var random = new Noise(sweep.Seed);
            switch (sweep.Kind)
            {
                case SmearKind.Sheet:
                    Sheet(bands, end, tip * sweep.Reach, sweep.Gone, glint, z, ref random);
                    break;
                case SmearKind.Lines:
                    Lines(bands, end, tip * sweep.Reach, sweep.Gone, glint, z, ref random);
                    break;
                case SmearKind.Rush:
                    Rush(limb, bands, end * sweep.Reach, sweep.Gone, glint, z, ref random);
                    break;
                default:
                    Ghost(limb, before, bands, sweep.Gone, z, ref random);
                    break;
            }
        }

        // 面のオバケ: 帯ごとに 2〜3 本の、重なり合った弧の刃。外の刃ほど長く、尾の先が櫛の歯のように分かれる。
        private void Sheet(IReadOnlyList<SmearBand> bands, float end, float tip, float gone, Color glint, float z, ref Noise random)
        {
            float outermost = tip;
            for (int i = 0; i < bands.Count; i++)
            {
                SmearBand band = bands[i];
                float from = band.From * end;
                float to = band.To > 0f ? band.To * end : tip;
                int teeth = Mathf.Max(1, Mathf.RoundToInt((to - from) / (0.17f * tip)));
                float pitch = (to - from) / teeth;
                for (int k = 0; k < teeth; k++)
                {
                    float middle = from + pitch * (k + 0.5f);
                    float outer = Mathf.Clamp01(middle / outermost);
                    float length = Mathf.Lerp(0.40f, 0.96f, Mathf.Pow(outer, 1.6f)) * (0.84f + 0.26f * random.Next());
                    Blade(middle, pitch * 0.68f, 0f, length * (1f - gone), 1.8f, band, 0.56f + 0.18f * random.Next(), z);
                }
            }
            // いちばん外の縁を走る、明るい筋。
            Stroke(tip * 0.97f, tip * 0.020f, 0.02f, 0.80f * (1f - gone), glint, z, GlintLayer);
            Strands(tip, gone, glint, z, 4, ref random);
        }

        // 弧の線: いちばん外の帯に大きな三日月 1 枚と細い線、内の帯は細い線。手足から離れた所に残り、消えるほど細く短くなる。
        private void Lines(IReadOnlyList<SmearBand> bands, float end, float tip, float gone, Color glint, float z, ref Noise random)
        {
            float left = Mathf.Pow(1f - gone, 0.9f);
            for (int i = 0; i < bands.Count - 1; i++)
            {
                SmearBand band = bands[i];
                float middle = Mathf.Lerp(band.From, band.To, 0.7f) * end;
                float start = 0.06f + 0.34f * gone + 0.10f * random.Next();
                float length = Mathf.Lerp(0.34f, 0.72f, (i + 0.5f) / bands.Count) * (0.85f + 0.3f * random.Next()) * (1f - 0.35f * gone);
                Blade(middle, tip * (0.030f - 0.010f * i) * left, start, Mathf.Max(start + 0.05f, length), 1.3f, band, 0.7f, z);
            }
            SmearBand outer = bands[bands.Count - 1];
            float from = outer.From * end;
            float at = 0.02f + 0.30f * gone;
            Blade(Mathf.Lerp(from, tip, 0.52f), (tip - from) * 0.42f * left, at, 0.98f - 0.30f * gone, 1.5f, outer, 0.62f, z);
            Blade(from * 0.985f, tip * 0.012f * left, at + 0.16f, 0.70f - 0.2f * gone, 1.2f, outer, 0.6f, z);
            Stroke(tip * 0.985f, tip * 0.016f * left, at + 0.06f, 0.74f - 0.25f * gone, glint, z, GlintLayer);
            Strands(tip, gone, glint, z, 4, ref random);
        }

        // かすれた筆の線: 先より少し外を通る、細くて途切れた弧の束。
        private void Strands(float tip, float gone, Color color, float z, int count, ref Noise random)
        {
            for (int i = 0; i < count; i++)
            {
                float radius = tip * (1.035f + 0.032f * i + 0.012f * random.Next());
                float start = 0.02f + 0.26f * random.Next() + 0.25f * gone;
                float length = (0.26f + 0.42f * random.Next()) * (1f - 0.45f * gone);
                Stroke(radius, tip * (0.006f + 0.009f * random.Next()) * (1f - 0.55f * gone), start, start + length, color, z, GlintLayer);
            }
        }

        // 引き戻した跡: 前の絵の足先から今の足先へ、手足の色の筋。前の側がとがる。
        private void Ghost(in SmearLimb limb, in SmearLimb before, IReadOnlyList<SmearBand> bands, float gone, float z, ref Noise random)
        {
            for (int i = 0; i < bands.Count; i++)
            {
                SmearBand band = bands[i];
                bool outermost = i == bands.Count - 1;
                Vector2 now = outermost ? limb.Tip : Along(limb, 0.5f * (band.From + band.To));
                Vector2 then = outermost ? before.Tip : Along(before, 0.5f * (band.From + band.To));
                Vector2 path = then - now;
                float length = path.magnitude;
                if (length < 0.05f)
                {
                    continue;
                }
                Vector2 side = new Vector2(-path.y, path.x) / length;
                // 太い筋 1 本と、両わきの細い筋（長さをばらす）。
                for (int k = -1; k <= 1; k++)
                {
                    float at = k * (outermost ? 0.062f : 0.042f);
                    float start = (k == 0 ? 0.10f : 0.22f) + 0.12f * random.Next();
                    float stop = (k == 0 ? 1f : 0.80f - 0.22f * random.Next()) - 0.3f * gone;
                    Dart(now + path * start + side * at, now + path * Mathf.Max(start + 0.1f, stop) + side * (at * 0.5f),
                        (k == 0 ? 0.040f : 0.012f) * (outermost ? 1f : 0.7f) * (1f - 0.6f * gone), band, z);
                }
            }
        }

        // まっすぐな筋: 手足の先の幅の中から、尾の向きへ。出だしは手足の後ろに隠れるので、手足が後ろへ流れたように見える。
        // 真ん中の数本は手足の色、そのあいだと外側は細い白い線（体から離れた太い筋は、浮いた棒に見える）。
        private void Rush(in SmearLimb limb, IReadOnlyList<SmearBand> bands, float length, float gone, Color glint, float z, ref Noise random)
        {
            const int Count = 11;
            float angle = (_head + _degrees) * Mathf.Deg2Rad;
            var along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var side = new Vector2(-along.y, along.x);
            // 手のひらを立てた手や、つま先を上げた足でも、筋は手首・足首の太さから出す。
            Vector2 front = Vector2.Lerp(limb.End, limb.Tip, 0.35f);
            float left = 1f - gone;
            for (int i = 0; i < Count; i++)
            {
                float across = (i + 0.5f) / Count * 2f - 1f;                        // -1（片側）〜 1（反対側）
                float middle = 1f - Mathf.Abs(across);
                bool colored = i % 2 == 1;
                // 手足の色の筋は手足の幅の中、白い線はその外まで広がる。
                float wide = length * across * (colored ? 0.10f : 0.19f + 0.05f * random.Next());
                Vector2 from = front + side * wide + along * (length * ((colored ? -0.10f : 0.02f + 0.22f * random.Next()) + 0.30f * gone));
                Vector2 to = from + along * (length * (0.50f + 0.80f * middle + 0.40f * random.Next()) * (1f - 0.35f * gone));
                if (colored)
                {
                    SmearBand band = bands[bands.Count - 1 - i / 2 % bands.Count];
                    float half = length * (0.011f + 0.013f * middle) * left;
                    Straight(from, to, half, band.Shade, z, ShadeLayer, false);
                    Straight(from, Vector2.Lerp(from, to, 0.7f), half * 0.72f, band.Lit, z, LitLayer, false);
                }
                else
                {
                    Straight(from, to, length * (0.004f + 0.005f * random.Next()) * left, glint, z, GlintLayer, false);
                }
            }
        }

        private static Vector2 Along(in SmearLimb limb, float at)
        {
            return at < 0.5f ? Vector2.Lerp(limb.Root, limb.Joint, at * 2f) : Vector2.Lerp(limb.Joint, limb.End, at * 2f - 1f);
        }

        // 弧の刃 1 枚。radius は真ん中の半径、half は半分の幅、start〜stop は弧の割合（0 = 手足、1 = 尾）。lit は明るい面の長さの割合。
        private void Blade(float radius, float half, float start, float stop, float sharp, in SmearBand band, float lit, float z)
        {
            Arc(radius, half, start, stop, sharp, band.Line, z, LineLayer, true);
            Arc(radius, half, start, stop, sharp, band.Shade, z, ShadeLayer, false);
            // 明るい面は、外の縁に寄せる（内の縁に影が残る）。
            Arc(radius + half * 0.16f, half * 0.78f, start, start + (stop - start) * lit, sharp, band.Lit, z, LitLayer, false);
        }

        private void Stroke(float radius, float half, float start, float stop, Color color, float z, int layer)
        {
            Arc(radius, half, start, stop, 0.9f, color, z, layer, false);
        }

        // 両端のとがった弧の帯。start が 0 なら、手足の側はとがらせずに、そのままの幅で始める（手足の後ろに隠れる）。
        private void Arc(float radius, float half, float start, float stop, float sharp, Color color, float z, int layer, bool outline)
        {
            int steps = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(_degrees) * (stop - start) / StepDegrees));
            int first = _vertices.Count;
            float depth = z - layer * LayerGap;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float body = 1f - Mathf.Pow(u, sharp);
                if (start > 0f)
                {
                    body *= Mathf.Clamp01(u / 0.22f) * (2f - Mathf.Clamp01(u / 0.22f));
                }
                float at = Mathf.Lerp(start, stop, u);
                float angle = (_head + _degrees * at) * Mathf.Deg2Rad;
                float shrink = Mathf.Lerp(1f, _shrink, Mathf.Pow(at, 1.25f));
                var outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 back = new Vector2(-outward.y, outward.x) * Mathf.Sign(_degrees);
                if (_flat < 1f)
                {
                    outward.y *= _flat;
                    back.y *= _flat;
                }
                Vector2 middle = _root + outward * (radius * shrink) + Vector2.up * (_rise * radius);
                float w = half * shrink * body;
                // 輪郭線は、尾の先へも伸ばす。
                Vector2 tail = back * (u * u);
                Add(middle + outward * w, depth, color, outline ? (outward + tail).normalized : Vector2.zero);
                Add(middle - outward * w, depth, color, outline ? (tail - outward).normalized : Vector2.zero);
            }
            Strip(first, steps);
        }

        // まっすぐな筋 1 本（from の側が太く、to がとがる）。
        private void Dart(Vector2 from, Vector2 to, float half, in SmearBand band, float z)
        {
            Straight(from, to, half, band.Line, z, LineLayer, true);
            Straight(from, to, half, band.Shade, z, ShadeLayer, false);
            Straight(from, Vector2.Lerp(from, to, 0.6f), half * 0.7f, band.Lit, z, LitLayer, false);
        }

        private void Straight(Vector2 from, Vector2 to, float half, Color color, float z, int layer, bool outline)
        {
            const int Steps = 5;
            Vector2 along = (to - from).normalized;
            var side = new Vector2(-along.y, along.x);
            int first = _vertices.Count;
            float depth = z - layer * LayerGap;
            for (int i = 0; i <= Steps; i++)
            {
                float u = i / (float)Steps;
                float w = half * Mathf.Clamp01(u / 0.2f + 0.15f) * (1f - Mathf.Pow(u, 1.6f));
                Vector2 middle = Vector2.LerpUnclamped(from, to, u);
                Vector2 tail = along * (u * u);
                Add(middle + side * w, depth, color, outline ? (side + tail).normalized : Vector2.zero);
                Add(middle - side * w, depth, color, outline ? (tail - side).normalized : Vector2.zero);
            }
            Strip(first, Steps);
        }

        private void Add(Vector2 at, float z, Color color, Vector2 push)
        {
            _vertices.Add(new Vector3(at.x, at.y, z));
            _colors.Add(color);
            _push.Add(push);
        }

        private void Strip(int first, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                int a = first + i * 2;
                _triangles.Add(a);
                _triangles.Add(a + 1);
                _triangles.Add(a + 2);
                _triangles.Add(a + 2);
                _triangles.Add(a + 1);
                _triangles.Add(a + 3);
            }
        }

        // 決まった並びの数（0〜1）。絵ごとに同じ形になる。
        private struct Noise
        {
            private uint _state;

            public Noise(int seed)
            {
                _state = 0x9E3779B9u ^ ((uint)seed * 2654435761u);
            }

            public float Next()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return (_state & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
