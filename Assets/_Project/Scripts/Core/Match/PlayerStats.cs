using System;

namespace Airerage.Core.Match
{
    /// <summary>
    /// 試合の成績（U-3。docs/23_quality_up_plan.md 6.14）: 1 人分の、試合の間（Playing と Overtime）に数えた値。撃破した数と撃破された数は
    /// CombatState.Knockouts・Falls にあるので、ここには持たない。SimWorld の状態の一部で、巻き戻しで一緒に戻る（MatchStatsRules が数える）。
    /// 試合の結果には関わらない（順位・コイン・勝敗はこの値を読まない）。
    /// </summary>
    [Serializable]
    public struct PlayerStats : IEquatable<PlayerStats>
    {
        /// <summary>攻撃を当てた回数（ガードされた攻撃は数えない）。</summary>
        public int Hits;

        /// <summary>当てた攻撃の威力の合計（HitRecord.Damage）。</summary>
        public int Damage;

        /// <summary>いちばん長いコンボ（当てた側から見た、相手のコンボの数）。</summary>
        public int MaxCombo;

        /// <summary>ワイヤーをつないだ回数。</summary>
        public int Wires;

        /// <summary>得たコイン（拾った・報酬・ボーナス。CoinLedger の取引の種類で数える。落としても減らさない）。</summary>
        public int CoinsEarned;

        /// <summary>確定したコイン（拠点・コズミックレイ・アイテムでの確定）。</summary>
        public int CoinsBanked;

        /// <summary>自分で動いたいちばん速い速さ（cm/s。のけぞり・被弾の直後・撃破の後・メーデー・捕まっている間は数えない）。</summary>
        public int TopSpeedCm;

        /// <summary>ガードで受けた回数。</summary>
        public int Guards;

        /// <summary>ジャストガードで受けた回数。</summary>
        public int JustGuards;

        /// <summary>いちばん速い速さ（m/s）。</summary>
        public float TopSpeed => TopSpeedCm * 0.01f;

        public bool Equals(PlayerStats other)
        {
            return Hits == other.Hits && Damage == other.Damage && MaxCombo == other.MaxCombo && Wires == other.Wires
                && CoinsEarned == other.CoinsEarned && CoinsBanked == other.CoinsBanked && TopSpeedCm == other.TopSpeedCm
                && Guards == other.Guards && JustGuards == other.JustGuards;
        }

        public override bool Equals(object obj)
        {
            return obj is PlayerStats other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(HashCode.Combine(Hits, Damage, MaxCombo, Wires), HashCode.Combine(CoinsEarned, CoinsBanked, TopSpeedCm, Guards, JustGuards));
        }

        public static bool operator ==(PlayerStats a, PlayerStats b)
        {
            return a.Equals(b);
        }

        public static bool operator !=(PlayerStats a, PlayerStats b)
        {
            return !a.Equals(b);
        }

        public override string ToString()
        {
            return $"hits={Hits} dmg={Damage} combo={MaxCombo} wires={Wires} earned={CoinsEarned} banked={CoinsBanked} top={TopSpeedCm}cm/s guards={Guards} just={JustGuards}";
        }
    }
}
