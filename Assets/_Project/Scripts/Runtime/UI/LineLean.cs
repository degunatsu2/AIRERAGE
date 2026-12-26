using System.Collections.Generic;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 何行かの文を、斜めの札の辺に沿わせる（docs/15 6.84）: 行ごとに、札の傾きの分だけ横へずらす（上の行ほど右）。字は傾けないので読みやすさは
    /// 変わらず、平行四辺形の札の中を余白なく使える。
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class LineLean : BaseMeshEffect
    {
        [Tooltip("傾き（高さ 1 に対する横のずれ）")]
        [SerializeField] private float _lean = Skin.Lean;

        /// <summary>傾きを決める（シーンのビルダー用）。</summary>
        public void Configure(float lean)
        {
            _lean = lean;
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            var text = graphic as Text;
            if (!IsActive() || text == null || vh.currentVertCount < 4)
            {
                return;
            }
            IList<UILineInfo> lines = text.cachedTextGenerator.lines;
            float unit = 1f / Mathf.Max(0.0001f, text.pixelsPerUnit);
            float middle = text.rectTransform.rect.center.y;
            UIVertex vertex = default;
            // 文字の網は 1 文字につき頂点 4 つ。
            for (int i = 0; i + 3 < vh.currentVertCount; i += 4)
            {
                float y = 0f;
                for (int k = 0; k < 4; k++)
                {
                    vh.PopulateUIVertex(ref vertex, i + k);
                    y += vertex.position.y * 0.25f;
                }
                float shift = (LineOf(lines, y, unit) - middle) * _lean;
                for (int k = 0; k < 4; k++)
                {
                    vh.PopulateUIVertex(ref vertex, i + k);
                    vertex.position.x += shift;
                    vh.SetUIVertex(vertex, i + k);
                }
            }
        }

        // 高さ y の文字がある行の、真ん中の高さ。
        private static float LineOf(IList<UILineInfo> lines, float y, float unit)
        {
            float best = y;
            float near = float.MaxValue;
            for (int i = 0; i < lines.Count; i++)
            {
                float center = (lines[i].topY - lines[i].height * 0.5f) * unit;
                float away = Mathf.Abs(center - y);
                if (away < near)
                {
                    near = away;
                    best = center;
                }
            }
            return best;
        }
    }
}
