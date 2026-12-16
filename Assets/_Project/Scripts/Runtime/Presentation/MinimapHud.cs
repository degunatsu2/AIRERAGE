using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Simulation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// U-7 ミニマップ（docs/23 T10-17）: 画面の左上に、ステージ全体（撃破の線の内側）の小さな地図を出す。地形と水・動く足場・フィールドの
    /// コイン・拠点（予告中は次の地点も点滅）・全員の位置・今カメラが映している範囲を描く。状態を読むだけで、シミュレーションに触れない。
    /// - 出さないとき: オプションの ACCESSIBILITY の MINIMAP が OFF、カメラがステージのほとんど（_hideWhenViewCovers）を映している
    ///   （ローカル対戦・シングルモードのステージ全体のカメラ）、試合の始まりの演出の間（HudFade）、試合が終わった後、試合の後のリプレイの間。
    ///   結果の画面と一時停止の間は、ほかの試合中の表示と一緒に止まる（ResultsMenu・PauseMenu）。
    /// - 人の印は色だけに頼らない（形でも分ける）: この PC で操作している人は白い縁の菱形、ほかの人は丸。WANTED の人は赤い輪が脈打つ。
    /// - 見えないはずの人は描かない: 透明（THIEF の E）の人は分身の位置だけ（分身は本人と同じ印。ほかの人に見分けがつかないように）、
    ///   煙（THIEF の煙球）の中の人も描かない。自分と味方はいつも描く。
    /// - コインは価値で色と大きさを変える（1・3 枚は金色、5 枚は赤、ドロップのかたまりは大きく、100 枚は虹色）。
    /// - 地形は地形の箱（層 0 の BoxCollider。SceneTerrainBuilder と同じ条件）から 1 回だけ絵に描き、毎フレームは絵を 1 枚描くだけ。
    /// - オプションの HUD SIZE（HudScale）で左上を軸に大きくなり、キャラクターと重なったら透ける（HudOcclusion）。
    /// </summary>
    public sealed class MinimapHud : MonoBehaviour
    {
        /// <summary>GUI.depth（大きいほど奥。ほかの試合中の表示より奥で、画面の縁の演出 MatchScreenFx より手前）。</summary>
        public const int Depth = 1;

        [Tooltip("状態を読む相手（SimulationRunner・LocalMatchRunner・OnlineRunner・ReplayRunner。ISimulationFeed と ILocalAimSource）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("今映している範囲を求めるカメラ")]
        [SerializeField] private Camera _camera;
        [Tooltip("地図の幅（ピクセル。HUD SIZE が 100% のとき）")]
        [SerializeField] private float _width = 230f;
        [Tooltip("地図の高さの上限と下限（ピクセル。ステージの縦横の比から決め、この間に収める）")]
        [SerializeField] private float _maxHeight = 112f;
        [SerializeField] private float _minHeight = 64f;
        [Tooltip("画面の左上の角からの位置（ピクセル）")]
        [SerializeField] private Vector2 _margin = new Vector2(16f, 16f);
        [Tooltip("カメラがステージのこれだけ（面積の割合）を映していたら、地図を出さない（全体が見えているので要らない）【仮】")]
        [SerializeField, Range(0.3f, 1f)] private float _hideWhenViewCovers = 0.85f;
        [SerializeField] private Color _backColor = new Color(0.02f, 0.03f, 0.06f, 0.55f);
        [SerializeField] private Color _terrainColor = new Color(0.8f, 0.84f, 0.92f, 0.72f);
        [SerializeField] private Color _waterColor = new Color(0.28f, 0.58f, 1f, 0.4f);
        [SerializeField] private Color _platformColor = new Color(0.96f, 0.96f, 1f, 0.9f);
        [Tooltip("地図の縁（撃破の線）の色")]
        [SerializeField] private Color _killColor = new Color(1f, 0.32f, 0.3f, 0.65f);
        [SerializeField] private Color _bankColor = new Color(0.35f, 0.85f, 1f);
        [SerializeField] private Color _coinColor = new Color(1f, 0.84f, 0.25f);
        [SerializeField] private Color _redCoinColor = new Color(1f, 0.3f, 0.25f);
        [SerializeField] private Color _wantedColor = new Color(1f, 0.2f, 0.18f);
        [Tooltip("人の印の大きさ（ピクセル）")]
        [SerializeField] private float _playerSize = 10f;

        private enum Shape : byte
        {
            Disc,
            Ring,
            Diamond,
            Bank,
            Box,
            Frame,
        }

        private struct Mark
        {
            public Shape Shape;
            public Vector2 Center;
            public Vector2 Size;
            public Color Color;
            public bool Outline;
        }

        private readonly List<Mark> _marks = new List<Mark>();
        private readonly List<Bounds> _boxes = new List<Bounds>();
        private readonly HudOcclusion.Link _occlusion = new HudOcclusion.Link();
        private ISimulationFeed _feed;
        private ILocalAimSource _local;
        private Texture2D _terrain;
        private StageBounds _terrainBounds;
        private Vector2Int _terrainSize;
        private float _nextBoxScan;
        private Texture2D _disc;
        private Texture2D _ring;
        private Texture2D _diamond;
        private Texture2D _bankIcon;
        private int[] _localTeams = new int[0];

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

        /// <summary>コインの印の大きさ（ピクセル）と色の種類（0 = 金色、1 = 赤、2 = 虹色）。</summary>
        public static float CoinSize(int value, out int look)
        {
            if (value >= 100)
            {
                look = 2;
                return 9f;
            }
            if (value >= 20)
            {
                look = 0;
                return 6f;
            }
            if (value >= 5)
            {
                look = 1;
                return 5f;
            }
            look = 0;
            return value >= 3 ? 4.5f : 3.5f;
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
            DestroyTexture(ref _disc);
            DestroyTexture(ref _ring);
            DestroyTexture(ref _diamond);
            DestroyTexture(ref _bankIcon);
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
            StageBounds bounds = found.Value;
            MatchRules rules = _feed.Rules;
            int tick = _feed.CurrentTick;
            if (rules != null && MatchFlow.PhaseAt(rules, _feed.Match, tick) == MatchPhase.Finished)
            {
                return;
            }
            bool hasView = TryGetView(out Rect view);
            if (hasView && CoverOf(view, bounds) >= _hideWhenViewCovers)
            {
                CoveredByView = true;
                return;
            }

            Vector2 size = MapSize(bounds, _width, _maxHeight, _minHeight);
            var map = new Rect(_margin.x, _margin.y, size.x, size.y);
            MapRect = map;
            EnsureTerrain(bounds, map.size);
            Shown = true;

            // 動く足場。
            IReadOnlyList<StagePlatform> platforms = _feed.Platforms;
            StageState stage = _feed.Stage;
            if (platforms != null && stage != null)
            {
                for (int i = 0; i < platforms.Count; i++)
                {
                    if (!StagePlatforms.TryGetCenter(platforms, stage, i, tick, false, out System.Numerics.Vector2 center))
                    {
                        continue;
                    }
                    System.Numerics.Vector2 half = platforms[i].HalfSize;
                    Vector2 min = ToMap(map, bounds, new Vector2(center.X - half.X, center.Y - half.Y));
                    Vector2 max = ToMap(map, bounds, new Vector2(center.X + half.X, center.Y + half.Y));
                    AddMark(Shape.Box, (min + max) * 0.5f, new Vector2(Mathf.Max(1.5f, max.x - min.x), Mathf.Max(1.5f, min.y - max.y)), _platformColor);
                    PlatformMarks++;
                }
            }

            // 今映している範囲（白い細い枠）。
            if (hasView)
            {
                Vector2 a = ToMap(map, bounds, new Vector2(Mathf.Max(view.xMin, bounds.MinX), Mathf.Max(view.yMin, bounds.MinY)));
                Vector2 b = ToMap(map, bounds, new Vector2(Mathf.Min(view.xMax, bounds.MaxX), Mathf.Min(view.yMax, bounds.MaxY)));
                if (b.x > a.x && a.y > b.y)
                {
                    AddMark(Shape.Frame, (a + b) * 0.5f, new Vector2(b.x - a.x, a.y - b.y), new Color(1f, 1f, 1f, 0.4f));
                }
            }

            // フィールドのコイン。
            CoinField coins = _feed.Coins;
            if (coins != null)
            {
                foreach (FieldCoin coin in coins.Coins)
                {
                    float s = CoinSize(coin.Value, out int look);
                    Color color = look == 2 ? Color.HSVToRGB(Mathf.Repeat(Time.time / 1.6f, 1f), 0.65f, 1f) : look == 1 ? _redCoinColor : _coinColor;
                    AddMark(Shape.Disc, ToMap(map, bounds, new Vector2(coin.Position.X, coin.Position.Y)), Vector2.one * s, color);
                    CoinMarks++;
                }
            }

            // 拠点（予告中は次の地点も点滅）。BankView と同じ求め方。
            IReadOnlyList<BankSpot> spots = _feed.BankSpots;
            if (rules != null && spots != null && spots.Count > 0)
            {
                int current = BankRules.SpotAt(rules, spots.Count, tick);
                int next = BankRules.NextSpotAt(rules, spots.Count, tick, out int ticksUntilMove);
                if (next >= 0 && ticksUntilMove <= rules.BankNoticeTicks)
                {
                    Color blink = _bankColor;
                    blink.a = 0.35f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.time * 9f));
                    AddMark(Shape.Ring, ToMap(map, bounds, ToVector(spots[next].Position)), Vector2.one * 13f, blink);
                    NextBankShown = true;
                }
                AddMark(Shape.Bank, ToMap(map, bounds, ToVector(spots[current].Position)), Vector2.one * 15f, _bankColor);
                BankShown = true;
            }

            AddPlayers(map, bounds, rules);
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
                        Color cloneColor = color;
                        cloneColor.a *= mine ? 0.45f : 1f;
                        AddMark(mine ? Shape.Diamond : Shape.Disc, ToMap(map, bounds, ToVector(clone.Position)), Vector2.one * _playerSize, cloneColor, !mine);
                    }
                    bool concealed = !friend && (combat.InvisibleTicksLeft > 0 || InSmoke(objects, Flat(state.Position)));
                    if (concealed)
                    {
                        ConcealedPlayers++;
                        continue;
                    }
                    Vector2 at = ToMap(map, bounds, ToVector(state.Position));
                    if (CatchUpRules.IsWanted(rules, state.Coins.Held))
                    {
                        Color wanted = _wantedColor;
                        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
                        wanted.a = 0.45f + 0.5f * pulse;
                        AddMark(Shape.Ring, at, Vector2.one * (_playerSize + 6f + 3f * pulse), wanted);
                        WantedMarks++;
                    }
                    _playerMarkOf[i] = _marks.Count;
                    AddMark(mine ? Shape.Diamond : Shape.Disc, at, Vector2.one * (mine ? _playerSize + 3f : _playerSize), color, true);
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

        private void AddMark(Shape shape, Vector2 center, Vector2 size, Color color, bool outline = false)
        {
            _marks.Add(new Mark { Shape = shape, Center = center, Size = size, Color = color, Outline = outline });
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

        // 地形と水の絵（ステージの範囲と地図の大きさが変わったら描き直す。地形の箱が見つからない間は 1 秒ごとに探し直す）。
        private void EnsureTerrain(StageBounds bounds, Vector2 mapSize)
        {
            var size = new Vector2Int(Mathf.Max(8, Mathf.RoundToInt(mapSize.x * 2f)), Mathf.Max(8, Mathf.RoundToInt(mapSize.y * 2f)));
            bool stale = _terrain == null || !_terrainBounds.Equals(bounds) || _terrainSize != size;
            if (!stale && (_boxes.Count > 0 || Time.unscaledTime < _nextBoxScan))
            {
                return;
            }
            if (_boxes.Count == 0 && Time.unscaledTime >= _nextBoxScan)
            {
                ScanBoxes();
                stale = true;
            }
            if (!stale)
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
                    // いつもある水だけ（周期で満ちる水・動く水は描かない）。
                    if (zone.Kind == StageZoneKind.Water && zone.Timing.Period == 0 && zone.TravelPeriod == 0)
                    {
                        Fill(pixels, size, bounds, zone.MinX, zone.MinY, zone.MaxX, zone.MaxY, _waterColor);
                    }
                }
            }
            int drawn = 0;
            foreach (Bounds box in _boxes)
            {
                drawn += Fill(pixels, size, bounds, box.min.x, box.min.y, box.max.x, box.max.y, _terrainColor) ? 1 : 0;
            }
            TerrainBoxes = drawn;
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

        // 絵の上の、ステージの四角（minX〜maxX、minY〜maxY）を塗る（範囲の外は切る）。塗ったら true。
        private static bool Fill(Color32[] pixels, Vector2Int size, StageBounds bounds, float minX, float minY, float maxX, float maxY, Color color)
        {
            float sx = size.x / (bounds.MaxX - bounds.MinX);
            float sy = size.y / (bounds.MaxY - bounds.MinY);
            int x0 = Mathf.Clamp(Mathf.FloorToInt((minX - bounds.MinX) * sx), 0, size.x);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((maxX - bounds.MinX) * sx), 0, size.x);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((minY - bounds.MinY) * sy), 0, size.y);
            int y1 = Mathf.Clamp(Mathf.CeilToInt((maxY - bounds.MinY) * sy), 0, size.y);
            if (x1 <= x0 || y1 <= y0)
            {
                return false;
            }
            Color32 c = color;
            for (int y = y0; y < y1; y++)
            {
                int row = y * size.x;
                for (int x = x0; x < x1; x++)
                {
                    pixels[row + x] = c;
                }
            }
            return true;
        }

        private void OnGUI()
        {
            if (!Shown || Event.current.type != EventType.Repaint || !HudFade.Revealed)
            {
                return;
            }
            EnsureIcons();
            GUI.depth = Depth;
            Color previous = GUI.color;
            Matrix4x4 matrix = HudScale.Begin(Vector2.zero);
            Rect map = MapRect;
            HudFade.Begin(_occlusion.AlphaFor(this, 0, HudScale.ToScreen(map)));

            Fill(map, _backColor);
            if (_terrain != null)
            {
                GUI.color = HudFade.Apply(Color.white);
                GUI.DrawTexture(map, _terrain);
            }
            // 地図の縁が撃破の線（赤）。
            Outline(map, _killColor, 2f);

            foreach (Mark mark in _marks)
            {
                var rect = new Rect(mark.Center - mark.Size * 0.5f, mark.Size);
                switch (mark.Shape)
                {
                    case Shape.Box:
                        Fill(rect, mark.Color);
                        break;
                    case Shape.Frame:
                        Outline(rect, mark.Color, 1f);
                        break;
                    case Shape.Ring:
                        Draw(_ring, rect, mark.Color);
                        break;
                    case Shape.Bank:
                        Draw(_bankIcon, rect, Color.white);
                        break;
                    case Shape.Diamond:
                        if (mark.Outline)
                        {
                            Draw(_diamond, Grow(rect, 3f), new Color(1f, 1f, 1f, mark.Color.a));
                        }
                        Draw(_diamond, rect, mark.Color);
                        break;
                    default:
                        if (mark.Outline)
                        {
                            Draw(_disc, Grow(rect, 2f), new Color(0f, 0f, 0f, 0.8f * mark.Color.a));
                        }
                        Draw(_disc, rect, mark.Color);
                        break;
                }
            }
            HudFade.End();
            GUI.matrix = matrix;
            GUI.color = previous;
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

        private static void Outline(Rect rect, Color color, float thickness)
        {
            GUI.color = HudFade.Apply(color);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), Texture2D.whiteTexture);
        }

        private void EnsureIcons()
        {
            if (_disc != null)
            {
                return;
            }
            _disc = Shaped("MinimapDisc", 32, (u, v) => Edge(1f - Mathf.Sqrt(u * u + v * v), 32));
            _ring = Shaped("MinimapRing", 32, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                return Mathf.Min(Edge(1f - r, 32), Edge(r - 0.68f, 32));
            });
            _diamond = Shaped("MinimapDiamond", 32, (u, v) => Edge(1f - (Mathf.Abs(u) + Mathf.Abs(v)), 32));
            _bankIcon = GuideIcons.Bank(32, _bankColor);
        }

        // 縁を 1 ピクセルでぼかした不透明さ（d は形の内側への距離。半径 1 を 1 とする）。
        private static float Edge(float d, int size)
        {
            return Mathf.Clamp01(d * size * 0.5f + 0.5f);
        }

        private static Texture2D Shaped(string name, int size, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha(u, v));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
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
