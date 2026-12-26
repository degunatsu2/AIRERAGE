using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// ゲームの字体（D-77、2026-10-29。英字・数字は Orbitron、日本語は M PLUS 1。どちらも SIL Open Font License 1.1 で、
    /// 字体のファイルと OFL.txt を Resources/Fonts に同梱する）。Orbitron に足りない字（かな・漢字・記号）は、字体の取り込みの
    /// 設定で M PLUS 1 から借りる（.meta の fontNames に「M PLUS 1」、fallbackFontReferences にその太さのファイル。両方が要る）。
    /// ただし OnGUI はこの設定を見ないので、OnGUI の文字は GUI.Label ではなく Label で描く（大きさは CalcSize）。
    /// 太字は Unity に太らせず、太い字体のファイルで書く（For と Use。太らせると Orbitron が潰れる）。
    /// 日本語の文（説明・ハッシュタグなど）は、英字も日本語の字体でそろえる（japanese）。
    /// </summary>
    public static class GameFonts
    {
        private const string Folder = "Fonts/";

        private static Font _latin;
        private static Font _latinBold;
        private static Font _latinBlack;
        private static Font _japanese;
        private static Font _japaneseBold;

        /// <summary>英字のふつうの太さ（Orbitron Medium。足りない字は M PLUS 1 Regular）。</summary>
        public static Font Latin => Load(ref _latin, "Orbitron-Medium");

        /// <summary>英字の太字（Orbitron Bold。足りない字は M PLUS 1 ExtraBold）。</summary>
        public static Font LatinBold => Load(ref _latinBold, "Orbitron-Bold");

        /// <summary>英字のいちばん太い字（Orbitron Black。タイトルなどの大きな見出し）。</summary>
        public static Font LatinBlack => Load(ref _latinBlack, "Orbitron-Black");

        /// <summary>日本語のふつうの太さ（M PLUS 1 Regular）。</summary>
        public static Font Japanese => Load(ref _japanese, "MPLUS1-Regular");

        /// <summary>日本語の太字（M PLUS 1 ExtraBold）。</summary>
        public static Font JapaneseBold => Load(ref _japaneseBold, "MPLUS1-ExtraBold");

        /// <summary>書体 style の文字に使う字体（太字は太い字体のファイル）。japanese なら日本語の字体。</summary>
        public static Font For(FontStyle style, bool japanese = false)
        {
            bool bold = style == FontStyle.Bold || style == FontStyle.BoldAndItalic;
            if (japanese)
            {
                return bold ? JapaneseBold : Japanese;
            }
            return bold ? LatinBold : Latin;
        }

        /// <summary>For の字体で書くときに Unity に付けさせる書体（太さは字体のファイルで出すので、斜体だけ残す）。</summary>
        public static FontStyle Remaining(FontStyle style)
        {
            switch (style)
            {
                case FontStyle.Bold:
                    return FontStyle.Normal;
                case FontStyle.BoldAndItalic:
                    return FontStyle.Italic;
                default:
                    return style;
            }
        }

        /// <summary>IMGUI の書体をゲームの字体にする（書体の太字を字体のファイルに置き換える）。同じ書体を返す。</summary>
        public static GUIStyle Use(GUIStyle style, bool japanese = false)
        {
            style.font = For(style.fontStyle, japanese);
            style.fontStyle = Remaining(style.fontStyle);
            return style;
        }

        /// <summary>uGUI の文字をゲームの字体にする（シーンのビルダー用。書体の太字を字体のファイルに置き換える）。</summary>
        public static void Use(Text text, bool japanese = false)
        {
            text.font = For(text.fontStyle, japanese);
            text.fontStyle = Remaining(text.fontStyle);
        }

        /// <summary>今の字体 current と同じ太さで、言語を切り替えた字体（japanese なら日本語の字体、でなければ英字の字体）。</summary>
        public static Font Switch(Font current, bool japanese)
        {
            bool bold = current != null && (current == LatinBold || current == LatinBlack || current == JapaneseBold);
            return For(bold ? FontStyle.Bold : FontStyle.Normal, japanese);
        }

        /// <summary>
        /// 日本語の字（かな・漢字・全角の記号）が入っているか。Unity の OnGUI は、字体の「足りない字を借りる」設定を見ずに PC の字体で
        /// 代わりに書く（PC に日本語の字体がなければ「□」になる）ので、入っているときは文の全体を日本語の字体で書く（docs/23 6.30）。
        /// </summary>
        public static bool NeedsJapanese(string text)
        {
            if (text == null)
            {
                return false;
            }
            foreach (char c in text)
            {
                if (c >= '\u2E80' && c <= '\uFFEF' && (c < '\uD800' || c > '\uF8FF'))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>OnGUI の文字を描く（GUI.Label の代わり。日本語の字が入っていれば、同じ太さの日本語の字体で書く）。</summary>
        public static void Label(Rect rect, string text, GUIStyle style)
        {
            s_content.text = text;
            Label(rect, s_content, style);
        }

        private static readonly GUIContent s_content = new GUIContent();

        /// <summary>OnGUI の文字を描く（GUIContent の版）。</summary>
        public static void Label(Rect rect, GUIContent content, GUIStyle style)
        {
            Font before = Swap(content.text, style);
            // GUI.matrix で大きく（小さく）した中では、字体の絵が引き伸ばされてぼやけるので、その分だけ大きい字で書いて、行列を戻す（docs/15 6.84）。
            // 動きの途中で何通りもの大きさの字を作らないように、1/4 倍ごとにそろえる（残りは行列で伸ばす）。
            Matrix4x4 matrix = GUI.matrix;
            int size = style.fontSize;
            float step = Mathf.Clamp(Mathf.Round(Mathf.Sqrt(matrix.m00 * matrix.m00 + matrix.m10 * matrix.m10) * 4f) * 0.25f, 0.5f, 4f);
            if (size <= 0 || Mathf.Approximately(step, 1f))
            {
                GUI.Label(rect, content, style);
            }
            else
            {
                style.fontSize = Mathf.Max(6, Mathf.RoundToInt(size * step));
                float ratio = style.fontSize / (float)size;
                GUI.matrix = matrix * Matrix4x4.Scale(new Vector3(1f / ratio, 1f / ratio, 1f));
                GUI.Label(new Rect(rect.x * ratio, rect.y * ratio, rect.width * ratio, rect.height * ratio), content, style);
                GUI.matrix = matrix;
                style.fontSize = size;
            }
            Restore(style, before);
        }

        /// <summary>Label で描いたときの大きさ（GUIStyle.CalcSize の代わり）。</summary>
        public static Vector2 CalcSize(GUIStyle style, GUIContent content)
        {
            Font before = Swap(content.text, style);
            Vector2 size = style.CalcSize(content);
            Restore(style, before);
            return size;
        }

        // 書体の字体を一時的に日本語の字体に替える。替えたら前の字体を返す（替えなければ null）。
        private static Font Swap(string text, GUIStyle style)
        {
            Font current = style.font;
            if (current == null || current == Japanese || current == JapaneseBold || !NeedsJapanese(text))
            {
                return null;
            }
            style.font = Switch(current, true);
            return current;
        }

        private static void Restore(GUIStyle style, Font before)
        {
            if (before != null)
            {
                style.font = before;
            }
        }

        private static Font Load(ref Font cache, string name)
        {
            if (cache == null)
            {
                cache = Resources.Load<Font>(Folder + name);
                if (cache == null)
                {
                    Debug.LogError($"字体 Resources/{Folder}{name} が読み込めない（Git LFS のファイルを取り込めていない可能性。git lfs pull）");
                }
            }
            return cache;
        }
    }
}
