using System.Collections.Generic;
using System.Globalization;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Match;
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
    /// O-5 観戦の表示（docs/23 T10-22。ユーザーの要望: ただ大きくするのではなく、邪魔にならないように本来技の札がある位置に移し、
    /// 横幅を使って大きく出す。観戦の人だけ、各プレイヤーの技のクールタイムやゲージも分かるように。Eternal Return のリプレイの表示を参考に）。
    /// 観戦している間（ISpectatorBoard.SpectatorBoardShown）は、画面の下の技の札の位置に、全員の札を横いっぱいに並べた帯を出す。
    /// 札は今の順位の順（MatchResults.Rank。チーム対戦はチームごとにまとまり、チームの間を空ける）で、順位が変わると滑って入れ替わる。
    /// 1 枚の札は 3 段: 上に順位の四角・ロゴ・名前・王冠・WANTED、真ん中に BANK（ミッションはポイント）・COIN・K/F・MAX COMBO、
    /// 下に Q・E・R の小さな札（SkillHud.Describe と同じ中身: クールタイムのたまった分と秒数、必殺技のゲージの％と出せる量の虹色の線）と
    /// アイテムバッグ。撃破されて戻るのを待つ間・抜けた人・脱落した人は札を暗くして RESPAWN ／ LEFT ／ OUT。
    /// カメラが追っている人の札は白い縁で少し浮かせ、札をクリックするとその人を追う。帯を出している間は、右上の札・下の技の札・
    /// 観戦の案内は描かない（帯がその代わり。H ／ Y で帯を隠すと元の表示に戻る）。状態を読むだけで、試合には何も書かない。
    /// </summary>
    public sealed class SpectatorBoardHud : MonoBehaviour
    {
        // 札の基本の大きさ（この大きさで描き、並べる幅に合わせて縮める・少し大きくする）。
        public const float BaseWidth = SpectatorBlade.Width;
        public const float BaseHeight = SpectatorBlade.Height;
        private const float MaxScale = 1.15f;
        private const float SideMargin = 20f;
        private const float BottomMargin = 12f;
        private const float CardGap = 8f;
        private const float TeamGap = 22f;
        private const float HeaderHeight = 26f;
        private const float ViewedLift = 6f;
        private const float SlideSpeed = 9f;
        private const string PrefKey = "Airerage.Spectator.Board";

        private static readonly AttackSlot[] Slots = { AttackSlot.Special1, AttackSlot.Special2, AttackSlot.Super };
        private static readonly string[] KeyNames = { "Q", "E", "R" };
        private static readonly Color BankColor = new Color(1f, 0.85f, 0.32f);

        [Tooltip("状態を読む相手（OnlineRunner。ISimulationFeed と ISpectatorBoard）")]
        [SerializeField] private MonoBehaviour _source;

        private readonly HudOcclusion.Link _occlusion = new HudOcclusion.Link();
        private readonly List<float> _x = new List<float>();
        private readonly List<float> _lift = new List<float>();
        private readonly List<SkillHud.Slot[]> _slots = new List<SkillHud.Slot[]>();
        private readonly List<Rect> _cards = new List<Rect>();
        private ISimulationFeed _feed;
        private ISpectatorBoard _board;
        private int[] _order = new int[0];
        private CharacterState[] _states = new CharacterState[0];
        private float _scale = 1f;
        private float _bandLeft;
        private float _bandWidth;
        // 札ごとの図形（中身が変わったときだけ描き直す）。
        private readonly List<HudSheet> _sheets = new List<HudSheet>();
        private readonly HudSheet _head = new HudSheet();

        /// <summary>
        /// 観戦の帯を出すか（観戦の人の好み。H ／ Y で切り替え、PlayerPrefs に残す。初めは出す）。
        /// </summary>
        public static bool Enabled
        {
            get
            {
                return PlayerPrefs.GetInt(PrefKey, 1) != 0;
            }
            set
            {
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>帯を出しているか（テスト用）。</summary>
        public bool Shown => _board != null && _board.SpectatorBoardShown && _feed != null && _feed.CharacterCount > 0;

        /// <summary>左から並べている順（プレイヤーの番号。テスト用）。</summary>
        public IReadOnlyList<int> Order => _order;

        /// <summary>札の縮め具合（1 = 基本の大きさ。テスト用）。</summary>
        public float CardScale => _scale;

        /// <summary>人 index の、左から index 番目（0 Q・1 E・2 R）の小さな札の今の中身（テスト用。なければ null）。</summary>
        public SkillHud.Slot SlotOf(int player, int index)
        {
            return player >= 0 && player < _slots.Count ? _slots[player][index] : null;
        }

        /// <summary>人 index の札の、画面の上の四角（最後に描いたとき。テスト用。なければ空）。</summary>
        public Rect CardRectOf(int index)
        {
            return index >= 0 && index < _cards.Count ? _cards[index] : Rect.zero;
        }

        /// <summary>
        /// n 人の札を、幅 width の帯にチームの切れ目 teamBreaks 個を挟んで並べるときの札の倍率（基本の大きさで収まれば少し大きく、
        /// 収まらなければ縮める。MaxScale まで）。
        /// </summary>
        public static float FitScale(float width, int count, int teamBreaks)
        {
            if (count <= 0)
            {
                return 1f;
            }
            float room = width - CardGap * (count - 1) - TeamGap * Mathf.Max(0, teamBreaks);
            return Mathf.Clamp(room / (count * BaseWidth), 0.3f, MaxScale);
        }

        /// <summary>
        /// 帯が画面の下から占める高さ（ピクセル。見出しと、追っている人の札の浮き上がりを含む）。人数 count のときの大きめの見積もり
        /// （チームの切れ目は数えない）。帯の上に出すほかの表示（途中から入った人の知らせ）に使う。
        /// </summary>
        public static float ReservedHeight(int count)
        {
            float factor = Mathf.Max(0.01f, HudScale.Factor);
            float scale = FitScale(Screen.width / factor - SideMargin * 2f, Mathf.Max(1, count), 0);
            return (BottomMargin + BaseHeight * scale + HeaderHeight + ViewedLift + 4f) * factor + 6f;
        }

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _board = _source as ISpectatorBoard;
            if (_feed == null || _board == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed と ISpectatorBoard）が設定されていません", this);
                enabled = false;
            }
        }

        private void OnDestroy()
        {
            foreach (HudSheet sheet in _sheets)
            {
                sheet.Dispose();
            }
            _head.Dispose();
        }

        private void Update()
        {
            if (!Shown || InstantReplay.ShowingOn(_feed))
            {
                return;
            }
            int count = _feed.CharacterCount;
            if (_states.Length != count)
            {
                _states = new CharacterState[count];
            }
            for (int i = 0; i < count; i++)
            {
                _states[i] = _feed.GetState(i);
            }
            _order = MatchResults.Rank(_states, _feed.Match.Winner, _feed.Rules);
            while (_slots.Count < count)
            {
                _slots.Add(new[] { new SkillHud.Slot(), new SkillHud.Slot(), new SkillHud.Slot() });
                _x.Add(float.NaN);
                _lift.Add(0f);
            }
            for (int i = 0; i < count; i++)
            {
                for (int s = 0; s < Slots.Length; s++)
                {
                    SkillHud.Describe(_feed, i, s, _slots[i][s]);
                    _slots[i][s].Shown = true;
                }
            }

            // 並べる場所: 帯の幅（HUD SIZE で大きくしても画面に収まる幅）に、順位の順で左から。チームが変わるところは間を空ける。
            float factor = Mathf.Max(0.01f, HudScale.Factor);
            _bandWidth = Screen.width / factor - SideMargin * 2f;
            _bandLeft = Screen.width * 0.5f - _bandWidth * 0.5f;
            int breaks = TeamBreaks();
            _scale = FitScale(_bandWidth, count, breaks);
            float cardWidth = BaseWidth * _scale;
            float total = count * cardWidth + CardGap * (count - 1) + TeamGap * breaks;
            float x = _bandLeft + (_bandWidth - total) * 0.5f;
            float blend = 1f - Mathf.Exp(-SlideSpeed * Time.unscaledDeltaTime);
            int viewed = _board.ViewedPlayer;
            for (int rank = 0; rank < _order.Length; rank++)
            {
                int index = _order[rank];
                if (rank > 0 && IsTeamBreak(_order[rank - 1], index))
                {
                    x += TeamGap;
                }
                _x[index] = float.IsNaN(_x[index]) ? x : Mathf.Lerp(_x[index], x, blend);
                _lift[index] = Mathf.Lerp(_lift[index], index == viewed ? 1f : 0f, blend);
                x += cardWidth + CardGap;
            }
        }

        // チームの切れ目の数（チーム対戦で、順位の順に並べたときにチームが変わる所）。
        private int TeamBreaks()
        {
            int breaks = 0;
            for (int rank = 1; rank < _order.Length; rank++)
            {
                breaks += IsTeamBreak(_order[rank - 1], _order[rank]) ? 1 : 0;
            }
            return breaks;
        }

        private bool IsTeamBreak(int previous, int next)
        {
            int a = _states[previous].Combat.Team;
            int b = _states[next].Combat.Team;
            return a > 0 && b > 0 && a != b;
        }

        private void OnGUI()
        {
            int count = _feed != null ? _feed.CharacterCount : 0;
            if (!Shown || InstantReplay.ShowingOn(_feed) || !HudFade.Revealed || _order.Length != count || _states.Length != count
                || _slots.Count < count)
            {
                return;
            }
            // オプションの HUD SIZE で、下の真ん中を軸に大きくする（帯の幅は Update で倍率の分だけ狭めてある。HudScale。docs/23 6.4）。
            Matrix4x4 matrix = HudScale.Begin(new Vector2(Screen.width * 0.5f, Screen.height));
            float cardHeight = BaseHeight * _scale;
            float top = Screen.height - BottomMargin - cardHeight;
            DrawHeader(new Rect(_bandLeft, top - HeaderHeight - ViewedLift - 4f, _bandWidth, HeaderHeight));
            while (_cards.Count < count)
            {
                _cards.Add(Rect.zero);
                _sheets.Add(new HudSheet());
            }
            // カメラが追っている人の札は、ほかの札の上に重ねて描く。
            int viewed = _board.ViewedPlayer;
            foreach (int index in _order)
            {
                if (index != viewed)
                {
                    DrawCard(index, top, false);
                }
            }
            if (viewed >= 0 && viewed < count)
            {
                DrawCard(viewed, top, true);
            }
            GUI.matrix = matrix;
        }

        // 帯の上の見出し: 左に「観戦中」と追っている人の札、右に操作の案内。
        private void DrawHeader(Rect rect)
        {
            if (!HudCanvas.Painting)
            {
                return;
            }
            int viewed = _board.ViewedPlayer;
            bool someone = viewed >= 0 && viewed < _feed.CharacterCount;
            string who = someone ? _feed.LabelOf(viewed) : string.Empty;
            Color color = someone ? _feed.ColorOf(viewed) : Color.white;
            string head = Loc.T("SPECTATING", "観戦中");
            string hint = InputPrompts.Pick(
                Loc.T("LEFT / RIGHT: SWITCH    1-8 / CLICK: PICK    H: HIDE", "← →: 切り替え　1〜8 ／ クリック: 選択　H: 非表示"),
                Loc.T("LB / RB: SWITCH    Y: HIDE", "LB ／ RB: 切り替え　Y: 非表示"));
            if (HudCanvas.Begin(_head, new HudKey().Add(who).Add(color).Add(head).Add(hint).Add(rect.width), new Vector2(rect.x, rect.center.y), out ShapeBrush b))
            {
                float h = rect.height;
                float headWidth = HudCanvas.Width(head, 9f, 0.06f) + 30f;
                float whoWidth = HudCanvas.Width(who, 11f, 0.02f) + 34f;
                b.Slant(headWidth * 0.5f + 8f, 0f, headWidth, h, Skin.Lean, Skin.Ink);
                HudCanvas.Text(head, headWidth * 0.5f + 8f, -4.5f, 9f, 0.5f, Color.white, 0f, 0.06f);
                if (someone)
                {
                    b.Slant(headWidth + 8f + whoWidth * 0.5f, 0f, whoWidth, h, Skin.Lean, color);
                    HudCanvas.Text(who, headWidth + 8f + whoWidth * 0.5f, -5.5f, 11f, 0.5f, Skin.On(color), 0f, 0.02f);
                }
                float hintWidth = HudCanvas.Width(hint, 8.5f, 0.03f) + 30f;
                b.Slant(rect.width - 8f - hintWidth * 0.5f, 0f, hintWidth, h, Skin.Lean, Skin.Ink);
                HudCanvas.Text(hint, rect.width - 8f - hintWidth * 0.5f, -4.2f, 8.5f, 0.5f, new Color(1f, 1f, 1f, 0.85f), 0f, 0.03f);
            }
            HudCanvas.End();
        }

        // 人 index の札（基本の大きさで描いて、倍率 _scale に縮める）。
        private void DrawCard(int index, float top, bool viewed)
        {
            float lift = _lift[index] * ViewedLift;
            var rect = new Rect(_x[index], top - lift, BaseWidth * _scale, BaseHeight * _scale);
            _cards[index] = HudScale.ToScreen(rect);

            // 札をクリックすると、その人を追う（拡大の後の座標で調べる: OnGUI のマウスの位置は今の行列の下の座標）。
            Event e = Event.current;
            if (e != null && e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
            {
                if (!viewed)
                {
                    _board.ViewPlayer(index);
                    UiSounds.Find().Play(SoundId.UiMove);
                }
                e.Use();
            }
            if (!HudCanvas.Painting)
            {
                return;
            }

            CharacterState state = _states[index];
            EdgeGuideLayer.KeepClear(this, index, _cards[index]);
            HudFade.Begin(_occlusion.AlphaFor(this, index, _cards[index]));
            bool missions = _feed.Rules != null && _feed.Rules.IsMissions;
            var face = new SpectatorBlade.Face
            {
                Rank = ScoreboardHud.RankOf(_states, index, _feed.Rules),
                Scored = ScoreboardHud.StandingScore(_states, index, _feed.Rules) > 0,
                Color = _feed.ColorOf(index),
                BankColor = BankColor,
                Grey = state.Combat.IsWaitingToRespawn ? 1f : 0f,
                Number = SlotLabels.Player(index),
                BankLabel = missions ? "POINT" : "BANK",
                Bank = PlayerStatusPlate.FormatCount(ScoreboardHud.StandingScore(_states, index, _feed.Rules), true),
                Coins = PlayerStatusPlate.FormatCount(state.Coins.Held, true),
                Record = $"{state.Combat.Knockouts}/{state.Combat.Falls}",
                Combo = HudCanvas.Number(_feed.StatsOf(index).MaxCombo),
                Crown = ScoreboardHud.IsLeader(_feed, index),
                Wanted = CatchUpRules.IsWanted(_feed.Rules, state.Coins.Held) && !state.Combat.HasLeft,
                Away = state.Combat.IsAway,
                Viewed = viewed,
                Items = _feed.Rules != null && _feed.Rules.ItemMode != Airerage.Core.Items.ItemMode.Default,
            };
            string name = _feed.LabelOf(index);
            string status = state.Combat.HasLeft ? Loc.T("LEFT", "退出")
                : state.Combat.Eliminated ? "OUT"
                : state.Combat.RespawnTicksLeft > 0
                    ? $"RESPAWN {(state.Combat.RespawnTicksLeft * SimTime.DeltaTime).ToString("0.0", CultureInfo.InvariantCulture)}"
                    : null;
            HudKey key = new HudKey().Add(_scale).Add(name).Add(status).Add(face.Rank).Add(face.Scored).Add(face.Color).Add(face.Grey).Add(face.BankLabel)
                .Add(face.Bank).Add(face.Coins).Add(face.Record).Add(face.Combo).Add(face.Crown).Add(face.Wanted).Add(face.Away).Add(viewed).Add(face.Items);
            bool moving = false;
            for (int s = 0; s < Slots.Length; s++)
            {
                SkillHud.Slot slot = _slots[index][s];
                key = key.Add(slot.Text).Add(slot.Ready).Add(slot.InUse).Add(slot.Fill).Add(slot.Line).Add(slot.MaxCharges).Add(slot.Stacks).Add(slot.Icon != null);
                moving |= Slots[s] == AttackSlot.Super && slot.Ready;
            }
            // 必殺技が使える間は、小さな札の虹色の縁が流れるので描き続ける。
            key = key.Add(moving ? Time.frameCount : -1);
            if (HudCanvas.Begin(_sheets[index], key, rect.center, out ShapeBrush b))
            {
                b.Scale(_scale);
                SpectatorBlade.Paint(b, face);
                float left = SpectatorBlade.NameLeft;
                HudCanvas.Text(name, left, SpectatorBlade.RowY - 6.5f, 13f, 0f, Color.Lerp(Color.white, Color.gray, face.Grey), SpectatorBlade.NameRight(face) - left, 0.02f);
                for (int s = 0; s < Slots.Length; s++)
                {
                    SkillHud.Slot slot = _slots[index][s];
                    bool super = Slots[s] == AttackSlot.Super;
                    bool ready = slot.Ready && !slot.InUse && !super;
                    SpectatorBlade.Mini(b, SpectatorBlade.MiniX(s), SpectatorBlade.MiniY, KeyNames[s], ready ? "READY" : slot.Text, super, slot.Ready, slot.InUse,
                        slot.Fill, slot.Line, slot.MaxCharges, slot.Stacks, ready && slot.Icon != null, face.Grey, Time.time);
                }
                if (status != null)
                {
                    SpectatorBlade.Shade(b, state.Combat.HasLeft);
                    HudCanvas.Text(status, 0f, -14f, 16f, 0.5f, Color.white, BaseWidth - 60f, 0.04f);
                }
            }
            HudCanvas.End();
            DrawPictures(index, rect, state, face, status != null);
            HudFade.End();
        }

        // 絵（ロゴ・技の絵・アイテム）。暗くした札の上には、ロゴだけ。
        private void DrawPictures(int index, Rect rect, in CharacterState state, in SpectatorBlade.Face face, bool shaded)
        {
            Color tone = Color.Lerp(Color.white, new Color(0.55f, 0.58f, 0.62f), face.Grey);
            Picture(rect, ScoreboardHud.LogoOf(_feed, index), SpectatorBlade.LogoX, SpectatorBlade.RowY, 27f, tone);
            if (shaded)
            {
                return;
            }
            for (int s = 0; s < Slots.Length; s++)
            {
                SkillHud.Slot slot = _slots[index][s];
                if (Slots[s] != AttackSlot.Super && slot.Ready && !slot.InUse)
                {
                    Picture(rect, slot.Icon, SpectatorBlade.MiniX(s) + 3f, SpectatorBlade.MiniY - 1f, 21f, tone);
                }
            }
            for (int i = 0; face.Items && i < Airerage.Core.Items.ItemCatalog.BagSlots; i++)
            {
                Picture(rect, ItemIcons.Get(state.Items.Get(i)), SpectatorBlade.ItemX(i), SpectatorBlade.MiniY, SpectatorBlade.ItemSize, tone);
            }
        }

        // 札の真ん中から (x, y) の所に、大きさ size の絵。
        private void Picture(Rect rect, Texture2D texture, float x, float y, float size, Color color)
        {
            if (texture == null)
            {
                return;
            }
            Color previous = GUI.color;
            GUI.color = HudFade.Apply(color);
            GUI.DrawTexture(new Rect(rect.center.x + (x - size * 0.5f) * _scale, rect.center.y - (y + size * 0.5f) * _scale, size * _scale, size * _scale), texture, ScaleMode.ScaleToFit);
            GUI.color = previous;
        }
    }
}
