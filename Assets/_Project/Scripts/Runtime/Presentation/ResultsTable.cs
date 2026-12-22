using System.Collections.Generic;
using System.Globalization;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Settings;

namespace Airerage.Runtime.Presentation
{
    /// <summary>結果の画面の 2 ページ目（データの表）の行の種類。並びは表の上から。</summary>
    public enum ResultRow
    {
        /// <summary>確定コイン（ミッションサバイバルはミッションのポイント）。</summary>
        Score,

        /// <summary>得たコインの合計（落としたり確定したりする前の、手に入れた量）。</summary>
        CoinsEarned,

        /// <summary>撃破した数。</summary>
        Knockouts,

        /// <summary>撃破された数（少ないほどよい）。</summary>
        Falls,

        /// <summary>撃破の手伝いをした数。</summary>
        Assists,

        /// <summary>与えた威力の合計。</summary>
        Damage,

        /// <summary>受けた威力の合計（少ないほどよい）。</summary>
        DamageTaken,

        /// <summary>いちばん長いコンボ。</summary>
        MaxCombo,

        /// <summary>いちばん速い速さ（m/s）。</summary>
        TopSpeed,

        /// <summary>ワイヤーをつないだ数。</summary>
        Wires,

        /// <summary>ガードで受けた数。</summary>
        Guards,
    }

    /// <summary>
    /// 結果の画面の 2 ページ目の表の中身（docs/23 6.30。2026-12-22 のユーザーの要望: 行が各データ、列がプレイヤー。いちばんよい数字を強調）。
    /// 描き方は ResultsView。ここは値・名前・いちばんの決め方だけ（画面がなくてもテストできる）。
    /// </summary>
    public static class ResultsTable
    {
        /// <summary>表の行（上から）。</summary>
        public static readonly IReadOnlyList<ResultRow> Rows = new[]
        {
            ResultRow.Score, ResultRow.CoinsEarned,
            ResultRow.Knockouts, ResultRow.Falls, ResultRow.Assists,
            ResultRow.Damage, ResultRow.DamageTaken, ResultRow.MaxCombo,
            ResultRow.TopSpeed, ResultRow.Wires, ResultRow.Guards,
        };

        /// <summary>行のまとまり（同じ番号の行は続けて、違う番号の間は少し空ける）: 0 コイン・1 撃破・2 攻撃・3 動きと守り。</summary>
        public static int GroupOf(ResultRow row)
        {
            switch (row)
            {
                case ResultRow.Score:
                case ResultRow.CoinsEarned:
                    return 0;
                case ResultRow.Knockouts:
                case ResultRow.Falls:
                case ResultRow.Assists:
                    return 1;
                case ResultRow.Damage:
                case ResultRow.DamageTaken:
                case ResultRow.MaxCombo:
                    return 2;
                default:
                    return 3;
            }
        }

        /// <summary>行の名前（英語。ほかの表示の BANK・COIN と同じく、言語の設定が日本語でも英語）。</summary>
        public static string NameOf(ResultRow row, bool missions)
        {
            switch (row)
            {
                case ResultRow.Score: return missions ? "POINT" : "BANK";
                case ResultRow.CoinsEarned: return "COIN";
                case ResultRow.Knockouts: return "KO";
                case ResultRow.Falls: return "FALL";
                case ResultRow.Assists: return "ASSIST";
                case ResultRow.Damage: return "DAMAGE";
                case ResultRow.DamageTaken: return "TAKEN";
                case ResultRow.MaxCombo: return "MAX COMBO";
                case ResultRow.TopSpeed: return "TOP SPEED";
                case ResultRow.Wires: return "WIRE";
                default: return "GUARD";
            }
        }

        /// <summary>行の名前の横の短い説明（言語の設定に合わせる）。</summary>
        public static string NoteOf(ResultRow row, bool missions)
        {
            switch (row)
            {
                case ResultRow.Score: return missions ? Loc.T("Rounds won", "取ったポイント") : Loc.T("Coins banked", "確定したコイン");
                case ResultRow.CoinsEarned: return Loc.T("Coins earned", "手に入れたコイン");
                case ResultRow.Knockouts: return Loc.T("Knockouts", "撃破した数");
                case ResultRow.Falls: return Loc.T("Times knocked out", "撃破された数");
                case ResultRow.Assists: return Loc.T("KOs you set up", "撃破のアシスト");
                case ResultRow.Damage: return Loc.T("Damage dealt", "与えたダメージ");
                case ResultRow.DamageTaken: return Loc.T("Damage taken", "受けたダメージ");
                case ResultRow.MaxCombo: return Loc.T("Longest combo", "最長コンボ");
                case ResultRow.TopSpeed: return Loc.T("m/s", "最高速度 m/s");
                case ResultRow.Wires: return Loc.T("Wire hooks", "ワイヤーの接続");
                default: return Loc.T("Attacks guarded", "ガードした数");
            }
        }

        /// <summary>少ないほどよい行か（撃破された数・受けた威力）。</summary>
        public static bool LowestIsBest(ResultRow row)
        {
            return row == ResultRow.Falls || row == ResultRow.DamageTaken;
        }

        /// <summary>1 人の値。</summary>
        public static long ValueOf(ResultRow row, in PlayerStats stats, in CharacterState state, bool missions)
        {
            switch (row)
            {
                case ResultRow.Score: return missions ? state.Mission.Points : state.Coins.Banked;
                case ResultRow.CoinsEarned: return stats.CoinsEarned;
                case ResultRow.Knockouts: return state.Combat.Knockouts;
                case ResultRow.Falls: return state.Combat.Falls;
                case ResultRow.Assists: return stats.Assists;
                case ResultRow.Damage: return stats.Damage;
                case ResultRow.DamageTaken: return stats.DamageTaken;
                case ResultRow.MaxCombo: return stats.MaxCombo;
                case ResultRow.TopSpeed: return stats.TopSpeedCm;
                case ResultRow.Wires: return stats.Wires;
                default: return stats.Guards;
            }
        }

        /// <summary>値の書き方（速さは m/s の小数 1 桁、ほかは 3 桁ごとにカンマ）。</summary>
        public static string Format(ResultRow row, long value)
        {
            return row == ResultRow.TopSpeed
                ? (value / 100f).ToString("0.0", CultureInfo.InvariantCulture)
                : value.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 行のいちばんよい値（強調する値。同じ値の人は全員強調する）。values は人ごとの値、counted は比べる人か（途中で抜けた人は除く）。
        /// 比べる人が 2 人より少ない・全員が同じ値・多いほどよい行で 0 しかないときは、いちばんはない（false）。
        /// </summary>
        public static bool TryGetBest(ResultRow row, IReadOnlyList<long> values, IReadOnlyList<bool> counted, out long best)
        {
            best = 0;
            long min = long.MaxValue;
            long max = long.MinValue;
            int people = 0;
            for (int i = 0; i < values.Count; i++)
            {
                if (!counted[i])
                {
                    continue;
                }
                people++;
                min = System.Math.Min(min, values[i]);
                max = System.Math.Max(max, values[i]);
            }
            if (people < 2 || min == max)
            {
                return false;
            }
            best = LowestIsBest(row) ? min : max;
            return LowestIsBest(row) || max > 0;
        }
    }
}
