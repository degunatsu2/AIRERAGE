using System;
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
    /// ためる技（AttackData.ChargeLevels。RISK TAKER のオールイン）の、力をためる見た目（ユーザーの要望、2026-10-16。絵は docs/15 6.86 で作り直した。
    /// 形・色・動きは <see cref="ChargeAct"/>。キャラクターのすぐ後ろの層に描く）。
    /// - ためている間と、離して出した技の間、キャラクターの周りに炎を出す。色は段階で変わる:
    ///   白 → 緑 → 青 → 紫 → 金 → 虹（威力 2・3・5・10・20・50。吹き飛びは +0〜+500%。CharacterPresets.RiskTaker）。段階が高いほど大きい。
    /// - ためている間は、まわりの破片と輪が本人へ集まり、足元に段階の目盛り、技が出る側（向いている方向）に矢印「>>」を出す。
    /// - 段階が上がった瞬間に、炎が開いて音が鳴る（最後の段階は特別な音）。
    /// - ためた技が当たった瞬間（ActionState.Connected）に、段階の色の大きな星を出す（段階が高いほど大きく、重い音）。
    ///   最後の段階（虹）で当てたときの JACKPOT の演出は、当たった側の CharacterView と CombatSoundEvents が出す。
    /// - 撃破技の溜め（S-8。ActionState.KoCharge。docs/23 6.6）も同じ絵で見せる: ためた長さの 1/4 ごとに白 → 緑 → 青 → 紫、最後まで
    ///   ためたら虹（威力 +40% で FATAL になりやすい）。段階が上がるたびに音が鳴る。当たったときは、いつもの命中・FATAL の演出に任せる。
    /// 見た目の動きは表示の時間で決める。状態を読むだけで、書き換えない。
    /// </summary>
    public sealed class ChargeAuraView : MonoBehaviour
    {
        /// <summary>段階の色（白、緑、青、紫、金。最後の段階は虹色）。段階が多いキャラクターは、金の後も金にする。</summary>
        public static readonly Color[] LevelColors =
        {
            new Color(1f, 1f, 1f),
            new Color(0.3f, 1f, 0.35f),
            new Color(0.25f, 0.55f, 1f),
            new Color(0.72f, 0.3f, 1f),
            new Color(1f, 0.8f, 0.15f),
        };

        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("描く画面のカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("段階が上がった・当たった瞬間の音（なくてもよい）")]
        [SerializeField] private GameAudio _audio;

        /// <summary>撃破技の溜めの、最後までためたときの段階（虹）。その前は 0〜3。</summary>
        public const int KoTopLevel = 4;

        private readonly List<Aura> _auras = new List<Aura>();
        private ISimulationFeed _feed;
        private readonly ChargeAct _act = new ChargeAct(LevelColor);
        private ActBackdrop _behind;
        private Action<ShapeBrush, float> _painter;

        private sealed class Aura
        {
            public int ArrowFacing;
            public int Level = -1;
            public bool Rainbow;
            public int Serial = -1;
            public bool HitShown;
            public int HitBursts;

            // ため始めた時刻、最後に段階が上がった時刻、今描く絵。
            public float Since;
            public float RoseAt;
            public ChargeAct.Look Look;

            // 当たった瞬間の絵（HitAt から ChargeAct.HitSeconds の間）。
            public float HitAt = float.NegativeInfinity;
            public Vector2 HitWhere;
            public int HitFacing;
            public ChargeAct.Look HitLook;
        }

        /// <summary>キャラクター index に出しているオーラの段階（出していなければ -1。テスト用）。</summary>
        public int LevelOf(int index)
        {
            return index >= 0 && index < _auras.Count ? _auras[index].Level : -1;
        }

        /// <summary>キャラクター index のオーラが虹色か（最後の段階。テスト用）。</summary>
        public bool IsRainbow(int index)
        {
            return index >= 0 && index < _auras.Count && _auras[index].Level >= 0 && _auras[index].Rainbow;
        }

        /// <summary>キャラクター index の炎の色（テスト用。虹色の後に白へ戻るか）。</summary>
        public Color AuraColorOf(int index)
        {
            return index >= 0 && index < _auras.Count ? _auras[index].Look.Color : Color.clear;
        }

        /// <summary>今のフレームに描いた頂点の数（テスト用）。</summary>
        public int VertexCount => _behind != null ? _behind.VertexCount : 0;

        /// <summary>キャラクター index の向きの矢印を出していれば、その向き（1 か -1。出していなければ 0。テスト用）。</summary>
        public int ArrowFacingOf(int index)
        {
            return index >= 0 && index < _auras.Count ? _auras[index].ArrowFacing : 0;
        }

        /// <summary>キャラクター index のためた技が当たって、大きな光を出した回数（テスト用）。</summary>
        public int HitBurstsOf(int index)
        {
            return index >= 0 && index < _auras.Count ? _auras[index].HitBursts : 0;
        }

        /// <summary>
        /// state の、ためている（またはためて出した）技の段階（ため技でなければ -1）。ためている間は今の長さ、出した後は離したときの長さ。
        /// </summary>
        public static int ChargeLevelOf(in CharacterState state, CombatTuning combat, out AttackData attack)
        {
            attack = null;
            if (state.Combat.IsWaitingToRespawn)
            {
                return -1;
            }
            if (state.Combat.Holding)
            {
                attack = combat.Get(state.Combat.HoldSlot);
                return attack.ChargeLevelOf(state.Combat.HoldTicks);
            }
            if (state.Action.Kind == ActionKind.Attack)
            {
                attack = combat.Get(state.Action.Attack);
                return attack.HoldMaxTicks > 0 ? attack.ChargeLevelOf(state.Action.Charge) : -1;
            }
            return -1;
        }

        /// <summary>
        /// state の撃破技の溜め（S-8）の段階（ためた長さの 1/4 ごとに 0〜3、最後までためたら KoTopLevel）。ためていなければ -1。
        /// ためて出した後も、その攻撃の間は同じ段階。
        /// </summary>
        public static int KoChargeLevelOf(in CharacterState state, CombatTuning combat)
        {
            if (state.Combat.IsWaitingToRespawn || state.Action.Kind != ActionKind.Attack || state.Action.Attack != combat.KoAttack
                || state.Action.KoCharge <= 0 || combat.KoChargeMaxTicks <= 0)
            {
                return -1;
            }
            return state.Action.KoCharge >= combat.KoChargeMaxTicks ? KoTopLevel : state.Action.KoCharge * KoTopLevel / combat.KoChargeMaxTicks;
        }

        /// <summary>段階 level の色（最後の段階は虹色なので、ここでは白）。</summary>
        public static Color LevelColor(int level)
        {
            return LevelColors[Mathf.Clamp(level, 0, LevelColors.Length - 1)];
        }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            if (_feed == null || _camera == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）か、カメラが設定されていません", this);
                enabled = false;
                return;
            }
            _behind = ActBackdrop.Create(this, "ChargeBehind");
            _painter = Paint;
        }

        private void LateUpdate()
        {
            int count = _feed.CharacterCount;
            while (_auras.Count < count)
            {
                _auras.Add(new Aura());
            }
            bool any = false;
            for (int i = 0; i < _auras.Count; i++)
            {
                Aura aura = _auras[i];
                if (i < count)
                {
                    Watch(aura, i);
                }
                else
                {
                    Hide(aura);
                }
                any |= aura.Level >= 0 || Time.time - aura.HitAt < ChargeAct.HitSeconds;
            }
            if (any)
            {
                _behind.DrawWorld(_camera, _painter);
            }
        }

        private void Watch(Aura aura, int index)
        {
            CharacterState state = _feed.GetState(index);
            CombatTuning combat = _feed.GetConfig(index).Combat;
            int level = ChargeLevelOf(state, combat, out AttackData attack);
            bool ko = false;
            if (level < 0)
            {
                level = KoChargeLevelOf(state, combat);
                attack = combat.Get(combat.KoAttack);
                ko = level >= 0;
            }
            if (level < 0)
            {
                Hide(aura);
                return;
            }
            float now = Time.time;
            bool top = ko ? level == KoTopLevel : attack.IsTopChargeLevel(level);
            bool charging = state.Combat.Holding || state.Action.KoCharging;
            if (aura.Level < 0)
            {
                aura.Since = now;
                aura.RoseAt = float.NegativeInfinity;
            }
            else if (charging && level > aura.Level)
            {
                // 段階が上がった。
                aura.RoseAt = now;
                if (_audio != null)
                {
                    _audio.Play(top ? SoundId.ChargeMax : SoundId.ChargeUp, 0.8f);
                }
            }
            aura.Level = level;
            aura.Rainbow = top;
            aura.ArrowFacing = charging ? state.Facing : 0;
            aura.Look = new ChargeAct.Look
            {
                Center = new Vector2(state.Position.X, state.Position.Y),
                Level = level,
                Levels = ko ? KoTopLevel + 1 : attack.ChargeLevels.Length,
                Color = LevelColor(level),
                Rainbow = top,
                Charging = charging,
                Facing = state.Facing,
                Reach = attack.Hits.Length > 0 ? attack.Hits[0].OffsetX : 1.5f,
                Age = now - aura.Since,
                SinceRise = now - aura.RoseAt,
                Seed = 3 + index * 17,
            };
            if (!ko)
            {
                WatchHit(aura, state, level);
            }
        }

        // ためて出した技が当たった瞬間に、段階の色の大きな星を出す（攻撃 1 回に 1 回）。
        private void WatchHit(Aura aura, in CharacterState state, int level)
        {
            if (state.Action.Kind != ActionKind.Attack)
            {
                aura.Serial = -1;
                return;
            }
            if (aura.Serial != state.Combat.AttackSerial)
            {
                aura.Serial = state.Combat.AttackSerial;
                aura.HitShown = false;
            }
            if (!state.Action.Connected || aura.HitShown || level <= 0)
            {
                return;
            }
            aura.HitShown = true;
            aura.HitBursts++;
            aura.HitAt = Time.time;
            aura.HitWhere = aura.Look.Center + new Vector2(1.6f * state.Facing, 0f);
            aura.HitFacing = state.Facing;
            aura.HitLook = aura.Look;
            if (_audio != null)
            {
                _audio.Play(level >= 3 ? SoundId.Fatal : SoundId.HeavyHit, 0.8f);
            }
        }

        private void Paint(ShapeBrush b, float width)
        {
            foreach (Aura aura in _auras)
            {
                if (aura.Level >= 0)
                {
                    _act.Paint(b, aura.Look);
                }
            }
            foreach (Aura aura in _auras)
            {
                ChargeAct.Look look = aura.HitLook;
                _act.PaintHit(b, aura.HitWhere, look.Level, look.Levels, Time.time - aura.HitAt, aura.HitFacing, look.Color, look.Rainbow, look.Seed);
            }
        }

        private static void Hide(Aura aura)
        {
            aura.Level = -1;
            aura.Rainbow = false;
            aura.Serial = -1;
            aura.ArrowFacing = 0;
        }
    }
}
