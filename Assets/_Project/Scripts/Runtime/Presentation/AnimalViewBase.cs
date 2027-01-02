using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Simulation;
using Airerage.Runtime.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 動物（森のカワウソ・鹿・鳥。2026-12-02 の要望。水族館のペンギンとアシカ。2026-12-02 の要望）の表示の共通部分。動物の位置と出番は Core の仕掛け（StageTrap。ティック数と
    /// 試合の種だけで決まる）から求め、ここではそれを見せる。試合中はワールドの仕掛け（地形で道のりを求めた物）を、試合でないとき
    /// （メニューの背景・撮影）は自分の仕掛けをシーンの地形で用意して使う。当たりは Core（StageTraps）。
    /// </summary>
    public abstract class AnimalViewBase : MonoBehaviour
    {
        private StageTrap _own;
        private ISimulationFeed _feed;
        private float _nextFeedSearch;
        private int _lastTick = int.MinValue;
        private float _tickChangedAt;
        private IReadOnlyList<StageTrap> _indexedIn;
        private StageTrap _live;
        private int _liveIndex = -1;

        /// <summary>撮影などで、時計を外から決める（負なら使わない。ティック）。</summary>
        public int ForcedTick { get; set; } = -1;

        protected virtual void Awake()
        {
            Initialize();
        }

        private void LateUpdate()
        {
            Render();
        }

        /// <summary>表示を今のティックに合わせる（毎フレーム）。</summary>
        protected abstract void Render();

        /// <summary>撮影で見せる、出番の中のティック（出てからの数）。</summary>
        protected abstract int PreviewAge(StageTrap trap);

        /// <summary>
        /// 撮影用（エディタ）: 試合の種 0 で、出番の中の PreviewAge の時刻に合わせて表示する。出番が見つからなければ false。
        /// </summary>
        public bool PreviewAtEvent()
        {
            if (_own == null)
            {
                Initialize();
            }
            if (_own == null)
            {
                return false;
            }
            int found = PreviewTick(_own);
            if (found < 0)
            {
                return false;
            }
            ForcedTick = found;
            Render();
            return true;
        }

        /// <summary>撮影用: このティックの姿にする（PreviewAtEvent の後）。</summary>
        public void PreviewAt(int tick)
        {
            ForcedTick = Mathf.Max(0, tick);
            Render();
        }

        /// <summary>表示の根元（撮影のカメラが追う）。表示していないときは、起きていない。なければ null。</summary>
        public virtual Transform Body => null;

        /// <summary>撮影で見せるティック（試合の種 0。見つからなければ負）。森の動物は出番の中の PreviewAge のティック。</summary>
        protected virtual int PreviewTick(StageTrap trap)
        {
            int want = PreviewAge(trap);
            for (int tick = 0; tick < trap.Period * 8; tick++)
            {
                if (trap.TryGetAnimalEvent(tick, 0, out int age, out _) && age == want)
                {
                    return tick;
                }
            }
            return -1;
        }

        private void Initialize()
        {
            var authoring = GetComponent<StageTrapAuthoring>();
            if (authoring == null)
            {
                return;
            }
            try
            {
                _own = authoring.ToTrap();
                var errors = new List<string>();
                _own.Prepare(SceneTerrainBuilder.Build(1 << 0, errors));
            }
            catch (System.ArgumentException e)
            {
                Debug.LogError($"{name}: 動物の値が不正です（{e.Message}）", this);
                _own = null;
            }
        }

        /// <summary>
        /// 今の仕掛け・ティック・試合の種と、ティックの間の割合（0〜1。次のティックへ寄せる）。仕掛けがなければ false。
        /// </summary>
        protected bool Clock(out StageTrap trap, out int tick, out int seed, out float between)
        {
            FindFeed();
            bool running = _feed != null && _feed.CharacterCount > 0;
            trap = _own;
            if (running && _feed.Traps != null)
            {
                StageTrap live = Live(_feed.Traps);
                if (live != null)
                {
                    trap = live;
                }
            }
            tick = ForcedTick >= 0 ? ForcedTick : running ? _feed.CurrentTick : Mathf.FloorToInt(Time.time * SimTime.TicksPerSecond);
            seed = running && _feed.Rules != null ? _feed.Rules.Seed : 0;
            if (tick != _lastTick)
            {
                _lastTick = tick;
                _tickChangedAt = Time.unscaledTime;
            }
            between = ForcedTick >= 0 ? 0f : Mathf.Clamp01((Time.unscaledTime - _tickChangedAt) * SimTime.TicksPerSecond);
            return trap != null;
        }

        protected static Vector3 ToVector3(System.Numerics.Vector2 v, float z = 0f)
        {
            return new Vector3(v.X, v.Y, z);
        }

        private StageTrap Live(IReadOnlyList<StageTrap> traps)
        {
            if (ReferenceEquals(traps, _indexedIn))
            {
                return _live;
            }
            _indexedIn = traps;
            _live = null;
            _liveIndex = -1;
            for (int i = 0; i < traps.Count; i++)
            {
                if (_own != null && traps[i].Kind == _own.Kind && traps[i].SameAs(_own))
                {
                    _live = traps[i];
                    _liveIndex = i;
                    break;
                }
            }
            return _live;
        }

        /// <summary>
        /// 試合中なら、ワールドのステージの状態と、自分の仕掛けの番号（木人の揺れのように状態を持つ仕掛けの表示）。試合でなければ false。
        /// </summary>
        protected bool LiveStage(out StageState stage, out int index)
        {
            FindFeed();
            stage = null;
            index = -1;
            if (_feed == null || _feed.CharacterCount <= 0 || _feed.Traps == null || _feed.Stage == null || Live(_feed.Traps) == null)
            {
                return false;
            }
            stage = _feed.Stage;
            index = _liveIndex;
            return index >= 0;
        }

        /// <summary>試合中か（効果音を鳴らすか）。</summary>
        protected bool InMatch => _feed != null && _feed.CharacterCount > 0 && ForcedTick < 0;

        private void FindFeed()
        {
            if (_feed is MonoBehaviour gone && gone == null)
            {
                _feed = null;
            }
            if (_feed != null || Time.unscaledTime < _nextFeedSearch)
            {
                return;
            }
            _nextFeedSearch = Time.unscaledTime + 1f;
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour is ISimulationFeed feed)
                {
                    _feed = feed;
                    break;
                }
            }
        }

        /// <summary>なめらかに 0→1（smoothstep）。</summary>
        protected static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
