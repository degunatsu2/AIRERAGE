using System;
using System.Collections.Generic;
using System.Globalization;
using Airerage.Core.Combat;
using Airerage.Core.Match;
using Airerage.Core.Simulation;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// 戦績（U-4。CareerRecord）に数える 1 試合の、自分の分のまとめ（最近の試合の一覧にもそのまま残す）。From が試合の最後の状態・成績
    /// （U-3 の PlayerStats）・結果の画面の順位と称号から作る（結果の画面と同じ値を数える）。
    /// </summary>
    [Serializable]
    public sealed class MatchSummary
    {
        /// <summary>終わった日時（UTC、ISO 8601）。</summary>
        public string Date = string.Empty;

        /// <summary>試合の種類（CareerMode の数）。</summary>
        public int Mode;

        /// <summary>ステージ（StageDefinition.SceneName）。</summary>
        public string Stage = string.Empty;

        /// <summary>使ったキャラクター（CharacterConfigAsset の名前）。</summary>
        public string Character = string.Empty;

        /// <summary>順位（1 が勝ち。チーム対戦はチームの順位）。</summary>
        public int Place;

        /// <summary>試合の人数。</summary>
        public int Players;

        /// <summary>チームの数（個人戦は 0）。</summary>
        public int Teams;

        /// <summary>勝った（順位が 1）。</summary>
        public bool Won;

        /// <summary>ミッションサバイバルの試合（M-10。順位はポイントで決まる）。</summary>
        public bool Missions;

        public int Knockouts;
        public int Falls;
        public int Hits;
        public int Damage;
        public int MaxCombo;
        public int Wires;
        public int Guards;
        public int CoinsEarned;
        public int CoinsBanked;
        public int TopSpeedCm;

        /// <summary>ジャストガードで受けた数（Guards にも入っている。L-1 の実績）。</summary>
        public int JustGuards;

        /// <summary>FATAL として当てた数（L-1 の実績）。</summary>
        public int Fatals;

        /// <summary>地面に足をつけずに飛び続けたいちばん長い時間（ティック。L-1 の実績）。</summary>
        public int LongestAirTicks;

        /// <summary>試合の時間（ティック。カウントダウンと結果の画面は入れない）。</summary>
        public int Ticks;

        /// <summary>技を出した回数（AttackSlot の順）。</summary>
        public int[] Uses = new int[CharacterCareer.MoveSlots];

        /// <summary>得た称号（MatchAward の値）。</summary>
        public int[] Awards = new int[0];

        /// <summary>撃破されずに勝った（L-1 の実績）。</summary>
        public bool Flawless => Won && Falls == 0;

        /// <summary>日時（ローカルの時刻。読めなければ null）。</summary>
        public DateTime? LocalDate
        {
            get
            {
                return DateTime.TryParse(Date, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime date)
                    ? date.ToLocalTime()
                    : (DateTime?)null;
            }
        }

        /// <summary>
        /// 試合の最後の状態から、キャラクター me の分を作る。ranking は結果の画面の順位（MatchResults.Rank）、awards は称号（MatchAwards.Decide。
        /// null なら称号なし）。me がいなければ null。
        /// </summary>
        public static MatchSummary From(IReadOnlyList<CharacterState> states, IReadOnlyList<PlayerStats> stats, IReadOnlyList<int> ranking,
            IReadOnlyList<MatchAward[]> awards, int me, CareerMode mode, bool missions, string stage, string character, int ticks, DateTime utcNow)
        {
            if (states == null || ranking == null || me < 0 || me >= states.Count)
            {
                return null;
            }
            CombatState combat = states[me].Combat;
            PlayerStats mine = stats != null && me < stats.Count ? stats[me] : default;
            int teams = CountTeams(states);
            int place = PlaceOf(states, ranking, me);
            if (place < 1)
            {
                return null;
            }
            var summary = new MatchSummary
            {
                Date = utcNow.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
                Mode = (int)mode,
                Stage = stage ?? string.Empty,
                Character = character ?? string.Empty,
                Place = place,
                Players = states.Count,
                Teams = teams,
                Won = place == 1,
                Missions = missions,
                Knockouts = combat.Knockouts,
                Falls = combat.Falls,
                Hits = mine.Hits,
                Damage = mine.Damage,
                MaxCombo = mine.MaxCombo,
                Wires = mine.Wires,
                Guards = mine.Guards + mine.JustGuards,
                CoinsEarned = mine.CoinsEarned,
                CoinsBanked = mine.CoinsBanked,
                TopSpeedCm = mine.TopSpeedCm,
                JustGuards = mine.JustGuards,
                Fatals = mine.Fatals,
                LongestAirTicks = mine.LongestAirTicks,
                Ticks = Math.Max(0, ticks),
            };
            for (int i = 0; i < CharacterCareer.MoveSlots; i++)
            {
                summary.Uses[i] = mine.UsesOf((AttackSlot)i);
            }
            if (awards != null && me < awards.Count && awards[me] != null)
            {
                var list = new List<int>();
                foreach (MatchAward award in awards[me])
                {
                    if (award != MatchAward.None)
                    {
                        list.Add((int)award);
                    }
                }
                summary.Awards = list.ToArray();
            }
            summary.Normalize();
            return summary;
        }

        /// <summary>
        /// 順位（1 から）。個人戦は ranking の中の位置、チーム対戦は自分のチームが何番目に出てくるか（同じチームの人は ranking で並んでいる）。
        /// ranking に me がいなければ 0。
        /// </summary>
        public static int PlaceOf(IReadOnlyList<CharacterState> states, IReadOnlyList<int> ranking, int me)
        {
            byte team = states[me].Combat.Team;
            var teamsSeen = new List<byte>();
            for (int i = 0; i < ranking.Count; i++)
            {
                int index = ranking[i];
                if (index < 0 || index >= states.Count)
                {
                    continue;
                }
                byte other = states[index].Combat.Team;
                if (team != 0 && other != 0)
                {
                    if (!teamsSeen.Contains(other))
                    {
                        teamsSeen.Add(other);
                    }
                    if (other == team)
                    {
                        return teamsSeen.Count;
                    }
                    continue;
                }
                if (index == me)
                {
                    return i + 1;
                }
            }
            return 0;
        }

        // チームの数（個人戦は 0）。
        private static int CountTeams(IReadOnlyList<CharacterState> states)
        {
            var teams = new List<byte>();
            for (int i = 0; i < states.Count; i++)
            {
                byte team = states[i].Combat.Team;
                if (team != 0 && !teams.Contains(team))
                {
                    teams.Add(team);
                }
            }
            return teams.Count;
        }

        /// <summary>複製（保存した一覧を外から書き換えられないように）。</summary>
        public MatchSummary Clone()
        {
            var copy = (MatchSummary)MemberwiseClone();
            copy.Uses = Uses != null ? (int[])Uses.Clone() : new int[CharacterCareer.MoveSlots];
            copy.Awards = Awards != null ? (int[])Awards.Clone() : new int[0];
            return copy;
        }

        internal void Normalize()
        {
            Date = Date ?? string.Empty;
            Stage = Stage ?? string.Empty;
            Character = Character ?? string.Empty;
            Place = Math.Max(0, Place);
            Players = Math.Max(0, Players);
            Teams = Math.Max(0, Teams);
            Knockouts = Math.Max(0, Knockouts);
            Falls = Math.Max(0, Falls);
            Hits = Math.Max(0, Hits);
            Damage = Math.Max(0, Damage);
            MaxCombo = Math.Max(0, MaxCombo);
            Wires = Math.Max(0, Wires);
            Guards = Math.Max(0, Guards);
            CoinsEarned = Math.Max(0, CoinsEarned);
            CoinsBanked = Math.Max(0, CoinsBanked);
            TopSpeedCm = Math.Max(0, TopSpeedCm);
            JustGuards = Math.Max(0, JustGuards);
            Fatals = Math.Max(0, Fatals);
            LongestAirTicks = Math.Max(0, LongestAirTicks);
            Ticks = Math.Max(0, Ticks);
            Uses = Saturating.Resize(Uses, CharacterCareer.MoveSlots);
            Awards = Awards ?? new int[0];
        }
    }
}
