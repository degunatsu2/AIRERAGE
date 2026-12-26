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
        public const float BaseWidth = 320f;
        public const float BaseHeight = 120f;
        private const float MaxScale = 1.15f;
        private const int Slant = 12;
        private const float SideMargin = 20f;
        private const float BottomMargin = 12f;
        private const float CardGap = 8f;
        private const float TeamGap = 22f;
        private const float HeaderHeight = 26f;
        private const float ViewedLift = 6f;
        private const float SlideSpeed = 9f;
        // 下の段の技の小さな札（3 枚）とアイテムの絵。
        private const int MiniWidth = 68;
        private const int MiniHeight = 34;
        private const int MiniSlant = 8;
        private const float MiniGap = 6f;
        private const float ItemSize = 24f;

        private const string PrefKey = "Airerage.Spectator.Board";

        private static readonly AttackSlot[] Slots = { AttackSlot.Special1, AttackSlot.Special2, AttackSlot.Super };
        private static readonly string[] KeyNames = { "Q", "E", "R" };
        private static readonly Color CardFill = new Color(0.03f, 0.05f, 0.09f, 0.84f);
        private static readonly Color MiniFill = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color Idle = new Color(0.45f, 0.5f, 0.6f, 0.9f);
        private static readonly Color SpecialColor = new Color(0.35f, 0.85f, 1f);
        private static readonly Color SuperColor = new Color(1f, 0.78f, 0.2f);
        private static readonly Color BankColor = new Color(1f, 0.85f, 0.32f);
        private static readonly Color WantedRed = new Color(1f, 0.25f, 0.22f);
        private static readonly Color Gray = new Color(0.55f, 0.58f, 0.62f);
        private static readonly Color[] MetalFill =
        {
            new Color(1f, 0.83f, 0.3f), new Color(0.85f, 0.89f, 0.93f), new Color(0.85f, 0.58f, 0.35f), new Color(0.52f, 0.58f, 0.65f),
        };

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
        private Texture2D _cardTexture;
        private Texture2D _cardFrame;
        private Texture2D _miniTexture;
        private Texture2D _miniFrame;
        private Texture2D _crown;
        private GUIStyle _name;
        private GUIStyle _small;
        private GUIStyle _label;
        private GUIStyle _value;
        private GUIStyle _bigValue;
        private GUIStyle _mini;
        private GUIStyle _miniKey;
        private GUIStyle _rank;
        private GUIStyle _status;
        private GUIStyle _header;
        private GUIStyle _hint;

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
            foreach (Texture2D texture in new[] { _cardTexture, _cardFrame, _miniTexture, _miniFrame, _crown })
            {
                if (texture != null)
                {
                    Destroy(texture);
                }
            }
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
            EnsureResources();
            // オプションの HUD SIZE で、下の真ん中を軸に大きくする（帯の幅は Update で倍率の分だけ狭めてある。HudScale。docs/23 6.4）。
            Matrix4x4 matrix = HudScale.Begin(new Vector2(Screen.width * 0.5f, Screen.height));
            float cardHeight = BaseHeight * _scale;
            float top = Screen.height - BottomMargin - cardHeight;
            DrawHeader(new Rect(_bandLeft, top - HeaderHeight - ViewedLift - 4f, _bandWidth, HeaderHeight));
            while (_cards.Count < count)
            {
                _cards.Add(Rect.zero);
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

        // 帯の上の細い見出し: 左に「SPECTATING ▸ 追っている人」、右に操作の案内。
        private void DrawHeader(Rect rect)
        {
            Color previous = GUI.color;
            GUI.color = HudFade.Apply(new Color(0f, 0f, 0f, 0.5f));
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            int viewed = _board.ViewedPlayer;
            string who = viewed >= 0 && viewed < _feed.CharacterCount ? _feed.LabelOf(viewed) : string.Empty;
            Color color = viewed >= 0 && viewed < _feed.CharacterCount ? _feed.ColorOf(viewed) : Color.white;
            var left = new Rect(rect.x + 12f, rect.y, rect.width * 0.5f, rect.height);
            string head = Loc.T("SPECTATING", "観戦中");
            GuidePlate.DrawText(left, head, _header, HudFade.Apply(new Color(1f, 1f, 1f, 0.7f)));
            float headWidth = GameFonts.CalcSize(_header, new GUIContent(head)).x;
            GuidePlate.DrawText(new Rect(left.x + headWidth + 10f, rect.y, rect.width * 0.5f, rect.height), "▸ " + who, _header,
                HudFade.Apply(color));
            string hint = InputPrompts.Pick(
                Loc.T("← → SWITCH   1-8 / CLICK PICK   H HIDE", "← → 切り替え　1〜8 ／ クリック 選択　H 非表示"),
                Loc.T("LB RB SWITCH   Y HIDE", "LB RB 切り替え　Y 非表示"));
            GuidePlate.DrawText(new Rect(rect.x, rect.y, rect.width - 12f, rect.height), hint, _hint, HudFade.Apply(new Color(1f, 1f, 1f, 0.6f)));
            GUI.color = previous;
        }

        // 人 index の札（基本の大きさで描いて、倍率 _scale に縮める）。
        private void DrawCard(int index, float top, bool viewed)
        {
            float lift = _lift[index] * ViewedLift;
            var screenRect = new Rect(_x[index], top - lift, BaseWidth * _scale, BaseHeight * _scale);
            _cards[index] = HudScale.ToScreen(screenRect);
            Matrix4x4 before = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(_scale, _scale), screenRect.position);
            var rect = new Rect(screenRect.x, screenRect.y, BaseWidth, BaseHeight);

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

            CharacterState state = _states[index];
            EdgeGuideLayer.KeepClear(this, index, _cards[index]);
            HudFade.Begin(_occlusion.AlphaFor(this, index, _cards[index]));
            Color previous = GUI.color;
            Color color = _feed.ColorOf(index);
            bool waiting = state.Combat.IsWaitingToRespawn;
            float gray = waiting ? 1f : 0f;

            GUI.color = HudFade.Apply(CardFill);
            GUI.DrawTexture(rect, _cardTexture);
            // 縁: プレイヤーの色（チーム対戦はチームの色）。追っている人は白く太く。
            GUI.color = HudFade.Apply(Color.Lerp(color, Gray, gray * 0.6f));
            GUI.DrawTexture(rect, _cardFrame);
            if (viewed)
            {
                GUI.color = HudFade.Apply(Color.white);
                GUI.DrawTexture(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), _cardFrame);
                GUI.DrawTexture(rect, _cardFrame);
            }

            DrawTopRow(index, rect, state, gray);
            DrawStats(index, rect, state, gray);
            DrawSkills(index, rect, state, gray);
            DrawStatus(rect, state);
            if (viewed)
            {
                // 追っている人の札の上の小さな白い札。
                var tag = new Rect(rect.x + Slant + 10f, rect.y - 11f, 72f, 15f);
                GUI.color = HudFade.Apply(Color.white);
                GUI.DrawTexture(tag, Texture2D.whiteTexture);
                GuidePlate.DrawText(tag, Loc.T("VIEWING", "視点"), _miniKey, HudFade.Apply(new Color(0.04f, 0.07f, 0.1f)));
            }
            GUI.color = previous;
            HudFade.End();
            GUI.matrix = before;
        }

        // 上の段: 順位の四角・ロゴ・名前・（王冠・WANTED・離れている）・番号。
        private void DrawTopRow(int index, Rect rect, in CharacterState state, float gray)
        {
            Color previous = GUI.color;
            int rank = ScoreboardHud.RankOf(_states, index, _feed.Rules);
            bool scored = ScoreboardHud.StandingScore(_states, index, _feed.Rules) > 0;
            int metal = !scored ? 3 : Mathf.Clamp(rank - 1, 0, 3);
            var box = new Rect(rect.x + Slant + 6f, rect.y + 8f, 26f, 26f);
            GUI.color = HudFade.Apply(Color.Lerp(MetalFill[metal], Gray * 0.8f, gray));
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GuidePlate.DrawText(box, rank.ToString(CultureInfo.InvariantCulture), _rank,
                HudFade.Apply(metal == 3 ? Color.white : new Color(0.04f, 0.07f, 0.1f)));

            Texture2D logo = ScoreboardHud.LogoOf(_feed, index);
            var logoRect = new Rect(box.xMax + 6f, rect.y + 7f, 28f, 28f);
            if (logo != null)
            {
                GUI.color = HudFade.Apply(Color.Lerp(Color.white, Gray, gray));
                GUI.DrawTexture(logoRect, logo, ScaleMode.ScaleToFit);
            }
            float right = rect.xMax - 14f;
            // 番号（P3）。
            string number = $"P{index + 1}";
            GuidePlate.DrawText(new Rect(right - 34f, rect.y + 8f, 34f, 26f), number, _small, HudFade.Apply(_feed.ColorOf(index)));
            right -= 38f;
            if (ScoreboardHud.IsLeader(_feed, index))
            {
                GUI.color = HudFade.Apply(Color.white);
                GUI.DrawTexture(new Rect(right - 22f, rect.y + 10f, 22f, 22f), _crown, ScaleMode.ScaleToFit);
                right -= 26f;
            }
            if (CatchUpRules.IsWanted(_feed.Rules, state.Coins.Held) && !state.Combat.HasLeft)
            {
                var wanted = new Rect(right - 58f, rect.y + 13f, 56f, 16f);
                GUI.color = HudFade.Apply(WantedRed);
                GUI.DrawTexture(wanted, Texture2D.whiteTexture);
                GuidePlate.DrawText(wanted, "WANTED", _miniKey, HudFade.Apply(Color.white));
                right -= 62f;
            }
            if (state.Combat.IsAway)
            {
                var away = new Rect(right - 46f, rect.y + 13f, 44f, 16f);
                GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, 0.85f));
                GUI.DrawTexture(away, Texture2D.whiteTexture);
                GuidePlate.DrawText(away, "AWAY", _miniKey, HudFade.Apply(new Color(0.04f, 0.07f, 0.1f)));
                right -= 50f;
            }
            var nameRect = new Rect(logoRect.xMax + 8f, rect.y + 6f, Mathf.Max(20f, right - logoRect.xMax - 12f), 30f);
            GuidePlate.DrawText(nameRect, _feed.LabelOf(index), _name, HudFade.Apply(Color.Lerp(Color.white, Gray, gray)));
            GUI.color = previous;
        }

        // 真ん中の段: BANK（ミッションはポイント）・COIN・K/F・MAX COMBO。
        private void DrawStats(int index, Rect rect, in CharacterState state, float gray)
        {
            bool missions = _feed.Rules != null && _feed.Rules.IsMissions;
            int max = _feed.StatsOf(index).MaxCombo;
            string[] labels = { missions ? "PT" : "BANK", "COIN", "K / F", "MAX COMBO" };
            string[] values =
            {
                PlayerStatusPlate.FormatCount(ScoreboardHud.StandingScore(_states, index, _feed.Rules), true),
                PlayerStatusPlate.FormatCount(state.Coins.Held, true),
                $"{state.Combat.Knockouts} / {state.Combat.Falls}",
                max.ToString(CultureInfo.InvariantCulture),
            };
            float[] widths = { 0.3f, 0.22f, 0.22f, 0.26f };
            float left = rect.x + Slant + 6f;
            float span = rect.width - Slant * 2f - 12f;
            float x = left;
            for (int c = 0; c < labels.Length; c++)
            {
                float w = span * widths[c];
                Color valueColor = Color.Lerp(c == 0 ? BankColor : Color.white, Gray, gray);
                GuidePlate.DrawText(new Rect(x, rect.y + 38f, w, 12f), labels[c], _label, HudFade.Apply(new Color(1f, 1f, 1f, 0.5f)));
                GuidePlate.DrawText(new Rect(x, rect.y + 49f, w, 24f), values[c], c == 0 ? _bigValue : _value, HudFade.Apply(valueColor));
                x += w;
            }
        }

        // 下の段: Q・E・R の小さな札（SkillHud.Describe の中身）と、アイテムのモードならアイテムバッグ。
        private void DrawSkills(int index, Rect rect, in CharacterState state, float gray)
        {
            float y = rect.y + BaseHeight - MiniHeight - 9f;
            float x = rect.x + 10f;
            for (int s = 0; s < Slots.Length; s++)
            {
                DrawMini(_slots[index][s], s, new Rect(x, y, MiniWidth, MiniHeight), gray);
                x += MiniWidth + MiniGap;
            }
            if (_feed.Rules == null || _feed.Rules.ItemMode == Airerage.Core.Items.ItemMode.Default)
            {
                return;
            }
            Color previous = GUI.color;
            x += 4f;
            float itemY = y + (MiniHeight - ItemSize) * 0.5f;
            for (int i = 0; i < Airerage.Core.Items.ItemCatalog.BagSlots; i++)
            {
                var cell = new Rect(x, itemY, ItemSize, ItemSize);
                GUI.color = HudFade.Apply(new Color(1f, 1f, 1f, 0.08f));
                GUI.DrawTexture(cell, Texture2D.whiteTexture);
                Texture2D icon = ItemIcons.Get(state.Items.Get(i));
                if (icon != null)
                {
                    GUI.color = HudFade.Apply(Color.Lerp(Color.white, Gray, gray));
                    GUI.DrawTexture(cell, icon, ScaleMode.ScaleToFit);
                }
                x += ItemSize + 2f;
            }
            GUI.color = previous;
        }

        // 技の小さな札 1 枚: 暗い地に、たまった分（左から）、縁（使えるなら技の色。必殺技は虹色）、キー、真ん中の文字。
        private void DrawMini(SkillHud.Slot slot, int index, Rect rect, float gray)
        {
            bool super = Slots[index] == AttackSlot.Super;
            Color accent = super ? SuperColor : SpecialColor;
            Color previous = GUI.color;
            GUI.color = HudFade.Apply(MiniFill);
            GUI.DrawTexture(rect, _miniTexture);
            if (slot.Fill > 0f)
            {
                GUI.BeginGroup(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(slot.Fill), rect.height));
                GUI.color = HudFade.Apply(new Color(accent.r, accent.g, accent.b, slot.Ready ? 0.3f : 0.5f));
                GUI.DrawTexture(new Rect(0f, 0f, rect.width, rect.height), _miniTexture);
                GUI.EndGroup();
            }
            if (slot.Line >= 0f)
            {
                float lineX = rect.x + slot.Line * (rect.width - MiniSlant) + MiniSlant * 0.5f - 1f;
                GUI.color = HudFade.Apply(Color.HSVToRGB(Mathf.Repeat(Time.time / 1.2f, 1f), 0.7f, 1f));
                GUI.DrawTexture(new Rect(lineX, rect.y + 2f, 2f, rect.height - 4f), Texture2D.whiteTexture);
            }
            Color frame = slot.InUse ? Color.white
                : super && slot.Ready ? Color.HSVToRGB(Mathf.Repeat(Time.time / 1.2f, 1f), 0.6f, 1f)
                : slot.Ready ? accent : Idle;
            GUI.color = HudFade.Apply(Color.Lerp(frame, Gray, gray * 0.7f));
            GUI.DrawTexture(rect, _miniFrame);
            GuidePlate.DrawText(new Rect(rect.x + MiniSlant + 2f, rect.y + 1f, 14f, 12f), KeyNames[index], _miniKey,
                HudFade.Apply(new Color(1f, 1f, 1f, 0.6f)));
            var center = new Rect(rect.x + 4f, rect.y + 9f, rect.width - 8f, rect.height - 11f);
            if (!super && slot.Ready && !slot.InUse)
            {
                if (slot.Icon != null)
                {
                    GUI.color = HudFade.Apply(Color.Lerp(Color.white, Gray, gray));
                    GUI.DrawTexture(new Rect(center.center.x - 10f, center.center.y - 10f, 20f, 20f), slot.Icon, ScaleMode.ScaleToFit);
                }
                else
                {
                    GuidePlate.DrawText(center, "READY", _mini, HudFade.Apply(Color.Lerp(accent, Gray, gray)));
                }
            }
            else
            {
                GuidePlate.DrawText(center, slot.Text, _mini, HudFade.Apply(Color.Lerp(Color.white, Gray, gray)));
            }
            if (slot.MaxCharges > 1)
            {
                // 続けて使える回数: 札の下の縁の上に小さな点（使える分は明るく）。
                int ready = Mathf.FloorToInt(slot.Stacks + 0.0001f);
                for (int c = 0; c < slot.MaxCharges; c++)
                {
                    GUI.color = HudFade.Apply(c < ready ? accent : new Color(1f, 1f, 1f, 0.2f));
                    GUI.DrawTexture(new Rect(rect.xMax - MiniSlant - 8f - c * 6f, rect.yMax - 6f, 4f, 3f), Texture2D.whiteTexture);
                }
            }
            GUI.color = previous;
        }

        // 撃破されて戻るのを待つ間・抜けた・脱落した人は、札を暗くして真ん中に RESPAWN 秒数 ／ LEFT ／ OUT。
        private void DrawStatus(Rect rect, in CharacterState state)
        {
            string text = state.Combat.HasLeft ? Loc.T("LEFT", "退出")
                : state.Combat.Eliminated ? "OUT"
                : state.Combat.RespawnTicksLeft > 0
                    ? $"RESPAWN {(state.Combat.RespawnTicksLeft * SimTime.DeltaTime).ToString("0.0", CultureInfo.InvariantCulture)}"
                    : null;
            if (text == null)
            {
                return;
            }
            Color previous = GUI.color;
            GUI.color = HudFade.Apply(new Color(0f, 0f, 0f, state.Combat.HasLeft ? 0.62f : 0.45f));
            GUI.DrawTexture(rect, _cardTexture);
            GuidePlate.DrawText(new Rect(rect.x, rect.y + 36f, rect.width, 40f), text, _status, HudFade.Apply(new Color(1f, 1f, 1f, 0.95f)));
            GUI.color = previous;
        }

        private void EnsureResources()
        {
            if (_cardTexture == null)
            {
                _cardTexture = Plate("SpectatorCard", (int)BaseWidth, (int)BaseHeight, Slant, 0);
                _cardFrame = Plate("SpectatorCardFrame", (int)BaseWidth, (int)BaseHeight, Slant, 2);
                _miniTexture = Plate("SpectatorMini", MiniWidth, MiniHeight, MiniSlant, 0);
                _miniFrame = Plate("SpectatorMiniFrame", MiniWidth, MiniHeight, MiniSlant, 1);
                _crown = GuideIcons.Crown(32);
            }
            if (_name != null)
            {
                return;
            }
            _name = Style(17, FontStyle.Bold, TextAnchor.MiddleLeft);
            _small = Style(13, FontStyle.Bold, TextAnchor.MiddleRight);
            _label = Style(10, FontStyle.Bold, TextAnchor.LowerLeft);
            _value = Style(17, FontStyle.Bold, TextAnchor.MiddleLeft);
            _bigValue = Style(21, FontStyle.Bold, TextAnchor.MiddleLeft);
            _mini = Style(13, FontStyle.Bold, TextAnchor.MiddleCenter);
            _miniKey = Style(10, FontStyle.Bold, TextAnchor.MiddleCenter);
            _rank = Style(16, FontStyle.Bold, TextAnchor.MiddleCenter);
            _status = Style(22, FontStyle.Bold, TextAnchor.MiddleCenter);
            _header = Style(14, FontStyle.Bold, TextAnchor.MiddleLeft);
            _hint = Style(12, FontStyle.Bold, TextAnchor.MiddleRight);
        }

        private static GUIStyle Style(int size, FontStyle font, TextAnchor anchor)
        {
            GUIStyle style = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = font, alignment = anchor, clipping = TextClipping.Overflow, wordWrap = false });
            style.normal.textColor = Color.white;
            return style;
        }

        // 左右の辺を同じ向きに傾けた平行四辺形（上の辺が右へ slant ずれる）。border が 0 なら塗り、1 以上ならその太さの縁だけ。
        private static Texture2D Plate(string name, int width, int height, int slant, int border)
        {
            return TimerPlate.Create(name, width, height, (x, y) =>
            {
                float outer = Inside(x, y, width, height, slant, 0f);
                return border <= 0 ? outer : outer * (1f - Inside(x, y, width, height, slant, border));
            });
        }

        // 点 (x, y)（上から）が、inset だけ内側に寄せた平行四辺形の中にある割合（縁の 1 ピクセルをなめらかに）。
        private static float Inside(int x, int y, int width, int height, int slant, float inset)
        {
            float cx = x + 0.5f;
            float cy = y + 0.5f;
            float t = cy / height;
            float left = slant * (1f - t) + inset;
            float right = width - slant * t - inset;
            float horizontal = Mathf.Clamp01(cx - left + 0.5f) * Mathf.Clamp01(right - cx + 0.5f);
            float vertical = Mathf.Clamp01(cy - inset + 0.5f) * Mathf.Clamp01(height - inset - cy + 0.5f);
            return horizontal * vertical;
        }
    }
}
