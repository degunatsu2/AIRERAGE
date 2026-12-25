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
    /// - 下から滑り出て 3.4 秒見せ、薄くなって消える。いくつも来たら順に出す（一度に 4 つより多ければ、残りは「ほかに N 個」にまとめる）。
    /// - 見せるだけ（プロフィールを書くのは ProfileRewards）。時間は止まっている間も進む（Time.unscaledDeltaTime）。
    /// </summary>
    public sealed class RewardToastHud : MonoBehaviour
    {
        /// <summary>出てくるまで（秒）。</summary>
        public const float InSeconds = 0.35f;

        /// <summary>見せている時間（秒）。</summary>
        public const float HoldSeconds = 3.4f;

        /// <summary>消えるまで（秒）。</summary>
        public const float OutSeconds = 0.4f;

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
            if (_current == null && _queue.Count > 0)
            {
                _current = _queue.Dequeue();
                _age = 0f;
                ShownCount++;
                UiSounds.Find()?.Play(SoundId.AchievementUnlock);
            }
        }

        private MatchHud _matchHud;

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
            float t = _age;
            float appear = Mathf.Clamp01(t / InSeconds);
            float leave = Mathf.Clamp01((t - InSeconds - HoldSeconds) / OutSeconds);
            float ease = 1f - Mathf.Pow(1f - appear, 3f);
            float alpha = (1f - leave) * Mathf.Clamp01(appear * 2f);
            float lift = (1f - ease) * 60f + leave * 24f;
            // 結果の画面では、下の項目（REMATCH など）に重ならないよう、左上の見出し（RESULT）の上に出す（上から下りてくる）。
            if (_matchHud == null)
            {
                _matchHud = FindFirstObjectByType<MatchHud>();
            }
            AtTop = _matchHud != null && _matchHud.ShowingResults;
            var pivot = AtTop ? Vector2.zero : new Vector2(Screen.width * 0.5f, Screen.height);
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), pivot);
            Rect rect = AtTop
                ? new Rect(36f, 8f - lift, Width, Height)
                : new Rect(pivot.x - Width * 0.5f, Screen.height - 128f - Height + lift, Width, Height);
            Color accent = AccentOf(_current.Kind);

            // 斜めの札（裏の札 → 暗い地 → 縁 → 光の筋）。
            Matrix4x4 scaled = GUI.matrix;
            Matrix4x4 shear = Matrix4x4.identity;
            shear.m01 = -Shear;
            Vector3 center = rect.center;
            GUI.matrix = scaled * Matrix4x4.Translate(center) * shear * Matrix4x4.Translate(-center);
            Fill(new Rect(rect.x + 8f, rect.y + 7f, rect.width, rect.height), new Color(accent.r, accent.g, accent.b, 0.55f * alpha));
            Fill(rect, new Color(Back.r, Back.g, Back.b, Back.a * alpha));
            Fill(new Rect(rect.x, rect.y, rect.width, 3f), new Color(accent.r, accent.g, accent.b, alpha));
            Fill(new Rect(rect.x, rect.yMax - 3f, rect.width, 3f), new Color(accent.r, accent.g, accent.b, alpha));
            Fill(new Rect(rect.x, rect.y, 6f, rect.height), new Color(accent.r, accent.g, accent.b, alpha));
            // 出てくるときに左から右へ走る光の筋（点滅を弱める設定では弱く）。
            float sweep = Mathf.Clamp01((t - 0.1f) / 0.7f);
            if (sweep > 0f && sweep < 1f)
            {
                float flash = Mathf.Lerp(0.15f, 1f, AccessibilitySettings.Current.Flash01);
                float x = rect.x + rect.width * sweep;
                Fill(new Rect(x - 40f, rect.y, 80f, rect.height), new Color(1f, 1f, 1f, 0.18f * flash * Mathf.Sin(sweep * Mathf.PI) * alpha));
            }
            GUI.matrix = scaled;

            // 左の印。
            var icon = new Rect(rect.x + 22f, rect.y + 14f, 76f, 76f);
            DrawIcon(icon, _current, accent, alpha, t);

            // 右の文字: 種類・名前・もらった物。
            bool japanese = Loc.Japanese;
            float textX = rect.x + 112f;
            float textW = rect.width - 130f;
            GuidePlate.DrawText(new Rect(textX, rect.y + 8f, textW, 22f), HeadOf(_current, japanese), _head,
                new Color(accent.r, accent.g, accent.b, alpha));
            GuidePlate.DrawText(new Rect(textX, rect.y + 30f, textW, 40f), NameOf(_current, japanese), _name, new Color(1f, 1f, 1f, alpha));
            string detail = DetailOf(_current, japanese);
            if (detail.Length > 0)
            {
                GuidePlate.DrawText(new Rect(textX, rect.y + 72f, textW, 24f), detail, _detail, new Color(0.86f, 0.9f, 1f, 0.92f * alpha));
            }
            GUI.matrix = baseMatrix;
            GUI.color = previous;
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
                    GUIUtility.RotateAroundPivot(spin + i * 45f, c);
                    float length = i % 2 == 0 ? icon.height * 0.92f : icon.height * 0.5f;
                    float width = i % 2 == 0 ? 9f : 6f;
                    Fill(new Rect(c.x - width * 0.5f, c.y - length * 0.5f, width, length), new Color(accent.r, accent.g, accent.b, alpha));
                    GUI.matrix = baseMatrix;
                }
                Fill(new Rect(c.x - 9f, c.y - 9f, 18f, 18f), new Color(1f, 1f, 1f, alpha));
                return;
            }
            GUIUtility.RotateAroundPivot(45f, c);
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
