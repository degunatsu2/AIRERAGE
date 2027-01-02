using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 結果の画面の札の絵（docs/15 6.84。並べ方と数は ResultsView、後ろの大きな面は ResultAct）。平らな色の面だけで描く。座標は、とくに書かないものは
    /// 札の真ん中が原点で、上が正。
    /// </summary>
    public static class ResultBlade
    {
        /// <summary>1 位の札の傾きと、縁の太さ。</summary>
        public const float Lean = 0.1f;
        public const float Edge = 14f;

        private const float HeroCut = 0.075f;
        // 色の面と墨の面の境目の傾き。
        public const float Slope = 0.11f;

        /// <summary>ページの見出しの札。on は選んでいる札（金の面）。</summary>
        public static void Tab(ShapeBrush b, float width, float height, bool on)
        {
            float edge = on ? 5f : 4f;
            HudSkin.EdgePlate(b, width - height * Skin.Lean, height, on ? Skin.Gold : Skin.Ink, on ? Color.white : Skin.Gold, new Vector2(-edge, -edge), 0.2f);
        }

        /// <summary>
        /// 1 位の札（四角の大きさ width × height）: 墨の面の上に、人の色の面。色の面には sun から広がる光の筋（turn 度ぶん回る。flash は筋の光り
        /// 0〜1）、下の墨の面には大きな文字 word の模様。field は、色の面の下の端の高さ（札の真ん中の x での y）。
        /// </summary>
        public static void Hero(ShapeBrush b, float width, float height, Color color, Vector2 sun, float field, float turn, float flash, string word)
        {
            float face = width - height * Lean;
            HudSkin.EdgePlate(b, face, height, Skin.Ink, color, new Vector2(-Edge, -Edge), HeroCut, Lean);
            b.Save();
            Skin.ClipBlade(b, face, height, Lean, HeroCut);
            if (!string.IsNullOrEmpty(word))
            {
                float size = (field + height * 0.5f) * 0.62f;
                Skin.WordTexture(b, word, width, height, size, 60f, -size * 0.12f, Skin.InkLift, Lean);
            }
            float half = width * 0.5f + 20f;
            b.Save();
            b.ClipHalf(new Vector2(0f, field), new Vector2(-Slope, 1f));
            b.Rect(0f, 0f, width + 60f, height + 40f, Color.Lerp(color, Skin.Ink, 0.46f));
            Color ray = Color.Lerp(Color.Lerp(color, Skin.Ink, 0.22f), Color.white, 0.5f * flash);
            for (int i = 0; i < 12; i++)
            {
                float a = turn + i * 30f;
                b.Triangle(sun, sun + ShapeBrush.Direction(a) * 1000f, sun + ShapeBrush.Direction(a + 15f) * 1000f, ray);
            }
            b.Restore();
            FieldEdge(b, half, color, field);
            b.Restore();
        }

        /// <summary>1 位の札の、色の面と墨の面の境目の 2 本の線だけ（色の面に立つ 3D モデルの、足もとの上に重ねる）。</summary>
        public static void HeroEdge(ShapeBrush b, float width, float height, Color color, float field)
        {
            b.Save();
            Skin.ClipBlade(b, width - height * Lean, height, Lean, HeroCut);
            FieldEdge(b, width * 0.5f + 20f, color, field);
            b.Restore();
        }

        private static void FieldEdge(ShapeBrush b, float half, Color color, float field)
        {
            var left = new Vector2(-half, field - half * Slope);
            var right = new Vector2(half, field + half * Slope);
            b.Line(left, right, 9f, Color.white);
            b.Line(left + new Vector2(0f, -15f), right + new Vector2(0f, -15f), 4f, color);
        }

        /// <summary>順位の札: 金・銀・銅・鉄の色の斜めの面に、墨の数字。size は面の高さ。</summary>
        public static void Place(ShapeBrush b, float size, string number, int place)
        {
            float edge = Mathf.Max(2f, size * 0.06f);
            HudSkin.EdgePlate(b, size, size, HudGlyphs.Metal(place), Skin.Ink, new Vector2(-edge, -edge), 0f, Lean * 1.6f);
            b.Save();
            b.Lean(Lean * 1.6f);
            b.Text(number, 0f, -size * 0.32f, size * 0.64f, 0.5f, Skin.Ink, 0f);
            b.Restore();
        }

        /// <summary>表の地（四角。右下の角だけ切る。左と下に金の縁）。</summary>
        public static void Table(ShapeBrush b, float width, float height)
        {
            HudSkin.EdgePlate(b, width, height, Skin.Ink, Skin.Gold, new Vector2(-8f, -8f), 0.05f, 0f);
        }

        /// <summary>表の列の見出しの面: 人の色の刃。left は左の端、bottom は下の辺。</summary>
        public static void Column(ShapeBrush b, float left, float bottom, float width, float height, Color color, bool own)
        {
            b.Slant(left + width * 0.5f, bottom + height * 0.5f, width - height * Lean, height, Lean, color);
            if (own)
            {
                // 自分の列は、下の辺に白い線。
                b.Rect(left + width * 0.5f - height * Lean * 0.5f, bottom + 2.5f, width - height * Lean, 5f, Color.white);
            }
        }

        /// <summary>称号の印が押された瞬間の、広がって消える六角形の輪。age は秒、size は印の大きさ。</summary>
        public static void Stamp(ShapeBrush b, float size, float age, Color color)
        {
            float p = UiEase.Clamp01(age / 0.3f);
            b.Ring(Vector2.zero, size * Mathf.Lerp(0.5f, 1.15f, UiEase.Expo(p)), Mathf.Lerp(size * 0.16f, 1f, p), 6, 90f, ActParts.Fade(Color.Lerp(color, Color.white, 0.5f), 1f - p));
        }
    }
}
