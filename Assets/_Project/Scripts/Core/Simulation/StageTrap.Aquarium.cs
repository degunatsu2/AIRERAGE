using System;
using System.Numerics;
using Airerage.Core.Common;

namespace Airerage.Core.Simulation
{
    // 水族館の仕掛け（2026-12-03 の要望）: 氷の上を歩くペンギンと、アシカが跳ね飛ばしてくるビーチボール。どちらも道のりはティック数と
    // 試合の種だけで決まる（状態を持たない。巻き戻しても同じ動き）。当たりは StageTraps（StepPenguin・StepBeachBall）。
    public sealed partial class StageTrap
    {
        /// <summary>ペンギンの歩き方を選ぶ乱数の種の混ぜ物。</summary>
        private const int PenguinSalt = 0x9E61;

        /// <summary>ビーチボールの出番と行き先を選ぶ乱数の種の混ぜ物。</summary>
        private const int BeachBallSalt = 0xBA11;

        /// <summary>ペンギンの行き先の雑音の細かさ（1 区切りあたり。小さいほど隣の行き先が近い＝少しずつうろうろする）。</summary>
        public const float PenguinWanderScale = 0.32f;

        /// <summary>ペンギンがほとんど動かない（その場で立ち止まる）と見なす距離（m）。</summary>
        public const float PenguinStandStill = 0.3f;

        /// <summary>ビーチボールの山なりの高さ（m。アシカの鼻と着地点の高いほうより上）と、跳ねた後の速さ（m/s。上・手前）と重力（m/s²）。</summary>
        public const float BeachBallApex = 6.5f;
        public const float BeachBallBounceUp = 8.5f;
        public const float BeachBallBounceToward = 9f;
        public const float BeachBallGravity = 16f;

        /// <summary>ビーチボールが遊ぶ面の近くにある（当たる）と見なす奥行きの幅（m）。</summary>
        public const float BeachBallPlaneDepth = 1.1f;

        /// <summary>
        /// 歩くペンギン（水族館の氷の上。ユーザーの要望、2026-12-03）。CycleTicks ごとの区切りに、行き先（WalkTarget。範囲 BeamMin.X〜BeamMax.X の
        /// 中を、隣の区切りと近い所になるなめらかな雑音で選ぶ）へ、少し立ち止まってから歩く（立ち止まる長さも種で選ぶ）。遠くて区切りの中で
        /// 歩ききれないときは、腹ばいで滑る（トボガン。実際のペンギンが氷の上で速く移動するやり方）。触れた人は弾き返される。
        /// home は最初にいる所（Muzzle。仕掛けを見分ける）、groundY は足元の高さ、halfSize は体の半分の大きさ、walkSpeed は歩く速さ（m/s）。
        /// </summary>
        public static StageTrap Penguin(float home, float minX, float maxX, float groundY, Vector2 halfSize, float walkSpeed, int cycleTicks)
        {
            if (!float.IsFinite(minX) || !float.IsFinite(maxX) || !(maxX - minX > halfSize.X * 2f + 1f) || !float.IsFinite(groundY)
                || !(halfSize.X > 0f) || !(halfSize.Y > 0f) || !float.IsFinite(halfSize.X) || !float.IsFinite(halfSize.Y)
                || !(walkSpeed > 0f) || !float.IsFinite(walkSpeed) || cycleTicks < SimTime.TicksPerSecond || !float.IsFinite(home))
            {
                throw new ArgumentException($"ペンギンの値が不正（範囲 {minX}〜{maxX}、体 {halfSize}、速さ {walkSpeed}、区切り {cycleTicks}）");
            }
            return new StageTrap(StageTrapKind.Penguin)
            {
                Muzzle = new Vector2(home, groundY),
                BeamMin = new Vector2(minX, groundY),
                BeamMax = new Vector2(maxX, groundY),
                HalfSize = halfSize,
                Speed = walkSpeed,
                Period = cycleTicks,
            };
        }

        // 区切り j の行き先（雑音を 2 段重ねる。範囲の端から体の幅だけ内側）。
        private float PenguinTarget(long j, int seed)
        {
            int salt = PenguinSalt + StageRandom.Bits(Muzzle.X);
            float Smooth(float f, int octave)
            {
                long i0 = (long)MathF.Floor(f);
                float t = f - i0;
                t = t * t * (3f - 2f * t);
                float a = StageRandom.Hash(seed, salt + octave, (int)i0) / (float)uint.MaxValue;
                float b = StageRandom.Hash(seed, salt + octave, (int)(i0 + 1)) / (float)uint.MaxValue;
                return a + (b - a) * t;
            }
            // 始まりは家の近く（区切り 0 の行き先は家）。
            if (j <= 0)
            {
                return Muzzle.X;
            }
            float n = Smooth(j * PenguinWanderScale, 0) * 0.75f + Smooth(j * PenguinWanderScale * 2.7f + 17f, 7) * 0.25f;
            float lo = BeamMin.X + HalfSize.X;
            float hi = BeamMax.X - HalfSize.X;
            return lo + (hi - lo) * n;
        }

        /// <summary>
        /// ティック tick のペンギンの体の中心と向き（+1 右・−1 左）、歩いているか（walking）、腹ばいで滑っているか（sliding）。
        /// stepPhase は歩き始めからの距離（m。表示の足の運びに使う）。
        /// </summary>
        public void GetPenguin(int tick, int seed, out Vector2 center, out int facing, out bool walking, out bool sliding, out float stepPhase)
        {
            long t = Math.Max(0, tick);
            long j = t / Period;
            int age = (int)(t % Period);
            float from = PenguinTarget(j - 1, seed);
            float to = PenguinTarget(j, seed);
            float distance = MathF.Abs(to - from);
            // 区切りの初めに立ち止まる長さ（区切りの 0〜45%）。
            int delay = (int)(StageRandom.Hash(seed, PenguinSalt + 1 + StageRandom.Bits(Muzzle.X), (int)j) % (uint)(Period * 45 / 100 + 1));
            int walkTicks = distance < PenguinStandStill ? 0 : (int)MathF.Ceiling(distance / Speed * SimTime.TicksPerSecond);
            int available = Math.Max(1, Period - delay - 8);
            sliding = walkTicks > available;
            if (sliding)
            {
                walkTicks = available;
            }
            float x;
            walking = false;
            stepPhase = 0f;
            if (walkTicks == 0 || age < delay)
            {
                x = from;
            }
            else if (age < delay + walkTicks)
            {
                float u = (age - delay) / (float)walkTicks;
                // 歩き出しと止まり際を少しゆっくりに。
                float eased = u * 0.7f + u * u * (3f - 2f * u) * 0.3f;
                x = from + (to - from) * eased;
                walking = !sliding;
                stepPhase = MathF.Abs(x - from);
            }
            else
            {
                x = to;
                sliding = false;
            }
            if (!(walkTicks > 0 && age >= delay && age < delay + walkTicks))
            {
                sliding = false;
            }
            float direction = to - from;
            if (MathF.Abs(direction) < 0.05f)
            {
                // 立ち止まっている区切りは、前の区切りで歩いた向きのまま。
                direction = from - PenguinTarget(j - 2, seed);
            }
            facing = direction < 0f ? -1 : 1;
            center = new Vector2(x, Muzzle.Y + HalfSize.Y);
        }

        /// <summary>
        /// アシカのビーチボール（水族館の屋外のペンギンの岩場。ユーザーの要望、2026-12-03）。周期 Period ごとの出番に、0〜Jitter の遅れ（種で
        /// 決まる）で始まる。初めの WarnTicks は予告（着地点〈範囲 BeamMin.X〜BeamMax.X の中から種で選ぶ。高さ BeamMin.Y の地面〉に警告の
        /// 印）で、アシカは鼻の上でボールを弾ませる。続く FlightTicks で、奥のアシカの鼻（Muzzle。奥行き Depth）から着地点へ山なりに飛び、
        /// 地面で跳ねて手前（カメラの側）へ BounceTicks 飛んで消える。遊ぶ面の近くにある間（着地の前後）だけ、触れた人を弾き返す。
        /// </summary>
        public static StageTrap BeachBall(Vector2 nose, float depth, float minX, float maxX, float groundY, float radius, int period, int jitter, int phase,
            int warnTicks, int flightTicks, int bounceTicks)
        {
            if (!float.IsFinite(nose.X) || !float.IsFinite(nose.Y) || !(depth > BeachBallPlaneDepth) || !float.IsFinite(depth) || !(maxX > minX)
                || !float.IsFinite(minX) || !float.IsFinite(maxX) || !float.IsFinite(groundY) || !(radius > 0f) || !float.IsFinite(radius)
                || period < 1 || jitter < 0 || warnTicks < 1 || flightTicks < 2 || bounceTicks < 2
                || warnTicks + flightTicks + bounceTicks + jitter > period)
            {
                throw new ArgumentException($"ビーチボールの値が不正（周期 {period}、遅れ {jitter}、予告 {warnTicks}、飛ぶ {flightTicks}、跳ねる {bounceTicks}）");
            }
            return new StageTrap(StageTrapKind.BeachBall)
            {
                Muzzle = nose,
                Range = depth,
                BeamMin = new Vector2(minX, groundY),
                BeamMax = new Vector2(maxX, groundY),
                HalfSize = new Vector2(radius, radius),
                Period = period,
                PhaseTicks = phase,
                CooldownTicks = jitter,
                ArmTicks = warnTicks,
                BlinkTicks = flightTicks,
                HoverTicks = bounceTicks,
            };
        }

        /// <summary>ビーチボールのアシカのいる奥行き（m。遊ぶ面は 0）。</summary>
        public float Depth => Range;

        /// <summary>ビーチボールの予告・飛ぶ・跳ねて消えるまでの長さ（ティック）。</summary>
        public int BallWarnTicks => ArmTicks;
        public int BallFlightTicks => BlinkTicks;
        public int BallBounceTicks => HoverTicks;

        /// <summary>ビーチボールの出番 1 回の長さ（ティック）。</summary>
        public int BallEventTicks => ArmTicks + BlinkTicks + HoverTicks;

        /// <summary>
        /// ティック tick にビーチボールの出番の最中なら true（出番が始まってからのティック age、着地点 target、ボールの中心 position〈z は奥行き。
        /// 遊ぶ面は 0、手前は負〉、予告の印を出すか warning、遊ぶ面の近くにあって当たるか live）。
        /// </summary>
        public bool TryGetBeachBall(int tick, int seed, out int age, out Vector2 target, out Vector3 position, out bool warning, out bool live)
        {
            age = 0;
            target = default;
            position = default;
            warning = false;
            live = false;
            if (Kind != StageTrapKind.BeachBall || Period <= 0)
            {
                return false;
            }
            long shifted = (long)tick + PhaseTicks;
            if (shifted < 0)
            {
                return false;
            }
            long latest = shifted / Period;
            for (long n = latest; n >= latest - 1 && n >= 1; n--)
            {
                int jitter = CooldownTicks <= 0 ? 0 : (int)(StageRandom.Hash(seed, BeachBallSalt, (int)n) % (uint)(CooldownTicks + 1));
                long elapsed = shifted - (n * Period + jitter);
                if (elapsed < 0 || elapsed >= BallEventTicks)
                {
                    continue;
                }
                age = (int)elapsed;
                float pick = StageRandom.Hash(seed, BeachBallSalt + 1, (int)n) / (float)uint.MaxValue;
                float groundY = BeamMin.Y;
                target = new Vector2(BeamMin.X + (BeamMax.X - BeamMin.X) * pick, groundY);
                float r = HalfSize.X;
                if (age < ArmTicks)
                {
                    // 予告: アシカの鼻の上で弾ませている。
                    warning = true;
                    position = new Vector3(Muzzle.X, Muzzle.Y + r, Range);
                    return true;
                }
                if (age < ArmTicks + BlinkTicks)
                {
                    float u = (age - ArmTicks) / (float)BlinkTicks;
                    float startY = Muzzle.Y + r;
                    float endY = groundY + r;
                    float apex = MathF.Max(startY, endY) + BeachBallApex;
                    // 山なり（始まりと終わりの高さを結ぶ線に、頂上が apex になる放物線を足す）。
                    float line = startY + (endY - startY) * u;
                    float lift = (apex - (startY + endY) * 0.5f) * 4f * u * (1f - u);
                    float z = Range * (1f - u);
                    position = new Vector3(Muzzle.X + (target.X - Muzzle.X) * u, line + lift, z);
                    warning = true;
                    live = z < BeachBallPlaneDepth;
                    return true;
                }
                // 跳ねて手前へ: 横の勢いは少しだけ残す。
                float s = (age - ArmTicks - BlinkTicks) / (float)SimTime.TicksPerSecond;
                float drift = (target.X - Muzzle.X) / (BlinkTicks / (float)SimTime.TicksPerSecond) * 0.2f;
                float y = groundY + r + BeachBallBounceUp * s - 0.5f * BeachBallGravity * s * s;
                position = new Vector3(target.X + drift * s, MathF.Max(groundY + r, y), -BeachBallBounceToward * s);
                live = position.Z > -BeachBallPlaneDepth;
                return true;
            }
            return false;
        }
    }
}
