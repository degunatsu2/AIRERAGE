using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 操作するキャラクターのコンボの表示（ユーザーの指示、2026-10-13。docs/11_combat_plan.md T3-7）。
    /// - 相手ごとに 1 つ。同時に最大 3 つ（画面の左に縦に並べる）。2 ヒット以上つながったら出す。
    /// - 大きな数字でコンボの数と、コンボが終わったときにもらえるダメージ報酬（docs/12 T4-5。コンボのダメージの 30%）を出し、
    ///   その下に、相手ののけぞりが終わるまでの残りをゲージで示す（格闘ゲームでよくある表示）。
    /// - コンボが切れたら（相手ののけぞりが終わったら）、数に応じた褒め言葉（GOOD〜LEGENDARY。PraiseAct）を、刃の右下に小さく斜めに貼り付け、
    ///   段階に応じた音と一緒に出して消す（ユーザーの要望、2026-12-26・12-31。docs/15 6.83・6.87）。
    /// 見た目は、画面の左から突き出す斜めの刃（ComboAct。2026-12-25 に作り直した。docs/15 6.80）。当てるたびに、曲の調の音階を 1 つずつ上がる
    /// 小さな音を鳴らす（docs/18 4.22）。相手の名前だけは、日本語も出るので字体で描く。
    /// オフライン（SimulationRunner。相手はダミー）とオンライン（OnlineRunner。相手はほかのプレイヤー）のどちらでも使う
    /// （ISimulationFeed。T3-8）。状態を読むだけで、書き換えない。
    /// ローカル対戦（docs/15 T6-5）では、だれのコンボでも出す（_everyone。名前は「当てた人 > 相手」）。
    /// </summary>
    public sealed class ComboHud : MonoBehaviour
    {
        public const int MaxShown = 3;

        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("コンボが切れた後に表示を残す時間の下限（秒。褒め言葉の段階が上がるほど長く残す）")]
        [SerializeField] private float _lingerSeconds = 1.2f;
        [Tooltip("この PC で操作しているキャラクターだけでなく、だれのコンボでも出す（ローカル対戦）")]
        [SerializeField] private bool _everyone;

        private readonly List<Entry> _entries = new List<Entry>();
        // いちばん上の刃の真ん中の高さと、縦の間（画面の左上から。高さ 1080 の座標。ミニマップの下から並べる）。
        private const float Top = 296f;
        private const float Spacing = 176f;
        // コインの数え上げの長さ（秒）。
        private const float CoinSeconds = 0.22f;
        // 曲の調の、音階の高さ（半音。ド・レ・ミ・ソ・ラ）。
        private static readonly int[] Scale = { 0, 2, 4, 7, 9 };

        // CPU のコンボが終わったときの音の大きさ（人のコンボより控えめに）。
        private const float CpuVolume = 0.45f;

        private ISimulationFeed _feed;
        private ICpuRoster _cpus;
        private ActLayer _layer;
        private System.Action<ShapeBrush, float> _paint;
        private readonly ComboAct _act = new ComboAct();
        private GameAudio _audio;

        /// <summary>今表示しているコンボ（テスト用。新しい順）。</summary>
        public IReadOnlyList<Entry> Entries => _entries;

        public sealed class Entry
        {
            /// <summary>相手と、当てた人のキャラクターの番号（ワールドの番号）。</summary>
            public int Target;
            public int Attacker;
            public string Label;
            public int Count;
            public int Coins;
            public float HitstunLeft;
            public float EndedAt = -1f;

            /// <summary>出た時刻と、数が最後に増えた時刻。</summary>
            public float BornAt;
            public float CountAt = -10f;

            /// <summary>数え上げの前のコインの枚数。</summary>
            public float CoinsFrom;

            /// <summary>キャラクターと重なったときの不透明さ（HudOcclusion）。</summary>
            public float Fade = 1f;

            public bool Active => EndedAt < 0f;

            /// <summary>褒め言葉の段階（0 から。刃の色と同じ）。</summary>
            public int Stage => PraiseAct.StageOf(Count);
        }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            if (_feed == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）が設定されていません", this);
                enabled = false;
                return;
            }
            _cpus = _source as ICpuRoster;
            _layer = ActLayer.Create(this, "ComboActs", ActOrder.Combo);
            _paint = Paint;
        }

        /// <summary>コンボの count 回目の音の高さ（2 回目が元の高さ。5 音の音階を上がり、2 オクターブで止まる）。</summary>
        public static float Pitch(int count)
        {
            int step = Mathf.Clamp(count - 2, 0, Scale.Length * 2);
            return Mathf.Pow(2f, (Scale[step % Scale.Length] + 12 * (step / Scale.Length)) / 12f);
        }

        private void Update()
        {
            // この PC で操作しているキャラクターが当てているコンボを、相手ごとに更新する。
            int local = _feed.LocalCharacter;
            int count = _feed.CharacterCount;
            int praise = -1;
            float volume = 0f;
            for (int i = 0; i < count; i++)
            {
                if (i == local)
                {
                    continue;
                }
                CharacterState target = _feed.GetState(i);
                CombatState c = target.Combat;
                bool byShownAttacker = _everyone ? c.LastAttacker != i : local >= 0 && c.LastAttacker == local;
                bool active = target.Action.Kind == ActionKind.Hitstun && c.HasLastAttacker && byShownAttacker && c.ComboCount >= 2;
                Entry entry = Find(i);
                if (active)
                {
                    if (entry == null || !entry.Active || c.ComboCount < entry.Count)
                    {
                        _entries.Remove(entry);
                        string label = _everyone ? $"{_feed.LabelOf(c.LastAttacker)} > {_feed.LabelOf(i)}" : _feed.LabelOf(i);
                        entry = new Entry { Target = i, Attacker = c.LastAttacker, Label = label, BornAt = Time.time };
                        _entries.Insert(0, entry);
                    }
                    if (c.ComboCount != entry.Count)
                    {
                        entry.CoinsFrom = ShownCoins(entry);
                        entry.CountAt = Time.time;
                        PlayStep(c.ComboCount);
                    }
                    entry.Count = c.ComboCount;
                    entry.Coins = CombatRewardRules.DamageRewardAmount(_feed.Rules, c.ComboDamage);
                    entry.HitstunLeft = target.Action.Duration > 0
                        ? Mathf.Clamp01((float)(target.Action.Duration - target.Action.Ticks) / target.Action.Duration)
                        : 0f;
                }
                else if (entry != null && entry.Active)
                {
                    End(entry);
                    praise = Mathf.Max(praise, entry.Stage);
                    volume = Mathf.Max(volume, _cpus != null && _cpus.IsCpu(entry.Attacker) ? CpuVolume : 1f);
                }
            }
            // 相手がいなくなった（オンラインの試合が終わった）コンボも終える。
            foreach (Entry entry in _entries)
            {
                if (entry.Active && (entry.Target >= count || entry.Target == local))
                {
                    End(entry);
                }
            }
            if (praise >= 0)
            {
                // 何人分かが同時に決まったら、いちばん上の段階の音だけ。
                PlaySound(SoundId.PraiseGood + praise, 1f, volume);
            }
            _entries.RemoveAll(e => !e.Active && Time.time - e.EndedAt > Linger(e));
            while (_entries.Count > MaxShown)
            {
                _entries.RemoveAt(_entries.Count - 1);
            }
            if (_entries.Count > 0 && HudFade.Revealed)
            {
                _layer.Draw(_paint);
            }
        }

        private static float ShownCoins(Entry entry) => Mathf.Lerp(entry.CoinsFrom, entry.Coins, UiEase.Expo((Time.time - entry.CountAt) / CoinSeconds));

        private void PlayStep(int count) => PlaySound(SoundId.ComboStep, Pitch(count), 1f);

        private void PlaySound(SoundId id, float pitch, float volume)
        {
            if (_audio == null)
            {
                _audio = FindFirstObjectByType<GameAudio>();
            }
            if (_audio != null)
            {
                _audio.PlayPitched(id, volume, pitch);
            }
        }

        // コンボの数が決まってから、表示を残す長さ（秒）。
        private float Linger(Entry entry) => Mathf.Max(_lingerSeconds, PraiseAct.Hold(entry.Stage));

        private ComboAct.Look LookOf(Entry entry, int index)
        {
            return new ComboAct.Look
            {
                Left = 0f,
                Y = -(Top + index * Spacing),
                Count = entry.Count,
                Coins = ShownCoins(entry),
                Hitstun = entry.HitstunLeft,
                Age = Time.time - entry.CountAt,
                Born = Time.time - entry.BornAt,
                Ended = entry.Active ? -1f : Time.time - entry.EndedAt,
                Linger = Linger(entry),
                Alpha = entry.Fade * HudFade.Reveal,
                Quiet = AccessibilitySettings.Current.Flash01 <= 0.5f,
            };
        }

        // 刃を描く。オプションの HUD SIZE で、左上の角を軸に大きくする（HudScale。docs/23 6.4）。
        private void Paint(ShapeBrush b, float width)
        {
            b.Save();
            b.Move(-width * 0.5f, ShapeGraphic.Height * 0.5f);
            b.Scale(HudScale.Act);
            for (int i = 0; i < _entries.Count; i++)
            {
                _act.Paint(b, LookOf(_entries[i], i));
            }
            b.Restore();
        }

        private static void End(Entry entry)
        {
            entry.EndedAt = Time.time;
            entry.HitstunLeft = 0f;
        }

        private Entry Find(int target)
        {
            foreach (Entry entry in _entries)
            {
                if (entry.Target == target)
                {
                    return entry;
                }
            }
            return null;
        }

        // 相手の名前（刃の下に付く小さな札）と、その手前に重なる褒め言葉の札（2027-01-01 のユーザーの要望）。キャラクターと重なったかも確かめる。
        private void OnGUI()
        {
            if (_entries.Count == 0)
            {
                return;
            }
            float unit = Screen.height / ShapeGraphic.Height * HudScale.Act;
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                ComboAct.Look look = LookOf(entry, i);
                float middle = -look.Y * unit;
                // キャラクターと重なったら透かす（HudOcclusion）。褒め言葉の札が右へはみ出す分も含める。
                float length = ComboAct.Length + 60f + (entry.Active ? 0f : PraiseAct.Overhang);
                entry.Fade = _occlusion.AlphaFor(this, i, new Rect(0f, middle - ComboAct.Height * 0.5f * unit, length * unit, (ComboAct.Height + 34f) * unit));
                float show = UiEase.Expo(UiEase.Span(look.Born, 0.08f, 0.24f)) * (1f - ComboAct.Leaving(look));
                HudFade.Begin(entry.Fade);
                SlantLabel.Draw(new Vector2(22f * unit, middle + (ComboAct.Height * 0.5f + 22f) * unit), 0f, 30f * unit, _everyone ? entry.Label : "vs " + entry.Label,
                    ComboAct.Tier(entry.Count), show);
                HudFade.End();
            }
            if (!HudCanvas.Painting)
            {
                return;
            }
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Active)
                {
                    continue;
                }
                ComboAct.Look look = LookOf(_entries[i], i);
                look.Alpha = 1f;
                HudFade.Begin(_entries[i].Fade);
                ShapeBrush brush = HudCanvas.Begin(Vector2.zero);
                brush.Save();
                brush.Scale(unit);
                _act.PaintPraise(brush, look);
                brush.Restore();
                HudCanvas.End();
                HudFade.End();
            }
        }

        // キャラクターと重なった表示を透かす（HudOcclusion）。
        private readonly HudOcclusion.Link _occlusion = new HudOcclusion.Link();
    }
}
