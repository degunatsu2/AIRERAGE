using System.Collections.Generic;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 札（SlantedPlate）の上の文字と印の色を、札の面の明るさに合わせる（docs/15 6.84）。画面のコードは、いつも「暗い札の上の色」（白と、画面の色）で
    /// 塗るだけでよい。面が紙なら、白い文字は墨に、色の文字は紙の上でも読める濃さにし、面が画面の色なら、どの文字も墨か白にする。
    /// 文字の網（頂点の色）を描くときに直すので、色を変えるコードも、画面の切り替えの写しも、そのまま動く。
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class PlateInk : BaseMeshEffect
    {
        /// <summary>面の種類。</summary>
        public enum Face
        {
            /// <summary>暗い面（墨）。</summary>
            Dark,
            /// <summary>紙（白っぽい、色みのない明るい面）。</summary>
            Paper,
            /// <summary>色の付いた明るい面（画面の色）。</summary>
            Bright,
        }

        // 紙の上の文字の明るさの上限（色みを残して、これより暗くする）。印は文字より明るくてよい。
        private const float TextLight = 0.4f;
        private const float MarkLight = 0.62f;

        private static readonly List<PlateInk> Found = new List<PlateInk>();

        [Tooltip("文字でなく印（絵や記号）か。紙の上でも、元の色に近い明るさで見せる")]
        [SerializeField] private bool _mark;
        // 札の面と文字の間に流れ込んでいる色（濃さ 0 なら、ない）。画面の切り替えの写しにも引き継ぐために残す。
        [SerializeField, HideInInspector] private Color _under = Color.clear;

        private SlantedPlate _plate;

        private SlantedPlate Plate
        {
            get
            {
                if (_plate == null)
                {
                    _plate = GetComponentInParent<SlantedPlate>(true);
                }
                return _plate;
            }
        }

        /// <summary>graphic に付ける（付いていればそのまま）。mark は、文字でなく印か。</summary>
        public static void Attach(Graphic graphic, bool mark = false)
        {
            PlateInk ink = graphic.GetComponent<PlateInk>();
            if (ink == null)
            {
                ink = graphic.gameObject.AddComponent<PlateInk>();
            }
            ink._mark = mark;
        }

        /// <summary>
        /// 札の面の上に別の色 face が流れ込んで、文字がその上に載っている間の、文字の下の色（キャラクター選択の選んだ札。濃さ 0 で札の面に戻す）。
        /// </summary>
        public void SetUnder(Color face)
        {
            if (face == _under)
            {
                return;
            }
            _under = face;
            if (graphic != null)
            {
                graphic.SetVerticesDirty();
            }
        }

        /// <summary>今の文字の下の面の種類（札がなければ暗い面）。</summary>
        public Face Kind => _under.a > 0.5f ? KindOf(_under) : Plate != null ? KindOf(Plate.color) : Face.Dark;

        /// <summary>面の色 face の種類。</summary>
        public static Face KindOf(Color face)
        {
            if (face.a < 0.5f || Light(face) <= 0.46f)
            {
                return Face.Dark;
            }
            return Chroma(face) < 0.16f ? Face.Paper : Face.Bright;
        }

        /// <summary>暗い面の上の色 c を、種類 kind の面の上の色に直す。light は、紙の上の色の明るさの上限。</summary>
        public static Color On(Face kind, Color c, float light)
        {
            if (kind == Face.Dark)
            {
                return c;
            }
            float own = Light(c);
            if (kind == Face.Bright)
            {
                // 色の面の上: 明るい文字は墨。
                return own > 0.35f ? With(Skin.Ink, c.a) : c;
            }
            float strong = Mathf.InverseLerp(0.06f, 0.3f, Chroma(c));
            if (own <= light && strong > 0f)
            {
                return c;
            }
            Color dark = own > light ? c * (light / own) : c;
            return With(Color.Lerp(own > 0.35f ? Skin.Ink : c, dark, strong), c.a);
        }

        /// <summary>plate の上の文字と印を描き直す（面の種類が変わったとき）。</summary>
        public static void Refresh(SlantedPlate plate)
        {
            plate.GetComponentsInChildren(true, Found);
            foreach (PlateInk ink in Found)
            {
                if (ink.graphic != null)
                {
                    ink.graphic.SetVerticesDirty();
                }
            }
            Found.Clear();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            SlantedPlate plate = Plate;
            if (!IsActive() || plate == null)
            {
                return;
            }
            Face kind = Kind;
            if (kind == Face.Dark)
            {
                return;
            }
            float light = _mark ? MarkLight : TextLight;
            UIVertex vertex = default;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                vertex.color = On(kind, vertex.color, light);
                vh.SetUIVertex(vertex, i);
            }
        }

        private static float Light(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        private static float Chroma(Color c) => Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));

        private static Color With(Color c, float a) => new Color(c.r, c.g, c.b, a);

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            _plate = null;
        }
    }
}
