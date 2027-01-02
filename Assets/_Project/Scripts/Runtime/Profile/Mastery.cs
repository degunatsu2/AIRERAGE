using System;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// キャラクターの熟練度（L-3。docs/23 T10-27）: キャラクターごとの戦績（CharacterCareer の合計）から経験値を出し、レベル（1〜MaxLevel）に
    /// する。保存する値はなく、戦績から毎回計算する（前の版で遊んだ試合も数える・二重に足さない）。
    /// 手本: Overwatch 2 のヒーローの進み具合（遊ぶと上がり、決まったレベルで称号と名前の札）、Apex の武器の熟練度（一生消えない・
    /// 決まったレベルごとに報酬）。勝ちだけでなく、遊んだこと・撃破・威力・確定したコインでも上がる（負けても進む）。
    /// - レベル 2 でそのキャラクターの札の模様、5・10・15・20 で 4 段階の称号。
    /// - 色違い（V-14）はここに足す（T10-28）。
    /// </summary>
    public static class Mastery
    {
        /// <summary>いちばん上のレベル【仮】。</summary>
        public const int MaxLevel = 20;

        /// <summary>札の模様をもらうレベル。</summary>
        public const int PatternLevel = 2;

        /// <summary>称号をもらうレベル（段階 1〜4）。</summary>
        public static readonly int[] TitleLevels = { 5, 10, 15, 20 };

        // 経験値【仮】: 1 試合 100、勝ち +150、撃破 1 つ 25、与えた威力 4 ごとに 1、確定したコイン 4 枚ごとに 1。
        public const int XpPerMatch = 100;
        public const int XpPerWin = 150;
        public const int XpPerKnockout = 25;
        public const int DamagePerXp = 4;
        public const int BankedPerXp = 4;

        // 次のレベルまでに要る経験値【仮】: レベル 1 → 2 が 500、1 つ上がるごとに 100 ずつ増える（20 まで約 26600。80 試合ほど）。
        public const int FirstLevelXp = 500;
        public const int LevelXpStep = 100;

        /// <summary>キャラクターの二つ名（熟練度の称号のもと）。キャラクターの鍵は CharacterConfigAsset の名前。</summary>
        public readonly struct Epithet
        {
            public readonly string Character;
            public readonly string En;
            public readonly string Ja;

            public Epithet(string character, string en, string ja)
            {
                Character = character;
                En = en;
                Ja = ja;
            }
        }

        public static readonly Epithet[] Epithets =
        {
            new Epithet("DefaultCharacter", "WIRE ACE", "ワイヤーの申し子"),
            new Epithet("RiskTaker", "HIGH ROLLER", "大勝負師"),
            new Epithet("StormRunner", "GALE", "疾風"),
            new Epithet("SpaceTraveler", "STARWALKER", "星渡り"),
            new Epithet("PastryChef", "CONFECTIONER", "菓子職人"),
            new Epithet("Solderer", "LIVE WIRE", "雷光"),
            new Epithet("Thief", "PHANTOM", "怪盗"),
            new Epithet("Juggernaut", "IRONCLAD", "鋼鉄の巨砲"),
        };

        /// <summary>戦績の合計からの経験値。</summary>
        public static long Xp(CareerTotals totals)
        {
            if (totals == null)
            {
                return 0L;
            }
            return (long)Math.Max(0, totals.Matches) * XpPerMatch + (long)Math.Max(0, totals.Wins) * XpPerWin
                + (long)Math.Max(0, totals.Knockouts) * XpPerKnockout + Math.Max(0L, totals.Damage) / DamagePerXp
                + Math.Max(0L, totals.CoinsBanked) / BankedPerXp;
        }

        /// <summary>レベル level になるのに要る経験値の合計（レベル 1 は 0）。</summary>
        public static long XpToReach(int level)
        {
            int n = Math.Max(0, Math.Min(level, MaxLevel) - 1);
            return (long)FirstLevelXp * n + (long)LevelXpStep * n * (n - 1) / 2;
        }

        /// <summary>経験値 xp のレベル（1〜MaxLevel）。</summary>
        public static int Level(long xp)
        {
            int level = 1;
            while (level < MaxLevel && xp >= XpToReach(level + 1))
            {
                level++;
            }
            return level;
        }

        /// <summary>今のレベルの中で進んだ経験値と、次のレベルまでの幅（いちばん上なら幅は 0）。</summary>
        public static void Progress(long xp, out int level, out long into, out long span)
        {
            level = Level(xp);
            if (level >= MaxLevel)
            {
                into = 0L;
                span = 0L;
                return;
            }
            long start = XpToReach(level);
            into = xp - start;
            span = XpToReach(level + 1) - start;
        }

        /// <summary>キャラクター character の二つ名（なければ false）。</summary>
        public static bool TryEpithet(string character, out Epithet epithet)
        {
            foreach (Epithet e in Epithets)
            {
                if (string.Equals(e.Character, character, StringComparison.Ordinal))
                {
                    epithet = e;
                    return true;
                }
            }
            epithet = default;
            return false;
        }

        public static string TitleKey(string character, int tier)
        {
            return $"title.mastery.{character}.{tier}";
        }

        public static string PatternKey(string character)
        {
            return $"pattern.mastery.{character}";
        }

        /// <summary>段階 tier（1〜4）の称号（英語）。</summary>
        public static string TierEnglish(int tier, string epithet)
        {
            switch (tier)
            {
                case 2:
                    return "ELITE " + epithet;
                case 3:
                    return "VETERAN " + epithet;
                case 4:
                    return "LEGENDARY " + epithet;
                default:
                    return epithet;
            }
        }

        /// <summary>段階 tier（1〜4）の称号（日本語）。</summary>
        public static string TierJapanese(int tier, string epithet)
        {
            switch (tier)
            {
                case 2:
                    return "精鋭の" + epithet;
                case 3:
                    return "歴戦の" + epithet;
                case 4:
                    return "伝説の" + epithet;
                default:
                    return epithet;
            }
        }
    }
}
