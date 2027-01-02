using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 色違い（V-14）の見本: 色違いを当てた衣装の主な色（CharacterPalettes.SwatchOf。人型の 3D モデルは髪・目・肌も）の、斜めの小さな札の並びと名前。
    /// ショップの COLORS のタブ（いつもの色と並べる）と、キャラクター選択の右の表示に出す。表示だけ。
    /// </summary>
    public sealed class PaletteSwatch : MonoBehaviour
    {
        [SerializeField] private SlantedPlate[] _chips = new SlantedPlate[0];
        [SerializeField] private Text _label;
        [Tooltip("札の並びの全体の幅と、札の間")]
        [SerializeField] private float _width = 266f;
        [SerializeField] private float _gap = 6f;

        /// <summary>今の色（テスト用。出している札の数だけ）。</summary>
        public Color[] Colors { get; private set; } = new Color[0];

        /// <summary>出している名前（テスト用）。</summary>
        public string LabelText => _label != null ? _label.text : string.Empty;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(SlantedPlate[] chips, Text label, float width, float gap)
        {
            _width = width;
            _gap = gap;
            _chips = chips ?? new SlantedPlate[0];
            _label = label;
        }

        /// <summary>衣装 costume の色違い palette の見本を出す（色違いのない衣装なら札を隠して名前だけ）。</summary>
        public void Show(CharacterCostume costume, int palette, string label)
        {
            Color[] swatch = CharacterPalettes.SwatchOf(costume, palette);
            Colors = new Color[Mathf.Min(swatch.Length, _chips.Length)];
            // 色の数が違っても、並び全体の幅は同じにする。
            float chip = Colors.Length > 0 ? (_width - _gap * (Colors.Length - 1)) / Colors.Length : 0f;
            for (int i = 0; i < _chips.Length; i++)
            {
                if (_chips[i] == null)
                {
                    continue;
                }
                bool shown = i < Colors.Length;
                _chips[i].gameObject.SetActive(shown);
                if (shown)
                {
                    Colors[i] = swatch[i];
                    _chips[i].color = Colors[i];
                    RectTransform rect = _chips[i].rectTransform;
                    rect.sizeDelta = new Vector2(chip, rect.sizeDelta.y);
                    rect.anchoredPosition = new Vector2(i * (chip + _gap), rect.anchoredPosition.y);
                }
            }
            if (_label != null)
            {
                _label.text = label ?? string.Empty;
                _label.font = GameFonts.Switch(_label.font, Loc.Japanese);
            }
        }
    }
}
