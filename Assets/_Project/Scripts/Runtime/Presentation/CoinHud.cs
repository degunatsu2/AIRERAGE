using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// コインの数の表示（docs/12_match_plan.md T4-4）: 全員の頭の上に所持コインの数（金色の丸と数字）。所持コインが増えた瞬間に、
    /// その人の位置から「+n」が浮かび上がって消える。状態を読むだけで、書き換えない。
    /// 増えたかどうかは、前のフレームの数と比べる（巻き戻しで減ったときは何も出さない）。
    /// 100 枚のコイン（虹色。docs/12 3.5）: 予告（残り 1 分。ユーザーの要望、2026-10-14）の間は、出る地点の上に「100 IN n」
    /// （画面のお知らせの帯と札は NoticeHud）。予告の間も出た後も、場所が画面の外なら、画面の端の矢印と
    /// 誘導表示の札（左に虹色のコイン、右に「JACKPOT」。縁と斜めの線は虹色）で示す。予告の時刻と場所はティック数とルールから決まる。
    /// 撃破ドロップのかたまり（D-49。ステージのどこかに固まって落ちる）: 画面の中なら上に「n COINS」、外なら誘導表示の札（左に
    /// コインの山、右に「COIN n」。縁と斜めの線は金色）。近くの撃破ドロップのコインを1つのかたまりとして数える。
    /// 誘導表示の札は EdgeGuideLayer が描く。
    /// コインの連鎖（S-3。docs/23 6.6・6.30）: 続けて拾った 2 枚目から、連鎖が続いている間は、頭の上の所持コインの数の上に、次をつなげられる
    /// 残りの時間の細い線と「CHAIN ×k」を出し続ける（連鎖が長いほど金 → 橙 → 赤みの色。拾った瞬間は少し大きく）。ボーナスは拾ったときでは
    /// なく、この札が出ている間に拠点へ着いたときに受け取る（BankRules。受け取った数は BankView が出す）。
    /// </summary>
    public sealed class CoinHud : MonoBehaviour
    {
        [Tooltip("状態を読む相手（SimulationRunner か OnlineRunner。ISimulationFeed）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("位置を画面に写すカメラ")]
        [SerializeField] private Camera _camera;
        [SerializeField] private float _popupSeconds = 1f;
        [SerializeField] private float _popupRise = 1.4f;
        [SerializeField] private Color _color = new Color(1f, 0.85f, 0.25f);
        [Tooltip("画面の外のときの誘導表示（矢印と札）を描く層")]
        [SerializeField] private EdgeGuideLayer _guides;
        [Tooltip("頭上の番号の札（なくてもよい）。出ている間は、所持コインと連鎖を札に重ねずに並べる")]
        [SerializeField] private PlayerTagHud _tags;
        [Tooltip("撃破ドロップのコインを1つのかたまりとして数える距離（m）")]
        [SerializeField] private float _clusterRadius = 3f;

        private readonly List<Popup> _popups = new List<Popup>();
        private int[] _shownHeld = new int[0];
        private int[] _shownChainTick = new int[0];
        private float[] _chainedAt = new float[0];
        private ISimulationFeed _feed;
        private readonly List<Cluster> _clusters = new List<Cluster>();
        private Texture2D _dot;
        private Texture2D _jackpotIcon;
        private Texture2D _pileIcon;
        private GUIStyle _count;
        private GUIStyle _popup;
        private GUIStyle _chain;
        private Vector3 _jackpotPosition;
        private int _secondsUntilJackpot;

        /// <summary>今浮かんでいる「+n」の数と、最後に出した枚数（テスト用）。</summary>
        public int PopupCount => _popups.Count;
        public int LastPopupAmount { get; private set; }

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

            public Vector3 Center => new Vector3(Sum.x / Coins, Sum.y / Coins, 0f);
        }

        private struct Popup
        {
            public Vector3 Position;
            public int Amount;
            public float StartedAt;
        }

        /// <summary>連鎖の数 chain の色（2 で金、長くなるほど橙から赤みへ）。</summary>
        public static Color ChainColor(int chain)
        {
            float t = Mathf.Clamp01((chain - 2) / 5f);
            return Color.Lerp(new Color(1f, 0.85f, 0.25f), new Color(1f, 0.35f, 0.3f), t);
        }

        private void Awake()
        {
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
            if (_shownHeld.Length != count)
            {
                _shownHeld = new int[count];
                _shownChainTick = new int[count];
                _chainedAt = new float[count];
                for (int i = 0; i < count; i++)
                {
                    _shownHeld[i] = _feed.GetState(i).Coins.Held;
                    _shownChainTick[i] = _feed.GetState(i).CoinChainTick;
                    _chainedAt[i] = float.NegativeInfinity;
                }
            }
            for (int i = 0; i < count; i++)
            {
                CharacterState state = _feed.GetState(i);
                int held = state.Coins.Held;
                // 連鎖でつないで拾った（連鎖の最後のティックが変わり、2 枚目以上）: 「CHAIN ×k」を一瞬大きくする。
                if (state.CoinChainTick != _shownChainTick[i] && state.CoinChain >= FieldCoinRules.MinimumChain)
                {
                    _chainedAt[i] = Time.time;
                }
                if (held > _shownHeld[i])
                {
                    LastPopupAmount = held - _shownHeld[i];
                    _popups.Add(new Popup
                    {
                        Position = new Vector3(state.Position.X, state.Position.Y + 1.2f, 0f),
                        Amount = LastPopupAmount,
                        StartedAt = Time.time,
                    });
                }
                _shownHeld[i] = held;
                _shownChainTick[i] = state.CoinChainTick;
            }
            _popups.RemoveAll(p => Time.time - p.StartedAt > _popupSeconds);
            UpdateJackpot();
            UpdateKoDrops();
        }

        // 撃破ドロップのコインを、近いもの同士でかたまりにまとめ、画面の外のかたまりは誘導表示を出す。
        private void UpdateKoDrops()
        {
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
            string text = JackpotIncoming ? $"JACKPOT {_secondsUntilJackpot}" : "JACKPOT";
            // 重要な出来事なので、画面の中でもコインの上に札を出し、1 秒ごとに光らせる（ユーザーの要望、2026-11-02）。
            JackpotOffscreen = _guides != null && _guides.Add(_jackpotPosition, Color.white, _jackpotIcon, text, JackpotIncoming ? 0.85f : 1f, rainbow: true,
                announce: "jackpot", pulse: true, onScreen: true, lift: 1.1f);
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
                _chain = GameFonts.Use(new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
                _dot = CreateDot(32);
            }
            Color previous = GUI.color;
            int count = _feed.CharacterCount;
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
                GUI.color = HudFade.Apply(_color);
                GUI.DrawTexture(new Rect(dot.x - 8f, dot.y - 8f, 16f, 16f), _dot);
                Shadowed(new Rect(dot.x + 12f, dot.y - 14f, 80f, 28f), state.Coins.Held.ToString(), _count, Color.white);
                DrawChain(i, new Vector2(screen.x, tagged ? tag.y - 2f : dot.y - 14f));
            }
            foreach (Popup popup in _popups)
            {
                float t = Mathf.Clamp01((Time.time - popup.StartedAt) / _popupSeconds);
                if (!ToScreen(popup.Position + new Vector3(0f, _popupRise * t, 0f), out Vector2 screen))
                {
                    continue;
                }
                if (_tags != null && _tags.isActiveAndEnabled)
                {
                    // 頭上の番号の札と連鎖に重ねないように、その上に出す。
                    screen.y -= 56f;
                }
                Color color = _color;
                color.a = 1f - t * t;
                Shadowed(new Rect(screen.x - 80f, screen.y - 20f, 160f, 40f), $"+{popup.Amount}", _popup, color);
            }
            DrawJackpot();
            foreach (Cluster cluster in _clusters)
            {
                if (!cluster.Offscreen && ToScreen(cluster.Center + new Vector3(0f, 2.3f, 0f), out Vector2 above))
                {
                    Shadowed(new Rect(above.x - 90f, above.y - 16f, 180f, 32f), $"{cluster.Value} COINS", _popup, _color);
                }
            }
            GUI.color = previous;
        }

        // 連鎖が続いている間（2 枚目から）、所持コインの数と札の上（bottom の真上）に、「CHAIN ×k」と、次をつなげられる残りの時間の線
        // （短くなっていく）。体には重ねない。
        private void DrawChain(int index, Vector2 bottom)
        {
            int chain = ShownChainOf(index);
            if (chain <= 0)
            {
                return;
            }
            Color color = ChainColor(chain);
            float left = 1f - (_feed.CurrentTick - _feed.GetState(index).CoinChainTick) / (float)_feed.Rules.CoinChainWindowTicks;
            const float width = 72f;
            GUI.color = HudFade.Apply(new Color(0f, 0f, 0f, 0.55f));
            GUI.DrawTexture(new Rect(bottom.x - width * 0.5f, bottom.y - 5f, width, 4f), Texture2D.whiteTexture);
            GUI.color = HudFade.Apply(color);
            GUI.DrawTexture(new Rect(bottom.x - width * 0.5f, bottom.y - 5f, width * Mathf.Clamp01(left), 4f), Texture2D.whiteTexture);
            // 拾った瞬間は 1.35 倍から元の大きさへ。
            float pop = Mathf.Clamp01(1f - (Time.time - _chainedAt[index]) / 0.18f);
            _chain.fontSize = Mathf.RoundToInt(17f * (1f + 0.35f * pop));
            Shadowed(new Rect(bottom.x - 90f, bottom.y - 33f, 180f, 28f), $"CHAIN \u00d7{chain}", _chain, Color.Lerp(color, Color.white, pop));
        }

        // 予告の間は、出る地点の上に「100 IN n」（画面の外の札は EdgeGuideLayer、画面のお知らせは NoticeHud が描く）。
        private void DrawJackpot()
        {
            if (!JackpotIncoming || JackpotOffscreen)
            {
                return;
            }
            Color rainbow = Color.HSVToRGB(Mathf.Repeat(Time.time / 1.6f, 1f), 0.65f, 1f);
            if (ToScreen(_jackpotPosition + new Vector3(0f, 1.6f, 0f), out Vector2 above))
            {
                Shadowed(new Rect(above.x - 100f, above.y - 18f, 200f, 36f), $"{CoinView.RainbowValue} IN {_secondsUntilJackpot}", _popup, rainbow);
            }
        }

        private bool ToScreen(Vector3 world, out Vector2 screen)
        {
            Vector3 p = _camera.WorldToScreenPoint(world);
            screen = new Vector2(p.x, Screen.height - p.y);
            return p.z > 0f;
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
