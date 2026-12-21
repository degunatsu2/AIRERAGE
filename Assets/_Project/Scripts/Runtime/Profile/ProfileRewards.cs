using System;
using System.Collections.Generic;

namespace Airerage.Runtime.Profile
{
    /// <summary>知らせの種類（RewardNotice）。</summary>
    public enum RewardNoticeKind
    {
        /// <summary>実績を達成した（報酬つき）。</summary>
        Achievement,

        /// <summary>キャラクターの熟練度のレベルが上がった。</summary>
        MasteryLevel,

        /// <summary>熟練度の報酬（称号・札の模様）をもらった。</summary>
        MasteryReward,

        /// <summary>日替わりのミッションを達成した（ポイントつき。L-4）。</summary>
        Mission,

        /// <summary>結果の画面を出さずに決まったランク戦のレート（O-3。Level がレート、Points が増減、Name が理由）。</summary>
        Rank,
    }

    /// <summary>達成・レベルアップ・報酬の知らせ 1 つ（RewardToastHud が出す）。</summary>
    public sealed class RewardNotice
    {
        public RewardNoticeKind Kind;

        /// <summary>実績の鍵（Achievement のとき）。</summary>
        public string Key = string.Empty;

        /// <summary>実績の名前・熟練度の二つ名。</summary>
        public string NameEn = string.Empty;
        public string NameJa = string.Empty;

        /// <summary>もらった物の鍵（"title.〜" か "pattern.〜"。なければ空）。</summary>
        public string Reward = string.Empty;

        /// <summary>熟練度のキャラクター（CharacterConfigAsset の名前）と、表示の名前（分からなければ空）。</summary>
        public string Character = string.Empty;
        public string CharacterName = string.Empty;

        /// <summary>熟練度のレベル（MasteryLevel・MasteryReward のとき）。ミッションのときは目標。</summary>
        public int Level;

        /// <summary>もらったポイント（Mission のとき）。</summary>
        public int Points;
    }

    /// <summary>
    /// 実績（L-1）・熟練度（L-3）の報酬を渡す（docs/23 6.27）。どれも戦績などから計算した結果を、プロフィールの「達成した実績」と「持ち物」
    /// （PlayerProfile.Owned）に書くだけ。何度呼んでも同じ物を 2 回渡さない（達成済み・持っている物は飛ばす）。前の版で遊んだ戦績でも、
    /// 次に呼んだときに達成になる。試合の結果には一切関わらない。
    /// </summary>
    public static class ProfileRewards
    {
        /// <summary>
        /// 達成した実績と熟練度の報酬を確かめて渡す。新しく渡した物の知らせを返す（熟練度の報酬 → 実績の順）。
        /// </summary>
        public static List<RewardNotice> Refresh(PlayerProfile profile, bool tutorialDone, DateTime utcNow)
        {
            var notices = new List<RewardNotice>();
            if (profile == null)
            {
                return notices;
            }
            GrantMastery(profile, notices);
            foreach (AchievementDef def in Achievements.All)
            {
                if (profile.HasAchievement(def.Key) || Achievements.Progress(def, profile, tutorialDone) < def.Goal)
                {
                    continue;
                }
                profile.Unlock(def.Key, utcNow);
                if (!string.IsNullOrEmpty(def.Reward))
                {
                    profile.Grant(def.Reward);
                }
                notices.Add(new RewardNotice
                {
                    Kind = RewardNoticeKind.Achievement,
                    Key = def.Key,
                    NameEn = def.NameEn,
                    NameJa = def.NameJa,
                    Reward = def.Reward ?? string.Empty,
                });
            }
            return notices;
        }

        /// <summary>
        /// 1 試合を戦績に足して（CareerRecord.Record）、熟練度のレベルアップと報酬・実績を確かめる。足せなかった試合（値がおかしい）は
        /// 何もせず、Recorded が false。characterName はキャラクターの表示の名前（知らせに出す）。
        /// </summary>
        public static MatchRewards RecordMatch(PlayerProfile profile, MatchSummary summary, bool tutorialDone, DateTime utcNow,
            string characterName = "")
        {
            var result = new MatchRewards();
            if (profile == null || summary == null)
            {
                return result;
            }
            CareerRecord career = profile.Career ?? (profile.Career = new CareerRecord());
            int before = LevelOf(career, summary.Character);
            result.Recorded = career.Record(summary);
            if (!result.Recorded)
            {
                return result;
            }
            int after = LevelOf(career, summary.Character);
            result.LevelBefore = before;
            result.LevelAfter = after;
            if (after > before)
            {
                Mastery.TryEpithet(summary.Character, out Mastery.Epithet epithet);
                result.Notices.Add(new RewardNotice
                {
                    Kind = RewardNoticeKind.MasteryLevel,
                    NameEn = epithet.En ?? string.Empty,
                    NameJa = epithet.Ja ?? string.Empty,
                    Character = summary.Character,
                    CharacterName = characterName ?? string.Empty,
                    Level = after,
                });
            }
            List<RewardNotice> rewards = Refresh(profile, tutorialDone, utcNow);
            foreach (RewardNotice notice in rewards)
            {
                if (notice.Kind == RewardNoticeKind.MasteryReward && notice.Character == summary.Character)
                {
                    notice.CharacterName = characterName ?? string.Empty;
                }
            }
            // 日替わりのミッション（L-4）: 戦績に足した試合だけを数える。日の変わり目はこの PC の時計。ポイントは買い物に使うので、
            // 知らせが多くてもまとめられないように、レベルアップの次（実績より前）に並べる。
            List<RewardNotice> missions = DailyMissions.RecordMatch(profile, summary, utcNow.ToLocalTime(), CharacterNameOf(summary, characterName));
            result.Notices.AddRange(missions);
            result.Notices.AddRange(rewards);
            return result;
        }

        private static Func<string, string> CharacterNameOf(MatchSummary summary, string characterName)
        {
            if (string.IsNullOrEmpty(characterName))
            {
                return null;
            }
            return key => string.Equals(key, summary.Character, StringComparison.Ordinal) ? characterName : key;
        }

        /// <summary>キャラクター character の熟練度のレベル（遊んでいなければ 1）。</summary>
        public static int LevelOf(CareerRecord career, string character)
        {
            CharacterCareer played = career?.CharacterOf(character);
            return Mastery.Level(played != null ? Mastery.Xp(played.Totals) : 0L);
        }

        /// <summary>もらった物の表示の名前（称号はそのまま、模様は「模様の名前 PATTERN」）。</summary>
        public static string RewardText(string reward, bool japanese)
        {
            if (string.IsNullOrEmpty(reward))
            {
                return string.Empty;
            }
            if (reward.StartsWith("title.", StringComparison.Ordinal))
            {
                string title = CardCatalog.TitleText(CardCatalog.Title(reward), japanese);
                return japanese ? $"称号「{title}」" : $"TITLE \"{title}\"";
            }
            string pattern = CardCatalog.PatternText(CardCatalog.Pattern(reward), japanese);
            return japanese ? $"札の模様「{pattern}」" : $"CARD PATTERN \"{pattern}\"";
        }

        /// <summary>熟練度の称号の鍵（title.mastery.キャラクター.段）を読む（違う形なら false）。</summary>
        public static bool TryParseMasteryTitle(string key, out string character, out int tier)
        {
            character = string.Empty;
            tier = 0;
            const string prefix = "title.mastery.";
            if (string.IsNullOrEmpty(key) || !key.StartsWith(prefix, StringComparison.Ordinal))
            {
                return false;
            }
            int dot = key.LastIndexOf('.');
            if (dot <= prefix.Length || !int.TryParse(key.Substring(dot + 1), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out tier) || tier < 1 || tier > Mastery.TitleLevels.Length)
            {
                tier = 0;
                return false;
            }
            character = key.Substring(prefix.Length, dot - prefix.Length);
            return true;
        }

        /// <summary>
        /// 称号・模様 key の手に入れ方（実績の名前と条件、熟練度のレベル）。characterName はキャラクターの鍵から表示の名前を作る（null なら鍵の
        /// まま）。手に入れ方がない物（称号なし・無地）は「いつでも使える」。
        /// </summary>
        public static string SourceText(string key, bool japanese, Func<string, string> characterName = null)
        {
            if (string.IsNullOrEmpty(key) || key == CardCatalog.PlainPattern)
            {
                return japanese ? "いつでも使えます。" : "Always available.";
            }
            foreach (AchievementDef def in Achievements.All)
            {
                if (string.Equals(def.Reward, key, StringComparison.Ordinal))
                {
                    return japanese ? $"実績「{def.NameJa}」: {def.DescJa}" : $"Achievement \"{def.NameEn}\": {def.DescEn}";
                }
            }
            if (ShopCatalog.TryPrice(key, out _, out int price))
            {
                return japanese ? $"ショップで {price:N0} P と交換できます（NETWORK → MISSIONS & SHOP）。"
                    : $"Buy it in the shop for {price:N0} P (NETWORK → MISSIONS & SHOP).";
            }
            string character = null;
            int level = 0;
            if (TryParseMasteryTitle(key, out string titled, out int tier))
            {
                character = titled;
                level = Mastery.TitleLevels[tier - 1];
            }
            else if (key.StartsWith("pattern.mastery.", StringComparison.Ordinal))
            {
                character = key.Substring("pattern.mastery.".Length);
                level = Mastery.PatternLevel;
            }
            if (character != null)
            {
                string name = characterName != null ? characterName(character) : character;
                return japanese ? $"{name} の熟練度を Lv{level} にする。" : $"Reach mastery level {level} with {name}.";
            }
            return japanese ? "手に入れ方は今後追加します。" : "Coming later.";
        }

        // 熟練度の報酬: レベル 2 で模様、5・10・15・20 で称号。
        private static void GrantMastery(PlayerProfile profile, List<RewardNotice> notices)
        {
            if (profile.Career?.Characters == null)
            {
                return;
            }
            foreach (CharacterCareer character in profile.Career.Characters)
            {
                if (character == null || character.Totals == null || character.Totals.Matches <= 0
                    || !Mastery.TryEpithet(character.Character, out Mastery.Epithet epithet))
                {
                    continue;
                }
                int level = Mastery.Level(Mastery.Xp(character.Totals));
                if (level >= Mastery.PatternLevel)
                {
                    GrantMasteryReward(profile, notices, epithet, Mastery.PatternKey(epithet.Character), Mastery.PatternLevel);
                }
                for (int tier = 1; tier <= Mastery.TitleLevels.Length; tier++)
                {
                    int needed = Mastery.TitleLevels[tier - 1];
                    if (level >= needed)
                    {
                        GrantMasteryReward(profile, notices, epithet, Mastery.TitleKey(epithet.Character, tier), needed);
                    }
                }
            }
        }

        private static void GrantMasteryReward(PlayerProfile profile, List<RewardNotice> notices, Mastery.Epithet epithet, string key, int level)
        {
            if (!profile.Grant(key))
            {
                return;
            }
            notices.Add(new RewardNotice
            {
                Kind = RewardNoticeKind.MasteryReward,
                NameEn = epithet.En,
                NameJa = epithet.Ja,
                Reward = key,
                Character = epithet.Character,
                Level = level,
            });
        }
    }

    /// <summary>ProfileRewards.RecordMatch の結果。</summary>
    public sealed class MatchRewards
    {
        /// <summary>戦績に足した。</summary>
        public bool Recorded;

        /// <summary>試合の前と後の、使ったキャラクターの熟練度のレベル。</summary>
        public int LevelBefore;
        public int LevelAfter;

        /// <summary>知らせ（レベルアップ → 熟練度の報酬 → 実績の順）。</summary>
        public readonly List<RewardNotice> Notices = new List<RewardNotice>();
    }
}
