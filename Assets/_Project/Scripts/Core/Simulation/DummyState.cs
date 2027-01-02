using System;
using System.Numerics;

namespace Airerage.Core.Simulation
{
    /// <summary>
    /// 木人（StageTrapKind.WoodenDummy。からくり屋敷の訓練場。2026-12-08 の要望）の状態。StageState が仕掛けの番号ごとに持つ（木人でない仕掛けは
    /// 既定の値のまま）。立っている間は傾きと揺れの速さ、折れてからは飛ぶ体の位置・速さ・回転と、運んでいる攻撃（威力・吹き飛び・折った人）。
    /// 立って止まっている木人は既定の値（チェックサムに何も足さない）。
    /// </summary>
    public struct DummyState : IEquatable<DummyState>
    {
        /// <summary>傾き（rad。正は上が +x へ）と、傾きの速さ（rad/s）。折れている間は 0。</summary>
        public float Angle;
        public float Spin;

        /// <summary>折れたティック（0 なら立っている）。</summary>
        public int BrokenTick;

        /// <summary>折れて飛ぶ体の中心・速度・回転（rad）・回る速さ（rad/s）。</summary>
        public Vector2 Position;
        public Vector2 Velocity;
        public float Roll;
        public float RollSpeed;

        /// <summary>折った人の番号 + 1（0 ならいない）と、運んでいる攻撃（威力・世界の向きの吹き飛び・ヒットストップ・のけぞり・ゲージ）。</summary>
        public int BreakerSlot;
        public int Damage;
        public Vector2 Knock;
        public int HitstopTicks;
        public int HitstunTicks;
        public int Gauge;

        /// <summary>飛ぶ体がもう当たった人（ビット）と木人（仕掛けの番号のビット）。</summary>
        public uint HitMask;
        public uint DummyMask;

        /// <summary>攻撃の判定の記録（HitResolver.ObjectHitKey。同じ攻撃の同じ判定では 1 回だけ揺れる）。新しい記録で古いものを置き換える。</summary>
        public int Key0;
        public int Key1;
        public int Key2;
        public int Key3;

        public bool Broken => BrokenTick > 0;

        /// <summary>折った人の番号（いなければ -1）。</summary>
        public int Breaker => BreakerSlot - 1;

        public bool HasKey(int key)
        {
            return key != 0 && (Key0 == key || Key1 == key || Key2 == key || Key3 == key);
        }

        public void AddKey(int key)
        {
            Key3 = Key2;
            Key2 = Key1;
            Key1 = Key0;
            Key0 = key;
        }

        public bool Equals(DummyState other)
        {
            return Angle.Equals(other.Angle) && Spin.Equals(other.Spin) && BrokenTick == other.BrokenTick && Position.Equals(other.Position)
                && Velocity.Equals(other.Velocity) && Roll.Equals(other.Roll) && RollSpeed.Equals(other.RollSpeed) && BreakerSlot == other.BreakerSlot
                && Damage == other.Damage && Knock.Equals(other.Knock) && HitstopTicks == other.HitstopTicks && HitstunTicks == other.HitstunTicks
                && Gauge == other.Gauge && HitMask == other.HitMask && DummyMask == other.DummyMask && Key0 == other.Key0 && Key1 == other.Key1
                && Key2 == other.Key2 && Key3 == other.Key3;
        }

        public override bool Equals(object obj)
        {
            return obj is DummyState other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Angle, Spin, BrokenTick, Position, Velocity, Key0);
        }

        /// <summary>チェックサムに混ぜる値（浮動小数はビットのまま）。</summary>
        public ulong Checksum(ulong hash)
        {
            hash = StateCodec.Mix(hash, BitConverter.SingleToInt32Bits(Angle));
            hash = StateCodec.Mix(hash, BitConverter.SingleToInt32Bits(Spin));
            hash = StateCodec.Mix(hash, BrokenTick);
            hash = StateCodec.Mix(hash, BitConverter.SingleToInt32Bits(Position.X));
            hash = StateCodec.Mix(hash, BitConverter.SingleToInt32Bits(Position.Y));
            hash = StateCodec.Mix(hash, BitConverter.SingleToInt32Bits(Velocity.X));
            hash = StateCodec.Mix(hash, BitConverter.SingleToInt32Bits(Velocity.Y));
            hash = StateCodec.Mix(hash, BitConverter.SingleToInt32Bits(Roll));
            hash = StateCodec.Mix(hash, BitConverter.SingleToInt32Bits(RollSpeed));
            hash = StateCodec.Mix(hash, BreakerSlot);
            hash = StateCodec.Mix(hash, Damage);
            hash = StateCodec.Mix(hash, BitConverter.SingleToInt32Bits(Knock.X));
            hash = StateCodec.Mix(hash, BitConverter.SingleToInt32Bits(Knock.Y));
            hash = StateCodec.Mix(hash, HitstopTicks);
            hash = StateCodec.Mix(hash, HitstunTicks);
            hash = StateCodec.Mix(hash, Gauge);
            hash = StateCodec.Mix(hash, (int)HitMask);
            hash = StateCodec.Mix(hash, (int)DummyMask);
            hash = StateCodec.Mix(hash, Key0);
            hash = StateCodec.Mix(hash, Key1);
            hash = StateCodec.Mix(hash, Key2);
            return StateCodec.Mix(hash, Key3);
        }
    }
}
