using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// コインの数の表示（docs/12_match_plan.md T4-4）: 全員の頭の上に所持コインの数（金色の丸と数字）。拾うたびに数が跳ね、そのすぐ右に、
    /// 続けて拾った枚数の合計「+n」を出す（最後に拾ってから少しして、上へ抜けて消える。1 行に並べるので、番号の札や連鎖に重ならない。
    /// docs/15 6.80）。状態を読むだけで、書き換えない。増えたかどうかは、前のフレームの数と比べる（減ったら「+n」を片づける）。
    /// 100 枚のコイン（虹色。docs/12 3.5）: 予告（残り 1 分。ユーザーの要望、2026-10-14）の間は、出る地点の上に「100 IN n」
    /// （画面のお知らせの帯と札は NoticeHud）。予告の間も出た後も、場所が画面の外なら、画面の端の矢印と
    /// 誘導表示の札（左に虹色のコイン、右に「JACKPOT」。縁と斜めの線は虹色）で示す。予告の時刻と場所はティック数とルールから決まる。
    /// 撃破ドロップのかたまり（D-49。ステージのどこかに固まって落ちる）: 画面の中なら上に「n COINS」、外なら誘導表示の札（左に
    /// コインの山、右に「COIN n」。縁と斜めの線は金色）。近くの撃破ドロップのコインを1つのかたまりとして数える。
    /// 誘導表示の札は EdgeGuideLayer が描く。
    /// コインの連鎖（S-3。docs/23 6.6・6.30）: 続けて拾った 2 枚目から、連鎖が続いている間は、頭の上の所持コインの数の上に、次をつなげられる
    /// 残りの時間の細い線と「CHAIN ×k」を出し続ける（連鎖が長いほど金 → 橙 → 赤みの色。拾った瞬間は少し大きく。つなげられずに切れたら、
    /// 灰色になって落ちる）。ボーナスは拾ったときではなく、この札が出ている間に拠点へ着いたときに受け取る（BankRules。受け取った数は
    /// BankView が出す）。
    /// </summary>
    public sealed class CoinHud : MonoBehaviour
    {
        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("位置を画面に写すカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("続けて拾った合計「+n」を、最後に拾ってから出しておく秒数と、消える秒数")]
        [SerializeField] private float _gainHold = 0.8f;
        [SerializeField] private float _gainLeave = 0.22f;
        [SerializeField] private Color _color = new Color(1f, 0.85f, 0.25f);
        [Tooltip("画面の外のときの誘導表示（矢印と札）を描く層")]
        [SerializeField] private EdgeGuideLayer _guides;
        [Tooltip("頭上の番号の札（なくてもよい）。出ている間は、所持コインと連鎖を札に重ねずに並べる")]
        [SerializeField] private PlayerTagHud _tags;
        [Tooltip("撃破ドロップのコインを1つのかたまりとして数える距離（m）")]
        [SerializeField] private float _clusterRadius = 3f;

        private const float ChainFallSeconds = 0.36f;

        // 番号の札の右に並ぶ所持コインの幅（金色の丸まで＋1 桁ごと）と、上に並ぶ連鎖の高さ（画素）。
        private const float BesideTag = 28f;
        private const float DigitWidth = 15f;
        private const float GainDigitWidth = 20f;
        private const float GainGap = 7f;
        private const float ChainAbove = 35f;

        private Shown[] _shown = new Shown[0];
        private ISimulationFeed _feed;
        private List<Cluster> _clusters = new List<Cluster>();
        private List<Cluster> _lastClusters = new List<Cluster>();
        private readonly HeadLabels.Sign _jackpotSign = new HeadLabels.Sign();
        private readonly GUIContent _content = new GUIContent();
        private Texture2D _dot;
        private Texture2D _jackpotIcon;
        private Texture2D _pileIcon;
        private GUIStyle _count;
        private GUIStyle _popup;
        private GUIStyle _gain;
        private GUIStyle _chain;
        private Vector3 _jackpotPosition;
        private int _secondsUntilJackpot;

        /// <summary>今「+n」を出している人の数と、最後に拾った枚数（テスト用）。</summary>
        public int PopupCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _shown.Length; i++)
                {
                    count += GainOf(i) > 0 ? 1 : 0;
                }
                return count;
            }
        }

        public int LastPopupAmount { get; private set; }

        /// <summary>キャラクター index の頭の上に出している「+n」の n（続けて拾った合計。出していなければ 0。テスト用にも公開）。</summary>
        public int GainOf(int index)
        {
            return index >= 0 && index < _shown.Length && Time.time - _shown[index].GainedAt < _gainHold + _gainLeave ? _shown[index].Gain : 0;
        }

        /// <summary>キャラクター index の頭の上に出している「CHAIN ×k」の k（出していなければ 0）。</summary>
        public int ShownChainOf(int index)
        {
            MatchRules rules = _feed.Rules;
            CharacterState state = _feed.GetState(index);
            return rules != null && rules.UsesCoinChain && !state.Combat.IsWaitingToRespawn && state.CoinChain >= FieldCoinRules.MinimumChain
                && FieldCoinRules.ChainAlive(state, rules, _feed.CurrentTick) ? state.CoinChain : 0;
        }

        /// <summary>100 枚のコインが出ているか、画面の外にあって端に矢印を出しているか、「JACKPOT」を出しているか（テスト用）。</summary>
        public bool JackpotPresent { get; private set; }
        public bool JackpotOffscreen { get; private set; }

        /// <summary>100 枚のコインを予告している間か（出る前。テスト用）。</summary>
        public bool JackpotIncoming { get; private set; }

        /// <summary>撃破ドロップのかたまりの数と、そのうち画面の外にある数（テスト用）。</summary>
        public int KoDropClusterCount => _clusters.Count;
        public int OffscreenKoDropClusters { get; private set; }

        private sealed class Cluster
        {
            public Vector2 Sum;
            public Vector2 First;
            public int Coins;
            public int Value;
            public bool Offscreen;
            public HeadLabels.Sign Sign;

            public Vector3 Center => new Vector3(Sum.x / Coins, Sum.y / Coins, 0f);
        }

        // 1 人分の、出している物。
        private struct Shown
        {
            public int Held;
            public int Banked;
            // 続けて拾った合計と、最後に拾った時刻。
            public int Gain;
            public float GainedAt;
            public int ChainTick;
            public float ChainedAt;
            // 出している連鎖と、つなげられずに切れた連鎖・その時刻。
            public int Chain;
            public int LostChain;
            public float LostAt;
        }

        /// <summary>連鎖の数 chain の色（2 で金、長くなるほど橙から赤みへ）。</summary>
        public static Color ChainColor(int chain)
        {
            float t = Mathf.Clamp01((chain - 2) / 5f);
            return Color.Lerp(new Color(1f, 0.85f, 0.25f), new Color(1f, 0.35f, 0.3f), t);
        }

        // 100 枚のコインが現れる演出の大きさ（m。コインの半径より少し大きい）。
        private const float JackpotRadius = 1f;

        private AppearSignal _signal;
        private GameAudio _audio;

        /// <summary>100 枚のコインが現れる前後の演出（テスト用）。</summary>
        public AppearSignal Signal => _signal;

        private void Awake()
        {
            _signal = new AppearSignal(this);
            _audio = FindFirstObjectByType<GameAudio>();
            _feed = _source as ISimulationFeed;
            if (_feed == null || _camera == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed）かカメラが設定されていません", this);
                enabled = false;
                return;
            }
            if (_guides == null)
            {
                Debug.LogError($"{name}: 誘導表示の層（EdgeGuideLayer）が設定されていません。画面の外のコインを示せません", this);
            }
            _jackpotIcon = GuideIcons.RainbowCoin(64);
            _pileIcon = GuideIcons.CoinPile(64);
        }

        private void OnDestroy()
        {
            if (_dot != null)
            {
                Destroy(_dot);
            }
            if (_jackpotIcon != null)
            {
                Destroy(_jackpotIcon);
            }
            if (_pileIcon != null)
            {
                Destroy(_pileIcon);
            }
        }

        private void Update()
        {
            int count = _feed.CharacterCount;
            if (_shown.Length != count)
            {
                _shown = new Shown[count];
                for (int i = 0; i < count; i++)
                {
                    CharacterState state = _feed.GetState(i);
                    _shown[i] = new Shown
                    {
                        Held = state.Coins.Held,
                        Banked = state.Coins.Banked,
                        GainedAt = float.NegativeInfinity,
                        ChainTick = state.CoinChainTick,
                        ChainedAt = float.NegativeInfinity,
                        LostAt = float.NegativeInfinity,
                    };
                }
            }
            for (int i = 0; i < count; i++)
            {
                CharacterState state = _feed.GetState(i);
                int chain = ShownChainOf(i);
                Watch(ref _shown[i], state, chain);
                if (_tags != null)
                {
                    // 近い人の番号の札が、所持コインの数・拾った「+n」・連鎖に重ならないように。
                    _tags.Reserve(i, BesideTag + CountWidth(i, state.Coins.Held), chain > 0 ? ChainAbove : 0f);
                }
            }
            UpdateJackpot();
            UpdateKoDrops();
        }

        private void Watch(ref Shown shown, in CharacterState state, int chain)
        {
            int held = state.Coins.Held;
            // 連鎖でつないで拾った（連鎖の最後のティックが変わり、2 枚目以上）: 「CHAIN ×k」を一瞬大きくする。
            if (state.CoinChainTick != shown.ChainTick && state.CoinChain >= FieldCoinRules.MinimumChain)
            {
                shown.ChainedAt = Time.time;
            }
            if (held > shown.Held)
            {
                LastPopupAmount = held - shown.Held;
                shown.Gain = Time.time - shown.GainedAt < _gainHold ? shown.Gain + LastPopupAmount : LastPopupAmount;
                shown.GainedAt = Time.time;
            }
            else if (held < shown.Held)
            {
                shown.GainedAt = float.NegativeInfinity;
            }
            // 時間切れで切れた連鎖だけを落とす（拠点で受け取ったときと、撃破されたときは、そのまま消える）。
            if (chain == 0 && shown.Chain > 0 && state.Coins.Banked == shown.Banked && !state.Combat.IsWaitingToRespawn)
            {
                shown.LostChain = shown.Chain;
                shown.LostAt = Time.time;
            }
            shown.Chain = chain;
            shown.Held = held;
            shown.Banked = state.Coins.Banked;
            shown.ChainTick = state.CoinChainTick;
        }

        // 撃破ドロップのコインを、近いもの同士でかたまりにまとめ、画面の外のかたまりは誘導表示を出す。
        private void UpdateKoDrops()
        {
            (_clusters, _lastClusters) = (_lastClusters, _clusters);
            _clusters.Clear();
            OffscreenKoDropClusters = 0;
            CoinField field = _feed.Coins;
            if (field == null)
            {
                return;
            }
            foreach (FieldCoin coin in field.Coins)
            {
                if (coin.Origin != CoinEventKind.KoDrop)
                {
                    continue;
                }
                var position = new Vector2(coin.Position.X, coin.Position.Y);
                Cluster cluster = _clusters.Find(c => Vector2.Distance(c.First, position) <= _clusterRadius);
                if (cluster == null)
                {
                    cluster = new Cluster { First = position };
                    _clusters.Add(cluster);
                }
                cluster.Sum += position;
                cluster.Coins++;
                cluster.Value += coin.Value;
            }
            foreach (Cluster cluster in _clusters)
            {
                // 前のフレームからあるかたまりは、文字のよけ方を引き継ぐ。
                Cluster last = _lastClusters.Find(c => Vector2.Distance(c.First, cluster.First) <= _clusterRadius);
                cluster.Sign = last != null ? last.Sign : new HeadLabels.Sign();
                // 撃破で新しく出たかたまりは、札を軽く目立たせる（EdgeGuideLayer の announce）。
                cluster.Offscreen = _guides != null && _guides.Add(cluster.Center, _color, _pileIcon, $"COIN {cluster.Value}", announce: "ko");
                OffscreenKoDropClusters += cluster.Offscreen ? 1 : 0;
            }
        }

        // 100 枚のコインを探す。出る前の予告の間は、出る地点を示す。画面の外なら誘導表示の札を出す。
        private void UpdateJackpot()
        {
            JackpotPresent = false;
            JackpotIncoming = false;
            JackpotOffscreen = false;
            CoinField field = _feed.Coins;
            MatchRules rules = _feed.Rules;
            if (field == null || rules == null)
            {
                return;
            }
            ShowJackpotAppearing(rules);
            bool found = false;
            foreach (FieldCoin coin in field.Coins)
            {
                if (CoinView.LookOf(coin.Value) != CoinLook.Rainbow)
                {
                    continue;
                }
                found = true;
                JackpotPresent = true;
                _jackpotPosition = new Vector3(coin.Position.X, coin.Position.Y, 0f);
                break;
            }
            if (!found)
            {
                // まだ出ていなければ、予告の間か（予告の時刻と場所は、ティック数とルールから決まる）。
                int tick = _feed.CurrentTick;
                int announce = FieldCoinRules.JackpotAnnounceTick(rules);
                int spawn = FieldCoinRules.JackpotSpawnTick(rules);
                int spot = FieldCoinRules.JackpotSpot(rules, _feed.CoinSpawns);
                if (announce < 0 || spot < 0 || tick < announce || tick > spawn)
                {
                    return;
                }
                JackpotIncoming = true;
                _secondsUntilJackpot = Mathf.CeilToInt((spawn + 1 - tick) / (float)SimTime.TicksPerSecond);
                System.Numerics.Vector2 position = _feed.CoinSpawns[spot].Position;
                _jackpotPosition = new Vector3(position.X, position.Y, 0f);
            }
            // 重要な出来事なので、画面の中でもコインの上に札を出し、1 秒ごとに光らせる（ユーザーの要望、2026-11-02）。
            JackpotOffscreen = _guides != null && _guides.Add(_jackpotPosition, Color.white, _jackpotIcon, "JACKPOT", JackpotIncoming ? 0.85f : 1f, rainbow: true,
                announce: "jackpot", pulse: true, onScreen: true, lift: 1.1f, seconds: JackpotIncoming ? _secondsUntilJackpot : -1);
        }

        // 100 枚のコインが現れる前後の演出と音（AppearSignal。現れるティックと場所は、ルールから決まる）。
        private void ShowJackpotAppearing(MatchRules rules)
        {
            int spawn = FieldCoinRules.JackpotSpawnTick(rules);
            int spot = spawn >= 0 ? FieldCoinRules.JackpotSpot(rules, _feed.CoinSpawns) : -1;
            System.Numerics.Vector2 position = spot >= 0 ? _feed.CoinSpawns[spot].Position : default;
            _signal.Show(_camera, new Vector3(position.X, position.Y, 0f), JackpotRadius, spot >= 0 ? _feed.CurrentTick - spawn - 1 : int.MaxValue, spot, Color.white, true, _audio);
        }

        private void OnGUI()
        {
            // 試合の始まりの演出の間は出さない（演出の後に、ほかの試合中の表示と一緒にフェードインする。HudFade.Reveal。2026-11-18）。
            if (!HudFade.Revealed)
            {
                return;
            }
            if (_count == null)
            {
                _count = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
                _popup = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
                _gain = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft });
                _chain = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
                _dot = CreateDot(32);
            }
            Color previous = GUI.color;
            int count = Mathf.Min(_feed.CharacterCount, _shown.Length);
            bool taking = !HeadLabels.TagsShown;
            if (taking)
            {
                HeadLabels.MarkCounts();
            }
            for (int i = 0; i < count; i++)
            {
                CharacterState state = _feed.GetState(i);
                if (state.Combat.IsWaitingToRespawn)
                {
                    continue;
                }
                if (!ToScreen(new Vector3(state.Position.X, state.Position.Y + 1.6f, 0f), out Vector2 screen))
                {
                    continue;
                }
                // 頭上に番号の札（PlayerTagHud）が出ていれば、所持コインは札の右に並べる（重ねない）。連鎖はその上。
                Rect tag = default;
                bool tagged = _tags != null && _tags.isActiveAndEnabled && _tags.TryGetTag(i, out tag, out _, out _);
                if (state.Combat.InvisibleTicksLeft > 0 && !tagged && i != _feed.LocalCharacter)
                {
                    // 透明の間（THIEF の E）は、所持コインの数で居場所が分からないように出さない（札が分身の上に出ていれば、その隣に出す）。
                    continue;
                }
                Vector2 dot = tagged ? new Vector2(tag.xMax + 13f, tag.center.y) : new Vector2(screen.x - 18f, screen.y);
                if (!HudFade.ShowsLabelAt(tagged ? tag.center : dot))
                {
                    continue;
                }
                GUI.color = HudFade.Apply(_color);
                GUI.DrawTexture(new Rect(dot.x - 8f, dot.y - 8f, 16f, 16f), _dot);
                DrawHeld(i, state.Coins.Held, new Vector2(dot.x + 12f, dot.y));
                DrawChain(i, new Vector2(screen.x, tagged ? tag.y - 2f : dot.y - 14f));
                if (taking)
                {
                    // 頭の上の言葉（FATAL! など）や「BANK」の字が、所持コインと連鎖に重ならないように。
                    float above = 14f + (ShownChainOf(i) > 0 ? ChainAbove : 0f);
                    HeadLabels.Take(Rect.MinMaxRect(dot.x - 8f, dot.y - above, dot.x + 12f + CountWidth(i, state.Coins.Held), dot.y + 14f));
                }
            }
            DrawJackpot();
            foreach (Cluster cluster in _clusters)
            {
                if (!cluster.Offscreen && ToScreen(cluster.Center + new Vector3(0f, 2.3f, 0f), out Vector2 above))
                {
                    DrawSign(cluster.Sign, above, $"{cluster.Value} COINS", _color);
                }
            }
            GUI.color = previous;
        }

        // 所持コインの数と、出している「+n」の、およその幅（画素）。
        private float CountWidth(int index, int held)
        {
            int gain = GainOf(index);
            return DigitsOf(held) * DigitWidth + (gain > 0 ? GainGap + (1 + DigitsOf(gain)) * GainDigitWidth : 0f);
        }

        private static int DigitsOf(int count) => count < 10 ? 1 : count < 100 ? 2 : count < 1000 ? 3 : 4;

        // 左の端が at の、所持コインの数（拾った瞬間に跳ねる）と、続けて拾った合計「+n」。
        private void DrawHeld(int index, int held, Vector2 at)
        {
            Shown shown = _shown[index];
            float since = Time.time - shown.GainedAt;
            float kick = Mathf.Exp(-14f * since);
            string text = held.ToString();
            Scaled(at, 1f + 0.4f * kick, new Rect(at.x, at.y - 14f, 100f, 28f), text, _count, Color.Lerp(Color.white, _color, kick));
            int gain = GainOf(index);
            if (gain <= 0)
            {
                return;
            }
            float leave = UiEase.InCubic(UiEase.Span(since, _gainHold, _gainLeave));
            _content.text = text;
            // 数が跳ねて大きくなった分も、右へ離す。
            var left = new Vector2(at.x + GameFonts.CalcSize(_count, _content).x * (1f + 0.4f * kick) + GainGap, at.y - 14f * leave);
            Color color = Color.Lerp(_color, Color.white, Mathf.Exp(-18f * since));
            color.a = 1f - leave;
            Scaled(left, 1f + 0.6f * kick, new Rect(left.x, left.y - 17f, 140f, 34f), $"+{gain}", _gain, color);
        }

        // 連鎖が続いている間（2 枚目から）、所持コインの数と札の上（bottom の真上）に、「CHAIN ×k」と、次をつなげられる残りの時間の線
        // （短くなっていく）。体には重ねない。
        private void DrawChain(int index, Vector2 bottom)
        {
            Shown shown = _shown[index];
            int chain = ShownChainOf(index);
            var word = new Rect(bottom.x - 90f, bottom.y - 33f, 180f, 28f);
            if (!HudFade.ShowsLabelAt(word.center))
            {
                // 札は帯の外でも、上に積んだ連鎖の文字が帯の題にかかる。
                return;
            }
            if (chain <= 0)
            {
                // つなげられずに切れた: 灰色になって、傾きながら落ちる。
                float fall = (Time.time - shown.LostAt) / ChainFallSeconds;
                if (fall < 1f)
                {
                    Matrix4x4 saved = GUI.matrix;
                    GUIUtility.RotateAroundPivot(14f * fall, word.center);
                    Shadowed(new Rect(word.x, word.y - 10f * fall + 44f * fall * fall, word.width, word.height), $"CHAIN \u00d7{shown.LostChain}", _chain, new Color(0.7f, 0.7f, 0.74f, 1f - fall * fall));
                    GUI.matrix = saved;
                }
                return;
            }
            Color color = ChainColor(chain);
            float left = 1f - (_feed.CurrentTick - _feed.GetState(index).CoinChainTick) / (float)_feed.Rules.CoinChainWindowTicks;
            const float width = 72f;
            GUI.color = HudFade.Apply(new Color(0f, 0f, 0f, 0.55f));
            GUI.DrawTexture(new Rect(bottom.x - width * 0.5f, bottom.y - 5f, width, 4f), Texture2D.whiteTexture);
            GUI.color = HudFade.Apply(color);
            GUI.DrawTexture(new Rect(bottom.x - width * 0.5f, bottom.y - 5f, width * Mathf.Clamp01(left), 4f), Texture2D.whiteTexture);
            // 拾った瞬間は 1.45 倍から元の大きさへ。
            float pop = Mathf.Exp(-13f * (Time.time - shown.ChainedAt));
            Scaled(word.center, 1f + 0.45f * pop, word, $"CHAIN \u00d7{chain}", _chain, Color.Lerp(color, Color.white, pop));
        }

        // 予告の間は、出る地点の下に「100 IN n」（画面の外の札は EdgeGuideLayer、画面のお知らせは NoticeHud が描く）。
        private void DrawJackpot()
        {
            if (!JackpotIncoming || JackpotOffscreen)
            {
                return;
            }
            Color rainbow = Color.HSVToRGB(Mathf.Repeat(Time.time / 1.6f, 1f), 0.65f, 1f);
            // 上には誘導表示の「▼」が出るので、下に。現れる前の枠が出ている間は、枠のすぐ下（枠が閉じるのと一緒に寄る）。
            if (ToScreen(_jackpotPosition, out Vector2 center) && ToScreen(_jackpotPosition - new Vector3(0f, 2.3f, 0f), out Vector2 below))
            {
                below.y = Mathf.Max(below.y, center.y + _signal.Reach + _popup.fontSize * 0.7f);
                DrawSign(_jackpotSign, below, $"{CoinView.RainbowValue} IN {_secondsUntilJackpot}", rainbow);
            }
        }

        // ステージの物に付く大きな文字（真ん中が at）。近くの人の番号の札・所持コインの上へよける。
        private void DrawSign(HeadLabels.Sign sign, Vector2 at, string text, Color color)
        {
            Vector2 size = HeadLabels.SizeOf(text, _popup.fontSize);
            at.y -= sign.Place(new Rect(at.x - size.x * 0.5f, at.y - size.y * 0.5f, size.x, size.y));
            if (sign.Shown <= 0f || !HudFade.ShowsLabelAt(at))
            {
                return;
            }
            color.a *= sign.Shown;
            Shadowed(new Rect(at.x - 110f, at.y - 18f, 220f, 36f), text, _popup, color);
        }

        private bool ToScreen(Vector3 world, out Vector2 screen)
        {
            Vector3 p = _camera.WorldToScreenPoint(world);
            screen = new Vector2(p.x, Screen.height - p.y);
            return p.z > 0f;
        }

        // pivot を中心に scale 倍に拡大した、影つきの文字。
        private static void Scaled(Vector2 pivot, float scale, Rect rect, string text, GUIStyle style, Color color)
        {
            Matrix4x4 saved = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), pivot);
            Shadowed(rect, text, style, color);
            GUI.matrix = saved;
        }

        private static void Shadowed(Rect rect, string text, GUIStyle style, Color color)
        {
            GUI.color = HudFade.Apply(new Color(0f, 0f, 0f, 0.75f * color.a));
            GameFonts.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
            GUI.color = HudFade.Apply(color);
            GameFonts.Label(rect, text, style);
        }

        // 丸い点のテクスチャ（コインの印）。
        private static Texture2D CreateDot(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "CoinDot", hideFlags = HideFlags.HideAndDontSave };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                }
            }
            texture.Apply();
            return texture;
        }
    }
}
