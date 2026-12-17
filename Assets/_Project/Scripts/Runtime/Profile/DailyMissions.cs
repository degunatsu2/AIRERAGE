using System;
using System.Collections.Generic;
using System.Globalization;

namespace Airerage.Runtime.Profile
{
    /// <summary>日替わりのミッションの難しさ（L-4。易・中・難を 1 つずつ。Apex Legends の日替わりと同じ組み合わせ）。</summary>
    public enum MissionTier
    {
        Easy = 0,
        Medium = 1,
        Hard = 2,
    }

    /// <summary>ミッションが数える値（1 試合のまとめ MatchSummary から。Best〜 は 1 試合の中のいちばん良い値で、足し合わせない）。</summary>
    public enum MissionStat
    {
        Matches,
        Wins,
        Knockouts,
        Damage,
        CoinsBanked,
        Wires,
        Guards,
        JustGuards,
        Fatals,
        TopTwo,
        CharacterMatches,
        NetworkMatches,
        BestCombo,
        BestKnockouts,
        BestBanked,
        TopSpeedCm,
        AirSeconds,
        TimeAttackClears,
    }

    /// <summary>ミッションの種類 1 つ（L-4）。名前の {0} に目標、{1} にキャラクターの名前が入る。</summary>
    public sealed class MissionDef
    {
        public readonly string Key;
        public readonly MissionTier Tier;
        public readonly MissionStat Stat;
        public readonly int Goal;
        public readonly string En;
        public readonly string Ja;

        public MissionDef(string key, MissionTier tier, MissionStat stat, int goal, string en, string ja)
        {
            Key = key;
            Tier = tier;
            Stat = stat;
            Goal = goal;
            En = en;
            Ja = ja;
        }

        /// <summary>キャラクターを指定するミッション（引き直しで変えられる）。</summary>
        public bool NeedsCharacter => Stat == MissionStat.CharacterMatches;

        /// <summary>1 試合の中のいちばん良い値で数える（足し合わせない）。</summary>
        public bool IsBest => Stat == MissionStat.BestCombo || Stat == MissionStat.BestKnockouts || Stat == MissionStat.BestBanked
            || Stat == MissionStat.TopSpeedCm || Stat == MissionStat.AirSeconds;
    }

    /// <summary>プロフィールに保存する、出ているミッション 1 つ（L-4）。進み具合はここに足していく（出た後の試合だけを数える）。</summary>
    [Serializable]
    public sealed class MissionSlot
    {
        /// <summary>ミッションの鍵（DailyMissions.Find）。</summary>
        public string Key = string.Empty;

        /// <summary>キャラクターを指定するミッションのキャラクター（CharacterConfigAsset の名前）。</summary>
        public string Character = string.Empty;

        /// <summary>進み具合（目標で止める）。</summary>
        public int Progress;

        /// <summary>達成して報酬を渡した（次の日に入れ替わる）。</summary>
        public bool Done;

        /// <summary>出した日（DailyMissions.DayOf。表示だけ）。</summary>
        public string Day = string.Empty;
    }

    /// <summary>
    /// 日替わりのミッション（L-4。docs/23 6.28）。
    /// - いつも 3 つ（易・中・難）。1 日の変わり目はこの PC の時計の朝 4 時【仮】。
    /// - 達成した枠だけが次の日に新しいミッションに替わる。やり残した物は次の日も残る（遊ばない日があっても損をしない）。
    /// - 1 日に 1 回、達成していない 1 つを引き直せる。
    /// - 進み具合は出た後に遊んだ試合（戦績に足した試合）とタイムアタックのクリアだけを数え、達成したらすぐポイントを渡す（同じ物を 2 回渡さない）。
    /// どのミッションが出るかは、日・枠・引き直した回数・プロフィールを作った日時から決まる（同じ日に開き直しても同じ）。試合の結果には関わらない。
    /// </summary>
    public static class DailyMissions
    {
        /// <summary>出ているミッションの数。</summary>
        public const int SlotCount = 3;

        /// <summary>1 日の変わり目（ローカルの時刻の時。【仮】）。</summary>
        public const int DayStartHour = 4;

        /// <summary>難しさごとのポイント（【仮】）。</summary>
        public static readonly int[] PointsByTier = { 100, 200, 300 };

        private static readonly List<MissionDef> Defs = Build();

        public static IReadOnlyList<MissionDef> All => Defs;

        public static MissionDef Find(string key)
        {
            return string.IsNullOrEmpty(key) ? null : Defs.Find(d => string.Equals(d.Key, key, StringComparison.Ordinal));
        }

        public static int PointsOf(MissionTier tier)
        {
            return PointsByTier[(int)tier];
        }

        /// <summary>ローカルの時刻 localNow の「日」（朝 4 時で変わる。yyyy-MM-dd）。</summary>
        public static string DayOf(DateTime localNow)
        {
            return localNow.AddHours(-DayStartHour).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>次の日の変わり目までの時間（表示用）。</summary>
        public static TimeSpan UntilNextDay(DateTime localNow)
        {
            DateTime shifted = localNow.AddHours(-DayStartHour);
            DateTime next = shifted.Date.AddDays(1).AddHours(DayStartHour);
            return next - localNow;
        }

        /// <summary>
        /// 今日のミッションにする: 枠がなければ作り、日が変わっていれば達成した枠を新しいミッションにする。変えたら true（保存する）。
        /// </summary>
        public static bool Refresh(PlayerProfile profile, DateTime localNow)
        {
            if (profile == null)
            {
                return false;
            }
            string today = DayOf(localNow);
            List<MissionSlot> slots = profile.Missions ?? (profile.Missions = new List<MissionSlot>());
            bool changed = false;
            while (slots.Count > SlotCount)
            {
                slots.RemoveAt(slots.Count - 1);
                changed = true;
            }
            bool newDay = !string.Equals(profile.MissionDay, today, StringComparison.Ordinal);
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (slot >= slots.Count)
                {
                    slots.Add(null);
                }
                MissionSlot current = slots[slot];
                bool broken = current == null || Find(current.Key) == null || (int)Find(current.Key).Tier != slot;
                if (broken || (newDay && current.Done))
                {
                    slots[slot] = Pick(profile, today, slot, 0, current?.Key);
                    changed = true;
                }
            }
            if (newDay)
            {
                profile.MissionDay = today;
                changed = true;
            }
            return changed;
        }

        /// <summary>今日まだ引き直していなければ、枠 slot（達成していない物）を別のミッションにする。</summary>
        public static bool TryReroll(PlayerProfile profile, int slot, DateTime localNow)
        {
            if (!CanReroll(profile, slot, localNow))
            {
                return false;
            }
            string today = DayOf(localNow);
            profile.RerollDay = today;
            profile.Rerolls++;
            profile.Missions[slot] = Pick(profile, today, slot, profile.Rerolls, profile.Missions[slot].Key);
            return true;
        }

        public static bool CanReroll(PlayerProfile profile, int slot, DateTime localNow)
        {
            return profile != null && profile.Missions != null && slot >= 0 && slot < profile.Missions.Count && profile.Missions[slot] != null
                && !profile.Missions[slot].Done && !string.Equals(profile.RerollDay, DayOf(localNow), StringComparison.Ordinal);
        }

        /// <summary>
        /// 1 試合を数える（戦績に足した試合だけ）。達成したミッションのポイントを渡し、知らせを返す。characterName はキャラクターの鍵から
        /// 表示の名前を作る（知らせの文に入れる。null なら鍵のまま）。
        /// </summary>
        public static List<RewardNotice> RecordMatch(PlayerProfile profile, MatchSummary summary, DateTime localNow,
            Func<string, string> characterName = null)
        {
            var notices = new List<RewardNotice>();
            if (profile == null || summary == null)
            {
                return notices;
            }
            Refresh(profile, localNow);
            foreach (MissionSlot slot in profile.Missions)
            {
                MissionDef def = slot != null ? Find(slot.Key) : null;
                if (def == null || slot.Done)
                {
                    continue;
                }
                int value = ValueOf(def, slot, summary);
                Advance(profile, slot, def, value, notices, characterName);
            }
            return notices;
        }

        /// <summary>タイムアタックでコインを全部集めた（クリア）。</summary>
        public static List<RewardNotice> RecordTimeAttackClear(PlayerProfile profile, DateTime localNow)
        {
            var notices = new List<RewardNotice>();
            if (profile == null)
            {
                return notices;
            }
            Refresh(profile, localNow);
            foreach (MissionSlot slot in profile.Missions)
            {
                MissionDef def = slot != null ? Find(slot.Key) : null;
                if (def != null && !slot.Done && def.Stat == MissionStat.TimeAttackClears)
                {
                    Advance(profile, slot, def, 1, notices, null);
                }
            }
            return notices;
        }

        private static void Advance(PlayerProfile profile, MissionSlot slot, MissionDef def, int value, List<RewardNotice> notices,
            Func<string, string> characterName)
        {
            if (value <= 0)
            {
                return;
            }
            int progress = def.IsBest ? Math.Max(slot.Progress, value) : slot.Progress + Math.Min(value, def.Goal);
            slot.Progress = Math.Min(progress, def.Goal);
            if (slot.Progress < def.Goal)
            {
                return;
            }
            slot.Done = true;
            int points = PointsOf(def.Tier);
            profile.AddPoints(points);
            notices.Add(new RewardNotice
            {
                Kind = RewardNoticeKind.Mission,
                Key = def.Key,
                NameEn = TextOf(def, slot, false, characterName),
                NameJa = TextOf(def, slot, true, characterName),
                Character = slot.Character ?? string.Empty,
                Level = def.Goal,
                Points = points,
            });
        }

        /// <summary>1 試合でミッション def が進む値。</summary>
        public static int ValueOf(MissionDef def, MissionSlot slot, MatchSummary s)
        {
            switch (def.Stat)
            {
                case MissionStat.Matches: return 1;
                case MissionStat.Wins: return s.Won ? 1 : 0;
                case MissionStat.Knockouts: return s.Knockouts;
                case MissionStat.Damage: return s.Damage;
                case MissionStat.CoinsBanked: return s.CoinsBanked;
                case MissionStat.Wires: return s.Wires;
                case MissionStat.Guards: return s.Guards;
                case MissionStat.JustGuards: return s.JustGuards;
                case MissionStat.Fatals: return s.Fatals;
                case MissionStat.TopTwo: return s.Place >= 1 && s.Place <= 2 && s.Players >= 3 ? 1 : 0;
                case MissionStat.CharacterMatches:
                    return string.Equals(s.Character, slot.Character, StringComparison.Ordinal) ? 1 : 0;
                case MissionStat.NetworkMatches: return s.Mode == (int)CareerMode.Network ? 1 : 0;
                case MissionStat.BestCombo: return s.MaxCombo;
                case MissionStat.BestKnockouts: return s.Knockouts;
                case MissionStat.BestBanked: return s.CoinsBanked;
                case MissionStat.TopSpeedCm: return s.TopSpeedCm;
                case MissionStat.AirSeconds: return s.LongestAirTicks / 60;
                default: return 0;
            }
        }

        /// <summary>ミッションの文（目標とキャラクターの名前を入れる）。characterName はキャラクターの表示の名前（なければ鍵のまま）。</summary>
        public static string TextOf(MissionDef def, MissionSlot slot, bool japanese, Func<string, string> characterName = null)
        {
            if (def == null)
            {
                return string.Empty;
            }
            string character = slot != null && !string.IsNullOrEmpty(slot.Character)
                ? (characterName != null ? characterName(slot.Character) : slot.Character)
                : string.Empty;
            string goal = def.Stat == MissionStat.TopSpeedCm
                ? (def.Goal / 100).ToString(CultureInfo.InvariantCulture)
                : def.Goal.ToString(CultureInfo.InvariantCulture);
            return string.Format(CultureInfo.InvariantCulture, japanese ? def.Ja : def.En, goal, character);
        }

        /// <summary>進み具合の文（"2 / 5"。速さは m/s）。</summary>
        public static string ProgressText(MissionDef def, MissionSlot slot)
        {
            if (def == null || slot == null)
            {
                return string.Empty;
            }
            if (def.Stat == MissionStat.TopSpeedCm)
            {
                return $"{slot.Progress / 100} / {def.Goal / 100} m/s";
            }
            return $"{slot.Progress} / {def.Goal}";
        }

        // 枠 slot（= 難しさ）のミッションを選ぶ。前のミッション previous とは違う物にする。
        private static MissionSlot Pick(PlayerProfile profile, string day, int slot, int salt, string previous)
        {
            var choices = Defs.FindAll(d => (int)d.Tier == slot && !string.Equals(d.Key, previous, StringComparison.Ordinal));
            if (choices.Count == 0)
            {
                choices = Defs.FindAll(d => (int)d.Tier == slot);
            }
            var random = new Random(Seed(day, slot, salt, profile.Created));
            MissionDef def = choices[random.Next(choices.Count)];
            string character = string.Empty;
            if (def.NeedsCharacter)
            {
                character = Mastery.Epithets[random.Next(Mastery.Epithets.Length)].Character;
            }
            return new MissionSlot { Key = def.Key, Character = character, Day = day };
        }

        // 決まった種（どの PC・どの実行でも同じ。string.GetHashCode は実行ごとに変わるので使わない）。
        private static int Seed(string day, int slot, int salt, string created)
        {
            unchecked
            {
                uint hash = 2166136261;
                string text = day + "|" + slot.ToString(CultureInfo.InvariantCulture) + "|" + salt.ToString(CultureInfo.InvariantCulture) + "|" + (created ?? string.Empty);
                foreach (char c in text)
                {
                    hash = (hash ^ c) * 16777619;
                }
                return (int)(hash & 0x7FFFFFFF);
            }
        }

        private static List<MissionDef> Build()
        {
            return new List<MissionDef>
            {
                // 易: 1〜2 試合で届く。
                new MissionDef("easy.play2", MissionTier.Easy, MissionStat.Matches, 2, "Finish {0} matches.", "試合を {0} 回遊ぶ。"),
                new MissionDef("easy.ko3", MissionTier.Easy, MissionStat.Knockouts, 3, "Knock out {0} opponents.", "相手を {0} 回撃破する。"),
                new MissionDef("easy.bank150", MissionTier.Easy, MissionStat.CoinsBanked, 150, "Bank {0} coins.", "コインを {0} 枚確定する。"),
                new MissionDef("easy.wire60", MissionTier.Easy, MissionStat.Wires, 60, "Attach your wire {0} times.", "ワイヤーを {0} 回つなぐ。"),
                new MissionDef("easy.guard10", MissionTier.Easy, MissionStat.Guards, 10, "Block {0} attacks.", "攻撃を {0} 回ガードする。"),
                new MissionDef("easy.damage250", MissionTier.Easy, MissionStat.Damage, 250, "Deal {0} damage.", "威力を合わせて {0} 与える。"),
                // 中: 数試合。
                new MissionDef("mid.win1", MissionTier.Medium, MissionStat.Wins, 1, "Win {0} match.", "試合に {0} 回勝つ。"),
                new MissionDef("mid.ko8", MissionTier.Medium, MissionStat.Knockouts, 8, "Knock out {0} opponents.", "相手を {0} 回撃破する。"),
                new MissionDef("mid.damage600", MissionTier.Medium, MissionStat.Damage, 600, "Deal {0} damage.", "威力を合わせて {0} 与える。"),
                new MissionDef("mid.bank400", MissionTier.Medium, MissionStat.CoinsBanked, 400, "Bank {0} coins.", "コインを {0} 枚確定する。"),
                new MissionDef("mid.combo5", MissionTier.Medium, MissionStat.BestCombo, 5, "Land a {0}-hit combo.", "{0} ヒットのコンボを決める。"),
                new MissionDef("mid.char2", MissionTier.Medium, MissionStat.CharacterMatches, 2, "Finish {0} matches as {1}.", "{1} で試合を {0} 回遊ぶ。"),
                new MissionDef("mid.top2", MissionTier.Medium, MissionStat.TopTwo, 2, "Finish 1st or 2nd {0} times (3+ players).",
                    "3 人以上の試合で 2 位以内に {0} 回入る。"),
                new MissionDef("mid.just5", MissionTier.Medium, MissionStat.JustGuards, 5, "Just-guard {0} attacks.", "ジャストガードを {0} 回決める。"),
                // 難: 1 試合の中の目標や、少し技術の要る物。
                new MissionDef("hard.win2", MissionTier.Hard, MissionStat.Wins, 2, "Win {0} matches.", "試合に {0} 回勝つ。"),
                new MissionDef("hard.ko3match", MissionTier.Hard, MissionStat.BestKnockouts, 3, "Knock out {0} opponents in one match.",
                    "1 試合で相手を {0} 回撃破する。"),
                new MissionDef("hard.fatal3", MissionTier.Hard, MissionStat.Fatals, 3, "Land {0} FATAL hits.", "FATAL を {0} 回当てる。"),
                new MissionDef("hard.speed30", MissionTier.Hard, MissionStat.TopSpeedCm, 3000, "Reach {0} m/s on your own.", "自分の力で {0} m/s を出す。"),
                new MissionDef("hard.air15", MissionTier.Hard, MissionStat.AirSeconds, 15, "Stay off the ground for {0} seconds in a row.",
                    "{0} 秒続けて地面に足をつけない。"),
                new MissionDef("hard.bank200match", MissionTier.Hard, MissionStat.BestBanked, 200, "Bank {0} coins in one match.",
                    "1 試合で {0} 枚確定する。"),
                new MissionDef("hard.timeattack", MissionTier.Hard, MissionStat.TimeAttackClears, 1, "Clear Time Attack {0} time.",
                    "タイムアタックを {0} 回クリアする。"),
                new MissionDef("hard.combo8", MissionTier.Hard, MissionStat.BestCombo, 8, "Land an {0}-hit combo.", "{0} ヒットのコンボを決める。"),
            };
        }
    }
}
