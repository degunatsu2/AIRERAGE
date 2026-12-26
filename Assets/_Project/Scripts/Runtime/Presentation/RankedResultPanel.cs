using Airerage.Core.Match;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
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
            if (!HudCanvas.Painting)
            {
                return;
            }
            RankInfo rank = feed.RankOf(index);
            RankedOutcome outcome = feed.RankedOutcome;
            bool decided = outcome != null && outcome.Valid && index < outcome.Deltas.Length;
            int rating = rank.RatingOrInitial + (decided ? outcome.Deltas[index] : 0);
            const float icon = 60f;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(left, y + (height - icon) * 0.5f, icon, icon), RankEmblems.Texture(RatingRules.StepOf(rating)));
            ShapeBrush b = HudCanvas.Begin(new Vector2(left + icon + 6f, y + height * 0.5f));
            if (decided)
            {
                HudCanvas.Text(Signed(outcome.Deltas[index]), 0f, 1f, 17f, 0f, ColorOf(outcome.Deltas[index]), 90f);
            }
            HudCanvas.Text(HudCanvas.Number(rating), 0f, decided ? -19f : -6f, 12f, 0f, Even, 90f);
            HudCanvas.End();
        }

        /// <summary>自分の表示を area（表の下の帯）に描く。</summary>
        public void DrawOwn(IRankedFeed feed, Rect area)
        {
            if (!HasOwn(feed) || !HudCanvas.Painting)
            {
                return;
            }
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

            // 墨の刃に、段位の色の縁。
            HudPlate.Ink(area, tier, 1f, 0.12f, 7f);

            float since = now - _changedAt;
            var center = new Vector2(area.x + 112f, area.y + area.height * 0.5f - 2f);
            float pop = since < 0.45f ? 1f + (_raised ? 0.35f : 0.08f) * Mathf.Sin(Mathf.Clamp01(since / 0.45f) * Mathf.PI) : 1f;
            if (_raised && since < 0.9f)
            {
                DrawBurst(center, since / 0.9f, tier);
            }
            float size = 136f * pop;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), RankEmblems.Texture(step));

            // 右の文字とゲージ（原点は、紋章の右の、札の真ん中の高さ）。
            float x = area.x + 206f;
            float room = area.xMax - 44f - x;
            ShapeBrush b = HudCanvas.Begin(new Vector2(x, area.center.y));
            HudCanvas.Text(StepText, 12f, 31f, 25f, 0f, Color.Lerp(tier, Color.white, 0.4f), room * 0.55f, 0.03f);
            string note = null;
            Color noteColor = Even;
            if (_raised && since < 6f)
            {
                float flash = 0.65f + 0.35f * Mathf.Cos(since * 9f) * AccessibilitySettings.Current.Flash01;
                note = "RANK UP!";
                noteColor = new Color(1f, 0.86f, 0.32f, flash);
            }
            else if (rank.Matches < RatingRules.PlacementMatches)
            {
                int match = Mathf.Min(RatingRules.PlacementMatches, rank.Matches + 1);
                note = Loc.T($"PLACEMENT {match} / {RatingRules.PlacementMatches}", $"認定戦 {match} / {RatingRules.PlacementMatches}");
            }
            HudCanvas.Text(note, room, 35f, 17f, 1f, noteColor, room * 0.42f, 0.03f);

            // 次の段までのゲージ: 今の段の中の進み具合。増えた分は明るく、減った分は赤く残す。
            float progress = RatingRules.StepProgress(ShownRating);
            bool sameStep = RatingRules.StepOf(before).Equals(step);
            float from = sameStep ? RatingRules.StepProgress(before) : delta >= 0 ? 0f : 1f;
            float solid = Mathf.Min(progress, from);
            const float gauge = 18f;
            b.Slant(room * 0.5f, 6f, room, gauge, Skin.Lean, Skin.InkLift);
            b.Slant(room * solid * 0.5f, 6f, room * solid, gauge, Skin.Lean, tier);
            if (decided && Mathf.Abs(progress - from) > 0.001f)
            {
                Color change = progress > from ? Color.Lerp(tier, Color.white, 0.65f) : Color.Lerp(Down, Skin.Ink, 0.35f);
                float part = room * Mathf.Abs(progress - from);
                b.Slant(room * solid + part * 0.5f, 6f, part, gauge, Skin.Lean, change);
            }

            string rating = $"{ShownRating} RP";
            const float low = -48f;
            HudCanvas.Text(rating, -8f, low, 26f, 0f, Color.white, 0f, 0.01f);
            float textX = -8f + HudCanvas.Width(rating, 26f, 0.01f) + 24f;
            if (decided)
            {
                float appear = UiEase.Glide(UiEase.Span(now - _start, CountDelay * 0.4f, 0.25f));
                Color color = ColorOf(delta);
                color.a = appear;
                HudCanvas.Text(Signed(delta), textX + (1f - appear) * 26f, low, 21f, 0f, color);
            }
            else
            {
                HudCanvas.Text(outcome == null
                    ? Loc.T("CALCULATING...", "集計中……")
                    : Loc.T("NO CONTEST (rating unchanged)", "無効試合（レート変動なし）"), textX, low, 14f, 0f, Even);
            }
            int next = RatingRules.NextStepAt(ShownRating);
            if (next > 0 && (decided || outcome == null))
            {
                HudCanvas.Text(Loc.T($"{next - ShownRating} RP TO {RankEmblems.NameOf(RatingRules.StepOf(next))}",
                        $"{RankEmblems.NameOf(RatingRules.StepOf(next), true)} まであと{next - ShownRating} RP"), room - 24f, low, 14f, 1f, Even, room * 0.45f, 0.03f);
            }
            HudCanvas.End();
            GUI.color = Color.white;
        }

        // 段が上がった瞬間の光: 広がる光の筋（点滅を弱める設定では薄く）。
        private static void DrawBurst(Vector2 center, float t, Color color)
        {
            float strength = Mathf.Lerp(0.35f, 1f, AccessibilitySettings.Current.Flash01) * (1f - t);
            ShapeBrush b = HudCanvas.Begin(center);
            Color line = Color.Lerp(new Color(1f, 1f, 1f, strength), new Color(color.r, color.g, color.b, strength), t);
            float inner = 60f + 60f * UiEase.OutCubic(t);
            for (int i = 0; i < 16; i++)
            {
                Vector2 along = ShapeBrush.Direction(i * 22.5f + t * 20f);
                float length = (i % 2 == 0 ? 60f : 34f) * (1f - t * 0.5f);
                b.Line(along * inner, along * (inner + length), Mathf.Lerp(6f, 2f, t), line);
            }
            HudCanvas.End();
        }

        private static Color ColorOf(int delta)
        {
            return delta > 0 ? Up : delta < 0 ? Down : Even;
        }
    }
}
