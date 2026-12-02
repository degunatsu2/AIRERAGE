using System;
using System.Collections.Generic;
using System.Numerics;
using Airerage.Core.Common;
using Airerage.Core.Physics;

namespace Airerage.Core.Simulation
{
    /// <summary>
    /// 森の動物が出てくる予定（秋の森。2026-12-02 の要望: 不定期に、カワウソ・鹿・鳥のどれかが出てくる）。どの動物も同じ予定を使い、
    /// n 番目（1 から）の出番は、ティック n × Period − Phase に、試合の種で決まる 0〜Jitter の遅れを足した時に始まる。出番の動物は、Count
    /// 回ずつの組ごとに試合の種で並べ替えた順（どの動物も組に 1 回ずつ出る）。自分の番号 Slot の出番だけに出る。
    /// </summary>
    public readonly struct AnimalSchedule
    {
        public AnimalSchedule(int period, int jitter, int phase, int slot, int count)
        {
            Period = period;
            Jitter = jitter;
            Phase = phase;
            Slot = slot;
            Count = count;
        }

        public int Period { get; }

        public int Jitter { get; }

        public int Phase { get; }

        public int Slot { get; }

        public int Count { get; }
    }

    // 森の動物（カワウソ・鹿・鳥）の仕掛け。道のりはティック数と試合の種だけで決まる（状態を持たない）。
    public sealed partial class StageTrap
    {
        /// <summary>カワウソの木の実の重力（m/s²）と、飛んでいられる長さ（ティック）。</summary>
        public const float NutGravity = 26f;
        public const int NutMaxTicks = 180;

        /// <summary>木の実を投げる手の位置（座ったカワウソの体の中心から）。</summary>
        public static readonly Vector2 NutHand = new Vector2(0f, 0.55f);

        /// <summary>鳥のアクセサリ（アンカー）の位置（体の中心から。足から下げた飾り）。</summary>
        public static readonly Vector2 BirdAnchorOffset = new Vector2(0f, -1.3f);

        private const int AnimalSalt = 0xA417;
        private const int OtterSalt = 0x0773;
        private const int DeerSalt = 0xDEE5;
        private const int BirdSalt = 0xB12D;

        private AnimalSchedule _schedule;
        private Vector2[] _throws = new Vector2[0];
        private Vector2[][] _nutPaths = new Vector2[0][];
        private float[] _altitudes = new float[0];

        /// <summary>出番の長さ（ティック。動物が出てから消えるまで。木の実が飛び終わるまでを含む）。</summary>
        public int EventTicks { get; private set; }

        /// <summary>出番の予定。</summary>
        public AnimalSchedule Schedule => _schedule;

        /// <summary>カワウソ: 水から跳び出す所（川の中）。座る所は Muzzle。</summary>
        public Vector2 EmergeFrom { get; private set; }

        /// <summary>カワウソ: 跳び出してから座るまで・最初に投げるまで・投げる間隔（ティック）、投げる数、投げ終わってから潜るまで。</summary>
        public int LeapTicks { get; private set; }
        public int ThrowStartTicks { get; private set; }
        public int ThrowIntervalTicks { get; private set; }
        public int ThrowCount { get; private set; }
        public int DiveTicks { get; private set; }

        /// <summary>カワウソ: 投げ方の数（木の実の初速の候補）。</summary>
        public int ThrowPatterns => _throws.Length;

        /// <summary>カワウソ: 同時に飛んでいる木の実の数の上限（番号を使い回す）。</summary>
        public int NutSlots => ThrowIntervalTicks > 0 ? NutMaxTicks / ThrowIntervalTicks + 2 : 0;

        /// <summary>鹿: 奥から出てくる長さと、奥へ帰る長さ（ティック。この間は当たらない）。</summary>
        public int EnterTicks { get; private set; }
        public int ExitTicks { get; private set; }

        /// <summary>鳥: 飛ぶ高さの候補（出番ごとに種で選ぶ）と、横切る範囲（x −HalfSpan〜HalfSpan）。速さは Speed。</summary>
        public IReadOnlyList<float> Altitudes => _altitudes;
        public float HalfSpan { get; private set; }

        /// <summary>
        /// 鳥: 越える物（x ClearMinX〜ClearMaxX の上を、高さ ClearY より上で飛ぶ。手前 BirdClimbDistance m から少しずつ上がり、過ぎたら下がる。
        /// 大きな木を越えるアオサギのように）。ClearY が NaN なら越える物はない。
        /// </summary>
        public float ClearMinX { get; private set; }
        public float ClearMaxX { get; private set; }
        public float ClearY { get; private set; } = float.NaN;

        /// <summary>鳥が越える物の手前から上がり始める距離（m）。</summary>
        public const float BirdClimbDistance = 14f;

        /// <summary>森の動物か。</summary>
        public bool IsAnimal => Kind == StageTrapKind.Otter || Kind == StageTrapKind.Deer || Kind == StageTrapKind.Bird;

        /// <summary>
        /// カワウソ（川から跳び出し、川の中の石 seat に座って、木の実を投げ散らし、潜って帰る）。emergeFrom は水から跳び出す所、throws は木の実の
        /// 初速の候補（投げるたびに種で選ぶ）。leap は跳び出してから座るまで、throwStart は出てから最初に投げるまで、interval ごとに count 個
        /// 投げ、最後に投げてから dive で潜る（ティック）。木の実の半径 nutRadius・威力 power・吹き飛び knockback。道のりは Prepare で地形から。
        /// </summary>
        public static StageTrap Otter(Vector2 seat, Vector2 emergeFrom, IReadOnlyList<Vector2> throws, int leap, int throwStart, int interval, int count,
            int dive, float nutRadius, int power, float knockback, AnimalSchedule schedule)
        {
            if (!Finite(seat) || !Finite(emergeFrom) || throws == null || throws.Count < 1 || leap < 1 || throwStart < leap || interval < 1 || count < 1
                || dive < 1 || !(nutRadius > 0f) || float.IsInfinity(nutRadius) || power < 0 || !(knockback >= 0f))
            {
                throw new ArgumentException($"カワウソの値が不正です（石 {seat}、跳び出す所 {emergeFrom}、投げ方 {throws?.Count ?? 0}、跳ぶ {leap}、"
                    + $"最初 {throwStart}、間隔 {interval}、数 {count}、潜る {dive}、半径 {nutRadius}）");
            }
            var copy = new Vector2[throws.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                if (!Finite(throws[i]))
                {
                    throw new ArgumentException($"カワウソの {i} 番目の投げ方が不正です（{throws[i]}）");
                }
                copy[i] = throws[i];
            }
            var trap = new StageTrap(StageTrapKind.Otter)
            {
                Muzzle = seat,
                EmergeFrom = emergeFrom,
                _throws = copy,
                LeapTicks = leap,
                ThrowStartTicks = throwStart,
                ThrowIntervalTicks = interval,
                ThrowCount = count,
                DiveTicks = dive,
                HalfSize = new Vector2(nutRadius, nutRadius),
                Power = power,
                Knockback = knockback,
            };
            trap.EventTicks = throwStart + (count - 1) * interval + Math.Max(dive, NutMaxTicks);
            trap.SetSchedule(schedule);
            // 地形がなくても飛べるように、まず地形なしの道のりを作る（Prepare で地形に当たる所で切る）。
            trap.BuildNutPaths(null);
            return trap;
        }

        /// <summary>
        /// 鹿（奥の森から enter ティックで出てきて、跳ね方 courses のどれか〈出番ごとに種で選ぶ〉の着地点を順に跳ね回り、最後の点から exit
        /// ティックで奥へ帰る）。跳ねている間だけ当たる（体の半サイズ halfSize・威力 power・吹き飛び knockback）。着地点は体の中心。
        /// </summary>
        public static StageTrap Deer(IReadOnlyList<DonutCourse> courses, int enter, int exit, Vector2 halfSize, int power, float knockback, AnimalSchedule schedule)
        {
            if (courses == null || courses.Count < 1 || enter < 1 || exit < 1 || !Finite(halfSize) || !(halfSize.X > 0f) || !(halfSize.Y > 0f) || power < 0
                || !(knockback >= 0f))
            {
                throw new ArgumentException($"鹿の値が不正です（コース {courses?.Count ?? 0}、出てくる {enter}、帰る {exit}、大きさ {halfSize}）");
            }
            var points = new List<Vector2>();
            var starts = new int[courses.Count];
            var hops = new float[courses.Count];
            var paths = new Vector2[courses.Count][];
            var landingTicks = new int[courses.Count][];
            int longest = 0;
            for (int c = 0; c < courses.Count; c++)
            {
                DonutCourse course = courses[c];
                if (course.Landings == null || course.Landings.Count < 2 || !(course.Hop > 0f) || float.IsInfinity(course.Hop))
                {
                    throw new ArgumentException($"鹿の {c} 番目のコースが不正です（着地点 {course.Landings?.Count ?? 0}、跳ね {course.Hop}）");
                }
                starts[c] = points.Count;
                hops[c] = course.Hop;
                var rest = new List<Vector2>();
                for (int i = 0; i < course.Landings.Count; i++)
                {
                    if (!Finite(course.Landings[i]))
                    {
                        throw new ArgumentException($"鹿の {c} 番目のコースの {i} 番目の着地点が不正です（{course.Landings[i]}）");
                    }
                    points.Add(course.Landings[i]);
                    if (i > 0)
                    {
                        rest.Add(course.Landings[i]);
                    }
                }
                paths[c] = BuildHops(course.Landings[0], rest, course.Hop, DonutGravity, out landingTicks[c]);
                longest = Math.Max(longest, paths[c].Length);
            }
            var trap = new StageTrap(StageTrapKind.Deer)
            {
                Muzzle = courses[0].Landings[0],
                _waypoints = points.ToArray(),
                _courseStarts = starts,
                _courseHops = hops,
                _coursePaths = paths,
                _courseLandingTicks = landingTicks,
                EnterTicks = enter,
                ExitTicks = exit,
                HalfSize = halfSize,
                Power = power,
                Knockback = knockback,
            };
            trap.EventTicks = enter + longest + exit;
            trap.SetSchedule(schedule);
            return trap;
        }

        /// <summary>
        /// 鳥（ステージの外の一方〈x −halfSpan か halfSpan〉から逆の外へ、速さ speed で横切る。高さは altitudes から出番ごとに種で選び、
        /// 向きも種で決まる）。足から下げたアクセサリ（体の中心 + BirdAnchorOffset）がアンカー（半径 anchorRadius。ワイヤーがつながり、一緒に
        /// 運ばれる）。体には当たりがない。
        /// </summary>
        public static StageTrap Bird(IReadOnlyList<float> altitudes, float halfSpan, float speed, float anchorRadius, AnimalSchedule schedule,
            float clearMinX = 0f, float clearMaxX = 0f, float clearY = float.NaN)
        {
            if (altitudes == null || altitudes.Count < 1 || !(halfSpan > 0f) || float.IsInfinity(halfSpan) || !(speed > 0f) || float.IsInfinity(speed)
                || !(anchorRadius > 0f) || float.IsInfinity(anchorRadius))
            {
                throw new ArgumentException($"鳥の値が不正です（高さ {altitudes?.Count ?? 0}、範囲 {halfSpan}、速さ {speed}、半径 {anchorRadius}）");
            }
            var copy = new float[altitudes.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                if (float.IsNaN(altitudes[i]) || float.IsInfinity(altitudes[i]))
                {
                    throw new ArgumentException($"鳥の {i} 番目の高さが不正です（{altitudes[i]}）");
                }
                copy[i] = altitudes[i];
            }
            var trap = new StageTrap(StageTrapKind.Bird)
            {
                Muzzle = new Vector2(0f, copy[0]),
                _altitudes = copy,
                HalfSpan = halfSpan,
                Speed = speed,
                HalfSize = new Vector2(anchorRadius, anchorRadius),
                ClearMinX = MathF.Min(clearMinX, clearMaxX),
                ClearMaxX = MathF.Max(clearMinX, clearMaxX),
                ClearY = float.IsInfinity(clearY) ? float.NaN : clearY,
            };
            trap.EventTicks = (int)MathF.Ceiling(2f * halfSpan / speed * SimTime.TicksPerSecond);
            trap.SetSchedule(schedule);
            return trap;
        }

        private void SetSchedule(AnimalSchedule schedule)
        {
            if (schedule.Period < 1 || schedule.Jitter < 0 || schedule.Phase < 0 || schedule.Count < 1 || schedule.Slot < 0 || schedule.Slot >= schedule.Count)
            {
                throw new ArgumentException($"{Kind} の予定が不正です（周期 {schedule.Period}、遅れ {schedule.Jitter}、ずれ {schedule.Phase}、"
                    + $"番号 {schedule.Slot}/{schedule.Count}）");
            }
            if (EventTicks + schedule.Jitter > schedule.Period)
            {
                throw new ArgumentException($"{Kind} の出番（{EventTicks} ティック）が周期 {schedule.Period} − 遅れ {schedule.Jitter} より長い（次の出番と重なる）");
            }
            _schedule = schedule;
            Period = schedule.Period;
            PhaseTicks = schedule.Phase % schedule.Period;
        }

        /// <summary>n 番目（1 から）の出番がだれか（予定の番号。Count 回ずつの組ごとに、試合の種で並べ替えた順）。</summary>
        public static int AnimalOf(AnimalSchedule schedule, long n, int seed)
        {
            int count = schedule.Count;
            if (count <= 1)
            {
                return 0;
            }
            long round = (n - 1) / count;
            int position = (int)((n - 1) % count);
            // Fisher–Yates（組ごとの種の数で並べ替える）。
            Span<int> order = stackalloc int[count];
            for (int i = 0; i < count; i++)
            {
                order[i] = i;
            }
            for (int i = count - 1; i > 0; i--)
            {
                int j = (int)(StageRandom.Hash(seed, AnimalSalt, (int)(round * 16 + i)) % (uint)(i + 1));
                int t = order[i];
                order[i] = order[j];
                order[j] = t;
            }
            return order[position];
        }

        /// <summary>n 番目の出番の始まり（予定の始まりから数えたティック。Phase を足したティック）。</summary>
        private static long AnimalStart(AnimalSchedule schedule, long n, int seed)
        {
            int jitter = schedule.Jitter <= 0 ? 0 : (int)(StageRandom.Hash(seed, AnimalSalt + 1, (int)n) % (uint)(schedule.Jitter + 1));
            return n * schedule.Period + jitter;
        }

        /// <summary>
        /// ティック tick に、この動物が出番の最中なら true（出てからのティック age と、何番目の出番か index）。
        /// </summary>
        public bool TryGetAnimalEvent(int tick, int seed, out int age, out long index)
        {
            age = 0;
            index = 0;
            if (!IsAnimal || _schedule.Period <= 0)
            {
                return false;
            }
            long shifted = (long)tick + PhaseTicks;
            if (shifted < 0)
            {
                return false;
            }
            long latest = shifted / _schedule.Period;
            for (long n = latest; n >= latest - 1 && n >= 1; n--)
            {
                if (AnimalOf(_schedule, n, seed) != _schedule.Slot)
                {
                    continue;
                }
                long elapsed = shifted - AnimalStart(_schedule, n, seed);
                if (elapsed >= 0 && elapsed < EventTicks)
                {
                    age = (int)elapsed;
                    index = n;
                    return true;
                }
            }
            return false;
        }

        // ---- カワウソ ----

        /// <summary>
        /// カワウソの番号 slot の木の実の、ティック tick の位置と速度（飛んでいる間だけ true）。何番目に投げたか throwIndex と、出てからの
        /// ティック nutAge も返す。投げ方は出番と何個目かで種から選ぶ。
        /// </summary>
        public bool TryGetNut(int tick, int seed, int slot, out Vector2 position, out Vector2 velocity, out int throwIndex, out int nutAge)
        {
            position = Muzzle;
            velocity = Vector2.Zero;
            throwIndex = -1;
            nutAge = 0;
            if (Kind != StageTrapKind.Otter || slot < 0 || slot >= NutSlots || !TryGetAnimalEvent(tick, seed, out int age, out long n))
            {
                return false;
            }
            int sinceFirst = age - ThrowStartTicks;
            if (sinceFirst < 0)
            {
                return false;
            }
            int latest = Math.Min(ThrowCount - 1, sinceFirst / ThrowIntervalTicks);
            int j = latest - ((((latest - slot) % NutSlots) + NutSlots) % NutSlots);
            if (j < 0)
            {
                return false;
            }
            nutAge = sinceFirst - j * ThrowIntervalTicks;
            Vector2[] path = _nutPaths[NutPattern(n, j, seed)];
            if (nutAge >= path.Length)
            {
                return false;
            }
            throwIndex = j;
            position = path[nutAge];
            velocity = nutAge > 0 ? (path[nutAge] - path[nutAge - 1]) * SimTime.TicksPerSecond : _throws[NutPattern(n, j, seed)];
            return true;
        }

        /// <summary>n 番目の出番の j 個目の木の実の投げ方（試合の種で決まる）。</summary>
        public int NutPattern(long n, int j, int seed)
        {
            return (int)(StageRandom.Hash(seed, OtterSalt, (int)(n * 64 + j)) % (uint)_throws.Length);
        }

        /// <summary>投げ方 pattern の木の実の道のり（表示の確かめ用）。</summary>
        public IReadOnlyList<Vector2> NutPath(int pattern)
        {
            return pattern >= 0 && pattern < _nutPaths.Length ? _nutPaths[pattern] : Array.Empty<Vector2>();
        }

        // 木の実の道のり: 手から投げ方の初速で、重力 NutGravity の放物線。地形に当たったらそこで終わる（terrain が null なら当たらない）。
        // ステージの下（y −30 より下）・横（|x| 120 より外）へ出ても終わる。
        private void BuildNutPaths(ICollisionQuery terrain)
        {
            _nutPaths = new Vector2[_throws.Length][];
            var half = new Vector3(HalfSize.X, HalfSize.Y, 0.5f);
            float dt = SimTime.DeltaTime;
            for (int p = 0; p < _throws.Length; p++)
            {
                var path = new List<Vector2>();
                Vector2 position = Muzzle + NutHand;
                Vector2 velocity = _throws[p];
                path.Add(position);
                for (int t = 1; t < NutMaxTicks; t++)
                {
                    velocity.Y -= NutGravity * dt;
                    Vector2 delta = velocity * dt;
                    if (terrain != null && terrain.SweepBox(new Vector3(position, 0f), half, new Vector3(delta, 0f), out CastHit hit))
                    {
                        float length = delta.Length();
                        position += length > 1e-6f ? delta * (hit.Distance / length) : Vector2.Zero;
                        path.Add(position);
                        break;
                    }
                    position += delta;
                    path.Add(position);
                    if (position.Y < -30f || MathF.Abs(position.X) > 120f)
                    {
                        break;
                    }
                }
                _nutPaths[p] = path.ToArray();
            }
        }

        // ---- 鹿 ----

        /// <summary>
        /// 鹿のティック tick の様子: 出てからのティック age・コース course・体の中心・速度、跳ねている（当たる）か onPlane。出番でなければ false。
        /// 出てくる間は最初の着地点に、帰る間は最後の着地点にいる（奥行きの動きは表示が決める）。
        /// </summary>
        public bool TryGetDeer(int tick, int seed, out int age, out int course, out Vector2 position, out Vector2 velocity, out bool onPlane)
        {
            age = 0;
            course = 0;
            position = Muzzle;
            velocity = Vector2.Zero;
            onPlane = false;
            if (Kind != StageTrapKind.Deer || !TryGetAnimalEvent(tick, seed, out age, out long n))
            {
                return false;
            }
            course = _coursePaths.Length <= 1 ? 0 : (int)(StageRandom.Hash(seed, DeerSalt, (int)n) % (uint)_coursePaths.Length);
            Vector2[] path = _coursePaths[course];
            int hop = age - EnterTicks;
            if (hop < 0)
            {
                position = path[0];
                return true;
            }
            if (hop >= path.Length + ExitTicks)
            {
                return false;
            }
            if (hop >= path.Length)
            {
                position = path[path.Length - 1];
                return true;
            }
            position = path[hop];
            velocity = hop > 0 ? (path[hop] - path[hop - 1]) * SimTime.TicksPerSecond : Vector2.Zero;
            onPlane = true;
            return true;
        }

        /// <summary>鹿のコース course の着地のティック（跳ね始めから数える。表示の着地の動きに使う）。</summary>
        public IReadOnlyList<int> DeerLandingTicks(int course)
        {
            return course >= 0 && course < _courseLandingTicks.Length ? _courseLandingTicks[course] : Array.Empty<int>();
        }

        /// <summary>鹿のコース course の跳ねている道のりのティック数。</summary>
        public int DeerPathLength(int course)
        {
            return course >= 0 && course < _coursePaths.Length ? _coursePaths[course].Length : 0;
        }

        // ---- 鳥 ----

        /// <summary>
        /// 鳥のティック tick の様子: 出てからのティック age・体の中心・速度・向き direction（+1 で右へ、−1 で左へ）。出番でなければ false。
        /// 高さは出番ごとに種で選び、羽ばたきに合わせて少し上下する（周期 2.4 秒・±0.35m）。
        /// </summary>
        public bool TryGetBird(int tick, int seed, out int age, out Vector2 body, out Vector2 velocity, out int direction)
        {
            body = Muzzle;
            velocity = Vector2.Zero;
            direction = 1;
            if (Kind != StageTrapKind.Bird || !TryGetAnimalEvent(tick, seed, out age, out long n))
            {
                age = 0;
                return false;
            }
            uint h = StageRandom.Hash(seed, BirdSalt, (int)n);
            direction = (h & 1u) == 0u ? 1 : -1;
            float altitude = _altitudes[(int)((h >> 1) % (uint)_altitudes.Length)];
            body = BirdAt(age, direction, altitude);
            Vector2 before = BirdAt(age - 1, direction, altitude);
            velocity = (body - before) * SimTime.TicksPerSecond;
            return true;
        }

        private Vector2 BirdAt(int age, int direction, float altitude)
        {
            float t = age * SimTime.DeltaTime;
            float x = -direction * HalfSpan + direction * Speed * t;
            float bob = 0.35f * MathF.Sin(t * (2f * MathF.PI / 2.4f));
            float y = altitude;
            if (!float.IsNaN(ClearY) && ClearY > altitude)
            {
                // 越える物の上では ClearY まで上がる（手前 BirdClimbDistance m から、なめらかに）。
                float outside = x < ClearMinX ? ClearMinX - x : x > ClearMaxX ? x - ClearMaxX : 0f;
                float f = MathF.Max(0f, 1f - outside / BirdClimbDistance);
                f = f * f * (3f - 2f * f);
                y += (ClearY - altitude) * f;
            }
            return new Vector2(x, y + bob);
        }

        // ---- アンカー（ドーナツ・鳥のアクセサリ）----

        /// <summary>ワイヤーがつながる動く物の数（ドーナツの番号の数、鳥は 1、ほかは 0）。</summary>
        public int CarrierSlots => Kind == StageTrapKind.DonutFryer ? DonutSlots : Kind == StageTrapKind.Bird ? 1 : 0;

        /// <summary>
        /// ワイヤーがつながる動く物（ドーナツ・鳥のアクセサリ）の、番号 slot のティック tick の位置。出てからのティック age も返す。
        /// </summary>
        public bool TryGetCarrier(int tick, int seed, int slot, out int age, out Vector2 position)
        {
            if (Kind == StageTrapKind.DonutFryer)
            {
                return TryGetDonut(tick, seed, slot, out age, out position, out _);
            }
            if (Kind == StageTrapKind.Bird && slot == 0 && TryGetBird(tick, seed, out age, out Vector2 body, out _, out _))
            {
                position = body + BirdAnchorOffset;
                return true;
            }
            age = 0;
            position = Muzzle;
            return false;
        }
    }
}
