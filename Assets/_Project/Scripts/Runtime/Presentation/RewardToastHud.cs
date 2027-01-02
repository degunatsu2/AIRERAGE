using System.Collections.Generic;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 実績の達成・熟練度のレベルアップ・報酬の知らせ（L-1・L-3。docs/23 6.27）を、画面の下の真ん中に 1 つずつ出す（App のシーンに置く。
    /// 試合の結果の画面でも、メニューでも出る）。手本: Xbox・Steam の実績の知らせ（画面の端から短く出て、名前と報酬だけを見せ、
    /// 遊びの邪魔をしない）、Overwatch 2 のレベルアップの知らせ。
    /// - 墨の刃の札（ToastBlade。docs/15 6.84）。左の種類の色の面に印（実績は光の星、熟練度は菱形の中のレベル）、右に種類・名前・もらった物。
    /// - 出方は、知らせの音の 3 つの音（0・0.07・0.15 秒）に合わせる: 種類の色の線が左から右へ走る → 縦に開く → 色が右へ剥がれて中身が
    ///   見え、印が打ち込まれる。3.4 秒見せたら、同じ色が左から覆って右へ抜ける。いくつも来たら順に出す（一度に 4 つより多ければ、残りは
    ///   「ほかに N 個」にまとめる）。
    /// - 見せるだけ（プロフィールを書くのは ProfileRewards）。時間は止まっている間も進む（Time.unscaledDeltaTime）。
    /// </summary>
    public sealed class RewardToastHud : MonoBehaviour
    {
        /// <summary>出てくるまで（秒）。</summary>
        public const float InSeconds = 0.35f;

        /// <summary>見せている時間（秒）。</summary>
        public const float HoldSeconds = 3.4f;

        /// <summary>消えるまで（秒）。</summary>
        public const float OutSeconds = 0.34f;

        // 知らせの音の 2 つ目と 3 つ目の音の時刻（秒。tools/audio の achievement）。
        private const float Second = 0.075f;
        private const float Third = 0.15f;

        /// <summary>一度に並べる知らせの数（これより多い分は 1 つにまとめる）。</summary>
        public const int MaxQueued = 4;

        /// <summary>重なりの順（GUI.depth。いちばん手前）。</summary>
        public const int Depth = -1000;

        private static readonly Color Gold = new Color(1f, 0.8f, 0.28f);
        private static readonly Color Cyan = new Color(0.36f, 0.92f, 1f);
        private static readonly Color Violet = new Color(0.78f, 0.55f, 1f);
        private static readonly Color Mint = new Color(0.4f, 0.95f, 0.55f);

        private readonly Queue<RewardNotice> _queue = new Queue<RewardNotice>();
        private RewardNotice _current;
        private float _age;

        /// <summary>今出している知らせ（なければ null。テスト用）。</summary>
        public RewardNotice Current => _current;

        /// <summary>待っている知らせの数。</summary>
        public int Pending => _queue.Count;

        /// <summary>これまでに出し始めた知らせの数（テスト用）。</summary>
        public int ShownCount { get; private set; }

        /// <summary>読み込んでいるシーンの知らせ（なければ今のシーンに作る。UiSounds.Find と同じ）。</summary>
        public static RewardToastHud Find()
        {
            var hud = FindFirstObjectByType<RewardToastHud>();
            if (hud != null)
            {
                return hud;
            }
            hud = new GameObject("RewardToastHud").AddComponent<RewardToastHud>();
            // いつも読み込んでいる App のシーンに置く（試合のシーンを閉じても、出している知らせが消えないように）。
            var flow = FindFirstObjectByType<Airerage.Runtime.Flow.GameFlow>();
            if (flow != null && flow.gameObject.scene.IsValid() && flow.gameObject.scene != hud.gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hud.gameObject, flow.gameObject.scene);
            }
            return hud;
        }

        /// <summary>知らせを足す（空なら何もしない）。</summary>
        public void Show(IReadOnlyList<RewardNotice> notices)
        {
            if (notices == null || notices.Count == 0)
            {
                return;
            }
            var fresh = new List<RewardNotice>();
            foreach (RewardNotice notice in notices)
            {
                if (notice != null)
                {
                    fresh.Add(notice);
                }
            }
            // 並べられる数（今出している分も数える）。入りきらなければ、最後の 1 つの枠に残りをまとめる。
            int room = Mathf.Max(1, MaxQueued - _queue.Count - (_current != null ? 1 : 0));
            int direct = fresh.Count <= room ? fresh.Count : room - 1;
            for (int i = 0; i < direct; i++)
            {
                _queue.Enqueue(fresh[i]);
            }
            if (_queue.Count > 0)
            {
                _readyAt = Time.unscaledTime + SettleSeconds;
            }
            int extra = fresh.Count - direct;
            if (extra > 0)
            {
                _queue.Enqueue(new RewardNotice
                {
                    Kind = RewardNoticeKind.Achievement,
                    NameEn = $"+{extra} MORE",
                    NameJa = $"ほか{extra}件",
                    Key = string.Empty,
                });
            }
        }

        /// <summary>すべての知らせを消す（テスト用）。</summary>
        public void Clear()
        {
            _queue.Clear();
            _current = null;
            _age = 0f;
        }

        private void Update()
        {
            if (_current != null)
            {
                _age += Time.unscaledDeltaTime;
                if (_age >= InSeconds + HoldSeconds + OutSeconds)
                {
                    _current = null;
                }
            }
            if (_current == null && _queue.Count > 0 && !Waits())
            {
                _current = _queue.Dequeue();
                _age = 0f;
                ShownCount++;
                UiSounds.Find()?.Play(SoundId.AchievementUnlock);
            }
        }

        // 知らせを足してから出し始めるまでの間（秒）。同じ瞬間に始まる帯や決着の札を先に見つけるため。
        private const float SettleSeconds = 0.15f;
        private float _readyAt;
        private MatchHud _matchHud;

        // 次の知らせを、まだ出さないか。決着の札・リプレイ・試合の始まりの演出の間と、画面を横切る帯の間は待つ（目を奪い合わないように）。
        private bool Waits()
        {
            return Time.unscaledTime < _readyAt || HudFade.BandOpen || (!HudFade.Revealed && !AtResults());
        }

        private bool AtResults()
        {
            if (_matchHud == null)
            {
                _matchHud = FindFirstObjectByType<MatchHud>();
            }
            return _matchHud != null && _matchHud.ShowingResults;
        }

        /// <summary>左上に出しているか（結果の画面。テスト用）。</summary>
        public bool AtTop { get; private set; }

        private void OnGUI()
        {
            // 重なりの順は、描く前の Layout のイベントのときの値で決まる（小さなアプリで描く順を記録して確かめた。docs/15 6.79）。
            // 描くときだけ入れると効かず、結果の画面（MatchHud）の後ろに隠れた（ユーザーの指摘、2026-12-25）。どのイベントでも先に入れる。
            GUI.depth = Depth;
            if (_current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
            // 決着の札やリプレイの間も、札と文字を一緒に残す。
            HudFade.BeginAlways();
            float t = _age;
            float left = t - InSeconds - HoldSeconds;
            float run = UiEase.Expo(UiEase.Span(t, 0f, 0.1f));
            float open = Mathf.Max(0.05f, UiEase.OutBack(UiEase.Span(t, Second, 0.12f), 1.6f));
            float peel = UiEase.Glide(UiEase.Span(t, Third, 0.24f));
            float cover = UiEase.Glide(UiEase.Span(left, 0f, OutSeconds * 0.5f));
            float gone = UiEase.InCubic(UiEase.Span(left, OutSeconds * 0.45f, OutSeconds * 0.55f));
            bool inside = t >= Third && cover < 1f;
            // 結果の画面では、下の項目（REMATCH など）に重ならないよう、左上の見出し（RESULT）の上に出す。
            AtTop = AtResults();
            const float w = ToastBlade.Width;
            const float h = ToastBlade.Height;
            Vector2 center = AtTop
                ? new Vector2(36f + w * 0.5f, 8f + h * 0.5f) * scale
                : new Vector2(Screen.width * 0.5f, Screen.height - (128f + h * 0.5f) * scale);
            Color accent = AccentOf(_current.Kind);
            float flash = Mathf.Lerp(0.3f, 1f, AccessibilitySettings.Current.Flash01);
            // 覆う色（来るときは、線が走って縦に開き、右へ剥がれる。帰るときは、左から覆って右へ抜ける）。
            float from = left > 0f ? gone : peel;
            float to = left > 0f ? cover : run;
            Color tone = Color.Lerp(accent, Color.white, (t < Third ? Mathf.Exp(-30f * Mathf.Repeat(t, Second)) : 0f) * flash);

            ShapeBrush b = HudCanvas.Begin(center);
            b.Scale(scale);
            if (inside)
            {
                ToastBlade.Plate(b, accent, WordOf(_current.Kind));
                // 見えた後に、左から右へもう 1 度だけ走る光の筋（点滅を弱める設定では弱く）。
                ToastBlade.Sheen(b, UiEase.Span(t, 0.62f, 0.5f), flash);
                if (left > 0f)
                {
                    Stamp(b, t - Third, accent, flash);
                }
                // 右の文字: 種類・名前・もらった物。上から順に、左から滑り込む。
                bool japanese = Loc.Japanese;
                string detail = DetailOf(_current, japanese);
                float shift = detail.Length > 0 ? 0f : -9f;
                Line(b, 0, t, HeadOf(_current, japanese), 29f + shift, 11f, accent);
                Line(b, 1, t, NameOf(_current, japanese), 2f + shift, 21f, Color.white);
                Line(b, 2, t, detail, -27f, 11.5f, new Color(0.86f, 0.9f, 1f));
            }
            ToastBlade.Cover(b, from, to, open, tone);
            // 来るときの印は、覆う色の上に打ち込む（帰るときは、覆う色の下）。
            if (inside && left <= 0f)
            {
                Stamp(b, t - Third, accent, flash);
            }
            HudCanvas.End();
            if (inside && _current.Kind == RewardNoticeKind.Rank)
            {
                // ランク戦（O-3）: 段位の紋章。
                float side = 92f * scale * (1f + 0.9f * Mathf.Exp(-17f * (t - Third)));
                Color previous = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(center.x + ToastBlade.IconX * scale - side * 0.5f, center.y - side * 0.5f, side, side),
                    RankEmblems.Texture(Airerage.Core.Match.RatingRules.StepOf(_current.Level)));
                GUI.color = previous;
            }
            HudFade.End();
        }

        // 左の印: 打ち込まれるように、大きい所から縮んで止まり、線が散る（since は打ち込まれてからの秒）。
        private void Stamp(ShapeBrush b, float since, Color accent, float flash)
        {
            ToastBlade.Burst(b, since, Color.Lerp(accent, Color.white, 0.5f * flash));
            float scale = 1f + 0.9f * Mathf.Exp(-17f * since);
            switch (_current.Kind)
            {
                case RewardNoticeKind.Rank:
                    // 紋章の絵は、図形の後に重ねる。
                    break;
                case RewardNoticeKind.Achievement:
                    ToastBlade.Star(b, since, scale);
                    break;
                case RewardNoticeKind.Mission:
                    ToastBlade.Badge(b, "P", "+" + HudCanvas.Number(_current.Points), accent, scale);
                    break;
                default:
                    ToastBlade.Badge(b, HudCanvas.Number(Mathf.Max(1, _current.Level)), "LV", accent, scale);
                    break;
            }
        }

        // 文字の行 index（中身が見えてから、上の行ほど早く、左から滑り込む）。y は文字の真ん中の高さ。
        private static void Line(ShapeBrush b, int index, float t, string text, float y, float size, Color color)
        {
            float p = UiEase.Expo(UiEase.Span(t, Third + 0.04f + 0.05f * index, 0.26f));
            if (text.Length == 0 || p <= 0f)
            {
                return;
            }
            color.a = UiEase.Clamp01(p * 1.7f - 0.5f);
            HudCanvas.Text(text, ToastBlade.TextLeft(y) - 30f * (1f - p), y - size * 0.5f, size, 0f, color, ToastBlade.TextRoom(y), 0.03f);
        }

        // 札の後ろに敷く言葉。
        private static string WordOf(RewardNoticeKind kind)
        {
            switch (kind)
            {
                case RewardNoticeKind.MasteryLevel:
                case RewardNoticeKind.MasteryReward:
                    return "MASTERY";
                case RewardNoticeKind.Mission:
                    return "MISSION";
                case RewardNoticeKind.Rank:
                    return "RANK";
                default:
                    return "UNLOCK";
            }
        }

        /// <summary>種類の見出し（実績を達成・熟練度アップ・熟練度の報酬）。</summary>
        public static string HeadOf(RewardNotice notice, bool japanese)
        {
            switch (notice.Kind)
            {
                case RewardNoticeKind.MasteryLevel:
                    return japanese ? "熟練度アップ" : "MASTERY LEVEL UP";
                case RewardNoticeKind.MasteryReward:
                    return japanese ? "熟練度の報酬" : "MASTERY REWARD";
                case RewardNoticeKind.Mission:
                    return japanese ? "ミッション達成" : "MISSION COMPLETE";
                case RewardNoticeKind.Rank:
                    return japanese ? "ランク戦" : "RANKED MATCH";
                default:
                    return string.IsNullOrEmpty(notice.Key)
                        ? japanese ? "実績を達成" : "ACHIEVEMENTS UNLOCKED"
                        : japanese ? "実績を達成" : "ACHIEVEMENT UNLOCKED";
            }
        }

        /// <summary>大きく出す名前（実績の名前・キャラクターとレベル）。</summary>
        public static string NameOf(RewardNotice notice, bool japanese)
        {
            switch (notice.Kind)
            {
                case RewardNoticeKind.MasteryLevel:
                {
                    string who = !string.IsNullOrEmpty(notice.CharacterName) ? notice.CharacterName : japanese ? notice.NameJa : notice.NameEn;
                    return $"{who}  Lv {notice.Level}";
                }
                case RewardNoticeKind.MasteryReward:
                    return ProfileRewards.RewardText(notice.Reward, japanese);
                case RewardNoticeKind.Rank:
                    return $"{RankEmblems.NameOf(Airerage.Core.Match.RatingRules.StepOf(notice.Level), japanese)}  {notice.Level} RP ({RankedResultPanel.Signed(notice.Points)})";
                default:
                    return japanese && !string.IsNullOrEmpty(notice.NameJa) ? notice.NameJa : notice.NameEn;
            }
        }

        /// <summary>下の小さな行（もらった物・次の報酬）。</summary>
        public static string DetailOf(RewardNotice notice, bool japanese)
        {
            switch (notice.Kind)
            {
                case RewardNoticeKind.MasteryLevel:
                {
                    int next = NextRewardLevel(notice.Level);
                    if (next <= 0)
                    {
                        return japanese ? "最大レベル" : "MAX LEVEL";
                    }
                    return japanese ? $"次の報酬: Lv{next}" : $"NEXT REWARD AT LV {next}";
                }
                case RewardNoticeKind.MasteryReward:
                    return japanese ? $"熟練度 Lv{notice.Level} の報酬" : $"MASTERY LV {notice.Level} REWARD";
                case RewardNoticeKind.Mission:
                    return japanese ? $"+{notice.Points:N0} P" : $"+{notice.Points:N0} P";
                case RewardNoticeKind.Rank:
                    return japanese ? notice.NameJa : notice.NameEn;
                default:
                    if (string.IsNullOrEmpty(notice.Key))
                    {
                        return japanese ? "PROFILE の ACHIEVEMENTS で確認できます" : "SEE PROFILE > ACHIEVEMENTS";
                    }
                    string reward = ProfileRewards.RewardText(notice.Reward, japanese);
                    return reward.Length > 0 ? (japanese ? $"報酬: {reward}" : $"REWARD: {reward}") : string.Empty;
            }
        }

        // レベル level より上の、いちばん近い報酬のレベル（なければ 0）。
        private static int NextRewardLevel(int level)
        {
            if (level < Mastery.PatternLevel)
            {
                return Mastery.PatternLevel;
            }
            foreach (int needed in Mastery.TitleLevels)
            {
                if (level < needed)
                {
                    return needed;
                }
            }
            return 0;
        }

        private static Color AccentOf(RewardNoticeKind kind)
        {
            switch (kind)
            {
                case RewardNoticeKind.MasteryLevel:
                    return Cyan;
                case RewardNoticeKind.MasteryReward:
                    return Violet;
                case RewardNoticeKind.Mission:
                    return Mint;
                case RewardNoticeKind.Rank:
                    return Cyan;
                default:
                    return Gold;
            }
        }
    }
}
