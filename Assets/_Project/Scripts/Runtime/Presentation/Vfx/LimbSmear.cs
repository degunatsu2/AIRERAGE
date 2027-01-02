using System;
using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Presentation.Vfx
{
    /// <summary>
    /// コマ打ちの動きの「オバケ」を、今の骨の位置から作って見せる（docs/26 8.8）。どの絵にどう出すかは動きのデータ、形は SmearShape が決める。
    /// 絵が変わったときだけ作り直し、体と一緒に動く。位置は手足と同じ奥行きで決め、描くときは体のいちばん奥より後ろにする（顔や体を隠さない。
    /// シェーダー Airerage/AnimeSmear）。
    /// </summary>
    [Serializable]
    public sealed class LimbSmear
    {
        /// <summary>手足の色の帯 1 本（衣装の境目。From と To は、付け根が 0、手首・足首が 1。To が 0 なら先まで）。</summary>
        [Serializable]
        public struct Band
        {
            public ColorRole Role;
            public float From;
            public float To;
        }

        /// <summary>手足 1 本の骨。Tip と Heel は、つま先（指先）とかかと（親指の付け根）の、骨 TipBone・End の軸での位置。</summary>
        [Serializable]
        public struct Limb
        {
            public Transform Root;
            public Transform Joint;
            public Transform End;
            public Transform TipBone;
            public Vector3 Tip;
            public Vector3 Heel;
        }

        // 影の面の色を、輪郭線の色にするときの明るさの割合（HumanoidModelView の輪郭線と同じ）。
        private const float LineLightness = 0.64f;

        // 使う三角形の数の目安。初めに確保しておき、試合の間は増やさない。
        private const int Capacity = 2048;

        [SerializeField] private MeshFilter _filter;
        [Tooltip("左脚・右脚・左腕・右腕（SmearSweep.Limb の順）")]
        [SerializeField] private Limb[] _limbs = Array.Empty<Limb>();
        [Tooltip("左脚の色の帯（装具などで左右の色が違うので、脚は 1 本ずつ持つ）")]
        [SerializeField] private Band[] _leg = Array.Empty<Band>();
        [SerializeField] private Band[] _legRight = Array.Empty<Band>();
        [SerializeField] private Band[] _arm = Array.Empty<Band>();

        [NonSerialized] private SmearShape _shape;
        [NonSerialized] private Mesh _mesh;
        [NonSerialized] private Transform _space;
        [NonSerialized] private SmearLimb[] _now;
        [NonSerialized] private SmearLimb[] _before;
        [NonSerialized] private float[] _depth;
        [NonSerialized] private SmearBand[] _legColors;
        [NonSerialized] private SmearBand[] _legRightColors;
        [NonSerialized] private SmearBand[] _armColors;
        [NonSerialized] private int _palette = -1;

        /// <summary>今描いている三角形の数（テスト用）。</summary>
        public int TriangleCount { get; private set; }

        public MeshFilter Filter => _filter;

        public void Configure(MeshFilter filter, Limb[] limbs, Band[] leg, Band[] legRight, Band[] arm)
        {
            _filter = filter;
            _limbs = limbs;
            _leg = leg;
            _legRight = legRight;
            _arm = arm;
        }

        /// <summary>
        /// 新しい絵 cell のオバケを作る（骨をその絵の姿勢にした後に呼ぶ）。facing は見た目の向き、palette は色違いの番号。
        /// </summary>
        public void Draw(HumanoidMotion.Cell cell, int facing, int palette)
        {
            if (_filter == null || _limbs.Length < 4)
            {
                return;
            }
            Prepare(palette);
            for (int i = 0; i < _limbs.Length; i++)
            {
                _before[i] = _now[i];
                _now[i] = Read(_space, _limbs[i], out _depth[i]);
            }
            if (cell.Sweeps.Length == 0)
            {
                Clear();
                return;
            }
            _shape.Clear();
            foreach (SmearSweep data in cell.Sweeps)
            {
                // 動きのデータは右向き。左向きでは、左右の手足が入れ替わり、角度も反対になる。
                SmearSweep sweep = data;
                int limb = facing > 0 ? data.Limb : data.Limb ^ 1;
                sweep.Degrees = data.Degrees * facing;
                _shape.Add(sweep, _now[limb], _before[limb], limb == 0 ? _legColors : limb == 1 ? _legRightColors : _armColors, Color.white, _depth[limb]);
            }
            Upload();
        }

        private void Upload()
        {
            _mesh.Clear();
            _mesh.SetVertices(_shape.Vertices);
            _mesh.SetColors(_shape.Colors);
            _mesh.SetUVs(0, _shape.Push);
            _mesh.SetTriangles(_shape.Triangles, 0);
            TriangleCount = _shape.Triangles.Count / 3;
        }

        /// <summary>オバケを消す。</summary>
        public void Clear()
        {
            if (TriangleCount > 0)
            {
                _mesh.Clear();
                TriangleCount = 0;
            }
        }

        public void Destroy()
        {
            if (_mesh != null)
            {
                UnityEngine.Object.Destroy(_mesh);
                _mesh = null;
            }
        }

        /// <summary>使う物を作っておく（試合の途中で作ると、そこで画面が引っかかる）。</summary>
        public void Prepare(int palette)
        {
            if (_filter == null)
            {
                return;
            }
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Smear", hideFlags = HideFlags.HideAndDontSave };
                _mesh.MarkDynamic();
                _filter.sharedMesh = _mesh;
                _space = _filter.transform;
                _shape = new SmearShape(Capacity);
                _now = new SmearLimb[_limbs.Length];
                _before = new SmearLimb[_limbs.Length];
                _depth = new float[_limbs.Length];
                _legColors = new SmearBand[_leg.Length];
                _legRightColors = new SmearBand[_legRight.Length];
                _armColors = new SmearBand[_arm.Length];
                // 網へ写す処理は、初めて呼んだときに引っかかりやすい。ここで一度、空のまま写しておく。
                Upload();
            }
            if (palette != _palette)
            {
                _palette = palette;
                CharacterLook look = CharacterLooks.Of(palette);
                Paint(_leg, _legColors, look);
                Paint(_legRight, _legRightColors, look);
                Paint(_arm, _armColors, look);
            }
        }

        private static void Paint(Band[] bands, SmearBand[] colors, CharacterLook look)
        {
            for (int i = 0; i < bands.Length; i++)
            {
                Color lit = look[bands[i].Role];
                Color shade = CharacterLooks.ShadeOf(lit, bands[i].Role);
                Vector3 line = OkLab.From(shade);
                line.x *= LineLightness;
                colors[i] = new SmearBand { From = bands[i].From, To = bands[i].To, Lit = lit, Shade = shade, Line = OkLab.ToColor(line) };
            }
        }

        private static SmearLimb Read(Transform space, in Limb limb, out float depth)
        {
            Vector3 root = space.InverseTransformPoint(limb.Root.position);
            Vector3 joint = space.InverseTransformPoint(limb.Joint.position);
            Vector3 end = space.InverseTransformPoint(limb.End.position);
            Vector3 tip = space.InverseTransformPoint(limb.TipBone.TransformPoint(limb.Tip));
            Vector3 heel = space.InverseTransformPoint(limb.End.TransformPoint(limb.Heel));
            depth = (joint.z + end.z + tip.z) / 3f;
            return new SmearLimb { Root = root, Joint = joint, End = end, Tip = tip, Heel = heel };
        }
    }
}
