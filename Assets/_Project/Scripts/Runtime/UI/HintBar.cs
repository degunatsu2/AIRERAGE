using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// 画面の下の操作の説明（docs/15 6.84）: 墨の帯の上の辺に画面の色の線を引き、キーを紙の札の上の墨の文字に、することを白い文字にして並べる。
    /// 文の元は今までどおり Text（LocalizedText や各画面が文を入れる。「キー: すること」を、2 つ以上の空白か全角の空白で区切って並べた文。
    /// 改行もできる）。この部品はその文を読んで並べ直すだけで、元の Text は描かない（色の濃さを 0 にしておく）。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HintBar : ShapeGraphic
    {
        /// <summary>帯の上の辺の、画面の色の線の太さ。</summary>
        public const float LineHeight = 4f;

        private const float Side = 48f;
        private const float CapPad = 12f;
        private const float CapGap = 5f;
        private const float SayGap = 11f;
        private const float PairGap = 30f;
        private const float SaySize = 21f;
        private const float KeySize = 17f;
        private const float CapHeight = 30f;
        // 矢印 1 つの幅と、三角の大きさ（真ん中から角まで）。
        private const float ArrowStep = 19f;
        private const float ArrowSize = 7.5f;

        [Tooltip("操作の説明の文（この部品が読んで並べ直す。描かない）")]
        [SerializeField] private Text _source;
        [Tooltip("後ろの墨の帯を描くか")]
        [SerializeField] private bool _strip = true;
        // 並べた文字（使い回す）と、キーの札の四角（この部品の真ん中が原点）。画面の切り替えの写しにも引き継ぐ。
        [SerializeField, HideInInspector] private List<Text> _texts = new List<Text>();
        [SerializeField, HideInInspector] private List<Rect> _caps = new List<Rect>();
        // 札ごとの矢印（矢印だけのキーは、字体の細い矢印でなく三角を描く。ほかのキーは空）。
        [SerializeField, HideInInspector] private List<string> _arrows = new List<string>();
        [SerializeField, HideInInspector] private Color _accent = new Color(0.35f, 0.85f, 1f, 1f);
        [SerializeField, HideInInspector] private string _shown = string.Empty;
        [SerializeField, HideInInspector] private float _width;

        private static readonly List<Piece> Pieces = new List<Piece>();

        private struct Piece
        {
            public string Text;
            public bool Key;
            // この部分の前に空ける幅。
            public float Gap;

            // 矢印だけのキーか。
            public bool IsArrows => Key && Text.Trim('↑', '↓', '←', '→').Length == 0;
        }

        /// <summary>並べ直した文（テスト用）。</summary>
        public string Shown => _shown;

        /// <summary>キーの札の数（テスト用）。</summary>
        public int Caps => _caps.Count;

        /// <summary>画面の色（テスト用）。</summary>
        public Color Accent => _accent;

        protected override float Unit(Rect rect) => 1f;

        protected override Rect View(Rect rect) => new Rect(rect.x - 8f, rect.y - 8f, rect.width + 16f, rect.height + 16f);

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Text source, bool strip)
        {
            _source = source;
            _strip = strip;
            raycastTarget = false;
            Color c = source.color;
            c.a = 0f;
            source.color = c;
            Arrange();
        }

        /// <summary>画面の色を変える。</summary>
        public void SetAccent(Color accent)
        {
            accent.a = 1f;
            if (_accent != accent)
            {
                _accent = accent;
                SetVerticesDirty();
            }
        }

        private void LateUpdate()
        {
            if (_source == null)
            {
                return;
            }
            string text = _source.isActiveAndEnabled ? _source.text : string.Empty;
            if (text != _shown || !Mathf.Approximately(_width, rectTransform.rect.width))
            {
                Arrange();
            }
        }

        /// <summary>今の文を読んで、キーの札と文字を並べ直す（画面を撮る道具も呼ぶ）。</summary>
        public void Arrange()
        {
            Rect area = rectTransform.rect;
            _shown = _source != null && _source.isActiveAndEnabled ? _source.text : string.Empty;
            _width = area.width;
            _caps.Clear();
            _arrows.Clear();
            int used = 0;
            string[] lines = _shown.Length == 0 ? new string[0] : _shown.Split('\n');
            float unit = lines.Length > 1 ? 0.82f : 1f;
            float step = area.height / Mathf.Max(1, lines.Length) * (lines.Length > 1 ? 0.92f : 1f);
            TextAnchor anchor = _source != null ? _source.alignment : TextAnchor.LowerRight;
            for (int i = 0; i < lines.Length; i++)
            {
                Read(lines[i], Pieces);
                if (Pieces.Count == 0)
                {
                    continue;
                }
                // 1 行の幅を測り、はみ出すなら全体を縮める。
                int first = used;
                float total = 0f;
                foreach (Piece piece in Pieces)
                {
                    Text text = Take(used++);
                    text.text = piece.IsArrows ? string.Empty : piece.Text;
                    Style(text, piece.Key, unit);
                    total += piece.Gap * unit + (piece.IsArrows ? piece.Text.Length * ArrowStep * unit : text.preferredWidth) + (piece.Key ? CapPad * 2f * unit : 0f);
                }
                float room = area.width - Side * 2f;
                float fit = total > room ? Mathf.Max(0.55f, room / total) : 1f;
                float x = IsRight(anchor) ? area.width * 0.5f - Side - total * fit : IsCenter(anchor) ? -total * fit * 0.5f : -area.width * 0.5f + Side;
                float y = ((lines.Length - 1) * 0.5f - i) * step;
                for (int k = 0; k < Pieces.Count; k++)
                {
                    Text text = _texts[first + k];
                    if (fit < 1f)
                    {
                        Style(text, Pieces[k].Key, unit * fit);
                    }
                    bool arrows = Pieces[k].IsArrows;
                    float w = arrows ? Pieces[k].Text.Length * ArrowStep * unit * fit : text.preferredWidth;
                    x += Pieces[k].Gap * unit * fit;
                    if (Pieces[k].Key)
                    {
                        float cap = w + CapPad * 2f * unit * fit;
                        _caps.Add(new Rect(x, y - CapHeight * unit * fit * 0.5f, cap, CapHeight * unit * fit));
                        _arrows.Add(arrows ? Pieces[k].Text : string.Empty);
                        Put(text, x + CapPad * unit * fit, y);
                        x += cap;
                    }
                    else
                    {
                        Put(text, x, y);
                        x += w;
                    }
                }
            }
            for (int i = used; i < _texts.Count; i++)
            {
                if (_texts[i] != null)
                {
                    _texts[i].gameObject.SetActive(false);
                }
            }
            SetVerticesDirty();
        }

        // 1 行を「キー」と「すること」に分ける（区切りは 2 つ以上の空白か全角の空白。キーは「／」で分けて 1 つずつの札にする）。
        private static void Read(string line, List<Piece> pieces)
        {
            pieces.Clear();
            int at = 0;
            while (at < line.Length)
            {
                while (at < line.Length && (line[at] == ' ' || line[at] == '\u3000'))
                {
                    at++;
                }
                int end = at;
                while (end < line.Length && line[end] != '\u3000' && !(line[end] == ' ' && end + 1 < line.Length && line[end + 1] == ' '))
                {
                    end++;
                }
                if (end <= at)
                {
                    break;
                }
                Pair(line.Substring(at, end - at).Trim(), pieces);
                at = end;
            }
        }

        private static void Pair(string pair, List<Piece> pieces)
        {
            int colon = pair.IndexOfAny(new[] { ':', '：' });
            float lead = pieces.Count > 0 ? PairGap : 0f;
            if (colon <= 0)
            {
                pieces.Add(new Piece { Text = pair, Gap = lead });
                return;
            }
            string[] keys = pair.Substring(0, colon).Split('／', '/');
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i].Trim().ToUpperInvariant();
                if (key.Length > 0)
                {
                    pieces.Add(new Piece { Text = key, Key = true, Gap = i == 0 ? lead : CapGap });
                }
            }
            string say = pair.Substring(colon + 1).Trim();
            if (say.Length > 0)
            {
                pieces.Add(new Piece { Text = say, Gap = SayGap });
            }
        }

        // index 番目の文字（足りなければ作る）。
        private Text Take(int index)
        {
            while (_texts.Count <= index)
            {
                var go = new GameObject("Hint" + _texts.Count, typeof(RectTransform));
                go.transform.SetParent(transform, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(10f, 40f);
                var made = go.AddComponent<Text>();
                made.alignment = TextAnchor.MiddleLeft;
                made.horizontalOverflow = HorizontalWrapMode.Overflow;
                made.verticalOverflow = VerticalWrapMode.Overflow;
                made.raycastTarget = false;
                made.supportRichText = false;
                _texts.Add(made);
            }
            Text text = _texts[index];
            text.gameObject.SetActive(true);
            return text;
        }

        private static void Style(Text text, bool key, float unit)
        {
            text.fontSize = Mathf.Max(10, Mathf.RoundToInt((key ? KeySize : SaySize) * unit));
            text.fontStyle = FontStyle.Bold;
            text.color = key ? Skin.Ink : Color.white;
            GameFonts.Use(text);
        }

        private static void Put(Text text, float x, float y)
        {
            text.rectTransform.anchoredPosition = new Vector2(x, y);
        }

        private static void Arrow(ShapeBrush b, Vector2 at, char arrow, float size)
        {
            Vector2 dir = arrow == '↑' ? Vector2.up : arrow == '↓' ? Vector2.down : arrow == '←' ? Vector2.left : Vector2.right;
            var side = new Vector2(-dir.y, dir.x);
            b.Triangle(at + dir * size, at - dir * size * 0.7f + side * size, at - dir * size * 0.7f - side * size, Skin.Ink);
        }

        private static bool IsRight(TextAnchor a) => a == TextAnchor.LowerRight || a == TextAnchor.MiddleRight || a == TextAnchor.UpperRight;

        private static bool IsCenter(TextAnchor a) => a == TextAnchor.LowerCenter || a == TextAnchor.MiddleCenter || a == TextAnchor.UpperCenter;

        protected override void Paint(ShapeBrush b, float width)
        {
            float h = rectTransform.rect.height;
            if (_strip)
            {
                b.Rect(0f, 0f, width + 4f, h, Skin.Ink);
                b.Rect(0f, h * 0.5f + LineHeight * 0.5f, width + 4f, LineHeight, _accent);
            }
            for (int i = 0; i < _caps.Count; i++)
            {
                Rect cap = _caps[i];
                b.Slant(cap.center.x, cap.center.y, cap.width, cap.height, Skin.Lean, Skin.Paper);
                string arrows = i < _arrows.Count ? _arrows[i] : string.Empty;
                float unit = cap.height / CapHeight;
                for (int k = 0; k < arrows.Length; k++)
                {
                    float x = cap.center.x + (k - (arrows.Length - 1) * 0.5f) * ArrowStep * unit;
                    Arrow(b, new Vector2(x, cap.center.y), arrows[k], ArrowSize * unit);
                }
            }
        }
    }
}
