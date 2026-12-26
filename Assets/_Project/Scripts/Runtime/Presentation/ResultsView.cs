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
    /// - 1 ページ目 RANKING: 左に 1 位を大きく（キャラクターのロゴ・名前・BANK）、右に 2 位以降を小さく（右上の表と同じ札）。チーム対戦は、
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

        private static readonly Color Gold = new Color(1f, 0.85f, 0.3f);
        private static readonly Color Panel = new Color(0.03f, 0.05f, 0.09f);

        private readonly Dictionary<int, PlayerStatusPlate> _plates = new Dictionary<int, PlayerStatusPlate>();
        private readonly Dictionary<long, GUIStyle> _styles = new Dictionary<long, GUIStyle>();
        private readonly GUIContent _content = new GUIContent();
        private RankedResultPanel _ranked;
        private Texture2D _heroFill;
        private Texture2D _heroFrame;
        private Vector2Int _heroSize;
        private Texture2D _rays;
        private Texture2D _glow;
        private Texture2D _crown;
        private Texture2D _star;
        private Texture2D _bank;
        private Texture2D[] _smallIcons;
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
        private Color _winner = Gold;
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
        }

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
            _act.PaintHeading(b, width, Age, "RESULT", 110f, 74f, 38f, Gold);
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
            Prepare();
            Arrange(feed, states, ranking);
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
            foreach (Texture2D texture in new[] { _heroFill, _heroFrame, _rays, _glow, _crown, _star, _bank })
            {
                Destroy(texture);
            }
            if (_smallIcons != null)
            {
                foreach (Texture2D texture in _smallIcons)
                {
                    Destroy(texture);
                }
            }
            _heroFill = _heroFrame = _rays = _glow = _crown = _star = _bank = null;
            _smallIcons = null;
        }

        // ---------------------------------------------------------------- 見出しとページの札

        private bool DrawHeader()
        {
            if (!ShadeByMenu)
            {
                // 後ろの絵（ResultAct.PaintHeading）がない検証用のシーンだけ、字で描く。
                Label(R(110f, 24f, 600f, 62f), "RESULT", 50, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft, Gold);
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
                float drop = -90f * (1f - UiEase.OutBack(UiEase.Span(Age, ResultAct.Covered + 0.08f + i * 0.045f, 0.24f), 1.3f));
                Rect rect = R(left + i * (width + gap), 34f + drop, width, height);
                Slanted(rect, new Color(0.12f, 0.16f, 0.24f, 0.95f));
                Slanted(new Rect(rect.x, rect.yMax - 3f * _u, rect.width, 3f * _u), new Color(1f, 0.85f, 0.3f, 0.55f));
                if (i == PageCount - 1)
                {
                    Slanted(R(left + at - stretch * 0.5f, 34f + drop, width + stretch, height), Gold);
                }
            }
            for (int i = 0; i < PageCount; i++)
            {
                float drop = -90f * (1f - UiEase.OutBack(UiEase.Span(Age, ResultAct.Covered + 0.08f + i * 0.045f, 0.24f), 1.3f));
                Rect rect = R(left + i * (width + gap), 34f + drop, width, height);
                bool active = i == Page;
                Label(rect, $"{i + 1}  {names[i]}", 22, FontStyle.Bold, TextAnchor.MiddleCenter, active ? new Color(0.07f, 0.07f, 0.12f) : new Color(0.8f, 0.85f, 0.92f),
                    shadow: !active);
                // 押されたか（見た目は上の札。透明なボタン）。
                if (!active && GUI.Button(rect, GUIContent.none, GUIStyle.none))
                {
                    SetPage(i, i - Page);
                    turned = true;
                }
            }
            Label(R(left + PageCount * (width + gap) + 10f, 34f, 380f, height), Loc.T("TAB / LB RB: NEXT PAGE", "TAB ／ LB・RB: ページの切り替え"), 17, FontStyle.Bold,
                TextAnchor.MiddleLeft, new Color(0.8f, 0.86f, 0.95f, 0.85f * UiEase.Span(Age, ResultAct.Covered + 0.25f, 0.2f)), Loc.Japanese);
            return turned;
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
            DrawHeroPlate(area, color, PlayerCards.PatternOf(feed, index));
            float cx = area.center.x;
            float logoY = area.y + 252f * k;
            float logoSize = 330f * k;
            // 中身は、札がぶつかった後に、数コマずつずらして現れる（ぶつかる瞬間は、札とロゴだけ）。
            float s = Clock - ResultAct.Impact;
            float spin = Time.unscaledTime * 7f - 210f * (1f - UiEase.Expo(UiEase.Span(s, 0f, 1f)));
            DrawSpinning(R(cx - 248f * k, logoY - 248f * k, 496f * k, 496f * k), _rays, new Color(1f, 0.92f, 0.7f, 0.16f + 0.3f * (1f - UiEase.Span(s, 0f, 0.5f))), spin);
            DrawTexture(R(cx - 245f * k, logoY - 245f * k, 490f * k, 490f * k), _glow, new Color(color.r, color.g, color.b, 0.5f));
            float pop = s > 0f ? 1f + 0.2f * Mathf.Exp(-s * 8f) * Mathf.Cos(s * 25f) : 1.2f;
            Texture2D logo = ScoreboardHud.LogoOf(feed, index);
            if (logo != null)
            {
                float breathe = 5f * Mathf.Sin(Time.unscaledTime * 1.7f) * UiEase.Span(s, 0.5f, 0.6f);
                DrawTexture(R(cx - logoSize * 0.5f * pop, logoY - logoSize * 0.5f * pop + breathe, logoSize * pop, logoSize * pop), logo, Color.white);
            }
            DrawCrown(new Rect(cx - 52f * k, logoY - logoSize * 0.5f - 104f * k * 0.72f, 104f * k, 104f * k), s);
            DrawStampedPlace(new Rect(area.x + 118f, area.y + 26f, 92f, 92f), 1, UiEase.Span(s, 0.03f, 0.1f));
            DrawSocialMarks(feed, index, area.x + 60f, area.y + 6f, 92f);

            float nameY = area.y + 452f * k;
            Rising(R(area.x + 90f, nameY, area.width - 170f, 66f), UiEase.Span(s, 0.08f, 0.3f),
                rect => Fitted(rect, feed.LabelOf(index), 52, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white));
            TitleDef title = PlayerCards.TitleOf(feed, index);
            if (title != null)
            {
                Rising(R(area.x + 90f, nameY + 62f, area.width - 170f, 28f), UiEase.Span(s, 0.14f, 0.3f),
                    rect => Label(rect, CardCatalog.TitleText(title, Loc.Japanese), 20, FontStyle.Bold, TextAnchor.MiddleCenter, Color.Lerp(color, Color.white, 0.45f), Loc.Japanese));
            }
            bool missions = rules != null && rules.IsMissions;
            long score = ResultsTable.ValueOf(ResultRow.Score, default, states[index], missions);
            DrawScore(new Rect(area.x + 60f, area.y + 548f * k, area.width - 150f, 92f), missions ? _star : _bank, score, missions, 78, s - 0.13f);
            // 小さな数（右の札と同じ 3 つ）: 持っていたコイン・撃破・撃破された。
            float cellY = area.y + 662f * k;
            string[] values = { PlayerStatusPlate.FormatCount(states[index].Coins.Held, false), states[index].Combat.Knockouts.ToString(), states[index].Combat.Falls.ToString() };
            const float cell = 170f;
            for (int i = 0; i < values.Length; i++)
            {
                // 印と数をまとめて、欄の真ん中に寄せる。
                GUIStyle style = StyleOf(30, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                _content.text = values[i];
                float textWidth = GameFonts.CalcSize(style, _content).x / _u;
                float x = cx - 14f + (i - 1) * cell - (44f + textWidth) * 0.5f;
                int column = i;
                Rising(R(x - 4f, cellY, textWidth + 56f, 44f), UiEase.Span(s, 0.24f + i * 0.05f, 0.28f), rect =>
                {
                    DrawTexture(new Rect(rect.x + 4f * _u, rect.y + 5f * _u, 34f * _u, 34f * _u), _smallIcons[column], Color.white);
                    Shadowed(new Rect(rect.x + 48f * _u, rect.y, rect.width, rect.height), values[column], style, Color.white, true);
                });
                if (i > 0)
                {
                    float line = UiEase.Expo(UiEase.Span(s, 0.22f + i * 0.05f, 0.24f));
                    Slanted(R(cx - 14f + (i - 1.5f) * cell - 2f, cellY + 6f + 16f * (1f - line), 3f, 32f * line), new Color(0.62f, 0.65f, 0.7f, 0.6f));
                }
            }
            // 長い名前（COMBO ARTIST など）が、斜めの右の縁に触れないだけ内へ。
            DrawAwards(awards, area.xMax - 92f, area.y + 66f, 92f, true);
        }

        // 勝ったチームの大きな札: チームの名前と合計、人数が少なければロゴ、全員の札（称号はそれぞれの札の右上）。
        private void DrawHeroTeam(Rect area, ISimulationFeed feed, MatchRules rules, CharacterState[] states, IReadOnlyList<int> ranking, int count,
            IReadOnlyList<MatchAward[]> awards)
        {
            int team = states[ranking[0]].Combat.Team;
            Color color = TeamColors.Of(team);
            DrawHeroPlate(area, color, null);
            float s = Clock - ResultAct.Impact;
            float spin = Time.unscaledTime * 7f - 210f * (1f - UiEase.Expo(UiEase.Span(s, 0f, 1f)));
            DrawSpinning(R(area.center.x - 270f, area.y + 6f, 540f, 540f), _rays, new Color(1f, 0.92f, 0.7f, 0.12f + 0.3f * (1f - UiEase.Span(s, 0f, 0.5f))), spin);
            DrawTexture(R(area.center.x - 270f, area.y + 6f, 540f, 540f), _glow, new Color(color.r, color.g, color.b, 0.4f));
            DrawStampedPlace(new Rect(area.x + 118f, area.y + 26f, 92f, 92f), 1, UiEase.Span(s, 0.03f, 0.1f));
            DrawCrown(new Rect(area.xMax - 150f, area.y + 22f, 96f, 96f), s);
            Fitted(R(area.x + 220f, area.y + 20f, area.width - 390f, 64f), TeamColors.NameOf(team), 50, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter,
                Color.Lerp(color, Color.white, 0.35f));
            bool missions = rules != null && rules.IsMissions;
            DrawScore(new Rect(area.x + 200f, area.y + 88f, area.width - 370f, 76f), missions ? _star : _bank, TeamRules.ScoreOf(states, ranking[0], rules), missions, 62, s - 0.1f);

            float top = area.y + 186f;
            float room = area.yMax - 34f - top;
            float logos = count == 1 ? 260f : count == 2 ? 220f : count == 3 ? 160f : 0f;
            if (logos > 0f)
            {
                float step = Mathf.Min(logos + 30f, (area.width - 200f) / count);
                for (int i = 0; i < count; i++)
                {
                    Texture2D logo = ScoreboardHud.LogoOf(feed, ranking[i]);
                    float pop = UiEase.OutBack(UiEase.Span(s, 0.06f + i * 0.05f, 0.24f), 2f) * logos;
                    if (logo != null && pop > 0f)
                    {
                        float x = area.center.x + (i - (count - 1) * 0.5f) * step;
                        DrawTexture(R(x - pop * 0.5f, top + (logos - pop) * 0.5f, pop, pop), logo, Color.white);
                    }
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
                ScoreboardHud.LogoOf(feed, index), abbreviate: false, pattern: PlayerCards.PatternOf(feed, index));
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
                if (age >= 0f && age < 0.3f)
                {
                    float wide = size * (1.5f + 1.2f * UiEase.Expo(age / 0.3f));
                    DrawTexture(R(x - wide * 0.5f, centerY - wide * 0.5f, wide, wide), _glow, WithAlpha(Color.Lerp(AwardText.ColorOf(awards[i]), Color.white, 0.6f), 1f - age / 0.3f));
                }
                DrawTexture(R(x - s * 0.5f, centerY - s * 0.5f, s, s), AwardIcons.Texture(awards[i]), new Color(1f, 1f, 1f, k));
                if (names)
                {
                    Label(R(x - step * 0.5f, centerY + size * 0.5f + 2f, step, 24f), AwardText.Title(awards[i]), 14, FontStyle.Bold, TextAnchor.MiddleCenter,
                        WithAlpha(Color.Lerp(AwardText.ColorOf(awards[i]), Color.white, 0.25f), UiEase.Span(age, 0f, 0.12f)));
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
            // 上の線が真ん中から伸び、そこから下へ開く（開く所までで切る。中では、場所の原点を切った枠の角に移す）。
            Rect panel = R(left - 22f, y - 8f, width + 44f, height + 18f);
            float stretch = panel.width * UiEase.Expo(UiEase.Span(age, 0.02f, 0.24f));
            Fill(new Rect(panel.center.x - stretch * 0.5f, panel.y, stretch, 3f * _u), new Color(1f, 0.85f, 0.3f, 0.9f));
            float open = UiEase.Expo(UiEase.Span(age, 0.1f, 0.34f));
            if (open <= 0f)
            {
                return;
            }
            Vector2 origin = new Vector2(_x, _y);
            GUI.BeginClip(new Rect(panel.x, panel.y + 3f * _u, panel.width, (panel.height - 3f * _u) * open));
            _x -= panel.x;
            _y -= panel.y + 3f * _u;
            Fill(R(left - 22f, y - 8f, width + 44f, height + 18f), new Color(Panel.r, Panel.g, Panel.b, 0.9f));

            // 自分の列は、自分の色をうすく敷く。
            for (int c = 0; c < count; c++)
            {
                if (ranking[c] == feed.LocalCharacter)
                {
                    Color own = feed.ColorOf(ranking[c]);
                    Fill(R(left + label + c * column, y, column, height), new Color(own.r, own.g, own.b, 0.13f));
                }
            }
            if (teams)
            {
                DrawTeamBands(states, ranking, left + label, y, column);
                y += 30f;
            }
            int place = 0;
            int last = -1;
            for (int c = 0; c < count; c++)
            {
                int index = ranking[c];
                int team = states[index].Combat.Team;
                place = !teams || team != last ? place + 1 : place;
                last = team;
                float drop = -70f * (1f - UiEase.OutBack(UiEase.Span(age, 0.14f + c * 0.03f, 0.24f), 1.2f));
                DrawColumnHeader(feed, states[index], index, place, left + label + c * column, y + drop, column, header);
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
            foreach (ResultRow row in ResultsTable.Rows)
            {
                if (ResultsTable.GroupOf(row) != group)
                {
                    group = ResultsTable.GroupOf(row);
                    y += groupGap;
                    shade = true;
                }
                if (shade)
                {
                    Fill(R(left - 8f, y, width + 16f, rowHeight), new Color(1f, 1f, 1f, 0.055f));
                }
                shade = !shade;
                // 行は上から順に、めくった向きから滑り込む。いちばんよい数字の面は、行が止まってから左から伸びる。
                float shown = ResultAct.TableRow(line, age);
                float shift = 130f * (1f - shown) * _pageStep;
                float best01 = UiEase.Expo(UiEase.Span(age, 0.34f + line * 0.022f, 0.24f));
                line++;
                Fill(R(left - 8f, y + rowHeight * 0.5f * (1f - shown), 4f, rowHeight * shown), GroupColor(group));
                Label(R(left + 12f + shift, y, 170f, rowHeight), ResultsTable.NameOf(row, missions), 20, FontStyle.Bold, TextAnchor.MiddleLeft, WithAlpha(Color.white, shown));
                Label(R(left + 184f + shift, y, label - 184f, rowHeight), ResultsTable.NoteOf(row, missions), 15, FontStyle.Normal, TextAnchor.MiddleLeft,
                    new Color(0.7f, 0.76f, 0.86f, shown), Loc.Japanese);
                for (int c = 0; c < count; c++)
                {
                    values[c] = ResultsTable.ValueOf(row, feed.StatsOf(ranking[c]), states[ranking[c]], missions);
                }
                bool hasBest = ResultsTable.TryGetBest(row, values, counted, out long best);
                for (int c = 0; c < count; c++)
                {
                    Rect cell = R(left + label + c * column, y, column, rowHeight);
                    bool top = hasBest && counted[c] && values[c] == best;
                    if (top)
                    {
                        Fill(new Rect(cell.x + 6f * _u, cell.y + 3f * _u, (cell.width - 12f * _u) * best01, cell.height - 6f * _u),
                            new Color(BestColor.r, BestColor.g, BestColor.b, 0.16f + 0.5f * (1f - best01)));
                    }
                    cell.x += shift * (1f + c * 0.35f) * _u;
                    Label(cell, ResultsTable.Format(row, values[c]), top ? 29 : 23, top ? FontStyle.Bold : FontStyle.Normal, TextAnchor.MiddleCenter,
                        WithAlpha(top ? Color.Lerp(new Color(0.88f, 0.91f, 0.96f), BestColor, best01) : counted[c] ? new Color(0.88f, 0.91f, 0.96f) : new Color(0.5f, 0.52f, 0.57f), shown));
                }
                y += rowHeight;
            }

            y += groupGap;
            Fill(R(left - 8f, y, width + 16f, 2f), new Color(1f, 1f, 1f, 0.25f));
            Label(R(left + 12f, y, 170f, awardRow), "AWARD", 20, FontStyle.Bold, TextAnchor.MiddleLeft, Gold);
            Label(R(left + 184f, y, label - 184f, awardRow), Loc.T("Earned awards", "獲得した称号"), 15, FontStyle.Normal, TextAnchor.MiddleLeft,
                new Color(0.7f, 0.76f, 0.86f), Loc.Japanese);
            for (int c = 0; c < count; c++)
            {
                MatchAward[] own = AwardsOf(awards, ranking[c]);
                int shown = own != null ? Mathf.Min(own.Length, MatchAwards.MaxPerPlayer) : 0;
                const float awardLine = 38f;
                float lineY = y + (awardRow - shown * awardLine) * 0.5f + 2f;
                for (int i = 0; i < shown; i++)
                {
                    float x = left + label + c * column + Mathf.Max(6f, (column - 190f) * 0.5f);
                    DrawTexture(R(x, lineY + 3f, 32f, 32f), AwardIcons.Texture(own[i]), Color.white);
                    Fitted(R(x + 38f, lineY, left + label + (c + 1) * column - x - 42f, awardLine), AwardText.Title(own[i]), 15, FontStyle.Bold, TextAnchor.MiddleLeft,
                        Color.Lerp(AwardText.ColorOf(own[i]), Color.white, 0.2f));
                    lineY += awardLine;
                }
            }
            _x = origin.x;
            _y = origin.y;
            GUI.EndClip();
        }

        // 列の見出し: 順位の四角・ロゴ・名前。上の線がその人の色。
        private void DrawColumnHeader(ISimulationFeed feed, in CharacterState state, int index, int place, float x, float y, float column, float height)
        {
            Color color = feed.ColorOf(index);
            Fill(R(x + 6f, y, column - 12f, 5f), color);
            const float icon = 42f;
            float group = 32f + 8f + icon;
            float start = x + (column - group) * 0.5f;
            DrawPlace(new Rect(start, y + 15f, 32f, 32f), place);
            Texture2D logo = ScoreboardHud.LogoOf(feed, index);
            if (logo != null)
            {
                DrawTexture(R(start + 40f, y + 10f, icon, icon), logo, Color.white);
            }
            Fitted(R(x + 8f, y + 56f, column - 16f, 30f), state.Combat.HasLeft ? feed.LabelOf(index) + " (LEFT)" : feed.LabelOf(index), 19, FontStyle.Bold,
                TextAnchor.MiddleCenter, state.Combat.HasLeft ? new Color(0.6f, 0.62f, 0.67f) : Color.Lerp(color, Color.white, 0.55f));
        }

        // チーム対戦の、チームの名前の帯（同じチームの列にまたがる）。
        private void DrawTeamBands(CharacterState[] states, IReadOnlyList<int> ranking, float left, float y, float column)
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
                Rect rect = R(left + c * column + 6f, y, (end - c) * column - 12f, 26f);
                Fill(rect, new Color(color.r * 0.55f, color.g * 0.55f, color.b * 0.55f, 0.95f));
                Fitted(rect, TeamColors.NameOf(team), 16, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, true);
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

        // チーム対戦のチームの見出し: チームの色の帯に、順位・チームの名前・合計。
        private void DrawTeamHeader(Rect area, int rank, int team, int score, MatchRules rules)
        {
            Color color = TeamColors.Of(team);
            Rect rect = R(area.x, area.y, area.width, area.height);
            Slanted(rect, new Color(color.r * 0.5f, color.g * 0.5f, color.b * 0.5f, 0.95f));
            Slanted(new Rect(rect.x, rect.y, 9f * _u, rect.height), color);
            Label(R(area.x + 26f, area.y, area.width, area.height), $"{rank}  {TeamColors.NameOf(team)}", 24, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft, Color.white);
            bool missions = rules != null && rules.IsMissions;
            Label(R(area.x, area.y, area.width - 22f, area.height), missions ? $"{score} PT" : $"BANK {ResultsTable.Format(ResultRow.Score, score)}", 22, FontStyle.Bold,
                TextAnchor.MiddleRight, Gold);
        }

        // 金庫（ミッションは星）の印と大きな数（真ん中に寄せる）。age は出始めてからの秒: 印が弾んで出て、数は 0 から数え上がる（場所は、最後の数の
        // 幅で決めておく。数え上げる間に印がずれない）。
        private void DrawScore(Rect area, Texture2D icon, long score, bool missions, int size, float age)
        {
            if (age <= 0f)
            {
                return;
            }
            string suffix = missions ? " PT" : string.Empty;
            GUIStyle style = StyleOf(size, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            _content.text = ResultsTable.Format(ResultRow.Score, score) + suffix;
            float textWidth = GameFonts.CalcSize(style, _content).x;
            // 数え上げる途中の数は、最後の数より広いことがある（1 と 7 は細い）。せり上がる間に切る枠は、いちばん広い 0 で決める。
            _content.text = WithZeros(_content.text);
            float widest = Mathf.Max(textWidth, GameFonts.CalcSize(style, _content).x);
            float iconSize = size * 0.82f * _u;
            Rect rect = R(area.x, area.y, area.width, area.height);
            float gap = 16f * _u;
            float x = rect.center.x - (iconSize + gap + textWidth) * 0.5f;
            float pop = iconSize * UiEase.OutBack(UiEase.Clamp01(age / 0.24f), 2.2f);
            DrawTexture(new Rect(x + (iconSize - pop) * 0.5f, rect.center.y - pop * 0.5f, pop, pop), icon, Color.white);
            Color color = Color.Lerp(Color.white, new Color(1f, 0.85f, 0.2f), UiEase.Span(age, 0.05f, 0.3f));
            Rising(new Rect(x + iconSize + gap, rect.y, widest + 12f * _u, rect.height), UiEase.Clamp01(age / 0.26f),
                at => Shadowed(at, ResultsTable.Format(ResultRow.Score, Counted(score, age)) + suffix, style, color, true));
        }

        // 数字をすべて 0 に替えた文字（いちばん広いときの幅を測る）。
        private static string WithZeros(string text)
        {
            char[] letters = text.ToCharArray();
            for (int i = 0; i < letters.Length; i++)
            {
                if (char.IsDigit(letters[i]))
                {
                    letters[i] = '0';
                }
            }
            return new string(letters);
        }

        // 確定コインを 0 から数え上げる時間（秒）と、age 秒の数。
        private const float CountSeconds = 0.75f;

        private static long Counted(long value, float age) => (long)Mathf.Round(value * UiEase.Glide(UiEase.Clamp01(age / CountSeconds)));

        // rect（画面の点）の中へ、下からせり上がる（rect の外は切る。p は 0〜1）。draw には、切った枠の中での場所を渡す。
        private static void Rising(Rect rect, float p, Action<Rect> draw)
        {
            if (p <= 0f)
            {
                return;
            }
            if (p >= 1f)
            {
                draw(rect);
                return;
            }
            float below = rect.height * 0.12f;
            GUI.BeginClip(new Rect(rect.x, rect.y, rect.width, rect.height + below));
            draw(new Rect(0f, (rect.height + below) * (1f - UiEase.Expo(p)), rect.width, rect.height));
            GUI.EndClip();
        }

        // 基準の大きさの点 center を中心に scale 倍し、横に dx ずらす。戻り値は前の行列。
        private Matrix4x4 Transformed(Vector2 center, float scale, float dx)
        {
            Matrix4x4 before = GUI.matrix;
            Vector3 at = R(center.x, center.y, 0f, 0f).position;
            GUI.matrix = before * Matrix4x4.TRS(at + new Vector3(dx * _u, 0f, 0f), Quaternion.identity, new Vector3(scale, scale, 1f)) * Matrix4x4.Translate(-at);
            return before;
        }

        // 王冠: 上から落ちてきて、1 回弾む（少し傾いて落ちて、まっすぐに止まる）。age は札がぶつかってからの秒。
        private void DrawCrown(Rect area, float age)
        {
            float fall = UiEase.Span(age, 0.12f, 0.16f);
            if (fall <= 0f)
            {
                return;
            }
            float bounce = UiEase.Span(age, 0.28f, 0.17f);
            float y = area.y - 230f * (1f - UiEase.InCubic(fall)) - 24f * Mathf.Sin(Mathf.PI * bounce);
            float turn = -26f * (1f - fall) + 7f * Mathf.Sin(Mathf.PI * bounce) * (1f - bounce);
            DrawSpinning(R(area.x, y, area.width, area.height), _crown, new Color(1f, 1f, 1f, UiEase.Clamp01(fall * 4f)), turn);
        }

        // 順位の四角を、判を押すように出す（p は 0〜1）。
        private void DrawStampedPlace(Rect area, int place, float p)
        {
            if (p <= 0f)
            {
                return;
            }
            Matrix4x4 before = Transformed(area.center, Mathf.Lerp(2.3f, 1f, UiEase.InCubic(p)), 0f);
            DrawPlace(area, place);
            GUI.matrix = before;
        }

        // 順位の四角（1 位 金・2 位 銀・3 位 銅・ほか 鉄。右上の札と同じ色）。
        private void DrawPlace(Rect area, int place)
        {
            PlayerStatusPlate.MetalOf(place, out Color fill, out Color edge);
            Rect rect = R(area.x, area.y, area.width, area.height);
            float border = Mathf.Max(1f, area.width * 0.055f * _u);
            Fill(rect, edge);
            Fill(new Rect(rect.x + border, rect.y + border, rect.width - border * 2f, rect.height - border * 2f), fill);
            Fill(new Rect(rect.x + border, rect.y + border, rect.width - border * 2f, (rect.height - border * 2f) * 0.42f), new Color(1f, 1f, 1f, 0.28f));
            Label(rect, place.ToString(), Mathf.RoundToInt(area.width * 0.6f), FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.1f, 0.09f, 0.12f), shadow: false);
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

        private void DrawHeroPlate(Rect area, Color color, PatternDef pattern)
        {
            Rect rect = R(area.x, area.y, area.width, area.height);
            var size = new Vector2Int(Mathf.Max(8, Mathf.RoundToInt(rect.width)), Mathf.Max(8, Mathf.RoundToInt(rect.height)));
            if (_heroFill == null || size != _heroSize)
            {
                BakeHero(size);
            }
            // 裏の札（人の色。左下へずらす）。
            DrawTexture(new Rect(rect.x - 14f * _u, rect.y + 12f * _u, rect.width, rect.height), _heroFill, new Color(color.r, color.g, color.b, 1f), true);
            DrawTexture(rect, _heroFill, Panel);
            Color tint = Color.Lerp(color, Color.black, 0.35f);
            DrawTexture(rect, _heroFrame, new Color(tint.r, tint.g, tint.b, 1f));
            if (pattern != null)
            {
                // プレイヤーの札の模様（L-2）は、斜めの辺にかからない下の段に薄く。
                float inset = HeroSlant * rect.height;
                CardPatterns.DrawTiled(new Rect(rect.x + inset, rect.yMax - 330f * _u, rect.width - inset * 2f, 320f * _u), pattern, 0.16f, 7f * _u);
            }
        }

        // 大きな札の辺の傾き（縦 1 に対する横）。
        private const float HeroSlant = 0.1f;

        // 大きな札の形: 塗り（白）と、色を付ける重ね（上ほど濃い色・斜めの筋・縁の線・左の太い帯）。
        private void BakeHero(Vector2Int size)
        {
            Destroy(_heroFill);
            Destroy(_heroFrame);
            _heroSize = size;
            var fill = new Color32[size.x * size.y];
            var frame = new Color32[size.x * size.y];
            float cos = 1f / Mathf.Sqrt(1f + HeroSlant * HeroSlant);
            float border = 4f * _u;
            float band = 16f * _u;
            for (int j = 0; j < size.y; j++)
            {
                float y = size.y - j - 0.5f;
                float leftEdge = HeroSlant * (size.y - y);
                float rightEdge = size.x - HeroSlant * y;
                float vertical = Mathf.Min(y, size.y - y);
                float height = 1f - y / size.y;
                for (int i = 0; i < size.x; i++)
                {
                    float x = i + 0.5f;
                    float fromLeft = (x - leftEdge) * cos;
                    float d = Mathf.Min(vertical, Mathf.Min(fromLeft, (rightEdge - x) * cos));
                    float inside = Mathf.Clamp01(d + 0.5f);
                    fill[j * size.x + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(inside * 255f));
                    float edge = inside - Mathf.Clamp01(d - border + 0.5f);
                    float left = Mathf.Clamp01(band - fromLeft + 0.5f) * inside;
                    float stripe = Mathf.Repeat((x + y) / (30f * _u), 1f) < 0.5f ? 0.05f : 0f;
                    float wash = 0.06f + 0.42f * height * height + stripe;
                    float alpha = Mathf.Max(Mathf.Max(edge, left), wash * inside);
                    frame[j * size.x + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                }
            }
            _heroFill = Create("ResultHeroFill", size.x, size.y, fill);
            _heroFrame = Create("ResultHeroFrame", size.x, size.y, frame);
        }

        private void Prepare()
        {
            if (_crown != null)
            {
                return;
            }
            _crown = GuideIcons.Crown(160);
            _star = GuideIcons.Star(160, new Color(1f, 0.85f, 0.2f));
            _bank = GuideIcons.Bank(160, new Color(1f, 0.85f, 0.2f));
            _smallIcons = new[] { GuideIcons.Coin(80), GuideIcons.Burst(80), GuideIcons.Fallen(80, new Color(1f, 0.5f, 0.48f)) };
            const int size = 256;
            var rays = new Color32[size * size];
            var glow = new Color32[size * size];
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    float x = (i + 0.5f) / size * 2f - 1f;
                    float y = (j + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(x * x + y * y);
                    float fade = Mathf.Clamp01(1f - r);
                    // 12 本の光の筋（縁は角度の差でなめらかに）。外へ行くほど薄い。
                    float ray = Mathf.Repeat(Mathf.Atan2(y, x) / (Mathf.PI * 2f) * 12f, 1f);
                    float beam = Mathf.Clamp01((0.25f - Mathf.Abs(ray - 0.5f)) * r * size / 12f + 0.5f);
                    rays[j * size + i] = new Color32(255, 255, 255, (byte)(255f * beam * Mathf.Clamp01(fade * 1.6f)));
                    glow[j * size + i] = new Color32(255, 255, 255, (byte)(255f * fade * fade * (3f - 2f * fade)));
                }
            }
            _rays = Create("ResultRays", size, size, rays);
            _glow = Create("ResultGlow", size, size, glow);
        }

        private static Texture2D Create(string name, int width, int height, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static void Destroy(Texture2D texture)
        {
            if (texture != null)
            {
                UnityEngine.Object.Destroy(texture);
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

        private static void DrawTexture(Rect rect, Texture2D texture, Color color, bool dim = false)
        {
            if (texture == null)
            {
                return;
            }
            GUI.color = color;
            GUI.DrawTexture(rect, texture);
            GUI.color = Color.white;
        }

        private static void DrawSpinning(Rect rect, Texture2D texture, Color color, float degrees)
        {
            Matrix4x4 matrix = GUI.matrix;
            var pivot = new Vector3(rect.center.x, rect.center.y, 0f);
            GUI.matrix = matrix * Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, degrees)) * Matrix4x4.Translate(-pivot);
            DrawTexture(rect, texture, color);
            GUI.matrix = matrix;
        }

        // 右上の札と同じ傾き（PlayerStatusPlate.Slant）の平行四辺形を塗る（上の辺ほど右へずれる）。
        private static void Slanted(Rect rect, Color color)
        {
            Matrix4x4 previous = GUI.matrix;
            var pivot = new Vector3(rect.center.x, rect.center.y, 0f);
            Matrix4x4 shear = Matrix4x4.identity;
            shear.m01 = -PlayerStatusPlate.Slant;
            GUI.matrix = previous * Matrix4x4.Translate(pivot) * shear * Matrix4x4.Translate(-pivot);
            Fill(rect, color);
            GUI.matrix = previous;
        }

        private GUIStyle StyleOf(int size, FontStyle font, TextAnchor anchor, bool japanese)
        {
            int pixels = Mathf.Max(6, Mathf.RoundToInt(size * _u));
            long key = pixels * 1000L + (int)font * 100 + (int)anchor * 2 + (japanese ? 1 : 0);
            if (!_styles.TryGetValue(key, out GUIStyle style))
            {
                style = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = pixels, fontStyle = font, alignment = anchor }, japanese);
                style.normal.textColor = Color.white;
                style.hover.textColor = Color.white;
                style.wordWrap = false;
                style.clipping = TextClipping.Overflow;
                style.padding = new RectOffset(0, 0, 0, 0);
                _styles[key] = style;
            }
            return style;
        }

        private void Label(Rect rect, string text, int size, FontStyle font, TextAnchor anchor, Color color, bool japanese = false, bool shadow = true)
        {
            Shadowed(rect, text, StyleOf(size, font, anchor, japanese), color, shadow);
        }

        // 幅に収まらなければ字を小さくする（長い名前）。
        private void Fitted(Rect rect, string text, int size, FontStyle font, TextAnchor anchor, Color color, bool shadow = true)
        {
            GUIStyle style = StyleOf(size, font, anchor, false);
            _content.text = text;
            float width = GameFonts.CalcSize(style, _content).x;
            if (width > rect.width && width > 0f)
            {
                style = StyleOf(Mathf.Max(9, Mathf.FloorToInt(size * rect.width / width)), font, anchor, false);
            }
            Shadowed(rect, text, style, color, shadow);
        }

        private void Shadowed(Rect rect, string text, GUIStyle style, Color color, bool shadow)
        {
            if (shadow)
            {
                float offset = Mathf.Max(1f, style.fontSize * 0.06f);
                GUI.color = new Color(0f, 0f, 0f, 0.75f * color.a);
                GameFonts.Label(new Rect(rect.x + offset, rect.y + offset, rect.width, rect.height), text, style);
            }
            GUI.color = color;
            GameFonts.Label(rect, text, style);
            GUI.color = Color.white;
        }
    }
}
