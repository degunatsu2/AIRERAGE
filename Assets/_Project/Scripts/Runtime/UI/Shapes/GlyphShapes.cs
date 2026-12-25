using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// 文字の形を多角形で持つ字体（docs/29 6 章）。画面いっぱいの文字を動かす演出で、字体の絵（テクスチャ）の代わりに使う: どんな大きさでも
    /// ぼやけず、斜めに切る・割る・縁だけにすることができる。データは tools/fonts/glyph_shapes.py が Orbitron Black から作る（英字・数字・記号だけ）。
    /// 座標は、字の下の線（ベースライン）が y = 0、大文字の高さが 1（上が正）。
    /// </summary>
    public sealed class GlyphShapes
    {
        /// <summary>塗る形 1 つ（凸の多角形。反時計回り）。Outer の i ビット目は、頂点 i から次の頂点への辺が文字の外側の縁か。</summary>
        public readonly struct Part
        {
            public readonly Vector2[] Points;
            public readonly int Outer;

            public Part(Vector2[] points, int outer)
            {
                Points = points;
                Outer = outer;
            }
        }

        /// <summary>1 文字: 送り幅、塗る形、縁の線（閉じた折れ線）、左右の端。</summary>
        public sealed class Glyph
        {
            public float Advance;
            public Part[] Parts = Array.Empty<Part>();
            public Vector2[][] Contours = Array.Empty<Vector2[]>();
            public float Left;
            public float Right;
            public float Bottom;
            public float Top;

            private readonly List<KeyValuePair<float, Part[]>> _outlines = new List<KeyValuePair<float, Part[]>>();

            /// <summary>縁の線を、太さ width の形にしたもの（同じ太さは 1 度だけ作る。最近の 4 つを覚えておく）。</summary>
            public Part[] Outline(float width)
            {
                for (int i = 0; i < _outlines.Count; i++)
                {
                    if (Mathf.Abs(_outlines[i].Key - width) < 1e-5f)
                    {
                        return _outlines[i].Value;
                    }
                }
                var parts = new List<Part>();
                foreach (Vector2[] line in Contours)
                {
                    for (int i = 0; i < line.Length; i++)
                    {
                        int j = (i + 1) % line.Length;
                        Vector2 na = ShapeBrush.Joint(line, line.Length, true, i, width * 0.5f, 2.5f);
                        Vector2 nb = ShapeBrush.Joint(line, line.Length, true, j, width * 0.5f, 2.5f);
                        parts.Add(new Part(new[] { line[i] - na, line[j] - nb, line[j] + nb, line[i] + na }, 0b0101));
                    }
                }
                if (_outlines.Count >= 4)
                {
                    _outlines.RemoveAt(0);
                }
                _outlines.Add(new KeyValuePair<float, Part[]>(width, parts.ToArray()));
                return _outlines[_outlines.Count - 1].Value;
            }
        }

        private const string ResourcePath = "Fonts/Orbitron-Black.glyphs";

        private static GlyphShapes _black;

        private readonly Dictionary<char, Glyph> _glyphs = new Dictionary<char, Glyph>();
        private readonly Dictionary<int, float> _kerning = new Dictionary<int, float>();

        /// <summary>Orbitron Black の形（最初に使うときに読む）。</summary>
        public static GlyphShapes Black
        {
            get
            {
                if (_black == null)
                {
                    var data = Resources.Load<TextAsset>(ResourcePath);
                    if (data == null)
                    {
                        throw new FileNotFoundException($"文字の形のデータがない: Resources/{ResourcePath}（tools/fonts/glyph_shapes.py が作る）");
                    }
                    _black = new GlyphShapes(data.bytes);
                }
                return _black;
            }
        }

        public GlyphShapes(byte[] data)
        {
            using (var reader = new BinaryReader(new MemoryStream(data)))
            {
                if (reader.ReadByte() != 'A' || reader.ReadByte() != 'G' || reader.ReadByte() != 'L' || reader.ReadByte() != 'F' || reader.ReadInt16() != 1)
                {
                    throw new InvalidDataException("文字の形のデータではない（または、版が違う）");
                }
                reader.ReadInt16();
                float unit = 1f / reader.ReadInt16();
                int count = reader.ReadInt16();
                for (int i = 0; i < count; i++)
                {
                    char letter = (char)reader.ReadUInt16();
                    var glyph = new Glyph { Advance = reader.ReadInt16() * unit, Left = float.MaxValue, Right = float.MinValue, Bottom = float.MaxValue, Top = float.MinValue };
                    glyph.Parts = new Part[reader.ReadInt16()];
                    for (int p = 0; p < glyph.Parts.Length; p++)
                    {
                        var points = new Vector2[reader.ReadByte()];
                        int outer = reader.ReadUInt16();
                        for (int k = 0; k < points.Length; k++)
                        {
                            points[k] = new Vector2(reader.ReadSingle() * unit, reader.ReadSingle() * unit);
                            glyph.Left = Math.Min(glyph.Left, points[k].x);
                            glyph.Right = Math.Max(glyph.Right, points[k].x);
                            glyph.Bottom = Math.Min(glyph.Bottom, points[k].y);
                            glyph.Top = Math.Max(glyph.Top, points[k].y);
                        }
                        glyph.Parts[p] = new Part(points, outer);
                    }
                    if (glyph.Parts.Length == 0)
                    {
                        glyph.Left = 0f;
                        glyph.Right = glyph.Advance;
                        glyph.Bottom = 0f;
                        glyph.Top = 0f;
                    }
                    glyph.Contours = new Vector2[reader.ReadInt16()][];
                    for (int c = 0; c < glyph.Contours.Length; c++)
                    {
                        var line = new Vector2[reader.ReadInt16()];
                        for (int k = 0; k < line.Length; k++)
                        {
                            line[k] = new Vector2(reader.ReadInt16() * unit, reader.ReadInt16() * unit);
                        }
                        glyph.Contours[c] = line;
                    }
                    _glyphs[letter] = glyph;
                }
                int pairs = reader.ReadInt16();
                for (int i = 0; i < pairs; i++)
                {
                    int key = reader.ReadUInt16() << 16 | reader.ReadUInt16();
                    _kerning[key] = reader.ReadInt16() * unit;
                }
            }
        }

        /// <summary>文字 letter の形（なければ null）。</summary>
        public Glyph Find(char letter) => _glyphs.TryGetValue(letter, out Glyph glyph) ? glyph : null;

        /// <summary>左の文字 a と右の文字 b を並べるときに詰める量（大文字の高さを 1 として。負なら詰める）。</summary>
        public float Kern(char a, char b) => _kerning.TryGetValue(a << 16 | b, out float value) ? value : 0f;

        /// <summary>text の幅（大文字の高さを 1 として。tracking は字間に足す量）。左右の端の余白は含めない。</summary>
        public float Measure(string text, float tracking = 0f)
        {
            float x = 0f;
            float right = 0f;
            float left = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                Glyph glyph = Find(text[i]);
                if (glyph == null)
                {
                    continue;
                }
                if (i == 0)
                {
                    left = glyph.Left;
                }
                else
                {
                    x += Kern(text[i - 1], text[i]) + tracking;
                }
                right = x + glyph.Right;
                x += glyph.Advance;
            }
            return right - left;
        }
    }
}
