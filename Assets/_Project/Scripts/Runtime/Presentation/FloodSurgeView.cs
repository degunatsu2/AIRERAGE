using Airerage.Core.Common;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 下水道の放流（周期のある水 + ZoneLook.Flood。路地裏。2026-12-01 の要望: 放流を現実の現象と他のゲームを参考に精巧に）。表示だけ。
    /// 手本は、豪雨のときに下水道・暗渠へ一気に流れ込む濁流（泥で濁った茶色の水が短い時間で水位を上げ、水面は白波と泡の筋で荒れ、
    /// ごみや木切れが速く流され、壁や梯子に当たって砕けたしぶきが上がる。docs/16 6.11 の出典）。
    /// 効き始める少し前（RiseSeconds）から水位が上がり始め、効き始めたときに満ち（判定は Core の周期のある水。満ちたときに合わせる）、
    /// 終わる少し前から引く。水の手前の面と水面（Airerage/Water の _SurfaceY を水位に合わせる）、流れの筋（Airerage/Stream の板を横に
    /// 寝かせて右へ流す）、水面の泡と白波としぶき（粒。出すのは満ちている間だけ）、流れていくごみ（水面に浮いて右へ流れ、端で戻る）。
    /// </summary>
    public sealed class FloodSurgeView : MonoBehaviour
    {
        /// <summary>水位が上がり始めるのは、効き始める何秒前からか（効き始めたときに満ちる）。</summary>
        public const float RiseSeconds = 0.45f;

        /// <summary>水位が下がり始めるのは、効き終わる何秒前からか。</summary>
        public const float DrainSeconds = 0.6f;

        [Tooltip("状態を見るギミックの表示（周期のある水）")]
        [SerializeField] private StageZoneView _view;
        [Tooltip("水が満ちる前の高さ（下水道の床）と、満ちたときの水面（ワールドの y）")]
        [SerializeField] private float _floorY;
        [SerializeField] private float _topY;
        [Tooltip("流れの速さ（m/s。右が正）")]
        [SerializeField] private float _flowSpeed = 18f;
        [Tooltip("流れていくごみが戻る横の範囲（ワールドの x）")]
        [SerializeField] private Vector2 _wrap = new Vector2(-80f, 80f);
        [Tooltip("水の手前の面（_SurfaceY を水位に合わせる）")]
        [SerializeField] private Renderer _front;
        [Tooltip("水面（上から見える面。水位の高さに動かす）")]
        [SerializeField] private Transform _surface;
        [Tooltip("流れの筋の板（床から水位までの高さに伸ばす）")]
        [SerializeField] private Transform[] _streaks = new Transform[0];
        [Tooltip("水面の泡・白波・しぶきの粒（満ちている間だけ出す。水位の高さに動かす）")]
        [SerializeField] private ParticleSystem[] _foam = new ParticleSystem[0];
        [Tooltip("流れていくごみ")]
        [SerializeField] private Transform[] _debris = new Transform[0];

        private static readonly int SurfaceYId = Shader.PropertyToID("_SurfaceY");
        private MaterialPropertyBlock _block;
        private Renderer[] _frontParts;
        private float[] _debrisPhase = new float[0];

        /// <summary>今の水位（0 = 引いている、1 = 満ちている。テスト用）。</summary>
        public float Level { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(StageZoneView view, float floorY, float topY, float flowSpeed, Vector2 wrap, Renderer front, Transform surface,
            Transform[] streaks, ParticleSystem[] foam, Transform[] debris)
        {
            _view = view;
            _floorY = floorY;
            _topY = topY;
            _flowSpeed = flowSpeed;
            _wrap = wrap;
            _front = front;
            _surface = surface;
            _streaks = streaks;
            _foam = foam;
            _debris = debris;
        }

        /// <summary>
        /// ギミックの時間割から水位を決める（0〜1）。効き始める RiseSeconds 前から上がり、効いている間は満ち、終わる DrainSeconds 前から
        /// 引く。activeElapsedTicks は効き始めてからのティック（効いていなければ負）、ticksUntilActive は次に効き始めるまで。
        /// </summary>
        public static float LevelAt(int activeElapsedTicks, int ticksUntilActive, int activeTicks)
        {
            float rise = RiseSeconds * SimTime.TicksPerSecond;
            float drain = DrainSeconds * SimTime.TicksPerSecond;
            if (activeElapsedTicks >= 0)
            {
                float left = activeTicks - activeElapsedTicks;
                return left < drain ? Mathf.Clamp01(left / drain) : 1f;
            }
            if (ticksUntilActive > 0 && ticksUntilActive <= rise)
            {
                return 1f - ticksUntilActive / rise;
            }
            return 0f;
        }

        private void LateUpdate()
        {
            if (_view == null)
            {
                return;
            }
            float level = LevelAt(_view.ActiveElapsedTicks, _view.TicksUntilActive, _view.CoreZone.Timing.ActiveTicks);
            Show(level, Time.deltaTime);
        }

        /// <summary>水位 level（0〜1）で見せる（撮影のときはエディタから呼ぶ）。dt はごみを流す時間（秒）。</summary>
        public void Show(float level, float dt)
        {
            Level = level;
            // 速く満ちて、満ちる直前に少しゆっくりになる（流れ込む水の勢い）。
            float eased = 1f - (1f - level) * (1f - level);
            float y = Mathf.Lerp(_floorY, _topY, eased);
            bool visible = level > 0.001f;
            if (_front != null)
            {
                // 手前の面と、その子（水路の上だけ床より下まで見せる面）。
                _frontParts ??= _front.GetComponentsInChildren<Renderer>(true);
                _block ??= new MaterialPropertyBlock();
                foreach (Renderer part in _frontParts)
                {
                    part.enabled = visible;
                    part.GetPropertyBlock(_block);
                    _block.SetFloat(SurfaceYId, y);
                    part.SetPropertyBlock(_block);
                }
            }
            if (_surface != null)
            {
                _surface.gameObject.SetActive(visible);
                Vector3 p = _surface.position;
                _surface.position = new Vector3(p.x, y, p.z);
            }
            float depth = Mathf.Max(0.01f, y - _floorY);
            foreach (Transform streak in _streaks)
            {
                if (streak == null)
                {
                    continue;
                }
                streak.gameObject.SetActive(visible);
                Vector3 p = streak.position;
                streak.position = new Vector3(p.x, _floorY + depth * 0.5f, p.z);
                Vector3 s = streak.localScale;
                // 板は横に寝かせてある（ローカルの x が上下）。
                streak.localScale = new Vector3(depth, s.y, s.z);
            }
            bool foaming = level > 0.6f;
            foreach (ParticleSystem foam in _foam)
            {
                if (foam == null)
                {
                    continue;
                }
                Vector3 p = foam.transform.position;
                foam.transform.position = new Vector3(p.x, y, p.z);
                if (foaming && !foam.isEmitting)
                {
                    foam.Play(true);
                }
                else if (!foaming && foam.isEmitting)
                {
                    foam.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
            if (_debrisPhase.Length != _debris.Length)
            {
                _debrisPhase = new float[_debris.Length];
                for (int i = 0; i < _debrisPhase.Length; i++)
                {
                    _debrisPhase[i] = i * 1.37f;
                }
            }
            float span = _wrap.y - _wrap.x;
            for (int i = 0; i < _debris.Length; i++)
            {
                Transform piece = _debris[i];
                if (piece == null)
                {
                    continue;
                }
                piece.gameObject.SetActive(level > 0.4f);
                Vector3 p = piece.position;
                float x = p.x + _flowSpeed * dt * Mathf.Clamp01(level);
                if (span > 0f && x > _wrap.y)
                {
                    x -= span;
                }
                _debrisPhase[i] += dt * (2.2f + i * 0.31f);
                // 水面に浮いて、波で上下に揺れながら転がる。
                float bob = Mathf.Sin(_debrisPhase[i]) * 0.18f;
                piece.position = new Vector3(x, y - 0.15f + bob, p.z);
                piece.Rotate(new Vector3(0f, 0f, -_flowSpeed * dt * 25f * (0.4f + (i % 3) * 0.3f)), Space.World);
            }
        }
    }
}
