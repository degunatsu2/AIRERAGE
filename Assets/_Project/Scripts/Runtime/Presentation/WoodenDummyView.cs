using Airerage.Core.Common;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// からくり屋敷の訓練場の木人（StageTrapKind.WoodenDummy。2026-12-08 の要望。表示だけ）。揺れ・折れて飛ぶ体・直るまでは Core
    /// （StageTraps.StepDummies。状態は StageState.DummyOf）で、ここはそれを見せる。手本は詠春拳の木人樁のうち、地面に埋めて立てる
    /// 地樁（docs/16 6.19）:
    /// - 立っている間は、根元（地面）を軸に傾く（地面に埋めた柱がしなる）。打たれたら木の削りくずと「コッ」。
    /// - 折れたら根元にささくれた切り株を残し、体（幹と腕と脚）が回りながら飛ぶ。割れた木の破片と「バキッ」。地面で跳ねたら土ぼこり。
    /// - 直る 0.6 秒前から切り株に金色の光の粒が集まり、倒れていた体はしぼんで消える。直ったら削りくずと光の輪が弾け、体が切り株から
    ///   伸びて立つ（「コトン」と木琴）。
    /// </summary>
    public sealed class WoodenDummyView : AnimalViewBase
    {
        [Tooltip("体（幹・腕・脚）。原点は根元（地面の高さ）で、上が +Y")]
        [SerializeField] private Transform _body;
        [Tooltip("地面に埋まった所（折れたら隠す）と、体の下のささくれ（折れたら出す）")]
        [SerializeField] private GameObject _buried;
        [SerializeField] private GameObject _teeth;
        [Tooltip("折れた後に残る切り株")]
        [SerializeField] private GameObject _stump;
        [SerializeField] private ParticleSystem _chips;
        [SerializeField] private ParticleSystem _splinters;
        [SerializeField] private ParticleSystem _dust;
        [SerializeField] private ParticleSystem _gather;
        [SerializeField] private ParticleSystem _repairBurst;

        /// <summary>直る前に光が集まり、倒れた体がしぼむ長さ（ティック）と、直ってから体が伸びて立つ長さ（秒）。</summary>
        public const int GatherTicks = 36;
        public const float GrowSeconds = 0.28f;

        private int _lastKey;
        private bool _wasBroken;
        private int _lastBrokenTick;
        private float _lastVelocityY;
        private float _grownAt = -10f;
        private GameAudio _audio;
        private DummyState _preview;
        private bool _hasPreview;

        /// <summary>折れて飛んでいる体を見せているか（テスト用）。</summary>
        public bool ShowsBroken => _stump != null && _stump.activeSelf;

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform body, GameObject buried, GameObject teeth, GameObject stump, ParticleSystem chips, ParticleSystem splinters,
            ParticleSystem dust, ParticleSystem gather, ParticleSystem repairBurst)
        {
            _body = body;
            _buried = buried;
            _teeth = teeth;
            _stump = stump;
            _chips = chips;
            _splinters = splinters;
            _dust = dust;
            _gather = gather;
            _repairBurst = repairBurst;
        }

        /// <summary>撮影用（エディタ）: 木人の状態を外から決めて見せる（試合でないとき）。</summary>
        public void PreviewState(DummyState state)
        {
            _preview = state;
            _hasPreview = true;
            Render();
        }

        protected override int PreviewAge(StageTrap trap)
        {
            return 0;
        }

        protected override int PreviewTick(StageTrap trap)
        {
            return 0;
        }

        protected override void Render()
        {
            if (_body == null || !Clock(out StageTrap trap, out int tick, out _, out float between) || trap.Kind != StageTrapKind.WoodenDummy)
            {
                return;
            }
            DummyState dummy = default;
            if (LiveStage(out StageState stage, out int index))
            {
                dummy = stage.DummyOf(index);
            }
            else if (_hasPreview)
            {
                dummy = _preview;
            }
            Vector3 foot = transform.position;
            float halfY = trap.HalfSize.Y;
            if (dummy.Broken)
            {
                RenderBroken(trap, dummy, tick, between, foot, halfY);
            }
            else
            {
                RenderStanding(dummy, between, foot);
            }
            Events(dummy, foot, halfY);
        }

        // 立っている木人: 根元を軸に傾ける（ティックの間は揺れの速さで先へ寄せる）。直った直後は切り株から伸びる。
        private void RenderStanding(DummyState dummy, float between, Vector3 foot)
        {
            SetBroken(false);
            float angle = dummy.Angle + dummy.Spin * between * SimTime.DeltaTime;
            _body.position = foot;
            _body.rotation = Quaternion.Euler(0f, 0f, -angle * Mathf.Rad2Deg);
            float grow = Mathf.Clamp01((Time.unscaledTime - _grownAt) / GrowSeconds);
            // 少し行きすぎてから止まる（伸びて立つ）。
            float scale = grow >= 1f ? 1f : Mathf.Max(0.05f, 1f + Mathf.Sin(grow * Mathf.PI * 1.25f) * 0.12f * (1f - grow) - (1f - grow) * (1f - grow));
            _body.localScale = new Vector3(1f, scale, 1f);
        }

        // 折れた木人: 体の中心を状態の位置へ、回りを状態の回転へ。直る前はしぼむ。
        private void RenderBroken(StageTrap trap, DummyState dummy, int tick, float between, Vector3 foot, float halfY)
        {
            SetBroken(true);
            var center = new Vector3(dummy.Position.X + dummy.Velocity.X * between * SimTime.DeltaTime,
                dummy.Position.Y + dummy.Velocity.Y * between * SimTime.DeltaTime, foot.z);
            float roll = dummy.Roll + dummy.RollSpeed * between * SimTime.DeltaTime;
            Quaternion rotation = Quaternion.Euler(0f, 0f, -roll * Mathf.Rad2Deg);
            int left = dummy.BrokenTick + trap.RepairTicks - tick;
            float shrink = left >= GatherTicks ? 1f : Mathf.Clamp01((left - between) / (GatherTicks * 0.5f));
            _body.localScale = Vector3.one * Mathf.Max(0.001f, shrink);
            _body.rotation = rotation;
            _body.position = center - rotation * new Vector3(0f, halfY * shrink, 0f);
            bool gathering = left > 0 && left <= GatherTicks;
            if (_gather != null)
            {
                ParticleSystem.EmissionModule emission = _gather.emission;
                if (emission.enabled != gathering)
                {
                    emission.enabled = gathering;
                }
            }
        }

        private void SetBroken(bool broken)
        {
            if (_stump != null && _stump.activeSelf != broken)
            {
                _stump.SetActive(broken);
            }
            if (_teeth != null && _teeth.activeSelf != broken)
            {
                _teeth.SetActive(broken);
            }
            if (_buried != null && _buried.activeSelf == broken)
            {
                _buried.SetActive(!broken);
            }
            if (!broken && _gather != null)
            {
                ParticleSystem.EmissionModule emission = _gather.emission;
                if (emission.enabled)
                {
                    emission.enabled = false;
                }
            }
        }

        // 打たれた・折れた・跳ねた・直ったの演出と音（状態の変わり目を見つける。巻き戻しで同じ出来事を 2 回出さないよう、印と折れたティックで見分ける）。
        private void Events(DummyState dummy, Vector3 foot, float halfY)
        {
            bool broken = dummy.Broken;
            if (broken && (!_wasBroken || dummy.BrokenTick != _lastBrokenTick))
            {
                Burst(_splinters, foot + new Vector3(0f, 0.2f, 0f), 40);
                Play(SoundId.DummyBreak, 0.9f);
                _lastBrokenTick = dummy.BrokenTick;
            }
            else if (!broken && _wasBroken)
            {
                Burst(_repairBurst, foot + new Vector3(0f, halfY, 0f), 46);
                Burst(_dust, foot, 16);
                Play(SoundId.DummyRepair, 0.75f);
                _grownAt = Time.unscaledTime;
            }
            else if (!broken && dummy.Key0 != 0 && dummy.Key0 != _lastKey)
            {
                Burst(_chips, _body.position + _body.rotation * new Vector3(0f, halfY * 1.3f, 0f), 14);
                Play(SoundId.DummyHit, 0.7f);
            }
            if (broken && _lastVelocityY < -4f && dummy.Velocity.Y >= 0f)
            {
                Burst(_dust, new Vector3(dummy.Position.X, dummy.Position.Y - 0.2f, foot.z), 18);
            }
            _wasBroken = broken;
            _lastKey = broken ? 0 : dummy.Key0;
            _lastVelocityY = broken ? dummy.Velocity.Y : 0f;
        }

        private static void Burst(ParticleSystem system, Vector3 at, int count)
        {
            if (system == null)
            {
                return;
            }
            system.transform.position = at;
            system.Emit(count);
        }

        private void Play(SoundId id, float volume)
        {
            if (!InMatch)
            {
                return;
            }
            if (_audio == null)
            {
                _audio = FindFirstObjectByType<GameAudio>();
            }
            if (_audio != null)
            {
                _audio.Play(id, volume, 0.04f);
            }
        }
    }
}
