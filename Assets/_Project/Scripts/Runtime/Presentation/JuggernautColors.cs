using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// JUGGERNAUT の戦車と、技で使う物（砲弾・地雷・ヘリコプター）の塗装の色（docs/13 3.37・3.42）。シェーダー Airerage/CharacterLit の色の欄に、
    /// 色違い（CharacterPalettes）とプレイヤーの色を入れる。
    /// </summary>
    public static class JuggernautColors
    {
        public static readonly Color Paint = new Color(0.37f, 0.47f, 0.23f);
        public static readonly Color Paint2 = new Color(0.22f, 0.29f, 0.155f);
        public static readonly Color Mark = new Color(0.94f, 0.88f, 0.7f);

        private static readonly int PaintId = Shader.PropertyToID("_PaintColor");
        private static readonly int Paint2Id = Shader.PropertyToID("_PaintColor2");
        private static readonly int MarkId = Shader.PropertyToID("_MarkColor");
        private static readonly int IdentId = Shader.PropertyToID("_IdentColor");
        private static readonly int RimId = Shader.PropertyToID("_RimColor");

        /// <summary>いつもの塗装に、色違い palette とプレイヤーの色 owner を当てて block に入れる。</summary>
        public static void Fill(MaterialPropertyBlock block, int palette, Color owner) => Fill(block, Paint, Paint2, Mark, palette, owner);

        /// <summary>塗装の色を指定して block に入れる。</summary>
        public static void Fill(MaterialPropertyBlock block, Color paint, Color paint2, Color mark, int palette, Color owner)
        {
            block.SetColor(PaintId, CharacterPalettes.Apply(paint, palette));
            block.SetColor(Paint2Id, CharacterPalettes.Apply(paint2, palette));
            block.SetColor(MarkId, CharacterPalettes.Apply(mark, palette));
            block.SetColor(IdentId, owner);
            block.SetColor(RimId, Color.Lerp(Color.white, owner, 0.75f));
        }
    }
}
