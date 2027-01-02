using System;
using System.Collections.Generic;
using System.Globalization;
using Airerage.Runtime.Presentation.Vfx;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>HudSheet の中身の番号（描く値を混ぜた番号。値が変わったら描き直す）。</summary>
    public readonly struct HudKey
    {
        public readonly int Value;

        private HudKey(int value)
        {
            Value = value;
        }

        public HudKey Add(int value) => new HudKey(unchecked((Value ^ value) * 16777619 + 97));

        public HudKey Add(bool value) => Add(value ? 1 : 2);

        public HudKey Add(float value) => Add(BitConverter.SingleToInt32Bits(value));

        public HudKey Add(string value) => Add(value == null ? 0 : value.GetHashCode());

        public HudKey Add(Color value)
        {
            Color32 c = value;
            return Add(c.r | c.g << 8 | c.b << 16 | c.a << 24);
        }
    }

    /// <summary>
    /// HudCanvas で描いた図形を取っておく 1 枚（中身が変わらない間は、描き直さずに出すだけにする）。使い終わったら Dispose する。
    /// </summary>
    public sealed class HudSheet : IDisposable
    {
        internal struct Label
        {
            public Rect Rect;
            public string Text;
            public float Size;
            public Color Color;
            public TextAnchor Anchor;
        }

        internal readonly List<Label> Labels = new List<Label>();
        internal Mesh Mesh;
        internal int Key;
        internal bool Painted;
        internal int IndexCount;

        /// <summary>次に描くときに、必ず描き直す。</summary>
        public void Clear()
        {
            Painted = false;
        }

        public void Dispose()
        {
            if (Mesh != null)
            {
                UnityEngine.Object.Destroy(Mesh);
            }
            Mesh = null;
            Painted = false;
        }
    }

    /// <summary>
    /// 試合中の表示（OnGUI）の中で、演出（○○Act）と同じ平らな色の図形を描く（docs/15 6.84）。Repaint の間に Begin で筆（ShapeBrush）を
    /// 受け取って描き、End で画面に出す。
    /// - 座標は、渡した点（OnGUI の座標）が原点・上が正・単位は OnGUI の 1 ピクセル。今の GUI.matrix（HUD SIZE の拡大・回転）が掛かる。
    /// - 濃さは、HudFade の今の範囲の濃さ（キャラクターと重なったときに透かす・演出の後にフェードインする）を掛ける。
    /// - 図形なので、拡大してもぼやけない。画像（テクスチャ）は使わない。
    /// - 文字は <see cref="Text"/>: 英数字は筆の太い字、日本語が入っていれば字体で書く（End で図形の上に重ねる）。
    /// - 中身がたまにしか変わらない部品は、HudSheet に取っておいて、変わったときだけ描き直す（<see cref="Begin(HudSheet, HudKey, Vector2, out ShapeBrush)"/>）。
    /// </summary>
    public static class HudCanvas
    {
        // 毎フレーム描き直す図形の網（描く順に回して使う）。
        private const int RingCount = 32;

        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly Rect Everywhere = new Rect(-20000f, -20000f, 40000f, 40000f);
        private static readonly ShapeBrush Brush = new ShapeBrush();
        private static readonly HudSheet[] Ring = new HudSheet[RingCount];
        private static readonly string[] Numbers = new string[1000];
        private static readonly GUIContent Content = new GUIContent();
        private static GUIStyle s_label;
        private static HudSheet s_sheet;
        private static Vector2 s_origin;
        private static bool s_fresh;
        private static bool s_clipped;
        private static float s_fade = 1f;
        private static Rect s_clip;
        private static int s_next;
        private static readonly int[] QuadIndices = { 0, 1, 2, 0, 2, 3 };
        private static Mesh s_quad;

        /// <summary>これまでに描き直した図形の三角形の番号の数（重さの確認用）。</summary>
        public static long PaintedIndices { get; private set; }

        /// <summary>これまでに画面へ出した回数（重さの確認用）。</summary>
        public static long Draws { get; private set; }

        /// <summary>今が、描いてよい時（OnGUI の Repaint）か。</summary>
        public static bool Painting => Event.current != null && Event.current.type == EventType.Repaint;

        /// <summary>四角 rect（OnGUI の座標）の真ん中を原点にして描き始める。</summary>
        public static ShapeBrush Begin(Rect rect) => Begin(rect.center);

        /// <summary>点 origin（OnGUI の座標）を原点にして描き始める（毎フレーム描き直す物）。描いたら End を呼ぶ。</summary>
        public static ShapeBrush Begin(Vector2 origin)
        {
            s_next = (s_next + 1) % RingCount;
            Open(Ring[s_next] ?? (Ring[s_next] = new HudSheet()), origin);
            StartBrush();
            return Brush;
        }

        /// <summary>
        /// 図形を sheet に取っておいて描く。key（中身の値を混ぜた番号）か画面の細かさが前と違うときだけ true を返すので、そのときだけ
        /// brush で描く。どちらのときも、最後に End を呼ぶ。
        /// </summary>
        public static bool Begin(HudSheet sheet, HudKey key, Vector2 origin, out ShapeBrush brush)
        {
            Open(sheet, origin);
            int value = key.Add(PixelScale()).Value;
            brush = Brush;
            if (!Painting || (sheet.Painted && sheet.Key == value && sheet.Mesh != null))
            {
                return false;
            }
            sheet.Key = value;
            StartBrush();
            return true;
        }

        private static void Open(HudSheet sheet, Vector2 origin)
        {
            if (s_sheet != null)
            {
                throw new InvalidOperationException("HudCanvas.End の前に、もう一度 Begin が呼ばれた");
            }
            s_sheet = sheet;
            s_origin = origin;
            s_fresh = false;
            s_clipped = false;
        }

        /// <summary>
        /// 次の End で出す字体の文字（日本語など）を、area（描き始めの点が原点で、下が正。OnGUI のピクセル）の中だけに出す。図形と英数字は、筆の
        /// ClipHalf などで切る。札が何かの後ろから出てくる間に使う。
        /// </summary>
        public static void ClipLabels(Rect area)
        {
            s_clip = area;
            s_clipped = true;
        }

        // 画面の 1 ピクセルが、今の GUI.matrix の下で何倍か。
        private static float PixelScale()
        {
            Matrix4x4 matrix = GUI.matrix;
            float scale = Mathf.Sqrt(matrix.m00 * matrix.m00 + matrix.m10 * matrix.m10);
            return scale > 0f ? scale : 1f;
        }

        private static void StartBrush()
        {
            s_fresh = true;
            s_sheet.Labels.Clear();
            Brush.Begin(1f / PixelScale(), Everywhere);
            Brush.Alpha = 1f;
        }

        /// <summary>
        /// 舞台の絵 texture（SelectModelStage の RenderTexture）を、四角形 corners（OnGUI の座標。左上・右上・右下・左下。辺は斜めでもよい）の中に出す。
        /// uv は同じ順の、絵の中の場所。Begin と End の外で呼ぶ。
        /// </summary>
        public static void Picture(Material material, Texture texture, Vector3[] corners, Vector2[] uv)
        {
            float fade = HudFade.Alpha;
            if (!Painting || material == null || texture == null || fade <= 0.001f)
            {
                return;
            }
            if (s_quad == null)
            {
                s_quad = new Mesh { name = "HudPicture", hideFlags = HideFlags.HideAndDontSave };
                s_quad.MarkDynamic();
            }
            s_quad.Clear();
            s_quad.vertices = corners;
            s_quad.uv = uv;
            s_quad.triangles = QuadIndices;
            material.mainTexture = texture;
            material.SetFloat(FadeId, fade);
            if (material.SetPass(0))
            {
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
                Graphics.DrawMeshNow(s_quad, GUI.matrix);
                GL.PopMatrix();
            }
        }

        /// <summary>描いた図形（と文字）を画面に出す。</summary>
        public static void End()
        {
            HudSheet sheet = s_sheet;
            s_sheet = null;
            if (!Painting)
            {
                return;
            }
            if (s_fresh)
            {
                if (sheet.Mesh == null)
                {
                    sheet.Mesh = new Mesh { name = "HudSheet", hideFlags = HideFlags.HideAndDontSave };
                    sheet.Mesh.MarkDynamic();
                }
                sheet.IndexCount = Brush.IndexCount;
                sheet.Mesh.Clear();
                sheet.Mesh.SetVertices(Brush.Vertices, 0, Brush.VertexCount);
                sheet.Mesh.SetColors(Brush.Colors, 0, Brush.VertexCount);
                sheet.Mesh.SetTriangles(Brush.Indices, 0, Brush.IndexCount, 0, false);
                sheet.Painted = true;
                PaintedIndices += Brush.IndexCount;
            }
            float fade = HudFade.Alpha * s_fade;
            float labelFade = s_fade;
            s_fade = 1f;
            if (fade <= 0.001f)
            {
                return;
            }
            Material material = VfxKit.Load() != null ? VfxKit.Load().Hud : null;
            if (sheet.IndexCount > 0 && material != null)
            {
                material.SetFloat(FadeId, fade);
                if (material.SetPass(0))
                {
                    GL.PushMatrix();
                    GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
                    Graphics.DrawMeshNow(sheet.Mesh, GUI.matrix * Matrix4x4.TRS(s_origin, Quaternion.identity, new Vector3(1f, -1f, 1f)));
                    GL.PopMatrix();
                    Draws++;
                }
            }
            if (sheet.Labels.Count == 0)
            {
                return;
            }
            Vector2 at = s_origin;
            if (s_clipped)
            {
                GUI.BeginClip(new Rect(s_origin + s_clip.position, s_clip.size));
                at = -s_clip.position;
            }
            foreach (HudSheet.Label label in sheet.Labels)
            {
                Draw(label, at, labelFade);
            }
            if (s_clipped)
            {
                GUI.EndClip();
            }
        }

        // ---------------------------------------------------------------- 文字

        // 墨の縁の言葉（Word）の図形。同じ言葉と大きさは使い回し、多くなったら、いちばん長く使っていない物から捨てる。
        private const int WordCount = 48;
        private static readonly Dictionary<(string Text, int Size, int Anchor), WordSheet> Words = new Dictionary<(string, int, int), WordSheet>();

        private sealed class WordSheet
        {
            public readonly HudSheet Sheet = new HudSheet();
            public int Frame;
        }

        /// <summary>
        /// 墨の太い縁の言葉を、点 at（OnGUI の座標。anchor は 0 が左の端・0.5 が真ん中・1 が右の端。縦は文字の真ん中）に出す。ステージの中の物に
        /// 付く言葉（BANK・57 COINS・GUARD など）に使う。size は英大文字の高さ。Begin と End は要らない。
        /// </summary>
        public static void Word(string text, Vector2 at, float size, Color color, float anchor = 0.5f)
        {
            if (!Painting || string.IsNullOrEmpty(text) || color.a <= 0.001f)
            {
                return;
            }
            var id = (text, Mathf.RoundToInt(size * 4f), Mathf.RoundToInt(anchor * 4f));
            if (!Words.TryGetValue(id, out WordSheet word))
            {
                if (Words.Count >= WordCount)
                {
                    DropOldestWord();
                }
                word = new WordSheet();
                Words.Add(id, word);
            }
            word.Frame = Time.frameCount;
            var solid = new Color(color.r, color.g, color.b, 1f);
            if (Begin(word.Sheet, new HudKey().Add(solid), at, out ShapeBrush b))
            {
                if (IsPlain(text))
                {
                    HeadBlade.Word(b, text, 0f, -size * 0.5f, size, anchor, solid);
                }
                else
                {
                    // 字体の文字は、墨の字を周りにずらして重ねて縁にする。
                    float edge = Mathf.Max(1.6f, size * 0.14f);
                    for (int i = 0; i < 8; i++)
                    {
                        Vector2 off = ShapeBrush.Direction(i * 45f) * edge;
                        Text(text, off.x, -size * 0.5f + off.y, size, anchor, Skin.Ink);
                    }
                    Text(text, 0f, -size * 0.5f, size, anchor, solid);
                }
            }
            s_fade = color.a;
            End();
        }

        private static void DropOldestWord()
        {
            (string, int, int) oldest = default;
            int frame = int.MaxValue;
            foreach (KeyValuePair<(string, int, int), WordSheet> pair in Words)
            {
                if (pair.Value.Frame < frame)
                {
                    frame = pair.Value.Frame;
                    oldest = pair.Key;
                }
            }
            Words[oldest].Sheet.Dispose();
            Words.Remove(oldest);
        }

        /// <summary>text を、筆の太い字（Orbitron Black）だけで書けるか（日本語などが入っていれば false）。</summary>
        public static bool IsPlain(string text)
        {
            foreach (char c in text)
            {
                if (c != ' ' && GlyphShapes.Black.Find(c) == null)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 文字 text を、筆の座標 (x, y) に書く（y は文字の下の線、size は英大文字の高さ、anchor は 0 が左・0.5 が真ん中・1 が右）。英数字は筆の
        /// 太い字、日本語などが入っていれば字体（M PLUS 1 の太字）で、英字と同じ高さに見えるように書く。maxWidth（0 なら制限なし）に
        /// 入らなければ、まず横だけ、それでも入らなければ全体を縮める。
        /// </summary>
        public static void Text(string text, float x, float y, float size, float anchor, Color color, float maxWidth = 0f, float tracking = 0.02f)
        {
            if (string.IsNullOrEmpty(text) || !s_fresh)
            {
                return;
            }
            if (IsPlain(text))
            {
                float width = ShapeBrush.Width(text, size, tracking);
                if (maxWidth <= 0f || width <= maxWidth)
                {
                    Brush.Text(text, x, y, size, anchor, color, tracking);
                    return;
                }
                const float narrowest = 0.76f;
                float fit = maxWidth / width;
                float whole = Mathf.Min(1f, fit / narrowest);
                Brush.Save();
                Brush.Move(x, y + size * (1f - whole) * 0.5f);
                Brush.Scale(Mathf.Max(fit, narrowest * whole), whole);
                Brush.Text(text, 0f, 0f, size, anchor, color, tracking);
                Brush.Restore();
                return;
            }
            // 字体の文字は、図形の座標の移動と拡大だけを受け継ぐ（傾けた中では、傾けずに書く）。
            Vector2 at = Brush.ToOutput(new Vector2(x, y + size * 0.5f));
            float scale = (Brush.ToOutput(new Vector2(x, y + size * 0.5f + 1f)) - at).magnitude;
            float room = maxWidth > 0f ? maxWidth * scale : 4000f;
            float height = size * 2.6f * scale;
            float left = anchor <= 0f ? at.x : anchor >= 1f ? at.x - room : at.x - room * 0.5f;
            s_sheet.Labels.Add(new HudSheet.Label
            {
                Rect = new Rect(left, -at.y - height * 0.5f, room, height),
                Text = text,
                Size = size * 1.36f * scale,
                Color = new Color(color.r, color.g, color.b, color.a * Brush.Alpha),
                Anchor = anchor <= 0f ? TextAnchor.MiddleLeft : anchor >= 1f ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter,
            });
        }

        /// <summary>Text で書いたときの幅（筆の座標）。</summary>
        public static float Width(string text, float size, float tracking = 0.02f)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }
            if (IsPlain(text))
            {
                return ShapeBrush.Width(text, size, tracking);
            }
            Content.text = text;
            return GameFonts.CalcSize(Style(size * 1.36f, TextAnchor.MiddleLeft), Content).x;
        }

        private static GUIStyle Style(float size, TextAnchor anchor)
        {
            if (s_label == null)
            {
                s_label = GameFonts.Use(new GUIStyle { fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow, wordWrap = false });
                s_label.normal.textColor = Color.white;
            }
            s_label.fontSize = Mathf.Max(6, Mathf.RoundToInt(size));
            s_label.alignment = anchor;
            return s_label;
        }

        private static void Draw(HudSheet.Label label, Vector2 origin, float fade)
        {
            GUIStyle style = Style(label.Size, label.Anchor);
            Content.text = label.Text;
            float width = GameFonts.CalcSize(style, Content).x;
            if (width > label.Rect.width)
            {
                style.fontSize = Mathf.Max(6, Mathf.FloorToInt(style.fontSize * label.Rect.width / width));
            }
            Color before = GUI.color;
            GUI.color = HudFade.Apply(new Color(label.Color.r, label.Color.g, label.Color.b, label.Color.a * fade));
            GameFonts.Label(new Rect(origin.x + label.Rect.x, origin.y + label.Rect.y, label.Rect.width, label.Rect.height), label.Text, style);
            GUI.color = before;
        }

        /// <summary>整数の文字列（0〜999 は使い回す。毎フレーム描く数で、文字列を作り直さない）。</summary>
        public static string Number(int value)
        {
            if (value < 0 || value >= Numbers.Length)
            {
                return value.ToString(CultureInfo.InvariantCulture);
            }
            return Numbers[value] ?? (Numbers[value] = value.ToString(CultureInfo.InvariantCulture));
        }
    }
}
