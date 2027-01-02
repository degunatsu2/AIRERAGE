using System.Collections.Generic;
using System.Text;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 陸上競技場（STORM STADIUM）の得点板の左の LED の表（2026-12-14 のユーザーの要望: 電光掲示板に各プレイヤーの今の順位とバンクコインの
    /// 今の数を出す）。試合の状態から、右上の札（ScoreboardHud）と同じ並び（MatchResults.Rank）と順位（ScoreboardHud.RankOf。チーム対戦は
    /// チームの順位）で、1 行に 1 人ずつ「プレイヤーの色の印・順位・名前・確定コイン（BANK）」を描く。
    /// - 4 人までは大きな字（2 倍）、5 人以上は普通の字。名前は点の字で描ける字だけ（日本語の名前は P1 などに）。
    /// - 1 位（確定コインが最も多い人。ScoreboardHud.IsLeader）の行は青い帯。順位の字は 1 位が金・2 位が銀・3 位が銅。
    /// - 確定コインが増えたら、数を数え上げながら黄色と白で点滅する。
    /// - 試合がないとき（メニューの背景）は、前の得点板と同じ大会の記録の表（AttractLines）。シーンの材質にも同じ表を焼いておく。
    /// 表示だけ（試合の結果は変えない）。点の面は Airerage/LedMatrix（1 画素 = LED 1 つ）。
    /// </summary>
    public sealed class StadiumScoreboardView : MonoBehaviour
    {
        /// <summary>LED の数（横・縦）。</summary>
        public const int Columns = 200;
        public const int Rows = 88;

        /// <summary>確定コインを数え上げる長さと、点滅する長さ（秒）。</summary>
        public const float CountUpSeconds = 0.7f;
        public const float FlashSeconds = 1.4f;

        // 見出しの帯（1〜7 行）、区切りの線（9 行）、表の始まり（11 行）。
        private const int HeaderTop = 1;
        private const int RuleRow = 9;
        private const int TableTop = 11;

        public static readonly Color32 Amber = new Color32(255, 158, 32, 255);
        public static readonly Color32 White = new Color32(236, 238, 232, 255);
        public static readonly Color32 Gold = new Color32(255, 204, 56, 255);
        public static readonly Color32 Silver = new Color32(196, 208, 230, 255);
        public static readonly Color32 Bronze = new Color32(222, 126, 60, 255);
        public static readonly Color32 Cyan = new Color32(60, 214, 255, 255);
        public static readonly Color32 Dim = new Color32(96, 98, 104, 255);
        public static readonly Color32 Band = new Color32(12, 28, 86, 255);
        public static readonly Color32 Rule = new Color32(30, 120, 170, 255);

        [Tooltip("LED の面（Airerage/LedMatrix の材質の板）")]
        [SerializeField] private Renderer _panel;

        /// <summary>表の 1 行。</summary>
        public struct Line
        {
            public string Rank;
            public Color32 RankColor;
            public Color32 Swatch;
            public string Name;
            public Color32 NameColor;
            public string Value;
            public Color32 ValueColor;
            public bool Band;
        }

        private readonly List<Line> _lines = new List<Line>();
        private Color32[] _pixels;
        private Texture2D _texture;
        private MaterialPropertyBlock _block;
        private ISimulationFeed _feed;
        private float _nextFeedSearch;
        private string _shownKey;
        private float[] _bankFrom = new float[0];
        private int[] _bankTarget = new int[0];
        private float[] _bankAt = new float[0];

        /// <summary>今出している表（テスト用）。</summary>
        public IReadOnlyList<Line> Lines => _lines;

        /// <summary>試合の表を出しているか（偽なら大会の記録の表。テスト用）。</summary>
        public bool ShowingMatch { get; private set; }

        /// <summary>今の LED の色（上の行から。テスト用）。</summary>
        public Color32 LedAt(int column, int rowFromTop)
        {
            return _pixels != null ? _pixels[Index(column, rowFromTop)] : default;
        }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Renderer panel)
        {
            _panel = panel;
        }

        private void Awake()
        {
            _pixels = new Color32[Columns * Rows];
            _texture = new Texture2D(Columns, Rows, TextureFormat.RGBA32, false)
            {
                name = "StadiumScoreboardLeds",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            _block = new MaterialPropertyBlock();
            if (_panel == null)
            {
                Debug.LogError($"{name}: 得点板の LED の面（_panel）が設定されていません。順位の表が描けません", this);
                enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (_texture != null)
            {
                Destroy(_texture);
            }
        }

        private void LateUpdate()
        {
            FindFeed();
            bool running = _feed != null && _feed.CharacterCount > 0;
            ShowingMatch = running;
            string headerLeft;
            string headerRight;
            if (running)
            {
                BuildMatchLines(Time.time);
                headerLeft = "STANDINGS";
                headerRight = "BANK";
            }
            else
            {
                _lines.Clear();
                _lines.AddRange(AttractLines());
                headerLeft = "110M HURDLES";
                headerRight = "FINAL";
            }
            // 中身が変わったときだけ描き直して送る。
            string key = Key(headerLeft, headerRight, _lines);
            if (key == _shownKey)
            {
                return;
            }
            _shownKey = key;
            Draw(_pixels, headerLeft, running ? Amber : White, headerRight, Amber, _lines);
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
            _panel.GetPropertyBlock(_block);
            _block.SetTexture("_MainTex", _texture);
            _panel.SetPropertyBlock(_block);
        }

        private void BuildMatchLines(float now)
        {
            int count = _feed.CharacterCount;
            var states = new CharacterState[count];
            for (int i = 0; i < count; i++)
            {
                states[i] = _feed.GetState(i);
            }
            TrackBank(states, now);
            int[] order = MatchResults.Rank(states, _feed.Match.Winner, _feed.Rules);
            _lines.Clear();
            foreach (int index in order)
            {
                if (states[index].Combat.HasLeft)
                {
                    continue;
                }
                int rank = ScoreboardHud.RankOf(states, index, _feed.Rules);
                bool scored = TeamRules.ScoreOf(states, index, _feed.Rules) > 0;
                float age = now - _bankAt[index];
                int shown = age < CountUpSeconds
                    ? Mathf.RoundToInt(Mathf.Lerp(_bankFrom[index], _bankTarget[index], Mathf.SmoothStep(0f, 1f, age / CountUpSeconds)))
                    : _bankTarget[index];
                bool flash = age < FlashSeconds && Mathf.FloorToInt(age / 0.1f) % 2 == 0;
                _lines.Add(new Line
                {
                    Rank = rank > 9 ? "9" : rank.ToString(),
                    RankColor = !scored ? Dim : RankColor(rank),
                    Swatch = Bright(_feed.ColorOf(index)),
                    Name = LedName(_feed.LabelOf(index), index),
                    NameColor = index == _feed.LocalCharacter ? Cyan : White,
                    Value = PlayerStatusPlate.FormatCount(shown, true),
                    ValueColor = flash ? Amber : White,
                    Band = ScoreboardHud.IsLeader(_feed, index),
                });
            }
        }

        // 表の数: コインの試合は確定コイン、ミッションサバイバル（M-10）はミッションのポイント。
        private int ScoreValue(in CharacterState state)
        {
            return _feed.Rules != null && _feed.Rules.IsMissions ? state.Mission.Points : state.Coins.Banked;
        }

        // 確定コインが増えたら、前の表示の数から数え上げる（ScoreboardHud.TrackBank と同じ考え）。
        private void TrackBank(CharacterState[] states, float now)
        {
            if (_bankTarget.Length != states.Length)
            {
                _bankFrom = new float[states.Length];
                _bankTarget = new int[states.Length];
                _bankAt = new float[states.Length];
                for (int i = 0; i < states.Length; i++)
                {
                    _bankFrom[i] = ScoreValue(states[i]);
                    _bankTarget[i] = ScoreValue(states[i]);
                    _bankAt[i] = float.NegativeInfinity;
                }
                return;
            }
            for (int i = 0; i < states.Length; i++)
            {
                int banked = ScoreValue(states[i]);
                if (banked == _bankTarget[i])
                {
                    continue;
                }
                if (banked > _bankTarget[i])
                {
                    float age = now - _bankAt[i];
                    _bankFrom[i] = age < CountUpSeconds
                        ? Mathf.Lerp(_bankFrom[i], _bankTarget[i], Mathf.SmoothStep(0f, 1f, age / CountUpSeconds))
                        : _bankTarget[i];
                    _bankAt[i] = now;
                }
                else
                {
                    _bankFrom[i] = banked;
                    _bankAt[i] = float.NegativeInfinity;
                }
                _bankTarget[i] = banked;
            }
        }

        /// <summary>順位の字の色（1 位は金、2 位は銀、3 位は銅、ほかは白）。</summary>
        public static Color32 RankColor(int rank)
        {
            switch (rank)
            {
                case 1: return Gold;
                case 2: return Silver;
                case 3: return Bronze;
                default: return White;
            }
        }

        /// <summary>
        /// 点の字で描ける名前（大文字。描けない字は落とす。英字か数字が 1 つもなければ P1 などの番号）。
        /// </summary>
        public static string LedName(string label, int index)
        {
            var builder = new StringBuilder();
            bool meaningful = false;
            if (!string.IsNullOrEmpty(label))
            {
                foreach (char raw in label.Trim())
                {
                    char c = raw >= 'a' && raw <= 'z' ? (char)(raw - 'a' + 'A') : raw;
                    if (!LedFont.CanDraw(c) || (c == ' ' && builder.Length > 0 && builder[builder.Length - 1] == ' '))
                    {
                        continue;
                    }
                    builder.Append(c);
                    meaningful |= (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
                }
            }
            string name = builder.ToString().Trim();
            return meaningful && name.Length > 0 ? name : SlotLabels.Player(index);
        }

        /// <summary>試合がないときの大会の記録の表（前の得点板の表と同じ）。</summary>
        public static Line[] AttractLines()
        {
            (string rank, string nation, string time, Color32 flag)[] rows =
            {
                ("1", "JPN", "12.97", new Color32(235, 40, 50, 255)),
                ("2", "USA", "13.04", new Color32(60, 90, 220, 255)),
                ("3", "JAM", "13.11", new Color32(40, 190, 80, 255)),
                ("4", "FRA", "13.20", new Color32(70, 110, 240, 255)),
            };
            var lines = new Line[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                lines[i] = new Line
                {
                    Rank = rows[i].rank,
                    RankColor = RankColor(i + 1),
                    Swatch = rows[i].flag,
                    Name = rows[i].nation,
                    NameColor = White,
                    Value = rows[i].time,
                    ValueColor = Amber,
                    Band = i == 0,
                };
            }
            return lines;
        }

        /// <summary>試合がないときの表を描いた絵（シーンの材質に焼く。シーンのビルダー用）。</summary>
        public static Color32[] RenderAttract()
        {
            var pixels = new Color32[Columns * Rows];
            Draw(pixels, "110M HURDLES", White, "FINAL", Amber, AttractLines());
            return pixels;
        }

        /// <summary>1 行の高さと字の倍率（4 人までは 2 倍の字）。</summary>
        public static void LayoutFor(int count, out int scale, out int rowHeight)
        {
            scale = count <= 4 ? 2 : 1;
            rowHeight = scale == 2 ? 19 : 9;
        }

        /// <summary>
        /// 表を pixels（下の行から。Columns × Rows）に描く: 見出し（左と右）、区切りの線、行（帯・色の印・順位・名前・右に寄せた数）。
        /// </summary>
        public static void Draw(Color32[] pixels, string headerLeft, Color32 headerLeftColor, string headerRight, Color32 headerRightColor, IReadOnlyList<Line> lines)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = default;
            }
            DrawText(pixels, headerLeft, 1, HeaderTop, 1, headerLeftColor, Columns);
            DrawText(pixels, headerRight, Columns - 1 - LedFont.Measure(headerRight), HeaderTop, 1, headerRightColor, Columns);
            Fill(pixels, 0, Columns - 1, RuleRow, RuleRow, Rule);
            LayoutFor(lines.Count, out int scale, out int rowHeight);
            int glyph = LedFont.Height * scale;
            int pad = (rowHeight - 1 - glyph) / 2;
            int swatchRight = 1 + 2 * scale;
            int rankX = swatchRight + 2 + scale;
            int nameX = rankX + (LedFont.Width + 1) * scale + 3 * scale;
            // 数は 6 字分の幅を右にとる（名前の長さで数の位置が動かない）。
            int valueWidth = LedFont.Measure("000000", scale);
            int nameRight = Columns - 2 - valueWidth - 3 * scale;
            for (int i = 0; i < lines.Count; i++)
            {
                int top = TableTop + i * rowHeight;
                if (top + rowHeight - 1 > Rows)
                {
                    break;
                }
                Line line = lines[i];
                if (line.Band)
                {
                    Fill(pixels, 0, Columns - 1, top, top + rowHeight - 2, Band);
                }
                int glyphTop = top + pad;
                Fill(pixels, 1, swatchRight, glyphTop, glyphTop + glyph - 1, line.Swatch);
                DrawText(pixels, line.Rank, rankX, glyphTop, scale, line.RankColor, Columns);
                DrawText(pixels, line.Name, nameX, glyphTop, scale, line.NameColor, nameRight);
                string value = line.Value ?? string.Empty;
                DrawText(pixels, value, Columns - 2 - LedFont.Measure(value, scale) + 1, glyphTop, scale, line.ValueColor, Columns);
            }
        }

        // 字を左上 (x, top) から描く（右の端 limit を越える字は描かない）。
        private static void DrawText(Color32[] pixels, string text, int x, int top, int scale, Color32 color, int limit)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            int advance = (LedFont.Width + 1) * scale;
            for (int i = 0; i < text.Length; i++)
            {
                int left = x + i * advance;
                if (left + LedFont.Width * scale > limit + 1)
                {
                    return;
                }
                if (!LedFont.TryGet(text[i], out string[] glyph))
                {
                    continue;
                }
                for (int row = 0; row < LedFont.Height; row++)
                {
                    for (int col = 0; col < LedFont.Width; col++)
                    {
                        if (glyph[row][col] == '#')
                        {
                            Fill(pixels, left + col * scale, left + col * scale + scale - 1, top + row * scale, top + row * scale + scale - 1, color);
                        }
                    }
                }
            }
        }

        // 長方形を塗る（上からの行。面の外は描かない）。
        private static void Fill(Color32[] pixels, int x0, int x1, int top, int bottom, Color32 color)
        {
            for (int y = Mathf.Max(0, top); y <= Mathf.Min(Rows - 1, bottom); y++)
            {
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(Columns - 1, x1); x++)
                {
                    pixels[Index(x, y)] = color;
                }
            }
        }

        private static int Index(int column, int rowFromTop)
        {
            return (Rows - 1 - rowFromTop) * Columns + column;
        }

        // プレイヤーの色を LED で見える明るさに（いちばん強い成分を 0.75 以上に）。
        private static Color32 Bright(Color color)
        {
            float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            if (max > 0.001f && max < 0.75f)
            {
                color *= 0.75f / max;
            }
            color.a = 1f;
            return color;
        }

        private static string Key(string left, string right, List<Line> lines)
        {
            var key = new StringBuilder(left).Append('|').Append(right);
            foreach (Line line in lines)
            {
                key.Append('|').Append(line.Rank).Append(line.RankColor.r).Append(line.Swatch.r).Append(line.Swatch.g).Append(line.Swatch.b)
                    .Append(line.Name).Append(line.NameColor.b).Append(line.Value).Append(line.ValueColor.b).Append(line.Band ? 'B' : '-');
            }
            return key.ToString();
        }

        private void FindFeed()
        {
            if (_feed is MonoBehaviour gone && gone == null)
            {
                _feed = null;
            }
            if (_feed != null || Time.unscaledTime < _nextFeedSearch)
            {
                return;
            }
            _nextFeedSearch = Time.unscaledTime + 1f;
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour is ISimulationFeed feed)
                {
                    _feed = feed;
                    return;
                }
            }
        }
    }
}
