using UnityEngine;
using UnityEngine.EventSystems;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 技の説明の Q・E・R の列（docs/23 T10-13）: クリックすると、その技から見本を見せ直す。ボタンにしない（選ばれて決定の操作を
    /// 奪わないように）。
    /// </summary>
    public sealed class SkillPreviewColumn : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private CharacterSelectScreen _screen;
        [Tooltip("技の番号（Q が 0）")]
        [SerializeField] private int _slot;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(CharacterSelectScreen screen, int slot)
        {
            _screen = screen;
            _slot = slot;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_screen != null && eventData.button == PointerEventData.InputButton.Left)
            {
                _screen.PreviewSkill(_slot);
            }
        }
    }
}
