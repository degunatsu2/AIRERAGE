using System;

namespace Airerage.Core.Match
{
    /// <summary>ミッションの種類（M-10。MissionRules.Catalog。番号は状態に書くので変えない。足すときは後ろに）。</summary>
    public enum MissionKind : byte
    {
        /// <summary>コインを N 枚増やせ（所持＋確定の増えた分）。</summary>
        GainCoins = 0,

        /// <summary>ワイヤーを N 回つなげ。</summary>
        AttachWire = 1,

        /// <summary>だれかに攻撃を当てろ（ガードされたのは数えない）。</summary>
        LandHit = 2,

        /// <summary>出たときの高さから N m のぼれ（ステージの上の端より 3m 下までで止める）。</summary>
        Climb = 3,

        /// <summary>拠点に触れろ。</summary>
        TouchBank = 4,

        /// <summary>出たときの位置から N m はなれろ。</summary>
        Travel = 5,

        /// <summary>攻撃（技も）を N 回出せ。</summary>
        Attack = 6,

        /// <summary>地面に触れるな。</summary>
        NoGround = 7,

        /// <summary>攻撃を受けるな（ガードは受けたことにしない）。</summary>
        NoHit = 8,

        /// <summary>ワイヤーをつなぐな。</summary>
        NoWire = 9,

        /// <summary>止まるな（遅い時間が続いたら失敗）。</summary>
        KeepMoving = 10,

        /// <summary>時間が来たときに、ステージの左半分にいろ。</summary>
        EndLeft = 11,

        /// <summary>時間が来たときに、ステージの右半分にいろ。</summary>
        EndRight = 12,

        /// <summary>時間が来たときに、空中にいろ。</summary>
        EndAirborne = 13,
    }

    /// <summary>ミッションの決まり方。</summary>
    public enum MissionStyle : byte
    {
        /// <summary>時間の中でやりとげたら、その場で達成（やれなければ時間が来て失敗）。</summary>
        Achieve = 0,

        /// <summary>時間の中で一度でもやったら、その場で失敗（やらなければ時間が来て達成）。</summary>
        Avoid = 1,

        /// <summary>時間が来たときの様子で決まる。</summary>
        EndState = 2,
    }

    /// <summary>今のミッションの、その人の結果。</summary>
    public enum MissionResult : byte
    {
        /// <summary>まだ決まっていない（脱落した人・ミッションのない試合もこれ）。</summary>
        Pending = 0,

        Cleared = 1,

        Failed = 2,
    }

    /// <summary>
    /// ミッションサバイバル（M-10。docs/23 6.7）の、人ごとのポイントと今のミッションの進み具合（CharacterState.Mission）。撃破されても、
    /// 抜けても、脱落しても引き継ぐ。ミッションのない試合では、どれも 0 のまま。
    /// </summary>
    public struct MissionStatus : IEquatable<MissionStatus>
    {
        /// <summary>ポイント（最後の 1 人に残るたびに 1。チーム対戦なら、残ったチームの全員に 1）。</summary>
        public int Points;

        /// <summary>今のミッションの結果。</summary>
        public MissionResult Result;

        /// <summary>今のミッションで数えたもの（ワイヤーをつないだ回数、止まっているティック数など）。</summary>
        public int Count;

        /// <summary>ミッションが出たときの値（所持＋確定のコイン、攻撃の番号）。</summary>
        public int Base;

        /// <summary>ミッションが出たときの、撃破された数（増えたら撃破された。達成していなければ失敗）。</summary>
        public int Falls;

        /// <summary>ミッションが出たときの位置（m）。</summary>
        public float StartX;
        public float StartY;

        /// <summary>前のティックにワイヤーをつないでいたか（つないだ回数を数える）。</summary>
        public bool Attached;

        public bool Equals(MissionStatus other)
        {
            return Points == other.Points && Result == other.Result && Count == other.Count && Base == other.Base && Falls == other.Falls
                && StartX.Equals(other.StartX) && StartY.Equals(other.StartY) && Attached == other.Attached;
        }

        public override bool Equals(object obj)
        {
            return obj is MissionStatus other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Points, Result, Count, Base, Falls, StartX, StartY, Attached);
        }

        public override string ToString()
        {
            return $"pts={Points} {Result} count={Count} base={Base} falls={Falls} start=({StartX},{StartY}){(Attached ? " wire" : "")}";
        }
    }
}
