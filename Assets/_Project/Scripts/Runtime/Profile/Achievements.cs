using System;
using System.Collections.Generic;

namespace Airerage.Runtime.Profile
{
    /// <summary>実績（L-1）が数える値の種類。どれも戦績（CareerRecord）・タイムアタックの記録・チュートリアル・熟練度から出す（docs/23 6.27）。</summary>
    public enum AchievementStat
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
        BestCombo,
        TopSpeedCm,
        LongestAirTicks,
        MostKnockouts,
        MostBanked,
        FlawlessWins,
        TeamWins,
        MissionWins,
        CpuWins,
        NetworkMatches,
        CharactersPlayed,
        StagesPlayed,
        MvpAwards,
        TimeAttackStages,
        Tutorial,
        BestMastery,
    }

    /// <summary>実績の分類（PROFILE の一覧の並びと色）。</summary>
    public enum AchievementGroup
    {
        Play,
        Victory,
        Combat,
        Movement,
        Coins,
        Explore,
    }

    /// <summary>実績 1 つ（L-1）。名前・説明・数える値・目標・報酬（称号か札の模様の鍵）。</summary>
    public sealed class AchievementDef
    {
        public readonly string Key;
        public readonly AchievementGroup Group;
        public readonly string NameEn;
        public readonly string NameJa;
        public readonly string DescEn;
        public readonly string DescJa;
        public readonly AchievementStat Stat;
        public readonly long Goal;

        /// <summary>報酬（"title.〜" か "pattern.〜"。PlayerProfile.Owned に入る）。</summary>
        public readonly string Reward;

        public AchievementDef(string key, AchievementGroup group, string nameEn, string nameJa, string descEn, string descJa, AchievementStat stat,
            long goal, string reward)
        {
            Key = key;
            Group = group;
            NameEn = nameEn;
            NameJa = nameJa;
            DescEn = descEn;
            DescJa = descJa;
            Stat = stat;
            Goal = goal;
            Reward = reward;
        }
    }

    /// <summary>達成した実績（PlayerProfile.Achievements）。</summary>
    [Serializable]
    public sealed class AchievementUnlock
    {
        public string Key = string.Empty;

        /// <summary>達成した日時（UTC、ISO 8601）。</summary>
        public string Date = string.Empty;

        /// <summary>PROFILE で見たか（見るまで NEW の印）。</summary>
        public bool Seen;
    }

    /// <summary>
    /// 実績の一覧と、進み具合の計算（L-1。docs/23 6.27）。進み具合は保存せず、戦績などから毎回計算する（前の版で遊んだ試合も数える・
    /// 二重に数えない）。保存するのは達成した実績（いつ・見たか）だけ。
    /// 手本: 実績の設計の記事（数を重ねて少しずつ進む「計測型」を中心に、進み具合を見せる・隠さない・下手なことをさせる実績を作らない）、
    /// Xbox の実績と称号、Overwatch 2 の称号と名前の札、Valorant のプレイヤーカード・称号、Fall Guys の名前の札とニックネーム。
    /// 報酬は見た目だけ（称号・札の模様）。試合の強さには一切関わらない。
    /// </summary>
    public static class Achievements
    {
        private const int TicksPerSecond = 60;

        private static readonly AchievementDef[] List =
        {
            // 遊ぶ。
            Def("first_flight", AchievementGroup.Play, "FIRST FLIGHT", "初めての空", "Play 1 match", "試合を1回プレイする",
                AchievementStat.Matches, 1, "title.rookie"),
            Def("warmed_up", AchievementGroup.Play, "WARMED UP", "肩慣らし", "Play 10 matches", "試合を10回プレイする",
                AchievementStat.Matches, 10, "pattern.stripes"),
            Def("regular", AchievementGroup.Play, "REGULAR", "常連", "Play 25 matches", "試合を25回プレイする",
                AchievementStat.Matches, 25, "pattern.chevrons"),
            Def("veteran", AchievementGroup.Play, "VETERAN", "古参", "Play 100 matches", "試合を100回プレイする",
                AchievementStat.Matches, 100, "title.veteran"),
            // 勝つ。
            Def("first_win", AchievementGroup.Victory, "FIRST VICTORY", "初勝利", "Win 1 match", "試合に1回勝利する",
                AchievementStat.Wins, 1, "title.winner"),
            Def("champion", AchievementGroup.Victory, "CHAMPION", "チャンピオン", "Win 25 matches", "試合に25回勝利する",
                AchievementStat.Wins, 25, "pattern.rays"),
            Def("conqueror", AchievementGroup.Victory, "CONQUEROR", "覇者", "Win 100 matches", "試合に100回勝利する",
                AchievementStat.Wins, 100, "title.conqueror"),
            Def("untouchable", AchievementGroup.Victory, "UNTOUCHABLE", "無傷の勝利", "Win a match without being knocked out",
                "一度も撃破されずに勝利する", AchievementStat.FlawlessWins, 1, "title.untouchable"),
            Def("team_player", AchievementGroup.Victory, "TEAM PLAYER", "チームの要", "Win 5 team matches", "チーム対戦で5回勝利する",
                AchievementStat.TeamWins, 5, "title.teamplayer"),
            Def("survivor", AchievementGroup.Victory, "LAST ONE STANDING", "最後の1人", "Win 3 Mission Survival matches",
                "ミッションサバイバルで3回勝利する", AchievementStat.MissionWins, 3, "title.survivor"),
            Def("bot_buster", AchievementGroup.Victory, "BOT BUSTER", "CPUキラー", "Win 10 matches against CPUs", "CPU戦で10回勝利する",
                AchievementStat.CpuWins, 10, "title.botbuster"),
            Def("mvp", AchievementGroup.Victory, "MOST VALUABLE", "最優秀選手", "Earn the MVP award 5 times", "MVP を5回獲得する",
                AchievementStat.MvpAwards, 5, "title.mvp"),
            // 戦う。
            Def("ko_artist", AchievementGroup.Combat, "KO ARTIST", "撃破の名手", "Score 50 KOs", "相手を50回撃破する",
                AchievementStat.Knockouts, 50, "pattern.zigzag"),
            Def("destroyer", AchievementGroup.Combat, "DESTROYER", "破壊者", "Score 300 KOs", "相手を300回撃破する",
                AchievementStat.Knockouts, 300, "title.destroyer"),
            Def("hat_trick", AchievementGroup.Combat, "HAT TRICK", "ハットトリック", "Score 3 KOs in one match",
                "1試合で3回撃破する", AchievementStat.MostKnockouts, 3, "title.hattrick"),
            Def("fatal_strike", AchievementGroup.Combat, "FATAL STRIKER", "一撃必殺", "Land 10 FATAL hits", "FATAL を10回当てる",
                AchievementStat.Fatals, 10, "title.finisher"),
            Def("heavy_hitter", AchievementGroup.Combat, "HEAVY HITTER", "強打者", "Deal 5000 damage in total", "合計5000ダメージを与える",
                AchievementStat.Damage, 5000, "pattern.grid"),
            Def("combo_starter", AchievementGroup.Combat, "COMBO STARTER", "コンボ入門", "Land a 5-hit combo", "5ヒットのコンボを決める",
                AchievementStat.BestCombo, 5, "pattern.dots"),
            Def("combo_master", AchievementGroup.Combat, "COMBO MASTER", "コンボの達人", "Land a 12-hit combo", "12ヒットのコンボを決める",
                AchievementStat.BestCombo, 12, "title.combomaster"),
            Def("iron_wall", AchievementGroup.Combat, "IRON WALL", "鉄壁", "Guard 300 attacks", "攻撃を300回ガードする",
                AchievementStat.Guards, 300, "title.ironwall"),
            Def("perfect_timing", AchievementGroup.Combat, "PERFECT TIMING", "見切りの達人", "Land 50 Just Guards",
                "ジャストガードを50回成功させる", AchievementStat.JustGuards, 50, "title.sharpeye"),
            // 飛ぶ。
            Def("speed_star", AchievementGroup.Movement, "SPEED STAR", "スピードスター", "Reach 30 m/s by your own movement", "自分の移動で速度30 m/sに達する",
                AchievementStat.TopSpeedCm, 3000, "title.speedstar"),
            Def("lightspeed", AchievementGroup.Movement, "SOUND BARRIER", "音速の壁", "Reach 38 m/s by your own movement", "自分の移動で速度38 m/sに達する",
                AchievementStat.TopSpeedCm, 3800, "pattern.waves"),
            Def("swinger", AchievementGroup.Movement, "SWINGER", "振り子使い", "Attach your wire 1000 times", "ワイヤーを1000回接続する",
                AchievementStat.Wires, 1000, "pattern.hex"),
            Def("wire_walker", AchievementGroup.Movement, "WIRE WALKER", "ワイヤーウォーカー", "Attach your wire 10000 times",
                "ワイヤーを10000回接続する", AchievementStat.Wires, 10000, "title.wirewalker"),
            Def("sky_dancer", AchievementGroup.Movement, "SKY DANCER", "空の舞い手", "Stay airborne for 20 seconds",
                "着地せずに20秒間過ごす", AchievementStat.LongestAirTicks, 20 * TicksPerSecond, "title.skydancer"),
            Def("skyborn", AchievementGroup.Movement, "SKYBORN", "天空の住人", "Stay airborne for 60 seconds",
                "着地せずに60秒間過ごす", AchievementStat.LongestAirTicks, 60 * TicksPerSecond, "title.skyborn"),
            // コイン。
            Def("saver", AchievementGroup.Coins, "SAVER", "貯金家", "Bank 1000 coins in total", "コインを合計1000枚確定する",
                AchievementStat.CoinsBanked, 1000, "pattern.coins"),
            Def("tycoon", AchievementGroup.Coins, "TYCOON", "大富豪", "Bank 300 coins in one match", "1試合でコインを300枚確定する",
                AchievementStat.MostBanked, 300, "title.tycoon"),
            Def("magnate", AchievementGroup.Coins, "MAGNATE", "財界の大物", "Bank 20000 coins in total", "コインを合計20000枚確定する",
                AchievementStat.CoinsBanked, 20000, "title.magnate"),
            // 広く遊ぶ。
            Def("graduate", AchievementGroup.Explore, "GRADUATE", "卒業", "Complete the tutorial", "チュートリアルを完了する",
                AchievementStat.Tutorial, 1, "pattern.checker"),
            Def("all_rounder", AchievementGroup.Explore, "ALL-ROUNDER", "オールラウンダー", "Play a match with 8 characters",
                "8体のキャラクターで試合をプレイする", AchievementStat.CharactersPlayed, 8, "title.allrounder"),
            Def("globetrotter", AchievementGroup.Explore, "GLOBETROTTER", "世界一周", "Play a match on 10 stages",
                "10種類のステージで試合をプレイする", AchievementStat.StagesPlayed, 10, "pattern.circuit"),
            Def("online_debut", AchievementGroup.Explore, "ONLINE DEBUT", "ネット対戦デビュー", "Play 1 network match",
                "ネットワーク対戦を1回プレイする", AchievementStat.NetworkMatches, 1, "pattern.stars"),
            Def("speedrunner", AchievementGroup.Explore, "SPEEDRUNNER", "タイムアタッカー", "Clear Time Attack on 5 stages",
                "5種類のステージでタイムアタックをクリアする", AchievementStat.TimeAttackStages, 5, "title.speedrunner"),
            Def("devoted", AchievementGroup.Explore, "DEVOTED", "一途", "Reach mastery level 10 with a character",
                "キャラクターの熟練度を Lv10 にする", AchievementStat.BestMastery, 10, "title.devoted"),
            Def("legend", AchievementGroup.Explore, "LEGEND", "レジェンド", "Reach mastery level 20 with a character",
                "キャラクターの熟練度を Lv20 にする", AchievementStat.BestMastery, Mastery.MaxLevel, "title.legend"),
        };

        /// <summary>すべての実績（表示の順）。</summary>
        public static IReadOnlyList<AchievementDef> All => List;

        /// <summary>鍵 key の実績（なければ null）。</summary>
        public static AchievementDef Find(string key)
        {
            foreach (AchievementDef def in List)
            {
                if (string.Equals(def.Key, key, StringComparison.Ordinal))
                {
                    return def;
                }
            }
            return null;
        }

        /// <summary>
        /// 実績 def の今の値（目標と比べる値。目標を超えていてもそのまま）。tutorialDone はチュートリアルを終えたか（PlayerPrefs にあるので、
        /// 呼ぶ側が渡す）。
        /// </summary>
        public static long Progress(AchievementDef def, PlayerProfile profile, bool tutorialDone)
        {
            if (def == null || profile == null)
            {
                return 0L;
            }
            CareerRecord career = profile.Career ?? new CareerRecord();
            CareerTotals all = career.All ?? new CareerTotals();
            switch (def.Stat)
            {
                case AchievementStat.Matches:
                    return all.Matches;
                case AchievementStat.Wins:
                    return all.Wins;
                case AchievementStat.Knockouts:
                    return all.Knockouts;
                case AchievementStat.Damage:
                    return all.Damage;
                case AchievementStat.CoinsBanked:
                    return all.CoinsBanked;
                case AchievementStat.Wires:
                    return all.Wires;
                case AchievementStat.Guards:
                    return all.Guards;
                case AchievementStat.JustGuards:
                    return all.JustGuards;
                case AchievementStat.Fatals:
                    return all.Fatals;
                case AchievementStat.BestCombo:
                    return all.BestCombo;
                case AchievementStat.TopSpeedCm:
                    return all.TopSpeedCm;
                case AchievementStat.LongestAirTicks:
                    return all.LongestAirTicks;
                case AchievementStat.MostKnockouts:
                    return all.MostKnockouts;
                case AchievementStat.MostBanked:
                    return all.MostBanked;
                case AchievementStat.FlawlessWins:
                    return all.FlawlessWins;
                case AchievementStat.TeamWins:
                    return all.TeamWins;
                case AchievementStat.MissionWins:
                    return all.MissionWins;
                case AchievementStat.CpuWins:
                    return career.VsCpu != null ? career.VsCpu.Wins : 0;
                case AchievementStat.NetworkMatches:
                    return career.Network != null ? career.Network.Matches : 0;
                case AchievementStat.CharactersPlayed:
                    return CountPlayed(career);
                case AchievementStat.StagesPlayed:
                    return career.Stages != null ? career.Stages.Count : 0;
                case AchievementStat.MvpAwards:
                    return career.AwardCount((int)Airerage.Core.Match.MatchAward.Mvp);
                case AchievementStat.TimeAttackStages:
                    return CountTimeAttackStages(profile);
                case AchievementStat.Tutorial:
                    return tutorialDone ? 1 : 0;
                case AchievementStat.BestMastery:
                    return BestMasteryLevel(career);
                default:
                    return 0L;
            }
        }

        /// <summary>進み具合の割合（0〜1）。</summary>
        public static float Ratio(AchievementDef def, PlayerProfile profile, bool tutorialDone)
        {
            if (def == null || def.Goal <= 0)
            {
                return 1f;
            }
            long value = Progress(def, profile, tutorialDone);
            return value >= def.Goal ? 1f : Math.Max(0f, (float)value / def.Goal);
        }

        /// <summary>進み具合の表示の文（"37 / 50"。時間は秒、速さは m/s）。</summary>
        public static string ProgressText(AchievementDef def, long value)
        {
            long shown = Math.Min(value, def.Goal);
            switch (def.Stat)
            {
                case AchievementStat.LongestAirTicks:
                    return $"{shown / TicksPerSecond}s / {def.Goal / TicksPerSecond}s";
                case AchievementStat.TopSpeedCm:
                    return $"{shown / 100}.{shown / 10 % 10} / {def.Goal / 100} m/s";
                default:
                    return $"{shown} / {def.Goal}";
            }
        }

        /// <summary>いちばん高いキャラクターの熟練度のレベル（遊んでいなければ 0）。</summary>
        public static int BestMasteryLevel(CareerRecord career)
        {
            int best = 0;
            if (career?.Characters == null)
            {
                return best;
            }
            foreach (CharacterCareer character in career.Characters)
            {
                if (character != null && character.Totals != null && character.Totals.Matches > 0)
                {
                    best = Math.Max(best, Mastery.Level(Mastery.Xp(character.Totals)));
                }
            }
            return best;
        }

        private static int CountPlayed(CareerRecord career)
        {
            int count = 0;
            if (career.Characters != null)
            {
                foreach (CharacterCareer character in career.Characters)
                {
                    if (character != null && character.Totals != null && character.Totals.Matches > 0)
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        private static int CountTimeAttackStages(PlayerProfile profile)
        {
            var stages = new HashSet<string>(StringComparer.Ordinal);
            if (profile.TimeAttack != null)
            {
                foreach (TimeAttackRecord record in profile.TimeAttack)
                {
                    if (record != null && record.Ticks > 0 && !string.IsNullOrEmpty(record.Stage))
                    {
                        stages.Add(record.Stage);
                    }
                }
            }
            return stages.Count;
        }

        private static AchievementDef Def(string key, AchievementGroup group, string nameEn, string nameJa, string descEn, string descJa,
            AchievementStat stat, long goal, string reward)
        {
            return new AchievementDef(key, group, nameEn, nameJa, descEn, descJa, stat, goal, reward);
        }
    }
}
