using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// ルーレットの技（AttackData.Roulette。RISK TAKER のルーレットスマッシュ）の、頭上のルーレット（ユーザーの要望、2026-10-16）。
    /// 技の発生の間は高速で回り、攻撃が出た（最初の判定のティックになった）瞬間に止まって、その目（×0.5〜×2）を示す。目がそのまま
    /// 吹き飛びと威力の倍率になる（AttackPower）。最大（×2）は JACKPOT。目は HitResolver.RouletteRoll（試合の種、攻撃した人、攻撃の
    /// 番号）で決まり、シミュレーションと同じ。止まった後は、技が終わってから LingerSeconds 秒まで残す。
    /// 見た目の動きは表示の時間で決める。状態を読むだけで、書き換えない。
    /// </summary>
    public sealed class RouletteView : MonoBehaviour
    {
        private const float SpinDegreesPerSecond = 1440f;
        private const float StopSeconds = 0.18f;
        private const float LingerSeconds = 0.7f;
        private const float WheelSize = 104f;
        // 盤の上の針と、盤の下に出る目の文字の高さ、最大の目の文字（「×3 JACKPOT!」）の幅。
        private const float PointerHeight = 22f;
        private const float ResultHeight = 36f;
        private const float JackpotWidth = 230f;

        // 目の色（×0.5、×0.8、×1、×1.2、×1.5、×2）。最大は金色。
        private static readonly Color[] SegmentColors =
        {
            new Color(0.3f, 0.34f, 0.44f),
            new Color(0.9f, 0.16f, 0.2f),
            Skin.InkLift,
            new Color(0.9f, 0.16f, 0.2f),
            Skin.InkLift,
            new Color(1f, 0.86f, 0.35f),
        };

        private static readonly string[] Numbers = System.Array.ConvertAll(AttackData.RouletteScales, scale => scale.ToString("0.#"));

        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("ルーレットの位置を画面に写すカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("止まったときの音（なくてもよい）")]
        [SerializeField] private GameAudio _audio;

        private readonly List<Wheel> _wheels = new List<Wheel>();
        private ISimulationFeed _feed;

        private sealed class Wheel
        {
            public bool Active;
            public int Serial;
            public bool Stopped;
            public int Roll;
            public float Angle;
            public float StopFrom;
            public float StopTo;
            public float StoppedAt;
            public float LastSeenAt;
            public Vector3 Anchor;
            public float Lift;
        }

        /// <summary>キャラクター index の頭上でルーレットが回っているか（テスト用）。</summary>
        public bool IsSpinning(int index)
        {
            return index >= 0 && index < _wheels.Count && _wheels[index].Active && !_wheels[index].Stopped;
        }

        /// <summary>キャラクター index のルーレットが止まって目を出しているか（テスト用）。</summary>
        public bool IsStopped(int index)
        {
            return index >= 0 && index < _wheels.Count && _wheels[index].Active && _wheels[index].Stopped;
        }

        /// <summary>キャラクター index のルーレットの目（AttackData.RouletteScales の番号。出していなければ -1。テスト用）。</summary>
        public int RollOf(int index)
        {
            return IsStopped(index) ? _wheels[index].Roll : -1;
        }

        /// <summary>目 roll の文字（「×1.5」など）。</summary>
        public static string LabelOf(int roll)
        {
            return "×" + AttackData.RouletteScales[roll].ToString("0.#");
        }

        /// <summary>目 roll が最大（JACKPOT）か。</summary>
        public static bool IsJackpot(int roll)
        {
            return roll == AttackData.RouletteScales.Length - 1;
        }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            if (_feed == null || _camera == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）かカメラが設定されていません", this);
                enabled = false;
            }
        }

        private void LateUpdate()
        {
            int count = _feed.CharacterCount;
            while (_wheels.Count < count)
            {
                _wheels.Add(new Wheel());
            }
            int seed = _feed.Rules != null ? _feed.Rules.Seed : 0;
            float now = Time.time;
            for (int i = 0; i < _wheels.Count; i++)
            {
                Wheel wheel = _wheels[i];
                if (i >= count)
                {
                    wheel.Active = false;
                    continue;
                }
                CharacterState state = _feed.GetState(i);
                CharacterConfig config = _feed.GetConfig(i);
                AttackData attack = state.Action.Kind == ActionKind.Attack ? config.Combat.Get(state.Action.Attack) : null;
                if (attack != null && attack.Roulette && !state.Combat.IsWaitingToRespawn)
                {
                    if (!wheel.Active || wheel.Serial != state.Combat.AttackSerial)
                    {
                        wheel.Active = true;
                        wheel.Serial = state.Combat.AttackSerial;
                        wheel.Stopped = false;
                        wheel.Roll = HitResolver.RouletteRoll(seed, i, wheel.Serial);
                        wheel.Angle = Mathf.Repeat(wheel.Serial * 97f, 360f);
                    }
                    if (!wheel.Stopped && state.Action.Ticks >= attack.FirstHitTick)
                    {
                        Stop(wheel);
                    }
                    wheel.LastSeenAt = now;
                    wheel.Anchor = new Vector3(state.Position.X, state.Position.Y, 0f);
                    wheel.Lift = config.Movement.HalfHeight + 1.6f;
                }
                else if (wheel.Active && (!wheel.Stopped || now - wheel.LastSeenAt > LingerSeconds))
                {
                    // 止まる前に技が終わった（攻撃を受けたなど）か、止まった目を出し終えた。
                    wheel.Active = false;
                }

                if (wheel.Active && !wheel.Stopped)
                {
                    wheel.Angle = Mathf.Repeat(wheel.Angle + SpinDegreesPerSecond * Time.deltaTime, 360f);
                }
                else if (wheel.Active)
                {
                    float t = Mathf.Clamp01((now - wheel.StoppedAt) / StopSeconds);
                    float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                    wheel.Angle = Mathf.Lerp(wheel.StopFrom, wheel.StopTo, eased);
                }
            }
        }

        // 目の真ん中が上（針）に来る角度まで、少し回ってから止める。
        private void Stop(Wheel wheel)
        {
            wheel.Stopped = true;
            wheel.StoppedAt = Time.time;
            wheel.StopFrom = wheel.Angle;
            float segment = 360f / AttackData.RouletteScales.Length;
            float center = wheel.Roll * segment + segment * 0.5f;
            float start = wheel.StopFrom + 200f;
            float turns = Mathf.Ceil((start + center) / 360f);
            wheel.StopTo = turns * 360f - center;
            if (_audio != null)
            {
                _audio.Play(SoundId.RouletteStop);
                if (IsJackpot(wheel.Roll))
                {
                    _audio.Play(SoundId.ChargeMax, 0.8f);
                }
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || OffscreenView.Skips(_camera))
            {
                return;
            }
            foreach (Wheel wheel in _wheels)
            {
                if (wheel.Active)
                {
                    DrawWheel(wheel);
                }
            }
        }

        private void DrawWheel(Wheel wheel)
        {
            // 上の針と、下に出る目の文字の分も場所を取る（番号の札・所持コインに重ねない）。
            float scale = HudScale.World;
            var box = new Vector2(wheel.Stopped && IsJackpot(wheel.Roll) ? JackpotWidth : WheelSize, PointerHeight + WheelSize + ResultHeight) * scale;
            // FATAL! などの言葉より下、頭のすぐ上に置く（言葉の上へ積むと、画面の上のお知らせまで上がっていた）。
            if (!HeadLabels.TryPlace(_camera, wheel.Anchor, wheel.Lift, box, wheel, out Vector2 center, 0, true))
            {
                return;
            }
            center.y = Mathf.Max(center.y + (PointerHeight - ResultHeight) * 0.5f * scale, (WheelSize * 0.5f + PointerHeight) * scale);
            bool settled = wheel.Stopped && Time.time - wheel.StoppedAt >= StopSeconds;
            float since = Time.time - wheel.StoppedAt - StopSeconds;
            float pop = settled ? 1f + 0.16f * Mathf.Exp(-12f * since) : 1f;
            ShapeBrush b = HudCanvas.Begin(center);
            b.Scale(scale);
            b.Save();
            b.Scale(pop);
            RouletteBlade.Wheel(b, WheelSize * 0.5f - 5f, wheel.Angle, SegmentColors, Numbers, settled ? wheel.Roll : -1);
            b.Restore();
            if (settled)
            {
                // 止まった目を大きく。最大は虹色の JACKPOT!。出た瞬間は白く光り、すぐに本来の色へ（TextFlash）。
                bool jackpot = IsJackpot(wheel.Roll);
                Color color = TextFlash.Apply(jackpot ? Color.HSVToRGB(Mathf.Repeat(Time.time * 1.2f, 1f), 0.6f, 1f) : new Color(1f, 0.92f, 0.45f), since);
                b.Move(0f, -WheelSize * 0.5f - ResultHeight * 0.5f);
                b.Scale(1f + 0.5f * Mathf.Exp(-14f * since));
                RouletteBlade.Number(b, jackpot ? Numbers[wheel.Roll] + " JACKPOT!" : Numbers[wheel.Roll], Vector2.zero, jackpot ? 17f : 21f, color, true);
            }
            HudCanvas.End();
        }
    }
}
