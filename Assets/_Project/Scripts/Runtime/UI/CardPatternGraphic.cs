using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メニュー（uGUI）の斜めの札の上に、プレイヤーの札の模様（L-2。CardPatterns）を重ねる。形は SlantedPlate と同じ平行四辺形
    /// （上の辺が右へずれる。ずれは高さ × Slant）で、縁の内側 Inset だけ小さくする。模様は 1 単位 UnitPixels ピクセルで並べる。
    /// 無地・模様なしは何も描かない。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CardPatternGraphic : MaskableGraphic
    {
        [Tooltip("斜めのずれ（高さに対する割合。重ねる SlantedPlate と同じ値）")]
        [SerializeField] private float _slant = 0.35f;
        [Tooltip("縁の内側に入れる幅（ピクセル。札の縁の線を隠さない）")]
        [SerializeField] private float _inset = 3f;
        [Tooltip("模様の 1 単位のピクセル")]
        [SerializeField] private float _unitPixels = 22f;

        private PatternDef _pattern;
        private Texture2D _tile;

        /// <summary>今の模様（なければ null）。</summary>
        public PatternDef Pattern => _pattern;

        public override Texture mainTexture => _tile != null ? _tile : s_WhiteTexture;

        /// <summary>形を決める（ビルダーから）。</summary>
        public void Configure(float slant, float inset, float unitPixels)
        {
            _slant = slant;
            _inset = Mathf.Max(0f, inset);
            _unitPixels = Mathf.Max(1f, unitPixels);
            SetVerticesDirty();
        }

        /// <summary>模様 pattern を、模様の色・透明度 alpha で出す（null か無地なら消す）。</summary>
        public void SetPattern(PatternDef pattern, float alpha)
        {
            bool plain = pattern == null || pattern.Shape == CardPatternShape.Plain;
            _pattern = plain ? null : pattern;
            _tile = plain ? null : CardPatterns.Tile(pattern.Shape);
            color = plain ? Color.clear : CardPatterns.ToColor(pattern.Ink, alpha);
            SetMaterialDirty();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_pattern == null || _tile == null)
            {
                return;
            }
            Rect r = GetPixelAdjustedRect();
            float shift = r.height * _slant;
            float d = _inset;
            float side = d * Mathf.Sqrt(1f + _slant * _slant);
            // SlantedPlate と同じ角（左下・右下・右上・左上）。
            var corners = new[]
            {
                new Vector2(r.xMin + side + d * _slant, r.yMin + d), new Vector2(r.xMax - shift - side + d * _slant, r.yMin + d),
                new Vector2(r.xMax - side - d * _slant, r.yMax - d), new Vector2(r.xMin + shift + side - d * _slant, r.yMax - d),
            };
            float tile = _unitPixels * CardPatterns.UnitsPerTile;
            Color32 c = color;
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = corners[i];
                vh.AddVert(p, c, new Vector2((p.x - r.xMin) / tile, (p.y - r.yMin) / tile));
            }
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }
}
