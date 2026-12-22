using System;
using System.Collections.Generic;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.Social;
using Airerage.Runtime.UI;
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

        /// <summary>出しているページ（0: 順位、1: データの表）。</summary>
        public int Page { get; private set; }

        /// <summary>今の倍率（基準の 1920×1080 に対する。テスト用）。</summary>
        public float Scale => _u;

        /// <summary>ランク戦の表示（テスト用にも見せる）。</summary>
        public RankedResultPanel RankedPanel => _ranked ?? (_ranked = new RankedResultPanel());

        /// <summary>背景を暗くする色（試合の画面の上に敷く。結果の札と下の項目はこの上に出す）。</summary>
        public static readonly Color Shade = new Color(0.01f, 0.02f, 0.05f, 0.62f);

        /// <summary>今の背景の暗さ（0〜1。出し始めの 0.3 秒で暗くなる）。</summary>
        public float ShadeAmount => Ease((Time.unscaledTime - _shownAt) / 0.3f);

        /// <summary>
        /// 背景を暗くするのを、下の項目の画面（ResultsMenu。uGUI）に任せるか。OnGUI は uGUI より手前に描くので、ここで画面全体を暗くすると
        /// REMATCH などの項目まで暗くなり、押せないように見えた（2026-12-22 のユーザーの指摘）。項目の画面が自分の札の後ろに暗い面を敷く。
        /// </summary>
        public bool ShadeByMenu { get; set; }

        /// <summary>結果を出し始めた（1 ページ目から、出てくる動きをやり直す）。</summary>
        public void Open()
        {
            Page = 0;
            _shownAt = Time.unscaledTime;
            _pageAt = _shownAt;
            _pageStep = 1;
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
            if (!ShadeByMenu)
            {
                Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(Shade.r, Shade.g, Shade.b, Shade.a * ShadeAmount));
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
            Label(R(110f, 24f, 600f, 62f), "RESULT", 50, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft, Gold);
            bool turned = false;
            string[] names = { "RANKING", "STATS" };
            const float width = 250f;
            const float height = 46f;
            const float gap = 14f;
            float left = BaseWidth * 0.5f - (width * PageCount + gap * (PageCount - 1)) * 0.5f;
            for (int i = 0; i < PageCount; i++)
            {
                Rect rect = R(left + i * (width + gap), 34f, width, height);
                bool active = i == Page;
                Slanted(rect, active ? Gold : new Color(0.12f, 0.16f, 0.24f, 0.95f));
                if (!active)
                {
                    Slanted(new Rect(rect.x, rect.yMax - 3f * _u, rect.width, 3f * _u), new Color(1f, 0.85f, 0.3f, 0.55f));
                }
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
                TextAnchor.MiddleLeft, new Color(0.8f, 0.86f, 0.95f, 0.85f), Loc.Japanese);
            return turned;
        }

        // ---------------------------------------------------------------- 1 ページ目: 順位

        private void DrawRanking(ISimulationFeed feed, MatchRules rules, CharacterState[] states, IReadOnlyList<int> ranking, IReadOnlyList<MatchAward[]> awards)
        {
            if (ranking.Count == 0)
            {
                return;
            }
            var ranked = feed as IRankedFeed;
            bool own = RankedResultPanel.HasOwn(ranked);
            float bottom = own ? Bottom - RankedBand : Bottom;
            bool teams = TeamRules.IsTeamMatch(states);
            int first = states[ranking[0]].Combat.Team;
            int winners = 1;
            if (teams)
            {
                while (winners < ranking.Count && states[ranking[winners]].Combat.Team == first)
                {
                    winners++;
                }
            }
            float enter = Ease((Time.unscaledTime - _pageAt) / 0.32f);
            var hero = new Rect(HeroLeft - (1f - enter) * 220f, Top, HeroWidth, bottom - Top);
            if (teams)
            {
                DrawHeroTeam(hero, feed, rules, states, ranking, winners, awards);
            }
            else
            {
                DrawHero(hero, feed, rules, states, ranking[0], AwardsOf(awards, ranking[0]));
                if (RankedResultPanel.Applies(ranked))
                {
                    // 順位の四角の下（ロゴの左）。
                    DrawRankedRow(ranked, ranking[0], hero.x + 96f, hero.y + 134f, 76f);
                }
            }
            DrawOthers(feed, rules, states, ranking, winners, teams, awards, ranked, bottom);
            if (own)
            {
                Matrix4x4 matrix = Zoomed(R(HeroLeft, bottom + 12f, 0f, 0f).position);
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
            float t = Time.unscaledTime;
            DrawSpinning(R(cx - 248f * k, logoY - 248f * k, 496f * k, 496f * k), _rays, new Color(1f, 0.92f, 0.7f, 0.16f), t * 7f);
            DrawTexture(R(cx - 245f * k, logoY - 245f * k, 490f * k, 490f * k), _glow, new Color(color.r, color.g, color.b, 0.5f));
            float pop = 1f + 0.18f * (1f - Ease((t - _pageAt - 0.1f) / 0.3f));
            Texture2D logo = ScoreboardHud.LogoOf(feed, index);
            if (logo != null)
            {
                DrawTexture(R(cx - logoSize * 0.5f * pop, logoY - logoSize * 0.5f * pop, logoSize * pop, logoSize * pop), logo, Color.white);
            }
            float crown = 104f * k;
            DrawTexture(R(cx - crown * 0.5f, logoY - logoSize * 0.5f - crown * 0.72f, crown, crown), _crown, Color.white);
            DrawPlace(new Rect(area.x + 118f, area.y + 26f, 92f, 92f), 1);
            DrawSocialMarks(feed, index, area.x + 60f, area.y + 6f, 92f);

            float nameY = area.y + 452f * k;
            Fitted(R(area.x + 90f, nameY, area.width - 170f, 66f), feed.LabelOf(index), 52, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            TitleDef title = PlayerCards.TitleOf(feed, index);
            if (title != null)
            {
                Label(R(area.x + 90f, nameY + 62f, area.width - 170f, 28f), CardCatalog.TitleText(title, Loc.Japanese), 20, FontStyle.Bold, TextAnchor.MiddleCenter,
                    Color.Lerp(color, Color.white, 0.45f), Loc.Japanese);
            }
            bool missions = rules != null && rules.IsMissions;
            long score = ResultsTable.ValueOf(ResultRow.Score, default, states[index], missions);
            DrawScore(new Rect(area.x + 60f, area.y + 548f * k, area.width - 150f, 92f), missions ? _star : _bank, ResultsTable.Format(ResultRow.Score, score) + (missions ? " PT" : string.Empty), 78);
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
                DrawTexture(R(x, cellY + 5f, 34f, 34f), _smallIcons[i], Color.white);
                Shadowed(R(x + 44f, cellY, textWidth + 4f, 44f), values[i], style, Color.white, true);
                if (i > 0)
                {
                    Slanted(R(cx - 14f + (i - 1.5f) * cell - 2f, cellY + 6f, 3f, 32f), new Color(0.62f, 0.65f, 0.7f, 0.6f));
                }
            }
            DrawAwards(awards, area.xMax - 74f, area.y + 66f, 92f, true);
        }

        // 勝ったチームの大きな札: チームの名前と合計、人数が少なければロゴ、全員の札（称号はそれぞれの札の右上）。
        private void DrawHeroTeam(Rect area, ISimulationFeed feed, MatchRules rules, CharacterState[] states, IReadOnlyList<int> ranking, int count,
            IReadOnlyList<MatchAward[]> awards)
        {
            int team = states[ranking[0]].Combat.Team;
            Color color = TeamColors.Of(team);
            DrawHeroPlate(area, color, null);
            float t = Time.unscaledTime;
            DrawSpinning(R(area.center.x - 270f, area.y + 6f, 540f, 540f), _rays, new Color(1f, 0.92f, 0.7f, 0.12f), t * 7f);
            DrawTexture(R(area.center.x - 270f, area.y + 6f, 540f, 540f), _glow, new Color(color.r, color.g, color.b, 0.4f));
            DrawPlace(new Rect(area.x + 118f, area.y + 26f, 92f, 92f), 1);
            DrawTexture(R(area.xMax - 150f, area.y + 22f, 96f, 96f), _crown, Color.white);
            Fitted(R(area.x + 220f, area.y + 20f, area.width - 390f, 64f), TeamColors.NameOf(team), 50, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter,
                Color.Lerp(color, Color.white, 0.35f));
            bool missions = rules != null && rules.IsMissions;
            int score = TeamRules.ScoreOf(states, ranking[0], rules);
            DrawScore(new Rect(area.x + 200f, area.y + 88f, area.width - 370f, 76f), missions ? _star : _bank, missions ? $"{score} PT" : ResultsTable.Format(ResultRow.Score, score), 62);

            float top = area.y + 186f;
            float room = area.yMax - 34f - top;
            float logos = count == 1 ? 260f : count == 2 ? 220f : count == 3 ? 160f : 0f;
            if (logos > 0f)
            {
                float step = Mathf.Min(logos + 30f, (area.width - 200f) / count);
                for (int i = 0; i < count; i++)
                {
                    Texture2D logo = ScoreboardHud.LogoOf(feed, ranking[i]);
                    if (logo != null)
                    {
                        float x = area.center.x + (i - (count - 1) * 0.5f) * step;
                        DrawTexture(R(x - logos * 0.5f, top, logos, logos), logo, Color.white);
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
                float x = area.center.x - PlayerStatusPlate.BaseWidth * scale * 0.5f;
                DrawPlate(feed, rules, states, ranking[i], x, y, scale, 1, AwardsOf(awards, ranking[i]), false);
                y += height + gap;
            }
        }

        // 2 位以降の札（右の列）。チーム対戦はチームごとに見出しを付ける。人数に合わせて札の大きさを決める。
        private void DrawOthers(ISimulationFeed feed, MatchRules rules, CharacterState[] states, IReadOnlyList<int> ranking, int from, bool teams,
            IReadOnlyList<MatchAward[]> awards, IRankedFeed ranked, float bottom)
        {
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
            const float header = 40f;
            float gap = count <= 3 ? 44f : 24f;
            float room = bottom - Top - 16f;
            float scale = Mathf.Clamp((room - gap * (count - 1) - headers * (header + 12f)) / (count * PlayerStatusPlate.BaseHeight), 0.8f, 2f);
            float height = PlayerStatusPlate.BaseHeight * scale;
            float total = count * height + (count - 1) * gap + headers * (header + 12f);
            float y = Top + 8f + Mathf.Max(0f, (room - total) * 0.5f);
            float rankedWidth = RankedResultPanel.Applies(ranked) ? RankedColumn : 0f;
            // 札の左には順位・投票の印の余白（40）を残して、列の真ん中に置く。
            float listX = ListLeft + 40f + Mathf.Max(0f, (ListRight - ListLeft - 40f - PlayerStatusPlate.BaseWidth * scale - rankedWidth) * 0.5f);
            int place = 1;
            last = teams ? states[ranking[0]].Combat.Team : -1;
            for (int i = from; i < ranking.Count; i++)
            {
                int index = ranking[i];
                int team = states[index].Combat.Team;
                // 右から 1 枚ずつ滑り込む。
                float enter = Ease((Time.unscaledTime - _pageAt - 0.1f - 0.06f * (i - from)) / 0.28f);
                float x = listX + (1f - enter) * 900f;
                if (teams && team != last)
                {
                    last = team;
                    place++;
                    DrawTeamHeader(new Rect(x - 40f, y, PlayerStatusPlate.BaseWidth * scale + 40f, header), place, team, TeamRules.ScoreOf(states, index, rules), rules);
                    y += header + 12f;
                }
                int rank = teams ? place : i + 1;
                DrawPlate(feed, rules, states, index, x, y, scale, rank, AwardsOf(awards, index), true);
                if (RankedResultPanel.Applies(ranked))
                {
                    DrawRankedRow(ranked, index, x + PlayerStatusPlate.BaseWidth * scale + 24f, y + height * 0.5f - 38f, 76f);
                }
                y += height + gap;
            }
        }

        // 1 人の札（右上の表と同じ形）と、その右上の角の称号のアイコン。
        private void DrawPlate(ISimulationFeed feed, MatchRules rules, CharacterState[] states, int index, float x, float y, float scale, int rank,
            MatchAward[] awards, bool marks)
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

        // 称号のアイコン（右の端の 1 つの中心が right、中心の高さが centerY。左へ並べる）。判を押すように 1 つずつ現れる。
        private void DrawAwards(MatchAward[] awards, float right, float centerY, float size, bool names)
        {
            if (awards == null)
            {
                return;
            }
            float step = names ? Mathf.Max(size + 8f, 128f) : size + 5f;
            for (int i = 0; i < awards.Length && i < MatchAwards.MaxPerPlayer; i++)
            {
                // 大事な称号（MVP など。並びの前）を左に。
                float x = right - (Mathf.Min(awards.Length, MatchAwards.MaxPerPlayer) - 1 - i) * step;
                float k = Mathf.Clamp01((Time.unscaledTime - _pageAt - 0.45f - 0.1f * i) / 0.2f);
                if (k <= 0f)
                {
                    continue;
                }
                float s = size * Mathf.Lerp(1.9f, 1f, Ease(k));
                DrawTexture(R(x - s * 0.5f, centerY - s * 0.5f, s, s), AwardIcons.Texture(awards[i]), new Color(1f, 1f, 1f, k));
                if (names)
                {
                    Label(R(x - step * 0.5f, centerY + size * 0.5f + 2f, step, 24f), AwardText.Title(awards[i]), 14, FontStyle.Bold, TextAnchor.MiddleCenter,
                        WithAlpha(Color.Lerp(AwardText.ColorOf(awards[i]), Color.white, 0.25f), k));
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
            float slide = (1f - Ease((Time.unscaledTime - _pageAt) / 0.26f)) * 160f * _pageStep;
            float left = (BaseWidth - width) * 0.5f + slide;
            float y = Top + (teams ? 4f : 14f);
            float height = (teams ? 30f : 0f) + header + ResultsTable.Rows.Count * rowHeight + 4f * groupGap + awardRow;
            Fill(R(left - 22f, y - 8f, width + 44f, height + 18f), new Color(Panel.r, Panel.g, Panel.b, 0.9f));
            Fill(R(left - 22f, y - 8f, width + 44f, 3f), new Color(1f, 0.85f, 0.3f, 0.9f));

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
                DrawColumnHeader(feed, states[index], index, place, left + label + c * column, y, column, header);
            }
            y += header;

            var values = new long[count];
            var counted = new bool[count];
            for (int c = 0; c < count; c++)
            {
                counted[c] = !states[ranking[c]].Combat.HasLeft;
            }
            int group = 0;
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
                Fill(R(left - 8f, y, 4f, rowHeight), GroupColor(group));
                Label(R(left + 12f, y, 170f, rowHeight), ResultsTable.NameOf(row, missions), 20, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
                Label(R(left + 184f, y, label - 184f, rowHeight), ResultsTable.NoteOf(row, missions), 15, FontStyle.Normal, TextAnchor.MiddleLeft,
                    new Color(0.7f, 0.76f, 0.86f), Loc.Japanese);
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
                        Fill(new Rect(cell.x + 6f * _u, cell.y + 3f * _u, cell.width - 12f * _u, cell.height - 6f * _u), new Color(BestColor.r, BestColor.g, BestColor.b, 0.16f));
                    }
                    Label(cell, ResultsTable.Format(row, values[c]), top ? 29 : 23, top ? FontStyle.Bold : FontStyle.Normal, TextAnchor.MiddleCenter,
                        top ? BestColor : counted[c] ? new Color(0.88f, 0.91f, 0.96f) : new Color(0.5f, 0.52f, 0.57f));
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
                const float line = 38f;
                float lineY = y + (awardRow - shown * line) * 0.5f + 2f;
                for (int i = 0; i < shown; i++)
                {
                    float x = left + label + c * column + Mathf.Max(6f, (column - 190f) * 0.5f);
                    DrawTexture(R(x, lineY + 3f, 32f, 32f), AwardIcons.Texture(own[i]), Color.white);
                    Fitted(R(x + 38f, lineY, left + label + (c + 1) * column - x - 42f, line), AwardText.Title(own[i]), 15, FontStyle.Bold, TextAnchor.MiddleLeft,
                        Color.Lerp(AwardText.ColorOf(own[i]), Color.white, 0.2f));
                    lineY += line;
                }
            }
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

        // 金庫（ミッションは星）の印と大きな数（真ん中に寄せる）。
        private void DrawScore(Rect area, Texture2D icon, string text, int size)
        {
            GUIStyle style = StyleOf(size, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            _content.text = text;
            float textWidth = GameFonts.CalcSize(style, _content).x;
            float iconSize = size * 0.82f * _u;
            Rect rect = R(area.x, area.y, area.width, area.height);
            float gap = 16f * _u;
            float x = rect.center.x - (iconSize + gap + textWidth) * 0.5f;
            DrawTexture(new Rect(x, rect.center.y - iconSize * 0.5f, iconSize, iconSize), icon, Color.white);
            Shadowed(new Rect(x + iconSize + gap, rect.y, textWidth + 4f, rect.height), text, style, new Color(1f, 0.85f, 0.2f), true);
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

        // 再戦に投票した印と、エモートの吹き出し（ネットワーク対戦。docs/23 T10-21）。center は札の左の余白の真ん中。
        private void DrawSocialMarks(ISimulationFeed feed, int index, float centerX, float y, float height)
        {
            Vector2 center = R(centerX, y + height * 0.5f, 0f, 0f).position;
            if (feed is IRematchVote vote && vote.RematchVoters > 0 && vote.HasVotedRematch(index))
            {
                SocialHud.DrawVoteMark(center, 40f * _u);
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
