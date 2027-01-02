using System;
using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Simulation;
using UnityEngine;
using NVector2 = System.Numerics.Vector2;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// シーンに置くステージの仕掛け（Core の StageTrap。ユーザーの要望、2026-10-26）。赤外線は、この物体の位置が赤外線の範囲の中心で、
    /// 発射口は中心からのずれ。ピッチャーマシンは、この物体の位置が発射口。見た目は StageTrapView。値はシーンを作るコード（エディタの
    /// ビルダー）で決める【仮】。
    /// </summary>
    public sealed class StageTrapAuthoring : MonoBehaviour
    {
        [SerializeField] private StageTrapKind _kind = StageTrapKind.Tripwire;

        [Header("共通")]
        [Tooltip("当たったときに落とすコインの枚数（威力）")]
        [SerializeField] private int _power = 10;
        [Tooltip("吹き飛ばす速さ（m/s）")]
        [SerializeField] private float _knockback = 20f;

        [Header("赤外線とミサイル")]
        [Tooltip("赤外線の範囲の大きさ（m）")]
        [SerializeField] private Vector2 _beamSize = new Vector2(20f, 0.3f);
        [Tooltip("発射口の、範囲の中心からのずれ（m）")]
        [SerializeField] private Vector2 _muzzleOffset = new Vector2(-10f, 0f);
        [Tooltip("ミサイルの向き")]
        [SerializeField] private Vector2 _direction = Vector2.right;
        [Tooltip("ミサイルの速さ（m/s）と飛ぶ距離（m）")]
        [SerializeField] private float _speed = 40f;
        [SerializeField] private float _range = 20f;
        [Tooltip("触れてから撃つまで（秒。予告）と、飛び終わってからまた撃てるまで（秒）")]
        [SerializeField] private float _armSeconds = 0.5f;
        [SerializeField] private float _cooldownSeconds = 3f;
        [Tooltip("ミサイルの大きさ（m）")]
        [SerializeField] private Vector2 _missileSize = new Vector2(1.4f, 0.5f);

        [Header("ピッチャーマシン")]
        [Tooltip("打ち出す速度（m/s）")]
        [SerializeField] private Vector2 _launchVelocity = new Vector2(14f, 14f);
        [Tooltip("周期とずれ（秒）")]
        [SerializeField] private float _periodSeconds = 20f;
        [SerializeField] private float _phaseSeconds;
        [Tooltip("ボールの半径（m）")]
        [SerializeField] private float _radius = 0.35f;
        [Tooltip("当たる速さの下限（m/s）")]
        [SerializeField] private float _minHitSpeed = 6f;
        [Tooltip("止まってから消えるまでの点滅（秒）")]
        [SerializeField] private float _blinkSeconds = 1.5f;

        [Header("ドーナツフライヤー（着地点は _waypoints にコースの順に並べる。周期とずれは _periodSeconds・_phaseSeconds、半径は _radius）")]
        [Tooltip("コースごとの着地点の数（_waypoints の前から順に）と、跳ねの高さ（m）")]
        [SerializeField] private int[] _courseLengths = new int[0];
        [SerializeField] private float[] _courseHops = new float[0];

        [Header("鬼火の輪")]
        [Tooltip("飛び回る地点（ワールドの位置）")]
        [SerializeField] private Vector2[] _waypoints = new Vector2[0];
        [Tooltip("地点で漂う長さ（秒）・輪の大きさ（m）・渡すコインの枚数・また現れるまで（秒。最短と最長）。速さは _speed")]
        [SerializeField] private float _hoverSeconds = 1f;
        [SerializeField] private Vector2 _ringSize = new Vector2(2.4f, 3f);
        [SerializeField] private int _reward = 30;
        [SerializeField] private float _respawnMinSeconds = 20f;
        [SerializeField] private float _respawnMaxSeconds = 30f;

        [Header("森の動物（カワウソ・鹿・鳥。2026-12-02）")]
        [Tooltip("出番の周期・遅れ（0〜この秒）・ずれ（秒）と、動物の番号と数（同じ予定を使う動物は同じ周期・遅れ・ずれ・数にする）")]
        [SerializeField] private float _animalPeriodSeconds = 24f;
        [SerializeField] private float _animalJitterSeconds = 6f;
        [SerializeField] private float _animalPhaseSeconds;
        [SerializeField] private int _animalSlot;
        [SerializeField] private int _animalCount = 3;
        [Tooltip("カワウソ: 水から跳び出す所（座る所はこの物体の位置）と、木の実の初速の候補")]
        [SerializeField] private Vector2 _emergeFrom = new Vector2(-3f, -3.5f);
        [SerializeField] private Vector2[] _throws = new Vector2[0];
        [SerializeField] private float _leapSeconds = 1f;
        [SerializeField] private float _throwStartSeconds = 1.6f;
        [SerializeField] private float _throwIntervalSeconds = 0.75f;
        [SerializeField] private int _throwCount = 12;
        [SerializeField] private float _diveSeconds = 1f;
        [Tooltip("鹿: 奥から出てくる長さと帰る長さ（秒）、体の大きさ（当たり）。跳ね方は着地点・コースの数・跳ねの高さ")]
        [SerializeField] private float _enterSeconds = 1.5f;
        [SerializeField] private float _exitSeconds = 1.5f;
        [SerializeField] private Vector2 _bodySize = new Vector2(1.8f, 1.8f);
        [Tooltip("鳥: 飛ぶ高さの候補、横切る範囲の半分、越える物（x の範囲と高さ。高さが 0 以下ならなし）")]
        [SerializeField] private float[] _altitudes = new float[0];
        [SerializeField] private float _halfSpan = 76f;
        [SerializeField] private Vector2 _clearRangeX;
        [SerializeField] private float _clearY;
        [Tooltip("ペンギン・ビーチボール: 歩く・着地する x の範囲。ペンギンはこの物体の位置が最初にいる所（y は足元）、体の大きさは _bodySize、"
            + "歩く速さは _speed、行き先を選び直す区切りは _periodSeconds")]
        [SerializeField] private Vector2 _rangeX = new Vector2(-5f, 5f);
        [Tooltip("ビーチボール: この物体の位置がアシカの鼻。奥行き（m）、着地する地面の高さ、出番の遅れの最大、予告・飛ぶ・跳ねて消えるまで（秒）")]
        [SerializeField] private float _depth = 9f;
        [SerializeField] private float _groundY;
        [SerializeField] private float _jitterSeconds = 6f;
        [SerializeField] private float _warnSeconds = 1.5f;
        [SerializeField] private float _flightSeconds = 1.2f;
        [SerializeField] private float _bounceSeconds = 1.2f;

        [Header("からくり屋敷の鯉（2026-12-08。跳ね出す西の点はこの物体の位置）")]
        [Tooltip("跳ねる東の点（水面）と、2 点の高いほうからの跳ねの高さ（m）。体の大きさは _bodySize、最初の出番までは _phaseSeconds、"
            + "間隔は _respawnMinSeconds〜_respawnMaxSeconds、予告は _warnSeconds、跳ねる長さは _flightSeconds")]
        [SerializeField] private Vector2 _koiEast = new Vector2(6f, -0.8f);
        [SerializeField] private float _koiApex = 4f;

        public StageTrapKind Kind => _kind;
        public Vector2 BeamSize => _beamSize;
        public Vector2 MuzzleOffset => _muzzleOffset;
        public Vector2 Direction => _direction;
        public float Radius => _radius;
        public Vector2 MissileSize => _missileSize;
        public Vector2 RingSize => _ringSize;

        /// <summary>赤外線とミサイルにする（シーンのビルダー用）。</summary>
        public void ConfigureTripwire(Vector2 beamSize, Vector2 muzzleOffset, Vector2 direction, float speed, float range, int power, float knockback,
            float armSeconds, float cooldownSeconds, Vector2 missileSize)
        {
            _kind = StageTrapKind.Tripwire;
            _beamSize = beamSize;
            _muzzleOffset = muzzleOffset;
            _direction = direction;
            _speed = speed;
            _range = range;
            _power = power;
            _knockback = knockback;
            _armSeconds = armSeconds;
            _cooldownSeconds = cooldownSeconds;
            _missileSize = missileSize;
        }

        /// <summary>ピッチャーマシンにする（シーンのビルダー用）。</summary>
        public void ConfigurePitcher(Vector2 launchVelocity, float periodSeconds, float phaseSeconds, float radius, int power, float knockback,
            float minHitSpeed, float blinkSeconds)
        {
            _kind = StageTrapKind.Pitcher;
            _launchVelocity = launchVelocity;
            _periodSeconds = periodSeconds;
            _phaseSeconds = phaseSeconds;
            _radius = radius;
            _power = power;
            _knockback = knockback;
            _minHitSpeed = minHitSpeed;
            _blinkSeconds = blinkSeconds;
        }

        /// <summary>鬼火の輪にする（シーンのビルダー用。waypoints はワールドの位置）。</summary>
        public void ConfigureWispRing(Vector2[] waypoints, float speed, float hoverSeconds, Vector2 ringSize, int reward, float respawnMinSeconds,
            float respawnMaxSeconds)
        {
            _kind = StageTrapKind.WispRing;
            _waypoints = waypoints;
            _speed = speed;
            _hoverSeconds = hoverSeconds;
            _ringSize = ringSize;
            _reward = reward;
            _respawnMinSeconds = respawnMinSeconds;
            _respawnMaxSeconds = respawnMaxSeconds;
        }

        /// <summary>
        /// ドーナツフライヤーにする（シーンのビルダー用）。物体の位置が出口。landings はコースの着地点をコースの順に並べたもの、
        /// courseLengths はコースごとの着地点の数、courseHops はコースごとの跳ねの高さ。
        /// </summary>
        public void ConfigureDonutFryer(Vector2[] landings, int[] courseLengths, float[] courseHops, float periodSeconds, float phaseSeconds, float radius)
        {
            _kind = StageTrapKind.DonutFryer;
            _waypoints = landings;
            _courseLengths = courseLengths;
            _courseHops = courseHops;
            _periodSeconds = periodSeconds;
            _phaseSeconds = phaseSeconds;
            _radius = radius;
        }

        /// <summary>森の動物の出番の予定を決める（シーンのビルダー用）。</summary>
        public void ConfigureAnimalSchedule(float periodSeconds, float jitterSeconds, float phaseSeconds, int slot, int count)
        {
            _animalPeriodSeconds = periodSeconds;
            _animalJitterSeconds = jitterSeconds;
            _animalPhaseSeconds = phaseSeconds;
            _animalSlot = slot;
            _animalCount = count;
        }

        /// <summary>カワウソ（この物体の位置が川の中の石に座る所）。</summary>
        public void ConfigureOtter(Vector2 emergeFrom, Vector2[] throws, float leapSeconds, float throwStartSeconds, float throwIntervalSeconds, int throwCount,
            float diveSeconds, float nutRadius, int power, float knockback)
        {
            _kind = StageTrapKind.Otter;
            _emergeFrom = emergeFrom;
            _throws = throws;
            _leapSeconds = leapSeconds;
            _throwStartSeconds = throwStartSeconds;
            _throwIntervalSeconds = throwIntervalSeconds;
            _throwCount = throwCount;
            _diveSeconds = diveSeconds;
            _radius = nutRadius;
            _power = power;
            _knockback = knockback;
        }

        /// <summary>鹿（landings はコースの着地点を続けて並べたもの。courseLengths はコースごとの数、courseHops は跳ねの高さ）。</summary>
        public void ConfigureDeer(Vector2[] landings, int[] courseLengths, float[] courseHops, float enterSeconds, float exitSeconds, Vector2 bodySize, int power,
            float knockback)
        {
            _kind = StageTrapKind.Deer;
            _waypoints = landings;
            _courseLengths = courseLengths;
            _courseHops = courseHops;
            _enterSeconds = enterSeconds;
            _exitSeconds = exitSeconds;
            _bodySize = bodySize;
            _power = power;
            _knockback = knockback;
        }

        /// <summary>鳥（アクセサリのアンカーの半径 anchorRadius）。clearY が 0 以下なら越える物はない。</summary>
        public void ConfigureBird(float[] altitudes, float halfSpan, float speed, float anchorRadius, Vector2 clearRangeX, float clearY)
        {
            _kind = StageTrapKind.Bird;
            _altitudes = altitudes;
            _halfSpan = halfSpan;
            _speed = speed;
            _radius = anchorRadius;
            _clearRangeX = clearRangeX;
            _clearY = clearY;
        }

        /// <summary>歩くペンギン（この物体の位置が最初にいる所で、y は足元の高さ）。</summary>
        public void ConfigurePenguin(Vector2 rangeX, Vector2 bodySize, float walkSpeed, float cycleSeconds)
        {
            _kind = StageTrapKind.Penguin;
            _rangeX = rangeX;
            _bodySize = bodySize;
            _speed = walkSpeed;
            _periodSeconds = cycleSeconds;
        }

        /// <summary>アシカのビーチボール（この物体の位置がアシカの鼻。depth は奥行き）。</summary>
        public void ConfigureBeachBall(float depth, Vector2 rangeX, float groundY, float radius, float periodSeconds, float jitterSeconds, float phaseSeconds,
            float warnSeconds, float flightSeconds, float bounceSeconds)
        {
            _kind = StageTrapKind.BeachBall;
            _depth = depth;
            _rangeX = rangeX;
            _groundY = groundY;
            _radius = radius;
            _periodSeconds = periodSeconds;
            _jitterSeconds = jitterSeconds;
            _phaseSeconds = phaseSeconds;
            _warnSeconds = warnSeconds;
            _flightSeconds = flightSeconds;
            _bounceSeconds = bounceSeconds;
        }

        /// <summary>
        /// 木人（からくり屋敷の訓練場。この物体の位置が根元）。体の大きさ bodySize（m）、吹き飛びが breakKnockback（m/s）以上の攻撃で折れ、
        /// repairSeconds で直る。
        /// </summary>
        public void ConfigureWoodenDummy(Vector2 bodySize, float breakKnockback, float repairSeconds)
        {
            _kind = StageTrapKind.WoodenDummy;
            _bodySize = bodySize;
            _knockback = breakKnockback;
            _periodSeconds = repairSeconds;
        }

        /// <summary>
        /// 池で跳ねる鯉（この物体の位置が西の跳ねる点）。東の点 east・跳ねの高さ apex・体の大きさ bodySize、最初の出番まで firstSeconds、
        /// 間隔 minSeconds〜maxSeconds、予告 warnSeconds、跳ねる長さ leapSeconds、当たったら power 枚のコインと吹き飛び knockback。
        /// </summary>
        public void ConfigureKoi(Vector2 east, float apex, Vector2 bodySize, float firstSeconds, float minSeconds, float maxSeconds, float warnSeconds,
            float leapSeconds, int power, float knockback)
        {
            _kind = StageTrapKind.Koi;
            _koiEast = east;
            _koiApex = apex;
            _bodySize = bodySize;
            _phaseSeconds = firstSeconds;
            _respawnMinSeconds = minSeconds;
            _respawnMaxSeconds = maxSeconds;
            _warnSeconds = warnSeconds;
            _flightSeconds = leapSeconds;
            _power = power;
            _knockback = knockback;
        }

        private AnimalSchedule ScheduleOf()
        {
            return new AnimalSchedule(Ticks(_animalPeriodSeconds), Ticks(_animalJitterSeconds), Ticks(_animalPhaseSeconds), _animalSlot, _animalCount);
        }

        // 着地点とコースの数・跳ねの高さから、コースの並びを作る（ドーナツと鹿）。
        private DonutCourse[] Courses(string what)
        {
            if (_courseLengths.Length == 0 || _courseLengths.Length != _courseHops.Length)
            {
                throw new ArgumentException($"{what} {name} のコースの数が合わない（着地点の数 {_courseLengths.Length}、跳ね {_courseHops.Length}）");
            }
            var courses = new DonutCourse[_courseLengths.Length];
            int next = 0;
            for (int c = 0; c < courses.Length; c++)
            {
                if (_courseLengths[c] < 1 || next + _courseLengths[c] > _waypoints.Length)
                {
                    throw new ArgumentException($"{what} {name} の {c} 番目のコースの着地点が足りない");
                }
                var landings = new NVector2[_courseLengths[c]];
                for (int i = 0; i < landings.Length; i++)
                {
                    landings[i] = new NVector2(_waypoints[next + i].x, _waypoints[next + i].y);
                }
                next += landings.Length;
                courses[c] = new DonutCourse(landings, _courseHops[c]);
            }
            return courses;
        }

        /// <summary>Core の仕掛けにする（秒はティックに丸める）。値が不正なら ArgumentException。</summary>

        public StageTrap ToTrap()
        {
            Vector3 p = transform.position;
            var center = new NVector2(p.x, p.y);
            if (_kind == StageTrapKind.Tripwire)
            {
                var half = new NVector2(_beamSize.x * 0.5f, _beamSize.y * 0.5f);
                return StageTrap.Tripwire(center - half, center + half, center + new NVector2(_muzzleOffset.x, _muzzleOffset.y),
                    new NVector2(_direction.x, _direction.y), _speed, _range, _power, _knockback, Ticks(_armSeconds), Ticks(_cooldownSeconds),
                    new NVector2(_missileSize.x * 0.5f, _missileSize.y * 0.5f));
            }
            if (_kind == StageTrapKind.DonutFryer)
            {
                return StageTrap.DonutFryer(center, Courses("ドーナツフライヤー"), Ticks(_periodSeconds), Ticks(_phaseSeconds), _radius);
            }
            if (_kind == StageTrapKind.Otter)
            {
                var throws = new NVector2[_throws.Length];
                for (int i = 0; i < throws.Length; i++)
                {
                    throws[i] = new NVector2(_throws[i].x, _throws[i].y);
                }
                return StageTrap.Otter(center, new NVector2(_emergeFrom.x, _emergeFrom.y), throws, Ticks(_leapSeconds), Ticks(_throwStartSeconds),
                    Ticks(_throwIntervalSeconds), _throwCount, Ticks(_diveSeconds), _radius, _power, _knockback, ScheduleOf());
            }
            if (_kind == StageTrapKind.Deer)
            {
                return StageTrap.Deer(Courses("鹿"), Ticks(_enterSeconds), Ticks(_exitSeconds), new NVector2(_bodySize.x * 0.5f, _bodySize.y * 0.5f), _power,
                    _knockback, ScheduleOf());
            }
            if (_kind == StageTrapKind.Bird)
            {
                return StageTrap.Bird(_altitudes, _halfSpan, _speed, _radius, ScheduleOf(), _clearRangeX.x, _clearRangeX.y,
                    _clearY > 0f ? _clearY : float.NaN);
            }
            if (_kind == StageTrapKind.Penguin)
            {
                return StageTrap.Penguin(p.x, _rangeX.x, _rangeX.y, p.y, new NVector2(_bodySize.x * 0.5f, _bodySize.y * 0.5f), _speed,
                    Ticks(_periodSeconds));
            }
            if (_kind == StageTrapKind.BeachBall)
            {
                return StageTrap.BeachBall(center, _depth, _rangeX.x, _rangeX.y, _groundY, _radius, Ticks(_periodSeconds), Ticks(_jitterSeconds),
                    Ticks(_phaseSeconds), Ticks(_warnSeconds), Ticks(_flightSeconds), Ticks(_bounceSeconds));
            }
            if (_kind == StageTrapKind.WoodenDummy)
            {
                return StageTrap.WoodenDummy(center, new NVector2(_bodySize.x * 0.5f, _bodySize.y * 0.5f), _knockback, Ticks(_periodSeconds));
            }
            if (_kind == StageTrapKind.Koi)
            {
                return StageTrap.Koi(center, new NVector2(_koiEast.x, _koiEast.y), _koiApex, new NVector2(_bodySize.x * 0.5f, _bodySize.y * 0.5f),
                    Ticks(_phaseSeconds), Ticks(_respawnMinSeconds), Ticks(_respawnMaxSeconds), Ticks(_warnSeconds), Ticks(_flightSeconds), _power,
                    _knockback);
            }
            if (_kind == StageTrapKind.WispRing)
            {
                var points = new NVector2[_waypoints.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = new NVector2(_waypoints[i].x, _waypoints[i].y);
                }
                return StageTrap.WispRing(points, _speed, Ticks(_hoverSeconds), new NVector2(_ringSize.x * 0.5f, _ringSize.y * 0.5f), _reward,
                    Ticks(_respawnMinSeconds), Ticks(_respawnMaxSeconds));
            }
            return StageTrap.Pitcher(center, new NVector2(_launchVelocity.x, _launchVelocity.y), Ticks(_periodSeconds), Ticks(_phaseSeconds), _radius,
                _power, _knockback, _minHitSpeed, Ticks(_blinkSeconds));
        }

        private static int Ticks(float seconds)
        {
            return Mathf.Max(0, Mathf.RoundToInt(seconds * SimTime.TicksPerSecond));
        }

        /// <summary>シーンの仕掛けをすべて集める（不正なものは errors に書いて除く）。</summary>
        public static List<StageTrap> Collect(ICollection<string> errors)
        {
            var traps = new List<StageTrap>();
            foreach (StageTrapAuthoring authoring in FindObjectsByType<StageTrapAuthoring>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                try
                {
                    traps.Add(authoring.ToTrap());
                }
                catch (ArgumentException e)
                {
                    errors.Add($"ステージの仕掛け（{authoring.name}）を除いた: {e.Message}");
                }
            }
            return traps;
        }

        private void OnDrawGizmos()
        {
            if (_kind == StageTrapKind.Tripwire)
            {
                Gizmos.color = new Color(1f, 0.2f, 0.2f);
                Gizmos.DrawWireCube(transform.position, new Vector3(_beamSize.x, _beamSize.y, 0f));
                Gizmos.DrawSphere(transform.position + (Vector3)_muzzleOffset, 0.3f);
            }
            else if (_kind == StageTrapKind.WoodenDummy)
            {
                Gizmos.color = new Color(0.8f, 0.55f, 0.3f);
                Gizmos.DrawWireCube(transform.position + new Vector3(0f, _bodySize.y * 0.5f, 0f), new Vector3(_bodySize.x, _bodySize.y, 0.5f));
            }
            else if (_kind == StageTrapKind.Koi)
            {
                Gizmos.color = new Color(1f, 0.4f, 0.2f);
                Vector3 west = transform.position;
                var east = new Vector3(_koiEast.x, _koiEast.y, west.z);
                var top = new Vector3((west.x + east.x) * 0.5f, Mathf.Max(west.y, east.y) + _koiApex, west.z);
                Gizmos.DrawLine(west, top);
                Gizmos.DrawLine(top, east);
            }
            else
            {
                Gizmos.color = new Color(1f, 1f, 1f);
                Gizmos.DrawWireSphere(transform.position, _radius);
                Gizmos.DrawLine(transform.position, transform.position + (Vector3)_launchVelocity * 0.2f);
            }
        }
    }
}
