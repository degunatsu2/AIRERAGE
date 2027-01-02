using System;
using System.Collections.Generic;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.Social;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 試合の結果の画面（docs/23 6.30。2026-12-22 のユーザーの要望: 1 枚に詰めた表は見づらいので 2 ページに分ける）。MatchHud が持ち、
    /// OnGUI の中で描く。
    /// - 1 ページ目 RANKING: 左に 1 位を大きく（キャラクターの 3D モデル〈ResultModels。モデルがまだなければロゴ〉・名前・BANK）、右に 2 位以降を小さく（右上の表と同じ札）。チーム対戦は、
    ///   左に勝ったチーム（合計と全員の札）、右にほかのチーム。称号（MVP など）はアイコンにして、それぞれの札の右上に付ける。
    /// - 2 ページ目 STATS: 行が各データ、列がプレイヤーの表（ResultsTable）。いちばんよい数字はオレンジ色の太字。いちばん下の行に称号の
    ///   アイコンと名前（1 ページ目のアイコンが何の印かをここで覚えられる）。
    /// 出し方（docs/15 6.80）: 後ろの絵（ResultAct）が画面を覆ってから左へ引き、1 位の札が叩きつけられ、中身が順に現れ、2 位以降の札が右から着き、
    /// 最後に称号の印が 1 つずつ押される。確定コインは 0 から数え上がる。表は上の線が伸びてから、下へ開く。
    /// ランク戦（O-3）は、1 ページ目の札に紋章と増減、下に自分のレートの帯（RankedResultPanel）。
    /// 大きさは 1920×1080 の画面を基準に決め、字も絵も画面の実際の点で描く（引き伸ばしてぼやけない）。画面の下は結果のメニュー（ResultsMenu）の
    /// ために空ける。ページは TAB ／ Q・E ／ LB・RB（ResultsMenu が読む）か、上の見出しのクリックで切り替える。
    /// </summary>
    public sealed class ResultsView : IDisposable
    {
        public const int PageCount = 2;

        // 基準の大きさ（1920×1080）の中の配置。y 0〜ContentHeight を使い、その下は結果のメニューのボタンの帯。
        private const float BaseWidth = 1920f;
        private const float ContentHeight = 880f;
        private const float MenuHeight = 200f;
        private const float Top = 108f;
        private const float Bottom = 856f;
        private const float HeroLeft = 140f;
        private const float HeroWidth = 780f;
        // 右の札の列に使う幅（左の端と右の端）と、ランク戦の紋章と増減に使う幅。
        private const float ListLeft = 1010f;
        private const float ListRight = 1850f;
        private const float RankedColumn = 164f;
        private const float RankedBand = 160f;
        private const float TeamHeader = 40f;

        /// <summary>いちばんよい数字の色（オレンジ）。</summary>
        public static readonly Color BestColor = new Color(1f, 0.6f, 0.14f);

        private readonly Dictionary<int, PlayerStatusPlate> _plates = new Dictionary<int, PlayerStatusPlate>();
        private readonly ResultModels _models = new ResultModels();
        private readonly Vector3[] _corners = new Vector3[4];
        private readonly Vector2[] _uv = new Vector2[4];
        private RankedResultPanel _ranked;
        private float _shownAt = -100f;
        private float _pageAt = -100f;
        private int _pageStep = 1;
        private float _u = 1f;
        private float _x;
        private float _y;

        private readonly ResultAct _act = new ResultAct();
        // 1 位の札・2 位以降の札・チームの見出しの場所（基準の大きさ）と、2 位以降の札の倍率。
        private readonly List<Rect> _rows = new List<Rect>(8);
        private readonly List<Rect> _teamHeaders = new List<Rect>(4);
        private float _listScale = 1f;
        private Rect _hero;
        private Color _winner = Skin.Gold;
        private string _wall = "WINNER";
        private int _stamps;

        /// <summary>出しているページ（0: 順位、1: データの表）。</summary>
        public int Page { get; private set; }

        /// <summary>今の倍率（基準の 1920×1080 に対する。テスト用）。</summary>
        public float Scale => _u;

        /// <summary>ランク戦の表示（テスト用にも見せる）。</summary>
        public RankedResultPanel RankedPanel => _ranked ?? (_ranked = new RankedResultPanel());

        /// <summary>背景を暗くする色（試合の画面の上に敷く。結果の札と下の項目はこの上に出す）。</summary>
        public static readonly Color Shade = new Color(0.01f, 0.02f, 0.05f, 0.62f);

        /// <summary>今の背景の暗さ（0〜1。後ろの絵が画面を覆った瞬間に暗くする。後ろの絵のない検証用のシーンでは、0.3 秒で暗くする）。</summary>
        public float ShadeAmount => !ShadeByMenu ? Ease(Age / 0.3f) : Age >= ResultAct.Covered ? 1f : 0f;

        /// <summary>結果を出してからの秒。</summary>
        public float Age => Time.unscaledTime - _shownAt;

        private float PageAge => Time.unscaledTime - _pageAt;

        // 中身の動きの時刻（ResultAct の時計）と、開いてからまだページをめくっていないか。
        private float Clock => ResultAct.Clock(Age, PageAge);
        private bool Opening => !ResultAct.Turned(Age, PageAge);

        /// <summary>
        /// 背景を暗くするのを、下の項目の画面（ResultsMenu。uGUI）に任せるか。OnGUI は uGUI より手前に描くので、ここで画面全体を暗くすると
        /// REMATCH などの項目まで暗くなり、押せないように見えた（2026-12-22 のユーザーの指摘）。項目の画面が自分の札の後ろに暗い面を敷く。
        /// </summary>
        public bool ShadeByMenu { get; set; }

        /// <summary>結果を出し始めた（1 ページ目から、出てくる動きをやり直す）。</summary>
        public void Open(ISimulationFeed feed, CharacterState[] states, IReadOnlyList<int> ranking)
        {
            Page = 0;
            _shownAt = Time.unscaledTime;
            _pageAt = _shownAt;
            _pageStep = 1;
            Arrange(feed, states, ranking);
            PrepareModels(feed, states, ranking);
        }

        /// <summary>結果をしまった（再戦など）。3D モデルの舞台を止める。</summary>
        public void Close()
        {
            _models.Clear();
        }

        /// <summary>勝った人 player の 3D モデルの舞台（モデルがなければ null。テスト用）。</summary>
        public SelectModelStage ModelOf(int player) => _models.StageOf(player);

        // 1 位の札（チーム対戦は、3 人までの勝ったチーム）に立つ 3D モデル。
        private void PrepareModels(ISimulationFeed feed, CharacterState[] states, IReadOnlyList<int> ranking)
        {
            _models.Clear();
            if (ranking.Count == 0)
            {
                return;
            }
            bool teams = TeamRules.IsTeamMatch(states);
            int winners = Winners(states, ranking, teams);
            if (LogoSize(winners) <= 0f && teams)
            {
                return;
            }
            for (int i = 0; i < winners; i++)
            {
                if (teams)
                {
                    _models.Add(feed, ranking[i], new SelectModelStage.Framing(2.5f, 0.06f), new SelectModelStage.Framing(1.12f, -0.76f));
                }
                else
                {
                    _models.Add(feed, ranking[i], new SelectModelStage.Framing(2.62f, 0.13f), new SelectModelStage.Framing(1.5f, -0.4f));
                }
            }
        }

        // 勝ったチームの、ロゴ（3D モデル）の大きさ。人数が多いと出さない（全員の札だけにする）。
        private static float LogoSize(int count) => count == 1 ? 260f : count == 2 ? 220f : count == 3 ? 160f : 0f;

        /// <summary>1 位の札の外に並ぶ札の数（2 位以降。チーム対戦は、ほかのチームの人）。</summary>
        public int RowCount => _rows.Count;

        /// <summary>n 番目（1 位の人の 1 つ目が 0）の称号の印が押される時刻（結果を出してからの秒）。</summary>
        public float StampAt(int n) => ResultAct.RowAt(_rows.Count) + 0.12f + n * 0.075f;

        /// <summary>後ろの絵を描く（ResultsMenu が、暗くする面の上・下の項目の後ろに置いた層から呼ぶ）。</summary>
        public void PaintAct(ShapeBrush b, float width)
        {
            _act.Flash = AccessibilitySettings.Current.Flash01;
            _act.Paint(b, width, new ResultAct.Look
            {
                Time = Age, PageTime = PageAge, Page = Page, PageStep = _pageStep, Color = _winner, Wall = _wall, Hero = _hero, Rows = _rows,
            });
            _act.PaintHeading(b, width, Age, "RESULT", 110f, 74f, 38f, Skin.Gold);
        }

        /// <summary>ページを step だけ進める（端の次は反対の端）。</summary>
        public void Turn(int step)
        {
            SetPage(((Page + step) % PageCount + PageCount) % PageCount, step);
        }

        private void SetPage(int page, int step)
        {
            if (page == Page)
            {
                return;
            }
            Page = page;
            _pageStep = step >= 0 ? 1 : -1;
            _pageAt = Time.unscaledTime;
        }

        /// <summary>結果を描く。states は番号の順の状態、ranking は順位の順の番号、awards は番号の順の称号。戻り値はページの見出しを押したか。</summary>
        public bool Draw(ISimulationFeed feed, MatchRules rules, CharacterState[] states, IReadOnlyList<int> ranking, IReadOnlyList<MatchAward[]> awards)
        {
            _u = Mathf.Min(Screen.width / BaseWidth, Screen.height / (ContentHeight + MenuHeight));
            _x = (Screen.width - BaseWidth * _u) * 0.5f;
            _y = Mathf.Max(0f, (Screen.height - (ContentHeight + MenuHeight) * _u) * 0.5f);
            Arrange(feed, states, ranking);
            if (Age >= ResultAct.Impact)
            {
                _models.Play();
            }
            if (!ShadeByMenu)
            {
                Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(Shade.r, Shade.g, Shade.b, Shade.a * ShadeAmount));
            }
            if (Age < ResultAct.Covered)
            {
                // 後ろの絵が画面を覆うまでは、上に何も描かない。
                return false;
            }
            bool turned = DrawHeader();
            if (Page == 0)
            {
                DrawRanking(feed, rules, states, ranking, awards);
            }
            else
            {
                DrawStats(feed, rules, states, ranking, awards);
            }
            GUI.color = Color.white;
            return turned;
        }

        public void Dispose()
        {
            foreach (PlayerStatusPlate plate in _plates.Values)
            {
                plate.Dispose();
            }
            _plates.Clear();
            _models.Dispose();
        }

        // ---------------------------------------------------------------- 見出しとページの札

        private bool DrawHeader()
        {
            if (!ShadeByMenu)
            {
                // 後ろの絵（ResultAct.PaintHeading）がない検証用のシーンだけ、ここで描く。
                Write("RESULT", 110f, 55f, 36f, 0f, Skin.Gold);
            }
            bool turned = false;
            string[] names = { "RANKING", "STATS" };
            const float width = 250f;
            const float height = 46f;
            const float gap = 14f;
            float left = BaseWidth * 0.5f - (width * PageCount + gap * (PageCount - 1)) * 0.5f;
            // 選んでいる札（金）は、前の見出しから今の見出しへ、伸びながら滑る。
            float slide = Opening ? 1f : UiEase.Expo(UiEase.Clamp01(PageAge / 0.26f));
            float stretch = Opening ? 0f : 60f * Mathf.Sin(Mathf.PI * UiEase.Clamp01(PageAge / 0.16f));
            float at = Mathf.Lerp(PageCount - 1 - Page, Page, slide) * (width + gap);
            for (int i = 0; i < PageCount; i++)
            {
                float middle = TabMiddle(i, height);
                DrawTab(left + i * (width + gap) + width * 0.5f, middle, width, height, false);
                if (i == PageCount - 1)
                {
                    DrawTab(left + at + width * 0.5f, middle, width + stretch, height, true);
                }
            }
            for (int i = 0; i < PageCount; i++)
            {
                float middle = TabMiddle(i, height);
                bool active = i == Page;
                Write($"{i + 1}  {names[i]}", left + i * (width + gap) + width * 0.5f, middle, 15.5f, 0.5f, active ? Skin.Ink : new Color(0.8f, 0.85f, 0.92f));
                // 押されたか（見た目は上の札。透明なボタン）。
                if (!active && GUI.Button(R(left + i * (width + gap), middle - height * 0.5f, width, height), GUIContent.none, GUIStyle.none))
                {
                    SetPage(i, i - Page);
                    turned = true;
                }
            }
            HudCanvas.Word(Loc.T("TAB / LB RB: NEXT PAGE", "TAB ／ LB・RB: ページの切り替え"), R(left + PageCount * (width + gap) + 16f, 34f + height * 0.5f, 0f, 0f).position, 12f * _u,
                new Color(1f, 1f, 1f, UiEase.Span(Age, ResultAct.Covered + 0.25f, 0.2f)), 0f);
            return turned;
        }

        // 見出しの札の真ん中の高さ（上から落ちてきて、少し弾む）。
        private float TabMiddle(int i, float height)
        {
            return 34f + height * 0.5f - 90f * (1f - UiEase.OutBack(UiEase.Span(Age, ResultAct.Covered + 0.08f + i * 0.045f, 0.24f), 1.3f));
        }

        private void DrawTab(float x, float y, float width, float height, bool on)
        {
            if (!HudCanvas.Painting)
            {
                return;
            }
            ResultBlade.Tab(Open(x, y), width, height, on);
            HudCanvas.End();
        }

        // ---------------------------------------------------------------- 1 ページ目: 順位

        // 1 位の札と 2 位以降の札の場所を決める（後ろの絵も同じ場所を使う）。
        private void Arrange(ISimulationFeed feed, CharacterState[] states, IReadOnlyList<int> ranking)
        {
            _rows.Clear();
            _teamHeaders.Clear();
            if (ranking.Count == 0)
            {
                return;
            }
            var ranked = feed as IRankedFeed;
            float bottom = RankedResultPanel.HasOwn(ranked) ? Bottom - RankedBand : Bottom;
            _hero = new Rect(HeroLeft, Top, HeroWidth, bottom - Top);
            bool teams = TeamRules.IsTeamMatch(states);
            _winner = teams ? TeamColors.Of(states[ranking[0]].Combat.Team) : feed.ColorOf(ranking[0]);
            _wall = teams ? TeamColors.NameOf(states[ranking[0]].Combat.Team) + " WINS" : "WINNER";
            int from = Winners(states, ranking, teams);
            int count = ranking.Count - from;
            if (count <= 0)
            {
                return;
            }
            int headers = 0;
            int last = teams ? states[ranking[0]].Combat.Team : -1;
            for (int i = from; teams && i < ranking.Count; i++)
            {
                if (states[ranking[i]].Combat.Team != last)
                {
                    last = states[ranking[i]].Combat.Team;
                    headers++;
                }
            }
            float gap = count <= 3 ? 44f : 24f;
            float room = bottom - Top - 16f;
            _listScale = Mathf.Clamp((room - gap * (count - 1) - headers * (TeamHeader + 12f)) / (count * PlayerStatusPlate.BaseHeight), 0.8f, 2f);
            float width = PlayerStatusPlate.BaseWidth * _listScale;
            float height = PlayerStatusPlate.BaseHeight * _listScale;
            float total = count * height + (count - 1) * gap + headers * (TeamHeader + 12f);
            float y = Top + 8f + Mathf.Max(0f, (room - total) * 0.5f);
            float rankedWidth = RankedResultPanel.Applies(ranked) ? RankedColumn : 0f;
            // 札の左には順位・投票の印の余白（40）を残して、列の真ん中に置く。
            float x = ListLeft + 40f + Mathf.Max(0f, (ListRight - ListLeft - 40f - width - rankedWidth) * 0.5f);
            last = teams ? states[ranking[0]].Combat.Team : -1;
            for (int i = from; i < ranking.Count; i++)
            {
                int team = states[ranking[i]].Combat.Team;
                if (teams && team != last)
                {
                    last = team;
                    _teamHeaders.Add(new Rect(x - 40f, y, width + 40f, TeamHeader));
                    y += TeamHeader + 12f;
                }
                _rows.Add(new Rect(x, y, width, height));
                y += height + gap;
            }
        }

        // 1 位の札に入る人数（チーム対戦は、勝ったチームの人数）。
        private static int Winners(CharacterState[] states, IReadOnlyList<int> ranking, bool teams)
        {
            int winners = 1;
            while (teams && winners < ranking.Count && states[ranking[winners]].Combat.Team == states[ranking[0]].Combat.Team)
            {
                winners++;
            }
            return winners;
        }

        private void DrawRanking(ISimulationFeed feed, MatchRules rules, CharacterState[] states, IReadOnlyList<int> ranking, IReadOnlyList<MatchAward[]> awards)
        {
            if (ranking.Count == 0)
            {
                return;
            }
            var ranked = feed as IRankedFeed;
            bool teams = TeamRules.IsTeamMatch(states);
            int winners = Winners(states, ranking, teams);
            _stamps = 0;
            float scale = Opening ? ResultAct.HeroScale(Age) : 1f;
            if (scale > 0f)
            {
                // 開いたときは奥へ叩きつけられて、少し揺れる。めくって戻ったときは、左から滑り込む。
                float hit = Age - ResultAct.Impact;
                float side = !Opening ? -820f * (1f - UiEase.Expo(UiEase.Clamp01(PageAge / 0.34f)))
                    : hit > 0f && hit < 0.4f ? 12f * AccessibilitySettings.Current.Shake01 * Mathf.Exp(-hit * 15f) * Mathf.Sin(hit * 80f) : 0f;
                Matrix4x4 before = Transformed(_hero.center, scale, side);
                if (teams)
                {
                    DrawHeroTeam(_hero, feed, rules, states, ranking, winners, awards);
                }
                else
                {
                    DrawHero(_hero, feed, rules, states, ranking[0], AwardsOf(awards, ranking[0]));
                    if (RankedResultPanel.Applies(ranked))
                    {
                        // 順位の四角の下（ロゴの左）。
                        DrawRankedRow(ranked, ranking[0], _hero.x + 96f, _hero.y + 134f, 76f);
                    }
                }
                GUI.matrix = before;
            }
            DrawOthers(feed, rules, states, ranking, winners, teams, awards, ranked);
            if (RankedResultPanel.HasOwn(ranked))
            {
                float rise = 260f * (1f - UiEase.Expo(UiEase.Span(Clock, ResultAct.RowAt(_rows.Count), 0.4f)));
                Matrix4x4 matrix = Zoomed(R(HeroLeft, _hero.yMax + 12f + rise, 0f, 0f).position);
                RankedPanel.DrawOwn(ranked, new Rect(0f, 0f, BaseWidth - HeroLeft * 2f, RankedResultPanel.Height));
                GUI.matrix = matrix;
            }
        }

        // 1 位の人の大きな札: 回る光の筋と、キャラクターのロゴ・王冠・名前・BANK。右上に称号のアイコンと名前。
        private void DrawHero(Rect area, ISimulationFeed feed, MatchRules rules, CharacterState[] states, int index, MatchAward[] awards)
        {
            Color color = feed.ColorOf(index);
            // 高さが足りないとき（ランク戦の帯があるとき）は、中身を詰める。
            float k = area.height / (Bottom - Top);
            float cx = area.center.x;
            float logoY = area.y + 246f * k;
            float logoSize = 330f * k;
            // 中身は、札がぶつかった後に、数コマずつずらして現れる（ぶつかる瞬間は、札とロゴだけ）。
            float s = Clock - ResultAct.Impact;
            DrawHeroPlate(area, color, new Vector2(cx, logoY), area.y + 440f * k, s, "BANK", PlayerCards.PatternOf(feed, index));
            float pop = s > 0f ? 1f + 0.2f * Mathf.Exp(-s * 8f) * Mathf.Cos(s * 25f) : 1.2f;
            Texture2D logo = ScoreboardHud.LogoOf(feed, index);
            float crownX = cx;
            float crownY = logoY - logoSize * 0.5f - 24f * k;
            if (_models.StageOf(index) != null)
            {
                DrawHeroModel(area, index, color, area.y + 440f * k, k);
                crownX = area.x + 296f;
                crownY = area.y + 66f;
            }
            else if (logo != null)
            {
                float breathe = 5f * Mathf.Sin(Time.unscaledTime * 1.7f) * UiEase.Span(s, 0.5f, 0.6f);
                DrawTexture(R(cx - logoSize * 0.5f * pop, logoY - logoSize * 0.5f * pop + breathe, logoSize * pop, logoSize * pop), logo, Color.white);
            }
            DrawCrown(crownX, crownY, 112f * k, s);
            DrawStampedPlace(area.x + 164f, area.y + 74f, 96f, 1, UiEase.Span(s, 0.03f, 0.1f));
            DrawSocialMarks(feed, index, area.x + 60f, area.y + 6f, 92f);

            // 名前は、墨の面のすぐ上の段。
            float nameY = area.y + 516f * k;
            Write(feed.LabelOf(index), cx - 18f, nameY, 42f * k, 0.5f, Color.white, area.width - 190f, UiEase.Span(s, 0.08f, 0.3f));
            TitleDef title = PlayerCards.TitleOf(feed, index);
            if (title != null)
            {
                Write(CardCatalog.TitleText(title, Loc.Japanese), cx - 21f, nameY + 45f * k, 15f, 0.5f, Color.Lerp(color, Color.white, 0.55f), area.width - 200f, UiEase.Span(s, 0.14f, 0.3f));
            }
            bool missions = rules != null && rules.IsMissions;
            long score = ResultsTable.ValueOf(ResultRow.Score, default, states[index], missions);
            DrawScore(cx - 26f, area.y + 612f * k, score, missions, 62f * k, s - 0.13f);
            // 小さな数（右の札と同じ 3 つ）: 持っていたコイン・撃破・撃破された。
            float cellY = area.y + 698f * k;
            string[] values = { PlayerStatusPlate.FormatCount(states[index].Coins.Held, false), HudCanvas.Number(states[index].Combat.Knockouts), HudCanvas.Number(states[index].Combat.Falls) };
            const float cell = 178f;
            for (int i = 0; i < values.Length; i++)
            {
                // 印と数をまとめて、欄の真ん中に寄せる。
                const float size = 23f;
                float textWidth = HudCanvas.Width(values[i], size);
                float x = cx - 34f + (i - 1) * cell - (46f + textWidth) * 0.5f;
                float rise = UiEase.Span(s, 0.24f + i * 0.05f, 0.28f);
                if (rise > 0f && HudCanvas.Painting)
                {
                    ShapeBrush b = Open(x + 17f, cellY);
                    b.Scale(UiEase.OutBack(rise, 2f));
                    Small(b, i, 36f);
                    HudCanvas.End();
                    Write(values[i], x + 46f, cellY, size, 0f, Color.white, 0f, rise);
                }
                if (i > 0 && HudCanvas.Painting)
                {
                    float line = UiEase.Expo(UiEase.Span(s, 0.22f + i * 0.05f, 0.24f));
                    Open(cx - 34f + (i - 1.5f) * cell, cellY).Slant(0f, 0f, 5f, 34f * line, Skin.Lean, color);
                    HudCanvas.End();
                }
            }
            // 長い名前（COMBO ARTIST など）が、斜めの右の縁に触れないだけ内へ。
            DrawAwards(awards, area.xMax - 96f, area.y + 66f, 96f, true);
        }

        // 1 位の人の 3D モデル: 色の面に立ち、足もとは境目の線と墨の面の後ろに隠れる。頭は札の上の辺から少しはみ出してよい。field は色の面の下の端。
        private void DrawHeroModel(Rect area, int index, Color color, float field, float k)
        {
            float reach = area.width * 0.5f * ResultBlade.Slope;
            var rect = new Rect(area.x, area.y - 22f, area.width, field + reach - area.y + 22f);
            DrawModel(index, rect, field + reach, field - reach);
            if (HudCanvas.Painting)
            {
                Vector2 center = area.center;
                ResultBlade.HeroEdge(Open(center.x, center.y), area.width, area.height, color, center.y - field);
                HudCanvas.End();
            }
        }

        // 舞台の絵を rect（基準の座標）に出す。下の辺は、左の端が left、右の端が right の高さの斜めの線で切る。
        private void DrawModel(int index, Rect rect, float left, float right)
        {
            SelectModelStage stage = _models.StageOf(index);
            Rect at = R(rect.x, rect.y, rect.width, rect.height);
            stage.FixedSize = new Vector2Int(Mathf.RoundToInt(at.width), Mathf.RoundToInt(at.height));
            if (!HudCanvas.Painting || stage.Texture == null)
            {
                return;
            }
            _corners[0] = new Vector3(at.xMin, at.yMin);
            _corners[1] = new Vector3(at.xMax, at.yMin);
            _corners[2] = new Vector3(at.xMax, R(0f, right, 0f, 0f).y);
            _corners[3] = new Vector3(at.xMin, R(0f, left, 0f, 0f).y);
            for (int i = 0; i < _corners.Length; i++)
            {
                _uv[i] = new Vector2((_corners[i].x - at.xMin) / at.width, 1f - (_corners[i].y - at.yMin) / at.height);
            }
            HudCanvas.Picture(CharacterModelSet.Load().HudPicture, stage.Texture, _corners, _uv);
        }

        // 勝ったチームの大きな札: チームの名前と合計、人数が少なければ 3D モデル（なければロゴ）、全員の札（称号はそれぞれの札の右上）。
        private void DrawHeroTeam(Rect area, ISimulationFeed feed, MatchRules rules, CharacterState[] states, IReadOnlyList<int> ranking, int count,
            IReadOnlyList<MatchAward[]> awards)
        {
            int team = states[ranking[0]].Combat.Team;
            Color color = TeamColors.Of(team);
            float s = Clock - ResultAct.Impact;
            DrawHeroPlate(area, color, new Vector2(area.center.x, area.y + 200f), area.y + 186f, s, "TEAM", null);
            DrawStampedPlace(area.x + 164f, area.y + 74f, 96f, 1, UiEase.Span(s, 0.03f, 0.1f));
            DrawCrown(area.xMax - 104f, area.y + 66f, 104f, s);
            Write(TeamColors.NameOf(team), area.center.x + 10f, area.y + 52f, 40f, 0.5f, Color.white, area.width - 390f, UiEase.Span(s, 0.05f, 0.26f));
            bool missions = rules != null && rules.IsMissions;
            DrawScore(area.center.x + 6f, area.y + 124f, TeamRules.ScoreOf(states, ranking[0], rules), missions, 48f, s - 0.1f);

            float top = area.y + 214f;
            float room = area.yMax - 34f - top;
            float logos = LogoSize(count);
            if (logos > 0f)
            {
                float step = Mathf.Min(logos + 30f, (area.width - 200f) / count);
                bool modelled = false;
                for (int i = 0; i < count; i++)
                {
                    if (_models.StageOf(ranking[i]) != null)
                    {
                        // 3D モデル（腰から上。足もとの線は、全員を描いた後に引く）。
                        float wide = Mathf.Min(step + 60f, 420f);
                        float floor = top + logos + 12f;
                        float tall = logos + 62f;
                        DrawModel(ranking[i], new Rect(area.center.x + (i - (count - 1) * 0.5f) * step - wide * 0.5f, floor - tall, wide, tall), floor, floor);
                        modelled = true;
                        continue;
                    }
                    Texture2D logo = ScoreboardHud.LogoOf(feed, ranking[i]);
                    float pop = UiEase.OutBack(UiEase.Span(s, 0.06f + i * 0.05f, 0.24f), 2f) * logos;
                    if (logo != null && pop > 0f)
                    {
                        float x = area.center.x + (i - (count - 1) * 0.5f) * step;
                        DrawTexture(R(x - pop * 0.5f, top + (logos - pop) * 0.5f, pop, pop), logo, Color.white);
                    }
                }
                if (modelled && HudCanvas.Painting)
                {
                    Open(area.center.x, top + logos + 12f).Slant(0f, 0f, (area.width - 170f) * UiEase.Expo(UiEase.Span(s, 0.04f, 0.3f)), 6f, Skin.Lean, color);
                    HudCanvas.End();
                }
                top += logos + 26f;
                room -= logos + 26f;
            }
            const float gap = 20f;
            float scale = Mathf.Clamp((room - gap * (count - 1)) / (count * PlayerStatusPlate.BaseHeight), 0.8f, 1.5f);
            float height = PlayerStatusPlate.BaseHeight * scale;
            float y = top + Mathf.Max(0f, (room - count * height - (count - 1) * gap) * 0.5f);
            for (int i = 0; i < count; i++)
            {
                float width = PlayerStatusPlate.BaseWidth * scale;
                float x = area.center.x - width * 0.5f;
                float grow = UiEase.OutBack(UiEase.Span(s, 0.12f + i * 0.06f, 0.24f), 1.4f);
                if (grow > 0f)
                {
                    Matrix4x4 before = Transformed(new Vector2(area.center.x, y + height * 0.5f), Mathf.Lerp(0.6f, 1f, grow), 0f);
                    DrawPlate(feed, rules, states, ranking[i], x, y, scale, 1, AwardsOf(awards, ranking[i]), false, s - 0.12f - i * 0.06f);
                    GUI.matrix = before;
                }
                y += height + gap;
            }
        }

        // 2 位以降の札（右の列。場所は Arrange が決めたもの）。チーム対戦はチームごとに見出しを付ける。右から 1 枚ずつ着く。
        private void DrawOthers(ISimulationFeed feed, MatchRules rules, CharacterState[] states, IReadOnlyList<int> ranking, int from, bool teams,
            IReadOnlyList<MatchAward[]> awards, IRankedFeed ranked)
        {
            int place = 1;
            int header = 0;
            int last = teams ? states[ranking[0]].Combat.Team : -1;
            for (int i = from; i < ranking.Count; i++)
            {
                int index = ranking[i];
                int team = states[index].Combat.Team;
                Rect row = _rows[i - from];
                float x = row.x + ResultAct.RowOffset(i - from, Clock);
                if (teams && team != last)
                {
                    last = team;
                    place++;
                    Rect head = _teamHeaders[header++];
                    DrawTeamHeader(new Rect(head.x + x - row.x, head.y, head.width, head.height), place, team, TeamRules.ScoreOf(states, index, rules), rules);
                }
                int rank = teams ? place : i + 1;
                DrawPlate(feed, rules, states, index, x, row.y, _listScale, rank, AwardsOf(awards, index), true, Clock - ResultAct.RowAt(i - from));
                if (RankedResultPanel.Applies(ranked))
                {
                    DrawRankedRow(ranked, index, x + row.width + 24f, row.center.y - 38f, 76f);
                }
            }
        }

        // 1 人の札（右上の表と同じ形）と、その右上の角の称号のアイコン。age は札が着いてからの秒（確定コインを 0 から数え上げる）。
        private void DrawPlate(ISimulationFeed feed, MatchRules rules, CharacterState[] states, int index, float x, float y, float scale, int rank,
            MatchAward[] awards, bool marks, float age)
        {
            PlayerStatusPlate plate = PlateOf(scale * _u);
            Rect rect = R(x, y, PlayerStatusPlate.BaseWidth * scale, PlayerStatusPlate.BaseHeight * scale);
            var look = new PlayerStatusPlate.Look();
            if (rules != null && rules.IsMissions)
            {
                // ミッションサバイバル（M-10）は、大きな欄にミッションのポイント。
                look.Points = true;
                look.HasShownBank = true;
                look.ShownBank = states[index].Mission.Points;
            }
            else if (age < CountSeconds)
            {
                look.HasShownBank = true;
                look.ShownBank = (int)Counted(states[index].Coins.Banked, age);
            }
            bool scored = TeamRules.ScoreOf(states, index, rules) > 0;
            plate.Draw(rect, rank, scored, feed.LabelOf(index), feed.ColorOf(index), states[index], false, look, new Color(1f, 0.85f, 0.2f),
                ScoreboardHud.LogoOf(feed, index), abbreviate: false, pattern: PlayerCards.PatternOf(feed, index), slot: index);
            GUI.color = Color.white;
            float height = PlayerStatusPlate.BaseHeight * scale;
            float icon = Mathf.Clamp(height * 0.6f, 38f, 70f);
            DrawAwards(awards, x + PlayerStatusPlate.BaseWidth * scale - icon * 0.42f, y + icon * 0.2f, icon, false);
            if (marks)
            {
                DrawSocialMarks(feed, index, x - 46f, y, height);
            }
        }

        // 称号のアイコン（右の端の 1 つの中心が right、中心の高さが centerY。左へ並べる）。全員の札が着いてから、判を押すように 1 つずつ現れる
        // （1 位の人から順に StampAt の時刻。音は MatchHud が同じ時刻に鳴らす）。
        private void DrawAwards(MatchAward[] awards, float right, float centerY, float size, bool names)
        {
            if (awards == null)
            {
                return;
            }
            float step = names ? Mathf.Max(size + 8f, 128f) : size + 5f;
            float clock = Clock;
            for (int i = 0; i < awards.Length && i < MatchAwards.MaxPerPlayer; i++)
            {
                // 大事な称号（MVP など。並びの前）を左に。
                float x = right - (Mathf.Min(awards.Length, MatchAwards.MaxPerPlayer) - 1 - i) * step;
                // 着く時刻に向かって速く縮み（押される）、着いた瞬間に光って、少し沈んでから戻る。
                float age = clock - StampAt(_stamps++);
                float k = UiEase.Clamp01((age + 0.1f) / 0.1f);
                if (k <= 0f)
                {
                    continue;
                }
                float s = size * (age < 0f ? Mathf.Lerp(2.4f, 1f, UiEase.InCubic(k)) : 1f - 0.12f * Mathf.Exp(-age * 16f) * Mathf.Cos(age * 30f));
                if (age >= 0f && age < 0.3f && HudCanvas.Painting)
                {
                    ResultBlade.Stamp(Open(x, centerY), size, age, AwardText.ColorOf(awards[i]));
                    HudCanvas.End();
                }
                DrawTexture(R(x - s * 0.5f, centerY - s * 0.5f, s, s), AwardIcons.Texture(awards[i]), new Color(1f, 1f, 1f, k));
                if (names)
                {
                    HudCanvas.Word(AwardText.Title(awards[i]), R(x, centerY + size * 0.5f + 13f, 0f, 0f).position, 10.5f * _u, WithAlpha(Color.white, UiEase.Span(age, 0f, 0.12f)));
                }
            }
        }

        // ---------------------------------------------------------------- 2 ページ目: データの表

        private void DrawStats(ISimulationFeed feed, MatchRules rules, CharacterState[] states, IReadOnlyList<int> ranking, IReadOnlyList<MatchAward[]> awards)
        {
            int count = ranking.Count;
            if (count == 0)
            {
                return;
            }
            bool missions = rules != null && rules.IsMissions;
            bool teams = TeamRules.IsTeamMatch(states);
            const float label = 330f;
            const float margin = 80f;
            const float rowHeight = 45f;
            const float groupGap = 9f;
            const float header = 92f;
            const float awardRow = 84f;
            float column = Mathf.Min(260f, (BaseWidth - margin * 2f - label) / count);
            float width = label + column * count;
            float age = PageAge;
            float left = (BaseWidth - width) * 0.5f;
            float y = Top + (teams ? 4f : 14f);
            float height = (teams ? 30f : 0f) + header + ResultsTable.Rows.Count * rowHeight + 4f * groupGap + awardRow;
            // 上の線が真ん中から伸び、そこから下へ開く（開く所までで切る）。
            float panelTop = y - 10f;
            float panelWidth = width + 52f;
            float panelHeight = height + 24f;
            float stretch = UiEase.Expo(UiEase.Span(age, 0.02f, 0.24f));
            float open = UiEase.Expo(UiEase.Span(age, 0.1f, 0.34f));
            if (!HudCanvas.Painting || stretch <= 0f)
            {
                return;
            }
            // 図形と文字は 1 つにまとめて描く。原点は表の左上（left, panelTop）。x は表の中の横の位置、Y(…) は基準の高さから。
            float originX = left;
            float originY = panelTop;
            ShapeBrush b = Open(originX, originY);
            if (open < 1f)
            {
                float shownHeight = 6f + (panelHeight + 20f) * open;
                b.ClipRect(width * 0.5f, 10f - shownHeight * 0.5f, panelWidth * stretch + 40f, shownHeight + 20f);
                HudCanvas.ClipLabels(new Rect(-60f * _u, 0f, (width + 120f) * _u, shownHeight * _u));
            }
            b.Save();
            b.Move(width * 0.5f, -panelHeight * 0.5f);
            ResultBlade.Table(b, panelWidth * stretch, panelHeight);
            b.Restore();
            if (open <= 0f)
            {
                HudCanvas.End();
                return;
            }
            float Y(float at) => originY - at;

            // 自分の列は、少し明るい面を敷く。
            for (int c = 0; c < count; c++)
            {
                if (ranking[c] == feed.LocalCharacter)
                {
                    b.Rect(label + (c + 0.5f) * column, Y(y + height * 0.5f), column, height, Color.Lerp(Skin.Ink, feed.ColorOf(ranking[c]), 0.2f));
                }
            }
            if (teams)
            {
                DrawTeamBands(b, states, ranking, label, Y(y + 14f), column);
                y += 30f;
            }
            float headTop = y;
            int place = 0;
            int last = -1;
            for (int c = 0; c < count; c++)
            {
                int index = ranking[c];
                int team = states[index].Combat.Team;
                place = !teams || team != last ? place + 1 : place;
                last = team;
                DrawColumnHeader(b, feed, states[index], index, place, label + c * column, Y(y + header) + ColumnDrop(c, age), column, header);
            }
            y += header;

            var values = new long[count];
            var counted = new bool[count];
            for (int c = 0; c < count; c++)
            {
                counted[c] = !states[ranking[c]].Combat.HasLeft;
            }
            int group = 0;
            int line = 0;
            bool shade = true;
            var plain = new Color(0.84f, 0.88f, 0.95f);
            foreach (ResultRow row in ResultsTable.Rows)
            {
                if (ResultsTable.GroupOf(row) != group)
                {
                    group = ResultsTable.GroupOf(row);
                    y += groupGap;
                    shade = true;
                }
                float middle = Y(y + rowHeight * 0.5f);
                if (shade)
                {
                    b.Rect(width * 0.5f, middle, width + 20f, rowHeight, ActParts.Fade(Skin.InkLift, 0.72f));
                }
                shade = !shade;
                // 行は上から順に、めくった向きから滑り込む。いちばんよい数字の面は、行が止まってから左から伸びる。
                float shown = ResultAct.TableRow(line, age);
                float shift = 130f * (1f - shown) * _pageStep;
                float best01 = UiEase.Expo(UiEase.Span(age, 0.34f + line * 0.022f, 0.24f));
                line++;
                b.Slant(0f, middle, 7f, (rowHeight - 6f) * shown, Skin.Lean, GroupColor(group));
                HudCanvas.Text(ResultsTable.NameOf(row, missions), 20f + shift, middle - 7f, 14f, 0f, WithAlpha(Color.white, shown), 164f, 0.03f);
                HudCanvas.Text(ResultsTable.NoteOf(row, missions), 192f + shift, middle - 5.5f, 11f, 0f, new Color(0.66f, 0.73f, 0.86f, shown), label - 200f);
                for (int c = 0; c < count; c++)
                {
                    values[c] = ResultsTable.ValueOf(row, feed.StatsOf(ranking[c]), states[ranking[c]], missions);
                }
                bool hasBest = ResultsTable.TryGetBest(row, values, counted, out long best);
                for (int c = 0; c < count; c++)
                {
                    float x = label + (c + 0.5f) * column;
                    bool top = hasBest && counted[c] && values[c] == best;
                    if (top)
                    {
                        float full = column - 24f;
                        b.Slant(x - full * 0.5f * (1f - best01), middle, full * best01, rowHeight - 8f, Skin.Lean, Color.Lerp(Color.Lerp(Skin.Ink, BestColor, 0.3f), Color.white, 0.8f * (1f - best01)));
                    }
                    float size = top ? 21f : 16f;
                    HudCanvas.Text(ResultsTable.Format(row, values[c]), x + shift * (1f + c * 0.35f), middle - size * 0.5f, size, 0.5f,
                        WithAlpha(top ? Color.Lerp(plain, BestColor, best01) : counted[c] ? plain : new Color(0.5f, 0.52f, 0.57f), shown), column - 30f);
                }
                y += rowHeight;
            }

            y += groupGap;
            float awardMiddle = Y(y + awardRow * 0.5f);
            b.Rect(width * 0.5f, Y(y), width + 20f, 3f, Skin.Gold);
            HudCanvas.Text("AWARD", 20f, awardMiddle - 7f, 14f, 0f, Skin.Gold, 164f, 0.03f);
            HudCanvas.Text(Loc.T("Earned awards", "獲得した称号"), 192f, awardMiddle - 5.5f, 11f, 0f, new Color(0.66f, 0.73f, 0.86f), label - 200f);
            for (int c = 0; c < count; c++)
            {
                MatchAward[] own = AwardsOf(awards, ranking[c]);
                int shown = own != null ? Mathf.Min(own.Length, MatchAwards.MaxPerPlayer) : 0;
                for (int i = 0; i < shown; i++)
                {
                    float x = label + c * column + Mathf.Max(8f, (column - 190f) * 0.5f);
                    HudCanvas.Text(AwardText.Title(own[i]), x + 42f, awardMiddle + AwardLine * ((shown - 1) * 0.5f - i) - 5.5f, 11f, 0f, Color.Lerp(AwardText.ColorOf(own[i]), Color.white, 0.2f),
                        label + (c + 1) * column - x - 50f);
                }
            }
            HudCanvas.End();

            // 絵（ロゴと称号の印）は、図形の上に重ねる。開く所までで切る。
            GUI.BeginClip(new Rect(_x + (left - 40f) * _u, _y + panelTop * _u, (width + 80f) * _u, panelHeight * open * _u));
            Vector2 origin = new Vector2(_x, _y);
            _x -= _x + (left - 40f) * _u;
            _y -= _y + panelTop * _u;
            for (int c = 0; c < count; c++)
            {
                Texture2D logo = ScoreboardHud.LogoOf(feed, ranking[c]);
                if (logo != null)
                {
                    const float icon = 46f;
                    DrawTexture(R(left + label + (c + 0.5f) * column - icon * 0.5f + 27f, headTop + 7f - ColumnDrop(c, age), icon, icon), logo, Color.white);
                }
                MatchAward[] own = AwardsOf(awards, ranking[c]);
                int shown = own != null ? Mathf.Min(own.Length, MatchAwards.MaxPerPlayer) : 0;
                for (int i = 0; i < shown; i++)
                {
                    float x = left + label + c * column + Mathf.Max(8f, (column - 190f) * 0.5f);
                    DrawTexture(R(x, y + awardRow * 0.5f - AwardLine * ((shown - 1) * 0.5f - i) - 17f, 34f, 34f), AwardIcons.Texture(own[i]), Color.white);
                }
            }
            _x = origin.x;
            _y = origin.y;
            GUI.EndClip();
        }

        private const float AwardLine = 38f;

        // 列の見出しの、落ちてくる途中の高さ（上が正）。
        private static float ColumnDrop(int column, float age) => 70f * (1f - UiEase.OutBack(UiEase.Span(age, 0.14f + column * 0.03f, 0.24f), 1.2f));

        // 列の見出し: その人の色の面に、順位・ロゴ（呼ぶ側が重ねる）・名前。left は列の左の端、bottom は下の辺。
        private static void DrawColumnHeader(ShapeBrush b, ISimulationFeed feed, in CharacterState state, int index, int place, float left, float bottom, float column, float height)
        {
            bool gone = state.Combat.HasLeft;
            Color color = gone ? new Color(0.42f, 0.45f, 0.52f) : feed.ColorOf(index);
            ResultBlade.Column(b, left + 5f, bottom + 6f, column - 10f, height - 10f, color, index == feed.LocalCharacter);
            float middle = left + column * 0.5f;
            b.Save();
            b.Move(middle - 28f, bottom + height - 33f);
            ResultBlade.Place(b, 36f, HudCanvas.Number(place), place);
            b.Restore();
            HudCanvas.Text(gone ? feed.LabelOf(index) + " (LEFT)" : feed.LabelOf(index), middle - 3f, bottom + 17f, 14f, 0.5f, Skin.On(color), column - 34f, 0.03f);
        }

        // チーム対戦の、チームの名前の帯（同じチームの列にまたがる）。middle は帯の真ん中の高さ。
        private static void DrawTeamBands(ShapeBrush b, CharacterState[] states, IReadOnlyList<int> ranking, float left, float middle, float column)
        {
            for (int c = 0; c < ranking.Count;)
            {
                int team = states[ranking[c]].Combat.Team;
                int end = c + 1;
                while (end < ranking.Count && states[ranking[end]].Combat.Team == team)
                {
                    end++;
                }
                Color color = TeamColors.Of(team);
                float x = left + (c + end) * 0.5f * column;
                float wide = (end - c) * column - 12f;
                b.Slant(x, middle, wide, 26f, Skin.Lean, color);
                HudCanvas.Text(TeamColors.NameOf(team), x, middle - 6f, 12f, 0.5f, Skin.On(color), wide - 24f, 0.06f);
                c = end;
            }
        }

        private static Color GroupColor(int group)
        {
            switch (group)
            {
                case 0: return new Color(1f, 0.85f, 0.3f);
                case 1: return new Color(1f, 0.42f, 0.4f);
                case 2: return new Color(1f, 0.6f, 0.95f);
                default: return new Color(0.4f, 0.9f, 1f);
            }
        }

        // ---------------------------------------------------------------- 部品

        // チーム対戦のチームの見出し: チームの色の刃に、順位・チームの名前・合計。
        private void DrawTeamHeader(Rect area, int rank, int team, int score, MatchRules rules)
        {
            if (!HudCanvas.Painting)
            {
                return;
            }
            Color color = TeamColors.Of(team);
            bool missions = rules != null && rules.IsMissions;
            ShapeBrush b = Open(area.center.x, area.center.y);
            HudSkin.EdgePlate(b, area.width - area.height * Skin.Lean, area.height, color, Color.white, new Vector2(-4f, -4f), 0.2f);
            Color ink = Skin.On(color);
            HudCanvas.Text($"{rank}  {TeamColors.NameOf(team)}", -area.width * 0.5f + 30f, -8.5f, 17f, 0f, ink, area.width * 0.55f, 0.04f);
            HudCanvas.Text(missions ? $"{score} PT" : $"BANK {ResultsTable.Format(ResultRow.Score, score)}", area.width * 0.5f - 34f, -7.5f, 15f, 1f, ink, area.width * 0.4f, 0.03f);
            HudCanvas.End();
        }

        // 小さな数の印（0 コイン・1 撃破・2 撃破された）。
        private static void Small(ShapeBrush b, int kind, float size)
        {
            switch (kind)
            {
                case 0:
                    HudGlyphs.Coin(b, 0f, 0f, size);
                    break;
                case 1:
                    HudGlyphs.Burst(b, 0f, 0f, size);
                    break;
                default:
                    HudGlyphs.Fallen(b, 0f, 0f, size, new Color(1f, 0.5f, 0.48f));
                    break;
            }
        }

        // 金庫（ミッションは星）の印と大きな数（x を真ん中に寄せる。y は真ん中の高さ、size は数字の高さ）。age は出始めてからの秒: 印が弾んで出て、
        // 数は 0 から数え上げる（場所は最後の数の幅で決めておく。数え上げる間に印がずれない）。
        private void DrawScore(float x, float y, long score, bool missions, float size, float age)
        {
            if (age <= 0f || !HudCanvas.Painting)
            {
                return;
            }
            string suffix = missions ? " PT" : string.Empty;
            float textWidth = HudCanvas.Width(ResultsTable.Format(ResultRow.Score, score) + suffix, size);
            float icon = size * 1.12f;
            float gap = size * 0.28f;
            float left = x - (icon + gap + textWidth) * 0.5f;
            ShapeBrush b = Open(left + icon * 0.5f, y);
            b.Scale(Mathf.Max(0.001f, UiEase.OutBack(UiEase.Clamp01(age / 0.24f), 2.2f)));
            if (missions)
            {
                HudGlyphs.Star(b, 0f, 0f, icon, Skin.Gold);
            }
            else
            {
                HudGlyphs.Bank(b, 0f, 0f, icon, Skin.Gold);
            }
            HudCanvas.End();
            Color color = Color.Lerp(Color.white, Skin.Gold, UiEase.Span(age, 0.05f, 0.3f));
            Write(ResultsTable.Format(ResultRow.Score, Counted(score, age)) + suffix, left + icon + gap, y, size, 0f, color, 0f, UiEase.Clamp01(age / 0.26f));
        }

        // 確定コインを 0 から数え上げる時間（秒）と、age 秒の数。
        private const float CountSeconds = 0.75f;

        private static long Counted(long value, float age) => (long)Mathf.Round(value * UiEase.Glide(UiEase.Clamp01(age / CountSeconds)));

        // 基準の大きさの点 center を中心に scale 倍し、横に dx ずらす。戻り値は前の行列。
        private Matrix4x4 Transformed(Vector2 center, float scale, float dx)
        {
            Matrix4x4 before = GUI.matrix;
            Vector3 at = R(center.x, center.y, 0f, 0f).position;
            GUI.matrix = before * Matrix4x4.TRS(at + new Vector3(dx * _u, 0f, 0f), Quaternion.identity, new Vector3(scale, scale, 1f)) * Matrix4x4.Translate(-at);
            return before;
        }

        // 王冠: 上から落ちてきて、1 回弾む（少し傾いて落ちて、まっすぐに止まる）。age は札がぶつかってからの秒。
        private void DrawCrown(float x, float y, float size, float age)
        {
            float fall = UiEase.Span(age, 0.12f, 0.16f);
            if (fall <= 0f || !HudCanvas.Painting)
            {
                return;
            }
            float bounce = UiEase.Span(age, 0.28f, 0.17f);
            float lift = 230f * (1f - UiEase.InCubic(fall)) + 24f * Mathf.Sin(Mathf.PI * bounce);
            ShapeBrush b = Open(x, y - lift);
            b.Rotate(26f * (1f - fall) - 7f * Mathf.Sin(Mathf.PI * bounce) * (1f - bounce));
            b.Alpha *= UiEase.Clamp01(fall * 4f);
            HudGlyphs.Crown(b, size * 0.05f, -size * 0.06f, size, Skin.Ink);
            HudGlyphs.Crown(b, 0f, 0f, size, Skin.Gold);
            HudCanvas.End();
        }

        // 順位の札を、判を押すように出す（p は 0〜1）。
        private void DrawStampedPlace(float x, float y, float size, int place, float p)
        {
            if (p <= 0f || !HudCanvas.Painting)
            {
                return;
            }
            ShapeBrush b = Open(x, y);
            b.Scale(Mathf.Lerp(2.3f, 1f, UiEase.InCubic(p)));
            ResultBlade.Place(b, size, HudCanvas.Number(place), place);
            HudCanvas.End();
        }

        // 再戦に投票した時刻（人の番号ごと。印の出る動きのため）。
        private readonly Dictionary<int, float> _votedAt = new Dictionary<int, float>();

        // 再戦に投票した印と、エモートの吹き出し（ネットワーク対戦。docs/23 T10-21）。center は札の左の余白の真ん中。
        private void DrawSocialMarks(ISimulationFeed feed, int index, float centerX, float y, float height)
        {
            Vector2 center = R(centerX, y + height * 0.5f, 0f, 0f).position;
            bool voted = feed is IRematchVote vote && vote.RematchVoters > 0 && vote.HasVotedRematch(index);
            if (!voted)
            {
                _votedAt.Remove(index);
            }
            else
            {
                if (!_votedAt.TryGetValue(index, out float at))
                {
                    at = Time.unscaledTime;
                    _votedAt[index] = at;
                }
                SocialHud.DrawVoteMark(center, 40f * _u, Time.unscaledTime - at);
            }
            if (feed is ISocialFeed social && SocialHud.TryLatestEmote(social.SocialEvents, index, true, social.SocialLocalPlayer, out SocialEvent emote))
            {
                SocialHud.DrawEmoteBubble(new Vector2(center.x, center.y - height * 0.5f * _u + 10f * _u), emote, _u);
            }
        }

        private void DrawRankedRow(IRankedFeed ranked, int index, float x, float y, float height)
        {
            Matrix4x4 matrix = Zoomed(R(x, y, 0f, 0f).position);
            RankedPanel.DrawRow(ranked, index, 0f, 0f, height);
            GUI.matrix = matrix;
        }

        // 基準の大きさで描く部品のために、画面の点 origin を原点にして今の倍率をかける。戻り値は前の行列。
        private Matrix4x4 Zoomed(Vector2 origin)
        {
            Matrix4x4 matrix = GUI.matrix;
            GUI.matrix = matrix * Matrix4x4.TRS(origin, Quaternion.identity, new Vector3(_u, _u, 1f));
            return matrix;
        }

        // 1 位の札の面。sun は光の筋の元、field は色の面の下の端（どちらも基準の座標）、s は札がぶつかってからの秒。
        private void DrawHeroPlate(Rect area, Color color, Vector2 sun, float field, float s, string word, PatternDef pattern)
        {
            if (!HudCanvas.Painting)
            {
                return;
            }
            Vector2 center = area.center;
            float turn = -Time.unscaledTime * 5f + 160f * (1f - UiEase.Expo(UiEase.Span(s, 0f, 1f)));
            float flash = 1f - UiEase.Span(s, 0f, 0.5f);
            ShapeBrush b = Open(center.x, center.y);
            ResultBlade.Hero(b, area.width, area.height, color, new Vector2(sun.x - center.x, center.y - sun.y), center.y - field, turn, flash * AccessibilitySettings.Current.Flash01, word);
            HudCanvas.End();
            if (pattern != null)
            {
                // プレイヤーの札の模様（L-2）は、斜めの辺にかからない下の段に薄く。
                float inset = ResultBlade.Lean * area.height * _u;
                Rect rect = R(area.x, area.y, area.width, area.height);
                float top = R(0f, field + 70f, 0f, 0f).y;
                CardPatterns.DrawTiled(new Rect(rect.x + inset, top, rect.width - inset * 2f, rect.yMax - 12f * _u - top), pattern, 0.16f, 7f * _u);
            }
        }

        // 札は、大きさ（画面の点の倍率）ごとに 1 つ作って使い回す（0.05 刻み。描くときに少しだけ伸び縮みする）。
        private PlayerStatusPlate PlateOf(float scale)
        {
            int key = Mathf.Max(5, Mathf.RoundToInt(scale * 20f));
            if (!_plates.TryGetValue(key, out PlayerStatusPlate plate))
            {
                plate = new PlayerStatusPlate(key / 20f);
                _plates[key] = plate;
            }
            return plate;
        }

        private static MatchAward[] AwardsOf(IReadOnlyList<MatchAward[]> awards, int index)
        {
            return awards != null && index >= 0 && index < awards.Count ? awards[index] : null;
        }

        private static float Ease(float k)
        {
            k = 1f - Mathf.Clamp01(k);
            return 1f - k * k * k;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }

        // 基準の大きさの四角を、画面の四角にする。
        private Rect R(float x, float y, float width, float height)
        {
            return new Rect(_x + x * _u, _y + y * _u, width * _u, height * _u);
        }

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static void DrawTexture(Rect rect, Texture2D texture, Color color)
        {
            if (texture == null)
            {
                return;
            }
            GUI.color = color;
            GUI.DrawTexture(rect, texture);
            GUI.color = Color.white;
        }

        // 基準の大きさの点 (x, y) を原点にして描き始める（1 が基準の 1 点。上が正）。描いたら HudCanvas.End を呼ぶ。
        private ShapeBrush Open(float x, float y)
        {
            ShapeBrush b = HudCanvas.Begin(R(x, y, 0f, 0f).position);
            b.Scale(_u);
            return b;
        }

        // 文字 1 つ。x・y は基準の座標（y は文字の真ん中の高さ）、size は英大文字の高さ。rise（0〜1）が 1 より小さい間は、下からせり上がる途中。
        private void Write(string text, float x, float y, float size, float anchor, Color color, float maxWidth = 0f, float rise = 1f)
        {
            if (rise <= 0f || string.IsNullOrEmpty(text) || !HudCanvas.Painting)
            {
                return;
            }
            ShapeBrush b = Open(x, y);
            float down = 0f;
            if (rise < 1f)
            {
                float half = size * 0.9f;
                b.ClipRect(0f, 0f, 4000f, half * 2f);
                HudCanvas.ClipLabels(new Rect(-2000f * _u, -half * _u, 4000f * _u, half * 2f * _u));
                down = half * 2f * (1f - UiEase.Expo(rise));
            }
            HudCanvas.Text(text, 0f, -size * 0.5f - down, size, anchor, color, maxWidth, 0.03f);
            HudCanvas.End();
        }
    }
}
