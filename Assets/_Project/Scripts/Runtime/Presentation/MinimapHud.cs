using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Items;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Simulation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// U-7 ミニマップ（docs/23 T10-17。見分けやすさの作り直しは 6.31）: 画面の左上に、ステージ全体（撃破の線の内側）の小さな地図を出す。
    /// 状態を読むだけで、シミュレーションに触れない。
    /// - 出さないとき: オプションの ACCESSIBILITY の MINIMAP が OFF、カメラがステージのほとんど（HideWhenViewCovers）を映している
    ///   （ローカル対戦・シングルモードのステージ全体のカメラ）、試合の始まりの演出の間（HudFade）、試合が終わった後、試合の後のリプレイの間。
    ///   結果の画面と一時停止の間は、ほかの試合中の表示と一緒に止まる（ResultsMenu・PauseMenu）。
    /// - 見分け方（6.31）: 種類は形で分け、色は種類ごとに 1 つに絞り、どの記号にも黒い縁を付ける（MinimapIcons）。大きさは大事さの順
    ///   （自分 &gt; 拠点 &gt; ほかの人 &gt; 100 枚・赤いコイン・アイテム &gt; ギミック &gt; 3 枚 &gt; 1 枚）。背景はほぼ不透明の暗い面で、記号は不透明に描く。
    /// - 映す範囲: 足場・コイン・拠点のある所に少し余白を足した範囲（RangeOf。撃破の線まで何もない所が広いステージで、全部が小さくなって
    ///   いた）。地図の端が撃破の線の辺だけを赤い線にする。範囲の外の人は端に付ける。
    /// - 足場: 中は灰色、上の面（立てる所）だけ明るい線。動く足場は水色の塗り。水は青。
    /// - 人: プレイヤーの色の丸に白い縁。この PC で操作している人は、大きい菱形と広がる輪。WANTED の人は赤い輪が脈打つ。
    /// - 見えないはずの人は描かない: 透明（THIEF の E）の人は分身の位置だけ（分身は本人と同じ印。ほかの人に見分けがつかないように）、
    ///   煙（THIEF の煙球）の中の人も描かない。自分と味方はいつも描く。
    /// - コイン: 1 枚は小さい金の丸、3 枚は金の三角、赤いコインは赤い六角、100 枚は虹色の星。
    /// - アイテム: 白い四角の中に、そのアイテムの絵。
    /// - ギミック: 飛ばす・運ぶ物は緑の二重の山形（飛ぶ向き）、跳ね返す物はピンクの二重の輪、ワープは紫の口、危険は橙の三角。周期のある危険は、
    ///   予告の間は黄色、効いている間は赤で範囲を塗る。
    /// - 地形は地形の箱（層 0 の BoxCollider。SceneTerrainBuilder と同じ条件）から 1 回だけ絵に描き、毎フレームは絵を 1 枚描くだけ。
    /// - オプションの HUD SIZE（HudScale）で左上を軸に大きくなり、キャラクターと重なったら透ける（HudOcclusion）。
    /// </summary>
    public sealed class MinimapHud : MonoBehaviour
    {
        /// <summary>GUI.depth（大きいほど奥。ほかの試合中の表示より奥で、画面の縁の演出 MatchScreenFx より手前）。</summary>
        public const int Depth = 1;

        /// <summary>地図の幅と、高さの上限・下限（ピクセル。HUD SIZE が 100% のとき。高さはステージの縦横の比から決めて、この間に収める）【仮】。</summary>
        public const float Width = 330f;
        public const float MaxHeight = 176f;
        public const float MinHeight = 96f;

        /// <summary>カメラがステージのこれだけ（面積の割合）を映していたら、地図を出さない（全体が見えているので要らない）【仮】。</summary>
        public const float HideWhenViewCovers = 0.85f;

        /// <summary>地図の外の枠の幅と、画面の左上の角からの位置（ピクセル）。</summary>
        private const float Pad = 7f;
        private static readonly Vector2 Margin = new Vector2(22f, 22f);

        private static readonly Color TerrainColor = new Color(0.33f, 0.39f, 0.49f, 1f);
        private static readonly Color TerrainEdge = new Color(0.52f, 0.6f, 0.72f, 1f);
        private static readonly Color TerrainTop = new Color(0.94f, 0.97f, 1f, 1f);
        private static readonly Color WaterColor = new Color(0.13f, 0.36f, 0.78f, 0.75f);
        private static readonly Color WaterTop = new Color(0.45f, 0.75f, 1f, 1f);
        private static readonly Color PlatformColor = new Color(0.32f, 0.74f, 0.95f);
        private static readonly Color KillColor = new Color(1f, 0.25f, 0.24f, 0.9f);
        private static readonly Color BankColor = new Color(0.35f, 0.9f, 1f);
        private static readonly Color CoinColor = new Color(1f, 0.82f, 0.2f);
        private static readonly Color RedCoinColor = new Color(1f, 0.24f, 0.2f);
        private static readonly Color WantedColor = new Color(1f, 0.2f, 0.18f);
        private static readonly Color MoveColor = new Color(0.42f, 1f, 0.6f);
        private static readonly Color BumperColor = new Color(1f, 0.55f, 0.85f);
        private static readonly Color WarpColor = new Color(0.76f, 0.5f, 1f);
        private static readonly Color HazardColor = new Color(1f, 0.55f, 0.12f);
        private static readonly Color HazardActive = new Color(1f, 0.2f, 0.12f);
        private static readonly Color HazardNotice = new Color(1f, 0.9f, 0.2f);

        [Tooltip("状態を読む相手（SimulationRunner・LocalMatchRunner・OnlineRunner・ReplayRunner。ISimulationFeed と ILocalAimSource）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("今映している範囲を求めるカメラ")]
        [SerializeField] private Camera _camera;

        private enum Shape : byte
        {
            Fill,
            View,
            Platform,
            Disc,
            Ring,
            Diamond,
            Triangle,
            Hexagon,
            Star,
            Box,
            Chevron,
            Warning,
            Warp,
            Bumper,
            Pulse,
            Bank,
            Item,
        }

        private struct Mark
        {
            public Shape Shape;
            public Vector2 Center;
            public Vector2 Size;
            public Color Color;
            /// <summary>回す角度（度。時計回り。山形の向き）。</summary>
            public float Angle;
            /// <summary>アイテムの種類（Shape.Item のとき）。</summary>
            public ItemId Item;
        }

        private readonly List<Mark> _marks = new List<Mark>();
        private readonly List<Bounds> _boxes = new List<Bounds>();
        private readonly HudOcclusion.Link _occlusion = new HudOcclusion.Link();
        private readonly MinimapIcons _icons = new MinimapIcons();
        private ISimulationFeed _feed;
        private ILocalAimSource _local;
        private Texture2D _terrain;
        private StageBounds _terrainBounds;
        private Vector2Int _terrainSize;
        private float _nextBoxScan;
        private readonly HudSheet _panel = new HudSheet();
        private int[] _localTeams = new int[0];
        // 地図の端が撃破の線か（左・下・右・上。1 なら赤い線）。
        private Vector4 _killEdges;

        /// <summary>地図に映している範囲（ステージの座標。テスト用）。</summary>
        public StageBounds Range { get; private set; }

        /// <summary>このフレームに地図を出すか（テスト用）。</summary>
        public bool Shown { get; private set; }

        /// <summary>カメラがステージのほとんどを映していて出さないか（テスト用）。</summary>
        public bool CoveredByView { get; private set; }

        /// <summary>地図の四角（OnGUI の座標。HUD SIZE を掛ける前）。</summary>
        public Rect MapRect { get; private set; }

        /// <summary>このフレームに描く人の印・コインの印・動く足場の数と、拠点・次の拠点を描くか（テスト用）。</summary>
        public int PlayerMarks { get; private set; }
        public int CoinMarks { get; private set; }
        public int PlatformMarks { get; private set; }

        /// <summary>このフレームに描くアイテム・ギミックの記号・予告中か効いている危険の範囲の数（テスト用）。</summary>
        public int ItemMarks { get; private set; }
        public int GimmickMarks { get; private set; }
        public int DangerAreas { get; private set; }

        public bool BankShown { get; private set; }
        public bool NextBankShown { get; private set; }

        /// <summary>見えないはず（透明・煙の中）で描かなかった人の数と、WANTED の輪の数（テスト用）。</summary>
        public int ConcealedPlayers { get; private set; }
        public int WantedMarks { get; private set; }

        /// <summary>地図に描いた地形の箱の数（テスト用）。</summary>
        public int TerrainBoxes { get; private set; }

        /// <summary>人 index の印の、地図の中の位置（0〜1。左下が 0。描いていなければ false。テスト用）。</summary>
        public bool TryGetPlayerMark(int index, out Vector2 normalized)
        {
            normalized = default;
            if (_playerMarkOf.Length <= index || index < 0 || _playerMarkOf[index] < 0)
            {
                return false;
            }
            Mark mark = _marks[_playerMarkOf[index]];
            Rect map = MapRect;
            normalized = new Vector2((mark.Center.x - map.x) / map.width, (map.yMax - mark.Center.y) / map.height);
            return true;
        }

        private int[] _playerMarkOf = new int[0];

        /// <summary>設定する（シーンのビルダーとテスト用）。</summary>
        public void Configure(MonoBehaviour source, Camera camera)
        {
            _source = source;
            _camera = camera;
            _feed = _source as ISimulationFeed;
            _local = _source as ILocalAimSource;
        }

        /// <summary>地形を描き直す（テスト用。ステージを差し替えたとき）。</summary>
        public void RescanTerrain()
        {
            _boxes.Clear();
            _nextBoxScan = 0f;
            if (_terrain != null)
            {
                Destroy(_terrain);
                _terrain = null;
            }
        }

        /// <summary>
        /// 地図の大きさ: 幅 width で、高さはステージの縦横の比から（minHeight〜maxHeight に収める）。高さが上限を超えるときは、比を保って
        /// 幅を縮める。
        /// </summary>
        public static Vector2 MapSize(StageBounds bounds, float width, float maxHeight, float minHeight)
        {
            float w = bounds.MaxX - bounds.MinX;
            float h = bounds.MaxY - bounds.MinY;
            float height = width * h / w;
            if (height > maxHeight)
            {
                return new Vector2(maxHeight * w / h, maxHeight);
            }
            return new Vector2(width, Mathf.Max(minHeight, height));
        }

        /// <summary>
        /// 地図に映す範囲: 地形の箱・コインと拠点の地点を含む範囲に、横 RangeMargin・上は少し広い余白を足し、撃破の線 bounds の内側に収める。
        /// 地形がなければ（テスト）撃破の線の内側の全部。
        /// </summary>
        public static StageBounds RangeOf(StageBounds bounds, IReadOnlyList<Bounds> boxes, IReadOnlyList<CoinSpawnPoint> coins, IReadOnlyList<BankSpot> banks)
        {
            if (boxes == null || boxes.Count == 0)
            {
                return bounds;
            }
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (Bounds box in boxes)
            {
                // 撃破の線の外まで続く地面は、内側の分だけ数える。
                if (box.max.x < bounds.MinX || box.min.x > bounds.MaxX || box.max.y < bounds.MinY || box.min.y > bounds.MaxY)
                {
                    continue;
                }
                min = Vector2.Min(min, box.min);
                max = Vector2.Max(max, box.max);
            }
            for (int i = 0; coins != null && i < coins.Count; i++)
            {
                min = Vector2.Min(min, ToVector(coins[i].Position));
                max = Vector2.Max(max, ToVector(coins[i].Position));
            }
            for (int i = 0; banks != null && i < banks.Count; i++)
            {
                min = Vector2.Min(min, ToVector(banks[i].Position));
                max = Vector2.Max(max, ToVector(banks[i].Position));
            }
            return new StageBounds(Mathf.Max(bounds.MinX, min.x - RangeMargin), Mathf.Max(bounds.MinY, min.y - RangeMargin * 0.6f),
                Mathf.Min(bounds.MaxX, max.x + RangeMargin), Mathf.Min(bounds.MaxY, max.y + RangeMargin));
        }

        /// <summary>地図の範囲の余白（m）。</summary>
        public const float RangeMargin = 8f;

        /// <summary>ステージの位置 world の、地図 map の中の位置（OnGUI の座標。上が小さい）。</summary>
        public static Vector2 ToMap(Rect map, StageBounds bounds, Vector2 world)
        {
            float u = (world.x - bounds.MinX) / (bounds.MaxX - bounds.MinX);
            float v = (world.y - bounds.MinY) / (bounds.MaxY - bounds.MinY);
            return new Vector2(map.x + u * map.width, map.yMax - v * map.height);
        }

        /// <summary>カメラが映している範囲 view（z = 0 の面。ステージの座標）が、ステージの範囲 bounds の面積のどれだけを覆うか（0〜1）。</summary>
        public static float CoverOf(Rect view, StageBounds bounds)
        {
            float w = Mathf.Min(view.xMax, bounds.MaxX) - Mathf.Max(view.xMin, bounds.MinX);
            float h = Mathf.Min(view.yMax, bounds.MaxY) - Mathf.Max(view.yMin, bounds.MinY);
            if (w <= 0f || h <= 0f)
            {
                return 0f;
            }
            return w * h / ((bounds.MaxX - bounds.MinX) * (bounds.MaxY - bounds.MinY));
        }

        /// <summary>
        /// position が煙（THIEF の煙球。WorldObjectKind.Smoke。半径は End.X）の中か（地図でほかの人から隠す）。
        /// </summary>
        public static bool InSmoke(WorldObjects objects, System.Numerics.Vector2 position)
        {
            if (objects == null)
            {
                return false;
            }
            IReadOnlyList<WorldObject> items = objects.Items;
            for (int i = 0; i < items.Count; i++)
            {
                WorldObject item = items[i];
                if (item.Kind != WorldObjectKind.Smoke)
                {
                    continue;
                }
                float radius = item.End.X;
                if (System.Numerics.Vector2.DistanceSquared(item.Position, position) <= radius * radius)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>コインの印の大きさ（ピクセル）と見た目（CoinView と同じ分け方。形も色も変える）。</summary>
        public static float CoinSize(int value, out CoinLook look)
        {
            look = CoinView.LookOf(value);
            switch (look)
            {
                case CoinLook.Rainbow:
                    return 19f;
                case CoinLook.Red:
                    return 13f;
                case CoinLook.Triple:
                    return 10f;
                default:
                    return 6f;
            }
        }

        private void Awake()
        {
            Configure(_source, _camera);
            if (_feed == null || _local == null || _camera == null)
            {
                Debug.LogError($"{name}: 状態を読む相手（ISimulationFeed と ILocalAimSource）かカメラが設定されていません", this);
                enabled = false;
            }
        }

        private void OnDestroy()
        {
            DestroyTexture(ref _terrain);
            _panel.Dispose();
            _icons.Dispose();
        }

        private static void DestroyTexture(ref Texture2D texture)
        {
            if (texture != null)
            {
                Destroy(texture);
                texture = null;
            }
        }

        private void Update()
        {
            _marks.Clear();
            Shown = false;
            CoveredByView = false;
            PlayerMarks = 0;
            CoinMarks = 0;
            PlatformMarks = 0;
            ItemMarks = 0;
            GimmickMarks = 0;
            DangerAreas = 0;
            BankShown = false;
            NextBankShown = false;
            ConcealedPlayers = 0;
            WantedMarks = 0;
            if (_feed == null || _local == null || !AccessibilitySettings.Current.Minimap)
            {
                return;
            }
            StageBounds? found = _local.Bounds;
            if (!found.HasValue || InstantReplay.ShowingOn(_feed))
            {
                return;
            }
            StageBounds stageBounds = found.Value;
            MatchRules rules = _feed.Rules;
            int tick = _feed.CurrentTick;
            if (rules != null && MatchFlow.PhaseAt(rules, _feed.Match, tick) == MatchPhase.Finished)
            {
                return;
            }
            bool hasView = TryGetView(out Rect view);
            if (hasView && CoverOf(view, stageBounds) >= HideWhenViewCovers)
            {
                CoveredByView = true;
                return;
            }

            EnsureBoxes();
            StageBounds bounds = RangeOf(stageBounds, _boxes, _feed.CoinSpawns, _feed.BankSpots);
            Range = bounds;
            _killEdges = new Vector4(bounds.MinX <= stageBounds.MinX ? 1f : 0f, bounds.MinY <= stageBounds.MinY ? 1f : 0f,
                bounds.MaxX >= stageBounds.MaxX ? 1f : 0f, bounds.MaxY >= stageBounds.MaxY ? 1f : 0f);
            Vector2 size = MapSize(bounds, Width, MaxHeight, MinHeight);
            var map = new Rect(Margin.x, Margin.y, size.x, size.y);
            MapRect = map;
            EnsureTerrain(bounds, map.size);
            Shown = true;

            // 奥から手前へ: 危険の範囲とギミック → 動く足場 → 今映している範囲 → コイン → アイテム → 拠点 → 人。
            int seed = rules != null ? rules.Seed : 0;
            AddZones(map, bounds, tick, seed);
            AddTraps(map, bounds, tick, seed);
            AddPlatforms(map, bounds, tick);
            if (hasView)
            {
                Vector2 a = ToMap(map, bounds, new Vector2(Mathf.Max(view.xMin, bounds.MinX), Mathf.Max(view.yMin, bounds.MinY)));
                Vector2 b = ToMap(map, bounds, new Vector2(Mathf.Min(view.xMax, bounds.MaxX), Mathf.Min(view.yMax, bounds.MaxY)));
                if (b.x > a.x && a.y > b.y)
                {
                    AddMark(Shape.View, (a + b) * 0.5f, new Vector2(b.x - a.x, a.y - b.y), new Color(1f, 1f, 1f, 0.75f));
                }
            }
            AddCoins(map, bounds);
            AddItems(map, bounds);
            AddBanks(map, bounds, rules, tick);
            AddPlayers(map, bounds, rules);
        }

        // 動く足場（水色の塗りに、上の面の白い線）。
        private void AddPlatforms(Rect map, StageBounds bounds, int tick)
        {
            IReadOnlyList<StagePlatform> platforms = _feed.Platforms;
            StageState stage = _feed.Stage;
            if (platforms == null || stage == null)
            {
                return;
            }
            for (int i = 0; i < platforms.Count; i++)
            {
                if (!StagePlatforms.TryGetCenter(platforms, stage, i, tick, false, out System.Numerics.Vector2 center))
                {
                    continue;
                }
                System.Numerics.Vector2 half = platforms[i].HalfSize;
                Vector2 min = ToMap(map, bounds, new Vector2(center.X - half.X, center.Y - half.Y));
                Vector2 max = ToMap(map, bounds, new Vector2(center.X + half.X, center.Y + half.Y));
                AddMark(Shape.Platform, (min + max) * 0.5f, new Vector2(Mathf.Max(5f, max.x - min.x), Mathf.Max(4f, min.y - max.y)), PlatformColor);
                PlatformMarks++;
            }
        }

        // フィールドのコイン（少ない物から描き、重い物を上に重ねる）。
        private void AddCoins(Rect map, StageBounds bounds)
        {
            CoinField coins = _feed.Coins;
            if (coins == null)
            {
                return;
            }
            for (CoinLook pass = CoinLook.Single; pass <= CoinLook.Rainbow; pass++)
            {
                foreach (FieldCoin coin in coins.Coins)
                {
                    float s = CoinSize(coin.Value, out CoinLook look);
                    if (look != pass)
                    {
                        continue;
                    }
                    Vector2 at = ToMap(map, bounds, new Vector2(coin.Position.X, coin.Position.Y));
                    switch (look)
                    {
                        case CoinLook.Rainbow:
                            AddMark(Shape.Star, at, Vector2.one * s, Color.HSVToRGB(Mathf.Repeat(Time.time / 1.6f, 1f), 0.6f, 1f));
                            break;
                        case CoinLook.Red:
                            AddMark(Shape.Hexagon, at, Vector2.one * s, RedCoinColor);
                            break;
                        case CoinLook.Triple:
                            AddMark(Shape.Triangle, at, Vector2.one * s, CoinColor);
                            break;
                        default:
                            AddMark(Shape.Disc, at, Vector2.one * s, CoinColor);
                            break;
                    }
                    CoinMarks++;
                }
            }
        }

        // 落ちているアイテム（アイテムドロップのモード。白い四角にアイテムの絵）。
        private void AddItems(Rect map, StageBounds bounds)
        {
            WorldObjects objects = _feed.Objects;
            if (objects == null)
            {
                return;
            }
            IReadOnlyList<WorldObject> items = objects.Items;
            for (int i = 0; i < items.Count; i++)
            {
                WorldObject item = items[i];
                if (item.Kind != WorldObjectKind.DroppedItem)
                {
                    continue;
                }
                _marks.Add(new Mark { Shape = Shape.Item, Center = ToMap(map, bounds, ToVector(item.Position)), Size = Vector2.one * 19f, Color = Color.white,
                    Item = (ItemId)item.Variant });
                ItemMarks++;
            }
        }

        // 拠点（予告中は次の地点も点滅）。BankView と同じ求め方。
        private void AddBanks(Rect map, StageBounds bounds, MatchRules rules, int tick)
        {
            IReadOnlyList<BankSpot> spots = _feed.BankSpots;
            if (rules == null || spots == null || spots.Count == 0)
            {
                return;
            }
            int current = BankRules.SpotAt(rules, spots.Count, tick);
            int next = BankRules.NextSpotAt(rules, spots.Count, tick, out int ticksUntilMove);
            if (next >= 0 && ticksUntilMove <= rules.BankNoticeTicks)
            {
                Color blink = BankColor;
                blink.a = 0.3f + 0.7f * (0.5f + 0.5f * Mathf.Sin(Time.time * 9f));
                AddMark(Shape.Ring, ToMap(map, bounds, ToVector(spots[next].Position)), Vector2.one * 22f, blink);
                NextBankShown = true;
            }
            Vector2 at = ToMap(map, bounds, ToVector(spots[current].Position));
            float phase = Mathf.Repeat(Time.time / 1.8f, 1f);
            Color glow = BankColor;
            glow.a = 0.7f * (1f - phase);
            AddMark(Shape.Pulse, at, Vector2.one * Mathf.Lerp(20f, 40f, phase), glow);
            AddMark(Shape.Bank, at, Vector2.one * 24f, Color.white);
            BankShown = true;
        }

        // ステージのギミック（今効いている一覧。THIEF が置いた写しも含む）。
        private void AddZones(Rect map, StageBounds bounds, int tick, int seed)
        {
            IReadOnlyList<StageZone> zones = _feed.ActiveZones ?? _feed.Zones;
            if (zones == null)
            {
                return;
            }
            for (int i = 0; i < zones.Count; i++)
            {
                StageZone zone = zones[i].At(tick);
                Vector2 center = ToMap(map, bounds, ToVector(zone.Center));
                switch (zone.Kind)
                {
                    case StageZoneKind.JumpPad:
                    case StageZoneKind.Updraft:
                    case StageZoneKind.BoostRing:
                    case StageZoneKind.SpeedLane:
                    case StageZoneKind.Launcher:
                    case StageZoneKind.Gust:
                    case StageZoneKind.CoilGun:
                        AddPush(map, bounds, zone, center, tick, seed);
                        break;
                    case StageZoneKind.Bumper:
                        AddGimmick(Shape.Bumper, center, 13f, BumperColor);
                        break;
                    case StageZoneKind.Warp:
                        AddGimmick(Shape.Warp, center, 17f, WarpColor);
                        break;
                    case StageZoneKind.Grab:
                        AddGimmick(Shape.Warning, center, 16f, HazardColor);
                        break;
                    case StageZoneKind.Hazard:
                    case StageZoneKind.Blizzard:
                        AddDanger(map, bounds, zone, center, tick, seed);
                        break;
                    case StageZoneKind.Water:
                        // いつもある水は地形の絵に描いてある。周期で満ちる水は、予告と満ちている間だけ範囲を塗る。
                        if (zone.Timing.Period > 0)
                        {
                            AddDanger(map, bounds, zone, center, tick, seed);
                        }
                        break;
                }
            }
        }

        // 飛ばす・運ぶギミック: 向きの山形。大きい範囲（上昇気流・風）は薄く塗り、中に山形を並べる。周期のある物は、休んでいる間は薄く。
        private void AddPush(Rect map, StageBounds bounds, in StageZone zone, Vector2 center, int tick, int seed)
        {
            bool active = zone.IsActive(tick, seed);
            Color color = MoveColor;
            color.a = active ? 1f : 0.4f;
            System.Numerics.Vector2 direction = zone.Kind == StageZoneKind.Updraft ? new System.Numerics.Vector2(0f, 1f) : zone.Direction;
            float angle = Mathf.Atan2(direction.X, direction.Y) * Mathf.Rad2Deg;
            Rect area = AreaOf(map, bounds, zone.MinX, zone.MinY, zone.MaxX, zone.MaxY);
            bool wide = zone.Kind == StageZoneKind.Updraft || zone.Kind == StageZoneKind.Gust;
            if (wide)
            {
                Color fill = MoveColor;
                fill.a = active ? 0.2f : 0.07f;
                AddMark(Shape.Fill, area.center, area.size, fill);
            }
            float along = Mathf.Abs(direction.X) > Mathf.Abs(direction.Y) ? area.width : area.height;
            int count = wide ? Mathf.Clamp(Mathf.FloorToInt(along / 34f), 1, 4) : 1;
            var step = new Vector2(direction.X, -direction.Y) * (along / count);
            for (int k = 0; k < count; k++)
            {
                AddGimmick(Shape.Chevron, center + step * (k - (count - 1) * 0.5f), 14f, color, angle);
            }
        }

        // 危険: いつもある所は橙の三角。周期のある物は、予告の間は黄色の点滅、効いている間は赤で、当たる範囲を塗る。
        private void AddDanger(Rect map, StageBounds bounds, in StageZone zone, Vector2 center, int tick, int seed)
        {
            float minX = zone.MinX;
            float maxX = zone.MaxX;
            bool active = zone.IsActive(tick, seed);
            bool notice = false;
            if (zone.Timing.Period > 0)
            {
                zone.Cycle(tick, seed, out int cycle, out _, out int next);
                notice = !active && zone.Timing.WarningTicks > 0 && next - tick <= zone.Timing.WarningTicks;
                if (zone.Kind == StageZoneKind.Hazard && zone.Width > 0f && (active || notice))
                {
                    zone.HazardColumn(active ? cycle : cycle + 1, seed, out minX, out maxX);
                }
            }
            else if (zone.Kind == StageZoneKind.Hazard && zone.Width > 0f)
            {
                zone.HazardColumn(0, seed, out minX, out maxX);
            }
            if (active || notice)
            {
                Rect area = AreaOf(map, bounds, minX, zone.MinY, maxX, zone.MaxY);
                Color fill = zone.Kind == StageZoneKind.Water && active ? WaterColor : active ? HazardActive : HazardNotice;
                fill.a = active ? 0.6f : 0.2f + 0.4f * (0.5f + 0.5f * Mathf.Sin(Time.time * 12f));
                AddMark(Shape.Fill, area.center, Vector2.Max(area.size, new Vector2(3f, 3f)), fill);
                DangerAreas++;
                center = area.center;
            }
            AddGimmick(Shape.Warning, center, 16f, active ? HazardActive : notice ? HazardNotice : HazardColor);
        }

        // ステージの仕掛け（赤外線、鬼火の輪、ドーナツ、動物）。
        private void AddTraps(Rect map, StageBounds bounds, int tick, int seed)
        {
            IReadOnlyList<StageTrap> traps = _feed.Traps;
            StageState stage = _feed.Stage;
            if (traps == null || stage == null)
            {
                return;
            }
            for (int i = 0; i < traps.Count; i++)
            {
                StageTrap trap = traps[i];
                switch (trap.Kind)
                {
                    case StageTrapKind.Tripwire:
                        if (!StageTraps.TryGetReload(trap, stage, i, tick, out _, out _))
                        {
                            Rect beam = AreaOf(map, bounds, trap.BeamMin.X, trap.BeamMin.Y, trap.BeamMax.X, trap.BeamMax.Y);
                            AddMark(Shape.Fill, beam.center, Vector2.Max(beam.size, new Vector2(2f, 2f)), HazardActive);
                            GimmickMarks++;
                        }
                        if (StageTraps.TryGetMissile(trap, stage, i, tick, out bool arming, out System.Numerics.Vector2 missile))
                        {
                            AddGimmick(Shape.Warning, ToMap(map, bounds, ToVector(missile)), 16f, arming ? HazardNotice : HazardActive);
                        }
                        break;
                    case StageTrapKind.WispRing:
                        if (stage.TrapTickOf(i) <= 0 || tick >= trap.RespawnTickAfter(stage.TrapTickOf(i), seed))
                        {
                            AddGimmick(Shape.Ring, ToMap(map, bounds, ToVector(trap.WispAt(tick, seed))), 16f, CoinColor);
                        }
                        break;
                    case StageTrapKind.DonutFryer:
                        for (int slot = 0; slot < StageTrap.MaxDonuts; slot++)
                        {
                            if (trap.TryGetDonut(tick, seed, slot, out _, out _, out System.Numerics.Vector2 donut, out _))
                            {
                                AddGimmick(Shape.Bumper, ToMap(map, bounds, ToVector(donut)), 13f, BumperColor);
                            }
                        }
                        break;
                    case StageTrapKind.Deer:
                        if (trap.TryGetDeer(tick, seed, out _, out _, out System.Numerics.Vector2 deer, out _, out _))
                        {
                            AddGimmick(Shape.Warning, ToMap(map, bounds, ToVector(deer)), 16f, HazardColor);
                        }
                        break;
                    case StageTrapKind.Penguin:
                        trap.GetPenguin(tick, seed, out System.Numerics.Vector2 penguin, out _, out _, out _, out _);
                        AddGimmick(Shape.Bumper, ToMap(map, bounds, ToVector(penguin)), 13f, BumperColor);
                        break;
                    case StageTrapKind.Koi:
                        if (trap.TryGetKoi(tick, seed, out _, out _, out _, out System.Numerics.Vector2 koi, out _, out bool warning, out _))
                        {
                            AddGimmick(Shape.Warning, ToMap(map, bounds, ToVector(koi)), 16f, warning ? HazardNotice : HazardActive);
                        }
                        break;
                }
            }
        }

        private void AddGimmick(Shape shape, Vector2 center, float size, Color color, float angle = 0f)
        {
            _marks.Add(new Mark { Shape = shape, Center = center, Size = Vector2.one * size, Color = color, Angle = angle });
            GimmickMarks++;
        }

        // ステージの四角の、地図の上の四角（地図からはみ出す分は切る）。
        private static Rect AreaOf(Rect map, StageBounds bounds, float minX, float minY, float maxX, float maxY)
        {
            Vector2 a = ToMap(map, bounds, new Vector2(Mathf.Clamp(minX, bounds.MinX, bounds.MaxX), Mathf.Clamp(minY, bounds.MinY, bounds.MaxY)));
            Vector2 b = ToMap(map, bounds, new Vector2(Mathf.Clamp(maxX, bounds.MinX, bounds.MaxX), Mathf.Clamp(maxY, bounds.MinY, bounds.MaxY)));
            return Rect.MinMaxRect(a.x, b.y, b.x, a.y);
        }

        // 人の印（ほかの人の丸 → この PC で操作している人の菱形の順に、上へ重ねる）。
        private void AddPlayers(Rect map, StageBounds bounds, MatchRules rules)
        {
            int count = _feed.CharacterCount;
            if (_playerMarkOf.Length != count)
            {
                _playerMarkOf = new int[count];
                _localTeams = new int[count];
            }
            int localTeamCount = 0;
            for (int i = 0; i < count; i++)
            {
                _playerMarkOf[i] = -1;
                if (_local.TryPeekAim(i, out _))
                {
                    _localTeams[localTeamCount++] = _feed.GetState(i).Combat.Team;
                }
            }
            WorldObjects objects = _feed.Objects;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    bool mine = _local.TryPeekAim(i, out _);
                    if (mine != (pass == 1))
                    {
                        continue;
                    }
                    CharacterState state = _feed.GetState(i);
                    CombatState combat = state.Combat;
                    if (combat.IsWaitingToRespawn || combat.IsAway || combat.HasLeft || combat.Eliminated)
                    {
                        continue;
                    }
                    bool friend = mine || IsAlly(combat.Team, localTeamCount);
                    Color color = _feed.ColorOf(i);
                    // 分身（THIEF の E）は本人と同じ印（本人には薄く）。
                    if (_feed.TryGetClone(i, out CharacterState clone) && (friend || !InSmoke(objects, Flat(clone.Position))))
                    {
                        AddPlayer(ClampTo(map, ToMap(map, bounds, ToVector(clone.Position))), color, mine, mine ? 0.45f : 1f);
                    }
                    bool concealed = !friend && (combat.InvisibleTicksLeft > 0 || InSmoke(objects, Flat(state.Position)));
                    if (concealed)
                    {
                        ConcealedPlayers++;
                        continue;
                    }
                    Vector2 at = ClampTo(map, ToMap(map, bounds, ToVector(state.Position)));
                    if (CatchUpRules.IsWanted(rules, state.Coins.Held))
                    {
                        Color wanted = WantedColor;
                        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
                        wanted.a = 0.6f + 0.4f * pulse;
                        AddMark(Shape.Ring, at, Vector2.one * (27f + 5f * pulse), wanted);
                        WantedMarks++;
                    }
                    if (mine)
                    {
                        // 自分の位置がすぐ見つかるように、白い輪が 1.4 秒ごとに広がる。
                        float ripple = Mathf.Repeat(Time.time / 1.4f, 1f);
                        AddMark(Shape.Pulse, at, Vector2.one * Mathf.Lerp(16f, 38f, ripple), new Color(1f, 1f, 1f, 0.8f * (1f - ripple)));
                    }
                    _playerMarkOf[i] = _marks.Count;
                    AddPlayer(at, color, mine, 1f);
                    PlayerMarks++;
                }
            }
        }

        private bool IsAlly(int team, int localTeamCount)
        {
            if (team <= 0)
            {
                return false;
            }
            for (int i = 0; i < localTeamCount; i++)
            {
                if (_localTeams[i] == team)
                {
                    return true;
                }
            }
            return false;
        }

        private static Vector2 ClampTo(Rect map, Vector2 at)
        {
            return new Vector2(Mathf.Clamp(at.x, map.x, map.xMax), Mathf.Clamp(at.y, map.y, map.yMax));
        }

        // 人の印: 白い縁の上に、プレイヤーの色の丸（自分は大きい菱形）。
        private void AddPlayer(Vector2 at, Color color, bool mine, float alpha)
        {
            Shape shape = mine ? Shape.Diamond : Shape.Disc;
            AddMark(shape, at, Vector2.one * (mine ? 26f : 18f), new Color(1f, 1f, 1f, alpha));
            color.a *= alpha;
            AddMark(shape, at, Vector2.one * (mine ? 17f : 12f), color);
        }

        private void AddMark(Shape shape, Vector2 center, Vector2 size, Color color)
        {
            _marks.Add(new Mark { Shape = shape, Center = center, Size = size, Color = color });
        }

        // カメラが z = 0 の面に映している範囲（ステージの座標）。
        private bool TryGetView(out Rect view)
        {
            view = default;
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                return false;
            }
            if (!TryHitPlane(new Vector3(0f, 0f, 0f), out Vector3 lower) || !TryHitPlane(new Vector3(1f, 1f, 0f), out Vector3 upper))
            {
                return false;
            }
            view = Rect.MinMaxRect(Mathf.Min(lower.x, upper.x), Mathf.Min(lower.y, upper.y), Mathf.Max(lower.x, upper.x), Mathf.Max(lower.y, upper.y));
            return view.width > 0f && view.height > 0f;
        }

        private bool TryHitPlane(Vector3 viewport, out Vector3 point)
        {
            Ray ray = _camera.ViewportPointToRay(viewport);
            point = default;
            if (Mathf.Abs(ray.direction.z) < 1e-5f)
            {
                return false;
            }
            float t = -ray.origin.z / ray.direction.z;
            if (t <= 0f)
            {
                return false;
            }
            point = ray.origin + ray.direction * t;
            return true;
        }

        // 地形の箱を探す（見つからない間は 1 秒ごとに探し直す）。
        private void EnsureBoxes()
        {
            if (_boxes.Count == 0 && Time.unscaledTime >= _nextBoxScan)
            {
                ScanBoxes();
                DestroyTexture(ref _terrain);
            }
        }

        // 地形と水の絵（映す範囲と地図の大きさが変わったら描き直す）。
        private void EnsureTerrain(StageBounds bounds, Vector2 mapSize)
        {
            var size = new Vector2Int(Mathf.Max(8, Mathf.RoundToInt(mapSize.x * 2f)), Mathf.Max(8, Mathf.RoundToInt(mapSize.y * 2f)));
            if (_terrain != null && _terrainBounds.Equals(bounds) && _terrainSize == size)
            {
                return;
            }
            DestroyTexture(ref _terrain);
            _terrainBounds = bounds;
            _terrainSize = size;
            var pixels = new Color32[size.x * size.y];
            IReadOnlyList<StageZone> zones = _feed.Zones;
            if (zones != null)
            {
                foreach (StageZone zone in zones)
                {
                    // いつもある水だけ（周期で満ちる水は AddZones が描く）。水面に明るい線。
                    if (zone.Kind == StageZoneKind.Water && zone.Timing.Period == 0 && zone.TravelPeriod == 0)
                    {
                        Fill(pixels, size, bounds, zone.MinX, zone.MinY, zone.MaxX, zone.MaxY, WaterColor);
                        float line = 3f * (bounds.MaxY - bounds.MinY) / size.y;
                        Fill(pixels, size, bounds, zone.MinX, zone.MaxY - line, zone.MaxX, zone.MaxY, WaterTop);
                    }
                }
            }
            int drawn = 0;
            var solid = new bool[pixels.Length];
            foreach (Bounds box in _boxes)
            {
                drawn += Mask(solid, size, bounds, box.min.x, box.min.y, box.max.x, box.max.y) ? 1 : 0;
            }
            TerrainBoxes = drawn;
            PaintTerrain(pixels, solid, size);
            _terrain = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false)
            {
                name = "MinimapTerrain",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _terrain.SetPixels32(pixels);
            _terrain.Apply();
        }

        // 地形を塗る: つながった箱は 1 つの形にし、上の面（立てる所）は明るい線、ほかの縁は少し明るい線、中は灰色。
        private static void PaintTerrain(Color32[] pixels, bool[] solid, Vector2Int size)
        {
            Color32 fill = TerrainColor;
            Color32 edge = TerrainEdge;
            Color32 top = TerrainTop;
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    int i = y * size.x + x;
                    if (!solid[i])
                    {
                        continue;
                    }
                    bool surface = false;
                    for (int k = 1; k <= TopLine && y + k < size.y; k++)
                    {
                        surface |= !solid[i + k * size.x];
                    }
                    bool rim = (x > 0 && !solid[i - 1]) || (x + 1 < size.x && !solid[i + 1]) || (y > 0 && !solid[i - size.x]);
                    pixels[i] = surface ? top : rim ? edge : fill;
                }
            }
        }

        /// <summary>上の面の線の太さ（絵の点。絵は地図の 2 倍の細かさ）。</summary>
        private const int TopLine = 4;

        private void ScanBoxes()
        {
            _boxes.Clear();
            _nextBoxScan = Time.unscaledTime + 1f;
            foreach (BoxCollider collider in FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!collider.enabled || collider.isTrigger || collider.gameObject.layer != 0
                    || Quaternion.Angle(collider.transform.rotation, Quaternion.identity) > 0.01f)
                {
                    continue;
                }
                Bounds b = collider.bounds;
                if (b.size.x > 0f && b.size.y > 0f && b.min.z < 0f && b.max.z > 0f)
                {
                    _boxes.Add(b);
                }
            }
        }

        // ステージの四角（minX〜maxX、minY〜maxY）の、絵の上の範囲（範囲の外は切る。薄い足場も上の面の線が見える厚さにする）。
        private static bool Span(Vector2Int size, StageBounds bounds, float minX, float minY, float maxX, float maxY, out RectInt span)
        {
            float sx = size.x / (bounds.MaxX - bounds.MinX);
            float sy = size.y / (bounds.MaxY - bounds.MinY);
            int x0 = Mathf.Clamp(Mathf.FloorToInt((minX - bounds.MinX) * sx), 0, size.x);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((maxX - bounds.MinX) * sx), 0, size.x);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((minY - bounds.MinY) * sy), 0, size.y);
            int y1 = Mathf.Clamp(Mathf.CeilToInt((maxY - bounds.MinY) * sy), 0, size.y);
            span = new RectInt(x0, y0, x1 - x0, y1 - y0);
            return x1 > x0 && y1 > y0;
        }

        private static void Fill(Color32[] pixels, Vector2Int size, StageBounds bounds, float minX, float minY, float maxX, float maxY, Color color)
        {
            if (!Span(size, bounds, minX, minY, maxX, maxY, out RectInt span))
            {
                return;
            }
            Color32 c = color;
            for (int y = span.yMin; y < span.yMax; y++)
            {
                for (int x = span.xMin; x < span.xMax; x++)
                {
                    pixels[y * size.x + x] = c;
                }
            }
        }

        private static bool Mask(bool[] solid, Vector2Int size, StageBounds bounds, float minX, float minY, float maxX, float maxY)
        {
            if (!Span(size, bounds, minX, minY, maxX, maxY, out RectInt span))
            {
                return false;
            }
            // 薄い足場は下へ足して、上の面の線と中の色の両方が見えるようにする。
            int bottom = Mathf.Max(0, Mathf.Min(span.yMin, span.yMax - TopLine - 2));
            for (int y = bottom; y < span.yMax; y++)
            {
                for (int x = span.xMin; x < span.xMax; x++)
                {
                    solid[y * size.x + x] = true;
                }
            }
            return true;
        }

        private void OnGUI()
        {
            // 重なりの順は Layout のイベントのときの値で決まるので、描かずに返る前に入れる。
            GUI.depth = Depth;
            if (!Shown || Event.current.type != EventType.Repaint || !HudFade.Revealed)
            {
                return;
            }
            _icons.Ensure();
            Color previous = GUI.color;
            Matrix4x4 matrix = HudScale.Begin(Vector2.zero);
            Rect map = MapRect;
            var frame = new Rect(map.x - Pad, map.y - Pad, map.width + Pad * 2f, map.height + Pad * 2f);
            Rect onScreen = HudScale.ToScreen(frame);
            EdgeGuideLayer.KeepClear(this, 0, onScreen);
            HudFade.Begin(_occlusion.AlphaFor(this, 0, onScreen));

            DrawPanel(frame);
            if (_terrain != null)
            {
                GUI.color = HudFade.Apply(Color.white);
                GUI.DrawTexture(map, _terrain);
            }
            // 撃破の線（赤。地図の端がその線の辺だけ）。
            DrawKillLines(map);

            Matrix4x4 scaled = GUI.matrix;
            foreach (Mark mark in _marks)
            {
                DrawMark(mark, scaled);
            }
            HudFade.End();
            GUI.matrix = matrix;
            GUI.color = previous;
        }

        private void DrawKillLines(Rect map)
        {
            const float t = 2.5f;
            if (_killEdges.x > 0f)
            {
                Fill(new Rect(map.x - t, map.y, t, map.height), KillColor);
            }
            if (_killEdges.y > 0f)
            {
                Fill(new Rect(map.x, map.yMax, map.width, t), KillColor);
            }
            if (_killEdges.z > 0f)
            {
                Fill(new Rect(map.xMax, map.y, t, map.height), KillColor);
            }
            if (_killEdges.w > 0f)
            {
                Fill(new Rect(map.x, map.y - t, map.width, t), KillColor);
            }
        }

        private void DrawMark(in Mark mark, Matrix4x4 scaled)
        {
            var rect = new Rect(mark.Center - mark.Size * 0.5f, mark.Size);
            switch (mark.Shape)
            {
                case Shape.Fill:
                    Fill(rect, mark.Color);
                    return;
                case Shape.Platform:
                    Fill(Grow(rect, 1.5f), new Color(0f, 0f, 0f, 0.85f));
                    Fill(rect, mark.Color);
                    Fill(new Rect(rect.x, rect.y, rect.width, 1.5f), Color.white);
                    return;
                case Shape.View:
                    Corners(rect, mark.Color);
                    return;
                case Shape.Bank:
                    ShapeBrush b = HudCanvas.Begin(rect);
                    float radius = rect.width * 0.5f;
                    b.Regular(Vector2.zero, radius + 4f, 6, 0f, Skin.Ink);
                    b.Regular(Vector2.zero, radius + 1.5f, 6, 0f, BankColor);
                    HudGlyphs.Bank(b, 0f, 0f, radius * 1.15f, Skin.Ink);
                    HudCanvas.End();
                    return;
                case Shape.Item:
                    Draw(_icons.Box, rect, Color.white);
                    Texture2D item = ItemIcons.Get(mark.Item);
                    if (item != null)
                    {
                        Draw(item, Grow(rect, -3f), Color.white);
                    }
                    return;
            }
            if (mark.Angle != 0f)
            {
                GUI.matrix *= HudScale.Around(mark.Center, 1f, mark.Angle);
                Draw(IconOf(mark.Shape), rect, mark.Color);
                GUI.matrix = scaled;
                return;
            }
            Draw(IconOf(mark.Shape), rect, mark.Color);
        }

        private Texture2D IconOf(Shape shape)
        {
            switch (shape)
            {
                case Shape.Ring: return _icons.Ring;
                case Shape.Diamond: return _icons.Diamond;
                case Shape.Triangle: return _icons.Triangle;
                case Shape.Hexagon: return _icons.Hexagon;
                case Shape.Star: return _icons.Star;
                case Shape.Box: return _icons.Box;
                case Shape.Chevron: return _icons.Chevron;
                case Shape.Warning: return _icons.Warning;
                case Shape.Warp: return _icons.Warp;
                case Shape.Bumper: return _icons.Bumper;
                case Shape.Pulse: return _icons.Pulse;
                default: return _icons.Disc;
            }
        }

        // 今映している範囲は、四隅のかぎだけで示す（枠を全部引くと、足場の線と紛れる）。
        private static void Corners(Rect rect, Color color)
        {
            float arm = Mathf.Min(12f, Mathf.Min(rect.width, rect.height) * 0.35f);
            const float t = 2f;
            Fill(new Rect(rect.x, rect.y, arm, t), color);
            Fill(new Rect(rect.x, rect.y, t, arm), color);
            Fill(new Rect(rect.xMax - arm, rect.y, arm, t), color);
            Fill(new Rect(rect.xMax - t, rect.y, t, arm), color);
            Fill(new Rect(rect.x, rect.yMax - t, arm, t), color);
            Fill(new Rect(rect.x, rect.yMax - arm, t, arm), color);
            Fill(new Rect(rect.xMax - arm, rect.yMax - t, arm, t), color);
            Fill(new Rect(rect.xMax - t, rect.yMax - arm, t, arm), color);
        }

        private static Rect Grow(Rect rect, float by)
        {
            return new Rect(rect.x - by, rect.y - by, rect.width + by * 2f, rect.height + by * 2f);
        }

        private static void Draw(Texture2D texture, Rect rect, Color color)
        {
            GUI.color = HudFade.Apply(color);
            GUI.DrawTexture(rect, texture);
        }

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = HudFade.Apply(color);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }

        // 画面の左上の角から下がる墨の面（タイマーと同じ作り）。右の辺は札と同じ向きに傾け、下に水色の太い縁。
        private void DrawPanel(Rect frame)
        {
            float w = frame.xMax;
            float h = frame.yMax;
            const float edge = 6f;
            float side = h * HudPlate.LeanOf(h);
            if (HudCanvas.Begin(_panel, new HudKey().Add(w).Add(h), Vector2.zero, out ShapeBrush b))
            {
                float low = edge * side / h;
                b.Quad(new Vector2(-4f, -h), new Vector2(w, -h), new Vector2(w - low, -h - edge), new Vector2(-4f, -h - edge), TimerPlate.Accent);
                b.Quad(new Vector2(-4f, 4f), new Vector2(w + side, 4f), new Vector2(w, -h), new Vector2(-4f, -h), Skin.Ink);
                // 右の辺の外に、細い線をもう 1 本。
                b.Line(new Vector2(w + side + 7f, 2f), new Vector2(w + 7f - low, -h - edge), 3f, TimerPlate.Accent);
            }
            HudCanvas.End();
        }

        private static System.Numerics.Vector2 Flat(System.Numerics.Vector3 v)
        {
            return new System.Numerics.Vector2(v.X, v.Y);
        }

        private static Vector2 ToVector(System.Numerics.Vector3 v)
        {
            return new Vector2(v.X, v.Y);
        }

        private static Vector2 ToVector(System.Numerics.Vector2 v)
        {
            return new Vector2(v.X, v.Y);
        }
    }
}
