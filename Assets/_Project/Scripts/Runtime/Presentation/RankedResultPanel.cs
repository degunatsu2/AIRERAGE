using Airerage.Core.Match;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 結果の画面（MatchHud）の中の、ランク戦（O-3。docs/23_quality_up_plan.md 6.25）の表示。
    /// - 各プレイヤーの札の右: 段位の紋章と、レートの増減。
    /// - 表の下: 自分の紋章・段位の名前・レートの数え上げ・次の段までのゲージ。段が上がると、紋章が入れ替わって弾み、光の輪と「RANK UP!」。
    /// 手本: Apex・Overwatch 2・ロケットリーグの試合の後のランクの表示（増減を数で見せ、次の段までの残りをゲージで見せる。上がった瞬間だけ強く
    /// 祝い、下がったときは静かに）。結果はホストが 1 回だけ決めて送ってくるので（OnlineSession.RankedResult）、届くまでは「集計中」。
    /// 読むだけで、試合にもレートの保存にも関わらない。
    /// </summary>
    public sealed class RankedResultPanel
    {
        /// <summary>表の下に使う高さ（基準の大きさ）。</summary>
        public const float Height = 148f;

        /// <summary>数え上げを始めるまでと、数え上げの長さ（秒）。</summary>
        public const float CountDelay = 0.7f;
        public const float CountSeconds = 1.3f;

        private static readonly Color Up = new Color(0.45f, 1f, 0.62f);
        private static readonly Color Down = new Color(1f, 0.55f, 0.5f);
        private static readonly Color Even = new Color(0.78f, 0.84f, 0.92f);

        private RankedOutcome _outcome;
        private float _start;
        private RankStep _shown;
        private float _changedAt = -100f;
        private bool _raised;

        private GUIStyle _name;
        private GUIStyle _rating;
        private GUIStyle _delta;
        private GUIStyle _small;
        private GUIStyle _smallRight;
        private GUIStyle _rowDelta;
        private GUIStyle _rowRating;

        /// <summary>自分の段位の名前（出していなければ空。テスト用）。</summary>
        public string StepText { get; private set; } = string.Empty;

        /// <summary>今出しているレート（テスト用）。</summary>
        public int ShownRating { get; private set; }

        /// <summary>自分の増減の文字（「+18 RP」。テスト用）。</summary>
        public string DeltaText { get; private set; } = string.Empty;

        /// <summary>この結果に、ランク戦の表示を足すか。</summary>
        public static bool Applies(IRankedFeed feed)
        {
            return feed != null && feed.RankedMatch;
        }

        /// <summary>自分の表示（表の下）を出すか（観戦している人は、札の右の増減だけ）。</summary>
        public static bool HasOwn(IRankedFeed feed)
        {
            return Applies(feed) && feed.RankedLocalPlayer >= 0;
        }

        /// <summary>増減の文字（+18・-7・±0）。</summary>
        public static string Signed(int delta)
        {
            return delta > 0 ? $"+{delta}" : delta < 0 ? delta.ToString(System.Globalization.CultureInfo.InvariantCulture) : "±0";
        }

        /// <summary>プレイヤー index の札の右（left から）に、紋章とレートの増減。</summary>
        public void DrawRow(IRankedFeed feed, int index, float left, float y, float height)
        {
            if (!Applies(feed))
            {
                return;
            }
            EnsureStyles();
            RankInfo rank = feed.RankOf(index);
            RankedOutcome outcome = feed.RankedOutcome;
            bool decided = outcome != null && outcome.Valid && index < outcome.Deltas.Length;
            int rating = rank.RatingOrInitial + (decided ? outcome.Deltas[index] : 0);
            const float icon = 60f;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(left, y + (height - icon) * 0.5f, icon, icon), RankEmblems.Texture(RatingRules.StepOf(rating)));
            var text = new Rect(left + icon + 4f, y + height * 0.5f - 25f, 90f, 28f);
            if (decided)
            {
                int delta = outcome.Deltas[index];
                GuidePlate.DrawText(text, Signed(delta), _rowDelta, ColorOf(delta));
            }
            GuidePlate.DrawText(new Rect(text.x, y + height * 0.5f + 2f, 90f, 20f), rating.ToString(System.Globalization.CultureInfo.InvariantCulture),
                _rowRating, Even);
        }

        /// <summary>自分の表示を area（表の下の帯）に描く。</summary>
        public void DrawOwn(IRankedFeed feed, Rect area)
        {
            if (!HasOwn(feed))
            {
                return;
            }
            EnsureStyles();
            int me = feed.RankedLocalPlayer;
            RankInfo rank = feed.RankOf(me);
            RankedOutcome outcome = feed.RankedOutcome;
            bool decided = outcome != null && outcome.Valid && me < outcome.Deltas.Length;
            int before = rank.RatingOrInitial;
            int delta = decided ? outcome.Deltas[me] : 0;
            float now = Time.unscaledTime;
            if (outcome != _outcome || _outcome == null)
            {
                // 結果が届いた（か、まだ届いていない）: 試合の前の段から始める。
                _shown = RatingRules.StepOf(before);
                _outcome = outcome;
                _start = now;
                _changedAt = -100f;
                _raised = false;
            }
            float t = decided ? Mathf.Clamp01((now - _start - CountDelay) / CountSeconds) : 0f;
            // 終わりに近いほどゆっくり。
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float value = before + delta * eased;
            ShownRating = Mathf.RoundToInt(value);
            RankStep step = RatingRules.StepOf(ShownRating);
            if (!step.Equals(_shown))
            {
                _raised = step.Order > _shown.Order;
                _shown = step;
                _changedAt = now;
                if (_raised)
                {
                    UiSounds.Find()?.Play(SoundId.AchievementUnlock);
                }
            }
            bool japanese = Loc.Japanese;
            Color tier = RankEmblems.ColorOf(step.Tier);
            StepText = RankEmblems.NameOf(step, japanese);
            DeltaText = decided ? $"{Signed(delta)} RP" : string.Empty;

            // 帯: 段位の色の薄い地と、上の縁の線。
            GUI.color = new Color(tier.r, tier.g, tier.b, 0.13f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = new Color(tier.r, tier.g, tier.b, 0.9f);
            GUI.DrawTexture(new Rect(area.x, area.y, area.width, 3f), Texture2D.whiteTexture);

            float since = now - _changedAt;
            var center = new Vector2(area.x + 96f, area.y + area.height * 0.5f + 2f);
            float pop = since < 0.45f ? 1f + (_raised ? 0.35f : 0.08f) * Mathf.Sin(Mathf.Clamp01(since / 0.45f) * Mathf.PI) : 1f;
            if (_raised && since < 0.9f)
            {
                DrawBurst(center, since / 0.9f, tier);
            }
            float size = 136f * pop;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), RankEmblems.Texture(step));

            float x = area.x + 190f;
            GuidePlate.DrawText(new Rect(x, area.y + 14f, 460f, 42f), StepText, _name, Color.Lerp(tier, Color.white, 0.35f));
            if (_raised && since < 6f)
            {
                float flash = 0.65f + 0.35f * Mathf.Cos(since * 9f) * AccessibilitySettings.Current.Flash01;
                GuidePlate.DrawText(new Rect(area.xMax - 470f, area.y + 16f, 440f, 36f), "RANK UP!", _smallRight, new Color(1f, 0.86f, 0.32f, flash));
            }
            else if (rank.Matches < RatingRules.PlacementMatches)
            {
                int match = Mathf.Min(RatingRules.PlacementMatches, rank.Matches + 1);
                GuidePlate.DrawText(new Rect(area.xMax - 470f, area.y + 16f, 440f, 36f),
                    Loc.T($"PLACEMENT {match} / {RatingRules.PlacementMatches}", $"始めの {RatingRules.PlacementMatches} 試合: {match} 試合目（大きく動く）"), _smallRight, Even);
            }

            // 次の段までのゲージ: 今の段の中の進み具合。増えた分は明るく、減った分は赤く残す。
            var gauge = new Rect(x, area.y + 62f, area.xMax - 30f - x, 16f);
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(gauge, Texture2D.whiteTexture);
            float progress = RatingRules.StepProgress(ShownRating);
            bool sameStep = RatingRules.StepOf(before).Equals(step);
            float from = sameStep ? RatingRules.StepProgress(before) : delta >= 0 ? 0f : 1f;
            float solid = Mathf.Min(progress, from);
            GUI.color = tier;
            GUI.DrawTexture(new Rect(gauge.x, gauge.y, gauge.width * solid, gauge.height), Texture2D.whiteTexture);
            if (decided && Mathf.Abs(progress - from) > 0.001f)
            {
                Color change = progress > from ? Color.Lerp(tier, Color.white, 0.65f) : new Color(Down.r, Down.g, Down.b, 0.5f);
                GUI.color = change;
                GUI.DrawTexture(new Rect(gauge.x + gauge.width * solid, gauge.y, gauge.width * Mathf.Abs(progress - from), gauge.height), Texture2D.whiteTexture);
            }

            string rating = $"{ShownRating} RP";
            GuidePlate.DrawText(new Rect(x, area.y + 86f, 260f, 44f), rating, _rating, Color.white);
            float textX = x + GameFonts.CalcSize(_rating, new GUIContent(rating)).x + 22f;
            if (decided)
            {
                float appear = Mathf.Clamp01((now - _start - CountDelay * 0.4f) / 0.25f);
                Color color = ColorOf(delta);
                color.a = appear;
                GuidePlate.DrawText(new Rect(textX + (1f - appear) * 26f, area.y + 90f, 200f, 38f), Signed(delta), _delta, color);
            }
            else
            {
                GuidePlate.DrawText(new Rect(textX, area.y + 92f, 640f, 34f), outcome == null
                    ? Loc.T("CALCULATING...", "集計中……")
                    : Loc.T("NO CONTEST (rating unchanged)", "無効試合（レートは動きません）"), _small, Even);
            }
            int next = RatingRules.NextStepAt(ShownRating);
            if (next > 0 && (decided || outcome == null))
            {
                GuidePlate.DrawText(new Rect(area.xMax - 470f, area.y + 92f, 440f, 34f),
                    Loc.T($"{next - ShownRating} RP TO {RankEmblems.NameOf(RatingRules.StepOf(next))}",
                        $"{RankEmblems.NameOf(RatingRules.StepOf(next), true)} まであと {next - ShownRating} RP"), _smallRight, Even);
            }
            GUI.color = Color.white;
        }

        // 段が上がった瞬間の光: 広がる光の筋（点滅を弱める設定では薄く）。
        private static void DrawBurst(Vector2 center, float t, Color color)
        {
            Matrix4x4 matrix = GUI.matrix;
            float strength = Mathf.Lerp(0.35f, 1f, AccessibilitySettings.Current.Flash01) * (1f - t);
            for (int i = 0; i < 16; i++)
            {
                // GUI.matrix の拡大の中で回す（RotateAroundPivot は画面の座標で回すので使わない）。
                GUI.matrix = matrix * Matrix4x4.Translate(center) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, i * 22.5f + t * 20f));
                float inner = 40f + 70f * t;
                float length = (i % 2 == 0 ? 60f : 34f) * (1f - t * 0.5f);
                GUI.color = Color.Lerp(new Color(1f, 1f, 1f, strength), new Color(color.r, color.g, color.b, strength), t);
                GUI.DrawTexture(new Rect(-2f, inner, 4f, length), Texture2D.whiteTexture);
            }
            GUI.matrix = matrix;
        }

        private static Color ColorOf(int delta)
        {
            return delta > 0 ? Up : delta < 0 ? Down : Even;
        }

        private void EnsureStyles()
        {
            if (_name != null)
            {
                return;
            }
            _name = Style(34, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            _rating = Style(36, TextAnchor.MiddleLeft, FontStyle.Bold);
            _delta = Style(30, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            _small = Style(20, TextAnchor.MiddleLeft, FontStyle.Bold);
            _smallRight = Style(20, TextAnchor.MiddleRight, FontStyle.Bold);
            _rowDelta = Style(24, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            _rowRating = Style(15, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        private static GUIStyle Style(int size, TextAnchor anchor, FontStyle font)
        {
            GUIStyle style = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = font, alignment = anchor });
            style.normal.textColor = Color.white;
            style.wordWrap = false;
            style.clipping = TextClipping.Overflow;
            return style;
        }
    }
}
