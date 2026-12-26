using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 自分の特殊攻撃 2 つと必殺技の表示（docs/13_character_plan.md T5-4）。画面の下の中央に、斜めの札を 3 枚並べる
    /// （左から 特殊攻撃 1・特殊攻撃 2・必殺技。キー、技の名前か絵）。
    /// - 特殊攻撃: クールタイムの間は、たまった分だけ左から色がつき、残りの秒数を出す。使えるときは縁が明るい。
    /// - 必殺技: ゲージ（0〜100%）のたまった分だけ金色がつき、％を小数第 1 位まで出す。必殺技を出せる量（キャラクターごと）の位置に
    ///   虹色の線を引く。出せるようになったら縁が虹色に光って「READY!」（ユーザーの要望、2026-10-15）。
    /// - 使えるようになった瞬間は札が白く光り、小さな音を鳴らす（_audio があれば）。技を出している間は縁が白い。
    /// - 長押しの技をためている間は「HOLD」（セーフティボックスなら預ける枚数）、効果が続いている間（置いた金庫がある）は「ACTIVE」。
    /// - 使えるようになった瞬間は、自分のキャラクターの頭上にも小さな通知（技の名前。絵があれば絵）を出す（札を見なくても分かるように。
    ///   ユーザーの要望、2026-10-15）。この PC で操作しているキャラクターのものだけなので、ほかのプレイヤーには見えない。
    /// 技の絵は、キャラクターのアセット（CharacterConfigAsset）にあれば使う（まだない）。
    /// THIEF（docs/14 1.6）: タレントスナッチでコピーした技は、その技の名前と「STOLEN」、奪ったギミック・仕掛けは、その名前と「PLACE」
    /// （絵は出さない）。バンクハイストの詠唱中は、得られる枚数と詠唱した秒数。拠点から遠くて出せないときは「NEAR BANK」。
    /// ローカル対戦（docs/15 T6-5）では人ごとに 1 つ置く（_player）。画面の下を人数で等分して、自分の番号の場所に札と名前（P1 など）を出す
    /// （狭ければ縮める）。頭上の通知も、その人のキャラクターに出す。
    /// 逆転の恩恵（確定コインの順位が 2 位以下で、毎秒ゲージを得ている。CatchUpRules。ユーザーの要望、2026-11-02）を受けている間は、
    /// 必殺技の札の真上に白い縁の四角の印（上向きの矢印と順位）を出す。順位が変わると、前の印が大きくなりながら消え、新しい印が白く
    /// 光りながら縮んで現れる。
    /// アイテムを拾ったときは、札の真上に拾ったアイテムの絵・名前・効果の札をフェードインして出し、しばらくしたらフェードアウトする
    /// （ユーザーの要望、2026-11-05。docs/20_item_plan.md）。この札はほかの表示より前に描き（SkillHudFront。GUI.depth）、キャラクターと
    /// 重なっても透かさない。アクティブアイテムのクールタイムが終わったときも、技と同じ頭上の通知（アイテムの絵）と音を出す。
    /// オフライン（SimulationRunner）とオンライン（OnlineRunner）のどちらでも使う（ISimulationFeed）。状態を読むだけで、書き換えない。
    /// </summary>
    public sealed class SkillHud : MonoBehaviour
    {
        public const int SlotCount = 3;
        private const int SlotWidth = 118;
        private const int SlotHeight = 60;
        private const float SlotGap = 10f;
        private const float BottomMargin = 16f;
        private const int Slant = 14;
        private const int LineWidth = Slant + 6;
        private const float ReadyFlashSeconds = 0.35f;

        // 使えるようになった瞬間に、左から右へ走る光の帯の時間と、使えるゲージの間に帯を走らせる間隔（曲の拍）。
        private const float SweepSeconds = 0.34f;
        private const int SweepWidth = 46;
        private const int SuperSweepBeats = 4;
        // スタックのゲージ（札の左の縁に沿った細い帯。ユーザーの要望、2026-10-16）。
        private const int StackWidth = 5;
        private const int StackSpacing = 4;
        private const int StackGap = 2;
        // バンクハイストのゲージの帯（札の中の底の縁の上。2 本）の太さと間、縁の内側までの幅（ピクセル）と、10 秒ごとの帯の色。
        private const int HeistBarHeight = 4;
        private const int HeistBarGap = 1;
        private const float HeistBarInset = 3f;
        private static readonly Color HeistTenColor = new Color(1f, 0.55f, 0.15f);

        /// <summary>頭上の通知を出している長さ（秒）。</summary>
        public const float HeadNoticeSeconds = 1.4f;

        // 逆転の恩恵の印（必殺技の札の真上のすぐ上。幅と高さ、札との間、現れる・消える秒数。文字が枠に収まるよう横長に。2026-11-02 の指摘）。
        private const float BuffWidth = 92f;
        private const float BuffHeight = 30f;
        private const float BuffGap = 3f;
        private const float BuffInSeconds = 0.4f;
        private const float BuffOutSeconds = 0.35f;
        private static readonly Color BuffColor = new Color(0.55f, 1f, 0.55f);

        private static readonly AttackSlot[] Slots = { AttackSlot.Special1, AttackSlot.Special2, AttackSlot.Super };
        // 札の上のキーの名前（キーボード、ゲームパッド）。ローカル対戦は人ごとに機器が違うので両方、ほかは使っている機器の方だけ
        // （オプションの BUTTON PROMPTS。InputPrompts。docs/23 6.4。U-8）。
        private static readonly string[] KeyNames = { "Q", "E", "R" };
        private static readonly string[] PadNames = { "LT", "RT", "Y" };
        private static readonly string[] BothNames = { "Q / LT", "E / RT", "R / Y" };
        private static readonly Color Fill = new Color(0.03f, 0.05f, 0.09f, 0.82f);
        private static readonly Color Idle = new Color(0.45f, 0.5f, 0.6f, 0.9f);
        private static readonly Color SpecialColor = new Color(0.35f, 0.85f, 1f);
        private static readonly Color SuperColor = new Color(1f, 0.78f, 0.2f);

        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("使えるようになったときの音（なくてもよい）")]
        [SerializeField] private GameAudio _audio;
        [Tooltip("頭上の通知の位置を画面に写すカメラ（なければ頭上の通知を出さない）")]
        [SerializeField] private Camera _camera;
        [Tooltip("表示するキャラクターの番号（-1 ならこの PC で操作しているキャラクター。0 以上なら、画面の下を人数で等分した場所に出す。ローカル対戦）")]
        [SerializeField] private int _player = -1;

        private readonly Slot[] _slots = { new Slot(), new Slot(), new Slot() };
        private readonly HudOcclusion.Link _occlusion = new HudOcclusion.Link();
        private readonly List<HeadNotice> _notices = new List<HeadNotice>();
        private readonly Texture2D[] _partial = new Texture2D[SlotCount];
        private readonly int[] _partialWidth = { -1, -1, -1 };
        private readonly Texture2D[] _stack = new Texture2D[SlotCount];
        private readonly int[] _stackKey = { -1, -1, -1 };
        private Color32[] _pixels;
        private ISimulationFeed _feed;
        private Texture2D _fill;
        private Texture2D _frame;
        private Texture2D _line;
        private Texture2D _sweep;
        private MusicClock _clock;
        private readonly Texture2D[] _heistBands = new Texture2D[2];
        private GUIStyle _key;
        private GUIStyle _name;
        private GUIStyle _number;
        private GUIStyle _notice;
        private GUIStyle _buff;
        private Texture2D _upArrow;
        private readonly List<CharacterState> _states = new List<CharacterState>();
        private int _buffRank;
        private int _fadingRank;
        private float _buffChangedAt = -10f;
        // 拾ったアイテムの札（ItemBag.PickupCount が増えたら出す）。
        private const float PickupInSeconds = 0.32f;
        private const float PickupHoldSeconds = 2.83f;
        private const float PickupOutSeconds = 0.3f;
        private const float PickupHeight = 78f;
        private const float PickupWidthExtra = 70f;
        private int _pickupSeen = -1;
        private int _pickupCharacter = -1;
        private Airerage.Core.Items.ItemId _pickupItem;
        private float _pickupAt = -10f;
        private GUIStyle _pickupName;
        private GUIStyle _pickupKind;
        private GUIStyle _pickupText;
        // アイテムバッグの枠ごとの「使える」（頭上の通知を出すため。持っているアイテムが変わった枠は数え直す）。
        private readonly bool[] _itemReady = new bool[Airerage.Core.Items.ItemCatalog.BagSlots];
        private readonly Airerage.Core.Items.ItemId[] _itemSeen = new Airerage.Core.Items.ItemId[Airerage.Core.Items.ItemCatalog.BagSlots];
        private int _itemCharacter = -1;
        private SkillHudFront _front;
        private readonly ItemWheel _wheel = new ItemWheel();

        /// <summary>ゲームパッドの ITEM MENU の頭上のアイテムバッグ（テスト用）。</summary>
        public ItemWheel Wheel => _wheel;

        /// <summary>札 1 枚の今の表示（テスト用）。</summary>
        public sealed class Slot
        {
            /// <summary>表示しているか（操作するキャラクターがいるか）。</summary>
            public bool Shown;

            /// <summary>使えるか（特殊攻撃はクールタイムが 0、必殺技はゲージが足りる）。</summary>
            public bool Ready;

            /// <summary>技を出している間か。</summary>
            public bool InUse;

            /// <summary>色のついた割合（0〜1。特殊攻撃はクールタイムのたまった分、必殺技はゲージの 0〜100%）。</summary>
            public float Fill;

            /// <summary>虹色の線の位置（0〜1。必殺技を出せるゲージの量。線がなければ負）。</summary>
            public float Line = -1f;

            /// <summary>中央の文字（技の名前、残りの秒数、ゲージの％）。</summary>
            public string Text = string.Empty;

            /// <summary>下の小さな文字（技の名前、「READY!」。なければ空）。</summary>
            public string Label = string.Empty;

            /// <summary>使えるようになった回数（光った回数。最初から使えるときは数えない）。</summary>
            public int ReadyCount;

            public float ReadyAt = -10f;

            /// <summary>技を出し始めた時刻。</summary>
            public float UsedAt = -10f;

            /// <summary>今見せている、色のついた割合（Fill を滑らかに追いかける）。</summary>
            public float ShownFill;
            public string Name = string.Empty;

            /// <summary>技の絵（なければ null。文字で出す）。</summary>
            public Texture2D Icon;

            /// <summary>続けて使える回数（スタック）。2 以上なら札の左にスタックのゲージを出す（1 なら出さない）。</summary>
            public int MaxCharges = 1;

            /// <summary>たまっているスタック（使える回数 ＋ 次の 1 つのたまった割合。0〜MaxCharges）。</summary>
            public float Stacks;

            /// <summary>
            /// バンクハイスト（THIEF の R）の詠唱中の、5 秒ごとにいっぱいになるゲージと 10 秒ごとにいっぱいになるゲージ（0〜1。詠唱して
            /// いなければ負。札の上に細い横の帯で出す。ユーザーの要望、2026-10-29）。
            /// </summary>
            public float HeistFive = -1f;
            public float HeistTen = -1f;

            /// <summary>スタックのゲージのたまった割合（0〜1。2 スタックで 1 つたまっていれば 0.5）。</summary>
            public float StackFill => MaxCharges > 1 ? Mathf.Clamp01(Stacks / MaxCharges) : 0f;
        }

        /// <summary>頭上の通知 1 つ。</summary>
        public sealed class HeadNotice
        {
            public string Text;
            public Texture2D Icon;
            public Color Color;
            public float At;
        }

        /// <summary>出す人の番号（ローカル対戦。-1 なら自分のキャラクター）。</summary>
        public int Player => _player;

        /// <summary>左から 特殊攻撃 1・特殊攻撃 2・必殺技 の札の表示（テスト用）。</summary>
        public Slot SlotOf(int index) => _slots[index];

        /// <summary>今出している頭上の通知（古い順。テスト用）。</summary>
        public IReadOnlyList<HeadNotice> HeadNotices => _notices;

        /// <summary>これまでに出した頭上の通知の数（テスト用）。</summary>
        public int HeadNoticeCount { get; private set; }

        /// <summary>逆転の恩恵の印に出している順位（恩恵がなければ 0）と、印が変わった回数（テスト用）。</summary>
        public int BuffRank => _buffRank;
        public int BuffChangeCount { get; private set; }

        /// <summary>拾ったアイテムの札を出した回数と、最後に出したアイテム（テスト用）。</summary>
        public int PickupPopupCount { get; private set; }
        public Airerage.Core.Items.ItemId PickupPopupItem => _pickupItem;

        /// <summary>拾ったアイテムの札を出しているか（フェードアウトの間を含む）。</summary>
        public bool PickupPopupShown => Time.time - _pickupAt < PickupInSeconds + PickupHoldSeconds + PickupOutSeconds;

        /// <summary>英語の順位の書き方（2ND、3RD、4TH など）。</summary>
        public static string RankText(int rank)
        {
            int tens = rank % 100;
            string suffix = tens >= 11 && tens <= 13 ? "TH" : (rank % 10) switch { 1 => "ST", 2 => "ND", 3 => "RD", _ => "TH" };
            return rank + suffix;
        }

        /// <summary>ゲージ（0.1% 単位）を「64.3%」の形にする（小数第 1 位まで。ユーザーの要望、2026-10-15）。</summary>
        public static string PercentText(int gauge)
        {
            int value = Mathf.Max(0, gauge);
            int per = CombatTuning.GaugePerPercent;
            return $"{value / per}.{value % per * 10 / per}%";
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
            // 拾ったアイテムの札をほかの表示より前に描く部品（実行中に足す）。
            _front = gameObject.AddComponent<SkillHudFront>();
            _front.Hud = this;
        }

        private void OnDestroy()
        {
            _wheel.Release();
            foreach (Texture2D texture in new[] { _fill, _frame, _line, _sweep, _upArrow, _partial[0], _partial[1], _partial[2], _stack[0], _stack[1], _stack[2] })
            {
                if (texture != null)
                {
                    Destroy(texture);
                }
            }
        }

        // 表示するキャラクターの番号（いなければ範囲の外）。
        private int Shown => _player >= 0 ? _player : _feed.LocalCharacter;

        private void Update()
        {
            // 試合の後のリプレイを見せている間は止める（docs/23 T10-11）。覚えている様子を試合のままにしておけば、戻ったときに
            // リプレイとの差を出来事と見なさない。
            if (InstantReplay.ShowingOn(_feed))
            {
                return;
            }
            int local = Shown;
            // CPU（シングルモード）の技の札は出さない。観戦の人に全員の札の帯を出している間は、帯の中に出す（SpectatorBoardHud。
            // docs/23 T10-22）。
            bool shown = local >= 0 && local < _feed.CharacterCount && !(_feed is ICpuRoster cpus && cpus.IsCpu(local))
                && !(_player < 0 && _feed is ISpectatorBoard board && board.SpectatorBoardShown);
            for (int i = 0; i < SlotCount; i++)
            {
                Slot slot = _slots[i];
                if (!shown)
                {
                    slot.Shown = false;
                    continue;
                }
                bool wasShown = slot.Shown;
                bool wasReady = slot.Ready;
                bool wasInUse = slot.InUse;
                Describe(_feed, local, i, slot);
                slot.Shown = true;
                if (wasShown && slot.InUse && !wasInUse)
                {
                    slot.UsedAt = Time.time;
                }
                // 減るときは速く抜け、たまるときは滑らかに追いかける。
                float rate = slot.Fill < slot.ShownFill ? 20f : 14f;
                slot.ShownFill = wasShown ? Mathf.Lerp(slot.ShownFill, slot.Fill, 1f - Mathf.Exp(-rate * Time.deltaTime)) : slot.Fill;
                if (wasShown && slot.Ready && !wasReady)
                {
                    slot.ReadyCount++;
                    slot.ReadyAt = Time.time;
                    slot.ShownFill = slot.Fill;
                    if (_audio != null)
                    {
                        _audio.Play(SoundId.SkillReady, 0.6f);
                    }
                    AddHeadNotice(slot, Slots[i] == AttackSlot.Super ? SuperColor : SpecialColor);
                }
            }
            _notices.RemoveAll(n => Time.time - n.At >= HeadNoticeSeconds);
            UpdateBuff(shown ? local : -1);
            UpdatePickup(shown ? local : -1);
            UpdateItemReady(shown ? local : -1);
            _wheel.Update(_feed, shown ? local : -1);
        }

        /// <summary>
        /// 番号 player の人の、左から index 番目（0 特殊攻撃 1・1 特殊攻撃 2・2 必殺技）の札の今の表示を slot に書く（使えるか・色のついた割合・
        /// 虹色の線・文字・スタック。光った回数と頭上の通知は数えない）。自分の札と観戦の人の札（SpectatorBoardHud。docs/23 T10-22）で使う。
        /// </summary>
        public static void Describe(ISimulationFeed feed, int player, int index, Slot slot)
        {
            int local = player;
            int i = index;
            CharacterState state = feed.GetState(local);
            CombatTuning combat = feed.GetConfig(local).Combat;
            CharacterConfigAsset character = feed.CharacterOf(local);
            AttackSlot move = Slots[i];
            // 効果中にもう一度出せる技（ウインドクローク）は、効果中は「使える」として知らせない（札に GUST と出す）。
            bool recast = move != AttackSlot.Super && ActionController.CanRecast(state, move, combat);
            // 連続技（イナズマステップ）の続きを出せる間は、「使える」として知らせない（札に残りの回数を出す）。
            bool chaining = move == AttackSlot.Special1 && state.Combat.ChainTicksLeft > 0;
            bool ready = ActionController.CanUse(state, move, combat) && !recast && !chaining;
            string moveName = combat.Get(move).Name;
            slot.Name = string.IsNullOrEmpty(moveName) ? (move == AttackSlot.Super ? "SUPER" : $"SPECIAL {i + 1}") : moveName;
            slot.Icon = character != null ? character.IconOf(move) : null;
            // タレントスナッチで奪ったもの（THIEF の Q）。
            string stolen = move == AttackSlot.Special1 ? StolenLabel(state.Combat) : null;
            if (stolen != null)
            {
                slot.Icon = null;
                if (state.Combat.StealKind != StealKind.Skill)
                {
                    slot.Name = StolenName(feed, state.Combat);
                }
            }
            slot.Ready = ready;
            slot.InUse = state.Action.Kind == ActionKind.Attack && state.Action.Attack == move;
            slot.MaxCharges = move == AttackSlot.Super ? 1 : combat.MaxChargesOf(move);
            slot.Stacks = 0f;
            slot.HeistFive = -1f;
            slot.HeistTen = -1f;
            if (move == AttackSlot.Super)
            {
                slot.Fill = Mathf.Clamp01(state.Combat.Gauge / (float)CombatTuning.MaxGauge);
                slot.Line = Mathf.Clamp01(combat.SuperGaugeCost / (float)CombatTuning.MaxGauge);
                slot.Text = PercentText(state.Combat.Gauge);
                // コズミックレイは、ゲージがたまっていても自分のポータルが 2 つないと出せない。
                bool needsPortals = combat.Super.Effect == Airerage.Core.Skills.SkillEffect.CosmicRay
                    && state.Combat.Gauge >= combat.SuperGaugeCost && state.Combat.PortalCount < 2;
                // バンクハイストは、拠点の近くでなければ出せない（THIEF の R）。
                bool heist = combat.Super.Effect == Airerage.Core.Skills.SkillEffect.BankHeist;
                bool needsBank = heist && state.Combat.Gauge >= combat.SuperGaugeCost && !state.Combat.NearBank;
                slot.Label = ready ? "READY!" : needsPortals ? "PORTAL x2" : needsBank ? "NEAR BANK" : slot.Name;
                if (heist && state.Combat.HeistTicks > 0)
                {
                    // 詠唱中: 今止めたときに得る枚数と、詠唱した秒数。
                    int chanted = state.Combat.HeistTicks - 1;
                    slot.Text = $"+{feed.GetConfig(local).Skills.Thief.HeistCoins(chanted)}";
                    slot.Label = $"HEIST {chanted * SimTime.DeltaTime:0.0}s";
                    int five = 5 * SimTime.TicksPerSecond;
                    slot.HeistFive = chanted % five / (float)five;
                    slot.HeistTen = chanted % (five * 2) / (float)(five * 2);
                }
            }
            else
            {
                int total = combat.CooldownTicksOf(move);
                int left = move == AttackSlot.Special1 ? state.Combat.Special1CooldownTicksLeft : state.Combat.Special2CooldownTicksLeft;
                slot.Line = -1f;
                if (state.Combat.Holding && state.Combat.HoldSlot == move)
                {
                    // 長押しでためている（セーフティボックスなら、預ける枚数）。
                    int deposit = HoldDepositHud.DepositOf(state, feed.GetConfig(local));
                    int max = Mathf.Max(1, combat.Get(move).HoldMaxTicks);
                    slot.Fill = Mathf.Clamp01(state.Combat.HoldTicks / (float)max);
                    bool aiming = combat.Get(move).AimHold;
                    slot.Text = deposit >= 0 ? $"-{deposit}" : aiming ? "AIM" : "HOLD";
                    slot.Label = aiming ? slot.Name : "HOLD";
                }
                else if (chaining)
                {
                    // 連続技の続きを出せる残りの時間と回数（SOLDERER のイナズマステップ）。
                    AttackData chain = combat.Get(move);
                    slot.Fill = Mathf.Clamp01(state.Combat.ChainTicksLeft / (float)Mathf.Max(1, chain.ChainWindowTicks));
                    slot.Text = $"x{Mathf.Max(0, chain.ChainMax - state.Combat.ChainCount)}";
                    slot.Label = "CHAIN";
                }
                else if (left == CombatState.CooldownWhileActive)
                {
                    // 技の効果が続いている（セーフティボックスを置いている）。クールタイムは効果が終わってから。
                    slot.Fill = 1f;
                    slot.Text = recast ? "GUST" : "ACTIVE";
                    slot.Label = recast ? "ACTIVE" : slot.Name;
                }
                else
                {
                    slot.Fill = total <= 0 ? 1f : 1f - Mathf.Clamp01(left / (float)total);
                    slot.Text = ready ? slot.Name : (left * SimTime.DeltaTime).ToString("0.0");
                    slot.Label = ready ? stolen ?? string.Empty : slot.Name;
                }
                int charges = slot.MaxCharges;
                if (charges > 1)
                {
                    // 続けて使える技（ワープポータル）: 残りの回数と、次が戻るまで。ゲージは 使える回数 ＋ 次の 1 つのたまった割合。
                    int spent = move == AttackSlot.Special1 ? state.Combat.Special1Spent : state.Combat.Special2Spent;
                    float next = spent > 0 && total > 0 && left > 0 ? 1f - Mathf.Clamp01(left / (float)total) : 0f;
                    slot.Stacks = Mathf.Clamp(charges - spent + next, 0f, charges);
                    if (left != CombatState.CooldownWhileActive && !(state.Combat.Holding && state.Combat.HoldSlot == move))
                    {
                        slot.Label = left > 0 && ready ? $"x{charges - spent}  {left * SimTime.DeltaTime:0.0}" : $"x{charges - spent}";
                    }
                }
            }
        }

        /// <summary>アイテムのクールタイムが終わって頭上に通知を出した回数（テスト用）。</summary>
        public int ItemReadyCount { get; private set; }

        // アクティブアイテムのスタックが 0 から戻ったら、頭上に通知（アイテムの絵）と音。拾った・持ち替えた枠は、その時点の状態から数える。
        private void UpdateItemReady(int local)
        {
            if (local < 0)
            {
                _itemCharacter = -1;
                return;
            }
            CharacterState state = _feed.GetState(local);
            Airerage.Core.Items.ItemBag bag = state.Items;
            Airerage.Core.Items.ItemTuning tuning = ItemValues;
            bool fresh = local != _itemCharacter;
            _itemCharacter = local;
            for (int i = 0; i < _itemReady.Length; i++)
            {
                Airerage.Core.Items.ItemId id = bag.Get(i);
                bool ready = Airerage.Core.Items.ItemCatalog.IsActive(id) && Airerage.Core.Items.ItemRules.ChargesLeft(bag, i, tuning) > 0;
                if (!fresh && id == _itemSeen[i] && ready && !_itemReady[i])
                {
                    ItemReadyCount++;
                    if (_audio != null)
                    {
                        _audio.Play(SoundId.SkillReady, 0.6f);
                    }
                    _notices.Add(new HeadNotice { Text = ItemTexts.Name(id), Icon = ItemIcons.Get(id), Color = ItemIcons.Accent(id), At = Time.time });
                    HeadNoticeCount++;
                }
                _itemSeen[i] = id;
                _itemReady[i] = ready;
            }
        }

        // 値は全員で同じ（ItemTuning の初めの値）。
        private static readonly Airerage.Core.Items.ItemTuning ItemValues = new Airerage.Core.Items.ItemTuning();

        // 拾った回数が増えたら、最後に拾ったアイテムの札を出す（表示するキャラクターが変わったときは数え直す）。
        private void UpdatePickup(int local)
        {
            if (local < 0)
            {
                _pickupCharacter = -1;
                return;
            }
            Airerage.Core.Items.ItemBag bag = _feed.GetState(local).Items;
            if (local != _pickupCharacter)
            {
                _pickupCharacter = local;
                _pickupSeen = bag.PickupCount;
                return;
            }
            if (bag.PickupCount != _pickupSeen)
            {
                _pickupSeen = bag.PickupCount;
                var item = (Airerage.Core.Items.ItemId)bag.LastPicked;
                if (Airerage.Core.Items.ItemCatalog.IsValid(item))
                {
                    _pickupItem = item;
                    _pickupAt = Time.time;
                    PickupPopupCount++;
                }
            }
        }

        // 拾ったアイテムの札（札の全体の幅より少し広い、斜めの札。左に絵、右に名前・種類・効果）。下の端を bottom に合わせる。
        private void DrawPickup(float center, float bottom, float width)
        {
            float age = Time.time - _pickupAt;
            float end = PickupInSeconds + PickupHoldSeconds + PickupOutSeconds;
            if (age >= end || !Airerage.Core.Items.ItemCatalog.IsValid(_pickupItem))
            {
                return;
            }
            // アイテムの色の帯が左から右へ走り、右へ剥がれて中身が見える。終わりは、同じ帯が左から覆って、右へ抜ける。
            float leave = age - PickupInSeconds - PickupHoldSeconds;
            float run = UiEase.Expo(UiEase.Span(age, 0f, 0.13f));
            float peel = UiEase.Glide(UiEase.Span(age, 0.1f, PickupInSeconds - 0.1f));
            float cover = UiEase.Glide(UiEase.Span(leave, 0f, PickupOutSeconds * 0.5f));
            float gone = UiEase.InCubic(UiEase.Span(leave, PickupOutSeconds * 0.45f, PickupOutSeconds * 0.55f));
            // 画面からはみ出さない所に置く（ローカル対戦の端の人の札など）。
            float left = Mathf.Clamp(center - width * 0.5f, 4f, Mathf.Max(4f, Screen.width - width - 4f));
            var rect = new Rect(left, bottom - PickupHeight, width, PickupHeight);
            Color accent = ItemIcons.Accent(_pickupItem);
            Color previous = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            if (peel > 0f && cover < 1f)
            {
                GUI.color = HudFade.Apply(Fill);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = HudFade.Apply(new Color(accent.r, accent.g, accent.b, 1f));
                GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.x, rect.y, 4f, rect.height), Texture2D.whiteTexture);
                // 右の縁（なかったので、縁の右側が切れて見えた。2026-11-06 の指摘）。
                GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), Texture2D.whiteTexture);
                float icon = PickupHeight - 16f;
                Texture2D texture = ItemIcons.Get(_pickupItem);
                if (texture != null)
                {
                    // 絵は、少し回りながら大きく飛び出して収まる。
                    float stamp = UiEase.Span(age, 0.13f, 0.26f);
                    var at = new Rect(rect.x + 12f, rect.y + 8f, icon, icon);
                    GUI.matrix = matrix * HudScale.Around(at.center, 0.4f + 0.6f * UiEase.OutBack(stamp, 2.6f), -16f * (1f - UiEase.Expo(stamp)));
                    GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, UiEase.Clamp01(stamp * 5f)));
                    GUI.DrawTexture(at, texture, ScaleMode.ScaleToFit);
                    GUI.matrix = matrix;
                }
                float textX = rect.x + 20f + icon;
                float textWidth = rect.xMax - 10f - textX;
                for (int line = 0; line < 2; line++)
                {
                    // 名前と種類、少し遅れて効果の文が、左から滑り込む。
                    float slide = UiEase.Expo(UiEase.Span(age, 0.17f + 0.06f * line, 0.24f));
                    float x = textX - 18f * (1f - slide);
                    GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, UiEase.Clamp01(slide * 1.6f - 0.4f)));
                    if (line == 0)
                    {
                        _pickupName.normal.textColor = Color.white;
                        GameFonts.Label(new Rect(x, rect.y + 5f, textWidth, 22f), ItemTexts.Name(_pickupItem), _pickupName);
                        _pickupKind.normal.textColor = Color.Lerp(accent, Color.white, 0.45f);
                        GameFonts.Label(new Rect(textX, rect.y + 5f, textWidth, 22f), ItemTexts.Kind(_pickupItem), _pickupKind);
                    }
                    else
                    {
                        _pickupText.normal.textColor = new Color(0.86f, 0.9f, 0.96f);
                        GameFonts.Label(new Rect(x, rect.y + 27f, textWidth, rect.height - 31f), ItemTexts.Description(_pickupItem), _pickupText);
                    }
                }
            }
            // 覆う帯（来るときは右へ剥がれ、帰るときは左から覆って右へ抜ける）。
            float from = leave > 0f ? gone : peel;
            float to = leave > 0f ? cover : run;
            if (to - from > 0.002f)
            {
                GUI.color = HudFade.Apply(Color.Lerp(accent, Color.white, Mathf.Exp(-22f * age)));
                GUI.DrawTexture(new Rect(rect.x + rect.width * from, rect.y, rect.width * (to - from), rect.height), Texture2D.whiteTexture);
            }
            GUI.color = previous;
        }

        // 逆転の恩恵を受けているか（試合中かアディショナルタイムで、順位の恩恵が 0 より多い）。順位が変わったら、印を入れ替える。
        private void UpdateBuff(int local)
        {
            int rank = 0;
            MatchRules rules = _feed.Rules;
            if (local >= 0 && rules != null)
            {
                MatchPhase phase = MatchFlow.PhaseAt(rules, _feed.Match, _feed.CurrentTick);
                if (phase == MatchPhase.Playing || phase == MatchPhase.Overtime)
                {
                    _states.Clear();
                    for (int i = 0; i < _feed.CharacterCount; i++)
                    {
                        _states.Add(_feed.GetState(i));
                    }
                    rank = CatchUpRules.RankOf(_states, local);
                    if (CatchUpRules.GaugePerSecond(rules, rank) <= 0)
                    {
                        rank = 0;
                    }
                }
            }
            if (rank != _buffRank)
            {
                _fadingRank = _buffRank;
                _buffRank = rank;
                _buffChangedAt = Time.time;
                BuffChangeCount++;
            }
        }

        // タレントスナッチで奪ったものの、札の下の文字（奪っていなければ null）。
        private static string StolenLabel(in CombatState combat)
        {
            switch (combat.StealKind)
            {
                case StealKind.Skill: return "STOLEN";
                case StealKind.Zone:
                case StealKind.Trap: return "PLACE";
                default: return null;
            }
        }

        // 奪ったギミック・仕掛けの名前（札の真ん中に出す）。
        private static string StolenName(ISimulationFeed feed, in CombatState combat)
        {
            if (combat.StealKind == StealKind.Trap)
            {
                IReadOnlyList<StageTrap> traps = feed.Traps;
                bool pitcher = traps != null && combat.StealSource >= 0 && combat.StealSource < traps.Count
                    && traps[combat.StealSource].Kind == StageTrapKind.Pitcher;
                return pitcher ? "PITCHER" : "MISSILE";
            }
            IReadOnlyList<StageZone> zones = feed.Zones;
            if (zones == null || combat.StealSource < 0 || combat.StealSource >= zones.Count)
            {
                return "GIMMICK";
            }
            switch (zones[combat.StealSource].Kind)
            {
                case StageZoneKind.JumpPad: return "JUMP PAD";
                case StageZoneKind.Updraft: return "UPDRAFT";
                case StageZoneKind.BoostRing: return "BOOST RING";
                case StageZoneKind.SpeedLane: return "SPEED LANE";
                case StageZoneKind.Launcher: return "LAUNCHER";
                case StageZoneKind.Bumper: return "BUMPER";
                case StageZoneKind.Gust: return "GUST";
                case StageZoneKind.Hazard: return "HAZARD";
                default: return "GIMMICK";
            }
        }

        private void AddHeadNotice(Slot slot, Color color)
        {
            _notices.Add(new HeadNotice { Text = slot.Name, Icon = slot.Icon, Color = color, At = Time.time });
            HeadNoticeCount++;
        }

        private void OnGUI()
        {
            if (!_slots[0].Shown)
            {
                return;
            }
            EnsureResources();
            Matrix4x4 matrix = GUI.matrix;
            // 画面の下を人数で等分した、自分の番号の場所（狭ければ縮める）。CPU（人の後ろの番号）には札を出さないので数えない。
            // 上（above）は、ローカル対戦の名前と逆転の恩恵の印の分。
            Place(out float x, out float y, out float total, out float above);
            // キャラクターと重なったら、札を透かす（HudOcclusion。名前とスタックのゲージを含めた範囲を、画面の座標で調べる）。
            float side = StackSpacing + StackWidth;
            var area = new Rect(x - side, y - above, total + side * 2f, SlotHeight + above);
            Rect onScreen = HudScale.ToScreen(area);
            EdgeGuideLayer.KeepClear(this, 0, onScreen);
            HudFade.Begin(_occlusion.AlphaFor(this, 0, onScreen));
            for (int i = 0; i < SlotCount; i++)
            {
                DrawSlot(_slots[i], i, new Rect(x + i * (SlotWidth + SlotGap), y, SlotWidth, SlotHeight));
            }
            if (_player >= 0)
            {
                GuidePlate.DrawText(new Rect(x, y - 24f, total, 22f), _feed.LabelOf(_player), _name, _feed.ColorOf(_player));
            }
            // 逆転の恩恵の印（必殺技の札の真上のすぐ上。ローカル対戦の名前は札の全体の真ん中なので、重ならない）。
            float superCenter = x + 2 * (SlotWidth + SlotGap) + SlotWidth * 0.5f;
            float buffBottom = y - BuffGap;
            DrawBuff(new Vector2(superCenter, buffBottom - BuffHeight * 0.5f));
            HudFade.End();
            GUI.matrix = matrix;
            DrawHeadNotices();
        }

        // 札の並びの場所（ローカル対戦は、画面の下を人数で等分した自分の場所。狭ければ GUI.matrix を縮める）。
        private void Place(out float x, out float y, out float total, out float above)
        {
            total = SlotCount * SlotWidth + (SlotCount - 1) * SlotGap;
            float center = Screen.width * 0.5f;
            if (_player >= 0)
            {
                int people = _feed.CharacterCount;
                if (_feed is ICpuRoster roster)
                {
                    while (people > 0 && roster.IsCpu(people - 1))
                    {
                        people--;
                    }
                }
                float width = Screen.width / (float)Mathf.Max(1, people);
                center = width * (_player + 0.5f);
                // オプションの HUD SIZE で大きくする（自分の場所に収まらなければ収まる大きさまで。HudScale。docs/23 6.4）。
                float fit = width * 0.92f / (total + 2f * (StackSpacing + StackWidth));
                HudScale.Begin(new Vector2(center, Screen.height), Mathf.Min(HudScale.Factor, fit));
            }
            else
            {
                HudScale.Begin(new Vector2(center, Screen.height));
            }
            x = center - total * 0.5f;
            y = Screen.height - BottomMargin - SlotHeight;
            above = Mathf.Max(24f, BuffGap + BuffHeight);
        }

        /// <summary>拾ったアイテムの札を描く（SkillHudFront から。名前と逆転の恩恵の印のさらに上。キャラクターと重なっても透かさない）。</summary>
        internal void DrawFront()
        {
            if (_feed == null || !_slots[0].Shown)
            {
                return;
            }
            // ゲームパッドの ITEM MENU の頭上のアイテムバッグ（画面の座標で描く。ローカル対戦の札の縮小は効かせない）。
            _wheel.Draw(_feed, _camera != null ? _camera : Camera.main);
            EnsureResources();
            Matrix4x4 matrix = GUI.matrix;
            Place(out float x, out float y, out float total, out float above);
            DrawPickup(x + total * 0.5f, y - above - 6f, total + PickupWidthExtra);
            GUI.matrix = matrix;
        }

        // 逆転の恩恵の印を中心 center に描く（新しい印は白く光りながら縮んで現れ、前の印は大きくなりながら消える）。
        private void DrawBuff(Vector2 center)
        {
            float since = Time.time - _buffChangedAt;
            if (_fadingRank > 0 && since < BuffOutSeconds)
            {
                float t = since / BuffOutSeconds;
                DrawBuffBadge(center, _fadingRank, 1f - t, 1f + 0.5f * t, 0f);
            }
            if (_buffRank > 0)
            {
                float t = Mathf.Clamp01(since / BuffInSeconds);
                float eased = 1f - (1f - t) * (1f - t);
                DrawBuffBadge(center, _buffRank, Mathf.Clamp01(t * 2.5f), Mathf.Lerp(1.6f, 1f, eased), 1f - t);
            }
        }

        private void DrawBuffBadge(Vector2 center, int rank, float alpha, float scale, float flash)
        {
            if (alpha <= 0f)
            {
                return;
            }
            Matrix4x4 matrix = GUI.matrix;
            GUI.matrix *= HudScale.Around(center, scale);
            var rect = new Rect(center.x - BuffWidth * 0.5f, center.y - BuffHeight * 0.5f, BuffWidth, BuffHeight);
            Color previous = GUI.color;
            GUI.color = HudFade.Apply(new Color(0.03f, 0.05f, 0.09f, 0.85f * alpha));
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            // 白い縁（2 ピクセル）。
            GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, alpha));
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), Texture2D.whiteTexture);
            // 上向きの矢印（右向きの矢印を回す）と順位。
            Color accent = Color.Lerp(BuffColor, Color.white, flash);
            accent.a = alpha;
            var arrow = new Rect(rect.x + 8f, rect.y + 4f, BuffHeight - 8f, BuffHeight - 8f);
            Matrix4x4 beforeArrow = GUI.matrix;
            GUI.matrix *= HudScale.Around(arrow.center, 1f, -90f);
            GUI.color = HudFade.Apply(accent);
            GUI.DrawTexture(arrow, _upArrow);
            GUI.matrix = beforeArrow;
            GuidePlate.DrawText(new Rect(arrow.xMax + 4f, rect.y, rect.xMax - arrow.xMax - 12f, rect.height), RankText(rank), _buff, accent);
            if (flash > 0f)
            {
                GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, 0.6f * flash * alpha));
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
            }
            GUI.color = previous;
            GUI.matrix = matrix;
        }

        private void DrawSlot(Slot slot, int index, Rect rect)
        {
            bool super = Slots[index] == AttackSlot.Super;
            Color accent = super ? SuperColor : SpecialColor;
            Color previous = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            float sinceReady = Time.time - slot.ReadyAt;
            float sinceUsed = Time.time - slot.UsedAt;
            float light = Mathf.Lerp(0.35f, 1f, AccessibilitySettings.Current.Flash01);

            // 使えるようになった: 同じ形の縁が外へ広がって消え、札が跳ねる。使った: 押し込まれて戻る。
            float ghost = sinceReady / 0.38f;
            if (ghost >= 0f && ghost < 1f)
            {
                GUI.matrix = matrix * HudScale.Around(rect.center, 1f + 0.42f * UiEase.Expo(ghost));
                GUI.color = HudFade.Apply(new Color(accent.r, accent.g, accent.b, (1f - ghost) * (1f - ghost)));
                GUI.DrawTexture(rect, _frame);
            }
            float pop = Mathf.Exp(-9f * sinceReady) * Mathf.Cos(24f * sinceReady) * 0.15f - Mathf.Exp(-15f * sinceUsed) * 0.13f;
            GUI.matrix = matrix * HudScale.Around(rect.center, 1f + pop);
            GUI.color = HudFade.Apply(Fill);
            GUI.DrawTexture(rect, _fill);

            // たまった分（左から。縁と同じ傾きで切る）。使えるときは薄く、たまっている途中は少し濃く。
            if (slot.ShownFill > 0.004f)
            {
                GUI.color = HudFade.Apply(new Color(accent.r, accent.g, accent.b, slot.Ready ? 0.28f : 0.45f));
                GUI.DrawTexture(rect, PartialFill(index, slot.ShownFill));
            }

            // 使った瞬間は 2 コマだけ白く、すぐに技の色へ変わって抜ける。
            if (sinceUsed < 0.3f)
            {
                Color burst = Color.Lerp(accent, Color.white, Mathf.Exp(-38f * sinceUsed));
                burst.a = (1f - sinceUsed / 0.3f) * (sinceUsed < 0.034f ? light : 0.8f);
                GUI.color = HudFade.Apply(burst);
                GUI.DrawTexture(rect, _fill);
            }
            float flash = 1f - sinceReady / ReadyFlashSeconds;
            if (flash > 0f)
            {
                GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, 0.8f * flash * flash * light));
                GUI.DrawTexture(rect, _fill);
            }
            DrawSweep(rect, sinceReady - 0.03f, Color.white, 0.9f * light);
            if (super && slot.Ready && !slot.InUse)
            {
                // 必殺技が出せる間は、小節の頭ごとに虹色の光の帯が走る（曲に合わせる）。
                _clock = _clock != null ? _clock : MusicClock.Find();
                if (_clock != null)
                {
                    DrawSweep(rect, _clock.Since(SuperSweepBeats) * 0.7f, Color.HSVToRGB(Mathf.Repeat(Time.time / 1.2f + 0.4f, 1f), 0.4f, 1f), 0.45f * light);
                }
            }

            // 必殺技を出せるゲージの量の位置に、縁と同じ傾きの虹色の線。
            if (slot.Line >= 0f)
            {
                float lineX = rect.x + slot.Line * (SlotWidth - Slant) - (LineWidth - Slant) * 0.5f;
                GUI.color = HudFade.Apply(Color.HSVToRGB(Mathf.Repeat(Time.time / 1.2f, 1f), 0.7f, 1f));
                GUI.DrawTexture(new Rect(lineX, rect.y, LineWidth, rect.height), _line);
            }

            if (slot.InUse)
            {
                GUI.color = HudFade.Apply(Color.white);
            }
            else if (super && slot.Ready)
            {
                GUI.color = HudFade.Apply(Color.HSVToRGB(Mathf.Repeat(Time.time / 1.2f, 1f), 0.6f, 1f));
            }
            else
            {
                GUI.color = HudFade.Apply(slot.Ready ? accent : Idle);
            }
            GUI.DrawTexture(rect, _frame);
            bool heist = slot.HeistFive >= 0f;
            if (heist)
            {
                // バンクハイストの詠唱中: 札の中の底の縁の上に、5 秒ごと（下）と 10 秒ごと（上）にいっぱいになる細い横の帯
                // （ユーザーの要望、2026-10-29）。
                DrawHeistBar(rect, 0, slot.HeistFive, SuperColor);
                DrawHeistBar(rect, 1, slot.HeistTen, HeistTenColor);
            }
            if (slot.MaxCharges > 1)
            {
                // 札の左の縁に沿った、スタックの数だけ縦に分けたゲージ（下からたまる）。
                GUI.color = HudFade.Apply(Color.white);
                GUI.DrawTexture(new Rect(rect.x - StackSpacing - StackWidth, rect.y, StackWidth + Slant + 1, SlotHeight),
                    StackGauge(index, slot.MaxCharges, slot.Stacks, accent));
            }
            GUI.color = previous;

            string keys = _player >= 0 ? BothNames[index] : InputPrompts.Pick(KeyNames[index], PadNames[index]);
            GuidePlate.DrawText(new Rect(rect.x + Slant + 6f, rect.y + 3f, rect.width - Slant - 10f, 16f), keys, _key,
                new Color(1f, 1f, 1f, 0.75f));
            // 詠唱中のゲージの帯の分だけ、真ん中の文字と下の文字を上げる。
            float lift = heist ? (HeistBarHeight + HeistBarGap) * 2f : 0f;
            var center = new Rect(rect.x + 4f, rect.y + 18f - lift * 0.5f, rect.width - 8f, 28f);
            bool iconShown = slot.Icon != null && slot.Ready && !super;
            if (iconShown)
            {
                GUI.DrawTexture(new Rect(center.center.x - 14f, center.center.y - 14f, 28f, 28f), slot.Icon, ScaleMode.ScaleToFit);
            }
            else
            {
                bool bold = slot.Ready && !super;
                GUIStyle style = bold ? _name : _number;
                int size = style.fontSize;
                style.fontSize = FitSize(slot.Text, style);
                GuidePlate.DrawText(center, slot.Text, style, slot.Ready ? Color.white : new Color(1f, 1f, 1f, 0.85f));
                style.fontSize = size;
            }
            if (!string.IsNullOrEmpty(slot.Label))
            {
                Color labelColor = super && slot.Ready
                    ? Color.HSVToRGB(Mathf.Repeat(Time.time / 1.2f + 0.3f, 1f), 0.45f, 1f)
                    : new Color(1f, 1f, 1f, 0.55f);
                GuidePlate.DrawText(new Rect(rect.x + 6f + lift * Slant / SlotHeight, rect.y + rect.height - 17f - lift, rect.width - Slant - 8f, 14f),
                    slot.Label, _key, labelColor);
            }
            GUI.matrix = matrix;
        }

        // 札の真ん中の文字の大きさ。斜めの縁の内側に収まらない長い名前（SKY ROCKET など）は縮める。
        private int FitSize(string text, GUIStyle style)
        {
            int full = style.fontSize;
            if (string.IsNullOrEmpty(text) || text.Length <= 5)
            {
                return full;
            }
            var key = new FitKey(text, full);
            if (!_fitted.TryGetValue(key, out int size))
            {
                float room = SlotWidth - Slant - 14f;
                float width = GameFonts.CalcSize(style, new GUIContent(text)).x;
                size = width <= room ? full : Mathf.Max(11, Mathf.FloorToInt(full * room / width));
                _fitted[key] = size;
            }
            return size;
        }

        private readonly struct FitKey : System.IEquatable<FitKey>
        {
            private readonly string _text;
            private readonly int _size;

            public FitKey(string text, int size)
            {
                _text = text;
                _size = size;
            }

            public bool Equals(FitKey other) => _size == other._size && _text == other._text;

            public override bool Equals(object obj) => obj is FitKey other && Equals(other);

            public override int GetHashCode() => _text.GetHashCode() * 31 + _size;
        }

        private readonly Dictionary<FitKey, int> _fitted = new Dictionary<FitKey, int>();

        // 札の中を、縁と同じ傾きの光の帯が左から右へ走る（age は走り始めてからの秒）。
        private void DrawSweep(Rect rect, float age, Color color, float strength)
        {
            float t = age / SweepSeconds;
            if (t < 0f || t >= 1f)
            {
                return;
            }
            float x = Mathf.Lerp(rect.x, rect.xMax - SweepWidth, UiEase.InOutCubic(t));
            color.a = strength * Mathf.Sin(t * Mathf.PI);
            GUI.color = HudFade.Apply(color);
            GUI.DrawTexture(new Rect(x, rect.y, SweepWidth, rect.height), _sweep);
        }

        // 札 slot の中の、底の縁の上から bar 本目（0 が下）の細い帯（札と同じ傾き。暗い下地に、左からたまる色）。
        private void DrawHeistBar(Rect slot, int bar, float fill, Color color)
        {
            int top = HeistBarTop(bar);
            var rect = new Rect(slot.x, slot.y + top, SlotWidth, HeistBarHeight);
            GUI.color = HudFade.Apply(new Color(0f, 0f, 0f, 0.6f));
            GUI.DrawTexture(rect, _heistBands[bar]);
            // たまった分: 帯の左の端から、帯の長さ × fill までを切り取って描く。
            float start = Slant * (1f - (top + HeistBarHeight * 0.5f) / SlotHeight) + HeistBarInset;
            float length = SlotWidth - Slant - HeistBarInset * 2f;
            GUI.BeginGroup(new Rect(rect.x, rect.y, start + length * Mathf.Clamp01(fill), rect.height));
            GUI.color = HudFade.Apply(color);
            GUI.DrawTexture(new Rect(0f, 0f, SlotWidth, HeistBarHeight), _heistBands[bar]);
            GUI.EndGroup();
        }

        // bar 本目（0 が下）の帯の上の端（札の上からのピクセル）。
        private static int HeistBarTop(int bar)
        {
            return SlotHeight - Mathf.CeilToInt(HeistBarInset) - HeistBarHeight - bar * (HeistBarHeight + HeistBarGap);
        }

        // 頭上の通知: 自分のキャラクターの頭の上に、小さな札（技の名前か絵）が浮かび上がって消える。重なったら上へ積む。
        private void DrawHeadNotices()
        {
            int local = Shown;
            if (_notices.Count == 0 || _camera == null || local < 0 || local >= _feed.CharacterCount)
            {
                return;
            }
            CharacterState state = _feed.GetState(local);
            if (state.Combat.InvisibleTicksLeft > 0)
            {
                // 透明の間（THIEF の E）は、居場所が分かるので出さない。
                return;
            }
            const float height = 24f;
            const float gap = 4f;
            // 札が浮き上がる画素も、場所に含める。
            const float drift = 14f;
            float tall = _notices.Count * (height + gap) - gap + drift;
            if (!HeadLabels.TryPlace(_camera, new Vector3(state.Position.X, state.Position.Y, 0f), _feed.GetConfig(local).Movement.HalfHeight + 0.5f,
                new Vector2(110f, tall), this, out Vector2 at))
            {
                return;
            }
            Color previous = GUI.color;
            for (int i = 0; i < _notices.Count; i++)
            {
                HeadNotice notice = _notices[i];
                // 真ん中から左右へ開きながら浮き上がり、白い光が引いて文字が見える。終わりは真ん中へ閉じる。
                float age = Time.time - notice.At;
                float open = UiEase.Expo(UiEase.Span(age, 0f, 0.16f)) * (1f - UiEase.InCubic(UiEase.Span(age, HeadNoticeSeconds - 0.14f, 0.14f)));
                float cover = Mathf.Exp(-13f * age);
                float alpha = open > 0.85f ? 1f - cover : 0f;
                float rise = UiEase.Expo(UiEase.Span(age, 0f, 0.4f)) * drift;
                float width = (notice.Icon != null ? 30f : 16f + notice.Text.Length * 9f) * open;
                float y = at.y + tall * 0.5f - height - rise - (_notices.Count - 1 - i) * (height + gap);
                var rect = new Rect(at.x - width * 0.5f, y, width, height);
                GUI.color = HudFade.Apply(Color.Lerp(new Color(0.03f, 0.05f, 0.09f, 0.8f), Color.Lerp(notice.Color, Color.white, cover), cover));
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = HudFade.Apply(new Color(notice.Color.r, notice.Color.g, notice.Color.b, 1f));
                GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), Texture2D.whiteTexture);
                if (alpha <= 0f)
                {
                    continue;
                }
                if (notice.Icon != null)
                {
                    GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, alpha));
                    GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 1f, 24f, 20f), notice.Icon, ScaleMode.ScaleToFit);
                }
                else
                {
                    GuidePlate.DrawText(rect, notice.Text, _notice, new Color(1f, 1f, 1f, alpha));
                }
            }
            GUI.color = previous;
        }

        // たまった分の形（札の形のうち、左から fraction の割合まで。縁と同じ傾きで切る）。幅が変わったときだけ作り直す。
        private Texture2D PartialFill(int index, float fraction)
        {
            int width = Mathf.RoundToInt(fraction * (SlotWidth - Slant));
            if (_partial[index] != null && _partialWidth[index] == width)
            {
                return _partial[index];
            }
            if (_partial[index] == null)
            {
                _partial[index] = TimerPlate.Create($"SkillSlotPartial{index}", SlotWidth, SlotHeight, (x, y) => 0f);
            }
            _pixels = _pixels ?? new Color32[SlotWidth * SlotHeight];
            for (int yFromTop = 0; yFromTop < SlotHeight; yFromTop++)
            {
                int row = (SlotHeight - 1 - yFromTop) * SlotWidth;
                float left = Slant * (1f - (yFromTop + 0.5f) / SlotHeight);
                for (int x = 0; x < SlotWidth; x++)
                {
                    bool inside = InsideSlot(x, yFromTop, 0f) && x + 0.5f <= left + width;
                    _pixels[row + x] = new Color32(255, 255, 255, inside ? (byte)255 : (byte)0);
                }
            }
            _partial[index].SetPixels32(_pixels);
            _partial[index].Apply();
            _partialWidth[index] = width;
            return _partial[index];
        }

        // スタックのゲージの形（札の左の縁と同じ傾きの細い帯を、スタックの数だけ縦に分ける）。たまった区切りは明るく、たまっている途中の
        // 区切りは途中まで薄く、空の区切りは暗く。見た目が変わったときだけ作り直す。
        private Texture2D StackGauge(int index, int maxCharges, float stacks, Color accent)
        {
            int full = Mathf.FloorToInt(stacks + 1e-4f);
            float segment = (SlotHeight - StackGap * (maxCharges - 1)) / (float)maxCharges;
            int partialRows = full < maxCharges ? Mathf.RoundToInt((stacks - full) * segment) : 0;
            int key = (maxCharges * 16 + full) * 256 + partialRows;
            if (_stack[index] != null && _stackKey[index] == key)
            {
                return _stack[index];
            }
            int width = StackWidth + Slant + 1;
            if (_stack[index] == null)
            {
                _stack[index] = TimerPlate.Create($"SkillSlotStack{index}", width, SlotHeight, (x, y) => 0f);
            }
            var lit = (Color32)new Color(accent.r, accent.g, accent.b, 1f);
            var charging = (Color32)new Color(accent.r, accent.g, accent.b, 0.5f);
            var empty = (Color32)new Color(Fill.r, Fill.g, Fill.b, 0.85f);
            var none = new Color32(0, 0, 0, 0);
            var pixels = new Color32[width * SlotHeight];
            for (int yFromTop = 0; yFromTop < SlotHeight; yFromTop++)
            {
                int row = (SlotHeight - 1 - yFromTop) * width;
                float fromBottom = SlotHeight - (yFromTop + 0.5f);
                int k = Mathf.FloorToInt(fromBottom / (segment + StackGap));
                float inSegment = fromBottom - k * (segment + StackGap);
                bool gap = inSegment > segment || k >= maxCharges;
                Color32 color = gap ? none : k < full ? lit : k == full && inSegment <= partialRows ? charging : empty;
                float left = Slant * (1f - (yFromTop + 0.5f) / SlotHeight);
                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f;
                    pixels[row + x] = px >= left && px <= left + StackWidth ? color : none;
                }
            }
            _stack[index].SetPixels32(pixels);
            _stack[index].Apply();
            _stackKey[index] = key;
            return _stack[index];
        }

        // バンクハイストのゲージの帯の中か（札と同じ傾きで、左右の縁から HeistBarInset だけ内側）。
        private static bool InsideHeistBand(int x, int yFromTop)
        {
            float px = x + 0.5f;
            float left = Slant * (1f - (yFromTop + 0.5f) / SlotHeight);
            return px >= left + HeistBarInset && px <= left + SlotWidth - Slant - HeistBarInset;
        }

        // 札の形（右へ傾いた平行四辺形。上の辺が Slant だけ右）の中か。inset は内側へ縮める量（ピクセル）。
        private static bool InsideSlot(int x, int yFromTop, float inset)
        {
            float px = x + 0.5f;
            float py = yFromTop + 0.5f;
            if (py < inset || py > SlotHeight - inset)
            {
                return false;
            }
            float left = Slant * (1f - py / SlotHeight);
            return px >= left + inset * 1.2f && px <= left + SlotWidth - Slant - inset * 1.2f;
        }

        private void EnsureResources()
        {
            if (_fill != null)
            {
                return;
            }
            _fill = TimerPlate.Create("SkillSlotFill", SlotWidth, SlotHeight, (x, y) => InsideSlot(x, y, 0f) ? 1f : 0f);
            _frame = TimerPlate.Create("SkillSlotFrame", SlotWidth, SlotHeight,
                (x, y) => InsideSlot(x, y, 0f) && !InsideSlot(x, y, 2.5f) ? 1f : 0f);
            // バンクハイストのゲージの帯の形（札の縁の内側の、底から bar 本目の行だけ）。
            for (int bar = 0; bar < _heistBands.Length; bar++)
            {
                int top = HeistBarTop(bar);
                _heistBands[bar] = TimerPlate.Create($"SkillSlotHeistBand{bar}", SlotWidth, HeistBarHeight,
                    (x, y) => InsideHeistBand(x, top + y) ? 1f : 0f);
            }
            // 縁と同じ傾きの細い線（幅 LineWidth の中で、上が右、下が左）。
            _line = TimerPlate.Create("SkillSlotLine", LineWidth, SlotHeight, (x, y) =>
            {
                float center = (LineWidth - Slant) * 0.5f + Slant * (1f - (y + 0.5f) / SlotHeight);
                return Mathf.Abs(x + 0.5f - center) <= 1.6f ? 1f : 0f;
            });
            // 縁と同じ傾きの、両側がぼけた光の帯。
            _sweep = TimerPlate.Create("SkillSlotSweep", SweepWidth, SlotHeight, (x, y) =>
            {
                float left = Slant * (1f - (y + 0.5f) / SlotHeight);
                float across = (x + 0.5f - left) / (SweepWidth - Slant);
                return across <= 0f || across >= 1f ? 0f : Mathf.Sin(across * Mathf.PI);
            });
            _key = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false });
            _name = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter, wordWrap = false });
            _number = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false });
            _notice = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false });
            _buff = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow });
            _pickupName = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip });
            _pickupKind = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, wordWrap = false });
            _pickupText = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.UpperLeft, wordWrap = true, clipping = TextClipping.Clip });
            _upArrow = GuideIcons.Arrow(32, Color.white);
            foreach (GUIStyle style in new[] { _key, _name, _number, _notice, _buff })
            {
                style.normal.textColor = Color.white;
            }
        }
    }
}
