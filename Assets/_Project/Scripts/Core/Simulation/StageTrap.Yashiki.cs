using System;
using System.Numerics;
using Airerage.Core.Common;

namespace Airerage.Core.Simulation
{
    // からくり屋敷の仕掛け（2026-12-08 の要望）: 右の訓練場の木人と、庭の池で跳ねる鯉。木人の揺れと飛ぶ体は状態（StageState.DummyOf）で、
    // 進め方と当たりは StageTraps（StepDummies・StrikeDummies）。鯉の道のりはティック数と試合の種だけで決まる（状態を持たない）。
    public sealed partial class StageTrap
    {
        // ---- 木人 ----

        /// <summary>
        /// 木人の揺れのばね（傾きに対する戻す強さ。rad/s² / rad）と減衰（1/s）【仮】。固有の速さは √60 ≈ 7.7 rad/s（約 1.2 回/秒）で、
        /// 数回揺れて止まる。地面に立てた木の柱（地樁）がしなって戻る動き。
        /// </summary>
        public const float DummySpring = 60f;
        public const float DummyDamping = 2.4f;

        /// <summary>攻撃の吹き飛び 1 m/s あたりに足す揺れの速さ（rad/s）と、傾きの上限（rad）【仮】。</summary>
        public const float DummySwingPerKnockback = 0.1f;
        public const float DummyMaxAngle = 0.6f;

        /// <summary>折れて飛ぶ体の重力（m/s²。キャラクターと同じ）・地形での跳ね返り・跳ねたときに残る横の速さの割合【仮】。</summary>
        public const float DummyGravity = 30f;
        public const float DummyRestitution = 0.3f;
        public const float DummyBounceFriction = 0.6f;

        /// <summary>折れて飛ぶ体が当たる速さの下限（m/s）と、飛ぶ体の回る速さ（rad/s。吹き飛び 1 m/s あたり）【仮】。</summary>
        public const float DummyMinHarmSpeed = 7f;
        public const float DummyTumblePerKnockback = 0.35f;

        /// <summary>
        /// 木人（からくり屋敷の右の訓練場。2026-12-08 の要望）。foot は根元（地面の高さ）、halfSize は体（幹と腕）の半分の大きさ。
        /// 吹き飛びが breakKnockback（m/s）以上の攻撃で根元から折れ、repairTicks で直る。
        /// </summary>
        public static StageTrap WoodenDummy(Vector2 foot, Vector2 halfSize, float breakKnockback, int repairTicks)
        {
            if (!float.IsFinite(foot.X) || !float.IsFinite(foot.Y) || !(halfSize.X > 0f) || !(halfSize.Y > 0f) || !float.IsFinite(halfSize.X)
                || !float.IsFinite(halfSize.Y) || !(breakKnockback > 0f) || !float.IsFinite(breakKnockback) || repairTicks < SimTime.TicksPerSecond)
            {
                throw new ArgumentException($"木人の値が不正（根元 {foot}、体 {halfSize}、折れる吹き飛び {breakKnockback}、直るまで {repairTicks}）");
            }
            return new StageTrap(StageTrapKind.WoodenDummy)
            {
                Muzzle = foot,
                HalfSize = halfSize,
                Knockback = breakKnockback,
                Period = repairTicks,
            };
        }

        /// <summary>木人の根元（地面の高さ）・立っているときの体の中心・折れる吹き飛び（m/s）・直るまで（ティック）。</summary>
        public Vector2 DummyFoot => Muzzle;
        public Vector2 DummyRestCenter => new Vector2(Muzzle.X, Muzzle.Y + HalfSize.Y);
        public float BreakKnockback => Knockback;
        public int RepairTicks => Period;

        /// <summary>
        /// 立っている木人の、傾き angle（rad。正は上が +x へ）のときの体の中心（根元を軸に回る）。当たりの箱は回さず、中心だけ動かす。
        /// </summary>
        public Vector2 DummyCenterAt(float angle)
        {
            return new Vector2(Muzzle.X + MathF.Sin(angle) * HalfSize.Y, Muzzle.Y + MathF.Cos(angle) * HalfSize.Y);
        }

        // ---- 鯉 ----

        /// <summary>鯉の出番（間隔・跳ねる所・向き）を選ぶ乱数の種の混ぜ物。</summary>
        private const int KoiSalt = 0xC017;

        /// <summary>
        /// 鯉が 1 回の跳ねで横へ進む距離（m）。鯉は池の手前から奥へ（橋を越えて）跳ねるので、横から見るとほぼ真上へ跳ねて少し横へ流れる。
        /// </summary>
        public const float KoiDrift = 1.6f;

        /// <summary>
        /// 跳ねる鯉（からくり屋敷の庭の池。2026-12-08 の要望）。west と east は池の水面の端（出番ごとに、この間のどこから跳ねるかと、
        /// 左右どちらへ KoiDrift 流れるかを種で選ぶ）、apex は水面からの跳ねの高さ（m）、halfSize は体の半分の大きさ。出番は firstTicks の
        /// 後から、minTicks〜maxTicks のランダムな間隔（種で決まる）。出番の初めの warnTicks は予告（跳ね出す所の水面に警告の印と波紋）、
        /// 続く leapTicks で跳ねる。跳ねている真ん中の半分（KoiCrossing）に体に当たった人は吹き飛び（knockback m/s）、power 枚のコインを落とす。
        /// </summary>
        public static StageTrap Koi(Vector2 west, Vector2 east, float apex, Vector2 halfSize, int firstTicks, int minTicks, int maxTicks, int warnTicks,
            int leapTicks, int power, float knockback)
        {
            if (!float.IsFinite(west.X) || !float.IsFinite(west.Y) || !float.IsFinite(east.X) || !float.IsFinite(east.Y) || !(east.X - west.X > KoiDrift * 2f + 0.5f)
                || !(apex > 0f) || !float.IsFinite(apex) || !(halfSize.X > 0f) || !(halfSize.Y > 0f) || firstTicks < 0 || minTicks < 1
                || maxTicks < minTicks || warnTicks < 1 || leapTicks < 2 || warnTicks + leapTicks > minTicks || power < 0 || !(knockback > 0f))
            {
                throw new ArgumentException($"鯉の値が不正（{west}〜{east}、高さ {apex}、間隔 {minTicks}〜{maxTicks}、予告 {warnTicks}、跳ねる {leapTicks}）");
            }
            return new StageTrap(StageTrapKind.Koi)
            {
                Muzzle = west,
                BeamMin = west,
                BeamMax = east,
                Range = apex,
                HalfSize = halfSize,
                PhaseTicks = firstTicks,
                RespawnMinTicks = minTicks,
                RespawnMaxTicks = maxTicks,
                ArmTicks = warnTicks,
                BlinkTicks = leapTicks,
                Power = power,
                Knockback = knockback,
            };
        }

        /// <summary>鯉の予告と跳ねる長さ（ティック）。</summary>
        public int KoiWarnTicks => ArmTicks;
        public int KoiLeapTicks => BlinkTicks;

        /// <summary>
        /// 出番が始まってから age ティックの鯉が、遊ぶ面（橋の上）を横切っていて当たるか。鯉は池の手前の水面から跳ね、橋を越えて奥の水面へ
        /// 落ちる（横から見るとほぼ真上へ跳ねる）。遊ぶ面を横切るのは跳ねている間の真ん中の半分（頂上の前後）だけなので、当たるのもその間だけ
        /// （判定は見た目に合わせる。手前と奥の水面の近くでは当たらない）。
        /// </summary>
        public bool KoiCrossing(int age)
        {
            int leap = age - ArmTicks;
            return leap >= BlinkTicks / 4 && leap < BlinkTicks - BlinkTicks / 4;
        }

        /// <summary>出番 n（0 から）の始まりのティック（firstTicks の後から、ランダムな間隔を足していく）。</summary>
        private long KoiEventStart(long n, int seed)
        {
            long start = PhaseTicks;
            for (long i = 0; i <= n; i++)
            {
                start += KoiInterval(i, seed);
            }
            return start;
        }

        private int KoiInterval(long n, int seed)
        {
            int span = RespawnMaxTicks - RespawnMinTicks;
            return RespawnMinTicks + (span <= 0 ? 0 : (int)(StageRandom.Hash(seed, KoiSalt, (int)n) % (uint)(span + 1)));
        }

        /// <summary>
        /// ティック tick に鯉の出番の最中なら true: 出番が始まってからのティック age、跳ね出す所 from と着水する所 to、体の中心 position・
        /// 速度 velocity、予告の間か warning、跳ねていて当たるか airborne。間隔は最短でも予告と跳ねる長さより長いので、出番は重ならない。
        /// </summary>
        public bool TryGetKoi(int tick, int seed, out int age, out Vector2 from, out Vector2 to, out Vector2 position, out Vector2 velocity,
            out bool warning, out bool airborne)
        {
            age = 0;
            from = BeamMin;
            to = BeamMax;
            position = BeamMin;
            velocity = Vector2.Zero;
            warning = false;
            airborne = false;
            if (Kind != StageTrapKind.Koi || tick < 0)
            {
                return false;
            }
            // いちばん最近に始まった出番を探す（試合の長さなら数回〜十数回。トレーニングで長く遊んでも、間隔は 20 秒以上）。
            long start = PhaseTicks;
            long n = -1;
            while (true)
            {
                long next = start + KoiInterval(n + 1, seed);
                if (next > tick)
                {
                    break;
                }
                start = next;
                n++;
            }
            if (n < 0)
            {
                return false;
            }
            long elapsed = tick - start;
            if (elapsed >= ArmTicks + BlinkTicks)
            {
                return false;
            }
            age = (int)elapsed;
            bool eastward = (StageRandom.Hash(seed, KoiSalt + 1, (int)n) & 1u) == 0u;
            // 跳ね出す所（端から KoiDrift の内側のどこか。種から 1/65536 刻み）。
            float span = BeamMax.X - BeamMin.X - KoiDrift * 2f;
            float pick = (StageRandom.Hash(seed, KoiSalt + 2, (int)n) & 0xFFFFu) / 65535f;
            float x0 = BeamMin.X + KoiDrift + span * pick;
            from = new Vector2(x0, BeamMin.Y);
            to = new Vector2(x0 + (eastward ? KoiDrift : -KoiDrift), BeamMax.Y);
            if (age < ArmTicks)
            {
                warning = true;
                position = from;
                return true;
            }
            float duration = BlinkTicks / (float)SimTime.TicksPerSecond;
            float u = (age - ArmTicks) / (float)BlinkTicks;
            float top = MathF.Max(from.Y, to.Y) + Range;
            // 2 点を結ぶ線に、頂上が top になる放物線を足す（速さは道のりの微分）。
            float mid = (from.Y + to.Y) * 0.5f;
            float lift = (top - mid) * 4f * u * (1f - u);
            position = new Vector2(from.X + (to.X - from.X) * u, from.Y + (to.Y - from.Y) * u + lift);
            velocity = new Vector2((to.X - from.X) / duration, ((to.Y - from.Y) + (top - mid) * 4f * (1f - 2f * u)) / duration);
            airborne = true;
            return true;
        }

        /// <summary>ティック tick より後（tick を含む）で最初に鯉の出番が始まるティック（告知の表示に使う）。</summary>
        public int NextKoiTick(int tick, int seed)
        {
            long start = PhaseTicks;
            for (long n = 0; ; n++)
            {
                start += KoiInterval(n, seed);
                if (start >= tick)
                {
                    return (int)Math.Min(int.MaxValue, start);
                }
            }
        }

        /// <summary>出番 n（0 から）の始まりのティック（表示とテスト）。</summary>
        public int KoiStartOf(int n, int seed)
        {
            return (int)Math.Min(int.MaxValue, KoiEventStart(n, seed));
        }
    }
}
