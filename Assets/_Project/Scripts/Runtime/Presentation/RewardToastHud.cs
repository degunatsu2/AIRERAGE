using System.Collections.Generic;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 実績の達成・熟練度のレベルアップ・報酬の知らせ（L-1・L-3。docs/23 6.27）を、画面の下の真ん中に 1 つずつ出す（App のシーンに置く。
    /// 試合の結果の画面でも、メニューでも出る）。手本: Xbox・Steam の実績の知らせ（画面の端から短く出て、名前と報酬だけを見せ、
    /// 遊びの邪魔をしない）、Overwatch 2 のレベルアップの知らせ。
    /// - 斜めの暗い札に、種類の色の縁と光の筋。左に印（実績は 4 本の光の星、熟練度は菱形の中のレベル）、右に種類・名前・もらった物。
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

        // 基準の大きさ（1080 の高さのとき）。
        private const float Width = 640f;
        private const float Height = 104f;
        private const float Shear = 0.32f;

        private static readonly Color Back = new Color(0.06f, 0.07f, 0.12f, 0.95f);
        private static readonly Color Gold = new Color(1f, 0.8f, 0.28f);
        private static readonly Color Cyan = new Color(0.36f, 0.92f, 1f);
        private static readonly Color Violet = new Color(0.78f, 0.55f, 1f);
        private static readonly Color Mint = new Color(0.4f, 0.95f, 0.55f);

        private readonly Queue<RewardNotice> _queue = new Queue<RewardNotice>();
        private RewardNotice _current;
        private float _age;
        private GUIStyle _head;
        private GUIStyle _name;
        private GUIStyle _detail;
        private GUIStyle _level;
        private GUIStyle _levelTag;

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
            EnsureStyles();
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
            Matrix4x4 baseMatrix = GUI.matrix;
            Color previous = GUI.color;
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
            // 結果の画面では、下の項目（REMATCH など）に重ならないよう、左上の見出し（RESULT）の上に出す（上から下りてくる）。
            AtTop = AtResults();
            var pivot = AtTop ? Vector2.zero : new Vector2(Screen.width * 0.5f, Screen.height);
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), pivot);
            Rect rect = AtTop
                ? new Rect(36f, 8f, Width, Height)
                : new Rect(pivot.x - Width * 0.5f, Screen.height - 128f - Height, Width, Height);
            Color accent = AccentOf(_current.Kind);

            // 斜めの札（裏の札 → 暗い地 → 縁 → 光の筋）。
            Matrix4x4 scaled = GUI.matrix;
            Matrix4x4 shear = Matrix4x4.identity;
            shear.m01 = -Shear;
            Vector3 center = rect.center;
            GUI.matrix = scaled * Matrix4x4.Translate(center) * shear * Matrix4x4.Translate(-center);
            float flash = Mathf.Lerp(0.3f, 1f, AccessibilitySettings.Current.Flash01);
            if (inside)
            {
                Fill(new Rect(rect.x + 8f, rect.y + 7f, rect.width, rect.height), new Color(accent.r, accent.g, accent.b, 0.55f));
                Fill(rect, Back);
                Fill(new Rect(rect.x, rect.y, rect.width, 3f), accent);
                Fill(new Rect(rect.x, rect.yMax - 3f, rect.width, 3f), accent);
                Fill(new Rect(rect.x, rect.y, 6f, rect.height), accent);
                // 見えた後に、左から右へもう 1 度だけ走る光の筋（点滅を弱める設定では弱く）。
                float sweep = UiEase.Span(t, 0.62f, 0.5f);
                if (sweep > 0f && sweep < 1f)
                {
                    float x = rect.x + rect.width * UiEase.InOutCubic(sweep);
                    Fill(new Rect(x - 34f, rect.y, 68f, rect.height), new Color(1f, 1f, 1f, 0.22f * flash * Mathf.Sin(sweep * Mathf.PI)));
                }
                GUI.matrix = scaled;
                if (left > 0f)
                {
                    Stamp(rect, scaled, t - Third, accent, flash);
                }

                // 右の文字: 種類・名前・もらった物。上から順に、左から滑り込む。
                bool japanese = Loc.Japanese;
                float textX = rect.x + 112f;
                float textW = rect.width - 130f;
                GuidePlate.DrawText(Line(0, t, textX, rect.y + 8f, textW, 22f, out float a0), HeadOf(_current, japanese), _head, new Color(accent.r, accent.g, accent.b, a0));
                GuidePlate.DrawText(Line(1, t, textX, rect.y + 30f, textW, 40f, out float a1), NameOf(_current, japanese), _name, new Color(1f, 1f, 1f, a1));
                string detail = DetailOf(_current, japanese);
                if (detail.Length > 0)
                {
                    GuidePlate.DrawText(Line(2, t, textX, rect.y + 72f, textW, 24f, out float a2), detail, _detail, new Color(0.86f, 0.9f, 1f, 0.92f * a2));
                }
                GUI.matrix = scaled * Matrix4x4.Translate(center) * shear * Matrix4x4.Translate(-center);
            }
            // 覆う色（来るときは、線が走って縦に開き、右へ剥がれる。帰るときは、左から覆って右へ抜ける）。
            float from = left > 0f ? gone : peel;
            float to = left > 0f ? cover : run;
            if (to - from > 0.002f)
            {
                Color tone = Color.Lerp(accent, Color.white, (t < Third ? Mathf.Exp(-30f * Mathf.Repeat(t, Second)) : 0f) * flash);
                Fill(new Rect(rect.x + rect.width * from, rect.center.y - rect.height * 0.5f * open, rect.width * (to - from), rect.height * open), tone);
            }
            // 来るときの印は、覆う色の上に打ち込む（帰るときは、覆う色の下）。
            if (inside && left <= 0f)
            {
                Stamp(rect, scaled, t - Third, accent, flash);
            }
            HudFade.End();
            GUI.matrix = baseMatrix;
            GUI.color = previous;
        }

        // 左の印: 打ち込まれるように、大きい所から縮んで止まり、線が散る（since は打ち込まれてからの秒）。
        private void Stamp(Rect rect, Matrix4x4 scaled, float since, Color accent, float flash)
        {
            GUI.matrix = scaled;
            var icon = new Rect(rect.x + 22f, rect.y + 14f, 76f, 76f);
            Burst(icon.center, since, accent);
            GUI.matrix = scaled * HudScale.Around(icon.center, 1f + 0.9f * Mathf.Exp(-17f * since));
            DrawIcon(icon, _current, Color.Lerp(accent, Color.white, Mathf.Exp(-12f * since) * flash), 1f, since);
            GUI.matrix = scaled;
        }

        // 文字の行 index の場所と濃さ（中身が見えてから、上の行ほど早く、左から滑り込む）。
        private static Rect Line(int index, float t, float x, float y, float width, float height, out float alpha)
        {
            float p = UiEase.Expo(UiEase.Span(t, Third + 0.04f + 0.05f * index, 0.26f));
            alpha = UiEase.Clamp01(p * 1.7f - 0.5f);
            return new Rect(x - 30f * (1f - p), y, width, height);
        }

        // 印が打ち込まれた瞬間に散る線。
        private static void Burst(Vector2 center, float since, Color color)
        {
            float p = UiEase.Span(since, 0f, 0.34f);
            if (p <= 0f || p >= 1f)
            {
                return;
            }
            Matrix4x4 before = GUI.matrix;
            float away = Mathf.Lerp(34f, 78f, UiEase.Expo(p));
            float length = 30f * (1f - p);
            for (int i = 0; i < 10; i++)
            {
                GUI.matrix = before * HudScale.Around(center, 1f, i * 36f + 12f);
                Fill(new Rect(center.x - 2f, center.y - away - length, 4f, length), color);
            }
            GUI.matrix = before;
        }

        // 左の印: 実績は回りながら光る 4 本の光の星、熟練度は菱形の中のレベルの数。
        private void DrawIcon(Rect icon, RewardNotice notice, Color accent, float alpha, float t)
        {
            Vector2 c = icon.center;
            Matrix4x4 baseMatrix = GUI.matrix;
            if (notice.Kind == RewardNoticeKind.Rank)
            {
                // ランク戦（O-3）: 段位の紋章。
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(new Rect(c.x - 46f, c.y - 46f, 92f, 92f), RankEmblems.Texture(Airerage.Core.Match.RatingRules.StepOf(notice.Level)));
                return;
            }
            if (notice.Kind == RewardNoticeKind.Achievement)
            {
                float spin = Mathf.Lerp(-90f, 0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.6f), 3f));
                for (int i = 0; i < 4; i++)
                {
                    GUI.matrix = baseMatrix * HudScale.Around(c, 1f, spin + i * 45f);
                    float length = i % 2 == 0 ? icon.height * 0.92f : icon.height * 0.5f;
                    float width = i % 2 == 0 ? 9f : 6f;
                    Fill(new Rect(c.x - width * 0.5f, c.y - length * 0.5f, width, length), new Color(accent.r, accent.g, accent.b, alpha));
                    GUI.matrix = baseMatrix;
                }
                Fill(new Rect(c.x - 9f, c.y - 9f, 18f, 18f), new Color(1f, 1f, 1f, alpha));
                return;
            }
            GUI.matrix = baseMatrix * HudScale.Around(c, 1f, 45f);
            float side = icon.width * 0.7f;
            Fill(new Rect(c.x - side * 0.5f - 3f, c.y - side * 0.5f - 3f, side + 6f, side + 6f), new Color(accent.r, accent.g, accent.b, alpha));
            Fill(new Rect(c.x - side * 0.5f, c.y - side * 0.5f, side, side), new Color(Back.r, Back.g, Back.b, alpha));
            GUI.matrix = baseMatrix;
            // ミッションは「P」ともらったポイント、熟練度はレベルの数。
            bool mission = notice.Kind == RewardNoticeKind.Mission;
            string level = mission ? "P"
                : notice.Level > 0 ? notice.Level.ToString(System.Globalization.CultureInfo.InvariantCulture) : "★";
            string tag = mission ? "+" + notice.Points.ToString(System.Globalization.CultureInfo.InvariantCulture) : "LV";
            GuidePlate.DrawText(new Rect(icon.x - 8f, icon.y + 6f, icon.width + 16f, icon.height - 12f), level, _level, new Color(1f, 1f, 1f, alpha));
            GuidePlate.DrawText(new Rect(icon.x - 8f, icon.yMax - 20f, icon.width + 16f, 16f), tag, _levelTag, new Color(accent.r, accent.g, accent.b, alpha));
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

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }

        private void EnsureStyles()
        {
            if (_head != null)
            {
                return;
            }
            _head = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleLeft },
                true);
            _name = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleLeft },
                true);
            _detail = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft }, true);
            _level = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
            _levelTag = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
            foreach (GUIStyle style in new[] { _head, _name, _detail, _level, _levelTag })
            {
                style.clipping = TextClipping.Overflow;
                style.wordWrap = false;
                // 既定のラベルの文字の色は灰色なので、白にして GUI.color だけで色を決める。
                style.normal.textColor = Color.white;
            }
        }
    }
}
