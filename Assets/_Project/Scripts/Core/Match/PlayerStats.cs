using System;
using Airerage.Core.Combat;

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

        /// <summary>
        /// 技を出した回数（攻撃の種類ごと。AttackSlot の順。U-4 の「よく使う技」。docs/23 6.15）。攻撃を始めたとき（CombatState.AttackSerial が
        /// 進んだとき）に 1 つ数える。当たったかどうかは問わない。フラックの構えだけ（撃っていない）は数えない。
        /// </summary>
        public int UsesGround;

        public int UsesAirNeutral;

        public int UsesAirSide;

        public int UsesAirUp;

        public int UsesAirDown;

        public int UsesSpecial1;

        public int UsesSpecial2;

        public int UsesSuper;

        /// <summary>FATAL として当てた回数（HitRecord.IsFatalHit。L-1 の実績。docs/23 6.27）。</summary>
        public int Fatals;

        /// <summary>
        /// 地面に足をつけずにいるティック数（今続いている分。L-1 の実績「落ちずに飛び続ける」。docs/23 6.27）。地面に立つ・梯子につかまる・
        /// 撃破されて復帰を待つ・試合から外れる・捕まると 0 に戻る。壁の張り付き・のけぞりの間は続ける。
        /// </summary>
        public int AirTicks;

        /// <summary>AirTicks のいちばん長かった値（ティック）。</summary>
        public int LongestAirTicks;

        /// <summary>ほかの人から受けた攻撃の威力の合計（ガードした攻撃とステージの危険は数えない。全員の合計は Damage の合計と同じ。結果の画面の表。docs/23 6.30）。</summary>
        public int DamageTaken;

        /// <summary>
        /// アシスト: 撃破の手柄はほかの人のもので、撃破の前 MatchStatsRules.AssistWindowTicks（10 秒）の間に攻撃を当てていた回数（docs/23 6.30）。
        /// </summary>
        public int Assists;

        /// <summary>拠点で受け取ったコインの連鎖のボーナスの合計（S-3。CoinsEarned にも入っている）。</summary>
        public int ChainCoins;

        /// <summary>
        /// それぞれの番号の人から最後に攻撃を受けたティック + 1（受けていなければ 0。撃破されると全部 0）。アシストを数えるための覚え書き。
        /// </summary>
        public int HitBy0;

        public int HitBy1;

        public int HitBy2;

        public int HitBy3;

        public int HitBy4;

        public int HitBy5;

        public int HitBy6;

        public int HitBy7;

        /// <summary>アシストを数える人の番号の上限（試合の人数の上限と同じ）。</summary>
        public const int HitBySlots = 8;

        /// <summary>技を数える攻撃の種類の数（AttackSlot の Ground〜Super）。</summary>
        public const int MoveSlots = 8;

        /// <summary>いちばん速い速さ（m/s）。</summary>
        public float TopSpeed => TopSpeedCm * 0.01f;

        /// <summary>その攻撃の種類を出した回数（範囲の外は 0）。</summary>
        public int UsesOf(AttackSlot slot)
        {
            switch (slot)
            {
                case AttackSlot.Ground: return UsesGround;
                case AttackSlot.AirNeutral: return UsesAirNeutral;
                case AttackSlot.AirSide: return UsesAirSide;
                case AttackSlot.AirUp: return UsesAirUp;
                case AttackSlot.AirDown: return UsesAirDown;
                case AttackSlot.Special1: return UsesSpecial1;
                case AttackSlot.Special2: return UsesSpecial2;
                case AttackSlot.Super: return UsesSuper;
                default: return 0;
            }
        }

        /// <summary>その攻撃の種類を 1 回出したと数える（範囲の外は何もしない）。</summary>
        public void AddUse(AttackSlot slot)
        {
            switch (slot)
            {
                case AttackSlot.Ground: UsesGround++; break;
                case AttackSlot.AirNeutral: UsesAirNeutral++; break;
                case AttackSlot.AirSide: UsesAirSide++; break;
                case AttackSlot.AirUp: UsesAirUp++; break;
                case AttackSlot.AirDown: UsesAirDown++; break;
                case AttackSlot.Special1: UsesSpecial1++; break;
                case AttackSlot.Special2: UsesSpecial2++; break;
                case AttackSlot.Super: UsesSuper++; break;
            }
        }

        /// <summary>番号 attacker の人から最後に攻撃を受けたティック + 1（受けていない・範囲の外は 0）。</summary>
        public int HitBy(int attacker)
        {
            switch (attacker)
            {
                case 0: return HitBy0;
                case 1: return HitBy1;
                case 2: return HitBy2;
                case 3: return HitBy3;
                case 4: return HitBy4;
                case 5: return HitBy5;
                case 6: return HitBy6;
                case 7: return HitBy7;
                default: return 0;
            }
        }

        /// <summary>番号 attacker の人から最後に攻撃を受けたティック + 1 を value にする（範囲の外は何もしない）。</summary>
        public void SetHitBy(int attacker, int value)
        {
            switch (attacker)
            {
                case 0: HitBy0 = value; break;
                case 1: HitBy1 = value; break;
                case 2: HitBy2 = value; break;
                case 3: HitBy3 = value; break;
                case 4: HitBy4 = value; break;
                case 5: HitBy5 = value; break;
                case 6: HitBy6 = value; break;
                case 7: HitBy7 = value; break;
            }
        }

        public bool Equals(PlayerStats other)
        {
            return Hits == other.Hits && Damage == other.Damage && MaxCombo == other.MaxCombo && Wires == other.Wires
                && CoinsEarned == other.CoinsEarned && CoinsBanked == other.CoinsBanked && TopSpeedCm == other.TopSpeedCm
                && Guards == other.Guards && JustGuards == other.JustGuards
                && UsesGround == other.UsesGround && UsesAirNeutral == other.UsesAirNeutral && UsesAirSide == other.UsesAirSide
                && UsesAirUp == other.UsesAirUp && UsesAirDown == other.UsesAirDown && UsesSpecial1 == other.UsesSpecial1
                && UsesSpecial2 == other.UsesSpecial2 && UsesSuper == other.UsesSuper
                && Fatals == other.Fatals && AirTicks == other.AirTicks && LongestAirTicks == other.LongestAirTicks
                && DamageTaken == other.DamageTaken && Assists == other.Assists && ChainCoins == other.ChainCoins
                && HitBy0 == other.HitBy0 && HitBy1 == other.HitBy1 && HitBy2 == other.HitBy2 && HitBy3 == other.HitBy3
                && HitBy4 == other.HitBy4 && HitBy5 == other.HitBy5 && HitBy6 == other.HitBy6 && HitBy7 == other.HitBy7;
        }

        public override bool Equals(object obj)
        {
            return obj is PlayerStats other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(HashCode.Combine(Hits, Damage, MaxCombo, Wires), HashCode.Combine(CoinsEarned, CoinsBanked, TopSpeedCm, Guards, JustGuards),
                HashCode.Combine(HashCode.Combine(UsesGround, UsesAirNeutral, UsesAirSide, UsesAirUp, UsesAirDown, UsesSpecial1, UsesSpecial2, UsesSuper),
                    Fatals, AirTicks, LongestAirTicks),
                HashCode.Combine(DamageTaken, Assists, ChainCoins),
                HashCode.Combine(HitBy0, HitBy1, HitBy2, HitBy3, HitBy4, HitBy5, HitBy6, HitBy7));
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
            return $"hits={Hits} dmg={Damage} combo={MaxCombo} wires={Wires} earned={CoinsEarned} banked={CoinsBanked} top={TopSpeedCm}cm/s guards={Guards} just={JustGuards} "
                + $"uses={UsesGround}/{UsesAirNeutral}/{UsesAirSide}/{UsesAirUp}/{UsesAirDown}/{UsesSpecial1}/{UsesSpecial2}/{UsesSuper} "
                + $"fatals={Fatals} air={AirTicks}/{LongestAirTicks} taken={DamageTaken} assists={Assists} chain={ChainCoins}";
        }
    }
}
