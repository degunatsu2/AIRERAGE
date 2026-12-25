using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 斜めの札（SlantedPlate）と同じ傾きの平行四辺形に切り抜いた絵（キャラクター選択の名前の札の顔）。絵は傾けず、形だけを切る。
    /// 右の端の細い所は、だんだん透けて札に溶け込む（髪の先が、切り口で断ち切れて見えないように。Fade）。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SlantedPicture : MaskableGraphic
    {
        [SerializeField] private Texture _texture;
        [Tooltip("傾き（SlantedPlate と同じ。高さに対する、上の辺の右へのずれの割合）")]
        [SerializeField] private float _slant = 0.35f;

        [Tooltip("右の端で透けていく幅（絵の幅の割合。0 なら透けない）")]
        [SerializeField, Range(0f, 0.5f)] private float _fade;

        public override Texture mainTexture => _texture != null ? _texture : s_WhiteTexture;

        public Texture Picture => _texture;

        public void Configure(Texture texture, float slant, float fade = 0f)
        {
            _texture = texture;
            _slant = slant;
            _fade = fade;
            raycastTarget = false;
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float shift = r.height * _slant;
            float inner = r.width > 0f ? shift / r.width : 0f;
            Color clear = color;
            clear.a = 0f;
            // 斜めの辺に平行な線で区切る（v = 0 左の辺 → 1 右の辺）。
            void Column(float v, Color shade)
            {
                float u = v * (1f - inner);
                vh.AddVert(new Vector2(r.xMin + r.width * u, r.yMin), shade, new Vector2(u, 0f));
                vh.AddVert(new Vector2(r.xMin + r.width * (u + inner), r.yMax), shade, new Vector2(u + inner, 1f));
            }
            Column(0f, color);
            if (_fade > 0f)
            {
                Column(1f - _fade, color);
            }
            Column(1f, _fade > 0f ? clear : color);
            for (int i = 0; i + 3 < vh.currentVertCount; i += 2)
            {
                vh.AddTriangle(i, i + 2, i + 3);
                vh.AddTriangle(i, i + 3, i + 1);
            }
            UiEdgeSmoothing.Apply(vh, this);
        }
    }
}
