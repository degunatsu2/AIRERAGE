using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation.Vfx;
using Airerage.Runtime.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// STORM RUNNER の風の表示（docs/28 3 章。描き方は StormWind）。状態を読んで、今どの風を出すかだけを決める。
    /// - 通常の攻撃 5 つ（STORM RUNNER だけ）: 蹴りの軌道の三日月・風の刃・竜巻・急降下の錐・走る殻と帯。
    /// - ウインドクローク（CombatState.SpeedBoostTicksLeft）: 体に巻き付く風の帯。THIEF が写したときも出す。
    /// - キャッスルインジエアー（SkyBoostTicksLeft）: 足の後ろの幾何学の翼と、足もとの気流。散った羽根はその場に残って消える。
    /// - 突風の溜め（ActionState.Recast）: 照準の側へ集まる風。
    /// 色は、その人の共鳴の色（ストックホルダーのコア。CharacterView.Resonance）から作る。残りの時間の円形のゲージは CharacterView。
    /// </summary>
    public sealed class BoostAuraView : MonoBehaviour
    {
        /// <summary>残りのゲージの色: ウインドクローク（若い緑）とキャッスルインジエアー（空色）。</summary>
        public static readonly Color CloakColor = new Color(0.35f, 1f, 0.62f);
        public static readonly Color CastleColor = new Color(0.5f, 0.85f, 1f);

        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;

        private readonly List<Winds> _winds = new List<Winds>();
        private readonly FootPose[] _feet = new FootPose[2];
        private ISimulationFeed _feed;

        // 1 人分。
        private sealed class Winds
        {
            public StormWind Wind;
            public bool ShowingCloak;
            public bool ShowingCastle;
            public bool ShowingRun;
            public bool ShowingTornado;
            public bool ShowingGather;
        }

        /// <summary>キャラクター index に、それぞれの表示を出しているか（テスト用）。</summary>
        public bool ShowsCloak(int index) => index >= 0 && index < _winds.Count && _winds[index].ShowingCloak;

        public bool ShowsCastle(int index) => index >= 0 && index < _winds.Count && _winds[index].ShowingCastle;

        public bool ShowsRun(int index) => index >= 0 && index < _winds.Count && _winds[index].ShowingRun;

        public bool ShowsTornado(int index) => index >= 0 && index < _winds.Count && _winds[index].ShowingTornado;

        public bool ShowsGustWindup(int index) => index >= 0 && index < _winds.Count && _winds[index].ShowingGather;

        /// <summary>キャラクター index が R で散らした羽根（まだ風を出していなければ null。テスト用）。</summary>
        public FeatherTrail TrailOf(int index) => index >= 0 && index < _winds.Count ? _winds[index].Wind?.Trail : null;

        /// <summary>キャラクター index の風の部品を、今いくつ描いているか（テスト用）。</summary>
        public int PartsOf(int index) => index >= 0 && index < _winds.Count && _winds[index].Wind != null ? _winds[index].Wind.Shown : 0;

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            if (_feed == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）が設定されていません", this);
                enabled = false;
            }
        }

        private void OnDisable()
        {
            foreach (Winds winds in _winds)
            {
                winds.Wind?.Hide();
            }
        }

        private void OnDestroy()
        {
            foreach (Winds winds in _winds)
            {
                winds.Wind?.Dispose();
            }
        }

        private void LateUpdate()
        {
            int count = _feed.CharacterCount;
            while (_winds.Count < count)
            {
                _winds.Add(new Winds());
            }
            for (int i = 0; i < _winds.Count; i++)
            {
                if (i < count)
                {
                    Render(i, _winds[i]);
                }
                else
                {
                    _winds[i].Wind?.Hide();
                }
            }
        }

        private void Render(int index, Winds winds)
        {
            CharacterState state = _feed.GetState(index);
            CharacterConfig config = _feed.GetConfig(index);
            CharacterConfigAsset character = _feed.CharacterOf(index);
            // 透明の間（THIEF の E）は出さない。
            bool alive = !state.Combat.IsWaitingToRespawn && !state.Combat.IsAway && state.Combat.InvisibleTicksLeft <= 0;
            bool attacking = alive && state.Action.Kind == ActionKind.Attack;
            AttackData attack = attacking ? config.Combat.Get(state.Action.Attack) : null;
            bool storm = character != null && character.DisplayName == CharacterPresets.StormRunnerName;
            SpeedBoostTuning boost = config.Skills.SpeedBoost;

            winds.ShowingCloak = alive && state.Combat.SpeedBoostTicksLeft > 0;
            winds.ShowingCastle = alive && state.Combat.SkyBoostTicksLeft > 0;
            winds.ShowingRun = attacking && storm && attack.Run;
            winds.ShowingTornado = attacking && storm && attack.SpinPerHit && attack.Hits.Length > 0 && state.Action.Ticks < SpinEndTick(attack) + 4;
            winds.ShowingGather = attacking && state.Action.Recast && state.Action.Ticks < boost.GustWindupTicks;
            bool needed = storm || winds.ShowingCloak || winds.ShowingCastle || winds.ShowingGather;
            if (winds.Wind == null)
            {
                if (!needed)
                {
                    return;
                }
                winds.Wind = new StormWind($"StormWind{index}", gameObject.layer);
            }
            CharacterView view = _feed.ViewOf(index);
            Vector3 center = view != null ? view.transform.position : new Vector3(state.Position.X, state.Position.Y, 0f);
            WindTone tone = WindTone.From(view != null ? view.Resonance : character != null ? character.ThemeColor : CloakColor);
            float clock = attacking ? view != null ? view.AttackClock(state) : state.Action.Ticks : 0f;
            StormWind wind = winds.Wind;
            float now = view != null ? view.ShownSeconds : _feed.CurrentTick * SimTime.DeltaTime;
            if (!alive)
            {
                // 風はすぐに消す。散った羽根だけは、消えるまでその場に残す。
                wind.DropWind();
                wind.Begin();
                wind.Feathers(tone.Toward(CastleColor, 0.15f), now);
                wind.End();
                return;
            }
            wind.Begin();
            if (attacking && storm && !CombatTuning.IsSpecial(state.Action.Attack))
            {
                float speed01 = attack.Run ? state.Action.RunSpeed * SpeedBoosts.ScaleOf(state, config) / config.Skills.Run.MaxSpeed : 0f;
                wind.Attack(state.Action.Attack, state.Combat.AttackSerial, clock, center, state.Facing, speed01, tone);
            }
            if (storm && state.Grounded && state.Action.Attack == AttackSlot.AirDown)
            {
                wind.Land(state.Combat.AttackSerial, center);
            }
            if (winds.ShowingCloak)
            {
                wind.Cloak(tone, center, state.Facing, Seconds(boost.DurationTicks - state.Combat.SpeedBoostTicksLeft), Seconds(state.Combat.SpeedBoostTicksLeft));
            }
            if (winds.ShowingCastle)
            {
                if (view == null || !view.TryGetFeet(_feet))
                {
                    // 足のない仮の見た目は、体の箱の下の後ろに付ける。
                    var heel = new Vector3(center.x - state.Facing * 0.16f, center.y - 0.66f, center.z);
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 away = i == 0 ? Vector3.forward : Vector3.back;
                        _feet[i] = FootPose.Of(heel + away * 0.12f, Vector3.left * state.Facing, Vector3.up, away);
                    }
                }
                wind.Castle(tone.Toward(CastleColor, 0.15f), center, _feet, state.Facing, Seconds(config.Skills.SkyBoost.DurationTicks - state.Combat.SkyBoostTicksLeft),
                    Seconds(state.Combat.SkyBoostTicksLeft), new Vector2(state.Velocity.X, state.Velocity.Y), now);
            }
            wind.Feathers(tone.Toward(CastleColor, 0.15f), now);
            if (winds.ShowingGather)
            {
                Vector2 aim = Direction(state);
                wind.Gather(tone, center + new Vector3(aim.x, aim.y, 0f) * 0.7f, clock / Mathf.Max(1, boost.GustWindupTicks), 2f, state.Facing);
            }
            wind.End();
        }

        // 突風を撃つ向き（照準。なければ向いている方向）。
        private static Vector2 Direction(in CharacterState state)
        {
            var aim = new Vector2(state.Combat.SkillAim.X, state.Combat.SkillAim.Y);
            return aim.sqrMagnitude > 0.01f ? aim.normalized : new Vector2(state.Facing, 0f);
        }

        private static float Seconds(int ticks) => Mathf.Max(0, ticks) / (float)SimTime.TicksPerSecond;

        /// <summary>回る技の、最後の判定が終わるティック（ここで元の向きに戻る）。</summary>
        public static int SpinEndTick(AttackData attack)
        {
            AttackHit last = attack.Hits[attack.Hits.Length - 1];
            return last.StartTick + last.ActiveTicks;
        }

        /// <summary>
        /// 回る技の、攻撃を始めてから ticks ティック目の回転（度。判定 1 つにつき 360 度。最後の判定の後は 360 × 判定の数で止まる）。
        /// 判定 i の始まりから次の判定の始まりまで（最後は判定が終わるまで）に 1 回転する。
        /// </summary>
        public static float SpinAngle(AttackData attack, float ticks)
        {
            AttackHit[] hits = attack.Hits;
            if (hits.Length == 0 || ticks <= hits[0].StartTick)
            {
                return 0f;
            }
            for (int i = 0; i < hits.Length; i++)
            {
                float from = hits[i].StartTick;
                float to = i + 1 < hits.Length ? hits[i + 1].StartTick : hits[i].StartTick + hits[i].ActiveTicks;
                if (ticks < to)
                {
                    return 360f * (i + Mathf.Clamp01((ticks - from) / Mathf.Max(1f, to - from)));
                }
            }
            return 360f * hits.Length;
        }
    }
}
