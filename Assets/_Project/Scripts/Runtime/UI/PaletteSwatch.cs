using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 色違い（V-14）の見本: 衣装の主な色（CharacterPalettes.SwatchOf）に色違いを当てた色の、斜めの小さな札の並びと名前。
    /// ショップの COLORS のタブ（いつもの色と並べる）と、キャラクター選択の右の表示に出す。表示だけ。
    /// </summary>
    public sealed class PaletteSwatch : MonoBehaviour
    {
        [SerializeField] private SlantedPlate[] _chips = new SlantedPlate[0];
        [SerializeField] private Text _label;

        /// <summary>今の色（テスト用。出している札の数だけ）。</summary>
        public Color[] Colors { get; private set; } = new Color[0];

        /// <summary>出している名前（テスト用）。</summary>
        public string LabelText => _label != null ? _label.text : string.Empty;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(SlantedPlate[] chips, Text label)
        {
            _chips = chips ?? new SlantedPlate[0];
            _label = label;
        }

        /// <summary>衣装 costume の色違い palette の見本を出す（色違いのない衣装なら札を隠して名前だけ）。</summary>
        public void Show(CharacterCostume costume, int palette, string label)
        {
            Color[] swatch = CharacterPalettes.SwatchOf(costume);
            Colors = new Color[Mathf.Min(swatch.Length, _chips.Length)];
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
                    Colors[i] = CharacterPalettes.Apply(swatch[i], palette);
                    _chips[i].color = Colors[i];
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
