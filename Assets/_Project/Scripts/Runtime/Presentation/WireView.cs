using System.Collections.Generic;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;
using Airerage.Runtime.Presentation.Vfx;
using Airerage.Runtime.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>ワイヤーの出どころ（CharacterView が決める）。</summary>
    public readonly struct WireOrigin
    {
        /// <summary>ワイヤーを持つ手のひらの位置。null なら体の真ん中から引く。</summary>
        public readonly Vector3? Hand;

        /// <summary>手（なければ体の真ん中）から魔法陣までの距離（m）。</summary>
        public readonly float Reach;

        /// <summary>魔法陣とワイヤーの色（ストックホルダーのコアと同じ色）。</summary>
        public readonly Color Color;

        public WireOrigin(Vector3? hand, float reach, Color color)
        {
            Hand = hand;
            Reach = reach;
            Color = color;
        }

        /// <summary>キャラクターの表示がないとき。</summary>
        public static WireOrigin Body => new WireOrigin(null, 0.7f, StockHolderView.DefaultResonance);
    }

    /// <summary>
    /// ワイヤーの表示（docs/28 4 章）。手のひらの先の魔法陣から、光の線をフック（接続中は接続点）まで引く。描き方は WireLight。
    /// ロープが地形の角に巻き付いているときは、角（支点）で折れ曲がった線にする（D-33）。
    /// 外れたフックを回収している間は、外れた位置からキャラクターへ戻ってくるフックまで線を引く。
    /// 接続中は、接続点の周りに、接続を保てる残り時間（MaxAttachTicks まで）を円形のゲージで示す（_attachGauge があれば。
    /// ユーザーの要望、2026-10-13）。
    /// 状態を読むだけで、書き換えない。
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class WireView : MonoBehaviour
    {
        [Tooltip("接続を保てる残り時間のゲージ（なくてもよい）")]
        [SerializeField] private RingGaugeView _attachGauge;

        private WireLight _light;

        // 雷を帯びたワイヤー（SOLDERER のインバータ）の、ジグザグの点の数と揺れ幅（m）。
        private const int ElectricPoints = 14;
        private const float ElectricJitter = 0.18f;
        private static readonly Color ElectricColor = new Color(1f, 0.95f, 0.35f);
        private static readonly Color ElectricEndColor = new Color(0.45f, 0.85f, 1f);

        // プラズマ球の電気を帯びたワイヤー（研究所。2026-11-20 の要望）の色: 球の中の光の筋と同じ赤紫〜青紫。1 区間あたりの点の数。
        private static readonly Color ChargedColor = new Color(1f, 0.6f, 1f);
        private static readonly Color ChargedEndColor = new Color(0.6f, 0.5f, 1f);
        private const int ChargedPointsPerSegment = 10;
        private readonly List<Vector3> _rope = new List<Vector3>();

        /// <summary>雷を帯びた見た目で描いているか（テスト用）。</summary>
        public bool ShowsElectric { get; private set; }

        /// <summary>プラズマ球の電気を帯びた見た目で描いているか（テスト用）。</summary>
        public bool ShowsCharged { get; private set; }

        /// <summary>電気を帯びているとき、接続点（球の真ん中）と、ロープが球から出ていく向きの次の点（支点かキャラクター）。</summary>
        public Vector3 ChargedAnchor { get; private set; }
        public Vector3 ChargedToward { get; private set; }

        /// <summary>接続を保てる残り時間のゲージ（なければ null）。</summary>
        public RingGaugeView AttachGauge => _attachGauge;

        /// <summary>手のひらの先に魔法陣を出しているか（テスト用）。</summary>
        public bool ShowsCircle => _light != null && _light.ShowsCircle;

        /// <summary>魔法陣の真ん中（テスト用）。</summary>
        public Vector3 CircleCenter => _light != null ? _light.CircleCenter : transform.position;

        private void Awake()
        {
            _light = new WireLight(GetComponent<LineRenderer>(), name + "Light");
            Hide();
        }

        private void OnDisable()
        {
            Hide();
        }

        private void OnDestroy()
        {
            _light?.Dispose();
        }

        /// <param name="charged">ワイヤーが電気を帯びているか（研究所のプラズマ球につないでいる。Core の StageZones.IsWireCharged）。</param>
        /// <param name="origin">ワイヤーの出どころと色（CharacterView.WireOrigin）。</param>
        public void Render(in CharacterState previous, in CharacterState current, float alpha, WireTuning tuning, bool charged, in WireOrigin origin)
        {
            WireState wire = current.Wire;
            if (wire.Phase != WirePhase.Firing && wire.Phase != WirePhase.Attached && wire.Phase != WirePhase.Retracting)
            {
                ShowsElectric = false;
                ShowsCharged = false;
                _light.Release();
                HideGauge();
                return;
            }

            Vector3 from = origin.Hand ?? Vector3.Lerp(previous.Position.ToUnity(), current.Position.ToUnity(), alpha);
            Vector3 to;
            if (wire.Phase == WirePhase.Attached)
            {
                to = wire.Anchor.ToUnity();
            }
            else if (wire.Phase == WirePhase.Retracting && wire.Whip)
            {
                // 鞭（インバータの間に外れて、押したまま）: 伸ばしたまま振り回す。
                to = Vector3.Lerp(previous.Wire.Whip ? previous.Wire.HookPosition.ToUnity() : wire.HookPosition.ToUnity(),
                    wire.HookPosition.ToUnity(), alpha);
            }
            else if (wire.Phase == WirePhase.Retracting)
            {
                // 外れた位置（HookPosition）から、回収の時間をかけてキャラクターへ戻す。
                float progress = tuning.MissRetractTicks > 0 ? Mathf.Clamp01((wire.PhaseTicks + alpha) / tuning.MissRetractTicks) : 1f;
                to = Vector3.Lerp(wire.HookPosition.ToUnity(), from, progress);
            }
            else
            {
                // 直前のティックもフックが飛んでいれば補間する（射出した直後は現在の位置）。
                to = previous.Wire.Phase == WirePhase.Firing
                    ? Vector3.Lerp(previous.Wire.HookPosition.ToUnity(), wire.HookPosition.ToUnity(), alpha)
                    : wire.HookPosition.ToUnity();
            }

            bool attached = wire.Phase == WirePhase.Attached;
            charged &= attached;
            ShowsElectric = current.Combat.InverterOn;
            ShowsCharged = charged;

            // キャラクター → 最後の支点 → … → 最初の支点 → 接続点。
            _rope.Clear();
            _rope.Add(from);
            for (int i = attached ? wire.Pivots.Count - 1 : -1; i >= 0; i--)
            {
                _rope.Add(wire.Pivots[i].ToUnity());
            }
            _rope.Add(to);

            List<Vector3> points = _light.Points;
            points.Clear();
            if (charged)
            {
                // 電気を帯びたワイヤー: 区間ごとに両端を固定して、間を細かく揺らす（球の中の光の筋のように、細かくちらつく）。
                ChargedAnchor = to;
                ChargedToward = _rope[_rope.Count - 2];
                AddJagged(points, ChargedPointsPerSegment, 0.81f, 0.43f, 40f, ElectricJitter * 1.3f);
            }
            else if (ShowsElectric && _rope.Count == 2)
            {
                // 雷を帯びたワイヤー（SOLDERER のインバータ）。
                AddJagged(points, ElectricPoints - 1, 0.73f, 0.37f, 30f, ElectricJitter * (wire.Whip ? 1.6f : 1f));
            }
            else
            {
                points.AddRange(_rope);
            }
            // 電気を帯びたロープは太く（遠くからも分かるように）。
            _light.Show(attached, origin.Reach, origin.Color, charged ? ChargedColor : ShowsElectric ? ElectricColor : origin.Color,
                charged ? ChargedEndColor : ShowsElectric ? ElectricEndColor : origin.Color, charged ? 1.6f : 1f);
            if (_attachGauge != null)
            {
                if (wire.Phase == WirePhase.Attached && tuning.MaxAttachTicks > 0)
                {
                    float left = 1f - (wire.PhaseTicks + alpha) / tuning.MaxAttachTicks;
                    if (current.TorrentHoldTicks > 0)
                    {
                        // 激流（下水道の放流）の中では、こらえていられる残り（0.5 秒）の方が短ければそちら（2026-12-01 の要望）。
                        left = Mathf.Min(left, 1f - (current.TorrentHoldTicks + alpha) / StageZone.TorrentHoldTicks);
                    }
                    _attachGauge.Show(to, Mathf.Max(0f, left));
                }
                else if (_attachGauge.IsShowing)
                {
                    _attachGauge.Hide();
                }
            }
        }

        // _rope の 1 区間を count 個に分け、間の点を横へ揺らして points に足す。
        private void AddJagged(List<Vector3> points, int count, float grain, float speed, float rate, float amount)
        {
            int frame = Mathf.FloorToInt(Time.time * rate);
            int k = 0;
            for (int seg = 0; seg < _rope.Count - 1; seg++)
            {
                Vector3 start = _rope[seg];
                Vector3 along = _rope[seg + 1] - start;
                Vector3 side = new Vector3(-along.y, along.x, 0f).normalized;
                for (int i = 0; i < count; i++, k++)
                {
                    float jitter = i == 0 ? 0f : (Mathf.PerlinNoise(k * grain, frame * speed) - 0.5f) * 2f * amount;
                    points.Add(start + along * (i / (float)count) + side * jitter);
                }
            }
            points.Add(_rope[_rope.Count - 1]);
        }

        private void Hide()
        {
            _light?.Hide();
            ShowsElectric = false;
            ShowsCharged = false;
            HideGauge();
        }

        private void HideGauge()
        {
            if (_attachGauge != null && _attachGauge.IsShowing)
            {
                _attachGauge.Hide();
            }
        }
    }
}
