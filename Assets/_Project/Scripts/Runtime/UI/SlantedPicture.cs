using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 斜めの札（SlantedPlate）と同じ傾きの平行四辺形に切り抜いた絵（キャラクター選択の名前の札の顔）。絵は傾けず、形だけを切る。
    /// 後ろに、左から右へのグラデーションの地の色を敷く。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SlantedPicture : MaskableGraphic
    {
        [SerializeField] private Texture _texture;
        [Tooltip("傾き（SlantedPlate と同じ。高さに対する、上の辺の右へのずれの割合）")]
        [SerializeField] private float _slant = 0.35f;

        public override Texture mainTexture => _texture != null ? _texture : s_WhiteTexture;

        public Texture Picture => _texture;

        public void Configure(Texture texture, float slant)
        {
            _texture = texture;
            _slant = slant;
            raycastTarget = false;
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float shift = r.height * _slant;
            float inner = r.width > 0f ? shift / r.width : 0f;
            vh.AddVert(new Vector2(r.xMin, r.yMin), color, new Vector2(0f, 0f));
            vh.AddVert(new Vector2(r.xMax - shift, r.yMin), color, new Vector2(1f - inner, 0f));
            vh.AddVert(new Vector2(r.xMax, r.yMax), color, new Vector2(1f, 1f));
            vh.AddVert(new Vector2(r.xMin + shift, r.yMax), color, new Vector2(inner, 1f));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(0, 2, 3);
            UiEdgeSmoothing.Apply(vh, this);
        }
    }
}
