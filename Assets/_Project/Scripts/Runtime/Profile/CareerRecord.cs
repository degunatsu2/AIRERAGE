using System;
using System.Collections.Generic;

namespace Airerage.Runtime.Profile
{
    /// <summary>戦績を分けて数える試合の種類（U-4。保存するときは数）。</summary>
    public enum CareerMode
    {
        /// <summary>SINGLE の VS CPU（CPU のいる試合）。</summary>
        VsCpu = 0,

        /// <summary>LOCAL（1 台の PC で人どうし）。</summary>
        Local = 1,

        /// <summary>NETWORK（参加コード・LAN）。</summary>
        Network = 2,
    }

    /// <summary>
    /// 自分の戦績（U-4。docs/23_quality_up_plan.md 6.15）: 結果の画面まで進んだ試合を、この PC の自分の分だけ数える（PlayerProfile.Career）。
    /// 手本: スマブラの記録（ファイターごとの使った回数・時間・撃破）、Overwatch の経歴（全体と遊び方ごとの勝率、よく使うヒーローの順）、
    /// Brawlhalla の統計（レジェンドごとの試合・勝ち・与えたダメージ・撃破・落ちた数）。
    /// - 全体・試合の種類ごと（VS CPU・LOCAL・NETWORK）・キャラクターごとの合計と自己最高、キャラクターごとの技を出した回数、最近の 20 試合、
    ///   称号を得た回数。
    /// - 値を変えるのは Record だけ（同じ試合を 2 回数えないのは CareerRecorder が守る）。試合の結果には一切関わらない。
    /// </summary>
    [Serializable]
    public sealed class CareerRecord
    {
        /// <summary>最近の試合を残す数。</summary>
        public const int RecentLimit = 20;

        /// <summary>称号を得た回数の一覧の長さ（MatchAward の数。番号が称号の値）。</summary>
        public const int AwardSlots = 16;

        /// <summary>全体の合計。</summary>
        public CareerTotals All = new CareerTotals();

        /// <summary>VS CPU の合計。</summary>
        public CareerTotals VsCpu = new CareerTotals();

        /// <summary>LOCAL の合計。</summary>
        public CareerTotals Local = new CareerTotals();

        /// <summary>NETWORK の合計。</summary>
        public CareerTotals Network = new CareerTotals();

        /// <summary>キャラクターごと（初めて遊んだ順。表示は試合の数の順に並べ替える）。</summary>
        public List<CharacterCareer> Characters = new List<CharacterCareer>();

        /// <summary>最近の試合（新しい順。RecentLimit まで）。</summary>
        public List<MatchSummary> Recent = new List<MatchSummary>();

        /// <summary>称号を得た回数（番号が MatchAward の値）。</summary>
        public int[] Awards = new int[AwardSlots];

        /// <summary>遊んだステージ（StageDefinition.SceneName。初めて遊んだ順。重なりなし。L-1 の実績）。</summary>
        public List<string> Stages = new List<string>();

        /// <summary>試合の種類 mode の合計。</summary>
        public CareerTotals Of(CareerMode mode)
        {
            switch (mode)
            {
                case CareerMode.VsCpu:
                    return VsCpu;
                case CareerMode.Local:
                    return Local;
                default:
                    return Network;
            }
        }

        /// <summary>キャラクター key の戦績（遊んでいなければ null）。</summary>
        public CharacterCareer CharacterOf(string key)
        {
            return Characters.Find(c => string.Equals(c.Character, key, StringComparison.Ordinal));
        }

        /// <summary>称号 award を得た回数。</summary>
        public int AwardCount(int award)
        {
            return Awards != null && award >= 0 && award < Awards.Length ? Awards[award] : 0;
        }

        /// <summary>
        /// 1 試合を数える。値のおかしい試合（キャラクターが空・順位が 1 未満・種類が分からない）は数えずに false。
        /// </summary>
        public bool Record(MatchSummary match)
        {
            if (match == null || string.IsNullOrEmpty(match.Character) || match.Place < 1 || match.Players < 1
                || match.Mode < 0 || match.Mode > (int)CareerMode.Network)
            {
                return false;
            }
            MatchSummary copy = match.Clone();
            All.Add(copy);
            Of((CareerMode)copy.Mode).Add(copy);
            CharacterCareer character = CharacterOf(copy.Character);
            if (character == null)
            {
                character = new CharacterCareer { Character = copy.Character };
                Characters.Add(character);
            }
            character.Add(copy);
            if (copy.Awards != null)
            {
                foreach (int award in copy.Awards)
                {
                    if (award > 0 && award < Awards.Length)
                    {
                        Awards[award] = Saturating.Add(Awards[award], 1);
                    }
                }
            }
            if (!string.IsNullOrEmpty(copy.Stage) && !Stages.Contains(copy.Stage))
            {
                Stages.Add(copy.Stage);
            }
            Recent.Insert(0, copy);
            if (Recent.Count > RecentLimit)
            {
                Recent.RemoveRange(RecentLimit, Recent.Count - RecentLimit);
            }
            return true;
        }

        /// <summary>読み込んだ値を正す（null の一覧・長さの違う配列・負の値。ファイルを手で書き換えられても壊れないように）。</summary>
        internal void Normalize()
        {
            All = Normalized(All);
            VsCpu = Normalized(VsCpu);
            Local = Normalized(Local);
            Network = Normalized(Network);
            Characters = Characters ?? new List<CharacterCareer>();
            Characters.RemoveAll(c => c == null || string.IsNullOrEmpty(c.Character));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            Characters.RemoveAll(c => !seen.Add(c.Character));
            foreach (CharacterCareer character in Characters)
            {
                character.Normalize();
            }
            Recent = Recent ?? new List<MatchSummary>();
            Recent.RemoveAll(m => m == null || string.IsNullOrEmpty(m.Character));
            if (Recent.Count > RecentLimit)
            {
                Recent.RemoveRange(RecentLimit, Recent.Count - RecentLimit);
            }
            foreach (MatchSummary match in Recent)
            {
                match.Normalize();
            }
            Awards = Saturating.Resize(Awards, AwardSlots);
            Stages = Stages ?? new List<string>();
            var stages = new HashSet<string>(StringComparer.Ordinal);
            Stages.RemoveAll(stage => string.IsNullOrEmpty(stage) || !stages.Add(stage));
            // 前の版のファイル（ステージの一覧がない）: 最近の試合から分かる分だけ足す。
            foreach (MatchSummary match in Recent)
            {
                if (!string.IsNullOrEmpty(match.Stage) && stages.Add(match.Stage))
                {
                    Stages.Add(match.Stage);
                }
            }
        }

        private static CareerTotals Normalized(CareerTotals totals)
        {
            totals = totals ?? new CareerTotals();
            totals.Normalize();
            return totals;
        }
    }

    /// <summary>合計と自己最高（全体・試合の種類・キャラクターの、どれも同じ形）。</summary>
    [Serializable]
    public sealed class CareerTotals
    {
        public int Matches;
        public int Wins;
        public int Knockouts;
        public int Falls;
        public int Hits;
        public int Wires;
        public int Guards;
        public long Damage;
        public long CoinsEarned;
        public long CoinsBanked;

        /// <summary>試合の時間の合計（ティック。カウントダウンと結果の画面は入れない）。</summary>
        public long PlayTicks;

        /// <summary>自己最高: いちばん長いコンボ。</summary>
        public int BestCombo;

        /// <summary>自己最高: いちばん速い速さ（cm/s）。</summary>
        public int TopSpeedCm;

        /// <summary>自己最高: 1 試合で撃破した数。</summary>
        public int MostKnockouts;

        /// <summary>自己最高: 1 試合で与えた威力。</summary>
        public int MostDamage;

        /// <summary>自己最高: 1 試合で確定したコイン。</summary>
        public int MostBanked;

        /// <summary>ジャストガードで受けた数（Guards にも入っている。L-1 の実績。docs/23 6.27）。</summary>
        public int JustGuards;

        /// <summary>FATAL として当てた数。</summary>
        public int Fatals;

        /// <summary>撃破されずに勝った試合の数。</summary>
        public int FlawlessWins;

        /// <summary>チーム対戦で勝った試合の数。</summary>
        public int TeamWins;

        /// <summary>ミッションサバイバルで勝った試合の数。</summary>
        public int MissionWins;

        /// <summary>自己最高: 地面に足をつけずに飛び続けた時間（ティック）。</summary>
        public int LongestAirTicks;

        /// <summary>勝率（0〜1。試合がなければ 0）。</summary>
        public float WinRate => Matches > 0 ? (float)Wins / Matches : 0f;

        /// <summary>1 試合を足す。</summary>
        public void Add(MatchSummary match)
        {
            Matches = Saturating.Add(Matches, 1);
            if (match.Won)
            {
                Wins = Saturating.Add(Wins, 1);
            }
            Knockouts = Saturating.Add(Knockouts, match.Knockouts);
            Falls = Saturating.Add(Falls, match.Falls);
            Hits = Saturating.Add(Hits, match.Hits);
            Wires = Saturating.Add(Wires, match.Wires);
            Guards = Saturating.Add(Guards, match.Guards);
            Damage = Saturating.Add(Damage, match.Damage);
            CoinsEarned = Saturating.Add(CoinsEarned, match.CoinsEarned);
            CoinsBanked = Saturating.Add(CoinsBanked, match.CoinsBanked);
            PlayTicks = Saturating.Add(PlayTicks, match.Ticks);
            BestCombo = Math.Max(BestCombo, match.MaxCombo);
            TopSpeedCm = Math.Max(TopSpeedCm, match.TopSpeedCm);
            MostKnockouts = Math.Max(MostKnockouts, match.Knockouts);
            MostDamage = Math.Max(MostDamage, match.Damage);
            MostBanked = Math.Max(MostBanked, match.CoinsBanked);
            JustGuards = Saturating.Add(JustGuards, match.JustGuards);
            Fatals = Saturating.Add(Fatals, match.Fatals);
            if (match.Flawless)
            {
                FlawlessWins = Saturating.Add(FlawlessWins, 1);
            }
            if (match.Won && match.Teams > 0)
            {
                TeamWins = Saturating.Add(TeamWins, 1);
            }
            if (match.Won && match.Missions)
            {
                MissionWins = Saturating.Add(MissionWins, 1);
            }
            LongestAirTicks = Math.Max(LongestAirTicks, match.LongestAirTicks);
        }

        internal void Normalize()
        {
            Matches = Math.Max(0, Matches);
            Wins = Math.Min(Math.Max(0, Wins), Matches);
            Knockouts = Math.Max(0, Knockouts);
            Falls = Math.Max(0, Falls);
            Hits = Math.Max(0, Hits);
            Wires = Math.Max(0, Wires);
            Guards = Math.Max(0, Guards);
            Damage = Math.Max(0L, Damage);
            CoinsEarned = Math.Max(0L, CoinsEarned);
            CoinsBanked = Math.Max(0L, CoinsBanked);
            PlayTicks = Math.Max(0L, PlayTicks);
            BestCombo = Math.Max(0, BestCombo);
            TopSpeedCm = Math.Max(0, TopSpeedCm);
            MostKnockouts = Math.Max(0, MostKnockouts);
            MostDamage = Math.Max(0, MostDamage);
            MostBanked = Math.Max(0, MostBanked);
            JustGuards = Math.Max(0, JustGuards);
            Fatals = Math.Max(0, Fatals);
            FlawlessWins = Math.Min(Math.Max(0, FlawlessWins), Wins);
            TeamWins = Math.Min(Math.Max(0, TeamWins), Wins);
            MissionWins = Math.Min(Math.Max(0, MissionWins), Wins);
            LongestAirTicks = Math.Max(0, LongestAirTicks);
        }
    }

    /// <summary>キャラクター 1 体の戦績（合計と自己最高、技を出した回数）。</summary>
    [Serializable]
    public sealed class CharacterCareer
    {
        /// <summary>技の枠の数（AttackSlot の数）。</summary>
        public const int MoveSlots = 8;

        /// <summary>キャラクター（CharacterConfigAsset の名前）。</summary>
        public string Character = string.Empty;

        public CareerTotals Totals = new CareerTotals();

        /// <summary>技を出した回数（AttackSlot の順）。</summary>
        public int[] Uses = new int[MoveSlots];

        /// <summary>最後に遊んだ日時（UTC、ISO 8601）。</summary>
        public string LastPlayed = string.Empty;

        /// <summary>技を出した回数の合計。</summary>
        public long TotalUses
        {
            get
            {
                long total = 0;
                if (Uses != null)
                {
                    foreach (int uses in Uses)
                    {
                        total += uses;
                    }
                }
                return total;
            }
        }

        /// <summary>
        /// よく使う技（回数の多い順の技の枠の番号。1 回も出していない枠は入れない。同じ回数なら枠の番号の順）。count 個まで。
        /// </summary>
        public int[] TopMoves(int count)
        {
            var slots = new List<int>();
            for (int i = 0; Uses != null && i < Uses.Length; i++)
            {
                if (Uses[i] > 0)
                {
                    slots.Add(i);
                }
            }
            // 安定した並べ替え（同じ回数は番号の順）。
            slots.Sort((a, b) => Uses[a] != Uses[b] ? Uses[b].CompareTo(Uses[a]) : a.CompareTo(b));
            if (slots.Count > count)
            {
                slots.RemoveRange(count, slots.Count - count);
            }
            return slots.ToArray();
        }

        internal void Add(MatchSummary match)
        {
            Totals.Add(match);
            Uses = Saturating.Resize(Uses, MoveSlots);
            for (int i = 0; match.Uses != null && i < match.Uses.Length && i < MoveSlots; i++)
            {
                Uses[i] = Saturating.Add(Uses[i], match.Uses[i]);
            }
            if (!string.IsNullOrEmpty(match.Date))
            {
                LastPlayed = match.Date;
            }
        }

        internal void Normalize()
        {
            Totals = Totals ?? new CareerTotals();
            Totals.Normalize();
            Uses = Saturating.Resize(Uses, MoveSlots);
            LastPlayed = LastPlayed ?? string.Empty;
        }
    }

    // 足し算は上限で止める（何年遊んでも負にならない）。配列は長さを合わせ、負を 0 に。
    internal static class Saturating
    {
        public static int Add(int a, int b)
        {
            long sum = (long)a + Math.Max(0, b);
            return sum > int.MaxValue ? int.MaxValue : (int)sum;
        }

        public static long Add(long a, long b)
        {
            b = Math.Max(0L, b);
            return a > long.MaxValue - b ? long.MaxValue : a + b;
        }

        public static int[] Resize(int[] values, int length)
        {
            var result = new int[length];
            for (int i = 0; values != null && i < values.Length && i < length; i++)
            {
                result[i] = Math.Max(0, values[i]);
            }
            return result;
        }
    }
}
