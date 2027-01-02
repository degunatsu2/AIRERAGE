using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>タブの文字の色: 今のタブは白、ほかは墨を薄くした色（TabBlade）。画面が文字に付けた色は使わない。</summary>
    [RequireComponent(typeof(Text))]
    public sealed class TabInk : BaseMeshEffect
    {
        [SerializeField] private TabBlade _blade;
        [SerializeField] private int _index;

        public void Configure(TabBlade blade, int index)
        {
            _blade = blade;
            _index = index;
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || _blade == null)
            {
                return;
            }
            Color32 ink = _blade.Current == _index ? Color.white : Color.Lerp(Skin.PaperDim, Skin.Ink, 0.66f);
            UIVertex vertex = default;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                vertex.color = ink;
                vh.SetUIVertex(vertex, i);
            }
        }
    }
}
